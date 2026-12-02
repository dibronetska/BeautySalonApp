
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class AnalyticsRanking
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public double Percentage { get; set; }
}

public class AnalyticsMonth
{
    public string MonthName { get; set; } = "";
    public decimal Revenue { get; set; }
    public double Percentage { get; set; }

    public string DisplayRevenue =>
        $"{Revenue:N2} грн";
}

public class AnalyticsSnapshot
{
    public int ClientsCount { get; set; }
    public int AppointmentsCount { get; set; }
    public int CompletedCount { get; set; }
    public int CancelledCount { get; set; }

    public decimal TotalRevenue { get; set; }
    public decimal OutstandingAmount { get; set; }

    public List<AnalyticsRanking> PopularServices { get; }
        = new();

    public List<AnalyticsRanking> MasterStatistics { get; }
        = new();

    public List<AnalyticsMonth> MonthlyRevenue { get; }
        = new();
}

public class AnalyticsRepository
{
    // endExclusive — початок дня після останньої
    // вибраної дати.
    public async Task<AnalyticsSnapshot> GetAnalyticsAsync(
        DateTime startDate,
        DateTime endExclusive)
    {
        var snapshot = new AnalyticsSnapshot();

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        // Зчитуємо всі показники в межах
        // однієї узгодженої транзакції.
        await using var transaction =
            await connection.BeginTransactionAsync(
                System.Data.IsolationLevel.RepeatableRead
            );

        // 1. ЗАГАЛЬНІ ПОКАЗНИКИ
        const string summarySql = """
            SELECT
                (
                    SELECT COUNT(*)::integer
                    FROM clients
                    WHERE created_at >= @date_from
                      AND created_at < @date_to
                ),

                (
                    SELECT COUNT(*)::integer
                    FROM appointments
                    WHERE start_time >= @date_from
                      AND start_time < @date_to
                ),

                (
                    SELECT COUNT(*)::integer
                    FROM appointments
                    WHERE status = 'completed'
                      AND start_time >= @date_from
                      AND start_time < @date_to
                ),

                (
                    SELECT COUNT(*)::integer
                    FROM appointments
                    WHERE status = 'cancelled'
                      AND start_time >= @date_from
                      AND start_time < @date_to
                ),

                (
                    SELECT COALESCE(SUM(amount), 0)
                    FROM payments
                    WHERE payment_date >= @date_from
                      AND payment_date < @date_to
                ),

                (
                    SELECT COALESCE(
                        SUM(
                            GREATEST(
                                COALESCE(s.total_price, 0)
                                - COALESCE(p.paid_amount, 0),
                                0
                            )
                        ),
                        0
                    )
                    FROM appointments a

                    LEFT JOIN (
                        SELECT
                            appointment_id,
                            SUM(price_at_booking) AS total_price
                        FROM appointment_services
                        GROUP BY appointment_id
                    ) s ON s.appointment_id = a.appointment_id

                    LEFT JOIN (
                        SELECT
                            appointment_id,
                            SUM(amount) AS paid_amount
                        FROM payments
                        GROUP BY appointment_id
                    ) p ON p.appointment_id = a.appointment_id

                    WHERE a.status <> 'cancelled'
                      AND a.start_time >= @date_from
                      AND a.start_time < @date_to
                );
            """;

        await using (var command = CreateCommand(
            summarySql,
            connection,
            transaction,
            startDate,
            endExclusive))
        {
            await using var reader =
                await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                snapshot.ClientsCount = reader.GetInt32(0);
                snapshot.AppointmentsCount = reader.GetInt32(1);
                snapshot.CompletedCount = reader.GetInt32(2);
                snapshot.CancelledCount = reader.GetInt32(3);

                snapshot.TotalRevenue = reader.GetDecimal(4);
                snapshot.OutstandingAmount = reader.GetDecimal(5);
            }
        }

        // 2. НАЙПОПУЛЯРНІШІ ПОСЛУГИ
        const string servicesSql = """
            SELECT
                s.service_name,
                COUNT(*)::integer AS booking_count
            FROM appointment_services aps

            JOIN services s
                ON s.service_id = aps.service_id

            JOIN appointments a
                ON a.appointment_id = aps.appointment_id

            WHERE a.status <> 'cancelled'
              AND a.start_time >= @date_from
              AND a.start_time < @date_to

            GROUP BY s.service_id, s.service_name

            ORDER BY
                booking_count DESC,
                s.service_name

            LIMIT 5;
            """;

