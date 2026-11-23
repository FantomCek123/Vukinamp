namespace VukinamP.Playback.Sleep;

/// <summary>
/// Zahtev za sleep timer: "ugasi posle X minuta" ili "posle ove pesme". Kad istekne, plejer pauzira (posle pesme:
/// staje); da li se program i zatvara, odlučuje UI.
/// </summary>
public sealed record SleepTimerRequest
{
    public static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);

    /// <summary>Koliko pre isteka vremena zvuk počinje da se utišava.</summary>
    public static readonly TimeSpan DefaultFadeDuration = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan MaxFadeDuration = TimeSpan.FromMinutes(1);

    private SleepTimerRequest(SleepTimerMode mode, TimeSpan duration, TimeSpan fadeDuration)
    {
        Mode = mode;
        Duration = duration;
        FadeDuration = fadeDuration;
    }

    public SleepTimerMode Mode { get; }

    /// <summary>Vreme do isteka (samo <see cref="SleepTimerMode.AfterTime"/>; inače nula).</summary>
    public TimeSpan Duration { get; }

    /// <summary>Utišavanje pred istek (samo <see cref="SleepTimerMode.AfterTime"/>); nikad duže od samog vremena.</summary>
    public TimeSpan FadeDuration { get; }

    /// <summary>Ističe posle <paramref name="duration"/> (1 min do 24 h); poslednjih <paramref name="fadeDuration"/> se zvuk utišava.</summary>
    public static SleepTimerRequest AfterTime(TimeSpan duration, TimeSpan? fadeDuration = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, MinDuration);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(duration, MaxDuration);

        var fade = fadeDuration ?? DefaultFadeDuration;
        ArgumentOutOfRangeException.ThrowIfLessThan(fade, TimeSpan.Zero, nameof(fadeDuration));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fade, MaxFadeDuration, nameof(fadeDuration));

        return new SleepTimerRequest(SleepTimerMode.AfterTime, duration, fade < duration ? fade : duration);
    }

    /// <summary>Ističe kad se završi pesma koja svira (pesma se čuje do kraja, bez pretapanja u sledeću).</summary>
    public static SleepTimerRequest AfterTrack() => new(SleepTimerMode.AfterTrack, TimeSpan.Zero, TimeSpan.Zero);
}
