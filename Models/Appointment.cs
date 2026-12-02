
using System;

namespace BeautySalonApp.Models;

public class Appointment
{
    public int AppointmentId { get; set; }

    public int ClientId { get; set; }

    public int MasterId { get; set; }

    public string ClientName { get; set; } = "";

    public string MasterName { get; set; } = "";

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public string Status { get; set; } = "";

    public string? Notes { get; set; }

    public string ServiceNames { get; set; } = "";

    public decimal TotalPrice { get; set; }

    // Фактично отримана сума за відвідування.
    public decimal PaidAmount { get; set; }

    public decimal RemainingAmount =>
        Math.Max(0, TotalPrice - PaidAmount);

    public string DisplayDate =>
        StartTime.ToString("dd.MM.yyyy");

    public string DisplayTime =>
        $"{StartTime:HH:mm}–{EndTime:HH:mm}";

    public string DisplayStatus => Status switch
    {
        "planned" => "Заплановано",
        "completed" => "Виконано",
        "cancelled" => "Скасовано",
        _ => Status
    };

    public string DisplayTotalPrice =>
        $"{TotalPrice:N2} грн";

    public string DisplayPaymentStatus
    {
        get
        {
            if (TotalPrice <= 0)
                return "–";

            if (PaidAmount <= 0)
                return "Не оплачено";

            if (PaidAmount < TotalPrice)
                return "Частково оплачено";

            return "Повністю оплачено";
        }
    }

    public string DisplayPaymentDetails =>
        $"Сплачено: {PaidAmount:N2} грн\n" +
        $"Залишок: {RemainingAmount:N2} грн";
}
