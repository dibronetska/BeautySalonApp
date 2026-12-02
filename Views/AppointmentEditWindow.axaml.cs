
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Data.Repositories;
using BeautySalonApp.Models;
using BeautySalonApp.ViewModels;
using Npgsql;

namespace BeautySalonApp.Views;

public partial class AppointmentEditWindow : Window
{
    private readonly AppointmentsViewModel? _viewModel;
    private readonly Appointment? _appointment;

    private readonly AppointmentEditRepository _repository = new();

    private readonly List<Client> _clients = new();
    private readonly List<Master> _masters = new();

    private readonly List<(SalonService Service, CheckBox Box)>
        _serviceChoices = new();

    private Client? _selectedClient;
    private Master? _selectedMaster;

    private bool _loaded;
    private bool _isSaving;
    private bool _updatingSelection;

    public AppointmentEditWindow()
    {
        InitializeComponent();
        Opened += WindowOpened;
    }

    public AppointmentEditWindow(
        AppointmentsViewModel viewModel,
        Appointment appointment) : this()
    {
        _viewModel = viewModel;
        _appointment = appointment;

        Title = $"Редагування запису №{appointment.AppointmentId}";
        HeadingText.Text =
            $"Редагування запису №{appointment.AppointmentId}";

        DateBox.Text =
            appointment.StartTime.ToString("dd.MM.yyyy");

        TimeBox.Text =
            appointment.StartTime.ToString("HH:mm");

        NotesBox.Text = appointment.Notes;
    }

    private async void WindowOpened(
        object? sender,
        EventArgs e)
    {
        if (_loaded ||
            _viewModel is null ||
            _appointment is null)
        {
            return;
        }

        _loaded = true;
        SaveButton.IsEnabled = false;

        try
        {
            var data = await _viewModel.GetFormOptionsAsync();

            var selectedIds =
                await _repository.GetServiceIdsAsync(
                    _appointment.AppointmentId);

            _clients.AddRange(data.Clients);
            _masters.AddRange(data.Masters);

            var client = _clients.FirstOrDefault(
                c => c.ClientId == _appointment.ClientId);

            var master = _masters.FirstOrDefault(
                m => m.MasterId == _appointment.MasterId);

            if (client is null || master is null)
            {
                throw new InvalidOperationException(
                    "Не вдалося знайти клієнта або майстра запису.");
            }

            SetSelectedClient(client);
            SetSelectedMaster(master);

            ServiceOptionsPanel.Children.Clear();
            _serviceChoices.Clear();

            foreach (var service in data.Services)
            {
                var checkBox = new CheckBox
                {
                    Content =
                        $"{service.CategoryName} — " +
                        $"{service.ServiceName} | " +
                        $"{service.DisplayPrice} | " +
                        $"{service.DisplayDuration}",

                    FontSize = 13,
                    IsChecked = selectedIds.Contains(service.ServiceId)
                };

                checkBox.Click += ServiceSelectionChanged;

                ServiceOptionsPanel.Children.Add(checkBox);
                _serviceChoices.Add((service, checkBox));
            }

            if (selectedIds.Count == 0 ||
                selectedIds.Any(id =>
                    !_serviceChoices.Any(
                        choice => choice.Service.ServiceId == id)))
            {
                throw new InvalidOperationException(
                    "Не вдалося завантажити всі послуги запису.");
            }

            LoadingText.Text = "";
            SaveButton.IsEnabled = true;

            UpdateSummary();
        }
        catch (Exception ex)
        {
            LoadingText.Text =
                $"Не вдалося завантажити запис: {ex.Message}";
        }
    }

