# Projekat: VukinamP (Winamp-like Music Player, .NET)

Detalji implementacije po koracima su u `istorija-implementacije.md`: kad tekst ovde kaže "vidi korak N u odeljku 6" (ili 7), traži taj korak tamo. Zadaci koji su ostali: `za-uraditi.md`.

## 1. Cilj
Klasičan Windows plejer u stilu Winampa, sa fokusom na brzinu, pouzdanost i podršku za najčešće formate (MP3, MP4, WAV, FLAC, AAC/M4A). Mora da radi i na slabim mašinama: mala potrošnja RAM-a (cilj 50–100 MB) i procesora.

Projekat mora biti skalabilan. Nove funkcije i podešavanja će tražiti izmene koda, ali se ništa ne hardkoduje: vrednosti idu u konstante ili podešavanja, a delovi se povezuju preko interfejsa, tako da dodavanje nečeg novog ne izaziva komplikacije u postojećem kodu.

Autor radi sam. Kod se piše kompletan (kompletni fajlovi ili kompletne klase), ne fragmenti.

## 2. Funkcionalnosti

**Izvori za puštanje:**
- Pojedinačne lokalne pesme i fajlovi
- Folderi: dodaju se svi fajlovi podržanih formata koji su direktno u izabranom folderu; podfolderi se ignorišu (odluka korisnika). Čitanje je asinhrono i može da se prekine; redosled je po imenu, kao u Windows Exploreru (2 pre 10).
- Jedno dugme "Dodaj…" za fajlove i foldere: izabrani fajlovi se dodaju kao fajlovi, a izabran folder kao folder (pravilo iznad).
- Dodavanje pesama ide na kraj liste i ne prekida ono što svira; ako ništa ne svira, puštanje kreće.
- Dugme "Obriši sve" zaustavlja reprodukciju i prazni listu, queue i istoriju, pa plejer ne prikazuje nijednu pesmu.
- Plejlista je apstrakcija: grupa pesama među kojima tranzicija raspoređuje slušanje, a ne folder ni skup izabranih fajlova. Prozor plejliste (korak 18) pravi i uređuje plejliste; dugme "Dodaj…" dodaje pesme u plejlistu izabranu u njemu. Upravljanje tranzicijom u UI-ju (displej u glavnom prozoru i prozor "Transition properties") urađeno je u koraku 25.
- YouTube URL videa i plejlista, preko `yt-dlp` (detalji u odeljku 7): stavka "Add URL…" (Ctrl+L, u meniju glavnog prozora i meniju plejliste; link iz clipboard-a je unapred upisan) i prevlačenje linka iz pregledača u oba prozora (kao fajlovi).
- Link YouTube plejliste podrazumevano dodaje celu plejlistu. U podešavanjima može da se izabere da se doda samo jedna pesma (važi za link videa otvorenog iz plejliste; link same plejliste uvek dodaje celu).

**Plejliste i vremenska tranzicija (ključna funkcija):**
- Korisnik ima dve ili više plejlisti, svaka sa svojim redosledom pesama.
- Tokom sesije težina izbora se postepeno pomera sa jedne plejliste na sledeću: prvo većinom plejlista 1, zatim sve više plejlista 2, pa 3 itd. Prelaz je gladak, bez skokova.
- Svaka plejlista u trenutku *t* ima **težinu**. Težine zbiru daju 1.
- **Sat tranzicije broji samo vreme reprodukcije.** Pauza i ugašen program se ne računaju.
- **Trajanje tranzicije** (od prve do poslednje plejliste) je podesivo. Podrazumevano: 60 minuta.
- **Kriva** (`ITransitionCurve`) je čista funkcija: `GetWeights(elapsed, duration, playlistCount)`. Podrazumevana kriva: svaka plejlista ima vrh u ravnomerno raspoređenoj tački (P1 na početku, poslednja na kraju), a između susednih vrhova prelaz je gladak (kosinus). U svakom trenutku aktivne su najviše dve susedne plejliste. Ručno zadate ključne tačke mogu kasnije da budu druga implementacija.
- **Posle isteka trajanja** se tranzicija gasi (odluka korisnika posle koraka 34; ranije je zauvek ostajala poslednja plejlista na 100%, pa je N posle kraja uvek puštao pesme iz nje): pesme se puštaju ručno, a sledeća pesma (N i kraj pesme) dolazi iz plejliste koja je otvorena u prozoru plejliste (izabrana kartica), po njenom redosledu ili shuffle-u. Prazna ili nepoznata otvorena plejlista: kao ranije, poslednja. Reset tranzicije (ili vreme pre kraja) je ponovo uključuje. **Kockica tranzicije** (zahtev korisnika posle koraka 34): u prozoru plejliste, skroz desno u traci sa karticama (dugme "+" je levo od nje), lampica svetli dok tranzicija radi (uključena i nije stigla do kraja, `TransitionSnapshot.IsActive`) i ugašena je kad je isključena ili gotova. Klik je isključuje (sat stoji, sledeća pesma iz otvorene plejliste, isto kao posle kraja) ili uključuje (nastavlja gde je stala; posle kraja kreće ispočetka): `IPlayer.SetTransitionEnabled`, `TransitionClock.SetEnabled` (isključen sat ne broji), `TransitionClockState.IsEnabled` (u JSON-u `transition.isEnabled`, nedostaje: uključena), `ISkin.DrawTransitionToggle`, `TabStripLayout.GetTransitionToggle`. `TransitionWeights` (Playback) daje težine za izbor (posle kraja 1 za otvorenu plejlistu), `IPlayer.SetOpenPlaylist` javlja otvorenu karticu (prozor plejliste, pri svakoj promeni prikazane plejliste); displej tranzicije tada pokazuje otvorenu plejlistu na 100%.
- **Naglost prelaza** (`TransitionSharpness`, 0–100, podrazumevano 50) određuje koliko je prelaz između plejlisti strm. Niska vrednost: plejliste se dugo preklapaju, prelaz je blag. Visoka vrednost: jedna plejlista dominira skoro do granice, pa prelaz brzo prođe. I dalje važi da su aktivne najviše dve susedne plejliste. Kriva prima ovo i buduće parametre kroz `TransitionCurveOptions`, nikad kroz konstante u kodu.
  - Implementacija (`CosineTransitionCurve`): udeo sledeće plejliste u segmentu je `s(u) = (1 − cos(π·h(u)))/2`, gde je `h(u) = uᵖ/(uᵖ + (1−u)ᵖ)`. Naglost se log-linearno preslikava u eksponent `p`: 0 → 0,6 (blago, duže preklapanje), 50 → 1 (čist kosinus), 100 → 6 (strmo). Sredina segmenta je uvek 50/50, a nagib na vrhovima je 0, pa je kriva glatka i preko granica segmenata.
  - `TransitionCurveOptions` se prosleđuje pri svakom pozivu `GetWeights` (kriva nema stanje), pa promena podešavanja važi odmah. Kriva daje i `GetPeakTime(index, duration, count)`, koji koristi skok na sledeću plejlistu i grafikon.
- **Ručno upravljanje tranzicijom** (sve preko `IPlayer`-a, vidi odeljak 3):
  - pauziraj ili nastavi tranziciju (sat stoji dok pesme i dalje sviraju);
  - resetuj na početak;
  - preskoči na sledeću plejlistu (sat se postavlja na vrh sledeće plejliste);
  - postavi tačno vreme tranzicije.
  Stanje (sat, pauziranost) je deo `PlaybackSessionState` i pamti se.
  - Implementacija (`VukinamP.Playback.Transitions`): `TransitionClock` meri vreme monotonim brojačem iz `TimeProvider.GetTimestamp()` (promena sistemskog sata ne utiče). Broji samo dok kontroler javlja da muzika svira (`SetPlaybackActive`) i tranzicija nije ručno pauzirana. Nije thread-safe; koristi ga samo nit kontrolera.
  - Zapamćeno stanje je `TransitionClockState` (odbrojano vreme i ručna pauza). Da li muzika svira se ne pamti: posle pokretanja sat stoji dok reprodukcija ne krene.
  - Sat nije ograničen trajanjem: posle isteka nastavlja da broji, a kriva drži poslednju plejlistu na 100%. Zato produženje trajanja posle kraja ne vraća tranziciju unazad, dok produženje u toku tranzicije pomera položaj srazmerno vremenu slušanja. Postavljanje vremena prihvata svaku nenegativnu vrednost; slajder u UI-ju nudi 0 do trajanja.
  - Reset vraća sat na 0, a ručna pauza ostaje kakva je bila.
  - `TransitionSchedule` (kriva, trajanje, `TransitionCurveOptions`; bez stanja) pravi se iz podešavanja i daje težine. "Preskoči na sledeću plejlistu" skače na vrh plejliste posle **trenutne**, tj. one sa najvećom težinom (kod jednakih ranija), a ne na prvi naredni vrh: kod velike naglosti B dominira odmah posle sredine prelaza, pa bi skok na vrh B bio nečujan. Skok nikad ne ide unazad; na poslednjoj plejlisti ne radi ništa.
- **Stanje tranzicije se pamti** između pokretanja. Plejer nastavlja tamo gde je stao.
- **Izbor plejliste ide "deficit" metodom**, ne nasumičnim izvlačenjem: svaka plejlista po izboru dobija kredit jednak svojoj težini, bira se ona sa najvećim kreditom i kredit joj se umanji za 1. Tako izbor prati težine i na kratkom intervalu.
- Prazna ili iscrpljena plejlista se preskače, a njena težina se raspoređuje na ostale.
- **Bez Repeat-a** (sa shuffle-om i bez njega): ako su plejliste sa težinom iscrpljene, a kasnije plejliste još imaju pesme, plejer nastavlja sa sledećom plejlistom po redu koja ima pesme.
  - Implementacija (`DeficitPlaylistPicker`): ulaz su kandidati po redosledu skupa (`PlaylistCandidate`: Id, težina, da li je dostupna) i krediti (`PlaylistCredits`, po `PlaylistId`), izlaz je izabrana plejlista i novi krediti (`PlaylistPickResult`). Picker nema stanje; krediti idu u `PlaybackSessionState`. Picker ne zna za shuffle: šta je "dostupno" (prazna, iscrpljena) određuje pozivalac.
  - Težine dostupnih plejlisti se srazmerno normalizuju na zbir 1. Plejlista bez težine nikad nije izabrana deficit metodom. Kod jednakih kredita prednost ima ranija plejlista.
  - Kredit čuvaju samo plejliste koje učestvuju (dostupne, sa težinom > 0); ostalima, i uklonjenim plejlistama, kredit se briše.
  - Rezervni izbor (nijedna plejlista sa težinom nije dostupna): najbliža dostupna posle poslednje plejliste sa težinom, a ako je nema, najbliža pre nje. Tada se svi krediti brišu.

**Primer** (plejliste A, B, C, trajanje 60 min):
- 0 min: A 100%
- 15 min: A 50%, B 50%
- 30 min: B 100%
- 45 min: B 50%, C 50%
- 60 min i posle: C 100%

Između navedenih tačaka težine se menjaju glatko. Primer važi za podrazumevanu naglost (50): veća naglost sužava prelaze oko 15. i 45. minuta, manja ih širi.

**Shuffle i ponavljanje:**
- Shuffle je jedno dugme i važi za sve plejliste dok se ne promeni. Uključen usred slušanja važi odmah, od sledeće pesme.
- **Shuffle uključen:** pesma se bira nasumično iz plejliste koju je izabrao deficit metod.
  - Pesma ne može da se ponovi dok se ne odslušaju sve pesme iz njene plejliste. Svaka plejlista ima svoj ciklus, pa težine iz tranzicije ostaju tačne i kad je jedna plejlista kraća.
  - Ista pesma u više plejlisti: kad se pusti iz jedne, računa se kao odsvirana u svim plejlistama u kojima se nalazi (prepoznaje se po `TrackId`).
  - Kad se plejlista iscrpi, samo ona kreće ispočetka, sa novim nasumičnim redosledom (svaki prolaz kroz sve pesme je drugačiji). Poslednjih N odsviranih pesama (podrazumevano 10, podesivo) ne može odmah na početak novog ciklusa, da se ista pesma ne čuje dvaput zaredom.
  - Pesma dodata usred ciklusa dolazi na nasumično mesto u ostatku ciklusa; redosled ostalih se ne menja.
- **Shuffle isključen:** pesme idu redom, po redosledu u plejlisti, bez ponavljanja.
- **Repeat dugme** važi i sa shuffle-om i bez njega (ranije je pogrešno pisalo da shuffle nikad ne staje):
  - isključen: kad se sve pesme odsviraju jednom, plejer stane;
  - uključen: kad se sve odsviraju, kreće nov prolaz (uz shuffle sa novim nasumičnim redosledom) i plejer ide u krug.
  - Play posle kraja liste kreće nov prolaz.
- **Promene usred ciklusa:**
  - dodata pesma odmah ulazi među neodsvirane;
  - uklonjena pesma se briše iz kandidata i iz spiska odsviranih;
  - promena redosleda ne utiče na shuffle; kad je shuffle isključen, sledeća je prva neodsvirana posle poslednje odsvirane, pa neodsvirane pre nje;
  - uključivanje ili isključivanje shuffle-a ne resetuje ciklus;
  - dodata plejlista dobija nov, prazan ciklus; uklonjena plejlista briše svoje stanje.
