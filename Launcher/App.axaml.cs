using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Launcher.ViewModels;
using Launcher.Views;

namespace Launcher;

public class App : Application
{
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _mainViewModel = new MainViewModel();
            _mainWindow = new MainWindow
            {
                DataContext = _mainViewModel,
            };

            desktop.MainWindow = _mainWindow;
            desktop.Exit += (_, _) => _mainViewModel.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void ToggleMainWindow()
    {
        if (_mainWindow == null) return;

        if (_mainWindow.WindowState == WindowState.Minimized || !_mainWindow.IsVisible)
        {
            _mainWindow.Show();
            _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Activate();
        }
        else
        {
            _mainWindow.WindowState = WindowState.Minimized;
        }
    }

    private void TrayIcon_OnClicked(object? sender, EventArgs e)
    {
        ToggleMainWindow();
    }

    private void TrayShowHide_OnClick(object? sender, EventArgs e)
    {
        ToggleMainWindow();
    }

    private async void TrayConnect_OnClick(object? sender, EventArgs e)
    {
        try
        {
            if (_mainViewModel != null)
            {
                await _mainViewModel.ToggleConnectAsync();
            }
        }
        catch (Exception)
        {
            // TODO handle exception
        }
    }

    private async void TrayWc3_OnClick(object? sender, EventArgs e)
    {
        try
        {
            if (_mainViewModel != null)
            {
                await _mainViewModel.ToggleWc3Async();
            }
        }
        catch (Exception)
        {
            // TODO handle exception
        }
    }

    private void TrayExit_OnClick(object? sender, EventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }
}