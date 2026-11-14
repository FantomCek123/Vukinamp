using Microsoft.Extensions.Logging;
using VuknamP.Core.Settings;
using VuknamP.Playback.Player;
using VuknamP.UI.PlaylistWindow;
using VuknamP.Video.Decoding;
using VuknamP.Video.Playback;
using VuknamP.Video.Settings;

namespace VuknamP.UI.VideoWindow;

/// <summary>
/// Povezuje plejer i prozor "Video": kad krene pesma sa slikom, otvara njen video zapis (van UI niti), pravi dekoder,
/// otvara prozor i na svaki otkucaj tajmera daje mu sliku za vreme zvuka koji se čuje (<see cref="VideoTimeline"/>).
/// </summary>
/// <remarks>
/// <para>
/// Zvuk je sat: pozicija iz snimka plejera, umanjena za kašnjenje izlaza, plus kašnjenje zvuka iz podešavanja. Pauza,
/// premotavanje i crossfade (prelazak na novu pesmu) zato važe i za sliku, bez ičega posebnog. Dok se nova slika
/// otvara, ostaje poslednja slika prethodne pesme.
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

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly VideoForm _form;
    private readonly Form _owner;
    private readonly IVideoSourceFactory _sources;
    private readonly ILoggerFactory _logging;
    private readonly ILogger _logger;
    private readonly System.Windows.Forms.Timer _timer;

    private VideoDecoder? _decoder;

    // Fajl čija se slika prikazuje ili otvara; ostaje i kad se pokaže da slike nema, ili kad je prozor zatvoren, da se
    // isti fajl ne otvara ponovo dok pesma ne promeni.
    private string? _path;
    private long _openVersion;
    private bool _isDisposed;

    public VideoPresenter(IPlayer player, ISettings settings, VideoForm form, Form owner, VideoServices services)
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

        _form.Dismissed += OnDismissed;
        _settings.Changed += OnSettingsChanged;

        _timer = new System.Windows.Forms.Timer { Interval = IdleIntervalMilliseconds };
        _timer.Tick += (_, _) => Update();
        _timer.Start();
    }

    /// <summary>Dekoder slike koja se prikazuje (za testove i dijagnostiku).</summary>
    public VideoDecoder? Decoder => _decoder;

    /// <summary>Alt+V i stavka menija: prikazuje ili sakriva prozor; prikazan ponovo otvara sliku pesme koja svira.</summary>
    public void ToggleWindow()
    {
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

    /// <summary>
    /// Menja kašnjenje zvuka za jedan korak (1 više, −1 manje, 0 nula) i vraća tekst za natpis. Podešavanje se pamti.
    /// </summary>
    public string StepAudioDelay(int direction)
    {
        var current = _settings.GetValue(AudioDelaySetting.Instance);
        var step = _settings.GetValue(AudioDelayStepSetting.Instance);
        var next = VideoTimeline.StepAudioDelay(current, step, direction);
        _settings.Set(AudioDelaySetting.Instance, next);
        return AudioDelayText.Format(next);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _timer.Dispose();
        _form.Dismissed -= OnDismissed;
        _settings.Changed -= OnSettingsChanged;
        CloseDecoder();
    }

    private void Update()
    {
        if (_isDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;
        _form.TrackName = snapshot.Track is { } track ? TrackRowText.GetName(track) : string.Empty;

        var path = VideoTrackPolicy.GetVideoPath(snapshot.Track, snapshot.Status, _settings.GetVideoDisplayMode());
        if (!VideoTrackPolicy.IsSamePath(path, _path))
        {
            CloseDecoder();
            _path = path;
            if (path is null)
            {
                _form.ShowFrame(null, 0);
            }
            else
            {
                _ = OpenAsync(path);
            }
        }

        if (_decoder is not null && _form.Visible)
        {
            var frame = _decoder.GetFrame(GetVideoTime(snapshot));
            _form.ShowFrame(frame, _decoder.Info.DisplayAspectRatio);
        }

        _timer.Interval = _decoder is not null && _form.Visible ? ActiveIntervalMilliseconds : IdleIntervalMilliseconds;
    }

    private TimeSpan GetVideoTime(PlayerSnapshot snapshot) =>
        VideoTimeline.GetVideoTime(snapshot.Position, snapshot.OutputLatency, _settings.GetAudioDelay());

    // Otvaranje (Media Foundation, Direct3D uređaj) traje desetine ms ili više, pa ide van UI niti; rezultat koji je
    // zakasnio (pesma se u međuvremenu promenila) se zatvara.
    private async Task OpenAsync(string path)
    {
        var version = ++_openVersion;
        var options = _settings.GetVideoSourceOptions();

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
        _form.ShowWindow(_owner);
        Update();
    }

    private void CloseDecoder()
    {
        _openVersion++;
        _decoder?.Dispose();
        _decoder = null;
    }

    // Zatvoren prozor ne dekoduje; ista pesma se ne otvara ponovo (vidi _path), sledeća sa slikom otvara prozor.
    private void OnDismissed(object? sender, EventArgs e)
    {
        CloseDecoder();
        _timer.Interval = IdleIntervalMilliseconds;
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (!e.Affects(HardwareVideoDecodingSetting.Instance))
        {
            return;
        }

        // Nov način dekodovanja važi odmah: slika pesme koja svira se otvara ponovo.
        void Reopen()
        {
            if (_isDisposed || _decoder is null)
            {
                return;
            }

            CloseDecoder();
            _path = null;
            Update();
        }

        if (_form.InvokeRequired)
        {
            _form.BeginInvoke(Reopen);
        }
        else
        {
            Reopen();
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Slika: {Path}: {Codec} {Width}x{Height}, {FrameRate:0.##} slika/s, hardversko dekodovanje {IsHardware}.")]
    private static partial void LogOpened(ILogger logger, string path, string codec, int width, int height, double frameRate, bool isHardware);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slika fajla {Path} ne može da se prikaže; pesma ide samo sa zvukom.")]
    private static partial void LogOpenFailed(ILogger logger, string path, Exception exception);
}
