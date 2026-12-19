namespace FitSyntax.Models;

public class ExerciseHistoryEntry
{
    public DateTime Date { get; set; }
    public string DateLabel { get; set; } = string.Empty;
    public string WorkoutTitle { get; set; } = string.Empty;
    public string AccentColorHex { get; set; } = "#89B4FA";
    public string SummaryLabel { get; set; } = string.Empty;
    public List<ExerciseHistorySetRow> Sets { get; set; } = [];
}

public class ExerciseHistorySetRow
{
    public int SetNumber { get; set; }
    public string DisplayText { get; set; } = string.Empty;
}
