namespace VukinamP.Ffmpeg.Probing;

/// <summary>Jedan zapis fajla kako ga opisuje FFprobe. Polja koja ne važe za vrstu zapisa su nula.</summary>
public sealed record ProbedTrack
{
    /// <summary>Redni broj zapisa u fajlu (za <c>-map 0:n</c>).</summary>
    public int Index { get; init; }

    public ProbedTrackKind Kind { get; init; }

    /// <summary>Kratak naziv kodeka (<c>eac3</c>, <c>hevc</c>, <c>opus</c>); prazno kad nije poznat.</summary>
    public string CodecName { get; init; } = string.Empty;

    public int SampleRate { get; init; }

    public int Channels { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    /// <summary>Slika u sekundi; nula kad fajl to ne kaže.</summary>
    public double FrameRate { get; init; }

    /// <summary>Odnos širine i visine piksela; 1 kad nije poznat.</summary>
    public double SampleAspectRatio { get; init; } = 1;

    /// <summary>Podrazumevani zapis svoje vrste (disposition default).</summary>
    public bool IsDefault { get; init; }

    /// <summary>Slika omota (npr. u MP3 ili MKA), a ne video.</summary>
    public bool IsAttachedPicture { get; init; }

    /// <summary>Jezik zapisa (<c>eng</c>, <c>srp</c>); null kad nije naveden.</summary>
    public string? Language { get; init; }
}
