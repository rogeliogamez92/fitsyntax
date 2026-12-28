using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FitSyntax.Models;

public partial class ActiveExercise : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string CategoryLabel { get; set; } = "";
    public string AccentColorHex { get; set; } = "#4ADE80";
    public string IconGlyph { get; set; } = "🏋";
    public string LastDoneLabel { get; set; } = "4d ago";

    [ObservableProperty]
    public partial string PrLabel { get; set; } = "PR: 160lb × 8";

    public ObservableCollection<WorkoutSet> Sets { get; set; } = new();

    [ObservableProperty]
    [property: JsonIgnore]
    public partial bool CanMoveUp { get; set; }

    [ObservableProperty]
    [property: JsonIgnore]
    public partial bool CanMoveDown { get; set; }
}