- **Implementacija** (`VukinamP.Playback.Ordering` i `Selection`):
  - Stanje je `PlaybackCycles` (deo `PlaybackSessionState`): po plejlisti `PlaylistCycle` (odsvirane pesme i sidro, tj. poslednja pesma izabrana iz te plejliste) i `RecentTracks`, globalni spisak nedavno odsviranih pesama iz svih plejlisti, bez ponavljanja. `RecentTracks` uvek čuva do 100 pesama, pa promena anti-repeat podešavanja važi odmah.
  - `ITrackOrderPolicy` bira pesmu iz već izabrane plejliste i određuje da li je plejlista dostupna za picker. `ShuffleTrackOrderPolicy`: dostupna je svaka neprazna plejlista; iscrpljena odmah kreće nov ciklus (samo ona). Bez Repeat-a `AutoTrackSelector` dodatno traži neodsvirane pesme, pa iscrpljena plejlista nije dostupna ni uz shuffle. `SequentialTrackOrderPolicy`: dostupna je samo plejlista sa neodsviranim pesmama. Politika ne menja stanje; vraća `TrackOrderPick` (pesma i da li kreće nov ciklus).
  - Anti-repeat (`TrackOrderOptions.AntiRepeatCount`, 0–100, podrazumevano 10) važi za svaki shuffle izbor: biraju se neodsvirane pesme koje nisu među poslednjih N; kod plejliste kraće od 2N blokira se najviše pola njenih pesama. Ranije (do ispravke posle koraka 14) su kod plejliste kraće od N na početku ciklusa sve pesme bile blokirane, pa je izbor najdavnije odsvirane ponavljao redosled prethodnog ciklusa (i redosled bez shuffle-a, kad se shuffle uključi posle celog prolaza). Ako su ipak svi kandidati blokirani, bira se najdavnije odsvirani. U praksi deluje na početku novog ciklusa. Bez shuffle-a se ne primenjuje.
  - Sidro se pomera samo kad je pesma automatski izabrana iz te plejliste. Označavanje deljene pesme u drugim plejlistama i ručno dodata pesma (`MarkPlayed` bez izvora) ne pomeraju sidro, pa redni redosled tih plejlisti ne preskače.
  - Nov ciklus (shuffle za jednu plejlistu, Repeat za sve) je potpuno prazan: nema odsviranih ni sidra, pa redni redosled posle Repeat-a kreće od prve pesme u trenutnom redosledu. Nedavne pesme i krediti ostaju.
  - `AutoTrackSelector` spaja picker i politiku: pravi kandidate (težina iz krive, dostupnost iz politike), bira plejlistu, pa pesmu. Bez Repeat-a dostupna je samo plejlista sa neodsviranim pesmama (i uz shuffle), pa kad su sve odsvirane, izbora nema i plejer staje. Uz Repeat i shuffle iscrpljena plejlista sama kreće nov ciklus; uz Repeat bez shuffle-a, kad nijedna plejlista nema neodsviranih pesama, svi ciklusi kreću ispočetka (`RestartedAll`). Izabrana pesma se odmah označava kao odsvirana (u svim plejlistama u kojima je, i u nedavnim), pa se neuspela pesma ponovo pokušava tek u sledećem ciklusu. Rezultat (`AutoTrackSelection`) nosi novo stanje; ako se izbor odbaci, staro stanje ostaje.
  - Posle svake izmene skupa plejlisti kontroler poziva `PlaybackCycles.Reconcile(set)`: uklonjene pesme i plejliste gube stanje, pa ponovo dodata pesma ulazi među neodsvirane. Promena redosleda ne menja cikluse.
  - Slučajnost dolazi iz `Random` koji se daje politici (podrazumevano `Random.Shared`); testovi koriste seed.

**Formati i dekoderi (zahtev korisnika: "dodaj sve podrške tipova fajlova koje znaš", serija u MKV-u nije htela da se pusti):**
- Uzrok sa MKV-om: Windows 11 više nema Dolby dekoder (AC3, E-AC3), a Media Foundation nema ni DTS, TrueHD, Opus, Vorbis, APE...; slika (HEVC) se dekodovala, a zvuk nije, pa je pesma preskakana kao neuspela ("Format nije podržan", u logu 25. 11. za "Euphoria … x265 HEVC EAC3 5.1").
- Rešenje: **FFmpeg kao rezervni dekoder** za zvuk i sliku. Prvo se uvek pokušava Media Foundation (dekoderi Windowsa, hardversko dekodovanje slike); tek kad on ne zna format ili kodek, fajl ide na FFmpeg. Obični fajlovi (MP3, FLAC, MP4 sa AAC...) idu kao ranije, bez FFmpeg-a.
- FFmpeg se ne isporučuje uz program: **preuzima se sam pri prvom fajlu kome treba** (kao yt-dlp), oko 80 MB arhive (LGPL izdanje sa deljenim bibliotekama, FFmpeg-Builds na GitHub-u), uz proveru SHA-256 sume; raspakuje se folder `bin` bez FFplay-a (~190 MB na disku) u `%LOCALAPPDATA%\VukinamP\tools\ffmpeg`. Dok se preuzima, natpis u glavnom prozoru (i na slici) kaže "Downloading FFmpeg (first time only)…", a neuspeh "Could not download FFmpeg"; pesma se tada preskače kao ranije. Natpis važi za sve alate (i yt-dlp, Deno).
- Novi podržani tipovi (`AudioFileTypes`, ukupno 73): zvuk OGG, OGA, OPUS, SPX, MKA, M4B, MP2, MPA, MP1, AC3, EAC3, DTS, THD, MLP, APE, WV, TTA, TAK, MPC, AIF/AIFF/AIFC, CAF, AU, SND, AMR, AWB, DSF, DFF, W64, RF64, WEBA, RA; video ASF, 3G2, WEBM, TS, M2TS, MTS, M2T, TP, TRP, MPG, MPEG, MPE, VOB, FLV, F4V, OGV, OGM, RM, RMVB, DIVX, MXF, DV, NUT, QT, EVO, MK3D, AMV. Sirovi video tokovi bez zvuka (`.h264`, `.hevc`, `.y4m`...) nisu dodati: plejer je vođen zvukom, pa fajl bez zvuka ne može da se pusti. Isti spisak važi za dijalog, folder, prevlačenje, pretragu i "Open with" (opis podešavanja sada navodi broj formata i primere umesto celog spiska).
- Zvuk preko FFmpeg-a: sirov 32-bitni float kroz izlaz procesa, u izvornoj frekvenciji; mono, stereo, 5.1 i 7.1 ostaju (isti redosled kanala kao kod Windowsa, pa ih miksuje postojeći `StereoChannelMixer`), ostali rasporedi se miksuju u stereo u FFmpeg-u. Premotavanje pokreće FFmpeg ponovo od nove pozicije (`-ss` pre ulaza, tačno). Normalizacija glasnoće meri i ove fajlove.
- Slika preko FFmpeg-a (kad Media Foundation ne ume: VP9, AV1, MPEG-2, VC-1, Theora, RealVideo, FLV...): gotove slike BGRX kroz izlaz procesa, umanjene najviše na 1920×1080 sa kvadratnim pikselima i stalnim brojem slika u sekundi; hardversko dekodovanje (`-hwaccel auto`) prati podešavanje "Hardware decoding".
- Bira se podrazumevani zvučni i video zapis fajla (inače prvi); slike omota (npr. u MKA) nisu video.

**Neuspele pesme:**
- Pesma koja ne može da se pusti (fajl nestao ili premešten, YouTube pao) se **samo preskače**: bez dijaloga i bez poruke, plejer odmah ide na sledeću. Razlog se upisuje u log. Pesma ostaje u plejlisti netaknuta i pokušava se ponovo u sledećem ciklusu.
- Jedini izuzetak: posle 5 neuspeha zaredom (podesivo) plejer pauzira i prikazuje poruku, da bez interneta ne bi "preskočio" celu plejlistu. Vrednost 0 isključuje ovo pravilo, pa plejer samo preskače.
- **Implementacija** (`VukinamP.Playback.Failures` i `TrackSelection`):
  - Kad pesma ne može da se pusti, kontroler upisuje `TrackSelection.StateAfterFailure`: pesma je potrošena iz queue-a, odnosno označena kao odsvirana (pa se ponovo pokušava tek u sledećem ciklusu), ali nije upisana u istoriju, pa Prev ne vodi na nju.
  - Neuspela pesma iz istorije ostaje u istoriji; pozicija prelazi preko nje, a kontroler nastavlja u istom smeru (posle `HistoryBack` ponovo Prev, inače Next).
  - `TrackFailureStreak` broji neuspehe zaredom i vraća se na 0 samo kad neka pesma uspešno krene. Zato posle pauze zbog neuspeha, ako problem i dalje traje, već prvi sledeći neuspeh ponovo pauzira, umesto da preskoči još pesama. Brojač se ne čuva u sesiji.
  - Granica je `TrackFailureOptions.PauseAfterConsecutiveFailures` (0–100, podrazumevano 5; 0 isključuje pravilo). Prosleđuje se pri svakoj proveri, pa promena podešavanja važi odmah.

**Prelazi između pesama:**
- Jedno podešavanje `TrackTransitionMode { Crossfade, Gapless }` (u specifikaciji je ranije pisalo `TransitionMode`; preimenovano jer `Transition*` u kodu znači tranziciju plejlisti), podrazumevano Crossfade. Uz njega dužina crossfade-a, koju UI gasi kad je izabran Gapless.
- **Crossfade:** kraj pesme se stapa sa početkom sledeće, sa equal-power krivom (sin/cos), da glasnoća ne propadne u sredini. Početak se računa po broju pročitanih sample-ova, ne po prijavljenom trajanju. Kod kratkih pesama crossfade traje najviše pola pesme (kraće od dve).
- **Gapless:** pesme se nastavljaju bez preklapanja i bez pauze. MP3 i AAC imaju enkoderski delay (desetine ms), koji Media Foundation verovatno ne odseca, pa na kontinuiranim albumima prelaz neće biti savršen. Odsecanje može kasnije da se doda kao wrapper.
- Sledeća pesma se otvara i baferuje unapred (oko 15 s pre početka prelaza: kraja trenutne, odnosno početka crossfade-a).
- Ručni Next, Prev, Seek i Stop imaju kratak fade (oko 300 ms), da ne bi kliktalo. Pauza i nastavak imaju kraći fade (150 ms), da pauza deluje odmah.
- **Implementacija** (`VukinamP.Playback.TrackTransitions`, `VukinamP.Audio.Mixing`, korak 15):
  - Podešavanja (grupa "Zvuk"): `sound.trackTransition` (`TrackTransitionModeSetting`, podrazumevano Crossfade) i `sound.crossfadeDuration` (`CrossfadeDurationSetting`, 1–12 s, korak 1 s, podrazumevano 5 s). `GetTrackTransitionOptions()` daje `TrackTransitionOptions` (način, dužina, `Overlap`: dužina uz Crossfade, nula uz Gapless). Dužina crossfade-a preko `IsEnabled` kaže da uz Gapless nema uticaja, pa je UI gasi, a vrednost ostaje.
  - Prelaz radi engine, jer samo audio nit zna tačan okvir kraja: kontroler čim učita sledeću pesmu unapred zakaže je (`IPlaybackEngine.ScheduleNext`), engine je pusti sam i javi `TrackStarted`; za prethodnu pesmu `TrackEnded` tada ne stiže. Kontroler na `TrackStarted` preuzima zakazanu pesmu kao trenutnu i upisuje njeno stanje izbora (pauza ostaje ako je prelaz počeo dok se pesma utišavala za pauzu).
  - Trenutna pesma se menja na početku prelaza (početak crossfade-a, odnosno kraj prethodne kod gapless-a): od tada snimak, pozicija i seek važe za novu pesmu, a stara se samo dovršava (utišava). Next ili Prev usred crossfade-a sklanjaju obe kratkim fade-om.
  - Promena od koje izbor zavisi (queue, plejliste, Shuffle/Repeat, tranzicija) otkazuje zakazanu pesmu (`Unschedule`). Ako je prelaz u engine-u već počeo (poruka još nije stigla), otkazivanje ne uspe, pesma se preuzima, a promena važi od sledeće; izmena queue-a se zato primenjuje i na stanje zakazane pesme. Next pušta zakazanu pesmu odmah (ručni prelaz od 300 ms), a Stop, Prev i ručni izbor je otkazuju.
  - Promena načina ili dužine važi odmah: kontroler sluša `ISettings.Changed` i postavlja `IPlaybackEngine.CrossfadeDuration` (i za već zakazanu pesmu, dok prelaz ne počne). Učitavanje unapred kreće `PreloadLeadTime` (15 s) plus dužina crossfade-a pre kraja.

**Plejliste i M3U:**
- Plejliste se čuvaju i učitavaju u **M3U** formatu (`.m3u` i `.m3u8`, UTF-8).
- Redovi su lokalne putanje (i relativne) ili YouTube URL-ovi. Za YouTube se čuva samo URL videa, nikad privremeni link za stream.
- `#EXTINF` čuva naslov i trajanje, da UI ne mora da zove yt-dlp samo za prikaz. Naslov se piše kao "Izvođač - Naslov", a pri čitanju se deli na prvom " - ". Trajanje se čuva u celim sekundama (`-1` = nepoznato).
- `#PLAYLIST:` čuva ime plejliste. Ako ga nema, ime je ime fajla.
- Lokalne putanje se pišu kao u Winampu: relativno ako je fajl u folderu plejliste ili podfolderu, inače apsolutno. Čitač prihvata i `file:///` URI-je.
- Fajl se piše u UTF-8 bez BOM-a; čitač prepoznaje BOM. Neprepoznati redovi se preskaču i prijavljuju (broj reda), ne prekidaju čitanje.
- Prepoznavanje redova je iza `IM3uLocationCodec`: nov izvor dodaje svoj codec, čitač i pisač se ne menjaju.
- Ista pesma (isti `TrackId`) može da bude samo jednom u plejlisti; duplikat se ignoriše.
- `Playlist` i `PlaylistSet` su nepromenljivi: izmena vraća novu instancu, pa UI i kontroler mogu bezbedno da dele referencu.

