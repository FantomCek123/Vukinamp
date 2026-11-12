# Projekat: VuknamP (Winamp-like Music Player, .NET)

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
- Plejlista je apstrakcija: grupa pesama među kojima tranzicija raspoređuje slušanje, a ne folder ni skup izabranih fajlova. Prozor plejliste (korak 18) pravi i uređuje plejliste; dugme "Dodaj…" dodaje pesme u plejlistu izabranu u njemu. Upravljanje tranzicijom u UI-ju je korak 25.
- YouTube URL videa i plejlista, preko `yt-dlp` (detalji u odeljku 7): stavka "Add URL…" (Ctrl+L, u meniju glavnog prozora i meniju plejliste; link iz clipboard-a je unapred upisan) i prevlačenje linka iz pregledača u oba prozora (kao fajlovi).
- Link YouTube plejliste podrazumevano dodaje celu plejlistu. U podešavanjima može da se izabere da se doda samo jedna pesma (važi za link videa otvorenog iz plejliste; link same plejliste uvek dodaje celu).

**Plejliste i vremenska tranzicija (ključna funkcija):**
- Korisnik ima dve ili više plejlisti, svaka sa svojim redosledom pesama.
- Tokom sesije težina izbora se postepeno pomera sa jedne plejliste na sledeću: prvo većinom plejlista 1, zatim sve više plejlista 2, pa 3 itd. Prelaz je gladak, bez skokova.
- Svaka plejlista u trenutku *t* ima **težinu**. Težine zbiru daju 1.
- **Sat tranzicije broji samo vreme reprodukcije.** Pauza i ugašen program se ne računaju.
- **Trajanje tranzicije** (od prve do poslednje plejliste) je podesivo. Podrazumevano: 60 minuta.
- **Kriva** (`ITransitionCurve`) je čista funkcija: `GetWeights(elapsed, duration, playlistCount)`. Podrazumevana kriva: svaka plejlista ima vrh u ravnomerno raspoređenoj tački (P1 na početku, poslednja na kraju), a između susednih vrhova prelaz je gladak (kosinus). U svakom trenutku aktivne su najviše dve susedne plejliste. Ručno zadate ključne tačke mogu kasnije da budu druga implementacija.
- **Posle isteka trajanja** ostaje poslednja plejlista na 100%.
- **Naglost prelaza** (`TransitionSharpness`, 0–100, podrazumevano 50) određuje koliko je prelaz između plejlisti strm. Niska vrednost: plejliste se dugo preklapaju, prelaz je blag. Visoka vrednost: jedna plejlista dominira skoro do granice, pa prelaz brzo prođe. I dalje važi da su aktivne najviše dve susedne plejliste. Kriva prima ovo i buduće parametre kroz `TransitionCurveOptions`, nikad kroz konstante u kodu.
  - Implementacija (`CosineTransitionCurve`): udeo sledeće plejliste u segmentu je `s(u) = (1 − cos(π·h(u)))/2`, gde je `h(u) = uᵖ/(uᵖ + (1−u)ᵖ)`. Naglost se log-linearno preslikava u eksponent `p`: 0 → 0,6 (blago, duže preklapanje), 50 → 1 (čist kosinus), 100 → 6 (strmo). Sredina segmenta je uvek 50/50, a nagib na vrhovima je 0, pa je kriva glatka i preko granica segmenata.
  - `TransitionCurveOptions` se prosleđuje pri svakom pozivu `GetWeights` (kriva nema stanje), pa promena podešavanja važi odmah. Kriva daje i `GetPeakTime(index, duration, count)`, koji koristi skok na sledeću plejlistu i grafikon.
- **Ručno upravljanje tranzicijom** (sve preko `IPlayer`-a, vidi odeljak 3):
  - pauziraj ili nastavi tranziciju (sat stoji dok pesme i dalje sviraju);
  - resetuj na početak;
  - preskoči na sledeću plejlistu (sat se postavlja na vrh sledeće plejliste);
  - postavi tačno vreme tranzicije.
  Stanje (sat, pauziranost) je deo `PlaybackSessionState` i pamti se.
  - Implementacija (`VuknamP.Playback.Transitions`): `TransitionClock` meri vreme monotonim brojačem iz `TimeProvider.GetTimestamp()` (promena sistemskog sata ne utiče). Broji samo dok kontroler javlja da muzika svira (`SetPlaybackActive`) i tranzicija nije ručno pauzirana. Nije thread-safe; koristi ga samo nit kontrolera.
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
- **Implementacija** (`VuknamP.Playback.Ordering` i `Selection`):
  - Stanje je `PlaybackCycles` (deo `PlaybackSessionState`): po plejlisti `PlaylistCycle` (odsvirane pesme i sidro, tj. poslednja pesma izabrana iz te plejliste) i `RecentTracks`, globalni spisak nedavno odsviranih pesama iz svih plejlisti, bez ponavljanja. `RecentTracks` uvek čuva do 100 pesama, pa promena anti-repeat podešavanja važi odmah.
  - `ITrackOrderPolicy` bira pesmu iz već izabrane plejliste i određuje da li je plejlista dostupna za picker. `ShuffleTrackOrderPolicy`: dostupna je svaka neprazna plejlista; iscrpljena odmah kreće nov ciklus (samo ona). Bez Repeat-a `AutoTrackSelector` dodatno traži neodsvirane pesme, pa iscrpljena plejlista nije dostupna ni uz shuffle. `SequentialTrackOrderPolicy`: dostupna je samo plejlista sa neodsviranim pesmama. Politika ne menja stanje; vraća `TrackOrderPick` (pesma i da li kreće nov ciklus).
  - Anti-repeat (`TrackOrderOptions.AntiRepeatCount`, 0–100, podrazumevano 10) važi za svaki shuffle izbor: biraju se neodsvirane pesme koje nisu među poslednjih N; kod plejliste kraće od 2N blokira se najviše pola njenih pesama. Ranije (do ispravke posle koraka 14) su kod plejliste kraće od N na početku ciklusa sve pesme bile blokirane, pa je izbor najdavnije odsvirane ponavljao redosled prethodnog ciklusa (i redosled bez shuffle-a, kad se shuffle uključi posle celog prolaza). Ako su ipak svi kandidati blokirani, bira se najdavnije odsvirani. U praksi deluje na početku novog ciklusa. Bez shuffle-a se ne primenjuje.
  - Sidro se pomera samo kad je pesma automatski izabrana iz te plejliste. Označavanje deljene pesme u drugim plejlistama i ručno dodata pesma (`MarkPlayed` bez izvora) ne pomeraju sidro, pa redni redosled tih plejlisti ne preskače.
  - Nov ciklus (shuffle za jednu plejlistu, Repeat za sve) je potpuno prazan: nema odsviranih ni sidra, pa redni redosled posle Repeat-a kreće od prve pesme u trenutnom redosledu. Nedavne pesme i krediti ostaju.
  - `AutoTrackSelector` spaja picker i politiku: pravi kandidate (težina iz krive, dostupnost iz politike), bira plejlistu, pa pesmu. Bez Repeat-a dostupna je samo plejlista sa neodsviranim pesmama (i uz shuffle), pa kad su sve odsvirane, izbora nema i plejer staje. Uz Repeat i shuffle iscrpljena plejlista sama kreće nov ciklus; uz Repeat bez shuffle-a, kad nijedna plejlista nema neodsviranih pesama, svi ciklusi kreću ispočetka (`RestartedAll`). Izabrana pesma se odmah označava kao odsvirana (u svim plejlistama u kojima je, i u nedavnim), pa se neuspela pesma ponovo pokušava tek u sledećem ciklusu. Rezultat (`AutoTrackSelection`) nosi novo stanje; ako se izbor odbaci, staro stanje ostaje.
  - Posle svake izmene skupa plejlisti kontroler poziva `PlaybackCycles.Reconcile(set)`: uklonjene pesme i plejliste gube stanje, pa ponovo dodata pesma ulazi među neodsvirane. Promena redosleda ne menja cikluse.
  - Slučajnost dolazi iz `Random` koji se daje politici (podrazumevano `Random.Shared`); testovi koriste seed.

**Neuspele pesme:**
- Pesma koja ne može da se pusti (fajl nestao ili premešten, YouTube pao) se **samo preskače**: bez dijaloga i bez poruke, plejer odmah ide na sledeću. Razlog se upisuje u log. Pesma ostaje u plejlisti netaknuta i pokušava se ponovo u sledećem ciklusu.
- Jedini izuzetak: posle 5 neuspeha zaredom (podesivo) plejer pauzira i prikazuje poruku, da bez interneta ne bi "preskočio" celu plejlistu. Vrednost 0 isključuje ovo pravilo, pa plejer samo preskače.
- **Implementacija** (`VuknamP.Playback.Failures` i `TrackSelection`):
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
- **Implementacija** (`VuknamP.Playback.TrackTransitions`, `VuknamP.Audio.Mixing`, korak 15):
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
- Queue se može ručno menjati (dodavanje, uklanjanje, premeštanje). U prozoru plejliste se podrazumevano ne prikazuje (podešavanje `playlist.showQueue` i stavka "Show queue" u meniju plejliste); i kad se ne vidi, pesme u queue-u u listi plejliste imaju oznaku mesta "[1]", "[2]"… (kao u Winampu), a dodavanje u queue se kratko javlja u natpisu glavnog prozora ("Queued: …").
- Kad se queue isprazni, nastavlja se tačno ono što je bilo predodređeno pre dodavanja u queue: automatski izbor koji je tada već bio napravljen (učitan unapred) ili bi tada došao (`PlannedTrack`, vidi Implementaciju koraka 18, dopuna). Pesma puštena iz queue-a računa se kao odsvirana u svojoj plejlisti, pa se ne ponavlja dok ne prođu sve pesme.
- Ručno dodata pesma ima prednost nad automatskim izborom i računa se kao odsvirana u svojoj plejlisti.
- Istorija odsviranih pesama služi za Prev. Next posle Prev prvo ide unapred kroz istoriju, pa tek onda bira novu pesmu.
- **Implementacija** (`VuknamP.Playback.Queueing`, `History` i `Selection`):
  - `PlayQueue` je nepromenljiv red. Pesma može da bude u njemu samo jednom (po `TrackId`), pa komande iz UI-ja (ukloni po `TrackId`, premesti) pogađaju pravu pesmu i kad se red u međuvremenu pomeri; dodavanje pesme koja je već u redu ne radi ništa. `Insert(0, …)` znači "pusti sledeće". Red ne zavisi od plejlisti: može da sadrži pesmu koja nije ni u jednoj plejlisti, a uklanjanje pesme iz plejliste ne uklanja je iz reda.
  - `Playlist` i `PlayQueue` dele `UniqueTrackList` (uređen spisak bez duplikata, sa indeksom po `TrackId`).
  - `PlaybackHistory` čuva unose (najviše 100, najstariji se brišu) i poziciju trenutne pesme. Radi kao istorija u pregledaču: Prev ide unazad, Next posle Prev unapred, a nova pesma (iz queue-a, automatski ili ručni izbor) upisuje se posle trenutne i briše deo istorije unapred. Ista pesma ne ide dvaput zaredom (ponovno puštanje trenutne samo osveži njen unos). Istorija ne zavisi od plejlisti. `History.Current` je poslednja puštena pesma (za nastavak pozicije pri pokretanju).
  - `TrackSelectionState` (queue, istorija, ciklusi, krediti) je deo `PlaybackSessionState`. `Reconcile(set)` ga usklađuje posle izmene skupa plejlisti.
  - `NextTrackSelector` nema stanje: `SelectNext` ide redom queue, istorija unapred, pa `AutoTrackSelector`; `SelectPrevious` je Prev (kad pre trenutne nema ničega, vraća "nema pesme", pa kontroler može da pusti trenutnu ispočetka); `SelectTrack` je ručni izbor (dvoklik u plejlisti, prevlačenje u glavni prozor). Rezultat je `TrackSelection`: pesma, izvor (`TrackSelectionSource`), `State` i `StateAfterFailure`.
  - Pesma iz queue-a se, kad dođe na red, označava kao odsvirana u svim plejlistama u kojima je, bez pomeranja sidra. Ručno izabrana pesma iz plejliste pomera sidro te plejliste (redni redosled nastavlja posle nje) i uklanja se iz queue-a ako je bila u njemu.
  - Kretanje kroz istoriju (Prev, Next posle Prev) ne menja cikluse, kredite ni nedavne pesme.
  - Kontroler upisuje `State` tek kad pesma krene. Izbor napravljen unapred (učitavanje oko 15 s pre kraja) zato može da se odbaci bez posledica, npr. kad se queue ili plejliste u međuvremenu promene.

**Normalizacija glasnoće:**
- Svaka pesma se dovodi na **fiksni cilj glasnoće**, meren u LUFS (ITU-R BS.1770). Podrazumevano −18 LUFS, podesivo.
- Glasnoća se meri unapred: sledeća pesma se u pozadini dekoduje cela i meri se integrisana glasnoća i peak. Rezultat se kešira po fajlu (putanja, veličina, vreme izmene), pa se svaki fajl meri samo jednom.
- Ako merenje ne stigne (korisnik klikne pesmu), puštanje kreće sa 0 dB i glatko prelazi na izračunatu vrednost.
- Pojačanje je ograničeno: najviše +12 dB (podesivo), i peak × gain ne sme da pređe plafon. Promena je glatka.
- Uključuje se i isključuje u podešavanjima.
- **Implementacija** (korak 16; `VuknamP.Core.Loudness`, `VuknamP.Audio.Loudness`, `VuknamP.Playback.Normalization`, `VuknamP.Infrastructure.Loudness`):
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
  - **zvuk:** normalizacija (uključi/isključi, cilj u LUFS, maksimalno pojačanje), `TransitionMode`, dužina crossfade-a, izlazni audio uređaj;
  - **ponavljanje i greške:** anti-repeat (broj pesama, 0–100), broj neuspeha pre pauze (0 = isključeno);
  - **YouTube:** veličina keša, ponašanje linka plejliste;
  - **plejer:** korak premotavanja, nastavi poziciju u poslednjoj pesmi pri pokretanju, interval čuvanja sesije;
  - **Windows:** zatvaranje prozora ide u tray, uvek na vrhu, spreči spavanje računara dok svira, povezivanje tipova fajlova;
  - **ostalo:** prioritet procesa, ponašanje na start, izgled prozora.
