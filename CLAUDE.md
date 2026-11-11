# VuknamP

Pre svakog rada pročitaj `VuknamP-context.md`. To je glavni dokument projekta: zahtevi, arhitektura, konvencije i redosled implementacije (odeljak 10).

## Način rada
- Radi deo po deo, po koracima iz odeljka 10. Posle svakog koraka napiši šta je napravljeno i stani.
- Posle svake izmene pokreni `dotnet build VuknamP.slnx` i `dotnet test VuknamP.slnx`. Korak nije gotov dok build i testovi ne prođu.
- Kad build i testovi prođu, **sam napravi Git commit** za taj korak, bez pitanja:
  - `git add -A`, pa `git commit`;
  - poruka na srpskom, u obliku `Korak N: kratak opis` (npr. `Korak 4: kriva tranzicije i naglost prelaza`);
  - u commit uđu i izmene `VuknamP-context.md` i `CLAUDE.md`, ako ih ima;
  - ako build ili testovi ne prolaze, ne pravi commit;
  - ne radi `git push`, `git reset --hard`, `git rebase` ni brisanje grana bez izričitog zahteva.
- **Ne predlaži plan i ne traži potvrdu.** Samo radi korak do kraja. Pitaj korisnika samo ako je nešto zaista nejasno ili dve opcije vode ka bitno različitim rezultatima i ne možeš razumno da odlučiš sam. Sve odluke koje si doneo napiši u izveštaju na kraju koraka.
- Na početku svakog koraka pokreni `git status`. Ako postoje nesačuvane izmene, to je verovatno nedovršen prethodni rad (npr. istekao limit): pogledaj `git diff`, nastavi tu gde je stalo i ne počinji ispočetka niti brisati urađeno.
- Odgovaraj na srpskom.
- Ako se neka odluka promeni, ažuriraj `VuknamP-context.md`.

## Kraj svakog koraka (obavezno)
Svaki izveštaj o završenom koraku mora da se završi ovim blokom, tačno u ovom obliku:

**Sledeći korak:** broj i naziv koraka iz odeljka 10 (jedna rečenica o čemu je).
**Mod:** auto mode (uvek; plan mode se ne koristi).
**Nivo razmišljanja:** high za običan kod; xhigh za korake 6, 8, 12-16, 25; max se ne preporučuje.
**Model:** Opus 5.5 ako je preporučen xhigh, inače Sonnet 5.5.
**Komanda za korisnika:** `/clear`, pa `Uradi korak N`. Commit je već napravljen, korisnik ne treba da ga pravi.
