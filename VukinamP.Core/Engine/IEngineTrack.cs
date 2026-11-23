namespace VukinamP.Core.Engine;

/// <summary>
/// Pesma pripremljena u engine-u (<see cref="IPlaybackEngine.PrepareAsync"/>). Svojstva smeju da se čitaju sa bilo
/// koje niti. Pripremljena pesma koja se ne pusti mora da se zatvori; engine sam zatvara pesme koje su svirale.
/// </summary>
public interface IEngineTrack : IDisposable
{
    /// <summary>Pozicija u pesmi; za vreme seek-a cilj seek-a.</summary>
    TimeSpan Position { get; }

    /// <summary>Trajanje koje prijavljuje dekoder (kod VBR MP3 približno); <see cref="TimeSpan.Zero"/> ako nije poznato.</summary>
    TimeSpan Duration { get; }

    bool IsSeeking { get; }

    /// <summary>Greška dekodera; ako je stigla pre ijednog zvuka (<see cref="DecodedDuration"/> je nula), pesma ne može da se pusti.</summary>
    Exception? Error { get; }

    /// <summary>Koliko je zvuka dekodovano od početne pozicije.</summary>
    TimeSpan DecodedDuration { get; }

    /// <summary>Pesma je završena (odsvirana, zamenjena, zaustavljena ili zatvorena) i ne može ponovo da se pusti.</summary>
    bool IsDone { get; }
}
