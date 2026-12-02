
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

public partial class ServicesView : UserControl
{
    private bool _isDeleting;

    public ServicesView()
    {
        InitializeComponent();
    }

    private void ClearCategory_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (DataContext is ServicesViewModel vm)
            vm.ClearCategoryFilter();
    }

    // ДОДАВАННЯ КАТЕГОРІЇ
    private async void AddCategory_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (DataContext is not ServicesViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var dialog = new CategoryFormWindow(vm);
        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await vm.LoadDataAsync();

            await ShowMessage(
                owner, "Успішно",
                "Категорію успішно додано!");
        }
    }

    // РЕДАГУВАННЯ КАТЕГОРІЇ
    private async void EditCategory_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (DataContext is not ServicesViewModel vm ||
            vm.SelectedCategory is null)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var dialog = new CategoryFormWindow(
            vm, vm.SelectedCategory);

        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await vm.LoadDataAsync();

            await ShowMessage(
                owner, "Успішно",
                "Дані категорії успішно оновлено!");
        }
    }

    // ВИДАЛЕННЯ КАТЕГОРІЇ
    private async void DeleteCategory_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isDeleting ||
            DataContext is not ServicesViewModel vm ||
            vm.SelectedCategory is null)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var category = vm.SelectedCategory;

        bool confirmed = await ShowConfirmation(
            owner,
            $"Видалити категорію «{category.CategoryName}»?\n\n" +
            "Категорію з пов'язаними послугами видалити не можна."
        );

        if (!confirmed)
            return;

        _isDeleting = true;

        try
        {
            var result =
                await vm.DeleteCategoryAsync(category.CategoryId);

            if (result.Success)
                vm.ClearCategoryFilter();

            await vm.LoadDataAsync();

            await ShowMessage(
                owner,
                result.Success ? "Успішно" : "Видалення неможливе",
                result.Message);
        }
        finally
        {
            _isDeleting = false;
        }
    }

    // ДОДАВАННЯ ПОСЛУГИ
    private async void AddService_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (DataContext is not ServicesViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        if (vm.Categories.Count == 0)
        {
            await ShowMessage(
                owner,
                "Немає категорій",
                "Спочатку додайте хоча б одну категорію послуг.");
            return;
        }

        var dialog = new ServiceFormWindow(vm);

        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await vm.LoadDataAsync();

            await ShowMessage(
                owner,
                "Успішно",
                "Послугу успішно додано!");
        }
    }

    // РЕДАГУВАННЯ ПОСЛУГИ
    private async void EditService_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (sender is not Button button ||
            button.DataContext is not SalonService service)
            return;

        if (DataContext is not ServicesViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var dialog = new ServiceFormWindow(vm, service);

        bool saved = await dialog.ShowDialog<bool>(owner);

        if (saved)
        {
            await vm.LoadDataAsync();

            await ShowMessage(
                owner,
                "Успішно",
                "Дані послуги успішно оновлено!");
        }
    }

    // ВИДАЛЕННЯ ПОСЛУГИ
    private async void DeleteService_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isDeleting)
            return;

        if (sender is not Button button ||
            button.DataContext is not SalonService service)
            return;

        if (DataContext is not ServicesViewModel vm)
            return;

        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;

        bool confirmed = await ShowConfirmation(
            owner,
            $"Видалити послугу «{service.ServiceName}»?\n\n" +
            "Цю дію неможливо скасувати. " +
            "Послуги, використані в записах клієнтів, " +
            "не можна видалити."
        );

        if (!confirmed)
            return;

        _isDeleting = true;
        button.IsEnabled = false;

        try
        {
            var result =
                await vm.DeleteServiceAsync(service.ServiceId);

            await vm.LoadDataAsync();

            await ShowMessage(
                owner,
                result.Success ? "Успішно" : "Видалення неможливе",
                result.Message);
        }
        finally
        {
            button.IsEnabled = true;
            _isDeleting = false;
        }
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

    // ПІДТВЕРДЖЕННЯ ВИДАЛЕННЯ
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
