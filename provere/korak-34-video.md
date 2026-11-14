# Provera koraka 34: prozor "Video" do kraja

Šta se proverava: novi izgled prozora (okvir kao plejlista, donja traka sa dugmadima), lepljenje i jedna veličina prozora, ceo ekran sa trakom komandi, naziv pesme na slici, meni prozora, snimak slike, uvek na vrhu, pretapanje slike pri crossfade-u, ostatak strane "Video" i pamćenje prozora između pokretanja.

Treba ti nekoliko MP4 spotova (bar dva u istoj plejlisti, da jedan pređe u drugi crossfade-om) i jedna obična MP3 pesma.

---

## 1. Izgled i dugmad

1. Pusti MP4 spot.
2. **Očekivano:** prozor "Video" je sada u istom stilu kao plejlista: gore tamnoplava traka "VIDEO" sa dugmadima za minimizovanje i ×, dole uska traka sa dva dugmeta (ceo ekran, tri crte = meni) i desno opis snimka, npr. "H.264, 1920×1080, 25 fps". Prozor je desno uz glavni prozor, kao na slici `slike za claude code/velicina videa.png`.
3. Zadrži miš iznad svakog dugmeta: iskoči opis sa prečicom.
4. Ctrl+D u glavnom prozoru: okvir prozora "Video" se smanji ili uveća zajedno sa ostalim prozorima.

## 2. Pomeranje, lepljenje, veličina

1. Uhvati prozor za naslovnu traku i prevuci ga blizu glavnog prozora ili plejliste: kad priđe na ~10 piksela, "zalepi" se uz ivicu. Isto uz ivice ekrana.
2. Zalepi ga desno uz glavni prozor, pa pomeri glavni prozor: "Video" ide zajedno sa njim.
3. Veličina je uvek ista (ivice se ne vuku); jedina druga veličina je ceo ekran. Slika zadržava oblik (crne trake gde ne popunjava prozor).

## 3. Ceo ekran

1. Dvoklik na sliku: slika preko celog monitora (i preko trake zadataka).
2. Pomeri miš: dole se pojavi traka sa Prev, Play/Pause, Stop, Next, vremenom ("01:23 / 03:45"), nazivom pesme, glasnoćom i dugmetom za povratak u prozor (četiri ugla okrenuta unutra).
3. Ne mrdaj miš 3 sekunde: traka i kursor nestanu. Dok je miš iznad trake, traka ne nestaje.
4. Isprobaj dugmad na traci, premotavanje (klikni ili vuci traku pozicije; premota kad pustiš) i glasnoću (vuci klizač). Točkić miša menja glasnoću.
5. Izlaz: **Esc**, dvoklik, dugme za povratak ili **Alt+Enter**. Prozor se vrati tačno gde je bio.
6. **Alt+Enter** iz glavnog prozora (dok je "Video" otvoren) takođe ulazi na ceo ekran.
7. Ako imaš dva monitora: prevuci prozor na drugi, pa Alt+Enter: ceo ekran je na tom monitoru.
8. Preferences > Video > isključi "Controls in full screen": na celom ekranu se na pomeranje miša pojavi samo kursor, bez trake.

## 4. Naziv pesme na slici (OSD)

1. Kad krene spot, dole na slici se ~4 sekunde vidi "Izvođač - Naslov" (beli tekst sa crnim obrubom).
2. Preferences > Video > "Title position": Top → natpis je gore.
3. Isti natpis kratko javlja: Ctrl+Plus/Ctrl+Minus ("Audio delay: +50 ms"), taster **A** ("Aspect ratio: 16:9"), snimak slike, Ctrl+A ("Always on top: on").
4. Isključi "Show the track title when a track starts": naziv se više ne pojavljuje, obaveštenja i dalje da.

## 5. Meni prozora

1. Desni klik na sliku (ili dugme sa tri crte): Fullscreen, Aspect ratio (Auto, 16:9, 4:3, Stretch), Audio delay (trenutna vrednost, Increase, Decrease, Reset), Take snapshot, Always on top, Video options….
2. Aspect ratio > Stretch: slika popunjava ceo prozor (razvučena). 4:3 na spotu 16:9: slika je uža. Auto vraća pravi oblik. Taster **A** ide redom kroz sve četiri. Izbor se pamti (Preferences > Video > Aspect ratio).
3. "Video options…" otvara Preferences na strani "Video".

