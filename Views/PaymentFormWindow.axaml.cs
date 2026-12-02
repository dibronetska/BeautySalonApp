
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class PaymentFormWindow : Window
{
    private readonly PaymentsViewModel? _viewModel;

    private readonly List<PaymentAppointmentOption>
        _appointments = new();

    private PaymentAppointmentOption? _selectedAppointment;

    private bool _loaded;
    private bool _dataLoaded;
    private bool _isSaving;

    public PaymentFormWindow()
    {
        InitializeComponent();

        PaymentTypeBox.ItemsSource = new[]
        {
            "Передоплата",
            "Доплата",
            "Повна оплата"
        };

        MethodBox.ItemsSource = new[]
        {
            "Готівка",
            "Картка"
        };

        PaymentTypeBox.SelectedIndex = 0;
        MethodBox.SelectedIndex = 0;

        Opened += WindowOpened;

        UpdatePaymentTypeHelp();
        UpdatePaymentPreview();
    }

    public PaymentFormWindow(
        PaymentsViewModel viewModel) : this()
    {
        _viewModel = viewModel;
    }

    private async void WindowOpened(
        object? sender,
        EventArgs e)
    {
        if (_loaded || _viewModel is null)
            return;

        _loaded = true;
        SaveButton.IsEnabled = false;

        try
        {
            var data =
                await _viewModel.GetPayableAppointmentsAsync();

            _appointments.Clear();
            _appointments.AddRange(data);

            _dataLoaded = true;

            LoadingText.Text = _appointments.Count == 0
                ? "У базі немає відвідувань із залишком до оплати."
                : "";

            ShowSearchResults();
            UpdatePaymentPreview();
        }
        catch (Exception ex)
        {
            LoadingText.Text =
                $"Не вдалося завантажити відвідування: {ex.Message}";
        }
    }

    // Пошук ніколи не змінюється програмно
    // під час вибору клієнта.
    private void AppointmentSearch_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        if (ResultsPanel is null)
            return;

        _selectedAppointment = null;
        SelectedAppointmentText.Text =
            "Відвідування не вибрано";

        SelectedServicesText.Text =
            "Спочатку виберіть відвідування";

        BalanceText.Text =
            "Вартість: —\nСплачено: —\nЗалишок: —";

        AmountBox.Text = "";
        ErrorText.Text = "";

        ShowSearchResults();
        UpdatePaymentPreview();
    }

    private void ShowSearchResults()
    {
        ResultsPanel.Children.Clear();

        if (!_dataLoaded || _appointments.Count == 0)
        {
            ResultsBorder.IsVisible = false;
            return;
        }

        string query =
            AppointmentSearchBox.Text?.Trim() ?? "";

        string numberText =
            query.TrimStart('№', '#').Trim();

        bool byNumber =
            int.TryParse(numberText, out int requestedId);

        var matches = _appointments
            .Where(a =>
                query.Length == 0
                || a.ClientName.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase)
                || a.ClientPhone.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase)
                || (byNumber && a.AppointmentId == requestedId))
            .Take(10)
            .ToList();

        foreach (var appointment in matches)
        {
            var description = new StackPanel
            {
                Spacing = 4
            };

            description.Children.Add(new TextBlock
            {
                Text = appointment.DisplayTitle,
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Foreground = Brush.Parse("#253247")
            });

            description.Children.Add(new TextBlock
            {
                Text = appointment.DisplayDetails,
                FontSize = 12,
                Foreground = Brush.Parse("#687587")
            });

            var button = new Button
            {
                Content = description,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                BorderThickness = new Avalonia.Thickness(0),
                Padding = new Avalonia.Thickness(12, 10)
            };

            // Прямий вибір конкретного об'єкта.
            button.Click += (_, _) =>
                SelectAppointment(appointment);

            ResultsPanel.Children.Add(button);
        }

        ResultsBorder.IsVisible = matches.Count > 0;

        if (query.Length > 0 && matches.Count == 0)
        {
            SelectedAppointmentText.Text =
                "За цим запитом відвідувань не знайдено.";
        }
    }

    // Вибір більше НЕ змінює текст пошуку.
    private void SelectAppointment(
        PaymentAppointmentOption appointment)
    {
        _selectedAppointment = appointment;

        ResultsBorder.IsVisible = false;

        SelectedAppointmentText.Text =
            $"Вибрано: {appointment.DisplayTitle}\n" +
            appointment.DisplayDetails;

        SelectedServicesText.Text =
            appointment.ServiceNames;

        BalanceText.Text =
            appointment.DisplayBalance;

        ErrorText.Text = "";

        // Для вже частково оплаченого запису
        // пропонуємо доплату.
        if (appointment.PaidAmount > 0)
        {
            PaymentTypeBox.SelectedIndex = 1;
        }
        else if (appointment.StartTime > DateTime.Now)
        {
            PaymentTypeBox.SelectedIndex = 0;
        }
        else
        {
            PaymentTypeBox.SelectedIndex = 2;
        }

        SetAmountForType();
        UpdatePaymentTypeHelp();
        UpdatePaymentPreview();
    }

    private void PaymentType_SelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (AmountBox is null ||
            PaymentTypeHelpText is null)
            return;

        UpdatePaymentTypeHelp();
        SetAmountForType();
        UpdatePaymentPreview();
    }

    private void SetAmountForType()
    {
        if (AmountBox is null || PaymentTypeBox is null)
            return;

        bool fullPayment =
            PaymentTypeBox.SelectedIndex == 2;

        AmountBox.IsReadOnly = fullPayment;

        if (fullPayment && _selectedAppointment is not null)
        {
            AmountBox.Text =
                _selectedAppointment.RemainingAmount.ToString(
                    "0.00",
                    CultureInfo.InvariantCulture);
        }
        else
        {
            AmountBox.Text = "";
        }
    }

    private void UpdatePaymentTypeHelp()
    {
        if (PaymentTypeHelpText is null)
            return;

        PaymentTypeHelpText.Text =
            PaymentTypeBox.SelectedIndex switch
            {
                0 =>
                    "Передоплата — перша часткова оплата до відвідування.",
                1 =>
                    "Доплата — наступний платіж після часткової оплати.",
                2 =>
                    "Повна оплата — внесення всього залишку.",
                _ =>
                    "Виберіть тип платежу."
            };
    }

    private void FillRemaining_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_selectedAppointment is null)
        {
            ErrorText.Text =
                "Спочатку виберіть відвідування з результатів пошуку.";
            return;
        }

        PaymentTypeBox.SelectedIndex = 2;

        AmountBox.Text =
            _selectedAppointment.RemainingAmount.ToString(
                "0.00",
                CultureInfo.InvariantCulture);

        AmountBox.IsReadOnly = true;

        ErrorText.Text = "";
        UpdatePaymentPreview();
    }

    private void Amount_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        if (PaymentResultText is not null)
            UpdatePaymentPreview();
    }

    private bool TryGetAmount(out decimal amount)
    {
        amount = 0;

        if (AmountBox is null)
            return false;

        string value = (AmountBox.Text ?? "")
            .Trim()
            .Replace(',', '.');

        return decimal.TryParse(
            value,
            NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out amount);
    }

    private string? ValidatePayment(decimal amount)
    {
        if (_selectedAppointment is null)
            return "Виберіть відвідування.";

        decimal remaining =
            _selectedAppointment.RemainingAmount;

        if (remaining <= 0)
            return "Відвідування вже оплачено.";

        if (amount <= 0
            || amount > 99999999.99m
            || decimal.Round(amount, 2) != amount)
        {
            return "Введіть коректну суму понад 0 грн.";
        }

        if (amount > remaining)
        {
            return $"Максимальна сума: {remaining:N2} грн.";
        }

        switch (PaymentTypeBox.SelectedIndex)
        {
            case 0:
                if (_selectedAppointment.PaidAmount > 0)
                    return "Вже є оплата. Виберіть «Доплата».";

                if (_selectedAppointment.StartTime <= DateTime.Now)
                    return "Передоплата можлива лише до початку візиту.";

                if (amount >= remaining)
                    return "Для всієї суми виберіть «Повна оплата».";
                break;

            case 1:
                if (_selectedAppointment.PaidAmount <= 0)
                    return "Спочатку внесіть передоплату або повну оплату.";
                break;

            case 2:
                if (amount != remaining)
                    return $"Сплатіть увесь залишок: {remaining:N2} грн.";
                break;

            default:
                return "Виберіть тип платежу.";
        }

        return null;
    }

    private void UpdatePaymentPreview()
    {
        if (PaymentResultText is null ||
            SaveButton is null ||
            AmountBox is null ||
            PaymentTypeBox is null)
            return;

        SaveButton.IsEnabled = false;

        if (_selectedAppointment is null)
        {
            PaymentResultText.Text =
                "Виберіть відвідування та введіть суму.";
            return;
        }

        if (!TryGetAmount(out decimal amount))
        {
            PaymentResultText.Text =
                "Введіть суму платежу.";
            return;
        }

        string? error = ValidatePayment(amount);

        if (error is not null)
        {
            PaymentResultText.Text = error;
            return;
        }

        decimal paidAfter =
            _selectedAppointment.PaidAmount + amount;

        decimal remainingAfter =
            _selectedAppointment.RemainingAmount - amount;

        PaymentResultText.Text =
            $"Новий платіж: {amount:N2} грн\n" +
            $"Усього сплачено: {paidAfter:N2} грн\n" +
            $"Залишиться: {remainingAfter:N2} грн";

        SaveButton.IsEnabled = _dataLoaded && !_isSaving;
    }

    private async void SaveButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isSaving ||
            !_dataLoaded ||
            _viewModel is null ||
            _selectedAppointment is null)
            return;

        if (!TryGetAmount(out decimal amount))
        {
            ErrorText.Text = "Введіть суму платежу.";
            return;
        }

        string? error = ValidatePayment(amount);

        if (error is not null)
        {
            ErrorText.Text = error;
            return;
        }

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        bool saved = false;

        try
        {
            string? paymentMethod = MethodBox.SelectedIndex switch
            {
                0 => "cash",
                1 => "card",
                _ => null
            };

            var result = await _viewModel.AddPaymentAsync(
                _selectedAppointment,
                AmountBox.Text,
                paymentMethod);

            if (result.Success)
            {
                saved = true;
            }
            else
            {
                ErrorText.Text = result.Message;
            }
        }
        catch (Exception ex)
        {
            ErrorText.Text =
                $"Помилка збереження: {ex.Message}";
        }
        finally
        {
            _isSaving = false;

            if (!saved)
                UpdatePaymentPreview();
        }

        if (saved)
            Close(true);
    }

    private void CancelButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (!_isSaving)
            Close(false);
    }
}
