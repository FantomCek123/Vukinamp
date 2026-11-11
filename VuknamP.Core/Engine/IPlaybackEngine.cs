using VuknamP.Core.Media;

namespace VuknamP.Core.Engine;

/// <summary>
/// Unutrašnji interfejs između kontrolera (Playback) i audio engine-a (Audio). UI ga nikad ne zove direktno.
/// Metode su bezbedne sa bilo koje niti.
/// </summary>
public interface IPlaybackEngine
{
    /// <summary>Pesma koja svira je došla do kraja. Stiže sa niti engine-a; slušalac samo prosledi kontroleru.</summary>
    event EventHandler<EngineTrackEndedEventArgs>? TrackEnded;

    /// <summary>Položaj slajdera glasnoće (0–1).</summary>
    float Volume { get; set; }

    /// <summary>Balans: −1 samo levi kanal, 0 sredina, 1 samo desni.</summary>
    float Balance { get; set; }

    /// <summary>Otvara pesmu u pozadini i puni bafer za početak; pesma još ne svira.</summary>
    /// <exception cref="MediaOpenException">Pesma ne može da se otvori.</exception>
    Task<IEngineTrack> PrepareAsync(PlayableMedia media, TimeSpan startPosition, CancellationToken cancellationToken = default);

    /// <summary>Pušta pripremljenu pesmu umesto trenutne (sa kratkim fade-om); posle pauze nastavlja da svira.</summary>
    void Play(IEngineTrack track);

    /// <summary>Premotava pesmu koja svira; bez nje ne radi ništa.</summary>
    /// <exception cref="MediaOpenException">Pesma ne može ponovo da se otvori; stara pozicija svira dalje.</exception>
    Task SeekAsync(TimeSpan position, CancellationToken cancellationToken = default);

    void Pause();

    void Resume();

    /// <summary>Kratko utišava i zatvara pesmu koja svira.</summary>
    void Stop();
}
