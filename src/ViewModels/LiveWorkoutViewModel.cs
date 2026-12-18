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

        UpdateExerciseCount();
        OnPropertyChanged(nameof(ActiveRoutineTitle));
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
        UpdateExerciseCount();
    }

    private void OnStorePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IWorkoutStore.ActiveRoutineTitle))
            OnPropertyChanged(nameof(ActiveRoutineTitle));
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
    private void SelectSwapRoutine(string? routineName)
    {
        IsSwapSheetOpen = false;
        if (string.IsNullOrWhiteSpace(routineName))
            return;

        _store.StartRoutine(routineName);
    }

    public void Dispose()
    {
        Unsubscribe();
    }
}
