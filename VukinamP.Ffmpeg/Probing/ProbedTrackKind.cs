namespace VukinamP.Ffmpeg.Probing;

/// <summary>Vrsta zapisa u fajlu (FFprobe <c>codec_type</c>).</summary>
public enum ProbedTrackKind
{
    Other,
    Audio,
    Video,
    Subtitle,
}
