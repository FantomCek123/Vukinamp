using System.Buffers.Binary;
using NAudio.Wave;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Sintetički izvor za deck: IEEE float, uzorci iz funkcije (okvir, kanal). Može da čeka na kapiji (spor disk),
/// da pukne posle zadatog broja okvira (oštećen fajl) i da ne podržava premotavanje.
/// </summary>
internal sealed class TestWaveStream : WaveStream
{
    private readonly Func<long, int, float> _sample;
    private readonly long _frames;
    private long _position;
    private volatile bool _isDisposed;

    public TestWaveStream(int sampleRate, int channels, long frames, Func<long, int, float> sample)
    {
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        _frames = frames;
        _sample = sample;
    }

    public override WaveFormat WaveFormat { get; }

    public override long Length => _frames * WaveFormat.BlockAlign;

    public override long Position
    {
        get => _position;
        set => _position = Math.Clamp(value - (value % WaveFormat.BlockAlign), 0, Length);
    }

    public override bool CanSeek => Seekable;

    /// <summary>Da li izvor podržava premotavanje.</summary>
    public bool Seekable { get; init; } = true;

    /// <summary>Ako postoji, svako čitanje čeka dok kapija nije otvorena.</summary>
    public ManualResetEventSlim? Gate { get; init; }

    /// <summary>Posle ovoliko okvira čitanje baca <see cref="IOException"/>.</summary>
    public long? FailAfterFrames { get; init; }

    public bool IsDisposed => _isDisposed;

    /// <summary>Ime niti poslednjeg čitanja.</summary>
    public string? LastReadThreadName { get; private set; }

    /// <summary>Uzorak koji je vrednost svog indeksa u izvoru (okvir · kanali + kanal), pa se redosled proverava tačno.</summary>
    public static TestWaveStream Counter(int sampleRate, int channels, long frames, ManualResetEventSlim? gate = null) =>
        new(sampleRate, channels, frames, (frame, channel) => (frame * channels) + channel) { Gate = gate };

    /// <summary>
    /// Rampa: uzorak u oba kanala je redni broj okvira puta <paramref name="scale"/>, pa se iz zvuka na izlazu tačno
    /// vidi sa koje pozicije pesme dolazi, a vrednosti ostaju ispod plafona limitera.
    /// </summary>
    public static TestWaveStream Ramp(int sampleRate, long frames, double scale, ManualResetEventSlim? gate = null) =>
        new(sampleRate, 2, frames, (frame, _) => (float)(frame * scale)) { Gate = gate };

    /// <summary>Sinus iste frekvencije u svim kanalima.</summary>
    public static TestWaveStream Sine(int sampleRate, int channels, long frames, double frequency, double amplitude) =>
        new(sampleRate, channels, frames, (frame, _) => (float)(amplitude * Math.Sin(2 * Math.PI * frequency * frame / sampleRate)));

    public override int Read(byte[] buffer, int offset, int count)
    {
        Gate?.Wait();
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        LastReadThreadName = Thread.CurrentThread.Name;

        var blockAlign = WaveFormat.BlockAlign;
        var channels = WaveFormat.Channels;
        var frame = _position / blockAlign;

        if (FailAfterFrames is { } failAfter && frame >= failAfter)
        {
            throw new IOException("Sintetički izvor je pukao.");
        }

        var end = Math.Min(_frames, FailAfterFrames ?? long.MaxValue);
        var frames = (int)Math.Min(count / blockAlign, end - frame);

        for (var i = 0; i < frames; i++)
        {
            for (var channel = 0; channel < channels; channel++)
            {
                var index = offset + (i * blockAlign) + (channel * sizeof(float));
                BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(index, sizeof(float)), _sample(frame + i, channel));
            }
        }

        _position += (long)frames * blockAlign;
        return frames * blockAlign;
    }

    protected override void Dispose(bool disposing)
    {
        _isDisposed = true;
        base.Dispose(disposing);
    }
}
