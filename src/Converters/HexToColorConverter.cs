using System.Collections.Concurrent;
using System.Globalization;

namespace FitSyntax.Converters;

public class HexToColorConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, Color> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Color Resolve(string? hex, Color? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback ?? Colors.Transparent;

        return Cache.GetOrAdd(hex, static key =>
        {
            try
            {
                return Color.FromArgb(key);
            }
            catch
            {
                return Colors.Transparent;
            }
        });
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is string hex ? Resolve(hex) : Colors.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
