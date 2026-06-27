using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Threading.Tasks;
using KursMVVM.Models;
using KursMVVM.Services;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class FuelsViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private ObservableCollection<Fuel> _fuels = new();
    private Fuel? _selectedFuel;
    private string _newFuelType = string.Empty;
    private string _newUnit = string.Empty;
    private double _newPrice;
    private string _statusMessage = string.Empty;

    public ObservableCollection<Fuel> Fuels
    {
        get => _fuels;
        private set => this.RaiseAndSetIfChanged(ref _fuels, value);
    }

    public Fuel? SelectedFuel
    {
        get => _selectedFuel;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedFuel, value);
            if (value != null)
            {
                NewFuelType = value.FuelType;
                NewUnit = value.Unit;
                NewPrice = value.Price;
            }
        }
    }

    public string NewFuelType
    {
        get => _newFuelType;
        set => this.RaiseAndSetIfChanged(ref _newFuelType, value);
    }

    public string NewUnit
    {
        get => _newUnit;
        set => this.RaiseAndSetIfChanged(ref _newUnit, value);
    }

    public double NewPrice
    {
        get => _newPrice;
        set => this.RaiseAndSetIfChanged(ref _newPrice, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsAdmin => _authService.IsAdmin;

    public ReactiveCommand<Unit, Unit> LoadCommand { get; }
    public ReactiveCommand<Unit, Unit> AddCommand { get; }
    public ReactiveCommand<Unit, Unit> UpdateCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteCommand { get; }
    public ReactiveCommand<Unit, Unit> ClearCommand { get; }

    public FuelsViewModel(DataBaseService dbService, AuthService authService)
    {
        _dbService = dbService;
        _authService = authService;

        LoadCommand = ReactiveCommand.CreateFromTask(LoadAsync);
        AddCommand = ReactiveCommand.CreateFromTask(AddAsync);
        UpdateCommand = ReactiveCommand.CreateFromTask(UpdateAsync);
        DeleteCommand = ReactiveCommand.CreateFromTask(DeleteAsync);
        ClearCommand = ReactiveCommand.Create(ClearFields);
    }

    private async Task LoadAsync()
    {
        await Task.Run(() =>
        {
            var fuels = _dbService.GetAllFuels();
            Fuels = new ObservableCollection<Fuel>(fuels);
            StatusMessage = $"Загружено видов топлива: {fuels.Count}";
        });
    }

    private async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(NewFuelType) || string.IsNullOrWhiteSpace(NewUnit))
        { StatusMessage = "Ошибка: заполните вид топлива и единицу измерения"; return; }
        if (NewPrice <= 0)
        { StatusMessage = "Ошибка: цена должна быть > 0"; return; }

        var fuel = new Fuel { FuelType = NewFuelType.Trim(), Unit = NewUnit.Trim(), Price = NewPrice };
        await Task.Run(() =>
        {
            _dbService.AddFuel(fuel);
            _dbService.LogAudit(_authService.CurrentUserName, "ADD_FUEL", $"Добавлен вид топлива: {fuel.FuelType}");
        });
        await LoadAsync();
        ClearFields();
        StatusMessage = "Вид топлива добавлен";
    }

    private async Task UpdateAsync()
    {
        if (SelectedFuel is null) return;
        if (string.IsNullOrWhiteSpace(NewFuelType) || string.IsNullOrWhiteSpace(NewUnit))
        { StatusMessage = "Ошибка: заполните вид топлива и единицу измерения"; return; }
        if (NewPrice <= 0)
        { StatusMessage = "Ошибка: цена должна быть > 0"; return; }

        SelectedFuel.FuelType = NewFuelType.Trim();
        SelectedFuel.Unit = NewUnit.Trim();
        SelectedFuel.Price = NewPrice;
        await Task.Run(() =>
        {
            _dbService.UpdateFuel(SelectedFuel);
            _dbService.LogAudit(_authService.CurrentUserName, "UPDATE_FUEL", $"Обновлен вид топлива #{SelectedFuel.FuelId}: {SelectedFuel.FuelType}");
        });
        await LoadAsync();
        StatusMessage = "Вид топлива обновлен";
    }

    private async Task DeleteAsync()
    {
        if (SelectedFuel is null) return;
        try
        {
            await Task.Run(() =>
            {
                _dbService.DeleteFuel(SelectedFuel.FuelId);
                _dbService.LogAudit(_authService.CurrentUserName, "DELETE_FUEL", $"Удален вид топлива #{SelectedFuel.FuelId}");
            });
            await LoadAsync();
            ClearFields();
            StatusMessage = "Вид топлива удален";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка удаления: {ex.Message}";
        }
    }

    private void ClearFields()
    {
        NewFuelType = string.Empty;
        NewUnit = string.Empty;
        NewPrice = 0;
        SelectedFuel = null;
    }
}
