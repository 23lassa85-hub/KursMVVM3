using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using KursMVVM.Models;
using KursMVVM.Services;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;

namespace KursMVVM.ViewModels;

public class SalesViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private ObservableCollection<Sale> _sales = new();
    private Sale? _selectedSale;
    private string _statusMessage = string.Empty;

    public ObservableCollection<Sale> Sales
    {
        get => _sales;
        private set => this.RaiseAndSetIfChanged(ref _sales, value);
    }

    public Sale? SelectedSale
    {
        get => _selectedSale;
        set => this.RaiseAndSetIfChanged(ref _selectedSale, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsAdmin => _authService.IsAdmin;

    public ReactiveCommand<Unit, Unit> LoadSalesCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteSaleCommand { get; }

    public SalesViewModel(DataBaseService dbService, AuthService authService)
    {
        _dbService = dbService;
        _authService = authService;

        LoadSalesCommand = ReactiveCommand.CreateFromTask(LoadSalesAsync);
        DeleteSaleCommand = ReactiveCommand.CreateFromTask(DeleteSaleWithConfirmAsync);

        _ = LoadSalesAsync();
    }

    private async Task LoadSalesAsync()
    {
        var sales = await Task.Run(() => _dbService.GetAllSales());
        Sales.Clear();
        foreach (var s in sales) Sales.Add(s);
        StatusMessage = $"Загружено продаж: {sales.Count}";
    }

    private async Task DeleteSaleWithConfirmAsync()
    {
        if (SelectedSale is null) return;

        var message = $"Удалить продажу #{SelectedSale.SaleId}?\n{SelectedSale.ClientName} — {SelectedSale.FuelType} {SelectedSale.FormattedQuantity} = {SelectedSale.FormattedTotal}";

        var result = await ShowConfirmDialogAsync("Подтверждение удаления", message);
        if (!result) return;

        await Task.Run(() =>
        {
            _dbService.DeleteSale(SelectedSale.SaleId);
            _dbService.LogAudit(_authService.CurrentUserName, "DELETE_SALE",
                $"Удалена продажа #{SelectedSale.SaleId}");
        });

        await LoadSalesAsync();
    }

    private async Task<bool> ShowConfirmDialogAsync(string title, string message)
    {
        var tcs = new TaskCompletionSource<bool>();

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            var dialog = new Window
            {
                Title = title,
                Width = 400,
                Height = 180,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            var panel = new StackPanel { Margin = new Avalonia.Thickness(20) };
            panel.Children.Add(new TextBlock
            {
                Text = message,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Margin = new Avalonia.Thickness(0, 0, 0, 20)
            });

            var buttons = new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                Spacing = 10
            };

            var yesBtn = new Button
            {
                Content = "Удалить",
                Background = Avalonia.Media.Brushes.Crimson,
                Foreground = Avalonia.Media.Brushes.White,
                Padding = new Avalonia.Thickness(16, 8)
            };
            yesBtn.Click += (s, e) => { tcs.TrySetResult(true); dialog.Close(); };

            var noBtn = new Button
            {
                Content = "Отмена",
                Padding = new Avalonia.Thickness(16, 8)
            };
            noBtn.Click += (s, e) => { tcs.TrySetResult(false); dialog.Close(); };

            buttons.Children.Add(yesBtn);
            buttons.Children.Add(noBtn);
            panel.Children.Add(buttons);

            dialog.Content = panel;

            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
            {
                await dialog.ShowDialog(lifetime.MainWindow!);
            }
            else
            {
                tcs.TrySetResult(false);
            }
        });

        return await tcs.Task;
    }
}
