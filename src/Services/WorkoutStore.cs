using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FitSyntax.Models;
using FitSyntax.Resources;
using Microsoft.Extensions.Logging;

namespace FitSyntax.Services;

public partial class WorkoutStore : ObservableObject, IWorkoutStore
{
    [ObservableProperty]
    public partial string ActiveRoutineTitle { get; set; }

    [ObservableProperty]
    public partial DateTime? ActiveSessionDate { get; set; }

    [ObservableProperty]
    public partial bool HasActiveSession { get; private set; }

    [ObservableProperty]
    public partial bool HasModifiedExercises { get; private set; }

    public string TodayDateLabel => DateTime.Today.ToString("dddd, MMM d");

    public Routine RecommendedRoutine { get; internal set; } = new();

    public ObservableCollection<Routine> SplitRoutines { get; } = new();
    public ObservableCollection<MuscleGroup> MuscleGroups { get; } = new();
    public ObservableCollection<ActiveExercise> ActiveExercises { get; } = new();
    public ObservableCollection<WorkoutHistoryItem> HistoryItems { get; } = new();
    public ObservableCollection<Routine> LibraryRoutines { get; } = new();
    public ObservableCollection<ExerciseCatalogItem> LibraryExercises { get; } = new();

    public const int CurrentSchemaVersion = 2;

    public event Action? RoutinesChanged;

    private readonly ILogger<WorkoutStore> _logger;
    private List<string> _baselineExerciseNames = [];

    public WorkoutStore(ILogger<WorkoutStore> logger, string? dataDirectory = null)
    {
        _logger = logger;
#if TEST_HOST
        _dataDirectory = dataDirectory ?? Path.Combine(Path.GetTempPath(), "fitsyntax-tests", Guid.NewGuid().ToString("N"));
#else
        _dataDirectory = dataDirectory ?? FileSystem.AppDataDirectory;
#endif
        ActiveRoutineTitle = "Chest & Triceps";
        var sw = Stopwatch.StartNew();
        var loadedFromDisk = TryLoadLocal();
        if (!loadedFromDisk)
        {
            WorkoutSeedData.Populate(this);
            SyncBaselineToActiveExercises();
            RecomputeSessionState();
            SaveLocal();
        }
        sw.Stop();
        PerfLog.StoreLoaded(_logger, sw.Elapsed.TotalMilliseconds, loadedFromDisk ? "disk" : "seed", LibraryExercises.Count, HistoryItems.Count);
    }

    partial void OnActiveRoutineTitleChanged(string value)
    {
        HasActiveSession = !string.IsNullOrWhiteSpace(value) || ActiveExercises.Count > 0;
    }

    internal static DateTime GetWeekStart(DateTime date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    internal static string FormatWeekGroupLabel(string prefix, DateTime startOfWeek) =>
        $"{prefix} ({startOfWeek:MMM d} – {startOfWeek.AddDays(6):MMM d})";

    public void StartRoutine(string routineName)
    {
        StartRoutineInternal(routineName, archiveActive: true);
    }

    private void StartRoutineInternal(string routineName, bool archiveActive)
    {
        if (archiveActive)
        {
            ArchiveActiveSessionToHistoryIfCompleted();
        }

        ActiveSessionDate = null;
        ActiveRoutineTitle = routineName;
        if (routineName.Equals("Custom Empty Workout", StringComparison.OrdinalIgnoreCase))
        {
            ActiveExercises.Clear();
            _baselineExerciseNames = [];
            HasActiveSession = true;
            HasModifiedExercises = false;
            PerfLog.RoutineStarted(_logger, routineName, ActiveExercises.Count);
            SaveLocal();
            return;
        }

        var savedRoutine = LibraryRoutines.FirstOrDefault(r =>
                               r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase) && r.ExerciseNames.Count > 0)
                           ?? SplitRoutines.FirstOrDefault(r =>
                               r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase) && r.ExerciseNames.Count > 0);
        if (savedRoutine is not null)
        {
            ActiveExercises.Clear();
            foreach (var exName in savedRoutine.ExerciseNames)
            {
                ActiveExercises.Add(BuildActiveExercise(exName, savedRoutine.Category));
            }
            SyncBaselineToActiveExercises();
            HasActiveSession = true;
            HasModifiedExercises = false;
            PerfLog.RoutineStarted(_logger, routineName, ActiveExercises.Count);
            SaveLocal();
            return;
        }

