
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class AppointmentEditRepository
{
    public async Task<List<int>> GetServiceIdsAsync(
        int appointmentId)
    {
        var ids = new List<int>();

        const string sql = """
            SELECT service_id
            FROM appointment_services
            WHERE appointment_id = $1
            ORDER BY service_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(appointmentId);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            ids.Add(reader.GetInt32(0));
        }

        return ids;
    }

    public async Task UpdateAsync(
        int appointmentId,
        int clientId,
        int masterId,
        DateTime startTime,
        IReadOnlyList<int> selectedServiceIds,
        string? notes)
    {
        int[] serviceIds = selectedServiceIds
            .Distinct()
            .ToArray();

        if (serviceIds.Length == 0)
        {
            throw new InvalidOperationException(
                "Виберіть хоча б одну послугу.");
        }

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        // Блокуємо запис на час редагування.
        const string selectSql = """
            SELECT status
            FROM appointments
            WHERE appointment_id = $1
            FOR UPDATE;
            """;

        string? status;

        await using (var command =
            new NpgsqlCommand(selectSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            status = await command.ExecuteScalarAsync() as string;
        }

        if (status is null)
        {
            throw new InvalidOperationException(
                "Запис більше не існує.");
        }

        if (status != "planned")
        {
            throw new InvalidOperationException(
                "Редагувати можна лише заплановані записи.");
        }

        // Оплачені записи не змінюємо.
        const string paymentsSql = """
            SELECT EXISTS (
                SELECT 1
                FROM payments
                WHERE appointment_id = $1
            );
            """;

        await using (var command =
            new NpgsqlCommand(paymentsSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            if (await command.ExecuteScalarAsync() is true)
            {
                throw new InvalidOperationException(
                    "Запис уже має оплату. Редагування заборонене.");
            }
        }

        // Узгоджуємо зміни записів одного клієнта
        // з логікою їх створення.
        const string lockSql = """
            SELECT pg_advisory_xact_lock(7421, $1);
            """;

        await using (var command =
            new NpgsqlCommand(lockSql, connection, transaction))
        {
            command.Parameters.AddWithValue(clientId);
            await command.ExecuteNonQueryAsync();
        }

        // Зчитуємо актуальні ціни й тривалість.
        const string servicesSql = """
            SELECT service_id, price, duration_minutes
            FROM services
            WHERE service_id = ANY($1)
            ORDER BY service_id
            FOR SHARE;
            """;

        var services =
            new List<(int Id, decimal Price, int Duration)>();

        await using (var command =
            new NpgsqlCommand(servicesSql, connection, transaction))
        {
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType =
                    NpgsqlDbType.Array | NpgsqlDbType.Integer,
                Value = serviceIds
            });

            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                services.Add((
                    reader.GetInt32(0),
                    reader.GetDecimal(1),
                    reader.GetInt32(2)
                ));
            }
        }

        if (services.Count != serviceIds.Length)
        {
            throw new InvalidOperationException(
                "Одна з послуг більше не існує в базі.");
        }

        long totalMinutes =
            services.Sum(s => (long)s.Duration);

        if (totalMinutes <= 0 || totalMinutes > 1440)
        {
            throw new InvalidOperationException(
                "Некоректна загальна тривалість послуг.");
        }

        DateTime endTime =
            startTime.AddMinutes(totalMinutes);

        if (endTime.Date != startTime.Date)
        {
            throw new InvalidOperationException(
                "Відвідування має завершитися того самого дня.");
        }

        // Перевірка інших записів цього клієнта.
        const string conflictSql = """
            SELECT EXISTS (
                SELECT 1
                FROM appointments
                WHERE client_id = $1
                  AND appointment_id <> $2
                  AND status <> 'cancelled'
                  AND start_time < $4
                  AND end_time > $3
            );
            """;

        await using (var command =
            new NpgsqlCommand(conflictSql, connection, transaction))
        {
            command.Parameters.AddWithValue(clientId);
            command.Parameters.AddWithValue(appointmentId);

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Timestamp,
                Value = startTime
            });

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Timestamp,
                Value = endTime
            });

            if (await command.ExecuteScalarAsync() is true)
            {
                throw new InvalidOperationException(
                    "Клієнт уже має інше відвідування на цей час.");
            }
        }

        // Оновлюємо основний запис.
        // PostgreSQL додатково перевірить зайнятість майстра.
        const string updateSql = """
            UPDATE appointments
            SET
                client_id = $1,
                master_id = $2,
                start_time = $3,
                end_time = $4,
                notes = $5
            WHERE appointment_id = $6
              AND status = 'planned';
            """;

        await using (var command =
            new NpgsqlCommand(updateSql, connection, transaction))
        {
            command.Parameters.AddWithValue(clientId);
            command.Parameters.AddWithValue(masterId);

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Timestamp,
                Value = startTime
            });

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Timestamp,
                Value = endTime
            });

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Text,
                Value = (object?)notes ?? DBNull.Value
            });

            command.Parameters.AddWithValue(appointmentId);

            int affected = await command.ExecuteNonQueryAsync();

            if (affected != 1)
            {
                throw new InvalidOperationException(
                    "Не вдалося оновити запис.");
            }
        }

        // Замінюємо перелік послуг у межах тієї самої транзакції.
        const string deleteItemsSql = """
            DELETE FROM appointment_services
            WHERE appointment_id = $1;
            """;

        await using (var command =
            new NpgsqlCommand(
                deleteItemsSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);
            await command.ExecuteNonQueryAsync();
        }

        const string insertItemSql = """
            INSERT INTO appointment_services (
                appointment_id,
                service_id,
                price_at_booking,
                duration_at_booking
            )
            VALUES ($1, $2, $3, $4);
            """;

        foreach (var service in services)
        {
            await using var command =
                new NpgsqlCommand(
                    insertItemSql, connection, transaction);

            command.Parameters.AddWithValue(appointmentId);
            command.Parameters.AddWithValue(service.Id);

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Numeric,
                Value = service.Price
            });

            command.Parameters.AddWithValue(service.Duration);

            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }
}