## 6. Snimak slike

1. Dok spot svira (ili u pauzi), **Shift+S** ili meni > Take snapshot.
2. **Očekivano:** natpis "Snapshot saved: VuknamP 2026-… Izvođač - Naslov.png", a fajl je u folderu Slike (Pictures) > VuknamP, u punoj rezoluciji spota.
3. Dva snimka u istoj sekundi dobijaju "(2)" na kraju imena.
4. Kad nema slike (MP3), stavka menija je siva, a Shift+S javlja "No picture to save".

## 7. Uvek na vrhu

1. Podrazumevano je isključeno.
2. Ctrl+A (u glavnom prozoru ili u prozoru "Video") ili meni > Always on top: **svi** prozori VuknamP-a (glavni, plejlista, "Video", pretraga) ostaju iznad drugih programa. Ponovo Ctrl+A isključuje.
3. Isto podešavanje je u Preferences > Windows > "Always on top" i pamti se; na strani "Video" više nema posebnog.

## 8. Pretapanje slike pri crossfade-u

1. U plejlisti stavi dva spota jedan za drugim (Shuffle isključen), Sound > Track transition = Crossfade (podrazumevano, 5 s).
2. Premotaj prvi spot pred kraj i sačekaj prelaz.
3. **Očekivano:** dok se zvuk pretapa, slika prvog spota postepeno bledi preko slike drugog (ne menja se naglo).
4. Ručni Next usred spota menja sliku odmah (bez pretapanja), kao i Gapless.

## 9. Veličina pri novoj pesmi

1. Podrazumevano (Preferences > Video > "When a track with video starts" = "Show it in the Video window"): spot ide u prozor stalne veličine pored glavnog.
2. Izaberi "Show it in full screen": svaki novi spot krene preko celog ekrana (i ako si izašao sa celog ekrana u prethodnom).
3. Dok gledaš preko celog ekrana, sledeći spot ostaje na celom ekranu i uz prvi izbor.
4. Sa "Show video" = "Never" sva video podešavanja su posivljena.

## 9d. Meniji, prečice i dodavanje fajlova

1. Desni klik na glavni prozor: prečica stoji u svojoj koloni desno, sa razmakom od naziva ("Undo" … "Ctrl+Z"). Isto u menijima plejliste i prozora "Video".
2. **N** pušta sledeću pesmu, **B** prethodnu, **P** pauzira i nastavlja (Z i C više ne rade ništa).
2a. **L** otvara pretragu (Ctrl+F više ne radi u glavnom prozoru i plejlisti; u samoj pretrazi vraća kursor u polje).
3. Meni > "Add files or folder…", dugme Eject (strelica nagore) u glavnom prozoru, dugme "+" u plejlisti i taster **L**: otvara se prozor "Search" (ne Windows dijalog). Enter pušta izabrano, desni klik > Add to playlist dodaje bez puštanja.

## 9a. Minimizovanje

1. Prozor "Video" ima svoje dugme na traci zadataka (ikona VuknamP, naslov "Izvođač - Naslov - Video").
2. Klik na dugme za minimizovanje (levo od ×): prozor ode na traku zadataka, zvuk svira dalje.
3. Sledeći spot ne vraća prozor sam (ostaje minimizovan).
4. Klik na dugme na traci zadataka ili **Alt+V** ga vraća na isto mesto i istu veličinu.

## 9b. Novi formati

1. Prevuci AVI, MKV, MOV, WMV ili WMA fajl u glavni prozor: svira, a za video fajlove se otvara prozor "Video".
2. AVI sa starim kodekom koga Windows nema (npr. neki DivX/Xvid sa AC3 zvukom bez dekodera) se preskoči; u logu piše razlog.
3. Pretraga (L ili Ctrl+F) pušta i nove tipove (Enter).

## 9c. Više fajlova iz pretrage mišem

