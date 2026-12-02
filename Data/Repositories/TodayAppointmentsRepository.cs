
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class TodayAppointmentItem
{
    public int AppointmentId { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    public string ClientName { get; set; } = "";
    public string MasterName { get; set; } = "";
    public string ServiceNames { get; set; } = "";
    public string Status { get; set; } = "";

    public string DisplayTime =>
        $"{StartTime:HH:mm}–{EndTime:HH:mm}";

    public string DisplayStatus => Status switch
    {
        "planned" => "Заплановано",
        "completed" => "Виконано",
        "cancelled" => "Скасовано",
        _ => Status
    };

    public string DisplayAppointmentNumber =>
        $"№{AppointmentId}";

    public string DisplayServices =>
        string.IsNullOrWhiteSpace(ServiceNames)
            ? "Послуги не вказані"
            : ServiceNames;
}

public class TodayAppointmentsRepository
{
    public async Task<List<TodayAppointmentItem>>
        GetTodayAsync()
    {
        var result = new List<TodayAppointmentItem>();

        const string sql = """
            SELECT
                a.appointment_id,
                a.start_time,
                a.end_time,

                c.last_name || ' ' || c.first_name
                    AS client_name,

                m.last_name || ' ' || m.first_name
                    AS master_name,

                COALESCE(
                    STRING_AGG(
                        s.service_name,
                        ', ' ORDER BY s.service_name
                    ),
                    ''
                ) AS service_names,

                a.status

            FROM appointments a

            JOIN clients c
                ON c.client_id = a.client_id

            JOIN masters m
                ON m.master_id = a.master_id

            LEFT JOIN appointment_services aps
                ON aps.appointment_id = a.appointment_id

            LEFT JOIN services s
                ON s.service_id = aps.service_id

            WHERE a.start_time >= @today
              AND a.start_time < @tomorrow
              AND a.status <> 'cancelled'

            GROUP BY
                a.appointment_id,
                a.start_time,
                a.end_time,
                c.client_id,
                c.last_name,
                c.first_name,
                m.master_id,
                m.last_name,
                m.first_name,
                a.status

            ORDER BY
                a.start_time,
                a.appointment_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        DateTime today = DateTime.Today;

        command.Parameters.Add(new NpgsqlParameter(
            "today",
            NpgsqlDbType.Timestamp)
        {
            Value = DateTime.SpecifyKind(
                today,
                DateTimeKind.Unspecified
            )
        });

        command.Parameters.Add(new NpgsqlParameter(
            "tomorrow",
            NpgsqlDbType.Timestamp)
        {
            Value = DateTime.SpecifyKind(
                today.AddDays(1),
                DateTimeKind.Unspecified
            )
        });

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            result.Add(new TodayAppointmentItem
            {
                AppointmentId = reader.GetInt32(0),
                StartTime = reader.GetDateTime(1),
                EndTime = reader.GetDateTime(2),
                ClientName = reader.GetString(3),
                MasterName = reader.GetString(4),
                ServiceNames = reader.GetString(5),
                Status = reader.GetString(6)
            });
        }

        return result;
    }
}
