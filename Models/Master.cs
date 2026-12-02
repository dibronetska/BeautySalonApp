
namespace BeautySalonApp.Models;

public class Master
{
    public int MasterId { get; set; }

    public string FirstName { get; set; } = "";

    public string LastName { get; set; } = "";

    public string Specialization { get; set; } = "";

    public string? Phone { get; set; }

    public bool IsActive { get; set; }

    public string FullName =>
        $"{LastName} {FirstName}";

    public string DisplayPhone =>
        string.IsNullOrWhiteSpace(Phone)
            ? "—"
            : Phone;

    public string DisplayStatus =>
        IsActive ? "Активний" : "Неактивний";
}
