using KursMVVM.Models;
using System;

namespace KursMVVM.Services;

public class AuthService
{
    private readonly DataBaseService _dbService;

    public User? CurrentUser { get; private set; }

    public bool IsAdmin => CurrentUser?.Role == UserRole.Administrator;

    public bool IsCashier => CurrentUser?.Role == UserRole.Cashier;

    public int? CurrentCashierId => CurrentUser?.CashierId;

    public string CurrentUserName => CurrentUser?.Login ?? "Гость";

    public AuthService(DataBaseService dbService)
    {
        _dbService = dbService;
    }

    public bool Login(string login, string password)
    {
        var user = _dbService.AuthenticateUser(login, password);
        if (user is null) return false;

        CurrentUser = user;
        _dbService.LogAudit(login, "LOGIN", $"Вход в систему, роль: {user.Role}");
        return true;
    }

    public event EventHandler? LoggedOut;

    public void Logout()
    {
        CurrentUser = null;
        LoggedOut?.Invoke(this, EventArgs.Empty);
    }

    public bool RegisterCashier(string login, string password, int cashierId)
    {
        try
        {
            _dbService.RegisterUser(login, password, UserRole.Cashier, cashierId);
            _dbService.LogAudit(CurrentUser?.Login ?? "system", "REGISTER", $"Регистрация кассира: {login}");
            return true;
        }
        catch
        {
            return false;
        }
    }
}
