using FitSyntax.Services;

namespace FitSyntax;

public partial class App : Application
{
    public App(IThemeService themeService)
    {
        InitializeComponent();
        themeService.Initialize();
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
