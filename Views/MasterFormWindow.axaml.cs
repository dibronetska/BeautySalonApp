
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class MasterFormWindow : Window
{
    private readonly MastersViewModel? _viewModel;
    private readonly Master? _editingMaster;
    private bool _isSaving;

    public MasterFormWindow()
    {
        InitializeComponent();
    }

    public MasterFormWindow(
        MastersViewModel viewModel,
        Master? editingMaster = null) : this()
    {
        _viewModel = viewModel;
        _editingMaster = editingMaster;

        if (_editingMaster is null)
        {
            Title = "Новий майстер";
            FormHeading.Text = "Додавання майстра";
        }
        else
        {
            Title = "Редагування майстра";
            FormHeading.Text = "Редагування майстра";

            FirstNameBox.Text = _editingMaster.FirstName;
            LastNameBox.Text = _editingMaster.LastName;
            SpecializationBox.Text =
                _editingMaster.Specialization;
            PhoneBox.Text = _editingMaster.Phone;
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
            ErrorText.Text = "Не налаштовано форму майстра.";
            return;
        }

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        try
        {
            (bool Success, string Message) result;

            if (_editingMaster is null)
            {
                result = await _viewModel.AddMasterAsync(
                    FirstNameBox.Text,
                    LastNameBox.Text,
                    SpecializationBox.Text,
                    PhoneBox.Text
                );
            }
            else
            {
                result = await _viewModel.UpdateMasterAsync(
                    _editingMaster.MasterId,
                    FirstNameBox.Text,
                    LastNameBox.Text,
                    SpecializationBox.Text,
                    PhoneBox.Text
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