- Shuffle i Repeat su dugmad u glavnom prozoru i pamte se kao stanje.
- Novo podešavanje je nova klasa definicije. UI ga prikazuje automatski.
- **Implementacija** (`VuknamP.Core.Settings`, `VuknamP.Infrastructure.Settings`, `Paths` i `Files`; definicije u projektu funkcije):
  - `ISettingDefinition` / `ISettingDefinition<T>`: ključ, grupa (`SettingGroup`; poznate su u `SettingGroups`), naziv i opis (na engleskom, kao sav tekst koji korisnik vidi; odluka posle koraka 18), redosled u grupi, vrsta (`SettingValueKind`), podrazumevana vrednost, `Validate`, i JSON oblik (`TryReadJson`, `WriteJson`), pa nova vrsta ne menja store. `IsEnabled(valueOf)` kaže da li podešavanje ima uticaja uz vrednosti drugih (podrazumevano da; dužina crossfade-a uz Gapless nema); UI tada gasi kontrolu, a dijalog može da prosledi i neprimenjene vrednosti. Skraćenica `settings.IsEnabled(definicija)` čita trenutne vrednosti. Gotove apstraktne vrste: `BooleanSetting`, `IntegerSetting` (opseg, korak, jedinica), `DurationSetting` (opseg, korak; u JSON-u broj sekundi), `ChoiceSetting<TEnum>` (ponuđene vrednosti; u JSON-u ime). UI za opseg, korak i izbore čita `IIntegerSetting`, `IDurationSetting`, `IChoiceSetting`. Konkretno podešavanje je `sealed` klasa sa statičkim `Instance`; konstruktor proverava da je podrazumevana vrednost ispravna.
  - Ključ je stabilan (`transition.duration`): segmenti od slova i cifara, počinju malim slovom, odvojeni tačkom. Njegova promena bi korisniku izgubila vrednost.
  - `SettingsCatalog` je skup svih definicija (jedinstveni ključevi, grupa opisana svuda isto), poređan po grupi, redosledu i ključu. Composition root ga sastavlja iz `PlaybackSettings.All` i listi ostalih projekata; UI iz njega gradi dijalog.
  - `ISettings` (Core): `GetValue<T>`, `GetValueObject`, `Apply` i `Changed`. Skraćenice `Set`, `Reset`, `ResetAll` su ekstenzije. `Apply` je sve ili ništa: ako je bar jedna vrednost neispravna, ne primenjuje se nijedna, a `SettingsApplyResult.Errors` navodi koje i zašto (neispravna vrednost nije izuzetak). Vrednost jednaka trenutnoj nije promena. Jedna primena daje jedno obaveštenje `SettingsChangedEventArgs` sa stvarnim promenama (staro i novo).
  - `SettingsService` (Infrastructure) drži nepromenljiv snimak vrednosti: čitanje ne zaključava i važi sa svake niti, pre `LoadAsync` je sve podrazumevano. `Changed` se poziva sinhrono na niti pozivaoca (UI sam prelazi na UI nit), a izuzetak slušaoca ide u log i ne sprečava ostale. Čuvanje je odloženo (500 ms posle poslednje promene, preko `TimeProvider`), pa slajder ne piše po disku na svaku sličicu; `SaveAsync` upisuje odmah, `DisposeAsync` radi poslednji upis, a neuspeo upis se ponavlja posle 10 s.
  - `ISettingsStore` je u Core, a `JsonSettingsStore` u Infrastructure: `{ "version": 1, "values": { "ključ": vrednost } }`, UTF-8 uvučen, atomski upis kao kod sesije. Čitanje je tolerantno (komentari, zarezi na kraju, BOM, noviji format): vrednost pogrešnog oblika, van opsega ili nepoznatog ključa se preskače i prijavljuje, a podešavanje ostaje podrazumevano. Glavni fajl, pa `.bak`, pa prazan skup. Upis piše sva podešavanja iz kataloga (i podrazumevana); nepoznati ključevi se ne čuvaju.
  - `AtomicFileWriter` je zajednički atomski upis (privremeni fajl, `Flush(true)`, `File.Replace` sa `.bak`, rezerva kopiranjem) za `JsonSettingsStore` i `JsonSessionStore`.
  - Podešavanja u `VuknamP.Playback.Settings` (`PlaybackSettings.All`): `transition.duration` (1 min–24 h, podrazumevano 60 min), `transition.sharpness` (0–100, 50), `transition.curveType` (`TransitionCurveKind`, sada samo Cosine; `TransitionCurves.Create` pravi krivu), `sound.normalization` (uključeno), `sound.normalizationTarget` (−30 do −10 LUFS, −18), `sound.normalizationMaxBoost` (0–20 dB, 12), `sound.trackTransition` (Crossfade ili Gapless, Crossfade), `sound.crossfadeDuration` (1–12 s, 5 s), `shuffle.antiRepeatCount` (0–100, 10), `errors.pauseAfterFailures` (0–100, 5; 0 isključuje), `player.sessionSaveInterval` (5 s–10 min, 30 s). Granice dolaze iz konstanti postojećih `*Options` klasa. Ekstenzije `GetTransitionSchedule`, `GetNormalizationOptions`, `GetTrackTransitionOptions`, `GetTrackOrderOptions`, `GetTrackFailureOptions`, `GetSessionSaveOptions` pretvaraju podešavanja u opcije; komponente ih zovu pri svakom korišćenju, pa promena važi odmah. Ostala podešavanja iz spiska iznad dodaje korak funkcije kojoj pripadaju (zvuk u koracima 13–16 i 28, YouTube u 22–23, plejer u 29, Windows u 30, distribucija u 32).
  - `IAppPaths` (Core) i `AppPaths` (Infrastructure): `RootDirectory`, `SettingsFile` (`settings.json`), `SessionFile` (`session.json`), `LoudnessCacheFile` (`loudness.json`, korak 16), `PlaylistsDirectory` (`playlists`, korak 20), `CacheDirectory` (`cache`), `ToolsDirectory` (`tools`), `LogsDirectory` (`logs`). Prenosivi režim je kad pored programa postoji `VuknamP.portable`: koren je tada sam folder programa; inače `%LOCALAPPDATA%\VuknamP`. `AppPaths` ne pravi foldere; ko piše, prvo napravi folder (store-ovi to rade).

**Integracija sa Windowsom:**
- Multimedijalni tasteri (Play/Pause, Next, Prev, Stop) i tasteri na slušalicama rade i kad prozor nije u fokusu. Windows medijske kontrole (System Media Transport Controls) i overlay glasnoće prikazuju naslov i izvođača.
- Prevlačenje fajlova i foldera: u glavni prozor (dodaje u izabranu plejlistu i odmah pušta prvu), u listu plejliste (umeće na mesto gde je pušteno), na karticu plejliste (dodaje na kraj te plejliste) ili u queue (dodaje u queue). Urađeno u dopuni koraka 18, ranije od koraka 27.
- "Open with": dvoklik na podržan fajl otvara ga u plejeru (povezivanje tipova fajlova se uključuje u podešavanjima). Putanje stižu kao argumenti komandne linije.
- Samo jedna instanca programa: drugo pokretanje šalje putanje postojećem prozoru i izdiže ga.
- Tray ikona sa menijem (Play/Pause, Next, Prev, Izlaz). Minimizovanje u tray, a zatvaranje prozora može (podešavanje) da ostavi plejer da svira.
- Naslov prozora i trake zadataka prikazuje trenutnu pesmu. U pregledu na traci zadataka su dugmad Prev/Play/Next.
- Računar ne ide u spavanje dok svira muzika (podesivo).
- Mute (dugme i taster M) i "uvek na vrhu".
- **Sleep timer:** "ugasi posle X minuta" ili "posle ove pesme"; glasnoća se utišava (fade out), pa se pauzira ili program izlazi.

**Audio uređaj:**
- Izbor izlaznog uređaja u podešavanjima (podrazumevano: podrazumevani Windows uređaj). Ako izabrani uređaj nestane, plejer prelazi na podrazumevani i upisuje to u log; kad se uređaj vrati, vraća se na njega.

**Zapamćeno stanje:**
- Glasnoća, balans, mute, shuffle, repeat, položaj i veličina prozora, otvorene plejliste i pozicija u poslednjoj pesmi (pri pokretanju nastavlja odatle, podesivo).
- Stanje se čuva periodično (podrazumevano na 30 s), ne samo pri izlasku, pa pad programa ne briše sesiju ni tranziciju. Upis je atomski.
- **Implementacija** (`VuknamP.Playback.Session` i `VuknamP.Infrastructure.Session`):
  - `PlaybackSessionState` (nepromenljiv record): otvorene plejliste (`SessionPlaylist`: `PlaylistId` i puna putanja M3U fajla, po redosledu tranzicije), `TransitionClockState`, `PlaybackModes`, `TrackSelectionState` i `ResumePosition` (pozicija u `History.Current`). Pesme plejlisti su u M3U fajlovima; sesija pamti Id plejliste, jer ga M3U nema, a ciklusi i krediti su vezani za njega. Glasnoća (`Volume`, 0–1, podrazumevano 1), balans (`Balance`, −1 do 1, 0) i raspored prozora (`Windows`, `WindowLayout`: za sada samo da li je prozor plejliste otvoren) dodati su u dopuni koraka 20; mute i položaj i veličina prozora dolaze u koracima 29–30 kao nova svojstva sa podrazumevanim vrednostima.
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

**Plejlista (prikaz):**
- Pretraga i filter (kuca se deo naslova ili izvođača) i sortiranje po koloni. Sortiranje je samo prikaz; redosled u plejlisti se trajno menja tek komandom "Primeni redosled".
- Lista crta samo vidljive redove (virtuelna lista): plejlista od 10.000 pesama otvara se odmah.

**Distribucija i prenosivost:**
- Self-contained izdanje: ne traži instalaciju .NET-a na računaru.
- Prenosivi režim: ako pored programa postoji fajl `VuknamP.portable`, podešavanja, sesija, plejliste, keš, alati i logovi su u folderu programa (radi i sa USB-a). Inače su u `%LOCALAPPDATA%\VuknamP`.
- Dugme "Sačuvaj log" izvozi dijagnostiku u jedan fajl.

**Van opsega (sada):** ekvilajzer, učitavanje skinova (sloj skina postoji od koraka 17, vidi odeljak 11), vizuelizacija, editovanje tagova, Last.fm. Video (slika iz MP4) je dodat u plan kao koraci 33–34 (zahtev korisnika posle koraka 18). Arhitektura ne sme da ih blokira.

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
- Ugrađen tamni izgled u duhu originala. Glavni prozor koristi klasičan Winamp raspored (275×116 piksela, sa uvećanjem) i crta se kroz sloj skina (`ISkin`), pa kasnije mogu da se učitaju klasični Winamp skinovi (`.wsz`) bez prepravke UI-ja. Moderni Winamp skinovi (`.wal`, XML i MAKI skripte) se ne podržavaju: preveliki posao za malo korisnika.
- Tehnologija prozora: **WinForms sa custom-drawn kontrolama**.

## 4. Tehnološki stek

| Oblast | Izbor | Razlog |
|---|---|---|
| Platforma | .NET 10 (LTS) | Stabilnost i performanse |
| UI | WinForms, custom-drawn kontrole | Klasičan izgled, mali overhead |
| Audio jezgro | NAudio 2.x (`NAudio.Core`, `NAudio.Wasapi`, sada 2.4.0) | WASAPI izlaz, Media Foundation dekoderi |
| Formati | Media Foundation (MP3, WAV, AAC/M4A, audio iz MP4, FLAC na Windows 10/11) | Bez dodatnih paketa. Test FLAC-a prolazi (korak 11), pa `NAudio.Flac` nije potreban |
| Metapodaci | TagLibSharp 2.3.0 (LGPL-2.1, nepromenjena biblioteka) | Naslov, izvođač i trajanje za LCD i plejlistu (od dopune koraka 18) |
| YouTube | `yt-dlp` + Deno kao spoljni procesi | yt-dlp od novembra 2025. za YouTube traži JavaScript runtime |
| Plejliste | Sopstveni M3U čitač/pisač | Standardan format, bez zavisnosti |
| Podešavanja | JSON, typed definicije | Lako dodavanje |
| Stanje sesije | JSON fajl | Pamti tranziciju, cikluse, queue, istoriju |
| Vreme | `TimeProvider` | Testovi sa `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`, samo u testovima) |
| Logovanje | `Microsoft.Extensions.Logging` + mali fajl logger | Dijagnostika. Playback, Audio i Infrastructure zavise samo od `Microsoft.Extensions.Logging.Abstractions` (poruke preko `[LoggerMessage]`); fajl logger dolazi u koraku 24 |
| Testovi | xUnit | |

## 5. Arhitektura

```
VuknamP.Core            net10.0          modeli i interfejsi (i IPlaybackEngine, IMediaResolver); bez zavisnosti
VuknamP.Playback        net10.0          plejliste, kriva, izbor, shuffle, queue, istorija, PlayerController, stanje sesije (DTO)
VuknamP.Audio           net10.0-windows  NAudio engine, deck-ovi, mikser, DSP
VuknamP.Sources         net10.0          lokalni fajlovi, folderi, yt-dlp
VuknamP.Infrastructure  net10.0          M3U, JSON podešavanja, JSON sesija, keš, logovanje
VuknamP.UI              net10.0-windows  WinForms; ovde se sve povezuje (composition root)
VuknamP.Tests           xUnit
```

Zavisnosti idu samo nadole: svi zavise od Core, Infrastructure zavisi i od Playback, UI zavisi od svih. Nema kružnih zavisnosti.

