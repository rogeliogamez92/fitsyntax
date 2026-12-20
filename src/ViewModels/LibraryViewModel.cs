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
        _selectedSettingsRoutine = null;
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
        if (item == null || IsRoutineSettingsOpen) return;

        if (item is Routine)
        {
            var message = _store.HasActiveSession
                ? _store.ActiveExercises.Any(e => e.Sets.Any(s => s.State == SetState.Completed))
                    ? $"Your completed sets from \"{_store.ActiveRoutineTitle}\" will be saved to History."
                    : "This will replace your current active session."
                : string.Empty;
            var confirmed = await DisplayAlertAsync($"Start \"{item.Name}\"?", message, "Start", "Cancel");
            if (!confirmed) return;

            _store.StartRoutine(item.Name);
            await NavigateToAsync("//live");
        }
        else
        {
            await NavigateToAsync($"exercise-history?exerciseName={Uri.EscapeDataString(item.Name)}&showAddButton=true");
        }
    }

    [RelayCommand]
    private void OpenRoutineSettings(CatalogItem? item)
    {
        if (!IsRoutinesMode || item is not Routine routine)
            return;

        _selectedSettingsRoutine = routine;
        SettingsRoutineName = routine.Name;
        SettingsRoutineIsHidden = routine.IsHiddenFromStart;
        SettingsRoutineStatus = BuildRoutineStatusText(routine);
        IsRoutineSettingsOpen = true;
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
