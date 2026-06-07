using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using Dapper;
using Microsoft.Data.Sqlite;
using ValidationDbDemo.Commands;
using ValidationDbDemo.Models;

namespace ValidationDbDemo.ViewModels
{
    public class ViewModel : INotifyPropertyChanged, INotifyDataErrorInfo
    {
        private readonly Dictionary<string, List<string>> _errors = new();
        private readonly string _connectionString = "Data Source=app.db";

        public event PropertyChangedEventHandler? PropertyChanged;
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

        public ObservableCollection<Product> Products { get; } = new();
        public ObservableCollection<Customer> Customers { get; } = new(); // теперь используется

        public ICommand LoadProductsCommand { get; }
        public ICommand LoadCustomersCommand { get; }
        public ICommand AddProductCommand { get; }
        public ICommand UpdateProductCommand { get; }
        public ICommand DeleteProductCommand { get; }
        public ICommand AddCustomerCommand { get; }
        public ICommand ClearInputCommand { get; }

        public ViewModel()
        {
            LoadProductsCommand = new AsyncRelayCommand(LoadProductsAsync);
            LoadCustomersCommand = new AsyncRelayCommand(LoadCustomersAsync);
            AddProductCommand = new AsyncRelayCommand(AddProductAsync);
            UpdateProductCommand = new AsyncRelayCommand(UpdateProductAsync);
            DeleteProductCommand = new AsyncRelayCommand(DeleteProductAsync);
            AddCustomerCommand = new AsyncRelayCommand(AddCustomerAsync);
            ClearInputCommand = new AsyncRelayCommand(ClearInputAsync);

            _ = InitializeAsync();
        }

       
        private string _name = "";
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); ValidateName(); }
        }

        private string _category = "";
        public string Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); ValidateCategory(); }
        }

        private string _priceText = "";
        public string PriceText
        {
            get => _priceText;
            set { _priceText = value; OnPropertyChanged(); ValidatePrice(); }
        }

        private string _fullName = "";
        public string FullName
        {
            get => _fullName;
            set { _fullName = value; OnPropertyChanged(); ValidateFullName(); }
        }

        private string _email = "";
        public string Email
        {
            get => _email;
            set { _email = value; OnPropertyChanged(); ValidateEmail(); }
        }

        private string _ageText = "";
        public string AgeText
        {
            get => _ageText;
            set { _ageText = value; OnPropertyChanged(); ValidateAge(); }
        }

        private string _info = "";
        public string Info
        {
            get => _info;
            set { _info = value; OnPropertyChanged(); }
        }

        private bool _isLoading;
        public bool IsLoading
        {
            get => _isLoading;
            set { _isLoading = value; OnPropertyChanged(); }
        }

        private Product? _selectedProduct;
        public Product? SelectedProduct
        {
            get => _selectedProduct;
            set
            {
                _selectedProduct = value;
                OnPropertyChanged();
                if (value != null)
                {
                    Name = value.Name;
                    Category = value.Category;
                    PriceText = value.Price.ToString();
                }
            }
        }

       
        public bool HasErrors => _errors.Count > 0;
        public IEnumerable GetErrors(string? propertyName)
        {
            if (propertyName == null) return Array.Empty<string>();
            return _errors.TryGetValue(propertyName, out var errors) ? errors : Array.Empty<string>();
        }

        private void AddError(string propertyName, string error)
        {
            if (!_errors.ContainsKey(propertyName))
                _errors[propertyName] = new List<String>();
            _errors[propertyName].Add(error);
            ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
            OnPropertyChanged(nameof(HasErrors));
        }

        private void ClearErrors(string propertyName)
        {
            if (_errors.Remove(propertyName))
            {
                ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
                OnPropertyChanged(nameof(HasErrors));
            }
        }

        private void ValidateName()
        {
            ClearErrors(nameof(Name));
            if (string.IsNullOrEmpty(Name))
                AddError(nameof(Name), "Название товара обязательно");
            else if (Name.Length < 3)
                AddError(nameof(Name), "Минимум 3 символа");
        }

        private void ValidateCategory()
        {
            ClearErrors(nameof(Category));
            if (string.IsNullOrEmpty(Category))
                AddError(nameof(Category), "Категория обязательна");
        }

        private void ValidatePrice()
        {
            ClearErrors(nameof(PriceText));
            if (string.IsNullOrWhiteSpace(PriceText))
                AddError(nameof(PriceText), "Цена обязательна");
            else if (!double.TryParse(PriceText, out double price))
                AddError(nameof(PriceText), "Цена должна быть числом");
            else if (price <= 0)
                AddError(nameof(PriceText), "Цена должна быть больше 0");
            else if (price > 1000000)
                AddError(nameof(PriceText), "Товар слишком дорогой");
        }

        private void ValidateFullName()
        {
            ClearErrors(nameof(FullName));
            if (string.IsNullOrEmpty(FullName))
                AddError(nameof(FullName), "ФИО обязательно");
            else if (FullName.Length < 3)
                AddError(nameof(FullName), "Минимум 3 символа");
        }

        private void ValidateEmail()
        {
            ClearErrors(nameof(Email));
            if (string.IsNullOrEmpty(Email))
                AddError(nameof(Email), "Email обязателен");
        }

        private void ValidateAge()
        {
            ClearErrors(nameof(AgeText));
            if (string.IsNullOrWhiteSpace(AgeText))
                AddError(nameof(AgeText), "Возраст обязателен");
            else if (!int.TryParse(AgeText, out int age))
                AddError(nameof(AgeText), "Возраст должен быть числом");
            else if (age < 1)
                AddError(nameof(AgeText), "Возраст должен быть от 1 года");
            else if (age > 120)
                AddError(nameof(AgeText), "Возраст не может превышать 120 лет");
        }

        private void ValidateAll()
        {
            ValidateName();
            ValidateCategory();
            ValidatePrice();
        }

        private void ValidateAllCustomer()
        {
            ValidateFullName();
            ValidateEmail();
            ValidateAge();
        }

       
        private async Task InitializeAsync()
        {
            await CreateDatabaseAsync();
            await LoadProductsAsync();
            await LoadCustomersAsync();
        }

        private async Task CreateDatabaseAsync()
        {
            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            
            const string createProducts = @"
                CREATE TABLE IF NOT EXISTS Products (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    Category TEXT NOT NULL,
                    Price REAL NOT NULL
                )";
            await connection.ExecuteAsync(createProducts);

            var productCount = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Products");
            if (productCount == 0)
            {
                await connection.ExecuteAsync(@"
                    INSERT INTO Products (Name, Category, Price) VALUES
                    ('Ноутбук', 'Компьютеры и ноутбуки', 85000),
                    ('Мышь', 'Периферия', 3000),
                    ('Клавиатура', 'Периферия', 5000)");
            }
        }

       
        private async Task LoadProductsAsync()
        {
            IsLoading = true;
            Info = "Загрузка товаров...";

            using var connection = new SqliteConnection(_connectionString);
            var products = await connection.QueryAsync<Product>("SELECT * FROM Products ORDER BY Id");

            Products.Clear();
            foreach (var p in Products)
            {
                Products.Add(p);
            }
            Info = $"Загружено товаров: {Products.Count}";
            IsLoading = false;
        }

        private async Task AddProductAsync()
        {
            ValidateAll();
            if (HasErrors)
            {
                Info = "Исправьте ошибки перед добавлением";
                return;
            }

            double price = double.Parse(PriceText);
            IsLoading = true;
            Info = "Добавление товара...";

            using var connection = new SqliteConnection(_connectionString);
            const string sql = "INSERT INTO Products (Name, Category, Price) VALUES (@Name, @Category, @Price)";
            await connection.ExecuteAsync(sql, new { Name, Category, Price = price });

            
            await LoadProductsAsync();
            Info = "Товар добавлен";
            IsLoading = false;
        }

        private async Task UpdateProductAsync()
        {
            if (SelectedProduct == null)
            {
                Info = "Выберите товар для изменения";
                return;
            }
            ValidateAll();
            if (HasErrors)
            {
                Info = "Исправьте ошибки перед обновлением";
                return;
            }

            double price = double.Parse(PriceText);
            IsLoading = true;
            Info = "Обновление...";

            using var connection = new SqliteConnection(_connectionString);
            const string sql = "UPDATE Products SET Name = @Name, Category = @Category, Price = @Price WHERE Id = @Id";
            int rows = await connection.ExecuteAsync(sql, new { Name, Category, Price = price, Id = SelectedProduct.Id });

            if (rows == 0)
                Info = "Товар не найден";
            else
            {
                await ClearInputAsync();
                await LoadProductsAsync();
                Info = "Товар обновлён";
            }
            IsLoading = false;
        }

        private async Task DeleteProductAsync()
        {
            if (SelectedProduct == null)
            {
                Info = "Выберите товар для удаления";
                return;
            }

            IsLoading = true;
            Info = "Удаление...";

            using var connection = new SqliteConnection(_connectionString);
            int rows = await connection.ExecuteAsync("DELETE FROM Products WHERE Id = @Id", new { SelectedProduct.Id });

            if (rows == 0)
                Info = "Товар не найден";
            else
            {
                await ClearInputAsync();
                await LoadProductsAsync();
                Info = "Товар удалён";
            }
            IsLoading = false;
        }

      
        private async Task LoadCustomersAsync()
        {
            using var connection = new SqliteConnection(_connectionString);
            var customers = await connection.QueryAsync<Customer>("SELECT * FROM Customers ORDER BY Id");
            Customers.Clear();
            foreach (var c in customers)
                Customers.Add(c);
        }

        private async Task AddCustomerAsync()
        {
            ValidateAllCustomer();
            if (HasErrors)
            {
                Info = "Исправьте ошибки перед добавлением клиента";
                return;
            }

            int age = int.Parse(AgeText);
            IsLoading = true;
            Info = "Добавление клиента...";

            using var connection = new SqliteConnection(_connectionString);
            const string sql = "INSERT INTO Customers (FullName, Email, Age) VALUES (@FullName, @Email, @Age)";
            await connection.ExecuteAsync(sql, new { FullName, Email, Age = age });

            await ClearInputAsync();
            await LoadCustomersAsync();
            Info = "Клиент добавлен";
            IsLoading = false;
        }

      
        private Task ClearInputAsync()
        {
            Name = "";
            Category = "";
            PriceText = "";
            FullName = "";
            Email = "";
            AgeText = "";
            SelectedProduct = null;

            ClearErrors(nameof(Name));
            ClearErrors(nameof(Category));
            ClearErrors(nameof(PriceText));
            ClearErrors(nameof(FullName));
            ClearErrors(nameof(Email));
            ClearErrors(nameof(AgeText));
            Info = "Поля очищены";
            return Task.CompletedTask;
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}