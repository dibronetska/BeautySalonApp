
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BeautySalonApp.Models;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public sealed record BookedServiceRequest(
    int ServiceId,
    int MasterId,
    DateTime StartTime
);

public class AppointmentRepository
{
    private sealed record BookedService(
        int ServiceId,
        int MasterId,
        DateTime Start,
        DateTime End,
        decimal Price,
        int Duration
    );

    private sealed class BookingGroup
    {
        public int MasterId { get; init; }
        public DateTime Start { get; init; }
        public DateTime End { get; set; }

        public List<BookedService> Services { get; } = new();
    }

    public async Task<List<Appointment>> GetAllAsync()
    {
        var appointments = new List<Appointment>();

        const string sql = """
            SELECT
                a.appointment_id,
                a.client_id,
                a.master_id,
                c.last_name || ' ' || c.first_name,
                m.last_name || ' ' || m.first_name,
                a.start_time,
                a.end_time,
                a.status,
                a.notes,
                COALESCE(s.service_names, '—'),
                COALESCE(s.total_price, 0)
            FROM appointments a
            JOIN clients c ON c.client_id = a.client_id
            JOIN masters m ON m.master_id = a.master_id
            LEFT JOIN LATERAL (
                SELECT
                    string_agg(
                        sv.service_name,
                        ', ' ORDER BY sv.service_name
                    ) AS service_names,
                    SUM(aps.price_at_booking) AS total_price
                FROM appointment_services aps
                JOIN services sv
                    ON sv.service_id = aps.service_id
                WHERE aps.appointment_id = a.appointment_id
            ) s ON TRUE
            ORDER BY a.start_time DESC, a.appointment_id DESC;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            appointments.Add(new Appointment
            {
                AppointmentId = reader.GetInt32(0),
                ClientId = reader.GetInt32(1),
                MasterId = reader.GetInt32(2),
                ClientName = reader.GetString(3),
                MasterName = reader.GetString(4),
                StartTime = reader.GetDateTime(5),
                EndTime = reader.GetDateTime(6),
                Status = reader.GetString(7),
                Notes = reader.IsDBNull(8)
                    ? null
                    : reader.GetString(8),
                ServiceNames = reader.GetString(9),
                TotalPrice = reader.GetDecimal(10)
            });
        }

        return appointments;
    }

    public async Task<List<int>> AddBatchAsync(
        int clientId,
        IReadOnlyList<BookedServiceRequest> requests,
        string? notes)
    {
        if (requests.Count == 0)
        {
            throw new InvalidOperationException(
                "Додайте хоча б одну послугу.");
        }

        if (requests.Any(r =>
            r.ServiceId <= 0 || r.MasterId <= 0))
        {
            throw new InvalidOperationException(
                "Для кожної послуги виберіть майстра.");
        }

        var serviceIds = requests
            .Select(r => r.ServiceId)
            .Distinct()
            .ToArray();

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        // Серіалізуємо створення записів одного клієнта
        // через цей застосунок.
        const string lockSql = """
            SELECT pg_advisory_xact_lock(7421, $1);
            """;

        await using (var lockCommand =
            new NpgsqlCommand(lockSql, connection, transaction))
        {
            lockCommand.Parameters.AddWithValue(clientId);
            await lockCommand.ExecuteNonQueryAsync();
        }

        // Отримуємо актуальні ціни й тривалість із БД.
        const string servicesSql = """
            SELECT service_id, price, duration_minutes
            FROM services
            WHERE service_id = ANY($1)
            ORDER BY service_id
            FOR SHARE;
            """;

        var serviceInfo =
            new Dictionary<int, (decimal Price, int Duration)>();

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
                serviceInfo.Add(
                    reader.GetInt32(0),
                    (reader.GetDecimal(1), reader.GetInt32(2))
                );
            }
        }

        if (serviceInfo.Count != serviceIds.Length)
        {
            throw new InvalidOperationException(
                "Одна з вибраних послуг більше не існує.");
        }

        var booked = new List<BookedService>();

        foreach (var request in requests)
        {
            var info = serviceInfo[request.ServiceId];

            if (info.Duration <= 0)
            {
                throw new InvalidOperationException(
                    "Послуга має некоректну тривалість.");
            }

            DateTime end;

            try
            {
                end = request.StartTime.AddMinutes(info.Duration);
            }
            catch (ArgumentOutOfRangeException)
            {
                throw new InvalidOperationException(
                    "Некоректна дата завершення процедури.");
            }

            if (end.Date != request.StartTime.Date)
            {
                throw new InvalidOperationException(
                    "Процедура має завершитися того самого дня.");
            }

            booked.Add(new BookedService(
                request.ServiceId,
                request.MasterId,
                request.StartTime,
                end,
                info.Price,
                info.Duration
            ));
        }

        booked = booked
            .OrderBy(s => s.Start)
            .ThenBy(s => s.MasterId)
            .ToList();

        // Один клієнт не може фізично бути
        // на двох процедурах одночасно.
        for (int i = 1; i < booked.Count; i++)
        {
            if (booked[i].Start < booked[i - 1].End)
            {
                throw new InvalidOperationException(
                    "Час послуг одного клієнта перетинається. " +
                    "Змініть час початку процедур.");
            }
        }

        // Послідовні процедури того самого майстра
        // об'єднуються в один запис.
        var groups = new List<BookingGroup>();

        foreach (var service in booked)
        {
            BookingGroup? previous = groups.LastOrDefault();

            bool canMerge =
                previous is not null &&
                previous.MasterId == service.MasterId &&
                previous.End == service.Start &&
                previous.Services.All(
                    s => s.ServiceId != service.ServiceId
                );

            if (canMerge && previous is not null)
            {
                previous.Services.Add(service);
                previous.End = service.End;
            }
            else
            {
                var group = new BookingGroup
                {
                    MasterId = service.MasterId,
                    Start = service.Start,
                    End = service.End
                };

                group.Services.Add(service);
                groups.Add(group);
            }
        }

        const string conflictSql = """
            SELECT EXISTS (
                SELECT 1
                FROM appointments
                WHERE client_id = $1
                  AND status <> 'cancelled'
                  AND start_time < $3
                  AND end_time > $2
            );
            """;

        const string insertAppointmentSql = """
            INSERT INTO appointments (
                client_id,
                master_id,
                start_time,
                end_time,
                status,
                notes
            )
            VALUES ($1, $2, $3, $4, 'planned', $5)
            RETURNING appointment_id;
            """;

        const string insertServiceSql = """
            INSERT INTO appointment_services (
                appointment_id,
                service_id,
                price_at_booking,
                duration_at_booking
            )
            VALUES ($1, $2, $3, $4);
            """;

        var createdIds = new List<int>();

        foreach (var group in groups)
        {
            // Перевіряємо вже наявні записи клієнта.
            await using (var checkCommand =
                new NpgsqlCommand(
                    conflictSql, connection, transaction))
            {
                checkCommand.Parameters.AddWithValue(clientId);

                checkCommand.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Timestamp,
                    Value = group.Start
                });

                checkCommand.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Timestamp,
                    Value = group.End
                });

                bool occupied =
                    await checkCommand.ExecuteScalarAsync() is true;

                if (occupied)
                {
                    throw new InvalidOperationException(
                        "Клієнт уже має інший запис на цей час.");
                }
            }

            int appointmentId;

            await using (var command =
                new NpgsqlCommand(
                    insertAppointmentSql, connection, transaction))
            {
                command.Parameters.AddWithValue(clientId);
                command.Parameters.AddWithValue(group.MasterId);

                command.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Timestamp,
                    Value = group.Start
                });

                command.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Timestamp,
                    Value = group.End
                });

                command.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Text,
                    Value = (object?)notes ?? DBNull.Value
                });

                appointmentId = Convert.ToInt32(
                    await command.ExecuteScalarAsync()
                );
            }

            foreach (var service in group.Services)
            {
                await using var command = new NpgsqlCommand(
                    insertServiceSql, connection, transaction);

                command.Parameters.AddWithValue(appointmentId);
                command.Parameters.AddWithValue(service.ServiceId);

                command.Parameters.Add(new NpgsqlParameter
                {
                    NpgsqlDbType = NpgsqlDbType.Numeric,
                    Value = service.Price
                });

                command.Parameters.AddWithValue(service.Duration);

                await command.ExecuteNonQueryAsync();
            }

            createdIds.Add(appointmentId);
        }

        await transaction.CommitAsync();
        return createdIds;
    }
}
