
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

public partial class AppointmentsView : UserControl
{
    private bool _isProcessing;

    public AppointmentsView()
    {
        InitializeComponent();
    }

    // СТВОРЕННЯ
    private async void AddAppointment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (DataContext is not AppointmentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var dialog = new AppointmentFormWindow(vm);

        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await vm.LoadAppointmentsAsync();

            await ShowMessage(
                owner,
                "Успішно",
                "Запис клієнта успішно створено!"
            );
        }
    }

    // РЕДАГУВАННЯ
    private async void EditAppointment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (!TryGetAppointment(sender, out var appointment))
            return;

        if (DataContext is not AppointmentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        if (appointment.Status != "planned")
        {
            await ShowMessage(
                owner,
                "Редагування недоступне",
                "Редагувати можна лише заплановані записи."
            );
            return;
        }

        _isProcessing = true;

        try
        {
            var dialog = new AppointmentEditWindow(
                vm,
                appointment
            );

            bool saved = await dialog.ShowDialog<bool>(owner);

            if (saved)
            {
                await vm.LoadAppointmentsAsync();

                await ShowMessage(
                    owner,
                    "Успішно",
                    "Дані запису успішно оновлено!"
                );
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    // ПОЗНАЧИТИ ВИКОНАНИМ
    private async void CompleteAppointment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (!TryGetAppointment(sender, out var appointment))
            return;

        if (appointment.Status != "planned")
            return;

        if (DataContext is not AppointmentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        bool confirmed = await ShowConfirmation(
            owner,
            "Підтвердження виконання",
            $"Позначити запис №{appointment.AppointmentId} " +
            "як виконаний?\n\n" +
            $"{appointment.ClientName}\n" +
            $"{appointment.DisplayDate}, {appointment.DisplayTime}",
            "Виконано",
            "#276738"
        );

        if (!confirmed)
            return;

        _isProcessing = true;

        try
        {
            var result =
                await vm.CompleteAppointmentAsync(
                    appointment.AppointmentId);

            await vm.LoadAppointmentsAsync();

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

    // СКАСУВАННЯ
    private async void CancelAppointment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (!TryGetAppointment(sender, out var appointment))
            return;

        if (appointment.Status != "planned")
            return;

        if (DataContext is not AppointmentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        bool confirmed = await ShowConfirmation(
            owner,
            "Скасування запису",
            $"Скасувати запис №{appointment.AppointmentId}?\n\n" +
            $"{appointment.ClientName}\n" +
            $"{appointment.DisplayDate}, {appointment.DisplayTime}\n\n" +
            "Запис залишиться в історії зі статусом «Скасовано».",
            "Скасувати запис",
            "#94600B"
        );

        if (!confirmed)
            return;

        _isProcessing = true;

        try
        {
            var result =
                await vm.CancelAppointmentAsync(
                    appointment.AppointmentId);

            await vm.LoadAppointmentsAsync();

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

    // ВИДАЛЕННЯ
    private async void DeleteAppointment_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isProcessing)
            return;

        if (!TryGetAppointment(sender, out var appointment))
            return;

        if (DataContext is not AppointmentsViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        bool confirmed = await ShowConfirmation(
            owner,
            "Видалення запису",
            $"Видалити запис №{appointment.AppointmentId}?\n\n" +
            $"{appointment.ClientName}\n" +
            $"{appointment.DisplayDate}, {appointment.DisplayTime}\n\n" +
            "Цю дію неможливо скасувати. " +
            "Виконані записи та записи з оплатою видаляти заборонено.",
            "Видалити",
            "#A32929"
        );

        if (!confirmed)
            return;

        _isProcessing = true;

        try
        {
            var result =
                await vm.DeleteAppointmentAsync(
                    appointment.AppointmentId);

            await vm.LoadAppointmentsAsync();

            await ShowMessage(
                owner,
                result.Success ? "Успішно" : "Видалення неможливе",
                result.Message
            );
        }
        finally
        {
            _isProcessing = false;
        }
    }

    private static bool TryGetAppointment(
        object? sender,
        out Appointment appointment)
    {
        if (sender is Button button &&
            button.DataContext is Appointment selected)
        {
            appointment = selected;
            return true;
        }

        appointment = null!;
        return false;
    }

    // ПОВІДОМЛЕННЯ
    private static async Task ShowMessage(
        Window owner,
        string title,
        string message)
    {
        var window = new Window
        {
            Title = title,
            Width = 440,
            Height = 215,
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
            HorizontalAlignment = HorizontalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = Brush.Parse("#253247"),
            Foreground = Brushes.White,
            Padding = new Thickness(14, 10)
        };

        okButton.Click += (_, _) => window.Close();

        panel.Children.Add(okButton);
        window.Content = panel;

        await window.ShowDialog(owner);
    }

    // ПІДТВЕРДЖЕННЯ
    private static async Task<bool> ShowConfirmation(
        Window owner,
        string title,
        string message,
        string confirmText,
        string confirmColor)
    {
        var window = new Window
        {
            Title = title,
            Width = 470,
            Height = 290,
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
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var backButton = new Button
        {
            Content = "Назад",
            Width = 125,
            HorizontalContentAlignment =
                HorizontalAlignment.Center,
            Padding = new Thickness(12, 10)
        };

        var confirmButton = new Button
        {
            Content = confirmText,
            MinWidth = 125,
            HorizontalContentAlignment =
                HorizontalAlignment.Center,
            Background = Brush.Parse(confirmColor),
            Foreground = Brushes.White,
            Padding = new Thickness(12, 10)
        };

        backButton.Click += (_, _) => window.Close(false);
        confirmButton.Click += (_, _) => window.Close(true);

        buttons.Children.Add(backButton);
        buttons.Children.Add(confirmButton);

        panel.Children.Add(buttons);
        window.Content = panel;

        return await window.ShowDialog<bool>(owner);
    }
}
