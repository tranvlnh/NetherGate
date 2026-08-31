using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Launcher.Models;

namespace Launcher.Converters;

public class LogLevelToBrushConverter : IValueConverter
{
    public static readonly LogLevelToBrushConverter Instance = new();

    private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#94A3B8")); // Slate 400
    private static readonly IBrush SuccessBrush = new SolidColorBrush(Color.Parse("#4ADE80")); // Emerald 400
    private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#FACC15")); // Yellow 400
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#F87171")); // Red 400

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is LogLevel level)
        {
            return level switch
            {
                LogLevel.Success => SuccessBrush,
                LogLevel.Warning => WarningBrush,
                LogLevel.Error => ErrorBrush,
                _ => InfoBrush
            };
        }

        return InfoBrush;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
