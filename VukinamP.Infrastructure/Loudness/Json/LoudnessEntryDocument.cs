namespace VukinamP.Infrastructure.Loudness.Json;

/// <summary>Jedan izmeren fajl u JSON-u keša glasnoće.</summary>
internal sealed record LoudnessEntryDocument
{
    /// <summary>Puna putanja fajla.</summary>
    public string? Path { get; init; }

    /// <summary>Veličina fajla u bajtovima.</summary>
    public long Size { get; init; }

    /// <summary>Vreme poslednje izmene fajla (UTC).</summary>
    public DateTime Modified { get; init; }

    /// <summary>Kad je unos poslednji put korišćen.</summary>
    public DateTimeOffset LastUsed { get; init; }

    /// <summary>Integrisana glasnoća u LUFS; null kad ne može da se izmeri (tišina).</summary>
    public double? Loudness { get; init; }

    /// <summary>Najveći uzorak (1 = 0 dBFS).</summary>
    public double Peak { get; init; }
}
