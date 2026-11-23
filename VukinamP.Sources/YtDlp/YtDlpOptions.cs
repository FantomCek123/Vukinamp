namespace VukinamP.Sources.YtDlp;

/// <summary>Parametri pokretanja yt-dlp-a: istovremeni procesi, ažuriranje i ponavljanje posle prolazne greške.</summary>
public sealed record YtDlpOptions
{
    public const int MinConcurrentProcesses = 1;
    public const int MaxConcurrentProcesses = 2;
    public const int DefaultConcurrentProcesses = 2;

    public const int MaxTransientRetryCount = 2;
    public const int DefaultTransientRetryCount = 2;

    public static readonly TimeSpan DefaultUpdateInterval = TimeSpan.FromDays(1);
    public static readonly TimeSpan DefaultFailedUpdateRetryInterval = TimeSpan.FromHours(1);
    public static readonly TimeSpan DefaultForcedUpdateCooldown = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan DefaultUpdateTimeout = TimeSpan.FromMinutes(3);
    public static readonly TimeSpan DefaultTransientRetryDelay = TimeSpan.FromSeconds(2);

    public static YtDlpOptions Default { get; } = new();

    /// <summary>Najviše yt-dlp procesa istovremeno (1–2, odeljak 7).</summary>
    public int ConcurrentProcesses
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinConcurrentProcesses);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxConcurrentProcesses);
            field = value;
        }
    } = DefaultConcurrentProcesses;

    /// <summary>Redovno ažuriranje (<c>yt-dlp -U</c>) u pozadini najviše ovoliko često.</summary>
    public TimeSpan UpdateInterval
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultUpdateInterval;

    /// <summary>Posle neuspelog redovnog ažuriranja (npr. bez interneta) sledeći pokušaj tek posle ovoliko.</summary>
    public TimeSpan FailedUpdateRetryInterval
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultFailedUpdateRetryInterval;

    /// <summary>
    /// Ažuriranje zbog greške (403, extractor) najviše jednom u ovom periodu, da niz neispravnih videa ne pokreće
    /// ažuriranje za svaki.
    /// </summary>
    public TimeSpan ForcedUpdateCooldown
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultForcedUpdateCooldown;

    /// <summary>Najduže trajanje ažuriranja.</summary>
    public TimeSpan UpdateTimeout
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultUpdateTimeout;

    /// <summary>Koliko puta se ponavlja posle prolazne greške (0–2).</summary>
    public int TransientRetryCount
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxTransientRetryCount);
            field = value;
        }
    } = DefaultTransientRetryCount;

    /// <summary>Pauza pre ponavljanja; n-ti pokušaj čeka n puta ovoliko.</summary>
    public TimeSpan TransientRetryDelay
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultTransientRetryDelay;
}
