using FitSyntax.Pages;
using FitSyntax.Services;
using FitSyntax.ViewModels;
using Microsoft.Extensions.Logging;

namespace FitSyntax;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("SpaceGrotesk-Regular.ttf", "SpaceGroteskRegular");
                fonts.AddFont("SpaceGrotesk-Medium.ttf", "SpaceGroteskMedium");
                fonts.AddFont("SpaceGrotesk-SemiBold.ttf", "SpaceGroteskSemiBold");
                fonts.AddFont("SpaceGrotesk-Bold.ttf", "SpaceGroteskBold");
                fonts.AddFont("JetBrainsMono-Regular.ttf", "JetBrainsMonoRegular");
                fonts.AddFont("JetBrainsMono-Medium.ttf", "JetBrainsMonoMedium");
                fonts.AddFont("JetBrainsMono-SemiBold.ttf", "JetBrainsMonoSemiBold");
                fonts.AddFont("JetBrainsMono-Bold.ttf", "JetBrainsMonoBold");
                fonts.AddFont("FitSyntaxIcons.ttf", "FitSyntaxIcons");
            });

        // Services
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<IWorkoutStore, WorkoutStore>();
        builder.Services.AddSingleton<IBackupService, BackupService>();

        // ViewModels
        builder.Services.AddTransient<TodayViewModel>();
        builder.Services.AddTransient<LiveWorkoutViewModel>();
        builder.Services.AddTransient<ExerciseFocusViewModel>();
        builder.Services.AddTransient<HistoryViewModel>();
        builder.Services.AddTransient<LibraryViewModel>();
        builder.Services.AddTransient<ExercisePickerViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();

        // Pages
        builder.Services.AddTransient<TodayPage>();
        builder.Services.AddTransient<LiveWorkoutPage>();
        builder.Services.AddTransient<ExerciseFocusPage>();
        builder.Services.AddTransient<HistoryPage>();
        builder.Services.AddTransient<LibraryPage>();
        builder.Services.AddTransient<ExercisePickerPage>();
        builder.Services.AddTransient<SettingsPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

#if ANDROID
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, view) =>
        {
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
        });
#endif

        return builder.Build();
    }
}
