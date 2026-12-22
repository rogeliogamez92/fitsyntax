using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

[QueryProperty(nameof(TargetRoutineName), "targetRoutine")]
[QueryProperty(nameof(TargetHistoryId), "targetHistoryId")]
public partial class ExercisePickerViewModel : SearchableCatalogViewModel<ExerciseCatalogItem>
{
    private readonly IWorkoutStore _store;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRoutineTarget))]
    [NotifyPropertyChangedFor(nameof(PageSubtitle))]
    [NotifyPropertyChangedFor(nameof(SectionSubtitle))]
    public partial string TargetRoutineName { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistoryTarget))]
    [NotifyPropertyChangedFor(nameof(PageSubtitle))]
    [NotifyPropertyChangedFor(nameof(SectionSubtitle))]
    public partial string TargetHistoryId { get; set; }

    public bool IsRoutineTarget => !string.IsNullOrWhiteSpace(TargetRoutineName);
    public bool IsHistoryTarget => !string.IsNullOrWhiteSpace(TargetHistoryId);
    public string PageSubtitle => IsRoutineTarget
        ? $"Add to {TargetRoutineName}"
        : IsHistoryTarget
            ? "Add to past workout"
            : "Select from library";
    public string SectionSubtitle => IsRoutineTarget
        ? "· Tap to add to routine"
        : "· Tap to add to workout";

    public ExercisePickerViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "Add Exercise";
        TargetRoutineName = string.Empty;
        TargetHistoryId = string.Empty;
        RefreshFilteredItems();
    }

    protected override IEnumerable<ExerciseCatalogItem> GetSourceItems() => _store.LibraryExercises;

    [RelayCommand]
    private async Task SelectExerciseAsync(ExerciseCatalogItem? exercise)
    {
        if (exercise == null) return;

        if (IsRoutineTarget)
        {
            _store.AddExerciseToRoutine(TargetRoutineName, exercise.Name);
        }
        else if (IsHistoryTarget)
        {
            _store.AddExerciseToHistoryWorkout(TargetHistoryId, exercise.Name, exercise.Category, exercise.AccentColorHex, exercise.IconGlyph);
        }
        else
        {
            _store.AddExerciseToSession(exercise.Name, exercise.Category, exercise.AccentColorHex, exercise.IconGlyph);
        }

        await GoBackAsync();
    }

    [RelayCommand]
    private async Task CreateCustomExerciseAsync()
    {
        var name = await DisplayPromptAsync("New Exercise", "Enter exercise name:", "Add", "Cancel", "e.g. Bulgarian Split Squats");
        if (string.IsNullOrWhiteSpace(name)) return;

        _store.AddLibraryExercise(name, SelectedCategory ?? "Chest");
        var created = _store.LibraryExercises.FirstOrDefault();
        if (created != null)
        {
            if (IsRoutineTarget)
            {
                _store.AddExerciseToRoutine(TargetRoutineName, created.Name);
            }
            else if (IsHistoryTarget)
            {
                _store.AddExerciseToHistoryWorkout(TargetHistoryId, created.Name, created.Category, created.AccentColorHex, created.IconGlyph);
            }
            else
            {
                _store.AddExerciseToSession(created.Name, created.Category, created.AccentColorHex, created.IconGlyph);
            }
        }

        await GoBackAsync();
    }
}
