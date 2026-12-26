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
  - **kolona mbi tra transferues** (ankorim me këmbë në tra);
  - **kolona e pjerrët** (shufrat sipas boshtit, stafat horizontale me hap s·cosθ);
  - **kolona me konsol** (EC2 J.3: sythe U, lidhëse k1/k2, nyjet, pamja dhe plani 1:20).
  - Gjithçka përshkruhet te `docs/KOLONAT_MODELET.md` §4a.
- **Pamja (dhjetor 2026):** shufrat kat për kat (l0 ≈ 1 m mbi soletë, pa mbivendosje në mes të kolonës), krehri i stafave me zonat djathtas kolonës, zinxhiri ku fillon e mbaron çdo shufër; opsioni Objekti D me grupe ○ ◐ (`columnVertStagger`) – `docs/KOLONAT_MODELET.md` §4c.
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
- **Analiza në plugin (dhjetor 2026):**
  - `VKMIDAS` merr forcat BEAMFORCE të kolonave (CBC, ose CB) te `raw/FORCAT_KOLONAT.json`.
  - `Rules/ColumnAnalysis.cs`: deformimet, konturi biaksial, imperfeksioni, rendi i dytë, As,nev, propozimi i seksionit.
  - As,nev i MIDAS-it ruhet te `Requirement.MidasAs`; `AsLong` merr vlerën e pluginit.
  - Seksioni ndryshohet në dritare (`ManualSpec.Section`; `Element.SrcB/SrcH` mbajnë përmasat e modelit).
  - Këmbët e stafave sipas b/h: `ManualSpec.LegsB/LegsH` → `ColumnDesign.ByLegs`, vetëm çifte të mbyllura.
- **Fleta K-K:** si Union Bank, A2, ngritja 1:50, prerjet 1:20, tabela, përmbledhja, vendndodhja.
  - Skicat e stafave janë blloqe "stafaN", një për çdo lloj stafe.
  - Blloqet fshihen me Delete (`SheetOptions.Hidden`); zgjedhja e grupit dhe rreshtimi: `Drawing/SheetAlign.cs` + `SheetView` (`_sel`, `Align`), kthimi `SheetOptions.Snapshot/Restore`; vijat e holla `SheetPainter.Thin`.
  - Raporti teknik Word (`src/Vk.Core/Report`, `MidasProva raport <dosja>`; `docs/MODULI_MODELI.md`, kapitulli 11). Dritarja: Eksporto projektin → Raporti teknik (`ReportWindow`, `ReportOut`); Claude: `export_report`.
  - Excel (`VKEXCEL`, Studio: Eksporto projektin → Excel, `ExcelOut`): `Schedule/ConcreteTakeoff.cs` (m³ dhe kallëp pa dyfishime), `QuantityBook.cs` (fletët), `Xlsx.cs` (shkruesi pa librari); teste `ConcreteTakeoffTests`, `QuantityBookTests`.
  - Design zgjedh elementet (`Sheet.Owners`, `VKKOLONACAD` → "K1,K3").
- **Prerja K-PR-01:** shufra 12 m, firo ≈ 0.2%.

## Çfarë mbetet (radha e propozuar)

1. **Provat në PC** (qëllimi kryesor). Ndiq **[TESTI_REAL.md](TESTI_REAL.md)** hap pas hapi.
   - Përpara çdo vizatimi: `VKPROVA` (ose mjeti MCP `self_test`). Kalon armimin, kontrollin dhe të gjitha fletët pa
     vizatuar, dhe tregon fazën ose fletën që dështon, me rreshtin e kodit.
   - Përditëso `revit/vk_cadexport.cs` në dosjen e moduleve të Revit-it, sepse precizioni u rrit në 0.001 mm.
   - Modelet e rrotulluara ose në koordinata shtetërore drejtohen vetë (`Vk.Core/Frame.cs`). Elementet e
     pavlefshme hiqen me `KUJDES` (`Pipeline.Validate`).
   1. Ndërto dhe ngarko në AutoCAD 2025 (ribbon, ikona, paleta e kontrollit).
   2. `VKIMPORT` me `vk_cad.json` nga Revit dhe `raw` nga MIDAS (projekti TEST1).
   3. `VKKOLONA` / `VKMUR` (dritarja e komponentëve → DESIGN), `VKFLETA`, `VKPRERJA`; krahaso fletët me Union Bank.
   4. Kontrollo që MIDAS jep N_Ed te tabela e kolonave (përndryshe νd dhe α·ωwd nuk kontrollohen; log-u e thotë).
