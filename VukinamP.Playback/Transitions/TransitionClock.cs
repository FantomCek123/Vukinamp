namespace VukinamP.Playback.Transitions;

/// <summary>
/// Sat tranzicije: broji samo vreme reprodukcije. Stoji kad muzika ne svira (pauza, stop, ugašen program)
/// i kad je tranzicija ručno pauzirana; tada pesme i dalje sviraju, ali se težine plejlisti ne pomeraju.
/// </summary>
/// <remarks>
/// Vreme meri monotonim brojačem iz <see cref="TimeProvider.GetTimestamp"/>, pa promena sistemskog sata ne utiče na
/// tranziciju. Klasa nije thread-safe: koristi je samo nit kontrolera, koja i pravi snimak za UI.
/// Za čuvanje u sesiji služi <see cref="GetState"/>; reprodukcija posle učitavanja stanja uvek kreće kao zaustavljena.
/// </remarks>
public sealed class TransitionClock
{
    private readonly TimeProvider _timeProvider;

    // Vreme odbrojano do poslednjeg zaustavljanja ili izmene sata.
    private TimeSpan _accumulated;

    // Trenutak (monotoni timestamp) od kog sat broji; važi samo dok je IsRunning.
    private long _runningSince;

    private bool _isPlaybackActive;
    private bool _isPaused;
    private bool _isEnabled = true;

    public TransitionClock(TimeProvider timeProvider)
        : this(timeProvider, TransitionClockState.Initial)
    {
    }

    public TransitionClock(TimeProvider timeProvider, TransitionClockState state)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(state);

        _timeProvider = timeProvider;
        _accumulated = state.Elapsed;
        _isPaused = state.IsPaused;
        _isEnabled = state.IsEnabled;
    }

    /// <summary>Odbrojano vreme reprodukcije, uključujući tekući interval ako sat radi.</summary>
    public TimeSpan Elapsed => IsRunning
        ? _accumulated + _timeProvider.GetElapsedTime(_runningSince)
        : _accumulated;

    /// <summary>Ručna pauza tranzicije.</summary>
    public bool IsPaused => _isPaused;

    /// <summary>Da li muzika trenutno svira (javlja kontroler preko <see cref="SetPlaybackActive"/>).</summary>
    public bool IsPlaybackActive => _isPlaybackActive;

    /// <summary>Tranzicija je uključena; isključena ne broji vreme.</summary>
    public bool IsEnabled => _isEnabled;

    /// <summary>Sat broji samo dok muzika svira, a tranzicija je uključena i nije ručno pauzirana.</summary>
    public bool IsRunning => _isPlaybackActive && !_isPaused && _isEnabled;

    /// <summary>Snimak za stanje sesije.</summary>
    public TransitionClockState GetState() => new() { Elapsed = Elapsed, IsPaused = _isPaused, IsEnabled = _isEnabled };

    /// <summary>
    /// Postavlja vreme i pauziranost iz zapamćenog stanja. Da li muzika svira ostaje kako je kontroler poslednji javio.
    /// </summary>
    public void Restore(TransitionClockState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Update(() =>
        {
            _accumulated = state.Elapsed;
            _isPaused = state.IsPaused;
            _isEnabled = state.IsEnabled;
        });
    }

    /// <summary>Uključuje ili isključuje tranziciju; isključena stoji na vremenu na kome je bila.</summary>
    public void SetEnabled(bool isEnabled) => Update(() => _isEnabled = isEnabled);

    /// <summary>Kontroler javlja da je reprodukcija krenula ili stala; ponovljeno isto stanje ništa ne menja.</summary>
    public void SetPlaybackActive(bool isActive) => Update(() => _isPlaybackActive = isActive);

    /// <summary>Ručno pauzira tranziciju; pesme i dalje sviraju.</summary>
    public void Pause() => SetPaused(true);

    /// <summary>Nastavlja ručno pauziranu tranziciju.</summary>
    public void Resume() => SetPaused(false);

    public void SetPaused(bool isPaused) => Update(() => _isPaused = isPaused);

    /// <summary>Vraća tranziciju na početak. Ručna pauza ostaje kakva je bila.</summary>
    public void Reset() => SetElapsed(TimeSpan.Zero);

    /// <summary>
    /// Postavlja tačno vreme tranzicije; ako sat radi, nastavlja da broji od te vrednosti.
    /// Vreme posle trajanja tranzicije je dozvoljeno i znači poslednju plejlistu na 100%.
    /// </summary>
    public void SetElapsed(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        Update(() => _accumulated = elapsed);
    }

    /// <summary>
    /// Postavlja sat na vrh sledeće plejliste (vidi <see cref="TransitionSchedule.GetNextPlaylistPeak"/>).
    /// Vraća <see langword="false"/> i ne menja sat kad je trenutna plejlista poslednja.
    /// </summary>
    public bool SkipToNextPlaylist(TransitionSchedule schedule, int playlistCount)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentOutOfRangeException.ThrowIfNegative(playlistCount);

        var peak = schedule.GetNextPlaylistPeak(Elapsed, playlistCount);
        if (peak is null)
        {
            return false;
        }

        SetElapsed(peak.Value);
        return true;
    }

    /// <summary>
    /// Svaka izmena prvo "zamrzne" odbrojano vreme, pa promeni stanje, pa ako sat radi, kreće novi interval od sada.
    /// Tako se tekući interval nikad ne izgubi niti ne računa dvaput.
    /// </summary>
    private void Update(Action change)
    {
        _accumulated = Elapsed;
        change();

        if (IsRunning)
        {
            _runningSince = _timeProvider.GetTimestamp();
        }
    }
}
