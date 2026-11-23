using VukinamP.Core.Tracks;

namespace VukinamP.Core.Importing;

/// <summary>Pesme pronađene u izvorima i izvori koji nisu dali pesme.</summary>
public sealed class TrackImportResult
{
    public TrackImportResult(IEnumerable<Track> tracks, IEnumerable<TrackImportIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(issues);

        Tracks = [.. tracks];
        Issues = [.. issues];

        if (Tracks.Any(track => track is null) || Issues.Any(issue => issue is null))
        {
            throw new ArgumentException("Rezultat uvoza ne sme da sadrži null.");
        }
    }

    public static TrackImportResult Empty { get; } = new([], []);

    /// <summary>Pesme po redosledu izvora.</summary>
    public IReadOnlyList<Track> Tracks { get; }

    /// <summary>Izvori koji nisu dali pesme; prazno kad je sve u redu.</summary>
    public IReadOnlyList<TrackImportIssue> Issues { get; }

    public static TrackImportResult FromTracks(IEnumerable<Track> tracks) => new(tracks, []);

    public static TrackImportResult Failed(string source, TrackImportProblem problem, string? detail = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new TrackImportResult([], [new TrackImportIssue(source, problem, detail)]);
    }
}
