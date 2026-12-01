using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.Wave;
using VukinamP.Core.Media;
using VukinamP.Ffmpeg;

namespace VukinamP.Audio.Decoding;

/// <summary>
/// Otvara lokalni fajl za dekodovanje: prvo Media Foundation (<see cref="AudioFileOpener"/>, dekoderi iz Windowsa), a
/// kad on ne zna format ili kodek, FFmpeg (<see cref="FfmpegAudioReader"/>). Tako MKV serija sa E-AC3 zvukom, Opus, Ogg,
/// APE i ostali formati koje Windows nema rade, a obični fajlovi idu kao do sada, bez FFmpeg-a.
/// </summary>
/// <remarks>
/// Pamti fajlove koje Media Foundation nije otvorio (putanja, veličina, vreme izmene), pa sledeće otvaranje istog fajla
/// (svako premotavanje) odmah ide na FFmpeg. Bezbedno sa bilo koje niti; blokira (pokretanje programa, a prvi put i
/// preuzimanje FFmpeg-a), pa se zove u pozadini, kao i do sada.
/// </remarks>
public sealed partial class LocalAudioFileOpener
{
    /// <summary>Za koliko fajlova se pamti da idu na FFmpeg.</summary>
    public const int FallbackMemoryCapacity = 256;

    private readonly FfmpegMedia? _ffmpeg;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (long Size, DateTime Modified)> _ffmpegFiles = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="ffmpeg">Rezervni dekoder; null je samo Media Foundation.</param>
    /// <param name="logger">Log za fajlove koji idu na FFmpeg i za neuspehe.</param>
    public LocalAudioFileOpener(FfmpegMedia? ffmpeg, ILogger<LocalAudioFileOpener>? logger = null)
    {
        _ffmpeg = ffmpeg;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>Samo Media Foundation (testovi, i kad FFmpeg nije podešen).</summary>
    public static LocalAudioFileOpener MediaFoundationOnly { get; } = new(ffmpeg: null);

    /// <summary>Otvara fajl; baca <see cref="AudioFileOpenException"/> sa razlogom ako ne uspe.</summary>
    /// <param name="path">Puna putanja lokalnog fajla.</param>
    public WaveStream Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (_ffmpeg is not null && IsKnownFfmpegFile(path))
        {
            return OpenWithFfmpeg(path, mediaFoundationError: null);
        }

        try
        {
            return AudioFileOpener.Open(path);
        }
        catch (AudioFileOpenException exception) when (_ffmpeg is not null && exception.Error == MediaOpenError.UnsupportedFormat)
        {
            return OpenWithFfmpeg(path, exception);
        }
    }

    private FfmpegAudioReader OpenWithFfmpeg(string path, AudioFileOpenException? mediaFoundationError)
    {
        try
        {
            var reader = FfmpegAudioReader.Open(path, _ffmpeg!);
            if (Remember(path))
            {
                LogUsingFfmpeg(_logger, path, reader.Codec, reader.WaveFormat.SampleRate, reader.WaveFormat.Channels);
            }

            return reader;
        }
        catch (FfmpegUnavailableException exception)
        {
            LogFfmpegUnavailable(_logger, path, exception);

            // Pesma se preskače kao i ranije, sa razlogom Media Foundation-a (format nije podržan).
            throw mediaFoundationError is null
                ? new AudioFileOpenException(path, MediaOpenError.UnsupportedFormat, exception)
                : new AudioFileOpenException(path, MediaOpenError.UnsupportedFormat, new AggregateException(mediaFoundationError, exception));
        }
    }

    private bool IsKnownFfmpegFile(string path)
    {
        (long Size, DateTime Modified) known;
        lock (_gate)
        {
            if (!_ffmpegFiles.TryGetValue(path, out known))
            {
                return false;
            }
        }

        return known == ReadStamp(path);
    }

    // Vraća true kad je fajl tek sada zapamćen (log samo prvi put).
    private bool Remember(string path)
    {
        var stamp = ReadStamp(path);
        lock (_gate)
        {
            if (_ffmpegFiles.TryGetValue(path, out var known) && known == stamp)
            {
                return false;
            }

            if (_ffmpegFiles.Count >= FallbackMemoryCapacity)
            {
                _ffmpegFiles.Clear();
            }

            _ffmpegFiles[path] = stamp;
            return true;
        }
    }

    private static (long Size, DateTime Modified) ReadStamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? (info.Length, info.LastWriteTimeUtc) : (-1, default);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (-1, default);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fajl '{Path}' Windows ne ume da dekoduje, pa zvuk ide preko FFmpeg-a ({Codec}, {SampleRate} Hz, {Channels} kanala).")]
    private static partial void LogUsingFfmpeg(ILogger logger, string path, string codec, int sampleRate, int channels);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fajl '{Path}' traži FFmpeg, a FFmpeg nije dostupan.")]
    private static partial void LogFfmpegUnavailable(ILogger logger, string path, Exception exception);
}
