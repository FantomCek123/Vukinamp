using System.Diagnostics;
using Microsoft.Extensions.Logging;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Playback.Settings;
using VukinamP.UI.PlaylistWindow;
using VukinamP.Sources.Subtitles;
using VukinamP.UI.Settings;
using VukinamP.Video.Decoding;
using VukinamP.Video.Playback;
using VukinamP.Video.Settings;
using VukinamP.Video.Subtitles;

namespace VukinamP.UI.VideoWindow;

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

    // Tekst pesme bez slike: dovoljno često da stih krene na vreme, a ređe od slike.
    private const int LyricsIntervalMilliseconds = 50;

    /// <summary>Najveće kašnjenje titlova u oba smera (10 minuta; titlovi za drugo izdanje filma znaju da kasne minutima).</summary>
    public const int MaxSubtitleDelayMilliseconds = 600_000;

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
    private readonly SubtitleSearchService? _online;
    private readonly string? _subtitlesFolder;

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

    // Titlovi videa koji se prikazuje. Ručno izabrani titlovi (po videu) i kašnjenje (po fajlu titlova) važe dok program
    // radi, pa se vraćaju kad se isti video pusti ponovo.
    private readonly Dictionary<string, string> _chosenSubtitles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _subtitleDelays = new(StringComparer.OrdinalIgnoreCase);
    private SubtitleTrack? _subtitles;
    private string? _subtitlePath;
    private long _subtitleVersion;

    /// <param name="openOptions">Otvara Preferences na strani "Video" (stavka "Video options…"); bez nje stavke nema.</param>
    /// <param name="saveFile">Čuva kopiju fajla koji svira (stavka "Save file…", Ctrl+S); bez nje stavke nema.</param>
    public VideoPresenter(
        IPlayer player,
        ISettings settings,
        VideoForm form,
        Form owner,
        VideoServices services,
        Action? openOptions = null,
        Action? saveFile = null)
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
        _online = services.OnlineSubtitles;
        _subtitlesFolder = services.SubtitlesFolder;
        _menu = new VideoMenu(this, openOptions is not null, saveFile);

        _form.Dismissed += OnDismissed;
        _form.MenuRequested += OnMenuRequested;
        _form.SeekRequested += OnSeekRequested;
        _form.VolumeRequested += OnVolumeRequested;
        _form.SubtitleFileDropped += OnSubtitleFileDropped;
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

    /// <summary>"Always on top" je jedno podešavanje za sve prozore programa.</summary>
    public bool IsAlwaysOnTop => _settings.GetValue(AlwaysOnTopSetting.Instance);

    public VideoAspectRatio AspectRatio => _settings.GetVideoAspectRatio();

    public int AudioDelayMilliseconds => _settings.GetValue(AudioDelaySetting.Instance);

    /// <summary>Fajl titlova videa koji se prikazuje; null kad titlova nema.</summary>
    public string? SubtitlePath => _subtitlePath;

    /// <summary>Titlovi videa koji se prikazuje; null kad ih nema.</summary>
    public SubtitleTrack? Subtitles => _subtitles;

    public bool AreSubtitlesShown => _settings.GetValue(ShowSubtitlesSetting.Instance);

    /// <summary>Kašnjenje učitanih titlova (pozitivno: titlovi kasnije); 0 bez titlova.</summary>
    public int SubtitleDelayMilliseconds => _subtitlePath is null ? 0 : _subtitleDelays.GetValueOrDefault(_subtitlePath);

    /// <summary>Da li sada svira video kome mogu da se daju titlovi.</summary>
    public bool CanLoadSubtitles => _path is not null;

    /// <summary>Servisi za "Check for subtitles online" (prazno kad pretraga na internetu nije uključena).</summary>
    public IReadOnlyList<ISubtitleProvider> OnlineProviders => _online?.Providers ?? [];

    /// <summary>
    /// Pesma koja svira nema sliku (ili je prozor ne otvara): na internetu se traži tekst pesme, ne titlovi.
    /// </summary>
    public bool IsSongWithoutPicture => _path is not null && _info is null && !_isOpening;

    /// <summary>Poslednje učitavanje titlova (za testove); završeno kad ga nema.</summary>
    public Task SubtitleLoading { get; private set; } = Task.CompletedTask;

    /// <summary>Folder za "Take snapshot" (podrazumevano <c>Pictures\VukinamP</c>; testovi zadaju svoj).</summary>
    public string SnapshotFolder { get; set; } = VideoSnapshotWriter.DefaultFolder;

    /// <summary>Meni prozora (za testove).</summary>
    public VideoMenu Menu => _menu;

    /// <summary>
    /// Korisnik je zatvorio prozor (krstić, Alt+V, meni): pesme sa slikom ga ne otvaraju same dok ga ne uključi (Alt+V,
    /// meni). Pamti se u sesiji; composition root ga postavlja pri pokretanju.
    /// </summary>
    public bool IsClosedByUser { get; set; }

    /// <summary>
    /// Alt+V i stavka menija: sakriva prozor (i isključuje samo otvaranje), ili ga prikazuje (i ponovo uključuje) i
    /// otvara sliku pesme koja svira.
    /// </summary>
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
            // Pre sakrivanja, da raspored za sesiju (prati vidljivost) već vidi da je prozor isključen.
            IsClosedByUser = true;
            _form.Hide();
            OnDismissed(this, EventArgs.Empty);
            return;
        }

        IsClosedByUser = false;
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

    /// <summary>
    /// Pomera titlove za jedan korak (1 kasnije, −1 ranije, 0 nula) i vraća tekst za natpis. Kašnjenje se pamti za fajl
    /// titlova dok program radi.
    /// </summary>
    public string StepSubtitleDelay(int direction)
    {
        if (_subtitlePath is not { } path)
        {
            ShowNotice(VideoText.NoSubtitles);
            return VideoText.NoSubtitles;
        }

        var step = _settings.GetValue(SubtitleDelayStepSetting.Instance);
        var next = direction == 0
            ? 0
            : Math.Clamp(SubtitleDelayMilliseconds + (Math.Sign(direction) * step), -MaxSubtitleDelayMilliseconds, MaxSubtitleDelayMilliseconds);
        _subtitleDelays[path] = next;

        var text = AudioDelayText.FormatSubtitle(next);
        ShowNotice(text);
        Update();
        return text;
    }

    /// <summary>Stavka menija "Show subtitles": uključuje ili isključuje titlove (podešavanje), uz natpis na slici.</summary>
    public void ToggleSubtitles()
    {
        var isOn = !AreSubtitlesShown;
        _settings.Set(ShowSubtitlesSetting.Instance, isOn);
        ShowNotice(isOn ? VideoText.SubtitlesOn : VideoText.SubtitlesOff);
        Update();
    }

    /// <summary>"Load subtitles…": dijalog za izbor fajla titlova za video koji svira.</summary>
    public void ChooseSubtitles()
    {
        if (_path is not { } video)
        {
            ShowNotice(VideoText.NoVideo);
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = VideoText.LoadSubtitlesTitle,
            Filter = SubtitleFile.DialogFilter,
            InitialDirectory = Path.GetDirectoryName(video) ?? string.Empty,
            CheckFileExists = true,
        };

        IWin32Window owner = _form.Visible ? _form : _owner;
        if (dialog.ShowDialog(owner) == DialogResult.OK)
        {
            _ = LoadSubtitlesAsync(dialog.FileName);
        }
    }

    /// <summary>
    /// Titlovi iz zadatog fajla za video koji svira (dijalog, prevlačenje); važe za taj video dok program radi. Vraća da
    /// li su učitani.
    /// </summary>
    public Task<bool> LoadSubtitlesAsync(string subtitlePath)
    {
        ArgumentNullException.ThrowIfNull(subtitlePath);

        if (_path is not { } video)
        {
            ShowNotice(VideoText.NoVideo);
            return Task.FromResult(false);
        }

        _chosenSubtitles[video] = subtitlePath;
        return TrackLoading(LoadSubtitlesForAsync(video, subtitlePath));
    }

    /// <summary>
    /// "Check for subtitles online": prozor sa rezultatima izabranog servisa (null: svi servisi za ovu vrstu pesme),
    /// pretraga kreće odmah.
    /// </summary>
    public void SearchSubtitlesOnline(ISubtitleProvider? provider) =>
        OpenSubtitleSearch(provider is null ? null : [provider], searchWhenShown: true);

    /// <summary>"Find subtitles manually…": isti prozor, ali korisnik prvo proveri naziv, sezonu, epizodu i jezik.</summary>
    public void FindSubtitlesManually() => OpenSubtitleSearch(null, searchWhenShown: false);

    /// <summary>
    /// Upit za pretragu na internetu: za video naziv, sezona i epizoda iz imena fajla i fajl za otisak; za pesmu izvođač,
    /// naslov i trajanje iz tagova. Jezici su iz podešavanja.
    /// </summary>
    public SubtitleSearchRequest CreateSearchRequest(string mediaPath, Track? track, bool isSong)
    {
        ArgumentNullException.ThrowIfNull(mediaPath);

        var languages = _settings.GetSubtitleLanguages();
        if (isSong)
        {
            var artist = track?.Artist ?? string.Empty;
            var title = track is { Title.Length: > 0 } ? track.Title : Path.GetFileNameWithoutExtension(mediaPath);
            return new SubtitleSearchRequest
            {
                Query = artist.Length > 0 ? $"{artist} - {title}" : title,
                Artist = artist,
                Title = title,
                Duration = track?.Duration ?? _player.Snapshot.Duration,
                Languages = languages,
            };
        }

        var release = ReleaseName.Parse(mediaPath);
        return new SubtitleSearchRequest
        {
            Query = release.Title,
            Season = release.Season,
            Episode = release.Episode,
            FilePath = mediaPath,
            Languages = languages,
        };
    }

    /// <summary>
    /// Skinut titl: čuva se pored videa (<c>film.sr.srt</c>, <c>pesma.lrc</c>; ako tamo ne može, u folder titlova
    /// programa) i uključuje se za taj video. Vraća putanju fajla ili null kad čuvanje ne uspe.
    /// </summary>
    public async Task<string?> SaveDownloadedSubtitlesAsync(string mediaPath, SubtitleSearchResult result, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(mediaPath);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(content);

        var suffix = result.Language is { } language ? SubtitleLanguages.Get(language)?.FileSuffix : null;
        var folder = _subtitlesFolder;
        string saved;
        try
        {
            saved = await Task.Run(() => DownloadedSubtitles.Save(mediaPath, suffix, result.Format, content, folder)).ConfigureAwait(true);
        }
        catch (IOException exception)
        {
            LogSubtitlesNotSaved(_logger, mediaPath, exception);
            return null;
        }

        LogSubtitlesDownloaded(_logger, result.Provider.Name, saved);
        if (_isDisposed)
        {
            return saved;
        }

        // Pesma se možda promenila dok je prozor bio otvoren: titl ostaje zapamćen za svoj video.
        if (VideoTrackPolicy.IsSamePath(_path, mediaPath))
        {
            await LoadSubtitlesAsync(saved).ConfigureAwait(true);
        }
        else
        {
            _chosenSubtitles[mediaPath] = saved;
            TurnOnSubtitles();
        }

        return saved;
    }

    /// <summary>Stavka menija: svi prozori programa uvek na vrhu (zajedničko podešavanje), uz natpis na slici.</summary>
    public void ToggleAlwaysOnTop()
    {
        var isOn = !IsAlwaysOnTop;
        _settings.Set(AlwaysOnTopSetting.Instance, isOn);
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
        _form.SubtitleFileDropped -= OnSubtitleFileDropped;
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
            _form.ShowSubtitle(GetSubtitleText(time));
        }
        else if (_decoder is null)
        {
            // Pesma bez slike: tekst pesme (.lrc) ispod naziva, po zvuku koji se čuje (kašnjenje zvuka je za sliku).
            _form.ShowSubtitle(_form.Visible && !_isOpening && _subtitles is not null
                ? GetSubtitleText(VideoTimeline.GetVideoTime(snapshot.Position, snapshot.OutputLatency, TimeSpan.Zero))
                : null);
        }

        UpdateFade(snapshot.Status, elapsed);
        ShowPendingTitle();

        _previousPosition = snapshot.Position;
        _previousDuration = snapshot.Duration;
        _previousStatus = snapshot.Status;

        var isActive = (_decoder is not null || _fadingDecoder is not null) && _form.IsPictureVisible;
        var hasLyrics = _decoder is null && _subtitles is not null && _form.Visible;
        _timer.Interval = isActive ? ActiveIntervalMilliseconds : hasLyrics ? LyricsIntervalMilliseconds : IdleIntervalMilliseconds;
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

        // Titlovi nove pesme: ručno izabrani za nju, ili fajl istog imena pored nje.
        ClearSubtitles();
        if (path is not null)
        {
            TrackLoading(LoadSubtitlesForAsync(path, chosen: null));
        }
        if (path is null || _fade is not null)
        {
            _form.ShowFrame(null, 0);
        }

        // Prozor koji je korisnik zatvorio ostaje zatvoren, pa se slika i ne otvara (samo zvuk).
        if (path is not null && !IsClosedByUser)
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

    /// <summary>Kratak natpis na slici (kad se prozor vidi), npr. ishod Ctrl+S.</summary>
    public void ShowNotice(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (_form.Visible)
        {
            _form.ShowOsd(text, VideoOsd.NoticeDuration);
        }
    }

    private double GetDisplayAspect(VideoStreamInfo info) =>
        VideoLayout.GetDisplayAspect(AspectRatio, info.DisplayAspectRatio);

    private TimeSpan GetVideoTime(PlayerSnapshot snapshot) =>
        VideoTimeline.GetVideoTime(snapshot.Position, snapshot.OutputLatency, _settings.GetAudioDelay());

    // Titl za trenutak slike koja se vidi; kašnjenje titlova pomera njihovu vremensku osu (pozitivno: kasnije).
    private string? GetSubtitleText(TimeSpan videoTime) =>
        _subtitles is { } subtitles && AreSubtitlesShown
            ? subtitles.GetText(videoTime - TimeSpan.FromMilliseconds(SubtitleDelayMilliseconds))
            : null;

    // Titl koji je korisnik upravo skinuo, izabrao ili prevukao mora odmah da se vidi: uključuje "Show subtitles" ako je
    // bio isključen (ranije je skinut titl ostajao nevidljiv). Titl koji se sam nađe pored videa poštuje podešavanje.
    private void TurnOnSubtitles()
    {
        if (!AreSubtitlesShown)
        {
            _settings.Set(ShowSubtitlesSetting.Instance, true);
        }
    }

    private void ClearSubtitles()
    {
        _subtitleVersion++;
        _subtitles = null;
        _subtitlePath = null;
        _form.ShowSubtitle(null);
    }

    private Task<bool> TrackLoading(Task<bool> loading)
    {
        SubtitleLoading = loading;
        return loading;
    }

    // Čitanje fajla ide van UI niti. Bez izabranog fajla traži se fajl istog imena pored videa (bez natpisa); izabran fajl
    // koji ne može da se pročita javlja grešku na slici. Rezultat za video koji više ne svira se odbacuje.
    private async Task<bool> LoadSubtitlesForAsync(string videoPath, string? chosen)
    {
        var version = ++_subtitleVersion;
        var file = chosen ?? _chosenSubtitles.GetValueOrDefault(videoPath);
        var encoding = _settings.GetSubtitleEncoding();
        string? found;
        SubtitleTrack? track;
        try
        {
            (found, track) = await Task.Run(() =>
            {
                var path = file ?? SubtitleFile.FindFor(videoPath);
                return path is null ? ((string?)null, (SubtitleTrack?)null) : (path, SubtitleFile.Load(path, encoding));
            }).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Titlovi koji ne mogu da se pročitaju ne smeju da ometaju video; razlog ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            if (_isDisposed || version != _subtitleVersion)
            {
                return false;
            }

            LogSubtitlesFailed(_logger, file ?? videoPath, exception);
            if (chosen is not null)
            {
                _chosenSubtitles.Remove(videoPath);
                ShowNotice(VideoText.SubtitlesFailed);
            }

            return false;
        }

        if (_isDisposed || version != _subtitleVersion || found is null || track is null)
        {
            return false;
        }

        _subtitles = track;
        _subtitlePath = found;
        LogSubtitlesLoaded(_logger, found, track.Count);
        if (chosen is not null)
        {
            TurnOnSubtitles();
            ShowNotice(VideoText.FormatSubtitlesLoaded(found));
        }

        Update();
        return true;
    }

    private void OpenSubtitleSearch(IReadOnlyList<ISubtitleProvider>? providers, bool searchWhenShown)
    {
        if (_online is null)
        {
            return;
        }

        if (_path is not { } media)
        {
            ShowNotice(VideoText.NoVideo);
            return;
        }

        var isSong = IsSongWithoutPicture;
        var request = CreateSearchRequest(media, _player.Snapshot.Track, isSong);
        using var window = new SubtitleSearchForm(
            _online,
            request,
            providers ?? _online.GetProvidersFor(isSong),
            isSong,
            searchWhenShown,
            (result, content) => SaveDownloadedSubtitlesAsync(media, result, content));
        window.TopMost = _form.TopMost;
        IWin32Window owner = _form.Visible ? _form : _owner;
        window.ShowDialog(owner);
    }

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

    // Nova pesma sa slikom: prozor (stalne veličine) ili ceo ekran, po podešavanju. Ko gleda preko celog ekrana ostaje na
    // njemu, a minimizovan prozor ostaje minimizovan (EnterFullscreen ga ne dira).
    private void ApplyStartSize()
    {
        _form.ShowWindow(_owner);
        if (_settings.GetValue(VideoStartSizeSetting.Instance) == VideoStartSize.Fullscreen)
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

    // Zatvoren prozor ne dekoduje i ostaje zatvoren i za sledeće pesme sa slikom, dok ga korisnik ne uključi (Alt+V,
    // meni); zahtev korisnika posle koraka 34.
    private void OnDismissed(object? sender, EventArgs e)
    {
        IsClosedByUser = true;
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

    private void OnSubtitleFileDropped(object? sender, string path) => _ = LoadSubtitlesAsync(path);

    private void ApplyWindowSettings()
    {
        _form.TopMost = _settings.GetValue(AlwaysOnTopSetting.Instance);
        _form.OsdAtTop = _settings.GetValue(TrackTitlePositionSetting.Instance) == VideoTitlePosition.Top;
        _form.ShowFullscreenControls = _settings.GetValue(FullscreenControlsSetting.Instance);
        _form.SubtitleStyle = _settings.GetSubtitleStyle();
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        var reopen = e.Affects(HardwareVideoDecodingSetting.Instance);
        var reloadSubtitles = e.Affects(SubtitleEncodingSetting.Instance);
        var window = e.Affects(AlwaysOnTopSetting.Instance)
            || e.Affects(TrackTitlePositionSetting.Instance)
            || e.Affects(FullscreenControlsSetting.Instance)
            || SubtitleSettings.AffectsStyle(e);
        if (!reopen && !window && !reloadSubtitles)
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

            // Druga kodna strana: titlovi videa koji svira se čitaju ponovo (kašnjenje ostaje, vezano je za fajl).
            if (reloadSubtitles && _path is { } video)
            {
                ClearSubtitles();
                TrackLoading(LoadSubtitlesForAsync(video, chosen: null));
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Titlovi: {Path} ({Count} titlova).")]
    private static partial void LogSubtitlesLoaded(ILogger logger, string path, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Titlovi {Path} ne mogu da se pročitaju.")]
    private static partial void LogSubtitlesFailed(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Titl sa {Provider} sačuvan: {Path}.")]
    private static partial void LogSubtitlesDownloaded(ILogger logger, string provider, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skinut titl za {Path} nije sačuvan.")]
    private static partial void LogSubtitlesNotSaved(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Snimak slike sačuvan: {Path}.")]
    private static partial void LogSnapshotSaved(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Snimak slike nije sačuvan u {Folder}.")]
    private static partial void LogSnapshotFailed(ILogger logger, string folder, Exception exception);
}
