using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class ExerciseFocusViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IWorkoutStore _store;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExerciseName))]
    [NotifyPropertyChangedFor(nameof(LastDoneLabel))]
    [NotifyPropertyChangedFor(nameof(PrLabel))]
    [NotifyPropertyChangedFor(nameof(Sets))]
    public partial ActiveExercise? Exercise { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveSetLabel))]
    [NotifyPropertyChangedFor(nameof(ActiveWeightLb))]
    [NotifyPropertyChangedFor(nameof(ActiveReps))]
    public partial WorkoutSet? ActiveSet { get; set; }

    [ObservableProperty]
    public partial bool IsMenuOpen { get; set; }

    public string ExerciseName => Exercise?.Name ?? string.Empty;
    public string RoutineSubtitle => _store.ActiveRoutineTitle.ToUpperInvariant();
    public string LastDoneLabel => Exercise?.LastDoneLabel ?? string.Empty;
    public string PrLabel => Exercise?.PrLabel ?? string.Empty;
    public ObservableCollection<WorkoutSet>? Sets => Exercise?.Sets;

    public string ActiveSetLabel => ActiveSet != null ? $"SET {ActiveSet.SetNumber}" : "SET 1";

    public double ActiveWeightLb
    {
        get => ActiveSet?.WeightLb ?? 0;
        set
        {
            if (ActiveSet != null && Math.Abs(ActiveSet.WeightLb - value) > 0.001)
            {
                ActiveSet.WeightLb = Math.Max(0, value);
                OnPropertyChanged();
            }
        }
    }

    public double ActiveReps
    {
        get => ActiveSet?.Reps ?? 0;
        set
        {
            var intVal = Math.Max(0, (int)Math.Round(value));
            if (ActiveSet != null && ActiveSet.Reps != intVal)
            {
                ActiveSet.Reps = intVal;
                OnPropertyChanged();
            }
        }
    }

    public ExerciseFocusViewModel(IWorkoutStore store)
    {
        _store = store;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var id = query.TryGetValue("exerciseId", out var val) ? Uri.UnescapeDataString(val?.ToString() ?? "") : "";
        LoadExercise(id);
    }

    private void LoadExercise(string id)
    {
        Exercise = _store.ActiveExercises.FirstOrDefault(e => e.Id == id)
                   ?? _store.ActiveExercises.FirstOrDefault();

        OnPropertyChanged(nameof(RoutineSubtitle));

        if (Exercise == null)
        {
            ActiveSet = null;
            return;
        }

        ActiveSet = Exercise.Sets.FirstOrDefault(s => s.State == SetState.Active)
                    ?? Exercise.Sets.FirstOrDefault();
    }

    [RelayCommand]
    private void SelectSet(WorkoutSet? tapped)
    {
        if (Exercise == null || tapped == null) return;

        foreach (var s in Exercise.Sets)
        {
            if (s == tapped)
                s.State = SetState.Active;
            else if (s.SetNumber < tapped.SetNumber)
                s.State = SetState.Completed;
            else if (s.State == SetState.Active)
                s.State = SetState.Completed;
        }

        ActiveSet = tapped;
    }

    [RelayCommand]
    private void NextSet()
    {
        if (Exercise == null || Exercise.Sets.Count == 0) return;

        if (ActiveSet == null)
        {
            SelectSet(Exercise.Sets[0]);
            return;
        }

        var idx = Exercise.Sets.IndexOf(ActiveSet);
        ActiveSet.State = SetState.Completed;

        if (idx >= 0 && idx + 1 < Exercise.Sets.Count)
        {
            var next = Exercise.Sets[idx + 1];
            next.State = SetState.Active;
            ActiveSet = next;
        }
        else
        {
            OnPropertyChanged(nameof(ActiveSetLabel));
        }
    }

    [RelayCommand]
    private void AddSet()
    {
        if (Exercise == null) return;

        var last = Exercise.Sets.LastOrDefault();
        var nextNum = Exercise.Sets.Count + 1;
        var newSet = new WorkoutSet
        {
            SetNumber = nextNum,
            PrevSummary = last != null ? $"{last.WeightDisplay} × {last.Reps}" : "--",
            WeightLb = last?.WeightLb ?? 45,
            Reps = last?.Reps ?? 10,
            State = SetState.Upcoming
        };
        Exercise.Sets.Add(newSet);
    }

    [RelayCommand]
    private async Task DeleteSetAsync(WorkoutSet? set)
    {
        if (Exercise == null || set == null) return;

        var confirm = await DisplayAlertAsync(
            "Delete Set",
            $"Do you want to delete Set {set.SetNumber}?",
            "Delete",
            "Cancel");

        if (!confirm) return;

        var wasActive = ActiveSet == set;
        Exercise.Sets.Remove(set);

        for (int i = 0; i < Exercise.Sets.Count; i++)
        {
            Exercise.Sets[i].SetNumber = i + 1;
        }

        if (wasActive)
        {
            ActiveSet = Exercise.Sets.FirstOrDefault(s => s.State == SetState.Active)
                        ?? Exercise.Sets.FirstOrDefault();
            if (ActiveSet != null)
                ActiveSet.State = SetState.Active;
        }
        else
        {
            OnPropertyChanged(nameof(ActiveSetLabel));
        }
    }

    [RelayCommand]
    private async Task NextExerciseAsync()
    {
        if (Exercise != null)
        {
            var idx = _store.ActiveExercises.IndexOf(Exercise);
            if (idx >= 0 && idx + 1 < _store.ActiveExercises.Count)
            {
                var next = _store.ActiveExercises[idx + 1];
                LoadExercise(next.Id);
                return;
            }
        }

        await GoBackAsync();
    }

    [RelayCommand]
    private void ToggleMenu() => IsMenuOpen = !IsMenuOpen;

    [RelayCommand]
    private void CloseMenu() => IsMenuOpen = false;

    [RelayCommand]
    private void ResetProgress()
    {
        IsMenuOpen = false;
        if (Exercise == null || Exercise.Sets.Count == 0) return;

        for (int i = 0; i < Exercise.Sets.Count; i++)
        {
            Exercise.Sets[i].State = i == 0 ? SetState.Active : SetState.Upcoming;
        }

        ActiveSet = Exercise.Sets[0];
        _store.SaveLocal();
    }

    [RelayCommand]
    private async Task DeleteCurrentExerciseAsync()
    {
        IsMenuOpen = false;
        if (Exercise == null) return;

        var confirm = await DisplayAlertAsync(
            "Delete Exercise",
            $"Remove \"{Exercise.Name}\" from this workout?",
            "Delete",
            "Cancel");

        if (!confirm) return;

        _store.RemoveExerciseFromSession(Exercise);
        await GoBackAsync();
    }

    [RelayCommand]
    private async Task OpenExerciseHistoryAsync()
    {
        if (Exercise is null || string.IsNullOrWhiteSpace(Exercise.Name))
            return;

        await Shell.Current.GoToAsync(
            $"exercise-history?exerciseName={Uri.EscapeDataString(Exercise.Name)}&showAddButton=false");
    }
}
