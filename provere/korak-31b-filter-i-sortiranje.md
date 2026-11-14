# Provera koraka 31b: filter i sortiranje u plejlisti

Šta se proverava: polje za filter u prozoru plejliste i dugme za sortiranje desno od njega, koje odmah menja redosled plejliste, a pesma koja svira ostaje trenutna.

Prozor plejliste: dugme **PL** u glavnom prozoru (ili Alt+E). Dugme za sortiranje: desno od polja filtera (tri sve kraće crte sa strelicom). Isti izbor je i u meniju plejliste (dugme sa tri crtice dole levo) > **Sort**.

---

## 1. Filter

1. Otvori plejlistu sa više pesama. Ispod kartica je polje "Filter by title or artist (J)". **J** je prečica: iz liste te odmah prebaci u polje filtera, da možeš da kucaš bez miša.
2. Pritisni **J** (ili klikni u polje) i ukucaj deo naziva pesme (onako kako piše u listi: "Izvođač - Naslov").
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

---

## Ako nešto ne radi

Zapiši broj provere (npr. „2, korak 3“), šta si očekivao i šta se desilo, i pošalji poslednjih 30 redova loga (`%LOCALAPPDATA%\VuknamP\logs`).
