using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class LiveWorkoutViewModel : BaseViewModel, IDisposable
{
    private readonly IWorkoutStore _store;
    private bool _isSubscribed;

    [ObservableProperty]
    public partial string ExerciseCountLabel { get; set; }

    [ObservableProperty]
    public partial bool IsSwapSheetOpen { get; set; }

    public ObservableCollection<string> SwapRoutineOptions { get; } = new();

    public bool HasActiveSession => _store.HasActiveSession;
    public bool HasNoActiveSession => !_store.HasActiveSession;
    public bool CanSaveAsRoutine => _store.HasActiveSession && _store.HasModifiedExercises && _store.ActiveExercises.Count > 0;
    public string RoutineSheetTitle => _store.HasActiveSession ? "Swap Routine" : "Start Routine";

    public string TodayDateLabel => _store.TodayDateLabel;
    public string ActiveRoutineTitle => _store.ActiveRoutineTitle;
    public ObservableCollection<ActiveExercise> ActiveExercises => _store.ActiveExercises;

    public LiveWorkoutViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "Live Log";
        ExerciseCountLabel = string.Empty;
        UpdateExerciseCount();
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.ActiveExercises.CollectionChanged += OnActiveExercisesChanged;
            _store.PropertyChanged += OnStorePropertyChanged;
            _isSubscribed = true;
        }

        NotifySessionStateChanged();
    }

    public override void OnDisappearing()
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.ActiveExercises.CollectionChanged -= OnActiveExercisesChanged;
        _store.PropertyChanged -= OnStorePropertyChanged;
        _isSubscribed = false;
    }

    private void OnActiveExercisesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        NotifySessionStateChanged();
    }

    private void OnStorePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IWorkoutStore.ActiveRoutineTitle)
            or nameof(IWorkoutStore.HasActiveSession)
            or nameof(IWorkoutStore.HasModifiedExercises)
            or null
            or "")
        {
            NotifySessionStateChanged();
        }
    }

    private void NotifySessionStateChanged()
    {
        OnPropertyChanged(nameof(ActiveRoutineTitle));
        OnPropertyChanged(nameof(HasActiveSession));
        OnPropertyChanged(nameof(HasNoActiveSession));
        OnPropertyChanged(nameof(CanSaveAsRoutine));
        OnPropertyChanged(nameof(RoutineSheetTitle));
        UpdateExerciseCount();
    }

    private void UpdateExerciseCount()
    {
        var count = _store.ActiveExercises.Count;
        ExerciseCountLabel = count == 1 ? "1 Exercise" : $"{count} Exercises";
    }

    [RelayCommand]
    private async Task OpenExerciseAsync(ActiveExercise? exercise)
    {
        if (exercise == null) return;
        await NavigateToAsync($"exercise-focus?exerciseId={Uri.EscapeDataString(exercise.Id)}");
    }

    [RelayCommand]
    private async Task AddExerciseAsync()
    {
        await NavigateToAsync("exercise-picker");
    }

    [RelayCommand]
    private async Task RenameRoutineAsync()
    {
        var newName = await DisplayPromptAsync(
            "Rename Workout",
            "Enter a new name for this workout:",
            "Rename",
            "Cancel",
            ActiveRoutineTitle);

        if (!string.IsNullOrWhiteSpace(newName))
            _store.RenameActiveRoutine(newName);
    }

    [RelayCommand]
    private async Task SaveAsRoutineAsync()
    {
        if (!CanSaveAsRoutine)
            return;

        var name = await DisplayPromptAsync(
            "Save as Routine",
            "Save this modified exercise list as a routine:",
            "Save",
            "Cancel",
            ActiveRoutineTitle);

        if (!string.IsNullOrWhiteSpace(name))
            _store.SaveActiveAsNewRoutine(name);
    }

    [RelayCommand]
    private async Task DeleteCurrentRoutineAsync()
    {
        if (!HasActiveSession)
            return;

        var confirmed = await DisplayAlertAsync(
            "Delete Routine",
            $"Discard \"{ActiveRoutineTitle}\" and clear the current session?",
            "Delete",
            "Cancel");

        if (confirmed)
            _store.ClearActiveSession();
    }

    [RelayCommand]
    private async Task DeleteExerciseAsync(ActiveExercise? exercise)
    {
        if (exercise == null)
            return;

        var confirmed = await DisplayAlertAsync(
            "Delete Exercise",
            $"Remove \"{exercise.Name}\" from this workout?",
            "Delete",
            "Cancel");

        if (confirmed)
            _store.RemoveExerciseFromSession(exercise);
    }

    [RelayCommand]
    private void SwapRoutine()
    {
        SwapRoutineOptions.Clear();
        var options = _store.SplitRoutines
            .Select(r => r.Name)
            .Concat(_store.LibraryRoutines.Select(r => r.Name))
            .Append("Custom Empty Workout")
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var option in options)
            SwapRoutineOptions.Add(option);

        IsSwapSheetOpen = true;
    }

    [RelayCommand]
    private void CloseSwapSheet()
    {
        IsSwapSheetOpen = false;
    }

    [RelayCommand]
    private async Task SelectSwapRoutineAsync(string? routineName)
    {
        IsSwapSheetOpen = false;
        if (string.IsNullOrWhiteSpace(routineName))
            return;

        if (_store.HasActiveSession)
        {
            var confirmed = await DisplayAlertAsync(
                "Swap Routine",
                $"Switch to \"{routineName}\"? Your current active session will be replaced.",
                "Swap",
                "Cancel");

            if (!confirmed)
                return;
        }

        _store.StartRoutine(routineName);
    }

    public void Dispose()
    {
        Unsubscribe();
    }
}
