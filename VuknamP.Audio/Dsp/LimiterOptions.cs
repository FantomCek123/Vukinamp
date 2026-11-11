namespace VuknamP.Audio.Dsp;

/// <summary>Parametri limitera na kraju lanca; važe od pravljenja limitera.</summary>
public sealed record LimiterOptions
{
    public const double MinCeilingDecibels = -12;
    public const double MaxCeilingDecibels = 0;

    /// <summary>
    /// Plafon od −1 dBFS ostavlja mesta za vrhove između uzoraka koje D/A konverter ipak napravi.
    /// Ispod plafona limiter ne menja zvuk; pri glasnoći ispod maksimuma retko i radi.
    /// </summary>
    public const double DefaultCeilingDecibels = -1;

    public static readonly TimeSpan MinLookahead = TimeSpan.FromMilliseconds(1);
    public static readonly TimeSpan MaxLookahead = TimeSpan.FromMilliseconds(20);
    public static readonly TimeSpan DefaultLookahead = TimeSpan.FromMilliseconds(5);

    public static readonly TimeSpan MinRelease = TimeSpan.FromMilliseconds(10);
    public static readonly TimeSpan MaxRelease = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan DefaultRelease = TimeSpan.FromMilliseconds(100);

    public static LimiterOptions Default { get; } = new();

    /// <summary>Najveća dozvoljena vrednost uzorka, u dBFS.</summary>
    public double CeilingDecibels
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinCeilingDecibels);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxCeilingDecibels);
            field = value;
        }
    } = DefaultCeilingDecibels;

    /// <summary>
    /// Koliko unapred limiter vidi vrh, pa stigne glatko da utiša pre njega (bez izobličenja).
    /// Za toliko kasni i zvuk.
    /// </summary>
    public TimeSpan Lookahead
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinLookahead);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxLookahead);
            field = value;
        }
    } = DefaultLookahead;

    /// <summary>Koliko brzo se pojačanje vraća posle vrha (vremenska konstanta); kraće je glasnije, ali "pumpa".</summary>
    public TimeSpan Release
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinRelease);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxRelease);
            field = value;
        }
    } = DefaultRelease;

    /// <summary>Plafon kao linearna vrednost uzorka.</summary>
    public float CeilingGain => (float)Math.Pow(10, CeilingDecibels / 20);
}
