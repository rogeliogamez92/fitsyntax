using System.Collections.ObjectModel;
using System.ComponentModel;
using FitSyntax.Models;

namespace FitSyntax.Services;

public interface IWorkoutStore : INotifyPropertyChanged
{
    string ActiveRoutineTitle { get; set; }
    DateTime? ActiveSessionDate { get; set; }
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

    event Action? RoutinesChanged;

    void StartRoutine(string routineName);
    void StartFromHistory(WorkoutHistoryItem historyItem);
    void ClearActiveSession();
    void RenameActiveRoutine(string newName);
    void RemoveExerciseFromSession(ActiveExercise exercise);
    void MoveActiveExercise(ActiveExercise exercise, int delta);
    Routine SaveActiveAsNewRoutine(string name);
    void FinishWorkout();
    void MarkActiveSessionLogged();
    bool RefreshForCurrentDate();
    void AddExerciseToSession(string name, string category, string accentHex, string iconGlyph = "\ue908");
    void AddLibraryRoutine(string name, string category);
    void AddLibraryExercise(string name, string category);

    DateTime? GetRoutineLastDoneDate(string routineName);
    bool IsRoutineStale(string routineName);
    bool HasWorkoutDoneToday();
    IReadOnlyList<Routine> GetActiveStartRoutines();
    Routine? FindRoutineByName(string routineName);
    void AddExerciseToRoutine(string routineName, string exerciseName);
    void RemoveExerciseFromRoutine(string routineName, string exerciseName);
    void MoveRoutineExercise(string routineName, int oldIndex, int newIndex);
    WorkoutHistoryItem CreateHistoryWorkout(DateTime date, string routineName);
    void UpdateHistoryWorkoutMetadata(string historyId, string title, DateTime date);
    void AddExerciseToHistoryWorkout(string historyId, string name, string category, string accentHex, string iconGlyph = "\ue908");
    void RemoveExerciseFromHistoryWorkout(string historyId, ActiveExercise exercise);
    void AddSetToHistoryExercise(string historyId, ActiveExercise exercise);
    void RemoveSetFromHistoryExercise(string historyId, ActiveExercise exercise, WorkoutSet set);
    void DeleteHistoryWorkout(string historyId);
    void SaveHistoryWorkoutChanges(string historyId);
    bool RenameLibraryExercise(string oldName, string newName);
    void UpdateLibraryExerciseCategory(string exerciseName, string newCategory);
    void DeleteLibraryExercise(string exerciseName);
    void SetRoutineHiddenFromStart(string routineName, bool isHidden);
    bool RenameRoutine(string oldName, string newName);
    void DeleteRoutine(string routineName);
    string GetPreviousSetSummary(string exerciseName, int setIndex);
    (double WeightLb, string WeightUnit, int Reps)? GetPreviousSetValues(string exerciseName, int setIndex);
    IReadOnlyList<ExerciseHistoryEntry> GetExerciseHistory(string exerciseName);
    ExerciseCatalogItem? FindCatalogExercise(string exerciseName);
    void RefreshExercisePr(ActiveExercise exercise);

    string ExportBackupJson();
    bool TryImportBackupJson(string json, out string? errorMessage);
    void SaveLocal();
    void SaveLocalImmediate();
}
