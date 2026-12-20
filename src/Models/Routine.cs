using System.Text.Json.Serialization;

namespace FitSyntax.Models;

public class Routine : CatalogItem
{
    public int ExerciseCount { get; set; }
    public List<string> ExerciseCategories { get; set; } = [];
    public List<string> ExerciseNames { get; set; } = [];
    public bool IsHiddenFromStart { get; set; }

    [JsonIgnore]
    public override string DisplaySubtitle =>
        IsHiddenFromStart
            ? (string.IsNullOrWhiteSpace(Subtitle) ? "Hidden" : $"{Subtitle} · Hidden")
            : Subtitle;
}
