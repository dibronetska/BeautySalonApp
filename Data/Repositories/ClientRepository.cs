
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeautySalonApp.Models;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class ClientRepository
{
    public async Task<List<Client>> GetAllAsync()
    {
        var clients = new List<Client>();

        const string sql = """
            SELECT client_id, first_name, last_name,
                   phone, email, created_at
            FROM clients
            ORDER BY last_name, first_name, client_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            clients.Add(new Client
            {
                ClientId = reader.GetInt32(0),
                FirstName = reader.GetString(1),
                LastName = reader.GetString(2),
                Phone = reader.GetString(3),
                Email = reader.IsDBNull(4)
                    ? null
                    : reader.GetString(4),
                CreatedAt = reader.GetDateTime(5)
            });
        }

        return clients;
    }

    public async Task<int> AddAsync(
        string firstName,
        string lastName,
        string phone,
        string? email)
    {
        const string sql = """
            INSERT INTO clients
                (first_name, last_name, phone, email)
            VALUES ($1, $2, $3, $4)
            RETURNING client_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(firstName);
        command.Parameters.AddWithValue(lastName);
        command.Parameters.AddWithValue(phone);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = (object?)email ?? DBNull.Value
        });

        object? result = await command.ExecuteScalarAsync();

        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(
        int clientId,
        string firstName,
        string lastName,
        string phone,
        string? email)
    {
        const string sql = """
            UPDATE clients
            SET first_name = $1,
                last_name = $2,
                phone = $3,
                email = $4
            WHERE client_id = $5;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(firstName);
        command.Parameters.AddWithValue(lastName);
        command.Parameters.AddWithValue(phone);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = (object?)email ?? DBNull.Value
        });

        command.Parameters.AddWithValue(clientId);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task<bool> HasAppointmentsAsync(int clientId)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM appointments
                WHERE client_id = $1
            );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(clientId);

        object? result = await command.ExecuteScalarAsync();

        return result is bool exists && exists;
    }

    public async Task<bool> DeleteAsync(int clientId)
    {
        const string sql = """
            DELETE FROM clients
            WHERE client_id = $1
              AND NOT EXISTS (
                  SELECT 1 FROM appointments
                  WHERE client_id = $1
              );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(clientId);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task<List<ClientVisit>> GetHistoryAsync(
        int clientId)
    {
        var history = new List<ClientVisit>();

        const string sql = """
            SELECT
                a.appointment_id,
                a.start_time,
                a.end_time,
                m.first_name,
                m.last_name,
                a.status,
                COALESCE(s.service_names, '—'),
                COALESCE(s.total_price, 0),
                COALESCE(p.paid_amount, 0)
            FROM appointments a
            JOIN masters m
                ON m.master_id = a.master_id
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
            LEFT JOIN LATERAL (
                SELECT SUM(amount) AS paid_amount
                FROM payments
                WHERE appointment_id = a.appointment_id
            ) p ON TRUE
            WHERE a.client_id = $1
            ORDER BY a.start_time DESC, a.appointment_id DESC;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(clientId);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            history.Add(new ClientVisit
            {
                AppointmentId = reader.GetInt32(0),
                StartTime = reader.GetDateTime(1),
                EndTime = reader.GetDateTime(2),
                MasterName =
                    $"{reader.GetString(3)} {reader.GetString(4)}",
                Status = reader.GetString(5),
                Services = reader.GetString(6),
                TotalPrice = reader.GetDecimal(7),
                PaidAmount = reader.GetDecimal(8)
            });
        }

        return history;
    }

    // НОВЕ: ЗАГАЛЬНА ВАРТІСТЬ ВИКОНАНИХ ВІДВІДУВАНЬ
    public async Task<decimal> GetCompletedVisitsTotalAsync(
        int clientId)
    {
        const string sql = """
            SELECT COALESCE(
                SUM(aps.price_at_booking),
                0
            )
            FROM appointments a
            JOIN appointment_services aps
                ON aps.appointment_id = a.appointment_id
            WHERE a.client_id = $1
              AND a.status = 'completed';
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(clientId);

        object? result = await command.ExecuteScalarAsync();

        return Convert.ToDecimal(result);
    }
}
