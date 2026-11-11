# Projekat: VuknamP (Winamp-like Music Player, .NET)

## 1. Cilj
Klasičan Windows plejer u stilu Winampa, sa fokusom na brzinu, pouzdanost i podršku za najčešće formate (MP3, MP4, WAV, FLAC, AAC/M4A). Mora da radi i na slabim mašinama: mala potrošnja RAM-a (cilj 50–100 MB) i procesora.

Projekat mora biti skalabilan. Nove funkcije i podešavanja će tražiti izmene koda, ali se ništa ne hardkoduje: vrednosti idu u konstante ili podešavanja, a delovi se povezuju preko interfejsa, tako da dodavanje nečeg novog ne izaziva komplikacije u postojećem kodu.

Autor radi sam. Kod se piše kompletan (kompletni fajlovi ili kompletne klase), ne fragmenti.

## 2. Funkcionalnosti

**Izvori za puštanje:**
- Pojedinačne lokalne pesme i fajlovi
- Folderi (rekurzivno, asinhrono, može da se prekine)
- YouTube URL videa i plejlista, preko `yt-dlp` (detalji u odeljku 7)
- Link YouTube plejliste podrazumevano dodaje celu plejlistu. U podešavanjima može da se izabere da se doda samo jedna pesma.

**Plejliste i vremenska tranzicija (ključna funkcija):**
- Korisnik ima dve ili više plejlisti, svaka sa svojim redosledom pesama.
- Tokom sesije težina izbora se postepeno pomera sa jedne plejliste na sledeću: prvo većinom plejlista 1, zatim sve više plejlista 2, pa 3 itd. Prelaz je gladak, bez skokova.
- Svaka plejlista u trenutku *t* ima **težinu**. Težine zbiru daju 1.
- **Sat tranzicije broji samo vreme reprodukcije.** Pauza i ugašen program se ne računaju.
- **Trajanje tranzicije** (od prve do poslednje plejliste) je podesivo. Podrazumevano: 60 minuta.
- **Kriva** (`ITransitionCurve`) je čista funkcija: `GetWeights(elapsed, duration, playlistCount)`. Podrazumevana kriva: svaka plejlista ima vrh u ravnomerno raspoređenoj tački (P1 na početku, poslednja na kraju), a između susednih vrhova prelaz je gladak (kosinus). U svakom trenutku aktivne su najviše dve susedne plejliste. Ručno zadate ključne tačke mogu kasnije da budu druga implementacija.
- **Posle isteka trajanja** ostaje poslednja plejlista na 100%.
- **Stanje tranzicije se pamti** između pokretanja. Plejer nastavlja tamo gde je stao.
- **Izbor plejliste ide "deficit" metodom**, ne nasumičnim izvlačenjem: svaka plejlista po izboru dobija kredit jednak svojoj težini, bira se ona sa najvećim kreditom i kredit joj se umanji za 1. Tako izbor prati težine i na kratkom intervalu.
- Prazna ili iscrpljena plejlista se preskače, a njena težina se raspoređuje na ostale.
- **Shuffle isključen:** ako su plejliste sa težinom iscrpljene, a kasnije plejliste još imaju pesme, plejer nastavlja sa sledećom plejlistom po redu koja ima pesme.

**Primer** (plejliste A, B, C, trajanje 60 min):
- 0 min: A 100%
- 15 min: A 50%, B 50%
- 30 min: B 100%
- 45 min: B 50%, C 50%
- 60 min i posle: C 100%

Između navedenih tačaka težine se menjaju glatko.

**Shuffle i ponavljanje:**
- Shuffle je jedno dugme i važi za sve plejliste dok se ne promeni.
- **Shuffle uključen:** pesma se bira nasumično iz plejliste koju je izabrao deficit metod.
  - Pesma ne može da se ponovi dok se ne odslušaju sve pesme iz njene plejliste. Svaka plejlista ima svoj ciklus, pa težine iz tranzicije ostaju tačne i kad je jedna plejlista kraća.
  - Ista pesma u više plejlisti: kad se pusti iz jedne, računa se kao odsvirana u svim plejlistama u kojima se nalazi (prepoznaje se po `TrackId`).
  - Kad se plejlista iscrpi, samo ona kreće ispočetka. Poslednjih N odsviranih pesama (podrazumevano 10, podesivo) ne može odmah na početak novog ciklusa, da se ista pesma ne čuje dvaput zaredom.
  - Kad je shuffle uključen, plejer nikad ne staje sam.