        if (WorkoutSeedData.CreateExercisesForRoutine(routineName) is { } routineExercises)
        {
            ActiveExercises.Clear();
            foreach (var ex in routineExercises)
                ActiveExercises.Add(BuildActiveExercise(ex.Name, ex.CategoryLabel));
            SyncBaselineToActiveExercises();
            HasActiveSession = true;
            HasModifiedExercises = false;
            PerfLog.RoutineStarted(_logger, routineName, ActiveExercises.Count);
            SaveLocal();
            return;
        }

        if (routineName.EndsWith(" Focus", StringComparison.OrdinalIgnoreCase))
        {
            var musclePart = routineName[..^" Focus".Length].Trim();
            var targetCategories = musclePart.Equals("Triceps & Biceps", StringComparison.OrdinalIgnoreCase)
                ? new[] { "Triceps", "Biceps" }
                : new[] { musclePart };

            var matches = LibraryExercises
                .Where(e => targetCategories.Any(c => e.Category.Equals(c, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            ActiveExercises.Clear();
            foreach (var item in matches)
            {
                ActiveExercises.Add(BuildActiveExercise(item.Name, item.Category));
            }
            SyncBaselineToActiveExercises();
            HasActiveSession = true;
            HasModifiedExercises = false;
            PerfLog.RoutineStarted(_logger, routineName, ActiveExercises.Count);
            SaveLocal();
            return;
        }

        for (int i = 0; i < ActiveExercises.Count; i++)
        {
            var ex = ActiveExercises[i];
            for (int s = 0; s < ex.Sets.Count; s++)
                ex.Sets[s].State = s == 0 ? SetState.Active : SetState.Upcoming;
        }

        SyncBaselineToActiveExercises();
        HasActiveSession = !string.IsNullOrWhiteSpace(ActiveRoutineTitle) || ActiveExercises.Count > 0;
        HasModifiedExercises = false;
        PerfLog.RoutineStarted(_logger, routineName, ActiveExercises.Count);
        SaveLocal();
    }

    public void StartFromHistory(WorkoutHistoryItem historyItem)
    {
        if (historyItem.Exercises.Count == 0)
        {
            StartRoutine(historyItem.Title);
            return;
        }

        ArchiveActiveSessionToHistoryIfCompleted();
        ActiveSessionDate = null;
        ActiveRoutineTitle = historyItem.Title;
        ActiveExercises.Clear();
        foreach (var ex in historyItem.Exercises)
        {
            ActiveExercises.Add(BuildActiveExercise(ex.Name, ex.CategoryLabel));
        }

        SyncBaselineToActiveExercises();
        HasActiveSession = true;
        HasModifiedExercises = false;
        PerfLog.RoutineStarted(_logger, historyItem.Title, ActiveExercises.Count);
        SaveLocal();
    }

    public void ClearActiveSession()
    {
        var previousTitle = ActiveRoutineTitle;
        var previousCount = ActiveExercises.Count;
        ActiveExercises.Clear();
        ActiveRoutineTitle = string.Empty;
        ActiveSessionDate = null;
        _baselineExerciseNames = [];
        HasActiveSession = false;
        HasModifiedExercises = false;
        PerfLog.ActiveSessionCleared(_logger, previousTitle, previousCount);
        SaveLocal();
    }

    public void RenameActiveRoutine(string newName)
    {
        ActiveRoutineTitle = (newName ?? string.Empty).Trim();
        RecomputeSessionState();
        SaveLocal();
    }

    public void RemoveExerciseFromSession(ActiveExercise exercise)
    {
        if (ActiveExercises.Remove(exercise))
        {
            RecomputeSessionState();
            SaveLocal();
        }
    }

    public void MoveActiveExercise(ActiveExercise exercise, int delta)
    {
        var oldIndex = ActiveExercises.IndexOf(exercise);
        if (oldIndex < 0)
            return;

        var newIndex = oldIndex + delta;
        if (newIndex < 0 || newIndex >= ActiveExercises.Count)
            return;

        ActiveExercises.Move(oldIndex, newIndex);
        PerfLog.ExerciseReordered(_logger, ActiveRoutineTitle, exercise.Name, oldIndex, newIndex);

        var orderedNames = ActiveExercises.Select(e => e.Name).ToList();
        SyncRoutineOrder(orderedNames);
        _baselineExerciseNames = orderedNames;
        RecomputeSessionState();
        SaveLocal();
    }

    private void SyncRoutineOrder(List<string> orderedNames)
    {
        if (string.IsNullOrWhiteSpace(ActiveRoutineTitle))
            return;

        var matchingRoutines = LibraryRoutines
            .Concat(SplitRoutines)
            .Where(r => r.Name.Equals(ActiveRoutineTitle, StringComparison.OrdinalIgnoreCase));

        foreach (var routine in matchingRoutines)
        {
            routine.ExerciseNames = [.. orderedNames];
            routine.ExerciseCount = orderedNames.Count;
        }
    }

    public Routine SaveActiveAsNewRoutine(string name)
    {
        var trimmed = string.IsNullOrWhiteSpace(name) ? "Custom Routine" : name.Trim();
        var count = ActiveExercises.Count;
        var categories = ActiveExercises
            .Select(e => e.CategoryLabel)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var visuals = FitNotesSeedLoader.GetMajorityVisuals(ActiveExercises.Select(e => e.CategoryLabel));
        var exerciseNames = ActiveExercises.Select(e => e.Name).ToList();
        var subtitle = count == 1 ? "1 Exercise" : $"{count} Exercises";
        var primaryCategory = categories.FirstOrDefault() ?? "General";

        var existingSplit = SplitRoutines.FirstOrDefault(r =>
            r.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        var existingLib = LibraryRoutines.FirstOrDefault(r =>
            r.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

        Routine result;
        if (existingLib is not null)
        {
            UpdateRoutineFromSession(existingLib, trimmed, subtitle, visuals, primaryCategory, count, categories, exerciseNames);
            result = existingLib;
        }
        else
        {
            result = new Routine
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = trimmed,
                Subtitle = subtitle,
                AccentColorHex = visuals.AccentColorHex,
                IconGlyph = visuals.IconGlyph,
                LastDoneLabel = "New",
                Category = primaryCategory,
                ExerciseCount = count,
                ExerciseCategories = [.. categories],
                ExerciseNames = [.. exerciseNames]
            };
            LibraryRoutines.Insert(0, result);
        }

        if (existingSplit is not null)
        {
            UpdateRoutineFromSession(existingSplit, trimmed, subtitle, visuals, primaryCategory, count, categories, exerciseNames);
        }
        else
        {
            SplitRoutines.Insert(0, new Routine
            {
                Id = result.Id,
                Name = result.Name,
                Subtitle = result.Subtitle,
                AccentColorHex = result.AccentColorHex,
                IconGlyph = result.IconGlyph,
                LastDoneLabel = result.LastDoneLabel,
                Category = result.Category,
                ExerciseCount = result.ExerciseCount,
                ExerciseCategories = [.. result.ExerciseCategories],
                ExerciseNames = [.. result.ExerciseNames]
            });
        }

        ActiveRoutineTitle = result.Name;
        SyncBaselineToActiveExercises();
        HasActiveSession = true;
        HasModifiedExercises = false;
        SaveLocal();
        RoutinesChanged?.Invoke();
        return result;
    }

    public void MarkActiveSessionLogged()
    {
        ActiveSessionDate = DateTime.Today;
        RefreshRoutineLastDoneLabel(ActiveRoutineTitle, "Today");
        RoutinesChanged?.Invoke();
    }

    public bool RefreshForCurrentDate() => RefreshForCurrentDateInternal(saveIfChanged: true);

    private bool RefreshForCurrentDateInternal(bool saveIfChanged)
    {
        var today = DateTime.Today;
        var changed = false;

        if (HasActiveSession && ActiveSessionDate is { } sessionDate && sessionDate.Date < today)
        {
            ArchiveActiveSessionToHistoryIfCompleted();
            var previousTitle = ActiveRoutineTitle;
            var previousCount = ActiveExercises.Count;
            ActiveExercises.Clear();
            ActiveRoutineTitle = string.Empty;
            ActiveSessionDate = null;
            _baselineExerciseNames = [];
            HasActiveSession = false;
            HasModifiedExercises = false;
            PerfLog.ActiveSessionCleared(_logger, previousTitle, previousCount);
            changed = true;
        }

        foreach (var item in HistoryItems)
        {
            var expectedGroup = FitNotesSeedLoader.FormatWeekGroup(item.Date, today);
            if (!string.Equals(item.WeekGroup, expectedGroup, StringComparison.Ordinal))
            {
                item.WeekGroup = expectedGroup;
                changed = true;
            }
        }

        OnPropertyChanged(nameof(TodayDateLabel));

        if (changed)
        {
            if (saveIfChanged)
                SaveLocal();

            RoutinesChanged?.Invoke();
        }

        return changed;
    }

    public void FinishWorkout()
    {
        var today = DateTime.Today;
        var finishedTitle = ActiveRoutineTitle;
        var count = ActiveExercises.Count;
        var historyItem = BuildHistoryItemFromActive(today, subtitleSuffix: " • Just now", lastDoneLabel: "Today");

        InsertOrReplaceHistoryItem(historyItem);

        var summary = FormatWorkoutSummary(ActiveExercises);
        PerfLog.WorkoutFinished(_logger, finishedTitle, count, summary);
        RefreshRoutineLastDoneLabel(finishedTitle, "Today");
        StartRoutineInternal(finishedTitle, archiveActive: false);
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    private bool HasCompletedActiveSets() =>
        ActiveExercises.Any(e => e.Sets.Any(s => s.State == SetState.Completed));

    private bool ArchiveActiveSessionToHistoryIfCompleted()
    {
        if (string.IsNullOrWhiteSpace(ActiveRoutineTitle) || !HasCompletedActiveSets())
            return false;

        var sessionDate = (ActiveSessionDate ?? DateTime.Today).Date;
        var lastDoneLabel = FitNotesSeedLoader.FormatRelativeLastDone(sessionDate, DateTime.Today);
        var historyItem = BuildHistoryItemFromActive(sessionDate, subtitleSuffix: string.Empty, lastDoneLabel: lastDoneLabel);

        InsertOrReplaceHistoryItem(historyItem);
        RefreshRoutineLastDoneLabel(ActiveRoutineTitle, lastDoneLabel);
        PerfLog.WorkoutFinished(_logger, ActiveRoutineTitle, ActiveExercises.Count, FormatWorkoutSummary(ActiveExercises));
        RoutinesChanged?.Invoke();
        return true;
    }

    private WorkoutHistoryItem BuildHistoryItemFromActive(DateTime sessionDate, string subtitleSuffix, string lastDoneLabel)
    {
        var count = ActiveExercises.Count;
        var visuals = FitNotesSeedLoader.GetMajorityVisuals(ActiveExercises.Select(e => e.CategoryLabel));
        var exerciseLabel = count == 1 ? "1 Exercise" : $"{count} Exercises";

        return new WorkoutHistoryItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Date = sessionDate,
            DateLabel = sessionDate.ToString("ddd, MMM d"),
            Title = ActiveRoutineTitle,
            Subtitle = $"{exerciseLabel}{subtitleSuffix}",
            AccentColorHex = visuals.AccentColorHex,
            IconGlyph = visuals.IconGlyph,
            WeekGroup = ResolveWeekGroupLabel(sessionDate),
            Exercises = ActiveExercises.Select(ex => new ActiveExercise
            {
                Id = ex.Id,
                Name = ex.Name,
                CategoryLabel = ex.CategoryLabel,
                AccentColorHex = ex.AccentColorHex,
                IconGlyph = ex.IconGlyph,
                LastDoneLabel = lastDoneLabel,
                PrLabel = ex.PrLabel,
                Sets = new ObservableCollection<WorkoutSet>(ex.Sets.Select(s => new WorkoutSet
                {
                    SetNumber = s.SetNumber,
                    PrevSummary = s.PrevSummary,
                    WeightLb = s.WeightLb,
                    WeightUnit = s.WeightUnit,
                    Reps = s.Reps,
                    State = s.State
                }))
            }).ToList()
        };
    }

    private void InsertOrReplaceHistoryItem(WorkoutHistoryItem item)
    {
        for (int i = HistoryItems.Count - 1; i >= 0; i--)
        {
            if (HistoryItems[i].Title.Equals(item.Title, StringComparison.OrdinalIgnoreCase)
                && HistoryItems[i].Date.Date == item.Date.Date)
            {
                HistoryItems.RemoveAt(i);
            }
        }

        var insertIndex = 0;
        while (insertIndex < HistoryItems.Count && HistoryItems[insertIndex].Date.Date > item.Date.Date)
        {
            insertIndex++;
        }

        HistoryItems.Insert(insertIndex, item);

        foreach (var ex in item.Exercises)
        {
            var computedPr = ComputePrLabelFromHistory(ex.Name);
            if (string.IsNullOrWhiteSpace(computedPr))
                continue;

            ex.PrLabel = computedPr;
            var catalog = FindCatalogExercise(ex.Name);
            if (catalog is not null)
            {
                catalog.PrLabel = computedPr;
                catalog.Subtitle = $"{catalog.Category} • {computedPr.Replace("PR: ", "PR ", StringComparison.Ordinal)}";
            }
        }
    }

    private static string ResolveWeekGroupLabel(DateTime sessionDate)
    {
        var startOfSessionWeek = GetWeekStart(sessionDate.Date);
        var startOfThisWeek = GetWeekStart(DateTime.Today);
        if (startOfSessionWeek == startOfThisWeek)
            return FormatWeekGroupLabel("This Week", startOfSessionWeek);
        if (startOfSessionWeek == startOfThisWeek.AddDays(-7))
            return FormatWeekGroupLabel("Last Week", startOfSessionWeek);
        return $"{startOfSessionWeek:MMM d} – {startOfSessionWeek.AddDays(6):MMM d}";
    }

    private static string FormatWorkoutSummary(IEnumerable<ActiveExercise> exercises)
    {
        return string.Join("; ", exercises.Select(ex =>
        {
            var completed = ex.Sets.Count(s => s.State == SetState.Completed);
            var sets = string.Join(",", ex.Sets.Select(s =>
            {
                var unit = NormalizeDisplayUnit(s.WeightUnit);
                var state = s.State switch
                {
                    SetState.Completed => "C",
                    SetState.Active => "A",
                    _ => "U"
                };
                return $"#{s.SetNumber}:{s.WeightDisplay}{unit}×{s.Reps}[{state}]";
            }));
            return $"{ex.Name} ({completed}/{ex.Sets.Count}): {sets}";
        }));
    }

    public void AddExerciseToSession(string name, string category, string accentHex, string iconGlyph = Icons.Dumbbell)
    {
        if (!HasActiveSession || string.IsNullOrWhiteSpace(ActiveRoutineTitle))
        {
            ActiveRoutineTitle = "Custom Workout";
        }

        ActiveExercises.Add(BuildActiveExercise(name, category, accentHex, iconGlyph));
        RecomputeSessionState();
        SaveLocal();
    }

    public void AddLibraryRoutine(string name, string category)
    {
        var resolvedCategory = string.IsNullOrWhiteSpace(category) || category == "All" ? "Upper" : category;
        var visuals = FitNotesSeedLoader.GetExerciseVisuals(name, resolvedCategory);
        LibraryRoutines.Insert(0, new Routine
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name.Trim(),
            Subtitle = "4 Exercises",
            AccentColorHex = visuals.AccentColorHex,
            IconGlyph = visuals.IconGlyph,
            LastDoneLabel = "New",
            Category = resolvedCategory,
            ExerciseCount = 4,
            ExerciseCategories = [resolvedCategory]
        });
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void AddLibraryExercise(string name, string category)
    {
        var cat = string.IsNullOrWhiteSpace(category) || category == "All" ? "Upper" : category;
        var visuals = FitNotesSeedLoader.GetExerciseVisuals(name, cat);
        LibraryExercises.Insert(0, new ExerciseCatalogItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name.Trim(),
            Subtitle = $"{cat} • PR --",
            AccentColorHex = visuals.AccentColorHex,
            IconGlyph = visuals.IconGlyph,
            LastDoneLabel = "New",
            Category = cat,
            PrLabel = "PR: --"
        });
        SaveLocal();
    }

    public string GetPreviousSetSummary(string exerciseName, int setIndex)
    {
        if (string.IsNullOrWhiteSpace(exerciseName) || setIndex < 0)
            return "--";

        var latest = FindLatestHistoryExercise(exerciseName);
        if (latest is null || setIndex >= latest.Value.Exercise.Sets.Count)
            return "--";

        var prev = latest.Value.Exercise.Sets[setIndex];
        return FitNotesSeedLoader.FormatPrevSummary(prev.WeightLb, prev.Reps);
    }

    public (double WeightLb, string WeightUnit, int Reps)? GetPreviousSetValues(string exerciseName, int setIndex)
    {
        if (string.IsNullOrWhiteSpace(exerciseName) || setIndex < 0)
            return null;

        var latest = FindLatestHistoryExercise(exerciseName);
        if (latest is null || latest.Value.Exercise.Sets.Count == 0)
            return null;

        var sets = latest.Value.Exercise.Sets;
        var prev = setIndex < sets.Count ? sets[setIndex] : sets[^1];
        return (prev.WeightLb, prev.WeightUnit, prev.Reps);
    }

    public IReadOnlyList<ExerciseHistoryEntry> GetExerciseHistory(string exerciseName)
    {
        if (string.IsNullOrWhiteSpace(exerciseName))
            return [];

        var results = new List<ExerciseHistoryEntry>();
        foreach (var item in HistoryItems.OrderByDescending(h => h.Date))
        {
            var matched = item.Exercises.FirstOrDefault(e =>
                e.Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase));
            if (matched is null)
                continue;

            var setRows = new List<ExerciseHistorySetRow>(matched.Sets.Count);
            WorkoutSet? topSet = null;
            foreach (var s in matched.Sets)
            {
                var unit = NormalizeDisplayUnit(s.WeightUnit);
                var display = s.WeightLb == 0
                    ? $"BW × {s.Reps}"
                    : $"{s.WeightDisplay} {unit} × {s.Reps}";
                setRows.Add(new ExerciseHistorySetRow
                {
                    SetNumber = s.SetNumber,
                    DisplayText = display
                });

                if (topSet is null
                    || s.WeightLb > topSet.WeightLb
                    || (Math.Abs(s.WeightLb - topSet.WeightLb) < 0.0001 && s.Reps > topSet.Reps))
                {
                    topSet = s;
                }
            }

            var setCountLabel = matched.Sets.Count == 1 ? "1 set" : $"{matched.Sets.Count} sets";
            var summary = topSet is null
                ? setCountLabel
                : topSet.WeightLb == 0
                    ? $"{setCountLabel} • Top BW × {topSet.Reps}"
                    : $"{setCountLabel} • Top {topSet.WeightDisplay}{NormalizeDisplayUnit(topSet.WeightUnit)} × {topSet.Reps}";

            results.Add(new ExerciseHistoryEntry
            {
                Date = item.Date,
                DateLabel = string.IsNullOrWhiteSpace(item.DateLabel)
                    ? item.Date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)
                    : item.DateLabel,
                WorkoutTitle = item.Title,
                AccentColorHex = !string.IsNullOrWhiteSpace(item.AccentColorHex)
                    ? item.AccentColorHex
                    : matched.AccentColorHex,
                SummaryLabel = summary,
                Sets = setRows
            });
        }

        return results;
    }

