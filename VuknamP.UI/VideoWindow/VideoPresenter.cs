using System.Diagnostics;
using Microsoft.Extensions.Logging;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Playback.Settings;
using VuknamP.UI.PlaylistWindow;
using VuknamP.Video.Decoding;
using VuknamP.Video.Playback;
using VuknamP.Video.Settings;

namespace VuknamP.UI.VideoWindow;

/// <summary>
/// Povezuje plejer i prozor "Video": kad krene pesma sa slikom, otvara njen video zapis (van UI niti), pravi dekoder,
/// otvara prozor i na svaki otkucaj tajmera daje mu sliku za vreme zvuka koji se čuje (<see cref="VideoTimeline"/>).
/// Radi i komande prozora: ceo ekran, veličine, odnos stranica, kašnjenje zvuka, snimak slike, uvek na vrhu, meni.
/// </summary>
/// <remarks>
/// <para>
/// Zvuk je sat: pozicija iz snimka plejera, umanjena za kašnjenje izlaza, plus kašnjenje zvuka iz podešavanja. Pauza i
/// premotavanje zato važe i za sliku, bez ičega posebnog. Pri crossfade-u (snimak prelazi na novu pesmu na početku
/// prelaza) slika stare pesme se dekoduje dalje i bledi preko nove (<see cref="VideoCrossfade"/>). Dok se nova slika
/// otvara bez pretapanja, ostaje poslednja slika prethodne pesme.
/// </para>
/// <para>
/// Zatvoren prozor ne dekoduje: ostaje zatvoren do sledeće pesme sa slikom (tada se sam otvori) ili do Alt+V.
/// Dok slika ide, tajmer kuca na ~60 Hz; inače na 250 ms, samo da primeti novu pesmu.
/// </para>
/// </remarks>
public sealed partial class VideoPresenter : IDisposable
{
    private const int ActiveIntervalMilliseconds = 15;
    private const int IdleIntervalMilliseconds = 250;
    private const double NormalScale = 1;
    private const double HalfScale = 0.5;
    private const double DoubleScale = 2;

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly VideoForm _form;
    private readonly Form _owner;
    private readonly IVideoSourceFactory _sources;
    private readonly ILoggerFactory _logging;
    private readonly ILogger _logger;
    private readonly Action? _openOptions;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly VideoMenu _menu;

    private VideoDecoder? _decoder;
    private VideoStreamInfo? _info;

    // Pretapanje pri crossfade-u: dekoder stare pesme i koliko je prelaza prošlo.
    private VideoDecoder? _fadingDecoder;
    private VideoCrossfade? _fade;
    private double _fadeAspect;

    // Fajl čija se slika prikazuje ili otvara; ostaje i kad se pokaže da slike nema, ili kad je prozor zatvoren, da se
    // isti fajl ne otvara ponovo dok pesma ne promeni.
    private string? _path;
    private long _openVersion;
    private bool _isOpening;
    private bool _isDisposed;

    // Naziv pesme za natpis na slici: čeka da se prozor otvori (i slika učita), pa se prikaže jednom.
    private TrackId? _lastTrackId;
    private string? _pendingTitle;

    // Poslednji otkucaj: pozicija i stanje pre promene pesme (prepoznavanje crossfade-a) i vreme slike.
    private TimeSpan _previousPosition;
    private TimeSpan? _previousDuration;
    private PlayerStatus _previousStatus = PlayerStatus.Stopped;
    private TimeSpan _lastVideoTime;
    private TimeSpan _lastTick;

    /// <param name="openOptions">Otvara Preferences na strani "Video" (stavka "Video options…"); bez nje stavke nema.</param>
    public VideoPresenter(IPlayer player, ISettings settings, VideoForm form, Form owner, VideoServices services, Action? openOptions = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(services);

        _player = player;
        _settings = settings;
        _form = form;
        _owner = owner;
        _sources = services.Sources;
        _logging = services.Logging;
        _logger = services.Logging.CreateLogger<VideoPresenter>();
        _openOptions = openOptions;
        _menu = new VideoMenu(this, openOptions is not null);

        _form.Dismissed += OnDismissed;
        _form.MenuRequested += OnMenuRequested;
        _form.SeekRequested += OnSeekRequested;
        _form.VolumeRequested += OnVolumeRequested;
        _settings.Changed += OnSettingsChanged;
        ApplyWindowSettings();

        _timer = new System.Windows.Forms.Timer { Interval = IdleIntervalMilliseconds };
        _timer.Tick += (_, _) => Update();
        _timer.Start();
    }

