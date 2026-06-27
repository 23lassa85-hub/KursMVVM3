using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using CsvHelper;
using CsvHelper.Configuration;
using KursMVVM.Models;
using KursMVVM.Services;
using OfficeOpenXml;
using ReactiveUI;

namespace KursMVVM.ViewModels;

public class ImportExportViewModel : ViewModelBase
{
    private readonly DataBaseService _dbService;
    private readonly AuthService _authService;
    private string _statusMessage = string.Empty;
    private string _logText = string.Empty;
    private string _selectedFilePath = string.Empty;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public string LogText
    {
        get => _logText;
        private set => this.RaiseAndSetIfChanged(ref _logText, value);
    }

    public string SelectedFilePath
    {
        get => _selectedFilePath;
        private set => this.RaiseAndSetIfChanged(ref _selectedFilePath, value);
    }

    public ReactiveCommand<Unit, Unit> PickImportFileCommand { get; }
    public ReactiveCommand<string, Unit> ImportCommand { get; }
    public ReactiveCommand<string, Unit> ExportCommand { get; }

    public ImportExportViewModel(DataBaseService dbService, AuthService authService)
    {
        _dbService = dbService;
        _authService = authService;
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        PickImportFileCommand = ReactiveCommand.CreateFromTask(PickImportFileAsync);
        ImportCommand = ReactiveCommand.CreateFromTask<string>(ImportAsync);
        ExportCommand = ReactiveCommand.CreateFromTask<string>(ExportAsync);
    }

    private void Log(string message)
    {
        LogText += $"[{DateTime.Now:HH:mm:ss}] {message}\n";
    }

    private async Task PickImportFileAsync()
    {
        var file = await ShowOpenFileDialogAsync("Выберите файл для импорта",
            new[] { "json", "xml", "csv", "xlsx" });
        if (file != null)
        {
            SelectedFilePath = file;
            StatusMessage = $"Выбран файл: {Path.GetFileName(file)}";
        }
    }

    private async Task<string?> ShowOpenFileDialogAsync(string title, string[] extensions)
    {
        var tcs = new TaskCompletionSource<string?>();

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime
                && lifetime.MainWindow != null)
            {
                var filters = extensions.Select(ext => new FilePickerFileType($"*.{ext}")
                {
                    Patterns = new[] { $"*.{ext}" }
                }).ToList();
                filters.Add(new FilePickerFileType("Все файлы") { Patterns = new[] { "*" } });

                var options = new FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false,
                    FileTypeFilter = filters
                };

