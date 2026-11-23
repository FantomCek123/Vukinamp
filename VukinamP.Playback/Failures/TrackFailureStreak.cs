namespace VukinamP.Playback.Failures;

/// <summary>
/// Broj neuspelih pesama zaredom. Neuspela pesma se samo preskače (razlog ide u log), a posle zadatog broja
/// neuspeha zaredom plejer pauzira i prikazuje poruku (<see cref="TrackFailureOptions"/>).
/// </summary>
/// <remarks>
/// Brojač se vraća na nulu samo kad neka pesma uspešno krene. Zato posle pauze zbog neuspeha, ako problem i dalje
/// postoji (npr. nema interneta), već prvi sledeći neuspeh ponovo pauzira plejer, umesto da preskoči još pesama.
/// Brojač živi samo dok program radi; ne čuva se u sesiji.
/// </remarks>
public readonly record struct TrackFailureStreak
{
    private readonly int _count;

    private TrackFailureStreak(int count) => _count = count;

    /// <summary>Nema neuspeha zaredom.</summary>
    public static TrackFailureStreak None => default;

    /// <summary>Broj neuspelih pesama od poslednje pesme koja je uspešno krenula.</summary>
    public int Count => _count;

    /// <summary>Još jedna pesma nije mogla da se pusti.</summary>
    public TrackFailureStreak RecordFailure() => _count == int.MaxValue ? this : new TrackFailureStreak(_count + 1);

    /// <summary>Pesma je uspešno krenula: niz neuspeha je prekinut.</summary>
    public TrackFailureStreak RecordSuccess() => _count == 0 ? this : None;

    /// <summary>
    /// True ako treba pauzirati i prikazati poruku umesto preskakanja na sledeću pesmu.
    /// Kad je pravilo isključeno, uvek false.
    /// </summary>
    public bool ShouldPause(TrackFailureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.IsPauseEnabled && Count >= options.PauseAfterConsecutiveFailures;
    }
}
