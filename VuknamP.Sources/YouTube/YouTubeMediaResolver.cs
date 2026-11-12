using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VuknamP.Core.Media;
using VuknamP.Sources.YtDlp;

namespace VuknamP.Sources.YouTube;

/// <summary>
/// YouTube pesma se pušta iz keša na disku: ako je već skinuta, odmah; inače je yt-dlp skida
/// (<c>-f bestaudio[ext=m4a]</c>) u keš, pa je engine otvara kao lokalni fajl (seek radi kao kod lokalnih). Isti video se
/// ne skida dvaput istovremeno: zahtevi dele jedno skidanje, a skidanje koje više niko ne čeka se prekida (ostatak
/// <c>.part</c> yt-dlp nastavlja sledeći put). Pošto skidanje traje, kontroler sledeću pesmu priprema ranije
/// (<see cref="PreparationLeadTime"/>), pa se sledeća YouTube pesma skida dok trenutna svira. Posle svakog skidanja keš
/// se svodi na granicu iz podešavanja.
/// </summary>
public sealed partial class YouTubeMediaResolver : IMediaResolver, IDisposable
{
    /// <summary>Koliko ranije kontroler počinje pripremu sledeće pesme (skidanje pesme od nekoliko MB).</summary>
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
    private readonly LinkedList<string> _recent = new();
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _shutdown = new();
    private DateTimeOffset? _lastSignInNotice;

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
            _cache.Touch(path);
            Remember(path);
            return new PlayableMedia(path);
        }

        var download = Join(video, path);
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

    private Download Join(YouTubeLocation video, string path)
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
            }

            download.Waiters++;
            return download;
        }
    }

    private void Leave(Download download)
    {
        lock (_lock)
        {
            download.Waiters--;
            if (download.Waiters == 0 && !download.Task.IsCompleted)
            {
                // Pesmu više niko ne čeka (preskočena, promenjen queue); skidanje se prekida.
                download.Cancel();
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

            LogDownloading(_logger, video.VideoId);
            await _ytDlp.RunAsync(BuildArguments(video, download.Path), DownloadTimeout, download.Token).ConfigureAwait(false);

            if (!File.Exists(download.Path))
            {
                throw new MediaOpenException($"yt-dlp je završio, ali fajl za {video.VideoId} ne postoji.", MediaOpenError.Unreadable);
            }

            _cache.Touch(download.Path);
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
        }

        // Novo skidanje je povećalo keš; ostale pesme se brišu tek posle uspeha, a nova je zaštićena.
        Remember(download.Path);
        TrimCache();
    }

    private static List<string> BuildArguments(YouTubeLocation video, string path) =>
    [
        "-f", AudioFormat,
        "--no-playlist",
        "--no-progress",
        "--no-mtime",
        // '%' u putanji bi yt-dlp čitao kao deo šablona imena.
        "-o", path.Replace("%", "%%", StringComparison.Ordinal),
        "--",
        video.WatchUrl.AbsoluteUri,
    ];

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

    [LoggerMessage(Level = LogLevel.Information, Message = "Skida se YouTube video {VideoId}.")]
    private static partial void LogDownloading(ILogger logger, string videoId);

    [LoggerMessage(Level = LogLevel.Information, Message = "YouTube video {VideoId} je skinut u keš.")]
    private static partial void LogDownloaded(ILogger logger, string videoId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Iz YouTube keša je obrisano {Count} fajlova.")]
    private static partial void LogTrimmed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "YouTube keš nije mogao da se očisti.")]
    private static partial void LogTrimFailed(ILogger logger, Exception exception);

    private sealed class Download(string path, CancellationTokenSource cancellation)
    {
        private CancellationTokenSource? _cancellation = cancellation;

        public string Path { get; } = path;

        public CancellationToken Token { get; } = cancellation.Token;

        public Task Task { get; set; } = Task.CompletedTask;

        // Menja se samo pod bravom resolvera.
        public int Waiters { get; set; }

        public bool IsCancelled { get; private set; }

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
