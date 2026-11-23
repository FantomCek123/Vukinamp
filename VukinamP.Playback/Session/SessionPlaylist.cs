using VukinamP.Core.Playlists;

namespace VukinamP.Playback.Session;

/// <summary>
/// Otvorena plejlista u sesiji: njen trajni Id i M3U fajl u kom su pesme. Id se ne čuva u M3U-u,
/// pa ga sesija pamti, da bi ciklusi i krediti posle pokretanja pripali istoj plejlisti.
/// </summary>
public sealed record SessionPlaylist
{
    public SessionPlaylist(PlaylistId id, string filePath)
    {
        if (id.IsEmpty)
        {
            throw new ArgumentException("PlaylistId ne može biti prazan.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!Path.IsPathFullyQualified(filePath))
        {
            throw new ArgumentException($"Putanja plejliste '{filePath}' nije puna.", nameof(filePath));
        }

        Id = id;
        FilePath = filePath;
    }

    public PlaylistId Id { get; }

    /// <summary>Puna putanja M3U fajla.</summary>
    public string FilePath { get; }
}
