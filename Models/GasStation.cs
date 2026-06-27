using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class GasStation : INotifyPropertyChanged
{
    private int _stationId;
    private string _firmName = string.Empty;
    private string _address = string.Empty;
    private string? _firmNameDisplay;

    public int StationId
    {
        get => _stationId;
        set { _stationId = value; OnPropertyChanged(); }
    }

    public string FirmName
    {
        get => _firmName;
        set { _firmName = value; OnPropertyChanged(); }
    }

    public string Address
    {
        get => _address;
        set { _address = value; OnPropertyChanged(); }
    }

    public string? FirmNameDisplay
    {
        get => _firmNameDisplay;
        set { _firmNameDisplay = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() => $"[{StationId}] {Address} ({FirmName})";
}
