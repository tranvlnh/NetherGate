using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Launcher.ViewModels;
using Launcher.Views;

namespace Launcher;

/// <summary>
/// Given a view model, returns the corresponding view.
/// Native AOT compatible without runtime reflection.
/// </summary>
public class ViewLocator : IDataTemplate
{
    public Control? Build(object? param)
    {
        if (param is null)
            return null;

        return param switch
        {
            MainViewModel => new MainWindow(),
            _ => new TextBlock { Text = "Not Found: " + param.GetType().Name }
        };
    }

    public bool Match(object? data)
    {
        return data is ViewModelBase;
    }
}