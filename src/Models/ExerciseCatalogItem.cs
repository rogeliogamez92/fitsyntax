using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FitSyntax.Models;

public partial class ExerciseCatalogItem : CatalogItem
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayPrLabel))]
    public partial string PrLabel { get; set; } = "";

    [JsonIgnore]
    public override string DisplayPrLabel => string.IsNullOrWhiteSpace(PrLabel) ? "PR: --" : PrLabel;
}
