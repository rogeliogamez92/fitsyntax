using System.Collections.ObjectModel;
using System.ComponentModel;
using FitSyntax.Models;

namespace FitSyntax.Services;

public interface IWorkoutStore : INotifyPropertyChanged
{
    string ActiveRoutineTitle { get; set; }
    bool HasActiveSession { get; }
    bool HasModifiedExercises { get; }
    string TodayDateLabel { get; }
    Routine RecommendedRoutine { get; }

    ObservableCollection<Routine> SplitRoutines { get; }
    ObservableCollection<MuscleGroup> MuscleGroups { get; }
    ObservableCollection<ActiveExercise> ActiveExercises { get; }
    ObservableCollection<WorkoutHistoryItem> HistoryItems { get; }
    ObservableCollection<Routine> LibraryRoutines { get; }
    ObservableCollection<ExerciseCatalogItem> LibraryExercises { get; }

    void StartRoutine(string routineName);
    void StartFromHistory(WorkoutHistoryItem historyItem);
    void ClearActiveSession();
    void RenameActiveRoutine(string newName);
    void RemoveExerciseFromSession(ActiveExercise exercise);
    void MoveActiveExercise(ActiveExercise exercise, int delta);
    Routine SaveActiveAsNewRoutine(string name);
    void FinishWorkout();
    void AddExerciseToSession(string name, string category, string accentHex, string iconGlyph = "\ue908");
    void AddLibraryRoutine(string name, string category);
    void AddLibraryExercise(string name, string category);
    string GetPreviousSetSummary(string exerciseName, int setIndex);
    (double WeightLb, string WeightUnit, int Reps)? GetPreviousSetValues(string exerciseName, int setIndex);
    IReadOnlyList<ExerciseHistoryEntry> GetExerciseHistory(string exerciseName);
    ExerciseCatalogItem? FindCatalogExercise(string exerciseName);

    string ExportBackupJson();
    bool TryImportBackupJson(string json, out string? errorMessage);
    void SaveLocal();
    void SaveLocalImmediate();
}
