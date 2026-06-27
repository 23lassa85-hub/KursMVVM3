using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Reactive;
using System.Threading.Tasks;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using KursMVVM.Services;
using OfficeOpenXml;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class ReportsViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private DataTable _reportData = new();
    private string _reportTitle = "Выберите отчет";
    private string _statusMessage = string.Empty;

    public ObservableCollection<string> ColumnNames { get; } = new();
    public ObservableCollection<ObservableCollection<string>> ReportRows { get; } = new();

    public DataTable ReportData
    {
        get => _reportData;
        private set => this.RaiseAndSetIfChanged(ref _reportData, value);
    }

    public string ReportTitle
    {
        get => _reportTitle;
        private set => this.RaiseAndSetIfChanged(ref _reportTitle, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public ReactiveCommand<Unit, Unit> LoadFirmReportCommand { get; }
    public ReactiveCommand<Unit, Unit> LoadStationReportCommand { get; }
    public ReactiveCommand<Unit, Unit> LoadFuelReportCommand { get; }
    public ReactiveCommand<Unit, Unit> LoadClientReportCommand { get; }
    public ReactiveCommand<Unit, Unit> LoadInactiveClientsReportCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportToExcelCommand { get; }

    public ReportsViewModel(DataBaseService dbService, AuthService authService)
    {
        _dbService = dbService;
        _authService = authService;
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        LoadFirmReportCommand = ReactiveCommand.CreateFromTask(() => LoadReportAsync("Фирмы", _dbService.GetFirmReport));
        LoadStationReportCommand = ReactiveCommand.CreateFromTask(() => LoadReportAsync("АЗС", _dbService.GetGasStationReport));
        LoadFuelReportCommand = ReactiveCommand.CreateFromTask(() => LoadReportAsync("Топливо", _dbService.GetFuelReport));
        LoadClientReportCommand = ReactiveCommand.CreateFromTask(() => LoadReportAsync("Клиенты", _dbService.GetClientReport));
        LoadInactiveClientsReportCommand = ReactiveCommand.CreateFromTask(() => LoadReportAsync("Неактивные клиенты", _dbService.GetInactiveClientsReport));
        ExportToExcelCommand = ReactiveCommand.CreateFromTask(ExportToExcelAsync);
    }

    private async Task LoadReportAsync(string title, Func<DataTable> getData)
    {
        StatusMessage = "Формирование отчета...";
        await Task.Run(() =>
        {
            var data = getData();
            ReportData = data;
            ReportTitle = title;

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                ColumnNames.Clear();
                foreach (DataColumn col in data.Columns)
                    ColumnNames.Add(col.ColumnName);

                ReportRows.Clear();
                foreach (DataRow row in data.Rows)
                {
                    var rowValues = new ObservableCollection<string>();
                    foreach (var item in row.ItemArray)
                        rowValues.Add(item?.ToString() ?? "");
                    ReportRows.Add(rowValues);
                }
            });

            _dbService.LogAudit(_authService.CurrentUserName, "REPORT", $"Сформирован отчет: {title}");
        });
        StatusMessage = $"Отчет \"{ReportTitle}\" сформирован: {ReportRows.Count} строк";
    }

    private async Task ExportToExcelAsync()
    {
        if (ReportData.Rows.Count == 0)
        {
            StatusMessage = "Нет данных для экспорта";
            return;
        }

        var safeName = string.IsNullOrEmpty(ReportTitle) ? "Report" : ReportTitle.Replace(" ", "_");
        var filePath = await ShowSaveFileDialogAsync("Экспорт отчета в Excel", ".xlsx", $"Report_{safeName}");
        if (filePath is null) { StatusMessage = "Файл не выбран"; return; }

        StatusMessage = "Экспорт в Excel...";

        try
        {
            await Task.Run(() =>
            {
                using var package = new ExcelPackage();
                var ws = package.Workbook.Worksheets.Add(ReportTitle);

                for (int i = 0; i < ReportData.Columns.Count; i++)
                {
                    ws.Cells[1, i + 1].Value = ReportData.Columns[i].ColumnName;
                    ws.Cells[1, i + 1].Style.Font.Bold = true;
                }

                for (int row = 0; row < ReportData.Rows.Count; row++)
                {
                    for (int col = 0; col < ReportData.Columns.Count; col++)
                    {
                        ws.Cells[row + 2, col + 1].Value = ReportData.Rows[row][col];
                    }
                }

                if (ws.Dimension != null)
                    ws.Cells[ws.Dimension.Address].AutoFitColumns();

                package.SaveAs(new FileInfo(filePath));
            });

            _dbService.LogAudit(_authService.CurrentUserName, "EXPORT", $"Excel: {ReportTitle}");
            StatusMessage = $"Экспортировано в {Path.GetFileName(filePath)}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка экспорта: {ex.Message}";
        }
    }

    private async Task<string?> ShowSaveFileDialogAsync(string title, string defaultExt, string suggestedName)
    {
        var tcs = new TaskCompletionSource<string?>();
        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime
                && lifetime.MainWindow != null)
            {
                var options = new FilePickerSaveOptions
                {
                    Title = title,
                    DefaultExtension = defaultExt,
                    SuggestedFileName = suggestedName,
                    FileTypeChoices = new[]
                    {
                        new FilePickerFileType("Excel (*.xlsx)")
                        {
                            Patterns = new[] { "*.xlsx" }
                        }
                    }
                };
                var result = await lifetime.MainWindow.StorageProvider.SaveFilePickerAsync(options);
                tcs.TrySetResult(result?.Path.LocalPath);
            }
            else
            {
                tcs.TrySetResult(null);
            }
        });
        return await tcs.Task;
    }
}