**Queue i istorija:**
- Queue se može ručno menjati (dodavanje, uklanjanje, premeštanje). U prozoru plejliste se podrazumevano ne prikazuje (podešavanje `playlist.showQueue` i stavka "Show queue" u meniju plejliste; dugme × desno u natpisu "QUEUE (n)" ga sakriva, a pesme ostaju u redu: odluka korisnika posle koraka 34, ranije je × praznio queue, što sada radi "Clear queue" iz desnog klika na queue); i kad se ne vidi, pesme u queue-u u listi plejliste imaju oznaku mesta "[1]", "[2]"… (kao u Winampu), a dodavanje u queue se kratko javlja u natpisu glavnog prozora ("Queued: …").
- Kad se queue isprazni, nastavlja se tačno ono što je bilo predodređeno pre dodavanja u queue: automatski izbor koji je tada već bio napravljen (učitan unapred) ili bi tada došao (`PlannedTrack`, vidi Implementaciju koraka 18, dopuna). Pesma puštena iz queue-a računa se kao odsvirana u svojoj plejlisti, pa se ne ponavlja dok ne prođu sve pesme.
- Ručno dodata pesma ima prednost nad automatskim izborom i računa se kao odsvirana u svojoj plejlisti.
- Istorija odsviranih pesama služi za Prev. Next posle Prev prvo ide unapred kroz istoriju, pa tek onda bira novu pesmu.
- **Implementacija** (`VukinamP.Playback.Queueing`, `History` i `Selection`):
  - `PlayQueue` je nepromenljiv red. Pesma može da bude u njemu samo jednom (po `TrackId`), pa komande iz UI-ja (ukloni po `TrackId`, premesti) pogađaju pravu pesmu i kad se red u međuvremenu pomeri; dodavanje pesme koja je već u redu ne radi ništa. `Insert(0, …)` znači "pusti sledeće". Red ne zavisi od plejlisti: može da sadrži pesmu koja nije ni u jednoj plejlisti, a uklanjanje pesme iz plejliste ne uklanja je iz reda.
  - `Playlist` i `PlayQueue` dele `UniqueTrackList` (uređen spisak bez duplikata, sa indeksom po `TrackId`).
  - `PlaybackHistory` čuva unose (najviše 100, najstariji se brišu) i poziciju trenutne pesme. Radi kao istorija u pregledaču: Prev ide unazad, Next posle Prev unapred, a nova pesma (iz queue-a, automatski ili ručni izbor) upisuje se posle trenutne i briše deo istorije unapred. Ista pesma ne ide dvaput zaredom (ponovno puštanje trenutne samo osveži njen unos). Istorija ne zavisi od plejlisti. `History.Current` je poslednja puštena pesma (za nastavak pozicije pri pokretanju).
  - `TrackSelectionState` (queue, istorija, ciklusi, krediti) je deo `PlaybackSessionState`. `Reconcile(set)` ga usklađuje posle izmene skupa plejlisti.
  - `NextTrackSelector` nema stanje: `SelectNext` ide redom queue, istorija unapred, pa `AutoTrackSelector`; `SelectPrevious` je Prev (kad pre trenutne nema ničega, vraća "nema pesme", pa kontroler može da pusti trenutnu ispočetka); `SelectTrack` je ručni izbor (dvoklik u plejlisti, prevlačenje u glavni prozor). Rezultat je `TrackSelection`: pesma, izvor (`TrackSelectionSource`), `State` i `StateAfterFailure`.
  - Pesma iz queue-a se, kad dođe na red, označava kao odsvirana u svim plejlistama u kojima je, bez pomeranja sidra. Ručno izabrana pesma iz plejliste pomera sidro te plejliste (redni redosled nastavlja posle nje) i uklanja se iz queue-a ako je bila u njemu.
  - Kretanje kroz istoriju (Prev, Next posle Prev) ne menja cikluse, kredite ni nedavne pesme.
  - Kontroler upisuje `State` tek kad pesma krene. Izbor napravljen unapred (učitavanje oko 15 s pre kraja) zato može da se odbaci bez posledica, npr. kad se queue ili plejliste u međuvremenu promene.

**Normalizacija glasnoće:**
- **Izmena posle koraka 34 (zahtev korisnika):** podrazumevano se sledeća pesma **izjednačava sa prethodnom**, kako se ona čula (posle tihe pesme i sledeća je tiha, bez obzira na žanr), da nema naglog skoka jačine; fiksni cilj je i dalje izbor ("Match loudness to"). Ispravka je interna (ne dira pojačalo) i **prati slajder glasnoće**: tačna je na položaju slajdera kad je pesma izmerena, a na vrhu slajdera svaka pesma svira punom jačinom i na dnu je tišina, pa ispravka nikad ne oduzima opseg. Pojačana pesma na pomeranje slajdera nagore raste srazmerno sporije, stišana srazmerno brže, i sve se izjednače na vrhu. Na samom vrhu (100%) ispravke nema. Nivo zadaje korisnik: prva pesma svira kako jeste, a sledeća se izjednačava sa onim što korisnik čuje posle svojih podešavanja slajdera (i svakog kasnijeg). Vidi "Izjednačavanje glasnoće uz slajder" u odeljku 6.
- Svaka pesma se dovodi na **fiksni cilj glasnoće**, meren u LUFS (ITU-R BS.1770). Podrazumevano −18 LUFS, podesivo. (Od izmene posle koraka 34 samo uz izbor "The target loudness".)
- Glasnoća se meri unapred: sledeća pesma se u pozadini dekoduje cela i meri se integrisana glasnoća i peak. Rezultat se kešira po fajlu (putanja, veličina, vreme izmene), pa se svaki fajl meri samo jednom.
- Ako merenje ne stigne (korisnik klikne pesmu), puštanje kreće sa 0 dB i glatko prelazi na izračunatu vrednost.
- Pojačanje je ograničeno: najviše +12 dB (podesivo), i peak × gain ne sme da pređe plafon. Promena je glatka.
- Uključuje se i isključuje u podešavanjima.
- **Implementacija** (korak 16; `VukinamP.Core.Loudness`, `VukinamP.Audio.Loudness`, `VukinamP.Playback.Normalization`, `VukinamP.Infrastructure.Loudness`):
  - `TrackLoudness` (Core): integrisana glasnoća u LUFS (null kad ne može da se izmeri: tišina ili manje od 400 ms) i najveći uzorak (linearno, 1 = 0 dBFS). `ILoudnessAnalyzer` meri ceo fajl (sinhrono, sporo), a `ILoudnessProvider` daje glasnoću iz keša ili merenjem u pozadini (null kad ne uspe; razlog u log).
  - `LoudnessMeter` (Audio): ITU-R BS.1770-4 / EBU R 128. K-filter (`KWeightingFilter`: high-shelf pa RLB high-pass; koeficijenti se računaju za svaku frekvenciju iz analognih parametara, kao u libebur128, pa na 48 kHz daju vrednosti iz standarda), blokovi od 400 ms sa preklapanjem 75 % (koraci od 100 ms), apsolutni prag −70 LUFS, relativni −10 LU. Svi kanali imaju težinu 1. Čuva energiju svakog bloka iznad apsolutnog praga (oko 290 KB za sat zvuka). Vrh je sample peak, ne true peak (vrhove između uzoraka hvata limiter). Testovi: EBU Tech 3341 slučajevi 1–5 (±0,1 LU), druge frekvencije uzorkovanja, odziv K-filtera.
  - `LoudnessAnalyzer` (Audio) dekoduje fajl preko `AudioFileOpener` i meri stereo zvuk kakav se pušta (mono udvojen, višekanalni miksovan `StereoChannelMixer`-om), u izvornoj frekvenciji. Mono se zato meri kao dual mono (3 dB glasnije nego mono po BS.1770), jer se tako i čuje.
  - Pravilo pojačanja (`LoudnessNormalizer.GetGainDecibels`, čista funkcija): cilj − glasnoća. Pojačavanje je ograničeno na `MaxBoost` i na rezervu do plafona (`NormalizationOptions.PeakCeiling`, −1 dBFS kao limiter). Plafon samo ograničava pojačavanje: tiha pesma čiji je vrh već iznad plafona se zbog njega ne utišava. Utišavanje nije ograničeno. Isključena normalizacija, nepoznata ili neizmerljiva glasnoća: 0 dB.
  - Podešavanja (grupa "Zvuk"): `sound.normalization` (podrazumevano uključeno), `sound.normalizationTarget` (−30 do −10 LUFS, −18), `sound.normalizationMaxBoost` (0–20 dB, 12). Cilj i pojačanje UI gasi kad je normalizacija isključena. `GetNormalizationOptions()` daje `NormalizationOptions`.
  - Engine: `IPlaybackEngine.SetTrackGain(track, dB)` (−60 do +30 dB). Pojačanje je treći `FadeEnvelope` ulaza miksera (`MixerInput.TrackGain`), primenjuje se pre ručnog fade-a i pretapanja i prenosi se na deck-ove koje napravi seek. Dok se pesma ne čuje (pripremljena, zakazana a nije krenula, pauzirana i utišana) važi odmah; dok svira menja se glatko za `AudioEngineOptions.TrackGainRampDuration` (2 s).
  - Kontroler: dok se pesma otvara (resolver, pa engine), uporedo traži i glasnoću (`PlayerController` dobija `ILoudnessProvider`; bez njega sve ide sa 0 dB). Glasnoća poznata pre početka (keš) se zadaje pre `Play`/`ScheduleNext`, pa važi od prvog uzorka; inače pesma kreće sa 0 dB, a rezultat stiže kao komanda i pojačanje se glatko menja. Merenje (`LoudnessMeasurement`) pripada pripremi, pa pesmi koja svira, i prekida se kad pesma ode (odbačena, preskočena, Stop, zamenjena). Promena podešavanja normalizacije odmah menja pojačanje trenutne i pripremljene pesme. Sledeća pesma se meri pri učitavanju unapred (15 s plus crossfade pre prelaza), pa je obično izmerena pre nego što krene.
  - `LoudnessService` (Infrastructure) je `ILoudnessProvider` sa kešom: ključ je puna putanja (bez razlike velikih i malih slova), a fajl je isti ako su veličina i vreme izmene isti. Merenja idu jedno po jedno, redom, na sopstvenoj niti (`BelowNormal`, MTA); isti fajl se ne meri dvaput istovremeno, a merenje koje više niko ne čeka se prekida ili izbacuje iz reda. Neuspelo merenje se ne pamti; neizmerljiv rezultat (tišina) se pamti. Najviše 10.000 fajlova (oko 300 B po unosu); kad se napuni, briše se najduže nekorišćen. Fajl `loudness.json` (`IAppPaths.LoudnessCacheFile`, u korenu podataka, ne u YouTube kešu koji se čisti): `{ "version": 1, "entries": [ { "path", "size", "modified", "lastUsed", "loudness", "peak" } ] }`, UTF-8 bez uvlačenja, generisan serializer, atomski upis (`AtomicFileWriter`) 5 s posle poslednje promene, ponovni pokušaj posle 30 s, poslednji upis pri gašenju. Čitanje je tolerantno (BOM, komentari, zarezi na kraju, noviji format; neispravan unos se preskače): glavni fajl, pa `.bak`, pa prazan keš. `Program` ga učitava pri pokretanju, uporedo sa podešavanjima.

**Podešavanja:**
- Početni set:
  - **tranzicija:** trajanje, naglost prelaza, tip krive;
  - **zvuk:** normalizacija (uključi/isključi, na šta se izjednačava: prethodna pesma ili cilj, cilj u LUFS, maksimalno pojačanje), `TransitionMode`, dužina crossfade-a, izlazni audio uređaj;
  - **ponavljanje i greške:** anti-repeat (broj pesama, 0–100), broj neuspeha pre pauze (0 = isključeno);
  - **YouTube:** veličina keša, ponašanje linka plejliste;
  - **pretraga (korak 31):** koristi Everything kad radi, prekidači iz menija "Search";
  - **plejer:** korak premotavanja, nastavi poziciju u poslednjoj pesmi pri pokretanju, interval čuvanja sesije, kuda Ctrl+S čuva fajl (pita ili zadati folderi) i spisak tih foldera;
  - **Windows:** zatvaranje prozora ide u tray, uvek na vrhu, spreči spavanje računara dok svira, povezivanje tipova fajlova;
  - **ostalo:** prioritet procesa, ponašanje na start (oba u koraku 32), izgled prozora (kasnije, uz skinove);
  - **video (koraci 33–34):** prikazuj video, hardversko dekodovanje, kašnjenje zvuka i korak, prozor po veličini videa, odnos stranica, kontrole na celom ekranu, naziv pesme na početku i položaj, uvek na vrhu (vidi "Video" ispod).
