# VAZHDIMI – ku kemi mbetur (për seancën Claude Code në PC)

Ky skedar i jep seancës së re në kompjuterin e Urimit gjithë kontekstin e punës së bërë në cloud.
Lexo edhe `README.md`, `docs/KOLONAT_MODELET.md` dhe `docs/STAFAT_EUROKODI.md`.

## Rregullat e punës me Urimin (VAEKU)

- Përgjigju gjithmonë **në shqip**.
- **Mos bëj PDF** pa të thënë ai ("mos bëj pdf pa të thënë unë").
- Çelësi i MIDAS API (`midas_api_tools\.env`, `MAPI_KEY`) **nuk shfaqet asnjëherë**.
- Pa commit/push pa e kërkuar ai.
- Stili i armimit: skill-i `vaeku-armimi-revit`.
  - Vetëm **stafa të mbyllura** (asnjë lidhëse me një këmbë).
  - Pak diametra.
  - Shufrat ≤ 12 m.
  - Gjatësitë dalin shumëfish i 5 cm.
- Punojmë element pas elementi. Tani jemi te **kolonat**.

## Dosja

```
Desktop\VAEKU_Plugin\
  01_Kodi\VaekuCad      burimi (VaekuCad.sln): Vk.Core (rregullat, kontrolli, fletët), Vk.Cad (AutoCAD), Vk.Preview, testet
  02_Instalimi          si ndërtohet dhe ngarkohet në AutoCAD
  03_Dokumentet         README dhe katalogët
  04_Fletet_shembull    fletët SVG/PNG të modeleve demo
  05_Kontrolli          kontrolli dhe prerja e demove
```

**Kodi mbahet në GitHub:** https://github.com/tatinoka92-prog/VaekuCad (dega `main`).
Puna në cloud dërgohet atje. GitHub e ndërton pluginin vetë në Windows dhe e boton te
Releases → `latest` (`VaekuCad.bundle.zip`). Instalimi pa .NET SDK është te README, "Ndërtimi dhe instalimi".

Në PC: puno brenda klonit të repos (ose `01_Kodi\VaekuCad`). Për ta ndërtuar vetë duhen .NET 8 SDK dhe AutoCAD 2025 (AutoCAD.NET 25).

```powershell
dotnet build VaekuCad.sln -c Release
dotnet test  tests\Vk.Core.Tests -c Release
dotnet run --project src\Vk.Preview -- modelet dalja\     # fletët e të gjitha modeleve pa AutoCAD
```

Ngarkim në AutoCAD: `NETLOAD` → `src\Vk.Cad\bin\Release\net8.0-windows\VaekuCad.dll` (ose bundle-i, shih README). Nëse ribbon-i s'del: `VKRIBBON`.

## Çfarë është bërë te kolonat

- **Format:**
  - drejtkëndësh, rreth, ovale, poligon, L/T/+/U;
  - L me kënd jo 90° (60°/120°/135°, stafa trapez dhe gradët në prerje);
  - reduktimet në kat;
  - kapiteli dhe pllaka e trashësimit;
  - **e zbrazët** (dy unaza shufrash, stafë e jashtme, stafë rreth vrimës dhe lidhëse të mbyllura);
  - **çelik–beton** (HEA/HEB/IPE i mbështjellë, kontrollet EN 1994);
  - **spiralja** (nga rrotulla, një copë për zonë);
  - **kolona mbi tra transferues** (ankorim me këmbë në tra).
  - Gjithçka përshkruhet te `docs/KOLONAT_MODELET.md` §4a.
- **Stafat:**
  - zonat lcr, mes, mbivendosje dhe nyje;
  - në mbivendosje s ≤ min(h/4; 100) dhe Ast ≥ s·dbL/50 (EC8 5.6.3);
  - stafa e parë 50 mm (praktikë).
- **Sizmika:**
  - NEd nga MIDAS (N_Ed/Pu/Axial/Fx te tabela e projektimit);
  - νd ≤ 0.65/0.55;
  - ngujimi i plotë α·ωwd;
  - kolonë e fortë – tra i dobët ΣMRc ≥ 1.3ΣMRb, me shtim automatik hekuri;
  - prerja nga kapaciteti;
  - DCH: Ø stafe ≥ 0.4dbL, lcr ×1.5 në dy katet e poshtme, nyjet Vjhd dhe Ash;
  - lehtësimi i nyjes kur trarët hyjnë nga katër anët.
- **Fleta K-K:** si Union Bank, A2, ngritja 1:50, prerjet 1:20, tabela, përmbledhja, vendndodhja.
- **Prerja K-PR-01:** shufra 12 m, firo ≈ 0.2%.

## Çfarë mbetet (radha e propozuar)

1. **Provat në PC** (qëllimi kryesor):
   1. Ndërto dhe ngarko në AutoCAD 2025 (ribbon, ikona, paleta e kontrollit).
   2. `VKIMPORT` me `vk_cad.json` nga Revit dhe `raw` nga MIDAS (projekti TEST1).
   3. `VKFLETA` / `VKKOLONA` / `VKPRERJA`; krahaso fletët me Union Bank.
   4. Kontrollo që MIDAS jep N_Ed te tabela e kolonave (përndryshe νd dhe α·ωwd nuk kontrollohen; log-u e thotë).
2. Modelet që mbetën pa bërë:
   - **kolona e pjerrët**: boshti i pjerrët, shufrat sipas boshtit, stafat;
   - **kolona me konsol**: EC2 Aneksi J.3, lidhja kryesore me sythe, lidhëse ≥ 0.25·As,main kur ac ≤ 0.5hc.
3. Të voglat në fletë:
   - grepat e stafave alternojnë qoshen nga stafa në stafë;
   - brinjët e skicave rrumbullakosen në 5 mm;
   - shënimi i mbivendosjes së rrethit max(150; 25Øst) shkruhet "praktikë";
   - kolonë opsionale me kodin e formës BS 8666.
4. Elementet e tjera (pas kolonave): fletët e trarëve K-B, mureve K-M, soletave K-S dhe themeleve K-TH.

## Shënime teknike

- Rregullat janë te `src/Vk.Core/Rules/`:
  - `Urim.cs` (parametrat, mund të mbishkruhen me `vk_rregullat.json`);
  - `ColumnDesign.cs`, `SectionDesign.cs`, `ColumnDetailer.cs`;
  - `Capacity.cs` (MRc, MRb, VEd, nyjet).
- Kontrolli është te `src/Vk.Core/Checks/Checker.cs`. Fletët janë te `src/Vk.Core/Drawing/ColumnSheet.cs` dhe `Blocks.cs`.
- Demo-t janë te `src/Vk.Core/Sources/Demo.cs`:
  - `Build` = ndërtesë 7 kate;
  - `Models` = një kolonë për çdo model, rreshtat A–F.
- Para çdo dorëzimi: `dotnet test` (të gjitha jeshile) dhe `modelet` me "0 nuk kalojnë". Shiko fletët si figurë.
- **Gjendja te dorëzimi nga cloud-i (22.12.2026):**
  - 100/100 teste;
  - `modelet`: 109 kolona kalojnë, 0 nuk kalojnë, 21 fletë;
  - në DCH vetëm kolona e zbrazët demo E/1 del VEd > VRd,max në drejtimin pa trarë (duhet seksion më i madh; s'është gabim i pluginit).
