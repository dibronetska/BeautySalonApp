
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using BeautySalonApp.Data.Repositories;
using BeautySalonApp.Models;
using Npgsql;

namespace BeautySalonApp.ViewModels;

public sealed record AppointmentDraftItem(
    int ServiceId,
    int MasterId,
    string TimeText
);

public class AppointmentsViewModel : INotifyPropertyChanged
{
    private readonly AppointmentRepository _repository = new();

    private readonly AppointmentManagementRepository
        _managementRepository = new();

    private readonly AppointmentPaymentStatusRepository
        _paymentStatusRepository = new();

    private string _searchText = "";
    private string _statusMessage = "Завантаження записів...";
    private bool _isLoading;

    // ФІЛЬТРИ
    private string _selectedPeriod = "Усі дати";
    private string _selectedVisitStatus = "Усі статуси";
    private string _selectedPaymentStatus = "Усі оплати";

    private string _dateFromText = "";
    private string _dateToText = "";

    private bool _settingPresetDates;

    private readonly CultureInfo _culture =
        CultureInfo.GetCultureInfo("uk-UA");

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<Appointment> Appointments { get; }
        = new();

    public ObservableCollection<Appointment> FilteredAppointments { get; }
        = new();

    public List<string> PeriodOptions { get; } = new()
    {
        "Усі дати",
        "Сьогодні",
        "Завтра",
        "Поточний тиждень",
        "Власний період"
    };

    public List<string> VisitStatusOptions { get; } = new()
    {
        "Усі статуси",
        "Заплановано",
        "Виконано",
        "Скасовано"
    };

    public List<string> PaymentStatusOptions { get; } = new()
    {
        "Усі оплати",
        "Не оплачено",
        "Частково оплачено",
        "Повністю оплачено",
    };

    public ICommand RefreshCommand { get; }

    public ICommand ResetFiltersCommand { get; }

    // ТЕКСТОВИЙ ПОШУК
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

    // ПЕРІОД
    public string SelectedPeriod
    {
        get => _selectedPeriod;

        set
        {
            if (_selectedPeriod == value)
                return;

            _selectedPeriod = value ?? "Усі дати";

            OnPropertyChanged(nameof(SelectedPeriod));

            if (_selectedPeriod != "Власний період")
            {
                SetPresetDates();
            }

            ApplyFilter();
        }
    }

    // СТАТУС ВІДВІДУВАННЯ
    public string SelectedVisitStatus
    {
        get => _selectedVisitStatus;

        set
        {
            if (_selectedVisitStatus == value)
                return;

            _selectedVisitStatus = value ?? "Усі статуси";

            OnPropertyChanged(nameof(SelectedVisitStatus));
            ApplyFilter();
        }
    }

    // СТАН ОПЛАТИ
    public string SelectedPaymentStatus
    {
        get => _selectedPaymentStatus;

        set
        {
            if (_selectedPaymentStatus == value)
                return;

            _selectedPaymentStatus = value ?? "Усі оплати";

            OnPropertyChanged(nameof(SelectedPaymentStatus));
            ApplyFilter();
        }
    }

    // ДАТА ВІД
    public string DateFromText
    {
        get => _dateFromText;

        set
        {
            if (_dateFromText == value)
                return;

            _dateFromText = value ?? "";

            OnPropertyChanged(nameof(DateFromText));

            SwitchToCustomPeriod();

            if (!_settingPresetDates)
                ApplyFilter();
        }
    }

