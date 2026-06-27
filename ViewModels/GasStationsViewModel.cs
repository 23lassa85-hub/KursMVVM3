using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;
using KursMVVM.Models;
using KursMVVM.Services;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class GasStationsViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private ObservableCollection<GasStation> _gasStations = new();
    private ObservableCollection<Firm> _firms = new();
    private GasStation? _selectedStation;
    private Firm? _selectedFirm;
    private string _newFirmName = string.Empty;
    private string _newAddress = string.Empty;
    private string _statusMessage = string.Empty;

    public ObservableCollection<GasStation> GasStations
    {
        get => _gasStations;
        private set => this.RaiseAndSetIfChanged(ref _gasStations, value);
    }

    public ObservableCollection<Firm> Firms
    {
        get => _firms;
        private set => this.RaiseAndSetIfChanged(ref _firms, value);
    }

    public GasStation? SelectedStation
    {
        get => _selectedStation;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedStation, value);
            if (value != null)
            {
                NewFirmName = value.FirmName;
                NewAddress = value.Address;
                SelectedFirm = Firms.FirstOrDefault(f => f.FirmName == value.FirmName);
            }
        }
    }

    public Firm? SelectedFirm
    {
        get => _selectedFirm;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedFirm, value);
            NewFirmName = value?.FirmName ?? "";
        }
    }

    public string NewFirmName
    {
        get => _newFirmName;
        set => this.RaiseAndSetIfChanged(ref _newFirmName, value);
    }

    public string NewAddress
    {
        get => _newAddress;
        set => this.RaiseAndSetIfChanged(ref _newAddress, value);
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

    public GasStationsViewModel(DataBaseService dbService, AuthService authService)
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
            var stations = _dbService.GetAllGasStations();
            var firms = _dbService.GetAllFirms();
            GasStations = new ObservableCollection<GasStation>(stations);
            Firms = new ObservableCollection<Firm>(firms);
            StatusMessage = $"Загружено АЗС: {stations.Count}";
        });
    }

    private async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(NewFirmName) || string.IsNullOrWhiteSpace(NewAddress))
        { StatusMessage = "Ошибка: выберите фирму и введите адрес"; return; }

        var station = new GasStation { FirmName = NewFirmName.Trim(), Address = NewAddress.Trim() };
        await Task.Run(() =>
        {
            _dbService.AddGasStation(station);
            _dbService.LogAudit(_authService.CurrentUserName, "ADD_GAS_STATION", $"Добавлена АЗС: {station.Address} ({station.FirmName})");
        });
        await LoadAsync();
        ClearFields();
        StatusMessage = "АЗС добавлена";
    }

    private async Task UpdateAsync()
    {
        if (SelectedStation is null) return;
        if (string.IsNullOrWhiteSpace(NewFirmName) || string.IsNullOrWhiteSpace(NewAddress))
        { StatusMessage = "Ошибка: выберите фирму и введите адрес"; return; }

        SelectedStation.FirmName = NewFirmName.Trim();
        SelectedStation.Address = NewAddress.Trim();
        await Task.Run(() =>
        {
            _dbService.UpdateGasStation(SelectedStation);
            _dbService.LogAudit(_authService.CurrentUserName, "UPDATE_GAS_STATION", $"Обновлена АЗС #{SelectedStation.StationId}: {SelectedStation.Address}");
        });
        await LoadAsync();
        StatusMessage = "АЗС обновлена";
    }

    private async Task DeleteAsync()
    {
        if (SelectedStation is null) return;
        try
        {
            await Task.Run(() =>
            {
                _dbService.DeleteGasStation(SelectedStation.StationId);
                _dbService.LogAudit(_authService.CurrentUserName, "DELETE_GAS_STATION", $"Удалена АЗС #{SelectedStation.StationId}");
            });
            await LoadAsync();
            ClearFields();
            StatusMessage = "АЗС удалена";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка удаления: {ex.Message}";
        }
    }

    private void ClearFields()
    {
        NewFirmName = string.Empty;
        NewAddress = string.Empty;
        SelectedStation = null;
    }
}
