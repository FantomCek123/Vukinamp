namespace VukinamP.Video.Playback;

/// <summary>
/// Vreme slike iz vremena zvuka. Zvuk je glavni sat (crossfade, normalizacija i premotavanje rade kao i bez slike),
/// pa slika prati zvuk koji se čuje, pomeren za kašnjenje zvuka koje bira korisnik.
/// </summary>
public static class VideoTimeline
{
    /// <summary>Najmanje i najviše kašnjenje zvuka, u milisekundama (podešavanje "Audio delay").</summary>
    public const int MinAudioDelayMilliseconds = -5000;

    public const int MaxAudioDelayMilliseconds = 5000;

    /// <summary>
    /// Koja slika treba da se vidi: zvuk koji se upravo čuje (pročitan zvuk umanjen za kašnjenje izlaza), plus
    /// kašnjenje zvuka. Pozitivno kašnjenje znači da zvuk kasni za slikom (slika ide ranije); negativno vraća sliku
    /// unazad, npr. kad Bluetooth slušalice zvuk puštaju kasnije. Nikad pre početka videa.
    /// </summary>
    /// <param name="audioPosition">Pozicija pročitanog zvuka (<c>PlayerSnapshot.Position</c>).</param>
    /// <param name="outputLatency">Koliko pročitan zvuk kasni dok se ne čuje (<c>PlayerSnapshot.OutputLatency</c>).</param>
    /// <param name="audioDelay">Kašnjenje zvuka iz podešavanja.</param>
    public static TimeSpan GetVideoTime(TimeSpan audioPosition, TimeSpan outputLatency, TimeSpan audioDelay)
    {
        var time = audioPosition - outputLatency + audioDelay;
        return time > TimeSpan.Zero ? time : TimeSpan.Zero;
    }

    /// <summary>
    /// Novo kašnjenje zvuka posle jednog koraka (<paramref name="direction"/>: 1 više, −1 manje, 0 nula), u granicama.
    /// </summary>
    public static int StepAudioDelay(int currentMilliseconds, int stepMilliseconds, int direction)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stepMilliseconds, 1);

        if (direction == 0)
        {
            return 0;
        }

        var next = (long)currentMilliseconds + (Math.Sign(direction) * (long)stepMilliseconds);
        return (int)Math.Clamp(next, MinAudioDelayMilliseconds, MaxAudioDelayMilliseconds);
    }
}
