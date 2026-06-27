using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;
using KursMVVM.Models;
using KursMVVM.Services;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class CalculatorViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;

    public ObservableCollection<Client> Clients { get; } = new();
    public ObservableCollection<GasStation> GasStations { get; } = new();
    public ObservableCollection<Fuel> Fuels { get; } = new();

    private Client? _selectedClient;
    private GasStation? _selectedGasStation;
    private Fuel? _selectedFuel;
    private double _quantity;
    private double _fuelPrice;
    private string _fuelUnit = string.Empty;
    private string _resultText = "Заполните все поля для расчета";
    private string _statusMessage = string.Empty;

    public Client? SelectedClient
    {
        get => _selectedClient;
        set { this.RaiseAndSetIfChanged(ref _selectedClient, value); }
    }

    public GasStation? SelectedGasStation
    {
        get => _selectedGasStation;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedGasStation, value);
            if (value != null)
            {
                var availableFuels = _dbService.GetFuelsByStation(value.StationId);
                Fuels.Clear();
                foreach (var f in availableFuels) Fuels.Add(f);
                SelectedFuel = null;
            }
            Calculate();
        }
    }

    public Fuel? SelectedFuel
    {
        get => _selectedFuel;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedFuel, value);
            if (value != null)
            {
                FuelPrice = value.Price;
                FuelUnit = value.Unit;
            }
            else
            {
                FuelPrice = 0;
                FuelUnit = string.Empty;
            }
            Calculate();
        }
    }

    public double Quantity
    {
        get => _quantity;
        set { this.RaiseAndSetIfChanged(ref _quantity, value); Calculate(); }
    }

    public double FuelPrice
    {
        get => _fuelPrice;
        private set { this.RaiseAndSetIfChanged(ref _fuelPrice, value); Calculate(); }
    }

    public string FuelUnit
    {
        get => _fuelUnit;
        private set { this.RaiseAndSetIfChanged(ref _fuelUnit, value); Calculate(); }
    }

    public double TotalAmount => Quantity * FuelPrice;

    public string ResultText
    {
        get => _resultText;
        private set => this.RaiseAndSetIfChanged(ref _resultText, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsAdmin => _authService.IsAdmin;

    public ReactiveCommand<Unit, Unit> CalculateCommand { get; }
    public ReactiveCommand<Unit, Unit> CreateSaleCommand { get; }

    public CalculatorViewModel(DataBaseService dbService, AuthService authService)
    {
        _dbService = dbService;
        _authService = authService;

        CalculateCommand = ReactiveCommand.Create(Calculate);
        CreateSaleCommand = ReactiveCommand.CreateFromTask(CreateSaleAsync);

        _ = LoadDataSafeAsync();
    }

    public async Task LoadDataSafeAsync()
    {
        try
        {
            await Task.Run(() =>
            {
                var clients = _dbService.GetAllClients();
                var stations = _dbService.GetAllGasStations();
                var fuels = _dbService.GetAllFuels();

                Clients.Clear();
                GasStations.Clear();
                Fuels.Clear();

                foreach (var c in clients) Clients.Add(c);
                foreach (var s in stations) GasStations.Add(s);
                foreach (var f in fuels) Fuels.Add(f);

                SelectedClient = Clients.FirstOrDefault();
                SelectedGasStation = GasStations.FirstOrDefault();
                SelectedFuel = Fuels.FirstOrDefault();
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Calculator LoadData ERROR: {ex}");
        }
    }

    private void Calculate()
    {
        if (SelectedClient is null || SelectedGasStation is null || SelectedFuel is null || Quantity <= 0)
        {
            ResultText = "Заполните все поля для расчета";
            return;
        }

        ResultText = $"Продажа {Quantity:N2} {FuelUnit} {SelectedFuel.FuelType} по {FuelPrice:N2} руб. = {TotalAmount:N2} руб.";
    }

    private async Task CreateSaleAsync()
    {
        if (SelectedClient is null || SelectedGasStation is null || SelectedFuel is null || Quantity <= 0)
        {
            StatusMessage = "Ошибка: заполните все поля";
            return;
        }

        var sale = new Sale
        {
            SaleDate = DateTime.Now.Date,
            CardNumber = SelectedClient.CardNumber,
            StationId = SelectedGasStation.StationId,
            FuelId = SelectedFuel.FuelId,
            Quantity = Quantity
        };

        try
        {
            await Task.Run(() =>
            {
                _dbService.AddSale(sale);
                _dbService.LogAudit(_authService.CurrentUserName, "CREATE_SALE",
                    $"Создана продажа: {SelectedClient.FullName}, {SelectedGasStation.Address}, {SelectedFuel.FuelType}, {Quantity:N2} {FuelUnit}");
            });

            StatusMessage = "Продажа успешно создана!";
            Quantity = 0;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка: {ex.Message}";
        }
    }
}
