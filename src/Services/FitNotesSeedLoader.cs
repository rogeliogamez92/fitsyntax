using System.Globalization;
using System.Reflection;
using FitSyntax.Resources;

namespace FitSyntax.Services;

internal sealed record SeedSetRow(
    DateTime Date,
    string Exercise,
    string Category,
    double Weight,
    string WeightUnit,
    int Reps,
    int RowOrder);

internal readonly record struct ExerciseVisuals(string AccentColorHex, string IconGlyph);

internal static class FitNotesSeedLoader
{
    public const string EmbeddedResourceName = "FitSyntax.Resources.Seed.fitnotes_seed.csv";
    public static readonly DateTime MinimumSeedDate = new(2026, 7, 1);

    private const double KgToLb = 2.2046226218;

    private static readonly Dictionary<string, string> CategoryAccents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Chest"] = "#FB923C",
        ["Triceps"] = "#F9E2AF",
        ["Back"] = "#2DD4BF",
        ["Biceps"] = "#F9E2AF",
        ["Legs"] = "#4ADE80",
        ["Shoulders"] = "#C084FC",
        ["Kettlebell"] = "#C084FC"
    };

    private static readonly Dictionary<string, string> CategoryIcons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Chest"] = Icons.MuscleChest,
        ["Back"] = Icons.MuscleBack,
        ["Legs"] = Icons.MuscleLegs,
        ["Shoulders"] = Icons.MuscleShoulders,
        ["Biceps"] = Icons.MuscleBiceps,
        ["Triceps"] = Icons.MuscleTriceps,
        ["Arms"] = Icons.MuscleBiceps,
        ["Kettlebell"] = Icons.Kettlebell
    };

    public static IReadOnlyList<SeedSetRow> LoadRows(Stream? stream = null)
    {
        var ownsStream = stream is null;
        stream ??= typeof(FitNotesSeedLoader).GetTypeInfo().Assembly
            .GetManifestResourceStream(EmbeddedResourceName);

        if (stream is null)
            return [];

        try
        {
            using var reader = new StreamReader(stream, leaveOpen: !ownsStream);
            // Skip header
            var header = reader.ReadLine();
            if (header is null)
                return [];

            var rows = new List<SeedSetRow>(550);
            int order = 0;

            while (reader.ReadLine() is { } line)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var fields = SplitCsvLine(line);
                if (fields.Count < 6)
                    continue;

                if (!DateTime.TryParseExact(
                        fields[0].Trim(),
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var date))
                {
                    continue;
                }

                if (date < MinimumSeedDate)
                    continue;

                var exercise = fields[1].Trim();
                var category = fields[2].Trim();
                if (string.IsNullOrEmpty(exercise))
                    continue;

                if (string.IsNullOrEmpty(category))
                    category = "General";

                var weight = double.TryParse(
                    fields[3].Trim(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var parsedWeight)
                    ? parsedWeight
                    : 0;

                var unit = fields[4].Trim();
                if (string.IsNullOrEmpty(unit))
                    unit = "lbs";

                var reps = int.TryParse(
                    fields[5].Trim(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var parsedReps)
                    ? parsedReps
                    : 0;

                rows.Add(new SeedSetRow(date, exercise, category, weight, unit, reps, order++));
            }

            rows.Sort(static (a, b) =>
            {
                var dateCmp = a.Date.CompareTo(b.Date);
                return dateCmp != 0 ? dateCmp : a.RowOrder.CompareTo(b.RowOrder);
            });

            return rows;
        }
        finally
        {
            if (ownsStream)
                stream.Dispose();
        }
    }

    public static ExerciseVisuals GetExerciseVisuals(string exerciseName, string category)
    {
        var accent = CategoryAccents.TryGetValue(category, out var a) ? a : "#89B4FA";

        if (exerciseName.Contains("Kettlebell", StringComparison.OrdinalIgnoreCase)
            || category.Equals("Kettlebell", StringComparison.OrdinalIgnoreCase))
            return new ExerciseVisuals(accent, Icons.Kettlebell);

        if (CategoryIcons.TryGetValue(category, out var icon))
            return new ExerciseVisuals(accent, icon);

        return new ExerciseVisuals(accent, Icons.Dumbbell);
    }

    public static ExerciseVisuals GetMajorityVisuals(IEnumerable<string> categories)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var firstSeen = new List<string>();

        foreach (var category in categories)
        {
            if (string.IsNullOrWhiteSpace(category))
                continue;

            var trimmed = category.Trim();
            if (counts.TryGetValue(trimmed, out var count))
            {
                counts[trimmed] = count + 1;
            }
            else
            {
                counts[trimmed] = 1;
                firstSeen.Add(trimmed);
            }
        }

        if (firstSeen.Count == 0)
            return GetExerciseVisuals(string.Empty, string.Empty);

        var majority = firstSeen[0];
        var bestCount = counts[majority];
        for (int i = 1; i < firstSeen.Count; i++)
        {
            var candidate = firstSeen[i];
            var count = counts[candidate];
            if (count > bestCount)
            {
                majority = candidate;
                bestCount = count;
            }
        }

        return GetExerciseVisuals(string.Empty, majority);
    }

    public static (string Title, string AccentColorHex, string IconGlyph) InferWorkoutHeader(
        IReadOnlyList<string> distinctCategories,
        IEnumerable<string>? exerciseCategories = null)
    {
        bool Has(string name) => distinctCategories.Any(c => c.Equals(name, StringComparison.OrdinalIgnoreCase));

        string title;
        if (Has("Kettlebell"))
            title = "Legs & Kettlebell";
        else if (Has("Legs") && Has("Shoulders") && Has("Back"))
            title = "Legs, Shoulders & Back";
        else if (Has("Legs") && Has("Shoulders"))
            title = "Legs & Shoulders";
        else if (Has("Chest") && Has("Triceps"))
            title = "Chest & Triceps";
        else if (Has("Back") && Has("Biceps"))
            title = "Back & Biceps";
        else if (Has("Legs") && Has("Back"))
            title = "Legs & Back";
        else
            title = distinctCategories.Count > 0 ? string.Join(" & ", distinctCategories) : "Workout";

        var visuals = GetMajorityVisuals(exerciseCategories ?? distinctCategories);
        return (title, visuals.AccentColorHex, visuals.IconGlyph);
    }

    public static double ToWeightLb(double weight, string unit) =>
        unit.Equals("kg", StringComparison.OrdinalIgnoreCase)
            ? Math.Round(weight * KgToLb, 2)
            : weight;

    public static string FormatRelativeLastDone(DateTime date, DateTime today)
    {
        var days = (today.Date - date.Date).Days;
        if (days <= 0)
            return "Today";
        if (days == 1)
            return "1d ago";
        if (days < 30)
            return $"{days}d ago";
        return date.ToString("MMM d", CultureInfo.InvariantCulture);
    }

    public static string FormatWeekGroup(DateTime date, DateTime today)
    {
        var startOfWeek = WorkoutStore.GetWeekStart(today.Date);
        var startOfLastWeek = startOfWeek.AddDays(-7);

        if (date.Date >= startOfWeek)
            return WorkoutStore.FormatWeekGroupLabel("This Week", startOfWeek);
        if (date.Date >= startOfLastWeek)
            return WorkoutStore.FormatWeekGroupLabel("Last Week", startOfLastWeek);

        return date.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    }

    public static string FormatPrevSummary(double weightLb, int reps) =>
        weightLb == 0
            ? $"BW × {reps}"
            : $"{weightLb.ToString("0.##", CultureInfo.InvariantCulture)} × {reps}";

    public static string FormatPrLabel(double weightLb, string unit, int reps)
    {
        var normalizedUnit = unit.Equals("kg", StringComparison.OrdinalIgnoreCase) ? "kg" : "lb";
        return weightLb == 0
            ? $"PR: BW × {reps}"
            : $"PR: {weightLb.ToString("0.##", CultureInfo.InvariantCulture)}{normalizedUnit} × {reps}";
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>(9);
        var inQuotes = false;
        var start = 0;

        for (int i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(UnquoteField(line.AsSpan(start, i - start)));
                start = i + 1;
            }
        }

        result.Add(UnquoteField(line.AsSpan(start)));
        return result;
    }

    private static string UnquoteField(ReadOnlySpan<char> span)
    {
        var trimmed = span.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
            return trimmed[1..^1].ToString().Replace("\"\"", "\"", StringComparison.Ordinal);

        return trimmed.ToString();
    }
}
