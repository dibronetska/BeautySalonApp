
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

public class MastersViewModel : INotifyPropertyChanged
{
    private readonly MasterRepository _repository = new();

    private string _searchText = "";
    private string _statusMessage = "Завантаження майстрів...";
    private bool _isLoading;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<Master> Masters { get; } = new();

    public ObservableCollection<Master> FilteredMasters { get; } = new();

    public ICommand RefreshCommand { get; }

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

    public MastersViewModel()
    {
        RefreshCommand = new RelayCommand(
            _ => _ = LoadMastersAsync()
        );

        _ = LoadMastersAsync();
    }

    public async Task LoadMastersAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        StatusMessage = "Завантаження майстрів...";

        try
        {
            var masters = await _repository.GetAllAsync();

            Masters.Clear();

            foreach (var master in masters)
            {
                Masters.Add(master);
            }

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Не вдалося завантажити майстрів: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilter()
    {
        FilteredMasters.Clear();

        string search = SearchText.Trim();

        var result = Masters.Where(master =>
            string.IsNullOrEmpty(search)
            || master.FirstName.Contains(
                search,
                StringComparison.OrdinalIgnoreCase)
            || master.LastName.Contains(
                search,
                StringComparison.OrdinalIgnoreCase)
            || master.FullName.Contains(
                search,
                StringComparison.OrdinalIgnoreCase)
            || ($"{master.FirstName} {master.LastName}").Contains(
                search,
                StringComparison.OrdinalIgnoreCase)
            || master.Specialization.Contains(
                search,
                StringComparison.OrdinalIgnoreCase)
            || master.DisplayPhone.Contains(
                search,
                StringComparison.OrdinalIgnoreCase)
        );

        foreach (var master in result)
        {
            FilteredMasters.Add(master);
        }

        if (Masters.Count == 0)
        {
            StatusMessage = "У базі даних поки немає майстрів.";
        }
        else if (string.IsNullOrEmpty(search))
        {
            StatusMessage =
                $"Завантажено майстрів: {Masters.Count}";
        }
        else if (FilteredMasters.Count == 0)
        {
            StatusMessage =
                "За вашим запитом майстрів не знайдено.";
        }
        else
        {
            StatusMessage =
                $"Знайдено майстрів: {FilteredMasters.Count} із {Masters.Count}";
        }
    }

    private static (
        bool Valid,
        string FirstName,
        string LastName,
        string Specialization,
        string? Phone,
        string Error
    ) ValidateMaster(
        string? firstName,
        string? lastName,
        string? specialization,
        string? phone)
    {
        firstName = firstName?.Trim() ?? "";
        lastName = lastName?.Trim() ?? "";
        specialization = specialization?.Trim() ?? "";

        phone = string.IsNullOrWhiteSpace(phone)
            ? null
            : phone.Trim();

        string error = "";

        if (firstName.Length == 0 || lastName.Length == 0)
        {
            error = "Введіть ім'я та прізвище майстра.";
        }
        else if (firstName.Length > 50 ||
                 lastName.Length > 50)
        {
            error =
                "Ім'я та прізвище не можуть перевищувати 50 символів.";
        }
        else if (specialization.Length == 0)
        {
            error = "Введіть спеціалізацію майстра.";
        }
        else if (specialization.Length > 100)
        {
            error =
                "Спеціалізація не може перевищувати 100 символів.";
        }
        else if (phone is not null &&
            !Regex.IsMatch(phone, @"^\+[1-9][0-9]{7,14}$"))
        {
            error =
                "Телефон має бути в міжнародному форматі, наприклад +380671234567.";
        }

        return (
            error.Length == 0,
            firstName,
            lastName,
            specialization,
            phone,
            error
        );
    }

    public async Task<(bool Success, string Message)> AddMasterAsync(
        string? firstName,
        string? lastName,
        string? specialization,
        string? phone)
    {
        var data = ValidateMaster(
            firstName, lastName, specialization, phone);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            int id = await _repository.AddAsync(
                data.FirstName,
                data.LastName,
                data.Specialization,
                data.Phone
            );

            return (true, $"Майстра №{id} успішно додано.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return (false,
                "Майстер із такими унікальними даними вже існує.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23514" ||
                  ex.SqlState == "22001" ||
                  ex.SqlState == "23502")
        {
            return (false,
                "Дані не відповідають обмеженням бази даних.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Не вдалося додати майстра: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> UpdateMasterAsync(
        int masterId,
        string? firstName,
        string? lastName,
        string? specialization,
        string? phone)
    {
        var data = ValidateMaster(
            firstName, lastName, specialization, phone);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            bool updated = await _repository.UpdateAsync(
                masterId,
                data.FirstName,
                data.LastName,
                data.Specialization,
                data.Phone
            );

            if (!updated)
            {
                return (false,
                    "Майстра не знайдено в базі даних.");
            }

            return (true,
                "Дані майстра успішно оновлено.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return (false,
                "Такі унікальні дані вже використовуються іншим майстром.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23514" ||
                  ex.SqlState == "22001" ||
                  ex.SqlState == "23502")
        {
            return (false,
                "Дані не відповідають обмеженням бази даних.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Не вдалося оновити майстра: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> DeleteMasterAsync(
        int masterId)
    {
        try
        {
            bool hasAppointments =
                await _repository.HasAppointmentsAsync(masterId);

            if (hasAppointments)
            {
                return (false,
                    "Майстра неможливо видалити, оскільки він має пов'язані записи на відвідування.");
            }

            bool deleted = await _repository.DeleteAsync(masterId);

            if (!deleted)
            {
                return (false,
                    "Майстра не видалено. Можливо, він має пов'язані записи або вже був видалений.");
            }

            return (true, "Майстра успішно видалено.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            return (false,
                "Майстра неможливо видалити через наявність пов'язаних записів.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Не вдалося видалити майстра: {ex.Message}");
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
