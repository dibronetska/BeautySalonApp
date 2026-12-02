
using System;
using System.ComponentModel;
using System.Windows.Input;

namespace BeautySalonApp.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private string _pageTitle = "Головна";

    private string _pageDescription =
        "Аналітика та показники діяльності салону краси";

    private object _currentPage =
        new AnalyticsDashboardViewModel();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string PageTitle
    {
        get => _pageTitle;
        private set
        {
            _pageTitle = value;
            OnPropertyChanged(nameof(PageTitle));
        }
    }

    public string PageDescription
    {
        get => _pageDescription;
        private set
        {
            _pageDescription = value;
            OnPropertyChanged(nameof(PageDescription));
        }
    }

    public object CurrentPage
    {
        get => _currentPage;
        private set
        {
            _currentPage = value;
            OnPropertyChanged(nameof(CurrentPage));
        }
    }

    public ICommand NavigateCommand { get; }

    public MainViewModel()
    {
        NavigateCommand = new RelayCommand(Navigate);
    }

    private void Navigate(object? parameter)
    {
        string section = parameter?.ToString() ?? "";

        switch (section)
        {
            case "dashboard":
                SetPage(
                    "Головна",
                    "Аналітика та показники діяльності салону краси",
                    new AnalyticsDashboardViewModel()
                );
                break;

            case "clients":
                SetPage(
                    "Клієнти",
                    "Облік клієнтів салону краси",
                    new ClientsViewModel()
                );
                break;

            case "masters":
                SetPage(
                    "Майстри",
                    "Управління працівниками салону",
                    new MastersViewModel()
                );
                break;

            case "services":
                SetPage(
                    "Послуги",
                    "Категорії, ціни та тривалість послуг",
                    new ServicesViewModel()
                );
                break;

            case "appointments":
                SetPage(
                    "Записи",
                    "Планування та облік відвідувань",
                    new AppointmentsViewModel()
                );
                break;

            case "payments":
                SetPage(
                    "Платежі",
                    "Реєстрація оплат та облік надходжень",
                    new PaymentsViewModel()
                );
                break;
        }
    }

    private void SetPage(
        string title,
        string description,
        object page)
    {
        PageTitle = title;
        PageDescription = description;
        CurrentPage = page;
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName)
        );
    }
}
