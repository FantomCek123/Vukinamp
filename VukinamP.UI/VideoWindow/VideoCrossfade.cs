namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Pretapanje slike pri crossfade-u (čista logika): snimak plejera na početku prelaza već pokazuje novu pesmu, pa se
/// slika stare pesme i dalje dekoduje, po svom vremenu koje teče dalje, i bledi preko nove dok se stara još čuje.
/// </summary>
/// <remarks>
/// Prelaz se prepoznaje po tome što je stara pesma pre promene bila na kraju (ostalo joj je najviše trajanje
/// crossfade-a); ručni Next usred pesme menja sliku odmah. Vreme teče samo dok plejer svira.
/// </remarks>
public sealed class VideoCrossfade
{
    /// <summary>Koliko pre kraja (preko trajanja crossfade-a) se promena pesme još računa kao prelaz.</summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(500);

    private readonly TimeSpan _duration;
    private readonly TimeSpan _oldVideoStart;
    private TimeSpan _elapsed;

    /// <param name="duration">Koliko se stara pesma još čuje.</param>
    /// <param name="oldVideoStart">Vreme slike stare pesme na početku prelaza.</param>
    public VideoCrossfade(TimeSpan duration, TimeSpan oldVideoStart)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);

        _duration = duration;
        _oldVideoStart = oldVideoStart;
    }

    /// <summary>Neprozirnost stare slike: 1 na početku, 0 na kraju prelaza.</summary>
    public double Opacity => Math.Clamp(1 - (_elapsed / _duration), 0, 1);

    public bool IsFinished => _elapsed >= _duration;

    /// <summary>Vreme slike stare pesme sada.</summary>
    public TimeSpan OldVideoTime => _oldVideoStart + _elapsed;

    /// <summary>
    /// Trajanje pretapanja kad se pesma promenila dok je svirala: koliko je staroj pesmi ostalo pri poslednjem
    /// snimku pre promene, ako je to najviše <paramref name="overlap"/> (uz <see cref="Tolerance"/>); inače null (ručna
    /// promena, gapless, nepoznato trajanje).
    /// </summary>
    public static TimeSpan? GetFadeDuration(TimeSpan previousPosition, TimeSpan? previousDuration, TimeSpan overlap)
    {
        if (overlap <= TimeSpan.Zero || previousDuration is not { } duration || duration <= TimeSpan.Zero)
        {
            return null;
        }

        var remaining = duration - previousPosition;
        if (remaining <= TimeSpan.Zero || remaining > overlap + Tolerance)
        {
            return null;
        }

        return remaining < overlap ? remaining : overlap;
    }

    /// <summary>Pomera prelaz za <paramref name="elapsed"/> (vreme koje je proteklo dok plejer svira).</summary>
    public void Advance(TimeSpan elapsed)
    {
        if (elapsed > TimeSpan.Zero)
        {
            _elapsed += elapsed;
        }
    }
}
