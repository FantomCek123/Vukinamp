namespace VukinamP.Playback.Transitions;

/// <summary>
/// Podrazumevana kriva: vrhovi plejlisti su ravnomerno raspoređeni (P1 na početku, poslednja na kraju),
/// a između susednih vrhova težina prelazi glatko, kosinusom. Aktivne su najviše dve susedne plejliste.
/// </summary>
/// <remarks>
/// Lokalni položaj u segmentu između dva vrha je u ∈ [0, 1]. Udeo sledeće plejliste je
/// s(u) = (1 − cos(π·h(u))) / 2, gde je h(u) = uᵖ / (uᵖ + (1 − u)ᵖ).
/// Eksponent p dolazi iz naglosti: p = 1 (naglost 50) daje čist kosinus; p &gt; 1 sužava prelaz oko sredine segmenta;
/// p &lt; 1 ga širi (plejliste se duže preklapaju). Za svako p sredina segmenta je 50/50, a nagib na vrhovima je 0,
/// pa je kriva glatka i preko granica segmenata.
/// </remarks>
public sealed class CosineTransitionCurve : ITransitionCurve
{
    // Eksponent pri najmanjoj naglosti. Mora biti > 0.5, inače nagib na vrhu nije 0 i kriva dobija "lom".
    private const double MinShapeExponent = 0.6;

    // Eksponent pri najvećoj naglosti; prelaz tada zauzima otprilike srednju trećinu segmenta.
    private const double MaxShapeExponent = 6.0;

    private const double SegmentMidpoint = 0.5;
    private const double FullWeight = 1.0;

    public static CosineTransitionCurve Instance { get; } = new();

    public IReadOnlyList<double> GetWeights(TimeSpan elapsed, TimeSpan duration, int playlistCount, TransitionCurveOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateDurationAndCount(duration, playlistCount);

        var weights = new double[playlistCount];
        if (playlistCount == 0)
        {
            return weights;
        }

        var lastIndex = playlistCount - 1;
        var clampedElapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;

        // Jedna plejlista, isteklo trajanje ili nulto trajanje: poslednja ostaje na 100%.
        if (lastIndex == 0 || clampedElapsed >= duration)
        {
            weights[lastIndex] = FullWeight;
            return weights;
        }

        // Položaj izražen u segmentima: celi deo je indeks plejliste koja odlazi, ostatak je položaj u segmentu.
        var position = clampedElapsed / duration * lastIndex;
        var fromIndex = Math.Min((int)Math.Floor(position), lastIndex - 1);
        var u = position - fromIndex;

        var incoming = Shape(u, ShapeExponent(options.Sharpness));
        weights[fromIndex] = FullWeight - incoming;
        weights[fromIndex + 1] = incoming;
        return weights;
    }

    public TimeSpan GetPeakTime(int playlistIndex, TimeSpan duration, int playlistCount)
    {
        ValidateDurationAndCount(duration, playlistCount);
        ArgumentOutOfRangeException.ThrowIfNegative(playlistIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playlistIndex, playlistCount);

        var lastIndex = playlistCount - 1;
        return lastIndex == 0 ? TimeSpan.Zero : duration * playlistIndex / lastIndex;
    }

    /// <summary>Udeo plejliste koja dolazi, za položaj u ∈ [0, 1] u segmentu.</summary>
    private static double Shape(double u, double exponent)
    {
        var rising = Math.Pow(u, exponent);
        var falling = Math.Pow(FullWeight - u, exponent);
        var warped = rising / (rising + falling);

        return (FullWeight - Math.Cos(Math.PI * warped)) / 2;
    }

    /// <summary>Naglost 0..100 u eksponent oblika; log-linearno, tako da naglost 50 daje tačno 1.</summary>
    private static double ShapeExponent(int sharpness)
    {
        var range = TransitionCurveOptions.MaxSharpness - TransitionCurveOptions.MinSharpness;
        var normalized = (double)(sharpness - TransitionCurveOptions.MinSharpness) / range;

        // t ∈ [-1, 1]: negativno ka blažem, pozitivno ka strmijem prelazu.
        var t = (normalized - SegmentMidpoint) / SegmentMidpoint;

        return t >= 0
            ? Math.Pow(MaxShapeExponent, t)
            : Math.Pow(MinShapeExponent, -t);
    }

    private static void ValidateDurationAndCount(TimeSpan duration, int playlistCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(playlistCount);
    }
}
