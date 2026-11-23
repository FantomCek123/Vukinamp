namespace VukinamP.Infrastructure.Loudness.Json;

/// <summary>Oblik fajla keša glasnoće: <c>{ "version": 1, "entries": [ ... ] }</c>.</summary>
internal sealed record LoudnessCacheDocument
{
    public int Version { get; init; }

    public List<LoudnessEntryDocument>? Entries { get; init; }
}