**Ključni interfejsi:**
- `IPlayer`: jedini ulaz za UI (Play, Pause, Next, Prev, Seek, glasnoća...). Iza njega je `PlayerController`.
- `IPlaybackEngine` (Core, `VuknamP.Core.Engine`, sa `IEngineTrack`): unutrašnji interfejs između kontrolera i Audio projekta. U Core je jer ga Playback koristi, a Audio implementira, a oni ne zavise jedan od drugog.
- `ITrackImporter` (Core, `VuknamP.Core.Importing`): pronalaženje pesama iz jednog izvora (fajl, folder, kasnije YouTube video ili plejlista). `TrackImporterChain` (Sources) izvor daje prvom uvozniku koji zna za njega; UI dobija lanac kao `ITrackImporter`.
- `IProcessRunner` (Sources, `VuknamP.Sources.Processes`): pokretanje spoljnih programa (yt-dlp, Deno), iza interfejsa zbog testova. `IFileDownloader` (Sources, `VuknamP.Sources.Tools`): preuzimanje alata.
- `IMediaResolver` (Core, `VuknamP.Core.Media`): otvaranje pesme za puštanje u trenutku puštanja (lokalna putanja ili fajl iz YouTube keša); rezultat je `PlayableMedia` (puna putanja fajla), a neuspeh `MediaOpenException` sa razlogom `MediaOpenError`. `PreparationLeadTime` (podrazumevano nula) kaže koliko ranije kontroler treba da počne pripremu sledeće pesme (YouTube: 60 s za skidanje); lanac daje najveće.
- `IPlaybackEngine` daje i prelaz između pesama: `CrossfadeDuration` (nula je gapless), `ScheduleNext` (zakazana pesma kreće sama), `Unschedule` (otkazuje, ako prelaz nije počeo) i događaj `TrackStarted`, kao i pojačanje pesme za normalizaciju (`SetTrackGain`).
- `ILoudnessProvider` i `ILoudnessAnalyzer` (Core, `VuknamP.Core.Loudness`): glasnoća pesme za normalizaciju (keš ili merenje u pozadini) i merenje celog fajla. Implementacije: `LoudnessService` (Infrastructure) i `LoudnessAnalyzer` (Audio).
- `ITransitionCurve`: težine plejlisti u funkciji vremena.
- `IPlaylistPicker`: koja plejlista je sledeća (deficit metod, preraspodela težina).
- `ITrackOrderPolicy` (politika redosleda; `ShuffleTrackOrderPolicy`, `SequentialTrackOrderPolicy`): koja pesma unutar plejliste i da li je plejlista dostupna.
- `AutoTrackSelector`: picker i politika zajedno, uz Repeat; automatski izbor kad nema queue-a ni istorije unapred.
- `NextTrackSelector`: redom queue, istorija unapred, pa `AutoTrackSelector`; daje i Prev i ručni izbor pesme.
- `ISettingDefinition`: definicija jednog podešavanja.
- `TransitionCurveOptions`: parametri krive (naglost, kasnije i drugi). `ITransitionCurve` ih prima kao ulaz.
- `IAppPaths`: jedino mesto koje zna gde su podaci (podešavanja, sesija, plejliste, keš, alati, logovi), u normalnom i prenosivom režimu. Niko drugi ne gradi putanje. Putanje sa `%LOCALAPPDATA%\VuknamP` u ovom dokumentu važe u normalnom režimu.
- `IPlayer` obuhvata i upravljanje tranzicijom (pauza, reset, skok na plejlistu, postavljanje vremena).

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
- Posle miksera: glasnoća → balans → limiter → izlaz.

**Komunikacija:**
- UI → `IPlayer` → `Channel<PlayerCommand>` → kontroler. Sve promene stanja su na jednoj niti.
- Parametri u realnom vremenu (glasnoća, balans, gain) su `volatile`/`Interlocked` polja koja audio nit čita jednom po bloku.
- Lista deck-ova se menja zamenom reference (copy-on-write). Gotov deck audio nit samo obeleži, a kontroler ga uklanja i poziva `Dispose`.
- Audio nit nikad ne diže događaje ka UI. Piše pozicije i brojače u atomska polja.
- UI tajmer (~30 Hz) čita nepromenljiv `PlayerSnapshot`. Diskretni događaji (promena pesme, queue) idu od kontrolera preko `SynchronizationContext`.
- Prazan bafer znači tišinu i povećan brojač underrun-a, nikad čekanje.
- Promena audio uređaja (izvučene slušalice): izlaz se pravi ponovo, lanac ostaje.
- Test proverava da `Read` ne alocira (`GC.GetAllocatedBytesForCurrentThread()`).

**Implementacija do sada (korak 11, minimalni audio):**
- `AudioFileTypes` (Core, `VuknamP.Core.Media`): podržane ekstenzije (`.mp3`, `.m4a`, `.aac`, `.mp4`, `.wav`, `.flac`) i `IsSupported(path)`. Jedino mesto za dijalog za otvaranje, uvoz foldera, prevlačenje i povezivanje tipova fajlova.
- `AudioFileOpener` (`VuknamP.Audio.Decoding`): otvara lokalni fajl preko `MediaFoundationReader`, izlaz je uvek IEEE float u izvornoj frekvenciji i broju kanala. `SingleReaderObject = false`: Media Foundation čitač se pravi ponovo pri prvom čitanju, pa otvaranje i čitanje smeju da budu na različitim nitima. Greška je `AudioFileOpenException`, izvedena iz `MediaOpenException` (Core) sa razlogom `MediaOpenError` (`NotFound`, `UnsupportedFormat`, `Unreadable`, `Unavailable`), za log i preskakanje neuspele pesme.
- `WasapiOutputFactory` (`VuknamP.Audio.Output`): deljeni režim, event sinhronizacija, kašnjenje 100 ms, podrazumevani uređaj. Neuspeh izlaza je `AudioOutputException`.
- `SingleFilePlayer` (jedan fajl, Play/Pause/Stop, izlaz po fajlu) je bio privremen i uklonjen je u koraku 13; zamenio ga je `AudioEngine`.
- Testovi dekodovanja prave fajlove sami: WAV (`WaveFileWriter`), FLAC (`FlacTestWriter`, nekompresovani VERBATIM okviri), MP3 i AAC u MP4 (`.m4a`, `.mp4`) preko Media Foundation enkodera. Proveren je i rad sa putanjama sa slovima ćčšđž i znakom `#`, čitanje sa druge niti i klasifikacija grešaka.
- Windows FLAC izvor za fajlove kraće od oko pola sekunde prijavljuje trajanje 0 (dekodovanje radi). Engine se zato ne oslanja na prijavljeno trajanje; prikaz trajanja dolazi iz metapodataka (korak 21).
- Ručno proveriti: pravi MP3 (i VBR), FLAC, `.m4a`, `.mp4` sa videom i sirovi `.aac` (ADTS), koji testovi ne pokrivaju.

**Implementacija do sada (korak 12, deck):**
- `MixFormat` (`VuknamP.Audio.Formats`): zajednički format, IEEE float stereo; frekvenciju bira engine (frekvencija uređaja), podrazumevano 48 kHz, opseg 8–384 kHz.
- `SampleRingBuffer` (`VuknamP.Audio.Buffers`): kružni bafer za jednog proizvođača i jednog potrošača, bez zaključavanja i alokacija. Pozicije su ukupni 64-bitni brojači uzoraka; podaci se objave (`Volatile.Write`) tek posle kopiranja, a mesto se oslobodi tek posle čitanja.
- `StereoChannelMixer` (`VuknamP.Audio.Conversion`): mono se udvaja, 3–8 kanala se miksuje po standardnom Windows redosledu (centar i surround −3 dB, LFE izostavljen), više od 8 kanala: samo prednji par. Koeficijenti su skalirani da zbir po izlazu ne pređe 1.
- `ResamplingSampleProvider`: NAudio `WdlResampler` u sinc režimu (prozor 64). Ugrađeni `WdlResamplingSampleProvider` koristi linearnu interpolaciju, koja na 44,1 → 48 kHz guši visoke tonove. Testovi: ton do 15 kHz ostaje u ±0,2 dB, a ton iznad nove granice je prigušen više od 40 dB.
- `Deck` (`VuknamP.Audio.Decks`, `ISampleProvider`): preuzima `WaveStream` (i zatvara ga, i kad konstruktor baci izuzetak). `Start` pokreće dekoder nit (MTA, `AboveNormal`), koja dekoduje komade od 100 ms dok ima mesta, a pun bafer proverava na 50 ms. `Read` (samo audio nit) ne čeka, ne zaključava i ne alocira (testovi sa `GC.GetAllocatedBytesForCurrentThread()` za pun bafer, underrun i kraj). Underrun: tišina, pun broj uzoraka i `UnderrunCount`. Kraj: kratko čitanje i `IsFinished` (audio nit samo obeleži, kontroler uklanja i zove `Dispose`). Čitaju se samo celi okviri.
- `Ready` (Task) se završava posle predpunjenja (`DeckOptions.PrefillDuration`, 250 ms) ili kad dekodovanje stane; nikad ne baca izuzetak. `RemainingFrames` je tačan broj okvira do kraja čim je dekodovanje gotovo (za početak crossfade-a u koraku 15). `Position` se računa iz pročitanih okvira, ne iz prijavljenog trajanja.
- Greška dekodera ide u `Error`; već dekodovan zvuk se pušta do kraja. Izvor zatvara dekoder nit (kraj, greška ili `Dispose`); `Dispose` čeka nit najviše 1 s, a ako izvor visi (spor disk), nit ga zatvori kad izađe.
- `DeckOptions`: `BufferDuration` 1–30 s, podrazumevano 3 s (oko 1,1 MB po deck-u na 48 kHz). Uz crossfade engine daje veći bafer (vidi korak 15), da se tačan kraj zna pre početka prelaza.
- Deck nema seek u mestu: početna pozicija se zadaje pri pravljenju (`startPosition`), za nastavak pozicije pri pokretanju. Seek zato pravi nov deck na ciljnoj poziciji (korak 13).

**Implementacija do sada (korak 13, mikser, master lanac, izlaz i engine):**
- `FadeEnvelope` (`VuknamP.Audio.Dsp`): glatka promena pojačanja jednog stereo toka. Nit kontrolera zadaje cilj i trajanje (`FadeTo`), audio nit ga primenjuje (`Process`) bez brave i alokacija. Zahtev je jedan 64-bitni broj (cilj i broj okvira), pa ga audio nit vidi celog; nov zahtev usred fade-a kreće od trenutnog pojačanja. Oblik je equal-power (sin za pojačavanje, cos za utišavanje), pa je zbir snaga u pretapanju stalan; poslednji okvir uzima tačan cilj. `IsSettled`/`IsSilent` objavljuje audio nit. Isti mehanizam će koristiti crossfade (korak 15).
- `FaderSampleProvider`: fade nad izvorom; sa `holdSourceWhenSilent` dok je utišan ne čita izvor (fade pauze: pesma stoji tačno gde je utihnula).
- `MasterVolumeSampleProvider` (linearno 0–1) i `BalanceSampleProvider` (−1 do 1; u sredini oba kanala puna, pomeranje linearno utišava suprotan kanal): vrednost menja bilo koja nit, audio nit je čita jednom po bloku i do nje stiže linearno tokom bloka. `VolumeCurve`: položaj slajdera → pojačanje, kubno (pola slajdera ≈ −18 dB).
- `LimiterSampleProvider` (`LimiterOptions`: plafon −1 dBFS, pogled unapred 5 ms, oporavak 100 ms): klizni minimum potrebnog pojačanja preko L okvira, usrednjen preko istih L okvira, uz kašnjenje L − 1 okvir; vrh nikad ne prelazi plafon, a ispod plafona zvuk prolazi nepromenjen. Svi nizovi su iz konstruktora.
- `AudioMixer` i `MixerInput` (`VuknamP.Audio.Mixing`): spisak ulaza je copy-on-write niz; `Read` uvek vraća pun blok (bez ulaza tišina), pa izlaz ne staje sam. Ulaz ima svoj `FadeEnvelope`; kad izvor dođe do kraja ili se posle `FadeOutAndFinish` utiša, audio nit ga obeleži (`IsFinished`), a engine ga uklanja i zatvara.
- `FloatWaveProvider` (`VuknamP.Audio.Output`): float uzorci izlazu kao bajtovi bez alokacija (NAudio-ov `SampleToWaveProvider` alocira pri svakom čitanju).
- `IAudioOutputFactory` / `WasapiOutputFactory`: WASAPI deljeni režim, event sinhronizacija, 100 ms, podrazumevani uređaj za ulogu Multimedia; javlja promene uređaja preko `IMMNotificationClient` (`DeviceNotificationClient`), samo zakazuje posao.
- `AudioOutputManager`: jedan izlaz nad istim lancem dok program radi. Izlaz koji stane sam (otkaz uređaja) ili promena podrazumevanog uređaja → izlaz se pravi ponovo na trenutnom uređaju, posle 250 ms bez novih obaveštenja (naleti se spajaju); bez uređaja (`AudioOutputState.NoDevice`) čeka obaveštenje o novom uređaju ili sledeći `Play`. Stari izlaz se zatvori (nit čitanja završi) pre nego što nov počne da čita. Otkazi i oporavak idu u log. Izbor određenog uređaja i povratak na njega su korak 28.
- `AudioEngine` (`VuknamP.Audio.Engine`): lanac mikser → fade pauze → glasnoća → balans → limiter → izlaz. Frekvencija miksera je frekvencija uređaja pri pokretanju (inače 48 kHz) i ne menja se; nov uređaj u drugoj frekvenciji konvertuje WASAPI.
  - `PrepareAsync(AudioSourceOpener, startPosition)` otvara izvor u pozadini, pravi deck i čeka predpunjenje (i za učitavanje unapred). Rezultat je `EngineTrack`: ista pesma i posle seek-a; `Position` (za vreme seek-a cilj), `Duration`, `BufferedDuration`, `Error`, `DecodedDuration`, `IsDone`. Nepuštena pesma se zatvara sa `Dispose`.
  - `Play(track)`: stare pesme se utišavaju za `ManualFadeDuration` (300 ms) i zatvaraju; nova kreće odmah, a od sredine pesme sa istim fade-om. Iz pauze se stare sklanjaju odmah, a novu uvodi fade pauze.
  - `SeekAsync`: nov deck na ciljnoj poziciji (`AudioSourceOpener` se zove ponovo), pa pretapanje 300 ms; dok je pauzirano, zamena odmah. Noviji seek, druga pesma ili stop poništavaju stariji. Ako izvor ne može ponovo da se otvori, stari deck svira dalje, a greška se baca.
  - `Pause`/`Resume` (fade 150 ms), `Stop` (fade 300 ms), `Volume` (položaj slajdera), `Balance`.
  - Tajmer održavanja (50 ms, `TimeProvider`) uklanja i zatvara gotove ulaze, javlja `TrackEnded` (`EngineTrackEndedEventArgs` iz Core, sa greškom dekodera, ako je bila) i pauzira izlaz kad ništa ne svira (posle fade-a pauze, ili posle stopa/kraja pesme), da Windows može da uspava računar.
  - Metode su bezbedne sa bilo koje niti (brava samo na strani kontrolera); audio nit ne uzima bravu i ne diže događaje. `AudioEngine` implementira `IPlaybackEngine` (korak 14): `PrepareAsync(PlayableMedia)` otvara fajl preko `AudioFileOpener`, `EngineTrack` je `IEngineTrack`.
