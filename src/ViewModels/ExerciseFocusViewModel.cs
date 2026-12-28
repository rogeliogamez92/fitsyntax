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
    private double _draftWeightLb;
    private string _draftWeightUnit = "lbs";
    private int _draftReps;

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
            if (Exercise == null || Exercise.Sets.Count == 0)
                return "NO SETS";
            if (ActiveSet != null)
                return $"SET {ActiveSet.SetNumber}";
            if (IsAllSetsDone)
                return "ALL SETS DONE";
            return "SET 1";
        }
    }

    public double ActiveWeightLb
    {
        get => ActiveSet?.WeightLb ?? _draftWeightLb;
        set
        {
            var clamped = Math.Max(0, value);
            if (ActiveSet != null)
            {
                _draftWeightLb = clamped;
                _draftWeightUnit = ActiveSet.WeightUnit;
                if (Math.Abs(ActiveSet.WeightLb - clamped) > 0.001)
                {
                    ActiveSet.WeightLb = clamped;
                    OnPropertyChanged();
                    _store.SaveLocal();
                }
            }
            else if (Math.Abs(_draftWeightLb - clamped) > 0.001)
            {
                _draftWeightLb = clamped;
                OnPropertyChanged();
            }
        }
    }

    public double ActiveReps
    {
        get => ActiveSet?.Reps ?? _draftReps;
        set
        {
            var intVal = Math.Max(0, (int)Math.Round(value));
            if (ActiveSet != null)
            {
                _draftReps = intVal;
                if (ActiveSet.Reps != intVal)
                {
                    ActiveSet.Reps = intVal;
                    OnPropertyChanged();
                    _store.SaveLocal();
                }
            }
            else if (_draftReps != intVal)
            {
                _draftReps = intVal;
                OnPropertyChanged();
            }
        }
    }

    partial void OnActiveSetChanged(WorkoutSet? value)
    {
        if (value != null)
        {
            _draftWeightLb = value.WeightLb;
            _draftWeightUnit = value.WeightUnit;
            _draftReps = value.Reps;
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
            _draftWeightLb = 0;
            _draftWeightUnit = "lbs";
            _draftReps = 0;
            ActiveSet = null;
            return;
        }

        var nextActive = Exercise.Sets.FirstOrDefault(s => s.State == SetState.Active)
                         ?? (Exercise.Sets.All(s => s.State == SetState.Completed) ? null : Exercise.Sets.FirstOrDefault());

        if (nextActive == null)
        {
            var fallback = Exercise.Sets.LastOrDefault();
            if (fallback != null)
            {
                _draftWeightLb = fallback.WeightLb;
                _draftWeightUnit = fallback.WeightUnit;
                _draftReps = fallback.Reps;
            }
            else
            {
                var prev = _store.GetPreviousSetValues(Exercise.Name, 0);
                _draftWeightLb = prev?.WeightLb ?? 0;
                _draftWeightUnit = prev?.WeightUnit ?? "lbs";
                _draftReps = prev?.Reps ?? 0;
            }
        }

        ActiveSet = nextActive;
        RefreshPr();
        OnPropertyChanged(nameof(ActiveWeightLb));
        OnPropertyChanged(nameof(ActiveReps));
        OnPropertyChanged(nameof(IsAllSetsDone));
        OnPropertyChanged(nameof(HasActiveSet));
    }

    private void RefreshPr()
    {
        if (Exercise == null) return;
        _store.RefreshExercisePr(Exercise);
        OnPropertyChanged(nameof(PrLabel));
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
        RefreshPr();
        _store.SaveLocal();
    }

    private WorkoutSet CreateNewSet()
    {
        var last = Exercise!.Sets.LastOrDefault();
        var nextNum = Exercise.Sets.Count + 1;
        var weightLb = ActiveSet == null ? _draftWeightLb : (last?.WeightLb ?? _draftWeightLb);
        var weightUnit = ActiveSet == null ? _draftWeightUnit : (last?.WeightUnit ?? _draftWeightUnit);
        var reps = ActiveSet == null ? _draftReps : (last?.Reps ?? _draftReps);
        var newSet = new WorkoutSet
        {
            SetNumber = nextNum,
            PrevSummary = _store.GetPreviousSetSummary(Exercise.Name, nextNum - 1),
            WeightLb = weightLb,
            WeightUnit = weightUnit,
            Reps = reps,
            State = SetState.Upcoming
        };
        Exercise.Sets.Add(newSet);
        return newSet;
    }

    [RelayCommand]
    private void NextSet()
    {
        if (Exercise == null) return;

        if (Exercise.Sets.Count == 0)
        {
            var added = CreateNewSet();
            added.State = SetState.Active;
            ActiveSet = added;
            PerfLog.SetAdded(_logger, Exercise.Name, added.SetNumber, added.WeightLb, NormalizeUnit(added.WeightUnit), added.Reps);
            _store.SaveLocal();
            return;
        }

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
        _store.MarkActiveSessionLogged();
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

        RefreshPr();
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
            if (Exercise.Sets.Count == 0)
            {
                _draftWeightLb = set.WeightLb;
                _draftWeightUnit = set.WeightUnit;
                _draftReps = set.Reps;
            }
            ActiveSet = Exercise.Sets.FirstOrDefault(s => s.State == SetState.Active)
                        ?? Exercise.Sets.FirstOrDefault();
            if (ActiveSet != null)
                ActiveSet.State = SetState.Active;
        }
        else
        {
            OnPropertyChanged(nameof(ActiveSetLabel));
        }

        RefreshPr();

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
    private async Task DeleteAllSetsAsync()
    {
        IsMenuOpen = false;
        if (Exercise == null || Exercise.Sets.Count == 0) return;

        var count = Exercise.Sets.Count;
        var confirm = await DisplayAlertAsync(
            "Delete All Sets",
            $"Remove all {count} sets from {Exercise.Name}?",
            "Delete",
            "Cancel");

        if (!confirm) return;

        var source = ActiveSet ?? Exercise.Sets.LastOrDefault();
        if (source != null)
        {
            _draftWeightLb = source.WeightLb;
            _draftWeightUnit = source.WeightUnit;
            _draftReps = source.Reps;
        }

        Exercise.Sets.Clear();
        ActiveSet = null;
        OnPropertyChanged(nameof(ActiveSetLabel));
        OnPropertyChanged(nameof(IsAllSetsDone));
        OnPropertyChanged(nameof(HasActiveSet));
        OnPropertyChanged(nameof(ActiveWeightLb));
        OnPropertyChanged(nameof(ActiveReps));
        PerfLog.AllSetsDeleted(_logger, Exercise.Name, count);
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