    // ДАТА ДО
    public string DateToText
    {
        get => _dateToText;

        set
        {
            if (_dateToText == value)
                return;

            _dateToText = value ?? "";

            OnPropertyChanged(nameof(DateToText));

            SwitchToCustomPeriod();

            if (!_settingPresetDates)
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

    public AppointmentsViewModel()
    {
        RefreshCommand = new RelayCommand(
            _ => _ = LoadAppointmentsAsync()
        );

        ResetFiltersCommand = new RelayCommand(
            _ => ResetFilters()
        );

        _ = LoadAppointmentsAsync();
    }

    // ЗАВАНТАЖЕННЯ ЗАПИСІВ ТА ОПЛАТ
    public async Task LoadAppointmentsAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;

        StatusMessage = "Завантаження записів...";

        try
        {
            var appointments =
                await _repository.GetAllAsync();

            var paymentStatuses =
                await _paymentStatusRepository
                    .GetPaymentStatusesAsync();

            foreach (var appointment in appointments)
            {
                if (paymentStatuses.TryGetValue(
                    appointment.AppointmentId,
                    out var payment))
                {
                    appointment.TotalPrice =
                        payment.TotalPrice;

                    appointment.PaidAmount =
                        payment.PaidAmount;
                }
            }

            Appointments.Clear();

            foreach (var appointment in appointments)
                Appointments.Add(appointment);

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Не вдалося завантажити записи: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    // ГОТОВІ ПЕРІОДИ
    private void SetPresetDates()
    {
        DateTime today = DateTime.Today;

        DateTime from;
        DateTime to;

        switch (SelectedPeriod)
        {
            case "Сьогодні":
                from = today;
                to = today;
                break;

            case "Завтра":
                from = today.AddDays(1);
                to = from;
                break;

            case "Поточний тиждень":
                // Тиждень починається з понеділка.
                int daysFromMonday =
                    ((int)today.DayOfWeek + 6) % 7;

                from = today.AddDays(-daysFromMonday);
                to = from.AddDays(6);
                break;

            default:
                from = default;
                to = default;
                break;
        }

        _settingPresetDates = true;

        try
        {
            DateFromText = from == default
                ? ""
                : from.ToString("dd.MM.yyyy");

            DateToText = to == default
                ? ""
                : to.ToString("dd.MM.yyyy");
        }
        finally
        {
            _settingPresetDates = false;
        }
    }

    // ЯКЩО ДАТУ ЗМІНЕНО ВРУЧНУ
    private void SwitchToCustomPeriod()
    {
        if (_settingPresetDates)
            return;

        if (_selectedPeriod != "Власний період")
        {
            _selectedPeriod = "Власний період";

            OnPropertyChanged(nameof(SelectedPeriod));
        }
    }

    // ПЕРЕВІРКА ДІАПАЗОНУ
    private bool TryGetDateFilter(
        out DateTime? dateFrom,
        out DateTime? dateTo,
        out string error)
    {
        dateFrom = null;
        dateTo = null;
        error = "";

        if (SelectedPeriod == "Усі дати")
            return true;

        string fromText = DateFromText.Trim();
        string toText = DateToText.Trim();

        if (fromText.Length > 0)
        {
            if (!DateTime.TryParseExact(
                fromText,
                "dd.MM.yyyy",
                _culture,
                DateTimeStyles.None,
                out DateTime parsedFrom))
            {
                error =
                    "Неправильна дата початку. " +
                    "Використайте формат ДД.ММ.РРРР.";

                return false;
            }

            dateFrom = parsedFrom.Date;
        }

        if (toText.Length > 0)
        {
            if (!DateTime.TryParseExact(
                toText,
                "dd.MM.yyyy",
                _culture,
                DateTimeStyles.None,
                out DateTime parsedTo))
            {
                error =
                    "Неправильна дата завершення. " +
                    "Використайте формат ДД.ММ.РРРР.";

                return false;
            }

            dateTo = parsedTo.Date;
        }

        if (dateFrom.HasValue &&
            dateTo.HasValue &&
            dateFrom.Value > dateTo.Value)
        {
            error =
                "Дата початку не може бути пізнішою " +
                "за дату завершення.";

            return false;
        }

        return true;
    }

    // ГОЛОВНИЙ МЕТОД ФІЛЬТРАЦІЇ
    private void ApplyFilter()
    {
        if (!TryGetDateFilter(
            out DateTime? dateFrom,
            out DateTime? dateTo,
            out string error))
        {
            FilteredAppointments.Clear();
            StatusMessage = error;
            return;
        }

        string search = SearchText.Trim();

        var result = Appointments.Where(appointment =>
        {
            // 1. ПОШУК
            bool matchesSearch =
                search.Length == 0

                || appointment.ClientName.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)

                || appointment.MasterName.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)

                || appointment.ServiceNames.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)

                || appointment.DisplayDate.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)

                || appointment.DisplayStatus.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)

                || appointment.DisplayPaymentStatus.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)

                || appointment.AppointmentId.ToString() == search;

            if (!matchesSearch)
                return false;

            // 2. ДАТА
            DateTime appointmentDate =
                appointment.StartTime.Date;

            if (dateFrom.HasValue &&
                appointmentDate < dateFrom.Value)
            {
                return false;
            }

            if (dateTo.HasValue &&
                appointmentDate > dateTo.Value)
            {
                return false;
            }

            // 3. СТАТУС ВІДВІДУВАННЯ
            if (SelectedVisitStatus != "Усі статуси" &&
                appointment.DisplayStatus != SelectedVisitStatus)
            {
                return false;
            }

            // 4. СТАН ОПЛАТИ
            if (SelectedPaymentStatus != "Усі оплати" &&
                appointment.DisplayPaymentStatus !=
                    SelectedPaymentStatus)
            {
                return false;
            }

