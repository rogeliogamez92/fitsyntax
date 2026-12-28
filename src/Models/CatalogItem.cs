using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FitSyntax.Models;

public abstract class CatalogItem : ObservableObject
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string AccentColorHex { get; set; } = "#4ADE80";
    public string IconGlyph { get; set; } = "🏋";
    public string LastDoneLabel { get; set; } = "";
    public string Category { get; set; } = "All";

    [JsonIgnore]
    public virtual string DisplaySubtitle => Subtitle;

    [JsonIgnore]
    public string CategoryUpper => (Category ?? string.Empty).ToUpperInvariant();

    [JsonIgnore]
    public virtual string DisplayPrLabel => string.Empty;

    [JsonIgnore]
    public bool HasPrLabel => !string.IsNullOrWhiteSpace(DisplayPrLabel);

    [JsonIgnore]
    public bool HasNoPrLabel => !HasPrLabel;
}