- Shuffle i Repeat su dugmad u glavnom prozoru i pamte se kao stanje.
- Novo podešavanje je nova klasa definicije. UI ga prikazuje automatski.
- **Implementacija** (`VukinamP.Core.Settings`, `VukinamP.Infrastructure.Settings`, `Paths` i `Files`; definicije u projektu funkcije):
  - `ISettingDefinition` / `ISettingDefinition<T>`: ključ, grupa (`SettingGroup`; poznate su u `SettingGroups`), naziv i opis (na engleskom, kao sav tekst koji korisnik vidi; odluka posle koraka 18), redosled u grupi, vrsta (`SettingValueKind`), podrazumevana vrednost, `Validate`, i JSON oblik (`TryReadJson`, `WriteJson`), pa nova vrsta ne menja store. `IsEnabled(valueOf)` kaže da li podešavanje ima uticaja uz vrednosti drugih (podrazumevano da; dužina crossfade-a uz Gapless nema); UI tada gasi kontrolu, a dijalog može da prosledi i neprimenjene vrednosti. Skraćenica `settings.IsEnabled(definicija)` čita trenutne vrednosti. Gotove apstraktne vrste: `BooleanSetting`, `IntegerSetting` (opseg, korak, jedinica), `DurationSetting` (opseg, korak; u JSON-u broj sekundi), `ChoiceSetting<TEnum>` (ponuđene vrednosti; u JSON-u ime), `DynamicChoiceSetting` (od koraka 28: izbor iz spiska koji se zna tek dok program radi, npr. audio uređaji; vrednost je tekst, `IDynamicChoiceSetting.GetChoices(trenutna)` daje ponude i uvek uključuje trenutnu vrednost, i kad je nedostupna; provera ne traži da vrednost bude ponuđena). UI za opseg, korak i izbore čita `IIntegerSetting`, `IDurationSetting`, `IChoiceSetting`. Konkretno podešavanje je `sealed` klasa sa statičkim `Instance`; konstruktor proverava da je podrazumevana vrednost ispravna.
  - Ključ je stabilan (`transition.duration`): segmenti od slova i cifara, počinju malim slovom, odvojeni tačkom. Njegova promena bi korisniku izgubila vrednost.
  - `SettingsCatalog` je skup svih definicija (jedinstveni ključevi, grupa opisana svuda isto), poređan po grupi, redosledu i ključu. Composition root ga sastavlja iz `PlaybackSettings.All` i listi ostalih projekata; UI iz njega gradi dijalog.
  - `ISettings` (Core): `GetValue<T>`, `GetValueObject`, `Apply` i `Changed`. Skraćenice `Set`, `Reset`, `ResetAll` su ekstenzije. `Apply` je sve ili ništa: ako je bar jedna vrednost neispravna, ne primenjuje se nijedna, a `SettingsApplyResult.Errors` navodi koje i zašto (neispravna vrednost nije izuzetak). Vrednost jednaka trenutnoj nije promena. Jedna primena daje jedno obaveštenje `SettingsChangedEventArgs` sa stvarnim promenama (staro i novo).
  - `SettingsService` (Infrastructure) drži nepromenljiv snimak vrednosti: čitanje ne zaključava i važi sa svake niti, pre `LoadAsync` je sve podrazumevano. `Changed` se poziva sinhrono na niti pozivaoca (UI sam prelazi na UI nit), a izuzetak slušaoca ide u log i ne sprečava ostale. Čuvanje je odloženo (500 ms posle poslednje promene, preko `TimeProvider`), pa slajder ne piše po disku na svaku sličicu; `SaveAsync` upisuje odmah, `DisposeAsync` radi poslednji upis, a neuspeo upis se ponavlja posle 10 s.
  - `ISettingsStore` je u Core, a `JsonSettingsStore` u Infrastructure: `{ "version": 1, "values": { "ključ": vrednost } }`, UTF-8 uvučen, atomski upis kao kod sesije. Čitanje je tolerantno (komentari, zarezi na kraju, BOM, noviji format): vrednost pogrešnog oblika, van opsega ili nepoznatog ključa se preskače i prijavljuje, a podešavanje ostaje podrazumevano. Glavni fajl, pa `.bak`, pa prazan skup. Upis piše sva podešavanja iz kataloga (i podrazumevana); nepoznati ključevi se ne čuvaju.
  - `AtomicFileWriter` je zajednički atomski upis (privremeni fajl, `Flush(true)`, `File.Replace` sa `.bak`, rezerva kopiranjem) za `JsonSettingsStore` i `JsonSessionStore`.
  - Podešavanja u `VukinamP.Playback.Settings` (`PlaybackSettings.All`): `transition.duration` (1 min–24 h, podrazumevano 60 min), `transition.sharpness` (0–100, 50), `transition.curveType` (`TransitionCurveKind`, sada samo Cosine; `TransitionCurves.Create` pravi krivu), `sound.normalization` (uključeno), `sound.normalizationTarget` (−30 do −10 LUFS, −18), `sound.normalizationMaxBoost` (0–20 dB, 12), `sound.trackTransition` (Crossfade ili Gapless, Crossfade), `sound.crossfadeDuration` (1–12 s, 5 s), `shuffle.antiRepeatCount` (0–100, 10), `errors.pauseAfterFailures` (0–100, 5; 0 isključuje), `player.sessionSaveInterval` (5 s–10 min, 30 s). Granice dolaze iz konstanti postojećih `*Options` klasa. Ekstenzije `GetTransitionSchedule`, `GetNormalizationOptions`, `GetTrackTransitionOptions`, `GetTrackOrderOptions`, `GetTrackFailureOptions`, `GetSessionSaveOptions` pretvaraju podešavanja u opcije; komponente ih zovu pri svakom korišćenju, pa promena važi odmah. Ostala podešavanja iz spiska iznad dodaje korak funkcije kojoj pripadaju (zvuk u koracima 13–16 i 28, YouTube u 22–23, plejer u 29, Windows u 30, distribucija u 32). Izuzetak: povezivanje tipova fajlova (`windows.fileAssociation`, `FileAssociationSetting` u `UiSettings.All`) je dodato u koraku 27, uz "Open with". Izlazni uređaj (`sound.outputDevice`, `OutputDeviceSetting`) je u `VukinamP.Audio.Settings` (`AudioSettings.All`, ekstenzija `GetOutputDeviceId`), od koraka 28. Korak 30 je dodao u `UiSettings.All`: `windows.minimizeToTray`, `windows.closeToTray`, `windows.alwaysOnTop` (podrazumevano isključeno), `windows.preventSleep` (uključeno) i `player.sleepTimerAction` (`SleepTimerAction`: Pause ili Exit, podrazumevano Pause). Korak 31 je dodao grupu "Search" (`SettingGroups.Search`, između YouTube-a i plejera; `SearchSettings.All` u `VukinamP.Sources.Settings`): `search.useEverything` (uključeno), `search.matchCase`, `search.matchWholeWord`, `search.matchPath`, `search.matchDiacritics`, `search.regex` (isključeno); ekstenzije `GetFileSearchOptions`, `GetUseEverything`. Korak 32 je dodao grupu "Other" (`UiSettings.All`): `other.processPriority` (`ProcessPriorityClass`: Normal, AboveNormal, High; Normal) i `other.startupAction` (`StartupAction`: Nothing ili Play; Nothing).
  - `IAppPaths` (Core) i `AppPaths` (Infrastructure): `RootDirectory`, `SettingsFile` (`settings.json`), `SessionFile` (`session.json`), `LoudnessCacheFile` (`loudness.json`, korak 16), `SearchIndexFile` (`search-index.bin`, korak 31), `PlaylistsDirectory` (`playlists`, korak 20), `CacheDirectory` (`cache`), `ToolsDirectory` (`tools`), `LogsDirectory` (`logs`). Prenosivi režim je kad pored programa postoji `VukinamP.portable`: koren je tada sam folder programa; inače `%LOCALAPPDATA%\VukinamP`. `AppPaths` ne pravi foldere; ko piše, prvo napravi folder (store-ovi to rade).

**Integracija sa Windowsom:**
- Multimedijalni tasteri (Play/Pause, Next, Prev, Stop) i tasteri na slušalicama rade i kad prozor nije u fokusu. Windows medijske kontrole (System Media Transport Controls) i overlay glasnoće prikazuju naslov i izvođača. Urađeno u koraku 26 (vidi korak 26 u odeljku 6).
- Prevlačenje fajlova i foldera: u glavni prozor (dodaje u izabranu plejlistu i odmah pušta prvu), u listu plejliste (umeće na mesto gde je pušteno), na karticu plejliste (dodaje na kraj te plejliste), na traku sa karticama van kartica (svaki folder postaje nova plejlista sa imenom foldera; fajlovi i linkovi uz njih jedna plejlista sa imenom foldera prvog fajla, samo linkovi "YouTube"; folder bez pesama ne pravi plejlistu; prikazuje se prva nova) ili u queue (dodaje u queue). Urađeno u dopuni koraka 18, ranije od koraka 27.
- "Open with": dvoklik na podržan fajl otvara ga u plejeru (povezivanje tipova fajlova se uključuje u podešavanjima). Putanje stižu kao argumenti komandne linije. Urađeno u koraku 27 (vidi korak 27 u odeljku 6).
- Samo jedna instanca programa: drugo pokretanje šalje putanje postojećem prozoru i izdiže ga. Urađeno u koraku 27.
- Tray ikona sa menijem (Play/Pause, Next, Prev, Izlaz). Minimizovanje u tray, a zatvaranje prozora može (podešavanje) da ostavi plejer da svira.
- Naslov prozora i trake zadataka prikazuje trenutnu pesmu. U pregledu na traci zadataka su dugmad Prev/Play/Next.
- Računar ne ide u spavanje dok svira muzika (podesivo).
- Mute (taster M i stavka menija; u glavnom prozoru samo lampica koja svetli dok se zvuk čuje i gasi se uz Mute, odluka korisnika posle koraka 31b) i "uvek na vrhu".
- **Sleep timer:** "ugasi posle X minuta" ili "posle ove pesme"; glasnoća se utišava (fade out), pa se pauzira ili program izlazi.
- Sve iz ovog spiska (tray, uvek na vrhu, mute, sleep timer, spavanje, naslov i dugmad na traci zadataka) urađeno je u koraku 30 (vidi korak 30 u odeljku 6).

**Audio uređaj:**
- Izbor izlaznog uređaja u podešavanjima (podrazumevano: podrazumevani Windows uređaj). Ako izabrani uređaj nestane, plejer prelazi na podrazumevani i upisuje to u log; kad se uređaj vrati, vraća se na njega. Urađeno u koraku 28 (vidi korak 28 u odeljku 6).

