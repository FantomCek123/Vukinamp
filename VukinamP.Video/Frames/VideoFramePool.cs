namespace VukinamP.Video.Frames;

/// <summary>
/// Nizovi piksela koji se ponovo koriste, da dekoder ne pravi novih 8 MB za svaku sliku od 1080p (GC i memorija).
/// Bezbedno sa bilo koje niti.
/// </summary>
public sealed class VideoFramePool
{
    /// <summary>Koliko slobodnih nizova se čuva; višak ide sakupljaču smeća.</summary>
    public const int DefaultCapacity = 6;

    private readonly Lock _gate = new();
    private readonly Stack<byte[]> _free = new();
    private readonly int _capacity;

    public VideoFramePool(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 0);
        _capacity = capacity;
    }

    /// <summary>Broj slobodnih nizova (za testove).</summary>
    public int FreeCount
    {
        get
        {
            lock (_gate)
            {
                return _free.Count;
            }
        }
    }

    /// <summary>Niz tačno zadate dužine; slobodni nizovi druge dužine (promenjena veličina slike) se odbacuju.</summary>
    public byte[] Rent(int length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);

        lock (_gate)
        {
            while (_free.TryPop(out var array))
            {
                if (array.Length == length)
                {
                    return array;
                }
            }
        }

        return new byte[length];
    }

    /// <summary>Vraća niz okvira; okvir posle toga ne sme da se čita.</summary>
    public void Return(VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        lock (_gate)
        {
            if (_free.Count < _capacity)
            {
                _free.Push(frame.Pixels);
            }
        }
    }
}
