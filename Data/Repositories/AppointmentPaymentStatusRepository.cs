
using System.Collections.Generic;
using System.Threading.Tasks;
using Npgsql;

namespace BeautySalonApp.Data.Repositories;

public class AppointmentPaymentStatusRepository
{
    public async Task<
        Dictionary<int, (decimal TotalPrice, decimal PaidAmount)>>
        GetPaymentStatusesAsync()
    {
        var result = new Dictionary<
            int, (decimal TotalPrice, decimal PaidAmount)>();

        const string sql = """
            SELECT
                a.appointment_id,
                COALESCE(s.total_price, 0) AS total_price,
                COALESCE(p.paid_amount, 0) AS paid_amount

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

            ORDER BY a.appointment_id;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            int appointmentId = reader.GetInt32(0);
            decimal totalPrice = reader.GetDecimal(1);
            decimal paidAmount = reader.GetDecimal(2);

            result[appointmentId] = (
                totalPrice,
                paidAmount
            );
        }

        return result;
    }
}
