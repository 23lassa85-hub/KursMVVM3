using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Threading.Tasks;
using KursMVVM.Models;
using KursMVVM.Services;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class FirmsViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private ObservableCollection<Firm> _firms = new();
    private Firm? _selectedFirm;
    private string _newFirmName = string.Empty;
    private string _newLegalAddress = string.Empty;
    private string _newPhone = string.Empty;
    private string _statusMessage = string.Empty;

    public ObservableCollection<Firm> Firms
    {
        get => _firms;
        private set => this.RaiseAndSetIfChanged(ref _firms, value);
    }

    public Firm? SelectedFirm
    {
        get => _selectedFirm;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedFirm, value);
            if (value != null)
            {
                NewFirmName = value.FirmName;
                NewLegalAddress = value.LegalAddress;
                NewPhone = value.Phone;
            }
        }
    }

    public string NewFirmName { get => _newFirmName; set => this.RaiseAndSetIfChanged(ref _newFirmName, value); }
    public string NewLegalAddress { get => _newLegalAddress; set => this.RaiseAndSetIfChanged(ref _newLegalAddress, value); }
    public string NewPhone { get => _newPhone; set => this.RaiseAndSetIfChanged(ref _newPhone, value); }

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

    public FirmsViewModel(DataBaseService dbService, AuthService authService)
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
            var firms = _dbService.GetAllFirms();
            Firms = new ObservableCollection<Firm>(firms);
            StatusMessage = $"Загружено фирм: {firms.Count}";
        });
    }

    private async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(NewFirmName) || string.IsNullOrWhiteSpace(NewLegalAddress) || string.IsNullOrWhiteSpace(NewPhone))
        { StatusMessage = "Ошибка: заполните название, адрес и телефон"; return; }

        var firm = new Firm { FirmName = NewFirmName.Trim(), LegalAddress = NewLegalAddress.Trim(), Phone = NewPhone.Trim() };
        await Task.Run(() =>
        {
            _dbService.AddFirm(firm);
            _dbService.LogAudit(_authService.CurrentUserName, "ADD_FIRM", $"Добавлена фирма: {firm.FirmName}");
        });
        await LoadAsync();
        ClearFields();
        StatusMessage = "Фирма добавлена";
    }

    private async Task UpdateAsync()
    {
        if (SelectedFirm is null) return;
        if (string.IsNullOrWhiteSpace(NewLegalAddress) || string.IsNullOrWhiteSpace(NewPhone))
        { StatusMessage = "Ошибка: заполните адрес и телефон"; return; }

        SelectedFirm.LegalAddress = NewLegalAddress.Trim();
        SelectedFirm.Phone = NewPhone.Trim();
        await Task.Run(() =>
        {
            _dbService.UpdateFirm(SelectedFirm);
            _dbService.LogAudit(_authService.CurrentUserName, "UPDATE_FIRM", $"Обновлена фирма: {SelectedFirm.FirmName}");
        });
        await LoadAsync();
        StatusMessage = "Фирма обновлена";
    }

    private async Task DeleteAsync()
    {
        if (SelectedFirm is null)
        {
            StatusMessage = "Выберите фирму для удаления";
            return;
        }

        try
        {
            await Task.Run(() => _dbService.DeleteFirm(SelectedFirm.FirmName));
            StatusMessage = $"Фирма {SelectedFirm.FirmName} удалена";
            await LoadAsync();
            ClearFields();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка удаления: {ex.Message}";
        }
    }

    private void ClearFields()
    {
        NewFirmName = string.Empty;
        NewLegalAddress = string.Empty;
        NewPhone = string.Empty;
        SelectedFirm = null;
    }
}
