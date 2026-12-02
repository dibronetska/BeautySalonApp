
using System;
using Avalonia.Controls;
using BeautySalonApp.Data;
using BeautySalonApp.ViewModels;

namespace BeautySalonApp.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        DataContext = new MainViewModel();

        Opened += OnWindowOpened;
    }

    private async void OnWindowOpened(
        object? sender,
        EventArgs e)
    {
        try
        {
            int clientCount =
                await DatabaseConnection.GetClientCountAsync();

            Title =
                $"BeautySalonApp — Система управління салоном краси";
        }
        catch (Exception ex)
        {
            Title = "BeautySalonApp — Помилка підключення";

            Console.WriteLine(
                $"Помилка PostgreSQL: {ex.Message}");
        }
    }
}
