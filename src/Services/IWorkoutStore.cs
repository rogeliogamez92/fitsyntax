using System.Collections.ObjectModel;
using System.ComponentModel;
using FitSyntax.Models;

namespace FitSyntax.Services;

public interface IWorkoutStore : INotifyPropertyChanged
{
    string ActiveRoutineTitle { get; set; }
    string TodayDateLabel { get; }
    Routine RecommendedRoutine { get; }

    ObservableCollection<Routine> SplitRoutines { get; }
    ObservableCollection<MuscleGroup> MuscleGroups { get; }
    ObservableCollection<ActiveExercise> ActiveExercises { get; }
    ObservableCollection<WorkoutHistoryItem> HistoryItems { get; }
    ObservableCollection<Routine> LibraryRoutines { get; }
    ObservableCollection<ExerciseCatalogItem> LibraryExercises { get; }

    void StartRoutine(string routineName);
    void FinishWorkout();
    void AddExerciseToSession(string name, string category, string accentHex, string iconGlyph = "\ueb43");
    void AddLibraryRoutine(string name, string category);
    void AddLibraryExercise(string name, string category);

    string ExportBackupJson();
    bool TryImportBackupJson(string json, out string? errorMessage);
    void SaveLocal();
}
