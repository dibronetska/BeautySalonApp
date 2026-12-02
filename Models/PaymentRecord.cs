
using System;

namespace BeautySalonApp.Models;

public class PaymentRecord
{
    public int PaymentId { get; set; }
    public int AppointmentId { get; set; }

    public string ClientName { get; set; } = "";
    public string MasterName { get; set; } = "";

    public DateTime PaymentDate { get; set; }
    public DateTime AppointmentDate { get; set; }

    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";

    public string DisplayPaymentDate =>
        PaymentDate.ToString("dd.MM.yyyy HH:mm");

    public string DisplayAppointmentDate =>
        AppointmentDate.ToString("dd.MM.yyyy HH:mm");

    public string DisplayAmount => $"{Amount:N2} грн";

    public string DisplayMethod => PaymentMethod switch
    {
        "cash" => "Готівка",
        "card" => "Картка",
        _ => PaymentMethod
    };
}

public class PaymentAppointmentOption
{
    public int AppointmentId { get; set; }
    public string ClientName { get; set; } = "";
    public string ClientPhone { get; set; } = "";
    public string MasterName { get; set; } = "";
    public string ServiceNames { get; set; } = "";

    public DateTime StartTime { get; set; }

    public decimal TotalPrice { get; set; }
    public decimal PaidAmount { get; set; }

    public decimal RemainingAmount =>
        Math.Max(0, TotalPrice - PaidAmount);

    public string DisplayTitle =>
        $"№{AppointmentId} — {ClientName}";

    public string DisplayDetails =>
        $"{StartTime:dd.MM.yyyy HH:mm} · {MasterName}";

    public string DisplayBalance =>
        $"Вартість: {TotalPrice:N2} грн\n" +
        $"Сплачено: {PaidAmount:N2} грн\n" +
        $"Залишок: {RemainingAmount:N2} грн";
}