**Zapamćeno stanje:**
- Glasnoća, balans, mute, shuffle, repeat, položaj i veličina prozora, otvorene plejliste i pozicija u poslednjoj pesmi (pri pokretanju nastavlja odatle, podesivo). Položaj i veličina prozora i podešavanje nastavka pozicije urađeni su u koraku 29; mute u koraku 30.
- Stanje se čuva periodično (podrazumevano na 30 s), ne samo pri izlasku, pa pad programa ne briše sesiju ni tranziciju. Upis je atomski.
- **Implementacija** (`VukinamP.Playback.Session` i `VukinamP.Infrastructure.Session`):
  - `PlaybackSessionState` (nepromenljiv record): otvorene plejliste (`SessionPlaylist`: `PlaylistId` i puna putanja M3U fajla, po redosledu tranzicije), `TransitionClockState`, `PlaybackModes`, `TrackSelectionState` i `ResumePosition` (pozicija u `History.Current`). Pesme plejlisti su u M3U fajlovima; sesija pamti Id plejliste, jer ga M3U nema, a ciklusi i krediti su vezani za njega. Glasnoća (`Volume`, 0–1, podrazumevano 1), balans (`Balance`, −1 do 1, 0) i raspored prozora (`Windows`, `WindowLayout`: da li je prozor plejliste otvoren) dodati su u dopuni koraka 20; od koraka 29 `WindowLayout` ima i "Double size" i položaje i veličinu prozora (vidi korak 29 u odeljku 6), a od koraka 31 i položaj i veličinu prozora "Search" (`SearchLocation`, `SearchSize` u pikselima ekrana; u JSON-u `windows.search` i `windows.searchSize`), a od koraka 34 i prozora "Video" (`VideoVisible`, `VideoLocation`, `VideoSize`; u JSON-u `windows.videoVisible`, `windows.video`, `windows.videoSize`); od koraka 30 i `Muted` (podrazumevano ne; u JSON-u `muted`, nedostajuće polje znači da zvuk nije utišan).
  - `ISessionStore` je u Playback, a `JsonSessionStore` u Infrastructure. JSON (UTF-8, camelCase, uvučen) ima svoj oblik (`SessionDocument` i ostali `*Document` tipovi), odvojen od domenskih tipova, sa poljem `version` (sada 1). Serializer je generisan (`SessionJsonContext`), bez refleksije.
  - Pesme se u JSON-u pišu kao vrsta i vrednost (`file` i puna putanja sa originalnim slovima, `yt` i VideoId), preko `ISessionLocationCodec`; nov izvor dodaje svoj codec. U ciklusima i nedavnim pesmama čuvaju se samo `TrackId`-jevi.
  - Atomski upis: sadržaj se napravi u memoriji, upiše u `session.json.tmp` i spusti na disk (`WriteThrough` i `Flush(true)`), pa `File.Replace` zameni glavni fajl i stari pretvori u `session.json.bak`. Ako zamena nije podržana (npr. mrežni disk), radi se kopija pa premeštanje. Upisi se ne preklapaju.
  - Čitanje: glavni fajl, pa `.bak`, pa početno stanje. Zaostali `.tmp` se ne čita. Čitanje je tolerantno: neispravna stavka (nepoznata vrsta pesme, loš Id, relativna putanja, ciklus ili kredit plejliste koja nije otvorena) se preskače, a negativno vreme postaje 0. Pozicija istorije prati trenutnu pesmu, a ako je ona preskočena, uzima se prethodna. Noviji format se čita koliko je poznat. Sve to ide u `SessionLoadResult.Issues` i u log.
  - `PeriodicSessionSaver` (Playback) čuva ceo `SessionSnapshot` (od koraka 20; vidi ispod) preko `TimeProvider` tajmera (`SessionSaveOptions.Interval`, 5 s do 10 min, podrazumevano 30 s), samo kad se stanje promenilo. Otkucaj dok je upis u toku se preskače, a neuspeo upis ide u log i ponavlja se na sledećem otkucaju. `SaveNowAsync` upisuje odmah, a `DisposeAsync` zaustavlja tajmer i radi poslednji upis. Snimak stanja se čita sa niti tajmera, pa kontroler drži poslednje nepromenljivo stanje u polju koje se samo zamenjuje.
  - **Vraćanje i čuvanje sesije (korak 20):** `SessionSnapshot` (Playback) su plejliste sa pesmama (`PlaylistSet`) i `PlaybackSessionState`, uzeti iz istog objavljenog stanja kontrolera (`PlayerController.GetSessionSnapshot()`). Jednakost: stanje po vrednosti, plejliste po referenci (nepromenljive su), pa saver preskače nepromenjen snimak. `ISessionSnapshotStore` (Playback) učitava i čuva ceo snimak; `ISessionStore` i `JsonSessionStore` ostaju samo za `session.json`.
  - Pesme plejlisti su u M3U fajlovima u folderu programa: `IAppPaths.PlaylistsDirectory` (`playlists`), fajl `<PlaylistId>.m3u8` (`#PLAYLIST:` ime, `#EXTINF` naslov, izvođač i trajanje). Plejlista u programu nije vezana za korisnikov M3U: "Load from M3U" pravi kopiju, a program čuva svoju. `SessionPlaylistStore` (Infrastructure) piše plejlistu samo kad se njena instanca promeni (pamti koja je instanca upisana u koji fajl, i posle učitavanja), atomski (`AtomicFileWriter`, sa `.bak`). Fajl plejliste: onaj u koji je već pisao, pa onaj iz sesije, pa nov po Id-ju. Briše samo fajl (i `.bak`) plejliste uklonjene u programu i samo iz svog foldera; korisnikove fajlove nikad. Čitanje: glavni fajl, pa `.bak` (pa se glavni upisuje ponovo), a ako nema ni njega, plejlista se izostavlja i to ide u `Issues`; fajl koji ne može da se pročita se ne briše. Isti fajl za dve plejliste: druga se preskače. Fajl bez `#PLAYLIST` dobija ime "Playlist".
  - `SessionSnapshotStore` (Infrastructure) spaja oba: učitavanje je `session.json`, pa plejliste iz njega (izostavljene nestaju i iz stanja, a njihove cikluse i kredite kontroler uklanja pri usklađivanju); čuvanje ide redom: izmenjene plejliste, pa stanje sa fajlovima svih plejlisti, pa brisanje fajlova uklonjenih plejlisti. Tako pad u bilo kom trenutku ostavlja sesiju koja ne pokazuje na obrisan fajl (najviše ostane fajl viška). Upisi se ne preklapaju.
  - `PlayerStartup.FromSession(snimak, ime)`: bez ijedne plejliste (prvo pokretanje, nedostupni fajlovi) pravi jednu praznu "Playlist".
  - `Program`: sesija se učitava pre UI konteksta, uporedo sa podešavanjima i kešom glasnoće. Saver kreće odmah, a promena `player.sessionSaveInterval` menja interval (`UpdateOptions`). Pri odjavi ili gašenju Windowsa (`SystemEvents.SessionEnding`) upis se čeka najviše 3 s. Pri izlasku: kontroler se zaustavi, pa poslednji upis (pesma je još u engine-u, pa je pozicija tačna), pa engine.
  - **Dopuna posle probe:** pamte se i glasnoća, balans i otvoren prozor plejliste. Kontroler pri pokretanju postavlja glasnoću i balans u engine i vraća ih u `GetSessionState`. `WindowLayout` zna samo UI: `MainForm` ga drži u polju koje se samo zamenjuje (čita ga nit čuvanja), menja ga kad se prozor plejliste otvori ili zatvori, osim pri minimizovanju i zatvaranju glavnog prozora, a `Program` ga dodaje snimku kontrolera (`SessionSnapshot.WithWindows`). U JSON-u su `volume`, `balance` i `windows.playlistVisible`; nedostajuće polje (stariji fajl) je podrazumevano bez prijave, a vrednost van opsega je podrazumevana uz prijavu. Traka pozicije sada ima klizač i kad je plejer zaustavljen, a poslednja pesma je poznata (posle pokretanja ili Stop-a): `PlayerSnapshot.CanSeek` je tada tačno, a premotavanje menja poziciju od koje kreće sledeći Play (kontroler je to već podržavao).
  - Metapodaci se pri vraćanju ne čitaju ponovo (dolaze iz `#EXTINF`). Od koraka 21 se pri pokretanju čitaju samo pesme bez poznatog trajanja (nikad pročitane, npr. program je zatvoren pre nego što su stigli podaci); vidi korak 21 u odeljku 6.

**Pretraga fajlova na računaru (prozor "Search", korak 31; zahtev korisnika):**
- Korisnik je tražio pretragu kao program **Everything** (voidtools, narandžasta lupa): ako Everything može da se iskoristi, koristi se; ako bi to krajnjem korisniku bilo teško da podesi, plejer mora da radi isto i bez njega. Odluka: oba. Kad je Everything pokrenut, rezultati stižu od njega (instant, ceo računar); kad nije (ili je isključen u podešavanjima), plejer sam indeksira diskove. Prozor i ponašanje su isti u oba slučaja. Plejer ne instalira Everything i ne zavisi od njega (Everything čita MFT preko svog servisa koji traži administratorsku instalaciju; plejer to ne može, pa njegov indeks čita foldere običnim nabrajanjem).
- Izgled kao Everything sa slike korisnika, bez menija koje plejer ne koristi: ostaje samo meni **Search** (Match Case Ctrl+I, Match Whole Word Ctrl+B, Match Path Ctrl+U, Match Diacritics Ctrl+M, Enable Regex Ctrl+R, i filteri Everything, Audio, Compressed, Document, Executable, Folder, Picture, Video), polje za pretragu, lista sa kolonama Name, Path, Size, Date Modified (klik na zaglavlje menja redosled) i statusna traka ("16,210 objects", "1 object selected, 4.62 MB", filter desno). Stavke Advanced Search, Add to Filters i Organize Filters su izostavljene (dijalozi koji plejeru ne trebaju).
- Svako otvaranje prozora kreće od filtera **Everything** (svi fajlovi i folderi; odluka korisnika posle koraka 31b, ranije Audio i podešavanje "Default filter", koje je uklonjeno); meni menja filter dok je prozor otvoren (i posle minimizovanja glavnog prozora). Prekidači se pamte kao podešavanja (grupa "Search").
- Sintaksa kao u Everything-u: razmak "i", `|` "ili" (veže jače), `!` "ne", navodnici, `*` i `?` (celo ime), termin sa `\` traži u putanji, funkcije `ext:`, `file:`, `folder:`, `path:`, `parent:` (direktno u folderu), `regex:`. Bez "Match Diacritics" "cevapi" nalazi "ćevapi", a "dorde" nalazi "Đorđe".
- Enter ili dvoklik pušta izabrano (dodaje u izabranu plejlistu, prva odmah svira); fajl koji plejer ne pušta otvara se svojim programom, kao u Everything-u. Dvoklik ili Enter na jedan folder (ili disk) ga ne dodaje u plejlistu, nego ga otvara na mestu (odluka korisnika posle koraka 31b): ostali rezultati ostaju, a ispod foldera se pojavi njegov sadržaj (podfolderi i svi fajlovi, po imenu), uvučen, obojen i uokviren; podfolder u njemu se otvara isto, a ponovni dvoklik zatvara. "Play" iz desnog klika i dalje dodaje pesme koje su direktno u folderu. Desni klik: Play, Add to playlist, Add to queue (Q), Open, Open path (Ctrl+Enter), Copy full path. Ctrl+A bira sve, a kad je fokus u otvorenom folderu (ili na njemu) samo fajlove i foldere direktno u tom folderu. Space u listi pauzira ili nastavlja pesmu. Ctrl+C kopira fajlove za Explorer, prevlačenje radi u plejlistu, glavni prozor i Explorer. Više fajlova se bira i samim mišem: pritisak na red koji nije izabran i vučenje nagore ili nadole, pa u stranu (ili van liste) prevlači sve izabrane (zahtev korisnika posle koraka 34). Prozor nikad ne briše ni ne menja fajlove (Delete ne radi ništa).
- Otvara se tasterom L (ranije Ctrl+F; izmena korisnika u `precice-tastature.md`), stavkama "Search files…" i "Add files or folder…" u menijima, dugmetom Eject i dugmetom "+" u plejlisti.

**Čuvanje fajla koji svira (Ctrl+S, zahtev korisnika):**
- Ctrl+S (svuda, i na celom ekranu) i stavka "Save file…" (glavni meni i meni prozora "Video") čuvaju **kopiju fajla koji svira**: lokalni fajl pod svojim imenom, YouTube pesmu kao zvuk iz keša pod imenom "Izvođač - Naslov.m4a". Neskinuta YouTube pesma ili nestao fajl: samo natpis.
- Podešavanje "Ctrl+S saves the playing file" (strana "Player"): **"Ask where to save it"** (podrazumevano; dijalog "Save file", počinje u poslednjem izabranom folderu, inače Music) ili **"To the preset folders"**: bez pitanja kopira u sve foldere iz podešavanja "Save to folders" (spisak, može više foldera; "Add…" i "Remove"; nepostojeći folder se napravi). Bez ijednog foldera ipak pita.
- Isti fajl (isto ime i veličina) se ne kopira ponovo ("Already saved"), drugi fajl istog imena ostaje, a kopija dobija broj ("ime (2)"). Kopija se piše u privremeni fajl i tek na kraju dobija ime; izvorni fajl se nikad ne menja. Ishod se javlja natpisom u glavnom prozoru i na slici. Detalji: "Tasteri na celom ekranu i Ctrl+S" u odeljku 6.
- Nova vrsta podešavanja **spisak foldera** (`FolderListSetting`, vrednost `FolderList`, u JSON-u niz stringova), sa svojim editorom u Preferences.

**Plejlista (prikaz):**
- Filter (kuca se deo naslova ili izvođača) i sortiranje u plejlisti. Pomereno u korak 31b (korak 31 je postao pretraga fajlova na računaru, vidi iznad). Urađeno u koraku 31b (vidi korak 31b u odeljku 6).
- **Filter:** polje ispod kartica (klik ili "Filter…" u meniju plejliste; prečica J je uklonjena na zahtev korisnika). Prikazuju se pesme čiji naziv, kakav se vidi u listi ("Izvođač - Naslov", bez oznaka ime fajla), sadrži ceo ukucani tekst, sa razmacima strogo (odluka korisnika posle koraka 31b: "all " nalazi samo "all" iza koga je razmak; ranije su reči tražene odvojeno), bez razlike slova i kvačica; redni brojevi ostaju brojevi iz cele plejliste. Dugme za sortiranje je u istom redu, desno od polja (odluka korisnika). Filter samo skriva redove: puštanje, uklanjanje i queue rade na prikazanim pesmama, premeštanje je isključeno, a prevučeni fajlovi idu na kraj plejliste. Esc briše filter, Enter u polju pušta prvu prikazanu pesmu.
- **Sortiranje (odluka korisnika posle koraka 31):** izbor načina sortiranja **odmah i trajno menja redosled pesama u plejlisti** (kao u Winampu), bez posebne komande "Primeni redosled" i bez razlike između prikaza i pravog redosleda. Pesma koja trenutno svira ostaje trenutna i svira dalje bez prekida; u listi je označena na svom novom mestu, a sledeća (bez shuffle-a) je ona posle nje u novom redosledu.
  - **Prvobitni redosled (zahtev korisnika: "sort kako su ubačene, da pamti prvo stanje"):** Sort > "Original order (as added)" vraća redosled pre prvog sortiranja. Pesme dodate posle sortiranja idu na kraj tog redosleda, obrisane nestaju iz njega, a ručno premeštanje ga ne menja. Stavka je siva dok plejlista nije sortirana; kad se redosled ručno vrati na prvobitni, plejlista se više ne računa kao sortirana. Pamti se i između pokretanja (u M3U plejliste programa, red `#VUKINAMP-ADDED:n` ispred pesme, samo kod sortirane plejliste; drugi plejeri ga preskaču kao komentar).
- Lista crta samo vidljive redove (virtuelna lista): plejlista od 10.000 pesama otvara se odmah. Urađeno u koraku 18.

