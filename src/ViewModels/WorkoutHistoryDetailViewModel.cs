using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class WorkoutHistoryDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IWorkoutStore _store;
    private WorkoutHistoryItem? _historyItem;
    private string _historyId = string.Empty;

    [ObservableProperty]
    public partial string WorkoutTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DateSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EditableTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial DateTime EditableDate { get; set; } = DateTime.Today;

    public DateTime TodayDate => DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotEditing))]
    public partial bool IsEditing { get; set; }

    public bool IsNotEditing => !IsEditing;

    public ObservableCollection<ActiveExercise> Exercises { get; } = new();

    [ObservableProperty]
    public partial bool HasExercises { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; } = true;

    public WorkoutHistoryDetailViewModel(IWorkoutStore store)
    {
        _store = store;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _historyId = query.TryGetValue("historyId", out var idVal)
            ? Uri.UnescapeDataString(idVal?.ToString() ?? string.Empty)
            : string.Empty;

        var startInEdit = query.TryGetValue("edit", out var editVal)
            && string.Equals(editVal?.ToString(), "true", StringComparison.OrdinalIgnoreCase);

        IsEditing = startInEdit;
        RefreshFromStore();
    }

    public override void OnAppearing()
    {
        if (!string.IsNullOrWhiteSpace(_historyId))
            RefreshFromStore();
    }

    private void RefreshFromStore()
    {
        _historyItem = _store.HistoryItems.FirstOrDefault(h => h.Id == _historyId);
        Exercises.Clear();

        if (_historyItem is null)
        {
            WorkoutTitle = "Workout";
            DateSubtitle = string.Empty;
            EditableTitle = string.Empty;
            EditableDate = DateTime.Today;
            HasExercises = false;
            IsEmpty = true;
            return;
        }

        WorkoutTitle = _historyItem.Title;
        DateSubtitle = string.IsNullOrWhiteSpace(_historyItem.Subtitle)
            ? _historyItem.DateLabel
            : $"{_historyItem.DateLabel} • {_historyItem.Subtitle}";
        EditableTitle = _historyItem.Title;
        EditableDate = _historyItem.Date.Date;

        foreach (var ex in _historyItem.Exercises)
        {
            MarkFirstPrSet(ex, _historyItem);
            Exercises.Add(ex);
        }

        HasExercises = Exercises.Count > 0;
        IsEmpty = Exercises.Count == 0;
    }

    private void MarkFirstPrSet(ActiveExercise exercise, WorkoutHistoryItem currentWorkout)
    {
        foreach (var s in exercise.Sets)
            s.IsPrSet = false;

        WorkoutSet? priorBest = null;
        foreach (var h in _store.HistoryItems)
        {
            if (h.Id == currentWorkout.Id || h.Date.Date >= currentWorkout.Date.Date)
                continue;

            foreach (var pastEx in h.Exercises)
            {
                if (!pastEx.Name.Equals(exercise.Name, StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (var s in pastEx.Sets)
                {
                    if (s.Reps <= 0)
                        continue;

                    if (priorBest is null
                        || s.WeightLb > priorBest.WeightLb
                        || (Math.Abs(s.WeightLb - priorBest.WeightLb) < 0.0001 && s.Reps > priorBest.Reps))
                    {
                        priorBest = s;
                    }
                }
            }
        }

        foreach (var s in exercise.Sets)
        {
            if (s.Reps <= 0)
                continue;

            var isPr = priorBest is null
                       || s.WeightLb > priorBest.WeightLb
                       || (Math.Abs(s.WeightLb - priorBest.WeightLb) < 0.0001 && s.Reps > priorBest.Reps);
            if (isPr)
            {
                s.IsPrSet = true;
                break;
            }
        }
    }

    [RelayCommand]
    private void EnterEditMode()
    {
        if (_historyItem is null)
            return;

        EditableTitle = _historyItem.Title;
        EditableDate = _historyItem.Date.Date;
        IsEditing = true;
    }

    [RelayCommand]
    private void DoneEditing()
    {
        if (_historyItem is not null)
        {
            _store.UpdateHistoryWorkoutMetadata(_historyItem.Id, EditableTitle, EditableDate);
            _store.SaveHistoryWorkoutChanges(_historyItem.Id);
            RefreshFromStore();
        }

        IsEditing = false;
    }

    [RelayCommand]
    private async Task AddExerciseAsync()
    {
        if (_historyItem is null)
            return;

        _store.UpdateHistoryWorkoutMetadata(_historyItem.Id, EditableTitle, EditableDate);
        _store.SaveHistoryWorkoutChanges(_historyItem.Id);
        await NavigateToAsync($"exercise-picker?targetHistoryId={Uri.EscapeDataString(_historyItem.Id)}");
    }

    [RelayCommand]
    private async Task RemoveExerciseAsync(ActiveExercise? exercise)
    {
        if (_historyItem is null || exercise is null)
            return;

        var confirmed = await DisplayAlertAsync(
            "Remove Exercise",
            $"Remove \"{exercise.Name}\" from this workout?",
            "Remove",
            "Cancel");
        if (!confirmed)
            return;

        _store.RemoveExerciseFromHistoryWorkout(_historyItem.Id, exercise);
        RefreshFromStore();
    }

    [RelayCommand]
    private void AddSet(ActiveExercise? exercise)
    {
        if (_historyItem is null || exercise is null)
            return;

        _store.AddSetToHistoryExercise(_historyItem.Id, exercise);
    }

    [RelayCommand]
    private void RemoveSet(WorkoutSet? set)
    {
        if (_historyItem is null || set is null)
            return;

        var owner = _historyItem.Exercises.FirstOrDefault(e => e.Sets.Contains(set));
        if (owner is not null)
        {
            _store.RemoveSetFromHistoryExercise(_historyItem.Id, owner, set);
        }
    }

    [RelayCommand]
    private async Task DeleteWorkoutAsync()
    {
        if (_historyItem is null)
            return;

        var confirmed = await DisplayAlertAsync(
            "Delete Workout",
            $"Permanently delete \"{_historyItem.Title}\" ({_historyItem.DateLabel}) from history?",
            "Delete",
            "Cancel");
        if (!confirmed)
            return;

        _store.DeleteHistoryWorkout(_historyItem.Id);
        await GoBackAsync();
    }

    [RelayCommand]
    private async Task StartWorkoutAsync()
    {
        if (_historyItem is null)
            return;

        var message = _store.HasActiveSession
            ? "This will replace your current active session."
            : string.Empty;

        var confirmed = await DisplayAlertAsync($"Start \"{_historyItem.Title}\"?", message, "Start", "Cancel");
        if (!confirmed)
            return;

        _store.StartFromHistory(_historyItem);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private async Task OpenExerciseHistoryAsync(ActiveExercise? exercise)
    {
        if (IsEditing || exercise is null || string.IsNullOrWhiteSpace(exercise.Name))
            return;

        await NavigateToAsync($"exercise-history?exerciseName={Uri.EscapeDataString(exercise.Name)}&showAddButton=false");
    }
}
