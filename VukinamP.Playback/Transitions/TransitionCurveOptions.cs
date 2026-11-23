namespace VukinamP.Playback.Transitions;

/// <summary>
/// Parametri krive tranzicije. Kriva ih dobija pri svakom pozivu, pa promena podešavanja važi odmah.
/// Novi parametar krive dodaje se ovde, ne kao konstanta u implementaciji krive.
/// </summary>
public sealed record TransitionCurveOptions
{
    public const int MinSharpness = 0;
    public const int MaxSharpness = 100;
    public const int DefaultSharpness = 50;

    private readonly int _sharpness = DefaultSharpness;

    public static TransitionCurveOptions Default { get; } = new();

    /// <summary>
    /// Naglost prelaza (<see cref="MinSharpness"/>–<see cref="MaxSharpness"/>).
    /// Niska: plejliste se dugo preklapaju. Visoka: jedna dominira skoro do granice, pa prelaz brzo prođe.
    /// </summary>
    public int Sharpness
    {
        get => _sharpness;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinSharpness);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxSharpness);
            _sharpness = value;
        }
    }
}
