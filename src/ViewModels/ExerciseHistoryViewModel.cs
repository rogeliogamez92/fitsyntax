using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Resources;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class ExerciseHistoryViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IWorkoutStore _store;
    private string _category = "General";

    [ObservableProperty]
    public partial string ExerciseName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CategorySubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AccentColorHex { get; set; } = "#89B4FA";

    [ObservableProperty]
    public partial string IconGlyph { get; set; } = Icons.Dumbbell;

    [ObservableProperty]
    public partial string PrLabel { get; set; } = "PR: --";

    [ObservableProperty]
    public partial string LastDoneLabel { get; set; } = "--";

    [ObservableProperty]
    public partial string SessionCountLabel { get; set; } = "0 sessions";

    [ObservableProperty]
    public partial bool ShowAddButton { get; set; }

    [ObservableProperty]
    public partial bool HasHistory { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; } = true;

    [ObservableProperty]
    public partial IReadOnlyList<ExerciseHistoryEntry> HistoryEntries { get; set; } = [];

    public ExerciseHistoryViewModel(IWorkoutStore store)
    {
        _store = store;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var name = query.TryGetValue("exerciseName", out var nameVal)
            ? Uri.UnescapeDataString(nameVal?.ToString() ?? string.Empty)
            : string.Empty;

        var showAdd = query.TryGetValue("showAddButton", out var addVal)
                      && string.Equals(addVal?.ToString(), "true", StringComparison.OrdinalIgnoreCase);

        ShowAddButton = showAdd;
        LoadExercise(name);
    }

    private void LoadExercise(string name)
    {
        ExerciseName = name;

        var catalog = _store.FindCatalogExercise(name);
        var active = _store.ActiveExercises.FirstOrDefault(e =>
            e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        var entries = _store.GetExerciseHistory(name);

        _category = catalog?.Category
                    ?? active?.CategoryLabel
                    ?? "General";
        CategorySubtitle = _category.ToUpperInvariant();

        var visuals = FitNotesSeedLoader.GetExerciseVisuals(name, _category);
        AccentColorHex = catalog?.AccentColorHex ?? active?.AccentColorHex ?? visuals.AccentColorHex;
        IconGlyph = catalog?.IconGlyph ?? active?.IconGlyph ?? visuals.IconGlyph;

        PrLabel = catalog is not null && !string.IsNullOrWhiteSpace(catalog.PrLabel) && catalog.PrLabel != "--"
            ? catalog.PrLabel
            : active is not null && !string.IsNullOrWhiteSpace(active.PrLabel)
                ? active.PrLabel
                : "PR: --";

        LastDoneLabel = catalog is not null && !string.IsNullOrWhiteSpace(catalog.LastDoneLabel) && catalog.LastDoneLabel != "--"
            ? catalog.LastDoneLabel
            : active is not null && !string.IsNullOrWhiteSpace(active.LastDoneLabel)
                ? active.LastDoneLabel
                : entries.Count > 0
                    ? FitNotesSeedLoader.FormatRelativeLastDone(entries[0].Date, DateTime.Today)
                    : "--";

        HistoryEntries = entries;
        HasHistory = entries.Count > 0;
        IsEmpty = entries.Count == 0;
        SessionCountLabel = entries.Count == 1 ? "1 session" : $"{entries.Count} sessions";
    }

    [RelayCommand]
    private async Task AddToTodayAsync()
    {
        if (string.IsNullOrWhiteSpace(ExerciseName))
            return;

        _store.AddExerciseToSession(ExerciseName, _category, AccentColorHex, IconGlyph);
        await Shell.Current.GoToAsync("//live");
    }
}