- Testovi alokacija (`Allocations.Measure`) zagrevaju isto telo petlje pre merenja, jer prvo izvršavanje metode (JIT) ume da alocira, i mere do 3 puta, uzimajući najmanje: dok paralelni testovi rade, brojač runtime-a povremeno pokaže nekoliko desetina bajtova koje kod nije alocirao (videno i bez postepene JIT kompilacije). Kod koji zaista alocira pri svakom pozivu alocira u svakom pokušaju.

**Implementacija do sada (korak 14, kontroler):**
- `IPlayer` i `PlayerController` (`VuknamP.Playback.Player`): komande (Play, Pause, PlayPause, Stop, Next, Prev, Seek, SeekBy, glasnoća, balans, Shuffle, Repeat, ručni izbor pesme, queue, skup plejlisti, upravljanje tranzicijom) idu u `Channel<PlayerCommand>` i izvršavaju se jedna po jedna; neispravan argument baca izuzetak odmah, na niti pozivaoca, a greška komande na niti kontrolera ide u log i ne zaustavlja plejer. Otvaranje pesme (resolver, pa engine) radi u pozadini, a rezultat se vraća kao nova komanda.
- `PlayerSnapshot` se pravi pri svakom čitanju iz objavljenog nepromenljivog stanja (`PublishedState`, zamena reference), pa su pozicija (uživo iz `IEngineTrack`) i sat tranzicije (od trenutka objave) uvek sveži. Status: `Stopped`, `Loading` (pesma se otvara, a nijedna ne svira), `Playing`, `Paused`. Kad ništa ne svira, prikazuje se poslednja pesma iz istorije. `StateChanged` i `PausedAfterFailures` se dižu preko zadatog `SynchronizationContext`-a (UI nit). `GetSessionState()` daje stanje za `PeriodicSessionSaver` (sat i pozicija sveži); povezivanje sa čuvanjem je urađeno u koraku 20 (`GetSessionSnapshot`). `PlayerStartup` donosi plejliste i zapamćeno stanje.
- Učitavanje unapred: tajmer kontrolera (250 ms) proverava da li je do kraja pesme ostalo `PreloadLeadTime` (15 s) plus dužina crossfade-a (od koraka 15); ako trajanje nije poznato, priprema odmah. Pripremljena pesma se odmah zakazuje u engine-u (korak 15). Pripremljena pesma (`StartRequest`) čuva stanje izbora za uspeh i za neuspeh i verziju ulaza izbora. Promena queue-a, plejlisti, Shuffle/Repeat, reset/skok/postavljanje tranzicije menja verziju i odbacuje pripremu. Kraj pesme i Next koriste važeću pripremu. Pesma koja se upravo otvara (posle Next itd.) dobija i izmene queue-a i usklađivanje plejlisti, jer će upisati svoje stanje kad krene.
- Dva brza Next-a: pesma koja se još otvarala računa se kao preskočena (potrošena, nije u istoriji), pa drugi Next bira sledeću. Prev bez prethodne pesme pušta trenutnu ispočetka. Next na kraju spiska (bez Repeat-a) ostavlja trenutnu da svira. Play posle Stop (i pri pokretanju) pušta poslednju pesmu iz istorije od zapamćene pozicije (Seek dok ništa ne svira menja tu poziciju), bez promene stanja izbora; posle kraja spiska Play kreće nov prolaz (svi ciklusi ispočetka; uz shuffle nov redosled), a posle pauze zbog neuspeha bira sledeću.
- Neuspela pesma (`MediaOpenException`, greška dekodera pre ijednog zvuka, bilo koja greška otvaranja): log, upisuje se stanje za neuspeh, nastavlja se u istom smeru. Neuspelo učitavanje unapred se računa tek kad pesma zatreba. Posle `TrackFailureOptions` neuspeha zaredom plejer pauzira (ako nešto svira) i diže `PausedAfterFailures`. Kad je pravilo isključeno (0), plejer staje i javlja isto kad broj neuspeha zaredom dostigne broj poznatih pesama, jer bi shuffle sa samo neispravnim pesmama inače preskakao zauvek.
- Sat tranzicije broji dok pesma svira (`SetPlaybackActive`), stoji u pauzi, posle Stop-a i dok se sledeća pesma otvara. Težine za izbor se računaju iz podešavanja pri svakom izboru.
- `LocalFileMediaResolver` i `MediaResolverChain` (`VuknamP.Sources.Resolving`): lokalni fajl se pušta sa svoje putanje (postojanje proverava engine pri otvaranju); lanac bira prvi resolver koji zna za lokaciju, a za nepoznatu vrstu baca `MediaOpenException` (`Unavailable`). YouTube resolver dolazi u koraku 23.
- `FlushAsync` čeka da se obrade sve komande u redu, i one dodate u međuvremenu (testovi, gašenje). Red je običan neograničen `Channel` (bez `SingleReader`), jer samo takav zna broj komandi koje čekaju.
- Composition root je `Program` (UI): podešavanja (`SettingsService` + `JsonSettingsStore`, učitana pre UI konteksta), `AudioEngine`, selector, resolveri i `PlayerController` sa UI kontekstom. Gašenje radi bez UI konteksta (petlja poruka je završena): kontroler, pa engine, pa podešavanja.
- `IPlayer.AddTracks(playlistId, tracks)` dodaje pesme na kraj plejliste (duplikati se preskaču) bez prekida onoga što svira. Ciklus se ne menja, a uz shuffle ostaje i već pripremljena sledeća pesma; bez shuffle-a se sledeća bira ponovo, jer posle poslednje pesme (uz Repeat) sada dolaze nove pesme umesto ponavljanja spiska. `ClearPlaylist(playlistId)` prazni jednu plejlistu (pesma koja svira se završava, pa plejer staje; za kasnije uređivanje plejlisti). `ClearAll()` ("Obriši sve") zaustavlja reprodukciju i prazni sve plejliste, queue i istoriju; plejliste kao grupe ostaju, prazne. Izmena plejliste koja nije otvorena se odbija (log).
- `FolderTrackImporter` (`VuknamP.Sources.Folders`): pesme direktno iz foldera (bez podfoldera, skrivenih i sistemskih fajlova), u pozadini, sa prekidom, poređane `NaturalFileNameComparer`-om (brojevi po vrednosti, bez razlike velikih i malih slova, ime bez ekstenzije pa ekstenzija, vodeće nule tek na kraju). Od koraka 21 ga koristi `LocalPathTrackImporter` (`ITrackImporter`).
- `Program` je do koraka 20 pravio jednu praznu plejlistu; od koraka 20 vraća zapamćenu sesiju (vidi "Zapamćeno stanje", Implementacija).
- Privremeni `MainForm` razgovara samo sa `IPlayer`-om: "Dodaj…" (jedan dijalog za fajlove i folder: Windows dijalog ne bira oba zajedno, pa polje za ime unapred sadrži "Ovaj folder"; izabrani fajlovi ga zamene, a ako korisnik samo uđe u folder i klikne Otvori, dodaje se ceo folder), "Obriši sve" (`ClearAll`; bez pesme ne piše ništa), Prev/Play/Pause/Stop/Next, Shuffle, Repeat, seek trakom, glasnoća i balans. Pravi izgled je korak 17. Prevlačenje fajlova i foldera dolazi u koraku 27.
- Testovi: kontroler sa lažnim engine-om (`FakePlaybackEngine`) i pravim pravilima izbora, i integracioni test sa pravim `AudioEngine`-om i WAV fajlovima (kraj pesme pokreće sledeću, učitavanje unapred, seek).
- Ručno proveriti: izvlačenje i utikanje slušalica i promenu podrazumevanog uređaja dok svira, seek trakom, glasnoću i balans na pravom uređaju.

**Implementacija do sada (korak 15, crossfade i gapless):**
- `MixerInput.CreateSuccessor(source, predecessor)` (`VuknamP.Audio.Mixing`): ulaz koji čeka prethodnika i ne čita se (deck mu se ne troši) dok ne krene. Stanje (aktivan, čeka, otkazan) se menja jednim `Interlocked.CompareExchange`: audio nit ga pokreće, a `TryCancelStart` (bilo koja nit) otkazuje; ko je bio prvi, taj važi, pa otkazan ulaz sigurno nikad nije zazvučao.
- `AudioMixer.Read` radi u dve faze: prvo ulazi koji čekaju odluče da li kreću u ovom bloku i na kom okviru (`PlanStart`), pa se tek onda čitaju svi ulazi (`Mix`). Tako sledeća pesma kreće usred bloka, na tačnom okviru, a prethodna počinje da se utišava baš tu. Trajanje dolazi iz `AudioMixer.CrossfadeFrames` (0 je gapless), koje važi i za ulaz koji već čeka.
- `ITrackSampleProvider` (`RemainingFrames`, `LengthFrames`) implementira `Deck`: tačan broj okvira do kraja čim je dekodovanje gotovo, i dužina pesme (tačna, inače veća od dekodovanog i prijavljenog trajanja). `TrackTransitionPlanner` (čiste funkcije): preklapanje je crossfade, ali najviše pola kraće pesme; prelaz počinje toliko pre kraja prethodne, a ako je to već prošlo (pesma zakazana kasno, bafer bio manji), počinje odmah i traje do kraja prethodne. Gapless kreće na okviru posle poslednjeg okvira prethodne, punom jačinom.
- Ako se tačan kraj prethodnika nije znao (dekodovanje završeno tek u poslednjem bloku, izvor bez `ITrackSampleProvider`), zakazana pesma kreće tačno tamo gde je prethodnik završio, bez pretapanja i bez pauze. Prethodnik koji se sklanja (`FadeOutAndFinish`) ne vodi u sledeću pesmu; prirodan kraj se pamti posebno (`HasEndedNaturally`), pa ga kasnije sklanjanje ne briše.
- Ulaz ima dva fade-a koji se množe: ručni (`Fade`, zadaje kontroler) i pretapanje (samo audio nit), pa se zahtevi te dve niti nikad ne gaze. Prethodna pesma tačno na svom poslednjem okviru stiže do tišine; sledeća ide po sinusu, prethodna po kosinusu.
- `AudioEngine`: `CrossfadeDuration` (0 do `AudioEngineOptions.MaxCrossfadeDuration`, 29 s), `ScheduleNext`, `Unschedule`, `ScheduledTrack`, `TrackStarted`. Zakazana je najviše jedna pesma; nova zamenjuje staru, koja ostaje pripremljena. Bez trenutne pesme zakazana kreće odmah (i tada stiže `TrackStarted`). Zakazana pesma koja je krenula, ili sigurno kreće jer je prethodna odsvirana do kraja, postaje trenutna pri prvom sledećem pozivu engine-a ili održavanju (pre sklanjanja gotovih ulaza), a `TrackStarted` diže tajmer održavanja. Seek trenutne pesme vezuje zakazanu za nov deck. `Play` zakazane pesme je pušta odmah (ručni prelaz), a `Play` trenutne sklanja pesmu koja se još utišava u crossfade-u. Stop, `Release` trenutne i `Play` druge pesme otkazuju zakazanu, koja ostaje pripremljena. Greška dekodera pesme posle koje je sledeća već krenula ide samo u log.
- Uz crossfade deck dobija bafer crossfade + `AudioEngineOptions.CrossfadeBufferMargin` (1 s), najmanje podrazumevani (3 s): dekoder stigne do kraja pesme dok je u baferu još ceo prelaz. Uz podrazumevanih 5 s to je 6 s, oko 2,3 MB po deck-u na 48 kHz. Deck napravljen pre povećanja crossfade-a ima manji bafer, pa prelaz počne kad se kraj sazna i kraći je.
- `EngineTrack.RemainingDuration`: tačno vreme do kraja kad je dekodovanje gotovo.
- Testovi: planer; mikser (gapless na tačan okvir usred bloka, equal-power crossfade koji se završava na poslednjem okviru, ograničenje na pola pesme, kasno zakazivanje, nepoznat kraj, otkazivanje, zamena prethodnika, bez alokacija tokom prelaza); engine kroz ceo lanac (gapless bez ijednog pogrešnog uzorka, crossfade, bafer, `Unschedule` pre i posle početka, `Play` zakazane, Stop, seek pred kraj, bez alokacija tokom crossfade-a); kontroler (zakazivanje, preuzimanje, pauza, zakasnela poruka, promena posle početka prelaza, podešavanja); integracioni test sa pravim WAV fajlovima (gapless bez tišine, crossfade od pola pesme).
- Ručno proveriti: crossfade i gapless na pravim albumima (MP3 delay), promenu načina usred pesme, Next usred crossfade-a.