- **Shuffle isključen:** pesme idu redom, po redosledu u plejlisti, bez ponavljanja.
- **Repeat dugme** (važi kad je shuffle isključen):
  - isključen: kad se sve pesme odsviraju, plejer stane;
  - uključen: kad se sve odsviraju, kreće ispočetka.
- **Promene usred ciklusa:**
  - dodata pesma odmah ulazi među neodsvirane;
  - uklonjena pesma se briše iz kandidata i iz spiska odsviranih;
  - promena redosleda ne utiče na shuffle; kad je shuffle isključen, sledeća je prva neodsvirana posle poslednje odsvirane, pa neodsvirane pre nje;
  - uključivanje ili isključivanje shuffle-a ne resetuje ciklus;
  - dodata plejlista dobija nov, prazan ciklus; uklonjena plejlista briše svoje stanje.

**Neuspele pesme:**
- Pesma koja ne može da se pusti (fajl nestao, YouTube pao) preskače se do kraja ciklusa i označava u plejlisti.
- Posle 5 neuspeha zaredom (podesivo) plejer pauzira i prikazuje poruku, da bez interneta ne bi "preskočio" celu plejlistu.

**Prelazi između pesama:**
- Jedno podešavanje `TransitionMode { Crossfade, Gapless }`, podrazumevano Crossfade. Uz njega `CrossfadeDuration`, koje UI gasi kad je izabran Gapless.
- **Crossfade:** kraj pesme se stapa sa početkom sledeće, sa equal-power krivom (sin/cos), da glasnoća ne propadne u sredini. Početak se računa po broju pročitanih sample-ova, ne po prijavljenom trajanju. Kod kratkih pesama crossfade traje najviše pola pesme.
- **Gapless:** pesme se nastavljaju bez preklapanja i bez pauze. MP3 i AAC imaju enkoderski delay (desetine ms), koji Media Foundation verovatno ne odseca, pa na kontinuiranim albumima prelaz neće biti savršen. Odsecanje može kasnije da se doda kao wrapper.
- Sledeća pesma se otvara i baferuje unapred (oko 15 s pre kraja trenutne).
- Ručni Next, Prev, Seek i Stop imaju kratak fade (oko 300 ms), da ne bi kliktalo.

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
- Queue je uvek vidljiv i može se ručno menjati (dodavanje, uklanjanje, premeštanje).
- Ručno dodata pesma ima prednost nad automatskim izborom i računa se kao odsvirana u svojoj plejlisti.
- Istorija odsviranih pesama služi za Prev. Next posle Prev prvo ide unapred kroz istoriju, pa tek onda bira novu pesmu.

**Normalizacija glasnoće:**
- Svaka pesma se dovodi na **fiksni cilj glasnoće**, meren u LUFS (ITU-R BS.1770). Podrazumevano −18 LUFS, podesivo.
- Glasnoća se meri unapred: sledeća pesma se u pozadini dekoduje cela i meri se integrisana glasnoća i peak. Rezultat se kešira po fajlu (putanja, veličina, vreme izmene), pa se svaki fajl meri samo jednom.
- Ako merenje ne stigne (korisnik klikne pesmu), puštanje kreće sa 0 dB i glatko prelazi na izračunatu vrednost.
- Pojačanje je ograničeno: najviše +12 dB (podesivo), i peak × gain ne sme da pređe plafon. Promena je glatka.
- Uključuje se i isključuje u podešavanjima.

**Podešavanja:**
- Početni set: normalizacija (uključi/isključi, cilj u LUFS, maksimalno pojačanje), trajanje tranzicije, `TransitionMode`, dužina crossfade-a, anti-repeat (broj pesama), broj neuspeha pre pauze, veličina YouTube keša, ponašanje YouTube linka plejliste, prioritet procesa, ponašanje na start, izgled prozora.
- Shuffle i Repeat su dugmad u glavnom prozoru i pamte se kao stanje.
- Novo podešavanje je nova klasa definicije. UI ga prikazuje automatski.

**Van opsega (sada):** ekvilajzer, skinovi, vizuelizacija, editovanje tagova, Last.fm, video. Arhitektura ne sme da ih blokira.

