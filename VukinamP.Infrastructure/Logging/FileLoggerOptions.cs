using Microsoft.Extensions.Logging;

namespace VukinamP.Infrastructure.Logging;

/// <summary>
/// Podešavanja fajl loga: folder, najniži nivo, veličina i broj fajlova, red poruka. Nisu korisnička podešavanja;
/// nivo može da se promeni promenljivom okruženja (<see cref="LevelEnvironmentVariable"/>), za dijagnostiku.
/// </summary>
public sealed record FileLoggerOptions
{
    /// <summary>Promenljiva okruženja sa najnižim nivoom (npr. <c>Debug</c>); bez nje važi <see cref="DefaultMinimumLevel"/>.</summary>
    public const string LevelEnvironmentVariable = "VUKINAMP_LOG_LEVEL";

    public const LogLevel DefaultMinimumLevel = LogLevel.Information;

    // 5 MB po fajlu i 10 fajlova: najviše oko 50 MB na disku, a obično nekoliko dana rada u jednom fajlu.
    public const long DefaultMaxFileSize = 5 * 1024 * 1024;
    public const long MinFileSize = 16 * 1024;
    public const int DefaultMaxFileCount = 10;
    public const int MinFileCount = 1;
    public const int DefaultQueueCapacity = 10_000;
    public const int MinQueueCapacity = 1;

    private long _maxFileSize = DefaultMaxFileSize;
    private int _maxFileCount = DefaultMaxFileCount;
    private int _queueCapacity = DefaultQueueCapacity;
    private TimeSpan _retryDelay = TimeSpan.FromSeconds(30);
    private TimeSpan _closeTimeout = TimeSpan.FromSeconds(2);

    /// <param name="directory">Folder logova (<c>IAppPaths.LogsDirectory</c>); pravi se kad zatreba.</param>
    public FileLoggerOptions(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
    }

    public string Directory { get; }

    /// <summary>Poruke ispod ovog nivoa se ne pišu (i ne formatiraju).</summary>
    public LogLevel MinimumLevel { get; init; } = DefaultMinimumLevel;

    /// <summary>Kad fajl dostigne ovu veličinu, nastavlja se u sledećem fajlu istog dana.</summary>
    public long MaxFileSize
    {
        get => _maxFileSize;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinFileSize);
            _maxFileSize = value;
        }
    }

    /// <summary>Koliko najnovijih fajlova loga ostaje u folderu; stariji se brišu.</summary>
    public int MaxFileCount
    {
        get => _maxFileCount;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinFileCount);
            _maxFileCount = value;
        }
    }

    /// <summary>Najviše poruka koje čekaju upis; kad je red pun, nove se odbacuju (i broje), a pozivalac ne čeka.</summary>
    public int QueueCapacity
    {
        get => _queueCapacity;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinQueueCapacity);
            _queueCapacity = value;
        }
    }

    /// <summary>Posle neuspelog otvaranja fajla (disk samo za čitanje, pun disk) novi pokušaj tek posle ovoliko.</summary>
    public TimeSpan RetryDelay
    {
        get => _retryDelay;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _retryDelay = value;
        }
    }

    /// <summary>Koliko se najviše čeka upis poruka iz reda pri zatvaranju.</summary>
    public TimeSpan CloseTimeout
    {
        get => _closeTimeout;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _closeTimeout = value;
        }
    }

    /// <summary>
    /// Nivo iz teksta (vrednost <see cref="LevelEnvironmentVariable"/>): ime nivoa bez razlike velikih i malih slova
    /// (<c>Trace</c>, <c>Debug</c>, <c>Information</c>, <c>Warning</c>, <c>Error</c>, <c>Critical</c>, <c>None</c>);
    /// prazno ili neispravno daje <paramref name="fallback"/>.
    /// </summary>
    public static LogLevel ParseLevel(string? text, LogLevel fallback = DefaultMinimumLevel)
    {
        if (string.IsNullOrWhiteSpace(text)
            || int.TryParse(text, out _)
            || !Enum.TryParse<LogLevel>(text.Trim(), ignoreCase: true, out var level)
            || !Enum.IsDefined(level))
        {
            return fallback;
        }

        return level;
    }
}
