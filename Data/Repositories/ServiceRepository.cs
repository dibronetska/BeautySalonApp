
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeautySalonApp.Models;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class ServiceRepository
{
    // ОТРИМАННЯ КАТЕГОРІЙ
    public async Task<List<ServiceCategory>> GetCategoriesAsync()
    {
        var categories = new List<ServiceCategory>();

        const string sql = """
            SELECT category_id, category_name, description
            FROM categories
            ORDER BY category_name, category_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            categories.Add(new ServiceCategory
            {
                CategoryId = reader.GetInt32(0),
                CategoryName = reader.GetString(1),
                Description = reader.IsDBNull(2)
                    ? null
                    : reader.GetString(2)
            });
        }

        return categories;
    }

    // ОТРИМАННЯ ПОСЛУГ
    public async Task<List<SalonService>> GetServicesAsync()
    {
        var services = new List<SalonService>();

        const string sql = """
            SELECT
                s.service_id,
                s.category_id,
                c.category_name,
                s.service_name,
                s.price,
                s.duration_minutes
            FROM services s
            JOIN categories c
                ON c.category_id = s.category_id
            ORDER BY c.category_name, s.service_name, s.service_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            services.Add(new SalonService
            {
                ServiceId = reader.GetInt32(0),
                CategoryId = reader.GetInt32(1),
                CategoryName = reader.GetString(2),
                ServiceName = reader.GetString(3),
                Price = reader.GetDecimal(4),
                DurationMinutes = reader.GetInt32(5)
            });
        }

        return services;
    }

    // ДОДАВАННЯ КАТЕГОРІЇ
    public async Task<int> AddCategoryAsync(
        string categoryName,
        string? description)
    {
        const string sql = """
            INSERT INTO categories (category_name, description)
            VALUES ($1, $2)
            RETURNING category_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = categoryName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Text,
            Value = (object?)description ?? DBNull.Value
        });

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    // РЕДАГУВАННЯ КАТЕГОРІЇ
    public async Task<bool> UpdateCategoryAsync(
        int categoryId,
        string categoryName,
        string? description)
    {
        const string sql = """
            UPDATE categories
            SET category_name = $1, description = $2
            WHERE category_id = $3;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = categoryName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Text,
            Value = (object?)description ?? DBNull.Value
        });

        command.Parameters.AddWithValue(categoryId);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    // ПЕРЕВІРКА ПОВ'ЯЗАНИХ ПОСЛУГ
    public async Task<bool> HasServicesAsync(int categoryId)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM services
                WHERE category_id = $1
            );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue(categoryId);

        return await command.ExecuteScalarAsync() is true;
    }

    // ВИДАЛЕННЯ КАТЕГОРІЇ
    public async Task<bool> DeleteCategoryAsync(int categoryId)
    {
        const string sql = """
            DELETE FROM categories
            WHERE category_id = $1
              AND NOT EXISTS (
                  SELECT 1 FROM services
                  WHERE category_id = $1
              );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue(categoryId);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    // ДОДАВАННЯ ПОСЛУГИ
    public async Task<int> AddServiceAsync(
        int categoryId,
        string serviceName,
        decimal price,
        int durationMinutes)
    {
        const string sql = """
            INSERT INTO services
                (category_id, service_name, price, duration_minutes)
            VALUES ($1, $2, $3, $4)
            RETURNING service_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(categoryId);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = serviceName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Numeric,
            Value = price
        });

        command.Parameters.AddWithValue(durationMinutes);

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    // РЕДАГУВАННЯ ПОСЛУГИ
    public async Task<bool> UpdateServiceAsync(
        int serviceId,
        int categoryId,
        string serviceName,
        decimal price,
        int durationMinutes)
    {
        const string sql = """
            UPDATE services
            SET
                category_id = $1,
                service_name = $2,
                price = $3,
                duration_minutes = $4
            WHERE service_id = $5;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(categoryId);

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Varchar,
            Value = serviceName
        });

        command.Parameters.Add(new NpgsqlParameter
        {
            NpgsqlDbType = NpgsqlDbType.Numeric,
            Value = price
        });

        command.Parameters.AddWithValue(durationMinutes);
        command.Parameters.AddWithValue(serviceId);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    // ПЕРЕВІРКА ІСТОРІЇ ВІДВІДУВАНЬ
    public async Task<bool> IsServiceUsedAsync(int serviceId)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM appointment_services
                WHERE service_id = $1
            );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue(serviceId);

        return await command.ExecuteScalarAsync() is true;
    }

    // БЕЗПЕЧНЕ ВИДАЛЕННЯ ПОСЛУГИ
    public async Task<bool> DeleteServiceAsync(int serviceId)
    {
        const string sql = """
            DELETE FROM services
            WHERE service_id = $1
              AND NOT EXISTS (
                  SELECT 1
                  FROM appointment_services
                  WHERE service_id = $1
              );
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue(serviceId);

        return await command.ExecuteNonQueryAsync() == 1;
    }
}
