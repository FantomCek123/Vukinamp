namespace VukinamP.Playback.Failures;

/// <summary>
/// Pravilo za neuspele pesme. Prosleđuje se pri svakoj proveri, pa promena podešavanja važi odmah.
/// </summary>
public sealed record TrackFailureOptions
{
    /// <summary>Vrednost koja isključuje pauzu: plejer samo preskače neuspele pesme.</summary>
    public const int Disabled = 0;

    public const int MinConsecutiveFailures = Disabled;
    public const int MaxConsecutiveFailures = 100;
    public const int DefaultConsecutiveFailures = 5;

    private readonly int _pauseAfterConsecutiveFailures = DefaultConsecutiveFailures;

    public static TrackFailureOptions Default { get; } = new();

    /// <summary>
    /// Posle koliko neuspeha zaredom plejer pauzira i prikazuje poruku (da bez interneta ne bi "preskočio"
    /// celu plejlistu). <see cref="Disabled"/> isključuje pravilo.
    /// </summary>
    public int PauseAfterConsecutiveFailures
    {
        get => _pauseAfterConsecutiveFailures;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinConsecutiveFailures);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxConsecutiveFailures);
            _pauseAfterConsecutiveFailures = value;
        }
    }

    public bool IsPauseEnabled => PauseAfterConsecutiveFailures != Disabled;
}
