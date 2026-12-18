using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using FitSyntax.Models;
using FitSyntax.Resources;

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

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static string LocalDataPath =>
        Path.Combine(FileSystem.AppDataDirectory, "fitsyntax-data.json");

    public WorkoutStore()
    {
        ActiveRoutineTitle = "Chest & Triceps";
        if (!TryLoadLocal())
        {
            WorkoutSeedData.Populate(this);
            SaveLocal();
        }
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
            ex.Status = i == 0 ? ExerciseStatus.InProgress : ExerciseStatus.Upcoming;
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
            WeekGroup = thisWeekLabel
        });

        StartRoutine(ActiveRoutineTitle);
    }

    public void AddExerciseToSession(string name, string category, string accentHex, string iconGlyph = Icons.Dumbbell)
    {
        ActiveExercises.Add(new ActiveExercise
        {
            Name = name,
            CategoryLabel = category.ToUpperInvariant(),
            AccentColorHex = accentHex,
            IconGlyph = iconGlyph,
            Status = ExerciseStatus.Upcoming,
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
        LibraryRoutines.Insert(0, new Routine
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name.Trim(),
            Subtitle = "4 Exercises",
            AccentColorHex = "#89B4FA",
            IconGlyph = Icons.Dumbbell,
            LastDoneLabel = "New",
            Category = string.IsNullOrWhiteSpace(category) || category == "All" ? "Upper" : category,
            ExerciseCount = 4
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
            SchemaVersion = 1,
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

        return JsonSerializer.Serialize(backup, JsonOptions);
    }

    public bool TryImportBackupJson(string json, out string? errorMessage)
    {
        try
        {
            var backup = JsonSerializer.Deserialize<FitSyntaxBackup>(json, JsonOptions);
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
        try
        {
            var json = ExportBackupJson();
            var dir = Path.GetDirectoryName(LocalDataPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(LocalDataPath, json);
        }
        catch
        {
            // Ignore local persistence write failures to avoid crashing UI actions
        }
    }

    private bool TryLoadLocal()
    {
        try
        {
            if (!File.Exists(LocalDataPath))
            {
                return false;
            }

            var json = File.ReadAllText(LocalDataPath);
            var backup = JsonSerializer.Deserialize<FitSyntaxBackup>(json, JsonOptions);
            if (backup is null || backup.SchemaVersion <= 0)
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
