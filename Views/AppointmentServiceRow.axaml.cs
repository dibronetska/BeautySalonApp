
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BeautySalonApp.Models;

namespace BeautySalonApp.Views;

public partial class AppointmentServiceRow : UserControl
{
    private readonly List<Master> _masters = new();

    private Master? _selectedMaster;
    private bool _updatingMaster;

    public event EventHandler? Changed;
    public event EventHandler? RemoveRequested;

    public SalonService? SelectedService =>
        ServiceBox.SelectedItem as SalonService;

    public Master? SelectedMaster => _selectedMaster;

    public string TimeText => StartTimeBox.Text ?? "";

    public AppointmentServiceRow()
    {
        InitializeComponent();
    }

    public void Configure(
        int number,
        IReadOnlyList<SalonService> services,
        IReadOnlyList<Master> masters,
        string suggestedTime)
    {
        RowTitle.Text = $"Послуга {number}";

        _masters.Clear();
        _masters.AddRange(masters);

        ServiceBox.ItemsSource = services;
        StartTimeBox.Text = suggestedTime;

        if (services.Count > 0)
            ServiceBox.SelectedItem = services[0];
    }

    public void SetNumber(int number)
    {
        RowTitle.Text = $"Послуга {number}";
    }

    private void Service_SelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (ServiceDetailsText is not null)
        {
            var service = SelectedService;

            ServiceDetailsText.Text = service is null
                ? "Послугу не вибрано"
                : $"{service.CategoryName} · " +
                  $"{service.DisplayPrice} · " +
                  $"{service.DisplayDuration}";
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void MasterSearch_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        if (_updatingMaster)
            return;

        _selectedMaster = null;

        if (MasterSelectionText is null ||
            MasterResultsBorder is null ||
            MasterResultsList is null)
        {
            return;
        }

        MasterSelectionText.Text = "Майстра не вибрано";

        string query = MasterSearchBox.Text?.Trim() ?? "";

        MasterResultsList.SelectedItem = null;

        if (query.Length == 0)
        {
            MasterResultsList.ItemsSource = null;
            MasterResultsBorder.IsVisible = false;
            Changed?.Invoke(this, EventArgs.Empty);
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
            MasterSelectionText.Text = "Майстрів не знайдено";

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void MasterResults_SelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (MasterResultsList.SelectedItem is not Master master)
            return;

        _updatingMaster = true;

        try
        {
            _selectedMaster = master;
            MasterSearchBox.Text = master.FullName;

            MasterSelectionText.Text =
                $"Вибрано: {master.FullName}";

            MasterResultsBorder.IsVisible = false;
            MasterResultsList.SelectedItem = null;
        }
        finally
        {
            _updatingMaster = false;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void StartTime_TextChanged(
        object? sender,
        TextChangedEventArgs e)
    {
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Remove_Click(
        object? sender,
        RoutedEventArgs e)
    {
        RemoveRequested?.Invoke(this, EventArgs.Empty);
    }
}