**Distribucija i prenosivost:**
- Self-contained izdanje: ne traži instalaciju .NET-a na računaru.
- Prenosivi režim: ako pored programa postoji fajl `VukinamP.portable`, podešavanja, sesija, plejliste, keš, alati i logovi su u folderu programa (radi i sa USB-a). Inače su u `%LOCALAPPDATA%\VukinamP`. Program se ranije zvao VuknamP: stari folder `%LOCALAPPDATA%\VuknamP` se pri pokretanju preimenuje u novi, stari marker `VuknamP.portable` i dalje važi, stare plejliste se čitaju, a stari upisi u "Open with" i stara instalacija (folder programa, prečice) se uklanjaju.
- Dugme "Sačuvaj log" izvozi dijagnostiku u jedan fajl.
- Sve tri stavke su urađene u koraku 32 (vidi korak 32 u odeljku 6): `publish.ps1` pravi obično i prenosivo izdanje (ZIP), "Save log…" pravi ZIP sa logom, podešavanjima i opisom sistema.
- **Instaler (verzija 1.1.0, zahtev korisnika: "kao i ostale gotove aplikacije koje skidaš", gotov proizvod za druge):** `publish.ps1` pravi `VukinamP-<verzija>-Setup.exe` (Inno Setup 6, skripta `installer\VukinamP.iss`) i prenosivi ZIP za USB; obični ZIP više ne postoji. Instaler: čarobnjak, podrazumevano za trenutnog korisnika bez administratorskih prava (`%LOCALAPPDATA%\Programs\VukinamP`) ili za sve korisnike (Program Files), prečica u Start meniju (Windows taster i "vukinamp") i na desktopu (izbor u čarobnjaku), "Uninstall" u Settings > Apps, nova verzija preko stare (podešavanja ostaju), pokrenut VukinamP mora prvo da se zatvori. Deinstalacija briše i "Open with" upise (`VukinamP.exe --unregister`) i pita da li da obriše podešavanja i plejliste. Program sam ne pravi prečice (to je bio privremen pokušaj koji je korisnik odbio). Instaler nije digitalno potpisan (potreban kupljen sertifikat), pa SmartScreen pri prvom pokretanju traži "More info > Run anyway". Detalji: dopuna koraka 32 u odeljku 6.

**Video (koraci 33–34; zahtevi korisnika posle koraka 32):**
- **Poseban prozor za sliku.** Kad krene pesma sa slikom (MP4 i drugi formati koje Media Foundation čita), otvara se još jedan prozor, "Video", u kome ide snimak. Zvuk ide kroz isti lanac kao do sada (crossfade, normalizacija, glasnoća, Mute), a slika prati poziciju zvuka. Prozor ostaje otvoren između pesama. Za pesmu bez slike prikazuje tamnu pozadinu sa nazivom pesme. Zatvaranje ga isključuje: ostaje zatvoren i za sledeće pesme sa slikom (samo zvuk, slika se ni ne otvara) dok ga korisnik ne uključi iz menija ili sa Alt+V; to se pamti i posle ponovnog pokretanja (`WindowLayout.VideoClosed`, u JSON-u `windows.videoClosed`; odluka korisnika posle koraka 34, ranije ga je sledeća pesma sa slikom ponovo otvarala). YouTube pesme ostaju samo zvuk (keš ima samo zvuk; video sa YouTube-a je u `za-uraditi.md`).
- **Ceo ekran.** Ulazi se dvoklikom na sliku, dugmetom u prozoru ili sa Alt+Enter, a izlazi tasterom Esc, istim dugmetom, dvoklikom ili sa Alt+Enter. Ceo ekran je na monitoru na kome je prozor.
- **Kontrole preko slike na celom ekranu.** Kad se miš pomeri, dole se pojavi traka sa osnovnim komandama:
  - Prev, Play/Pause, Stop, Next;
  - traka pozicije sa premotavanjem, proteklo i ukupno vreme;
  - glasnoća i naziv pesme;
  - dugme za povratak u prozor ("window size").
  Traka i kursor nestaju posle oko 3 s bez pomeranja miša. Traka ne nestaje dok je miš iznad nje ili dok se premotava. Kursor se krije samo dok je prozor "Video" aktivan (dijalog preko slike, npr. Ctrl+S, ima kursor).
- **Tasteri na celom ekranu:** rade sve prečice "Svuda" (strelice levo i desno premotavaju, N i B sledeća i prethodna, M Mute, X/P/V, Ctrl+S…), kao u prozoru. Strelice gore i dole (i točkić) menjaju glasnoću za 5% u prozoru "Video" (kao u glavnom prozoru; u plejlisti one pomeraju izbor), a nova glasnoća se kratko vidi na slici ("Volume: 55%").
- **Naziv pesme na slici (OSD).** Kad krene pesma, naziv ("Izvođač - Naslov") se vidi nekoliko sekundi, gore ili dole (podešavanje), u prozoru i na celom ekranu. Isti natpis kratko javlja i promene: kašnjenje zvuka, odnos stranica, snimak slike.
- **Kašnjenje zvuka (audio delay)** za usklađivanje slike i zvuka (obavezno, zahtev korisnika):
  - menja se za zadat korak u milisekundama: dugmad, stavke menija i prečice za više, manje i nulu;
  - korak je podešavanje: 10–500 ms, podrazumevano 50 ms;
  - vrednost ide od −5000 do +5000 ms i **pamti se između pokretanja** (podešavanje, važi za sve video pesme).
  Pozitivna vrednost znači da zvuk kasni za slikom. Zvuk ostaje glavni sat, pa se pomera vremenska osa slike, a ne zvuk; crossfade, tranzicija i premotavanje se ne menjaju.
- **Meni prozora** (desni klik ili dugme, kao u Winampu):
  - Fullscreen (Alt+Enter);
  - Normal size, Half size, Double size (veličina prozora po veličini videa);
  - Aspect ratio: Auto, 16:9, 4:3, Stretch;
  - kašnjenje zvuka: +korak, −korak, Reset;
  - Take snapshot (trenutna slika kao PNG u `Pictures\VukinamP`);
  - Always on top;
  - Video options… (otvara Preferences na strani "Video").
  Dole je uska traka, kao u Winampu, sa dugmadima Fullscreen, 1×, 2× i menijem, i opisom snimka (format, rezolucija). Prečice se biraju u koraku tako da se ne sudaraju sa postojećim i vide se u spisku prečica (bez tastera J, koji je korisnik izbacio).
- **Podešavanja, nova strana "Video".** Uzeto je samo ono što ima smisla za ovaj plejer (iz VLC-ovih strana Interface, Audio, Video i Subtitles/OSD i Winampovog video menija):
  - prikazuj video: automatski kad pesma ima sliku, ili nikad (tada samo zvuk);
  - hardversko dekodovanje (uključeno; isključuje se kad drajver pravi probleme);
  - prozor po veličini videa kad krene nova pesma (isključeno);
  - odnos stranica (Auto);
  - kontrole na celom ekranu (uključeno);
  - naziv pesme na početku (uključeno) i položaj (dole);
  - kašnjenje zvuka i korak kašnjenja;
  - uvek na vrhu.
  Izostavljeno: deinterlacing (muzički MP4 je progresivan), izbor video izlaza, ukrasi prozora, audio i video trake, vertikalno okretanje, prefiks i format snimka. Spoljni titlovi su dodati kasnije (vidi "Titlovi" ispod); ugrađeni su u `za-uraditi.md`.
- **Šta se pamti.** Položaj i veličina video prozora i da li je otvoren idu u sesiju, kao ostali prozori. Ceo ekran se ne pamti: program uvek kreće u prozoru. Kašnjenje zvuka i ostalo sa strane "Video" su podešavanja.
- **Dopuna (zahtevi korisnika posle koraka 34):** prozor se može minimizovati (dugme pored ×, svoje dugme na traci zadataka; Alt+V vraća); plejer pušta i AVI, MKV, MOV, M4V, WMV, 3GP i WMA. Od verzije 1.2.0 i sve što ume FFmpeg (vidi "Formati i dekoderi" iznad), npr. MKV sa E-AC3/AC3/DTS zvukom, WebM, TS, MPG, FLV.
- **Druga dopuna (zahtevi korisnika, zamenjuje Normal/Half/Double size):** prozor "Video" ima **jednu veličinu** (kao na slici korisnika `slike za claude code/velicina videa.png`: desno uz glavni prozor, slika 480×270 na 96 DPI) ili **ceo ekran**; nema vučenja ivica, dugmadi 1×/2×, stavki Normal/Half/Double size ni Alt+1/2/3. Podešavanje "When a track with video starts": u prozoru (podrazumevano) ili preko celog ekrana. "Always on top" je jedno podešavanje za sve prozore (`windows.alwaysOnTop`, podrazumevano isključeno; Ctrl+A u glavnom prozoru i u prozoru "Video"); posebno podešavanje za video je uklonjeno.
- **Titlovi (zahtev korisnika posle koraka 34: "da mogu da se dodaju titlovi", da se pomera kašnjenje, veličina, boja i font):**
  - spoljni fajlovi SubRip (`.srt`) i WebVTT (`.vtt`); sami se učitavaju kad pored videa postoji fajl istog imena (`film.srt`, `film.vtt`, pa `film.sr.srt`, `film.en.srt`… po abecedi); ostali se biraju u meniju prozora "Video" (Subtitles > Load subtitles…), prevlačenjem fajla na sliku, ili dvoklikom (Enter) na `.srt`/`.vtt` u prozoru "Search" (dopuna, zahtev korisnika; kad video ne svira, fajl se otvara svojim programom kao ranije; `SearchActions.LoadSubtitles`). Izabrani fajl važi za taj video dok program radi (vraća se kad se video pusti ponovo).
  - kodna strana: BOM, pa ispravan UTF-8, pa Windows-1251 (ćirilica, kad je većina slova iznad ASCII-ja), inače Windows-1250 (naša latinica čćšđž). Oznake formata (`<i>`, `<font>`, `{\an8}`) se uklanjaju.
  - kašnjenje titlova: H kasnije, G ranije (kao u VLC-u), za korak iz podešavanja (podrazumevano 100 ms, 10–2000 ms), do ±10 min; "Reset delay" u meniju. Kašnjenje se pamti po fajlu titlova dok program radi (ne kao podešavanje, jer svaki fajl titlova kasni drugačije). Natpis "Subtitle delay: +100 ms" na slici i u glavnom prozoru.
  - nova strana podešavanja **"Subtitles"** (posle "Video"): Show subtitles (uključeno; i u meniju), Font (instalirani fontovi, podrazumevano Segoe UI), Size (50–300%, 100% ≈ 1/20 visine slike, raste na celom ekranu), Color (White, Yellow, Green, Cyan, Light gray; obrub uvek crn), Subtitle delay step.
  - crtanje: dole na slici, centrirano, prelomljeno u širinu slike, glatka slova sa crnim obrubom (`GraphicsPath`); iznad trake sa komandama na celom ekranu i iznad naziva pesme kad je on dole.
  - nije urađeno: ugrađeni titlovi u MKV/MP4 (traže sopstveno čitanje kontejnera; `za-uraditi.md`), ASS/SSA stilovi (čitaju se samo kao tekst ako su u `.srt`).
- **Titlovi sa interneta (zahtev korisnika: "kao na B.S. playeru", za filmove, serije i pesme):**
  - meni prozora "Video" > Subtitles > **Check for subtitles online** > OpenSubtitles.org, bsplayer-subtitles.com, lrclib.net (lyrics), All; i **Find subtitles manually…**. GetSubtitle.com iz BS.Playerovog menija nije uzet: nema javnog interfejsa koji bi program mogao da koristi.
  - "All": za video OpenSubtitles.org i bsplayer-subtitles.com, za pesmu bez slike lrclib.net. Servisi ne traže nalog ni ključ (OpenSubtitles.com, novi, traži ključ, pa se koristi stari opensubtitles.org).
  - prozor sa rezultatima: naziv iz imena fajla (bez oznaka izdanja, godine), sezona i epizoda (`S02E03`, `2x03`), jezik, spisak (najbolji prvi; ★ za titl baš za taj fajl po otisku, ili tekst pesme iste dužine), Download. "Check" traži odmah, "Find manually" čeka da korisnik proveri polja.
  - skinut titl se čuva **pored videa** pod imenom koje se sledeći put samo učita (`film.sr.srt`, tekst pesme `pesma.lrc`); ako u folder ne može da se piše, u folder `subtitles` u podacima programa. Odmah se uključuje, i kad je "Show subtitles" bio isključen: titl koji korisnik skine, izabere u dijalogu ili prevuče na sliku uključuje prikaz (podešavanje ostaje uključeno; verzija 1.2.2, zahtev korisnika "obavezno da se prevod automatski postavlja u video kada se skine"). Titl koji se sam nađe pored videa poštuje podešavanje.
  - tekst pesme (`.lrc`, tekst sa vremenom svakog stiha) se vidi u prozoru "Video" ispod naziva pesme, dok je prozor otvoren (Alt+V); važe H/G i stil titlova. I `.lrc` pored pesme se sam učita.
  - strana "Subtitles" je dopunjena po VLC slici: Preferred subtitle language (Serbian) i Second subtitle language (English, ili bez), Default encoding (Auto, UTF-8, 1250, 1251, 1252), Text color (dodata crna), Outline thickness (None/Thin/Normal/Thick), Outline color (Black, Dark gray, White), Add a shadow, Add a background, Raise subtitles (0–500 px od dna). Iz VLC slike nije uzet deo "On Screen Display": naziv pesme na početku i njegov položaj već postoje na strani "Video".
- **Urađeno:** korak 33 (slika, sinhronizacija, kašnjenje zvuka, osnovni prozor) i korak 34 (sve ostalo iz ovog spiska); vidi korake 33 i 34 u odeljku 6. Izabrane prečice (korak 34): Alt+Enter ceo ekran (svuda, dok je prozor otvoren), Esc izlaz, Alt+1 Normal, Alt+2 Double, Alt+3 Half size, A odnos stranica, Shift+S snimak slike, Ctrl+A uvek na vrhu (samo u prozoru "Video"; u glavnom prozoru Ctrl+A ostaje "Always on top" programa).

