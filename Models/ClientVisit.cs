
using System;

namespace BeautySalonApp.Models;

public class ClientVisit
{
    public int AppointmentId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    public string MasterName { get; set; } = "";
    public string Services { get; set; } = "";
    public string Status { get; set; } = "";

    public decimal TotalPrice { get; set; }
    public decimal PaidAmount { get; set; }

    public decimal RemainingAmount =>
        TotalPrice - PaidAmount;

    public string DisplayDate =>
        StartTime.ToString("dd.MM.yyyy HH:mm");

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

    public string DisplayPaidAmount =>
        $"{PaidAmount:N2} грн";

    public string DisplayRemainingAmount =>
        $"{RemainingAmount:N2} грн";
}
