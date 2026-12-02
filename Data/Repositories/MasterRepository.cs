
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeautySalonApp.Models;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class MasterRepository
{
    public async Task<List<Master>> GetAllAsync()
    {
        var masters = new List<Master>();

        const string sql = """
            SELECT
                master_id,
                first_name,
                last_name,
                specialization,
                phone,
                is_active
            FROM masters
            ORDER BY
                last_name,
                first_name,
                master_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            masters.Add(new Master
            {
                MasterId = reader.GetInt32(0),
                FirstName = reader.GetString(1),
                LastName = reader.GetString(2),
                Specialization = reader.GetString(3),
                Phone = reader.IsDBNull(4)
                    ? null
                    : reader.GetString(4),
                IsActive = reader.GetBoolean(5)
            });
        }

        return masters;
    }

    public async Task<int> AddAsync(
        string firstName,
        string lastName,
        string specialization,
        string? phone)
    {
        const string sql = """
            INSERT INTO masters
                (
                    first_name,
                    last_name,
                    specialization,
                    phone,
                    is_active
                )
            VALUES ($1, $2, $3, $4, TRUE)
            RETURNING master_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = firstName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = lastName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = specialization
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = (object?)phone ?? DBNull.Value
        });

        object? result = await command.ExecuteScalarAsync();

        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(
        int masterId,
        string firstName,
        string lastName,
        string specialization,
        string? phone)
    {
        const string sql = """
            UPDATE masters
            SET
                first_name = $1,
                last_name = $2,
                specialization = $3,
                phone = $4
            WHERE master_id = $5;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = firstName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = lastName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = specialization
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = (object?)phone ?? DBNull.Value
        });

        command.Parameters.AddWithValue(masterId);

        int affectedRows = await command.ExecuteNonQueryAsync();

        return affectedRows == 1;
    }

    public async Task<bool> HasAppointmentsAsync(int masterId)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM appointments
                WHERE master_id = $1
            );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(masterId);

        object? result = await command.ExecuteScalarAsync();

        return result is bool exists && exists;
    }

    public async Task<bool> DeleteAsync(int masterId)
    {
        const string sql = """
            DELETE FROM masters
            WHERE master_id = $1
              AND NOT EXISTS (
                  SELECT 1
                  FROM appointments
                  WHERE master_id = $1
              );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(masterId);

        int affectedRows = await command.ExecuteNonQueryAsync();

        return affectedRows == 1;
    }
}
