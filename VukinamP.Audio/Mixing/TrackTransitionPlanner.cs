namespace VukinamP.Audio.Mixing;

/// <summary>
/// Računa početak sledeće pesme u bloku miksera i trajanje pretapanja. Čiste funkcije, bez alokacija (zove ih audio nit).
/// </summary>
public static class TrackTransitionPlanner
{
    /// <summary>
    /// Koliko okvira se dve pesme preklapaju: zadati crossfade, ali najviše pola svake od njih, da kratka pesma ne
    /// prođe cela u pretapanju. Nula je gapless.
    /// </summary>
    public static long GetOverlapFrames(long crossfadeFrames, long predecessorLengthFrames, long successorLengthFrames)
    {
        if (crossfadeFrames <= 0)
        {
            return 0;
        }

        var shorter = Math.Min(predecessorLengthFrames, successorLengthFrames);
        return Math.Clamp(shorter / 2, 0, crossfadeFrames);
    }

    /// <summary>
    /// Da li sledeća pesma počinje u bloku od <paramref name="blockFrames"/> okvira, kad prethodnoj na početku bloka
    /// ostaje <paramref name="remainingFrames"/> okvira. Prelaz počinje <paramref name="overlapFrames"/> pre kraja
    /// prethodne; ako je taj trenutak već prošao (pesma zakazana kasno), počinje odmah i traje do kraja prethodne.
    /// </summary>
    /// <param name="startFrame">Okvir u bloku na kome sledeća pesma počinje, a prethodna počinje da se utišava.</param>
    /// <param name="fadeFrames">
    /// Trajanje pretapanja; prethodna pesma tačno na svom poslednjem okviru stiže do tišine. Nula je gapless:
    /// sledeća kreće punom jačinom na okviru posle poslednjeg okvira prethodne.
    /// </param>
    public static bool TryGetStart(long remainingFrames, long overlapFrames, int blockFrames, out int startFrame, out int fadeFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(remainingFrames);
        ArgumentOutOfRangeException.ThrowIfNegative(overlapFrames);

        var start = Math.Max(0, remainingFrames - overlapFrames);
        if (start >= blockFrames)
        {
            startFrame = 0;
            fadeFrames = 0;
            return false;
        }

        startFrame = (int)start;
        fadeFrames = (int)Math.Min(remainingFrames - start, int.MaxValue);
        return true;
    }
}