## 3. Izgled
- **Klasičan Winamp:** mali glavni prozor sa LCD prikazom, playlist prozor, dugmad Prev/Play/Pause/Stop/Next/Eject, Shuffle i Repeat, slajderi za glasnoću i balans.
- **Pozicija i premotavanje:**
  - LCD prikazuje proteklo vreme pesme i ukupno trajanje (npr. `01:23 / 03:45`). Klik na vreme prebacuje između proteklog i preostalog vremena.
  - Ispod LCD-a je traka pozicije. Klik ili vučenje mišem premotava pesmu (seek, sa kratkim fade-om iz odeljka 2).
  - Tasteri: strelica levo i desno premotavaju za ±5 sekundi (korak je podešavanje).
  - Kod YouTube pesama seek radi tek kad je pesma u kešu; do tada je traka neaktivna.
  - Pozicija dolazi iz `PlayerSnapshot`-a (UI tajmer ~30 Hz). Seek ide kroz `IPlayer`.
- Bez skinova, tamna tema u duhu originala.
- Tehnologija prozora: **WinForms sa custom-drawn kontrolama**.

## 4. Tehnološki stek

| Oblast | Izbor | Razlog |
|---|---|---|
| Platforma | .NET 10 (LTS) | Stabilnost i performanse |
| UI | WinForms, custom-drawn kontrole | Klasičan izgled, mali overhead |
| Audio jezgro | NAudio 2.x (`NAudio.Core`, `NAudio.Wasapi`) | WASAPI izlaz, Media Foundation dekoderi |
| Formati | Media Foundation (MP3, WAV, AAC/M4A, audio iz MP4, FLAC na Windows 10/11) | Bez dodatnih paketa. `NAudio.Flac` samo ako test FLAC-a ne prođe |
| Metapodaci | TagLibSharp (LGPL-2.1) | Naslov i izvođač za LCD i plejlistu |
| YouTube | `yt-dlp` + Deno kao spoljni procesi | yt-dlp od novembra 2025. za YouTube traži JavaScript runtime |
| Plejliste | Sopstveni M3U čitač/pisač | Standardan format, bez zavisnosti |
| Podešavanja | JSON, typed definicije | Lako dodavanje |
| Stanje sesije | JSON fajl | Pamti tranziciju, cikluse, queue, istoriju |
| Vreme | `TimeProvider` | Testovi sa `FakeTimeProvider` |
| Logovanje | `Microsoft.Extensions.Logging` + mali fajl logger | Dijagnostika |
| Testovi | xUnit | |

## 5. Arhitektura

