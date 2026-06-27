using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class Fuel : INotifyPropertyChanged
{
    private int _fuelId;
    private string _fuelType = string.Empty;
    private string _unit = string.Empty;
    private double _price;

    public int FuelId
    {
        get => _fuelId;
        set { _fuelId = value; OnPropertyChanged(); }
    }

    public string FuelType
    {
        get => _fuelType;
        set { _fuelType = value; OnPropertyChanged(); }
    }

    public string Unit
    {
        get => _unit;
        set { _unit = value; OnPropertyChanged(); }
    }

    public double Price
    {
        get => _price;
        set { _price = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() => $"[{FuelId}] {FuelType} ({Price:N2} руб./{Unit})";
}
