using System.Text.Json.Serialization;

namespace FitSyntax.Models;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(FitSyntaxBackup))]
internal partial class FitSyntaxJsonContext : JsonSerializerContext
{
}
