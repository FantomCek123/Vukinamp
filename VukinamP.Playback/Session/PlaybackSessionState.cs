using System.Collections.Immutable;
using VukinamP.Core.Playlists;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Transitions;

namespace VukinamP.Playback.Session;

/// <summary>
/// Celo stanje sesije koje se pamti između pokretanja: otvorene plejliste, sat tranzicije, Shuffle i Repeat,
/// stanje izbora (queue, istorija, ciklusi, krediti), pozicija u poslednjoj pesmi, glasnoća, balans, Mute i raspored
/// prozora.
/// Nepromenljivo je, pa kontroler može da ga preda drugoj niti (periodično čuvanje) bez zaključavanja.
/// </summary>
/// <remarks>
/// Pesme plejlisti nisu ovde, već u M3U fajlovima (<see cref="SessionPlaylist"/>). Novo zapamćeno stanje
/// (npr. glasnoća, prozor) dodaje se kao novo svojstvo sa podrazumevanom vrednošću, pa stari fajlovi i dalje važe.
/// </remarks>
public sealed record PlaybackSessionState
{
    public const float MinVolume = 0f;
    public const float MaxVolume = 1f;

    /// <summary>Glasnoća pri prvom pokretanju: slajder do kraja (kao engine).</summary>
    public const float DefaultVolume = MaxVolume;

    public const float MinBalance = -1f;
    public const float MaxBalance = 1f;
    public const float DefaultBalance = 0f;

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

    /// <summary>Položaj slajdera glasnoće (0–1).</summary>
    public float Volume
    {
        get;
        init
        {
            ThrowIfOutOfRange(value, MinVolume, MaxVolume);
            field = value;
        }
    } = DefaultVolume;

    /// <summary>Balans (−1 samo levi, 0 sredina, 1 samo desni).</summary>
    public float Balance
    {
        get;
        init
        {
            ThrowIfOutOfRange(value, MinBalance, MaxBalance);
            field = value;
        }
    } = DefaultBalance;

    /// <summary>Zvuk je utišan (Mute); glasnoća ostaje zapamćena i vraća se kad se Mute isključi.</summary>
    public bool Muted { get; init; }

    /// <summary>Raspored prozora (pripada UI-ju; kontroler ga ne menja).</summary>
    public WindowLayout Windows
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = WindowLayout.Default;

    /// <summary>Da li je vrednost konačan broj u opsegu (za tolerantno čitanje sesije).</summary>
    public static bool IsInRange(float value, float minimum, float maximum) =>
        float.IsFinite(value) && value >= minimum && value <= maximum;

    private static void ThrowIfOutOfRange(float value, float minimum, float maximum)
    {
        if (!IsInRange(value, minimum, maximum))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"Vrednost mora biti između {minimum} i {maximum}.");
        }
    }
}