    public ExerciseCatalogItem? FindCatalogExercise(string exerciseName)
    {
        if (string.IsNullOrWhiteSpace(exerciseName))
            return null;

        return LibraryExercises.FirstOrDefault(e =>
            e.Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase));
    }

    private void InitializeBaselineFromCurrentSession()
    {
        if (string.IsNullOrWhiteSpace(ActiveRoutineTitle) && ActiveExercises.Count == 0)
        {
            _baselineExerciseNames = [];
            return;
        }

        if (WorkoutSeedData.CreateExercisesForRoutine(ActiveRoutineTitle) is { } seedExercises)
        {
            _baselineExerciseNames = seedExercises.Select(e => e.Name).ToList();
            return;
        }

        var savedRoutine = LibraryRoutines.FirstOrDefault(r =>
                               r.Name.Equals(ActiveRoutineTitle, StringComparison.OrdinalIgnoreCase) && r.ExerciseNames.Count > 0)
                           ?? SplitRoutines.FirstOrDefault(r =>
                               r.Name.Equals(ActiveRoutineTitle, StringComparison.OrdinalIgnoreCase) && r.ExerciseNames.Count > 0);
        if (savedRoutine is not null)
        {
            _baselineExerciseNames = [.. savedRoutine.ExerciseNames];
            return;
        }

        SyncBaselineToActiveExercises();
    }

    private void SyncBaselineToActiveExercises()
    {
        _baselineExerciseNames = ActiveExercises.Select(e => e.Name).ToList();
    }

    private void RecomputeSessionState()
    {
        HasActiveSession = !string.IsNullOrWhiteSpace(ActiveRoutineTitle) || ActiveExercises.Count > 0;
        if (!HasActiveSession)
        {
            HasModifiedExercises = false;
            return;
        }

        if (ActiveExercises.Count != _baselineExerciseNames.Count)
        {
            HasModifiedExercises = true;
            return;
        }

        for (int i = 0; i < ActiveExercises.Count; i++)
        {
            if (!ActiveExercises[i].Name.Equals(_baselineExerciseNames[i], StringComparison.OrdinalIgnoreCase))
            {
                HasModifiedExercises = true;
                return;
            }
        }

        HasModifiedExercises = false;
    }

    /// <summary>
    /// Single source of truth for constructing an ActiveExercise for any routine start or add flow.
    /// Always prioritizes live HistoryItems for sets/weights/reps/PREV/LAST/PR, falling back to catalog metadata.
    /// </summary>
    private ActiveExercise BuildActiveExercise(
        string name,
        string fallbackCategory,
        string? preferredAccent = null,
        string? preferredIcon = null)
    {
        var catalog = FindCatalogExercise(name);
        var latestHistory = FindLatestHistoryExercise(name);
        var computedPr = ComputePrLabelFromHistory(name);
        var category = catalog?.Category
                       ?? latestHistory?.Exercise.CategoryLabel
                       ?? (string.IsNullOrWhiteSpace(fallbackCategory) ? "General" : fallbackCategory);
        var visuals = FitNotesSeedLoader.GetExerciseVisuals(name, category);
        var finalAccent = string.IsNullOrWhiteSpace(preferredAccent) ? visuals.AccentColorHex : preferredAccent;
        var finalIcon = string.IsNullOrWhiteSpace(preferredIcon) || preferredIcon == Icons.Dumbbell
            ? visuals.IconGlyph
            : preferredIcon;

        var lastDone = latestHistory is not null
            ? FitNotesSeedLoader.FormatRelativeLastDone(latestHistory.Value.Date, DateTime.Today)
            : catalog is not null && !string.IsNullOrWhiteSpace(catalog.LastDoneLabel) && catalog.LastDoneLabel != "--"
                ? catalog.LastDoneLabel
                : "--";
        var prLabel = !string.IsNullOrWhiteSpace(computedPr)
            ? computedPr
            : catalog is not null && !string.IsNullOrWhiteSpace(catalog.PrLabel) && catalog.PrLabel != "--"
                ? catalog.PrLabel
                : latestHistory is not null && !string.IsNullOrWhiteSpace(latestHistory.Value.Exercise.PrLabel)
                    ? latestHistory.Value.Exercise.PrLabel
                    : "PR: --";

        return new ActiveExercise
        {
            Name = name,
            CategoryLabel = category.ToUpperInvariant(),
            AccentColorHex = finalAccent,
            IconGlyph = finalIcon,
            LastDoneLabel = lastDone,
            PrLabel = prLabel,
            Sets = CreateDefaultSets(latestHistory?.Exercise.Sets)
        };
    }

    public void RefreshExercisePr(ActiveExercise exercise)
    {
        if (exercise is null || string.IsNullOrWhiteSpace(exercise.Name))
            return;

        var computed = ComputePrLabelFromHistory(exercise.Name, includeActive: exercise);
        var resolved = !string.IsNullOrWhiteSpace(computed)
            ? computed
            : FindCatalogExercise(exercise.Name) is { } cat && !string.IsNullOrWhiteSpace(cat.PrLabel) && cat.PrLabel != "--"
                ? cat.PrLabel
                : "PR: --";

        exercise.PrLabel = resolved;

        if (!string.IsNullOrWhiteSpace(computed))
        {
            var catalog = FindCatalogExercise(exercise.Name);
            if (catalog is not null)
            {
                catalog.PrLabel = computed;
                catalog.Subtitle = $"{catalog.Category} • {computed.Replace("PR: ", "PR ", StringComparison.Ordinal)}";
            }
        }
    }

    internal bool RefreshAllPrLabels()
    {
        var changed = false;

        foreach (var ex in ActiveExercises)
        {
            var before = ex.PrLabel;
            RefreshExercisePr(ex);
            if (!string.Equals(before, ex.PrLabel, StringComparison.Ordinal))
                changed = true;
        }

        foreach (var catalog in LibraryExercises)
        {
            var activeMatch = ActiveExercises.FirstOrDefault(e =>
                e.Name.Equals(catalog.Name, StringComparison.OrdinalIgnoreCase));
            var computed = ComputePrLabelFromHistory(catalog.Name, includeActive: activeMatch);
            if (string.IsNullOrWhiteSpace(computed))
                continue;

            var newSubtitle = $"{catalog.Category} • {computed.Replace("PR: ", "PR ", StringComparison.Ordinal)}";
            if (!string.Equals(catalog.PrLabel, computed, StringComparison.Ordinal)
                || !string.Equals(catalog.Subtitle, newSubtitle, StringComparison.Ordinal))
            {
                catalog.PrLabel = computed;
                catalog.Subtitle = newSubtitle;
                changed = true;
            }
        }

        return changed;
    }

    private string? ComputePrLabelFromHistory(string exerciseName, ActiveExercise? includeActive = null)
    {
        WorkoutSet? best = null;

        static bool IsBetter(WorkoutSet candidate, WorkoutSet? current) =>
            candidate.Reps > 0 && (
                current is null
                || candidate.WeightLb > current.WeightLb
                || (Math.Abs(candidate.WeightLb - current.WeightLb) < 0.0001 && candidate.Reps > current.Reps));

        foreach (var item in HistoryItems)
        {
            foreach (var ex in item.Exercises)
            {
                if (!ex.Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (var set in ex.Sets)
                {
                    if (IsBetter(set, best))
                        best = set;
                }
            }
        }

        if (includeActive is not null)
        {
            foreach (var set in includeActive.Sets)
            {
                if (set.State == SetState.Completed && IsBetter(set, best))
                    best = set;
            }
        }

        return best is null
            ? null
            : FitNotesSeedLoader.FormatPrLabel(best.WeightLb, best.WeightUnit, best.Reps);
    }

    private (DateTime Date, ActiveExercise Exercise)? FindLatestHistoryExercise(string exerciseName)
    {
        foreach (var item in HistoryItems.OrderByDescending(h => h.Date))
        {
            var match = item.Exercises.FirstOrDefault(e =>
                e.Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return (item.Date, match);
        }

        return null;
    }

    private static ObservableCollection<WorkoutSet> CreateDefaultSets(ObservableCollection<WorkoutSet>? previousSets)
    {
        if (previousSets is { Count: > 0 })
        {
            var sets = new ObservableCollection<WorkoutSet>();
            for (int s = 0; s < previousSets.Count; s++)
            {
                var prev = previousSets[s];
                sets.Add(new WorkoutSet
                {
                    SetNumber = s + 1,
                    PrevSummary = FitNotesSeedLoader.FormatPrevSummary(prev.WeightLb, prev.Reps),
                    WeightLb = prev.WeightLb,
                    WeightUnit = prev.WeightUnit,
                    Reps = prev.Reps,
                    State = s == 0 ? SetState.Active : SetState.Upcoming
                });
            }
            return sets;
        }

        return new ObservableCollection<WorkoutSet>
        {
            new() { SetNumber = 1, PrevSummary = "--", WeightLb = 0, Reps = 0, State = SetState.Active },
            new() { SetNumber = 2, PrevSummary = "--", WeightLb = 0, Reps = 0, State = SetState.Upcoming },
            new() { SetNumber = 3, PrevSummary = "--", WeightLb = 0, Reps = 0, State = SetState.Upcoming }
        };
    }

    private static void UpdateRoutineFromSession(
        Routine target,
        string name,
        string subtitle,
        ExerciseVisuals visuals,
        string primaryCategory,
        int count,
        List<string> categories,
        List<string> exerciseNames)
    {
        target.Name = name;
        target.Subtitle = subtitle;
        target.AccentColorHex = visuals.AccentColorHex;
        target.IconGlyph = visuals.IconGlyph;
        target.Category = primaryCategory;
        target.ExerciseCount = count;
        target.ExerciseCategories = [.. categories];
        target.ExerciseNames = [.. exerciseNames];
    }

    private static bool IsLegacyBackBlue(string? hex) =>
        hex is not null
        && (hex.Equals("#60A5FA", StringComparison.OrdinalIgnoreCase)
            || hex.Equals("#89B4FA", StringComparison.OrdinalIgnoreCase));

    private static string NormalizeDisplayUnit(string? unit) =>
        string.Equals(unit, "kg", StringComparison.OrdinalIgnoreCase) ? "kg" : "lb";

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T>? source)
    {
        target.Clear();
        if (source is null)
        {
            return;
        }

        foreach (var item in source)
        {
            target.Add(item);
        }
    }
}
