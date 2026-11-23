using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Media;
using VukinamP.Sources.YtDlp;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// YouTube pesma se pušta iz keša na disku: ako je već skinuta, odmah; inače je yt-dlp skida
/// (<c>-f bestaudio[ext=m4a]</c>) u keš, pa je engine otvara kao lokalni fajl (seek radi kao kod lokalnih). Kad je uvoz
/// upravo pročitao podatke o videu, skidanje ih koristi (<c>--load-info-json</c>) i ne pita YouTube ponovo. Isti video
/// se ne skida dvaput istovremeno: zahtevi dele jedno skidanje, a skidanje koje više niko ne čeka se prekida (osim
/// onog započetog unapred, <see cref="Prefetch"/>). Pošto skidanje traje, kontroler sledeću pesmu priprema ranije
/// (<see cref="PreparationLeadTime"/>). Napredak i stanje keša se vide preko <see cref="GetState"/>. Posle svakog
/// skidanja keš se svodi na granicu iz podešavanja.
/// </summary>
/// <remarks>
/// Puštanje pre kraja skidanja nije moguće bez sopstvenog dekodera: Media Foundation pri otvaranju YouTube m4a (DASH)
/// fajla pročita ceo fajl (provereno eksperimentom), pa se pesma otvara tek kad je skinuta.
/// </remarks>
public sealed partial class YouTubeMediaResolver : IMediaResolver, IMediaDownloadStatus, IMediaPrefetcher, IDisposable
{
    /// <summary>Koliko ranije kontroler počinje pripremu sledeće pesme (upit i skidanje pesme od nekoliko MB).</summary>
    public static readonly TimeSpan DownloadLeadTime = TimeSpan.FromSeconds(60);

    /// <summary>Najduže skidanje jedne pesme (spora veza, dugačak miks).</summary>
    public static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(15);

    /// <summary>Poruka "nisi bot" se korisniku javlja najviše jednom u ovom periodu (svaka sledeća pesma bi je ponovila).</summary>
    public static readonly TimeSpan SignInNoticeInterval = TimeSpan.FromMinutes(10);

    /// <summary>Koliko poslednjih pripremljenih pesama se ne briše iz keša (trenutna, sledeća, ona koja se utišava u crossfade-u).</summary>
    public const int ProtectedRecentCount = 4;

    private const string AudioFormat = "bestaudio[ext=m4a]";

    private readonly IYtDlp _ytDlp;
    private readonly YouTubeAudioCache _cache;
    private readonly Func<long> _getLimitBytes;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly Dictionary<string, Download> _downloads = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _isCached = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _recent = new();
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _shutdown = new();
    private DateTimeOffset? _lastSignInNotice;
    private int _version;

