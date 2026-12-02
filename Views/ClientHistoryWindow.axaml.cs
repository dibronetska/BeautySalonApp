
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Data.Repositories;
using BeautySalonApp.Models;

namespace BeautySalonApp.Views;

public partial class ClientHistoryWindow :
    Window, INotifyPropertyChanged
{
    private readonly ClientRepository _repository = new();
    private Client? _client;

    private string _statusMessage = "Завантаження історії...";
    private string _clientName = "";

    // НОВЕ: ПІДСУМКОВА СУМА
    private string _totalCompletedVisitsText = "0,00 грн";

    public new event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<ClientVisit> Visits { get; } = new();

    public string ClientName
    {
        get => _clientName;
        private set
        {
            _clientName = value;

            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(nameof(ClientName)));
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            _statusMessage = value;

            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(nameof(StatusMessage)));
        }
    }

    // НОВЕ: ТЕКСТ ПІДСУМКОВОЇ ВАРТОСТІ
    public string TotalCompletedVisitsText
    {
        get => _totalCompletedVisitsText;
        private set
        {
            _totalCompletedVisitsText = value;

            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(
                    nameof(TotalCompletedVisitsText)));
        }
    }

    public ClientHistoryWindow()
    {
        InitializeComponent();
        DataContext = this;
        Opened += OnOpened;
    }

    public ClientHistoryWindow(Client client) : this()
    {
        _client = client;
        ClientName = client.FullName;
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_client is null)
        {
            StatusMessage = "Клієнта не вибрано.";
            return;
        }

        try
        {
            // 1. ЗАВАНТАЖЕННЯ ІСТОРІЇ
            var history = await _repository.GetHistoryAsync(
                _client.ClientId);

            Visits.Clear();

            foreach (var visit in history)
            {
                Visits.Add(visit);
            }

            // 2. ПІДРАХУНОК ЗАГАЛЬНОЇ ВАРТОСТІ
            decimal totalCompletedVisits =
                await _repository.GetCompletedVisitsTotalAsync(
                    _client.ClientId);

            TotalCompletedVisitsText =
                $"{totalCompletedVisits:N2} грн";

            // 3. ПОВІДОМЛЕННЯ ПРО КІЛЬКІСТЬ ЗАПИСІВ
            StatusMessage = Visits.Count == 0
                ? "Цей клієнт ще не має записів на відвідування."
                : $"Кількість записів: {Visits.Count}";
        }
        catch (Exception ex)
        {
            TotalCompletedVisitsText = "—";

            StatusMessage =
                $"Не вдалося завантажити історію: {ex.Message}";
        }
    }

    private void CloseButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        Close();
    }
}
