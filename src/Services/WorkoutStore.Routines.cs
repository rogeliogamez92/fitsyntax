using FitSyntax.Models;

namespace FitSyntax.Services;

public partial class WorkoutStore
{
    public DateTime? GetRoutineLastDoneDate(string routineName)
    {
        if (string.IsNullOrWhiteSpace(routineName))
            return null;

        DateTime? latest = null;
        foreach (var item in HistoryItems)
        {
            if (item.Title.Equals(routineName, StringComparison.OrdinalIgnoreCase))
            {
                if (latest is null || item.Date > latest.Value)
                    latest = item.Date;
            }
        }

        if (!string.IsNullOrWhiteSpace(ActiveRoutineTitle)
            && ActiveRoutineTitle.Equals(routineName, StringComparison.OrdinalIgnoreCase)
            && HasCompletedActiveSets())
        {
            var activeDate = (ActiveSessionDate ?? DateTime.Today).Date;
            if (latest is null || activeDate > latest.Value)
                latest = activeDate;
        }

        return latest;
    }

    public bool IsRoutineStale(string routineName)
    {
        var lastDone = GetRoutineLastDoneDate(routineName);
        if (lastDone is null)
            return true;

        return (DateTime.Today - lastDone.Value.Date).TotalDays > 14;
    }

    public bool HasWorkoutDoneToday()
    {
        if (HistoryItems.Any(h => h.Date.Date == DateTime.Today))
            return true;

        return HasCompletedActiveSets() && (ActiveSessionDate ?? DateTime.Today).Date == DateTime.Today;
    }

    public IReadOnlyList<Routine> GetActiveStartRoutines()
    {
        var byName = new Dictionary<string, Routine>(StringComparer.OrdinalIgnoreCase);
        var hiddenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var r in SplitRoutines.Concat(LibraryRoutines))
        {
            if (string.IsNullOrWhiteSpace(r.Name))
                continue;

            if (r.IsHiddenFromStart)
                hiddenNames.Add(r.Name);

            byName.TryAdd(r.Name, r);
        }

        var active = new List<(Routine Routine, DateTime LastDone)>();
        foreach (var routine in byName.Values)
        {
            if (hiddenNames.Contains(routine.Name) || routine.IsHiddenFromStart)
            {
                routine.IsHiddenFromStart = true;
                continue;
            }

            var lastDone = GetRoutineLastDoneDate(routine.Name);
            if (lastDone is null || (DateTime.Today - lastDone.Value.Date).TotalDays > 14)
                continue;

            routine.LastDoneLabel = FitNotesSeedLoader.FormatRelativeLastDone(lastDone.Value, DateTime.Today);
            active.Add((routine, lastDone.Value));
        }

