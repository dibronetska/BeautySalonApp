
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Input;
using BeautySalonApp.Data.Repositories;

namespace BeautySalonApp.ViewModels;

public class AnalyticsDashboardViewModel : INotifyPropertyChanged
{
    private readonly AnalyticsRepository _repository = new();

    private readonly TodayAppointmentsRepository
        _todayRepository = new();

    private readonly CultureInfo _dateCulture =
        CultureInfo.GetCultureInfo("uk-UA");

    private string _selectedPeriod = "Останні 6 місяців";
    private string _startDateText = "";
    private string _endDateText = "";

    private bool _settingPreset;
    private bool _isLoading;

    private int _clientsCount;
    private int _appointmentsCount;
    private int _completedCount;
    private int _cancelledCount;

    private decimal _totalRevenue;
    private decimal _outstandingAmount;

    private string _statusMessage =
        "Завантаження аналітики...";

    private string _appliedPeriodText = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public List<string> PeriodOptions { get; } = new()
    {
        "Поточний місяць",
        "Останні 3 місяці",
        "Останні 6 місяців",
        "Останні 12 місяців",
        "Власний період"
    };

    public ObservableCollection<AnalyticsRanking>
        PopularServices { get; } = new();

    public ObservableCollection<AnalyticsRanking>
        MasterStatistics { get; } = new();

    public ObservableCollection<AnalyticsMonth>
        MonthlyRevenue { get; } = new();

    // НОВЕ: РОЗКЛАД НА СЬОГОДНІ
    public ObservableCollection<TodayAppointmentItem>
        TodayAppointments { get; } = new();

    private string _todayDateText = "";

    public string TodayDateText
    {
        get => _todayDateText;
        private set
        {
            _todayDateText = value;
            OnPropertyChanged(nameof(TodayDateText));
        }
    }

    public string TodayAppointmentsCount =>
        $"Записів на сьогодні: {TodayAppointments.Count}";

    public string TodayAppointmentsMessage =>
        TodayAppointments.Count == 0
            ? "На сьогодні немає запланованих або виконаних відвідувань."
            : "";

    public ICommand ApplyFilterCommand { get; }
    public ICommand RefreshCommand { get; }

    public string SelectedPeriod
    {
        get => _selectedPeriod;

        set
        {
            if (_selectedPeriod == value)
                return;

            _selectedPeriod = value ?? "Власний період";

            OnPropertyChanged(nameof(SelectedPeriod));

            if (_selectedPeriod != "Власний період")
                SetPresetDates();
        }
    }

    public string StartDateText
    {
        get => _startDateText;

        set
        {
            if (_startDateText == value)
                return;

            _startDateText = value ?? "";

            OnPropertyChanged(nameof(StartDateText));
            SwitchToCustomPeriod();
        }
    }

    public string EndDateText
    {
        get => _endDateText;

        set
        {
            if (_endDateText == value)
                return;

            _endDateText = value ?? "";

            OnPropertyChanged(nameof(EndDateText));
            SwitchToCustomPeriod();
        }
    }

    public string AppliedPeriodText
    {
        get => _appliedPeriodText;
        private set
        {
            _appliedPeriodText = value;
            OnPropertyChanged(nameof(AppliedPeriodText));
        }
    }

    public int ClientsCount
    {
        get => _clientsCount;
        private set
        {
            _clientsCount = value;
            OnPropertyChanged(nameof(ClientsCount));
        }
    }

    public int AppointmentsCount
    {
        get => _appointmentsCount;
        private set
        {
            _appointmentsCount = value;
            OnPropertyChanged(nameof(AppointmentsCount));
        }
    }

    public int CompletedCount
    {
        get => _completedCount;
        private set
        {
            _completedCount = value;
            OnPropertyChanged(nameof(CompletedCount));
        }
    }

    public int CancelledCount
    {
        get => _cancelledCount;
        private set
        {
            _cancelledCount = value;
            OnPropertyChanged(nameof(CancelledCount));
        }
    }

    public decimal TotalRevenue
    {
        get => _totalRevenue;
        private set
        {
            _totalRevenue = value;
            OnPropertyChanged(nameof(TotalRevenue));
            OnPropertyChanged(nameof(DisplayTotalRevenue));
        }
    }

    public decimal OutstandingAmount
    {
        get => _outstandingAmount;
        private set
        {
            _outstandingAmount = value;
            OnPropertyChanged(nameof(OutstandingAmount));
            OnPropertyChanged(nameof(DisplayOutstandingAmount));
        }
    }

    public string DisplayTotalRevenue =>
        $"{TotalRevenue:N2} грн";

    public string DisplayOutstandingAmount =>
        $"{OutstandingAmount:N2} грн";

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

    public string PopularServicesMessage =>
        PopularServices.Count == 0
            ? "За вибраний період немає записів на послуги."
            : "";

    public string MastersMessage =>
        MasterStatistics.Count == 0
            ? "Дані про майстрів відсутні."
            : "";

    public AnalyticsDashboardViewModel()
    {
        ApplyFilterCommand = new RelayCommand(
            _ => _ = LoadAnalyticsAsync()
        );

        RefreshCommand = new RelayCommand(
            _ => _ = LoadAnalyticsAsync()
        );

        SetPresetDates();

        _ = LoadAnalyticsAsync();
    }

