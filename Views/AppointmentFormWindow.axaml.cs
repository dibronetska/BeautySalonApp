
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class AppointmentFormWindow : Window
{
    private readonly AppointmentsViewModel? _viewModel;

    private readonly List<Client> _clients = new();
    private readonly List<Master> _masters = new();
    private readonly List<SalonService> _services = new();

    private readonly List<AppointmentServiceRow> _rows = new();

    private Client? _selectedClient;

    private bool _loaded;
    private bool _isSaving;
    private bool _updatingClient;

    public AppointmentFormWindow()
    {
        InitializeComponent();
        Opened += WindowOpened;
    }

    public AppointmentFormWindow(
        AppointmentsViewModel viewModel) : this()
    {
        _viewModel = viewModel;

        // Завтрашній день, щоб тестовий запис
        // не створювався випадково в минулому.
        DateBox.Text =
            DateTime.Today.AddDays(1).ToString("dd.MM.yyyy");
    }

    private async void WindowOpened(
        object? sender,
        EventArgs e)
    {
        if (_loaded || _viewModel is null)
            return;

        _loaded = true;
        SaveButton.IsEnabled = false;

        try
        {
            var data = await _viewModel.GetFormOptionsAsync();

            _clients.AddRange(data.Clients);
            _masters.AddRange(data.Masters);
            _services.AddRange(data.Services);

            if (_clients.Count == 0 ||
                _masters.Count == 0 ||
                _services.Count == 0)
            {
                LoadingText.Text =
                    "Для створення запису потрібні клієнти, " +
                    "майстри та послуги в базі даних.";
                return;
            }

            LoadingText.Text = "";

            AddRow("10:00");

            SaveButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            LoadingText.Text =
                $"Помилка завантаження: {ex.Message}";
        }
    }

    // ПОШУК КЛІЄНТА
    private void ClientSearch_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        if (_updatingClient)
            return;

        _selectedClient = null;

        if (ClientResultsList is null ||
            ClientResultsBorder is null ||
            ClientSelectionText is null)
        {
            return;
        }

        ClientSelectionText.Text = "Клієнта не вибрано";

        string query = ClientSearchBox.Text?.Trim() ?? "";

        ClientResultsList.SelectedItem = null;

        if (query.Length == 0)
        {
            ClientResultsBorder.IsVisible = false;
            ClientResultsList.ItemsSource = null;
            return;
        }

        var matches = _clients.Where(client =>
            client.FullName.Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || ($"{client.FirstName} {client.LastName}").Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || client.Phone.Contains(
                query, StringComparison.OrdinalIgnoreCase)
        ).Take(8).ToList();

        ClientResultsList.ItemsSource = matches;
        ClientResultsBorder.IsVisible = matches.Count > 0;

        if (matches.Count == 0)
        {
            ClientSelectionText.Text =
                "Клієнтів за цим запитом не знайдено.";
        }
    }

    private void ClientResults_SelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (ClientResultsList.SelectedItem is not Client client)
            return;

        _updatingClient = true;

        try
        {
            _selectedClient = client;

            ClientSearchBox.Text = client.FullName;

            ClientSelectionText.Text =
                $"Вибрано: {client.FullName} · {client.Phone}";

            ClientResultsBorder.IsVisible = false;
            ClientResultsList.SelectedItem = null;
        }
        finally
        {
            _updatingClient = false;
        }
    }

    // ДОДАВАННЯ КАРТКИ ПОСЛУГИ
    private void AddRow(string suggestedTime)
    {
        var row = new AppointmentServiceRow();

        row.Configure(
            _rows.Count + 1,
            _services,
            _masters,
            suggestedTime
        );

        row.Changed += RowChanged;
        row.RemoveRequested += RowRemoveRequested;

        _rows.Add(row);
        ServiceRowsPanel.Children.Add(row);

        UpdateSummary();
    }

    private void AddServiceRow_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_services.Count == 0)
        {
            ErrorText.Text =
                "Спочатку потрібно завантажити послуги.";
            return;
        }

        string suggestedTime = "10:00";

        if (_rows.Count > 0)
        {
            var last = _rows[^1];

            if (DateTime.TryParseExact(
                last.TimeText,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime start))
            {
                int minutes =
                    last.SelectedService?.DurationMinutes ?? 0;

                DateTime next = start.AddMinutes(minutes);

                if (next.Date == start.Date)
                {
                    suggestedTime = next.ToString("HH:mm");
                }
                else
                {
                    suggestedTime = last.TimeText;
                }
            }
        }

        AddRow(suggestedTime);
    }

    // ВИДАЛЕННЯ КАРТКИ
    private void RowRemoveRequested(
        object? sender,
        EventArgs e)
    {
        if (sender is not AppointmentServiceRow row)
            return;

        row.Changed -= RowChanged;
        row.RemoveRequested -= RowRemoveRequested;

        _rows.Remove(row);
        ServiceRowsPanel.Children.Remove(row);

        for (int i = 0; i < _rows.Count; i++)
            _rows[i].SetNumber(i + 1);

        UpdateSummary();
    }

    private void RowChanged(
        object? sender,
        EventArgs e)
    {
        UpdateSummary();
    }

    // ПІДСУМОК
    private void UpdateSummary()
    {
        var selected = _rows
            .Select(row => row.SelectedService)
            .Where(service => service is not null)
            .Cast<SalonService>()
            .ToList();

        decimal price = selected.Sum(s => s.Price);

        long duration = selected.Sum(
            s => (long)s.DurationMinutes);

        int chosenMasters = _rows
            .Where(row => row.SelectedMaster is not null)
            .Select(row => row.SelectedMaster!.MasterId)
            .Distinct()
            .Count();

        SummaryText.Text =
            $"Послуг: {selected.Count}\n" +
            $"Майстрів вибрано: {chosenMasters}\n" +
            $"Загальна вартість: {price:N2} грн\n" +
            $"Сумарна тривалість: {duration} хв";
    }

    // ЗБЕРЕЖЕННЯ ВСІХ КАРТОК
    private async void SaveButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isSaving || _viewModel is null)
            return;

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        try
        {
            if (_selectedClient is null)
            {
                ErrorText.Text =
                    "Знайдіть і виберіть клієнта.";
                return;
            }

            if (_rows.Count == 0)
            {
                ErrorText.Text =
                    "Додайте хоча б одну послугу.";
                return;
            }

            var items = new List<AppointmentDraftItem>();

            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];

                if (row.SelectedService is null)
                {
                    ErrorText.Text =
                        $"Виберіть послугу в блоці №{i + 1}.";
                    return;
                }

                if (row.SelectedMaster is null)
                {
                    ErrorText.Text =
                        $"Виберіть майстра в блоці №{i + 1}.";
                    return;
                }

                items.Add(new AppointmentDraftItem(
                    row.SelectedService.ServiceId,
                    row.SelectedMaster.MasterId,
                    row.TimeText
                ));
            }

            var result = await _viewModel.AddBatchAsync(
                _selectedClient,
                DateBox.Text,
                items,
                NotesBox.Text
            );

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
