using System.Text.Json;
using System.Text.Json.Serialization;
using Launcher.Core.Warcraft3.Types;

namespace Launcher.Core;

public enum ThemeMode
{
    System,
    Light,
    Dark
}

public class AppSettings
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WC3LanGame");

    private static readonly string SettingsFilePath = Path.Combine(
        SettingsDirectory, "settings.json");

    public string? HostAddress { get; set; }
    public string? WarcraftExecutablePath { get; set; }
    public WarcraftVersion? Version { get; set; }
    public WarcraftType? GameType { get; set; }
    public bool AutoReconnect { get; set; }
    public bool LogExpanded { get; set; }
    public ThemeMode ThemeMode { get; set; } = ThemeMode.System;

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
                return new AppSettings();

            var json = File.ReadAllText(SettingsFilePath);
            return JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings) ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            var json = JsonSerializer.Serialize(this, AppSettingsJsonContext.Default.AppSettings);
            File.WriteAllText(SettingsFilePath, json);
        }
        catch (IOException)
        {
            // Settings save is best-effort — don't crash if disk is unavailable
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal partial class AppSettingsJsonContext : JsonSerializerContext
{
}
