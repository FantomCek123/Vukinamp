namespace VukinamP.Playback.Player;

/// <summary>
/// Plejer je pauzirao jer zaredom nije mogao da pusti zadati broj pesama (npr. nema interneta); UI prikazuje poruku.
/// </summary>
public sealed class PausedAfterFailuresEventArgs : EventArgs
{
    public PausedAfterFailuresEventArgs(int failureCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(failureCount);
        FailureCount = failureCount;
    }

    /// <summary>Broj neuspelih pesama zaredom.</summary>
    public int FailureCount { get; }
}