    /// <param name="getLimitBytes">Granica keša u bajtovima (podešavanje); čita se pri svakom čišćenju.</param>
    public YouTubeMediaResolver(
        IYtDlp ytDlp,
        YouTubeAudioCache cache,
        Func<long> getLimitBytes,
        TimeProvider? timeProvider = null,
        ILogger<YouTubeMediaResolver>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(ytDlp);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(getLimitBytes);

        _ytDlp = ytDlp;
        _cache = cache;
        _getLimitBytes = getLimitBytes;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// YouTube traži potvrdu "nisi bot"; poziva se sa pozadinske niti, najviše jednom u
    /// <see cref="SignInNoticeInterval"/>. UI prikazuje poruku.
    /// </summary>
    public event EventHandler? SignInRequired;

    public TimeSpan PreparationLeadTime => DownloadLeadTime;

    public int Version => Volatile.Read(ref _version);

    /// <summary>Broj skidanja u toku (testovi).</summary>
    public int ActiveDownloads
    {
        get
        {
            lock (_lock)
            {
                return _downloads.Count;
            }
        }
    }

    public bool CanResolve(MediaLocation location) => location is YouTubeLocation;

    public MediaDownloadState GetState(MediaLocation location)
    {
        if (location is not YouTubeLocation video)
        {
            return MediaDownloadState.None;
        }

        lock (_lock)
        {
            if (_downloads.TryGetValue(video.VideoId, out var download) && !download.IsCancelled)
            {
                return download.Progress is { } progress
                    ? new MediaDownloadState(MediaDownloadPhase.Downloading, progress)
                    : new MediaDownloadState(MediaDownloadPhase.Connecting);
            }
        }

        return IsCached(video.VideoId)
            ? new MediaDownloadState(MediaDownloadPhase.Downloaded)
            : new MediaDownloadState(MediaDownloadPhase.NotDownloaded);
    }

    public void Prefetch(MediaLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        if (location is not YouTubeLocation video || _shutdown.IsCancellationRequested || IsCached(video.VideoId))
        {
            return;
        }

        var download = Join(video, _cache.GetPath(video.VideoId), pinned: true);

        // Neuspeh se ne prijavljuje ovde (već je u logu); ponavlja se kad pesma zaista zatreba.
        _ = download.Task.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public async Task<PlayableMedia> ResolveAsync(MediaLocation location, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(location);
        ObjectDisposedException.ThrowIf(_shutdown.IsCancellationRequested, this);

        if (location is not YouTubeLocation video)
        {
            throw new ArgumentException($"Lokacija '{location}' nije YouTube video.", nameof(location));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var path = _cache.GetPath(video.VideoId);
        if (File.Exists(path))
        {
            // Pesme skinute pre ove ispravke mogu još imati edit listu.
            RemoveEditList(path, video.VideoId);
            _cache.Touch(path);
            Remember(path);
            return new PlayableMedia(path);
        }

        var download = Join(video, path, pinned: false);
        try
        {
            await download.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Leave(download);
        }

        Remember(path);
        return new PlayableMedia(path);
    }

    /// <summary>Svodi keš na granicu u pozadini (pri pokretanju i kad se granica smanji).</summary>
    public Task TrimCacheInBackground() => Task.Run(TrimCache);

    /// <summary>Svodi keš na granicu iz podešavanja, čuvajući pesme koje se koriste.</summary>
    public void TrimCache()
    {
        string[] protectedPaths;
        lock (_lock)
        {
            protectedPaths = [.. _recent, .. _downloads.Values.Select(download => download.Path)];
        }

        try
        {
            var deleted = _cache.Trim(_getLimitBytes(), protectedPaths);
            if (deleted > 0)
            {
                _isCached.Clear();
                Changed();
                LogTrimmed(_logger, deleted);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogTrimFailed(_logger, exception);
        }
    }

    public void Dispose()
    {
        if (_shutdown.IsCancellationRequested)
        {
            return;
        }

        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    private bool IsCached(string videoId) => _isCached.GetOrAdd(videoId, id => File.Exists(_cache.GetPath(id)));

    private void Changed() => Interlocked.Increment(ref _version);

    private Download Join(YouTubeLocation video, string path, bool pinned)
    {
        lock (_lock)
        {
            if (!_downloads.TryGetValue(video.VideoId, out var download) || download.IsCancelled)
            {
                // Prekinuto skidanje istog videa se prvo gasi, da dva procesa ne pišu u isti .part fajl.
                var previous = download?.Task ?? Task.CompletedTask;
                download = new Download(path, CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token));
                _downloads[video.VideoId] = download;
                var started = download;
                download.Task = Task.Run(() => DownloadAsync(video, started, previous), CancellationToken.None);
                Changed();
            }

            if (pinned)
            {
                download.IsPinned = true;
            }
            else
            {
                download.Waiters++;
            }

            return download;
        }
    }

    private void Leave(Download download)
    {
        lock (_lock)
        {
            download.Waiters--;
            if (download.Waiters == 0 && !download.IsPinned && !download.Task.IsCompleted)
            {
                // Pesmu više niko ne čeka (preskočena, promenjen queue); skidanje se prekida.
                download.Cancel();
                Changed();
            }
        }
    }

    private async Task DownloadAsync(YouTubeLocation video, Download download, Task previous)
    {
        try
        {
            await previous.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
                .ConfigureAwait(false);
            download.Token.ThrowIfCancellationRequested();

            var useInfo = _cache.HasFreshInfo(video.VideoId);
            LogDownloading(_logger, video.VideoId, useInfo);
            try
            {
                await RunDownloadAsync(video, download, useInfo).ConfigureAwait(false);
            }
            catch (YtDlpException exception) when (useInfo && exception.Kind != YtDlpErrorKind.BotCheck)
            {
                // Sačuvani linkovi su možda istekli; jednom ispočetka, sa novim upitom.
                LogInfoFallback(_logger, video.VideoId, exception.Message);
                _cache.DeleteInfo(video.VideoId);
                await RunDownloadAsync(video, download, useInfo: false).ConfigureAwait(false);
            }

            if (!File.Exists(download.Path))
            {
                throw new MediaOpenException($"yt-dlp je završio, ali fajl za {video.VideoId} ne postoji.", MediaOpenError.Unreadable);
            }

            RemoveEditList(download.Path, video.VideoId);
            _cache.Touch(download.Path);
            _cache.DeleteInfo(video.VideoId);
            _isCached[video.VideoId] = true;
            LogDownloaded(_logger, video.VideoId);
        }
        catch (YtDlpException exception)
        {
            if (exception.Kind == YtDlpErrorKind.BotCheck)
            {
                NotifySignInRequired();
            }

            throw new MediaOpenException($"YouTube video {video.VideoId}: {exception.Message}", ToMediaError(exception.Kind), exception);
        }
        finally
        {
            lock (_lock)
            {
                if (_downloads.TryGetValue(video.VideoId, out var current) && ReferenceEquals(current, download))
                {
                    _downloads.Remove(video.VideoId);
                }
            }

            download.DisposeCancellation();
            Changed();
        }

        // Novo skidanje je povećalo keš; ostale pesme se brišu tek posle uspeha, a nova je zaštićena.
        Remember(download.Path);
        TrimCache();
    }

    private Task<string> RunDownloadAsync(YouTubeLocation video, Download download, bool useInfo)
    {
        download.Progress = null;
        return _ytDlp.RunAsync(
            BuildArguments(video, download.Path, useInfo ? _cache.GetInfoPath(video.VideoId) : null),
            DownloadTimeout,
            line =>
            {
                if (YtDlpProgress.TryParse(line, out var fraction))
                {
                    download.Progress = fraction;
                    Changed();
                }
            },
            download.Token);
    }

    // Media Foundation ne pušta DASH m4a sa edit listom (vidi Mp4EditListPatcher); neuspeh ide u log, a pesma se ipak pokušava.
    private void RemoveEditList(string path, string videoId)
    {
        try
        {
            if (Mp4EditListPatcher.Patch(path) > 0)
            {
                LogEditListRemoved(_logger, videoId);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogEditListFailed(_logger, videoId, exception);
        }
    }

    private static List<string> BuildArguments(YouTubeLocation video, string path, string? infoPath)
    {
        List<string> arguments =
        [
            "-f", AudioFormat,
            "--no-playlist",
            "--newline",
            "--progress-template", YtDlpProgress.Template,
            "--no-mtime",
            // '%' u putanji bi yt-dlp čitao kao deo šablona imena.
            "-o", EscapeTemplate(path),
        ];

        if (infoPath is not null)
        {
            arguments.AddRange(["--load-info-json", infoPath]);
        }
        else
        {
            arguments.AddRange(["--", video.WatchUrl.AbsoluteUri]);
        }

        return arguments;
    }

    private static string EscapeTemplate(string path) => path.Replace("%", "%%", StringComparison.Ordinal);

    private static MediaOpenError ToMediaError(YtDlpErrorKind kind) =>
        kind == YtDlpErrorKind.Unavailable ? MediaOpenError.NotFound : MediaOpenError.Unavailable;

    private void Remember(string path)
    {
        lock (_lock)
        {
            _recent.Remove(path);
            _recent.AddFirst(path);
            while (_recent.Count > ProtectedRecentCount)
            {
                _recent.RemoveLast();
            }
        }
    }

    private void NotifySignInRequired()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_lastSignInNotice is { } last && now - last < SignInNoticeInterval)
            {
                return;
            }

            _lastSignInNotice = now;
        }

        SignInRequired?.Invoke(this, EventArgs.Empty);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Skida se YouTube video {VideoId} (sačuvani podaci o videu: {UsesInfo}).")]
    private static partial void LogDownloading(ILogger logger, string videoId, bool usesInfo);

    [LoggerMessage(Level = LogLevel.Information, Message = "Skidanje videa {VideoId} iz sačuvanih podataka nije uspelo ({Message}); pokušava se sa novim upitom.")]
    private static partial void LogInfoFallback(ILogger logger, string videoId, string message);

    [LoggerMessage(Level = LogLevel.Information, Message = "YouTube video {VideoId} je skinut u keš.")]
    private static partial void LogDownloaded(ILogger logger, string videoId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Iz fajla videa {VideoId} je uklonjena edit lista (Media Foundation je ne podržava u DASH m4a).")]
    private static partial void LogEditListRemoved(ILogger logger, string videoId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Edit lista iz fajla videa {VideoId} nije mogla da se ukloni.")]
    private static partial void LogEditListFailed(ILogger logger, string videoId, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Iz YouTube keša je obrisano {Count} fajlova.")]
    private static partial void LogTrimmed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "YouTube keš nije mogao da se očisti.")]
    private static partial void LogTrimFailed(ILogger logger, Exception exception);

    private sealed class Download(string path, CancellationTokenSource cancellation)
    {
        private CancellationTokenSource? _cancellation = cancellation;
        private double _progress = double.NaN;

        public string Path { get; } = path;

        public CancellationToken Token { get; } = cancellation.Token;

        public Task Task { get; set; } = Task.CompletedTask;

        // Menjaju se samo pod bravom resolvera.
        public int Waiters { get; set; }

        public bool IsPinned { get; set; }

        public bool IsCancelled { get; private set; }

        /// <summary>Skinuti deo (0–1), ili null dok bajtovi ne počnu da stižu; piše nit koja čita izlaz yt-dlp-a.</summary>
        public double? Progress
        {
            get => Volatile.Read(ref _progress) is var value && double.IsNaN(value) ? null : value;
            set => Volatile.Write(ref _progress, value ?? double.NaN);
        }

        public void Cancel()
        {
            IsCancelled = true;
            try
            {
                _cancellation?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Skidanje se upravo završilo.
            }
        }

        public void DisposeCancellation() => Interlocked.Exchange(ref _cancellation, null)?.Dispose();
    }
}
