using System.Globalization;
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
    public partial double WeightLb { get; set; }

    [ObservableProperty]
    public partial string WeightUnit { get; set; }

    [ObservableProperty]
    public partial int Reps { get; set; }

    [ObservableProperty]
    public partial SetState State { get; set; }

    public WorkoutSet()
    {
        PrevSummary = "";
        WeightUnit = "lbs";
    }

    public string WeightDisplay => WeightLb % 1 == 0
        ? ((int)WeightLb).ToString(CultureInfo.InvariantCulture)
        : WeightLb.ToString("0.##", CultureInfo.InvariantCulture);
}