    private void SwitchToCustomPeriod()
    {
        if (_settingPreset)
            return;

        if (_selectedPeriod != "Власний період")
        {
            _selectedPeriod = "Власний період";
            OnPropertyChanged(nameof(SelectedPeriod));
        }
    }

    private void SetPresetDates()
    {
        DateTime today = DateTime.Today;

        DateTime firstDayOfMonth =
            new DateTime(today.Year, today.Month, 1);

        DateTime firstDate = _selectedPeriod switch
        {
            "Поточний місяць" =>
                firstDayOfMonth,

            "Останні 3 місяці" =>
                firstDayOfMonth.AddMonths(-2),

            "Останні 6 місяців" =>
                firstDayOfMonth.AddMonths(-5),

            "Останні 12 місяців" =>
                firstDayOfMonth.AddMonths(-11),

            _ => firstDayOfMonth
        };

        DateTime lastDate =
            firstDayOfMonth.AddMonths(1).AddDays(-1);

        _settingPreset = true;

        try
        {
            StartDateText = firstDate.ToString("dd.MM.yyyy");
            EndDateText = lastDate.ToString("dd.MM.yyyy");
        }
        finally
        {
            _settingPreset = false;
        }
    }

    private bool TryGetDateRange(
        out DateTime from,
        out DateTime endExclusive,
        out string error)
    {
        from = default;
        endExclusive = default;
        error = "";

        if (!DateTime.TryParseExact(
            StartDateText.Trim(),
            "dd.MM.yyyy",
            _dateCulture,
            DateTimeStyles.None,
            out DateTime startDate))
        {
            error =
                "Дата початку має бути у форматі ДД.ММ.РРРР.";
            return false;
        }

        if (!DateTime.TryParseExact(
            EndDateText.Trim(),
            "dd.MM.yyyy",
            _dateCulture,
            DateTimeStyles.None,
            out DateTime endDate))
        {
            error =
                "Дата завершення має бути у форматі ДД.ММ.РРРР.";
            return false;
        }

        if (startDate > endDate)
        {
            error =
                "Дата початку не може бути пізнішою " +
                "за дату завершення.";
            return false;
        }

        if (endDate == DateTime.MaxValue.Date)
        {
            error = "Виберіть ранішу кінцеву дату.";
            return false;
        }

        int months =
            (endDate.Year - startDate.Year) * 12
            + endDate.Month - startDate.Month + 1;

        if (months > 24)
        {
            error =
                "Для аналітики виберіть період " +
                "не довший за 24 календарні місяці.";
            return false;
        }

        from = startDate;
        endExclusive = endDate.AddDays(1);

        return true;
    }

    public async Task LoadAnalyticsAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        StatusMessage = "Оновлення аналітики та розкладу...";

        // Сьогоднішній розклад не залежить
        // від вибраного аналітичного періоду.
        try
        {
            TodayDateText = DateTime.Today.ToString(
                "dd.MM.yyyy",
                _dateCulture
            );

            var todayItems =
                await _todayRepository.GetTodayAsync();

            TodayAppointments.Clear();

            foreach (var item in todayItems)
                TodayAppointments.Add(item);

            OnPropertyChanged(nameof(TodayAppointmentsCount));
            OnPropertyChanged(nameof(TodayAppointmentsMessage));
        }
        catch (Exception ex)
        {
            TodayAppointments.Clear();

            OnPropertyChanged(nameof(TodayAppointmentsCount));

            StatusMessage =
                $"Помилка завантаження розкладу: {ex.Message}";
        }

        // Якщо дата аналітики помилкова, розклад
        // усе одно вже завантажений.
        if (!TryGetDateRange(
            out DateTime start,
            out DateTime endExclusive,
            out string error))
        {
            StatusMessage = error;
            IsLoading = false;
            return;
        }

        try
        {
            AnalyticsSnapshot data =
                await _repository.GetAnalyticsAsync(
                    start,
                    endExclusive
                );

            ClientsCount = data.ClientsCount;
            AppointmentsCount = data.AppointmentsCount;
            CompletedCount = data.CompletedCount;
            CancelledCount = data.CancelledCount;

            TotalRevenue = data.TotalRevenue;
            OutstandingAmount = data.OutstandingAmount;

            PopularServices.Clear();

            foreach (var item in data.PopularServices)
                PopularServices.Add(item);

            MasterStatistics.Clear();

            foreach (var item in data.MasterStatistics)
                MasterStatistics.Add(item);

            MonthlyRevenue.Clear();

            foreach (var month in data.MonthlyRevenue)
                MonthlyRevenue.Add(month);

            OnPropertyChanged(nameof(PopularServicesMessage));
            OnPropertyChanged(nameof(MastersMessage));

            DateTime lastIncludedDate =
                endExclusive.AddDays(-1);

            AppliedPeriodText =
                $"Показники за період " +
                $"{start:dd.MM.yyyy} — " +
                $"{lastIncludedDate:dd.MM.yyyy}";

            StatusMessage =
                $"Дані оновлено: {DateTime.Now:dd.MM.yyyy HH:mm}";
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Не вдалося завантажити аналітику: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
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
