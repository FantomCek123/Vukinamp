using VukinamP.Playback.Player;

namespace VukinamP.UI.MediaControls;

/// <summary>
/// Šta Windows medijske kontrole prikazuju (overlay glasnoće, medijski prikaz na traci zadataka, zaključan ekran):
/// stanje, naslov i izvođač, i koja dugmad rade. Bez pozicije, koja se menja stalno i ide posebno
/// (<see cref="MediaTimeline"/>). Nepromenljivo, sa jednakošću po vrednosti, pa se Windowsu šalje samo promena.
/// </summary>
public sealed record MediaControlsState
{
    public static MediaControlsState Closed { get; } = new();

    public MediaPlaybackState State { get; init; } = MediaPlaybackState.Closed;

    /// <summary>Naslov pesme, a kad ga tagovi nemaju, ime fajla (kao u plejlisti).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Izvođač; prazno kad nije poznat (npr. YouTube video, gde je izvođač obično već u naslovu).</summary>
    public string Artist { get; init; } = string.Empty;

    public bool CanPause { get; init; }

    public bool CanStop { get; init; }

    public bool CanNext { get; init; }

    public bool CanPrevious { get; init; }

    /// <summary>Stanje iz snimka plejera.</summary>
    public static MediaControlsState From(PlayerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.Track is not { } track)
        {
            return Closed;
        }

        var state = snapshot.Status switch
        {
            PlayerStatus.Playing => MediaPlaybackState.Playing,
            PlayerStatus.Paused => MediaPlaybackState.Paused,
            PlayerStatus.Loading => MediaPlaybackState.Changing,
            _ => MediaPlaybackState.Stopped,
        };

        return new MediaControlsState
        {
            State = state,
            Title = track.DisplayTitle,
            Artist = track.Artist,
            CanPause = state is MediaPlaybackState.Playing or MediaPlaybackState.Changing,
            CanStop = state is not MediaPlaybackState.Stopped,
            CanNext = true,
            CanPrevious = true,
        };
    }
}
