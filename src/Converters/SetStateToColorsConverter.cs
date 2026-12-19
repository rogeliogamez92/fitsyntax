using System.Collections.Concurrent;
using System.Globalization;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.Converters;

public class SetStateToColorsConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<Color, SolidColorBrush> BrushCache = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        Color color;
        if (value is not SetState state)
        {
            color = Colors.Transparent;
        }
        else
        {
            var mode = parameter as string ?? "Text";
            color = mode switch
            {
                "Dot" => state switch
                {
                    SetState.Completed => ThemeResources.GetColor("Success", Colors.LightGreen),
                    SetState.Active => ThemeResources.GetColor("Primary", Colors.LightBlue),
                    _ => ThemeResources.GetColor("BorderDefault", Colors.Gray)
                },
                "Background" => state switch
                {
                    SetState.Completed => ThemeResources.GetColor("SurfaceContainer", Colors.Transparent),
                    SetState.Active => ThemeResources.GetColor("SurfaceContainerHigh", Colors.Transparent),
                    _ => ThemeResources.GetColor("SurfaceCard", Colors.Transparent)
                },
                "Border" => state switch
                {
                    SetState.Active => ThemeResources.GetColor("BorderFocus", Colors.LightBlue),
                    _ => Colors.Transparent
                },
                _ => state switch
                {
                    SetState.Active => ThemeResources.GetColor("Primary", Colors.LightBlue),
                    SetState.Completed => ThemeResources.GetColor("TextPrimary", Colors.White),
                    _ => ThemeResources.GetColor("TextPrimary", Colors.White)
                }
            };
        }

        return typeof(Brush).IsAssignableFrom(targetType)
            ? BrushCache.GetOrAdd(color, static c => new SolidColorBrush(c))
            : color;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