2. Modelet e kolonave: të gjitha të bëra. Mbetet leximi i konsolave dhe kapiteleve nga eksporti i Revit-it.
3. Të voglat në fletë: të bëra (grepat alternojnë, brinjët 5 mm, "praktikë", kodi BS 8666 opsional; shih `docs/KOLONAT_MODELET.md` §4b).
4. **Muret (K-M): të bëra** – `VKMUR` / `draw_walls`, preview `muret`. Kafazi: prerjet 1:25 që mbushin fletën me radhë + çdo mur në fletën e vet; vendndodhja gjithmonë në cepin poshtë djathtas; stili i armimit VAEKU (horizontalet shpërndarëse, stafa të mbyllura vetëm te takimet dhe skajet, kthim 90° në majë, arkitra me kthime); mënyra e Objekti D (horizontalet e thyera, vertikalet kat për kat si te kolonat me zinxhirin ku fillon dhe mbaron çdo shufër (grupet ○ ◐ ● me copa 3/4/6 m mbeten opsion), fleta K-11, prerjet e kafazit K-15); pamja 1:50 përcakton formatin, një prerje për çdo kat (edhe kolonat), fletët e prerjeve horizontale; prova me dy ashensorë (`--ashensore 2`, `--ndare`); muret e tjera një për fletë; bazamenti një fletë tip me detajin e izolimit dhe tabelat për të gjitha muret. Mbeten: provë në AutoCAD, hapjet nga Revit (`wall.FindInserts` te `revit/vk_cadexport.cs`), muret te prerja K-PR.
5. **Trarët (K-B): të bëra** – `VKTRA` / `draw_beams`, preview `trare` (`--trare-info` jep linjat, hapësirat dhe copat). Mënyra e Objektit D (K.30–K.35):
   - copat çdo dy akse, vizatuar shkallë-shkallë jashtë traut derisa të mbulohet trau;
   - mbivendosja poshtë mbi aks, sipër në mes të hapësirës;
   - shtesat 0.3·L nga aksi; kthimet në skaje;
   - ndryshimi i lartësisë me ankorim te faqja e largët;
   - stafat Ø8/10–20, dhe ≤ 7.5 cm te mbivendosjet (EC8 5.6.3(4));
   - Ø nëpër nyje (EC8 5.6.2.2(2), νd nga kolona);
   - prerjet 1:20, tabela, vendndodhja;
   - fletët si Objekti D K.30/K.31 (Urimi): trarët majtas me ≤ 2 hapësira në rresht dhe pjesa tjetër poshtë, prerjet dhe specifikimi i stafave në mes, tabelat djathtas; krehri nën tra; disa trarë në një fletë kur nxënë; trau shumë i gjatë vazhdon në fletën tjetër (`--gjate`);
   - Urimi punon me DCM: 2Ø14 vetëm te DCH (`beamMin2d14`);
   - kontrolli për çdo hapësirë.

   Rregullat dhe kërkimi janë te `docs/TRARET_MODELET.md` (§0 = çfarë bën kodi). Mbeten:
   - provë në AutoCAD;
   - konfirmimi i Urimit për kthimin lart të shufrave poshtë në skaje;
   - T/L me soletën, trau i lartë, hapjet, përdredhja, trarët te K-PR.
