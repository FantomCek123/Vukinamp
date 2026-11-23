namespace VukinamP.Playback.Sleep;

/// <summary>Sleep timer je istekao: plejer je već pauziran (ili stao posle pesme); UI po podešavanju može i da zatvori program.</summary>
public sealed class SleepTimerElapsedEventArgs(SleepTimerMode mode) : EventArgs
{
    public SleepTimerMode Mode { get; } = mode;
}
