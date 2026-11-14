# Provera koraka 31b: filter i sortiranje u plejlisti

Šta se proverava: polje za filter u prozoru plejliste i dugme za sortiranje desno od njega, koje odmah menja redosled plejliste, a pesma koja svira ostaje trenutna.

Prozor plejliste: dugme **PL** u glavnom prozoru (ili Alt+E). Dugme za sortiranje: desno od polja filtera (tri sve kraće crte sa strelicom). Isti izbor je i u meniju plejliste (dugme sa tri crtice dole levo) > **Sort**.

---

## 1. Filter

1. Otvori plejlistu sa više pesama. Ispod kartica je polje "Filter by title or artist".
2. Klikni u polje i ukucaj deo naziva pesme (onako kako piše u listi: "Izvođač - Naslov"). Taster J više ništa ne radi.
3. **Očekivano:** lista prikazuje samo pesme čiji naziv sadrži tačno taj tekst; brojevi ispred pesama ostaju brojevi iz cele plejliste (npr. 3, 7, 12). Vreme dole desno je i dalje za celu plejlistu.
4. Razmak se računa strogo: `all` nalazi i "Smallville", a `all ` (sa razmakom na kraju) samo "all" iza koga je razmak.
5. Probaj bez kvačica: `dorde` nalazi "Đorđe", `cevapi` nalazi "Ćevapi".
5. Dok kucaš u polju, slova kao Z, X, C ne puštaju muziku (to su sada slova), a strelice levo/desno pomeraju kursor u polju.
6. **Enter** u polju: pušta se prva prikazana pesma.
7. Strelica dole: prelaziš u listu; dvoklik ili Enter pušta izabranu, Q je dodaje u queue, Delete je uklanja iz plejliste.
8. Probaj da prevučeš pesmu na drugo mesto: dok je filter uključen, premeštanje ne radi (namerno).
9. **Esc**: filter se briše i vide se sve pesme. Ukucaj nešto što ne postoji: piše "No tracks match the filter. Esc clears it."

## 2. Sortiranje

1. Pusti neku pesmu iz sredine plejliste.
2. Klikni dugme za sortiranje desno od filtera > **Sort by title**.
3. **Očekivano:** plejlista se odmah preuredi po naslovu ("2" pre "10"), pesma koja svira nastavlja bez prekida, i dalje je istaknuta, a lista se pomeri tako da je ona prvi vidljiv red.
4. Pritisni Next (B) bez shuffle-a: svira pesma koja je posle nje u novom redosledu.
5. Probaj i **Sort by artist**, **file name**, **path and file name**, **length**, **Reverse list** i **Randomize list**.
6. Zatvori i ponovo pokreni VuknamP: plejlista je u novom redosledu (sortiranje je trajno).

## 3. Prevlačenje između plejliste i queue-a

1. Meni plejliste > **Show queue** (queue mora da se vidi ispod liste).
2. Izaberi jednu ili više pesama u plejlisti i prevuci ih mišem u queue.
3. **Očekivano:** dok vučeš preko queue-a, u njemu se vidi linija gde će pesme ući; kad pustiš, pesme su u queue-u na tom mestu, a plejlista je ista.
4. Prevuci pesmu iz queue-a nazad u plejlistu (na neko mesto u listi).
5. **Očekivano:** pesma izlazi iz queue-a; ako nije bila u plejlisti, dodaje se na to mesto (ako jeste, premešta se tamo).
6. Uključi filter i prevuci pesmu iz filtrirane liste u queue: radi i tada.
7. Dok vučeš preko liste ili ispod nje, lista se ne pomera sama (pomeraš je točkićem).
8. Prazan queue piše samo "Queue is empty".

## 4. Ctrl+Z (vraćanje izmena)

1. Ukloni pesmu iz plejliste (Delete), pa dodaj neku u queue, pa sortiraj plejlistu.
2. Pritisni **Ctrl+Z** tri puta (u glavnom prozoru ili u plejlisti), sa malim razmakom.
3. **Očekivano:** prvo se vraća redosled pre sortiranja, pa queue bez dodate pesme, pa uklonjena pesma; natpis kaže "Undo: last playlist change undone". Kad nema više šta da se vrati: "Nothing to undo".
4. Ubaci više pesama u queue odjednom (izaberi više pa Q): jedan Ctrl+Z ih sve vraća.
5. "Clear all" iz menija, pa Ctrl+Z: plejliste i queue se vraćaju.
6. Ctrl+Z ne vraća glasnoću, pesmu koja svira ni ostala podešavanja; posle ponovnog pokretanja programa istorija je prazna.

---

## Ako nešto ne radi

Zapiši broj provere (npr. „2, korak 3“), šta si očekivao i šta se desilo, i pošalji poslednjih 30 redova loga (`%LOCALAPPDATA%\VuknamP\logs`).
