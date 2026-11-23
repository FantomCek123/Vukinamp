using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Sleep;

namespace VukinamP.Playback.Player;

/// <summary>
/// Nepromenljiv snimak plejera za UI (tajmer ~30 Hz): pesma, pozicija, dugmad, queue, plejliste i tranzicija.
/// Pravi se pri svakom čitanju <see cref="IPlayer.Snapshot"/>, pa su pozicija i sat tranzicije uvek sveži.
/// </summary>
public sealed record PlayerSnapshot
{
    public required PlayerStatus Status { get; init; }

    /// <summary>Pesma koja svira, učitava se ili je poslednja puštena (posle zaustavljanja); null ako je nema.</summary>
    public Track? Track { get; init; }

    /// <summary>Pozicija u pesmi; dok se premotava, cilj premotavanja.</summary>
    public TimeSpan Position { get; init; }

    /// <summary>Trajanje iz metapodataka ili od dekodera; null ako nije poznato.</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>
    /// Da li traka pozicije može da premotava: pesma svira ili je pauzirana, ili je zaustavljena a zna se poslednja pesma
    /// (npr. posle pokretanja); tada premotavanje menja poziciju od koje kreće sledeći Play.
    /// </summary>
    public bool CanSeek { get; init; }

    public bool IsSeeking { get; init; }

    /// <summary>
    /// Koliko zvuk na <see cref="Position"/> kasni dok se ne čuje (bafer izlaza); slika videa prati
    /// <c>Position − OutputLatency</c>. Ne menja se dok program radi.
    /// </summary>
    public TimeSpan OutputLatency { get; init; }

    /// <summary>Položaj slajdera glasnoće (0–1).</summary>
    public float Volume { get; init; }

    /// <summary>Balans (−1 do 1).</summary>
    public float Balance { get; init; }

    /// <summary>Zvuk je utišan (Mute); <see cref="Volume"/> je glasnoća koja se vraća.</summary>
    public bool IsMuted { get; init; }

    /// <summary>Da li postoji izmena plejlisti ili queue-a koju Ctrl+Z može da vrati.</summary>
    public bool CanUndo { get; init; }

    /// <summary>Uključen sleep timer; null kad nije uključen.</summary>
    public SleepTimerSnapshot? SleepTimer { get; init; }

    public PlaybackModes Modes { get; init; }

    public required PlayQueue Queue { get; init; }

    public required PlaylistSet Playlists { get; init; }

    public required TransitionSnapshot Transition { get; init; }
}