1. Ctrl+F, ukucaj npr. `ext:mp3`.
2. Pritisni levim tasterom na fajl koji nije izabran i, držeći taster, povuci miš pravo nadole preko nekoliko redova: izaberu se svi od prvog do onog pod mišem.
3. Ne puštajući taster, pomeri miš u stranu i odvuci ga do plejliste ili glavnog prozora, pa pusti: ulaze svi izabrani fajlovi (u glavnom prozoru prvi odmah svira).
4. I dalje radi: Ctrl+klik / Shift+klik za izbor, pa vučenje bilo kog izabranog reda.

## 9e. Izjednačavanje glasnoće između pesama

1. Slajder glasnoće u VuknamP-u stavi na oko pola (jačinu daj pojačalom). Preferences > Sound: "Volume normalization" uključeno, "Match loudness to" = "The previous track".
2. Pusti tihu pesmu (npr. stari snimak), pa odmah iza nje glasnu (moderna, "glasno masterovana"): druga zvuči otprilike tiho kao prva, bez skoka.
3. Obrnuto: posle glasne, tiha se pojača (najviše 12 dB).
3a. Nivo zadaješ ti: dok svira prva pesma, pojačaj je ili stišaj slajderom kako ti prija (i u poslednjih 20 s pesme). Sledeća pesma krene na tom nivou. Isto važi za svako kasnije podešavanje.
4. Dok svira pojačana ili stišana pesma, povuci slajder do kraja nagore: na vrhu pesma svira punom jačinom (kao bez ispravke). Pojačana pesma pri tome raste sporije, stišana brže. Do kraja nadole: tišina.
5. Na slajderu od 100% nema ispravke (po pravilu "na vrhu isto"); izjednačavanje radi kad slajder nije do kraja.
6. "Match loudness to" = "The target loudness": sve pesme na isti cilj (−18 LUFS), sa istim ponašanjem slajdera.

## 9f. Prozori, isključen video, kraj tranzicije

1. Otvori pretragu (L) preko glavnog prozora, pa klikni na glavni prozor: glavni i plejlista dođu ispred pretrage, zajedno. Klik na pretragu je vraća ispred. Pretraga ima svoje dugme na traci zadataka.
2. Zatvori prozor "Video" krstićem dok svira spot: sledeći spot svira samo kao zvuk, prozor se ne otvara. Zatvori i ponovo pokreni VuknamP: i dalje je isključen. Alt+V ili meni > "Video window" ga uključuje, i od tada se opet otvara sam.
1a. Isto za Preferences (Ctrl+P) i "Transition properties" (Ctrl+T): klik na glavni prozor ga podiže ispred njih; oba imaju svoje dugme na traci zadataka.
2a. Kockica u prozoru plejliste, skroz desno pored "+": zelena lampica svetli dok tranzicija radi. Klik je gasi: lampica se ugasi, N pušta sledeću iz otvorene kartice. Ponovni klik je pali i tranzicija nastavlja gde je stala (ako je bila došla do kraja, kreće ispočetka). Stanje se pamti posle ponovnog pokretanja.
3. Kad tranzicija dođe do kraja (Ctrl+T, povuci vreme do kraja), lampica se ugasi, displej ispod naslova pokazuje plejlistu koja je otvorena u prozoru plejliste; N pušta sledeću pesmu iz nje. Promeni karticu: N sada uzima iz nove. Reset tranzicije je ponovo uključuje.

## 9g. Titlovi, font prozora, × na queue-u

