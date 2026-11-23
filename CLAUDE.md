# VukinamP

Pre svakog rada pročitaj `VukinamP-context.md`. To je glavni dokument projekta: zahtevi i funkcije, arhitektura, konvencije i stanje projekta (odeljak 9: šta je sve urađeno).

## Fajlovi konteksta
- `VukinamP-context.md`: šta program radi i kako je napravljen. Čita se uvek.
- `istorija-implementacije.md`: detalji svakog urađenog koraka (klase, odluke, merenja, testovi). Čitaj samo deo koji se tiče onoga na čemu radiš.
- `za-uraditi.md`: jedino mesto za buduće zadatke i otvorena pitanja. Nov zahtev koji se ne radi odmah upiši ovde; urađeno izbriši odavde.
- `precice-tastature.md`: spisak prečica koji korisnik menja; ažuriraj ga kad se prečice promene.

## Način rada
- Svih 34 koraka prvobitnog plana je urađeno. Sada se radi po zahtevima korisnika i po `za-uraditi.md`.
- Posle svake izmene pokreni `dotnet build VukinamP.slnx` i `dotnet test VukinamP.slnx`. Posao nije gotov dok build i testovi ne prođu.
- Kad build i testovi prođu, **sam napravi Git commit**, bez pitanja:
  - `git add -A`, pa `git commit`;
  - poruka na srpskom, kratak opis onoga što je urađeno (npr. `Show queue i u glavnom meniju`);
  - u commit uđu i izmene fajlova konteksta, ako ih ima;
  - ako build ili testovi ne prolaze, ne pravi commit;
  - ne radi `git push`, `git reset --hard`, `git rebase` ni brisanje grana bez izričitog zahteva.
- **Ne predlaži plan i ne traži potvrdu.** Samo uradi posao do kraja. Pitaj korisnika samo ako je nešto zaista nejasno ili dve opcije vode ka bitno različitim rezultatima i ne možeš razumno da odlučiš sam.
- Na početku rada pokreni `git status`. Ako postoje nesačuvane izmene, to je verovatno nedovršen prethodni rad (npr. istekao limit): pogledaj `git diff`, nastavi tu gde je stalo i ne počinji ispočetka niti brisati urađeno.
- Posle svake izmene ažuriraj kontekst: kratko u odeljku 9 `VukinamP-context.md` (i u odeljku 2 ako se menja ponašanje), detalje u `istorija-implementacije.md`. Ako se neka odluka promeni, ispravi je tamo gde je zapisana.
- Ne piši uputstva za ručnu proveru.
- Odgovaraj na srpskom.

## Izveštaj na kraju
Kratko: šta si uradio (i odluke koje si doneo sam), i šta bi po tebi trebalo da bude sledeće.