**Implementacija do sada (korak 16, merenje glasnoće i gain po deck-u):**
- Detalji su u odeljku 2 ("Normalizacija glasnoće", Implementacija). Ukratko: `LoudnessMeter` i `KWeightingFilter` (BS.1770), `LoudnessAnalyzer` (ceo fajl, stereo kakav se pušta), `LoudnessService` (keš u memoriji i u `loudness.json`, jedna nit merenja sniženog prioriteta), `LoudnessNormalizer` (čisto pravilo pojačanja), `MixerInput.TrackGain` i `IPlaybackEngine.SetTrackGain` (odmah dok se ne čuje, inače rampa od 2 s), kontroler traži glasnoću uporedo sa otvaranjem pesme.
- `Decibels` (`VuknamP.Audio.Dsp`): dB ↔ linearno pojačanje (koristi ga i `LimiterOptions`).
- Testovi: merač na sintetičkim signalima (EBU Tech 3341 slučajevi 1–5, 44,1/96/22,05 kHz, jedan kanal, K-filter na 20 Hz, 100 Hz i 10 kHz, tišina, kraće od bloka, deljenje na komade); analizator na WAV fajlovima (stereo, mono, tišina, 5.1, nepostojeći fajl, prekid); pravilo pojačanja; mikser (pojačanje sa fade-om, bez alokacija tokom rampe) i engine (pre puštanja od prvog uzorka, rampa bez skoka, zakazana pesma bez rampe kod gapless prelaza, posle seek-a, u pauzi); kontroler sa lažnim merenjem (keš, kasniji rezultat, učitavanje unapred, promena podešavanja, prekid merenja, greška); keš (jedno merenje, deljenje i prekid, izmenjen fajl, neuspeh, upis i čitanje, granica, oštećen fajl); integracioni test sa pravim engine-om, merenjem i kešom.
- Ručno proveriti: normalizaciju na pravim pesmama (MP3, FLAC, `.m4a`) različite glasnoće, brzinu merenja na slabom računaru i da merenje ne izaziva underrun, glatku promenu pri kliku na neizmerenu pesmu.

**Implementacija do sada (korak 17, glavni prozor):**
- `MainWindowLayout` (`VuknamP.UI.MainWindow`): klasičan Winamp raspored 275×116 u pikselima skina (naslovna traka sa dugmadima meni, minimizuj, zatvori; displej sa znakom stanja i LCD vremenom; natpis; glasnoća i balans; traka pozicije; Prev, Play, Pause, Stop, Next, Eject; Shuffle i Repeat) i `HitTest`. Prozor se crta uvećan celim brojem: osnova je 1 na 96 DPI (2 na 192 DPI…), a "Dvostruka veličina" (Ctrl+D, podrazumevano uključena) je duplo; pamćenje veličine i položaja je korak 29.
- Sloj skina (`VuknamP.UI.Skins`): `ISkin` crta delove (pozadina, naslovna traka, dugme, dugme sa stanjem, znak stanja, znak LCD vremena, tekst natpisa, slajder, traka pozicije) na mestima iz rasporeda; delovi odgovaraju sličicama klasičnog `.wsz` skina. `DefaultSkin` je ugrađen, vektorski i tamni (segmentne LCD cifre, sva slova u natpisu). `MainWindowRenderer` prevodi `MainWindowState` (nepromenljiv record) u pozive skina.
- `MainForm`: prozor bez sistemskog okvira (ostaju sistemski meni i minimizovanje preko trake zadataka); pozadina i naslovna traka pomeraju prozor (`WM_NCHITTEST` → naslov), desni klik bilo gde otvara meni (Dodaj fajlove ili folder…, Obriši sve, Dvostruka veličina, Izlaz). Osvežava se na ~30 Hz i na promenu stanja plejera, a crta samo kad se `MainWindowState` promeni.
- Ponašanje: dugmad reaguju kad se taster pusti iznad njih; Pause pauzira, a pauziranu pesmu nastavlja; Eject je "Dodaj…" (`TrackPicker`, isti dijalog kao ranije). Glasnoća i balans važe dok se vuku (balans se zaključava na sredinu u ±8 %), a natpis za to vreme pokazuje vrednost. Traka pozicije premotava tek kad se taster pusti; dok se vuče, LCD i natpis pokazuju cilj. Bez mogućnosti premotavanja traka nema klizač. Klik na vreme prebacuje proteklo i preostalo (sa minusom; bez poznatog trajanja proteklo). LCD je prazan kad ništa ne svira, a u pauzi vreme trepće. Natpis je "Izvođač - Naslov (trajanje)" i klizi kad ne staje (`Marquee`). Točkić miša i strelice gore i dole menjaju glasnoću za 5 %.
- Tastatura kao u Winampu: Z, X, C, V, B (Prev, Play, Pause, Stop, Next), L (Dodaj), strelice levo i desno premotavaju za `player.seekStep` (`SeekStepSetting`, 1–60 s, podrazumevano 5 s; `GetSeekStep()`).
- `LcdTime`: do 99:59 minuti i sekunde, od 100 minuta sati i minuti (najviše 99 h); sekunde se seku.
- EQ dugme iz Winampa nije nacrtano (ekvilajzer je van opsega), a PL dugme (korak 18) otvara i zatvara prozor plejliste; vizuelizacija, kbps/kHz i mono/stereo takođe nisu (van opsega, odnosno metapodaci u koraku 21).
- Test projekat sada referencira UI (`UseWindowsForms`, bez WinForms globalnih using-a): testovi rasporeda (sve unutar prozora, kontrole se ne preklapaju, `HitTest`), `LcdTime`, `SliderGeometry`, `Marquee` i crtanja ugrađenim skinom u sliku (svi delovi i stanja, upaljeni i prazni LCD segmenti, minus, traka bez klizača).
- Ručno proveriti: pomeranje prozora, minimizovanje i vraćanje preko trake zadataka, meni desnim klikom, sve tastere, vučenje slajdera i trake pozicije, izgled na 100 % i 150 % DPI.

**Implementacija do sada (korak 18, prozor plejliste; izgled, queue i tekstovi su izmenjeni u dopuni ispod):**
- `IPlayer` je dobio komande za uređivanje, koje idu preko reda komandi kontrolera (zato ne gaze jedna drugu, za razliku od `SetPlaylists` sa starim snimkom): `RemoveTracks`, `MoveTracks(plejlista, pesme, insertIndex)`, `MoveTracksInQueue`, `AddPlaylist`, `RemovePlaylist`, `RenamePlaylist`, `MovePlaylist` (redosled plejlisti je redosled tranzicije). `insertIndex` je mesto u listi pre izmene: pesme idu ispred pesme koja je bila na tom mestu (dužina liste znači na kraj), a njihov međusobni redosled ostaje onaj iz liste, ne redosled izbora. Pesma koja se uklanja iz plejliste a svira, svira do kraja. Nepoznata plejlista se ignoriše (log), a neispravan argument baca izuzetak odmah. Nova podrška: `UniqueTrackList.RemoveRange` i `MoveRange` (isto u `Playlist` i `PlayQueue`).
- `PlaylistForm` (`VuknamP.UI.PlaylistWindow`): prozor bez okvira u istom sloju skina i uvećanju kao glavni; menja se samo desna i donja ivica. Sadrži kartice plejlisti (`PlaylistTabStrip`: "1 Ime", redosled kartica = redosled tranzicije, "+" pravi novu, dvoklik preimenuje, desni klik meni, točkić pomera traku kad kartice ne staju), listu pesama izabrane plejliste, queue (uvek vidljiv, 4 reda, dugme "Očisti") i dugmad Dodaj…, Ukloni, U red i meni "Lista ▾" (nova, preimenuj, ukloni, pomeri ulevo i udesno, učitaj iz M3U, sačuvaj kao M3U, isprazni). Zbirni red: "Pesama: N, trajanje", a uz izbor "Izabrano: n od N, trajanje / ukupno" ("+" iza trajanja kad neka pesma nema poznato trajanje).
- `TrackListView` je virtuelna lista (crta samo vidljive redove; plejlista od 10.000 pesama otvara se odmah), zajednička za plejlistu i queue. Izbor mišem (Ctrl, Shift) i tastaturom (strelice, PgUp/PgDn, Home/End, Shift za raspon, Ctrl+A), dvoklik ili Enter pušta (`PlayTrack`; iz plejliste sa njenim Id-jem), Delete uklanja, prevlačenje izabranih menja mesto (isto Alt+gore i dole za jedno mesto), traka za pomeranje, točkić. Lista ništa ne menja sama: javlja događaje (`ItemActivated`, `DeleteRequested`, `MoveRequested`, `ContextMenuRequested`), a prozor ih pretvara u komande plejeru. Izbor se pamti po `TrackId` (`ListSelection`), pa preživi izmene liste; kad se izabrane pesme uklone, bira se red na mestu kursora, da uzastopno brisanje radi. Geometrija (prvi red, red ispod tačke, mesto umetanja, klizač) je u čistoj klasi `ListViewport`, raspored prozora u `PlaylistWindowLayout` (minimum 275×148, podrazumevano 275×232; lista upija promenu visine, queue ima stalnu), a kartice u `TabStripLayout`.
- Tasteri u prozoru plejliste: Q dodaje izabrane u queue, Shift+Q ih stavlja na početak ("pusti sledeće"), Ctrl+Tab i Ctrl+Shift+Tab menjaju karticu, Alt+E zatvara. Z, X, C, V, B i strelice levo i desno rade kao u glavnom prozoru (`TransportKeys`, deli ih oba prozora).
- Glavni prozor: dugme "PL" (242,58; `MainWindowPart.Playlist`, `SkinToggle.Playlist`) i Alt+E otvaraju i zatvaraju prozor plejliste; prvi put se otvara ispod glavnog. Zatvaranje prozora plejliste ga samo sakriva. Dugme "Dodaj…" (u oba prozora, `TrackAdder`) dodaje u plejlistu čija je kartica izabrana.
- Skin (`ISkin`): `List` (`ListStyle`: boje kao u `pledit.txt` plus kursor, marker umetanja i poruku u praznoj listi), `DrawWindowFrame`, `DrawWindowTitleBar`, `DrawTextButton`, `DrawTab`, `DrawListFrame`, `DrawScrollBar`, `MeasureListText`, `DrawListText`. Skin je vlasnik fontova; lista samo traži tekst.
- M3U (`PlaylistFiles`): "Učitaj iz M3U…" pravi novu plejlistu (novi `PlaylistId`) iz svakog izabranog fajla i prijavljuje preskočene redove; "Sačuvaj kao M3U…" upisuje izabranu plejlistu. Plejlista u programu nije vezana za fajl (`SetPlaylists` se ne koristi sa putanjama); od koraka 20 program pesme plejlisti čuva u svom folderu (`playlists`).
- Odluke: prozor je običan prozor u vlasništvu glavnog (kreće se i minimizuje sa njim), ali nije zalepljen za njega (pamćenje položaja i veličine je korak 29). Sortiranje, pretraga i filter ostaju za korak 31. Poslednju plejlistu je nemoguće ukloniti iz menija (glavni prozor i "Dodaj…" traže bar jednu). Prevlačenje fajlova iz Explorera je korak 27.
- Testovi: komande kontrolera (uklanjanje, premeštanje, redosled uz `AddTracks`, queue, plejliste, nepoznata plejlista, neispravni argumenti), `RemoveRange` i `MoveRange`, izbor (`ListSelection`), `ListViewport`, raspored i pogodak prozora, kartice, tekst reda i zbirni red, crtanje novih delova skina u sliku (i PL dugme u glavnom prozoru).
- Ručno proveriti: otvaranje i zatvaranje prozora (PL dugme, Alt+E), prevlačenje izabranih pesama i Alt+strelice, desni klik meniji, rad sa više plejlisti i redosled kartica, uvećanje (Ctrl+D) i promenu veličine prozora plejliste, učitavanje i čuvanje M3U, izgled na 100 % i 150 % DPI, lista od više hiljada pesama.