        // Oldest within the last 14 days first, so the routine due next is at index 0.
        return active
            .OrderBy(entry => entry.LastDone.Date)
            .ThenBy(entry => entry.Routine.Name, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry.Routine)
            .ToList();
    }

    public void SetRoutineHiddenFromStart(string routineName, bool isHidden)
    {
        if (string.IsNullOrWhiteSpace(routineName))
            return;

        var updated = false;
        foreach (var r in LibraryRoutines.Concat(SplitRoutines))
        {
            if (r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
            {
                r.IsHiddenFromStart = isHidden;
                updated = true;
            }
        }

        if (RecommendedRoutine.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
        {
            RecommendedRoutine.IsHiddenFromStart = isHidden;
            updated = true;
        }

        if (!updated)
            return;

        PerfLog.RoutineVisibilityChanged(_logger, routineName, isHidden);
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public bool RenameRoutine(string oldName, string newName)
    {
        var oldTrimmed = (oldName ?? string.Empty).Trim();
        var newTrimmed = (newName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(oldTrimmed) || string.IsNullOrWhiteSpace(newTrimmed))
            return false;

        if (oldTrimmed.Equals(newTrimmed, StringComparison.OrdinalIgnoreCase))
            return false;

        var exists = LibraryRoutines.Concat(SplitRoutines)
            .Any(r => r.Name.Equals(newTrimmed, StringComparison.OrdinalIgnoreCase));
        if (exists)
            return false;

        var updated = false;
        foreach (var r in LibraryRoutines.Concat(SplitRoutines))
        {
            if (r.Name.Equals(oldTrimmed, StringComparison.OrdinalIgnoreCase))
            {
                r.Name = newTrimmed;
                updated = true;
            }
        }

        if (RecommendedRoutine.Name.Equals(oldTrimmed, StringComparison.OrdinalIgnoreCase))
        {
            RecommendedRoutine.Name = newTrimmed;
            updated = true;
        }

        if (ActiveRoutineTitle.Equals(oldTrimmed, StringComparison.OrdinalIgnoreCase))
        {
            ActiveRoutineTitle = newTrimmed;
            updated = true;
        }

        if (!updated)
            return false;

        PerfLog.RoutineRenamed(_logger, oldTrimmed, newTrimmed);
        SaveLocal();
        RoutinesChanged?.Invoke();
        return true;
    }

    public void DeleteRoutine(string routineName)
    {
        if (string.IsNullOrWhiteSpace(routineName))
            return;

        var removed = false;
        for (int i = LibraryRoutines.Count - 1; i >= 0; i--)
        {
            if (LibraryRoutines[i].Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
            {
                LibraryRoutines.RemoveAt(i);
                removed = true;
            }
        }

        for (int i = SplitRoutines.Count - 1; i >= 0; i--)
        {
            if (SplitRoutines[i].Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
            {
                SplitRoutines.RemoveAt(i);
                removed = true;
            }
        }

        if (!removed)
            return;

        PerfLog.RoutineDeleted(_logger, routineName);
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public Routine? FindRoutineByName(string routineName)
    {
        if (string.IsNullOrWhiteSpace(routineName))
            return null;

        var routine = LibraryRoutines.FirstOrDefault(r => r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
                      ?? SplitRoutines.FirstOrDefault(r => r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
                      ?? (RecommendedRoutine.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase)
                          ? RecommendedRoutine
                          : null);

        if (routine is not null && routine.ExerciseNames.Count == 0)
        {
            if (BackfillMissingRoutineExercises(routine))
            {
                SaveLocal();
            }
        }

        return routine;
    }

    private bool BackfillAllMissingRoutineExercises()
    {
        var anyUpdated = false;
        var all = LibraryRoutines.Concat(SplitRoutines).ToList();
        if (!string.IsNullOrWhiteSpace(RecommendedRoutine.Name))
            all.Add(RecommendedRoutine);

        foreach (var routine in all)
        {
            if (routine.ExerciseNames.Count == 0 && BackfillMissingRoutineExercises(routine))
                anyUpdated = true;
        }

        return anyUpdated;
    }

    private bool BackfillMissingRoutineExercises(Routine routine)
    {
        if (string.IsNullOrWhiteSpace(routine.Name) || routine.ExerciseNames.Count > 0)
            return false;

        List<string>? candidates = null;

        // 1. Matching copy in SplitRoutines / LibraryRoutines / RecommendedRoutine
        var matching = GetMatchingRoutines(routine.Name);
        var populatedCopy = matching.FirstOrDefault(r => r.ExerciseNames.Count > 0);
        if (populatedCopy is not null)
        {
            candidates = populatedCopy.ExerciseNames.ToList();
        }

        // 2. Seed template for known routine names
        if ((candidates is null || candidates.Count == 0)
            && WorkoutSeedData.CreateExercisesForRoutine(routine.Name) is { Count: > 0 } seeded)
        {
            candidates = seeded.Select(e => e.Name).ToList();
        }

        // 3. Latest matching history entry
        if (candidates is null || candidates.Count == 0)
        {
            var latestHistory = HistoryItems
                .Where(h => h.Title.Equals(routine.Name, StringComparison.OrdinalIgnoreCase) && h.Exercises.Count > 0)
                .OrderByDescending(h => h.Date)
                .FirstOrDefault();

            if (latestHistory is not null)
            {
                candidates = latestHistory.Exercises.Select(e => e.Name).ToList();
            }
        }

        // 4. Active session if it matches this routine
        if ((candidates is null || candidates.Count == 0)
            && ActiveRoutineTitle.Equals(routine.Name, StringComparison.OrdinalIgnoreCase)
            && ActiveExercises.Count > 0)
        {
            candidates = ActiveExercises.Select(e => e.Name).ToList();
        }

        if (candidates is null || candidates.Count == 0)
            return false;

        var updated = false;
        foreach (var target in matching)
        {
            if (target.ExerciseNames.Count == 0)
            {
                target.ExerciseNames = [.. candidates];
                SyncRoutineMetadataFromExercises(target);
                updated = true;
            }
        }

        return updated;
    }

    public void AddExerciseToRoutine(string routineName, string exerciseName)
    {
        if (string.IsNullOrWhiteSpace(routineName) || string.IsNullOrWhiteSpace(exerciseName))
            return;

        var matching = GetMatchingRoutines(routineName);
        if (matching.Count == 0)
            return;

        var updated = false;
        foreach (var routine in matching)
        {
            if (routine.ExerciseNames.Any(n => n.Equals(exerciseName, StringComparison.OrdinalIgnoreCase)))
                continue;

            routine.ExerciseNames.Add(exerciseName);
            SyncRoutineMetadataFromExercises(routine);
            updated = true;
        }

        if (!updated)
            return;

        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void RemoveExerciseFromRoutine(string routineName, string exerciseName)
    {
        if (string.IsNullOrWhiteSpace(routineName) || string.IsNullOrWhiteSpace(exerciseName))
            return;

        var matching = GetMatchingRoutines(routineName);
        if (matching.Count == 0)
            return;

        var updated = false;
        foreach (var routine in matching)
        {
            var removed = routine.ExerciseNames.RemoveAll(n => n.Equals(exerciseName, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                SyncRoutineMetadataFromExercises(routine);
                updated = true;
            }
        }

        if (!updated)
            return;

        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void MoveRoutineExercise(string routineName, int oldIndex, int newIndex)
    {
        if (string.IsNullOrWhiteSpace(routineName) || oldIndex == newIndex)
            return;

        var matching = GetMatchingRoutines(routineName);
        if (matching.Count == 0)
            return;

        var updated = false;
        string movedName = string.Empty;
        foreach (var routine in matching)
        {
            if (oldIndex < 0 || oldIndex >= routine.ExerciseNames.Count
                || newIndex < 0 || newIndex >= routine.ExerciseNames.Count)
            {
                continue;
            }

            var item = routine.ExerciseNames[oldIndex];
            routine.ExerciseNames.RemoveAt(oldIndex);
            routine.ExerciseNames.Insert(newIndex, item);
            movedName = item;
            updated = true;
        }

        if (!updated)
            return;

        PerfLog.ExerciseReordered(_logger, routineName, movedName, oldIndex, newIndex);
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public bool RenameLibraryExercise(string oldName, string newName)
    {
        var oldTrimmed = (oldName ?? string.Empty).Trim();
        var newTrimmed = (newName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(oldTrimmed) || string.IsNullOrWhiteSpace(newTrimmed))
            return false;

        if (oldTrimmed.Equals(newTrimmed, StringComparison.OrdinalIgnoreCase))
            return false;

        var target = LibraryExercises.FirstOrDefault(e => e.Name.Equals(oldTrimmed, StringComparison.OrdinalIgnoreCase));
        if (target is null)
            return false;

        var exists = LibraryExercises.Any(e => e.Name.Equals(newTrimmed, StringComparison.OrdinalIgnoreCase));
        if (exists)
            return false;

        target.Name = newTrimmed;

        var allRoutines = LibraryRoutines.Concat(SplitRoutines);
        if (!string.IsNullOrWhiteSpace(RecommendedRoutine.Name))
            allRoutines = allRoutines.Append(RecommendedRoutine);

        foreach (var routine in allRoutines)
        {
            for (int i = 0; i < routine.ExerciseNames.Count; i++)
            {
                if (routine.ExerciseNames[i].Equals(oldTrimmed, StringComparison.OrdinalIgnoreCase))
                {
                    routine.ExerciseNames[i] = newTrimmed;
                }
            }
        }

        SaveLocal();
        RoutinesChanged?.Invoke();
        return true;
    }

    public void UpdateLibraryExerciseCategory(string exerciseName, string newCategory)
    {
        if (string.IsNullOrWhiteSpace(exerciseName) || string.IsNullOrWhiteSpace(newCategory))
            return;

        var target = LibraryExercises.FirstOrDefault(e => e.Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase));
        if (target is null)
            return;

        var trimmedCat = newCategory.Trim();
        var visuals = FitNotesSeedLoader.GetExerciseVisuals(target.Name, trimmedCat);
        target.Category = trimmedCat;
        target.AccentColorHex = visuals.AccentColorHex;
        target.IconGlyph = visuals.IconGlyph;

        var prText = string.IsNullOrWhiteSpace(target.PrLabel) ? "PR: --" : target.PrLabel;
        target.Subtitle = $"{trimmedCat} • {prText}";

        foreach (var routine in LibraryRoutines.Concat(SplitRoutines))
        {
            if (routine.ExerciseNames.Any(n => n.Equals(exerciseName, StringComparison.OrdinalIgnoreCase)))
            {
                SyncRoutineMetadataFromExercises(routine);
            }
        }

        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void DeleteLibraryExercise(string exerciseName)
    {
        if (string.IsNullOrWhiteSpace(exerciseName))
            return;

        var removed = false;
        for (int i = LibraryExercises.Count - 1; i >= 0; i--)
        {
            if (LibraryExercises[i].Name.Equals(exerciseName, StringComparison.OrdinalIgnoreCase))
            {
                LibraryExercises.RemoveAt(i);
                removed = true;
            }
        }

        if (!removed)
            return;

        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    private List<Routine> GetMatchingRoutines(string routineName)
    {
        var matches = new List<Routine>();
        foreach (var r in LibraryRoutines.Concat(SplitRoutines))
        {
            if (r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
                matches.Add(r);
        }

        if (RecommendedRoutine.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase)
            && !matches.Contains(RecommendedRoutine))
        {
            matches.Add(RecommendedRoutine);
        }

        return matches;
    }

    private void SyncRoutineMetadataFromExercises(Routine routine)
    {
        var count = routine.ExerciseNames.Count;
        routine.ExerciseCount = count;
        routine.Subtitle = count == 1 ? "1 Exercise" : $"{count} Exercises";

        var categories = new List<string>();
        foreach (var name in routine.ExerciseNames)
        {
            var cat = FindCatalogExercise(name)?.Category;
            if (!string.IsNullOrWhiteSpace(cat))
                categories.Add(cat);
        }

        routine.ExerciseCategories = categories
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (categories.Count > 0)
        {
            var visuals = FitNotesSeedLoader.GetMajorityVisuals(categories);
            routine.AccentColorHex = visuals.AccentColorHex;
            routine.IconGlyph = visuals.IconGlyph;
            routine.Category = routine.ExerciseCategories[0];
        }
    }

    private void RefreshRoutineLastDoneLabel(string routineName, string label)
    {
        if (string.IsNullOrWhiteSpace(routineName))
            return;

        foreach (var r in LibraryRoutines.Concat(SplitRoutines))
        {
            if (r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
                r.LastDoneLabel = label;
        }

        if (RecommendedRoutine.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase))
            RecommendedRoutine.LastDoneLabel = label;
    }
}
