using System.Collections.ObjectModel;
using System.Collections.Specialized;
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBySplit))]
    [NotifyPropertyChangedFor(nameof(IsByMuscle))]
    public partial int SelectedSegmentIndex { get; set; }

    public bool IsBySplit => SelectedSegmentIndex == 0;
    public bool IsByMuscle => SelectedSegmentIndex == 1;

    public string TodayDateLabel => _store.TodayDateLabel;
    public Routine RecommendedRoutine => _store.RecommendedRoutine;
    public string StartRecommendedButtonText => $"Start Routine ({RecommendedRoutine.ExerciseCount} Exercises)";

    public ObservableCollection<Routine> SplitRoutines => _store.SplitRoutines;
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
        RefreshOtherSplitRoutines();
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.SplitRoutines.CollectionChanged += OnSplitRoutinesChanged;
            _isSubscribed = true;
        }

        RefreshOtherSplitRoutines();
    }

    public override void OnDisappearing()
    {
        Unsubscribe();
    }

    private void OnSplitRoutinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshOtherSplitRoutines();
    }

    private void RefreshOtherSplitRoutines()
    {
        OtherSplitRoutines.Clear();
        var recommendedName = RecommendedRoutine.Name;
        foreach (var routine in _store.SplitRoutines)
        {
            if (!string.Equals(routine.Name, recommendedName, StringComparison.OrdinalIgnoreCase))
                OtherSplitRoutines.Add(routine);
        }
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.SplitRoutines.CollectionChanged -= OnSplitRoutinesChanged;
        _isSubscribed = false;
    }

    public void Dispose()
    {
        Unsubscribe();
    }

    private async Task ConfirmAndStartAsync(string routineName)
    {
        var message = _store.HasActiveSession
            ? $"Start \"{routineName}\"? This will replace your current active session."
            : $"Start \"{routineName}\"?";
        var confirmed = await DisplayAlertAsync("Start Workout", message, "Start", "Cancel");
        if (!confirmed) return;
        _store.StartRoutine(routineName);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private Task StartRecommendedAsync()
    {
        return ConfirmAndStartAsync(RecommendedRoutine.Name);
    }

    [RelayCommand]
    private Task SelectSplitAsync(Routine? routine)
    {
        if (routine == null) return Task.CompletedTask;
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
}
