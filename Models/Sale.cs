using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class Sale : INotifyPropertyChanged
{
    private int _saleId;
    private DateTime _saleDate;
    private string _cardNumber = string.Empty;
    private string? _clientName;
    private int _stationId;
    private string? _stationAddress;
    private string? _firmName;
    private int _fuelId;
    private string? _fuelType;
    private string? _fuelUnit;
    private double _fuelPrice;
    private double _quantity;

    public int SaleId
    {
        get => _saleId;
        set { _saleId = value; OnPropertyChanged(); }
    }

    public DateTime SaleDate
    {
        get => _saleDate;
        set { _saleDate = value; OnPropertyChanged(); }
    }

    public string CardNumber
    {
        get => _cardNumber;
        set { _cardNumber = value; OnPropertyChanged(); }
    }

    public string? ClientName
    {
        get => _clientName;
        set { _clientName = value; OnPropertyChanged(); }
    }

    public int StationId
    {
        get => _stationId;
        set { _stationId = value; OnPropertyChanged(); }
    }

    public string? StationAddress
    {
        get => _stationAddress;
        set { _stationAddress = value; OnPropertyChanged(); }
    }

    public string? FirmName
    {
        get => _firmName;
        set { _firmName = value; OnPropertyChanged(); }
    }

    public int FuelId
    {
        get => _fuelId;
        set { _fuelId = value; OnPropertyChanged(); }
    }

    public string? FuelType
    {
        get => _fuelType;
        set { _fuelType = value; OnPropertyChanged(); }
    }

    public string? FuelUnit
    {
        get => _fuelUnit;
        set { _fuelUnit = value; OnPropertyChanged(); }
    }

    public double FuelPrice
    {
        get => _fuelPrice;
        set { _fuelPrice = value; OnPropertyChanged(); }
    }

    public double Quantity
    {
        get => _quantity;
        set { _quantity = value; OnPropertyChanged(); OnPropertyChanged(nameof(TotalAmount)); }
    }

    public double TotalAmount => Quantity * FuelPrice;

    public string FormattedDate => SaleDate.ToString("dd.MM.yyyy");

    public string FormattedQuantity => $"{Quantity:N2} {FuelUnit ?? ""}".Trim();

    public string FormattedTotal => $"{TotalAmount:N2} руб.";

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() =>
        $"Продажа #{SaleId}: {ClientName} — {FuelType} {FormattedQuantity} = {FormattedTotal}";
}
