using System.Collections.ObjectModel;
using System.Diagnostics;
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
            SaveLocal();
        }
        sw.Stop();
        PerfLog.StoreLoaded(_logger, sw.Elapsed.TotalMilliseconds, loadedFromDisk ? "disk" : "seed", LibraryExercises.Count, HistoryItems.Count);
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
            return;
        }

        if (WorkoutSeedData.CreateExercisesForRoutine(routineName) is { } routineExercises)
        {
            ActiveExercises.Clear();
            foreach (var ex in routineExercises)
                ActiveExercises.Add(ex);
            return;
        }

        for (int i = 0; i < ActiveExercises.Count; i++)
        {
            var ex = ActiveExercises[i];
            for (int s = 0; s < ex.Sets.Count; s++)
                ex.Sets[s].State = s == 0 ? SetState.Active : SetState.Upcoming;
        }
    }

    public void FinishWorkout()
    {
        var today = DateTime.Today;
        var thisWeekLabel = FormatWeekGroupLabel("This Week", GetWeekStart(today));
        var count = ActiveExercises.Count;

        HistoryItems.Insert(0, new WorkoutHistoryItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Date = today,
            DateLabel = today.ToString("ddd, MMM d"),
            Title = ActiveRoutineTitle,
            Subtitle = count == 1 ? "1 Exercise • Just now" : $"{count} Exercises • Just now",
            AccentColorHex = "#4ADE80",
            IconGlyph = Icons.Dumbbell,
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
        ActiveExercises.Add(new ActiveExercise
        {
            Name = name,
            CategoryLabel = category.ToUpperInvariant(),
            AccentColorHex = accentHex,
            IconGlyph = iconGlyph,
            LastDoneLabel = "New",
            PrLabel = "PR: --",
            Sets = new ObservableCollection<WorkoutSet>
            {
                new() { SetNumber = 1, PrevSummary = "--", WeightLb = 20, Reps = 10, State = SetState.Active },
                new() { SetNumber = 2, PrevSummary = "--", WeightLb = 20, Reps = 10, State = SetState.Upcoming },
                new() { SetNumber = 3, PrevSummary = "--", WeightLb = 20, Reps = 10, State = SetState.Upcoming }
            }
        });
        SaveLocal();
    }

    public void AddLibraryRoutine(string name, string category)
    {
        var resolvedCategory = string.IsNullOrWhiteSpace(category) || category == "All" ? "Upper" : category;
        LibraryRoutines.Insert(0, new Routine
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name.Trim(),
            Subtitle = "4 Exercises",
            AccentColorHex = "#89B4FA",
            IconGlyph = Icons.Dumbbell,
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
        LibraryExercises.Insert(0, new ExerciseCatalogItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name.Trim(),
            Subtitle = $"{cat} • PR --",
            AccentColorHex = "#89B4FA",
            IconGlyph = Icons.Dumbbell,
            LastDoneLabel = "New",
            Category = cat,
            PrLabel = "PR: --"
        });
        SaveLocal();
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
    }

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
