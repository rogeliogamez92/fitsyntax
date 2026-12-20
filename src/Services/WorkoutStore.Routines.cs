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
