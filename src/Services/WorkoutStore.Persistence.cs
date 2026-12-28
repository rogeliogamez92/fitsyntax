using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FitSyntax.Models;
using FitSyntax.Resources;

namespace FitSyntax.Services;

public partial class WorkoutStore
{
    public const int MaxDataSizeBytes = 10 * 1024 * 1024;

    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private readonly string _dataDirectory;
    private static Task<FitSyntaxBackup?>? _preloadTask;

    private string LocalDataPath =>
        Path.Combine(_dataDirectory, "fitsyntax-data.json");

#if !TEST_HOST
    /// <summary>
    /// Starts reading and deserializing local data on a background thread as early as
    /// MauiProgram.CreateMauiApp() so it overlaps with MAUI &amp; Shell initialization.
    /// </summary>
    public static void StartEarlyPreload()
    {
        if (_preloadTask is not null)
            return;

        var path = Path.Combine(FileSystem.AppDataDirectory, "fitsyntax-data.json");
        _preloadTask = Task.Run(() => ReadBackupFromDisk(path));
    }
#endif

    public string ExportBackupJson()
    {
        var historyList = HistoryItems.ToList();
        var backup = new FitSyntaxBackup
        {
            SchemaVersion = CurrentSchemaVersion,
            ExportedAtUtc = DateTime.UtcNow,
            ActiveRoutineTitle = ActiveRoutineTitle,
            ActiveSessionDate = ActiveSessionDate,
            RecommendedRoutine = RecommendedRoutine,
            SplitRoutines = SplitRoutines.ToList(),
            MuscleGroups = MuscleGroups.ToList(),
            ActiveExercises = ActiveExercises.ToList(),
            HistoryItems = historyList,
            LibraryRoutines = LibraryRoutines.ToList(),
            LibraryExercises = LibraryExercises.ToList()
        };

        var json = JsonSerializer.Serialize(backup, FitSyntaxJsonContext.Default.FitSyntaxBackup);
        var byteCount = Encoding.UTF8.GetByteCount(json);
        if (byteCount <= MaxDataSizeBytes)
            return json;

        // Trim oldest history items while keeping routines, library exercises, and active workout intact.
        var orderedOldestFirst = historyList
            .OrderBy(h => h.Date)
            .ToList();
        var trimmedCount = 0;

        while (byteCount > MaxDataSizeBytes && historyList.Count > 0)
        {
            var excessBytes = byteCount - MaxDataSizeBytes;
            var removeBatch = Math.Max(1, (int)Math.Ceiling((double)excessBytes / Math.Max(1, byteCount / historyList.Count)));
            removeBatch = Math.Min(removeBatch, historyList.Count);

            var toRemove = new HashSet<WorkoutHistoryItem>();
            for (int i = 0; i < removeBatch && trimmedCount + i < orderedOldestFirst.Count; i++)
            {
                toRemove.Add(orderedOldestFirst[trimmedCount + i]);
            }

            historyList.RemoveAll(h => toRemove.Contains(h));
            trimmedCount += toRemove.Count;

            backup.HistoryItems = historyList;
            json = JsonSerializer.Serialize(backup, FitSyntaxJsonContext.Default.FitSyntaxBackup);
            byteCount = Encoding.UTF8.GetByteCount(json);
        }

        PerfLog.HistoryTrimmedForSizeLimit(_logger, trimmedCount, historyList.Count, byteCount, MaxDataSizeBytes);
        return json;
    }

    public bool TryImportBackupJson(string json, out string? errorMessage)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxDataSizeBytes)
        {
            errorMessage = "Backup file exceeds the 10 MB size limit.";
            return false;
        }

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

        _ = Task.Run(() =>
        {
            _saveLock.Wait();
            try
            {
                WriteBackupAtomically(json);
            }
            finally
            {
                _saveLock.Release();
            }
        });
    }

    public void SaveLocalImmediate()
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

        _saveLock.Wait();
        try
        {
            WriteBackupAtomically(json);
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private void WriteBackupAtomically(string json)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var dir = Path.GetDirectoryName(LocalDataPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tempPath = LocalDataPath + ".tmp";
            var bytes = Encoding.UTF8.GetBytes(json);
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, LocalDataPath, overwrite: true);
            sw.Stop();
            PerfLog.StoreSaved(_logger, sw.Elapsed.TotalMilliseconds, bytes.Length);
        }
        catch (Exception ex)
        {
            PerfLog.StorePersistenceFailed(_logger, "write", ex);
        }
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

            var repaired = ApplyBackup(backup);
            if (repaired)
            {
                SaveLocal();
            }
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

    private bool ApplyBackup(FitSyntaxBackup backup)
    {
        ActiveRoutineTitle = backup.ActiveRoutineTitle;
        ActiveSessionDate = backup.ActiveSessionDate;
        RecommendedRoutine = backup.RecommendedRoutine ?? new Routine();

        ReplaceCollection(SplitRoutines, backup.SplitRoutines);
        ReplaceCollection(MuscleGroups, backup.MuscleGroups);
        ReplaceCollection(ActiveExercises, backup.ActiveExercises);
        ReplaceCollection(HistoryItems, backup.HistoryItems);
        ReplaceCollection(LibraryRoutines, backup.LibraryRoutines);
        ReplaceCollection(LibraryExercises, backup.LibraryExercises);

        if (ActiveSessionDate is null && HasCompletedActiveSets())
        {
            ActiveSessionDate = DateTime.Today;
        }

        var backfilled = BackfillAllMissingRoutineExercises();
        NormalizeVisuals();
        var prsRefreshed = RefreshAllPrLabels();
        InitializeBaselineFromCurrentSession();
        RecomputeSessionState();
        var rolledOver = RefreshForCurrentDateInternal(saveIfChanged: false);
        return backfilled || prsRefreshed || rolledOver;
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
}
