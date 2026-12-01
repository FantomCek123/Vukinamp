using VukinamP.Core.Media;
using VukinamP.Ffmpeg;
using VukinamP.Ffmpeg.Probing;
using VukinamP.Video.Frames;

namespace VukinamP.Video.Decoding;

/// <summary>
/// Slika fajla koju Media Foundation ne ume (VP9, AV1, MPEG-2, VC-1, Theora, RealVideo, FLV, WebM, TS...): dekoduje je
/// spoljni FFmpeg i šalje gotove slike BGRX kroz izlaz, umanjene najviše na 1920×1080, sa kvadratnim pikselima i stalnim
/// brojem slika u sekundi, pa je vreme slike <c>n</c> posle premotavanja tačno <c>pozicija + n / brojSlika</c>.
/// </summary>
/// <remarks>
/// Premotavanje gasi FFmpeg, a sledeće čitanje ga pokreće od nove pozicije (FFmpeg sam odbaci slike do nje). Koristi
/// ga jedna nit u isto vreme (dekoder nit iz <see cref="Playback.VideoDecoder"/>).
/// </remarks>
public sealed class FfmpegVideoSource : IVideoFrameSource
{
    /// <summary>Najveća slika koja se prenosi (veće se umanjuju; prozor ionako nije veći od ekrana).</summary>
    public const int MaxWidth = 1920;

    /// <inheritdoc cref="MaxWidth"/>
    public const int MaxHeight = 1080;

    /// <summary>Broj slika u sekundi kad ga fajl ne kaže ili je nemoguć.</summary>
    public const double FallbackFrameRate = 25;

    /// <summary>Najveći broj slika u sekundi koji se prihvata iz fajla (iznad je greška u zapisu).</summary>
    public const double MaxFrameRate = 240;

    private const int DiscardChunkSize = 64 * 1024;

    private readonly string _ffmpegPath;
    private readonly string _filePath;
    private readonly int _streamIndex;
    private readonly bool _useHardwareDecoding;
    private readonly int _frameSize;
    private readonly byte[] _discard = new byte[DiscardChunkSize];
    private FfmpegProcess? _process;
    private TimeSpan _start;
    private long _frameIndex;
    private bool _isEnd;
    private bool _isDisposed;

    private FfmpegVideoSource(string ffmpegPath, string filePath, ProbedTrack stream, TimeSpan duration, bool useHardwareDecoding)
    {
        _ffmpegPath = ffmpegPath;
        _filePath = filePath;
        _streamIndex = stream.Index;
        _useHardwareDecoding = useHardwareDecoding;

        var (width, height) = GetOutputSize(stream.Width, stream.Height, stream.SampleAspectRatio);
        var frameRate = stream.FrameRate is > 0 and <= MaxFrameRate ? stream.FrameRate : FallbackFrameRate;
        _frameSize = width * height * VideoFrame.BytesPerPixel;
        Info = new VideoStreamInfo(
            width,
            height,
            frameRate,
            PixelAspectRatio: 1,
            duration,
            VideoCodecNames.FromFfmpegName(stream.CodecName),
            useHardwareDecoding);
    }

    public VideoStreamInfo Info { get; }

    /// <summary>Otvara video zapis fajla preko FFmpeg-a; null kad fajl nema sliku (samo zvuk ili samo omot).</summary>
    /// <exception cref="VideoOpenException">FFprobe ne prepoznaje fajl ili FFmpeg nije dostupan.</exception>
    public static FfmpegVideoSource? TryOpen(string filePath, VideoSourceOptions options, FfmpegMedia ffmpeg)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(ffmpeg);

        try
        {
            var probe = ffmpeg.Probe(filePath);
            var stream = probe.GetVideoTrack();
            if (stream is null || stream.Width < 1 || stream.Height < 1)
            {
                return null;
            }

            return new FfmpegVideoSource(ffmpeg.GetTools().FfmpegPath, filePath, stream, probe.Duration, options.UseHardwareDecoding);
        }
        catch (Exception exception) when (exception is InvalidDataException or FfmpegUnavailableException)
        {
            throw new VideoOpenException(filePath, MediaOpenError.UnsupportedFormat, exception);
        }
    }

    /// <summary>
    /// Veličina izlazne slike: širina po odnosu piksela (kvadratni pikseli), umanjeno da stane u
    /// <see cref="MaxWidth"/>×<see cref="MaxHeight"/>, parne dimenzije, bar 2×2.
    /// </summary>
    public static (int Width, int Height) GetOutputSize(int width, int height, double sampleAspectRatio)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);

        var displayWidth = width * (sampleAspectRatio > 0 ? sampleAspectRatio : 1);
        var scale = Math.Min(1, Math.Min(MaxWidth / displayWidth, (double)MaxHeight / height));
        return (Even(displayWidth * scale), Even(height * scale));
    }

    public VideoReadResult ReadFrame(TimeSpan discardBefore, VideoFramePool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (_isEnd)
        {
            return VideoReadResult.EndOfStream;
        }

        var process = EnsureProcess();
        var start = GetFrameTime(_frameIndex);
        var end = GetFrameTime(_frameIndex + 1);

        if (end <= discardBefore)
        {
            if (!Discard(process))
            {
                return End();
            }

            _frameIndex++;
            return VideoReadResult.Skipped(start, end);
        }

        var pixels = pool.Rent(_frameSize);
        if (process.ReadFully(pixels.AsSpan(0, _frameSize)) < _frameSize)
        {
            return End();
        }

        _frameIndex++;
        return VideoReadResult.FromFrame(new VideoFrame(pixels, Info.Width, Info.Height, start, end - start));
    }

    public void Seek(TimeSpan position)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        StopProcess();
        _start = position > TimeSpan.Zero ? position : TimeSpan.Zero;
        _frameIndex = 0;
        _isEnd = false;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        StopProcess();
    }

    private static int Even(double value) => Math.Max(2, (int)Math.Round(value / 2) * 2);

    private TimeSpan GetFrameTime(long index) =>
        _start + TimeSpan.FromTicks((long)Math.Round(index * TimeSpan.TicksPerSecond / Info.FrameRate));

    private bool Discard(FfmpegProcess process)
    {
        var remaining = _frameSize;
        while (remaining > 0)
        {
            var chunk = Math.Min(remaining, _discard.Length);
            if (process.ReadFully(_discard.AsSpan(0, chunk)) < chunk)
            {
                return false;
            }

            remaining -= chunk;
        }

        return true;
    }

    private VideoReadResult End()
    {
        _isEnd = true;
        StopProcess();
        return VideoReadResult.EndOfStream;
    }

    private FfmpegProcess EnsureProcess() =>
        _process ??= FfmpegProcess.Start(
            _ffmpegPath,
            FfmpegArguments.DecodeVideo(_filePath, _streamIndex, _start, Info.Width, Info.Height, Info.FrameRate, _useHardwareDecoding));

    private void StopProcess()
    {
        _process?.Dispose();
        _process = null;
    }
}
