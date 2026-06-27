using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KursMVVM.Models;

public class AuditLog : INotifyPropertyChanged
{
    private int _logId;
    private DateTime _timestamp;
    private string _username = string.Empty;
    private string _action = string.Empty;
    private string _details = string.Empty;

    public int LogId
    {
        get => _logId;
        set { _logId = value; OnPropertyChanged(); }
    }

    public DateTime Timestamp
    {
        get => _timestamp;
        set { _timestamp = value; OnPropertyChanged(); }
    }

    public string Username
    {
        get => _username;
        set { _username = value; OnPropertyChanged(); }
    }

    public string Action
    {
        get => _action;
        set { _action = value; OnPropertyChanged(); }
    }

    public string Details
    {
        get => _details;
        set { _details = value; OnPropertyChanged(); }
    }

    public string FormattedTimestamp => Timestamp.ToString("dd.MM.yyyy HH:mm:ss");

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