**Implementacija do sada (korak 18, dopuna posle probe):**
- Queue i plan: `PlannedTrack` (Id pesme, Id plejliste, krediti posle tog izbora) je `TrackSelectionState.Planned` (ne čuva se u sesiji). Kad queue dobije prvu pesmu, kontroler pamti sledeći automatski izbor: onaj već učitan unapred (`StartRequest.Plan`, isti kao `TrackSelection.Plan`), a ako ga nema, `NextTrackSelector.Plan` ga izračuna (isti izbor kao da queue-a nema). Posle queue-a i istorije unapred, `SelectNext` pušta planiranu pesmu ako je još neodsvirana u svojoj plejlisti (sidro i krediti kao da je tada izabrana); inače bira normalno. Plan se zaboravlja posle ručnog izbora, promene Shuffle/Repeat, reseta, skoka i postavljanja tranzicije, "Clear all", i kad pesma ili plejlista nestane (`Reconcile`). Bez shuffle-a je redosled bio tačan i ranije; plan ispravlja shuffle, gde se posle queue-a birala nova nasumična pesma.
- Metapodaci (deo koraka 21 urađen ranije): `TrackMetadata` i `ITrackMetadataReader` (Core, `VuknamP.Core.Metadata`); `TagLibMetadataReader` (Sources: naslov, izvođač ili izvođač albuma, trajanje iz zaglavlja); `TrackMetadataLoader` (Sources) čita dodate lokalne pesme u pozadini, jednu po jednu, i šalje izmene u grupama do 100 (`IPlayer.UpdateTracks`). Pesme se odmah pojave sa imenom fajla, a naslov i trajanje stignu kasnije; ista pesma se ne čita dvaput dok čeka. `UpdateTracks` menja pesme u plejlistama i queue-u (`UniqueTrackList.UpdateRange`) i ne dira izbor ni pripremljenu pesmu; prikaz trenutne pesme uzima najnovije podatke iz plejliste ili queue-a.
- Uvoz putanja: `PathTrackImporter` (Sources) za prevučene fajlove i foldere i za dijalog "Add": podržani fajlovi i folderi (bez podfoldera), prirodan redosled, nepodržano se preskače, nečitljiv folder se prijavljuje. U koraku 21 zamenjen sa `ITrackImporter` lancem (vidi korak 21 u odeljku 6). `TrackAdder` (UI) dodaje u plejlistu (na mesto prevlačenja: `AddTracks` pa `MoveTracks`), u queue, ili dodaje i pušta (glavni prozor), i šalje pesme na čitanje metapodataka.
- Prozor plejliste: dugmad sa simbolima (`SkinGlyph`: +, −, u queue, meni, × za pražnjenje queue-a; `ISkin.DrawGlyphButton`, umesto `DrawTextButton`) i tooltip sa nazivom i prečicom; kartice se prevlače mišem (`PlaylistTabStrip.MoveRequested` → `MovePlaylist`; `TabStripLayout.DropIndexAt`, `GetDropMarkerX`); pozadina trake kartica se crta (`ISkin.DrawWindowBackground`; ranije je ostajala bela). Queue je opcion (`ShowQueueSetting`, `UiSettings.All` u katalogu; `PlaylistWindowLayout.Compute(size, showQueue)`, bez queue-a lista ide do dugmadi). Meni plejliste ima i "Remove from queue" za izabrane pesme i "Keyboard shortcuts…".
- Vreme plejliste kao u Winampu (`PlaylistSummary.FormatProgress`): `HH:MM:SS/HH:MM:SS`, proteklo je zbir trajanja pesama pre trenutne i položaj u njoj (samo kad trenutna pesma pripada prikazanoj plejlisti); nepoznato trajanje se računa kao 0 (ranije "+" na kraju, što je zbunjivalo). Osvežava se tajmerom (250 ms), a crta kad se tekst promeni.
- Lepljenje prozora (`VuknamP.UI.Windows`): `WindowSnap.Snap` (ivice drugih prozora spolja i poravnate, ivice radne površine iznutra, na 10 px; preko `WM_MOVING`), `GetDockSide` (prozori se dodiruju) i `Reattach` (zalepljen prozor prati glavni pri pomeranju i pri Ctrl+D; pomak duž ivice se menja srazmerno). Razdvojeni prozori se ponovo lepe kad se prinesu jedan drugom.
- Prečice: `ShortcutCatalog` (UI, `VuknamP.UI.Shortcuts`) je jedini spisak tastera i radnji mišem (naziv, objašnjenje, gde radi); prozori iz njega biraju radnju (`Find`), meniji prikazuju taster (`GetKeyText`), a dijalog "Keyboard shortcuts" (F1 i meni) pravi spisak po prozorima. Zajedničke radnje plejera su u `PlayerShortcuts` (ranije `TransportKeys`). Prozor plejliste šalje glavnom radnje koje ne obrađuje sam (npr. Ctrl+D). Od koraka 19 spisak prečica je i posebna strana dijaloga podešavanja (`ShortcutList` pravi spisak za oba mesta).
- Glavni prozor: minimizuj je odmah pored X (254,3); meni na engleskom (Add files or folder…, Clear all, Playlist editor, Double size, Keyboard shortcuts…, Exit); prevučeni fajlovi se puštaju odmah; kratka obaveštenja u natpisu (`ShowNotice`, 2,5 s).
- Testovi: plan posle queue-a (bez shuffle-a, uz shuffle sa učitanom i bez učitane sledeće pesme, ručni izbor), `UpdateTracks`, `UpdateRange`, `PathTrackImporter`, metapodaci (TagLib na WAV-u, loader sa lažnim čitačem: grupe, bez dupliranja), `WindowSnap`, `ShortcutCatalog`, raspored sa i bez queue-a, prevlačenje kartica, vreme plejliste, simboli dugmadi, minimizuj pored X.
- Druga proba (isto posle koraka 18): nova plejlista odmah traži ime (Cancel je ne pravi); klik na praznu plejlistu prikazuje praznu listu (ranije je ostajao prikaz prethodne, jer `ShowNewList` nije crtao ponovo kad je nova lista prazna); uklanjanje plejliste je bez pitanja (fajlovi na disku se ne diraju). Pesma koja počne (bilo kako izabrana) postaje prvi vidljiv red u listi (`TrackListView.ScrollToTop`), i kad se prikaže kartica u kojoj je. Opisi dugmadi (`HoverToolTip`, tekstovi u `WindowToolTips` sa prečicom iz kataloga) pojavljuju se posle 0,4 s zadržavanja miša, u oba prozora i na karticama. Lepljenje: poravnanje ivica važi samo kad je prozor iznad ili ispod drugog (ne kad leži preko njega), a prozor koji je bio zalepljen kad je vučenje počelo (`WM_ENTERSIZEMOVE`) se odvaja bez otpora; magnet za glavni prozor se vraća čim se razmak (`WindowSnap.Gap`) poveća preko 10 px. Glavni prozor i dalje vuče zalepljen prozor sa sobom (kao Winamp); razdvajaju se vučenjem prozora plejliste.
- Ručno proveriti: queue uz shuffle (posle queue-a ide pesma koja je bila na redu), prevlačenje fajlova i foldera u oba prozora i na karticu, lepljenje i odvajanje prozora, Ctrl+D sa zalepljenim prozorom (ispod i desno), prevlačenje kartica, vreme plejliste dok svira, prikaz i skrivanje queue-a, F1, učitavanje naslova i trajanja za veliki folder.

**Implementacija do sada (korak 19, dijalog podešavanja):**
- `PreferencesForm` (`VuknamP.UI.Preferences`; naziv "Preferences" kao u Winampu): otvara se sa Ctrl+P (`ShortcutAction.ShowPreferences`, radi u oba prozora) i stavkom "Preferences…" u meniju glavnog prozora i meniju plejliste. Levo su strane (`PreferencesPages.Create(catalog)`: po jedna za svaku grupu iz kataloga, redosledom grupa, pa "Keyboard shortcuts"), desno podešavanja izabrane strane: naziv, kontrola, opis sa podrazumevanom vrednošću ("Default: 5 s.") i crvena poruka o grešci kad je ima. Dole su Defaults (vraća podrazumevane vrednosti strane u dijalogu, bez primene), OK, Cancel i Apply. Novo podešavanje ili nova grupa se pojavi samo; nova posebna strana se dodaje u `PreferencesPages` i `PreferencesForm`.
- Izmene čuva `SettingsEditSession` (čista klasa, bez WinForms-a): vrednost svakog podešavanja u dijalogu. `Apply` šalje samo izmenjene vrednosti, zajedno (sve ili ništa; neuspeh ostavlja izmene, a dijalog prelazi na stranu prve greške). `IsEnabled` računa iz vrednosti u dijalogu, pa dužina crossfade-a postane aktivna čim se izabere Crossfade, pre primene. `Sync` prenosi promene napravljene spolja (npr. "Show queue" iz menija plejliste) samo za podešavanja koja korisnik u dijalogu nije menjao. Izmenjeno a neprimenjeno podešavanje i njegova strana su podebljani; Apply je aktivno samo kad ima izmena.
- Odluke: dijalog nije modalan (plejer i prečice rade dok je otvoren) i postoji jedan; zatvaranje (Cancel, Esc, krstić) odbacuje izmene i samo ga sakriva, pa se ponovo otvara na istoj strani. Prvi put se centrira iznad glavnog prozora; pamćenje položaja je korak 29. Primena ide tek na OK ili Apply (ne pri svakoj promeni), jer to već predviđa `IsEnabled` sa neprimenjenim vrednostima, a Cancel tako ima smisla. Promena i dalje važi odmah, bez restarta. Dijalog koristi standardne Windows kontrole (kao Preferences u Winampu), ne skin.
- Editori (`ISettingEditor`, `SettingEditors.Create` po `SettingValueKind`; nova vrsta je jedan unos u rečniku, a vrsta bez editora se prikazuje samo za čitanje, `ReadOnlySettingEditor`): `BooleanSettingEditor` (polje za potvrdu sa nazivom), `IntegerSettingEditor` (polje sa strelicama, opseg, korak, jedinica), `DurationSettingEditor` (ceo broj jedinica: `DurationUnit.Choose` bira najveću jedinicu u kojoj su granice, korak i podrazumevana vrednost celi brojevi, pa je tranzicija u minutima 1–1440, a crossfade, korak premotavanja i interval čuvanja u sekundama; od 60 min desno piše i čitljivo, npr. "min (1 h 30 min)"), `ChoiceSettingEditor` (padajući spisak ponuđenih vrednosti). Brojčani editor pamti tačnu vrednost, pa vrednost koja nije ceo broj jedinica (ručno upisana u fajl) ostaje ista dok je korisnik ne promeni. `Commit` prihvata otkucan a nepotvrđen broj (Enter odmah posle kucanja) pre primene.
- Tekst vrednosti: `SettingValueText` (On/Off, broj sa jedinicom, trajanje, naziv izbora) i `DurationText` ("1 h 30 min", "45 s", "1.5 s"; delovi jednaki nuli se izostavljaju).
- Kolone spiska prečica prate širinu spiska (i u F1 dijalogu), a presečen tekst se vidi u opisu koji iskače.
- Ispravka posle probe: prelazak sa strane prečica na drugu stranu je rušio program (`ArgumentOutOfRangeException` u `ShortcutList.FitColumns`). Spisak koji se zatvara prvo izgubi kolone, pa tek onda javi promenu veličine; uklapanje kolona tada ne radi ništa. Isti izuzeci su usporavali promenu strane (oko 7 s u testu). Test menja strane na prikazanom prozoru, a izuzetak iz obrade poruka ga obara (`UnhandledExceptionMode.ThrowException` za nit testa).
- Mere dijaloga su u pikselima na 96 DPI i preračunavaju se za DPI ekrana; kontrole koje se prave pri promeni strane se skaliraju posebno.
- Testovi: sesija izmena (primena samo izmenjenog u jednom obaveštenju, neispravna vrednost, `IsEnabled` sa neprimenjenim vrednostima, Defaults, odbacivanje, usklađivanje sa promenama spolja, podešavanje van kataloga), izbor jedinice i tekst trajanja, tekst vrednosti, editori (svako podešavanje iz kataloga dobija pravi editor, opseg i jedinica, dojava promene, tačna vrednost, `Commit`, nepoznata vrsta), strane i Ctrl+P, i gradnja svake strane prozora na STA niti (uz promenljivu `VUKNAMP_SNAPSHOTS` test snima strane u PNG za pregled izgleda).
- Ručno proveriti: otvaranje (Ctrl+P iz oba prozora, meniji), OK/Cancel/Apply/Defaults, gašenje dužine crossfade-a uz Gapless pre primene, "Show queue" iz menija plejliste dok je dijalog otvoren, kucanje broja pa Enter, izgled na 150 % DPI i pri promeni veličine prozora.

**Implementacija do sada (korak 20, vraćanje i čuvanje sesije):**
- Detalji su u odeljku 2 ("Zapamćeno stanje", Implementacija). Ukratko: `SessionSnapshot` (plejliste i stanje iz istog trenutka), `ISessionSnapshotStore` i `SessionSnapshotStore` (`session.json` plus M3U fajlovi plejlisti u `playlists`), `SessionPlaylistStore` (piše samo izmenjene plejliste, briše samo svoje fajlove uklonjenih plejlisti, čita i rezervnu kopiju), `PlayerController.GetSessionSnapshot()`, `PlayerStartup.FromSession`, `PeriodicSessionSaver` nad celim snimkom, čuvanje pri gašenju Windowsa i pri izlasku.
- Odluke: pesme plejlisti se čuvaju u M3U (kako je i planirano u odeljku 2), u folderu programa, a ne u korisnikovim M3U fajlovima, koje program nikad ne menja ni ne briše. Uklanjanje plejliste u programu briše njen fajl iz tog foldera (posle upisa stanja). Plejlista čiji fajl nedostaje se izostavlja (log), a program kreće sa ostalima ili sa jednom praznom.
- Testovi: store plejlisti (upis i čitanje po redu sa naslovima i trajanjem, nov fajl po Id-ju, fajl iz sesije, bez ponovnog upisa nepromenjene plejliste i posle učitavanja, preimenovanje, brisanje fajla i `.bak` uklonjene plejliste, korisnikov fajl se ne briše, nedostajući fajl, rezervna kopija, neprepoznati redovi, ime bez `#PLAYLIST`, isti fajl dvaput); ceo store (prazno, čuvanje pa novo pokretanje sa plejlistama, queue-om, istorijom, ciklusima, tranzicijom i dugmadima, uklonjena i izmenjena plejlista, obrisan fajl plejliste, periodično čuvanje pa pad); kontroler (`GetSessionSnapshot`), `PlayerStartup.FromSession`, saver (promena samo plejlisti se čuva). Program je pokrenut i uredno zatvoren dvaput: prvi put nastaju `session.json` i fajl plejliste, drugi put se vraća ista plejlista.
- Dopuna posle probe: glasnoća, balans i otvoren prozor plejliste se pamte, a traka pozicije posle pokretanja pokazuje zapamćenu poziciju i može da premotava (provereno u programu: posle ponovnog pokretanja PL je otvoren, glasnoća je 80 % kako je ostavljena, klizač stoji na 38 s).
- Ručno proveriti: dodavanje pesama i plejlisti, Shuffle/Repeat, queue i pozicija u pesmi, glasnoća, balans, PL, pa izlaz i ponovno pokretanje (sve se vraća, Play nastavlja od pozicije); gašenje procesa iz Task Managera posle 30 s (vraća se poslednji periodični upis); uklanjanje plejliste (fajl nestaje iz `playlists`); odjava iz Windowsa dok svira.

