namespace FitSyntax.Models;

public class WorkoutHistoryItem
{
    public string Id { get; set; } = "";
    public DateTime Date { get; set; }
    public string DateLabel { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string AccentColorHex { get; set; } = "#4ADE80";
    public string IconGlyph { get; set; } = "🏋";
    public string WeekGroup { get; set; } = "";
    public List<ActiveExercise> Exercises { get; set; } = new();
}
