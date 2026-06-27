using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using KursMVVM.ViewModels;

namespace KursMVVM;

public class ViewLocator : IDataTemplate
{
    public Control? Build(object? data)
    {
        if (data is null)
            return null;

        var viewModelName = data.GetType().Name;

        var viewName = viewModelName.Replace("ViewModel", "View");
        var fullTypeName = $"KursMVVM.Views.{viewName}";

        var type = Type.GetType(fullTypeName);
        if (type is not null)
        {
            return (Control)Activator.CreateInstance(type)!;
        }

        return new TextBlock { Text = $"View not found: {viewName}" };
    }

    public bool Match(object? data)
    {
        return data is ViewModelBase;
    }
}