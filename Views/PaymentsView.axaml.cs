
using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class PaymentsView : UserControl
{
    private bool _isProcessing;

    public PaymentsView()
    {
        InitializeComponent();
    }

    // ДОДАВАННЯ ПЛАТЕЖУ
    private async void AddPayment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (DataContext is not PaymentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        _isProcessing = true;

        try
        {
            var dialog = new PaymentFormWindow(vm);

            bool saved = await dialog.ShowDialog<bool>(owner);

            if (saved)
            {
                await vm.LoadPaymentsAsync();

                await ShowMessage(
                    owner,
                    "Успішно",
                    "Платіж успішно зареєстровано!"
                );
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    // РЕДАГУВАННЯ ПЛАТЕЖУ
    private async void EditPayment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (!TryGetPayment(sender, out var payment))
            return;

        if (DataContext is not PaymentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        _isProcessing = true;

        try
        {
            var dialog = new PaymentEditWindow(vm, payment);

            bool saved = await dialog.ShowDialog<bool>(owner);

            if (saved)
            {
                await vm.LoadPaymentsAsync();

                await ShowMessage(
                    owner,
                    "Успішно",
                    "Дані платежу успішно оновлено!"
                );
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    // ВИДАЛЕННЯ ПЛАТЕЖУ
    private async void DeletePayment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (!TryGetPayment(sender, out var payment))
            return;

        if (DataContext is not PaymentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        bool confirmed = await ShowConfirmation(
            owner,
            $"Видалити платіж №{payment.PaymentId}?\n\n" +
            $"Клієнт: {payment.ClientName}\n" +
            $"Відвідування №{payment.AppointmentId}\n" +
            $"Сума: {payment.DisplayAmount}\n\n" +
            "Цю дію неможливо скасувати. " +
            "Сума оплати за відвідування буде перерахована."
        );

        if (!confirmed)
            return;

        _isProcessing = true;

        try
        {
            var result =
                await vm.DeletePaymentAsync(payment.PaymentId);

            if (result.Success)
                await vm.LoadPaymentsAsync();

            await ShowMessage(
                owner,
                result.Success ? "Успішно" : "Помилка",
                result.Message
            );
        }
        finally
        {
            _isProcessing = false;
        }
    }

    // ОТРИМУЄМО ПЛАТІЖ ІЗ РЯДКА ТАБЛИЦІ
    private static bool TryGetPayment(
        object? sender,
        out PaymentRecord payment)
    {
        if (sender is Button button &&
            button.DataContext is PaymentRecord selected)
        {
            payment = selected;
            return true;
        }

        payment = null!;
        return false;
    }

    // ІНФОРМАЦІЙНЕ ПОВІДОМЛЕННЯ
    private static async Task ShowMessage(
        Window owner,
        string title,
        string message)
    {
        var window = new Window
        {
            Title = title,
            Width = 440,
            Height = 220,
            CanResize = false,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(25),
            Spacing = 22,
            VerticalAlignment = VerticalAlignment.Center
        };

        panel.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Foreground = Brush.Parse("#253247")
        });

        var okButton = new Button
        {
            Content = "OK",
            Width = 120,
            HorizontalAlignment =
                HorizontalAlignment.Center,
            HorizontalContentAlignment =
                HorizontalAlignment.Center,
            Background = Brush.Parse("#253247"),
            Foreground = Brushes.White,
            Padding = new Thickness(14, 10)
        };

        okButton.Click += (_, _) => window.Close();

        panel.Children.Add(okButton);
        window.Content = panel;

        await window.ShowDialog(owner);
    }

    // ПІДТВЕРДЖЕННЯ ВИДАЛЕННЯ
    private static async Task<bool> ShowConfirmation(
        Window owner,
        string message)
    {
        var window = new Window
        {
            Title = "Підтвердження видалення",
            Width = 480,
            Height = 310,
            CanResize = false,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(25),
            Spacing = 24,
            VerticalAlignment = VerticalAlignment.Center
        };

        panel.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Foreground = Brush.Parse("#253247")
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            HorizontalAlignment =
                HorizontalAlignment.Center
        };

        var cancelButton = new Button
        {
            Content = "Назад",
            Width = 125,
            HorizontalContentAlignment =
                HorizontalAlignment.Center,
            Padding = new Thickness(12, 10)
        };

        var deleteButton = new Button
        {
            Content = "Видалити",
            Width = 125,
            HorizontalContentAlignment =
                HorizontalAlignment.Center,
            Background = Brush.Parse("#A32929"),
            Foreground = Brushes.White,
            Padding = new Thickness(12, 10)
        };

        cancelButton.Click += (_, _) => window.Close(false);
        deleteButton.Click += (_, _) => window.Close(true);

        buttons.Children.Add(cancelButton);
        buttons.Children.Add(deleteButton);

        panel.Children.Add(buttons);
        window.Content = panel;

        return await window.ShowDialog<bool>(owner);
    }
}
