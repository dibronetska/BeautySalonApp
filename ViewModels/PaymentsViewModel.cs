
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

public class PaymentsViewModel : INotifyPropertyChanged
{
    private readonly PaymentRepository _repository = new();

    private readonly PaymentManagementRepository
        _managementRepository = new();

    private string _searchText = "";
    private string _statusMessage = "Завантаження платежів...";
    private bool _isLoading;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<PaymentRecord> Payments { get; }
        = new();

    public ObservableCollection<PaymentRecord> FilteredPayments { get; }
        = new();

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

    public string DisplayTotalReceived =>
        $"{FilteredPayments.Sum(p => p.Amount):N2} грн";

    public PaymentsViewModel()
    {
        RefreshCommand = new RelayCommand(
            _ => _ = LoadPaymentsAsync()
        );

        _ = LoadPaymentsAsync();
    }

    public async Task LoadPaymentsAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        StatusMessage = "Завантаження платежів...";

        try
        {
            var payments = await _repository.GetAllAsync();

            Payments.Clear();

            foreach (var payment in payments)
                Payments.Add(payment);

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Не вдалося завантажити платежі: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilter()
    {
        FilteredPayments.Clear();

        string query = SearchText.Trim();

        var filtered = Payments.Where(payment =>
            query.Length == 0
            || payment.ClientName.Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || payment.MasterName.Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || payment.DisplayMethod.Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || payment.DisplayPaymentDate.Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || payment.AppointmentId.ToString().Contains(query)
        );

        foreach (var payment in filtered)
            FilteredPayments.Add(payment);

        if (Payments.Count == 0)
        {
            StatusMessage =
                "У базі даних поки немає зареєстрованих платежів.";
        }
        else if (FilteredPayments.Count == 0)
        {
            StatusMessage =
                "Платежів за цим запитом не знайдено.";
        }
        else
        {
            StatusMessage =
                $"Показано платежів: {FilteredPayments.Count} " +
                $"із {Payments.Count}";
        }

        OnPropertyChanged(nameof(DisplayTotalReceived));
    }

    public Task<List<PaymentAppointmentOption>>
        GetPayableAppointmentsAsync()
    {
        return _repository.GetPayableAppointmentsAsync();
    }

    private static bool TryParseAmount(
        string? amountText,
        out decimal amount)
    {
        string normalized =
            (amountText ?? "").Trim().Replace(',', '.');

        bool valid = decimal.TryParse(
            normalized,
            NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out amount
        );

        return valid
            && amount > 0
            && amount <= 99999999.99m
            && decimal.Round(amount, 2) == amount;
    }

    // ДОДАВАННЯ
    public async Task<(bool Success, string Message)>
        AddPaymentAsync(
            PaymentAppointmentOption? appointment,
            string? amountText,
            string? paymentMethod)
    {
        if (appointment is null)
        {
            return (
                false,
                "Знайдіть і виберіть відвідування для оплати."
            );
        }

        if (!TryParseAmount(amountText, out decimal amount))
        {
            return (
                false,
                "Введіть коректну суму понад 0 грн " +
                "із точністю до двох знаків після коми."
            );
        }

        if (paymentMethod is not ("cash" or "card"))
        {
            return (
                false,
                "Виберіть спосіб оплати: готівка або картка."
            );
        }

        try
        {
            int id = await _repository.AddAsync(
                appointment.AppointmentId,
                amount,
                paymentMethod
            );

            return (
                true,
                $"Платіж №{id} успішно зареєстровано."
            );
        }
        catch (InvalidOperationException ex)
        {
            return (false, ex.Message);
        }
        catch (PostgresException ex)
            when (ex.SqlState == "P0001")
        {
            return (
                false,
                "Платіж відхилено правилами бази даних. " +
                "Перевірте стан запису та залишок до оплати."
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23503" or "22003")
        {
            return (
                false,
                "Платіж не відповідає обмеженням бази даних."
            );
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Не вдалося зареєструвати платіж: {ex.Message}"
            );
        }
    }

    // РЕДАГУВАННЯ
    public async Task<(bool Success, string Message)>
        UpdatePaymentAsync(
            int paymentId,
            string? amountText,
            string? paymentMethod)
    {
        if (!TryParseAmount(amountText, out decimal amount))
        {
            return (
                false,
                "Введіть коректну суму понад 0 грн " +
                "із точністю до двох знаків після коми."
            );
        }

        if (paymentMethod is not ("cash" or "card"))
        {
            return (
                false,
                "Виберіть спосіб оплати."
            );
        }

        try
        {
            await _managementRepository.UpdateAsync(
                paymentId,
                amount,
                paymentMethod
            );

            return (true, "Платіж успішно оновлено.");
        }
        catch (InvalidOperationException ex)
        {
            return (false, ex.Message);
        }
        catch (PostgresException ex)
            when (ex.SqlState == "P0001")
        {
            return (
                false,
                "Нова сума призведе до переплати або " +
                "порушує правила бази даних."
            );
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23503" or "22003")
        {
            return (
                false,
                "Дані платежу не відповідають обмеженням бази."
            );
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Не вдалося відредагувати платіж: {ex.Message}"
            );
        }
    }

    // ВИДАЛЕННЯ
    public async Task<(bool Success, string Message)>
        DeletePaymentAsync(int paymentId)
    {
        try
        {
            await _managementRepository.DeleteAsync(paymentId);

            return (true, "Платіж успішно видалено.");
        }
        catch (InvalidOperationException ex)
        {
            return (false, ex.Message);
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23503" or "P0001")
        {
            return (
                false,
                "Видалення платежу заборонено правилами бази даних."
            );
        }
        catch (Exception ex)
        {
            return (
                false,
                $"Не вдалося видалити платіж: {ex.Message}"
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
