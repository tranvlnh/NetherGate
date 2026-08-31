using Launcher.Core.Warcraft3.Types;

namespace Launcher.Core.Extensions;

public static class EnumExtensions
{
    public static string Version(this WarcraftVersion value)
    {
        return value switch
        {
            WarcraftVersion.V1_21 => "1.21",
            WarcraftVersion.V1_22 => "1.22",
            WarcraftVersion.V1_23 => "1.23",
            WarcraftVersion.V1_24 => "1.24",
            WarcraftVersion.V1_25 => "1.25",
            WarcraftVersion.V1_26 => "1.26",
            WarcraftVersion.V1_27 => "1.27",
            WarcraftVersion.V1_28 => "1.28",
            WarcraftVersion.V1_29 => "1.29",
            _ => value.ToString()
        };
    }

    public static string Description(this Enum value)
    {
        return value switch
        {
            WarcraftType.ReignOfChaos => "Reign of Chaos",
            WarcraftType.TheFrozenThrone => "The Frozen Throne",
            WarcraftVersion v => v.Version(),
            ThemeMode.System => "System",
            ThemeMode.Light => "Light",
            ThemeMode.Dark => "Dark",
            _ => value.ToString()
        };
    }

    public static byte Id(this WarcraftVersion value)
    {
        return (byte)value;
    }
}
