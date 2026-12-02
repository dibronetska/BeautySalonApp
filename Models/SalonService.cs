
namespace BeautySalonApp.Models;

public class SalonService
{
    public int ServiceId { get; set; }

    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = "";

    public string ServiceName { get; set; } = "";

    public decimal Price { get; set; }

    public int DurationMinutes { get; set; }

    public string DisplayPrice =>
        $"{Price:N2} грн";

    public string DisplayDuration =>
        $"{DurationMinutes} хв";
}