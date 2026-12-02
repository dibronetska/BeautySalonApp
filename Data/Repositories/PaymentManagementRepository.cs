
using System;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class PaymentManagementRepository
{
    public async Task UpdateAsync(
        int paymentId,
        decimal newAmount,
        string newPaymentMethod)
    {
        if (newAmount <= 0 || newAmount > 99999999.99m ||
            decimal.Round(newAmount, 2) != newAmount)
        {
            throw new InvalidOperationException(
                "Сума платежу повинна бути більшою за нуль " +
                "та містити не більше двох знаків після коми.");
        }

        if (newPaymentMethod is not ("cash" or "card"))
        {
            throw new InvalidOperationException(
                "Неправильний спосіб оплати.");
        }

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        // Знаходимо відвідування, до якого належить платіж.
        const string findSql = """
            SELECT appointment_id
            FROM payments
            WHERE payment_id = $1;
            """;

        int appointmentId;

        await using (var command =
            new NpgsqlCommand(findSql, connection, transaction))
        {
            command.Parameters.AddWithValue(paymentId);

            var result = await command.ExecuteScalarAsync();

            if (result is null)
            {
                throw new InvalidOperationException(
                    "Платіж уже видалено або його не існує.");
            }

            appointmentId = Convert.ToInt32(result);
        }

        // Блокуємо відвідування, щоб одночасні
        // фінансові операції не конфліктували.
        const string lockSql = """
            SELECT appointment_id
            FROM appointments
            WHERE appointment_id = $1
            FOR UPDATE;
            """;

        await using (var command =
            new NpgsqlCommand(lockSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            if (await command.ExecuteScalarAsync() is null)
            {
                throw new InvalidOperationException(
                    "Пов'язане відвідування не знайдено.");
            }
        }

        const string totalsSql = """
            SELECT
                COALESCE((
                    SELECT SUM(price_at_booking)
                    FROM appointment_services
                    WHERE appointment_id = $1
                ), 0),
                COALESCE((
                    SELECT SUM(amount)
                    FROM payments
                    WHERE appointment_id = $1
                      AND payment_id <> $2
                ), 0);
            """;

        decimal totalPrice;
        decimal otherPayments;

        await using (var command =
            new NpgsqlCommand(totalsSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);
            command.Parameters.AddWithValue(paymentId);

            await using var reader =
                await command.ExecuteReaderAsync();

            await reader.ReadAsync();

            totalPrice = reader.GetDecimal(0);
            otherPayments = reader.GetDecimal(1);
        }

        decimal available = totalPrice - otherPayments;

        if (newAmount > available)
        {
            throw new InvalidOperationException(
                $"Сума цього платежу не може перевищувати " +
                $"{available:N2} грн з урахуванням інших оплат.");
        }

        const string updateSql = """
            UPDATE payments
            SET
                amount = $1,
                payment_method = $2
            WHERE payment_id = $3
              AND appointment_id = $4;
            """;

        await using (var command =
            new NpgsqlCommand(updateSql, connection, transaction))
        {
            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Numeric,
                Value = newAmount
            });

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Varchar,
                Value = newPaymentMethod
            });

            command.Parameters.AddWithValue(paymentId);
            command.Parameters.AddWithValue(appointmentId);

            int updated = await command.ExecuteNonQueryAsync();

            if (updated != 1)
            {
                throw new InvalidOperationException(
                    "Не вдалося оновити платіж.");
            }
        }

        await transaction.CommitAsync();
    }

    public async Task DeleteAsync(int paymentId)
    {
        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        // Знаходимо відвідування.
        const string findSql = """
            SELECT appointment_id
            FROM payments
            WHERE payment_id = $1;
            """;

        int appointmentId;

        await using (var command =
            new NpgsqlCommand(findSql, connection, transaction))
        {
            command.Parameters.AddWithValue(paymentId);

            var result = await command.ExecuteScalarAsync();

            if (result is null)
            {
                throw new InvalidOperationException(
                    "Платіж уже видалено або його не існує.");
            }

            appointmentId = Convert.ToInt32(result);
        }

        // Блокуємо відвідування, узгоджуючи видалення
        // з іншими операціями над його оплатами.
        const string lockSql = """
            SELECT appointment_id
            FROM appointments
            WHERE appointment_id = $1
            FOR UPDATE;
            """;

        await using (var command =
            new NpgsqlCommand(lockSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            if (await command.ExecuteScalarAsync() is null)
            {
                throw new InvalidOperationException(
                    "Пов'язане відвідування не знайдено.");
            }
        }

        const string deleteSql = """
            DELETE FROM payments
            WHERE payment_id = $1
              AND appointment_id = $2;
            """;

        await using (var command =
            new NpgsqlCommand(deleteSql, connection, transaction))
        {
            command.Parameters.AddWithValue(paymentId);
            command.Parameters.AddWithValue(appointmentId);

            int deleted = await command.ExecuteNonQueryAsync();

            if (deleted != 1)
            {
                throw new InvalidOperationException(
                    "Платіж більше не існує.");
            }
        }

        await transaction.CommitAsync();
    }
}
