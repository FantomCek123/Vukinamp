namespace VukinamP.Core.Engine;

/// <summary>
/// Zakazana pesma (<see cref="IPlaybackEngine.ScheduleNext"/>) je krenula sama, na kraju prethodne (gapless) ili na
/// početku crossfade-a, i sada je trenutna.
/// </summary>
public sealed class EngineTrackStartedEventArgs : EventArgs
{
    public EngineTrackStartedEventArgs(IEngineTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);

        Track = track;
    }

    public IEngineTrack Track { get; }
}
