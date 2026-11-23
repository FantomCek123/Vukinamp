using VukinamP.Core.Engine;
using VukinamP.Core.Media;

namespace VukinamP.Tests.Playback;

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

    /// <summary>Poslednje pojačanje pesme (normalizacija) koje je kontroler zadao, u dB.</summary>
    public double GainDecibels { get; set; }

    /// <summary>Sva pojačanja koja je kontroler zadao, redom.</summary>
    public List<double> GainHistory { get; } = [];

    /// <summary>Pojačanje u trenutku kad je pesma prvi put puštena ili zakazana; null dok nije.</summary>
    public double? GainWhenStarted { get; set; }

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        IsDisposed = true;
        IsDone = true;
    }
}
