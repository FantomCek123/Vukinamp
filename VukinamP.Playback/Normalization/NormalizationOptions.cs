namespace VukinamP.Playback.Normalization;

/// <summary>
/// Normalizacija glasnoće (LUFS, ITU-R BS.1770): sledeća pesma se izjednačava sa prethodnom ili sa zajedničkim ciljem,
/// uz ograničeno pojačanje; ispravka prati slajder glasnoće (<see cref="LoudnessMatcher"/>). Pravi se iz podešavanja
/// pri svakom korišćenju (<c>GetNormalizationOptions</c>), pa promena važi odmah.
/// </summary>
public sealed record NormalizationOptions
{
    public const bool DefaultIsEnabled = true;

    public const int MinTargetLoudness = -30;
    public const int MaxTargetLoudness = -10;

    /// <summary>Uobičajen cilj za muziku (kao ReplayGain); striming servisi su glasniji, oko −14 LUFS.</summary>
    public const int DefaultTargetLoudness = -18;

    public const int LowestMaxBoost = 0;
    public const int HighestMaxBoost = 20;
    public const int DefaultMaxBoost = 12;

    public const double MinPeakCeiling = -12;
    public const double MaxPeakCeiling = 0;

    /// <summary>Isti plafon kao limiter na kraju lanca: pojačanje ne gura vrhove pesme u limiter.</summary>
    public const double DefaultPeakCeiling = -1;

    public static NormalizationOptions Default { get; } = new();

    public static NormalizationOptions Disabled { get; } = new() { IsEnabled = false };

    public const NormalizationMode DefaultMode = NormalizationMode.MatchPrevious;

    public bool IsEnabled { get; init; } = DefaultIsEnabled;

    /// <summary>Na šta se izjednačava: prethodna pesma (podrazumevano) ili zajednički cilj.</summary>
    public NormalizationMode Mode { get; init; } = DefaultMode;

    /// <summary>Glasnoća na koju se dovodi svaka pesma, u LUFS.</summary>
    public double TargetLoudness
    {
        get;
        init
        {
            ValidateRange(value, MinTargetLoudness, MaxTargetLoudness);
            field = value;
        }
    } = DefaultTargetLoudness;

    /// <summary>Najveće pojačanje tihe pesme, u dB; utišavanje glasne pesme nije ograničeno.</summary>
    public double MaxBoost
    {
        get;
        init
        {
            ValidateRange(value, LowestMaxBoost, HighestMaxBoost);
            field = value;
        }
    } = DefaultMaxBoost;

    /// <summary>Plafon u dBFS: pojačanje ne sme da podigne najveći uzorak pesme iznad njega.</summary>
    public double PeakCeiling
    {
        get;
        init
        {
            ValidateRange(value, MinPeakCeiling, MaxPeakCeiling);
            field = value;
        }
    } = DefaultPeakCeiling;

    private static void ValidateRange(double value, double minimum, double maximum, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Vrednost mora biti između {minimum} i {maximum}.");
        }
    }
}
