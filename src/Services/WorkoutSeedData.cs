using System.Collections.ObjectModel;
using System.Globalization;
using FitSyntax.Models;
using FitSyntax.Resources;

namespace FitSyntax.Services;

internal static class WorkoutSeedData
{
    private sealed record ExerciseTemplate(
        string Name,
        string MuscleGroup,
        double WeightLb,
        int[] SetReps,
        string AccentColorHex,
        string IconGlyph,
        string LastDoneLabel);

    private sealed record RoutineTemplate(
        string Id,
        string Name,
        string Category,
        string AccentColorHex,
        string IconGlyph,
        string LastDoneLabel,
        ExerciseTemplate[] Exercises);

    private sealed record LatestExerciseSnapshot(
        DateTime Date,
        string Category,
        List<SeedSetRow> Sets,
        double PrWeightLb,
        string PrUnit,
        int PrReps);

    private static readonly Lazy<IReadOnlyList<SeedSetRow>> SeedRowsLazy =
        new(() => FitNotesSeedLoader.LoadRows());

    private static readonly Lazy<Dictionary<string, LatestExerciseSnapshot>> LatestByExerciseLazy =
        new(() => BuildExerciseSnapshots(SeedRowsLazy.Value));

    private static readonly RoutineTemplate[] DefaultRoutines =
    [
        new(
            Id: "chest-triceps",
            Name: "Chest & Triceps",
            Category: "Push",
            AccentColorHex: "#FB923C",
            IconGlyph: Icons.SportsGymnastics,
            LastDoneLabel: "Today",
            Exercises:
            [
                new("Chest Press Machine", "Chest", 70, [12, 12, 8, 8], "#FB923C", Icons.Machine, "2d ago"),
                new("Seated Machine Fly", "Chest", 20, [10, 10, 10, 10], "#FB923C", Icons.Machine, "2d ago"),
                new("Incline Dumbbell Bench Press", "Chest", 15, [12, 12, 12, 12], "#FB923C", Icons.Dumbbell, "2d ago"),
                new("V-Bar Push Down", "Triceps", 20, [12, 12, 9, 12], "#F9E2AF", Icons.Machine, "2d ago"),
                new("Dumbbell Kick Back", "Triceps", 5, [12, 12, 12, 12], "#F9E2AF", Icons.Dumbbell, "2d ago")
            ]),
        new(
            Id: "legs-kettlebell",
            Name: "Legs & Kettlebell",
            Category: "Legs",
            AccentColorHex: "#C084FC",
            IconGlyph: Icons.Kettlebell,
            LastDoneLabel: "2d ago",
            Exercises:
            [
                new("Barbell Deadlift", "Legs", 50, [12, 12, 10, 12], "#4ADE80", Icons.Barbell, "2d ago"),
                new("Bulgarian Split Squat", "Legs", 0, [10, 10, 10, 10], "#4ADE80", Icons.Bodyweight, "2d ago"),
                new("Hip Thrust", "Legs", 90, [12, 12, 12, 12], "#4ADE80", Icons.Barbell, "2d ago"),
                new("Kettlebell Swings", "Kettlebell", 30, [20, 20, 20, 20], "#C084FC", Icons.Kettlebell, "2d ago")
            ]),
        new(
            Id: "back-biceps",
            Name: "Back & Biceps",
            Category: "Pull",
            AccentColorHex: "#60A5FA",
            IconGlyph: Icons.Rowing,
            LastDoneLabel: "4d ago",
            Exercises:
            [
                new("Lat Machine", "Back", 70, [12, 12, 12, 12], "#60A5FA", Icons.Machine, "4d ago"),
                new("Rear Delt Machine", "Back", 20, [10, 8, 8, 8], "#60A5FA", Icons.Machine, "4d ago"),
                new("Seated Row Machine", "Back", 70, [10, 9, 8, 5], "#60A5FA", Icons.Rowing, "4d ago"),
                new("Upright Row", "Back", 15, [12, 12, 12, 12], "#60A5FA", Icons.Barbell, "4d ago"),
                new("Cable Curl", "Biceps", 20, [10, 10, 7, 7], "#F9E2AF", Icons.Machine, "4d ago")
            ]),
        new(
            Id: "legs-shoulders-back",
            Name: "Legs, Shoulders & Back",
            Category: "Legs",
            AccentColorHex: "#4ADE80",
            IconGlyph: Icons.Barbell,
            LastDoneLabel: "6d ago",
            Exercises:
            [
                new("Barbell Squat", "Legs", 30, [10, 10, 9, 10], "#4ADE80", Icons.Barbell, "6d ago"),
                new("Shoulder Press Machine", "Shoulders", 80, [12, 12, 12, 12], "#C084FC", Icons.Machine, "6d ago"),
                new("Back Extension", "Back", 0, [10, 10, 10, 10], "#60A5FA", Icons.Bodyweight, "6d ago"),
                new("Lateral Dumbbell Raise", "Shoulders", 10, [12, 12, 12, 12], "#C084FC", Icons.Dumbbell, "6d ago"),
                new("Leg Press", "Legs", 115, [10, 10, 10, 10], "#4ADE80", Icons.Machine, "6d ago")
            ])
    ];