6. **Planet e strukturave (K-SP): të bëra** – `VKPLAN` / `draw_plans`, preview `planet` dhe `organike`. Rregullat dhe llojet e soletave: `docs/PLANET_SOLETAT.md`.
   - Pamja dhe ngjyrat e Union Bank K-KP-07.
   - Shkalla: gjithmonë 1:100, fleta sipas planit; 1:150/1:200 në A0 vetëm kur nuk nxë.
   - Katet bien saktë njëri mbi tjetrin: të gjitha planet në të njëjtin format dhe pozicion, me kornizën e përbashkët të akseve.
   - Kuotat e jashtme nisin 2 m larg objektit; legjenda mbi çelësin e kuotave, djathtas poshtë; pa tabelë elementesh.
   - Rastet: shkallët, rampa, pishina, soletat në kuotë tjetër (−0.15), panelet e ulura, traveta, elementet nën soletë (të fshehura), plani TIP.
   - Plani organik: akset radiale me këndet në grade, akset harkore me rrezet, zinxhiri sipas rrezes, skaji i lirë, kafazi i rrotulluar.
   - Eksporti i Revit-it: shkallët (krahët dhe pushimet) dhe akset harkore.

   Mbeten: provë në AutoCAD dhe me model nga Revit-i.
7. **Armimi i soletave dhe i radierit (K-S, K-TH): i bërë** – `VKSOLETE` / `draw_slabs`, preview `planet`, `organike` dhe `soletat` (`soletat.txt`, `--gjurmo`). Rregullat: `docs/PLANET_SOLETAT.md` §0b; katalogu R1–R62: `docs/SOLETAT_ARMIMI.md`.
   - Baza është plani K-SP (e njëjta kornizë, katet njëri mbi tjetrin), 1:100; një fletë për kat × rrjetë × drejtim; tabela e hekurit sipër legjendës, legjenda mbi çelësin.
   - Panelet, skajet (mbështetje, vazhdim, buzë, i lirë, hapje), momentet EC2, As nga MIDAS kur jep më shumë, rrjeta minimale Ø8/20.
   - Rrjetat nga trari në tra me këmbë, gjatësi me numra fiks, > 12 m me bashkime të zhvendosura, shtesat sipër, 2Ø12 rreth hapjeve, L=var te format organike.
   - Soleta pa trarë: shiritat (Aneksi I), shtesat sipër mbi kolona, integriteti, shpimi me dendësim të hekurit dhe kunja me kokë (SHn, tabela e kontrollit).
   - Kapitelet dhe pllakat e trashësimit (KPn): shpimi brenda/jashtë kokës, shiriti sa pllaka, rrjeta e pllakës me U, detaji 1:25.
   - Soleta transferuese: brezat poshtë nën kolonat e transferuara, rrjetat 9.7, prerja në brez, shpimi nën kolonë, shënimet EC8.

   Mbeten: provë në AutoCAD; hapjet afër kolonave te soletat pa trarë; travetat.
