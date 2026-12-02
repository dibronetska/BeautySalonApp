
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Input;
using BeautySalonApp.Data.Repositories;
using BeautySalonApp.Models;
using Npgsql;

namespace BeautySalonApp.ViewModels;

public class ClientsViewModel : INotifyPropertyChanged
{
    private readonly ClientRepository _repository = new();

    private string _statusMessage = "Завантаження клієнтів...";
    private string _searchText = "";
    private bool _isLoading;

    public event PropertyChangedEventHandler? PropertyChanged;

    // Повний список клієнтів із PostgreSQL
    public ObservableCollection<Client> Clients { get; } = new();

    // Список, який відображається в таблиці
    public ObservableCollection<Client> FilteredClients { get; } = new();

    public ICommand RefreshCommand { get; }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            _statusMessage = value;
            OnPropertyChanged(nameof(StatusMessage));
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            _isLoading = value;
            OnPropertyChanged(nameof(IsLoading));
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
                return;

            _searchText = value ?? "";
            OnPropertyChanged(nameof(SearchText));

            ApplyFilter();
        }
    }

    public ClientsViewModel()
    {
        RefreshCommand = new RelayCommand(
            _ => _ = LoadClientsAsync()
        );

        _ = LoadClientsAsync();
    }

    public async Task LoadClientsAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        StatusMessage = "Завантаження клієнтів...";

        try
        {
            var clients = await _repository.GetAllAsync();

            Clients.Clear();

            foreach (var client in clients)
            {
                Clients.Add(client);
            }

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Не вдалося завантажити клієнтів: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilter()
    {
        FilteredClients.Clear();

        string search = SearchText.Trim();

        var result = Clients.Where(client =>
            string.IsNullOrEmpty(search)
            || client.FirstName.Contains(
                search, StringComparison.OrdinalIgnoreCase)
            || client.LastName.Contains(
                search, StringComparison.OrdinalIgnoreCase)
            || client.Phone.Contains(
                search, StringComparison.OrdinalIgnoreCase)
            || client.FullName.Contains(
                search, StringComparison.OrdinalIgnoreCase)
            || ($"{client.FirstName} {client.LastName}").Contains(
                search, StringComparison.OrdinalIgnoreCase)
        );

        foreach (var client in result)
        {
            FilteredClients.Add(client);
        }

        if (Clients.Count == 0)
        {
            StatusMessage = "У базі даних поки немає клієнтів.";
        }
        else if (string.IsNullOrEmpty(search))
        {
            StatusMessage = $"Завантажено клієнтів: {Clients.Count}";
        }
        else if (FilteredClients.Count == 0)
        {
            StatusMessage = "За вашим запитом клієнтів не знайдено.";
        }
        else
        {
            StatusMessage =
                $"Знайдено клієнтів: {FilteredClients.Count} із {Clients.Count}";
        }
    }

    private static (
        bool Valid,
        string FirstName,
        string LastName,
        string Phone,
        string? Email,
        string Error
    ) ValidateClient(
        string? firstName,
        string? lastName,
        string? phone,
        string? email)
    {
        firstName = firstName?.Trim() ?? "";
        lastName = lastName?.Trim() ?? "";
        phone = phone?.Trim() ?? "";

        email = string.IsNullOrWhiteSpace(email)
            ? null
            : email.Trim();

        string error = "";

        if (firstName.Length == 0 || lastName.Length == 0)
        {
            error = "Введіть ім'я та прізвище клієнта.";
        }
        else if (firstName.Length > 50 || lastName.Length > 50)
        {
            error =
                "Ім'я та прізвище не можуть перевищувати 50 символів.";
        }
        else if (!Regex.IsMatch(
            phone, @"^\+[1-9][0-9]{7,14}$"))
        {
            error =
                "Телефон має бути у міжнародному форматі, наприклад +380671234567.";
        }
        else if (email is not null &&
            (email.Length > 100 ||
             !Regex.IsMatch(
                email,
                @"^[^\s@]+@[^\s@]+\.[^\s@]+$")))
        {
            error = "Введіть коректну адресу електронної пошти.";
        }

        return (
            error.Length == 0,
            firstName,
            lastName,
            phone,
            email,
            error
        );
    }

    public async Task<(bool Success, string Message)> AddClientAsync(
        string? firstName,
        string? lastName,
        string? phone,
        string? email)
    {
        var data = ValidateClient(
            firstName, lastName, phone, email);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            int id = await _repository.AddAsync(
                data.FirstName,
                data.LastName,
                data.Phone,
                data.Email
            );

            return (true, $"Клієнта №{id} успішно додано.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return (false,
                "Такий номер телефону вже зареєстрований.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23514" || ex.SqlState == "22001")
        {
            return (false,
                "Дані не відповідають обмеженням бази.");
        }
        catch (Exception ex)
        {
            return (false, $"Помилка додавання: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> UpdateClientAsync(
        int clientId,
        string? firstName,
        string? lastName,
        string? phone,
        string? email)
    {
        var data = ValidateClient(
            firstName, lastName, phone, email);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            bool updated = await _repository.UpdateAsync(
                clientId,
                data.FirstName,
                data.LastName,
                data.Phone,
                data.Email
            );

            if (!updated)
            {
                return (false,
                    "Клієнта не знайдено в базі даних.");
            }

            return (true, "Дані клієнта успішно оновлено.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return (false,
                "Такий номер телефону вже використовується іншим клієнтом.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23514" || ex.SqlState == "22001")
        {
            return (false,
                "Дані не відповідають обмеженням бази.");
        }
        catch (Exception ex)
        {
            return (false, $"Помилка редагування: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> DeleteClientAsync(
        int clientId)
    {
        try
        {
            if (await _repository.HasAppointmentsAsync(clientId))
            {
                return (false,
                    "Клієнта неможливо видалити, оскільки він має історію відвідувань.");
            }

            bool deleted = await _repository.DeleteAsync(clientId);

            if (!deleted)
            {
                return (false,
                    "Клієнта не видалено. Можливо, він має пов'язані записи або вже був видалений.");
            }

            return (true, "Клієнта успішно видалено.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            return (false,
                "Клієнта неможливо видалити через наявність пов'язаних записів.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Помилка видалення: {ex.Message}");
        }
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName)
        );
    }
}
