
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using BeautySalonApp.Data.Repositories;
using BeautySalonApp.Models;
using Npgsql;

namespace BeautySalonApp.ViewModels;

public class ServicesViewModel : INotifyPropertyChanged
{
    private readonly ServiceRepository _repository = new();

    private string _searchText = "";
    private string _statusMessage = "Завантаження послуг...";
    private bool _isLoading;
    private ServiceCategory? _selectedCategory;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<ServiceCategory> Categories { get; }
        = new();

    public ObservableCollection<SalonService> Services { get; }
        = new();

    public ObservableCollection<SalonService> FilteredServices { get; }
        = new();

    public ICommand RefreshCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
                return;

            _searchText = value ?? "";
            OnPropertyChanged(nameof(SearchText));
            ApplyFilter();
        }
    }

    public ServiceCategory? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (_selectedCategory == value)
                return;

            _selectedCategory = value;
            OnPropertyChanged(nameof(SelectedCategory));
            OnPropertyChanged(nameof(HasSelectedCategory));
            ApplyFilter();
        }
    }

    public bool HasSelectedCategory =>
        SelectedCategory is not null;

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            _statusMessage = value;
            OnPropertyChanged(nameof(StatusMessage));
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            _isLoading = value;
            OnPropertyChanged(nameof(IsLoading));
        }
    }

    public ServicesViewModel()
    {
        RefreshCommand = new RelayCommand(
            _ => _ = LoadDataAsync()
        );

        _ = LoadDataAsync();
    }

    public async Task LoadDataAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        StatusMessage = "Завантаження послуг...";

        try
        {
            int? selectedId = SelectedCategory?.CategoryId;

            var categories = await _repository.GetCategoriesAsync();
            var services = await _repository.GetServicesAsync();

            SelectedCategory = null;
            Categories.Clear();

            foreach (var category in categories)
                Categories.Add(category);

            Services.Clear();

            foreach (var service in services)
                Services.Add(service);

            SelectedCategory = Categories.FirstOrDefault(
                category => category.CategoryId == selectedId
            );

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Не вдалося завантажити каталог: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void ClearCategoryFilter()
    {
        SelectedCategory = null;
    }

    private void ApplyFilter()
    {
        FilteredServices.Clear();

        string search = SearchText.Trim();

        var result = Services.Where(service =>
            (SelectedCategory is null ||
             service.CategoryId == SelectedCategory.CategoryId)
            &&
            (
                search.Length == 0
                || service.ServiceName.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)
                || service.CategoryName.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase)
            )
        );

        foreach (var service in result)
            FilteredServices.Add(service);

        if (Services.Count == 0)
        {
            StatusMessage =
                "У базі даних поки немає послуг.";
        }
        else if (FilteredServices.Count == 0)
        {
            StatusMessage =
                "За вибраними умовами послуг не знайдено.";
        }
        else
        {
            StatusMessage =
                $"Показано послуг: {FilteredServices.Count} із {Services.Count}";
        }
    }

    // ПЕРЕВІРКА КАТЕГОРІЇ
    private static (
        bool Valid,
        string Name,
        string? Description,
        string Error
    ) ValidateCategory(
        string? name,
        string? description)
    {
        name = name?.Trim() ?? "";

        description = string.IsNullOrWhiteSpace(description)
            ? null
            : description.Trim();

        if (name.Length == 0)
            return (false, name, description,
                "Введіть назву категорії.");

        if (name.Length > 100)
            return (false, name, description,
                "Назва категорії не може перевищувати 100 символів.");

        return (true, name, description, "");
    }

    // ДОДАВАННЯ КАТЕГОРІЇ
    public async Task<(bool Success, string Message)>
        AddCategoryAsync(string? categoryName, string? description)
    {
        var data = ValidateCategory(categoryName, description);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            int id = await _repository.AddCategoryAsync(
                data.Name, data.Description);

            return (true, $"Категорію №{id} успішно додано.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return (false, "Категорія з такою назвою вже існує.");
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23502" or "22001")
        {
            return (false, "Дані не відповідають обмеженням бази.");
        }
        catch (Exception ex)
        {
            return (false, $"Помилка додавання категорії: {ex.Message}");
        }
    }

    // РЕДАГУВАННЯ КАТЕГОРІЇ
    public async Task<(bool Success, string Message)>
        UpdateCategoryAsync(
            int categoryId,
            string? categoryName,
            string? description)
    {
        var data = ValidateCategory(categoryName, description);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            bool updated = await _repository.UpdateCategoryAsync(
                categoryId, data.Name, data.Description);

            return updated
                ? (true, "Дані категорії успішно оновлено.")
                : (false, "Категорію не знайдено.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return (false, "Категорія з такою назвою вже існує.");
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23502" or "22001")
        {
            return (false, "Дані не відповідають обмеженням бази.");
        }
        catch (Exception ex)
        {
            return (false, $"Помилка редагування категорії: {ex.Message}");
        }
    }

    // ВИДАЛЕННЯ КАТЕГОРІЇ
    public async Task<(bool Success, string Message)>
        DeleteCategoryAsync(int categoryId)
    {
        try
        {
            if (await _repository.HasServicesAsync(categoryId))
            {
                return (false,
                    "Категорію неможливо видалити, оскільки вона містить послуги.");
            }

            bool deleted =
                await _repository.DeleteCategoryAsync(categoryId);

            return deleted
                ? (true, "Категорію успішно видалено.")
                : (false,
                    "Категорію не видалено. Вона може містити послуги або вже бути видаленою.");
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            return (false,
                "Категорія має пов'язані послуги.");
        }
        catch (Exception ex)
        {
            return (false, $"Помилка видалення категорії: {ex.Message}");
        }
    }

    // ПЕРЕВІРКА ДАНИХ ПОСЛУГИ
    private static (
        bool Valid,
        int CategoryId,
        string Name,
        decimal Price,
        int Duration,
        string Error
    ) ValidateService(
        ServiceCategory? category,
        string? name,
        string? priceText,
        string? durationText)
    {
        name = name?.Trim() ?? "";
        priceText = priceText?.Trim() ?? "";
        durationText = durationText?.Trim() ?? "";

        if (category is null)
        {
            return (false, 0, name, 0, 0,
                "Виберіть категорію послуги.");
        }

        if (name.Length == 0 || name.Length > 100)
        {
            return (false, category.CategoryId, name, 0, 0,
                "Назва послуги повинна містити від 1 до 100 символів.");
        }

        // Приймаємо десяткову кому та крапку,
        // але не допускаємо розділювачів тисяч.
        string normalizedPrice = priceText.Replace(',', '.');

        bool priceValid = decimal.TryParse(
            normalizedPrice,
            NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out decimal price
        );

        if (!priceValid ||
            price < 0 ||
            price > 99999999.99m ||
            decimal.Round(price, 2) != price)
        {
            return (false, category.CategoryId, name, 0, 0,
                "Введіть ціну від 0 до 99999999,99 грн (не більше двох знаків після коми).");
        }

        if (!int.TryParse(durationText, out int duration) ||
            duration <= 0)
        {
            return (false, category.CategoryId, name, price, 0,
                "Тривалість повинна бути цілим числом хвилин, більшим за нуль.");
        }

        return (
            true,
            category.CategoryId,
            name,
            price,
            duration,
            ""
        );
    }

    // ДОДАВАННЯ ПОСЛУГИ
    public async Task<(bool Success, string Message)>
        AddServiceAsync(
            ServiceCategory? category,
            string? serviceName,
            string? priceText,
            string? durationText)
    {
        var data = ValidateService(
            category, serviceName, priceText, durationText);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            int id = await _repository.AddServiceAsync(
                data.CategoryId,
                data.Name,
                data.Price,
                data.Duration
            );

            return (true, $"Послугу №{id} успішно додано.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23505")
        {
            return (false,
                "У цій категорії вже є послуга з такою назвою.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23503")
        {
            return (false,
                "Обраної категорії більше немає в базі даних.");
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23502" or "22001" or "22003")
        {
            return (false,
                "Значення не відповідають обмеженням бази даних.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Не вдалося додати послугу: {ex.Message}");
        }
    }

    // РЕДАГУВАННЯ ПОСЛУГИ
    public async Task<(bool Success, string Message)>
        UpdateServiceAsync(
            int serviceId,
            ServiceCategory? category,
            string? serviceName,
            string? priceText,
            string? durationText)
    {
        var data = ValidateService(
            category, serviceName, priceText, durationText);

        if (!data.Valid)
            return (false, data.Error);

        try
        {
            bool updated = await _repository.UpdateServiceAsync(
                serviceId,
                data.CategoryId,
                data.Name,
                data.Price,
                data.Duration
            );

            return updated
                ? (true, "Дані послуги успішно оновлено.")
                : (false, "Послугу не знайдено в базі даних.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23505")
        {
            return (false,
                "У цій категорії вже є послуга з такою назвою.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23503")
        {
            return (false,
                "Обраної категорії більше немає в базі даних.");
        }
        catch (PostgresException ex)
            when (ex.SqlState is "23514" or "23502" or "22001" or "22003")
        {
            return (false,
                "Значення не відповідають обмеженням бази даних.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Не вдалося оновити послугу: {ex.Message}");
        }
    }

    // ВИДАЛЕННЯ ПОСЛУГИ
    public async Task<(bool Success, string Message)>
        DeleteServiceAsync(int serviceId)
    {
        try
        {
            if (await _repository.IsServiceUsedAsync(serviceId))
            {
                return (false,
                    "Послугу неможливо видалити, оскільки вона використовується в історії записів клієнтів.");
            }

            bool deleted =
                await _repository.DeleteServiceAsync(serviceId);

            return deleted
                ? (true, "Послугу успішно видалено.")
                : (false,
                    "Послугу не видалено. Вона може бути пов'язана із записами або вже видалена.");
        }
        catch (PostgresException ex)
            when (ex.SqlState == "23503")
        {
            return (false,
                "Послуга використовується в записах клієнтів, тому видалення заборонене.");
        }
        catch (Exception ex)
        {
            return (false,
                $"Помилка видалення послуги: {ex.Message}");
        }
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName)
        );
    }
}
