using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class Client : INotifyPropertyChanged
{
    private string _cardNumber = string.Empty;
    private string _fullName = string.Empty;
    private string _address = string.Empty;
    private string _phone = string.Empty;

    public string CardNumber
    {
        get => _cardNumber;
        set { _cardNumber = value; OnPropertyChanged(); }
    }

    public string FullName
    {
        get => _fullName;
        set { _fullName = value; OnPropertyChanged(); }
    }

    public string Address
    {
        get => _address;
        set { _address = value; OnPropertyChanged(); }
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

    public override string ToString() => $"[{CardNumber}] {FullName}";
}
