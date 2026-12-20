using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class TodayViewModel : BaseViewModel, IDisposable
{
    private readonly IWorkoutStore _store;

    private bool _hasLoadedMuscleGroups;
    private bool _isSubscribed;
    private Routine? _selectedSettingsRoutine;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBySplit))]
    [NotifyPropertyChangedFor(nameof(IsByMuscle))]
    public partial int SelectedSegmentIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecommendedRoutine))]
    [NotifyPropertyChangedFor(nameof(HasNoActiveRoutines))]
    public partial Routine? RecommendedRoutine { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoActiveRoutines))]
    public partial bool HasOtherSplitRoutines { get; set; }

    [ObservableProperty]
    public partial bool IsRoutineSettingsOpen { get; set; }

    [ObservableProperty]
    public partial string SettingsRoutineName { get; set; }

    [ObservableProperty]
    public partial string SettingsRoutineStatus { get; set; }

    [ObservableProperty]
    public partial bool SettingsRoutineIsHidden { get; set; }

    public bool IsBySplit => SelectedSegmentIndex == 0;
    public bool IsByMuscle => SelectedSegmentIndex == 1;
    public bool HasRecommendedRoutine => RecommendedRoutine is not null;
    public bool HasNoActiveRoutines => !HasRecommendedRoutine && !HasOtherSplitRoutines;

    public string TodayDateLabel => _store.TodayDateLabel;
    public string StartRecommendedButtonText => "Start Routine";

    public ObservableCollection<Routine> OtherSplitRoutines { get; } = new();
    public ObservableCollection<MuscleGroup>? VisibleMuscleGroups => _hasLoadedMuscleGroups ? _store.MuscleGroups : null;

    partial void OnSelectedSegmentIndexChanged(int value)
    {
        if (value == 1 && !_hasLoadedMuscleGroups)
        {
            _hasLoadedMuscleGroups = true;
            OnPropertyChanged(nameof(VisibleMuscleGroups));
        }
    }

    public TodayViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "Start";
        SettingsRoutineName = string.Empty;
        SettingsRoutineStatus = string.Empty;
        RefreshActiveRoutines();
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.RoutinesChanged += OnRoutinesChanged;
            _isSubscribed = true;
        }

        RefreshActiveRoutines();
    }

    public override void OnDisappearing()
    {
        IsRoutineSettingsOpen = false;
        _selectedSettingsRoutine = null;
        Unsubscribe();
    }

    private void OnRoutinesChanged()
    {
        MainThread.BeginInvokeOnMainThread(RefreshActiveRoutines);
    }

    private void RefreshActiveRoutines()
    {
        var active = _store.GetActiveStartRoutines();
        var doneToday = _store.HasWorkoutDoneToday();

        OtherSplitRoutines.Clear();
        if (active.Count == 0)
        {
            RecommendedRoutine = null;
        }
        else if (doneToday)
        {
            RecommendedRoutine = null;
            foreach (var routine in active)
            {
                OtherSplitRoutines.Add(routine);
            }
        }
        else
        {
            RecommendedRoutine = active[0];
            for (int i = 1; i < active.Count; i++)
            {
                OtherSplitRoutines.Add(active[i]);
            }
        }

        HasOtherSplitRoutines = OtherSplitRoutines.Count > 0;
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.RoutinesChanged -= OnRoutinesChanged;
        _isSubscribed = false;
    }

    public void Dispose()
    {
        Unsubscribe();
    }

    private string BuildRoutineStatusText(Routine routine)
    {
        if (routine.IsHiddenFromStart)
            return "Hidden from Start";

        var lastDone = _store.GetRoutineLastDoneDate(routine.Name);
        if (lastDone is null || _store.IsRoutineStale(routine.Name))
            return "Not done in 14+ days (auto-hidden from Start)";

        return $"Shown on Start · Last done {FitNotesSeedLoader.FormatRelativeLastDone(lastDone.Value, DateTime.Today)}";
    }

    private async Task ConfirmAndStartAsync(string routineName)
    {
        var message = _store.HasActiveSession
            ? _store.ActiveExercises.Any(e => e.Sets.Any(s => s.State == SetState.Completed))
                ? $"Your completed sets from \"{_store.ActiveRoutineTitle}\" will be saved to History."
                : "This will replace your current active session."
            : string.Empty;
        var confirmed = await DisplayAlertAsync($"Start \"{routineName}\"?", message, "Start", "Cancel");
        if (!confirmed) return;
        _store.StartRoutine(routineName);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private Task StartRecommendedAsync()
    {
        if (RecommendedRoutine is null) return Task.CompletedTask;
        return ConfirmAndStartAsync(RecommendedRoutine.Name);
    }

    [RelayCommand]
    private Task SelectSplitAsync(Routine? routine)
    {
        if (routine == null || IsRoutineSettingsOpen) return Task.CompletedTask;
        return ConfirmAndStartAsync(routine.Name);
    }

    [RelayCommand]
    private Task SelectMuscleAsync(MuscleGroup? muscle)
    {
        if (muscle == null) return Task.CompletedTask;
        return ConfirmAndStartAsync($"{muscle.Name} Focus");
    }

    [RelayCommand]
    private Task StartEmptyWorkoutAsync()
    {
        return ConfirmAndStartAsync("Custom Empty Workout");
    }

    [RelayCommand]
    private void OpenRoutineSettings(Routine? routine)
    {
        if (routine is null) return;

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
}
