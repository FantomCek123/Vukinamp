using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Playlists;

/// <summary>
/// Plejlista: ime i uređen spisak pesama, bez duplikata po <see cref="TrackId"/>.
/// Nepromenljiva je: svaka izmena vraća novu instancu (ili istu, ako nema promene),
/// pa UI i kontroler mogu bezbedno da dele referencu.
/// </summary>
/// <remarks>
/// Pamti i prvobitni redosled (zahtev korisnika: "sort kako su ubačene, da pamti prvo stanje"): dok plejlista nije
/// sortirana, prvobitni redosled je trenutni. Prvo sortiranje (<see cref="Reorder"/>) zapamti redosled pre njega;
/// pesme dodate posle toga idu na kraj prvobitnog redosleda, uklonjene se iz njega brišu, a premeštanje ga ne menja.
/// <see cref="RestoreOriginalOrder"/> ga vraća. Kad se trenutni redosled poklopi sa prvobitnim, plejlista opet nije
/// sortirana.
/// </remarks>
public sealed class Playlist
{
    public const int NotFoundIndex = UniqueTrackList.NotFoundIndex;

    private readonly UniqueTrackList _tracks;

    // Null: trenutni redosled je prvobitni.
    private readonly ImmutableArray<TrackId>? _originalOrder;

    /// <summary>Pravi plejlistu; ponovljene pesme (isti <see cref="TrackId"/>) se odbacuju, ostaje prva.</summary>
    public Playlist(PlaylistId id, string name, IEnumerable<Track> tracks)
        : this(ValidateId(id), NormalizeName(name), new UniqueTrackList(tracks), originalOrder: null)
    {
    }

    // Treći parametar nije kolekcija, pa ga collection expression ([]) nikad ne bira umesto javnog konstruktora.
    private Playlist(PlaylistId id, string name, UniqueTrackList tracks, ImmutableArray<TrackId>? originalOrder)
    {
        Id = id;
        Name = name;
        _tracks = tracks;
        _originalOrder = originalOrder;
    }

    /// <summary>Plejlista je sortirana: prvobitni redosled se razlikuje od trenutnog i može da se vrati.</summary>
    public bool IsSorted => _originalOrder is not null;

    /// <summary>Pesme po redosledu kojim su dodate (pre sortiranja); dok plejlista nije sortirana, isto kao trenutni.</summary>
    public ImmutableArray<TrackId> OriginalOrder => _originalOrder ?? [.. _tracks.Items.Select(track => track.Id)];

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
            : new Playlist(Id, normalized, _tracks, _originalOrder);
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

    /// <summary>
    /// Iste pesme u novom redosledu (sortiranje); vidi <see cref="UniqueTrackList.Reorder"/>. Prvo sortiranje zapamti
    /// redosled pre njega kao prvobitni.
    /// </summary>
    public Playlist Reorder(IReadOnlyList<Track> tracks)
    {
        var reordered = _tracks.Reorder(tracks);
        return ReferenceEquals(reordered, _tracks)
            ? this
            : Create(reordered, _originalOrder ?? OriginalOrder);
    }

    /// <summary>Vraća redosled kojim su pesme dodate (poništava sortiranje); nesortirana plejlista ostaje ista.</summary>
    public Playlist RestoreOriginalOrder()
    {
        if (_originalOrder is not { } original)
        {
            return this;
        }

        var tracks = new List<Track>(_tracks.Count);
        foreach (var id in original)
        {
            if (_tracks.TryGetTrack(id, out var track))
            {
                tracks.Add(track);
            }
        }

        return new Playlist(Id, Name, _tracks.Reorder(tracks), originalOrder: null);
    }

    /// <summary>
    /// Ista plejlista sa zadatim prvobitnim redosledom (učitavanje sačuvane plejliste). Nepoznate pesme se preskaču,
    /// a pesme koje nedostaju idu na kraj, po trenutnom redosledu.
    /// </summary>
    public Playlist WithOriginalOrder(IEnumerable<TrackId> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return Create(_tracks, [.. order]);
    }

    /// <summary>Premešta pesmu tako da posle izmene bude na poziciji <paramref name="toIndex"/>.</summary>
    public Playlist Move(int fromIndex, int toIndex) => With(_tracks.Move(fromIndex, toIndex));

    /// <summary>Menja podatke pesme sa istim Id-jem (npr. metapodatke), na istoj poziciji. Nepoznata pesma se ignoriše.</summary>
    public Playlist UpdateTrack(Track track) => With(_tracks.Update(track));

    /// <summary>Menja podatke više pesama odjednom (metapodaci); nepoznate pesme se ignorišu.</summary>
    public Playlist UpdateRange(IEnumerable<Track> tracks) => With(_tracks.UpdateRange(tracks));

    public Playlist Clear() => With(_tracks.Clear());

    public override string ToString() => Name;

    // Dodavanje, uklanjanje, premeštanje i izmena pesama: prvobitni redosled (ako postoji) prati spisak pesama.
    private Playlist With(UniqueTrackList tracks) =>
        ReferenceEquals(tracks, _tracks) ? this : Create(tracks, _originalOrder);

    // Prvobitni redosled zadržava samo pesme koje su još u plejlisti, nove dodaje na kraj (po trenutnom redosledu),
    // a ako se poklopi sa trenutnim, plejlista više nije sortirana.
    private Playlist Create(UniqueTrackList tracks, ImmutableArray<TrackId>? originalOrder)
    {
        if (originalOrder is not { } original)
        {
            return new Playlist(Id, Name, tracks, originalOrder: null);
        }

        var seen = new HashSet<TrackId>();
        var normalized = ImmutableArray.CreateBuilder<TrackId>(tracks.Count);
        foreach (var id in original)
        {
            if (tracks.Contains(id) && seen.Add(id))
            {
                normalized.Add(id);
            }
        }

        foreach (var track in tracks.Items)
        {
            if (seen.Add(track.Id))
            {
                normalized.Add(track.Id);
            }
        }

        var isCurrent = true;
        for (var i = 0; i < normalized.Count; i++)
        {
            if (normalized[i] != tracks.Items[i].Id)
            {
                isCurrent = false;
                break;
            }
        }

        return new Playlist(Id, Name, tracks, isCurrent ? null : normalized.MoveToImmutable());
    }

    private static PlaylistId ValidateId(PlaylistId id) =>
        id.IsEmpty ? throw new ArgumentException("PlaylistId ne može biti prazan.", nameof(id)) : id;

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
