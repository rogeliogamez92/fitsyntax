using System.Text.Json.Serialization;

namespace FitSyntax.Models;

public class ExerciseCatalogItem : CatalogItem
{
    public string PrLabel { get; set; } = "";

    [JsonIgnore]
    public override string DisplayPrLabel => string.IsNullOrWhiteSpace(PrLabel) ? "PR: --" : PrLabel;
}
