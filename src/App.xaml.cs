using FitSyntax.Services;
using Microsoft.Extensions.Logging;

namespace FitSyntax;

public partial class App : Application
{
    private readonly IWorkoutStore _store;

    public App(ILogger<App> logger, IWorkoutStore store)
    {
        _store = store;
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;
#if DEBUG
        PerfLog.AppStarted(logger, "Debug", DeviceInfo.Current.Platform.ToString());
#else
        PerfLog.AppStarted(logger, "Release", DeviceInfo.Current.Platform.ToString());
#endif
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());
        window.Resumed += (_, _) => _store.RefreshForCurrentDate();
        window.Deactivated += (_, _) => _store.SaveLocalImmediate();
        window.Stopped += (_, _) => _store.SaveLocalImmediate();
        window.Destroying += (_, _) => _store.SaveLocalImmediate();
#if WINDOWS
        // Portrait Android phone dimensions for fast local iteration without an emulator
        window.Width = 412;
        window.Height = 915;
#if DEBUG
        FitSyntax.WinUI.WindowsSmokeTestBridge.Start();
#endif
#endif
        return window;
    }
}
