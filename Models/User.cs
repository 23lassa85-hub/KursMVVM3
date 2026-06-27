using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public enum UserRole
{
    Administrator,
    Cashier
}

public class User : INotifyPropertyChanged
{
    private int _userId;
    private string _login = string.Empty;
    private string _passwordHash = string.Empty;
    private UserRole _role;
    private int? _cashierId;

    public int UserId
    {
        get => _userId;
        set { _userId = value; OnPropertyChanged(); }
    }

    public string Login
    {
        get => _login;
        set { _login = value; OnPropertyChanged(); }
    }

    public string PasswordHash
    {
        get => _passwordHash;
        set { _passwordHash = value; OnPropertyChanged(); }
    }

    public UserRole Role
    {
        get => _role;
        set { _role = value; OnPropertyChanged(); }
    }

    public int? CashierId
    {
        get => _cashierId;
        set { _cashierId = value; OnPropertyChanged(); }
    }

    public string RoleDisplay => Role == UserRole.Administrator ? "Администратор" : "Кассир";

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() => $"[{Login}] {RoleDisplay}";
}
