using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Media;
using VukinamP.Core.Metadata;
using VukinamP.Core.Tracks;

namespace VukinamP.Sources.Metadata;

/// <summary>
/// Učitava metapodatke dodatih pesama u pozadini, jednu po jednu, i javlja ih u grupama (<paramref name="onLoaded"/>),
/// pa se pesme odmah pojave u listi sa imenom fajla, a naslov i trajanje stignu malo kasnije. Ista pesma se ne čita
/// dvaput dok čeka u redu. Samo lokalni fajlovi; YouTube podatke daje yt-dlp (korak 23).
/// </summary>
public sealed partial class TrackMetadataLoader : IAsyncDisposable
{
    /// <summary>Najviše pesama u jednoj grupi; grupa se šalje i ranije, čim red ostane prazan.</summary>
    public const int MaxBatchSize = 100;

    private static readonly TimeSpan IdlePollInterval = TimeSpan.FromMilliseconds(10);

    private readonly ITrackMetadataReader _reader;
    private readonly Action<IReadOnlyList<Track>> _onLoaded;
    private readonly ILogger _logger;
    private readonly Channel<Track> _queue = Channel.CreateUnbounded<Track>(new UnboundedChannelOptions { SingleReader = true });
    private readonly HashSet<TrackId> _pending = [];
    private readonly Lock _pendingLock = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;

    public TrackMetadataLoader(ITrackMetadataReader reader, Action<IReadOnlyList<Track>> onLoaded, ILogger<TrackMetadataLoader>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(onLoaded);

        _reader = reader;
        _onLoaded = onLoaded;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _worker = Task.Run(RunAsync);
    }

    /// <summary>Stavlja pesme u red za čitanje; pesme koje nisu lokalni fajlovi i one koje već čekaju se preskaču.</summary>
    public void Enqueue(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        foreach (var track in tracks)
        {
            if (track?.Location is not LocalFileLocation)
            {
                continue;
            }

            lock (_pendingLock)
            {
                if (!_pending.Add(track.Id))
                {
                    continue;
                }
            }

            _queue.Writer.TryWrite(track);
        }
    }

    /// <summary>
    /// Stavlja u red samo pesme za koje se metapodaci još ne znaju (pri vraćanju sesije). Merilo je trajanje: M3U
    /// plejlista programa ga čuva u #EXTINF za svaku pročitanu pesmu (i bez tagova), pa nepoznato trajanje znači da
    /// pesma nikad nije pročitana, npr. program je zatvoren pre nego što su stigli podaci.
    /// </summary>
    public void EnqueueMissing(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        Enqueue(tracks.Where(IsMissing));
    }

    /// <summary>Da li pesmi nedostaju metapodaci koje čitač daje (vidi <see cref="EnqueueMissing"/>).</summary>
    public static bool IsMissing(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);

        return track.Duration is null;
    }

    /// <summary>Čeka da red bude prazan i da poslednja grupa bude poslata (testovi).</summary>
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            lock (_pendingLock)
            {
                if (_pending.Count == 0)
                {
                    return;
                }
            }

            await Task.Delay(IdlePollInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();
        await _stop.CancelAsync().ConfigureAwait(false);

        try
        {
            await _worker.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Gašenje usred čitanja.
        }

        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        var token = _stop.Token;
        var batch = new List<Track>(MaxBatchSize);
        var done = new List<TrackId>(MaxBatchSize);

        while (await _queue.Reader.WaitToReadAsync(token).ConfigureAwait(false))
        {
            while (done.Count < MaxBatchSize && _queue.Reader.TryRead(out var track))
            {
                token.ThrowIfCancellationRequested();
                done.Add(track.Id);

                var path = ((LocalFileLocation)track.Location).Path;
                if (_reader.Read(path) is { } metadata)
                {
                    var updated = metadata.ApplyTo(track);
                    if (updated != track)
                    {
                        batch.Add(updated);
                    }
                }
                else
                {
                    LogUnreadable(_logger, path);
                }
            }

            Flush(batch, done);
        }
    }

    private void Flush(List<Track> batch, List<TrackId> done)
    {
        if (batch.Count > 0)
        {
            try
            {
                _onLoaded([.. batch]);
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or ObjectDisposedException)
            {
                LogDeliveryFailed(_logger, exception);
            }
        }

        lock (_pendingLock)
        {
            foreach (var id in done)
            {
                _pending.Remove(id);
            }
        }

        batch.Clear();
        done.Clear();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Metapodaci fajla {Path} ne mogu da se pročitaju.")]
    private static partial void LogUnreadable(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Učitani metapodaci nisu mogli da se predaju plejeru.")]
    private static partial void LogDeliveryFailed(ILogger logger, Exception exception);
}
