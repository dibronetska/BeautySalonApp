
using System;
using System.Threading.Tasks;
using Npgsql;

namespace BeautySalonApp.Data;

public static class DatabaseConnection
{
    private static readonly string ConnectionString =
        "Host=localhost;" +
        "Port=5432;" +
        "Database=beauty_salon_db;" +
        "Username=icentr;" +
        "Timeout=5;";

    private static readonly NpgsqlDataSource DataSource =
        NpgsqlDataSource.Create(ConnectionString);

    public static async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        return await DataSource.OpenConnectionAsync();
    }

    public static async Task<int> GetClientCountAsync()
    {
        const string sql = "SELECT COUNT(*) FROM clients;";

        await using var command =
            DataSource.CreateCommand(sql);

        object? result = await command.ExecuteScalarAsync();

        return Convert.ToInt32(result);
    }
}
