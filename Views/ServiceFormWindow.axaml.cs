
using System;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class ServiceFormWindow : Window
{
    private readonly ServicesViewModel? _viewModel;
    private readonly SalonService? _editingService;
    private bool _isSaving;

    public ServiceFormWindow()
    {
        InitializeComponent();
    }

    public ServiceFormWindow(
        ServicesViewModel viewModel,
        SalonService? editingService = null) : this()
    {
        _viewModel = viewModel;
        _editingService = editingService;

        CategoryBox.ItemsSource = viewModel.Categories;

        if (editingService is null)
        {
            Title = "Нова послуга";
            FormHeading.Text = "Додавання послуги";

            CategoryBox.SelectedItem =
                viewModel.SelectedCategory;
        }
        else
        {
            Title = "Редагування послуги";
            FormHeading.Text = "Редагування послуги";

            CategoryBox.SelectedItem =
                viewModel.Categories.FirstOrDefault(
                    category =>
                        category.CategoryId ==
                        editingService.CategoryId
                );

            ServiceNameBox.Text =
                editingService.ServiceName;

            PriceBox.Text =
                editingService.Price.ToString(
                    "0.00",
                    CultureInfo.InvariantCulture
                );

            DurationBox.Text =
                editingService.DurationMinutes.ToString();
        }
    }

    private async void SaveButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isSaving)
            return;

        if (_viewModel is null)
        {
            ErrorText.Text = "Не налаштовано форму послуги.";
            return;
        }

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        try
        {
            var category =
                CategoryBox.SelectedItem as ServiceCategory;

            (bool Success, string Message) result;

            if (_editingService is null)
            {
                result = await _viewModel.AddServiceAsync(
                    category,
                    ServiceNameBox.Text,
                    PriceBox.Text,
                    DurationBox.Text
                );
            }
            else
            {
                result = await _viewModel.UpdateServiceAsync(
                    _editingService.ServiceId,
                    category,
                    ServiceNameBox.Text,
                    PriceBox.Text,
                    DurationBox.Text
                );
            }

            if (result.Success)
            {
                Close(true);
                return;
            }

            ErrorText.Text = result.Message;
        }
        catch (Exception ex)
        {
            ErrorText.Text =
                $"Помилка збереження: {ex.Message}";
        }
        finally
        {
            _isSaving = false;
            SaveButton.IsEnabled = true;
        }
    }

    private void CancelButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (!_isSaving)
        {
            Close(false);
        }
    }
}
