namespace VukinamP.Sources.Processes;

/// <summary>
/// Ishod pokretanja: izlazni kod i ceo izlaz oba toka. Kad je isteklo vreme (<see cref="TimedOut"/>), proces je
/// ugašen, a izlaz je onaj koji je stigao do tada.
/// </summary>
public sealed record ProcessRunResult(int ExitCode, string StandardOutput, string StandardError, bool TimedOut = false)
{
    /// <summary>Kod kojim se javlja proces ugašen zbog isteka vremena.</summary>
    public const int KilledExitCode = -1;

    /// <summary>Proces je završio sam, sa kodom 0.</summary>
    public bool Succeeded => !TimedOut && ExitCode == 0;
}