            return true;
        });

        FilteredAppointments.Clear();

        foreach (var appointment in result)
            FilteredAppointments.Add(appointment);

        if (Appointments.Count == 0)
        {
            StatusMessage =
                "У базі даних поки немає записів на відвідування.";
        }
        else if (FilteredAppointments.Count == 0)
        {
            StatusMessage =
                "За вибраними фільтрами записів не знайдено.";
        }
        else
        {
            StatusMessage =
                $"Показано записів: {FilteredAppointments.Count} " +
                $"із {Appointments.Count}";
        }
    }

    // СКИДАННЯ ВСІХ ФІЛЬТРІВ
    private void ResetFilters()
    {
        _settingPresetDates = true;

        try
        {
            SearchText = "";
            SelectedVisitStatus = "Усі статуси";
            SelectedPaymentStatus = "Усі оплати";
            SelectedPeriod = "Усі дати";

            DateFromText = "";
            DateToText = "";
        }
        finally
        {
            _settingPresetDates = false;
        }

        ApplyFilter();
    }

    // ДАНІ ДЛЯ ФОРМИ ЗАПИСУ
    public async Task<(
        List<Client> Clients,
        List<Master> Masters,
        List<SalonService> Services
    )> GetFormOptionsAsync()
    {
        var clients =
            await new ClientRepository().GetAllAsync();

        var masters =
            await new MasterRepository().GetAllAsync();

        var services =
            await new ServiceRepository().GetServicesAsync();

        return (clients, masters, services);
    }

    // СТВОРЕННЯ ЗАПИСІВ
    public async Task<(bool Success, string Message)>
        AddBatchAsync(
            Client? client,
            string? dateText,
            IReadOnlyList<AppointmentDraftItem> items,
            string? notes)
    {
        if (client is null)
        {
            return (
                false,
                "Виберіть клієнта з результатів пошуку."
            );
        }

        if (items.Count == 0)
        {
            return (
                false,
                "Додайте хоча б одну послугу."
            );
        }

        if (!DateTime.TryParseExact(
            dateText?.Trim(),
            "dd.MM.yyyy",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime date))
        {
            return (
                false,
                "Введіть дату у форматі ДД.ММ.РРРР."
            );
        }

        var requests = new List<BookedServiceRequest>();

        foreach (var item in items)
        {
            if (item.ServiceId <= 0)
            {
                return (
                    false,
                    "Для кожного блоку виберіть послугу."
                );
            }

            if (item.MasterId <= 0)
            {
                return (
                    false,
                    "Для кожної послуги виберіть майстра."
                );
            }

            if (!DateTime.TryParseExact(
                item.TimeText?.Trim(),
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime time))
            {
                return (
                    false,
                    "Час потрібно вводити у форматі ГГ:ХХ."
                );
            }

            DateTime start =
                date.Date.Add(time.TimeOfDay);

            if (start < DateTime.Now)
            {
                return (
                    false,
                    "Заплановані послуги не можуть " +
                    "починатися в минулому."
                );
            }

            requests.Add(new BookedServiceRequest(
                item.ServiceId,
                item.MasterId,
                start
            ));
        }

        notes = string.IsNullOrWhiteSpace(notes)
            ? null
            : notes.Trim();

        try
        {
            var createdIds =
                await _repository.AddBatchAsync(
                    client.ClientId,
                    requests,
                    notes
                );

            return (
                true,
                $"Успішно створено записів: {createdIds.Count}."
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23P01")
        {
            return (
                false,
                "Один із вибраних майстрів уже зайнятий у цей час."
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23503")
        {
            return (
                false,
                "Клієнт, майстер або послуга більше " +
                "не існує в базі."
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23502" or "23505")
        {
            return (
                false,
                "Виявлено порушення обмежень бази даних."
            );
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    // ПОЗНАЧЕННЯ ВИКОНАНОГО ВІДВІДУВАННЯ
    public async Task<(bool Success, string Message)>
        CompleteAppointmentAsync(int appointmentId)
    {
        try
        {
            return await _managementRepository.CompleteAsync(
                appointmentId
            );
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Не вдалося завершити запис: {ex.Message}"
            );
        }
    }

    // СКАСУВАННЯ ЗАПИСУ
    public async Task<(bool Success, string Message)>
        CancelAppointmentAsync(int appointmentId)
    {
        try
        {
            return await _managementRepository.CancelAsync(
                appointmentId
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState == "P0001")
        {
            return (
                false,
                "Операцію заборонено правилами бази даних. " +
                "Перевірте наявність платежів."
            );
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Не вдалося скасувати запис: {ex.Message}"
            );
        }
    }

    // ВИДАЛЕННЯ ЗАПИСУ
    public async Task<(bool Success, string Message)>
        DeleteAppointmentAsync(int appointmentId)
    {
        try
        {
            return await _managementRepository.DeleteAsync(
                appointmentId
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23503")
        {
            return (
                false,
                "Видалення заборонене через пов'язані дані."
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState == "P0001")
        {
            return (
                false,
                "Видалення заборонене правилами " +
                "захисту історії оплат."
            );
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Не вдалося видалити запис: {ex.Message}"
            );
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
