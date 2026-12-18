using FitSyntax.Resources.Themes;

namespace FitSyntax.Services;

public sealed class ThemeService : IThemeService
{
    private const string ThemePreferenceKey = "fitsyntax_theme_preference";

    public AppThemePreference CurrentPreference { get; private set; } = AppThemePreference.Dark;
    public AppTheme ActiveTheme { get; private set; } = AppTheme.Dark;
    public event EventHandler<AppTheme>? ThemeChanged;

    public void Initialize()
    {
        var saved = Preferences.Default.Get(ThemePreferenceKey, nameof(AppThemePreference.Dark));
        if (!Enum.TryParse<AppThemePreference>(saved, out var pref))
            pref = AppThemePreference.Dark;

        ApplyTheme(pref, persist: false);
    }

    public void SetTheme(AppThemePreference preference)
    {
        ApplyTheme(preference, persist: true);
    }

    public void ToggleTheme()
    {
        var next = ActiveTheme == AppTheme.Dark ? AppThemePreference.Light : AppThemePreference.Dark;
        SetTheme(next);
    }

    private void ApplyTheme(AppThemePreference preference, bool persist)
    {
        CurrentPreference = preference;
        if (persist)
            Preferences.Default.Set(ThemePreferenceKey, preference.ToString());

        var app = Application.Current;
        if (app == null)
            return;

        AppTheme resolved = preference switch
        {
            AppThemePreference.Light => AppTheme.Light,
            AppThemePreference.Dark => AppTheme.Dark,
            _ => app.RequestedTheme == AppTheme.Light ? AppTheme.Light : AppTheme.Dark
        };

        app.UserAppTheme = preference switch
        {
            AppThemePreference.Light => AppTheme.Light,
            AppThemePreference.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };

        var merged = app.Resources.MergedDictionaries;
        var existingTheme = merged.FirstOrDefault(d => d is DarkTheme || d is LightTheme);
        var wantsLight = resolved == AppTheme.Light;

        if (existingTheme != null)
        {
            var isAlreadyMatch = wantsLight ? existingTheme is LightTheme : existingTheme is DarkTheme;
            if (!isAlreadyMatch)
            {
                merged.Remove(existingTheme);
                merged.Add(wantsLight ? new LightTheme() : new DarkTheme());
            }
        }
        else
        {
            merged.Add(wantsLight ? new LightTheme() : new DarkTheme());
        }

        ActiveTheme = resolved;
        ThemeChanged?.Invoke(this, resolved);
    }
}
