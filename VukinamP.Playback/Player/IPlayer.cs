using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Session;
using VukinamP.Playback.Sleep;

namespace VukinamP.Playback.Player;

/// <summary>
/// Jedini ulaz za UI: komande plejeru i snimak stanja. Iza njega je <see cref="PlayerController"/>; UI nikad ne zove
/// audio engine direktno.
/// </summary>
/// <remarks>
/// Komande smeju da se zovu sa bilo koje niti i ne čekaju: idu u red i izvršavaju se jedna po jedna na niti
/// kontrolera. Neispravan argument (npr. glasnoća van opsega) baca izuzetak odmah, na niti pozivaoca.
/// Kad kontroler obradi komandu, <see cref="Snapshot"/> pokazuje novo stanje, a <see cref="StateChanged"/> javlja promenu.
/// </remarks>
public interface IPlayer
{
    /// <summary>Stanje se promenilo (pesma, dugmad, queue, plejliste, tranzicija). Stiže na UI niti, ako je zadata.</summary>
    event EventHandler? StateChanged;

    /// <summary>Plejer je pauzirao posle previše neuspelih pesama zaredom; UI prikazuje poruku.</summary>
    event EventHandler<PausedAfterFailuresEventArgs>? PausedAfterFailures;

    /// <summary>Sleep timer je istekao; plejer je već pauziran ili stao. Stiže na UI niti, ako je zadata.</summary>
    event EventHandler<SleepTimerElapsedEventArgs>? SleepTimerElapsed;

    /// <summary>Svež snimak stanja; čitanje je jeftino i bezbedno sa bilo koje niti.</summary>
    PlayerSnapshot Snapshot { get; }

    /// <summary>
    /// Spektar zvuka koji se upravo čuje, za vizuelizaciju (vidi <see cref="Core.Engine.IPlaybackEngine.ReadSpectrum"/>).
    /// Ne ide kroz red komandi: čita odmah, sa bilo koje niti.
    /// </summary>
    bool ReadSpectrum(Span<float> bands)
    {
        bands.Clear();
        return false;
    }

    /// <summary>Talasni oblik zvuka koji se upravo čuje, za osciloskop; čita odmah, sa bilo koje niti.</summary>
    bool ReadWaveform(Span<float> samples)
    {
        samples.Clear();
        return false;
    }

    /// <summary>Nastavlja pauziranu pesmu; ako ništa ne svira, pušta poslednju pesmu (ili prvu sledeću).</summary>
    void Play();

    void Pause();

    /// <summary>Play ako je pauzirano ili zaustavljeno, inače Pause (taster Play/Pause).</summary>
    void PlayPause();

    /// <summary>Zaustavlja; sledeći Play pušta istu pesmu ispočetka.</summary>
    void Stop();

    /// <summary>Sledeća pesma: queue, istorija unapred (posle Prev), pa automatski izbor.</summary>
    void Next();

    /// <summary>Prethodna pesma iz istorije; ako je nema, trenutna ispočetka.</summary>
    void Previous();

    /// <summary>Premotava trenutnu pesmu; dok ništa ne svira, pamti poziciju za sledeći Play.</summary>
    void Seek(TimeSpan position);

    /// <summary>Premotava za <paramref name="offset"/> unapred ili unazad (strelice levo i desno).</summary>
    void SeekBy(TimeSpan offset);

    /// <summary>Položaj slajdera glasnoće (0–1).</summary>
    void SetVolume(float level);

    /// <summary>Balans (−1 samo levi, 0 sredina, 1 samo desni).</summary>
    void SetBalance(float balance);

    /// <summary>Utišava zvuk ili ga vraća; glasnoća ostaje zapamćena. Promena glasnoće isključuje Mute.</summary>
    void SetMuted(bool muted);

    /// <summary>Uključuje sleep timer (zamenjuje uključeni); kad istekne, stiže <see cref="SleepTimerElapsed"/>.</summary>
    void StartSleepTimer(SleepTimerRequest request);

    /// <summary>Isključuje sleep timer; ako je zvuk upravo utišavan, vraća se.</summary>
    void CancelSleepTimer();

    void SetShuffle(bool enabled);

    void SetRepeat(bool enabled);

    /// <summary>
    /// Pušta pesmu koju je korisnik izabrao (dvoklik u plejlisti, prevlačenje u glavni prozor).
    /// <paramref name="fromPlaylist"/> je plejlista u kojoj je izabrana; null za pesmu spolja.
    /// </summary>
    void PlayTrack(Track track, PlaylistId? fromPlaylist = null);

    /// <summary>Dodaje pesmu na kraj queue-a; pesma koja je već u njemu se ne dodaje ponovo.</summary>
    void Enqueue(Track track);

    /// <summary>Stavlja pesmu na početak queue-a ("pusti sledeće").</summary>
    void PlayNext(Track track);

    void RemoveFromQueue(TrackId trackId);

    void MoveInQueue(int fromIndex, int toIndex);

    void ClearQueue();

    /// <summary>
    /// Premešta izabrane pesme reda odjednom (međusobni redosled ostaje) ispred pesme koja je bila na poziciji
    /// <paramref name="insertIndex"/> (0 do dužine reda; dužina reda znači na kraj).
    /// </summary>
    void MoveTracksInQueue(IReadOnlyList<TrackId> trackIds, int insertIndex);

