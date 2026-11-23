using System.Numerics;
using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Visualization;

/// <summary>
/// Prolazni korak lanca koji zvuk ne menja, nego ga (spojen u mono) upisuje u kružni bafer za vizuelizaciju.
/// Audio nit samo upisuje (bez alokacija i bez brave); UI čita poslednje uzorke sa zadatim kašnjenjem, da prikaz
/// prati zvuk koji se upravo čuje, a ne onaj koji je tek pročitan.
/// </summary>
/// <remarks>
/// Upis i čitanje se ne zaključavaju: ako upis stigne do dela koji se čita, prikaz za jednu sličicu dobije mešavinu
/// starih i novih uzoraka, što se ne vidi. Bafer je dovoljno velik da se to ne desi pri normalnom kašnjenju.
/// </remarks>
public sealed class VisualizationTap : ISampleProvider
{
    private const float MonoScale = 0.5f;

    private readonly ISampleProvider _source;
    private readonly float[] _ring;
    private readonly int _mask;

    // Ukupan broj upisanih okvira; piše samo audio nit.
    private long _written;

    /// <param name="source">Zvuk koji prolazi (stereo, format miksera).</param>
    /// <param name="minimumCapacity">Najmanje okvira koje bafer pamti (kašnjenje plus prozor čitanja).</param>
    public VisualizationTap(ISampleProvider source, int minimumCapacity)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumCapacity, 1);

        _source = source;
        var capacity = (int)BitOperations.RoundUpToPowerOf2((uint)minimumCapacity);
        _ring = new float[capacity];
        _mask = capacity - 1;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>Koliko okvira bafer pamti.</summary>
    public int Capacity => _ring.Length;

    /// <summary>Ukupan broj okvira koji su prošli od početka.</summary>
    public long WrittenFrames => Volatile.Read(ref _written);

    public int Read(float[] buffer, int offset, int count)
    {
        var read = _source.Read(buffer, offset, count);
        var samples = buffer.AsSpan(offset, read);
        var position = _written;

        for (var i = 0; i + 1 < samples.Length; i += MixFormat.Channels)
        {
            _ring[(int)(position & _mask)] = (samples[i] + samples[i + 1]) * MonoScale;
            position++;
        }

        Volatile.Write(ref _written, position);
        return read;
    }

    /// <summary>
    /// Kopira poslednje uzorke koji su prošli pre <paramref name="delayFrames"/> okvira (mono), od starijeg ka novijem.
    /// Mesta za koja još nema zvuka ostaju nula. Bezbedno sa bilo koje niti.
    /// </summary>
    public void CopyLatest(Span<float> destination, int delayFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(delayFrames);
        if (destination.Length + delayFrames > _ring.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(destination), "Prozor i kašnjenje su veći od bafera.");
        }

        var end = Volatile.Read(ref _written) - delayFrames;
        var start = end - destination.Length;

        for (var i = 0; i < destination.Length; i++)
        {
            var position = start + i;
            destination[i] = position < 0 ? 0f : _ring[(int)(position & _mask)];
        }
    }
}
