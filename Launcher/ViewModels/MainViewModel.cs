using System.Collections.ObjectModel;
using System.Net;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Launcher.Core;
using Launcher.Core.Extensions;
using Launcher.Core.Network;
using Launcher.Core.Warcraft3;
using Launcher.Core.Warcraft3.Types;
using Launcher.Models;
using Launcher.Services;
using Timer = System.Timers.Timer;

namespace Launcher.ViewModels;

public partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly AppSettings _settings;
    private readonly ILogService _logService;
    private readonly ReconnectManager _reconnectManager = new();
    private readonly Timer _wc3StatusTimer = new(3000);

    private ProxyService? _proxyService;
    private CancellationTokenSource? _scanCts;
    private HostInfo? _lastHostInfo;
    private bool _disposed;

    // Brushes for Status Badges
    private static readonly IBrush InactiveBrush = new SolidColorBrush(Color.Parse("#64748B")); // Slate 500
    private static readonly IBrush SuccessBrush = new SolidColorBrush(Color.Parse("#22C55E")); // Green 500
    private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#EAB308")); // Yellow 500

    // Delegates for Platform Dialogs
    public Func<Task<string?>>? RequestFilePickerAsync { get; set; }
    private static Action<string, string>? RequestNotification => null;

    #region Observable Properties - Settings

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConnect))]
    public partial string HostAddress { get; set; } = "";

    [ObservableProperty] public partial WarcraftVersion SelectedVersion { get; set; } = WarcraftVersion.V1_26;
    [ObservableProperty] public partial WarcraftType SelectedGameType { get; set; } = WarcraftType.TheFrozenThrone;
    [ObservableProperty] public partial bool AutoReconnect { get; set; }

    [ObservableProperty] private bool _isLogExpanded;

    [ObservableProperty] private ThemeMode _currentThemeMode = ThemeMode.System;

    [ObservableProperty] private string? _warcraftExecutablePath;

    [ObservableProperty] private string _installedWc3VersionText = "";

    #endregion

    #region Observable Properties - Network & Proxy State

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConnect))]
    [NotifyPropertyChangedFor(nameof(IsDisconnected))]
    [NotifyPropertyChangedFor(nameof(TrayConnectText))]
    private bool _isRunning;

    public bool IsDisconnected => !IsRunning;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanConnect))]
    private bool _isConnecting;

    [ObservableProperty] private bool _isReconnecting;

    [ObservableProperty] private string _connectionStatusText = "Not connected";

    [ObservableProperty] private IBrush _connectionStatusBrush = InactiveBrush;

    [ObservableProperty] private string _resolvedServerAddress = "-";

    [ObservableProperty] private string _latencyText = "-";

    [ObservableProperty] private int _connectionCount;

    [ObservableProperty] private GameInfo? _currentGame;

    [ObservableProperty] private bool _hasGame;

    [ObservableProperty] private string _gameName = "-";

    [ObservableProperty] private string _gamePort = "-";

    [ObservableProperty] private string _gameTypeDisplay = "-";

    [ObservableProperty] private string _mapName = "-";

    [ObservableProperty] private string _mapSizeDisplay = "-";

    [ObservableProperty] private string _playersCountDisplay = "-";

    #endregion

    #region Observable Properties - Network Scanner

    [ObservableProperty] private bool _isScanning;

    [ObservableProperty] private double _scanProgress;

    [ObservableProperty] private string _scanStatusText = "Scanning network...";

    public ObservableCollection<string> ScannedHosts { get; } = [];

    #endregion

    #region Observable Properties - Warcraft 3 Process

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(TrayWc3Text))]
    private bool _isWc3Running;

    [ObservableProperty] private string _wc3RunningStatusText = "WC3 isn't running";

    [ObservableProperty] private IBrush _wc3RunningStatusBrush = InactiveBrush;

    #endregion

    #region Observable Properties - Logs & Status

    public ObservableCollection<LogEntry> LogEntries => _logService.Entries;

    [ObservableProperty] private string _latestStatusMessage = "Ready";

    [ObservableProperty] private string _trayTooltipText = "NetherGate - WC3 Lan Game";

    public string TrayConnectText => IsRunning ? "Disconnect" : "Connect";
    public string TrayWc3Text => IsWc3Running ? "Stop WC3" : "Run WC3";

    public bool CanConnect => !IsRunning && !IsConnecting && IsHostAddressValid(HostAddress);

    #endregion

    #region Lists for UI ComboBoxes

    public WarcraftVersion[] AvailableVersions { get; } = Enum.GetValues<WarcraftVersion>();
    public WarcraftType[] AvailableGameTypes { get; } = Enum.GetValues<WarcraftType>();
    public ThemeMode[] AvailableThemeModes { get; } = Enum.GetValues<ThemeMode>();

    #endregion

    public MainViewModel()
        : this(AppSettings.Load(), new LogService())
    {
    }

    public MainViewModel(AppSettings settings, ILogService logService)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));

        _logService.LatestStatusChanged += (_, status) => { LatestStatusMessage = status; };

        _reconnectManager.ReconnectScheduled += ReconnectManager_ReconnectScheduled;
        _reconnectManager.ReconnectRequested += ReconnectManager_ReconnectRequested;

        LoadSettings();
        ApplyThemeMode(CurrentThemeMode);

        _wc3StatusTimer.Elapsed += (_, _) => UpdateWc3RunningStatus();
        _wc3StatusTimer.Start();
        UpdateWc3RunningStatus();

        // Initial background network scan
        Dispatcher.UIThread.Post(async void () =>
        {
            try
            {
                await ScanNetworkAsync();
            }
            catch (Exception)
            {
                // TODO handle exception
            }
        });
    }

    #region Settings Management

    private bool _isLoaded;

    private void LoadSettings()
    {
        _isLoaded = false;

        HostAddress = _settings.HostAddress ?? "";
        AutoReconnect = _settings.AutoReconnect;
        IsLogExpanded = _settings.LogExpanded;
        CurrentThemeMode = _settings.ThemeMode;
        WarcraftExecutablePath = _settings.WarcraftExecutablePath;

        if (_settings.Version.HasValue)
        {
            SelectedVersion = _settings.Version.Value;
        }
        else
        {
            TryDetectInstalledVersion(WarcraftExecutablePath);
        }

        if (_settings.GameType.HasValue)
        {
            SelectedGameType = _settings.GameType.Value;
        }

        UpdateInstalledWc3VersionDisplay();
        _isLoaded = true;
    }

    private void SaveSettings()
    {
        if (!_isLoaded) return;

        _settings.HostAddress = HostAddress;
        _settings.Version = SelectedVersion;
        _settings.GameType = SelectedGameType;
        _settings.AutoReconnect = AutoReconnect;
        _settings.LogExpanded = IsLogExpanded;
        _settings.ThemeMode = CurrentThemeMode;
        _settings.WarcraftExecutablePath = WarcraftExecutablePath;
        _settings.Save();
    }

    partial void OnHostAddressChanged(string value)
    {
        _ = value;
        SaveSettings();
    }

    partial void OnSelectedVersionChanged(WarcraftVersion value)
    {
        _ = value;
        SaveSettings();
    }

    partial void OnSelectedGameTypeChanged(WarcraftType value)
    {
        _ = value;
        SaveSettings();
    }

    partial void OnAutoReconnectChanged(bool value)
    {
        _ = value;
        SaveSettings();
    }

    partial void OnIsLogExpandedChanged(bool value)
    {
        _ = value;
        SaveSettings();
    }
    
    partial void OnCurrentThemeModeChanged(ThemeMode value)
    {
        ApplyThemeMode(value);
        SaveSettings();
    }

    private static void ApplyThemeMode(ThemeMode mode)
    {
        if (Application.Current == null) return;

        Application.Current.RequestedThemeVariant = mode switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    private void TryDetectInstalledVersion(string? executablePath)
    {
        var installed = WarcraftExecutable.GetInstalledWc3Version(executablePath);
        if (string.IsNullOrWhiteSpace(installed)) return;

        foreach (var version in AvailableVersions)
        {
            if (version.Version() == installed)
            {
                SelectedVersion = version;
                break;
            }
        }
    }

    private void UpdateInstalledWc3VersionDisplay()
    {
        var ver = WarcraftExecutable.GetInstalledWc3Version(WarcraftExecutablePath);
        InstalledWc3VersionText = string.IsNullOrWhiteSpace(ver) ? "" : $"Installed: v{ver}";
    }

    #endregion

    #region Connection & Proxy Logic

    [RelayCommand]
    private async Task ConnectAsync()
    {
        if (IsRunning || IsConnecting) return;

        var host = HostAddress.Trim();
        if (!IsHostAddressValid(host))
        {
            _logService.Log("Please enter a valid IP address or hostname.", LogLevel.Warning);
            return;
        }

        IsConnecting = true;
        ConnectionStatusText = "Resolving host...";
        ConnectionStatusBrush = WarningBrush;

        HostInfo hostInfo = new(host, SelectedVersion, SelectedGameType);
        var success = await Task.Run(() => StartProxyInternal(hostInfo));

        IsConnecting = false;
        if (!success)
        {
            ResetUiToDisconnected();
        }
    }

    [RelayCommand]
    private void Disconnect()
    {
        StopProxy(userInitiated: true);
    }

    [RelayCommand]
    public async Task ToggleConnectAsync()
    {
        if (IsRunning)
        {
            Disconnect();
        }
        else
        {
            await ConnectAsync();
        }
    }

    private bool StartProxyInternal(HostInfo hostInfo)
    {
        _proxyService = new ProxyService();

        try
        {
            _proxyService.Start(hostInfo);
        }
        catch (SocketException ex)
        {
            _proxyService.Dispose();
            _proxyService = null;
            _logService.Log($"Unable to start listener: {ex.Message}", LogLevel.Error);
            return false;
        }
        catch (InvalidOperationException ex)
        {
            _proxyService.Dispose();
            _proxyService = null;
            _logService.Log($"Error: {ex.Message}", LogLevel.Error);
            return false;
        }

        _proxyService.GameFound += ProxyService_GameFound;
        _proxyService.GameLost += ProxyService_GameLost;
        _proxyService.Notification += ProxyService_Notification;
        _proxyService.ConnectionCountChanged += ProxyService_ConnectionCountChanged;
        _proxyService.Faulted += ProxyService_Faulted;

        _lastHostInfo = hostInfo;

        var serverAddress = _proxyService.ServerAddress?.ToString() ?? hostInfo.Hostname;
        var description = serverAddress == hostInfo.Hostname
            ? hostInfo.Hostname
            : $"{hostInfo.Hostname} ({serverAddress})";

        Dispatcher.UIThread.Post(() =>
        {
            ResolvedServerAddress = description;
            IsRunning = true;
            ConnectionStatusText = "Searching for game...";
            ConnectionStatusBrush = WarningBrush;
            _logService.Log($"Proxy started, connected to {description}", LogLevel.Success);
            UpdateTrayStatus();
        });

        return true;
    }

    private void StopProxy(bool userInitiated = true)
    {
        if (userInitiated)
            _reconnectManager.Stop();

        if (_proxyService != null)
        {
            _proxyService.GameFound -= ProxyService_GameFound;
            _proxyService.GameLost -= ProxyService_GameLost;
            _proxyService.Notification -= ProxyService_Notification;
            _proxyService.ConnectionCountChanged -= ProxyService_ConnectionCountChanged;
            _proxyService.Faulted -= ProxyService_Faulted;
            _proxyService.Dispose();
            _proxyService = null;
        }

        Dispatcher.UIThread.Post(() =>
        {
            IsRunning = false;
            IsConnecting = false;
            IsReconnecting = false;
            ResetGameInfoDisplay();

            if (userInitiated)
            {
                _logService.Log("Proxy stopped");
                ResetUiToDisconnected();
            }
        });
    }

    private void ResetUiToDisconnected()
    {
        ConnectionStatusText = "Not connected";
        ConnectionStatusBrush = InactiveBrush;
        LatencyText = "-";
        ConnectionCount = 0;
        ResolvedServerAddress = "-";
        UpdateTrayStatus();
    }

    private void ResetGameInfoDisplay()
    {
        CurrentGame = null;
        HasGame = false;
        GameName = "-";
        GamePort = "-";
        GameTypeDisplay = "-";
        MapName = "-";
        MapSizeDisplay = "-";
        PlayersCountDisplay = "-";
        LatencyText = "-";
    }

    private void ProxyService_GameFound(object? sender, GameInfo gameInfo)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var isNewGame = !HasGame;
            CurrentGame = gameInfo;
            HasGame = true;

            GameName = gameInfo.Name;
            GamePort = gameInfo.Port.ToString();
            GameTypeDisplay = gameInfo.GameType.Description();
            MapName = gameInfo.MapName;
            MapSizeDisplay = $"{gameInfo.MapSizeCategory} ({gameInfo.MapHeight}x{gameInfo.MapWidth})";
            PlayersCountDisplay =
                $"{gameInfo.CurrentPlayersCount} / {gameInfo.PlayerSlotsCount} / {gameInfo.SlotsCount}";

            var latency = _proxyService?.LatencyMs ?? -1;
            LatencyText = latency >= 0 ? $"{latency} ms" : "-";
            var latencySuffix = latency >= 0 ? $" ({latency}ms)" : "";

            ConnectionStatusText = $"Game found{latencySuffix}";
            ConnectionStatusBrush = SuccessBrush;
            UpdateTrayStatus();

            if (isNewGame)
            {
                RequestNotification?.Invoke("WC3 Proxy", $"Game found: {gameInfo.Name}");
            }
        });
    }

    private void ProxyService_GameLost(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            ResetGameInfoDisplay();
            ConnectionStatusText = "Searching for game...";
            ConnectionStatusBrush = WarningBrush;
            UpdateTrayStatus();
        });
    }

    private void ProxyService_Notification(object? sender, string text)
    {
        _logService.Log(text);
    }

    private void ProxyService_ConnectionCountChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            ConnectionCount = _proxyService?.ConnectionCount ?? 0;
            UpdateTrayStatus();
        });
    }

    private void ProxyService_Faulted(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_reconnectManager.IsReconnecting) return;

            RequestNotification?.Invoke("WC3 Proxy", "Connection lost");

            if (!AutoReconnect)
            {
                _logService.Log("Proxy connection lost", LogLevel.Error);
                StopProxy(userInitiated: true);
                return;
            }

            _reconnectManager.Start();
        });
    }

    private void ReconnectManager_ReconnectScheduled(object? sender, ReconnectScheduledEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsReconnecting = true;
            _logService.Log($"Connection lost. Reconnecting in {e.DelaySeconds}s (attempt {e.Attempt})...",
                LogLevel.Warning);
            ConnectionStatusText = $"Reconnecting ({e.Attempt})...";
            ConnectionStatusBrush = WarningBrush;
            UpdateTrayStatus();
        });
    }

    private void ReconnectManager_ReconnectRequested(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(async void () =>
        {
            try
            {
                if (!_reconnectManager.IsReconnecting) return;

                StopProxy(userInitiated: false);

                if (_lastHostInfo == null || !AutoReconnect)
                {
                    _reconnectManager.Stop();
                    _logService.Log("Reconnection cancelled", LogLevel.Warning);
                    ResetUiToDisconnected();
                    return;
                }

                _logService.Log($"Reconnecting to {_lastHostInfo.Hostname}...", LogLevel.Warning);
                var success = await Task.Run(() => StartProxyInternal(_lastHostInfo));

                if (success)
                {
                    _reconnectManager.OnReconnectSucceeded();
                    IsReconnecting = false;
                    _logService.Log("Reconnected successfully", LogLevel.Success);
                    RequestNotification?.Invoke("WC3 Proxy", "Reconnected successfully");
                }
                else
                {
                    _reconnectManager.OnReconnectFailed();
                }
            }
            catch (Exception)
            {
                // TODO handle exception
            }
        });
    }

    #endregion

    #region Network Scanner Logic

    [RelayCommand]
    private async Task ScanNetworkAsync()
    {
        if (IsScanning) return;

        await _scanCts?.CancelAsync()!;
        _scanCts = new CancellationTokenSource();

        IsScanning = true;
        ScanProgress = 0;
        ScanStatusText = "Scanning local networks...";

        var progress = new Progress<double>(fraction =>
        {
            Dispatcher.UIThread.Post(() => { ScanProgress = fraction * 100; });
        });

        try
        {
            var hosts = await NetworkScanner.FindAllActiveIpInAllLocalNetworks(progress, _scanCts.Token);

            ScannedHosts.Clear();
            foreach (var ip in hosts)
            {
                ScannedHosts.Add(ip);
            }

            _logService.Log($"Network scan complete: {hosts.Length} active hosts found");
        }
        catch (OperationCanceledException)
        {
            _logService.Log("Network scan cancelled", LogLevel.Warning);
        }
        finally
        {
            IsScanning = false;
            ScanProgress = 100;
        }
    }

    [RelayCommand]
    private void CancelScan()
    {
        _scanCts?.Cancel();
    }

    #endregion

    #region Warcraft 3 Executable & Process Logic

    private void UpdateWc3RunningStatus()
    {
        var running = WarcraftExecutable.IsWc3ProcessRunning(WarcraftExecutablePath);
        Dispatcher.UIThread.Post(() =>
        {
            IsWc3Running = running;
            Wc3RunningStatusText = running ? "WC3 is running" : "WC3 isn't running";
            Wc3RunningStatusBrush = running ? SuccessBrush : InactiveBrush;
            UpdateTrayStatus();
        });
    }

    [RelayCommand]
    private async Task RunWc3Async()
    {
        var resolvedPath = WarcraftExecutable.ResolveExecutablePath(WarcraftExecutablePath, SelectedGameType);

        if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
        {
            if (RequestFilePickerAsync != null)
            {
                var selected = await RequestFilePickerAsync();
                if (!string.IsNullOrWhiteSpace(selected) && File.Exists(selected))
                {
                    WarcraftExecutablePath = selected;
                    resolvedPath = selected;
                    SaveSettings();
                    TryDetectInstalledVersion(selected);
                    UpdateInstalledWc3VersionDisplay();
                }
                else
                {
                    _logService.Log("Warcraft III executable was not selected.", LogLevel.Warning);
                    return;
                }
            }
            else
            {
                _logService.Log("Warcraft III executable not found. Please browse to war3.exe.", LogLevel.Warning);
                return;
            }
        }

        var message = WarcraftExecutable.RunWc3(resolvedPath);
        _logService.Log(message, message.Contains("started") ? LogLevel.Success : LogLevel.Error);
        RequestNotification?.Invoke("WC3 Lan Game", message);
        UpdateWc3RunningStatus();
    }

    [RelayCommand]
    private void StopWc3()
    {
        var message = WarcraftExecutable.StopWc3ProcessRunning(WarcraftExecutablePath);
        _logService.Log(message);
        RequestNotification?.Invoke("WC3 Lan Game", message);
        UpdateWc3RunningStatus();
    }

    [RelayCommand]
    public async Task ToggleWc3Async()
    {
        if (IsWc3Running)
            StopWc3();
        else
            await RunWc3Async();
    }

    [RelayCommand]
    private async Task BrowseExecutableAsync()
    {
        if (RequestFilePickerAsync == null) return;

        var selected = await RequestFilePickerAsync();
        if (!string.IsNullOrWhiteSpace(selected) && File.Exists(selected))
        {
            WarcraftExecutablePath = selected;
            SaveSettings();
            TryDetectInstalledVersion(selected);
            UpdateInstalledWc3VersionDisplay();
            _logService.Log($"Selected Warcraft III path: {selected}", LogLevel.Success);
        }
    }

    #endregion

    #region UI Helpers & Commands

    [RelayCommand]
    private void ToggleLogExpanded()
    {
        IsLogExpanded = !IsLogExpanded;
    }

    [RelayCommand]
    private void ClearLogs()
    {
        _logService.Clear();
    }

    [RelayCommand]
    private void SetThemeMode(ThemeMode mode)
    {
        CurrentThemeMode = mode;
    }

    private void UpdateTrayStatus()
    {
        if (HasGame && CurrentGame != null)
        {
            var count = ConnectionCount > 0 ? $" ({ConnectionCount})" : "";
            TrayTooltipText = $"WC3 Proxy - {CurrentGame.Name}{count}";
        }
        else if (IsRunning)
        {
            TrayTooltipText = "WC3 Proxy - Searching...";
        }
        else
        {
            TrayTooltipText = "NetherGate - WC3 Lan Game";
        }
    }

    private static bool IsHostAddressValid(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return false;
        var trimmed = address.Trim();

        return IPAddress.TryParse(trimmed, out _) ||
               Uri.CheckHostName(trimmed) != UriHostNameType.Unknown;
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        SaveSettings();
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        StopProxy(userInitiated: true);
        _reconnectManager.Dispose();
        _wc3StatusTimer.Stop();
        _wc3StatusTimer.Dispose();
    }
}