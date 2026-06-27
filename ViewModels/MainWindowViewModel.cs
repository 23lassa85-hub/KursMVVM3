using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using KursMVVM.Services;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class NavItem
{
    public string Title { get; }
    public string Icon { get; }
    public ViewModelBase Content { get; }
    public bool RequiresAdmin { get; }

    public NavItem(string title, string icon, ViewModelBase content, bool requiresAdmin = false)
    {
        Title = title;
        Icon = icon;
        Content = content;
        RequiresAdmin = requiresAdmin;
    }
}

public class MainWindowViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private ViewModelBase _currentContent = null!;
    private NavItem? _selectedNavItem;
    private string _windowTitle = "Автозаправки";

    public AuthService AuthService => _authService;

    public string WindowTitle
    {
        get => _windowTitle;
        private set => this.RaiseAndSetIfChanged(ref _windowTitle, value);
    }

    public ViewModelBase CurrentContent
    {
        get => _currentContent;
        private set => this.RaiseAndSetIfChanged(ref _currentContent, value);
    }

    public NavItem? SelectedNavItem
    {
        get => _selectedNavItem;
        set
        {
            System.Diagnostics.Debug.WriteLine($"=== SelectedNavItem SETTER: old={_selectedNavItem?.Title ?? "null"}, new={value?.Title ?? "null"} ===");
            this.RaiseAndSetIfChanged(ref _selectedNavItem, value);
            if (value != null)
            {
                System.Diagnostics.Debug.WriteLine($"=== Setting CurrentContent to {value.Content.GetType().Name} ===");
                CurrentContent = value.Content;
                System.Diagnostics.Debug.WriteLine($"=== Calling LoadContentData ===");
                LoadContentData(value.Content);
            }
        }
    }

    private void LoadContentData(ViewModelBase content)
    {
        switch (content)
        {
            case SalesViewModel vm: vm.LoadSalesCommand.Execute().Subscribe(); break;
            case ClientsViewModel vm: vm.LoadCommand.Execute().Subscribe(); break;
            case GasStationsViewModel vm: vm.LoadCommand.Execute().Subscribe(); break;
            case FuelsViewModel vm: vm.LoadCommand.Execute().Subscribe(); break;
            case FirmsViewModel vm: vm.LoadCommand.Execute().Subscribe(); break;
            case CalculatorViewModel vm: _ = vm.LoadDataSafeAsync(); break;
            case AuditViewModel vm: vm.LoadCommand.Execute().Subscribe(); break;
        }
    }

    public List<NavItem> AllNavItems { get; } = new();

    public ObservableCollection<NavItem> VisibleNavItems { get; } = new();

    public ReactiveCommand<Unit, Unit> LogoutCommand { get; }
    public ReactiveCommand<Unit, Unit> ExitCommand { get; }

    public event EventHandler? RequestLogout;
    public event EventHandler? RequestExit;

    public SalesViewModel SalesVm { get; }
    public CalculatorViewModel CalculatorVm { get; }
    public ClientsViewModel ClientsVm { get; }
    public GasStationsViewModel GasStationsVm { get; }
    public FuelsViewModel FuelsVm { get; }
    public FirmsViewModel FirmsVm { get; }
    public ReportsViewModel ReportsVm { get; }
    public ChartsViewModel ChartsVm { get; }
    public ImportExportViewModel ImportExportVm { get; }
    public AuditViewModel AuditVm { get; }

    public MainWindowViewModel(DataBaseService dbService, AuthService authService)
    {
        _dbService = dbService;
        _authService = authService;

        SalesVm = new SalesViewModel(dbService, authService);
        CalculatorVm = new CalculatorViewModel(dbService, authService);
        ClientsVm = new ClientsViewModel(dbService, authService);
        GasStationsVm = new GasStationsViewModel(dbService, authService);
        FuelsVm = new FuelsViewModel(dbService, authService);
        FirmsVm = new FirmsViewModel(dbService, authService);
        ReportsVm = new ReportsViewModel(dbService, authService);
        ChartsVm = new ChartsViewModel(dbService);
        ImportExportVm = new ImportExportViewModel(dbService, authService);
        AuditVm = new AuditViewModel(dbService);

        AllNavItems.Add(new NavItem("Калькулятор", "🧮", CalculatorVm));
        AllNavItems.Add(new NavItem("Продажи", "⛽", SalesVm));
        AllNavItems.Add(new NavItem("Клиенты", "👥", ClientsVm));
        AllNavItems.Add(new NavItem("АЗС", "🏪", GasStationsVm));
        AllNavItems.Add(new NavItem("Топливо", "🛢️", FuelsVm));
        AllNavItems.Add(new NavItem("Фирмы", "🏢", FirmsVm, requiresAdmin: true));
        AllNavItems.Add(new NavItem("Отчеты", "📊", ReportsVm));
        AllNavItems.Add(new NavItem("Графики", "📈", ChartsVm));
        AllNavItems.Add(new NavItem("Импорт/Экспорт", "📤", ImportExportVm));
        AllNavItems.Add(new NavItem("Журнал аудита", "📋", AuditVm, requiresAdmin: true));

        LogoutCommand = ReactiveCommand.Create(() =>
        {
            _authService.Logout();
            RequestLogout?.Invoke(this, EventArgs.Empty);
        });

        ExitCommand = ReactiveCommand.Create(() =>
        {
            RequestExit?.Invoke(this, EventArgs.Empty);
        });

        ApplyRoleFilter();

        var defaultItem = VisibleNavItems.FirstOrDefault();
        if (defaultItem != null)
        {
            SelectedNavItem = defaultItem;
            CurrentContent = defaultItem.Content;
        }

        var roleText = authService.IsAdmin ? "Администратор" : "Кассир";
        WindowTitle = $"Автозаправки — {roleText}: {authService.CurrentUserName}";

        System.Diagnostics.Debug.WriteLine($"=== MainWindowViewModel constructor END ===");
        System.Diagnostics.Debug.WriteLine($"=== CurrentContent type: {CurrentContent?.GetType().Name ?? "NULL"} ===");
        System.Diagnostics.Debug.WriteLine($"=== SelectedNavItem: {SelectedNavItem?.Title ?? "NULL"} ===");
        System.Diagnostics.Debug.WriteLine($"=== VisibleNavItems count: {VisibleNavItems.Count} ===");
    }

    private void ApplyRoleFilter()
    {
        VisibleNavItems.Clear();
        foreach (var item in AllNavItems)
        {
            if (!item.RequiresAdmin || _authService.IsAdmin)
            {
                VisibleNavItems.Add(item);
            }
        }
    }
}
