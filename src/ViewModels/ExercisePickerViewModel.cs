using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class ExercisePickerViewModel : SearchableCatalogViewModel<ExerciseCatalogItem>
{
    private readonly IWorkoutStore _store;

    public ExercisePickerViewModel(IWorkoutStore store)
    {
        _store = store;
        Title = "Add Exercise";
        RefreshFilteredItems();
    }

    protected override IEnumerable<ExerciseCatalogItem> GetSourceItems() => _store.LibraryExercises;

    [RelayCommand]
    private async Task SelectExerciseAsync(ExerciseCatalogItem? exercise)
    {
        if (exercise == null) return;

        _store.AddExerciseToSession(exercise.Name, exercise.Category, exercise.AccentColorHex, exercise.IconGlyph);
        await GoBackAsync();
    }

    [RelayCommand]
    private async Task CreateCustomExerciseAsync()
    {
        var name = await DisplayPromptAsync("New Exercise", "Enter exercise name:", "Add", "Cancel", "e.g. Bulgarian Split Squats");
        if (string.IsNullOrWhiteSpace(name)) return;

        _store.AddLibraryExercise(name, SelectedCategory ?? "Chest");
        var created = _store.LibraryExercises.FirstOrDefault();
        if (created != null)
        {
            _store.AddExerciseToSession(created.Name, created.Category, created.AccentColorHex, created.IconGlyph);
        }

        await GoBackAsync();
    }
}
