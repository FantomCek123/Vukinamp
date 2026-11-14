# Provera koraka 31: pretraga fajlova (prozor "Search", kao Everything)

Šta se proverava: prozor "Search" sa pravim Everything-om i bez njega (sopstveni indeks), meni **Search** (prekidači i filteri), puštanje i dodavanje pronađenih pesama, redosled po kolonama, pamćenje položaja prozora.

Otvaranje: **Ctrl+F** u glavnom prozoru ili u plejlisti, ili desni klik > **Search files…** (isto u meniju plejliste).

Podešavanja: Preferences (Ctrl+P) > strana **Search**.

Log: u Explorerovu traku za adresu upiši `%LOCALAPPDATA%\VuknamP\logs`, pa otvori najnoviji `.log` fajl. Red "Pretraga fajlova koristi Everything." ili "… koristi sopstveni indeks …" kaže odakle stižu rezultati.

---

## 1. Izgled i podrazumevani filter (Everything radi)

1. Proveri da Everything radi (narandžasta lupa u tray-u).
2. Pokreni VuknamP i pritisni **Ctrl+F**.
3. **Očekivano:** prozor "VuknamP Search": gore samo meni **Search**, ispod polje za pretragu, lista sa kolonama **Name, Path, Size, Date Modified**, dole "N objects". Lista odmah prikazuje sve fajlove i foldere na računaru (isti broj kao Everything bez filtera).
4. Otvori meni **Search**: Match Case, Match Whole Word, Match Path, Match Diacritics, Enable Regex, pa filteri Everything … Video; **Everything** je štikliran. Izaberi **Audio**: desno u statusnoj traci piše "Audio" i vide se samo audio fajlovi.

## 2. Pretraga dok se kuca

1. Ukucaj deo naziva pesme (npr. `love`).
2. **Očekivano:** lista se menja sa svakim slovom, bez čekanja; naslov prozora je "love - VuknamP Search".
3. Probaj sintaksu: `love | hate` (jedno ili drugo), `love !live` (bez "live"), `"my love"` (tačna fraza), `*.flac` (samo FLAC), `muzika\` (samo u folderu "muzika").
4. Probaj kvačice: naziv sa "ć" ili "đ" nađi bez kvačica (npr. `dorde` za "Đorđe"). Uključi **Match Diacritics** (Ctrl+M): sada ga nalazi samo tekst sa kvačicama.

## 3. Puštanje i dodavanje

1. Dvoklik na pesmu (ili izaberi pa **Enter**).
2. **Očekivano:** pesma se doda u plejlistu izabranu u prozoru plejliste i odmah svira.
3. Izaberi više pesama (Ctrl+klik), desni klik > **Add to queue**: idu u queue (natpis u glavnom prozoru), muzika se ne prekida.
4. Desni klik > **Add to playlist**: dodaju se na kraj plejliste bez prekida.
5. U polju za pretragu pritisni Enter dok ništa nije izabrano: pušta se prvi rezultat.
6. Prevuci pesmu iz liste u plejlistu ili na glavni prozor: radi kao prevlačenje iz Explorera.
7. Filter **Folder** (meni Search), nađi folder albuma i dvoklik (ili Enter): folder se otvara na mestu. Ostali rezultati ostaju, a ispod foldera se pojave njegovi podfolderi i fajlovi, uvučeni, na obojenoj pozadini i u plavom okviru. Dvoklik na podfolder ga otvara ispod njega, dvoklik na pesmu je pušta, ponovni dvoklik na folder ga zatvara. Desni klik na folder > **Play** dodaje pesme koje su direktno u njemu.

## 4. Ostale radnje

1. Desni klik na rezultat > **Open path** (ili Ctrl+Enter): Explorer se otvara sa izabranim fajlom.
2. **Copy full path**: putanja je u clipboard-u (nalepi u Notepad).
3. Filter **Picture**, dvoklik na sliku: otvara se programom za slike (plejer ne pušta slike).
4. Delete u listi ne radi ništa (prozor nikad ne briše fajlove).

## 5. Redosled

1. Klik na zaglavlje **Size**: najveći fajlovi prvi, strelica u zaglavlju. Ponovni klik: najmanji prvi.
2. Klik na **Date Modified**, pa na **Path**, pa na **Name**: redosled se menja, lista kreće od vrha.

## 6. Bez Everything-a (sopstveni indeks)

1. Zatvori Everything (desni klik na lupu u tray-u > Exit) ili u Preferences > Search isključi **Use Everything when it is running**.
2. Otvori Ctrl+F (ili samo ukucaj nešto, ako je prozor otvoren).
3. **Očekivano prvi put:** desno u statusnoj traci "Indexing… 123,456", rezultati rastu, za nekoliko sekundi (do pola minuta na sporijem disku) su svi tu. Pretraga je i dalje trenutna.
4. Zatvori prozor (X ili Esc) i otvori ga ponovo: rezultati su odmah tu (sačuvan indeks), a indeks se kratko osvežava u pozadini.
5. Napravi nov fajl (npr. kopiraj pesmu u drugi folder), pređi u drugi program na minut, pa se vrati u prozor "Search": nova pesma se pojavi posle kratkog osvežavanja (F5 osvežava odmah).
6. Zatvori prozor i sačekaj 2 minuta: u logu piše "Indeks fajlova … oslobođen", a VuknamP u Task Manageru zauzima manje memorije.
7. Ponovo pokreni Everything (ili uključi podešavanje): sledeća pretraga ide preko njega (u logu "Pretraga fajlova koristi Everything.").

## 7. Pamćenje

1. Pomeri prozor "Search" i promeni mu veličinu, zatvori VuknamP i pokreni ga ponovo, pa Ctrl+F.
2. **Očekivano:** prozor je na istom mestu i iste veličine. Prekidači iz menija (npr. Match Whole Word) su zapamćeni, a filter je ponovo podrazumevani (Audio, ili onaj izabran u Preferences > Search > **Default filter**).

---

## Ako nešto ne radi

Zapiši broj provere (npr. „6, korak 3“), šta si očekivao i šta se desilo, i pošalji poslednjih 30 redova loga.
