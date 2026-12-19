using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class WorkoutHistoryDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IWorkoutStore _store;
    private WorkoutHistoryItem? _historyItem;

    [ObservableProperty]
    public partial string WorkoutTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DateSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<ActiveExercise> Exercises { get; set; } = [];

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
        var historyId = query.TryGetValue("historyId", out var idVal)
            ? Uri.UnescapeDataString(idVal?.ToString() ?? string.Empty)
            : string.Empty;

        _historyItem = _store.HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (_historyItem is null)
        {
            WorkoutTitle = "Workout";
            DateSubtitle = string.Empty;
            Exercises = [];
            HasExercises = false;
            IsEmpty = true;
            return;
        }

        WorkoutTitle = _historyItem.Title;
        DateSubtitle = string.IsNullOrWhiteSpace(_historyItem.Subtitle)
            ? _historyItem.DateLabel
            : $"{_historyItem.DateLabel} • {_historyItem.Subtitle}";
        Exercises = _historyItem.Exercises;
        HasExercises = _historyItem.Exercises.Count > 0;
        IsEmpty = _historyItem.Exercises.Count == 0;
    }

    [RelayCommand]
    private async Task StartWorkoutAsync()
    {
        if (_historyItem is null)
            return;

        var message = _store.HasActiveSession
            ? $"Start \"{_historyItem.Title}\"? This will replace your current active session."
            : $"Start \"{_historyItem.Title}\"?";

        var confirmed = await DisplayAlertAsync("Start Workout", message, "Start", "Cancel");
        if (!confirmed)
            return;

        _store.StartFromHistory(_historyItem);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private async Task OpenExerciseHistoryAsync(ActiveExercise? exercise)
    {
        if (exercise is null || string.IsNullOrWhiteSpace(exercise.Name))
            return;

        await NavigateToAsync($"exercise-history?exerciseName={Uri.EscapeDataString(exercise.Name)}&showAddButton=false");
    }
}
