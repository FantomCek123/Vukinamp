namespace VukinamP.Playback.Sleep;

/// <summary>Uključen sleep timer, za prikaz.</summary>
/// <param name="Remaining">Preostalo vreme (samo <see cref="SleepTimerMode.AfterTime"/>; inače null).</param>
/// <param name="IsFadingOut">Zvuk se upravo utišava pred istek.</param>
public sealed record SleepTimerSnapshot(SleepTimerMode Mode, TimeSpan? Remaining, bool IsFadingOut);
