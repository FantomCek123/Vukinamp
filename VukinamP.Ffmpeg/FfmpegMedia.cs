using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Ffmpeg.Probing;

namespace VukinamP.Ffmpeg;

/// <summary>
/// Zajedničko za FFmpeg dekodere zvuka i slike: programi (preuzimaju se pri prvoj upotrebi) i opis fajla iz FFprobe-a.
/// Opis se pamti za poslednjih nekoliko fajlova (po putanji, veličini i vremenu izmene), jer svako premotavanje otvara
/// fajl ponovo. Bezbedno sa bilo koje niti; metode blokiraju (pokretanje programa, preuzimanje), pa nikad sa UI niti.
/// </summary>
public sealed partial class FfmpegMedia
{
    /// <summary>Najduže čekanje na FFprobe (fajl na sporom ili mrežnom disku).</summary>
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Za koliko fajlova se pamti opis.</summary>
    public const int ProbeCacheCapacity = 32;

    private readonly IFfmpegLocator _locator;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly LinkedList<(ProbeKey Key, MediaProbe Probe)> _probes = new();

    public FfmpegMedia(IFfmpegLocator locator, ILogger<FfmpegMedia>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(locator);

        _locator = locator;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>Programi spremni za pokretanje; prvi put ih preuzima (može da traje).</summary>
    /// <exception cref="FfmpegUnavailableException">FFmpeg nije mogao da se pripremi.</exception>
    public FfmpegTools GetTools(CancellationToken cancellationToken = default)
    {
        try
        {
            return _locator.GetToolsAsync(cancellationToken).GetAwaiter().GetResult();
        }
        catch (FfmpegUnavailableException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new FfmpegUnavailableException($"FFmpeg nije mogao da se pripremi: {exception.Message}", exception);
        }
    }

    /// <summary>Opis fajla (trajanje, zapisi).</summary>
    /// <exception cref="FfmpegUnavailableException">FFmpeg nije mogao da se pripremi.</exception>
    /// <exception cref="InvalidDataException">FFprobe ne prepoznaje fajl.</exception>
    public MediaProbe Probe(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var key = ProbeKey.For(filePath);
        lock (_gate)
        {
            for (var node = _probes.First; node is not null; node = node.Next)
            {
                if (node.Value.Key == key)
                {
                    _probes.Remove(node);
                    _probes.AddFirst(node);
                    return node.Value.Probe;
                }
            }
        }

        var tools = GetTools();
        var probe = RunProbe(tools, filePath);
        LogProbed(_logger, filePath, probe.Duration, new TrackSummary(probe.Streams));

        lock (_gate)
        {
            _probes.AddFirst((key, probe));
            while (_probes.Count > ProbeCacheCapacity)
            {
                _probes.RemoveLast();
            }
        }

        return probe;
    }

    private static MediaProbe RunProbe(FfmpegTools tools, string filePath)
    {
        using var process = FfmpegProcess.Start(tools.FfprobePath, FfmpegArguments.Probe(filePath));
        var result = process.ReadToEnd(ProbeTimeout)
            ?? throw new InvalidDataException($"FFprobe nije stigao da pročita fajl '{filePath}'.");

        if (result.ExitCode != 0)
        {
            throw new InvalidDataException($"FFprobe ne prepoznaje fajl '{filePath}': {process.ErrorText}");
        }

        try
        {
            return FfprobeJsonParser.Parse(result.Output);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException($"Opis fajla '{filePath}' iz FFprobe-a ne može da se pročita.", exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "FFprobe: {Path}: trajanje {Duration}, zapisi: {Streams}.")]
    private static partial void LogProbed(ILogger logger, string path, TimeSpan duration, TrackSummary streams);

    // Spisak zapisa za log; tekst se pravi tek kad se poruka zaista piše.
    private readonly record struct TrackSummary(IReadOnlyList<ProbedTrack> Tracks)
    {
        public override string ToString() => string.Join(", ", Tracks.Select(track => $"{track.Kind} {track.CodecName}"));
    }

    private readonly record struct ProbeKey(string Path, long Size, DateTime Modified)
    {
        public static ProbeKey For(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists
                    ? new ProbeKey(path.ToUpperInvariant(), info.Length, info.LastWriteTimeUtc)
                    : new ProbeKey(path.ToUpperInvariant(), -1, default);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return new ProbeKey(path.ToUpperInvariant(), -1, default);
            }
        }
    }
}
