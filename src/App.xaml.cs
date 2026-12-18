using FitSyntax.Services;
using Microsoft.Extensions.Logging;

namespace FitSyntax;

public partial class App : Application
{
    public App(IThemeService themeService, ILogger<App> logger)
    {
        InitializeComponent();
        themeService.Initialize();
#if DEBUG
        PerfLog.AppStarted(logger, "Debug", DeviceInfo.Current.Platform.ToString());
#else
        PerfLog.AppStarted(logger, "Release", DeviceInfo.Current.Platform.ToString());
#endif
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());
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
