using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.ViewModels;

public partial class RoutineExerciseRow : ObservableObject
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string AccentColorHex { get; set; } = "#4ADE80";
    public string IconGlyph { get; set; } = string.Empty;
    public int Index { get; set; }

    [ObservableProperty]
    public partial bool CanMoveUp { get; set; }

    [ObservableProperty]
    public partial bool CanMoveDown { get; set; }
}

public partial class RoutineDetailViewModel : BaseViewModel, IQueryAttributable, IDisposable
{
    private readonly IWorkoutStore _store;
    private bool _isSubscribed;

    [ObservableProperty]
    public partial string RoutineName { get; set; }

    [ObservableProperty]
    public partial string RoutineSubtitle { get; set; }

    [ObservableProperty]
    public partial string ExerciseCountLabel { get; set; }

    [ObservableProperty]
    public partial bool IsHiddenFromStart { get; set; }

    [ObservableProperty]
    public partial bool HasExercises { get; set; }

    [ObservableProperty]
    public partial bool HasNoExercises { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotReordering))]
    [NotifyPropertyChangedFor(nameof(ReorderButtonText))]
    public partial bool IsReordering { get; set; }

    [ObservableProperty]
    public partial bool CanReorder { get; set; }

    [ObservableProperty]
    public partial bool IsRoutineSettingsOpen { get; set; }

    [ObservableProperty]
    public partial string SettingsRoutineStatus { get; set; }

    public ObservableCollection<RoutineExerciseRow> Exercises { get; } = new();

    public bool IsNotReordering => !IsReordering;
    public string ReorderButtonText => IsReordering ? "Done" : "Reorder";

    public RoutineDetailViewModel(IWorkoutStore store)
    {
        _store = store;
        RoutineName = string.Empty;
        RoutineSubtitle = string.Empty;
        ExerciseCountLabel = "0 Exercises";
        SettingsRoutineStatus = string.Empty;
        HasNoExercises = true;
    }

    partial void OnRoutineNameChanged(string value)
    {
        Title = value;
        RefreshRoutine();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var raw = query.TryGetValue("routineName", out var val) ? val?.ToString() ?? string.Empty : string.Empty;
        var decoded = Uri.UnescapeDataString(raw);
        if (string.Equals(RoutineName, decoded, StringComparison.Ordinal))
        {
            RefreshRoutine();
            return;
        }

        RoutineName = decoded;
    }

    public override void OnAppearing()
    {
        if (!_isSubscribed)
        {
            _store.RoutinesChanged += OnRoutinesChanged;
            _isSubscribed = true;
        }

        RefreshRoutine();
    }

    public override void OnDisappearing()
    {
        IsReordering = false;
        IsRoutineSettingsOpen = false;
        Unsubscribe();
        base.OnDisappearing();
    }

    private void OnRoutinesChanged()
    {
        MainThread.BeginInvokeOnMainThread(RefreshRoutine);
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        _store.RoutinesChanged -= OnRoutinesChanged;
        _isSubscribed = false;
    }

    public void Dispose()
    {
        Unsubscribe();
    }

    private void RefreshRoutine()
    {
        Exercises.Clear();

        if (string.IsNullOrWhiteSpace(RoutineName))
        {
            RoutineSubtitle = string.Empty;
            ExerciseCountLabel = "0 Exercises";
            IsHiddenFromStart = false;
            HasExercises = false;
            HasNoExercises = true;
            CanReorder = false;
            IsReordering = false;
            return;
        }

        var routine = _store.FindRoutineByName(RoutineName);
        if (routine is null)
        {
            RoutineSubtitle = string.Empty;
            ExerciseCountLabel = "0 Exercises";
            IsHiddenFromStart = false;
            HasExercises = false;
            HasNoExercises = true;
            CanReorder = false;
            IsReordering = false;
            return;
        }

        IsHiddenFromStart = routine.IsHiddenFromStart;
        var names = routine.ExerciseNames;
        var count = names.Count;

        for (int i = 0; i < count; i++)
        {
            var exName = names[i];
            var catalog = _store.FindCatalogExercise(exName);
            var category = catalog?.Category ?? routine.Category ?? "General";
            var visuals = FitNotesSeedLoader.GetExerciseVisuals(exName, category);

            Exercises.Add(new RoutineExerciseRow
            {
                Name = exName,
                Category = category.ToUpperInvariant(),
                AccentColorHex = catalog?.AccentColorHex ?? visuals.AccentColorHex,
                IconGlyph = catalog?.IconGlyph ?? visuals.IconGlyph,
                Index = i,
                CanMoveUp = i > 0,
                CanMoveDown = i < count - 1
            });
        }

        ExerciseCountLabel = count == 1 ? "1 Exercise" : $"{count} Exercises";
        RoutineSubtitle = IsHiddenFromStart
            ? $"{ExerciseCountLabel} · Hidden from Start"
            : ExerciseCountLabel;

        HasExercises = count > 0;
        HasNoExercises = count == 0;
        CanReorder = count > 1;
        if (!CanReorder && IsReordering)
            IsReordering = false;

        SettingsRoutineStatus = BuildRoutineStatusText(routine);
    }

    private string BuildRoutineStatusText(Routine routine)
    {
        if (routine.IsHiddenFromStart)
            return "Hidden from Start";

        var lastDone = _store.GetRoutineLastDoneDate(routine.Name);
        if (lastDone is null || _store.IsRoutineStale(routine.Name))
            return "Not done in 14+ days (auto-hidden from Start)";

        return $"Shown on Start · Last done {FitNotesSeedLoader.FormatRelativeLastDone(lastDone.Value, DateTime.Today)}";
    }

    [RelayCommand]
    private void ToggleReorder()
    {
        if (!CanReorder)
        {
            IsReordering = false;
            return;
        }

        IsReordering = !IsReordering;
    }

    [RelayCommand]
    private void MoveExerciseUp(RoutineExerciseRow? row)
    {
        if (row is null || !row.CanMoveUp) return;
        _store.MoveRoutineExercise(RoutineName, row.Index, row.Index - 1);
    }

    [RelayCommand]
    private void MoveExerciseDown(RoutineExerciseRow? row)
    {
        if (row is null || !row.CanMoveDown) return;
        _store.MoveRoutineExercise(RoutineName, row.Index, row.Index + 1);
    }

    [RelayCommand]
    private async Task OpenExerciseHistoryAsync(RoutineExerciseRow? row)
    {
        if (row is null || IsReordering || IsRoutineSettingsOpen) return;
        await NavigateToAsync($"exercise-history?exerciseName={Uri.EscapeDataString(row.Name)}");
    }

    [RelayCommand]
    private async Task RemoveExerciseAsync(RoutineExerciseRow? row)
    {
        if (row is null || IsReordering || IsRoutineSettingsOpen) return;

        var confirmed = await DisplayAlertAsync(
            $"Remove \"{row.Name}\"?",
            $"This will remove it from \"{RoutineName}\".",
            "Remove",
            "Cancel");

        if (!confirmed) return;
        _store.RemoveExerciseFromRoutine(RoutineName, row.Name);
    }

    [RelayCommand]
    private async Task AddExerciseAsync()
    {
        if (string.IsNullOrWhiteSpace(RoutineName)) return;
        await NavigateToAsync($"exercise-picker?targetRoutine={Uri.EscapeDataString(RoutineName)}");
    }

    [RelayCommand]
    private async Task StartRoutineAsync()
    {
        if (string.IsNullOrWhiteSpace(RoutineName)) return;

        var message = _store.HasActiveSession
            ? _store.ActiveExercises.Any(e => e.Sets.Any(s => s.State == SetState.Completed))
                ? $"Your completed sets from \"{_store.ActiveRoutineTitle}\" will be saved to History."
                : "This will replace your current active session."
            : string.Empty;

        if (!string.IsNullOrEmpty(message))
        {
            var confirmed = await DisplayAlertAsync($"Start \"{RoutineName}\"?", message, "Start", "Cancel");
            if (!confirmed) return;
        }

        _store.StartRoutine(RoutineName);
        await NavigateToAsync("//live");
    }

    [RelayCommand]
    private void OpenRoutineSettings()
    {
        if (string.IsNullOrWhiteSpace(RoutineName)) return;
        var routine = _store.FindRoutineByName(RoutineName);
        if (routine is null) return;

        IsHiddenFromStart = routine.IsHiddenFromStart;
        SettingsRoutineStatus = BuildRoutineStatusText(routine);
        IsRoutineSettingsOpen = true;
    }

    [RelayCommand]
    private void DismissRoutineSettings()
    {
        IsRoutineSettingsOpen = false;
    }

    [RelayCommand]
    private void ToggleRoutineVisibility()
    {
        if (string.IsNullOrWhiteSpace(RoutineName)) return;
        var routine = _store.FindRoutineByName(RoutineName);
        if (routine is null) return;

        _store.SetRoutineHiddenFromStart(RoutineName, !routine.IsHiddenFromStart);
        IsRoutineSettingsOpen = false;
    }

    [RelayCommand]
    private async Task RenameSelectedRoutineAsync()
    {
        var oldName = RoutineName;
        if (string.IsNullOrWhiteSpace(oldName)) return;

        IsRoutineSettingsOpen = false;
        var newName = await DisplayPromptAsync(
            "Rename Routine",
            "Enter a new name for this routine:",
            "Save",
            "Cancel",
            oldName);

        if (string.IsNullOrWhiteSpace(newName))
            return;

        var trimmed = newName.Trim();
        var renamed = _store.RenameRoutine(oldName, trimmed);
        if (renamed)
        {
            RoutineName = trimmed;
        }
        else if (!trimmed.Equals(oldName, StringComparison.OrdinalIgnoreCase))
        {
            await DisplayAlertAsync("Could Not Rename", "A routine with that name already exists.", "OK", "Close");
        }
    }

    [RelayCommand]
    private async Task DeleteSelectedRoutineAsync()
    {
        var name = RoutineName;
        if (string.IsNullOrWhiteSpace(name)) return;

        IsRoutineSettingsOpen = false;
        var confirmed = await DisplayAlertAsync(
            $"Delete \"{name}\"?",
            "Past workouts in History will be kept.",
            "Delete",
            "Cancel");

        if (!confirmed) return;
        _store.DeleteRoutine(name);
        await GoBackAsync();
    }
}
