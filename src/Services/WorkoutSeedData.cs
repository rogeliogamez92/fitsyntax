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

    private static readonly (string Name, string Category)[] DefaultExerciseCatalog =
    [
        ("Back Extension", "Back"),
        ("Barbell Deadlift", "Legs"),
        ("Barbell Squat", "Legs"),
        ("Bulgarian Split Squat", "Legs"),
        ("Cable Curl", "Biceps"),
        ("Chest Press Machine", "Chest"),
        ("Deadlift", "Back"),
        ("Dumbbell Hammer Curl", "Biceps"),
        ("Dumbbell Kick Back", "Triceps"),
        ("Dumbbell Overhead Triceps Extension", "Triceps"),
        ("EZ-Bar Curl", "Biceps"),
        ("Good Morning", "Back"),
        ("Hip Thrust", "Legs"),
        ("Incline Dumbbell Bench Press", "Chest"),
        ("Kettlebell Swings", "Kettlebell"),
        ("Lat Machine", "Back"),
        ("Lateral Dumbbell Raise", "Shoulders"),
        ("Leg Extension Machine", "Legs"),
        ("Leg Extension Single", "Legs"),
        ("Leg Press", "Legs"),
        ("Rear Delt Machine", "Back"),
        ("Rope Push Down", "Triceps"),
        ("Seated Cable Row", "Back"),
        ("Seated Leg Curl Machine", "Legs"),
        ("Seated Machine Fly", "Chest"),
        ("Seated Row Machine", "Back"),
        ("Shoulder Press Machine", "Shoulders"),
        ("Upright Row", "Back"),
        ("V-Bar Push Down", "Triceps")
    ];

    private static readonly RoutineTemplate[] DefaultRoutines =
    [
        new(
            Id: "chest-triceps",
            Name: "Chest & Triceps",
            Category: "Push",
            AccentColorHex: "#FB923C",
            IconGlyph: Icons.SportsGymnastics,
            LastDoneLabel: "--",
            Exercises:
            [
                new("Chest Press Machine", "Chest", 0, [10, 10, 10, 10], "#FB923C", Icons.Machine, "--"),
                new("Seated Machine Fly", "Chest", 0, [10, 10, 10, 10], "#FB923C", Icons.Machine, "--"),
                new("Incline Dumbbell Bench Press", "Chest", 0, [10, 10, 10, 10], "#FB923C", Icons.Dumbbell, "--"),
                new("V-Bar Push Down", "Triceps", 0, [10, 10, 10, 10], "#F9E2AF", Icons.Machine, "--"),
                new("Dumbbell Kick Back", "Triceps", 0, [10, 10, 10, 10], "#F9E2AF", Icons.Dumbbell, "--")
            ]),
        new(
            Id: "legs-kettlebell",
            Name: "Legs & Kettlebell",
            Category: "Legs",
            AccentColorHex: "#C084FC",
            IconGlyph: Icons.Kettlebell,
            LastDoneLabel: "--",
            Exercises:
            [
                new("Barbell Deadlift", "Legs", 0, [10, 10, 10, 10], "#4ADE80", Icons.Barbell, "--"),
                new("Bulgarian Split Squat", "Legs", 0, [10, 10, 10, 10], "#4ADE80", Icons.Bodyweight, "--"),
                new("Hip Thrust", "Legs", 0, [10, 10, 10, 10], "#4ADE80", Icons.Barbell, "--"),
                new("Kettlebell Swings", "Kettlebell", 0, [15, 15, 15, 15], "#C084FC", Icons.Kettlebell, "--")
            ]),
        new(
            Id: "back-biceps",
            Name: "Back & Biceps",
            Category: "Pull",
            AccentColorHex: "#60A5FA",
            IconGlyph: Icons.Rowing,
            LastDoneLabel: "--",
            Exercises:
            [
                new("Lat Machine", "Back", 0, [10, 10, 10, 10], "#60A5FA", Icons.Machine, "--"),
                new("Rear Delt Machine", "Back", 0, [10, 10, 10, 10], "#60A5FA", Icons.Machine, "--"),
                new("Seated Row Machine", "Back", 0, [10, 10, 10, 10], "#60A5FA", Icons.Rowing, "--"),
                new("Upright Row", "Back", 0, [10, 10, 10, 10], "#60A5FA", Icons.Barbell, "--"),
                new("Cable Curl", "Biceps", 0, [10, 10, 10, 10], "#F9E2AF", Icons.Machine, "--")
            ]),
        new(
            Id: "legs-shoulders-back",
            Name: "Legs, Shoulders & Back",
            Category: "Legs",
            AccentColorHex: "#4ADE80",
            IconGlyph: Icons.Barbell,
            LastDoneLabel: "--",
            Exercises:
            [
                new("Barbell Squat", "Legs", 0, [10, 10, 10, 10], "#4ADE80", Icons.Barbell, "--"),
                new("Shoulder Press Machine", "Shoulders", 0, [10, 10, 10, 10], "#C084FC", Icons.Machine, "--"),
                new("Back Extension", "Back", 0, [10, 10, 10, 10], "#60A5FA", Icons.Bodyweight, "--"),
                new("Lateral Dumbbell Raise", "Shoulders", 0, [10, 10, 10, 10], "#C084FC", Icons.Dumbbell, "--"),
                new("Leg Press", "Legs", 0, [10, 10, 10, 10], "#4ADE80", Icons.Machine, "--")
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

        foreach (var (name, category) in DefaultExerciseCatalog)
        {
            if (!addedExercises.Add(name))
                continue;

            var visuals = FitNotesSeedLoader.GetExerciseVisuals(name, category);
            store.LibraryExercises.Add(new ExerciseCatalogItem
            {
                Id = $"e{idx++}",
                Name = name,
                Subtitle = category,
                AccentColorHex = visuals.AccentColorHex,
                IconGlyph = visuals.IconGlyph,
                LastDoneLabel = "--",
                Category = category,
                PrLabel = "--"
            });
        }

        foreach (var routine in DefaultRoutines)
        {
            foreach (var ex in routine.Exercises)
            {
                if (!addedExercises.Add(ex.Name))
                    continue;

                store.LibraryExercises.Add(new ExerciseCatalogItem
                {
                    Id = $"e{idx++}",
                    Name = ex.Name,
                    Subtitle = ex.MuscleGroup,
                    AccentColorHex = ex.AccentColorHex,
                    IconGlyph = ex.IconGlyph,
                    LastDoneLabel = "--",
                    Category = ex.MuscleGroup,
                    PrLabel = "--"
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
                lastDone = "--";
                prLabel = "--";
                for (int s = 0; s < ex.SetReps.Length; s++)
                {
                    var reps = ex.SetReps[s];
                    sets.Add(new WorkoutSet
                    {
                        SetNumber = s + 1,
                        PrevSummary = "--",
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
