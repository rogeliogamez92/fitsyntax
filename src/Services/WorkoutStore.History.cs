using System.Collections.ObjectModel;
using FitSyntax.Models;
using FitSyntax.Resources;

namespace FitSyntax.Services;

public partial class WorkoutStore
{
    public WorkoutHistoryItem CreateHistoryWorkout(DateTime date, string routineName)
    {
        var sessionDate = date.Date;
        var today = DateTime.Today;
        var trimmedName = string.IsNullOrWhiteSpace(routineName) ? "Custom Workout" : routineName.Trim();
        var exercises = new List<ActiveExercise>();

        if (!trimmedName.Equals("Custom Empty Workout", StringComparison.OrdinalIgnoreCase))
        {
            var savedRoutine = LibraryRoutines.FirstOrDefault(r =>
                                   r.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase) && r.ExerciseNames.Count > 0)
                               ?? SplitRoutines.FirstOrDefault(r =>
                                   r.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase) && r.ExerciseNames.Count > 0);
            if (savedRoutine is not null)
            {
                foreach (var exName in savedRoutine.ExerciseNames)
                {
                    exercises.Add(BuildCompletedHistoryExercise(exName, savedRoutine.Category));
                }
            }
            else if (WorkoutSeedData.CreateExercisesForRoutine(trimmedName) is { } seedExercises)
            {
                foreach (var ex in seedExercises)
                {
                    exercises.Add(BuildCompletedHistoryExercise(ex.Name, ex.CategoryLabel));
                }
            }
        }
        else
        {
            trimmedName = "Custom Workout";
        }

        var count = exercises.Count;
        var visuals = count > 0
            ? FitNotesSeedLoader.GetMajorityVisuals(exercises.Select(e => e.CategoryLabel))
            : new ExerciseVisuals("#60A5FA", Icons.Dumbbell);

        var item = new WorkoutHistoryItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Date = sessionDate,
            DateLabel = sessionDate.ToString("ddd, MMM d"),
            Title = trimmedName,
            Subtitle = count == 1 ? "1 Exercise" : $"{count} Exercises",
            AccentColorHex = visuals.AccentColorHex,
            IconGlyph = visuals.IconGlyph,
            WeekGroup = FitNotesSeedLoader.FormatWeekGroup(sessionDate, today),
            Exercises = exercises
        };

        InsertHistoryItemSorted(item);
        SaveLocal();
        RoutinesChanged?.Invoke();
        return item;
    }

    public void UpdateHistoryWorkoutMetadata(string historyId, string title, DateTime date)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null)
            return;

        var trimmed = string.IsNullOrWhiteSpace(title) ? item.Title : title.Trim();
        var newDate = date.Date;
        var dateChanged = item.Date.Date != newDate;

        item.Title = trimmed;
        item.Date = newDate;
        item.DateLabel = newDate.ToString("ddd, MMM d");
        item.WeekGroup = FitNotesSeedLoader.FormatWeekGroup(newDate, DateTime.Today);

        if (dateChanged)
        {
            HistoryItems.Remove(item);
            InsertHistoryItemSorted(item);
        }

        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void AddExerciseToHistoryWorkout(string historyId, string name, string category, string accentHex, string iconGlyph = Icons.Dumbbell)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null || string.IsNullOrWhiteSpace(name))
            return;

        var exercise = BuildCompletedHistoryExercise(name, category, accentHex, iconGlyph);
        item.Exercises.Add(exercise);
        RefreshHistoryItemSummary(item);
        RefreshAllPrLabels();
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void RemoveExerciseFromHistoryWorkout(string historyId, ActiveExercise exercise)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null)
            return;

        if (item.Exercises.Remove(exercise))
        {
            RefreshHistoryItemSummary(item);
            SaveLocal();
            RoutinesChanged?.Invoke();
        }
    }

    public void AddSetToHistoryExercise(string historyId, ActiveExercise exercise)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null || !item.Exercises.Contains(exercise))
            return;

        var last = exercise.Sets.LastOrDefault();
        exercise.Sets.Add(new WorkoutSet
        {
            SetNumber = exercise.Sets.Count + 1,
            PrevSummary = last?.PrevSummary ?? "--",
            WeightLb = last?.WeightLb ?? 0,
            WeightUnit = last?.WeightUnit ?? "lb",
            Reps = last?.Reps ?? 8,
            State = SetState.Completed
        });
        SaveLocal();
    }

    public void RemoveSetFromHistoryExercise(string historyId, ActiveExercise exercise, WorkoutSet set)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null || !item.Exercises.Contains(exercise))
            return;

        if (exercise.Sets.Remove(set))
        {
            for (int i = 0; i < exercise.Sets.Count; i++)
            {
                exercise.Sets[i].SetNumber = i + 1;
            }
            SaveLocal();
        }
    }

    public void DeleteHistoryWorkout(string historyId)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null)
            return;

        HistoryItems.Remove(item);
        RefreshAllPrLabels();
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    public void SaveHistoryWorkoutChanges(string historyId)
    {
        var item = HistoryItems.FirstOrDefault(h => h.Id == historyId);
        if (item is null)
            return;

        RefreshHistoryItemSummary(item);
        RefreshAllPrLabels();
        SaveLocal();
        RoutinesChanged?.Invoke();
    }

    private ActiveExercise BuildCompletedHistoryExercise(
        string name,
        string fallbackCategory,
        string? preferredAccent = null,
        string? preferredIcon = null)
    {
        var ex = BuildActiveExercise(name, fallbackCategory, preferredAccent, preferredIcon);
        foreach (var set in ex.Sets)
        {
            set.State = SetState.Completed;
        }
        return ex;
    }

    private static void RefreshHistoryItemSummary(WorkoutHistoryItem item)
    {
        var count = item.Exercises.Count;
        item.Subtitle = count == 1 ? "1 Exercise" : $"{count} Exercises";
        if (count > 0)
        {
            var visuals = FitNotesSeedLoader.GetMajorityVisuals(item.Exercises.Select(e => e.CategoryLabel));
            item.AccentColorHex = visuals.AccentColorHex;
            item.IconGlyph = visuals.IconGlyph;
        }
    }

    private void InsertHistoryItemSorted(WorkoutHistoryItem item)
    {
        var insertIndex = 0;
        while (insertIndex < HistoryItems.Count && HistoryItems[insertIndex].Date.Date > item.Date.Date)
        {
            insertIndex++;
        }

        HistoryItems.Insert(insertIndex, item);
    }
}
