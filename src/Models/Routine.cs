namespace FitSyntax.Models;

public class Routine : CatalogItem
{
    public int ExerciseCount { get; set; }
    public List<string> ExerciseCategories { get; set; } = [];
    public List<string> ExerciseNames { get; set; } = [];
}
