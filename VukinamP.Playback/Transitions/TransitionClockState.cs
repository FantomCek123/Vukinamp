namespace VukinamP.Playback.Transitions;

/// <summary>
/// Zapamćeno stanje sata tranzicije; deo stanja sesije, pa plejer posle ponovnog pokretanja nastavlja tamo gde je stao.
/// Da li muzika trenutno svira nije deo stanja: posle pokretanja sat stoji dok reprodukcija ne krene.
/// </summary>
public sealed record TransitionClockState
{
    private readonly TimeSpan _elapsed = TimeSpan.Zero;

    /// <summary>Početak tranzicije: sat na nuli, nije pauziran.</summary>
    public static TransitionClockState Initial { get; } = new();

    /// <summary>
    /// Odbrojano vreme reprodukcije. Nije ograničeno trajanjem tranzicije: posle isteka trajanja kriva drži
    /// poslednju plejlistu na 100%, pa produženje trajanja ne vraća tranziciju unazad.
    /// </summary>
    public TimeSpan Elapsed
    {
        get => _elapsed;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _elapsed = value;
        }
    }

    /// <summary>Ručna pauza tranzicije: sat stoji, a pesme i dalje sviraju.</summary>
    public bool IsPaused { get; init; }

    /// <summary>
    /// Tranzicija je uključena (kockica u prozoru plejliste). Isključena: sat stoji, a sledeća pesma dolazi iz otvorene
    /// plejliste, kao posle kraja tranzicije (zahtev korisnika posle koraka 34).
    /// </summary>
    public bool IsEnabled { get; init; } = true;
}
