using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Threading.Tasks;
using KursMVVM.Models;
using KursMVVM.Services;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class ClientsViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private ObservableCollection<Client> _clients = new();
    private Client? _selectedClient;
    private string _newCardNumber = string.Empty;
    private string _newFullName = string.Empty;
    private string _newAddress = string.Empty;
    private string _newPhone = string.Empty;
    private string _statusMessage = string.Empty;

    public ObservableCollection<Client> Clients
    {
        get => _clients;
        private set => this.RaiseAndSetIfChanged(ref _clients, value);
    }

    public Client? SelectedClient
    {
        get => _selectedClient;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedClient, value);
            if (value != null)
            {
                NewCardNumber = value.CardNumber;
                NewFullName = value.FullName;
                NewAddress = value.Address;
                NewPhone = value.Phone;
            }
        }
    }

    public string NewCardNumber
    {
        get => _newCardNumber;
        set => this.RaiseAndSetIfChanged(ref _newCardNumber, value);
    }

    public string NewFullName
    {
        get => _newFullName;
        set => this.RaiseAndSetIfChanged(ref _newFullName, value);
    }

    public string NewAddress
    {
        get => _newAddress;
        set => this.RaiseAndSetIfChanged(ref _newAddress, value);
    }

    public string NewPhone
    {
        get => _newPhone;
        set => this.RaiseAndSetIfChanged(ref _newPhone, value);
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

    public ClientsViewModel(DataBaseService dbService, AuthService authService)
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
            var clients = _dbService.GetAllClients();
            Clients = new ObservableCollection<Client>(clients);
            StatusMessage = $"Загружено клиентов: {clients.Count}";
        });
    }

    private async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(NewCardNumber) || string.IsNullOrWhiteSpace(NewFullName) ||
            string.IsNullOrWhiteSpace(NewAddress) || string.IsNullOrWhiteSpace(NewPhone))
        {
            StatusMessage = "Ошибка: заполните все поля";
            return;
        }

        var client = new Client
        {
            CardNumber = NewCardNumber.Trim(),
            FullName = NewFullName.Trim(),
            Address = NewAddress.Trim(),
            Phone = NewPhone.Trim()
        };
        await Task.Run(() =>
        {
            _dbService.AddClient(client);
            _dbService.LogAudit(_authService.CurrentUserName, "ADD_CLIENT", $"Добавлен клиент: {client.FullName} ({client.CardNumber})");
        });
        await LoadAsync();
        ClearFields();
        StatusMessage = "Клиент добавлен";
    }

    private async Task UpdateAsync()
    {
        if (SelectedClient is null) return;
        if (string.IsNullOrWhiteSpace(NewFullName) || string.IsNullOrWhiteSpace(NewAddress) || string.IsNullOrWhiteSpace(NewPhone))
        {
            StatusMessage = "Ошибка: заполните ФИО, адрес и телефон";
            return;
        }

        SelectedClient.FullName = NewFullName.Trim();
        SelectedClient.Address = NewAddress.Trim();
        SelectedClient.Phone = NewPhone.Trim();
        await Task.Run(() =>
        {
            _dbService.UpdateClient(SelectedClient);
            _dbService.LogAudit(_authService.CurrentUserName, "UPDATE_CLIENT", $"Обновлен клиент: {SelectedClient.FullName} ({SelectedClient.CardNumber})");
        });
        await LoadAsync();
        StatusMessage = "Клиент обновлен";
    }

    private async Task DeleteAsync()
    {
        if (SelectedClient is null) return;
        try
        {
            await Task.Run(() =>
            {
                _dbService.DeleteClient(SelectedClient.CardNumber);
                _dbService.LogAudit(_authService.CurrentUserName, "DELETE_CLIENT", $"Удален клиент: {SelectedClient.CardNumber}");
            });
            await LoadAsync();
            ClearFields();
            StatusMessage = "Клиент удален";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка удаления: {ex.Message}";
        }
    }

    private void ClearFields()
    {
        NewCardNumber = string.Empty;
        NewFullName = string.Empty;
        NewAddress = string.Empty;
        NewPhone = string.Empty;
        SelectedClient = null;
    }
}
