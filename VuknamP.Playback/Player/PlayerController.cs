using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VuknamP.Core.Engine;
using VuknamP.Core.Loudness;
using VuknamP.Core.Media;
using VuknamP.Core.Playlists;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Failures;
using VuknamP.Playback.History;
using VuknamP.Playback.Normalization;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Queueing;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Settings;
using VuknamP.Playback.Sleep;
using VuknamP.Playback.TrackTransitions;
using VuknamP.Playback.Transitions;

namespace VuknamP.Playback.Player;

/// <summary>
/// Kontroler plejera: jedina implementacija <see cref="IPlayer"/>-a. Spaja izbor pesama, sat tranzicije, queue,
/// istoriju i neuspele pesme sa audio engine-om (<see cref="IPlaybackEngine"/>).
/// </summary>
/// <remarks>
/// <para>
/// Komande idu u <see cref="Channel{T}"/> i izvršavaju se jedna po jedna, pa se sve stanje menja samo na niti
/// kontrolera, bez zaključavanja. Otvaranje pesama (resolver i engine) radi u pozadini, a rezultat se vraća kao nova
/// komanda. Druge niti vide samo objavljeno nepromenljivo stanje (<see cref="Snapshot"/>, <see cref="GetSessionState"/>).
/// </para>
/// <para>
/// Sledeća pesma se bira i otvara unapred, oko <see cref="PreloadLeadTime"/> (plus
/// <see cref="IMediaResolver.PreparationLeadTime"/>, npr. za skidanje sa YouTube-a) pre početka prelaza (kraj
/// trenutne, ili početak crossfade-a), i odmah se zakazuje u engine-u, koji je pušta sam, na tačnom okviru (gapless ili crossfade)
/// i javlja kad je krenula. Stanje izbora se upisuje tek kad pesma krene, pa se izbor napravljen unapred bez
/// posledica odbacuje kad se promeni nešto od čega zavisi (queue, plejliste, Shuffle/Repeat, tranzicija). Ako je
/// prelaz u engine-u već počeo, pesma se preuzima, a promena važi od sledeće. Next pušta tako pripremljenu pesmu
/// odmah, ako je još važeća.
/// </para>
/// <para>
/// Normalizacija glasnoće: dok se pesma otvara, traži se i njena glasnoća (<see cref="ILoudnessProvider"/>). Ako je
/// izmerena ranije (keš), pojačanje važi od prvog uzorka; inače pesma kreće sa 0 dB, a pojačanje se glatko menja kad
/// merenje u pozadini završi. Merenje pesme koja je otišla se prekida. Promena podešavanja normalizacije važi odmah,
/// i za pesmu koja svira.
/// </para>
/// <para>
/// Pesma koja ne može da se pusti se samo preskače (razlog ide u log) i kontroler nastavlja u istom smeru.
/// Posle zadatog broja neuspeha zaredom plejer pauzira i javlja <see cref="PausedAfterFailures"/>.
/// </para>
/// <para>
/// Glasnoća u engine-u je položaj slajdera, puta deo koji ostavlja sleep timer dok utišava zvuk; Mute je nula, a
/// slajder ostaje zapamćen. Sleep timer posle zadatog vremena (sat na zidu) poslednjih nekoliko sekundi spušta
/// glasnoću, pa pauzira; utišan zvuk ostaje utišan do sledećeg puštanja. "Posle ove pesme" ne učitava sledeću
/// unapred, pa pesma svira do svog kraja, a plejer zatim staje. U oba slučaja stiže <see cref="SleepTimerElapsed"/>.
/// </para>
/// </remarks>
public sealed partial class PlayerController : IPlayer, IAsyncDisposable
{
    /// <summary>Koliko pre početka prelaza (kraj trenutne pesme ili početak crossfade-a) se sledeća bira i otvara.</summary>
    public static readonly TimeSpan PreloadLeadTime = TimeSpan.FromSeconds(15);

    /// <summary>Koliko često kontroler proverava da li je vreme za učitavanje sledeće pesme.</summary>
    public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Koliko neizmerena pesma najviše čeka merenje glasnoće pre početka (merenje pesme traje oko 0,5–1,5 s), da ne
    /// krene preglasno; posle roka kreće sa 0 dB i ispravka stiže glatko.
    /// </summary>
    public static readonly TimeSpan LoudnessWaitTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Koliko često se glasnoća spušta dok se zvuk utišava pred istek sleep timer-a.</summary>
    public static readonly TimeSpan SleepFadeStepInterval = TimeSpan.FromMilliseconds(50);

    private const long NoVersion = -1;
    private const string TickCommand = "Tick";
    private const string PreparedCommand = "Prepared";
    private const string PrepareFailedCommand = "PrepareFailed";
    private const string TrackEndedCommand = "TrackEnded";
    private const string TrackStartedCommand = "TrackStarted";
    private const string TrackTransitionChangedCommand = "TrackTransitionChanged";
    private const string LoudnessMeasuredCommand = "LoudnessMeasured";
    private const string NormalizationChangedCommand = "NormalizationChanged";
    private const string SleepTimerStepCommand = "SleepTimerStep";
    private const string FlushCommand = "Flush";
    private const string DisposeCommand = "Dispose";

    private readonly IPlaybackEngine _engine;
    private readonly IMediaResolver _resolver;
    private readonly ILoudnessProvider? _loudness;
    private readonly NextTrackSelector _selector;
    private readonly ISettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _eventContext;
    private readonly ILogger _logger;
    private readonly TimeSpan _outputLatency;
    // Bez SingleReader: samo takav red zna koliko komandi čeka (Reader.Count), što koristi FlushAsync.
    private readonly Channel<PlayerCommand> _commands = Channel.CreateUnbounded<PlayerCommand>();

    private readonly TransitionClock _clock;
    private readonly EditUndoHistory _undo = new();
    private readonly Task _loop;
    private readonly ITimer _tick;

    // Stanje kontrolera: menja se samo na niti kontrolera.
    private PlaylistSet _playlists;
    private ImmutableArray<SessionPlaylist> _playlistFiles;
    private TrackSelectionState _selection;
    private PlaybackModes _modes;
    private TimeSpan _resumePosition;
    private float _volume;

    // Plejlista otvorena u prozoru plejliste: posle kraja tranzicije iz nje dolazi sledeća pesma.
    private PlaylistId? _openPlaylistId;

    // Plejliste čije su pesme poslate na merenje unapred (šalje se ponovo kad se promene).
    private PlaylistSet? _prefetchedPlaylists;

    // Poslednja pesma sa poznatom glasnoćom (izmerena glasnoća i izložilac ispravke): sledeća se izjednačava sa njom.
    private LoudnessReference? _loudnessReference;
    private float _balance;
    private bool _muted;
    private CurrentPlayback? _current;

    // Sleep timer: zahtev, kad je uključen, tajmer utišavanja i deo glasnoće koji je ostao (1 bez utišavanja).
    private SleepTimerRequest? _sleep;
    private long _sleepStarted;
    private ITimer? _sleepTimer;
    private float _sleepGain = 1f;
    private bool _isPaused;
    private StartRequest? _next;
    private long _selectionVersion;
    private long _noNextVersion = NoVersion;
    private bool _playCurrentOnStart;
    private TrackFailureStreak _failures;

    private volatile PublishedState _published;
    private int _isDisposed;