    private void SetSelectedClient(Client client)
    {
        _updatingSelection = true;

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
            _updatingSelection = false;
        }
    }

    private void SetSelectedMaster(Master master)
    {
        _updatingSelection = true;

        try
        {
            _selectedMaster = master;

            MasterSearchBox.Text = master.FullName;

            MasterSelectionText.Text =
                $"Вибрано: {master.FullName} · " +
                master.Specialization;

            MasterResultsBorder.IsVisible = false;
            MasterResultsList.SelectedItem = null;
        }
        finally
        {
            _updatingSelection = false;
        }
    }

    private void ClientSearch_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        if (_updatingSelection ||
            ClientResultsList is null ||
            ClientResultsBorder is null ||
            ClientSelectionText is null)
        {
            return;
        }

        _selectedClient = null;
        ClientSelectionText.Text = "Клієнта не вибрано";
        ClientResultsList.SelectedItem = null;

        string query = ClientSearchBox.Text?.Trim() ?? "";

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
                "Клієнтів не знайдено.";
        }
    }

    private void ClientResults_SelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (ClientResultsList.SelectedItem is Client client)
        {
            SetSelectedClient(client);
        }
    }

    private void MasterSearch_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        if (_updatingSelection ||
            MasterResultsList is null ||
            MasterResultsBorder is null ||
            MasterSelectionText is null)
        {
            return;
        }

        _selectedMaster = null;
        MasterSelectionText.Text = "Майстра не вибрано";
        MasterResultsList.SelectedItem = null;

        string query = MasterSearchBox.Text?.Trim() ?? "";

        if (query.Length == 0)
        {
            MasterResultsBorder.IsVisible = false;
            MasterResultsList.ItemsSource = null;
            return;
        }

        var matches = _masters.Where(master =>
            master.FullName.Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || ($"{master.FirstName} {master.LastName}").Contains(
                query, StringComparison.OrdinalIgnoreCase)
            || (master.Phone?.Contains(
                query, StringComparison.OrdinalIgnoreCase) ?? false)
            || master.Specialization.Contains(
                query, StringComparison.OrdinalIgnoreCase)
        ).Take(8).ToList();

        MasterResultsList.ItemsSource = matches;
        MasterResultsBorder.IsVisible = matches.Count > 0;

        if (matches.Count == 0)
        {
            MasterSelectionText.Text =
                "Майстрів не знайдено.";
        }
    }

    private void MasterResults_SelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (MasterResultsList.SelectedItem is Master master)
        {
            SetSelectedMaster(master);
        }
    }

    private void ServiceSelectionChanged(
        object? sender,
        RoutedEventArgs e)
    {
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var selected = _serviceChoices
            .Where(item => item.Box.IsChecked == true)
            .Select(item => item.Service)
            .ToList();

        decimal price =
            selected.Sum(service => service.Price);

        long duration =
            selected.Sum(service =>
                (long)service.DurationMinutes);

        SummaryText.Text =
            $"Послуг: {selected.Count}\n" +
            $"Загальна вартість: {price:N2} грн\n" +
            $"Загальна тривалість: {duration} хв";
    }

    private async void SaveButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (_isSaving || _appointment is null)
            return;

        _isSaving = true;
        SaveButton.IsEnabled = false;
        ErrorText.Text = "";

        bool saved = false;

        try
        {
            if (_selectedClient is null)
            {
                ErrorText.Text = "Виберіть клієнта.";
                return;
            }

            if (_selectedMaster is null)
            {
                ErrorText.Text = "Виберіть майстра.";
                return;
            }

            var selectedIds = _serviceChoices
                .Where(item => item.Box.IsChecked == true)
                .Select(item => item.Service.ServiceId)
                .ToArray();

            if (selectedIds.Length == 0)
            {
                ErrorText.Text =
                    "Виберіть хоча б одну послугу.";
                return;
            }

            if (!DateTime.TryParseExact(
                DateBox.Text?.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime date))
            {
                ErrorText.Text =
                    "Дата повинна мати формат ДД.ММ.РРРР.";
                return;
            }

            if (!DateTime.TryParseExact(
                TimeBox.Text?.Trim(),
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime time))
            {
                ErrorText.Text =
                    "Час повинен мати формат ГГ:ХХ.";
                return;
            }

            DateTime startTime =
                date.Date.Add(time.TimeOfDay);

            if (startTime < DateTime.Now)
            {
                ErrorText.Text =
                    "Запланований запис не може починатися в минулому.";
                return;
            }

            string? notes =
                string.IsNullOrWhiteSpace(NotesBox.Text)
                    ? null
                    : NotesBox.Text.Trim();

            await _repository.UpdateAsync(
                _appointment.AppointmentId,
                _selectedClient.ClientId,
                _selectedMaster.MasterId,
                startTime,
                selectedIds,
                notes
            );

            saved = true;
        }
        catch (PostgresException ex) when (ex.SqlState == "23P01")
        {
            ErrorText.Text =
                "Обраний майстер уже має запис на цей час.";
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            ErrorText.Text =
                "Клієнт, майстер або послуга більше не існує.";
        }
        catch (PostgresException ex) when (ex.SqlState == "P0001")
        {
            ErrorText.Text =
                "Операцію заборонено правилами бази даних.";
        }
        catch (Exception ex)
        {
            ErrorText.Text =
                $"Не вдалося зберегти зміни: {ex.Message}";
        }
        finally
        {
            _isSaving = false;

            if (!saved)
                SaveButton.IsEnabled = true;
        }

        if (saved)
            Close(true);
    }

    private void CancelButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        if (!_isSaving)
            Close(false);
    }
}