7b. **Themelet** (`docs/THEMELET_MODELET.md`).
   - **Gropa e ashensorit: e bërë.** Kodi: `PitDesign` + `PitSheet`, me `VKSOLETE` / `draw_slabs`. Preview: `muret`, `muret --ashensore 2`, `muret --ashensore 2 --ndare`.
     - U-X/U-Y sipër e poshtë, sythe në anësoret (sa fundi, më të trasha se kafazi), gjatësoret, kalorësit.
     - Muri ndarës te dy ashensorë ngjitur.
     - Fleta A2 horizontale si K.06: sipër plani, prerjet e betonit, skicat dhe tabelat; poshtë prerjet e armimit me shufrat e shpalosura.
   - **Radieri: i bërë.** Kodi: `SlabDesign` (blloku 3c) + `SlabSheet` (`RaftDetail`). Preview: `radieri`, `muret`, `soletat`.
     - Soletë pa trarë e përmbysur nën q = max(100, ΣN/A); rrjetat e njëjta poshtë e sipër.
     - Shtesat poshtë nën kolona (0.30·l) dhe nën mure; shpimi me reaksionin e tokës (EC2 6.4.4(2)), tabela te fleta e poshtme X.
     - Kalorësit Ø16/Ø20/Ø22, 1 copë/m², rresht në tabelën e fletës së sipërme X; detaji i skajit 1:20 në çdo fletë.
   - **Pilotat dhe kokat mbi pilota: të bëra.** Kodi: `PileDesign` + `CapDesign` (`Rules/PileDesign.cs`) + `PileSheet`, me `VKSOLETE` / `draw_slabs`
     (`load_demo piles=true`). Preview: `pilotat`. Testet: `PileTests`.
     - Njohja nga Revit (kolona/familje themeli "PILOT/PILE", cilindrat brenda "Pile Cap") dhe MIDAS (kolona nën nivelin më të ulët).
     - Pilota: As tab. 9.6N, ≥ 6Ø16, gjysma poshtë 10D kur mjafton; kafazi në copa të barabarta ≤ 12 m me l0; spiralja e dendur 2D nën kokë;
       unazat, distancuesit, tubat sonikë; NRd me diametrin e reduktuar.
     - Koka: shtylla–tërheqëse (θ ≥ 40°, nyjet, prerja), brezat mbi vijat e pilotave, 3 pilota me breza anësore, As,min për drejtim,
       rrjeta U dhe kurora; kokat e njëjta edhe të rrotulluara janë një tip.
     - Fletët A2 horizontale (A1 kur nuk nxë): pilotat 1:50 + 1:20, kokat 1:25; plani K-SP me pilotat e fshehura dhe rombin KKn.
     - "1 % në kokë" (NTC) nuk u konfirmua: është opsion (`PileHeadRho`), jo rregull.
   - **Themelet e veçuara, shiritat dhe trarët lidhës: të bëra.** Kodi: `Footings` + `FootingDesign` (`Rules/FootingDesign.cs`) + `FootingSheet`,
     me `VKSOLETE` / `draw_slabs` (`load_demo footings=true`). Preview: `themelet`. Testet: `FootingTests`.
     - Njohja: themel me 1–4 kolona, shirit nën mure (edhe `WallFoundation` nga Revit), trarët në nivelin e themelit → lidhës TLn.
     - Toka me B′·L′ (EC7), themeli i veçuar / i përbashkët / ekscentrik me tra balancues, përkulja 0.15c, prerja, shpimi i prerë nga skajet,
       fitilat në shtypje; trarët lidhës ρ ≥ 0.4 % + forca EC8-5, MIDAS më vete (`MidasReq`).
     - Fletët A2H: plani dhe prerjet 1:25 për tip, prerja tip e shiritit 1:20, tabelat; tipet mbushin fletën me rreshta.
     - Rregullat e tokës te `Urim.cs`: `SoilAllow` 200 kN/m², `GroundType` "C", `SeismicAg` 0.25, `GroundLevel` −0.15.
   - **Mbeten:**
     - pilotat dhe shiritat: provë me familjet "Pile Cap" dhe `WallFoundation` të Revit-it dhe në AutoCAD;
     - trarët e themelit (T i përmbysur) nën rreshtat e kolonave.
7c. **Armimi live dhe hekurat me dorë: të bëra.** Kodi: `Vk.Core/Edit/RebarEditor.cs` (`EditSession`), `Edit/DrawnBars.cs`, `Vk.Cad/EditorPalette.cs`, `EditCommands.cs`. Testet: `EditorTests`, `DrawnBarTests`. Preview: `redaktori`.
   - Kliko kolonë/tra/mur/soletë/themel në fletë ose plan → paleta djathtas: fushat me vlerën e pluginit, prerja live, kontrollet EC2/EC8/MIDAS, KALON/NUK KALON; "Zbato dhe rivizato", "Rikthe automatikun". Shtrirja: ky kat / të gjitha katet, ky element / i gjithë tipi.
   - Shenjat `lloji:id@shkalla` në XData të çdo entiteti (`Prim.Ref`, `Drawing.Tag`); `p.Chosen` mban zgjedhjen e pluginit në të njëjtin format si vlerat me dorë (`ManualFile.Edits`).
   - `VKHEKURVIZ`: PLINE → hekur (shkalla dhe elementi nga entiteti më afër, Ø, sasia ose hapi), forma, L në 5 cm, kodi BS 8666, etiketa `(101) …`, tabela e fletës, paleta, prerja 12 m. MCP: `edit_rebar`.
   - Mbeten: provë në AutoCAD (paleta WPF dhe klikimi vetëm të përpiluar këtu).
