namespace VukinamP.Playback.Session;

/// <summary>Parametri periodičnog čuvanja sesije; menjaju se preko <see cref="PeriodicSessionSaver.UpdateOptions"/>.</summary>
public sealed record SessionSaveOptions
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan MaxInterval = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);

    public static SessionSaveOptions Default { get; } = new();

    /// <summary>Koliko često se stanje čuva, da pad programa ne izbriše sesiju ni tranziciju.</summary>
    public TimeSpan Interval
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinInterval);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxInterval);
            field = value;
        }
    } = DefaultInterval;
}
