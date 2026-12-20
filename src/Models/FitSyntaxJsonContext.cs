using System.Text.Json.Serialization;

namespace FitSyntax.Models;

[JsonSourceGenerationOptions(WriteIndented = false, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(FitSyntaxBackup))]
internal partial class FitSyntaxJsonContext : JsonSerializerContext
{
}
