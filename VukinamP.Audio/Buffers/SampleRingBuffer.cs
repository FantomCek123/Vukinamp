namespace VukinamP.Audio.Buffers;

/// <summary>
/// Kružni bafer float uzoraka za jednog proizvođača (dekoder nit) i jednog potrošača (audio nit), bez zaključavanja.
/// Ni upis ni čitanje ne čekaju i ne alociraju: kad nema mesta ili podataka, prebace koliko mogu i vrate broj.
/// </summary>
/// <remarks>
/// <para>
/// Pozicije upisa i čitanja su ukupni brojevi uzoraka od početka (64 bita, ne prelaze se u praksi), a mesto u nizu je
/// ostatak deljenja sa kapacitetom. Zato prazan i pun bafer nisu dvosmisleni i nema "izgubljenog" mesta.
/// </para>
/// <para>
/// <see cref="Write"/> sme da zove samo jedna nit, a <see cref="Read"/> samo jedna (druga) nit. Proizvođač tek posle
/// kopiranja objavi novu poziciju upisa, a potrošač tek posle kopiranja oslobodi mesto, pa nijedna strana ne vidi
/// napola upisane podatke. <see cref="Count"/> i <see cref="FreeCount"/> smeju da se čitaju sa bilo koje niti.
/// </para>
/// </remarks>
public sealed class SampleRingBuffer
{
    private readonly float[] _buffer;

    // Menja ga samo proizvođač.
    private long _writePosition;

    // Menja ga samo potrošač.
    private long _readPosition;

    /// <param name="capacity">Broj uzoraka (ne okvira) koji bafer može da drži.</param>
    public SampleRingBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _buffer = new float[capacity];
    }

    /// <summary>Kapacitet u uzorcima.</summary>
    public int Capacity => _buffer.Length;

    /// <summary>Broj uzoraka koji čekaju čitanje. Sa treće niti je to snimak koji je možda već zastareo.</summary>
    public int Count
    {
        get
        {
            // Prvo čitanje pa upis: razlika tada nikad nije negativna.
            var read = Volatile.Read(ref _readPosition);
            var write = Volatile.Read(ref _writePosition);
            return (int)Math.Clamp(write - read, 0, _buffer.Length);
        }
    }

    /// <summary>Broj uzoraka koji mogu da se upišu.</summary>
    public int FreeCount => _buffer.Length - Count;

    /// <summary>Ukupan broj upisanih uzoraka od pravljenja bafera.</summary>
    public long TotalWritten => Volatile.Read(ref _writePosition);

    /// <summary>Ukupan broj pročitanih uzoraka od pravljenja bafera.</summary>
    public long TotalRead => Volatile.Read(ref _readPosition);

    /// <summary>Upisuje koliko staje (samo proizvođač). Vraća broj upisanih uzoraka.</summary>
    public int Write(ReadOnlySpan<float> source)
    {
        var write = _writePosition;
        var read = Volatile.Read(ref _readPosition);
        var free = _buffer.Length - (int)(write - read);
        var count = Math.Min(free, source.Length);

        if (count <= 0)
        {
            return 0;
        }

        var start = (int)(write % _buffer.Length);
        var firstPart = Math.Min(count, _buffer.Length - start);
        source[..firstPart].CopyTo(_buffer.AsSpan(start, firstPart));
        source[firstPart..count].CopyTo(_buffer.AsSpan(0, count - firstPart));

        // Objava tek posle kopiranja: potrošač ne sme da vidi poziciju pre podataka.
        Volatile.Write(ref _writePosition, write + count);
        return count;
    }

    /// <summary>Čita koliko ima (samo potrošač). Vraća broj pročitanih uzoraka; ostatak odredišta se ne dira.</summary>
    public int Read(Span<float> destination)
    {
        var read = _readPosition;
        var write = Volatile.Read(ref _writePosition);
        var available = (int)(write - read);
        var count = Math.Min(available, destination.Length);

        if (count <= 0)
        {
            return 0;
        }

        var start = (int)(read % _buffer.Length);
        var firstPart = Math.Min(count, _buffer.Length - start);
        _buffer.AsSpan(start, firstPart).CopyTo(destination);
        _buffer.AsSpan(0, count - firstPart).CopyTo(destination[firstPart..]);

        // Mesto se oslobađa tek posle kopiranja: proizvođač ne sme da ga prepiše dok se čita.
        Volatile.Write(ref _readPosition, read + count);
        return count;
    }
}