    /// <param name="engine">Audio engine.</param>
    /// <param name="resolver">Pretvara lokaciju pesme u fajl za puštanje.</param>
    /// <param name="selector">Pravila izbora sledeće i prethodne pesme.</param>
    /// <param name="settings">Podešavanja; čitaju se pri svakom korišćenju, pa promena važi odmah.</param>
    /// <param name="timeProvider">Za sat tranzicije i tajmer (u testovima lažni).</param>
    /// <param name="startup">Plejliste i zapamćeno stanje; null je prvo pokretanje.</param>
    /// <param name="eventContext">Gde se dižu događaji (UI nit); null znači na niti kontrolera.</param>
    /// <param name="logger">Log za neuspele pesme i greške komandi.</param>
    /// <param name="loudness">Glasnoća pesama za normalizaciju; null znači bez normalizacije (sve pesme sa 0 dB).</param>
    public PlayerController(
        IPlaybackEngine engine,
        IMediaResolver resolver,
        NextTrackSelector selector,
        ISettings settings,
        TimeProvider timeProvider,
        PlayerStartup? startup = null,
        SynchronizationContext? eventContext = null,
        ILogger<PlayerController>? logger = null,
        ILoudnessProvider? loudness = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(timeProvider);

        startup ??= PlayerStartup.Empty;

        _engine = engine;
        _outputLatency = engine.OutputLatency;
        _resolver = resolver;
        _loudness = loudness;
        _selector = selector;
        _settings = settings;
        _timeProvider = timeProvider;
        _eventContext = eventContext;
        _logger = logger ?? NullLogger<PlayerController>.Instance;

        _playlists = startup.Playlists;
        _playlistFiles = startup.Session.Playlists;
        _selection = startup.Session.Selection.Reconcile(startup.Playlists);
        _modes = startup.Session.Modes;
        _clock = new TransitionClock(timeProvider, startup.Session.Transition);
        _resumePosition = startup.Session.ResumePosition;
        _playCurrentOnStart = true;
        _volume = startup.Session.Volume;
        _balance = startup.Session.Balance;
        _muted = startup.Session.Muted;
        ApplyEngineVolume();
        engine.Balance = _balance;
        _published = BuildPublishedState();

        _engine.CrossfadeDuration = settings.GetTrackTransitionOptions().Overlap;
        _engine.TrackEnded += OnEngineTrackEnded;
        _engine.TrackStarted += OnEngineTrackStarted;
        _settings.Changed += OnSettingsChanged;
        _loop = Task.Run(RunLoopAsync);
        _tick = timeProvider.CreateTimer(_ => TryPost(TickCommand, OnTick), null, TickInterval, TickInterval);
    }

    public event EventHandler? StateChanged;

    public event EventHandler<PausedAfterFailuresEventArgs>? PausedAfterFailures;

    public event EventHandler<SleepTimerElapsedEventArgs>? SleepTimerElapsed;

    public PlayerSnapshot Snapshot
    {
        get
        {
            var state = _published;
            var elapsed = GetClockElapsed(state);
            var schedule = _settings.GetTransitionSchedule();
            var engineTrack = state.EngineTrack;

            return new PlayerSnapshot
            {
                Status = state.Status,
                Track = state.Track,
                Position = engineTrack?.Position ?? state.Position,
                Duration = state.Track?.Duration ?? (engineTrack is { Duration: var duration } && duration > TimeSpan.Zero ? duration : null),
                CanSeek = engineTrack is not null || (state.Status == PlayerStatus.Stopped && state.Track is not null),
                IsSeeking = engineTrack?.IsSeeking ?? false,
                OutputLatency = _outputLatency,
                Volume = state.Volume,
                Balance = state.Balance,
                IsMuted = state.Muted,
                CanUndo = state.CanUndo,
                SleepTimer = GetSleepTimer(state),
                Modes = state.Modes,
                Queue = state.Selection.Queue,
                Playlists = state.Playlists,
                Transition = new TransitionSnapshot(
                    elapsed,
                    schedule.Duration,
                    state.ClockPaused,
                    state.ClockRunning,
                    TransitionWeights.Get(schedule, elapsed, state.Playlists, state.OpenPlaylistId, state.ClockEnabled))
                {
                    IsEnabled = state.ClockEnabled,
                },
            };
        }
    }

    /// <summary>
    /// Stanje za čuvanje sesije (<see cref="PeriodicSessionSaver"/>); bezbedno sa bilo koje niti.
    /// Sat tranzicije i pozicija u pesmi su sveži.
    /// </summary>
    public PlaybackSessionState GetSessionState() => BuildSessionState(_published);

    /// <summary>
    /// Cela sesija za čuvanje (<see cref="PeriodicSessionSaver"/>): plejliste sa pesmama i stanje, iz istog objavljenog
    /// stanja, pa se uvek slažu. Bezbedno sa bilo koje niti.
    /// </summary>
    public SessionSnapshot GetSessionSnapshot()
    {
        var state = _published;
        return new SessionSnapshot(state.Playlists, BuildSessionState(state));
    }

    public void Play() => Post(nameof(Play), PlayCore);

    public void Pause() => Post(nameof(Pause), PauseCore);

    public void PlayPause() => Post(nameof(PlayPause), () =>
    {
        if (_current is not null && !_isPaused)
        {
            PauseCore();
        }
        else
        {
            PlayCore();
        }
    });

    public void Stop() => Post(nameof(Stop), StopCore);

    public void Next() => Post(nameof(Next), NextCore);

    public void Previous() => Post(nameof(Previous), PreviousCore);

