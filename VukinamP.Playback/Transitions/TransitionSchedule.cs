namespace VukinamP.Playback.Transitions;

/// <summary>
/// Podešena tranzicija: kriva, trajanje i parametri krive. Nema stanje (sat je u <see cref="TransitionClock"/>),
/// pa se pri promeni podešavanja samo napravi nova instanca i promena važi odmah.
/// </summary>
public sealed record TransitionSchedule
{
    // Razlika ispod koje se dve težine smatraju jednakim; tada je "trenutna" ranija plejlista
    // (npr. tačno na sredini prelaza, gde zaokruživanje može da da 0,5000000001 jednoj strani).
    private const double DominanceTolerance = 1e-9;

    public static readonly TimeSpan DefaultDuration = TimeSpan.FromMinutes(60);

    private readonly ITransitionCurve _curve = CosineTransitionCurve.Instance;
    private readonly TimeSpan _duration = DefaultDuration;
    private readonly TransitionCurveOptions _options = TransitionCurveOptions.Default;

    /// <summary>Podrazumevana kosinusna kriva, 60 minuta, podrazumevana naglost.</summary>
    public static TransitionSchedule Default { get; } = new();

    public ITransitionCurve Curve
    {
        get => _curve;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _curve = value;
        }
    }

    /// <summary>Trajanje tranzicije od prve do poslednje plejliste.</summary>
    public TimeSpan Duration
    {
        get => _duration;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _duration = value;
        }
    }

    public TransitionCurveOptions Options
    {
        get => _options;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _options = value;
        }
    }

    /// <summary>Težina svake plejliste (po redosledu skupa) u trenutku <paramref name="elapsed"/>.</summary>
    public IReadOnlyList<double> GetWeights(TimeSpan elapsed, int playlistCount) =>
        Curve.GetWeights(elapsed, Duration, playlistCount, Options);

    /// <summary>Da li je tranzicija stigla do kraja (poslednja plejlista je na 100%).</summary>
    public bool IsComplete(TimeSpan elapsed) => elapsed >= Duration;

    /// <summary>
    /// Indeks plejliste sa najvećom težinom u trenutku <paramref name="elapsed"/>; kod jednakih težina ranija plejlista.
    /// Za prazan skup vraća <see langword="null"/>.
    /// </summary>
    public int? GetCurrentPlaylistIndex(TimeSpan elapsed, int playlistCount)
    {
        var weights = GetWeights(elapsed, playlistCount);
        if (weights.Count == 0)
        {
            return null;
        }

        var current = 0;
        for (var i = 1; i < weights.Count; i++)
        {
            if (weights[i] > weights[current] + DominanceTolerance)
            {
                current = i;
            }
        }

        return current;
    }

    /// <summary>
    /// Vreme vrha sledeće plejliste posle trenutne (one sa najvećom težinom), za komandu "preskoči na sledeću plejlistu".
    /// Vraća <see langword="null"/> kad je trenutna plejlista poslednja, pa skoka nema.
    /// Rezultat je uvek posle <paramref name="elapsed"/>, pa skok nikad ne vraća tranziciju unazad.
    /// </summary>
    /// <remarks>
    /// "Trenutna" je plejlista koja se najviše čuje, ne prvi naredni vrh: kod velike naglosti plejlista B dominira
    /// odmah posle sredine prelaza, pa bi skok na njen vrh bio nečujan. Zato se tada skače na C.
    /// </remarks>
    public TimeSpan? GetNextPlaylistPeak(TimeSpan elapsed, int playlistCount)
    {
        var current = GetCurrentPlaylistIndex(elapsed, playlistCount);
        if (current is null)
        {
            return null;
        }

        for (var next = current.Value + 1; next < playlistCount; next++)
        {
            var peak = Curve.GetPeakTime(next, Duration, playlistCount);
            if (peak > elapsed)
            {
                return peak;
            }
        }

        return null;
    }
}
