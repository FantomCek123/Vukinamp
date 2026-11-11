using VuknamP.Core.Engine;
using VuknamP.Core.Media;

namespace VuknamP.Tests.Playback;

/// <summary>Pesma u lažnom engine-u: test sam pomera poziciju i zadaje grešku.</summary>
internal sealed class FakeEngineTrack : IEngineTrack
{
    public FakeEngineTrack(PlayableMedia media, TimeSpan startPosition, TimeSpan duration)
    {
        Media = media;
        StartPosition = startPosition;
        Position = startPosition;
        Duration = duration;
    }

    public PlayableMedia Media { get; }

    public TimeSpan StartPosition { get; }

    public TimeSpan Position { get; set; }

    public TimeSpan Duration { get; set; }

    public bool IsSeeking { get; set; }

    public Exception? Error { get; set; }

    public TimeSpan DecodedDuration { get; set; } = TimeSpan.FromSeconds(1);

    public bool IsDone { get; set; }

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        IsDisposed = true;
        IsDone = true;
    }
}
