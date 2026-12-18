using CommunityToolkit.Mvvm.ComponentModel;

namespace FitSyntax.Models;

public partial class CalendarDay : ObservableObject
{
    public int DayNumber { get; set; }
    public DateTime Date { get; set; }
    public bool IsCurrentMonth { get; set; }
    public WorkoutHistoryItem? Workout { get; set; }
    public bool HasWorkout => Workout != null;
    public string DotColorHex => Workout?.AccentColorHex ?? "";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