    public static void Populate(WorkoutStore store)
    {
        var today = DateTime.Today;
        var seedRows = SeedRowsLazy.Value;
        var snapshots = LatestByExerciseLazy.Value;

        var primary = DefaultRoutines[0];
        var primaryCategories = GetDistinctExerciseCategories(primary);
        store.RecommendedRoutine = new Routine
        {
            Id = "rec-1",
            Name = primary.Name,
            Subtitle = $"{primary.Exercises.Length} Exercises • 4 Sets Each",
            AccentColorHex = primary.AccentColorHex,
            IconGlyph = primary.IconGlyph,
            LastDoneLabel = GetRoutineLastDoneLabel(primary, snapshots, today),
            Category = primary.Category,
            ExerciseCount = primary.Exercises.Length,
            ExerciseCategories = [.. primaryCategories]
        };

        // Today — Choose Workout (By Split) & Library — Routines
        foreach (var routine in DefaultRoutines)
        {
            var subtitle = $"{routine.Exercises.Length} Exercises";
            var exerciseCategories = GetDistinctExerciseCategories(routine);
            var lastDone = GetRoutineLastDoneLabel(routine, snapshots, today);

            store.SplitRoutines.Add(new Routine
            {
                Id = routine.Id,
                Name = routine.Name,
                Subtitle = subtitle,
                AccentColorHex = routine.AccentColorHex,
                IconGlyph = routine.IconGlyph,
                LastDoneLabel = lastDone,
                Category = routine.Category,
                ExerciseCount = routine.Exercises.Length,
                ExerciseCategories = [.. exerciseCategories]
            });

            store.LibraryRoutines.Add(new Routine
            {
                Id = $"lib-{routine.Id}",
                Name = routine.Name,
                Subtitle = subtitle,
                AccentColorHex = routine.AccentColorHex,
                IconGlyph = routine.IconGlyph,
                LastDoneLabel = lastDone,
                Category = routine.Category,
                ExerciseCount = routine.Exercises.Length,
                ExerciseCategories = [.. exerciseCategories]
            });
        }

        // Today — Choose Workout (By Muscle)
        PopulateMuscleGroups(store, snapshots, today);

        // Live Workout Log — Active Session Exercises (default to first routine)
        store.ActiveRoutineTitle = primary.Name;
        foreach (var ex in CreateExercisesForRoutine(primary.Name)!)
            store.ActiveExercises.Add(ex);

        // History Items — seeded from FitNotes CSV (Date >= 2026-07-01), newest-first for UI display,
        // with each session's exercises & sets in strict chronological CSV order.
        var historyItems = BuildHistoryItems(seedRows, snapshots, today);
        foreach (var item in historyItems)
            store.HistoryItems.Add(item);

        // Library — Exercises (every unique exercise from the July 2026+ CSV, plus any routine fallback)
        var addedExercises = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int idx = 1;

        foreach (var kvp in snapshots.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            var name = kvp.Key;
            var snap = kvp.Value;
            var visuals = FitNotesSeedLoader.GetExerciseVisuals(name, snap.Category);
            var prText = FitNotesSeedLoader.FormatPrLabel(snap.PrWeightLb, snap.PrUnit, snap.PrReps);
            var lastDone = FitNotesSeedLoader.FormatRelativeLastDone(snap.Date, today);

            store.LibraryExercises.Add(new ExerciseCatalogItem
            {
                Id = $"e{idx++}",
                Name = name,
                Subtitle = $"{snap.Category} • {prText.Replace("PR: ", "PR ", StringComparison.Ordinal)}",
                AccentColorHex = visuals.AccentColorHex,
                IconGlyph = visuals.IconGlyph,
                LastDoneLabel = lastDone,
                Category = snap.Category,
                PrLabel = prText
            });

            addedExercises.Add(name);
        }

        foreach (var routine in DefaultRoutines)
        {
            foreach (var ex in routine.Exercises)
            {
                if (!addedExercises.Add(ex.Name))
                    continue;

                var prText = FitNotesSeedLoader.FormatPrLabel(ex.WeightLb, "lbs", ex.SetReps.Max());
                store.LibraryExercises.Add(new ExerciseCatalogItem
                {
                    Id = $"e{idx++}",
                    Name = ex.Name,
                    Subtitle = $"{ex.MuscleGroup} • {prText.Replace("PR: ", "PR ", StringComparison.Ordinal)}",
                    AccentColorHex = ex.AccentColorHex,
                    IconGlyph = ex.IconGlyph,
                    LastDoneLabel = ex.LastDoneLabel,
                    Category = ex.MuscleGroup,
                    PrLabel = prText
                });
            }
        }
    }

