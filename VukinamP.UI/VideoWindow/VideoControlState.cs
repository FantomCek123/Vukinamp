using VukinamP.Playback.Player;

namespace VukinamP.UI.VideoWindow;

/// <summary>Ono što traka sa komandama na celom ekranu prikazuje; presenter ga daje prozoru iz snimka plejera.</summary>
public sealed record VideoControlState
{
    public static VideoControlState Empty { get; } = new();

    public PlayerStatus Status { get; init; } = PlayerStatus.Stopped;

    public TimeSpan Position { get; init; }

    public TimeSpan? Duration { get; init; }

    public bool CanSeek { get; init; }

    public float Volume { get; init; }

    public string Title { get; init; } = string.Empty;

    public static VideoControlState From(PlayerSnapshot snapshot, string title)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(title);

        return new VideoControlState
        {
            Status = snapshot.Status,
            Position = snapshot.Position,
            Duration = snapshot.Duration,
            CanSeek = snapshot.CanSeek,
            Volume = snapshot.Volume,
            Title = title,
        };
    }
}
