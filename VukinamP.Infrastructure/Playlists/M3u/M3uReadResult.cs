using VukinamP.Core.Tracks;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>Rezultat čitanja M3U fajla.</summary>
/// <param name="Name">Ime iz #PLAYLIST ili zamensko ime (npr. ime fajla).</param>
/// <param name="Tracks">Pesme redom kako su u fajlu; duplikate odbacuje tek <c>Playlist</c>.</param>
/// <param name="SkippedEntries">Redovi koji nisu prepoznati kao pesma.</param>
public sealed record M3uReadResult(string Name, IReadOnlyList<Track> Tracks, IReadOnlyList<M3uSkippedEntry> SkippedEntries)
{
    /// <summary>
    /// Prvobitni redosled sortirane plejliste (pre sortiranja), kao pozicije u <see cref="Tracks"/>; prazno kad fajl
    /// nema podatke o njemu.
    /// </summary>
    public IReadOnlyList<int> AddedOrder { get; init; } = [];
}
