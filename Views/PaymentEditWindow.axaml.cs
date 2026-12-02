
using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class PaymentEditWindow : Window
{
    private readonly PaymentsViewModel? _viewModel;
    private readonly PaymentRecord? _payment;

    private bool _isSaving;

    public PaymentEditWindow()
    {
        InitializeComponent();

        MethodBox.ItemsSource = new[]
        {
            "Готівка",
            "Картка"
        };
    }

    public PaymentEditWindow(
        PaymentsViewModel viewModel,
        PaymentRecord payment) : this()
    {
        _viewModel = viewModel;
        _payment = payment;

        Title = $"Редагування платежу №{payment.PaymentId}";

        HeadingText.Text =
            $"Редагування платежу №{payment.PaymentId}";

        AppointmentInfoText.Text =
            $"Відвідування №{payment.AppointmentId}\n" +
            payment.ClientName;

        PaymentInfoText.Text =
            $"Дата оплати: {payment.DisplayPaymentDate}\n" +
            $"Поточна сума: {payment.DisplayAmount}";

        AmountBox.Text = payment.Amount.ToString(
            "0.00",
            CultureInfo.InvariantCulture
        );

        MethodBox.SelectedIndex =
            payment.PaymentMethod == "card" ? 1 : 0;
    }

    private async void SaveButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isSaving ||
            _viewModel is null ||
            _payment is null)
        {
            return;
        }

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        bool saved = false;

        try
        {
            string? method = MethodBox.SelectedIndex switch
            {
                0 => "cash",
                1 => "card",
                _ => null
            };

            var result = await _viewModel.UpdatePaymentAsync(
                _payment.PaymentId,
                AmountBox.Text,
                method
            );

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
                $"Помилка редагування: {ex.Message}";
        }
        finally
        {
            _isSaving = false;

            if (!saved)
                SaveButton.IsEnabled = true;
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
