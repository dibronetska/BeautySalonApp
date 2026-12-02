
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

public partial class ClientsView : UserControl
{
    private bool _isDeleting;

    public ClientsView()
    {
        InitializeComponent();
    }

    private async void AddClient_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (DataContext is not ClientsViewModel viewModel)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var dialog = new ClientFormWindow(viewModel);

        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await viewModel.LoadClientsAsync();

            await ShowMessage(
                owner, "Успішно",
                "Клієнта успішно додано!");
        }
    }

    private async void EditClient_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (sender is not Button button ||
            button.DataContext is not Client client)
            return;

        if (DataContext is not ClientsViewModel viewModel)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var dialog = new ClientFormWindow(viewModel, client);

        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await viewModel.LoadClientsAsync();

            await ShowMessage(
                owner, "Успішно",
                "Дані клієнта успішно оновлено!");
        }
    }

    private async void HistoryClient_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (sender is not Button button ||
            button.DataContext is not Client client)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var historyWindow = new ClientHistoryWindow(client);

        await historyWindow.ShowDialog(owner);
    }

    private async void DeleteClient_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isDeleting)
            return;

        if (sender is not Button button ||
            button.DataContext is not Client client)
            return;

        if (DataContext is not ClientsViewModel viewModel)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        bool confirmed = await ShowConfirmation(
            owner,
            $"Видалити клієнта «{client.FullName}»?\n\n" +
            "Цю дію неможливо скасувати. " +
            "Клієнтів з історією відвідувань видалити не можна."
        );

        if (!confirmed)
            return;

        _isDeleting = true;
        button.IsEnabled = false;

        try
        {
            var result = await viewModel.DeleteClientAsync(
                client.ClientId);

            await viewModel.LoadClientsAsync();

            await ShowMessage(
                owner,
                result.Success ? "Успішно" : "Видалення неможливе",
                result.Message);
        }
        catch (Exception ex)
        {
            await ShowMessage(
                owner, "Помилка",
                $"Не вдалося видалити клієнта: {ex.Message}");
        }
        finally
        {
            button.IsEnabled = true;
            _isDeleting = false;
        }
    }

    private static async Task ShowMessage(
        Window owner,
        string title,
        string message)
    {
        var window = new Window
        {
            Title = title,
            Width = 420,
            Height = 210,
            CanResize = false,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var panel = new StackPanel
        {
            Spacing = 22,
            Margin = new Thickness(25),
            VerticalAlignment = VerticalAlignment.Center
        };

        panel.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            FontSize = 15,
            Foreground = Brush.Parse("#253247")
        });

        var okButton = new Button
        {
            Content = "OK",
            Width = 110,
            HorizontalAlignment = HorizontalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = Brush.Parse("#253247"),
            Foreground = Brushes.White,
            Padding = new Thickness(15, 10)
        };

        okButton.Click += (_, _) => window.Close();

        panel.Children.Add(okButton);
        window.Content = panel;

        await window.ShowDialog(owner);
    }

    private static async Task<bool> ShowConfirmation(
        Window owner,
        string message)
    {
        var window = new Window
        {
            Title = "Підтвердження видалення",
            Width = 460,
            Height = 245,
            CanResize = false,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var panel = new StackPanel
        {
            Spacing = 25,
            Margin = new Thickness(25),
            VerticalAlignment = VerticalAlignment.Center
        };

        panel.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            FontSize = 15,
            Foreground = Brush.Parse("#253247")
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var cancelButton = new Button
        {
            Content = "Скасувати",
            Width = 125,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(12, 10)
        };

        var deleteButton = new Button
        {
            Content = "Видалити",
            Width = 125,
            HorizontalContentAlignment = HorizontalAlignment.Center,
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
