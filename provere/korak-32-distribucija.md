# Provera koraka 32: izdanje, prenosivi režim, "Save log…" i strana "Other"

Šta se proverava: izdanje koje radi bez instaliranog .NET-a, prenosivo izdanje (podaci pored programa), čuvanje dijagnostike u ZIP, folder logova i dva nova podešavanja (prioritet procesa, šta radi pri pokretanju).

Izdanje se pravi u korenu repozitorijuma, u PowerShell-u: `.\publish.ps1` (sa testovima) ili `.\publish.ps1 -SkipTests`. Rezultat je u folderu `artifacts\release`.

---

## 1. Pravljenje izdanja

1. U PowerShell-u, u folderu projekta, pokreni `.\publish.ps1 -SkipTests` (ako Windows odbije skriptu: `powershell -ExecutionPolicy Bypass -File .\publish.ps1 -SkipTests`).
2. **Očekivano:** na kraju piše veličina `VuknamP.exe` (oko 54 MB) i putanje dva ZIP-a: `VuknamP-0.9.0-win-x64.zip` i `VuknamP-0.9.0-win-x64-portable.zip`.
3. U folderu `artifacts\release\VuknamP-0.9.0-win-x64` su samo `VuknamP.exe`, `TagLibSharp.dll` i `THIRD-PARTY-NOTICES.txt`.
4. Desni klik na `VuknamP.exe` > Properties > Details: verzija 0.9.0.

## 2. Prenosivo izdanje (USB)

1. Zatvori VuknamP koji radi (nije obavezno, ali je ovako jasnije).
2. Raspakuj `VuknamP-0.9.0-win-x64-portable.zip` na USB ili u neki folder (npr. `D:\Test`). Unutra je folder `VuknamP` sa fajlom `VuknamP.portable`.
3. Pokreni `VuknamP.exe` iz tog foldera.
4. **Očekivano:** program se otvara sa praznom plejlistom (ne vidi tvoje plejliste, jer su one u instaliranom režimu). Pored exe-a se pojave folderi `logs` i `playlists` i fajl `session.json`.
5. Dodaj pesmu, promeni neko podešavanje, zatvori i ponovo pokreni iz istog foldera: pesma i podešavanje su tu. Pored exe-a je i `settings.json`.
6. Pokreni i svoj običan VuknamP: oba rade istovremeno (svaki sa svojim podacima).
7. Prebaci folder na drugi računar bez .NET-a (ako imaš): program radi isto.

## 3. Obično izdanje

1. Raspakuj `VuknamP-0.9.0-win-x64.zip` u neki folder (bez `VuknamP.portable`) i pokreni `VuknamP.exe` dok tvoj VuknamP ne radi.
2. **Očekivano:** vide se tvoje plejliste i podešavanja (isti podaci u `%LOCALAPPDATA%\VuknamP` kao program iz Visual Studija).

## 4. "Save log…"

1. Desni klik na glavni prozor > **Save log…**.
2. **Očekivano:** dijalog za čuvanje na radnoj površini, ime `VuknamP-log-<datum>-<vreme>.zip`. Klik na Save.
3. Natpis u glavnom prozoru "Log saved", a otvara se Explorer sa izabranim ZIP-om.
4. Otvori ZIP: `diagnostics.txt` (verzija, Windows, .NET, prenosivi režim, folder podataka, spisak fajlova), folder `logs` sa `.log` fajlovima, `settings.json`, `session.json`. Nema pesama ni keša.
5. Otvori `logs` u ZIP-u, najnoviji fajl: poslednji redovi su iz ovog trenutka (log je spušten na disk pre pakovanja).
6. Preferences (Ctrl+P): dole levo, pored **Defaults**, dugme **Save log…** radi isto.
7. Probaj da sačuvaš u folder bez prava upisa (npr. `C:\Windows`): poruka o grešci, program radi dalje.

## 5. "Open log folder"

1. Desni klik na glavni prozor > **Open log folder**.
2. **Očekivano:** Explorer otvara folder `logs` (u prenosivom izdanju onaj pored exe-a, inače `%LOCALAPPDATA%\VuknamP\logs`).

## 6. Strana "Other" u Preferences

1. Preferences > strana **Other**: dva podešavanja, **Process priority** (Normal) i **When VuknamP starts** (Do nothing).
2. Process priority: izaberi **Above normal**, pa Apply. Task Manager > Details > desni klik na `VuknamP.exe` > Set priority: označeno je "Above normal". Vrati na Normal i Apply: u Task Manageru je opet "Normal" (posle osvežavanja).
3. Zatvori i ponovo pokreni program sa "Above normal": prioritet je odmah "Above normal".
4. When VuknamP starts: izaberi **Start playing**, OK, zatvori program dok pesma svira, pa ga pokreni: pesma odmah kreće (od mesta gde je stala, ako je uključeno "Resume last track position on startup").
5. Sa "Start playing" uključenim, dvoklik na neki MP3 dok program ne radi (ako je uključeno "Associate audio files"): svira taj MP3, a ne poslednja pesma.
6. Vrati na **Do nothing**: posle pokretanja ništa ne svira dok ne pritisneš Play.

---

## Ako nešto ne radi

Zapiši broj provere (npr. „4, korak 3“), šta si očekivao i šta se desilo, i pošalji ZIP iz "Save log…" (ili poslednjih 30 redova loga).
