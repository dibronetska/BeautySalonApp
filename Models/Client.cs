
using System;

namespace BeautySalonApp.Models;

public class Client
{
    public int ClientId { get; set; }

    public string FirstName { get; set; } = "";

    public string LastName { get; set; } = "";

    public string Phone { get; set; } = "";

    public string? Email { get; set; }

    public DateTime CreatedAt { get; set; }

    public string FullName => $"{LastName} {FirstName}";

    public string DisplayEmail =>
        string.IsNullOrWhiteSpace(Email) ? "—" : Email;

    public string DisplayCreatedAt =>
        CreatedAt.ToString("dd.MM.yyyy");
}
