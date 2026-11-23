namespace VukinamP.Playback.Ordering;

/// <summary>
/// Parametri politike redosleda. Prosleđuju se pri svakom izboru, pa promena podešavanja važi odmah.
/// Novi parametar politike dodaje se ovde, ne kao konstanta u implementaciji.
/// </summary>
public sealed record TrackOrderOptions
{
    public const int MinAntiRepeatCount = 0;
    public const int MaxAntiRepeatCount = RecentTracks.Capacity;
    public const int DefaultAntiRepeatCount = 10;

    private readonly int _antiRepeatCount = DefaultAntiRepeatCount;

    public static TrackOrderOptions Default { get; } = new();

    /// <summary>
    /// Koliko poslednjih odsviranih pesama ne može odmah na početak novog ciklusa (shuffle).
    /// <see cref="MinAntiRepeatCount"/> isključuje pravilo.
    /// </summary>
    public int AntiRepeatCount
    {
        get => _antiRepeatCount;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinAntiRepeatCount);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxAntiRepeatCount);
            _antiRepeatCount = value;
        }
    }
}
