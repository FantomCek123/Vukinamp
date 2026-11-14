# Provera koraka 30: tray, uvek na vrhu, mute, sleep timer, spavanje, traka zadataka

Šta se proverava: ikona u tray-u i njen meni, skrivanje prozora u tray, "uvek na vrhu", Mute, sleep timer, da računar ne zaspi dok svira i dugmad u pregledu na traci zadataka.

Podešavanja: desni klik na glavni prozor > **Preferences…** (Ctrl+P) > strane **Windows** i **Player**.

Log: u Explorerovu traku za adresu upiši `%LOCALAPPDATA%\VuknamP\logs`, pa otvori najnoviji `.log` fajl.

---

## 1. Ikona u tray-u

1. Pokreni VuknamP i pusti pesmu.
2. **Očekivano:** u oblasti obaveštenja (desno na traci zadataka, možda pod strelicom ^) je ikona VuknamP-a (tamni kvadrat sa zelenim trouglom). Kad miš stoji iznad nje, piše naziv pesme.
3. Desni klik na ikonu: meni **Show VuknamP, Play/Pause, Previous, Next, Stop, Mute, Sleep timer, Exit**. Probaj Pause, pa Play, Next, Previous.
4. **Očekivano:** stavka "Pause" piše "Play" kad je pauzirano; komande rade kao dugmad u prozoru.

## 2. Minimizovanje u tray

1. Preferences > Windows > uključi **Minimize to tray**, OK.
2. Minimizuj glavni prozor (dugme _ ili klik na dugme na traci zadataka).
3. **Očekivano:** prozor nestaje i sa trake zadataka; muzika svira dalje.
4. Levi klik na ikonu u tray-u.
5. **Očekivano:** prozor se vraća na isto mesto, zajedno sa prozorom plejliste (ako je bio otvoren).
6. Isključi **Minimize to tray**: minimizovan prozor ostaje na traci zadataka.

## 3. Zatvaranje u tray

1. Preferences > Windows > uključi **Close to tray**, OK.
2. Klikni X (ili Alt+F4).
3. **Očekivano:** prozor nestaje, muzika svira dalje, ikona je u tray-u.
4. Vrati prozor (klik na ikonu), pa desni klik na glavni prozor > **Exit**.
5. **Očekivano:** program se zatvara. Isto radi **Exit** u meniju ikone.
6. Isključi **Close to tray**: X ponovo zatvara program.

## 4. Uvek na vrhu

1. Ctrl+A u glavnom prozoru (ili desni klik > **Always on top**).
2. Klikni na neki drugi prozor (npr. pregledač) preko VuknamP-a.
3. **Očekivano:** VuknamP i prozor plejliste ostaju iznad.
4. Preferences > Windows: **Always on top** je štikliran. Ctrl+A ponovo ga isključuje.
5. Zatvori i ponovo pokreni VuknamP sa uključenim: ostaje na vrhu.

## 5. Mute

1. Levo od PL je lampica sa zvučnikom (nije dugme); dok se zvuk čuje, svetli. Dok svira, pritisni **M** (ili desni klik > **Mute**).
2. **Očekivano:** zvuk nestaje, lampica se gasi, klizač glasnoće ostaje gde je bio.
3. Ponovo M: zvuk se vraća na istu glasnoću.
4. Uključi Mute, pa pomeri klizač glasnoće (ili točkić miša): Mute se isključuje.
5. Uključi Mute, zatvori i pokreni program: Mute je i dalje uključen.

## 6. Sleep timer posle vremena

1. Desni klik > **Sleep timer** > **Custom…**, upiši `1`, OK. Natpis kaže "Sleep timer: 1 min".
2. Otvori ponovo meni Sleep timer: stavka **Turn off** pokazuje preostalo vreme.
3. **Očekivano:** posle oko 50 sekundi zvuk se postepeno utišava (10 s), pa se pesma pauzira. Natpis: "Sleep timer ended".
4. Pritisni Play: pesma nastavlja od mesta gde je stala, normalnom glasnoćom.
5. Ponovi sa **Then exit VuknamP** izabranim u istom meniju: posle utišavanja program se zatvara.
6. Uključi timer, pa **Turn off** usred utišavanja: zvuk se odmah vraća.

## 7. Sleep timer posle pesme

1. Pusti pesmu, desni klik > Sleep timer > **After current track**.
2. **Očekivano:** pesma svira do svog kraja (bez pretapanja u sledeću), pa plejer stane.
3. Pritisni Play: kreće sledeća pesma, ne ista.
4. Sa **Then exit VuknamP**: program se zatvara kad se pesma završi.

## 8. Računar ne ide u spavanje

1. Preferences > Windows: **Prevent sleep while playing** je uključeno (podrazumevano).
2. Pusti muziku i otvori komandnu liniju kao administrator, pa upiši `powercfg /requests`.
3. **Očekivano:** pod **SYSTEM** se vidi `[PROCESS] ...\VuknamP.exe`.
4. Pauziraj i ponovi komandu: VuknamP više nije pod SYSTEM.
5. Napomena: Windows sam drži računar budnim dok bilo koji audio tok svira (red `[DRIVER] ... audio stream`), pa isključeno podešavanje ne garantuje spavanje dok muzika svira.

## 9. Dugmad na traci zadataka i naslov

1. Pređi mišem preko dugmeta VuknamP-a na traci zadataka.
2. **Očekivano:** u pregledu su dugmad **Previous, Play/Pause, Next**; srednje pokazuje Pause dok svira, Play kad je pauzirano. Naslov pregleda je naziv pesme.
3. Klikni ih: rade kao dugmad u prozoru.
4. U svetloj temi Windowsa znakovi su tamni, u tamnoj svetli.

---

## Ako nešto ne radi

Zapiši broj provere (npr. „6, korak 3“), šta si očekivao i šta se desilo, i pošalji poslednjih 30 redova loga.
