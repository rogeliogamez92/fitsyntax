using System.Collections.ObjectModel;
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
        var primary = DefaultRoutines[0];
        var primaryCategories = GetDistinctExerciseCategories(primary);
        store.RecommendedRoutine = new Routine
        {
            Id = "rec-1",
            Name = primary.Name,
            Subtitle = $"{primary.Exercises.Length} Exercises • 4 Sets Each",
            AccentColorHex = primary.AccentColorHex,
            IconGlyph = primary.IconGlyph,
            LastDoneLabel = primary.LastDoneLabel,
            Category = primary.Category,
            ExerciseCount = primary.Exercises.Length,
            ExerciseCategories = [.. primaryCategories]
        };

        // Today — Choose Workout (By Split) & Library — Routines
        foreach (var routine in DefaultRoutines)
        {
            var subtitle = $"{routine.Exercises.Length} Exercises";
            var exerciseCategories = GetDistinctExerciseCategories(routine);
            store.SplitRoutines.Add(new Routine
            {
                Id = routine.Id,
                Name = routine.Name,
                Subtitle = subtitle,
                AccentColorHex = routine.AccentColorHex,
                IconGlyph = routine.IconGlyph,
                LastDoneLabel = routine.LastDoneLabel,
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
                LastDoneLabel = routine.LastDoneLabel,
                Category = routine.Category,
                ExerciseCount = routine.Exercises.Length,
                ExerciseCategories = [.. exerciseCategories]
            });
        }

        // Today — Choose Workout (By Muscle)
        store.MuscleGroups.Add(new MuscleGroup { Id = "chest", Name = "Chest", Subtitle = "Chest Press Machine, Seated Machine Fly, Incline DB Bench", AccentColorHex = "#FAB387", DaysAgoLabel = "Today", StatusLabel = "Active" });
        store.MuscleGroups.Add(new MuscleGroup { Id = "legs", Name = "Legs", Subtitle = "Barbell Deadlift, Bulgarian Split Squat, Hip Thrust, Squat, Leg Press", AccentColorHex = "#A1DD9C", DaysAgoLabel = "2d ago", StatusLabel = "Ready" });
        store.MuscleGroups.Add(new MuscleGroup { Id = "back", Name = "Back", Subtitle = "Lat Machine, Rear Delt, Seated Row, Upright Row, Back Extension", AccentColorHex = "#89B4FA", DaysAgoLabel = "4d ago", StatusLabel = "Ready" });
        store.MuscleGroups.Add(new MuscleGroup { Id = "shoulders", Name = "Shoulders", Subtitle = "Shoulder Press Machine, Lateral Dumbbell Raise", AccentColorHex = "#D9B9FF", DaysAgoLabel = "6d ago", StatusLabel = "Overdue" });
        store.MuscleGroups.Add(new MuscleGroup { Id = "arms", Name = "Triceps & Biceps", Subtitle = "V-Bar Push Down, Dumbbell Kick Back, Cable Curl", AccentColorHex = "#F9E2AF", DaysAgoLabel = "2d ago", StatusLabel = "Recovered" });
        store.MuscleGroups.Add(new MuscleGroup { Id = "kettlebell", Name = "Kettlebell", Subtitle = "Kettlebell Swings", AccentColorHex = "#C084FC", DaysAgoLabel = "2d ago", StatusLabel = "Ready" });

        // Live Workout Log — Active Session Exercises (default to first routine)
        store.ActiveRoutineTitle = primary.Name;
        foreach (var ex in CreateExercisesForRoutine(primary.Name)!)
            store.ActiveExercises.Add(ex);

        // History Items (relative to DateTime.Today)
        var today = DateTime.Today;
        var startOfWeek = WorkoutStore.GetWeekStart(today);
        var startOfLastWeek = startOfWeek.AddDays(-7);
        var thisWeekLabel = WorkoutStore.FormatWeekGroupLabel("This Week", startOfWeek);
        var lastWeekLabel = WorkoutStore.FormatWeekGroupLabel("Last Week", startOfLastWeek);
        var earlierLabel = $"Earlier in {today:MMMM}";

        void AddHist(string id, int daysAgo, RoutineTemplate routine, string duration)
        {
            var d = today.AddDays(-daysAgo);
            var group = d >= startOfWeek ? thisWeekLabel
                      : d >= startOfLastWeek ? lastWeekLabel
                      : earlierLabel;
            store.HistoryItems.Add(new WorkoutHistoryItem
            {
                Id = id,
                Date = d,
                DateLabel = d.ToString("ddd, MMM d"),
                Title = routine.Name,
                Subtitle = $"{routine.Exercises.Length} Exercises • {duration}",
                AccentColorHex = routine.AccentColorHex,
                IconGlyph = routine.IconGlyph,
                WeekGroup = group
            });
        }

        AddHist("h1", 2, DefaultRoutines[1], "42m");
        AddHist("h2", 4, DefaultRoutines[2], "46m");
        AddHist("h3", 6, DefaultRoutines[3], "48m");
        AddHist("h4", 8, DefaultRoutines[0], "44m");

        // Library — Exercises
        int idx = 1;
        foreach (var routine in DefaultRoutines)
        {
            foreach (var ex in routine.Exercises)
            {
                var maxReps = ex.SetReps.Max();
                var prText = FormatPrLabel(ex.WeightLb, maxReps);
                store.LibraryExercises.Add(new ExerciseCatalogItem
                {
                    Id = $"e{idx++}",
                    Name = ex.Name,
                    Subtitle = $"{ex.MuscleGroup} • {prText.Replace("PR: ", "PR ")}",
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

        var result = new List<ActiveExercise>(template.Exercises.Length);
        for (int i = 0; i < template.Exercises.Length; i++)
        {
            var ex = template.Exercises[i];
            var sets = new ObservableCollection<WorkoutSet>();
            for (int s = 0; s < ex.SetReps.Length; s++)
            {
                var reps = ex.SetReps[s];
                sets.Add(new WorkoutSet
                {
                    SetNumber = s + 1,
                    PrevSummary = FormatPrevSummary(ex.WeightLb, reps),
                    WeightLb = ex.WeightLb,
                    Reps = reps,
                    State = s == 0 ? SetState.Active : SetState.Upcoming
                });
            }

            result.Add(new ActiveExercise
            {
                Id = $"{template.Id}-ex-{i + 1}",
                Name = ex.Name,
                CategoryLabel = ex.MuscleGroup.ToUpperInvariant(),
                AccentColorHex = ex.AccentColorHex,
                IconGlyph = ex.IconGlyph,
                LastDoneLabel = ex.LastDoneLabel,
                PrLabel = FormatPrLabel(ex.WeightLb, ex.SetReps.Max()),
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

    private static List<string> GetDistinctExerciseCategories(RoutineTemplate routine) =>
        routine.Exercises
            .Select(e => e.MuscleGroup)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string FormatPrevSummary(double weightLb, int reps) =>
        weightLb == 0 ? $"BW × {reps}" : $"{weightLb:0.##} × {reps}";

    private static string FormatPrLabel(double weightLb, int reps) =>
        weightLb == 0 ? $"PR: BW × {reps}" : $"PR: {weightLb:0.##}lb × {reps}";
}
