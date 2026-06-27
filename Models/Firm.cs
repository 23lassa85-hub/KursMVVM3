using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class Firm : INotifyPropertyChanged
{
    private string _firmName = string.Empty;
    private string _legalAddress = string.Empty;
    private string _phone = string.Empty;

    public string FirmName
    {
        get => _firmName;
        set { _firmName = value; OnPropertyChanged(); }
    }

    public string LegalAddress
    {
        get => _legalAddress;
        set { _legalAddress = value; OnPropertyChanged(); }
    }

    public string Phone
    {
        get => _phone;
        set { _phone = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() => FirmName;
}
