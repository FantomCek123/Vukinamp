namespace VukinamP.UI.MediaControls;

/// <summary>
/// Windows medijske kontrole iza interfejsa (prava implementacija: <see cref="SystemMediaControlsDisplay"/>, SMTC),
/// da se <see cref="MediaControlsBridge"/> testira bez Windowsa.
/// </summary>
/// <remarks>Događaji mogu da stignu sa bilo koje niti; prikaz se menja samo sa niti koja je napravila objekat.</remarks>
public interface IMediaControlsDisplay
{
    /// <summary>Korisnik je pritisnuo medijski taster, taster na slušalicama ili dugme u prikazu Windowsa.</summary>
    event EventHandler<MediaControlButtonEventArgs>? ButtonPressed;

    /// <summary>Korisnik je pomerio traku pozicije u prikazu Windowsa.</summary>
    event EventHandler<MediaSeekRequestedEventArgs>? SeekRequested;

    /// <summary>Stanje, naslov, izvođač i dostupna dugmad.</summary>
    void Show(MediaControlsState state);

    /// <summary>Položaj u pesmi; null sklanja traku (pesma bez poznatog trajanja).</summary>
    void ShowTimeline(MediaTimeline? timeline);
}
