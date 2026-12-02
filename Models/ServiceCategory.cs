
namespace BeautySalonApp.Models;

public class ServiceCategory
{
    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = "";

    public string? Description { get; set; }

    public string DisplayDescription =>
        string.IsNullOrWhiteSpace(Description)
            ? "Опис відсутній"
            : Description;
}
