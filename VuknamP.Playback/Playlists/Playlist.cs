using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using VuknamP.Core.Playlists;
using VuknamP.Core.Tracks;

namespace VuknamP.Playback.Playlists;

/// <summary>
/// Plejlista: ime i uređen spisak pesama, bez duplikata po <see cref="TrackId"/>.
/// Nepromenljiva je: svaka izmena vraća novu instancu (ili istu, ako nema promene),
/// pa UI i kontroler mogu bezbedno da dele referencu.
/// </summary>
public sealed class Playlist
{
    public const int NotFoundIndex = UniqueTrackList.NotFoundIndex;

    private readonly UniqueTrackList _tracks;

    /// <summary>Pravi plejlistu; ponovljene pesme (isti <see cref="TrackId"/>) se odbacuju, ostaje prva.</summary>
    public Playlist(PlaylistId id, string name, IEnumerable<Track> tracks)
        : this(ValidateId(id), NormalizeName(name), new UniqueTrackList(tracks))
    {
    }

    // Treći parametar nije kolekcija, pa ga collection expression ([]) nikad ne bira umesto javnog konstruktora.
    private Playlist(PlaylistId id, string name, UniqueTrackList tracks)
    {
        Id = id;
        Name = name;
        _tracks = tracks;
    }

    public PlaylistId Id { get; }

    public string Name { get; }

    public ImmutableArray<Track> Tracks => _tracks.Items;

    public int Count => _tracks.Count;

    public bool IsEmpty => _tracks.IsEmpty;

    /// <summary>Nova prazna plejlista sa novim Id-jem.</summary>
    public static Playlist Create(string name) => new(PlaylistId.New(), name, []);

    public bool Contains(TrackId trackId) => _tracks.Contains(trackId);

    /// <summary>Pozicija pesme ili <see cref="NotFoundIndex"/>.</summary>
    public int IndexOf(TrackId trackId) => _tracks.IndexOf(trackId);

    public bool TryGetTrack(TrackId trackId, [NotNullWhen(true)] out Track? track) =>
        _tracks.TryGetTrack(trackId, out track);

    public Playlist Rename(string name)
    {
        var normalized = NormalizeName(name);

        return string.Equals(normalized, Name, StringComparison.Ordinal)
            ? this
            : new Playlist(Id, normalized, _tracks);
    }

    /// <summary>Dodaje pesmu na kraj; ako je već u plejlisti, ne radi ništa.</summary>
    public Playlist Add(Track track) => With(_tracks.Add(track));

    /// <summary>Dodaje pesme na kraj; one koje su već u plejlisti se preskaču.</summary>
    public Playlist AddRange(IEnumerable<Track> tracks) => With(_tracks.AddRange(tracks));

    /// <summary>Ubacuje pesmu na zadatu poziciju; ako je već u plejlisti, ne radi ništa.</summary>
    public Playlist Insert(int index, Track track) => With(_tracks.Insert(index, track));

    public Playlist Remove(TrackId trackId) => With(_tracks.Remove(trackId));

    /// <summary>Uklanja sve navedene pesme odjednom; nepoznate se ignorišu.</summary>
    public Playlist RemoveRange(IEnumerable<TrackId> trackIds) => With(_tracks.RemoveRange(trackIds));

    /// <summary>
    /// Premešta više pesama odjednom (međusobni redosled ostaje) ispred pesme koja je bila na poziciji
    /// <paramref name="insertIndex"/>; <see cref="Count"/> znači na kraj.
    /// </summary>
    public Playlist MoveRange(IEnumerable<TrackId> trackIds, int insertIndex) => With(_tracks.MoveRange(trackIds, insertIndex));

    /// <summary>Iste pesme u novom redosledu (sortiranje); vidi <see cref="UniqueTrackList.Reorder"/>.</summary>
    public Playlist Reorder(IReadOnlyList<Track> tracks) => With(_tracks.Reorder(tracks));

    /// <summary>Premešta pesmu tako da posle izmene bude na poziciji <paramref name="toIndex"/>.</summary>
    public Playlist Move(int fromIndex, int toIndex) => With(_tracks.Move(fromIndex, toIndex));

    /// <summary>Menja podatke pesme sa istim Id-jem (npr. metapodatke), na istoj poziciji. Nepoznata pesma se ignoriše.</summary>
    public Playlist UpdateTrack(Track track) => With(_tracks.Update(track));

    /// <summary>Menja podatke više pesama odjednom (metapodaci); nepoznate pesme se ignorišu.</summary>
    public Playlist UpdateRange(IEnumerable<Track> tracks) => With(_tracks.UpdateRange(tracks));

    public Playlist Clear() => With(_tracks.Clear());

    public override string ToString() => Name;

    private Playlist With(UniqueTrackList tracks) =>
        ReferenceEquals(tracks, _tracks) ? this : new Playlist(Id, Name, tracks);

    private static PlaylistId ValidateId(PlaylistId id) =>
        id.IsEmpty ? throw new ArgumentException("PlaylistId ne može biti prazan.", nameof(id)) : id;

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