8. **Shkallët K-SH: të bëra për krahët e drejtë me pushime.** Kodi: `Vk.Core/Rules/StairDesign.cs`, `Drawing/StairSheet.cs`, `Pipeline.StairSheets`. Testet: `StairTests`. Preview: `shkallet`. AutoCAD: `VKSHKALLE`; MCP: `draw_stairs`; redaktori: `shkallë:id` (kryesoret, sipër, shpërndarëse).
   - Pllaka e thyer EC2 me ngarkesë në dy nivele, l/d dhe VRd,c, gjunjët me kryqëzim + lbd, 2Ø8 te gjunjët, krahu mbi radier me ankorim të drejtë.
   - Fleta A1 si RUBINI K-SH-04: prerjet 1:25 me hekurat e shpalosur, plani 1:50, prerja tërthore 1:20, tabelat; një tip në fletë, katet e njëjta ×n.
   - Mbeten: shkallët L, tërthore, konsol, helikoidale; provë me shkallët e Revit-it.
9. **Rampat K-RA: të bëra për rampat e drejta.** Kodi: `Vk.Core/Rules/RampDesign.cs`, `Drawing/RampSheet.cs`, `Pipeline.RampSheets`. Testet: `RampTests`. Preview: `rampa`. AutoCAD: `VKRAMPE`; MCP: `draw_ramps`; redaktori: `rampë:id` (kryesoret, sipër, shpërndarëse).
   - Plani i pjerrët nga konturi, skema tërthore/gjatësore/mbi tokë, skajet (radier, soletë, mbështetje, i lirë), Mhap/Mmb, VRd,c, plasaritja tab. 7.3N.
   - Fleta: prerja gjatësore 1:50, plani 1:100, prerja tërthore dhe detajet 1:20, tabelat; K-S nuk e armon më rampën (shënim).
   - Mbeten: rampat e lakuara, kanali i kullimit, rampat me disa plane; provë me Revit-in.
10. **Pishinat K-PI: të bëra për vaskën drejtkëndëshe në tokë.** Kodi: `Vk.Core/Rules/PoolDesign.cs`, `Drawing/PoolSheet.cs`, `Pipeline.PoolSheets`. Testet: `PoolTests`. Preview: `pishina`. AutoCAD: `VKPISHINE`; MCP: `draw_pools`; redaktori: `pishinë:id` (vertikale ujë, vertikale dhé, horizontale, fundi poshtë, fundi sipër). Klikimi i një muri të pishinës në plan hap pishinën.
   - EN 1992-3 klasa 1: rastet A (bosh + dhé) dhe B (plot), As,min kundër ngurtësimit, plasaritja nga pengimi dhe nga përkulja ≤ wk1, VRd,c, UPL me ujë nëntokësor.
   - Fitilat L, rrjeta e sipërme me këmbë lart, pjerrësime 15×15 me shufra të përkulura, qoshet me U 60Ø, maja U + 2Ø12, kicker me kordon hidrofil.
   - Fleta A2H: prerjet a-a/b-b 1:25, plani 1:50, detajet D1 (qoshja) dhe D2 (nyja mur–fund) 1:10, tabelat dhe shënimet. Muret e pishinës dalin nga K-M, fundi nga K-S (shënim).
   - Mbeten: pishina e varur (vetëm paralajmërim), kanali i tejderdhjes, shkallët e brendshme, format jo drejtkëndëshe; provë me Revit-in.
11. **Soletat me traveta K-ST: të bëra për panelet drejtkëndëshe.** Kodi: `Vk.Core/Rules/JoistDesign.cs`, `Drawing/JoistSheet.cs`, `Pipeline.JoistSheets`, demo `Demo.Joists()`. Testet: `JoistTests`. Preview: `travetat` (`--planet` për demon e planeve). AutoCAD: `VKTRAVETA`; MCP: `draw_joists`; redaktori: `traveta:id` (poshtë, sipër, rrjeta).
   - Brinja si tra T me b = i: M+ /8, /11, /16, M− /9, /11 dhe skaji monolit; të kryqëzuarat me Marcus; Poz. 1 traveta (2Ø10), Poz. 2 shtesa, Poz. 3 lidhëse 1Ø12, Poz. 4 monkonat, Poz. 5 rrjeta, Poz. 6 brinjët shpërndarëse; brezi i plotë ku VEd > VRd,c; l/d × 0.8.
   - Fleta: prerja tip 1:5, detajet 1:10, prerjet gjatë brinjëve 1:20, tabela e brinjëve dhe e hekurit, plani i tipeve poshtë djathtas. Katet me të njëjtat panele: një fletë (×n).
   - Mbeten: konsolat me traveta, hapjet brenda panelit, muret ndarëse mbi soletë, kasetonët mbi kolona, panelet jo drejtkëndëshe; provë me Revit-in.