**Implementacija do sada (korak 21, `ITrackImporter` i metapodaci pri vraćanju sesije):**
- `ITrackImporter` (Core, `VuknamP.Core.Importing`): `CanImport(source)` (samo po obliku teksta, bez diska i mreže) i `ImportAsync(source)` → `TrackImportResult` (pesme po redosledu izvora i `TrackImportIssue`: izvor i `TrackImportProblem` `NotFound`, `Unreadable`, `Unsupported`). Očekivani neuspesi su u rezultatu, ne izuzeci; izuzetak je samo prekid i neispravan argument. Ekstenzija `ImportAsync(sources)` uvozi više izvora redom: prazni i tačno ponovljeni izvori se preskaču (poređenje je tačno, jer kod URL-a velika slova mogu da znače drugi video), a ista pesma iz dva izvora (isti `TrackId`) ostaje jednom, na prvom mestu.
- Sources (`VuknamP.Sources.Importing`): `LocalPathTrackImporter` (puna lokalna ili UNC putanja; fajl podržanog formata je pesma, nepodržan je `Unsupported`, folder po pravilu foldera preko `FolderTrackImporter`, nečitljiv folder je `Unreadable`, nepostojeća putanja `NotFound`; disk se čita u pozadini) i `TrackImporterChain` (prvi uvoznik koji zna za izvor; nepoznat izvor je `Unsupported`). YouTube (korak 23) je nov član lanca u `Program`-u. `PathTrackImporter` i `PathImportResult` su uklonjeni; redosled prevučenih putanja kao u Exploreru daje `NaturalFileNameComparer.OrderPaths`.
- UI: `Program` pravi lanac (`[LocalPathTrackImporter]`) i daje ga `MainForm`-u, pa `TrackAdder` i `TrackPicker` rade samo sa `ITrackImporter`. Poruka korisniku je ista kao ranije: samo za nečitljiv folder i kad nema nijedne pesme; nepodržani i nestali fajlovi se preskaču bez poruke.
- Metapodaci pri vraćanju sesije: `PlayerStartup.GetKnownTracks()` daje pesme iz plejlisti (po redosledu tranzicije) i pesme iz queue-a kojih nema ni u jednoj plejlisti, svaku jednom; verzija iz plejliste ima prednost (nosi `#EXTINF`, a sesija pamti samo lokaciju), a poslednja puštena pesma je prva, da se njen naslov prvi pojavi. `TrackMetadataLoader.EnqueueMissing` od njih čita samo one bez poznatog trajanja (`IsMissing`): M3U plejlista programa čuva trajanje za svaku pročitanu pesmu, i bez tagova, pa nepoznato trajanje znači da pesma nikad nije pročitana. Pročitani podaci idu kontroleru (`UpdateTracks`), a `SessionPlaylistStore` zatim ponovo upisuje izmenjenu plejlistu, pa se pesma sledeći put ne čita.
- Odluke: poseban keš metapodataka se ne pravi; ulogu keša ima `#EXTINF` u M3U plejlistama programa (trajanje, naslov, izvođač), a pri pokretanju se ne čitaju svi fajlovi, da 10.000 pesama ne opterećuje disk slabog računara. Posledica: tagovi izmenjeni u drugom programu se ne osvežavaju sami (ponovo dodata pesma ili "Load from M3U" ih čita); editovanje tagova je van opsega. Istorija se ne osvežava metapodacima (prikaz trenutne pesme ih uzima iz plejliste ili queue-a), pa poslednja puštena pesma koja više nije ni u jednoj plejlisti ni u queue-u posle pokretanja pokazuje ime fajla.
- Testovi: ekstenzija uvoza više izvora (redosled, spajanje problema, preskakanje praznih i ponovljenih, ista pesma jednom, prekid), lanac (prvi koji zna, nepoznat izvor), `LocalPathTrackImporter` (`CanImport`, podržan, nepodržan i nepostojeći fajl, folder, URL, ceo put prevučenih fajlova i foldera kroz lanac), `OrderPaths`, `EnqueueMissing`, `GetKnownTracks`.
- Ručno proveriti: dodavanje fajlova i foldera dijalogom i prevlačenjem (redosled, poruke), zatvaranje programa odmah posle dodavanja velikog foldera pa ponovno pokretanje (naslovi i trajanja stižu sami, a sledeće pokretanje ih ne čita ponovo).

**Implementacija do sada (korak 22, yt-dlp: alati, procesi, greške):**
- Detalji su u odeljku 7 (Implementacija). Ukratko: `ProcessRunner` (pravo pokretanje, gašenje celog stabla), `ProcessGate` (najviše 2 procesa, isključivo ažuriranje), `ExternalToolManager` (preuzimanje uz SHA-256, raspakivanje, provera verzije), `YtDlpRunner` (zajednički argumenti i okruženje, ponavljanje, ažuriranje dnevno i posle greške), `YtDlpErrorClassifier`.
- Odluke: sve je u Sources (`VuknamP.Sources.Processes`, `Tools`, `YtDlp`); `Program` još ništa od toga ne pravi, jer prvi korisnik je YouTube uvoz i resolver (korak 23), koji ih povezuje. Podešavanja YouTube-a (veličina keša, link plejliste) takođe dolaze u koraku 23; ovaj korak nema podešavanja (vrednosti su konstante u `YtDlpOptions` i `ExternalTools`). Preuzima se uvek poslednje izdanje (yt-dlp mora biti svež zbog YouTube-a), a ne zakucana verzija; zaštita je obavezna provera sume iz istog izdanja i najmanja verzija. Na ARM računarima x64 izdanja rade kroz emulaciju. Napredak preuzimanja (oko 65 MB pri prvom korišćenju) se ne javlja; poruka korisniku je korak 23–24.
- Testovi: pravi procesi preko `cmd.exe` (izlazni kod i oba toka, okruženje i radni folder, veliki izlaz na oba toka, istek vremena gasi stablo i čuva izlaz, prekid, nepostojeći program); kapija (granica, isključiv ulaz čeka i blokira nove, prekid vraća mesta); verzije; fajlovi suma (sha256sum, `*`, Get-FileHash lista i tabela, slično ime); menadžer sa lažnim preuzimanjem i lažnim procesima ("program" je tekst koji se ispisuje kao verzija: preuzimanje i provera, ZIP sa UTF-16 sumom, postojeća verzija, starija, neispravna, pogrešna suma, suma koje nema, mrežna greška pa ponovni pokušaj, prestara preuzeta, arhiva bez programa, deljenje i prekid jednog čekaoca, jedna provera verzije do `Invalidate`); klasifikator na pravim porukama yt-dlp-a; runner (argumenti i okruženje, ažuriranje i ponovni pokušaj, neuspelo ažuriranje, period između ažuriranja zbog greške, prolazne greške i pauza, trajne greške bez ponavljanja, alat nedostupan, redovno ažuriranje jednom dnevno i posle neuspeha za 1 h, izlazni kod 100, najviše 2 procesa, ažuriranje čeka procese, oznaka vremena). `RealToolsTests` uz `VUKNAMP_NETWORK_TESTS=1` zaista preuzima oba alata sa GitHub-a, proverava sume i verzije i radi `-U` (pokrenut jednom, prošao za 42 s).
- Ručno proveriti: prvo korišćenje bez interneta (`ToolUnavailable`), antivirus koji blokira `yt-dlp.exe`, rad iz foldera bez prava upisa (prenosivi režim na zaštićenom disku).

**Implementacija do sada (korak 23, YouTube uvoz, resolver i keš):**
- Detalji su u odeljku 7 (Implementacija koraka 23). Ukratko: `YouTubeTrackImporter` (video ili plejlista, metapodaci odmah), `YouTubeMediaResolver` (skidanje u keš, deljenje i prekid, poruka "nisi bot"), `YouTubeAudioCache` (najduže nekorišćene po vremenu izmene fajla), podešavanja `youtube.cacheSize` i `youtube.playlistLink`, "Add URL…" (Ctrl+L) i prevlačenje linkova, `IMediaResolver.PreparationLeadTime` (kontroler sledeću pesmu priprema ranije).
- Odluke: pesma se pušta tek kad je cela skinuta (nema striminga), pa seek uvek radi; na sporoj vezi prva pesma kreće posle skidanja (sledeće se skidaju 60 s ranije). Link videa iz plejliste podrazumevano dodaje celu plejlistu, a link same plejliste uvek celu (nema "jedne pesme" bez videa). Za običan video izvođač ostaje prazan, a naslov ceo (YouTube naslovi su često već "Izvođač - Pesma", a M3U ih pri čitanju ionako deli na prvom " - "). Metapodaci YouTube pesama se ne čitaju kasnije (`TrackMetadataLoader` čita samo lokalne), jer stižu pri uvozu. Prekid skidanja koje niko ne čeka sprečava da brzo preskakanje pokrene desetine skidanja.
- Testovi: link (video, plejlista, oba, bez šeme, nije YouTube), čitanje JSON-a (video, YouTube Music, plejlista sa preskočenim stavkama, neispravan JSON), uvoznik sa lažnim yt-dlp-om (argumenti i rokovi, podešavanje linka, greške kao problemi, prekid, lanac sa lokalnim), keš (imena, brisanje najduže nekorišćenih, zaštita, otvoren fajl, `Touch`, ostaci, nepostojeći folder), resolver (keš bez skidanja, argumenti, `%` u putanji, deljenje, prekid kad niko ne čeka i kad čeka još neko, novo skidanje posle prekida, greške, fajl koji ne postoji, "nisi bot" jednom u periodu, čišćenje posle skidanja i zaštita poslednjih, `PreparationLeadTime` lanca), kontroler (ranija priprema uz resolver kome treba vreme), poruke i prevučeni linkovi. Katalozi testova dijaloga podešavanja sadrže i YouTube podešavanja. `RealToolsTests` (uz `VUKNAMP_NETWORK_TESTS=1`) sada i uvozi i skida pravi kratak video i otvara ga preko Media Foundation (prošao za 1 min 49 s, sa preuzimanjem alata).
- Ispravka nađena testom: čišćenje keša je posle brisanja čitalo dužinu obrisanog fajla (`FileInfo.Length` tada baca izuzetak), pa bi prvo brisanje oborilo čišćenje.
- Ručno proveriti: "Add URL…" sa videom, plejlistom i miksom, prevlačenje linka iz pregledača u oba prozora, puštanje YouTube pesama zaredom (sledeća se skida dok trenutna svira), granicu keša (smanjiti na 100 MB), rad bez interneta (preskakanje, posle 5 neuspeha pauza), poruku "nisi bot" ako se pojavi.

## 7. YouTube preko yt-dlp

- **Tool manager** obezbeđuje `yt-dlp.exe` i Deno u `%LOCALAPPDATA%\VuknamP\tools`, sa proverom verzije.
- **Ažuriranje:** `yt-dlp -U` u pozadini najviše jednom dnevno, i odmah posle greške tipa 403 ili extractor error, uz jedan ponovni pokušaj.
- **Pokretanje procesa:** `ProcessStartInfo.ArgumentList`, UTF-8, asinhrono čitanje i stdout i stderr, timeout preko `CancellationToken` i `Kill(entireProcessTree: true)`. Process runner je iza interfejsa, zbog testova.
- **Izlaz:** JSON (`-J`), `--flat-playlist` za brzo nabrajanje plejlisti.
- **Keš na disku umesto striminga:** audio se skida sa `-f "bestaudio[ext=m4a]"` u `%LOCALAPPDATA%\VuknamP\cache`. Podrazumevana veličina 500 MB (podesivo). Kad se napuni, brišu se pesme koje najduže nisu puštane. Keš je na disku, ne u RAM-u.
- Sledeća YouTube pesma se skida dok trenutna svira.
- Najviše 1–2 yt-dlp procesa istovremeno. Isti video se ne skida dvaput.
- **Greške:** trajne (uklonjen, privatan, blokiran u regionu) označavaju pesmu kao nedostupnu; prolazne (mreža) dobijaju 1–2 ponovna pokušaja; "sign in to confirm you're not a bot" daje poruku korisniku.
- **Implementacija** (korak 22; `VuknamP.Sources.Processes`, `Tools`, `YtDlp`):
  - `IProcessRunner` i `ProcessRunner`: `ProcessRunRequest` (program, argumenti preko `ArgumentList`, `Timeout`, promenljive okruženja, radni folder), `ProcessRunResult` (izlazni kod, stdout, stderr, `TimedOut`). UTF-8, oba toka se čitaju uporedo, ulaz se odmah zatvara, bez prozora. Istek vremena gasi celo stablo procesa i nije izuzetak (vraća izlaz do tog trenutka); prekid pozivaoca gasi proces i baca `OperationCanceledException`; program koji ne može da se pokrene baca `ProcessStartException`.
  - `ProcessGate`: najviše N procesa istovremeno (zajednički ulaz) i isključiv ulaz za ažuriranje (uzima sva mesta, čeka da procesi završe; red čekanja je po dolasku).
  - `ExternalToolManager` i `ExternalTools` (`YtDlp`, `Deno`): alat se preuzima tek kad zatreba (korisnik bez YouTube-a ništa ne preuzima), poslednje izdanje sa GitHub-a (`releases/latest/download`, x64), uz obaveznu proveru SHA-256 iz fajla kontrolnih suma istog izdanja (`ChecksumFile`: format `sha256sum` kod yt-dlp-a i PowerShell `Get-FileHash` kod Deno-a, i UTF-16), Deno se raspakuje iz ZIP-a. Preuzimanje ide u `tools\download`, a program se tek posle provere premešta pod pravo ime. Verzija (`--version`, `ToolVersionParser`) mora biti bar najmanja (yt-dlp 2025.11.12, prvi sa Deno-om; Deno 2.0); starija ili neispravna se preuzima ponovo. Provera verzije je jednom po pokretanju programa (`Invalidate` posle ažuriranja). Istovremeni zahtevi dele jednu pripremu; neuspeh (`ToolInstallException`) se ne pamti. `HttpFileDownloader`: samo HTTPS, `.part` pa preimenovanje, najviše 512 MB i 15 min, opšti User-Agent "VuknamP".
  - `YtDlpRunner.RunAsync(argumenti, timeout)` vraća stdout. Uvek dodaje `--ignore-config` (korisnikova konfiguracija ne menja izlaz), `--cache-dir tools\yt-dlp-cache` i `--js-runtimes deno:<putanja>`, a okruženje `PYTHONUTF8=1`, `PYTHONIOENCODING=utf-8`, `DENO_DIR=tools\deno-cache`, `DENO_NO_UPDATE_CHECK=1`; radni folder je folder alata. Tako ni yt-dlp ni Deno ne pišu po profilu korisnika (prenosivi režim). `YtDlpOptions`: 2 procesa istovremeno (1–2), 2 ponavljanja prolazne greške (pauza 2 s, pa 4 s), redovno ažuriranje jednom dnevno, posle neuspelog redovnog ažuriranja sledeći pokušaj za 1 h, ažuriranje zbog greške najviše jednom u 15 min, `-U` najduže 3 min.
  - Ažuriranje (`yt-dlp -U`, isključivo, izlazni kod 0 ili 100 je uspeh): redovno u pozadini kad je poslednje starije od dana (`YtDlpUpdateStamp`: fajl `tools\yt-dlp.updated`, a bez njega vreme izmene `yt-dlp.exe`, pa upravo preuzet program se ne ažurira odmah), i odmah posle greške `Outdated`, uz jedan ponovni pokušaj. Ako je neko drugi ažurirao dok je pokretanje radilo, samo se ponavlja.
  - Greške (`YtDlpErrorClassifier`, `YtDlpException.Kind`): gledaju se redovi "ERROR:" (upozorenja ne), redosled provere `BotCheck` → ograničenje zahteva ("try again later", 429: `Transient`) → `Unavailable` (uklonjen, privatan, region, godine, članovi kanala, neispravan link, 404) → `Outdated` (403, extractor/"report this issue", nsig, "Requested format is not available") → `Transient` (mreža, 5xx, isteklo vreme) → `Unknown`. `ToolUnavailable`: alat nije mogao da se preuzme ili pokrene. Ponavljaju se samo `Transient` (i `Outdated` jednom posle ažuriranja); ostalo odmah ide pozivaocu, koji u koraku 23 odlučuje (nedostupna pesma, poruka "nisi bot").