    public static List<ActiveExercise>? CreateExercisesForRoutine(string routineName)
    {
        var template = DefaultRoutines.FirstOrDefault(r =>
            r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase));

        if (template is null)
            return null;

        var snapshots = LatestByExerciseLazy.Value;
        var today = DateTime.Today;
        var result = new List<ActiveExercise>(template.Exercises.Length);

        for (int i = 0; i < template.Exercises.Length; i++)
        {
            var ex = template.Exercises[i];
            var sets = new ObservableCollection<WorkoutSet>();
            string lastDone;
            string prLabel;

            if (snapshots.TryGetValue(ex.Name, out var snap) && snap.Sets.Count > 0)
            {
                lastDone = FitNotesSeedLoader.FormatRelativeLastDone(snap.Date, today);
                prLabel = FitNotesSeedLoader.FormatPrLabel(snap.PrWeightLb, snap.PrUnit, snap.PrReps);
                for (int s = 0; s < snap.Sets.Count; s++)
                {
                    var row = snap.Sets[s];
                    var weightLb = FitNotesSeedLoader.ToWeightLb(row.Weight, row.WeightUnit);
                    sets.Add(new WorkoutSet
                    {
                        SetNumber = s + 1,
                        PrevSummary = FitNotesSeedLoader.FormatPrevSummary(weightLb, row.Reps),
                        WeightLb = weightLb,
                        WeightUnit = row.WeightUnit,
                        Reps = row.Reps,
                        State = s == 0 ? SetState.Active : SetState.Upcoming
                    });
                }
            }
            else
            {
                lastDone = ex.LastDoneLabel;
                prLabel = FitNotesSeedLoader.FormatPrLabel(ex.WeightLb, "lbs", ex.SetReps.Max());
                for (int s = 0; s < ex.SetReps.Length; s++)
                {
                    var reps = ex.SetReps[s];
                    sets.Add(new WorkoutSet
                    {
                        SetNumber = s + 1,
                        PrevSummary = FitNotesSeedLoader.FormatPrevSummary(ex.WeightLb, reps),
                        WeightLb = ex.WeightLb,
                        WeightUnit = "lbs",
                        Reps = reps,
                        State = s == 0 ? SetState.Active : SetState.Upcoming
                    });
                }
            }

            result.Add(new ActiveExercise
            {
                Id = $"{template.Id}-ex-{i + 1}",
                Name = ex.Name,
                CategoryLabel = ex.MuscleGroup.ToUpperInvariant(),
                AccentColorHex = ex.AccentColorHex,
                IconGlyph = ex.IconGlyph,
                LastDoneLabel = lastDone,
                PrLabel = prLabel,
                Sets = sets
            });
        }

