using System.Collections.Immutable;
using VukinamP.Core.Engine;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Sleep;

namespace VukinamP.Playback.Player;

/// <summary>
/// Poslednje stanje koje je kontroler objavio za druge niti (UI, čuvanje sesije). Nepromenljivo je i menja se samo
/// zamenom reference. Pozicija se čita uživo iz pesme u engine-u, a sat tranzicije se dopunjuje od trenutka objave.
/// </summary>
internal sealed record PublishedState
{
    public required PlayerStatus Status { get; init; }

    public Track? Track { get; init; }

    /// <summary>Pesma u engine-u koja svira ili je pauzirana; iz nje se uživo čita pozicija.</summary>
    public IEngineTrack? EngineTrack { get; init; }

    /// <summary>Pozicija za prikaz kad pesma ne svira (zaustavljeno, učitavanje).</summary>
    public TimeSpan Position { get; init; }

    /// <summary>Pozicija u poslednjoj pesmi iz istorije (za sesiju) kad pesma ne svira.</summary>
    public TimeSpan ResumePosition { get; init; }

    public float Volume { get; init; }

    public float Balance { get; init; }

    public bool Muted { get; init; }

    /// <summary>Da li postoji izmena plejlisti ili queue-a koja može da se vrati (Ctrl+Z).</summary>
    public bool CanUndo { get; init; }

    /// <summary>Uključen sleep timer; null kad nije uključen.</summary>
    public SleepTimerRequest? Sleep { get; init; }

    /// <summary>Monotoni trenutak uključivanja sleep timer-a (<see cref="TimeProvider.GetTimestamp"/>).</summary>
    public long SleepStarted { get; init; }

    public bool SleepFading { get; init; }

    public PlaybackModes Modes { get; init; }

    public required TrackSelectionState Selection { get; init; }

    public required PlaylistSet Playlists { get; init; }

    public required ImmutableArray<SessionPlaylist> PlaylistFiles { get; init; }

    /// <summary>Odbrojano vreme tranzicije u trenutku objave.</summary>
    public TimeSpan ClockElapsed { get; init; }

    /// <summary>Monotoni trenutak objave (<see cref="TimeProvider.GetTimestamp"/>).</summary>
    public long ClockTimestamp { get; init; }

    public bool ClockRunning { get; init; }

    public bool ClockPaused { get; init; }

    /// <summary>Tranzicija uključena (kockica u prozoru plejliste).</summary>
    public bool ClockEnabled { get; init; } = true;

    /// <summary>Plejlista otvorena u prozoru plejliste (posle kraja tranzicije bira sledeću pesmu).</summary>
    public Core.Playlists.PlaylistId? OpenPlaylistId { get; init; }
}
