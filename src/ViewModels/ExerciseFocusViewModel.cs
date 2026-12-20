using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;
using Microsoft.Extensions.Logging;

namespace FitSyntax.ViewModels;

public partial class ExerciseFocusViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IWorkoutStore _store;
    private readonly ILogger<ExerciseFocusViewModel> _logger;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExerciseName))]
    [NotifyPropertyChangedFor(nameof(LastDoneLabel))]
    [NotifyPropertyChangedFor(nameof(PrLabel))]
    [NotifyPropertyChangedFor(nameof(Sets))]
    public partial ActiveExercise? Exercise { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveSetLabel))]
    [NotifyPropertyChangedFor(nameof(IsAllSetsDone))]
    [NotifyPropertyChangedFor(nameof(HasActiveSet))]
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

    public bool IsAllSetsDone =>
        ActiveSet == null && Exercise != null && Exercise.Sets.Count > 0 && Exercise.Sets.All(s => s.State == SetState.Completed);

    public bool HasActiveSet => !IsAllSetsDone;

    public string ActiveSetLabel
    {
        get
        {
            if (ActiveSet != null)
                return $"SET {ActiveSet.SetNumber}";
            if (IsAllSetsDone)
                return "ALL SETS DONE";
            return "SET 1";
        }
    }

    public double ActiveWeightLb
    {
        get => ActiveSet?.WeightLb ?? 0;
        set
        {
            if (ActiveSet != null && Math.Abs(ActiveSet.WeightLb - value) > 0.001)
            {
                ActiveSet.WeightLb = Math.Max(0, value);
                OnPropertyChanged();
                _store.SaveLocal();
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
                _store.SaveLocal();
            }
        }
    }

    public ExerciseFocusViewModel(IWorkoutStore store, ILogger<ExerciseFocusViewModel> logger)
    {
        _store = store;
        _logger = logger;
    }

    public override void OnDisappearing()
    {
        base.OnDisappearing();
        if (Exercise is not null && Exercise.Sets.Count > 0)
        {
            PerfLog.ExerciseSnapshot(_logger, Exercise.Name, FormatSetsSummary(Exercise.Sets));
        }
        _store.SaveLocal();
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
                    ?? (Exercise.Sets.All(s => s.State == SetState.Completed) ? null : Exercise.Sets.FirstOrDefault());
        OnPropertyChanged(nameof(IsAllSetsDone));
        OnPropertyChanged(nameof(HasActiveSet));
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
        _store.SaveLocal();
    }

    private WorkoutSet CreateNewSet()
    {
        var last = Exercise!.Sets.LastOrDefault();
        var nextNum = Exercise.Sets.Count + 1;
        var newSet = new WorkoutSet
        {
            SetNumber = nextNum,
            PrevSummary = _store.GetPreviousSetSummary(Exercise.Name, nextNum - 1),
            WeightLb = last?.WeightLb ?? 45,
            WeightUnit = last?.WeightUnit ?? "lbs",
            Reps = last?.Reps ?? 10,
            State = SetState.Upcoming
        };
        Exercise.Sets.Add(newSet);
        return newSet;
    }

    [RelayCommand]
    private void NextSet()
    {
        if (Exercise == null || Exercise.Sets.Count == 0) return;

        if (ActiveSet == null)
        {
            if (Exercise.Sets.All(s => s.State == SetState.Completed))
            {
                if (Exercise.Sets.Count < 4)
                {
                    var added = CreateNewSet();
                    added.State = SetState.Active;
                    ActiveSet = added;
                    PerfLog.SetAdded(_logger, Exercise.Name, added.SetNumber, added.WeightLb, NormalizeUnit(added.WeightUnit), added.Reps);
                    _store.SaveLocal();
                }
                else
                {
                    OnPropertyChanged(nameof(ActiveSetLabel));
                    OnPropertyChanged(nameof(IsAllSetsDone));
                    OnPropertyChanged(nameof(HasActiveSet));
                }
                return;
            }

            SelectSet(Exercise.Sets[0]);
            return;
        }

        var completed = ActiveSet;
        var idx = Exercise.Sets.IndexOf(completed);
        completed.State = SetState.Completed;
        PerfLog.SetCompleted(_logger, Exercise.Name, completed.SetNumber, completed.WeightLb, NormalizeUnit(completed.WeightUnit), completed.Reps);

        if (idx >= 0 && idx + 1 < Exercise.Sets.Count)
        {
            var next = Exercise.Sets[idx + 1];
            next.State = SetState.Active;
            ActiveSet = next;
        }
        else if (Exercise.Sets.Count < 4)
        {
            var added = CreateNewSet();
            added.State = SetState.Active;
            ActiveSet = added;
            PerfLog.SetAdded(_logger, Exercise.Name, added.SetNumber, added.WeightLb, NormalizeUnit(added.WeightUnit), added.Reps);
        }
        else
        {
            ActiveSet = null;
            OnPropertyChanged(nameof(ActiveSetLabel));
            OnPropertyChanged(nameof(IsAllSetsDone));
            OnPropertyChanged(nameof(HasActiveSet));
        }

        _store.SaveLocal();
    }

    [RelayCommand]
    private void AddSet()
    {
        if (Exercise == null) return;

        var newSet = CreateNewSet();
        if (ActiveSet != null && ActiveSet.State == SetState.Active)
            ActiveSet.State = SetState.Upcoming;

        newSet.State = SetState.Active;
        ActiveSet = newSet;
        PerfLog.SetAdded(_logger, Exercise.Name, newSet.SetNumber, newSet.WeightLb, NormalizeUnit(newSet.WeightUnit), newSet.Reps);
        _store.SaveLocal();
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

        var deletedSetNumber = set.SetNumber;
        var wasActive = ActiveSet == set;
        Exercise.Sets.Remove(set);
        PerfLog.SetDeleted(_logger, Exercise.Name, deletedSetNumber);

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

        _store.SaveLocal();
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

    internal static string FormatSetsSummary(IEnumerable<WorkoutSet> sets)
    {
        return string.Join(", ", sets.Select(s =>
        {
            var unit = NormalizeUnit(s.WeightUnit);
            var state = s.State switch
            {
                SetState.Completed => "C",
                SetState.Active => "A",
                _ => "U"
            };
            return $"#{s.SetNumber}:{s.WeightDisplay}{unit}×{s.Reps}[{state}]";
        }));
    }

    private static string NormalizeUnit(string? unit) =>
        string.Equals(unit, "kg", StringComparison.OrdinalIgnoreCase) ? "kg" : "lb";
}
