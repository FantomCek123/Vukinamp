using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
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
    public const int NotFoundIndex = -1;

    private readonly FrozenDictionary<TrackId, int> _indexById;

    /// <summary>Pravi plejlistu; ponovljene pesme (isti <see cref="TrackId"/>) se odbacuju, ostaje prva.</summary>
    public Playlist(PlaylistId id, string name, IEnumerable<Track> tracks)
    {
        Id = ValidateId(id);
        Name = NormalizeName(name);
        Tracks = Deduplicate(tracks);
        _indexById = BuildIndex(Tracks);
    }

    // Namerno ima 4 parametra: sa 3 bi ga collection expression ([]) izabrao umesto javnog konstruktora i preskočio validaciju.
    private Playlist(PlaylistId id, string name, ImmutableArray<Track> uniqueTracks, FrozenDictionary<TrackId, int> indexById)
    {
        Id = id;
        Name = name;
        Tracks = uniqueTracks;
        _indexById = indexById;
    }

    public PlaylistId Id { get; }

    public string Name { get; }

    public ImmutableArray<Track> Tracks { get; }

    public int Count => Tracks.Length;

    public bool IsEmpty => Tracks.IsEmpty;

    /// <summary>Nova prazna plejlista sa novim Id-jem.</summary>
    public static Playlist Create(string name) => new(PlaylistId.New(), name, []);

    public bool Contains(TrackId trackId) => _indexById.ContainsKey(trackId);

    /// <summary>Pozicija pesme ili <see cref="NotFoundIndex"/>.</summary>
    public int IndexOf(TrackId trackId) => _indexById.TryGetValue(trackId, out var index) ? index : NotFoundIndex;

    public bool TryGetTrack(TrackId trackId, [NotNullWhen(true)] out Track? track)
    {
        if (_indexById.TryGetValue(trackId, out var index))
        {
            track = Tracks[index];
            return true;
        }

        track = null;
        return false;
    }

    public Playlist Rename(string name)
    {
        var normalized = NormalizeName(name);

        return string.Equals(normalized, Name, StringComparison.Ordinal)
            ? this
            : new Playlist(Id, normalized, Tracks, _indexById);
    }

    /// <summary>Dodaje pesmu na kraj; ako je već u plejlisti, ne radi ništa.</summary>
    public Playlist Add(Track track) => Insert(Count, track);

    /// <summary>Dodaje pesme na kraj; one koje su već u plejlisti se preskaču.</summary>
    public Playlist AddRange(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var builder = Tracks.ToBuilder();
        var seen = new HashSet<TrackId>(_indexById.Keys);

        foreach (var track in tracks)
        {
            if (track is null)
            {
                throw new ArgumentException("Spisak pesama ne sme da sadrži null.", nameof(tracks));
            }

            if (seen.Add(track.Id))
            {
                builder.Add(track);
            }
        }

        return builder.Count == Count ? this : WithUniqueTracks(builder.ToImmutable());
    }

    /// <summary>Ubacuje pesmu na zadatu poziciju; ako je već u plejlisti, ne radi ništa.</summary>
    public Playlist Insert(int index, Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Count);

        return Contains(track.Id) ? this : WithUniqueTracks(Tracks.Insert(index, track));
    }

    public Playlist Remove(TrackId trackId)
    {
        var index = IndexOf(trackId);

        return index == NotFoundIndex ? this : WithUniqueTracks(Tracks.RemoveAt(index));
    }

    /// <summary>Premešta pesmu tako da posle izmene bude na poziciji <paramref name="toIndex"/>.</summary>
    public Playlist Move(int fromIndex, int toIndex)
    {
        ValidateIndex(fromIndex);
        ValidateIndex(toIndex);

        if (fromIndex == toIndex)
        {
            return this;
        }

        var track = Tracks[fromIndex];
        return WithUniqueTracks(Tracks.RemoveAt(fromIndex).Insert(toIndex, track));
    }

    /// <summary>Menja podatke pesme sa istim Id-jem (npr. metapodatke), na istoj poziciji. Nepoznata pesma se ignoriše.</summary>
    public Playlist UpdateTrack(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        var index = IndexOf(track.Id);
        if (index == NotFoundIndex || Tracks[index] == track)
        {
            return this;
        }

        // Id i pozicija ostaju isti, pa indeks može da se deli.
        return new Playlist(Id, Name, Tracks.SetItem(index, track), _indexById);
    }

    public Playlist Clear() =>
        IsEmpty ? this : new Playlist(Id, Name, ImmutableArray<Track>.Empty, FrozenDictionary<TrackId, int>.Empty);

    public override string ToString() => Name;

    private Playlist WithUniqueTracks(ImmutableArray<Track> uniqueTracks) =>
        new(Id, Name, uniqueTracks, BuildIndex(uniqueTracks));

    private void ValidateIndex(int index, [CallerArgumentExpression(nameof(index))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index, paramName);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count, paramName);
    }

    private static PlaylistId ValidateId(PlaylistId id) =>
        id.IsEmpty ? throw new ArgumentException("PlaylistId ne može biti prazan.", nameof(id)) : id;

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }

    private static ImmutableArray<Track> Deduplicate(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        var seen = new HashSet<TrackId>();
        var builder = ImmutableArray.CreateBuilder<Track>();

        foreach (var track in tracks)
        {
            if (track is null)
            {
                throw new ArgumentException("Spisak pesama ne sme da sadrži null.", nameof(tracks));
            }

            if (seen.Add(track.Id))
            {
                builder.Add(track);
            }
        }

        return builder.ToImmutable();
    }

    private static FrozenDictionary<TrackId, int> BuildIndex(ImmutableArray<Track> uniqueTracks)
    {
        var index = new Dictionary<TrackId, int>(uniqueTracks.Length);

        for (var i = 0; i < uniqueTracks.Length; i++)
        {
            index.Add(uniqueTracks[i].Id, i);
        }

        return index.ToFrozenDictionary();
    }
}