    public void Seek(TimeSpan position)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, TimeSpan.Zero);
        Post(nameof(Seek), () => SeekCore(position));
    }

    public void SeekBy(TimeSpan offset) => Post(nameof(SeekBy), () => SeekByCore(offset));

    public void SetVolume(float level)
    {
        ValidateRange(level, 0f, 1f);
        Post(nameof(SetVolume), () =>
        {
            // Pomeranje glasnoće vraća zvuk, kao u Windowsu.
            _volume = level;
            _muted = false;
            ApplyEngineVolume();
            ApplyVolumeToTrackGains();
            Publish();
        });
    }

    public void SetMuted(bool muted) => Post(nameof(SetMuted), () =>
    {
        if (_muted == muted)
        {
            return;
        }

        _muted = muted;
        ApplyEngineVolume();
        Publish();
    });

    public void StartSleepTimer(SleepTimerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Post(nameof(StartSleepTimer), () => StartSleepTimerCore(request));
    }

    public void CancelSleepTimer() => Post(nameof(CancelSleepTimer), () =>
    {
        if (_sleep is null)
        {
            return;
        }

        StopSleepTimer();
        Publish();
    });

    public void SetBalance(float balance)
    {
        ValidateRange(balance, -1f, 1f);
        Post(nameof(SetBalance), () =>
        {
            _engine.Balance = balance;
            _balance = balance;
            Publish();
        });
    }

    public void SetShuffle(bool enabled) => Post(nameof(SetShuffle), () => SetModes(_modes with { Shuffle = enabled }));

    public void SetRepeat(bool enabled) => Post(nameof(SetRepeat), () => SetModes(_modes with { Repeat = enabled }));

    public void PlayTrack(Track track, PlaylistId? fromPlaylist = null)
    {
        ArgumentNullException.ThrowIfNull(track);
        Post(nameof(PlayTrack), () => PlayTrackCore(track, fromPlaylist));
    }

    public void Enqueue(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        PostEdit(nameof(Enqueue), () => ModifyQueue(queue => queue.Enqueue(track)));
    }

    public void PlayNext(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        PostEdit(nameof(PlayNext), () => ModifyQueue(queue => queue.Remove(track.Id).Insert(0, track)));
    }

    public void RemoveFromQueue(TrackId trackId) =>
        PostEdit(nameof(RemoveFromQueue), () => ModifyQueue(queue => queue.Remove(trackId)));

    public void MoveInQueue(int fromIndex, int toIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fromIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(toIndex);
        PostEdit(nameof(MoveInQueue), () => ModifyQueue(queue => queue.Move(fromIndex, toIndex)));
    }

    public void ClearQueue() => PostEdit(nameof(ClearQueue), () => ModifyQueue(queue => queue.Clear()));

    public void MoveTracksInQueue(IReadOnlyList<TrackId> trackIds, int insertIndex)
    {
        ArgumentNullException.ThrowIfNull(trackIds);
        ArgumentOutOfRangeException.ThrowIfNegative(insertIndex);

        var ids = trackIds.ToArray();
        PostEdit(nameof(MoveTracksInQueue), () => ModifyQueue(queue => queue.MoveRange(ids, Math.Min(insertIndex, queue.Count))));
    }

    public void AddTracks(PlaylistId playlistId, IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        Track[] added = [.. tracks];
        if (added.Any(track => track is null))
        {
            throw new ArgumentException("Spisak pesama ne sme da sadrži null.", nameof(tracks));
        }

        // Dodate pesme ne menjaju već napravljen izbor uz shuffle; bez njega se sledeća pesma bira ponovo,
        // jer posle poslednje pesme (uz Repeat) sada dolaze nove umesto ponavljanja spiska.
        PostEdit(nameof(AddTracks), () => EditPlaylist(playlistId, playlist => playlist.AddRange(added), keepShufflePick: true));
    }

    public void RemoveTracks(PlaylistId playlistId, IReadOnlyList<TrackId> trackIds)
    {
        ArgumentNullException.ThrowIfNull(trackIds);

        var ids = trackIds.ToArray();
        PostEdit(nameof(RemoveTracks), () => EditPlaylist(playlistId, playlist => playlist.RemoveRange(ids), keepShufflePick: false));
    }

    public void MoveTracks(PlaylistId playlistId, IReadOnlyList<TrackId> trackIds, int insertIndex)
    {
        ArgumentNullException.ThrowIfNull(trackIds);
        ArgumentOutOfRangeException.ThrowIfNegative(insertIndex);

        var ids = trackIds.ToArray();

        // Promena redosleda ne utiče na shuffle, ali bez shuffle-a sledeća pesma zavisi od redosleda.
        PostEdit(
            nameof(MoveTracks),
            () => EditPlaylist(
                playlistId,
                playlist => playlist.MoveRange(ids, Math.Min(insertIndex, playlist.Count)),
                keepShufflePick: true));
    }

    public void Undo() => Post(nameof(Undo), UndoCore);

    public void SortPlaylist(PlaylistId playlistId, PlaylistSortOrder order)
    {
        if (!Enum.IsDefined(order))
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, "Nepoznat način sortiranja.");
        }

        // Kao premeštanje: redosled ne utiče na shuffle, a bez njega sledeća pesma se bira ponovo po novom redosledu.
        // Jezik se uzima sa niti pozivaoca (UI), ne sa niti kontrolera.
        var culture = CultureInfo.CurrentCulture;
        PostEdit(
            nameof(SortPlaylist),
            () => EditPlaylist(playlistId, playlist => PlaylistSorting.Apply(playlist, order, Random.Shared, culture), keepShufflePick: true));
    }

    public void AddPlaylist(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);
        PostEdit(nameof(AddPlaylist), () => EditPlaylistSet(playlists => playlists.Add(playlist)));
    }

    public void RemovePlaylist(PlaylistId playlistId) =>
        PostEdit(nameof(RemovePlaylist), () => EditPlaylistSet(playlists => playlists.Remove(playlistId)));

    public void RenamePlaylist(PlaylistId playlistId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        PostEdit(
            nameof(RenamePlaylist),
            () => EditPlaylist(playlistId, playlist => playlist.Rename(name), keepShufflePick: true));
    }

    public void MovePlaylist(PlaylistId playlistId, int toIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(toIndex);

        PostEdit(nameof(MovePlaylist), () => EditPlaylistSet(playlists =>
        {
            var index = playlists.IndexOf(playlistId);
            return index == PlaylistSet.NotFoundIndex || playlists.Count == 0
                ? playlists
                : playlists.Move(index, Math.Min(toIndex, playlists.Count - 1));
        }));
    }

    public void UpdateTracks(IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        Track[] updated = [.. tracks];
        if (updated.Any(track => track is null))
        {
            throw new ArgumentException("Spisak pesama ne sme da sadrži null.", nameof(tracks));
        }

        Post(nameof(UpdateTracks), () => UpdateTracksCore(updated));
    }

    public void ClearPlaylist(PlaylistId playlistId) =>
        PostEdit(nameof(ClearPlaylist), () => EditPlaylist(playlistId, playlist => playlist.Clear(), keepShufflePick: false));

    public void ClearAll() => PostEdit(nameof(ClearAll), ClearAllCore);

    public void SetPlaylists(PlaylistSet playlists, IReadOnlyList<SessionPlaylist>? files = null)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        ImmutableArray<SessionPlaylist>? fileArray = null;
        if (files is not null)
        {
            // Ista provera kao u stanju sesije (bez null-a i ponovljenih Id-jeva), ali odmah, na niti pozivaoca.
            fileArray = new PlaybackSessionState { Playlists = [.. files] }.Playlists;
        }

        Post(nameof(SetPlaylists), () => SetPlaylistsCore(playlists, fileArray));
    }

    public void PauseTransition() => Post(nameof(PauseTransition), () =>
    {
        _clock.Pause();
        Publish();
    });

    public void ResumeTransition() => Post(nameof(ResumeTransition), () =>
    {
        _clock.Resume();
        Publish();
    });

    public void ResetTransition() => Post(nameof(ResetTransition), () =>
    {
        _clock.Reset();
        DropPlan();
        ChangeSelectionInputs();
        Publish();
    });

    public void SetTransitionEnabled(bool isEnabled) => Post(nameof(SetTransitionEnabled), () =>
    {
        // Uključivanje posle kraja kreće ispočetka; inače tranzicija nastavlja tamo gde je isključena.
        if (isEnabled && _settings.GetTransitionSchedule().IsComplete(_clock.Elapsed))
        {
            _clock.Reset();
        }
        else if (isEnabled == _clock.IsEnabled)
        {
            return;
        }

        _clock.SetEnabled(isEnabled);
        DropPlan();
        ChangeSelectionInputs();
        Publish();
    });

    public void SetOpenPlaylist(PlaylistId? playlistId) => Post(nameof(SetOpenPlaylist), () =>
    {
        if (_openPlaylistId == playlistId)
        {
            return;
        }

        _openPlaylistId = playlistId;

        // Posle kraja tranzicije otvorena plejlista bira sledeću pesmu, pa pesma učitana unapred iz druge više ne važi.
        if (IsTransitionComplete)
        {
            DropPlan();
            ChangeSelectionInputs();
            Publish();
        }
    });

    public void SkipToNextPlaylist() => Post(nameof(SkipToNextPlaylist), () =>
    {
        if (_clock.SkipToNextPlaylist(_settings.GetTransitionSchedule(), _playlists.Count))
        {
            DropPlan();
            ChangeSelectionInputs();
            Publish();
        }
    });

    public void SetTransitionTime(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        Post(nameof(SetTransitionTime), () =>
        {
            _clock.SetElapsed(elapsed);
            DropPlan();
            ChangeSelectionInputs();
            Publish();
        });
    }

    /// <summary>
    /// Čeka da kontroler obradi sve komande u redu, i one koje su u međuvremenu dodate (npr. završena priprema pesme).
    /// Služi testovima i gašenju; pozadinski posao koji još nije završen ne čeka.
    /// </summary>
    public Task FlushAsync()
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(FlushCommand, () => FlushStep(done));
        return done.Task;
    }

    /// <summary>Zaustavlja red komandi i zatvara pesmu pripremljenu unapred. Engine ostaje vlasniku.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
        {
            return;
        }

        _engine.TrackEnded -= OnEngineTrackEnded;
        _engine.TrackStarted -= OnEngineTrackStarted;
        _settings.Changed -= OnSettingsChanged;
        await _tick.DisposeAsync().ConfigureAwait(false);

        _commands.Writer.TryWrite(new PlayerCommand(DisposeCommand, () =>
        {
            DisposeSleepTimer();
            CancelNext();
            _current?.Loudness.Dispose();
        }));
        _commands.Writer.Complete();
        await _loop.ConfigureAwait(false);
    }

    private static void ValidateRange(float value, float minimum, float maximum, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!float.IsFinite(value) || value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Vrednost mora biti između {minimum} i {maximum}.");
        }
    }

    private static TrackSelectionState? TryChangeQueue(TrackSelectionState? state, Func<PlayQueue, PlayQueue> change)
    {
        if (state is null)
        {
            return null;
        }

        try
        {
            return state with { Queue = change(state.Queue) };
        }
        catch (ArgumentException)
        {
            // Queue pesme koja se upravo otvara je malo drugačiji (prva pesma je već uzeta); indeks ne pogađa, ostaje kakav je.
            return state;
        }
    }

    private async Task RunLoopAsync()
    {
        await foreach (var command in _commands.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                command.Execute();
            }
#pragma warning disable CA1031 // Greška jedne komande ne sme da zaustavi plejer; ide u log.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogCommandFailed(_logger, command.Name, exception);
            }
        }
    }

    private void Post(string name, Action action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _isDisposed) != 0, this);

        // Red je zatvoren samo pri gašenju, pa je neuspeo upis isto što i zatvoren kontroler.
        ObjectDisposedException.ThrowIf(!_commands.Writer.TryWrite(new PlayerCommand(name, action)), this);
    }

    // Izmena plejlisti ili queue-a od korisnika: stanje pre nje se pamti za Ctrl+Z (samo kad se nešto promenilo).
    // Metapodaci i trošenje queue-a dok svira nisu korisnikove izmene i ne idu ovuda.
    private void PostEdit(string name, Action edit) => Post(name, () =>
    {
        var before = new EditUndoState(_playlists, _selection.Queue);
        var couldUndo = _undo.CanUndo;
        edit();
        if (ReferenceEquals(before.Playlists, _playlists) && ReferenceEquals(before.Queue, _selection.Queue))
        {
            return;
        }

        _undo.Record(before, TimeSpan.FromSeconds(_timeProvider.GetTimestamp() / (double)_timeProvider.TimestampFrequency));
        if (!couldUndo)
        {
            Publish();
        }
    });

    // Vraća plejliste i queue na stanje pre poslednje izmene; pesme zadržavaju najnovije metapodatke.
    private void UndoCore()
    {
        if (!_undo.TryUndo(out var state) || state is null)
        {
            return;
        }

        Track[] latest = [.. _playlists.Playlists.SelectMany(playlist => playlist.Tracks), .. _selection.Queue.Tracks];
        var playlists = new PlaylistSet(state.Playlists.Playlists.Select(playlist => playlist.UpdateRange(latest)));
        var queue = state.Queue.UpdateRange(latest);

        SetPlaylistsCore(playlists, files: null);
        ModifyQueue(_ => queue);
        Publish();
    }

    // Za poruke iz pozadine i tajmera: posle zatvaranja se tiho odbacuju.
    private bool TryPost(string name, Action action) =>
        Volatile.Read(ref _isDisposed) == 0 && _commands.Writer.TryWrite(new PlayerCommand(name, action));

    private void FlushStep(TaskCompletionSource done)
    {
        if (_commands.Reader.Count == 0 || !TryPost(FlushCommand, () => FlushStep(done)))
        {
            done.TrySetResult();
        }
    }

    private void OnEngineTrackEnded(object? sender, EngineTrackEndedEventArgs e) =>
        TryPost(TrackEndedCommand, () => OnTrackEnded(e.Track, e.Error));

    private void OnEngineTrackStarted(object? sender, EngineTrackStartedEventArgs e) =>
        TryPost(TrackStartedCommand, () => OnTrackStarted(e.Track));

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (e.Affects(TrackTransitionModeSetting.Instance) || e.Affects(CrossfadeDurationSetting.Instance))
        {
            TryPost(TrackTransitionChangedCommand, () => _engine.CrossfadeDuration = _settings.GetTrackTransitionOptions().Overlap);
        }

        if (e.Affects(NormalizationEnabledSetting.Instance)
            || e.Affects(NormalizationModeSetting.Instance)
            || e.Affects(NormalizationTargetSetting.Instance)
            || e.Affects(NormalizationMaxBoostSetting.Instance))
        {
            TryPost(NormalizationChangedCommand, ApplyTrackGains);
        }
    }

    private void PlayCore()
    {
        if (_current is not null)
        {
            if (_isPaused)
            {
                RestoreSleepGain();
                _engine.Resume();
                _isPaused = false;
                _clock.SetPlaybackActive(true);
                Publish();
            }

            return;
        }

        if (_next is { PlayWhenReady: true })
        {
            return;
        }

        CancelNext();

        if (_playCurrentOnStart && _selection.History.Current is { } last)
        {
            // Poslednja pesma (pri pokretanju ili posle Stop): ista pesma, bez promene stanja izbora.
            BeginStart(RepeatRequest(last, _resumePosition));
        }
        else
        {
            var selection = SelectNext(_selection);
            if (!selection.HasTrack)
            {
                // Sve je odsvirano (bez Repeat-a plejer je stao): Play kreće nov prolaz, uz shuffle sa novim redosledom.
                selection = SelectNext(_selection with { Cycles = _selection.Cycles.RestartAll() });
            }

            if (selection.HasTrack)
            {
                BeginStart(CreateRequest(selection, StartDirection.Forward, playWhenReady: true));
            }
            else if (_selection.History.Current is { } fallback)
            {
                BeginStart(RepeatRequest(fallback, TimeSpan.Zero));
            }
        }

        Publish();
    }

    private void ClearAllCore()
    {
        CancelNext();
        _engine.Stop();
        ReplaceCurrent(null);
        _isPaused = false;
        _resumePosition = TimeSpan.Zero;
        _playCurrentOnStart = false;
        _clock.SetPlaybackActive(false);

        ApplyPlaylists(new PlaylistSet(_playlists.Playlists.Select(playlist => playlist.Clear())));

        // Bez istorije nema ni "poslednje pesme" za prikaz, ni Prev ka obrisanim pesmama.
        _selection = _selection with { Queue = PlayQueue.Empty, History = PlaybackHistory.Empty, Planned = null };
        ChangeSelectionInputs();
        Publish();
    }

    private void PauseCore()
    {
        if (_current is null || _isPaused)
        {
            return;
        }

        _engine.Pause();
        _isPaused = true;
        _clock.SetPlaybackActive(false);
        Publish();
    }

    private void StopCore()
    {
        CancelNext();
        _engine.Stop();
        ReplaceCurrent(null);
        _isPaused = false;
        _resumePosition = TimeSpan.Zero;
        _playCurrentOnStart = true;
        _clock.SetPlaybackActive(false);
        Publish();
    }

    private void NextCore()
    {
        if (TryUsePreload())
        {
            Publish();
            return;
        }

        var basis = CancelNext();
        var selection = SelectNext(basis);
        if (selection.HasTrack)
        {
            BeginStart(CreateRequest(selection, StartDirection.Forward, playWhenReady: true));
        }

        // Bez sledeće pesme (kraj spiska bez Repeat-a) trenutna svira dalje.
        Publish();
    }

    private void PreviousCore()
    {
        var basis = CancelNext();
        var selection = NextTrackSelector.SelectPrevious(basis);

        if (selection.HasTrack)
        {
            BeginStart(CreateRequest(selection, StartDirection.Back, playWhenReady: true));
        }
        else if (_current is not null)
        {
            // Pre trenutne nema ničega: trenutna ispočetka.
            SeekCore(TimeSpan.Zero);
        }

        Publish();
    }

    private void PlayTrackCore(Track track, PlaylistId? fromPlaylist)
    {
        var basis = CancelNext();
        var selection = NextTrackSelector.SelectTrack(_playlists, basis, track, fromPlaylist);
        BeginStart(CreateRequest(selection, StartDirection.Forward, playWhenReady: true));
        Publish();
    }

    private void SeekCore(TimeSpan position)
    {
        if (_current is null)
        {
            _resumePosition = position;
            Publish();
            return;
        }

        _ = SeekInBackgroundAsync(position);
    }

    private void SeekByCore(TimeSpan offset)
    {
        if (_current is not { } current)
        {
            SeekCore(Max(TimeSpan.Zero, _resumePosition + offset));
            return;
        }

        var duration = current.Track.Duration ?? current.EngineTrack.Duration;
        var target = Max(TimeSpan.Zero, current.EngineTrack.Position + offset);
        if (duration > TimeSpan.Zero && target > duration)
        {
            target = duration;
        }

        SeekCore(target);
    }

    private async Task SeekInBackgroundAsync(TimeSpan position)
    {
        try
        {
            await _engine.SeekAsync(position).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Neuspeo seek (fajl nestao) ne sme da obori plejer: stara pozicija svira dalje, greška ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogSeekFailed(_logger, position, exception);
        }
    }

    private void SetModes(PlaybackModes modes)
    {
        if (modes == _modes)
        {
            return;
        }

        _modes = modes;
        DropPlan();
        ChangeSelectionInputs();
        Publish();
    }

    private void ModifyQueue(Func<PlayQueue, PlayQueue> change)
    {
        var queue = change(_selection.Queue);
        if (ReferenceEquals(queue, _selection.Queue))
        {
            return;
        }

        // Prva pesma u queue-u: pamti se sledeći automatski izbor (već učitan unapred ili bi sada došao), da se posle
        // queue-a nastavi baš njime, a ne novim nasumičnim izborom.
        if (_selection.Queue.IsEmpty && !queue.IsEmpty)
        {
            PlanNextAutoTrack();
        }

        _selection = _selection with { Queue = queue };

        // Pesma koja se upravo otvara upisaće svoje stanje kad krene; i u njemu queue mora biti izmenjen. Isto važi za
        // zakazanu pesmu čiji je prelaz u engine-u možda već počeo (tada se preuzima umesto da se odbaci).
        if (_next is { } pending)
        {
            pending.CommitState = TryChangeQueue(pending.CommitState, change);
            pending.FailureState = TryChangeQueue(pending.FailureState, change);
        }

        ChangeSelectionInputs();
        Publish();
    }

    private void SetPlaylistsCore(PlaylistSet playlists, ImmutableArray<SessionPlaylist>? files)
    {
        ApplyPlaylists(playlists);

        _playlistFiles = files ??
            [.. _playlistFiles.Where(file => playlists.Contains(file.Id)).OrderBy(file => playlists.IndexOf(file.Id))];

        ChangeSelectionInputs();
        Publish();
    }

    // Metapodaci ne utiču na izbor: pesma pripremljena unapred ostaje, a menjaju se samo prikazani podaci.
    private void UpdateTracksCore(Track[] tracks)
    {
        var playlists = new PlaylistSet(_playlists.Playlists.Select(playlist => playlist.UpdateRange(tracks)));
        var queueChanged = !ReferenceEquals(_selection.Queue.UpdateRange(tracks), _selection.Queue);
        var playlistsChanged = playlists.Playlists.Where((playlist, index) => !ReferenceEquals(playlist, _playlists[index])).Any();
        if (!playlistsChanged && !queueChanged)
        {
            return;
        }

        if (playlistsChanged)
        {
            ApplyPlaylists(playlists);
        }

        if (queueChanged)
        {
            PlayQueue Change(PlayQueue queue) => queue.UpdateRange(tracks);
            _selection = _selection with { Queue = Change(_selection.Queue) };
            if (_next is { } pending)
            {
                pending.CommitState = TryChangeQueue(pending.CommitState, Change);
                pending.FailureState = TryChangeQueue(pending.FailureState, Change);
            }
        }

        Publish();
    }

    // Izmena skupa (dodata, uklonjena, premeštena plejlista): ide na niti kontrolera, pa uvek važi nad pravim stanjem.
    private void EditPlaylistSet(Func<PlaylistSet, PlaylistSet> edit)
    {
        var edited = edit(_playlists);
        if (ReferenceEquals(edited, _playlists))
        {
            return;
        }

        SetPlaylistsCore(edited, files: null);
    }

    private void EditPlaylist(PlaylistId playlistId, Func<Playlist, Playlist> edit, bool keepShufflePick)
    {
        if (!_playlists.TryGet(playlistId, out var playlist))
        {
            throw new InvalidOperationException($"Plejlista {playlistId} nije otvorena.");
        }

        var edited = edit(playlist);
        if (ReferenceEquals(edited, playlist))
        {
            return;
        }

        ApplyPlaylists(_playlists.Replace(edited));

        if (keepShufflePick && _modes.Shuffle)
        {
            // Izbor ostaje, ali je do sada možda zaključeno da sledeće pesme nema (npr. bila je prazna plejlista).
            _noNextVersion = NoVersion;
        }
        else
        {
            ChangeSelectionInputs();
        }

        Publish();
    }

    /// <summary>Novi skup plejlisti; stanje izbora (i stanje pesme koja se priprema) se usklađuje sa njim.</summary>
    private void ApplyPlaylists(PlaylistSet playlists)
    {
        _playlists = playlists;
        _selection = _selection.Reconcile(playlists);

        if (_next is { } next)
        {
            next.CommitState = next.CommitState?.Reconcile(playlists);
            next.FailureState = next.FailureState?.Reconcile(playlists);
        }
    }

    private void OnTrackEnded(IEngineTrack engineTrack, Exception? error)
    {
        // Zakasnela poruka za pesmu koja je u međuvremenu zamenjena.
        if (_current is not { } current || !ReferenceEquals(current.EngineTrack, engineTrack))
        {
            return;
        }

        if (error is not null)
        {
            LogTrackEndedWithError(_logger, current.Track.Location.ToString(), error);
        }

        ReplaceCurrent(null);
        _isPaused = false;
        _resumePosition = TimeSpan.Zero;
        _clock.SetPlaybackActive(false);

        // Sleep timer "posle ove pesme": sledeća ne kreće, a Play posle toga pušta sledeću (ne ponavlja ovu).
        if (_sleep is { Mode: SleepTimerMode.AfterTrack } && _next is not { PlayWhenReady: true })
        {
            CancelNext();
            _playCurrentOnStart = false;
            FinishSleepTimer();
            return;
        }

        // Korisnik je već tražio drugu pesmu, ili je sledeća pripremljena unapred.
        if (_next is { PlayWhenReady: true } || TryUsePreload())
        {
            Publish();
            return;
        }

        CancelNext();
        Continue(StartDirection.Forward);
    }

    private void OnTrackStarted(IEngineTrack engineTrack)
    {
        // Zakasnela poruka: pesma je već preuzeta (Next, otkazivanje posle početka prelaza) ili odbačena.
        if (_next is not { IsScheduled: true } next || !ReferenceEquals(next.EngineTrack, engineTrack))
        {
            return;
        }

        Adopt(next);
    }

    private void OnTick()
    {
        // Uz sleep timer "posle ove pesme" sledeća se ne učitava, pa pesma svira do kraja, bez pretapanja.
        if (_current is not { } current
            || _isPaused
            || _next is not null
            || _noNextVersion == _selectionVersion
            || _sleep is { Mode: SleepTimerMode.AfterTrack })
        {
            return;
        }

        // Pesma mora da bude spremna pre početka crossfade-a, ne samo pre kraja. Trajanje nije poznato: sledeća se
        // priprema odmah, da kraj ne zatekne plejer nespremnog. Resolver kome priprema traje (skidanje sa YouTube-a)
        // traži dodatno vreme.
        var lead = PreloadLeadTime + _settings.GetTrackTransitionOptions().Overlap + _resolver.PreparationLeadTime;
        var duration = current.EngineTrack.Duration;
        if (duration > TimeSpan.Zero && duration - current.EngineTrack.Position > lead)
        {
            return;
        }

        var selection = SelectNext(_selection);
        if (!selection.HasTrack)
        {
            _noNextVersion = _selectionVersion;
            return;
        }

        BeginStart(CreateRequest(selection, StartDirection.Forward, playWhenReady: false));
    }

    private bool TryUsePreload()
    {
        if (_next is not { PlayWhenReady: false } preload || preload.BaseVersion != _selectionVersion)
        {
            return false;
        }

        preload.PlayWhenReady = true;
        if (preload.IsReady)
        {
            StartNow(preload);
        }
        else if (preload.IsFailed)
        {
            HandleFailure(preload);
        }

        return true;
    }

    private void BeginStart(StartRequest request)
    {
        Debug.Assert(_next is null, "Prethodna priprema mora biti otkazana pre nove.");

        _next = request;
        _ = PrepareInBackgroundAsync(request);
    }

    private async Task PrepareInBackgroundAsync(StartRequest request)
    {
        // Pre prvog await-a, dok se još izvršava na niti kontrolera.
        var token = request.Token;
        var measurement = request.Loudness;
        IEngineTrack engineTrack;
        Task<TrackLoudness?> loudness;

        try
        {
            var media = await _resolver.ResolveAsync(request.Track.Location, token).ConfigureAwait(false);

            // Merenje ide uporedo sa otvaranjem: glasnoća iz keša stiže odmah, a novo merenje traje dok pesma svira.
            loudness = MeasureLoudnessAsync(media, measurement.Token);
            engineTrack = await _engine.PrepareAsync(media, request.StartPosition, token).ConfigureAwait(false);

            // Pesma ne sme da krene preglasno pa da se tek posle stiša (prijava korisnika posle koraka 34): neizmerena
            // pesma kratko čeka merenje (obično ispod sekunde), pa ispravka važi od prvog uzorka. Posle roka kreće sa
            // 0 dB, a rezultat stiže kao i ranije (glatka promena).
            if (!loudness.IsCompleted && _settings.GetNormalizationOptions().IsEnabled)
            {
                await WaitForLoudnessAsync(loudness, engineTrack, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
#pragma warning disable CA1031 // Svaka greška pri otvaranju znači samo da se pesma preskače; razlog ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            TryPost(PrepareFailedCommand, () => OnPrepareFailed(request, exception));
            return;
        }

        // Glasnoća poznata pre početka važi od prvog uzorka; kasnija stiže kao posebna komanda, uvek posle ove.
        // Merenje nikad ne baca izuzetak, pa završeno znači uspešno.
        var isKnown = loudness.IsCompleted;
        var known = isKnown ? loudness.Result : null;
        if (!TryPost(PreparedCommand, () => OnPrepared(request, engineTrack, known)))
        {
            engineTrack.Dispose();
            return;
        }

        if (!isKnown && await loudness.ConfigureAwait(false) is { } measured)
        {
            TryPost(LoudnessMeasuredCommand, () => OnLoudnessMeasured(measurement, engineTrack, measured));
        }
    }

    // Čeka merenje najviše LoudnessWaitTimeout; prekid pripreme zatvara pripremljenu pesmu i prosleđuje se dalje.
    private async Task WaitForLoudnessAsync(Task<TrackLoudness?> loudness, IEngineTrack engineTrack, CancellationToken token)
    {
        try
        {
            await loudness.WaitAsync(LoudnessWaitTimeout, _timeProvider, token).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // Merenje traje duže od roka: pesma kreće, a ispravka stiže kad merenje završi.
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            engineTrack.Dispose();
            throw;
        }
    }

    /// <summary>Glasnoća pesme, ili null kad nema merača, kad merenje ne uspe ili je prekinuto; nikad ne baca izuzetak.</summary>
    private async Task<TrackLoudness?> MeasureLoudnessAsync(PlayableMedia media, CancellationToken token)
    {
        if (_loudness is null)
        {
            return null;
        }

        try
        {
            return await _loudness.GetLoudnessAsync(media, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
#pragma warning disable CA1031 // Bez merenja pesma samo svira sa 0 dB; razlog ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogLoudnessFailed(_logger, media.FilePath, exception);
            return null;
        }
    }

    private void OnPrepared(StartRequest request, IEngineTrack engineTrack, TrackLoudness? loudness)
    {
        if (!ReferenceEquals(_next, request))
        {
            engineTrack.Dispose();
            return;
        }

        if (engineTrack.Error is { } error && engineTrack.DecodedDuration == TimeSpan.Zero)
        {
            engineTrack.Dispose();
            OnPrepareFailed(request, error);
            return;
        }

        request.EngineTrack = engineTrack;
        request.Loudness.Result ??= loudness;

        // Pesma se još ne čuje, pa pojačanje važi odmah, od prvog uzorka.
        ApplyTrackGain(engineTrack, request.Loudness);
        if (request.PlayWhenReady)
        {
            StartNow(request);
        }
        else
        {
            Schedule(request);
        }
    }

    /// <summary>Učitana pesma se zakazuje u engine-u, pa kreće sama, bez pauze ili sa crossfade-om.</summary>
    private void Schedule(StartRequest request)
    {
        try
        {
            _engine.ScheduleNext(request.EngineTrack!);
            request.IsScheduled = true;
        }
        catch (InvalidOperationException exception)
        {
            // Pesma ostaje samo pripremljena: kreće kad trenutna završi, kao bez zakazivanja.
            LogScheduleFailed(_logger, request.Track.Location.ToString(), exception);
        }
    }

    private void OnPrepareFailed(StartRequest request, Exception error)
    {
        if (!ReferenceEquals(_next, request))
        {
            return;
        }

        // Neuspelo učitavanje unapred se računa tek kad pesma zatreba; do tada može i da se odbaci.
        request.Failure = error;
        if (request.PlayWhenReady)
        {
            HandleFailure(request);
        }
    }

    private void StartNow(StartRequest request)
    {
        var engineTrack = request.EngineTrack!;
        request.EngineTrack = null;
        var loudness = request.DetachLoudness();
        Release(request);

        try
        {
            // Zakazana pesma tako kreće odmah, ne čekajući kraj trenutne. Glasnoća utišana sleep timer-om se vraća.
            RestoreSleepGain();
            _engine.Play(engineTrack);
        }
        catch (InvalidOperationException exception)
        {
            engineTrack.Dispose();
            loudness.Dispose();
            Fail(request, exception);
            return;
        }

        _isPaused = false;
        Begin(request, engineTrack, loudness);
    }

    /// <summary>Zakazana pesma je krenula sama u engine-u (gapless ili crossfade): postaje trenutna.</summary>
    private void Adopt(StartRequest request)
    {
        var engineTrack = request.EngineTrack!;
        request.EngineTrack = null;
        var loudness = request.DetachLoudness();
        Release(request);

        // Pauza ostaje: prelaz je mogao da počne dok se pesma još utišavala za pauzu.
        Begin(request, engineTrack, loudness);
    }

    /// <summary>Pesma svira u engine-u: postaje trenutna, a njeno stanje izbora se upisuje.</summary>
    private void Begin(StartRequest request, IEngineTrack engineTrack, LoudnessMeasurement loudness)
    {
        ReplaceCurrent(new CurrentPlayback(request.Track, engineTrack, loudness));
        UpdateLoudnessReference();

        if (request.CommitState is { } state)
        {
            _selection = state;
            _selectionVersion++;
        }

        _resumePosition = TimeSpan.Zero;
        _playCurrentOnStart = true;
        _failures = _failures.RecordSuccess();
        _clock.SetPlaybackActive(!_isPaused);
        Publish();
    }

    /// <summary>Glasnoća je izmerena posle početka pripreme: pojačanje se menja, glatko ako se pesma već čuje.</summary>
    private void OnLoudnessMeasured(LoudnessMeasurement measurement, IEngineTrack engineTrack, TrackLoudness loudness)
    {
        // Pesma je u međuvremenu otišla (odbačena, zamenjena, zaustavljena).
        if (measurement.IsDisposed)
        {
            return;
        }

        measurement.Result = loudness;
        ApplyTrackGain(engineTrack, measurement);
        UpdateLoudnessReference();
    }

    /// <summary>
    /// Podešavanja normalizacije su promenjena: ispravka se računa ponovo i važi odmah, za pesmu koja svira (prema pesmi
    /// pre nje) i za pripremljenu (prema pesmi koja svira, sa novom ispravkom).
    /// </summary>
    private void ApplyTrackGains()
    {
        if (_current is { } current)
        {
            ApplyTrackGain(current.EngineTrack, current.Loudness, recompute: true);
            UpdateLoudnessReference();
        }

        if (_next is { EngineTrack: { } prepared } next)
        {
            next.Loudness.SetBasis(_loudnessReference);
            ApplyTrackGain(prepared, next.Loudness, recompute: true);
        }
    }

    /// <summary>
    /// Pojačanje pesme za izjednačavanje glasnoće (<see cref="LoudnessMatcher"/>). Izložilac se računa jednom, kad je
    /// glasnoća poznata, prema pesmi pre nje i položaju slajdera u tom trenutku; pojačanje zatim prati slajder.
    /// </summary>
    private void ApplyTrackGain(IEngineTrack engineTrack, LoudnessMeasurement measurement, bool recompute = false)
    {
        if (!measurement.IsBasisSet)
        {
            measurement.SetBasis(_loudnessReference);
        }

        if (recompute || !measurement.HasExponent)
        {
            measurement.Exponent = LoudnessMatcher.GetExponent(measurement.Result, measurement.Basis, _volume, _settings.GetNormalizationOptions());
            measurement.HasExponent = measurement.Result is not null;
        }

        _engine.SetTrackGain(engineTrack, LoudnessMatcher.GetGainDecibels(measurement.Exponent, _volume));
    }

    /// <summary>
    /// Slajder glasnoće je pomeren. Pesma koja svira prati ga odmah po svojoj krivoj (izložilac ostaje isti, pa je na
    /// vrhu na punoj jačini). Pripremljena pesma se još ne čuje, pa se izjednačava ponovo, sa onim kako se trenutna čuje
    /// na novom položaju: nivo zadaje korisnik slajderom (posle prve pesme i svakog kasnijeg podešavanja), a sledeća
    /// pesma ga prati (zahtev korisnika posle koraka 34).
    /// </summary>
    private void ApplyVolumeToTrackGains()
    {
        if (_current is { } current)
        {
            _engine.SetTrackGain(current.EngineTrack, LoudnessMatcher.GetGainDecibels(current.Loudness.Exponent, _volume), immediate: true);
        }

        if (_next is { EngineTrack: { } prepared } next)
        {
            next.Loudness.SetBasis(_loudnessReference);
            ApplyTrackGain(prepared, next.Loudness, recompute: true);
        }
    }

    // Pesma koja svira, kad joj je glasnoća poznata, postaje mera za sledeću (izjednačavanje sa prethodnom). Pesma bez
    // izmerene glasnoće (YouTube pre skidanja, neuspelo merenje) meru ne menja.
    private void UpdateLoudnessReference()
    {
        if (_current?.Loudness is { HasExponent: true, Result.IntegratedLoudness: { } integrated } measurement)
        {
            _loudnessReference = new LoudnessReference(integrated, measurement.Exponent);
        }
    }

    /// <summary>Menja trenutnu pesmu; merenje glasnoće pesme koja više ne svira se prekida (ako još traje).</summary>
    private void ReplaceCurrent(CurrentPlayback? current)
    {
        _current?.Loudness.Dispose();
        _current = current;
    }

    private void HandleFailure(StartRequest request)
    {
        var error = request.Failure!;
        Release(request);
        Fail(request, error);
    }

    private void Fail(StartRequest request, Exception error)
    {
        LogTrackFailed(_logger, request.Track.Location.ToString(), error);

        // Pesma je potrošena (pokušava se ponovo tek u sledećem ciklusu), ali nije u istoriji.
        if (request.FailureState is { } state)
        {
            _selection = state;
            _selectionVersion++;
        }

        _failures = _failures.RecordFailure();
        if (ShouldPauseAfterFailures())
        {
            PauseAfterFailures();
            return;
        }

        Continue(request.Direction);
    }

    private void Continue(StartDirection direction)
    {
        var selection = direction == StartDirection.Back
            ? NextTrackSelector.SelectPrevious(_selection)
            : SelectNext(_selection);

        if (selection.HasTrack)
        {
            BeginStart(CreateRequest(selection, direction, playWhenReady: true));
            Publish();
            return;
        }

        if (direction == StartDirection.Forward)
        {
            // Bez izbora (sve odsvirano bez Repeat-a); stanje posle pokušaja (npr. obrisani krediti) se upisuje.
            _selection = selection.State;
            _selectionVersion++;
        }

        if (_current is null)
        {
            _playCurrentOnStart = false;
            _clock.SetPlaybackActive(false);
        }

        Publish();
    }

    private bool ShouldPauseAfterFailures()
    {
        var options = _settings.GetTrackFailureOptions();
        if (_failures.ShouldPause(options))
        {
            return true;
        }

        // Bez pravila plejer samo preskače, ali kad nijedna pesma ne radi, shuffle bi preskakao zauvek.
        var knownTracks = _playlists.Playlists.Sum(playlist => playlist.Count) + _selection.Queue.Count;
        return !options.IsPauseEnabled && _failures.Count >= Math.Max(1, knownTracks);
    }

    private void PauseAfterFailures()
    {
        if (_current is not null && !_isPaused)
        {
            _engine.Pause();
            _isPaused = true;
        }

        // Play posle ovoga ide dalje, a ne ponavlja poslednju uspešnu pesmu.
        _playCurrentOnStart = false;
        _clock.SetPlaybackActive(false);

        var count = _failures.Count;
        LogPausedAfterFailures(_logger, count);
        Publish();
        Raise(() => PausedAfterFailures?.Invoke(this, new PausedAfterFailuresEventArgs(count)));
    }

    /// <summary>Otkazuje pripremu; vraća stanje od kog se bira sledeća pesma.</summary>
    /// <remarks>
    /// <para>
    /// Ako je otkazana pesma trebalo odmah da krene (npr. dva brza Next-a), računa se kao preskočena: potrošena je, ali
    /// nije u istoriji. Inače bi drugi Next izabrao istu pesmu.
    /// </para>
    /// <para>
    /// Zakazana pesma čiji je prelaz u engine-u već počeo (poruka o tome još nije stigla) se ne otkazuje nego preuzima:
    /// već se čuje, pa postaje trenutna, a izbor se nastavlja od nje.
    /// </para>
    /// </remarks>
    private TrackSelectionState CancelNext()
    {
        if (_next is not { } next)
        {
            return _selection;
        }

        if (next is { IsScheduled: true, EngineTrack: { } scheduled } && !_engine.Unschedule(scheduled))
        {
            Adopt(next);
            return _selection;
        }

        var basis = next.PlayWhenReady && next.FailureState is { } skipped ? skipped : _selection;
        _next = null;
        next.Cancel();
        next.Dispose();
        return basis;
    }

    private void Release(StartRequest request)
    {
        if (ReferenceEquals(_next, request))
        {
            _next = null;
        }

        request.Dispose();
    }

    /// <summary>Nešto od čega zavisi izbor se promenilo: pesma učitana unapred više ne važi.</summary>
    private void ChangeSelectionInputs()
    {
        _selectionVersion++;
        if (_next is { PlayWhenReady: false })
        {
            CancelNext();
        }
    }

    private void PlanNextAutoTrack()
    {
        var known = _next is { PlayWhenReady: false, Plan: { } plan } preload && preload.BaseVersion == _selectionVersion ? plan : null;
        _selection = _selector.Plan(new NextTrackRequest(_playlists, GetSelectionWeights(), _selection, _modes), _settings.GetTrackOrderOptions(), known);
    }

    // Shuffle, Repeat i tranzicija menjaju šta bi došlo sledeće, pa plan iz vremena pre queue-a više ne važi.
    private void DropPlan()
    {
        if (_selection.Planned is not null)
        {
            _selection = _selection with { Planned = null };
        }
    }

    private TrackSelection SelectNext(TrackSelectionState basis) =>
        _selector.SelectNext(new NextTrackRequest(_playlists, GetSelectionWeights(), basis, _modes), _settings.GetTrackOrderOptions());

    // Težine krive dok tranzicija traje; posle kraja otvorena plejlista (TransitionWeights).
    private IReadOnlyList<double> GetSelectionWeights() =>
        TransitionWeights.Get(_settings.GetTransitionSchedule(), _clock.Elapsed, _playlists, _openPlaylistId, _clock.IsEnabled);

    // Tranzicija ne bira plejliste (isključena ili gotova), pa sledeću pesmu bira otvorena plejlista.
    private bool IsTransitionComplete => !_clock.IsEnabled || _settings.GetTransitionSchedule().IsComplete(_clock.Elapsed);

    private StartRequest CreateRequest(TrackSelection selection, StartDirection direction, bool playWhenReady) =>
        new(selection.Track!, selection.State, selection.StateAfterFailure, TimeSpan.Zero, direction, _selectionVersion, playWhenReady)
        {
            Plan = selection.Plan,
        };

    private StartRequest RepeatRequest(Track track, TimeSpan position) =>
        new(track, commitState: null, failureState: null, position, StartDirection.Forward, _selectionVersion, playWhenReady: true);

    private void ApplyEngineVolume() => _engine.Volume = _muted ? 0f : _volume * _sleepGain;

    private void StartSleepTimerCore(SleepTimerRequest request)
    {
        StopSleepTimer();
        _sleep = request;
        _sleepStarted = _timeProvider.GetTimestamp();

        if (request.Mode == SleepTimerMode.AfterTime)
        {
            // Tajmer kreće tek kad treba početi utišavanje, pa do tada ne troši ništa.
            _sleepTimer = _timeProvider.CreateTimer(
                _ => TryPost(SleepTimerStepCommand, () => OnSleepTimerStep(request)),
                null,
                request.Duration - request.FadeDuration,
                SleepFadeStepInterval);
        }
        else if (_next is { PlayWhenReady: false })
        {
            // Posle ove pesme: već učitana sledeća se odbacuje, da ne krene sama (gapless ili crossfade).
            CancelNext();
        }

        Publish();
    }

    private void OnSleepTimerStep(SleepTimerRequest request)
    {
        // Zakasnela poruka tajmera koji je u međuvremenu isključen ili zamenjen.
        if (!ReferenceEquals(_sleep, request))
        {
            return;
        }

        var remaining = request.Duration - _timeProvider.GetElapsedTime(_sleepStarted);
        if (remaining <= TimeSpan.Zero)
        {
            FinishSleepTimer();
            return;
        }

        var wasFading = _sleepGain < 1f;
        _sleepGain = SleepFade.GetGain(remaining, request.FadeDuration);
        ApplyEngineVolume();
        if (wasFading != _sleepGain < 1f)
        {
            Publish();
        }
    }

    /// <summary>Sleep timer je istekao: plejer pauzira (posle pesme je već stao), pa UI dobija obaveštenje.</summary>
    private void FinishSleepTimer()
    {
        var sleep = _sleep!;
        DisposeSleepTimer();
        _sleep = null;

        if (_current is not null)
        {
            if (!_isPaused)
            {
                // Utišavanje se završava u tišini (poslednji korak tajmera je bio malo pre isteka).
                _sleepGain = 0f;
                ApplyEngineVolume();
                _engine.Pause();
                _isPaused = true;
                _clock.SetPlaybackActive(false);
            }

            // Utišan zvuk ostaje utišan do sledećeg puštanja: pauza se još utišava, pa bi vraćena glasnoća bila čujna.
        }
        else
        {
            // Pesma koja se upravo otvara (npr. posle preskočene) ne kreće posle isteka.
            if (_next is { PlayWhenReady: true })
            {
                CancelNext();
                _clock.SetPlaybackActive(false);
            }

            RestoreSleepGain();
        }

        Publish();
        Raise(() => SleepTimerElapsed?.Invoke(this, new SleepTimerElapsedEventArgs(sleep.Mode)));
    }

    /// <summary>Isključuje sleep timer bez isteka; glasnoća utišana pred istek se odmah vraća.</summary>
    private void StopSleepTimer()
    {
        DisposeSleepTimer();
        _sleep = null;
        RestoreSleepGain();
    }

    private void DisposeSleepTimer()
    {
        _sleepTimer?.Dispose();
        _sleepTimer = null;
    }

    // Dok sleep timer utišava zvuk, ne vraća se (npr. pesma koja krene pretapanjem i dalje se utišava).
    private void RestoreSleepGain()
    {
        if (_sleep is null && _sleepGain < 1f)
        {
            _sleepGain = 1f;
            ApplyEngineVolume();
        }
    }

    private SleepTimerSnapshot? GetSleepTimer(PublishedState state)
    {
        if (state.Sleep is not { } sleep)
        {
            return null;
        }

        TimeSpan? remaining = sleep.Mode == SleepTimerMode.AfterTime
            ? Max(TimeSpan.Zero, sleep.Duration - _timeProvider.GetElapsedTime(state.SleepStarted))
            : null;
        return new SleepTimerSnapshot(sleep.Mode, remaining, state.SleepFading);
    }

    private void Publish()
    {
        _published = BuildPublishedState();
        PrefetchLoudness();
        Raise(() => StateChanged?.Invoke(this, EventArgs.Empty));
    }

    // Pesme iz plejlisti se mere unapred, u pozadini, da glasnoća bude poznata čim pesma krene (prijava korisnika posle
    // koraka 34: glasna pesma je kretala glasno pa se stišavala). Šalje se samo kad se plejliste promene; otvorena
    // plejlista ide prva. YouTube pesme se mere kad se skinu.
    private void PrefetchLoudness()
    {
        if (_loudness is null || ReferenceEquals(_playlists, _prefetchedPlaylists))
        {
            return;
        }

        _prefetchedPlaylists = _playlists;
        var ordered = Enumerable.Range(0, _playlists.Count)
            .Select(index => _playlists[index])
            .OrderBy(playlist => playlist.Id == _openPlaylistId ? 0 : 1);
        var paths = ordered
            .SelectMany(playlist => playlist.Tracks)
            .Select(track => track.Location)
            .OfType<LocalFileLocation>()
            .Select(location => location.Path)
            .ToList();
        if (paths.Count > 0)
        {
            _loudness.Prefetch(paths);
        }
    }

    private PlaybackSessionState BuildSessionState(PublishedState state) =>
        new()
        {
            Playlists = state.PlaylistFiles,
            Transition = new TransitionClockState { Elapsed = GetClockElapsed(state), IsPaused = state.ClockPaused, IsEnabled = state.ClockEnabled },
            Modes = state.Modes,
            Selection = state.Selection,
            ResumePosition = state.EngineTrack?.Position ?? state.ResumePosition,
            Volume = state.Volume,
            Balance = state.Balance,
            Muted = state.Muted,
        };

    private PublishedState BuildPublishedState()
    {
        var loading = _current is null && _next is { PlayWhenReady: true } pending ? pending : null;
        var status = _current is not null
            ? (_isPaused ? PlayerStatus.Paused : PlayerStatus.Playing)
            : loading is not null ? PlayerStatus.Loading : PlayerStatus.Stopped;

        return new PublishedState
        {
            Status = status,
            Track = GetLatest(_current?.Track ?? loading?.Track ?? _selection.History.Current),
            EngineTrack = _current?.EngineTrack,
            Position = loading?.StartPosition ?? _resumePosition,
            ResumePosition = _resumePosition,
            Volume = _volume,
            Balance = _balance,
            Muted = _muted,
            CanUndo = _undo.CanUndo,
            Sleep = _sleep,
            SleepStarted = _sleepStarted,
            SleepFading = _sleep is not null && _sleepGain < 1f,
            Modes = _modes,
            Selection = _selection,
            Playlists = _playlists,
            PlaylistFiles = _playlistFiles,
            ClockElapsed = _clock.Elapsed,
            ClockTimestamp = _timeProvider.GetTimestamp(),
            ClockRunning = _clock.IsRunning,
            ClockPaused = _clock.IsPaused,
            ClockEnabled = _clock.IsEnabled,
            OpenPlaylistId = _openPlaylistId,
        };
    }

    // Pesma za prikaz sa najnovijim metapodacima: iz plejliste ili queue-a, ako je tamo (istorija čuva staru verziju).
    private Track? GetLatest(Track? track)
    {
        if (track is null)
        {
            return null;
        }

        foreach (var playlist in _playlists.Playlists)
        {
            if (playlist.TryGetTrack(track.Id, out var latest))
            {
                return latest;
            }
        }

        var index = _selection.Queue.IndexOf(track.Id);
        return index == PlayQueue.NotFoundIndex ? track : _selection.Queue.Tracks[index];
    }

    private TimeSpan GetClockElapsed(PublishedState state) =>
        state.ClockRunning ? state.ClockElapsed + _timeProvider.GetElapsedTime(state.ClockTimestamp) : state.ClockElapsed;

    private void Raise(Action raise)
    {
        if (_eventContext is not null)
        {
            _eventContext.Post(static state => ((Action)state!).Invoke(), raise);
            return;
        }

        try
        {
            raise();
        }
#pragma warning disable CA1031 // Slušalac koji baca izuzetak ne sme da prekine komandu usred posla.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogHandlerFailed(_logger, exception);
        }
    }

    private static TimeSpan Max(TimeSpan left, TimeSpan right) => left > right ? left : right;

    [LoggerMessage(Level = LogLevel.Error, Message = "Komanda plejera {Command} nije uspela.")]
    private static partial void LogCommandFailed(ILogger logger, string command, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pesma {Location} ne može da se pusti; preskače se.")]
    private static partial void LogTrackFailed(ILogger logger, string location, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pesma {Location} je prekinuta zbog greške dekodera.")]
    private static partial void LogTrackEndedWithError(ILogger logger, string location, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pesma {Location} nije zakazana u engine-u; kreće posle kraja trenutne.")]
    private static partial void LogScheduleFailed(ILogger logger, string location, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Premotavanje na {Position} nije uspelo; pesma svira dalje.")]
    private static partial void LogSeekFailed(ILogger logger, TimeSpan position, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Glasnoća pesme {Path} nije izmerena; svira bez normalizacije.")]
    private static partial void LogLoudnessFailed(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Plejer je pauziran posle {Count} neuspelih pesama zaredom.")]
    private static partial void LogPausedAfterFailures(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Slušalac događaja plejera je bacio izuzetak.")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception);
}
