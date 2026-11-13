# Provera koraka 28: izbor audio uređaja

Šta se proverava: da se zvuk pušta na uređaj koji izabereš, da pređe na podrazumevani kad taj uređaj izvučeš i da se sam vrati kad ga ponovo priključiš.

Treba ti: računar sa zvučnicima (ili monitorom sa zvukom) i još jedan uređaj koji može da se izvuče, npr. USB ili Bluetooth slušalice. Žične slušalice u 3,5 mm utičnici često nisu poseban uređaj, nego isti kao zvučnici; za ovu proveru su bolje USB ili Bluetooth.

Gde se bira uređaj: desni klik na glavni prozor > **Preferences…** (ili Ctrl+P) > strana **Sound** > **Output device**.

Log (gde se vidi šta je plejer uradio): u Explorerovu traku za adresu upiši `%LOCALAPPDATA%\VuknamP\logs` i pritisni Enter, pa otvori najnoviji `.log` fajl u Notepadu.

---

## 1. Spisak uređaja

1. Priključi slušalice.
2. Otvori Preferences > Sound > Output device i otvori padajući spisak.
3. **Očekivano:** prvo piše **Windows default**, pa nazivi uređaja (zvučnici, slušalice…), isti kao u Windows podešavanjima zvuka.
4. Ostavi dijalog otvoren, izvuci slušalice, pa ponovo otvori spisak.
5. **Očekivano:** slušalica više nema u spisku. Priključi ih i otvori spisak ponovo: tu su.

## 2. Izbor uređaja dok muzika svira

1. Pusti pesmu (zvuk ide na zvučnike).
2. U Output device izaberi slušalice i klikni **Apply**.
3. **Očekivano:** posle manje od sekunde zvuk ide u slušalice. Pesma ne staje i ne kreće ispočetka.
4. Izaberi **Windows default** i klikni **Apply**.
5. **Očekivano:** zvuk se vraća na zvučnike (podrazumevani uređaj u Windowsu), pesma svira dalje.

## 3. Izvlačenje izabranog uređaja dok svira

1. Izaberi slušalice, Apply, pusti pesmu.
2. Izvuci slušalice (ili isključi Bluetooth na njima).
3. **Očekivano:** za sekundu-dve zvuk ide na zvučnike, a pesma svira dalje.
4. **U logu:** red `Izabrani audio uređaj (...) nije dostupan; zvuk ide na podrazumevani uređaj dok se ne vrati.`
5. Ponovo priključi slušalice.
6. **Očekivano:** zvuk se sam vraća u slušalice, bez ikakvog klika.
7. **U logu:** red `Izabrani audio uređaj (...) je ponovo dostupan; zvuk se vraća na njega.`

## 4. Isto, ali u pauzi

1. Izabrane slušalice, pesma svira. Pauziraj (C ili dugme Pause).
2. Izvuci slušalice, sačekaj par sekundi, pa nastavi pesmu (C).
3. **Očekivano:** zvuk ide na zvučnike od mesta gde je stao.
4. Pauziraj, priključi slušalice, nastavi.
5. **Očekivano:** zvuk je u slušalicama.

## 5. Uređaj koji nije priključen pri pokretanju

1. Izabrane slušalice. Zatvori VuknamP (Exit).
2. Izvuci slušalice, pa pokreni VuknamP i pusti pesmu.
3. **Očekivano:** zvuk ide na zvučnike.
4. Otvori Preferences > Sound > Output device.
5. **Očekivano:** izabrano je **„Naziv slušalica (not connected)“**, a ne Windows default. Izbor nije izgubljen.
6. Priključi slušalice: **očekivano** je da zvuk pređe u njih.

## 6. „Windows default“ prati Windows

1. Izaberi **Windows default**, Apply, pusti pesmu.
2. U Windowsu promeni podrazumevani uređaj (ikona zvučnika na traci zadataka > strelica pored glasnoće > izaberi drugi uređaj).
3. **Očekivano:** zvuk u VuknamP-u prelazi na novi podrazumevani uređaj, pesma svira dalje.

## 7. Dok je izabran određeni uređaj, Windows ga ne pomera

1. Izaberi zvučnike (po imenu, ne Windows default), Apply, pusti pesmu.
2. U Windowsu promeni podrazumevani uređaj na slušalice.
3. **Očekivano:** VuknamP i dalje svira na zvučnicima (ostali programi idu na slušalice).

---

## Ako nešto ne radi

Zapiši broj provere (npr. „3, korak 6“), šta si očekivao i šta se desilo, i pošalji poslednjih 30 redova loga. Ako je zvuk nestao potpuno, napiši i da li pomaže Stop pa Play.
