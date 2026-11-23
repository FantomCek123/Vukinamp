using System.Text.Json.Serialization;

namespace VukinamP.Infrastructure.Loudness.Json;

/// <summary>
/// Generisan (source generator) JSON serializer za keš glasnoće: bez refleksije. Fajl nije za ručno menjanje i ima
/// hiljade unosa, pa se piše bez uvlačenja.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = false,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(LoudnessCacheDocument))]
internal sealed partial class LoudnessCacheJsonContext : JsonSerializerContext;
