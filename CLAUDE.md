# VuknamP

Pre svakog rada pročitaj `VuknamP-context.md`. To je glavni dokument projekta: zahtevi, arhitektura, konvencije i redosled implementacije (odeljak 10).

## Način rada
- Radi deo po deo, po koracima iz odeljka 10. Posle svakog koraka napiši šta je napravljeno i stani.
- Posle svake izmene pokreni `dotnet build VuknamP.slnx` i `dotnet test VuknamP.slnx`. Korak nije gotov dok build i testovi ne prođu.
- Pre većih izmena predloži plan i sačekaj potvrdu.
- Odgovaraj na srpskom.
- Ako se neka odluka promeni, ažuriraj `VuknamP-context.md`.

## Kraj svakog koraka (obavezno)
Svaki izveštaj o završenom koraku mora da se završi ovim blokom, tačno u ovom obliku:

**Sledeći korak:** broj i naziv koraka iz odeljka 10 (jedna rečenica o čemu je).
**Mod:** auto mode, ili plan mode ako je korak veliki ili nosi arhitekturalne odluke (korak 6, 8, 11-16, 22-23).
**Nivo razmišljanja:** high za običan kod; xhigh za korake 6, 8, 12-16; max se ne preporučuje.
**Model:** Opus 5.5 ako je preporučen xhigh ili plan mode, inače Sonnet 5.5.
**Komanda za korisnika:** `/clear`, pa `Uradi korak N`.
