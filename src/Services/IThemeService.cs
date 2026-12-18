namespace FitSyntax.Services;

public enum AppThemePreference
{
    Dark,
    Light,
    System
}

public interface IThemeService
{
    AppThemePreference CurrentPreference { get; }
    AppTheme ActiveTheme { get; }
    event EventHandler<AppTheme>? ThemeChanged;

    void Initialize();
    void SetTheme(AppThemePreference preference);
    void ToggleTheme();
}
