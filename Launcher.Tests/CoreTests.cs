using System.Net;
using System.Text.Json;
using Launcher.Core;
using Launcher.Core.Extensions;
using Launcher.Core.Network;
using Launcher.Core.Warcraft3;
using Launcher.Core.Warcraft3.Types;
using Launcher.Models;
using Launcher.Services;
using Launcher.ViewModels;
using Xunit;

namespace Launcher.Tests;

public class PacketProcessorTests
{
    [Fact]
    public void GenerateQueryForLanGamesPacket_CreatesValidHeaderAndPayload()
    {
        var hostInfo = new HostInfo("127.0.0.1", WarcraftVersion.V1_26, WarcraftType.TheFrozenThrone);
        var packet = WarcraftPacketProcessor.GenerateQueryForLanGamesPacket(hostInfo);

        Assert.Equal(16, packet.Length);
        Assert.Equal(0xF7, packet[0]); // Header Magic Byte
        Assert.Equal(0x2F, packet[1]); // OP Code Query
        Assert.Equal(16, BitConverter.ToUInt16(packet, 2)); // Length

        // "PX3W" (TheFrozenThrone reversed)
        Assert.Equal((byte)'P', packet[4]);
        Assert.Equal((byte)'X', packet[5]);
        Assert.Equal((byte)'3', packet[6]);
        Assert.Equal((byte)'W', packet[7]);

        // Version ID for V1_26 = 0x1A = 26
        Assert.Equal(0x1A, packet[8]);
    }

    [Fact]
    public void GenerateGameCancelledPacket_CreatesValidPacket()
    {
        uint gameId = 12345;
        var packet = WarcraftPacketProcessor.GenerateGameCancelledPacket(gameId);

        Assert.Equal(8, packet.Length);
        Assert.Equal(0xF7, packet[0]);
        Assert.Equal(0x33, packet[1]); // OP Code Game Cancelled
        Assert.Equal(8, BitConverter.ToUInt16(packet, 2));
        Assert.Equal(gameId, BitConverter.ToUInt32(packet, 4));
    }

    [Fact]
    public void GenerateGameAnnouncePacket_CalculatesPlayerCountsCorrectly()
    {
        var game = new GameInfo(
            GameId: 99,
            Name: "DotA v6.83d",
            Port: 6112,
            GameType: WarcraftType.TheFrozenThrone,
            SlotsCount: 10,
            CurrentPlayersCount: 3,
            PlayerSlotsCount: 10,
            MapName: "Maps\\DotA.w3x",
            MapWidth: 128,
            MapHeight: 128
        );

        var packet = WarcraftPacketProcessor.GenerateGameAnnouncePacket(game);

        Assert.Equal(16, packet.Length);
        Assert.Equal(0xF7, packet[0]);
        Assert.Equal(0x32, packet[1]); // OP Code Game Players Changed
        Assert.Equal(99u, BitConverter.ToUInt32(packet, 4));
        // Total players = 3 + 10 - 10 = 3
        Assert.Equal(3u, BitConverter.ToUInt32(packet, 8));
        Assert.Equal(10u, BitConverter.ToUInt32(packet, 12));
    }
}

public class EnumAndTypeTests
{
    [Fact]
    public void EnumExtensions_ReturnsCorrectDescriptions()
    {
        Assert.Equal("The Frozen Throne", WarcraftType.TheFrozenThrone.Description());
        Assert.Equal("Reign of Chaos", WarcraftType.ReignOfChaos.Description());

        Assert.Equal("1.26", WarcraftVersion.V1_26.Version());
        Assert.Equal("1.21", WarcraftVersion.V1_21.Version());
        Assert.Equal("1.29", WarcraftVersion.V1_29.Version());
    }

    [Theory]
    [InlineData(64, 64, "Small")]
    [InlineData(128, 128, "Medium")]
    [InlineData(256, 256, "Huge")]
    public void GameInfo_MapSizeCategory_CalculatedAccurately(ushort w, ushort h, string expectedCategory)
    {
        var game = new GameInfo(1, "Test", 6112, WarcraftType.TheFrozenThrone, 8, 2, 8, "map.w3x", w, h);
        Assert.Equal(expectedCategory, game.MapSizeCategory);
    }
}

public class AppSettingsTests
{
    [Fact]
    public void AppSettings_Serialization_PreservesValues()
    {
        var settings = new AppSettings
        {
            HostAddress = "192.168.1.50",
            Version = WarcraftVersion.V1_26,
            GameType = WarcraftType.TheFrozenThrone,
            AutoReconnect = true,
            LogExpanded = true,
            ThemeMode = ThemeMode.Dark
        };

        var json = JsonSerializer.Serialize(settings);
        var deserialized = JsonSerializer.Deserialize<AppSettings>(json);

        Assert.NotNull(deserialized);
        Assert.Equal("192.168.1.50", deserialized.HostAddress);
        Assert.Equal(WarcraftVersion.V1_26, deserialized.Version);
        Assert.Equal(WarcraftType.TheFrozenThrone, deserialized.GameType);
        Assert.True(deserialized.AutoReconnect);
        Assert.True(deserialized.LogExpanded);
        Assert.Equal(ThemeMode.Dark, deserialized.ThemeMode);
    }
}

public class LogServiceTests
{
    [Fact]
    public void LogService_RecordsEntriesAndUpdatesLatestStatus()
    {
        var logService = new LogService();
        logService.Log("Test info message", LogLevel.Info);
        logService.Log("Test success message", LogLevel.Success);

        Assert.Equal(2, logService.Entries.Count);
        Assert.Equal("Test success message", logService.LatestStatus);

        logService.Clear();
        Assert.Empty(logService.Entries);
    }
}

public class NetworkScannerTests
{
    [Fact]
    public void NetworkScanner_ResolvesLocalIPCorrectly()
    {
        var ip = NetworkScanner.ResolveHost("127.0.0.1");
        Assert.NotNull(ip);
        Assert.Equal(IPAddress.Loopback, ip);
    }

    [Fact]
    public void NetworkScanner_HandlesInvalidHostGracefully()
    {
        var ip = NetworkScanner.ResolveHost("invalid.hostname.nonexistent.local");
        Assert.Null(ip);
    }
}
