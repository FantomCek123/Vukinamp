using System.Text.Json.Serialization;

namespace VukinamP.Infrastructure.Session.Json;

/// <summary>Generisan (source generator) JSON serializer za fajl sesije: bez refleksije, brz start.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SessionDocument))]
internal sealed partial class SessionJsonContext : JsonSerializerContext;
