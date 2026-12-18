namespace FitSyntax.Services;

public static class ThemeResources
{
    public static Color GetColor(string key, Color? fallback = null)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color)
            return color;

        return fallback ?? Colors.Transparent;
    }

    public static Style? GetStyle(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Style style)
            return style;

        return null;
    }
}
