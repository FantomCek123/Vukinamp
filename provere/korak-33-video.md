# Provera koraka 33: slika iz MP4 (prozor "Video")

Šta se proverava: prozor "Video" koji se sam otvara kad krene pesma sa slikom, slika koja prati zvuk (pauza, premotavanje, prelaz na sledeću pesmu), kašnjenje zvuka koje se pamti, hardversko dekodovanje i nova strana "Video" u Preferences.

Treba ti nekoliko MP4 spotova (npr. muzički spot skinut sa telefona ili iz nekog foldera), bar jedan duži od minut, i jedna obična MP3 pesma.

Ceo ekran, kontrole preko slike, naziv pesme na slici, meni prozora, lepljenje i pamćenje položaja prozora su sledeći korak (34) i ovde se još ne proveravaju.

---

## 1. Prozor se otvara sam

1. Prevuci MP4 spot u glavni prozor.
2. **Očekivano:** krene zvuk i desno od glavnog prozora se otvori prozor "Video" sa slikom. Slika je u svom obliku (npr. 16:9), sa crnim trakama gore i dole ili levo i desno kad prozor nije istog oblika.
3. Promeni veličinu prozora vučenjem ivice: slika se prilagođava, oblik ostaje isti.
4. Pusti MP3 pesmu (dvoklik u plejlisti): prozor ostaje otvoren, tamna pozadina sa zelenim nazivom pesme ("Izvođač - Naslov").

## 2. Slika prati zvuk

1. Pusti duži spot. Gledaj usta pevača ili udarce bubnja: slika i zvuk treba da se poklapaju.
2. Pauza (C): slika stane. Ponovo C: slika nastavi zajedno sa zvukom.
3. Premotaj strelicama levo i desno i trakom pozicije u glavnom prozoru: slika skoči na isto mesto (posle kratkog trena) i ide dalje u ritmu.
4. Stop (V): prozor pokazuje naziv pesme na tamnoj pozadini. Play (X): slika se vraća.
5. Sa crossfade-om (podrazumevano) neka se spot završi, a sledeći spot krene: kad krene prelaz, prozor prelazi na sliku novog spota (pretapanje slike je korak 34).

## 3. Kašnjenje zvuka (audio delay)

1. Dok spot svira, pritisni **Ctrl+Plus** (ili + na numeričkoj tastaturi uz Ctrl) nekoliko puta.
2. **Očekivano:** natpis u glavnom prozoru kaže "Audio delay: +50 ms", "+100 ms"… i slika ide sve više ispred zvuka (zvuk kasni).
3. **Ctrl+Minus**: vrednost ide nazad i ispod nule ("Audio delay: −50 ms"), slika kasni za zvukom.
4. **Ctrl+0**: "Audio delay: 0 ms".
5. Podesi neku vrednost (npr. −150 ms), zatvori VuknamP i ponovo ga pokreni: Preferences > Video > Audio delay i dalje pokazuje −150 ms.
6. Ako imaš Bluetooth slušalice: uz njih zvuk obično kasni; Ctrl+Minus dok se slika i zvuk ne poklope (često −150 do −250 ms).
7. Vrati na 0 (Ctrl+0) kad završiš.

## 4. Zatvaranje i Alt+V

1. Dok spot svira, zatvori prozor "Video" krstićem.
2. **Očekivano:** prozor nestane, zvuk svira dalje; prozor se ne vraća sam dok traje isti spot.
3. Pusti drugi spot: prozor se ponovo sam otvori.
4. **Alt+V** (iz glavnog prozora, plejliste ili samog prozora "Video") sakriva i prikazuje prozor. Isto radi stavka "Video window" u meniju glavnog prozora (desni klik); dok je prozor otvoren, stavka je štiklirana.
5. Prečice plejera rade i dok je prozor "Video" u fokusu (X, C, V, B, strelice, M).

## 5. Strana "Video" u Preferences

1. Ctrl+P > strana "Video" (između "Player" i "Windows").
2. **Očekivano:** Show video, Hardware video decoding, Audio delay (ms), Audio delay step (ms).
3. Izaberi "Never (sound only)" i OK: spotovi sviraju samo kao zvuk, prozor se ne otvara sam. Ostala tri podešavanja su posivljena. Vrati na "When the track has video".
4. Audio delay step na 100 ms: Ctrl+Plus sada menja za 100 ms.

## 6. Hardversko dekodovanje

1. Otvori Task Manager > Performance > GPU dok svira spot u visokoj rezoluciji (1080p ili 4K): "Video Decode" ima neku aktivnost, a procesor je slabo opterećen.
2. Preferences > Video: isključi "Hardware video decoding" i Apply dok spot svira. Slika se na tren zaustavi i nastavi (otvara se ponovo, sada procesorom); procesor je opterećeniji, GPU "Video Decode" miruje.
3. U logu (meni > Open log folder) za svaki spot postoji red "Slika: … H.264 1920x1080, 25 slika/s, hardversko dekodovanje True/False".
4. Ako je slika crna ili sa greškama uz uključeno hardversko dekodovanje, javi (i isključi ga do tada).

## 7. Ostalo

1. YouTube pesma: svira samo zvuk; prozor (ako je otvoren) pokazuje naziv pesme.
2. Posle pokretanja programa sa zapamćenom pozicijom u spotu, Play kreće od te pozicije i slika je na istom mestu.
3. Oštećen ili neobičan video (npr. kodek koji Windows nema, HEVC bez ekstenzije): zvuk svira, prozor pokazuje naziv pesme, a u logu je upozorenje "Slika fajla … ne može da se prikaže".
