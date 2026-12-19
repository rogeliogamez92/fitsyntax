using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class LibraryViewModel : SearchableCatalogViewModel<CatalogItem>
{
    private readonly IWorkoutStore _store;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRoutinesMode))]
    [NotifyPropertyChangedFor(nameof(SearchPlaceholder))]
    [NotifyPropertyChangedFor(nameof(SectionTitle))]
    [NotifyPropertyChangedFor(nameof(NewItemButtonText))]
    public partial int SelectedSegmentIndex { get; set; }

    public bool IsRoutinesMode => SelectedSegmentIndex == 0;
    public string SearchPlaceholder => IsRoutinesMode ? "Search routines..." : "Search exercises...";
    public string SectionTitle => IsRoutinesMode ? "Routines" : "Exercises";
    public string NewItemButtonText => IsRoutinesMode ? "New Routine" : "New Exercise";
    public string TodayDateLabel => _store.TodayDateLabel;

    public LibraryViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "Library";
        RefreshFilteredItems();
    }

    partial void OnSelectedSegmentIndexChanged(int value)
    {
        RefreshFilteredItems();
    }

    protected override IEnumerable<CatalogItem> GetSourceItems() =>
        IsRoutinesMode ? _store.LibraryRoutines : _store.LibraryExercises;

    [RelayCommand]
    private async Task SelectItemAsync(CatalogItem? item)
    {
        if (item == null) return;

        if (item is Routine)
        {
            var message = _store.HasActiveSession
                ? $"Start \"{item.Name}\"? This will replace your current active session."
                : $"Start \"{item.Name}\"?";
            var confirmed = await DisplayAlertAsync("Start Routine", message, "Start", "Cancel");
            if (!confirmed) return;

            _store.StartRoutine(item.Name);
            await NavigateToAsync("//live");
        }
        else
        {
            await NavigateToAsync($"exercise-history?exerciseName={Uri.EscapeDataString(item.Name)}&showAddButton=true");
        }
    }

    [RelayCommand]
    private async Task NewRoutineAsync()
    {
        if (IsRoutinesMode)
        {
            var name = await DisplayPromptAsync("New Routine", "Enter routine name:", "Create", "Cancel", "e.g. Upper Push/Pull");
            if (!string.IsNullOrWhiteSpace(name))
            {
                _store.AddLibraryRoutine(name, SelectedCategory ?? "Chest");
                RefreshFilteredItems();
            }
        }
        else
        {
            var name = await DisplayPromptAsync("New Exercise", "Enter exercise name:", "Create", "Cancel", "e.g. Bulgarian Split Squats");
            if (!string.IsNullOrWhiteSpace(name))
            {
                _store.AddLibraryExercise(name, SelectedCategory ?? "Chest");
                RefreshFilteredItems();
            }
        }
    }
}
