
using System;
using System.Threading.Tasks;
using Npgsql;

namespace BeautySalonApp.Data.Repositories;

public class AppointmentManagementRepository
{
    public async Task<(bool Success, string Message)>
        CompleteAsync(int appointmentId)
    {
        return await ChangeStatusAsync(
            appointmentId,
            "completed"
        );
    }

    public async Task<(bool Success, string Message)>
        CancelAsync(int appointmentId)
    {
        return await ChangeStatusAsync(
            appointmentId,
            "cancelled"
        );
    }

    private async Task<(bool Success, string Message)>
        ChangeStatusAsync(
            int appointmentId,
            string newStatus)
    {
        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        const string selectSql = """
            SELECT status
            FROM appointments
            WHERE appointment_id = $1
            FOR UPDATE;
            """;

        string? currentStatus;

        await using (var command =
            new NpgsqlCommand(selectSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            currentStatus =
                await command.ExecuteScalarAsync() as string;
        }

        if (currentStatus is null)
        {
            return (false, "Запис не знайдено в базі даних.");
        }

        if (currentStatus != "planned")
        {
            return (
                false,
                "Змінювати статус можна лише у запланованих записів."
            );
        }

        if (newStatus == "cancelled")
        {
            const string paymentsSql = """
                SELECT EXISTS (
                    SELECT 1
                    FROM payments
                    WHERE appointment_id = $1
                );
                """;

            await using var paymentCommand =
                new NpgsqlCommand(
                    paymentsSql,
                    connection,
                    transaction
                );

            paymentCommand.Parameters.AddWithValue(appointmentId);

            bool hasPayments =
                await paymentCommand.ExecuteScalarAsync() is true;

            if (hasPayments)
            {
                return (
                    false,
                    "Запис уже має оплату. Скасування неможливе без процедури повернення коштів."
                );
            }
        }

        const string updateSql = """
            UPDATE appointments
            SET status = $1
            WHERE appointment_id = $2
              AND status = 'planned';
            """;

        await using (var command =
            new NpgsqlCommand(updateSql, connection, transaction))
        {
            command.Parameters.AddWithValue(newStatus);
            command.Parameters.AddWithValue(appointmentId);

            int changed = await command.ExecuteNonQueryAsync();

            if (changed != 1)
            {
                return (
                    false,
                    "Не вдалося змінити статус запису."
                );
            }
        }

        await transaction.CommitAsync();

        return (
            true,
            newStatus == "completed"
                ? "Запис позначено як виконаний."
                : "Запис успішно скасовано."
        );
    }

    public async Task<(bool Success, string Message)>
        DeleteAsync(int appointmentId)
    {
        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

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
            return (false, "Запис уже видалено або його не існує.");
        }

        if (status == "completed")
        {
            return (
                false,
                "Виконане відвідування не можна видалити, щоб зберегти історію роботи салону."
            );
        }

        const string paymentsSql = """
            SELECT EXISTS (
                SELECT 1
                FROM payments
                WHERE appointment_id = $1
            );
            """;

        await using (var paymentCommand =
            new NpgsqlCommand(
                paymentsSql,
                connection,
                transaction))
        {
            paymentCommand.Parameters.AddWithValue(appointmentId);

            bool hasPayments =
                await paymentCommand.ExecuteScalarAsync() is true;

            if (hasPayments)
            {
                return (
                    false,
                    "Запис має пов'язані платежі. Видалення заборонене."
                );
            }
        }

        // Спочатку видаляємо пов'язані послуги.
        const string deleteItemsSql = """
            DELETE FROM appointment_services
            WHERE appointment_id = $1;
            """;

        await using (var command =
            new NpgsqlCommand(
                deleteItemsSql,
                connection,
                transaction))
        {
            command.Parameters.AddWithValue(appointmentId);
            await command.ExecuteNonQueryAsync();
        }

        // Потім видаляємо сам запис.
        const string deleteAppointmentSql = """
            DELETE FROM appointments
            WHERE appointment_id = $1;
            """;

        await using (var command =
            new NpgsqlCommand(
                deleteAppointmentSql,
                connection,
                transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            int deleted = await command.ExecuteNonQueryAsync();

            if (deleted != 1)
            {
                return (
                    false,
                    "Не вдалося видалити запис."
                );
            }
        }

        await transaction.CommitAsync();

        return (true, "Запис успішно видалено.");
    }
}
