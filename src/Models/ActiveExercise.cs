using System.Collections.ObjectModel;

namespace FitSyntax.Models;

public class ActiveExercise
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string CategoryLabel { get; set; } = "";
    public string AccentColorHex { get; set; } = "#4ADE80";
    public string IconGlyph { get; set; } = "🏋";
    public string LastDoneLabel { get; set; } = "4d ago";
    public string PrLabel { get; set; } = "PR: 160lb × 8";

    public ObservableCollection<WorkoutSet> Sets { get; set; } = new();
}