## Shënime teknike

- **Dritarja e komponentëve (`VKKOLONA`, `VKMUR`):**
  - Vk.Core: `Edit/Components.cs` (lista me gjendjen dhe fletët e një elementi), `Prim.Blk` + `Drawing.Blocks` (çdo bllok i
    faqosjes ka emër: pamja, prerja1, tabela, permbledhje, vendndodhja, nyja N1, arkitra …), `Sheet.Key`,
    `SheetOptions.Moves` / `MoveBlock` / `Apply` (zhvendosjet me dorë në `vk_fletet.json`), `EditSession.Current`
    (projekti me ndryshimet e panelit, pa prekur atë live). Testet: `ComponentWindowTests`.
  - Vk.Core (paneli i kolonës): `Edit/ColumnPanel.cs` (`ColumnPanelData`: katet, shufrat, format e stafave, zonat e
    krehrit, mbivendosja, këmba/maja, kontrollet, rezerva), fushat e reja te `RebarEditor` (hapi mbivendosje, hapi lart,
    forma, mbivendosja, te themeli, te maja; shtrirja "katet me të njëjtin seksion", "i gjithë tipi"), `EditSession.ApplyTo`
    (shkruan te projekti dhe kthen kolonat për rikontroll), `ManualSpec` (SLap, STop, Ties, LapDia, Foot, Top),
    `Components.Csv` dhe `Components.Rebar3D`. Testet: `ColumnPanelTests`, `WindowFlowTests`.
  - Vk.Cad: `ComponentWindow.cs` (mockup-i: koka me skedat dhe dritat, lista me filtrat, Fleta/Pamja/Prerjet/3D,
    FLETA DHE SHKALLA, Ruaj / Eksporto / Design → `VKKOLONACAD` / `VKMURCAD`). Puna bëhet në sfond, një nga një
    (`Post`, nivelet Open/Update/Sheets/Hint, "e fundit fiton"), mbi `RebarEditor.Clone`; projekti live preket vetëm
    nën `Session.Gate` (edhe komandat dhe `McpBridge` e marrin). `ColumnPanelView.cs` (paneli + `Ui`), `Rebar3DView.cs`,
    `SheetView.cs` (fleta si figurë, rivizatim i mprehtë pas 140 ms), `EditorView` për muret.
  - MCP: `open_window`, `move_block`. Për trarët, soletat dhe planet do të shtohet një `kind` i ri te `Components`.

- **Skedari `.vaeku`, ruajtja automatike dhe rikuperimi (VAEKU struct):**
  - Vk.Core: `Edit/ProjectArchive.cs` (zip: modeli, `midas/`, skedarët `vk_*.json`, koka), `Edit/WorkFolder.cs` (dosja e punës, vula që tregon
    ndryshimet, punët e mbetura), `Sources/SafeFile.cs` (shkrimi i plotë, pastaj zëvendësimi, me `.bak`).
  - Vk.Ui: `Session.Working` / `DocFile` / `OutFolder` / `MoveTo`; `Host.SaveDoc`, `FileMenu`, `FileKey`; `Shell.FileButton`, `SaveThen`; te dritaret
    `Draft()` dhe `Restore`/`Show(draft)`.
  - Vk.Studio: `ProjectDoc.cs` (gjendja; `Io` merret gjithmonë para `Session.Gate`), `MainWindow.File.cs` (menuja, pyetjet), `RecoveryWindow.cs`.
  - Një skedar i ri pranë projektit (`vk_….json`) duhet shtuar te lista e `WorkFolder`, përndryshe nuk hyn te `.vaeku`.
  - Testet: `ProjectFileTests`; te `--prova` hapi `skedari`; në Windows pjesa `projekti` (programi mbyllet me forcë dhe rikuperohet).
  - Mbetet: pluginu i AutoCAD-it nuk e hap `.vaeku`.

