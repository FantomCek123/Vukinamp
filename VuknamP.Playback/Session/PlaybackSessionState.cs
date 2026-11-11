using System.Collections.Immutable;
using VuknamP.Core.Playlists;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Transitions;

namespace VuknamP.Playback.Session;

/// <summary>
/// Celo stanje sesije koje se pamti između pokretanja: otvorene plejliste, sat tranzicije, Shuffle i Repeat,
/// stanje izbora (queue, istorija, ciklusi, krediti) i pozicija u poslednjoj pesmi.
/// Nepromenljivo je, pa kontroler može da ga preda drugoj niti (periodično čuvanje) bez zaključavanja.
/// </summary>
/// <remarks>
/// Pesme plejlisti nisu ovde, već u M3U fajlovima (<see cref="SessionPlaylist"/>). Novo zapamćeno stanje
/// (npr. glasnoća, prozor) dodaje se kao novo svojstvo sa podrazumevanom vrednošću, pa stari fajlovi i dalje važe.
/// </remarks>
public sealed record PlaybackSessionState
{
    /// <summary>Stanje pri prvom pokretanju: bez plejlisti, tranzicija na početku, sve prazno.</summary>
    public static PlaybackSessionState Initial { get; } = new();

    /// <summary>Otvorene plejliste po redosledu tranzicije; Id-jevi se ne ponavljaju.</summary>
    public ImmutableArray<SessionPlaylist> Playlists
    {
        get;
        init
        {
            if (value.IsDefault)
            {
                throw new ArgumentNullException(nameof(value));
            }

            var seen = new HashSet<PlaylistId>();
            foreach (var playlist in value)
            {
                if (playlist is null)
                {
                    throw new ArgumentException("Spisak plejlisti ne sme da sadrži null.", nameof(value));
                }

                if (!seen.Add(playlist.Id))
                {
                    throw new ArgumentException($"Plejlista {playlist.Id} se ponavlja.", nameof(value));
                }
            }

            field = value;
        }
    } = [];

    public TransitionClockState Transition
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = TransitionClockState.Initial;

    public PlaybackModes Modes { get; init; }

    public TrackSelectionState Selection
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = TrackSelectionState.Empty;

    /// <summary>Pozicija u poslednjoj pesmi (trenutna pesma u istoriji), za nastavak pri pokretanju.</summary>
    public TimeSpan ResumePosition
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    }
}
