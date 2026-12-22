using System.Globalization;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FitSyntax.Models;

public partial class WorkoutSet : ObservableObject
{
    [ObservableProperty]
    public partial int SetNumber { get; set; }

    [ObservableProperty]
    public partial string PrevSummary { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeightDisplay))]
    [NotifyPropertyChangedFor(nameof(SetSummary))]
    public partial double WeightLb { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetSummary))]
    public partial string WeightUnit { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetSummary))]
    public partial int Reps { get; set; }

    [ObservableProperty]
    public partial SetState State { get; set; }

    [ObservableProperty]
    [property: JsonIgnore]
    public partial bool IsPrSet { get; set; }

    public WorkoutSet()
    {
        PrevSummary = "";
        WeightUnit = "lbs";
    }

    public string WeightDisplay => WeightLb % 1 == 0
        ? ((int)WeightLb).ToString(CultureInfo.InvariantCulture)
        : WeightLb.ToString("0.##", CultureInfo.InvariantCulture);

    public string SetSummary => WeightLb == 0
        ? $"BW × {Reps}"
        : $"{WeightDisplay} {(string.Equals(WeightUnit, "kg", StringComparison.OrdinalIgnoreCase) ? "kg" : "lb")} × {Reps}";
}