    /// <summary>Dekoder slike koja se prikazuje (za testove i dijagnostiku).</summary>
    public VideoDecoder? Decoder => _decoder;

    /// <summary>Opis video zapisa pesme koja se prikazuje; null bez slike.</summary>
    public VideoStreamInfo? VideoInfo => _info;

    /// <summary>Da li prozor sada ima sliku koja može da se sačuva.</summary>
    public bool HasPicture => _form.Frame is not null;

    public bool IsFullscreen => _form.IsFullscreen;

    public bool IsAlwaysOnTop => _settings.GetValue(VideoAlwaysOnTopSetting.Instance);

    public VideoAspectRatio AspectRatio => _settings.GetVideoAspectRatio();

    public int AudioDelayMilliseconds => _settings.GetValue(AudioDelaySetting.Instance);

    /// <summary>Folder za "Take snapshot" (podrazumevano <c>Pictures\VuknamP</c>; testovi zadaju svoj).</summary>
    public string SnapshotFolder { get; set; } = VideoSnapshotWriter.DefaultFolder;

    /// <summary>Meni prozora (za testove).</summary>
    public VideoMenu Menu => _menu;

    /// <summary>Alt+V i stavka menija: prikazuje ili sakriva prozor; prikazan ponovo otvara sliku pesme koja svira.</summary>
    public void ToggleWindow()
    {
        // Minimizovan prozor se vraća (ne sakriva).
        if (_form.Visible && _form.IsMinimized)
        {
            _form.RestoreWindow();
            Update();
            return;
        }

        if (_form.Visible)
        {
            _form.Hide();
            OnDismissed(this, EventArgs.Empty);
            return;
        }

        _form.ShowWindow(_owner);
        _path = null;
        Update();
    }

    /// <summary>Pri pokretanju programa: prozor je bio otvoren pri izlasku, pa se otvara (bez slike dok pesma ne krene).</summary>
    public void ShowAtStartup()
    {
        _form.ShowWindow(_owner);
        Update();
    }

    /// <summary>Alt+Enter, dvoklik i dugme: ceo ekran i nazad; radi samo dok je prozor otvoren.</summary>
    public void ToggleFullscreen()
    {
        if (_form.Visible)
        {
            _form.ToggleFullscreen();
        }
    }

    public void ExitFullscreen() => _form.ExitFullscreen();

    /// <summary>Normal (1), Half (0,5) ili Double size (2): prozor po veličini videa, uz izabran odnos stranica.</summary>
    public void SetSize(double scale)
    {
        if (_info is not { } info)
        {
            return;
        }

        var aspect = VideoLayout.GetSizingAspect(AspectRatio, info.DisplayAspectRatio);
        _form.SetVideoSize(VideoLayout.GetVideoSize(new Size(info.Width, info.Height), aspect, scale));
    }

    /// <summary>Taster A: sledeći odnos stranica (pamti se) i natpis na slici.</summary>
    public void CycleAspectRatio() => SetAspectRatio(VideoLayout.Next(AspectRatio));

    public void SetAspectRatio(VideoAspectRatio mode)
    {
        _settings.Set(VideoAspectRatioSetting.Instance, mode);
        ShowNotice(VideoText.FormatAspectRatio(mode));
        Update();
    }

    /// <summary>
    /// Menja kašnjenje zvuka za jedan korak (1 više, −1 manje, 0 nula) i vraća tekst za natpis. Podešavanje se pamti.
    /// </summary>
    public string StepAudioDelay(int direction)
    {
        var current = _settings.GetValue(AudioDelaySetting.Instance);
        var step = _settings.GetValue(AudioDelayStepSetting.Instance);
        var next = VideoTimeline.StepAudioDelay(current, step, direction);
        _settings.Set(AudioDelaySetting.Instance, next);

        var text = AudioDelayText.Format(next);
        ShowNotice(text);
        return text;
    }

