
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class ClientFormWindow : Window
{
    private readonly ClientsViewModel? _viewModel;
    private readonly Client? _editingClient;
    private bool _isSaving;

    public ClientFormWindow()
    {
        InitializeComponent();
    }

    public ClientFormWindow(
        ClientsViewModel viewModel,
        Client? editingClient = null) : this()
    {
        _viewModel = viewModel;
        _editingClient = editingClient;

        if (_editingClient is null)
        {
            Title = "Новий клієнт";
            FormHeading.Text = "Додавання клієнта";
        }
        else
        {
            Title = "Редагування клієнта";
            FormHeading.Text = "Редагування клієнта";

            FirstNameBox.Text = _editingClient.FirstName;
            LastNameBox.Text = _editingClient.LastName;
            PhoneBox.Text = _editingClient.Phone;
            EmailBox.Text = _editingClient.Email;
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
            ErrorText.Text = "Не налаштовано форму клієнта.";
            return;
        }

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        try
        {
            (bool Success, string Message) result;

            if (_editingClient is null)
            {
                result = await _viewModel.AddClientAsync(
                    FirstNameBox.Text,
                    LastNameBox.Text,
                    PhoneBox.Text,
                    EmailBox.Text
                );
            }
            else
            {
                result = await _viewModel.UpdateClientAsync(
                    _editingClient.ClientId,
                    FirstNameBox.Text,
                    LastNameBox.Text,
                    PhoneBox.Text,
                    EmailBox.Text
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
            Close(false);
    }
}