        return result;
    }

    public static IReadOnlyList<string> GetExerciseCategoriesForRoutine(string routineName)
    {
        var template = DefaultRoutines.FirstOrDefault(r =>
            r.Name.Equals(routineName, StringComparison.OrdinalIgnoreCase));

        return template is null ? [] : GetDistinctExerciseCategories(template);
    }

    private static List<WorkoutHistoryItem> BuildHistoryItems(
        IReadOnlyList<SeedSetRow> seedRows,
        IReadOnlyDictionary<string, LatestExerciseSnapshot> snapshots,
        DateTime today)
    {
        var result = new List<WorkoutHistoryItem>();

        foreach (var dayGroup in seedRows.GroupBy(r => r.Date).OrderByDescending(g => g.Key))
        {
            var date = dayGroup.Key;
            var dayRows = dayGroup.OrderBy(r => r.RowOrder).ToList();
            var distinctCategories = dayRows
                .Select(r => r.Category)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var (title, accentHex, iconGlyph) = FitNotesSeedLoader.InferWorkoutHeader(distinctCategories);
            var exercises = new List<ActiveExercise>();
            var dateKey = date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

            int exOrder = 1;
            foreach (var exGroup in dayRows.GroupBy(r => r.Exercise, StringComparer.OrdinalIgnoreCase))
            {
                var exRows = exGroup.OrderBy(r => r.RowOrder).ToList();
                var first = exRows[0];
                var visuals = FitNotesSeedLoader.GetExerciseVisuals(first.Exercise, first.Category);
                var prLabel = snapshots.TryGetValue(first.Exercise, out var snap)
                    ? FitNotesSeedLoader.FormatPrLabel(snap.PrWeightLb, snap.PrUnit, snap.PrReps)
                    : FitNotesSeedLoader.FormatPrLabel(first.Weight, first.WeightUnit, first.Reps);

                var sets = new ObservableCollection<WorkoutSet>();
                for (int s = 0; s < exRows.Count; s++)
                {
                    var row = exRows[s];
                    var weightLb = FitNotesSeedLoader.ToWeightLb(row.Weight, row.WeightUnit);
                    sets.Add(new WorkoutSet
                    {
                        SetNumber = s + 1,
                        PrevSummary = FitNotesSeedLoader.FormatPrevSummary(weightLb, row.Reps),
                        WeightLb = weightLb,
                        WeightUnit = row.WeightUnit,
                        Reps = row.Reps,
                        State = SetState.Completed
                    });
                }

                exercises.Add(new ActiveExercise
                {
                    Id = $"h-{dateKey}-ex-{exOrder++}",
                    Name = first.Exercise,
                    CategoryLabel = first.Category.ToUpperInvariant(),
                    AccentColorHex = visuals.AccentColorHex,
                    IconGlyph = visuals.IconGlyph,
                    LastDoneLabel = FitNotesSeedLoader.FormatRelativeLastDone(date, today),
                    PrLabel = prLabel,
                    Sets = sets
                });
            }

            var exLabel = exercises.Count == 1 ? "1 Exercise" : $"{exercises.Count} Exercises";
            var setLabel = dayRows.Count == 1 ? "1 Set" : $"{dayRows.Count} Sets";

            result.Add(new WorkoutHistoryItem
            {
                Id = $"h-{dateKey}",
                Date = date,
                DateLabel = date.ToString("ddd, MMM d", CultureInfo.InvariantCulture),
                Title = title,
                Subtitle = $"{exLabel} • {setLabel}",
                AccentColorHex = accentHex,
                IconGlyph = iconGlyph,
                WeekGroup = FitNotesSeedLoader.FormatWeekGroup(date, today),
                Exercises = exercises
            });
        }

        return result;
    }

    private static Dictionary<string, LatestExerciseSnapshot> BuildExerciseSnapshots(
        IReadOnlyList<SeedSetRow> seedRows)
    {
        var result = new Dictionary<string, LatestExerciseSnapshot>(StringComparer.OrdinalIgnoreCase);

        foreach (var exGroup in seedRows.GroupBy(r => r.Exercise, StringComparer.OrdinalIgnoreCase))
        {
            var ordered = exGroup.OrderBy(r => r.Date).ThenBy(r => r.RowOrder).ToList();
            var latestDate = ordered[^1].Date;
            var latestSets = ordered.Where(r => r.Date == latestDate).ToList();
            var category = latestSets[0].Category;

            var best = ordered[0];
            var bestLb = FitNotesSeedLoader.ToWeightLb(best.Weight, best.WeightUnit);
            foreach (var row in ordered)
            {
                var rowLb = FitNotesSeedLoader.ToWeightLb(row.Weight, row.WeightUnit);
                if (rowLb > bestLb || (Math.Abs(rowLb - bestLb) < 0.0001 && row.Reps > best.Reps))
                {
                    best = row;
                    bestLb = rowLb;
                }
            }

            result[latestSets[0].Exercise] = new LatestExerciseSnapshot(
                latestDate,
                category,
                latestSets,
                bestLb,
                best.WeightUnit,
                best.Reps);
        }

        return result;
    }

    private static void PopulateMuscleGroups(
        WorkoutStore store,
        IReadOnlyDictionary<string, LatestExerciseSnapshot> snapshots,
        DateTime today)
    {
        string LastDone(params string[] categories)
        {
            DateTime? latest = null;
            foreach (var snap in snapshots.Values)
            {
                if (categories.Any(c => snap.Category.Equals(c, StringComparison.OrdinalIgnoreCase)))
                {
                    if (latest is null || snap.Date > latest.Value)
                        latest = snap.Date;
                }
            }
            return latest is null ? "--" : FitNotesSeedLoader.FormatRelativeLastDone(latest.Value, today);
        }

        string StatusFor(params string[] categories)
        {
            DateTime? latest = null;
            foreach (var snap in snapshots.Values)
            {
                if (categories.Any(c => snap.Category.Equals(c, StringComparison.OrdinalIgnoreCase)))
                {
                    if (latest is null || snap.Date > latest.Value)
                        latest = snap.Date;
                }
            }
            if (latest is null) return "Ready";
            var days = (today.Date - latest.Value.Date).Days;
            if (days <= 1) return "Active";
            if (days <= 3) return "Recovered";
            return days >= 6 ? "Overdue" : "Ready";
        }

        store.MuscleGroups.Add(new MuscleGroup { Id = "chest", Name = "Chest", Subtitle = "Chest Press Machine, Seated Machine Fly, Incline DB Bench", AccentColorHex = "#FAB387", DaysAgoLabel = LastDone("Chest"), StatusLabel = StatusFor("Chest") });
        store.MuscleGroups.Add(new MuscleGroup { Id = "legs", Name = "Legs", Subtitle = "Barbell Deadlift, Bulgarian Split Squat, Hip Thrust, Squat, Leg Press", AccentColorHex = "#A1DD9C", DaysAgoLabel = LastDone("Legs"), StatusLabel = StatusFor("Legs") });
        store.MuscleGroups.Add(new MuscleGroup { Id = "back", Name = "Back", Subtitle = "Lat Machine, Rear Delt, Seated Row, Upright Row, Back Extension", AccentColorHex = "#89B4FA", DaysAgoLabel = LastDone("Back"), StatusLabel = StatusFor("Back") });
        store.MuscleGroups.Add(new MuscleGroup { Id = "shoulders", Name = "Shoulders", Subtitle = "Shoulder Press Machine, Lateral Dumbbell Raise", AccentColorHex = "#D9B9FF", DaysAgoLabel = LastDone("Shoulders"), StatusLabel = StatusFor("Shoulders") });
        store.MuscleGroups.Add(new MuscleGroup { Id = "arms", Name = "Triceps & Biceps", Subtitle = "V-Bar Push Down, Rope Push Down, Kick Back, Cable Curl, Hammer Curl", AccentColorHex = "#F9E2AF", DaysAgoLabel = LastDone("Triceps", "Biceps"), StatusLabel = StatusFor("Triceps", "Biceps") });
        store.MuscleGroups.Add(new MuscleGroup { Id = "kettlebell", Name = "Kettlebell", Subtitle = "Kettlebell Swings", AccentColorHex = "#C084FC", DaysAgoLabel = LastDone("Kettlebell"), StatusLabel = StatusFor("Kettlebell") });
    }

    private static string GetRoutineLastDoneLabel(
        RoutineTemplate routine,
        IReadOnlyDictionary<string, LatestExerciseSnapshot> snapshots,
        DateTime today)
    {
        DateTime? latest = null;
        foreach (var ex in routine.Exercises)
        {
            if (snapshots.TryGetValue(ex.Name, out var snap))
            {
                if (latest is null || snap.Date > latest.Value)
                    latest = snap.Date;
            }
        }

        return latest is null ? routine.LastDoneLabel : FitNotesSeedLoader.FormatRelativeLastDone(latest.Value, today);
    }

    private static List<string> GetDistinctExerciseCategories(RoutineTemplate routine) =>
        routine.Exercises
            .Select(e => e.MuscleGroup)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
