using System.Globalization;
using Avalonia.Media;
using Launcher.Converters;
using Launcher.Core;
using Launcher.Core.Warcraft3.Types;
using Launcher.Models;
using Launcher.Services;
using Launcher.ViewModels;
using Xunit;

namespace Launcher.Tests;

public class ViewModelAndConverterTests
{
    [Fact]
    public void MainViewModel_InitializesWithSettings()
    {
        var settings = new AppSettings
        {
            HostAddress = "10.147.18.2",
            Version = WarcraftVersion.V1_26,
            GameType = WarcraftType.TheFrozenThrone,
            AutoReconnect = true,
            LogExpanded = true,
            ThemeMode = ThemeMode.Dark
        };

        var logService = new LogService();
        var vm = new MainViewModel(settings, logService);

        Assert.Equal("10.147.18.2", vm.HostAddress);
        Assert.Equal(WarcraftVersion.V1_26, vm.SelectedVersion);
        Assert.Equal(WarcraftType.TheFrozenThrone, vm.SelectedGameType);
        Assert.True(vm.AutoReconnect);
        Assert.True(vm.IsLogExpanded);
        Assert.Equal(ThemeMode.Dark, vm.CurrentThemeMode);
        Assert.True(vm.CanConnect);
        Assert.False(vm.IsRunning);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("192.168.1.1", true)]
    [InlineData("10.147.20.5", true)]
    [InlineData("myhost.zerotier.net", true)]
    public void MainViewModel_CanConnect_ValidatesHostAddress(string host, bool expectedCanConnect)
    {
        var settings = new AppSettings { HostAddress = host };
        var vm = new MainViewModel(settings, new LogService());

        Assert.Equal(expectedCanConnect, vm.CanConnect);
    }

    [Fact]
    public void MainViewModel_ToggleLogExpandedCommand_TogglesState()
    {
        var vm = new MainViewModel(new AppSettings(), new LogService());
        var initial = vm.IsLogExpanded;

        vm.ToggleLogExpandedCommand.Execute(null);
        Assert.NotEqual(initial, vm.IsLogExpanded);

        vm.ToggleLogExpandedCommand.Execute(null);
        Assert.Equal(initial, vm.IsLogExpanded);
    }

    [Fact]
    public void Converters_ConvertAppropriately()
    {
        var levelConverter = new LogLevelToBrushConverter();
        var infoBrush = levelConverter.Convert(LogLevel.Info, typeof(IBrush), null, CultureInfo.InvariantCulture) as IBrush;
        var successBrush = levelConverter.Convert(LogLevel.Success, typeof(IBrush), null, CultureInfo.InvariantCulture) as IBrush;
        var warnBrush = levelConverter.Convert(LogLevel.Warning, typeof(IBrush), null, CultureInfo.InvariantCulture) as IBrush;
        var errorBrush = levelConverter.Convert(LogLevel.Error, typeof(IBrush), null, CultureInfo.InvariantCulture) as IBrush;

        Assert.NotNull(infoBrush);
        Assert.NotNull(successBrush);
        Assert.NotNull(warnBrush);
        Assert.NotNull(errorBrush);

        var enumConverter = new EnumDescriptionConverter();
        var result = enumConverter.Convert(WarcraftType.TheFrozenThrone, typeof(string), null, CultureInfo.InvariantCulture);
        Assert.Equal("The Frozen Throne", result);
    }

    [Fact]
    public void ReconnectManager_StartAndStop_TransitionsState()
    {
        var manager = new ReconnectManager();
        Assert.False(manager.IsReconnecting);

        manager.Start();
        Assert.True(manager.IsReconnecting);

        manager.Stop();
        Assert.False(manager.IsReconnecting);
    }
}