        await using (var command = CreateCommand(
            servicesSql,
            connection,
            transaction,
            startDate,
            endExclusive))
        {
            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                snapshot.PopularServices.Add(
                    new AnalyticsRanking
                    {
                        Name = reader.GetString(0),
                        Count = reader.GetInt32(1)
                    }
                );
            }
        }

        // 3. ВИКОНАНІ ВІДВІДУВАННЯ МАЙСТРІВ
        const string mastersSql = """
            SELECT
                m.last_name || ' ' || m.first_name
                    AS master_name,

                COUNT(a.appointment_id)::integer
                    AS completed_count

            FROM masters m

            LEFT JOIN appointments a
                ON a.master_id = m.master_id
               AND a.status = 'completed'
               AND a.start_time >= @date_from
               AND a.start_time < @date_to

            GROUP BY
                m.master_id,
                m.last_name,
                m.first_name

            ORDER BY
                completed_count DESC,
                master_name

            LIMIT 5;
            """;

        await using (var command = CreateCommand(
            mastersSql,
            connection,
            transaction,
            startDate,
            endExclusive))
        {
            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                snapshot.MasterStatistics.Add(
                    new AnalyticsRanking
                    {
                        Name = reader.GetString(0),
                        Count = reader.GetInt32(1)
                    }
                );
            }
        }

        // 4. ПОМІСЯЧНА ДИНАМІКА НАДХОДЖЕНЬ
        // Навіть місяці без платежів будуть показані.
        const string monthlySql = """
            SELECT
                months.month_start::date,

                COALESCE(SUM(p.amount), 0) AS revenue

            FROM generate_series(
                date_trunc('month', @date_from),
                date_trunc(
                    'month',
                    @date_to - INTERVAL '1 microsecond'
                ),
                INTERVAL '1 month'
            ) AS months(month_start)

            LEFT JOIN payments p
                ON p.payment_date >= months.month_start
               AND p.payment_date <
                   months.month_start + INTERVAL '1 month'
               AND p.payment_date >= @date_from
               AND p.payment_date < @date_to

            GROUP BY months.month_start
            ORDER BY months.month_start;
            """;

        var ukrainianCulture = new CultureInfo("uk-UA");

        await using (var command = CreateCommand(
            monthlySql,
            connection,
            transaction,
            startDate,
            endExclusive))
        {
            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                DateTime month = reader.GetDateTime(0);

                snapshot.MonthlyRevenue.Add(
                    new AnalyticsMonth
                    {
                        MonthName = month.ToString(
                            "MMMM yyyy",
                            ukrainianCulture
                        ),

                        Revenue = reader.GetDecimal(1)
                    }
                );
            }
        }

        await transaction.CommitAsync();

        // 5. ВІДСОТКИ ДЛЯ ГРАФІКІВ
        SetRankingPercentages(snapshot.PopularServices);
        SetRankingPercentages(snapshot.MasterStatistics);

        decimal maxRevenue = 0;

        foreach (var month in snapshot.MonthlyRevenue)
        {
            if (month.Revenue > maxRevenue)
                maxRevenue = month.Revenue;
        }

        foreach (var month in snapshot.MonthlyRevenue)
        {
            month.Percentage = maxRevenue > 0
                ? (double)(month.Revenue / maxRevenue * 100)
                : 0;
        }

        return snapshot;
    }

    // Додаємо однакові параметри в усі запити.
    private static NpgsqlCommand CreateCommand(
        string sql,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        DateTime from,
        DateTime to)
    {
        var command = new NpgsqlCommand(
            sql,
            connection,
            transaction
        );

        command.Parameters.Add(new NpgsqlParameter(
            "date_from",
            NpgsqlDbType.Timestamp)
        {
            Value = DateTime.SpecifyKind(
                from,
                DateTimeKind.Unspecified
            )
        });

        command.Parameters.Add(new NpgsqlParameter(
            "date_to",
            NpgsqlDbType.Timestamp)
        {
            Value = DateTime.SpecifyKind(
                to,
                DateTimeKind.Unspecified
            )
        });

        return command;
    }

    private static void SetRankingPercentages(
        List<AnalyticsRanking> items)
    {
        int max = 0;

        foreach (var item in items)
        {
            if (item.Count > max)
                max = item.Count;
        }

        foreach (var item in items)
        {
            item.Percentage = max > 0
                ? (double)item.Count / max * 100
                : 0;
        }
    }
}
