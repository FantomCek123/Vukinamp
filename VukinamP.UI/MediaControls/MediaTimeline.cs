using VukinamP.Playback.Player;

namespace VukinamP.UI.MediaControls;

/// <summary>Položaj u pesmi za Windows medijske kontrole (traka u medijskom prikazu Windowsa 11).</summary>
/// <param name="Position">Pozicija u pesmi.</param>
/// <param name="Duration">Trajanje pesme.</param>
/// <param name="CanSeek">Da li Windows sme da premotava (pomeranjem trake).</param>
public sealed record MediaTimeline(TimeSpan Position, TimeSpan Duration, bool CanSeek)
{
    /// <summary>Položaj iz snimka plejera; null kad pesme nema ili joj trajanje nije poznato.</summary>
    public static MediaTimeline? From(PlayerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.Track is null || snapshot.Duration is not { } duration || duration <= TimeSpan.Zero)
        {
            return null;
        }

        var position = snapshot.Position < TimeSpan.Zero ? TimeSpan.Zero : snapshot.Position > duration ? duration : snapshot.Position;
        return new MediaTimeline(position, duration, snapshot.CanSeek);
    }
}
