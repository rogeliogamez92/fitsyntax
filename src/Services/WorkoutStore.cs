using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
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

    private readonly ILogger<WorkoutStore> _logger;
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private List<string> _baselineExerciseNames = [];
    private static Task<FitSyntaxBackup?>? _preloadTask;

    private static string LocalDataPath =>
        Path.Combine(FileSystem.AppDataDirectory, "fitsyntax-data.json");

    /// <summary>
    /// Starts reading and deserializing local data on a background thread as early as
    /// MauiProgram.CreateMauiApp() so it overlaps with MAUI &amp; Shell initialization.
    /// </summary>
    public static void StartEarlyPreload()
    {
        if (_preloadTask is not null)
            return;

        var path = LocalDataPath;
        _preloadTask = Task.Run(() => ReadBackupFromDisk(path));
    }

    public WorkoutStore(ILogger<WorkoutStore> logger)
    {
        _logger = logger;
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
        ActiveRoutineTitle = routineName;
        if (routineName.Equals("Custom Empty Workout", StringComparison.OrdinalIgnoreCase))
        {
            ActiveExercises.Clear();
            _baselineExerciseNames = [];
            HasActiveSession = true;
            HasModifiedExercises = false;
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
        SaveLocal();
    }

    public void StartFromHistory(WorkoutHistoryItem historyItem)
    {
        if (historyItem.Exercises.Count == 0)
        {
            StartRoutine(historyItem.Title);
            return;
        }

        ActiveRoutineTitle = historyItem.Title;
        ActiveExercises.Clear();
        foreach (var ex in historyItem.Exercises)
        {
            ActiveExercises.Add(BuildActiveExercise(ex.Name, ex.CategoryLabel));
        }

        SyncBaselineToActiveExercises();
        HasActiveSession = true;
        HasModifiedExercises = false;
        SaveLocal();
    }

    public void ClearActiveSession()
    {
        ActiveExercises.Clear();
        ActiveRoutineTitle = string.Empty;
        _baselineExerciseNames = [];
        HasActiveSession = false;
        HasModifiedExercises = false;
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
        return result;
    }

    public void FinishWorkout()
    {
        var today = DateTime.Today;
        var thisWeekLabel = FormatWeekGroupLabel("This Week", GetWeekStart(today));
        var count = ActiveExercises.Count;
        var visuals = FitNotesSeedLoader.GetMajorityVisuals(ActiveExercises.Select(e => e.CategoryLabel));

        HistoryItems.Insert(0, new WorkoutHistoryItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Date = today,
            DateLabel = today.ToString("ddd, MMM d"),
            Title = ActiveRoutineTitle,
            Subtitle = count == 1 ? "1 Exercise • Just now" : $"{count} Exercises • Just now",
            AccentColorHex = visuals.AccentColorHex,
            IconGlyph = visuals.IconGlyph,
            WeekGroup = thisWeekLabel,
            Exercises = ActiveExercises.Select(ex => new ActiveExercise
            {
                Id = ex.Id,
                Name = ex.Name,
                CategoryLabel = ex.CategoryLabel,
                AccentColorHex = ex.AccentColorHex,
                IconGlyph = ex.IconGlyph,
                LastDoneLabel = "Today",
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
        });

        PerfLog.WorkoutFinished(_logger, ActiveRoutineTitle, count);
        StartRoutine(ActiveRoutineTitle);
        SaveLocal();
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

    public string ExportBackupJson()
    {
        var backup = new FitSyntaxBackup
        {
            SchemaVersion = CurrentSchemaVersion,
            ExportedAtUtc = DateTime.UtcNow,
            ActiveRoutineTitle = ActiveRoutineTitle,
            RecommendedRoutine = RecommendedRoutine,
            SplitRoutines = SplitRoutines.ToList(),
            MuscleGroups = MuscleGroups.ToList(),
            ActiveExercises = ActiveExercises.ToList(),
            HistoryItems = HistoryItems.ToList(),
            LibraryRoutines = LibraryRoutines.ToList(),
            LibraryExercises = LibraryExercises.ToList()
        };

        return JsonSerializer.Serialize(backup, FitSyntaxJsonContext.Default.FitSyntaxBackup);
    }

    public bool TryImportBackupJson(string json, out string? errorMessage)
    {
        try
        {
            var backup = JsonSerializer.Deserialize(json, FitSyntaxJsonContext.Default.FitSyntaxBackup);
            if (backup is null || backup.SchemaVersion <= 0)
            {
                errorMessage = "Invalid or unrecognized FitSyntax backup file.";
                return false;
            }

            ApplyBackup(backup);
            SaveLocal();
            errorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Could not parse backup file: {ex.Message}";
            return false;
        }
    }

    public void SaveLocal()
    {
        string json;
        try
        {
            json = ExportBackupJson();
        }
        catch (Exception ex)
        {
            PerfLog.StorePersistenceFailed(_logger, "serialize", ex);
            return;
        }

        _ = Task.Run(async () =>
        {
            var sw = Stopwatch.StartNew();
            await _saveLock.WaitAsync().ConfigureAwait(false);
            try
            {
                var dir = Path.GetDirectoryName(LocalDataPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var tempPath = LocalDataPath + ".tmp";
                var bytes = Encoding.UTF8.GetBytes(json);
                await File.WriteAllBytesAsync(tempPath, bytes).ConfigureAwait(false);
                File.Move(tempPath, LocalDataPath, overwrite: true);
                sw.Stop();
                PerfLog.StoreSaved(_logger, sw.Elapsed.TotalMilliseconds, bytes.Length);
            }
            catch (Exception ex)
            {
                PerfLog.StorePersistenceFailed(_logger, "write", ex);
            }
            finally
            {
                _saveLock.Release();
            }
        });
    }

    private bool TryLoadLocal()
    {
        try
        {
            FitSyntaxBackup? backup;
            var preload = Interlocked.Exchange(ref _preloadTask, null);
            if (preload is not null)
            {
                backup = preload.GetAwaiter().GetResult();
            }
            else
            {
                backup = ReadBackupFromDisk(LocalDataPath);
            }

            if (backup is null || backup.SchemaVersion < CurrentSchemaVersion)
            {
                return false;
            }

            ApplyBackup(backup);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static FitSyntaxBackup? ReadBackupFromDisk(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;

            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, FitSyntaxJsonContext.Default.FitSyntaxBackup);
        }
        catch
        {
            return null;
        }
    }

    private void ApplyBackup(FitSyntaxBackup backup)
    {
        ActiveRoutineTitle = backup.ActiveRoutineTitle;
        RecommendedRoutine = backup.RecommendedRoutine ?? new Routine();

        ReplaceCollection(SplitRoutines, backup.SplitRoutines);
        ReplaceCollection(MuscleGroups, backup.MuscleGroups);
        ReplaceCollection(ActiveExercises, backup.ActiveExercises);
        ReplaceCollection(HistoryItems, backup.HistoryItems);
        ReplaceCollection(LibraryRoutines, backup.LibraryRoutines);
        ReplaceCollection(LibraryExercises, backup.LibraryExercises);

        NormalizeVisuals();
        InitializeBaselineFromCurrentSession();
        RecomputeSessionState();
    }

    private void NormalizeVisuals()
    {
        static void NormalizeRoutine(Routine routine)
        {
            if (routine.Subtitle.Contains("• 4 Sets Each", StringComparison.OrdinalIgnoreCase))
            {
                routine.Subtitle = routine.Subtitle.Replace(" • 4 Sets Each", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            }

            if (routine.ExerciseCategories.Count > 0)
            {
                var visuals = FitNotesSeedLoader.GetMajorityVisuals(routine.ExerciseCategories);
                routine.AccentColorHex = visuals.AccentColorHex;
                routine.IconGlyph = visuals.IconGlyph;
            }
            else if (IsLegacyBackBlue(routine.AccentColorHex)
                     || routine.Category.Equals("Back", StringComparison.OrdinalIgnoreCase)
                     || routine.Category.Equals("Pull", StringComparison.OrdinalIgnoreCase))
            {
                routine.AccentColorHex = "#2DD4BF";
                routine.IconGlyph = Icons.MuscleBack;
            }
        }

        NormalizeRoutine(RecommendedRoutine);
        foreach (var r in SplitRoutines)
            NormalizeRoutine(r);
        foreach (var r in LibraryRoutines)
            NormalizeRoutine(r);

        foreach (var mg in MuscleGroups)
        {
            if (mg.Name.Equals("Back", StringComparison.OrdinalIgnoreCase) || IsLegacyBackBlue(mg.AccentColorHex))
                mg.AccentColorHex = "#2DD4BF";
        }

        foreach (var ex in ActiveExercises)
        {
            var visuals = FitNotesSeedLoader.GetExerciseVisuals(ex.Name, ex.CategoryLabel);
            ex.AccentColorHex = visuals.AccentColorHex;
            ex.IconGlyph = visuals.IconGlyph;
        }

        foreach (var ex in LibraryExercises)
        {
            var visuals = FitNotesSeedLoader.GetExerciseVisuals(ex.Name, ex.Category);
            ex.AccentColorHex = visuals.AccentColorHex;
            ex.IconGlyph = visuals.IconGlyph;
        }

        foreach (var item in HistoryItems)
        {
            foreach (var ex in item.Exercises)
            {
                var visuals = FitNotesSeedLoader.GetExerciseVisuals(ex.Name, ex.CategoryLabel);
                ex.AccentColorHex = visuals.AccentColorHex;
                ex.IconGlyph = visuals.IconGlyph;
            }

            if (item.Exercises.Count > 0)
            {
                var visuals = FitNotesSeedLoader.GetMajorityVisuals(item.Exercises.Select(e => e.CategoryLabel));
                item.AccentColorHex = visuals.AccentColorHex;
                item.IconGlyph = visuals.IconGlyph;
            }
            else if (IsLegacyBackBlue(item.AccentColorHex))
            {
                item.AccentColorHex = "#2DD4BF";
                item.IconGlyph = Icons.MuscleBack;
            }
        }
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

    private string? ComputePrLabelFromHistory(string exerciseName)
    {
        WorkoutSet? best = null;
        foreach (var item in HistoryItems)
        {
            foreach (var ex in item.Exercises)
            {
                if (!ex.Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (var set in ex.Sets)
                {
                    if (best is null
                        || set.WeightLb > best.WeightLb
                        || (Math.Abs(set.WeightLb - best.WeightLb) < 0.0001 && set.Reps > best.Reps))
                    {
                        best = set;
                    }
                }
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
            new() { SetNumber = 1, PrevSummary = "--", WeightLb = 20, Reps = 10, State = SetState.Active },
            new() { SetNumber = 2, PrevSummary = "--", WeightLb = 20, Reps = 10, State = SetState.Upcoming },
            new() { SetNumber = 3, PrevSummary = "--", WeightLb = 20, Reps = 10, State = SetState.Upcoming }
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
