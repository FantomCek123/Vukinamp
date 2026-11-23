namespace VukinamP.Playback.Sleep;

/// <summary>Utišavanje pred istek sleep timer-a: deo glasnoće koji ostaje (1 pre utišavanja, 0 na isteku).</summary>
public static class SleepFade
{
    /// <summary>
    /// Deo glasnoće za preostalo vreme. Množi položaj slajdera glasnoće, pa zvuk slabi kao kad se slajder spušta
    /// (kriva glasnoće je već prilagođena uhu).
    /// </summary>
    public static float GetGain(TimeSpan remaining, TimeSpan fadeDuration)
    {
        if (remaining <= TimeSpan.Zero)
        {
            return 0f;
        }

        if (fadeDuration <= TimeSpan.Zero || remaining >= fadeDuration)
        {
            return 1f;
        }

        return (float)(remaining / fadeDuration);
    }
}