**Vizuelizacija (zahtev korisnika posle koraka 34, "kao kod Winampa"):**
- Displej 76×16 ispod vremena u glavnom prozoru (isto mesto i veličina kao u Winampu). Režimi: **Spectrum analyzer** (podrazumevano), **Oscilloscope**, **Off**; klik na displej ide redom kroz njih, a isti izbor je u glavnom meniju (podmeni "Visualization", sa "Visualization options…").
- Spektar: 19 debelih stubića (3 px + 1 px razmaka) ili tanki (jedan po koloni), boje po redovima kao Winamp `viscolor.txt` (zelena dole, žuta, narandžasta, crvena gore), beli vrhovi koji kratko lebde pa padaju ubrzano; stubić odmah skoči, pa pada ravnomerno. Na običnoj muzici stubić u proseku stoji na pola visine (displej pokriva 40 dB; posle prve probe korisnik je tražio niže stubiće, 50% više pomeranja i bele vrhove). Pozadina sa tačkicama u svakom drugom redu i koloni.
- Osciloskop: talasni oblik poslednjih 20 ms kao linija, svetlija bliže sredini.
- Prikazuje zvuk koji se upravo čuje (uračunato kašnjenje izlaza), pre glasnoće (slajder i Mute ne utiču na njega, kao u Winampu); u pauzi i stopu stubići padnu.
- Strana podešavanja "Visualization": Visualization (režim), Bands (Thick / Thin), Show peaks, Analyzer falloff i Peaks falloff (Slower, Slow, Moderate, Fast, Faster); izgled spektra je posivljen kad spektar nije izabran. Visualization plug-in (izbor Winamp dodatka, ispod).
- **Winamp vizualizacije** (zahtevi korisnika: "kao Winamp", pa posle više sopstvenih pokušaja koji mu se nisu dopali: "sve ovo izbriši i uzmi od Winampa isto takvo"; izbor korisnika: Winamp-ovi dodaci, a mali spektar u glavnom prozoru ostaje): VukinamP pokreće prave Winamp vizualizacione dodatke iz **instaliranog Winampa** (`Plugins\vis_*.dll`: MilkDrop 2 sa svojim presetima, AVS, G-Force...), kao Winamp. Glavni meni > Visualization: **Start/Stop plug-in** (Ctrl+Shift+K), **Select plug-in** (spisak dodataka sa računara; izbor se pamti, dodatak koji radi se zamenjuje), **Configure plug-in…** (prozor podešavanja samog dodatka). Dodatak otvara svoj prozor (MilkDrop i AVS u okviru koji daje VukinamP, kao Winamp-ov ugrađeni prozor; G-Force svoj), sam pamti položaj, veličinu, preset i podešavanja, a njegovi tasteri za plejer (npr. MilkDrop z, x, c, v, b) upravljaju VukinamP-om. Dodaci dobijaju zvuk koji se čuje, naziv pesme i stanje. Dodaci se ne isporučuju uz VukinamP (Winamp licenca): bez instaliranog Winampa meni kaže da Winamp nije instaliran. Da li radi dodatak pamti se između pokretanja. Sopstveni prozor sa 100 vizualizatora (fraktali, tuneli...) je obrisan.

**Van opsega (sada):** ekvilajzer, učitavanje skinova (sloj skina postoji od koraka 17, vidi `za-uraditi.md`), editovanje tagova, Last.fm. Video (slika iz MP4) je dodat u plan kao koraci 33–34 (zahtev korisnika posle koraka 18; detaljni zahtevi posle koraka 32 su u "Video" iznad). Arhitektura ne sme da ih blokira.

## 3. Izgled
- **Klasičan Winamp:** mali glavni prozor sa LCD prikazom, playlist prozor, dugmad Prev/Play/Pause/Stop/Next/Eject, Shuffle i Repeat, slajderi za glasnoću i balans.
- **Pozicija i premotavanje:**
  - LCD prikazuje proteklo vreme pesme i ukupno trajanje (npr. `01:23 / 03:45`). Klik na vreme prebacuje između proteklog i preostalog vremena.
  - Ispod LCD-a je traka pozicije. Klik ili vučenje mišem premotava pesmu (seek, sa kratkim fade-om iz odeljka 2).
  - Tasteri: strelica levo i desno premotavaju za ±5 sekundi (korak je podešavanje).
  - Kod YouTube pesama seek radi tek kad je pesma u kešu; do tada je traka neaktivna.
  - Pozicija dolazi iz `PlayerSnapshot`-a (UI tajmer ~30 Hz). Seek ide kroz `IPlayer`.
- **Dugme "Tranzicija"** u glavnom prozoru:
  - pokazuje stanje (npr. "A 60% / B 40%, 23 od 60 min");
  - otvara prozor **Svojstva tranzicije**: trajanje, naglost prelaza, tip krive, grafikon težina plejlisti u vremenu sa oznakom trenutne pozicije, i dugmad Resetuj, Pauziraj/Nastavi, Preskoči na sledeću plejlistu, plus slajder za postavljanje vremena.
  - Trajanje, naglost i tip krive su ista podešavanja kao u dijalogu Podešavanja (grupa "Tranzicija"). Menjaju se na oba mesta i važe odmah, bez restarta.
  - Urađeno u koraku 25 (vidi korak 25 u odeljku 6): "dugme" je displej tranzicije ispod naziva pesme (klik ga otvara, kao i Ctrl+T i stavka menija), a prozor je "Transition properties".
- Ugrađen tamni izgled u duhu originala. Glavni prozor koristi klasičan Winamp raspored (275×116 piksela, sa uvećanjem) i crta se kroz sloj skina (`ISkin`), pa kasnije mogu da se učitaju klasični Winamp skinovi (`.wsz`) bez prepravke UI-ja. Moderni Winamp skinovi (`.wal`, XML i MAKI skripte) se ne podržavaju: preveliki posao za malo korisnika.
- Tehnologija prozora: **WinForms sa custom-drawn kontrolama**.
- **Veličina slova bez Double size (zahtev korisnika: "kada se iskljuci double size da se velicina fonta ne smanjuje"):** u prozoru plejliste kartice, polje filtera, lista, queue i natpis "QUEUE (n)" uvek imaju slova kao na Double size, a ti delovi su bez Double size dvostruko viši (dugmad, naslovna traka i zbir vremena ostaju mali). U glavnom prozoru slova kao na Double size ne mogu da stanu, pa je (izbor korisnika) natpis pesme bez Double size 1,4× krupniji, a polje natpisa je više nego u klasičnom rasporedu (17 umesto 12 piksela skina). Zelena slova (LCD, natpis, lista) su kao u Winampu čista #00FF00 na crnoj pozadini i "svetle u mraku": vrlo blaga aura iste boje (smanjena na zahtev korisnika) i malo deblje linije (i belo ime pesme koja svira); tekst se crta poravnat na piksele (`AntiAliasGridFit`).
- **Font prozora (zahtev korisnika posle koraka 34: "font za prozore … glavnog prozora zajednički font"):** podešavanje "Window font" (`windows.font`, strana "Windows", instalirani fontovi, podrazumevano Segoe UI) je jedan font za tekst glavnog prozora i prozora plejliste (natpis pesme, displej tranzicije, naslovi prozora, oznake dugmadi, liste, kartice, polje filtera). LCD cifre ostaju segmentne. Menja se odmah: `ISkin.SetFontFamily` pravi fontove ponovo i javlja `FontChanged`, pa glavni prozor meri natpis ponovo, a plejlista kartice i polje filtera. Font koji više nije instaliran ostaje izabran (oznaka "(not installed)"), a crta se podrazumevanim (`InstalledFonts.Resolve`). Prozori "Video", pretraga i dijalozi imaju svoje fontove (Windows).

## 4. Tehnološki stek

| Oblast | Izbor | Razlog |
|---|---|---|
| Platforma | .NET 10 (LTS) | Stabilnost i performanse |
| UI | WinForms, custom-drawn kontrole | Klasičan izgled, mali overhead |
| Audio jezgro | NAudio 2.x (`NAudio.Core`, `NAudio.Wasapi`, sada 2.4.0) | WASAPI izlaz, Media Foundation dekoderi |
| Formati | Media Foundation (MP3, WAV, AAC/M4A, audio iz MP4, FLAC na Windows 10/11), a za ostalo FFmpeg (spoljni program, preuzima se pri prvoj upotrebi) | Bez dodatnih paketa; FFmpeg samo kad Windows ne ume (MKV sa E-AC3, Opus, Ogg, APE...), bez nativnog interopa (proces i sirov izlaz). Test FLAC-a prolazi (korak 11), pa `NAudio.Flac` nije potreban |
| Metapodaci | TagLibSharp 2.3.0 (LGPL-2.1, nepromenjena biblioteka) | Naslov, izvođač i trajanje za LCD i plejlistu (od dopune koraka 18) |
| YouTube | `yt-dlp` + Deno kao spoljni procesi | yt-dlp od novembra 2025. za YouTube traži JavaScript runtime |
| Plejliste | Sopstveni M3U čitač/pisač | Standardan format, bez zavisnosti |
| Podešavanja | JSON, typed definicije | Lako dodavanje |
| Stanje sesije | JSON fajl | Pamti tranziciju, cikluse, queue, istoriju |
| Vreme | `TimeProvider` | Testovi sa `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`, samo u testovima) |
| Windows medijske kontrole | WinRT projekcija iz Windows SDK-a (UI i testovi ciljaju `net10.0-windows10.0.19041.0`, najmanji sistem Windows 10 1809) | SMTC: medijski tasteri i slušalice van fokusa, naslov u prikazu Windowsa (korak 26). Cena: `Microsoft.Windows.SDK.NET.dll` (~25 MB na disku; učitava se samo ono što se koristi), trimovanje nije moguće (WinForms, NETSDK1175), pa izdanje iz koraka 32 samo kompresuje paket (exe 53,6 MB) |
| Pretraga fajlova | Everything (voidtools) preko njegovog IPC-a (poruka WM_COPYDATA, upit verzije 2), kad je pokrenut; inače sopstveni indeks (nabrajanje foldera) | Bez paketa i bez instalacije: Everything nije obavezan, a SDK DLL nije potreban (protokol je mali i dokumentovan). Korak 31 |
| Video (slika) | Media Foundation čitač izvora (interop iz NAudio-a) sa Direct3D 11 uređajem za hardversko dekodovanje (DXVA), GDI `StretchDIBits` za crtanje, `AlphaBlend` za pretapanje pri crossfade-u | Bez dodatnih paketa; isti dekoderi kao Windows (H.264, HEVC uz ekstenziju, MPEG-4…). Koraci 33–34. Kad Windows ne ume (VP9, AV1, MPEG-2…), FFmpeg (verzija 1.2.0) |
| Logovanje | `Microsoft.Extensions.Logging.Abstractions` + sopstveni fajl logger | Dijagnostika. Svi projekti zavise samo od apstrakcija (poruke preko `[LoggerMessage]`); fajl logger (`FileLoggerFactory`, korak 24) je sopstven, bez paketa `Microsoft.Extensions.Logging` (DI, opcije i filteri plejeru ne trebaju) |
| Testovi | xUnit | |

## 5. Arhitektura

```
VukinamP.Core            net10.0          modeli i interfejsi (i IPlaybackEngine, IMediaResolver); bez zavisnosti
VukinamP.Playback        net10.0          plejliste, kriva, izbor, shuffle, queue, istorija, PlayerController, stanje sesije (DTO)
VukinamP.Audio           net10.0-windows  NAudio engine, deck-ovi, mikser, DSP
VukinamP.Sources         net10.0          lokalni fajlovi, folderi, yt-dlp, pretraga fajlova (Everything i sopstveni indeks)
VukinamP.Infrastructure  net10.0          M3U, JSON podešavanja, JSON sesija, keš, logovanje
VukinamP.Ffmpeg          net10.0          rezervni dekoder: FFprobe (opis fajla) i FFmpeg (sirov zvuk i slike) kao spoljni procesi; IFfmpegLocator
VukinamP.Video           net10.0-windows  slika iz video fajlova: Media Foundation čitač, dekoder nit, vremenska osa po zvuku (korak 33)
VukinamP.WinampVis       net10.0-windows  Winamp vizualizacije: pronalaženje Winampa i dodataka, deljena memorija sa zvukom (bez zavisnosti, AnyCPU)
VukinamP.VisHost         net10.0-windows  32-bitni pomoćni program (x86): pokreće Winamp vis_*.dll i glumi Winamp (IPC, Wasabi); nije u .slnx, gradi ga UI u VisHost\
VukinamP.UI              net10.0-windows10.0.19041.0  WinForms i Windows integracija (SMTC); ovde se sve povezuje (composition root)
VukinamP.Tests           xUnit, isti cilj kao UI (referencira ga)
```

Zavisnosti idu samo nadole: svi zavise od Core, Infrastructure zavisi i od Playback, UI zavisi od svih. Video zavisi samo od Core i Ffmpeg (i NAudio-a zbog Media Foundation interopa); ne zna za plejer ni za audio engine. `VukinamP.Ffmpeg` ne zavisi ni od čega; koriste ga Audio, Video i Sources (`FfmpegToolLocator` preko menadžera alata), a povezuje UI. Nema kružnih zavisnosti.

