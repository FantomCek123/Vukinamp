using NAudio.Wave;
using VukinamP.Core.Media;
using VukinamP.Ffmpeg;
using VukinamP.Ffmpeg.Probing;

namespace VukinamP.Audio.Decoding;

/// <summary>
/// Zvuk fajla koji Media Foundation ne ume (npr. MKV sa E-AC3, AC3, DTS ili TrueHD zvukom, Opus, Ogg Vorbis, APE,
/// WavPack): dekoduje ga spoljni FFmpeg, a izlaz je sirov IEEE float, u izvornoj frekvenciji. Mono, stereo, 5.1 i 7.1
/// ostaju kakvi jesu (isti redosled kanala kao kod Windowsa, pa ih <c>StereoChannelMixer</c> miksuje kao i ostale), a
/// drugi rasporedi se miksuju u stereo već u FFmpeg-u.
/// </summary>
/// <remarks>
/// Premotavanje (<see cref="Position"/>) gasi FFmpeg, a sledeće čitanje ga pokreće ponovo od nove pozicije. Otvaranje
/// odmah pokreće FFmpeg od početka i čeka prvi zvuk, pa se fajl koji ni FFmpeg ne ume odbija pri otvaranju, kao kod
/// Media Foundation-a. Čita jedna nit u isto vreme (dekoder nit deck-a); može da se otvori na drugoj.
/// </remarks>
public sealed class FfmpegAudioReader : WaveStream
{
    /// <summary>Koliko zvuka se pročita pri otvaranju, kao provera da dekodovanje radi.</summary>
    private const int ProbeFrames = 1_024;

    private const int DefaultSampleRate = 48_000;
    private const int StereoChannels = 2;
    private static readonly int[] NativeChannelCounts = [1, 2, 6, 8];

    private readonly string _ffmpegPath;
    private readonly string _filePath;
    private readonly int _streamIndex;
    private readonly long _length;
    private FfmpegProcess? _process;
    private byte[] _pending = [];
    private int _pendingOffset;
    private int _pendingCount;
    private long _position;
    private bool _isEnd;
    private bool _isDisposed;

    private FfmpegAudioReader(string ffmpegPath, string filePath, ProbedTrack stream, TimeSpan duration)
    {
        _ffmpegPath = ffmpegPath;
        _filePath = filePath;
        _streamIndex = stream.Index;

        var sampleRate = stream.SampleRate > 0 ? stream.SampleRate : DefaultSampleRate;
        var channels = NativeChannelCounts.Contains(stream.Channels) ? stream.Channels : StereoChannels;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        _length = (long)Math.Round(duration.TotalSeconds * sampleRate) * WaveFormat.BlockAlign;
        Codec = stream.CodecName;
    }

    public override WaveFormat WaveFormat { get; }

    /// <summary>Dužina po trajanju koje kaže fajl; nula kad ga ne kaže.</summary>
    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set
        {
            var aligned = Math.Max(0, value - (value % WaveFormat.BlockAlign));
            if (aligned == _position && !_isEnd)
            {
                return;
            }

            StopProcess();
            _position = aligned;
            _isEnd = false;
        }
    }

    /// <summary>Kodek zvuka (<c>eac3</c>, <c>opus</c>...), za log.</summary>
    public string Codec { get; }

    /// <summary>Otvara zvuk fajla preko FFmpeg-a.</summary>
    /// <exception cref="AudioFileOpenException">Fajl nema zvuk ili ni FFmpeg ne ume da ga dekoduje.</exception>
    /// <exception cref="FfmpegUnavailableException">FFmpeg nije mogao da se pripremi.</exception>
    public static FfmpegAudioReader Open(string filePath, FfmpegMedia ffmpeg)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(ffmpeg);

        MediaProbe probe;
        try
        {
            probe = ffmpeg.Probe(filePath);
        }
        catch (InvalidDataException exception)
        {
            throw new AudioFileOpenException(filePath, MediaOpenError.UnsupportedFormat, exception);
        }

        var stream = probe.GetAudioTrack()
            ?? throw new AudioFileOpenException(filePath, MediaOpenError.UnsupportedFormat);

        var reader = new FfmpegAudioReader(ffmpeg.GetTools().FfmpegPath, filePath, stream, probe.Duration);
        try
        {
            reader.Prefetch();
            return reader;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        count -= count % WaveFormat.BlockAlign;
        if (count <= 0 || _isEnd)
        {
            return 0;
        }

        var total = 0;
        if (_pendingCount > 0)
        {
            var fromPending = Math.Min(count, _pendingCount);
            Buffer.BlockCopy(_pending, _pendingOffset, buffer, offset, fromPending);
            _pendingOffset += fromPending;
            _pendingCount -= fromPending;
            total = fromPending;
        }

        if (total < count)
        {
            var process = EnsureProcess();
            total += process.ReadFully(buffer.AsSpan(offset + total, count - total));
        }

        if (total < count)
        {
            _isEnd = true;

            // Nepotpun poslednji okvir (prekinut izlaz) se odbacuje, da kanali ostanu poravnati.
            total -= total % WaveFormat.BlockAlign;
        }

        _position += total;
        return total;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _isDisposed = true;
            StopProcess();
        }

        base.Dispose(disposing);
    }

    // Pokreće FFmpeg od početka i čita prvi zvuk: ako ga nema, fajl ne može da se pusti.
    private void Prefetch()
    {
        var process = EnsureProcess();
        _pending = new byte[ProbeFrames * WaveFormat.BlockAlign];
        _pendingOffset = 0;
        _pendingCount = process.ReadFully(_pending);
        if (_pendingCount == 0)
        {
            var reason = process.ErrorText;
            throw new AudioFileOpenException(
                _filePath,
                MediaOpenError.UnsupportedFormat,
                new InvalidDataException($"FFmpeg nije dao zvuk ({Codec}): {(reason.Length > 0 ? reason : "bez poruke")}"));
        }

        _pendingCount -= _pendingCount % WaveFormat.BlockAlign;
    }

    private FfmpegProcess EnsureProcess()
    {
        if (_process is not null)
        {
            return _process;
        }

        var start = TimeSpan.FromSeconds((double)(_position / WaveFormat.BlockAlign) / WaveFormat.SampleRate);
        _process = FfmpegProcess.Start(
            _ffmpegPath,
            FfmpegArguments.DecodeAudio(_filePath, _streamIndex, start, WaveFormat.Channels, WaveFormat.SampleRate));
        return _process;
    }

    private void StopProcess()
    {
        _pendingCount = 0;
        _pendingOffset = 0;
        _process?.Dispose();
        _process = null;
    }
}
