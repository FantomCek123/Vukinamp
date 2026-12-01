namespace VukinamP.Ffmpeg.Probing;

/// <summary>Opis fajla iz FFprobe-a: trajanje i zapisi, i izbor zapisa koji se pušta.</summary>
public sealed record MediaProbe
{
    public MediaProbe(TimeSpan duration, IReadOnlyList<ProbedTrack> streams)
    {
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        Duration = duration;
        Streams = [.. streams];
    }

    /// <summary>Trajanje fajla; nula kad nije poznato.</summary>
    public TimeSpan Duration { get; }

    public IReadOnlyList<ProbedTrack> Streams { get; }

    /// <summary>Zvučni zapis koji se pušta: podrazumevani, inače prvi; null kad fajl nema zvuk.</summary>
    public ProbedTrack? GetAudioTrack() => Pick(ProbedTrackKind.Audio);

    /// <summary>Video zapis koji se prikazuje (bez slika omota): podrazumevani, inače prvi; null kad ga nema.</summary>
    public ProbedTrack? GetVideoTrack() => Pick(ProbedTrackKind.Video);

    private ProbedTrack? Pick(ProbedTrackKind kind)
    {
        ProbedTrack? first = null;
        foreach (var stream in Streams)
        {
            if (stream.Kind != kind || stream.IsAttachedPicture)
            {
                continue;
            }

            if (stream.IsDefault)
            {
                return stream;
            }

            first ??= stream;
        }

        return first;
    }
}