**Ključni interfejsi:**
- `IPlayer`: jedini ulaz za UI (Play, Pause, Next, Prev, Seek, glasnoća...). Iza njega je `PlayerController`.
- `IPlaybackEngine` (Core, `VukinamP.Core.Engine`, sa `IEngineTrack`): unutrašnji interfejs između kontrolera i Audio projekta. U Core je jer ga Playback koristi, a Audio implementira, a oni ne zavise jedan od drugog.
- `ITrackImporter` (Core, `VukinamP.Core.Importing`): pronalaženje pesama iz jednog izvora (fajl, folder, kasnije YouTube video ili plejlista). `TrackImporterChain` (Sources) izvor daje prvom uvozniku koji zna za njega; UI dobija lanac kao `ITrackImporter`.
- `IProcessRunner` (Sources, `VukinamP.Sources.Processes`): pokretanje spoljnih programa (yt-dlp, Deno), iza interfejsa zbog testova. `IFileDownloader` (Sources, `VukinamP.Sources.Tools`): preuzimanje alata.
- `IMediaResolver` (Core, `VukinamP.Core.Media`): otvaranje pesme za puštanje u trenutku puštanja (lokalna putanja ili fajl iz YouTube keša); rezultat je `PlayableMedia` (puna putanja fajla), a neuspeh `MediaOpenException` sa razlogom `MediaOpenError`. `PreparationLeadTime` (podrazumevano nula) kaže koliko ranije kontroler treba da počne pripremu sledeće pesme (YouTube: 60 s za skidanje); lanac daje najveće.
- `IPlaybackEngine` daje i prelaz između pesama: `CrossfadeDuration` (nula je gapless), `ScheduleNext` (zakazana pesma kreće sama), `Unschedule` (otkazuje, ako prelaz nije počeo) i događaj `TrackStarted`, kao i pojačanje pesme za normalizaciju (`SetTrackGain`).
- `ILoudnessProvider` i `ILoudnessAnalyzer` (Core, `VukinamP.Core.Loudness`): glasnoća pesme za normalizaciju (keš ili merenje u pozadini) i merenje celog fajla. Implementacije: `LoudnessService` (Infrastructure) i `LoudnessAnalyzer` (Audio).
- `ITransitionCurve`: težine plejlisti u funkciji vremena.
- `IPlaylistPicker`: koja plejlista je sledeća (deficit metod, preraspodela težina).
- `ITrackOrderPolicy` (politika redosleda; `ShuffleTrackOrderPolicy`, `SequentialTrackOrderPolicy`): koja pesma unutar plejliste i da li je plejlista dostupna.
- `AutoTrackSelector`: picker i politika zajedno, uz Repeat; automatski izbor kad nema queue-a ni istorije unapred.
- `NextTrackSelector`: redom queue, istorija unapred, pa `AutoTrackSelector`; daje i Prev i ručni izbor pesme.
- `ISettingDefinition`: definicija jednog podešavanja.
- `TransitionCurveOptions`: parametri krive (naglost, kasnije i drugi). `ITransitionCurve` ih prima kao ulaz.
- `IAppPaths`: jedino mesto koje zna gde su podaci (podešavanja, sesija, plejliste, keš, alati, logovi), u normalnom i prenosivom režimu. Niko drugi ne gradi putanje. Putanje sa `%LOCALAPPDATA%\VukinamP` u ovom dokumentu važe u normalnom režimu.
- `IPlayer` obuhvata i upravljanje tranzicijom (pauza, reset, skok na plejlistu, postavljanje vremena).
- `IFileSearchSource` i `IFileSearchProvider` (Sources, `VukinamP.Sources.FileSearch`, korak 31): rezultati pretrage fajlova deo po deo (`FileSearchQuery` → `FileSearchPage`) i stanje za prozor "Search". `FileSearchService` bira `EverythingClient` (iza `IEverythingSearch`) ili `LocalFileSearch`. Pronađeni fajlovi idu u plejer istim putem kao prevučeni (`TrackAdder`), pa pretraga ne zna za plejer.

**Pravila:**
- UI nikad direktno ne zove audio API ni engine. Razgovara samo sa `IPlayer` i čita `PlayerSnapshot`.
- Pravila izbora nemaju stanje. Sve stanje (sat, krediti, ciklusi, istorija, queue) je u jednom DTO-u `PlaybackSessionState`, koji Infrastructure čuva u JSON.
- Novi izvor = nov `ITrackImporter` i/ili `IMediaResolver`. Engine se ne menja.
- DSP lanac je niz `ISampleProvider` wrappera. Novi efekat je nov wrapper.
- Krive tranzicije i shuffle pravila su zamenljivi.
- Svaka funkcija definiše svoja podešavanja u svom projektu. Apstrakcije podešavanja su u Core.

## 6. Niti i audio lanac

**Niti:**
- UI nit (WinForms).
- Audio callback nit (`WasapiOut`): samo čita iz bafera, nikad ne čeka i ne alocira.
- Dekoder nit po deck-u: dekoduje i puni ring buffer od 2–5 s.
- Kontroler: jedna petlja koja obrađuje komande iz `Channel<PlayerCommand>`, plus pozadinski async rad (izbor, yt-dlp, merenje, čuvanje).

**Lanac:**
- Jedan `WasapiOut`, otvoren u fiksnom formatu (npr. 48 kHz, stereo, float) dok program radi. Ne otvara se ponovo po pesmi.
- Deck (jedna pesma): na dekoder niti reader → kanali u stereo → resampler na zajednički format → ring buffer; na audio niti `Deck.Read` → gain normalizacije (`MixerInput.TrackGain`, korak 16) → fade-ovi ulaza miksera (ručni i pretapanje, korak 15). Kanali idu pre resamplera, da se 5.1 ne resampluje u šest kanala.
- Sopstveni mikser za 2–3 deck-a.
- Posle miksera: fade pauze → tap vizuelizacije (samo kopira zvuk u kružni bafer) → glasnoća → balans → limiter → izlaz.

**Komunikacija:**
- UI → `IPlayer` → `Channel<PlayerCommand>` → kontroler. Sve promene stanja su na jednoj niti.
- Parametri u realnom vremenu (glasnoća, balans, gain) su `volatile`/`Interlocked` polja koja audio nit čita jednom po bloku.
- Lista deck-ova se menja zamenom reference (copy-on-write). Gotov deck audio nit samo obeleži, a kontroler ga uklanja i poziva `Dispose`.
- Audio nit nikad ne diže događaje ka UI. Piše pozicije i brojače u atomska polja.
- UI tajmer (~30 Hz) čita nepromenljiv `PlayerSnapshot`. Diskretni događaji (promena pesme, queue) idu od kontrolera preko `SynchronizationContext`.
- Prazan bafer znači tišinu i povećan brojač underrun-a, nikad čekanje.
- Promena audio uređaja (izvučene slušalice): izlaz se pravi ponovo, lanac ostaje.
- Test proverava da `Read` ne alocira (`GC.GetAllocatedBytesForCurrentThread()`).

Implementacija lanca po koracima (11–16) i svega ostalog: `istorija-implementacije.md`.

## 7. YouTube preko yt-dlp

- **Tool manager** obezbeđuje `yt-dlp.exe` i Deno u `%LOCALAPPDATA%\VukinamP\tools`, sa proverom verzije. Od verzije 1.2.0 i FFmpeg (ceo folder sa DLL-ovima u `tools\ffmpeg`, za fajlove koje Windows ne ume da dekoduje).
- **Ažuriranje:** `yt-dlp -U` u pozadini najviše jednom dnevno, i odmah posle greške tipa 403 ili extractor error, uz jedan ponovni pokušaj.
- **Pokretanje procesa:** `ProcessStartInfo.ArgumentList`, UTF-8, asinhrono čitanje i stdout i stderr, timeout preko `CancellationToken` i `Kill(entireProcessTree: true)`. Process runner je iza interfejsa, zbog testova.
- **Izlaz:** JSON (`-J`), `--flat-playlist` za brzo nabrajanje plejlisti.
- **Keš na disku umesto striminga:** audio se skida sa `-f "bestaudio[ext=m4a]"` u `%LOCALAPPDATA%\VukinamP\cache`. Podrazumevana veličina 500 MB (podesivo). Kad se napuni, brišu se pesme koje najduže nisu puštane. Keš je na disku, ne u RAM-u.
- Sledeća YouTube pesma se skida dok trenutna svira.
- Najviše 1–2 yt-dlp procesa istovremeno. Isti video se ne skida dvaput.
- **Greške:** trajne (uklonjen, privatan, blokiran u regionu) označavaju pesmu kao nedostupnu; prolazne (mreža) dobijaju 1–2 ponovna pokušaja; "sign in to confirm you're not a bot" daje poruku korisniku.
- Implementacija (koraci 22 i 23, dopune, merenja): `istorija-implementacije.md`, odeljak 7.

## 8. Konvencije
- Identifikatori, nazivi klasa i metoda: **engleski**.
- Sav tekst koji korisnik vidi (meniji, dugmad, opisi, poruke, nazivi i opisi podešavanja, greške validacije podešavanja): **engleski**, standardni izrazi klasičnih plejera (Add, Remove, Queue, Playlist editor, Double size…), da se ne zbune ljudi navikli na Winamp. Logovi i izuzeci za programera ostaju na srpskom.
- Dugmad u prozorima su sa simbolima (skin ih crta vektorski), ne sa slovima; naziv i prečica su u opisu koji iskače (tooltip) i u meniju.
- Komentari: kratki, na **srpskom**, samo gde pomažu razumevanju (zašto, ne šta).
- Nullable reference types uključeni. Prazna kolekcija umesto `null`.
- Async za I/O (yt-dlp, čitanje foldera, keš). Audio nit bez alokacija i bez blokiranja.
- Svaka klasa u svom fajlu, namespace prati folder. Namespace-i počinju sa `VukinamP.`.
- Bez hardkodovanja i magičnih brojeva: konstante ili podešavanja.
- Analizator CA1716 (rezervisane reči drugih jezika, npr. VB `Stop`, `Resume`, `Error`) je isključen u `Directory.Build.props`: projekat je samo C#.

## 9. Stanje projekta (novembar 2026)
- Svih 34 koraka prvobitnog plana je urađeno, uključujući izdanje 1.0.0 (`publish.ps1`, self-contained i prenosivi režim). Redosled i detalji svakog koraka: `istorija-implementacije.md`.
- Posle koraka 34 urađeno po zahtevima korisnika: više formata (WMA, AVI, MKV, MOV, WMV...), izbor više fajlova mišem u pretrazi, minimizovanje prozora "Video" i jedna veličina prozora ili ceo ekran, prečice u svojoj koloni u menijima, "Always on top" za sve prozore, prečice po `precice-tastature.md`, "Add files or folder" otvara pretragu programa, izjednačavanje glasnoće uz slajder, spoljni titlovi (`.srt`, `.vtt`, kašnjenje, stil kao u VLC-u), titlovi i tekstovi pesama sa interneta (OpenSubtitles.org, bsplayer-subtitles.com, lrclib.net, `.lrc`), zajednički font prozora, × na queue-u, "Show queue" i u glavnom meniju, vizuelizacija u stilu Winampa (spektar i osciloskop u glavnom prozoru i Winamp vizualizacioni dodaci iz instaliranog Winampa (MilkDrop 2, AVS, G-Force) preko 32-bitnog pomoćnog programa VukinamP.VisHost, Ctrl+Shift+K; vidi odeljak 2), sortiranje "Original order (as added)", Ctrl+S "Save file" (kopija fajla koji svira: pita gde ili u više zadatih foldera, nova vrsta podešavanja "spisak foldera") i tasteri na celom ekranu videa (strelice levo/desno, N, M; strelice gore/dole za glasnoću, sa natpisom na slici), instaler `VukinamP-1.1.0-Setup.exe` (Inno Setup; Start meni, desktop, deinstalacija).
- **Verzija 1.2.0:** FFmpeg kao rezervni dekoder zvuka i slike (MKV sa E-AC3/AC3/DTS, Opus, Ogg, APE, WebM, TS...; preuzima se sam pri prvom takvom fajlu) i 73 podržana tipa fajlova (vidi "Formati i dekoderi" u odeljku 2); nov projekat `VukinamP.Ffmpeg`. Instaler `VukinamP-1.2.0-Setup.exe` je prvi sa novim imenom (korisnik je do tada imao samo `VuknamP-1.1.0-Setup.exe`, pa je i dalje radila stara verzija).
- **Verzija 1.2.2:** skinut (ili ručno izabran) titl uključuje "Show subtitles"; kod korisnika je prikaz bio isključen, pa se skinut titl učitao (450 titlova), ali se nije video.
- **Verzija 1.2.1 (ispravka posle probe korisnika, slika `slike za claude code/podrzavanje_svih_tipova_fajlova_greska.png`):** FFmpeg se preuzimao i pokretao, ali FFprobe je odbijao opciju `-nostdin` (postoji samo u FFmpeg-u), pa nijedan fajl nije prepoznat i epizode su preskakane ("7 tracks in a row could not be played"). Uz to, sesija iz vremena starog imena pamti pune putanje plejlisti (`...\VuknamP\playlists\<id>.m3u8`), pa su posle premeštanja foldera plejliste izostavljane; sada se fajl istog imena traži u folderu plejlisti programa.
- Novo ime **VukinamP** (ranije VuknamP): folderi, projekti, namespace-ovi, exe, UI, instaler i fajlovi konteksta, uz prelaz sa starog imena (podaci, plejliste, "Open with", stara instalacija; vidi odeljak 2 i `istorija-implementacije.md`). Spoljni folder repozitorijuma (`Music Player VuknamP`) nije preimenovan.
- Ctrl+A u prozoru pretrage bira samo sadržaj otvorenog foldera u kome je fokus; Space pauzira (svuda, uz P, i u listi pretrage).
- Zelena slova kao u Winampu (čista zelena na crnom, sa sjajem); bez Double size slova plejliste ostaju kao na Double size, a natpis pesme je 1,4× krupniji (vidi odeljak 3).
- Folder prevučen na traku sa karticama (van kartica) pravi novu plejlistu sa imenom foldera.
- Sve što je ostalo da se uradi ili odluči: `za-uraditi.md`.
- `precice-tastature.md`: spisak svih prečica; korisnik u njemu upisuje izmene, pa kaže "primeni prečice iz fajla". Posle promene prečica fajl se ažurira.

