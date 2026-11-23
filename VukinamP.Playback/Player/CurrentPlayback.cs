using VukinamP.Core.Engine;
using VukinamP.Core.Tracks;

namespace VukinamP.Playback.Player;

/// <summary>Pesma koja svira ili je pauzirana, njen par u engine-u i merenje njene glasnoće.</summary>
internal sealed class CurrentPlayback(Track track, IEngineTrack engineTrack, LoudnessMeasurement loudness)
{
    public Track Track { get; } = track;

    public IEngineTrack EngineTrack { get; } = engineTrack;

    /// <summary>Merenje glasnoće; kontroler ga prekida kad pesma prestane da bude trenutna.</summary>
    public LoudnessMeasurement Loudness { get; } = loudness;
}
