using VukinamP.Core.Media;

namespace VukinamP.Core.Engine;

/// <summary>
/// Unutrašnji interfejs između kontrolera (Playback) i audio engine-a (Audio). UI ga nikad ne zove direktno.
/// Metode su bezbedne sa bilo koje niti.
/// </summary>
/// <remarks>
/// Prelaz na sledeću pesmu bez pauze (gapless) ili sa pretapanjem (crossfade) radi sam engine, jer samo audio nit zna
/// tačan okvir na kome pesma završava: kontroler unapred zakaže pripremljenu pesmu (<see cref="ScheduleNext"/>), a
/// engine je pusti u pravom trenutku i javi <see cref="TrackStarted"/>.
/// </remarks>
public interface IPlaybackEngine
{
    /// <summary>
    /// Pesma koja svira je došla do kraja, a posle nje nije krenula zakazana pesma. Stiže sa niti engine-a;
    /// slušalac samo prosledi kontroleru.
    /// </summary>
    event EventHandler<EngineTrackEndedEventArgs>? TrackEnded;

    /// <summary>
    /// Zakazana pesma je krenula sama i sada je trenutna; za prethodnu pesmu <see cref="TrackEnded"/> ne stiže.
    /// Stiže sa niti engine-a, ubrzo posle početka prelaza.
    /// </summary>
    event EventHandler<EngineTrackStartedEventArgs>? TrackStarted;

    /// <summary>Položaj slajdera glasnoće (0–1).</summary>
    float Volume { get; set; }

    /// <summary>Balans: −1 samo levi kanal, 0 sredina, 1 samo desni.</summary>
    float Balance { get; set; }

    /// <summary>
    /// Koliko se kraj pesme preklapa sa početkom zakazane sledeće pesme (crossfade); <see cref="TimeSpan.Zero"/> je
    /// gapless, bez preklapanja i bez pauze. Važi odmah, i za već zakazanu pesmu dok prelaz ne počne.
    /// </summary>
    TimeSpan CrossfadeDuration { get; set; }

    /// <summary>
    /// Koliko zvuk koji je engine pročitao (<see cref="IEngineTrack.Position"/>) kasni dok se ne čuje: bafer izlaza i
    /// obrada posle miksera. Slika videa se po tome usklađuje sa zvukom. Ne menja se dok program radi.
    /// </summary>
    TimeSpan OutputLatency => TimeSpan.Zero;

    /// <summary>Otvara pesmu u pozadini i puni bafer za početak; pesma još ne svira.</summary>
    /// <exception cref="MediaOpenException">Pesma ne može da se otvori.</exception>
    Task<IEngineTrack> PrepareAsync(PlayableMedia media, TimeSpan startPosition, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pušta pripremljenu pesmu odmah, umesto trenutne (sa kratkim fade-om); posle pauze nastavlja da svira.
    /// Zakazana pesma tako kreće odmah, ne čekajući kraj trenutne.
    /// </summary>
    void Play(IEngineTrack track);

    /// <summary>
    /// Zakazuje pripremljenu pesmu posle trenutne: kreće sama, kad trenutna dođe do početka crossfade-a, odnosno do
    /// kraja (gapless), i tada stiže <see cref="TrackStarted"/>. Zakazana je najviše jedna pesma; nova zamenjuje staru,
    /// a stara ostaje samo pripremljena. Bez trenutne pesme zakazana kreće odmah.
    /// </summary>
    void ScheduleNext(IEngineTrack track);

    /// <summary>
    /// Otkazuje zakazanu pesmu ako prelaz još nije počeo; pesma ostaje pripremljena (pušta se sa <see cref="Play"/> ili
    /// zatvara). Vraća <see langword="false"/> ako pesma nije zakazana, npr. zato što je upravo krenula i sada je trenutna.
    /// </summary>
    bool Unschedule(IEngineTrack track);

    /// <summary>
    /// Pojačanje pesme (normalizacija glasnoće) u dB; nula ne menja zvuk. Dok se pesma ne čuje (pripremljena, zakazana,
    /// pauzirana) važi odmah, a dok svira menja se glatko. Važi i posle seek-a. Za završenu pesmu ne radi ništa.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Pojačanje nije konačno ili je van opsega koji engine podržava.</exception>
    void SetTrackGain(IEngineTrack track, double gainDecibels);

    /// <summary>
    /// Kao <see cref="SetTrackGain(IEngineTrack, double)"/>, a uz <paramref name="immediate"/> se i pesma koja svira
    /// menja odmah (za par milisekundi), a ne glatko: pojačanje prati pomeranje slajdera glasnoće, koje važi odmah.
    /// </summary>
    void SetTrackGain(IEngineTrack track, double gainDecibels, bool immediate) => SetTrackGain(track, gainDecibels);

    /// <summary>Premotava pesmu koja svira; bez nje ne radi ništa.</summary>
    /// <exception cref="MediaOpenException">Pesma ne može ponovo da se otvori; stara pozicija svira dalje.</exception>
    Task SeekAsync(TimeSpan position, CancellationToken cancellationToken = default);

    /// <summary>
    /// Spektar zvuka koji se upravo čuje, za vizuelizaciju: <paramref name="bands"/> opsega od niskih ka visokim
    /// tonovima, svaki 0–1. Vraća <see langword="false"/> (i nule) kad se ništa ne čuje. Glasnoća ne utiče na njega.
    /// </summary>
    bool ReadSpectrum(Span<float> bands)
    {
        bands.Clear();
        return false;
    }

    /// <summary>
    /// Talasni oblik zvuka koji se upravo čuje (mono, −1–1, nekoliko desetina milisekundi), za osciloskop. Vraća
    /// <see langword="false"/> (i nule) kad se ništa ne čuje.
    /// </summary>
    bool ReadWaveform(Span<float> samples)
    {
        samples.Clear();
        return false;
    }

    void Pause();

    void Resume();

    /// <summary>Kratko utišava i zatvara pesmu koja svira; zakazana pesma ostaje samo pripremljena.</summary>
    void Stop();
}
