# VukinamP: šta je ostalo da se uradi

Jedino mesto za buduće zadatke i otvorena pitanja. Kad se nešto uradi, briše se odavde (a ukratko upiše u odeljak 9
`VukinamP-context.md` i u `istorija-implementacije.md`). Nov zahtev koji se ne radi odmah ide ovde.

## Odluke koje čekaju korisnika
- **Kraj plejliste posle pesme iz queue-a:** plejer posle pesme iz queue-a stane ako je plejlista u tom prolazu već
  cela odsvirana i Repeat je isključen (pravilo iz odeljka 2; stanje ciklusa se pamti i između pokretanja). Kad
  plejlista ima neodsviranih pesama, nastavlja se njom (testovi kontrolera `AfterQueuedTrackOutsidePlaylists_*`,
  `AfterTrackOutsidePlaylistsPlayedFromStop_PlaylistStarts`, `AfterTrackOutsidePlaylists_WhenPlaylistWasPlayedThrough_Stops`).
  Moguća pravila: posle pesme iz queue-a uvek nastaviti plejlistu (nov prolaz ako je odsvirana), ili ostaviti Winamp
  ponašanje (stani na kraju, Play kreće nov prolaz).
- **Više YouTube pesama odjednom:** posle uvoza YouTube plejliste pesme se skidaju tek kad zatrebaju (izabrana ili
  sledeća, 60 s pre kraja trenutne), pa izbor neskinute pesme čeka skidanje. Korisnik je zamislio skidanje unapred u
  pozadini. Treba odlučiti: koliko pesama unapred (sve, prvih N, po redosledu puštanja), granica keša i opterećenje
  (najviše 2 yt-dlp procesa, rizik od "nisi bot" kod mnogo zahteva), i da li i više pesama odjednom ide u queue.

## Zvuk
- Odsecanje enkoderskog delay-a za pravi gapless.
- Odsecanje tišine na kraju pesme pre crossfade-a.
- Čitanje postojećih ReplayGain tagova.
- Brzina reprodukcije.

## Tranzicija
- Ručno zadate ključne tačke krive tranzicije (povlačenjem u grafikonu).

## Izgled
- Klasični Winamp skinovi (`.wsz`, ZIP sa BMP slikama: `main.bmp`, `cbuttons.bmp`, `numbers.bmp`, `text.bmp`,
  `posbar.bmp`, `volume.bmp`, `pledit.bmp`, `pledit.txt`, `region.txt`...). Procena: 2–3 koraka (učitavanje i zamena
  za fajlove koji nedostaju, crtanje iz sličica po poznatim koordinatama, bitmap font, plejlista po skinu,
  nepravougaoni prozori). Naše funkcije koje Winamp nema (tranzicija, queue) crtaju se same, pa mogu da odudaraju od
  skina. Originalni Winamp skin se ne isporučuje (autorsko delo); korisnik učitava svoje skinove. Sloj skina (`ISkin`)
  postoji od koraka 17.
- Podešavanje "Izgled prozora" iz spiska u odeljku 2 (sada postoji jedan skin; "Double size" i "Always on top" već
  postoje).
- Jezik interfejsa, omot albuma, istorija slušanja.

## Video
- Ugrađeni titlovi u MKV/MP4. Spoljni `.srt`/`.vtt` su urađeni. Sada je lako preko FFmpeg-a (verzija 1.2.0): FFprobe već vidi zapise titlova (`ProbedTrackKind.Subtitle`, jezik), a `ffmpeg -map 0:s:n -f srt pipe:1` daje tekstualne titlove (SubRip, ASS, mov_text); slikovni (PGS, VobSub) bi tražili crtanje slika.
- ASS/SSA stilovi titlova (sada se čitaju samo kao tekst ako su u `.srt`).
- Izbor audio i video trake u fajlu sa više traka (npr. serija sa nemačkim i engleskim zvukom). FFprobe ih već nabraja sa jezikom; za FFmpeg je to samo drugi `-map`, a za Media Foundation izbor zapisa u čitaču.
- Video sa YouTube-a (skidanje slike uz zvuk; veći keš). Sada YouTube pesme su samo zvuk.
- Deinterlacing (TV snimci, DVD): uz FFmpeg filter `yadif`/`bwdif` (proveriti da li je u LGPL izdanju).
- FFmpeg uživo: zvuk preko FFmpeg-a je proveren testom sa pravim FFmpeg-om (WAV, premotavanje), ali ne i MKV sa E-AC3 5.1 i slika preko FFmpeg-a (WebM/VP9) u samom programu (u sesiji nije bilo dozvoljeno pokretati FFmpeg na korisnikovim fajlovima). Ako ne radi, razlog je u logu.

## Pretraga fajlova
- Praćenje promena na disku dok je prozor otvoren (FileSystemWatcher i ponovno čitanje samo izmenjenog foldera; sada
  se indeks čita ponovo kad prozor dođe u fokus).
- Advanced Search / sopstveni filteri iz Everything-a, ako zatrebaju.

## YouTube
- Brže pokretanje yt-dlp-a: izdanje bez raspakivanja (`yt-dlp_win.zip`) bi skratilo pokretanje (~2 s po pozivu), ali
  nema `-U`, pa bi ažuriranje išlo ponovnim preuzimanjem.

## Vizuelizacija
- Dodatni Winamp stilovi spektra ("Fire", "Line": boja po visini celog stubića) i osciloskopa ("Dots", "Solid"), ako zatrebaju.
- Paleta iz `viscolor.txt` kad dođu klasični skinovi (`VisualizationPalette` već prati taj raspored).
- Winamp vizualizacije: bez instaliranog Winampa nema ničega; po želji ugraditi projectM (otvoreni MilkDrop, LGPL) kao zamenu kad Winampa nema. Dodaci koji traže još Winamp servisa (npr. gen_ff skinovan okvir) mogu da zatraže dopunu oponašanja (vishost.log).

## Distribucija
- Digitalni potpis instalera i programa (sertifikat za potpisivanje koda se kupuje; uz njega SmartScreen ne
  upozorava pri prvom pokretanju skinutog `VukinamP-<verzija>-Setup.exe`). Odluka korisnika: da li i koji sertifikat.

## Van opsega (samo ako korisnik zatraži)
- Ekvilajzer, editovanje tagova, Last.fm.
