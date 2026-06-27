using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class FirmFuel : INotifyPropertyChanged
{
    private string _firmName = string.Empty;
    private int _fuelId;
    private string? _fuelType;
    private string? _fuelUnit;
    private double _fuelPrice;

    public string FirmName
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

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() => $"{FirmName} → {FuelType} ({FuelPrice:N2} руб.)";
}
