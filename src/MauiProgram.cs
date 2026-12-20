using FitSyntax.Pages;
using FitSyntax.Services;
using FitSyntax.ViewModels;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace FitSyntax;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Overlap local JSON disk read + deserialization with MAUI & Shell initialization
        WorkoutStore.StartEarlyPreload();

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("SpaceGrotesk-Regular.ttf", "SpaceGroteskRegular");
                fonts.AddFont("SpaceGrotesk-Medium.ttf", "SpaceGroteskMedium");
                fonts.AddFont("SpaceGrotesk-SemiBold.ttf", "SpaceGroteskSemiBold");
                fonts.AddFont("SpaceGrotesk-Bold.ttf", "SpaceGroteskBold");
                fonts.AddFont("JetBrainsMono-Medium.ttf", "JetBrainsMonoMedium");
                fonts.AddFont("JetBrainsMono-SemiBold.ttf", "JetBrainsMonoSemiBold");
                fonts.AddFont("JetBrainsMono-Bold.ttf", "JetBrainsMonoBold");
                fonts.AddFont("FitSyntaxIcons.ttf", "FitSyntaxIcons");
            });

        // Services
        builder.Services.AddSingleton<IWorkoutStore, WorkoutStore>();
        builder.Services.AddSingleton<IBackupService, BackupService>();
        builder.Services.AddSingleton<ILogExportService, LogExportService>();

        // ViewModels
        builder.Services.AddTransient<TodayViewModel>();
        builder.Services.AddTransient<LiveWorkoutViewModel>();
        builder.Services.AddTransient<ExerciseFocusViewModel>();
        builder.Services.AddTransient<ExerciseHistoryViewModel>();
        builder.Services.AddTransient<HistoryViewModel>();
        builder.Services.AddTransient<WorkoutHistoryDetailViewModel>();
        builder.Services.AddTransient<LibraryViewModel>();
        builder.Services.AddTransient<RoutineDetailViewModel>();
        builder.Services.AddTransient<ExercisePickerViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();

        // Pages
        builder.Services.AddTransient<TodayPage>();
        builder.Services.AddTransient<LiveWorkoutPage>();
        builder.Services.AddTransient<ExerciseFocusPage>();
        builder.Services.AddTransient<ExerciseHistoryPage>();
        builder.Services.AddTransient<HistoryPage>();
        builder.Services.AddTransient<WorkoutHistoryDetailPage>();
        builder.Services.AddTransient<LibraryPage>();
        builder.Services.AddTransient<RoutineDetailPage>();
        builder.Services.AddTransient<ExercisePickerPage>();
        builder.Services.AddTransient<SettingsPage>();

        ConfigureSerilog(builder);

#if ANDROID
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, view) =>
        {
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });
#elif WINDOWS
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoBorder", (handler, view) =>
        {
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Background = null;
            handler.PlatformView.Padding = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.MinHeight = 0;
        });
#endif

        return builder.Build();
    }

    private static void ConfigureSerilog(MauiAppBuilder builder)
    {
        var logPath = Path.Combine(FileSystem.AppDataDirectory, "logs", "fitsyntax.log");

        var logConfig = new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .WriteTo.Debug(outputTemplate: "[{Timestamp:HH:mm:ss.fff} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
#else
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
#endif
            .WriteTo.Async(a => a.File(
                logPath,
                rollingInterval: RollingInterval.Infinite,
                retainedFileCountLimit: 2,
                fileSizeLimitBytes: 5 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"));

        Log.Logger = logConfig.CreateLogger();
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(Log.Logger, dispose: true);
    }
}