    /// <summary>
    /// Dodaje pesme na kraj plejliste, bez prekidanja onoga što svira. Pesme koje su već u njoj se preskaču.
    /// Ciklus se ne menja: nove pesme su neodsvirane, pa uz shuffle dolaze na nasumična mesta u ostatku ciklusa,
    /// a izbor sledeće pesme napravljen unapred ostaje.
    /// </summary>
    void AddTracks(PlaylistId playlistId, IReadOnlyList<Track> tracks);

    /// <summary>Uklanja pesme iz plejliste; pesma koja svira se završava, a plejer onda ide dalje.</summary>
    void RemoveTracks(PlaylistId playlistId, IReadOnlyList<TrackId> trackIds);

    /// <summary>
    /// Premešta pesme plejliste (međusobni redosled ostaje) ispred pesme koja je bila na poziciji
    /// <paramref name="insertIndex"/>; dužina plejliste znači na kraj. Trajna promena redosleda.
    /// </summary>
    void MoveTracks(PlaylistId playlistId, IReadOnlyList<TrackId> trackIds, int insertIndex);

    /// <summary>
    /// Sortira plejlistu (trajna promena redosleda, korak 31b). Pesma koja svira ostaje trenutna i svira bez prekida;
    /// bez shuffle-a sledeća je ona posle nje u novom redosledu.
    /// </summary>
    void SortPlaylist(PlaylistId playlistId, PlaylistSortOrder order);

    /// <summary>
    /// Ctrl+Z: plejliste i queue se vraćaju na stanje pre poslednje izmene (dodavanje, uklanjanje, premeštanje,
    /// sortiranje, queue, plejliste, "Clear all"); pamti se nekoliko koraka (<see cref="EditUndoHistory"/>). Ono što
    /// svira, istorija i ostalo stanje se ne vraćaju. Bez zapamćene izmene ne radi ništa.
    /// </summary>
    void Undo();

    /// <summary>Dodaje plejlistu (sa pesmama koje već ima) na kraj skupa, tj. na kraj redosleda tranzicije.</summary>
    void AddPlaylist(Playlist playlist);

    /// <summary>Uklanja plejlistu iz skupa; njene pesme i stanje ciklusa nestaju, queue i istorija ostaju.</summary>
    void RemovePlaylist(PlaylistId playlistId);

    void RenamePlaylist(PlaylistId playlistId, string name);

    /// <summary>Premešta plejlistu tako da posle izmene bude na poziciji <paramref name="toIndex"/> (redosled tranzicije).</summary>
    void MovePlaylist(PlaylistId playlistId, int toIndex);

    /// <summary>
    /// Novi podaci pesama sa istim Id-jem (metapodaci učitani u pozadini: naslov, izvođač, trajanje). Menjaju se u svim
    /// plejlistama i u queue-u; izbor pesama i ono što svira se ne menjaju.
    /// </summary>
    void UpdateTracks(IReadOnlyList<Track> tracks);

    /// <summary>Briše sve pesme iz plejliste; pesma koja svira se završava, pa plejer staje ako nema drugih.</summary>
    void ClearPlaylist(PlaylistId playlistId);

    /// <summary>
    /// "Obriši sve": zaustavlja reprodukciju i prazni sve plejliste, queue i istoriju, pa plejer ne prikazuje nijednu
    /// pesmu. Plejliste (kao grupe pesama) ostaju, prazne.
    /// </summary>
    void ClearAll();

    /// <summary>
    /// Novi skup plejlisti posle izmene (dodata, uklonjena, izmenjena plejlista). <paramref name="files"/> su M3U fajlovi
    /// za sesiju; null zadržava postojeće za plejliste koje su ostale.
    /// </summary>
    void SetPlaylists(PlaylistSet playlists, IReadOnlyList<SessionPlaylist>? files = null);

    /// <summary>Ručno pauzira tranziciju: pesme sviraju, a težine plejlisti stoje.</summary>
    void PauseTransition();

    void ResumeTransition();

    /// <summary>Vraća tranziciju na početak.</summary>
    void ResetTransition();

    /// <summary>
    /// Plejlista koja je otvorena u prozoru plejliste (izabrana kartica); null kad nijedna nije. Kad tranzicija stigne do
    /// kraja, ona se gasi, a sledeća pesma (N, kraj pesme) dolazi iz ove plejliste (zahtev korisnika posle koraka 34).
    /// </summary>
    void SetOpenPlaylist(PlaylistId? playlistId);

    /// <summary>
    /// Uključuje ili isključuje tranziciju (kockica u prozoru plejliste). Isključena stoji, a sledeća pesma dolazi iz
    /// otvorene plejliste; uključena nastavlja gde je stala, a posle kraja kreće ispočetka.
    /// </summary>
    void SetTransitionEnabled(bool isEnabled);

    /// <summary>Postavlja sat tranzicije na vrh sledeće plejliste posle trenutne.</summary>
    void SkipToNextPlaylist();

    /// <summary>Postavlja tačno vreme tranzicije.</summary>
    void SetTransitionTime(TimeSpan elapsed);
}