```
VuknamP.Core            net10.0          modeli i interfejsi; bez zavisnosti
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
- `IPlaybackEngine`: unutrašnji interfejs između kontrolera i Audio projekta.
- `ITrackImporter`: pronalaženje pesama (fajl, folder, YouTube video ili plejlista daju listu pesama).
- `IMediaResolver`: otvaranje pesme za puštanje u trenutku puštanja (lokalna putanja ili fajl iz YouTube keša).
- `ITransitionCurve`: težine plejlisti u funkciji vremena.
- `IPlaylistPicker`: koja plejlista je sledeća (deficit metod, preraspodela težina).
- `IShufflePolicy` / politika redosleda: koja pesma unutar plejliste.
- `NextTrackSelector`: redom queue, istorija unapred, pa picker i politika.
- `ISettingDefinition`: definicija jednog podešavanja.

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
- Deck (jedna pesma): reader → resampler na zajednički format → mono u stereo → gain normalizacije → fade envelope.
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

## 7. YouTube preko yt-dlp

- **Tool manager** obezbeđuje `yt-dlp.exe` i Deno u `%LOCALAPPDATA%\VuknamP\tools`, sa proverom verzije.
- **Ažuriranje:** `yt-dlp -U` u pozadini najviše jednom dnevno, i odmah posle greške tipa 403 ili extractor error, uz jedan ponovni pokušaj.
- **Pokretanje procesa:** `ProcessStartInfo.ArgumentList`, UTF-8, asinhrono čitanje i stdout i stderr, timeout preko `CancellationToken` i `Kill(entireProcessTree: true)`. Process runner je iza interfejsa, zbog testova.
- **Izlaz:** JSON (`-J`), `--flat-playlist` za brzo nabrajanje plejlisti.
- **Keš na disku umesto striminga:** audio se skida sa `-f "bestaudio[ext=m4a]"` u `%LOCALAPPDATA%\VuknamP\cache`. Podrazumevana veličina 500 MB (podesivo). Kad se napuni, brišu se pesme koje najduže nisu puštane. Keš je na disku, ne u RAM-u.
- Sledeća YouTube pesma se skida dok trenutna svira.
- Najviše 1–2 yt-dlp procesa istovremeno. Isti video se ne skida dvaput.
- **Greške:** trajne (uklonjen, privatan, blokiran u regionu) označavaju pesmu kao nedostupnu; prolazne (mreža) dobijaju 1–2 ponovna pokušaja; "sign in to confirm you're not a bot" daje poruku korisniku.

## 8. Konvencije
- Identifikatori, nazivi klasa i metoda: **engleski**.
- Komentari: kratki, na **srpskom**, samo gde pomažu razumevanju (zašto, ne šta).
- Nullable reference types uključeni. Prazna kolekcija umesto `null`.
- Async za I/O (yt-dlp, čitanje foldera, keš). Audio nit bez alokacija i bez blokiranja.
- Svaka klasa u svom fajlu, namespace prati folder. Namespace-i počinju sa `VuknamP.`.
- Bez hardkodovanja i magičnih brojeva: konstante ili podešavanja.

## 9. Šta Claude radi u ovom projektu
- Piše projekat deo po deo i posle svakog dela kaže šta je napravio.
- Uvek piše kompletan kod za fajl koji menja.
- Pre većih izmena predlaže plan i čeka potvrdu.
- Ako je zahtev nejasan, pita pre nego što pretpostavi.
- Kad kaže šta radi sledeće, kaže i koji mod i nivo razmišljanja da se izabere.
- Dodaje testove za plejliste, krivu, picker, shuffle, selektor, M3U, podešavanja i normalizaciju.
- Ukazuje na rizike: licence, YouTube uslove korišćenja, latenciju, buffer underrun.

## 10. Redosled implementacije

**Faza 0: temelj**
1. Solution, projekti, `Directory.Build.props`, centralno upravljanje paketima. Build i jedan prazan test prolaze.
2. Core modeli: `TrackId`, `Track`, `MediaLocation`, `PlaylistId`. Testovi za normalizaciju `TrackId`.

**Faza 1: logika bez zvuka**
3. `Playlist`, `PlaylistSet`, M3U čitač i pisač. Testovi.
4. `ITransitionCurve` i podrazumevana kriva. Testovi.
5. Picker sa deficit metodom. Testovi.
6. Shuffle i politika redosleda, ciklusi, promene usred ciklusa, anti-repeat. Testovi.
7. Sat tranzicije uz `TimeProvider`. Testovi.
8. Queue, istorija, `NextTrackSelector`, neuspele pesme. Testovi.
9. `PlaybackSessionState` i JSON store sa atomskim upisom. Testovi.
10. Podešavanja: definicije, store, validacija, obaveštenja o promenama. Testovi.

**Faza 2: zvuk**
11. Minimalni audio: jedan lokalni fajl, Play/Pause/Stop. Ručna provera formata.
12. Deck sa dekoder niti i ring buffer-om. Test bez alokacija.
13. Mikser, glasnoća, balans, limiter, seek, promena uređaja.
14. `PlayerController`, `IPlayer`, `PlayerSnapshot`, učitavanje sledeće pesme unapred.
15. Crossfade i Gapless.
16. Merenje glasnoće i gain po deck-u. Testovi na sintetičkim signalima.

**Faza 3: UI**
17. Glavni prozor.
18. Prozor plejliste.
19. Dijalog podešavanja koji se sam generiše.
20. Vraćanje i čuvanje sesije.

**Faza 4: izvori**
21. Uvoz foldera i metapodaci.
22. yt-dlp: tool manager, process runner, greške. Testovi.
23. YouTube uvoz, resolver i keš.
24. Učvršćivanje: logovanje u fajl, poruke o greškama, velike plejliste.

## 11. Kasnije (nije blokirajuće)
- Odsecanje enkoderskog delay-a za pravi gapless.
- Odsecanje tišine na kraju pesme pre crossfade-a.
- Čitanje postojećih ReplayGain tagova.
- Ručno zadate ključne tačke krive tranzicije.

## 12. Otvorene stavke
Nema otvorenih stavki.