1. Stavi `.srt` pored filma, sa istim imenom (`Film.mp4` i `Film.srt`), i pusti film: titlovi se vide dole na slici, bez ikakvog klika. Isto sa `Film.sr.srt` ili `.vtt`. Probaj i titl skinut sa interneta u staroj kodnoj strani: č, ć, š, đ, ž (i ćirilica) treba da budu ispravni.
2. Film bez titlova pored sebe: desni klik na sliku > Subtitles > **Load subtitles…** i izaberi `.srt` iz bilo kog foldera; na slici piše "Subtitles: ime.srt". Isto prevlačenjem `.srt` fajla iz Explorera na sliku, ili dvoklikom na `.srt` u pretrazi (L) dok film svira (bez filma se fajl otvara svojim programom). Pusti drugu pesmu pa ponovo isti film: izabrani titlovi su i dalje tu.
3. Kašnjenje: **H** pomera titlove kasnije, **G** ranije (po 100 ms; natpis "Subtitle delay: +100 ms"). Subtitles > Reset delay vraća na 0. Korak se menja u Preferences > Subtitles > "Subtitle delay step".
4. Preferences > **Subtitles**: Font, Size (npr. 150%), Color (npr. Yellow) se vide odmah dok film svira, i na celom ekranu (titlovi su iznad trake sa komandama kad se ona pojavi). "Show subtitles" (i u meniju Subtitles) ih sakriva i vraća.
5. Preferences > Windows > **Window font**: izaberi drugi font (npr. Georgia ili Consolas): natpis pesme u glavnom prozoru, displej tranzicije, kartice, lista i filter u plejlisti odmah prelaze na njega. Vreme (cifre) ostaje isto.
6. Queue: uključi "Show queue" u meniju plejliste, dodaj par pesama (Q), pa klikni **×** desno u natpisu "QUEUE (n)": queue se sakrije, a pesme ostaju u redu (vide se oznake [1], [2] u plejlisti). Pražnjenje: desni klik na queue > Clear queue.

## 9h. Titlovi i tekstovi pesama sa interneta

1. Pusti film ili epizodu serije (najbolje sa imenom kao `Serija.S02E03.720p.mkv`). Desni klik na sliku > Subtitles > **Check for subtitles online** > **All**: otvara se prozor "Subtitles online" i odmah traži. Gore piše naziv iz imena fajla, sezona i epizoda; spisak je pun titlova, srpski prvi, pa engleski. Zvezdica (★) znači titl za baš taj fajl.
2. Izaberi titl i klikni **Download** (ili dvoklik, ili Enter): prozor se zatvori, na slici piše "Subtitles: Serija.S02E03.720p.sr.srt", titlovi se vide. Fajl je sada pored filma, pa se sledeći put učita sam.
3. Probaj samo jedan servis (OpenSubtitles.org ili bsplayer-subtitles.com). bsplayer nalazi samo titlove za tačno to izdanje, pa za mnoge fajlove nema ništa; tada piše "No subtitles found".
4. **Find subtitles manually…**: isti prozor, ali čeka. Promeni naziv (npr. kad je ime fajla čudno), sezonu, epizodu ili jezik (npr. samo Croatian), pa **Search**.
5. Pesma bez slike (mp3): Alt+V otvori prozor "Video" sa nazivom pesme. Desni klik > Subtitles > Check for subtitles online > **lrclib.net (lyrics)** (ili All): prozor "Lyrics online" traži tekst po izvođaču i naslovu. Download: tekst ide red po red ispod naziva pesme, u ritmu pesme, a čuva se kao `Pesma.lrc` pored pesme (sledeći put se učita sam). H/G pomeraju i tekst pesme.
6. Bez interneta: Check for subtitles online piše koji servis ne odgovara; program radi dalje.
7. Preferences > **Subtitles** (raspored kao u VLC-u): Preferred i Second subtitle language (za pretragu), Default encoding (kad slova izgledaju pogrešno, izaberi npr. Windows-1250 ili 1251; titlovi se odmah čitaju ponovo), Text color, Outline thickness (None, Thin, Normal, Thick), Outline color, Add a shadow, Add a background, Raise subtitles (px od dna). Sve se vidi odmah dok film svira.

## 10. Pamćenje

1. Pomeri prozor "Video", ostavi ga otvorenog i zatvori VuknamP (Exit).
2. Pokreni ponovo: prozor "Video" je otvoren na istom mestu (sa nazivom pesme dok ništa ne svira).
3. Zatvori ga krstićem, zatvori VuknamP i pokreni ponovo: prozor je zatvoren.
4. Zatvori VuknamP dok je "Video" na celom ekranu: posle pokretanja je u prozoru, na mestu gde je bio pre celog ekrana.
