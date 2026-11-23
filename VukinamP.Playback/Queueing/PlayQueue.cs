using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Playback.Queueing;

/// <summary>
/// Ručno sastavljen red pesama koje idu pre automatskog izbora. Pesma može da bude samo jednom u redu
/// (po <see cref="TrackId"/>), pa komande iz UI-ja (ukloni, premesti) jednoznačno pogađaju pesmu i kad se red
/// u međuvremenu pomeri. Nepromenljiv je i deo je stanja sesije; svaka izmena vraća novu instancu.
/// </summary>
/// <remarks>
/// Red ne zavisi od plejlisti: može da sadrži i pesmu koja nije ni u jednoj plejlisti, a uklanjanje pesme iz
/// plejliste ne uklanja je iz reda. Pesma se računa kao odsvirana tek kad dođe na red (vidi NextTrackSelector).
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Domenski naziv: tip jeste red pesama za puštanje (queue iz specifikacije).")]
public sealed class PlayQueue
{
    public const int NotFoundIndex = UniqueTrackList.NotFoundIndex;

    private readonly UniqueTrackList _tracks;

    /// <summary>Pravi red; ponovljene pesme (isti <see cref="TrackId"/>) se odbacuju, ostaje prva.</summary>
    public PlayQueue(IEnumerable<Track> tracks)
        : this(new UniqueTrackList(tracks))
    {
    }

    private PlayQueue(UniqueTrackList tracks)
    {
        _tracks = tracks;
    }

    public static PlayQueue Empty { get; } = new(UniqueTrackList.Empty);

    /// <summary>Pesme po redu puštanja; prva ide sledeća.</summary>
    public ImmutableArray<Track> Tracks => _tracks.Items;

    public int Count => _tracks.Count;

    public bool IsEmpty => _tracks.IsEmpty;

    /// <summary>Pesma koja ide sledeća; null kad je red prazan.</summary>
    public Track? First => _tracks.IsEmpty ? null : _tracks.Items[0];

    public bool Contains(TrackId trackId) => _tracks.Contains(trackId);

    /// <summary>Pozicija pesme u redu ili <see cref="NotFoundIndex"/>.</summary>
    public int IndexOf(TrackId trackId) => _tracks.IndexOf(trackId);

    /// <summary>Dodaje pesmu na kraj reda; ako je već u redu, ne radi ništa.</summary>
    public PlayQueue Enqueue(Track track) => With(_tracks.Add(track));

    /// <summary>Dodaje pesme na kraj reda; one koje su već u redu se preskaču.</summary>
    public PlayQueue EnqueueRange(IEnumerable<Track> tracks) => With(_tracks.AddRange(tracks));

    /// <summary>Ubacuje pesmu na zadatu poziciju (0 = sledeća); ako je već u redu, ne radi ništa.</summary>
    public PlayQueue Insert(int index, Track track) => With(_tracks.Insert(index, track));

    /// <summary>Uklanja pesmu iz reda; pesma koje nema u redu se ignoriše.</summary>
    public PlayQueue Remove(TrackId trackId) => With(_tracks.Remove(trackId));

    /// <summary>Premešta pesmu tako da posle izmene bude na poziciji <paramref name="toIndex"/>.</summary>
    public PlayQueue Move(int fromIndex, int toIndex) => With(_tracks.Move(fromIndex, toIndex));

    /// <summary>
    /// Premešta više pesama odjednom (međusobni redosled ostaje) ispred pesme koja je bila na poziciji
    /// <paramref name="insertIndex"/>; <see cref="Count"/> znači na kraj reda.
    /// </summary>
    public PlayQueue MoveRange(IEnumerable<TrackId> trackIds, int insertIndex) => With(_tracks.MoveRange(trackIds, insertIndex));

    /// <summary>Uklanja pesmu koja ide sledeća (<see cref="First"/>), kad dođe na red.</summary>
    public PlayQueue RemoveFirst()
    {
        if (_tracks.IsEmpty)
        {
            throw new InvalidOperationException("Red je prazan.");
        }

        return With(_tracks.RemoveAt(0));
    }

    /// <summary>Menja podatke pesama u redu (metapodaci); nepoznate pesme se ignorišu.</summary>
    public PlayQueue UpdateRange(IEnumerable<Track> tracks) => With(_tracks.UpdateRange(tracks));

    public PlayQueue Clear() => With(_tracks.Clear());

    private PlayQueue With(UniqueTrackList tracks)
    {
        if (ReferenceEquals(tracks, _tracks))
        {
            return this;
        }

        return tracks.IsEmpty ? Empty : new PlayQueue(tracks);
    }
}