- **Implementacija** (korak 23; `VuknamP.Sources.YouTube`, `VuknamP.Sources.Settings`):
  - `YouTubeLink`: video (preko `YouTubeLocation.TryParse`), plejlista (`list=`, id od slova, cifara, `-` i `_`) ili oba; host mora biti YouTube-ov (`YouTubeLocation.IsYouTubeHost`).
  - `YouTubeTrackImporter` (`ITrackImporter`, član lanca u `Program`-u): video `-J --no-playlist <watch URL>` (do 2 min), plejlista `-J --flat-playlist <link kako je zadat>` (do 5 min; tako rade i miksevi `list=RD...`). Koji od ta dva određuje `youtube.playlistLink` kad link ima oba. `YtDlpTrackReader` čita JSON: VideoId, naslov, trajanje (zaokruženo na sekundu); uz YouTube Music podatke (`artist` ili `creator` i `track`) izvođač i ime pesme, inače ceo naslov videa, bez izvođača. Preskaču se "[Private video]", "[Deleted video]", "[Unavailable video]", prenosi uživo i najavljeni prenosi i neispravni Id-jevi. Greške su problemi uvoza: `Unavailable` -> `NotFound`, `BotCheck` -> `SignInRequired` (nov), ostalo -> `Unavailable` (nov: mreža, alat); neispravan JSON -> `Unreadable`. `TrackImportIssue` je dobio `Detail` (poruka yt-dlp-a).
  - `YouTubeMediaResolver` (`IMediaResolver`): pesma iz keša odmah; inače `-f bestaudio[ext=m4a] --no-playlist --no-progress --no-mtime -o <putanja u kešu> -- <watch URL>` (do 15 min; `%` u putanji se udvaja). Isti video se skida jednom: zahtevi dele skidanje, a kad ga više niko ne čeka (preskočena pesma, otkazana priprema) proces se gasi; novo skidanje istog videa čeka da se prekinuto ugasi (isti `.part`). Greške: `Unavailable` -> `MediaOpenError.NotFound`, ostalo -> `Unavailable` (kontroler preskače pesmu). `BotCheck` diže `SignInRequired` najviše jednom u 10 min, a `MainForm.ShowSignInRequired` prikazuje poruku. `PreparationLeadTime` je 60 s, pa se sledeća YouTube pesma skida dok trenutna svira (lokalne pesme se zato takođe pripremaju 60 s ranije; trošak je samo bafer deck-a nešto duže).
  - `YouTubeAudioCache` (`IAppPaths.CacheDirectory`): fajl `yt-<VideoId heksadecimalno>.m4a` (VideoId razlikuje velika slova, Windows ne). Vreme izmene fajla je vreme poslednjeg korišćenja (dira se pri svakom puštanju; bez indeksa). Čišćenje (`Trim`) briše najduže nekorišćene dok keš ne bude ispod granice, i ostatke skidanja (`yt-*` koji nisu `.m4a`) starije od 1 h; ne briše zaštićene (poslednje 4 pripremljene pesme i skidanja u toku) ni otvorene fajlove. Radi posle svakog skidanja, pri pokretanju i kad se granica promeni. Ostali fajlovi u folderu se ne diraju.
  - Podešavanja (grupa "YouTube", `YouTubeSettings.All` u katalogu): `youtube.cacheSize` (100-20.000 MB, korak 100, podrazumevano 500) i `youtube.playlistLink` (`WholePlaylist` ili `VideoOnly`, podrazumevano cela plejlista). Ekstenzije `GetYouTubeCacheLimit` (bajtovi) i `GetYouTubePlaylistLinkMode`.
  - UI: "Add URL…" (`ShortcutAction.AddUrl`, Ctrl+L) u oba menija, `TrackPicker.AskUrl` (link iz clipboard-a unapred), `DroppedFiles` prihvata i tekst sa http(s) linkovima kad nema fajlova. Dok se link čita, glavni prozor kratko piše "Loading from YouTube…". Poruke (`ImportIssueText`): nečitljiv folder, nedostupan video ili plejlista (sa porukom yt-dlp-a), YouTube nedostupan, "nisi bot"; nestali i nepodržani lokalni fajlovi i nepodržani linkovi i dalje bez poruke (osim "No supported audio files or links were found." kad nema nijedne pesme).
  - Seek YouTube pesme radi odmah, jer se pesma pušta tek kad je cela u kešu (traka nikad nije neaktivna).

## 8. Konvencije
- Identifikatori, nazivi klasa i metoda: **engleski**.
- Sav tekst koji korisnik vidi (meniji, dugmad, opisi, poruke, nazivi i opisi podešavanja, greške validacije podešavanja): **engleski**, standardni izrazi klasičnih plejera (Add, Remove, Queue, Playlist editor, Double size…), da se ne zbune ljudi navikli na Winamp. Logovi i izuzeci za programera ostaju na srpskom.
- Dugmad u prozorima su sa simbolima (skin ih crta vektorski), ne sa slovima; naziv i prečica su u opisu koji iskače (tooltip) i u meniju.
- Komentari: kratki, na **srpskom**, samo gde pomažu razumevanju (zašto, ne šta).
- Nullable reference types uključeni. Prazna kolekcija umesto `null`.
- Async za I/O (yt-dlp, čitanje foldera, keš). Audio nit bez alokacija i bez blokiranja.
- Svaka klasa u svom fajlu, namespace prati folder. Namespace-i počinju sa `VuknamP.`.
- Bez hardkodovanja i magičnih brojeva: konstante ili podešavanja.
- Analizator CA1716 (rezervisane reči drugih jezika, npr. VB `Stop`, `Resume`, `Error`) je isključen u `Directory.Build.props`: projekat je samo C#.

## 9. Šta Claude radi u ovom projektu
- Piše projekat deo po deo i posle svakog dela kaže šta je napravio.
- Kad build i testovi prođu, sam pravi Git commit za taj korak (`Korak N: opis`).
- Uvek piše kompletan kod za fajl koji menja.
- Ne predlaže plan i ne traži potvrdu: radi korak do kraja i u izveštaju navede odluke koje je doneo.
- Pita samo kad je nešto zaista nejasno ili dve opcije daju bitno različit rezultat.
- Kad kaže šta radi sledeće, kaže i koji mod i nivo razmišljanja da se izabere.
- Dodaje testove za plejliste, krivu, picker, shuffle, selektor, M3U, podešavanja i normalizaciju.
- Ukazuje na rizike: licence, YouTube uslove korišćenja, latenciju, buffer underrun.

## 10. Redosled implementacije

**Faza 0: temelj**
1. Solution, projekti, `Directory.Build.props`, centralno upravljanje paketima. Build i jedan prazan test prolaze.
2. Core modeli: `TrackId`, `Track`, `MediaLocation`, `PlaylistId`. Testovi za normalizaciju `TrackId`.

**Faza 1: logika bez zvuka**
3. `Playlist`, `PlaylistSet`, M3U čitač i pisač. Testovi.
4. `ITransitionCurve`, `TransitionCurveOptions` (naglost) i podrazumevana kriva. Testovi: zbir je 1, najviše dve aktivne plejliste, naglost menja strminu.
5. Picker sa deficit metodom. Testovi.
6. Shuffle i politika redosleda, ciklusi, promene usred ciklusa, anti-repeat. Testovi.
7. Sat tranzicije uz `TimeProvider`, sa pauzom, resetom, skokom na plejlistu i postavljanjem vremena. Testovi.
8. Queue, istorija, `NextTrackSelector`, neuspele pesme. Testovi.
9. `PlaybackSessionState` i JSON store sa atomskim upisom; periodično čuvanje i oporavak posle pada. Testovi.
10. Podešavanja: definicije, store, validacija, obaveštenja o promenama; uključuje podešavanja tranzicije i `IAppPaths`. Testovi.

**Faza 2: zvuk**
11. Minimalni audio: jedan lokalni fajl, Play/Pause/Stop. Ručna provera formata.
12. Deck sa dekoder niti i ring buffer-om. Test bez alokacija.
13. Mikser, glasnoća, balans, limiter, seek, promena uređaja.
14. `PlayerController`, `IPlayer`, `PlayerSnapshot`, učitavanje sledeće pesme unapred.
15. Crossfade i Gapless.
16. Merenje glasnoće i gain po deck-u. Testovi na sintetičkim signalima.

**Faza 3: UI**
17. Glavni prozor, uključujući LCD sa vremenom i traku pozicije za premotavanje. Klasičan Winamp raspored (275×116) i crtanje kroz sloj skina (`ISkin`, ugrađeni tamni skin), kao priprema za klasične skinove.
18. Prozor plejliste.
19. Dijalog podešavanja koji se sam generiše (uključuje grupu "Tranzicija").
20. Vraćanje i čuvanje sesije.

**Faza 4: izvori**
21. `ITrackImporter` (uvoz foldera bez podfoldera postoji od dopune koraka 14, uvoz putanja i čitanje metapodataka od dopune koraka 18); ovde ostaju zajednički interfejs uvoza, čitanje metapodataka pri vraćanju sesije i eventualni keš metapodataka. Urađeno; keš metapodataka su M3U plejliste programa (vidi korak 21 u odeljku 6).
22. yt-dlp: tool manager, process runner, greške. Testovi. Urađeno (vidi korak 22 u odeljku 6 i Implementaciju u odeljku 7).
23. YouTube uvoz, resolver i keš. Urađeno (vidi korak 23 u odeljku 6 i Implementaciju koraka 23 u odeljku 7).
24. Učvršćivanje: logovanje u fajl, poruke o greškama.

**Faza 5: dodatne funkcije**
25. Upravljanje tranzicijom u UI-ju: dugme sa stanjem, prozor "Svojstva tranzicije" (trajanje, naglost, tip krive, grafikon, Resetuj, Pauziraj, Preskoči, slajder vremena).
26. Multimedijalni tasteri i Windows medijske kontrole (SMTC).
27. "Open with" i samo jedna instanca (prevlačenje fajlova je urađeno u dopuni koraka 18).
28. Izbor audio uređaja i povratak na podrazumevani.
29. Zapamćeno stanje: položaj i veličina prozora, podešavanje "nastavi poziciju u poslednjoj pesmi pri pokretanju" (glasnoća, balans, otvoren prozor plejliste i sama pozicija se pamte od dopune koraka 20).
30. Tray, minimizovanje, uvek na vrhu, mute, sleep timer, sprečavanje spavanja, naslov i dugmad na traci zadataka.
31. Pretraga, filter i sortiranje u plejlisti, virtuelna lista za velike plejliste.
32. Distribucija: self-contained izdanje, prenosivi režim, dugme "Sačuvaj log".

**Faza 6: video (zahtev posle koraka 18)**
33. Video iz MP4: dekodovanje slike preko Media Foundation (hardversko dekodovanje gde postoji), sinhronizacija po poziciji zvuka (zvuk ostaje glavni sat, pa crossfade, normalizacija i seek rade kao do sada), prikaz okvira u video prozoru. Testovi sinhronizacije na sintetičkom videu.
34. Video prozor: lepi se uz ostale prozore, menja veličinu, ceo ekran (dvoklik, Esc), pri crossfade-u se slika pretapa; podešavanja (prikazuj video, uvek na vrhu). Posle ovoga se ponovi izdanje iz koraka 32.

## 11. Kasnije (nije blokirajuće)
- Odsecanje enkoderskog delay-a za pravi gapless.
- Odsecanje tišine na kraju pesme pre crossfade-a.
- Čitanje postojećih ReplayGain tagova.
- Ručno zadate ključne tačke krive tranzicije (povlačenjem u grafikonu).
- Klasični Winamp skinovi (`.wsz`, ZIP sa BMP slikama: `main.bmp`, `cbuttons.bmp`, `numbers.bmp`, `text.bmp`, `posbar.bmp`, `volume.bmp`, `pledit.bmp`, `pledit.txt`, `region.txt`...), posle koraka 32. Procena: 2–3 koraka (učitavanje i zamena za fajlove koji nedostaju, crtanje iz sličica po poznatim koordinatama, bitmap font, plejlista po skinu, nepravougaoni prozori). Naše funkcije koje Winamp nema (tranzicija, queue) crtaju se same, pa mogu da odudaraju od skina. Originalni Winamp skin se ne isporučuje (autorsko delo); korisnik učitava svoje skinove.
- Jezik interfejsa, omot albuma, brzina reprodukcije, istorija slušanja.

## 12. Otvorene stavke
Nema otvorenih stavki.
