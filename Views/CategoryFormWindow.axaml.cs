
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class CategoryFormWindow : Window
{
    private readonly ServicesViewModel? _viewModel;
    private readonly ServiceCategory? _editingCategory;
    private bool _isSaving;

    public CategoryFormWindow()
    {
        InitializeComponent();
    }

    public CategoryFormWindow(
        ServicesViewModel viewModel,
        ServiceCategory? editingCategory = null) : this()
    {
        _viewModel = viewModel;
        _editingCategory = editingCategory;

        if (_editingCategory is null)
        {
            Title = "Нова категорія";
            FormHeading.Text = "Додавання категорії";
        }
        else
        {
            Title = "Редагування категорії";
            FormHeading.Text = "Редагування категорії";

            CategoryNameBox.Text =
                _editingCategory.CategoryName;

            DescriptionBox.Text =
                _editingCategory.Description;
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
            ErrorText.Text = "Не налаштовано форму категорії.";
            return;
        }

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        try
        {
            (bool Success, string Message) result;

            if (_editingCategory is null)
            {
                result = await _viewModel.AddCategoryAsync(
                    CategoryNameBox.Text,
                    DescriptionBox.Text
                );
            }
            else
            {
                result = await _viewModel.UpdateCategoryAsync(
                    _editingCategory.CategoryId,
                    CategoryNameBox.Text,
                    DescriptionBox.Text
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
