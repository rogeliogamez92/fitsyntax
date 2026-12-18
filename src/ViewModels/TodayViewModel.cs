using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class TodayViewModel : BaseViewModel
{
    private readonly IWorkoutStore _store;

    private bool _hasLoadedMuscleGroups;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBySplit))]
    [NotifyPropertyChangedFor(nameof(IsByMuscle))]
    public partial int SelectedSegmentIndex { get; set; }

    public bool IsBySplit => SelectedSegmentIndex == 0;
    public bool IsByMuscle => SelectedSegmentIndex == 1;

    public string TodayDateLabel => _store.TodayDateLabel;
    public Routine RecommendedRoutine => _store.RecommendedRoutine;
    public string StartRecommendedButtonText => $"▶  Start Routine ({RecommendedRoutine.ExerciseCount} Exercises)";

    public ObservableCollection<Routine> SplitRoutines => _store.SplitRoutines;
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
    }

    [RelayCommand]
    private async Task StartRecommendedAsync()
    {
        _store.StartRoutine(RecommendedRoutine.Name);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private async Task SelectSplitAsync(Routine? routine)
    {
        if (routine == null) return;
        _store.StartRoutine(routine.Name);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private async Task SelectMuscleAsync(MuscleGroup? muscle)
    {
        if (muscle == null) return;
        _store.StartRoutine($"{muscle.Name} Focus");
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private async Task StartEmptyWorkoutAsync()
    {
        _store.StartRoutine("Custom Empty Workout");
        await NavigateToAsync("//live");
    }
}
