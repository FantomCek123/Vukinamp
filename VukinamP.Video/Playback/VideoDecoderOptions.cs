namespace VukinamP.Video.Playback;

/// <summary>Koliko slika dekoder drži unapred i kad premotava umesto da dekoduje redom.</summary>
public sealed record VideoDecoderOptions
{
    public const int MinQueueCapacity = 1;
    public const int MaxQueueCapacity = 16;

    public static VideoDecoderOptions Default { get; } = new();

    /// <summary>
    /// Koliko dekodovanih slika čeka prikaz. Malo, zbog memorije (slika od 1080p je oko 8 MB), a dovoljno da zastoj
    /// dekodera od par desetina ms ne vidi.
    /// </summary>
    public int QueueCapacity
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinQueueCapacity);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxQueueCapacity);
            field = value;
        }
    } = 3;

    /// <summary>
    /// Kad je slika koja treba da se vidi dalje od ovoga ispred dekodovanog, dekoder premotava (seek, nova pesma od
    /// zapamćene pozicije); bliže se samo dekoduje redom i kasne slike preskaču.
    /// </summary>
    public TimeSpan SeekAheadThreshold
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Koliko vreme sme da ode unazad pre prve slike koja postoji, a da dekoder ne premotava (sitna promena kašnjenja
    /// zvuka samo zadrži trenutnu sliku malo duže).
    /// </summary>
    public TimeSpan BackwardTolerance
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromMilliseconds(100);

    /// <summary>Koliko dekoder čeka kad ima dovoljno slika ili je video završen, pre nove provere.</summary>
    public TimeSpan IdleWait
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromMilliseconds(20);
}
