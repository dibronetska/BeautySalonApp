
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BeautySalonApp.Models;
using Npgsql;
using NpgsqlTypes;

namespace BeautySalonApp.Data.Repositories;

public class PaymentRepository
{
    // ІСТОРІЯ ПЛАТЕЖІВ
    public async Task<List<PaymentRecord>> GetAllAsync()
    {
        var payments = new List<PaymentRecord>();

        const string sql = """
            SELECT
                p.payment_id,
                p.appointment_id,
                c.last_name || ' ' || c.first_name,
                m.last_name || ' ' || m.first_name,
                p.payment_date,
                a.start_time,
                p.amount,
                p.payment_method
            FROM payments p
            JOIN appointments a
                ON a.appointment_id = p.appointment_id
            JOIN clients c
                ON c.client_id = a.client_id
            JOIN masters m
                ON m.master_id = a.master_id
            ORDER BY p.payment_date DESC, p.payment_id DESC;
            """;

        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var command =
            new NpgsqlCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            payments.Add(new PaymentRecord
            {
                PaymentId = reader.GetInt32(0),
                AppointmentId = reader.GetInt32(1),
                ClientName = reader.GetString(2),
                MasterName = reader.GetString(3),
                PaymentDate = reader.GetDateTime(4),
                AppointmentDate = reader.GetDateTime(5),
                Amount = reader.GetDecimal(6),
                PaymentMethod = reader.GetString(7)
            });
        }

        return payments;
    }

    // ЗАПИСИ, ЗА ЯКИМИ ЩЕ МОЖНА ВНЕСТИ ОПЛАТУ
    public async Task<List<PaymentAppointmentOption>>
        GetPayableAppointmentsAsync()
    {
        var result = new List<PaymentAppointmentOption>();

        const string sql = """
            SELECT
                a.appointment_id,
                c.last_name || ' ' || c.first_name,
                c.phone,
                m.last_name || ' ' || m.first_name,
                a.start_time,
                COALESCE(s.total_price, 0),
                COALESCE(p.paid_amount, 0),
                COALESCE(s.service_names, '—')
            FROM appointments a
            JOIN clients c
                ON c.client_id = a.client_id
            JOIN masters m
                ON m.master_id = a.master_id
            LEFT JOIN LATERAL (
                SELECT
                    SUM(aps.price_at_booking) AS total_price,
                    string_agg(
                        sv.service_name,
                        ', ' ORDER BY sv.service_name
                    ) AS service_names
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
            WHERE a.status <> 'cancelled'
              AND COALESCE(s.total_price, 0)
                  > COALESCE(p.paid_amount, 0)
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
            result.Add(new PaymentAppointmentOption
            {
                AppointmentId = reader.GetInt32(0),
                ClientName = reader.GetString(1),
                ClientPhone = reader.GetString(2),
                MasterName = reader.GetString(3),
                StartTime = reader.GetDateTime(4),
                TotalPrice = reader.GetDecimal(5),
                PaidAmount = reader.GetDecimal(6),
                ServiceNames = reader.GetString(7)
            });
        }

        return result;
    }

    // ЗБЕРЕЖЕННЯ ПЛАТЕЖУ
    public async Task<int> AddAsync(
        int appointmentId,
        decimal amount,
        string paymentMethod)
    {
        await using var connection =
            await DatabaseConnection.OpenConnectionAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        // Блокуємо запис на час фінансової операції.
        const string appointmentSql = """
            SELECT status
            FROM appointments
            WHERE appointment_id = $1
            FOR UPDATE;
            """;

        string? status;

        await using (var command =
            new NpgsqlCommand(
                appointmentSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            status = await command.ExecuteScalarAsync() as string;
        }

        if (status is null)
        {
            throw new InvalidOperationException(
                "Відвідування не знайдено.");
        }

        if (status == "cancelled")
        {
            throw new InvalidOperationException(
                "Не можна оплатити скасоване відвідування.");
        }

        // Обчислюємо вартість запису.
        const string totalSql = """
            SELECT COALESCE(SUM(price_at_booking), 0)
            FROM appointment_services
            WHERE appointment_id = $1;
            """;

        decimal totalPrice;

        await using (var command =
            new NpgsqlCommand(totalSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            totalPrice = Convert.ToDecimal(
                await command.ExecuteScalarAsync()
            );
        }

        // Обчислюємо вже внесену оплату.
        const string paidSql = """
            SELECT COALESCE(SUM(amount), 0)
            FROM payments
            WHERE appointment_id = $1;
            """;

        decimal paidAmount;

        await using (var command =
            new NpgsqlCommand(paidSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            paidAmount = Convert.ToDecimal(
                await command.ExecuteScalarAsync()
            );
        }

        decimal remaining = totalPrice - paidAmount;

        if (amount <= 0)
        {
            throw new InvalidOperationException(
                "Сума платежу повинна бути більшою за нуль.");
        }

        if (amount > remaining)
        {
            throw new InvalidOperationException(
                $"Сума перевищує залишок до оплати " +
                $"({remaining:N2} грн).");
        }

        const string insertSql = """
            INSERT INTO payments (
                appointment_id,
                amount,
                payment_method
            )
            VALUES ($1, $2, $3)
            RETURNING payment_id;
            """;

        int paymentId;

        await using (var command =
            new NpgsqlCommand(
                insertSql, connection, transaction))
        {
            command.Parameters.AddWithValue(appointmentId);

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Numeric,
                Value = amount
            });

            command.Parameters.Add(new NpgsqlParameter
            {
                NpgsqlDbType = NpgsqlDbType.Varchar,
                Value = paymentMethod
            });

            paymentId = Convert.ToInt32(
                await command.ExecuteScalarAsync()
            );
        }

        await transaction.CommitAsync();

        return paymentId;
    }
}