    /// <summary>Ctrl+A u prozoru i stavka menija: prozor "Video" uvek na vrhu (podešavanje).</summary>
    public void ToggleAlwaysOnTop()
    {
        var isOn = !IsAlwaysOnTop;
        _settings.Set(VideoAlwaysOnTopSetting.Instance, isOn);
        ShowNotice(isOn ? VideoText.AlwaysOnTopOn : VideoText.AlwaysOnTopOff);
    }

    /// <summary>"Take snapshot": trenutna slika kao PNG; natpis javlja ime fajla ili grešku. Vraća putanju ili null.</summary>
    public async Task<string?> TakeSnapshotAsync()
    {
        if (_form.Frame is not { } frame)
        {
            ShowNotice(VideoText.NoPicture);
            return null;
        }

        try
        {
            var path = await VideoSnapshotWriter.SaveAsync(frame, _form.TrackName, SnapshotFolder, DateTime.Now).ConfigureAwait(true);
            LogSnapshotSaved(_logger, path);
            ShowNotice(VideoText.FormatSnapshotSaved(path));
            return path;
        }
#pragma warning disable CA1031 // Neuspeo snimak (disk pun, nema prava) ne sme da sruši program; razlog ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogSnapshotFailed(_logger, SnapshotFolder, exception);
            ShowNotice(VideoText.SnapshotFailed);
            return null;
        }
    }

    /// <summary>"Video options…": Preferences na strani "Video".</summary>
    public void OpenOptions() => _openOptions?.Invoke();

    /// <summary>Otvara meni prozora na tački ekrana.</summary>
    public void ShowMenu(Point screen) => _menu.Show(screen);

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _timer.Dispose();
        _form.Dismissed -= OnDismissed;
        _form.MenuRequested -= OnMenuRequested;
        _form.SeekRequested -= OnSeekRequested;
        _form.VolumeRequested -= OnVolumeRequested;
        _settings.Changed -= OnSettingsChanged;
        _menu.Dispose();
        CloseFade();
        CloseDecoder();
    }

    private void Update()
    {
        if (_isDisposed)
        {
            return;
        }

        var now = _clock.Elapsed;
        var elapsed = now - _lastTick;
        _lastTick = now;

        var snapshot = _player.Snapshot;
        var name = snapshot.Track is { } track ? TrackRowText.GetName(track) : string.Empty;
        _form.TrackName = name;
        if (_form.Visible)
        {
            _form.UpdateControls(VideoControlState.From(snapshot, name));
        }

        NoteTrack(snapshot, name);

        var path = VideoTrackPolicy.GetVideoPath(snapshot.Track, snapshot.Status, _settings.GetVideoDisplayMode());
        if (!VideoTrackPolicy.IsSamePath(path, _path))
        {
            OnPathChanged(path, snapshot);
        }

        if (_decoder is not null && _form.IsPictureVisible)
        {
            var time = GetVideoTime(snapshot);
            _lastVideoTime = time;
            _form.ShowFrame(_decoder.GetFrame(time), GetDisplayAspect(_decoder.Info));
        }

        UpdateFade(snapshot.Status, elapsed);
        ShowPendingTitle();

        _previousPosition = snapshot.Position;
        _previousDuration = snapshot.Duration;
        _previousStatus = snapshot.Status;

        var isActive = (_decoder is not null || _fadingDecoder is not null) && _form.IsPictureVisible;
        _timer.Interval = isActive ? ActiveIntervalMilliseconds : IdleIntervalMilliseconds;
    }

    // Nova pesma (ne isti snimak): njen naziv čeka da se prozor otvori, pa se vidi na slici.
    private void NoteTrack(PlayerSnapshot snapshot, string name)
    {
        var id = snapshot.Track?.Id;
        if (id == _lastTrackId)
        {
            return;
        }

        _lastTrackId = id;
        _pendingTitle = snapshot.Track is not null && snapshot.Status != PlayerStatus.Stopped ? name : null;
    }

    private void OnPathChanged(string? path, PlayerSnapshot snapshot)
    {
        // Promena pesme na kraju stare, dok obe sviraju, je crossfade: stara slika ostaje i bledi preko nove.
        var fadeDuration = path is not null && _decoder is not null && _form.IsPictureVisible
            && _previousStatus == PlayerStatus.Playing && snapshot.Status == PlayerStatus.Playing
                ? VideoCrossfade.GetFadeDuration(_previousPosition, _previousDuration, _settings.GetTrackTransitionOptions().Overlap)
                : null;

        CloseFade();
        if (fadeDuration is { } duration && _decoder is { } old)
        {
            _fadingDecoder = old;
            _fadeAspect = GetDisplayAspect(old.Info);
            _fade = new VideoCrossfade(duration, _lastVideoTime);
            _decoder = null;
        }

        CloseDecoder();
        _path = path;
        _info = null;
        _form.InfoText = string.Empty;
        if (path is null || _fade is not null)
        {
            _form.ShowFrame(null, 0);
        }

        if (path is not null)
        {
            _ = OpenAsync(path);
        }
    }

    // Vreme prelaza teče dok plejer svira; na kraju (ili kad se prozor zatvori) stari dekoder se zatvara.
    private void UpdateFade(PlayerStatus status, TimeSpan elapsed)
    {
        if (_fade is not { } fade || _fadingDecoder is not { } decoder)
        {
            return;
        }

        if (status == PlayerStatus.Playing)
        {
            fade.Advance(elapsed);
        }

        if (fade.IsFinished || !_form.IsPictureVisible)
        {
            CloseFade();
            return;
        }

        _form.ShowOverlay(decoder.GetFrame(fade.OldVideoTime), _fadeAspect, fade.Opacity);
    }

    private void ShowPendingTitle()
    {
        if (_pendingTitle is not { } title || _isOpening)
        {
            return;
        }

        _pendingTitle = null;
        if (_form.Visible && title.Length > 0 && _settings.GetValue(ShowTrackTitleSetting.Instance))
        {
            _form.ShowOsd(title, VideoOsd.TitleDuration);
        }
    }

    private void ShowNotice(string text)
    {
        if (_form.Visible)
        {
            _form.ShowOsd(text, VideoOsd.NoticeDuration);
        }
    }

    private double GetDisplayAspect(VideoStreamInfo info) =>
        VideoLayout.GetDisplayAspect(AspectRatio, info.DisplayAspectRatio);

    private TimeSpan GetVideoTime(PlayerSnapshot snapshot) =>
        VideoTimeline.GetVideoTime(snapshot.Position, snapshot.OutputLatency, _settings.GetAudioDelay());

    // Otvaranje (Media Foundation, Direct3D uređaj) traje desetine ms ili više, pa ide van UI niti; rezultat koji je
    // zakasnio (pesma se u međuvremenu promenila) se zatvara.
    private async Task OpenAsync(string path)
    {
        var version = ++_openVersion;
        var options = _settings.GetVideoSourceOptions();
        _isOpening = true;

        IVideoFrameSource? source;
        try
        {
            source = await Task.Run(() => _sources.TryOpen(path, options)).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Slika koja ne može da se otvori ne sme da ometa zvuk; razlog ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            if (!_isDisposed && version == _openVersion)
            {
                _isOpening = false;
                LogOpenFailed(_logger, path, exception);
                _form.ShowFrame(null, 0);
            }

            return;
        }

        if (_isDisposed || version != _openVersion)
        {
            source?.Dispose();
            return;
        }

        _isOpening = false;
        if (source is null)
        {
            // Samo zvuk: naziv pesme na tamnoj pozadini, ako je prozor otvoren.
            _form.ShowFrame(null, 0);
            return;
        }

        var info = source.Info;
        LogOpened(_logger, path, info.Codec, info.Width, info.Height, info.FrameRate, info.IsHardwareAccelerated);

        // Vreme se računa ponovo, jer je otvaranje trajalo (npr. nastavak pesme od zapamćene pozicije).
        _decoder = new VideoDecoder(source, GetVideoTime(_player.Snapshot), logger: _logging.CreateLogger<VideoDecoder>());
        _info = info;
        _form.InfoText = VideoText.FormatInfo(info);
        ApplyStartSize();
        Update();
    }

    // Veličina pri novoj pesmi (podešavanje, podrazumevano Half size): ko gleda preko celog ekrana ostaje na njemu, a
    // minimizovan prozor ostaje minimizovan.
    private void ApplyStartSize()
    {
        var startSize = _settings.GetValue(VideoStartSizeSetting.Instance);
        if (!_form.IsMinimized && !_form.IsFullscreen)
        {
            switch (startSize)
            {
                case VideoStartSize.HalfSize:
                    SetSize(HalfScale);
                    break;
                case VideoStartSize.NormalSize:
                    SetSize(NormalScale);
                    break;
                case VideoStartSize.DoubleSize:
                    SetSize(DoubleScale);
                    break;
            }
        }

        _form.ShowWindow(_owner);
        if (startSize == VideoStartSize.Fullscreen)
        {
            _form.EnterFullscreen();
        }
    }

    private void CloseDecoder()
    {
        _openVersion++;
        _isOpening = false;
        _decoder?.Dispose();
        _decoder = null;
    }

    private void CloseFade()
    {
        _fade = null;
        _fadingDecoder?.Dispose();
        _fadingDecoder = null;
        _form.ShowOverlay(null, 0, 0);
    }

    // Zatvoren prozor ne dekoduje; ista pesma se ne otvara ponovo (vidi _path), sledeća sa slikom otvara prozor.
    private void OnDismissed(object? sender, EventArgs e)
    {
        CloseFade();
        CloseDecoder();
        _timer.Interval = IdleIntervalMilliseconds;
    }

    private void OnMenuRequested(object? sender, VideoMenuEventArgs e) => ShowMenu(e.ScreenLocation);

    private void OnSeekRequested(object? sender, VideoValueEventArgs e)
    {
        if (_player.Snapshot.Duration is { } duration)
        {
            _player.Seek(duration * Math.Clamp(e.Value, 0, 1));
        }
    }

    private void OnVolumeRequested(object? sender, VideoValueEventArgs e) =>
        _player.SetVolume((float)Math.Clamp(e.Value, 0, 1));

    private void ApplyWindowSettings()
    {
        _form.TopMost = _settings.GetValue(VideoAlwaysOnTopSetting.Instance);
        _form.OsdAtTop = _settings.GetValue(TrackTitlePositionSetting.Instance) == VideoTitlePosition.Top;
        _form.ShowFullscreenControls = _settings.GetValue(FullscreenControlsSetting.Instance);
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        var reopen = e.Affects(HardwareVideoDecodingSetting.Instance);
        var window = e.Affects(VideoAlwaysOnTopSetting.Instance)
            || e.Affects(TrackTitlePositionSetting.Instance)
            || e.Affects(FullscreenControlsSetting.Instance);
        if (!reopen && !window)
        {
            return;
        }

        void Apply()
        {
            if (_isDisposed)
            {
                return;
            }

            if (window)
            {
                ApplyWindowSettings();
            }

            // Nov način dekodovanja važi odmah: slika pesme koja svira se otvara ponovo.
            if (reopen && _decoder is not null)
            {
                CloseDecoder();
                _path = null;
                Update();
            }
        }

        if (_form.InvokeRequired)
        {
            _form.BeginInvoke(Apply);
        }
        else
        {
            Apply();
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Slika: {Path}: {Codec} {Width}x{Height}, {FrameRate:0.##} slika/s, hardversko dekodovanje {IsHardware}.")]
    private static partial void LogOpened(ILogger logger, string path, string codec, int width, int height, double frameRate, bool isHardware);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slika fajla {Path} ne može da se prikaže; pesma ide samo sa zvukom.")]
    private static partial void LogOpenFailed(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Snimak slike sačuvan: {Path}.")]
    private static partial void LogSnapshotSaved(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Snimak slike nije sačuvan u {Folder}.")]
    private static partial void LogSnapshotFailed(ILogger logger, string folder, Exception exception);
}