                var results = await lifetime.MainWindow.StorageProvider.OpenFilePickerAsync(options);
                tcs.TrySetResult(results.Count > 0 ? results[0].Path.LocalPath : null);
            }
            else
            {
                tcs.TrySetResult(null);
            }
        });

        return await tcs.Task;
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
                        new FilePickerFileType($"*.{defaultExt.TrimStart('.')}")
                        {
                            Patterns = new[] { $"*.{defaultExt.TrimStart('.')}" }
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

    private async Task ImportAsync(string format)
    {
        string? filePath;

        if (!string.IsNullOrEmpty(SelectedFilePath) &&
            Path.GetExtension(SelectedFilePath).Equals($".{format}", StringComparison.OrdinalIgnoreCase))
        {
            filePath = SelectedFilePath;
        }
        else
        {
            filePath = await ShowOpenFileDialogAsync($"Выберите .{format} файл",
                new[] { format, format == "xlsx" ? "xls" : format });
        }

        if (filePath is null) { StatusMessage = "Файл не выбран"; return; }

        StatusMessage = $"Импорт {format.ToUpper()}...";

        try
        {
            switch (format.ToLower())
            {
                case "json": await ImportJsonAsync(filePath); break;
                case "xml": await ImportXmlAsync(filePath); break;
                case "csv": await ImportCsvAsync(filePath); break;
                case "xlsx": await ImportExcelAsync(filePath); break;
            }
            _dbService.LogAudit(_authService.CurrentUserName, "IMPORT", $"Импорт {format}: {Path.GetFileName(filePath)}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка импорта: {ex.Message}";
            Log($"Ошибка импорта {format}: {ex.Message}");
        }
    }

    private async Task ExportAsync(string format)
    {
        var filePath = await ShowSaveFileDialogAsync($"Экспорт {format.ToUpper()}",
            $".{(format == "excel" ? "xlsx" : format)}",
            $"export.{(format == "excel" ? "xlsx" : format)}");

        if (filePath is null) { StatusMessage = "Файл не выбран"; return; }

        StatusMessage = $"Экспорт {format.ToUpper()}...";

        try
        {
            switch (format.ToLower())
            {
                case "json": await ExportJsonAsync(filePath); break;
                case "xml": await ExportXmlAsync(filePath); break;
                case "csv": await ExportCsvAsync(filePath); break;
                case "excel": await ExportExcelAsync(filePath); break;
            }
            _dbService.LogAudit(_authService.CurrentUserName, "EXPORT", $"Экспорт {format}: {Path.GetFileName(filePath)}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка экспорта: {ex.Message}";
            Log($"Ошибка экспорта {format}: {ex.Message}");
        }
    }

    #region Import implementations

    private async Task ImportJsonAsync(string filePath)
    {
        await Task.Run(() =>
        {
            var json = File.ReadAllText(filePath);
            var data = JsonSerializer.Deserialize<JsonImportData>(json);
            if (data is null) { Log("Ошибка: пустой JSON"); return; }

            var firms = data.фирмы?.Select(f => new Firm
            {
                FirmName = f.название_фирмы,
                LegalAddress = f.юридический_адрес,
                Phone = f.телефон
            }).ToList() ?? new();

            var stations = data.азс?.Select(a => new GasStation
            {
                StationId = a.код_азс,
                FirmName = a.название_фирмы,
                Address = a.адрес_азс
            }).ToList() ?? new();

            var fuels = data.топливо?.Select(t => new Fuel
            {
                FuelId = t.код_топлива,
                FuelType = t.вид_топлива,
                Unit = t.единица_измерения,
                Price = t.цена_руб
            }).ToList() ?? new();

            var firmFuels = data.фирмы_топливо?.Select(ft => new FirmFuel
            {
                FirmName = ft.название_фирмы,
                FuelId = ft.код_топлива
            }).ToList() ?? new();

            var clients = data.клиенты?.Select(c => new Client
            {
                CardNumber = c.карт_счет,
                FullName = c.фио,
                Address = c.адрес,
                Phone = c.телефон
            }).ToList() ?? new();

            var sales = data.продажи?.Select(s => new Sale
            {
                SaleId = s.id_продажи,
                SaleDate = DateTime.Parse(s.дата_продажи),
                CardNumber = s.карт_счет,
                StationId = s.код_азс,
                FuelId = s.код_топлива,
                Quantity = s.количество
            }).ToList() ?? new();

            _dbService.BulkImport(firms, stations, fuels, firmFuels, clients, sales);
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                StatusMessage = $"JSON: {firms.Count} фирм, {stations.Count} АЗС, {fuels.Count} топлива, {firmFuels.Count} связей, {clients.Count} клиентов, {sales.Count} продаж");
            Log($"Импорт JSON завершен: {filePath}");
        });
    }

    private async Task ImportXmlAsync(string filePath)
    {
        await Task.Run(() =>
        {
            var doc = XDocument.Load(filePath);
            var firms = new List<Firm>();
            var stations = new List<GasStation>();
            var fuels = new List<Fuel>();
            var firmFuels = new List<FirmFuel>();
            var clients = new List<Client>();
            var sales = new List<Sale>();

            foreach (var elem in doc.Descendants("фирма"))
                firms.Add(new Firm
                {
                    FirmName = (string)elem.Element("название_фирмы")!,
                    LegalAddress = (string)elem.Element("юридический_адрес")!,
                    Phone = (string)elem.Element("телефон")!
                });

            foreach (var elem in doc.Descendants("азс"))
                stations.Add(new GasStation
                {
                    StationId = (int)elem.Element("код_азс")!,
                    FirmName = (string)elem.Element("название_фирмы")!,
                    Address = (string)elem.Element("адрес_азс")!
                });

            foreach (var elem in doc.Descendants("топливо"))
                fuels.Add(new Fuel
                {
                    FuelId = (int)elem.Element("код_топлива")!,
                    FuelType = (string)elem.Element("вид_топлива")!,
                    Unit = (string)elem.Element("единица_измерения")!,
                    Price = (double)elem.Element("цена_руб")!
                });

            foreach (var elem in doc.Descendants("фирма_топливо"))
                firmFuels.Add(new FirmFuel
                {
                    FirmName = (string)elem.Element("название_фирмы")!,
                    FuelId = (int)elem.Element("код_топлива")!
                });

            foreach (var elem in doc.Descendants("клиент"))
                clients.Add(new Client
                {
                    CardNumber = (string)elem.Element("карт_счет")!,
                    FullName = (string)elem.Element("фио")!,
                    Address = (string)elem.Element("адрес")!,
                    Phone = (string)elem.Element("телефон")!
                });

            foreach (var elem in doc.Descendants("продажа"))
                sales.Add(new Sale
                {
                    SaleId = (int)elem.Element("id_продажи")!,
                    SaleDate = DateTime.Parse((string)elem.Element("дата_продажи")!),
                    CardNumber = (string)elem.Element("карт_счет")!,
                    StationId = (int)elem.Element("код_азс")!,
                    FuelId = (int)elem.Element("код_топлива")!,
                    Quantity = (double)elem.Element("количество")!
                });

            _dbService.BulkImport(firms, stations, fuels, firmFuels, clients, sales);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = "XML импортирован");
            Log($"Импорт XML: {filePath}");
        });
    }

    private async Task ImportCsvAsync(string filePath)
    {
        await Task.Run(() =>
        {
            using var reader = new StreamReader(filePath);
            using var csv = new CsvReader(reader, new CsvConfiguration(System.Globalization.CultureInfo.InvariantCulture));
            var records = csv.GetRecords<dynamic>();
            int count = 0;
            string? firstHeader = null;

            foreach (var record in records)
            {
                var dict = (IDictionary<string, object>)record;
                if (firstHeader == null)
                {
                    firstHeader = dict.Keys.FirstOrDefault();
                }

                if (firstHeader == "название_фирмы")
                {
                    var firm = new Firm
                    {
                        FirmName = dict["название_фирмы"]?.ToString() ?? "",
                        LegalAddress = dict.ContainsKey("юридический_адрес") ? dict["юридический_адрес"]?.ToString() ?? "" : "",
                        Phone = dict.ContainsKey("телефон") ? dict["телефон"]?.ToString() ?? "" : ""
                    };
                    _dbService.AddFirm(firm);
                    count++;
                }
                else if (firstHeader == "код_азс")
                {
                    var station = new GasStation
                    {
                        StationId = int.Parse(dict["код_азс"]?.ToString() ?? "0"),
                        FirmName = dict["название_фирмы"]?.ToString() ?? "",
                        Address = dict["адрес_азс"]?.ToString() ?? ""
                    };
                    _dbService.AddGasStation(station);
                    count++;
                }
                else if (firstHeader == "код_топлива")
                {
                    var fuel = new Fuel
                    {
                        FuelId = int.Parse(dict["код_топлива"]?.ToString() ?? "0"),
                        FuelType = dict["вид_топлива"]?.ToString() ?? "",
                        Unit = dict["единица_измерения"]?.ToString() ?? "",
                        Price = double.Parse(dict["цена_руб"]?.ToString() ?? "0")
                    };
                    _dbService.AddFuel(fuel);
                    count++;
                }
                else if (firstHeader == "карт_счет" || firstHeader == "фио")
                {
                    var client = new Client
                    {
                        CardNumber = dict.ContainsKey("карт_счет") ? dict["карт_счет"]?.ToString() ?? "" : "",
                        FullName = dict["фио"]?.ToString() ?? "",
                        Address = dict.ContainsKey("адрес") ? dict["адрес"]?.ToString() ?? "" : "",
                        Phone = dict.ContainsKey("телефон") ? dict["телефон"]?.ToString() ?? "" : ""
                    };
                    _dbService.AddClient(client);
                    count++;
                }
            }
            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = $"CSV: импортировано {count} записей");
            Log($"Импорт CSV: {count} записей");
        });
    }

    private async Task ImportExcelAsync(string filePath)
    {
        await Task.Run(() =>
        {
            using var package = new ExcelPackage(new FileInfo(filePath));
            int salesCount = 0;
            int ffCount = 0;

            var wsSales = package.Workbook.Worksheets["Продажи"];
            if (wsSales != null)
            {
                for (int row = 2; row <= wsSales.Dimension.End.Row; row++)
                {
                    var sale = new Sale
                    {
                        SaleDate = wsSales.Cells[row, 1].GetValue<DateTime>(),
                        CardNumber = wsSales.Cells[row, 2].Text,
                        StationId = wsSales.Cells[row, 3].GetValue<int>(),
                        FuelId = wsSales.Cells[row, 4].GetValue<int>(),
                        Quantity = wsSales.Cells[row, 5].GetValue<double>()
                    };
                    _dbService.AddSale(sale);
                    salesCount++;
                }
            }

            var wsFF = package.Workbook.Worksheets["ФирмыТопливо"];
            if (wsFF != null)
            {
                for (int row = 2; row <= wsFF.Dimension.End.Row; row++)
                {
                    var ff = new FirmFuel
                    {
                        FirmName = wsFF.Cells[row, 1].Text,
                        FuelId = wsFF.Cells[row, 2].GetValue<int>()
                    };
                    _dbService.AddFirmFuel(ff);
                    ffCount++;
                }
            }

            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = $"Excel: {salesCount} продаж, {ffCount} связей");
            Log($"Импорт Excel: {salesCount} продаж, {ffCount} связей");
        });
    }

    #endregion

    #region Export implementations

    private async Task ExportJsonAsync(string filePath)
    {
        await Task.Run(() =>
        {
            var data = new
            {
                фирмы = _dbService.GetAllFirms().Select(f => new { название_фирмы = f.FirmName, юридический_адрес = f.LegalAddress, телефон = f.Phone }),
                азс = _dbService.GetAllGasStations().Select(a => new { код_азс = a.StationId, название_фирмы = a.FirmName, адрес_азс = a.Address }),
                топливо = _dbService.GetAllFuels().Select(t => new { код_топлива = t.FuelId, вид_топлива = t.FuelType, единица_измерения = t.Unit, цена_руб = t.Price }),
                фирмы_топливо = _dbService.GetAllFirmFuels().Select(ft => new { название_фирмы = ft.FirmName, код_топлива = ft.FuelId }),
                клиенты = _dbService.GetAllClients().Select(c => new { карт_счет = c.CardNumber, фио = c.FullName, адрес = c.Address, телефон = c.Phone }),
                продажи = _dbService.GetAllSales().Select(s => new { id_продажи = s.SaleId, дата_продажи = s.SaleDate.ToString("yyyy-MM-dd"), карт_счет = s.CardNumber, код_азс = s.StationId, код_топлива = s.FuelId, количество = s.Quantity })
            };

            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = "JSON экспортирован");
            Log($"Экспорт JSON: {filePath}");
        });
    }

    private async Task ExportXmlAsync(string filePath)
    {
        await Task.Run(() =>
        {
            var root = new XElement("автозаправка");

            var firmsEl = new XElement("фирмы");
            foreach (var f in _dbService.GetAllFirms())
                firmsEl.Add(new XElement("фирма",
                    new XElement("название_фирмы", f.FirmName),
                    new XElement("юридический_адрес", f.LegalAddress),
                    new XElement("телефон", f.Phone)));
            root.Add(firmsEl);

            var stationsEl = new XElement("азс");
            foreach (var a in _dbService.GetAllGasStations())
                stationsEl.Add(new XElement("азс",
                    new XElement("код_азс", a.StationId),
                    new XElement("название_фирмы", a.FirmName),
                    new XElement("адрес_азс", a.Address)));
            root.Add(stationsEl);

            var fuelsEl = new XElement("топливо");
            foreach (var t in _dbService.GetAllFuels())
                fuelsEl.Add(new XElement("топливо",
                    new XElement("код_топлива", t.FuelId),
                    new XElement("вид_топлива", t.FuelType),
                    new XElement("единица_измерения", t.Unit),
                    new XElement("цена_руб", t.Price)));
            root.Add(fuelsEl);

            var ffEl = new XElement("фирмы_топливо");
            foreach (var ft in _dbService.GetAllFirmFuels())
                ffEl.Add(new XElement("фирма_топливо",
                    new XElement("название_фирмы", ft.FirmName),
                    new XElement("код_топлива", ft.FuelId)));
            root.Add(ffEl);

            var clientsEl = new XElement("клиенты");
            foreach (var c in _dbService.GetAllClients())
                clientsEl.Add(new XElement("клиент",
                    new XElement("карт_счет", c.CardNumber),
                    new XElement("фио", c.FullName),
                    new XElement("адрес", c.Address),
                    new XElement("телефон", c.Phone)));
            root.Add(clientsEl);

            var salesEl = new XElement("продажи");
            foreach (var s in _dbService.GetAllSales())
                salesEl.Add(new XElement("продажа",
                    new XElement("id_продажи", s.SaleId),
                    new XElement("дата_продажи", s.SaleDate.ToString("yyyy-MM-dd")),
                    new XElement("карт_счет", s.CardNumber),
                    new XElement("код_азс", s.StationId),
                    new XElement("код_топлива", s.FuelId),
                    new XElement("количество", s.Quantity)));
            root.Add(salesEl);

            new XDocument(root).Save(filePath);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = "XML экспортирован");
            Log($"Экспорт XML: {filePath}");
        });
    }

    private async Task ExportCsvAsync(string filePath)
    {
        await Task.Run(() =>
        {
            using var writer = new StreamWriter(filePath);

            void WriteSection(string header, IEnumerable<string[]> rows)
            {
                writer.WriteLine(header);
                foreach (var row in rows)
                    writer.WriteLine(string.Join(",", row.Select(EscapeCsv)));
                writer.WriteLine();
            }

            WriteSection("название_фирмы,юридический_адрес,телефон",
                _dbService.GetAllFirms().Select(f => new[] { f.FirmName, f.LegalAddress, f.Phone }));

            WriteSection("код_азс,название_фирмы,адрес_азс",
                _dbService.GetAllGasStations().Select(a => new[] { a.StationId.ToString(), a.FirmName, a.Address }));

            WriteSection("код_топлива,вид_топлива,единица_измерения,цена_руб",
                _dbService.GetAllFuels().Select(t => new[] { t.FuelId.ToString(), t.FuelType, t.Unit, t.Price.ToString() }));

            WriteSection("название_фирмы,код_топлива",
                _dbService.GetAllFirmFuels().Select(ft => new[] { ft.FirmName, ft.FuelId.ToString() }));

            WriteSection("карт_счет,фио,адрес,телефон",
                _dbService.GetAllClients().Select(c => new[] { c.CardNumber, c.FullName, c.Address, c.Phone }));

            WriteSection("id_продажи,дата_продажи,карт_счет,код_азс,код_топлива,количество",
                _dbService.GetAllSales().Select(s => new[] { s.SaleId.ToString(), s.SaleDate.ToString("yyyy-MM-dd"), s.CardNumber, s.StationId.ToString(), s.FuelId.ToString(), s.Quantity.ToString() }));

            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = "CSV экспортирован");
            Log($"Экспорт CSV: {filePath}");
        });
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private async Task ExportExcelAsync(string filePath)
    {
        await Task.Run(() =>
        {
            using var package = new ExcelPackage();

            var wsFirms = package.Workbook.Worksheets.Add("Фирмы");
            wsFirms.Cells[1, 1].Value = "Название"; wsFirms.Cells[1, 2].Value = "Адрес"; wsFirms.Cells[1, 3].Value = "Телефон";
            var firms = _dbService.GetAllFirms();
            for (int i = 0; i < firms.Count; i++)
            {
                wsFirms.Cells[i + 2, 1].Value = firms[i].FirmName;
                wsFirms.Cells[i + 2, 2].Value = firms[i].LegalAddress;
                wsFirms.Cells[i + 2, 3].Value = firms[i].Phone;
            }
            if (wsFirms.Dimension != null)
                wsFirms.Cells[wsFirms.Dimension.Address].AutoFitColumns();

            var wsStations = package.Workbook.Worksheets.Add("АЗС");
            wsStations.Cells[1, 1].Value = "Код"; wsStations.Cells[1, 2].Value = "Фирма"; wsStations.Cells[1, 3].Value = "Адрес";
            var stations = _dbService.GetAllGasStations();
            for (int i = 0; i < stations.Count; i++)
            {
                wsStations.Cells[i + 2, 1].Value = stations[i].StationId;
                wsStations.Cells[i + 2, 2].Value = stations[i].FirmName;
                wsStations.Cells[i + 2, 3].Value = stations[i].Address;
            }
            if (wsStations.Dimension != null)
                wsStations.Cells[wsStations.Dimension.Address].AutoFitColumns();

            var wsFuels = package.Workbook.Worksheets.Add("Топливо");
            wsFuels.Cells[1, 1].Value = "Код"; wsFuels.Cells[1, 2].Value = "Вид"; wsFuels.Cells[1, 3].Value = "Единица"; wsFuels.Cells[1, 4].Value = "Цена";
            var fuels = _dbService.GetAllFuels();
            for (int i = 0; i < fuels.Count; i++)
            {
                wsFuels.Cells[i + 2, 1].Value = fuels[i].FuelId;
                wsFuels.Cells[i + 2, 2].Value = fuels[i].FuelType;
                wsFuels.Cells[i + 2, 3].Value = fuels[i].Unit;
                wsFuels.Cells[i + 2, 4].Value = fuels[i].Price;
            }
            if (wsFuels.Dimension != null)
                wsFuels.Cells[wsFuels.Dimension.Address].AutoFitColumns();

            var wsFF = package.Workbook.Worksheets.Add("ФирмыТопливо");
            wsFF.Cells[1, 1].Value = "Фирма"; wsFF.Cells[1, 2].Value = "Код топлива";
            var ff = _dbService.GetAllFirmFuels();
            for (int i = 0; i < ff.Count; i++)
            {
                wsFF.Cells[i + 2, 1].Value = ff[i].FirmName;
                wsFF.Cells[i + 2, 2].Value = ff[i].FuelId;
            }
            if (wsFF.Dimension != null)
                wsFF.Cells[wsFF.Dimension.Address].AutoFitColumns();

            var wsClients = package.Workbook.Worksheets.Add("Клиенты");
            wsClients.Cells[1, 1].Value = "Карт-счет"; wsClients.Cells[1, 2].Value = "ФИО"; wsClients.Cells[1, 3].Value = "Адрес"; wsClients.Cells[1, 4].Value = "Телефон";
            var clients = _dbService.GetAllClients();
            for (int i = 0; i < clients.Count; i++)
            {
                wsClients.Cells[i + 2, 1].Value = clients[i].CardNumber;
                wsClients.Cells[i + 2, 2].Value = clients[i].FullName;
                wsClients.Cells[i + 2, 3].Value = clients[i].Address;
                wsClients.Cells[i + 2, 4].Value = clients[i].Phone;
            }
            if (wsClients.Dimension != null)
                wsClients.Cells[wsClients.Dimension.Address].AutoFitColumns();

            var wsSales = package.Workbook.Worksheets.Add("Продажи");
            wsSales.Cells[1, 1].Value = "ID"; wsSales.Cells[1, 2].Value = "Дата"; wsSales.Cells[1, 3].Value = "Карт-счет"; wsSales.Cells[1, 4].Value = "Код АЗС"; wsSales.Cells[1, 5].Value = "Код топлива"; wsSales.Cells[1, 6].Value = "Количество";
            var sales = _dbService.GetAllSales();
            for (int i = 0; i < sales.Count; i++)
            {
                wsSales.Cells[i + 2, 1].Value = sales[i].SaleId;
                wsSales.Cells[i + 2, 2].Value = sales[i].SaleDate;
                wsSales.Cells[i + 2, 3].Value = sales[i].CardNumber;
                wsSales.Cells[i + 2, 4].Value = sales[i].StationId;
                wsSales.Cells[i + 2, 5].Value = sales[i].FuelId;
                wsSales.Cells[i + 2, 6].Value = sales[i].Quantity;
            }
            if (wsSales.Dimension != null)
                wsSales.Cells[wsSales.Dimension.Address].AutoFitColumns();

            package.SaveAs(new FileInfo(filePath));
            Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusMessage = "Excel экспортирован");
            Log($"Экспорт Excel: {filePath}");
        });
    }

    #endregion

    #region JSON helpers

    private class JsonImportData
    {
        public List<JsonFirm> фирмы { get; set; } = new();
        public List<JsonGasStation> азс { get; set; } = new();
        public List<JsonFuel> топливо { get; set; } = new();
        public List<JsonFirmFuel> фирмы_топливо { get; set; } = new();
        public List<JsonClient> клиенты { get; set; } = new();
        public List<JsonSale> продажи { get; set; } = new();
    }

    private class JsonFirm { public string название_фирмы { get; set; } = ""; public string юридический_адрес { get; set; } = ""; public string телефон { get; set; } = ""; }
    private class JsonGasStation { public int код_азс { get; set; } public string название_фирмы { get; set; } = ""; public string адрес_азс { get; set; } = ""; }
    private class JsonFuel { public int код_топлива { get; set; } public string вид_топлива { get; set; } = ""; public string единица_измерения { get; set; } = ""; public double цена_руб { get; set; } }
    private class JsonFirmFuel { public string название_фирмы { get; set; } = ""; public int код_топлива { get; set; } }
    private class JsonClient { public string карт_счет { get; set; } = ""; public string фио { get; set; } = ""; public string адрес { get; set; } = ""; public string телефон { get; set; } = ""; }
    private class JsonSale { public int id_продажи { get; set; } public string дата_продажи { get; set; } = ""; public string карт_счет { get; set; } = ""; public int код_азс { get; set; } public int код_топлива { get; set; } public double количество { get; set; } }

    #endregion
}
