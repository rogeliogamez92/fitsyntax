using FitSyntax.Pages;

namespace FitSyntax;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("exercise-focus", typeof(ExerciseFocusPage));
        Routing.RegisterRoute("exercise-history", typeof(ExerciseHistoryPage));
        Routing.RegisterRoute("exercise-picker", typeof(ExercisePickerPage));
        Routing.RegisterRoute("routine-detail", typeof(RoutineDetailPage));
        Routing.RegisterRoute("settings", typeof(SettingsPage));
        Routing.RegisterRoute("workout-history-detail", typeof(WorkoutHistoryDetailPage));
#if WINDOWS
        // Hide WinUI's top TabBar; BasePage renders a bottom tab bar on Windows to match Android 1:1
        Shell.SetTabBarIsVisible(this, false);
#endif
    }
}
