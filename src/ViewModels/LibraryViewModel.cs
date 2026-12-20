using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class LibraryViewModel : SearchableCatalogViewModel<CatalogItem>
{
    private readonly IWorkoutStore _store;
    private bool _isSubscribed;
    private Routine? _selectedSettingsRoutine;
    private ExerciseCatalogItem? _selectedSettingsExercise;

    public IReadOnlyList<string> ExerciseCategoryOptions { get; } =
        ["Chest", "Back", "Legs", "Shoulders", "Biceps", "Triceps", "Core", "Cardio", "Full Body", "Kettlebell"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRoutinesMode))]
    [NotifyPropertyChangedFor(nameof(SearchPlaceholder))]
    [NotifyPropertyChangedFor(nameof(SectionTitle))]
    [NotifyPropertyChangedFor(nameof(NewItemButtonText))]
    public partial int SelectedSegmentIndex { get; set; }

    [ObservableProperty]
    public partial bool IsRoutineSettingsOpen { get; set; }

    [ObservableProperty]
    public partial string SettingsRoutineName { get; set; }

    [ObservableProperty]
    public partial string SettingsRoutineStatus { get; set; }

    [ObservableProperty]
    public partial bool SettingsRoutineIsHidden { get; set; }

    [ObservableProperty]
    public partial bool IsExerciseSettingsOpen { get; set; }

    [ObservableProperty]
    public partial bool IsCategoryPickerOpen { get; set; }

    [ObservableProperty]
    public partial string SettingsExerciseName { get; set; }

    [ObservableProperty]
    public partial string SettingsExerciseCategory { get; set; }

    public bool IsRoutinesMode => SelectedSegmentIndex == 0;
    public string SearchPlaceholder => IsRoutinesMode ? "Search routines..." : "Search exercises...";
    public string SectionTitle => IsRoutinesMode ? "Routines" : "Exercises";
    public string NewItemButtonText => IsRoutinesMode ? "New Routine" : "New Exercise";
    public string TodayDateLabel => _store.TodayDateLabel;

    public LibraryViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "Library";
        SettingsRoutineName = string.Empty;
        SettingsRoutineStatus = string.Empty;
        SettingsExerciseName = string.Empty;
        SettingsExerciseCategory = string.Empty;
        RefreshFilteredItems();
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.RoutinesChanged += OnRoutinesChanged;
            _isSubscribed = true;
        }

        RefreshFilteredItems();
    }

    public override void OnDisappearing()
    {
        IsRoutineSettingsOpen = false;
        IsExerciseSettingsOpen = false;
        IsCategoryPickerOpen = false;
        _selectedSettingsRoutine = null;
        _selectedSettingsExercise = null;
        Unsubscribe();
        base.OnDisappearing();
    }

    private void OnRoutinesChanged()
    {
        MainThread.BeginInvokeOnMainThread(RefreshFilteredItems);
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.RoutinesChanged -= OnRoutinesChanged;
        _isSubscribed = false;
    }

    public override void Dispose()
    {
        Unsubscribe();
        base.Dispose();
    }

    partial void OnSelectedSegmentIndexChanged(int value)
    {
        RefreshFilteredItems();
    }

    protected override IEnumerable<CatalogItem> GetSourceItems() =>
        IsRoutinesMode ? _store.LibraryRoutines : _store.LibraryExercises;

    private string BuildRoutineStatusText(Routine routine)
    {
        if (routine.IsHiddenFromStart)
            return "Hidden from Start";

        var lastDone = _store.GetRoutineLastDoneDate(routine.Name);
        if (lastDone is null || _store.IsRoutineStale(routine.Name))
            return "Not done in 14+ days (auto-hidden from Start)";

        return $"Shown on Start · Last done {FitNotesSeedLoader.FormatRelativeLastDone(lastDone.Value, DateTime.Today)}";
    }

    [RelayCommand]
    private async Task SelectItemAsync(CatalogItem? item)
    {
        if (item == null || IsRoutineSettingsOpen || IsExerciseSettingsOpen || IsCategoryPickerOpen) return;

        if (item is Routine)
        {
            await NavigateToAsync($"routine-detail?routineName={Uri.EscapeDataString(item.Name)}");
        }
        else
        {
            await NavigateToAsync($"exercise-history?exerciseName={Uri.EscapeDataString(item.Name)}&showAddButton=true");
        }
    }

    [RelayCommand]
    private void OpenItemMenu(CatalogItem? item)
    {
        if (item is Routine routine)
        {
            OpenRoutineSettings(routine);
        }
        else if (item is ExerciseCatalogItem exercise)
        {
            _selectedSettingsExercise = exercise;
            SettingsExerciseName = exercise.Name;
            SettingsExerciseCategory = string.IsNullOrWhiteSpace(exercise.Category)
                ? "General"
                : $"Category: {exercise.Category}";
            IsExerciseSettingsOpen = true;
        }
    }

    [RelayCommand]
    private void OpenRoutineSettings(CatalogItem? item)
    {
        if (item is not Routine routine)
            return;

        _selectedSettingsRoutine = routine;
        SettingsRoutineName = routine.Name;
        SettingsRoutineIsHidden = routine.IsHiddenFromStart;
        SettingsRoutineStatus = BuildRoutineStatusText(routine);
        IsRoutineSettingsOpen = true;
    }

    [RelayCommand]
    private void DismissExerciseSettings()
    {
        IsExerciseSettingsOpen = false;
        _selectedSettingsExercise = null;
    }

    [RelayCommand]
    private async Task RenameSelectedExerciseAsync()
    {
        var exercise = _selectedSettingsExercise;
        if (exercise is null) return;

        var oldName = exercise.Name;
        IsExerciseSettingsOpen = false;
        _selectedSettingsExercise = null;

        var newName = await DisplayPromptAsync(
            "Rename Exercise",
            "Enter a new name for this exercise:",
            "Save",
            "Cancel",
            oldName);

        if (string.IsNullOrWhiteSpace(newName))
            return;

        var renamed = _store.RenameLibraryExercise(oldName, newName);
        if (!renamed && !newName.Trim().Equals(oldName, StringComparison.OrdinalIgnoreCase))
        {
            await DisplayAlertAsync("Could Not Rename", "An exercise with that name already exists.", "OK", "Close");
        }
    }

    [RelayCommand]
    private void OpenCategoryPicker()
    {
        if (_selectedSettingsExercise is null) return;
        IsExerciseSettingsOpen = false;
        IsCategoryPickerOpen = true;
    }

    [RelayCommand]
    private void DismissCategoryPicker()
    {
        IsCategoryPickerOpen = false;
        _selectedSettingsExercise = null;
    }

    [RelayCommand]
    private void SelectExerciseCategory(string? category)
    {
        var exercise = _selectedSettingsExercise;
        IsCategoryPickerOpen = false;
        _selectedSettingsExercise = null;

        if (exercise is null || string.IsNullOrWhiteSpace(category))
            return;

        _store.UpdateLibraryExerciseCategory(exercise.Name, category);
    }

    [RelayCommand]
    private async Task DeleteSelectedExerciseAsync()
    {
        var exercise = _selectedSettingsExercise;
        if (exercise is null) return;

        var exerciseName = exercise.Name;
        IsExerciseSettingsOpen = false;
        _selectedSettingsExercise = null;

        var confirmed = await DisplayAlertAsync(
            $"Delete \"{exerciseName}\"?",
            "Past workouts in History will be kept.",
            "Delete",
            "Cancel");

        if (!confirmed) return;
        _store.DeleteLibraryExercise(exerciseName);
    }

    [RelayCommand]
    private void DismissRoutineSettings()
    {
        IsRoutineSettingsOpen = false;
        _selectedSettingsRoutine = null;
    }

    [RelayCommand]
    private void ToggleRoutineVisibility()
    {
        if (_selectedSettingsRoutine is null) return;

        var newHidden = !_selectedSettingsRoutine.IsHiddenFromStart;
        _store.SetRoutineHiddenFromStart(_selectedSettingsRoutine.Name, newHidden);
        IsRoutineSettingsOpen = false;
        _selectedSettingsRoutine = null;
    }

    [RelayCommand]
    private async Task RenameSelectedRoutineAsync()
    {
        var routine = _selectedSettingsRoutine;
        if (routine is null) return;

        var oldName = routine.Name;
        IsRoutineSettingsOpen = false;
        _selectedSettingsRoutine = null;

        var newName = await DisplayPromptAsync(
            "Rename Routine",
            "Enter a new name for this routine:",
            "Save",
            "Cancel",
            oldName);

        if (string.IsNullOrWhiteSpace(newName))
            return;

        var renamed = _store.RenameRoutine(oldName, newName);
        if (!renamed && !newName.Trim().Equals(oldName, StringComparison.OrdinalIgnoreCase))
        {
            await DisplayAlertAsync("Could Not Rename", "A routine with that name already exists.", "OK", "Close");
        }
    }

    [RelayCommand]
    private async Task DeleteSelectedRoutineAsync()
    {
        var routine = _selectedSettingsRoutine;
        if (routine is null) return;

        var routineName = routine.Name;
        IsRoutineSettingsOpen = false;
        _selectedSettingsRoutine = null;

        var confirmed = await DisplayAlertAsync(
            $"Delete \"{routineName}\"?",
            "Past workouts in History will be kept.",
            "Delete",
            "Cancel");

        if (!confirmed) return;
        _store.DeleteRoutine(routineName);
    }

    [RelayCommand]
    private async Task NewRoutineAsync()
    {
        if (IsRoutinesMode)
        {
            var name = await DisplayPromptAsync("New Routine", "Enter routine name:", "Create", "Cancel", "e.g. Upper Push/Pull");
            if (!string.IsNullOrWhiteSpace(name))
            {
                _store.AddLibraryRoutine(name, SelectedCategory ?? "Chest");
                RefreshFilteredItems();
            }
        }
        else
        {
            var name = await DisplayPromptAsync("New Exercise", "Enter exercise name:", "Create", "Cancel", "e.g. Bulgarian Split Squats");
            if (!string.IsNullOrWhiteSpace(name))
            {
                _store.AddLibraryExercise(name, SelectedCategory ?? "Chest");
                RefreshFilteredItems();
            }
        }
    }
}
