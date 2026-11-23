using System.Collections.Immutable;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Session;

namespace VukinamP.Infrastructure.Session;

/// <summary>Rezultat učitavanja plejlisti sesije.</summary>
public sealed record SessionPlaylistLoadResult
{
    public SessionPlaylistLoadResult(PlaylistSet playlists, ImmutableArray<SessionPlaylist> files, IEnumerable<string> issues)
    {
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(issues);
        if (files.IsDefault)
        {
            throw new ArgumentNullException(nameof(files));
        }

        Playlists = playlists;
        Files = files;
        Issues = [.. issues];
    }

    /// <summary>Učitane plejliste, redom iz sesije; izostavljene su one čiji fajl ne može da se pročita.</summary>
    public PlaylistSet Playlists { get; }

    /// <summary>Fajlovi učitanih plejlisti, istim redom.</summary>
    public ImmutableArray<SessionPlaylist> Files { get; }

    /// <summary>Opisi problema za log; prazno kad je sve u redu.</summary>
    public ImmutableArray<string> Issues { get; }
}
