namespace FitSyntax.Models;

public class FitSyntaxBackup
{
    public int SchemaVersion { get; set; } = 2;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public string ActiveRoutineTitle { get; set; } = "";
    public DateTime? ActiveSessionDate { get; set; }
    public Routine RecommendedRoutine { get; set; } = new();
    public List<Routine> SplitRoutines { get; set; } = new();
    public List<MuscleGroup> MuscleGroups { get; set; } = new();
    public List<ActiveExercise> ActiveExercises { get; set; } = new();
    public List<WorkoutHistoryItem> HistoryItems { get; set; } = new();
    public List<Routine> LibraryRoutines { get; set; } = new();
    public List<ExerciseCatalogItem> LibraryExercises { get; set; } = new();
}