- **Lidhjet e VAEKU struct (MIDAS, Revit, Claude, ChatGPT):**
  - Vk.Core: `Mcp/StudioCatalog.cs` (mjetet), `McpServer.cs`, `McpConfig.cs` (JSON i Claude-it, TOML i Codex-it), `McpClient.cs` (klient stdio), `RevitMcp.cs`
    (eksporti nga Revit-i me serverin e përdoruesit), `BridgeFile.cs`, `Sources/SecretFile.cs` (DPAPI), `Edit/Plan/PlanScript.cs` (plani me numra).
  - Vk.Ui: `ProjectTools.cs` (mjetet e përbashkëta të pluginit dhe të Studio-s), `MidasLink.cs` (çelësi), `SheetImage.cs`.
  - Vk.Studio: `ClaudeBridge.cs`, `Links.cs`, `LinksWindow.cs`. Leximet në fillin e kanalit nën `Session.Gate`; çdo ndryshim me `MainWindow.FromClaude`.
    Asnjëherë `Gate` në dorë kur pritet dritarja.
  - Mjet i ri: `StudioCatalog.Tools` + `ClaudeBridge.Call`. Testet: `LinksTests` (me `FakeRevit` si server i rremë), `PlanScriptTests`; në Windows pjesa
    `lidhjet` e provës, me `prova/midas_rreme.ps1` dhe `prova/revit_rreme.ps1`.

- **Ura me Claude (MCP):**
  - `src/Vk.Core/Mcp/` mban katalogun e mjeteve, JSON-RPC-në dhe kanalin `VAEKU_AutoCAD_MCP`;
  - `src/Vk.Cad/McpBridge.cs` ekzekuton mjetet në AutoCAD, nisur nga `Initialize`;
  - `src/Vk.Mcp` = `VkMcp.exe` (stdio ↔ kanal, `--install`, `--test`).
  - Drita jeshile/e kuqe: `McpPresence` (Vk.Core, sinjal çdo 3 s nga VkMcp, skadon pas 10 s, "bye" kur mbyllet) dhe `src/Vk.Cad/ClaudeLight.cs` (ribbon + shiriti i poshtëm, `VKCLAUDE`).
  - Mjet i ri: shtoje te `McpCatalog.Tools` dhe te `McpBridge.Execute`. Setup-i për Urimin është te README, "Lidhja me Claude te AutoCAD".
  - Në këtë PC, Claude Code mund ta përdorë vetë: `claude mcp add vaeku-autocad -s user -- "%APPDATA%\Autodesk\ApplicationPlugins\VaekuCad.bundle\Contents\VkMcp.exe"`.

- Rregullat janë te `src/Vk.Core/Rules/`:
  - `Urim.cs` (parametrat, mund të mbishkruhen me `vk_rregullat.json`);
  - `RuleBookItems.cs` (libri i rregullave që sheh Urimi: çdo veti e re e `Urim` futet këtu, përndryshe `RuleBookTests` dështon), `RuleField.cs`, `RuleStore.cs` (studio ← projekti); dritarja `src/Vk.Ui/RulesWindow.cs`, fleta `Drawing/RuleSheet.cs`;
  - `ColumnDesign.cs`, `SectionDesign.cs`, `ColumnDetailer.cs`;
  - `Capacity.cs` (MRc, MRb, VEd, nyjet).
- Kontrolli është te `src/Vk.Core/Checks/Checker.cs`. Fletët janë te `src/Vk.Core/Drawing/ColumnSheet.cs` dhe `Blocks.cs`.
- Demo-t janë te `src/Vk.Core/Sources/Demo.cs`:
  - `Build` = ndërtesë 7 kate;
  - `Models` = një kolonë për çdo model, rreshtat A–F.
- Para çdo dorëzimi: `dotnet test` (të gjitha jeshile) dhe `modelet` me "0 nuk kalojnë". Shiko fletët si figurë.
- **Gjendja te dorëzimi nga cloud-i (22.12.2026):**
  - 111/111 teste (me urën MCP dhe dritën);
  - `modelet`: 119 kolona kalojnë, 0 nuk kalojnë, 23 fletë;
  - në DCH vetëm kolona e zbrazët demo E/1 del VEd > VRd,max në drejtimin pa trarë (duhet seksion më i madh; s'është gabim i pluginit).
