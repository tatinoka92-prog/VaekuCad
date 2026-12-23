# Prova reale: AutoCAD 2025 + Revit 2025 + MIDAS Gen NX

Kjo është lista e hapave për provën e parë me një projekt të vërtetë në PC. Ndiqi me radhë. Në tabelën në fund shëno
për çdo hap **OK** ose çfarë nuk shkoi.

> Repo është publik: **mos e fut `vk_cad.json`, tabelat e MIDAS-it apo fletët e projektit në GitHub.** Ia jep
> Claude-it nga dosja në Desktop.

## 0. Instalimi i versionit të fundit

Mbyll AutoCAD-in dhe jep në PowerShell:

```powershell
$z = "$env:TEMP\VaekuCad.bundle.zip"
Invoke-WebRequest https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuCad.bundle.zip -OutFile $z
Expand-Archive $z "$env:APPDATA\Autodesk\ApplicationPlugins" -Force
```

Hap AutoCAD-in. Në një vizatim të ri jep `VKINFO`. Rreshti i parë duhet të jetë `VaekuCad 0.1.0+xxxxxxx`, ku
`xxxxxxx` është commit-i i fundit te GitHub-i. Ky numër shkon në çdo raport.

## 1. Vetëprova pa model (2 minuta)

1. Në vizatimin e ri, pa ngarkuar asgjë, jep **`VKPROVA`**. Pluginu merr demon e ndërtesës dhe kalon armimin,
   kontrollin dhe të gjitha fletët pa vizatuar asgjë.
2. Duhet të dalë `REZULTATI: të gjitha fazat kaluan`. Raporti ruhet te `%LOCALAPPDATA%\VAEKU\VKPROVA.txt`.
3. `VKIMPORT` → `Demo`, pastaj `VKKOLONA` (hapet dritarja e kolonave → DESIGN) dhe `VKPLAN`. Kështu provohet vetë
   vizatimi në AutoCAD: shtresat, tekstet, kuotat dhe layout-et.

## 2. Revit: eksporti `vk_cad.json`

> **Duhet përditësuar.** `revit/vk_cadexport.cs` tani shkruan koordinatat me 0.001 mm dhe këndet me 12 shifra.
> Me 0.1 mm, kolonat e njëjta në një plan të rrotulluar ndaheshin në tipe të ndryshme.

```powershell
Invoke-WebRequest https://raw.githubusercontent.com/tatinoka92-prog/VaekuCad/main/revit/vk_cadexport.cs `
  -OutFile "$env:USERPROFILE\Documents\VAEKU_Template_Armimi\skriptet\moduli\vk_cadexport.cs"
```

Në Revit, me projektin hapur (`D` = dosja e projektit):

```csharp
var c = VkLoad.Check("vk_cadexport"); if (!c.StartsWith("OK")) return c;
return VkLoad.Run(new[]{"vk_cadexport"}, "VkCad.Export", app, D + "\\cad\\vk_cad.json") + "";
```

Shëno sa kolona, trarë, mure, soleta dhe themele raporton eksporti. Do t'i krahasojmë me `VKINFO`.

## 3. MIDAS

1. Hap modelin në MIDAS Gen NX dhe bëj analizën. Projektimi i kolonave në MIDAS nuk nevojitet më: pluginu merr forcat e kolonave (N, M, V në të dy skajet, të gjitha kombinimet) dhe i projekton vetë. Pas `VKMIDAS` duhet të dalë rreshti "… kolona me forca nga MIDAS – pluginu i projekton vetë".
2. Lidh API-në: Apps → API Settings → Connect.
3. Rruga me një klik është `VKMIDAS`. Rruga tjetër: `VKIMPORT` → `Dyja`, me `vk_cad.json` dhe dosjen `raw`.
4. Çelësi `MAPI_KEY` nuk shfaqet askund. Pluginu e lexon vetë nga `midas_api_tools\.env`.

## 4. AutoCAD me modelin real

1. **`VKIMPORT` → `Dyja`** (ose `Revit`). Lexo mesazhet:
   - `Plani: u rrotullua …° / origjina u vendos te kryqëzimi i akseve`. Kjo del kur modeli në Revit është i
     rrotulluar ose në koordinata shtetërore. Pluginu e drejton planin vetë dhe fletët dalin me akset drejt.
   - `KUJDES: u hoqën N elemente …`. Këto janë elemente me të dhëna të pavlefshme: gjatësi zero, pa përmasa ose
     koordinata të prishura. Kontrolloji në Revit.
2. **`VKINFO`**: numrat e elementeve duhet të përputhen me eksportin e Revit-it. Del edhe rrotullimi dhe origjina.
3. **`VKPROVA`**, para çdo vizatimi. Nëse ndonjë fazë del `GABIM`, ndalo këtu dhe dërgo `VKPROVA.txt`. Raporti
   tregon fazën dhe rreshtin e kodit.
4. Pastaj komandat me radhë. Pas secilës shiko fletët dhe mesazhet:

| # | Komanda | Çfarë shikon |
|---|---------|--------------|
| 1 | `VKKONTROLLO` | paleta: KALON / NUK KALON / PA ARMIM; a janë të arsyeshme numrat e MIDAS-it |
| 2 | `VKPLAN` | K-SP 1:100: katet bien saktë njëri mbi tjetrin, akset, kuotat 2 m larg, soletat në kuotë tjetër |
| 3 | `VKKOLONA` → DESIGN | dritarja e kolonave; K-K: tipet e kolonave (të njëjtat → një markë), shufrat kat për kat, stafat, prerjet |
| 4 | `VKMUR` → DESIGN | dritarja e mureve; K-M: kafazi i ashensorit, muret e bazamentit (fleta tip), prerjet për çdo kat |
| 5 | `VKTRA` | K-B: copat çdo dy akse, detajet e stafave, krehri |
| 6 | `VKSOLETE` | K-S / K-TH: rrjetat X/Y, shtesat, radieri, gropa, pilotat, themelet |
| 7 | `VKTHEMEL` | kontrolli i themeleve |
| 8 | `VKSHKALLE`, `VKRAMPE`, `VKPISHINE`, `VKTRAVETA` | vetëm nëse projekti i ka; te shkallët fleta e parë: prerjet A-A/B-B 1:50 në lartësi (betoni pa ndarje, kuotat, akset, krahët e lakuar) |
| 9 | `VKPRERJA` | K-PR-01: firo nga shufrat 12 m |

5. Redaktimi me dorë:
   - `VKEDITO`: kliko një kolonë, ndrysho hekurin ose hapin e stafave dhe shiko fletën.
   - `VKHEKUR`
   - `VKHEKURVIZ`: vizato një PLINE dhe zgjidhe.
   - `VKEDITOLIVE`: me klikim të thjeshtë hapet paleta.
6. Claude:
   - drita duhet të jetë jeshile;
   - `VkMcp.exe --test`;
   - pastaj kërkoji Claude-it `self_test` dhe `check`.

## 4a. Prova e plotë e kolonave dhe e mureve

Kjo është prova e parë që bëjmë me radhë: vetëm kolonat dhe muret. Pjesa tjetër (trarët, soletat, planet …) vjen pas saj.

1. **Demo, para modelit real.** Në një vizatim të ri: `VKIMPORT` → `Demo`, pastaj `VKKOLONA`.
   - **Hapet dritarja e kolonave** (si mockup-i): sipër skedat Kolonat · Muret · … dhe dritat Claude / MIDAS / Revit;
     majtas lista (K1 40×60 ×6, pika jeshile/portokalli/e kuqe/gri), në mes fleta K-K me FLETA DHE SHKALLA, djathtas
     paneli i kolonës, poshtë Ruaj ndryshimet · Eksporto tabelën · Design → AutoCAD. Në AutoCAD nuk vizatohet ende asgjë.
   - **Shpejtësia:** klikimet nuk e ngrijnë dritaren. Gjatë llogaritjes lart djathtas del "duke llogaritur…".
   - Kliko K2 në listë: fleta dhe paneli ndryshojnë. Te K1 kliko një çip aksi (A/4): paneli kalon te ajo kolonë.
     Kliko KATI 3 te skedat e kateve: paneli kalon te kati 3.
   - Fleta | Pamja | Prerjet | 3D: zmadhim te pamja, te prerjet, dhe kolona në 3D (rrotullo me të majtën).
   - Tërhiq me të majtën tabelën ose një prerje: lëviz pa u rivizatuar fleta. Shigjetat 1 mm (Shift 5 mm).
     "↺ blloqet në vendet e pluginit" i kthen. Nëse e nxjerr jashtë fletës, poshtë del paralajmërimi.
   - Skicat e stafave: secila lëviz më vete (kliko skicën, jo prerjen). Duhet të ketë vetëm aq skica sa lloje stafash
     (te K1: 6, 7, 8 te prerja 1-1 dhe 9, 10, 11 te 4-4), jo një për çdo kat.
   - Zgjidh një bllok dhe shtyp **Delete**: zhduket nga fleta dhe nuk del as pas Design. "↺ blloqet në vendet e pluginit" e kthen.
   - Paneli: Ø18 → Ø20, shufra sipas h 4 → 5, forma "romb", hapi i mesit 20 → 15 (Enter), l0 = 60Ø, te maja "drejt":
     fleta në mes dhe Kontrolli (live) ndryshojnë pas pak; "Ndryshimi vlen për katet me të njëjtin seksion" e shtrin.
   - **Këmbët** te Stafat: b = 2, h = 2 → mbetet vetëm stafa e jashtme dhe kontrolli "shufrat e mbajtura" bëhet i kuq;
     b = 4, h = 3 → stafat e brendshme dalin si çifte të mbyllura.
   - **Seksioni dhe analiza** (me modelin e MIDAS-it, jo te demo): As,nev nga forcat, MEd/MRd %, νd, λ. Shkruaj seksionin
     45x60 (Enter): fleta, 3D dhe kontrolli dalin me seksionin e ri; "modeli: 40×60 (ndryshuar në plugin)". Te një kolonë
     që nuk kalon duhet të dalë butoni "Zmadho në …".
   - "Ruaj ndryshimet" (ose Ctrl+S) → pika bëhet portokalli, "· ndryshuar me dorë". "Kthe automatikun" + Ruaj e heq.
     "Zbato te të 6 (K1)" e jep për gjithë tipin.
   - Sipër: Fleta `A1 vertikal`, Prerjet `1:25`: fleta rindërtohet. Pamja ▾ tregon cilën fletë jep 1:50 / 1:75 / 1:100.
   - "Eksporto tabelën" → CSV që hapet në Excel (marka, akset, seksioni, armimi, katet, gjendja).
   - **Design → AutoCAD**: hapet lista e kolonave me kutiza. Lëri të gjitha → vizatohen të gjitha fletët K-K, me ndryshimet
     dhe zhvendosjet e dritares. Provo pastaj vetëm K2: rivizatohet vetëm K-K-02, në të njëjtin vend, dhe fletët e
     tjera nuk preken.
   - Në fletë: pamja 1:50 zë gjithë lartësinë, prerjet 1:20 djathtas, **detajet e nyjeve 1:25** në shtyllën ngjitur me
     shiritin e titullit (DETAJI I NYJËS N…, DETAJI I MAJËS N…). Emrat N1… duken edhe në pamje, brenda soletës.
   - `VKMUR`: e njëjta dritare për muret (KAFAZI 1 → M1 …, BAZAMENTI). Muri me derë ka **DETAJI I ARKITRAVËS A1**
     (1:25) me prerjen a-a. DESIGN vizaton fletët K-M.
   - Pa dritare: `VKKOLONACAD` / `VKMURCAD` vizatojnë direkt.
2. **Modeli real:** `VKIMPORT` → `Dyja` (ose `VKMIDAS`), `VKINFO`, `VKPROVA`.
3. **`VKKONTROLLO`**: për kolonat dhe muret shiko KALON / NUK KALON. Te kolonat As,nev vjen nga analiza e pluginit
   ("analiza nga forcat e MIDAS-it"), me rreshtin "Përkulja biaksiale MEd/MRd" dhe kombinimin që qeveris. Krahaso
   disa kolona me projektimin e MIDAS-it (pritet afër, zakonisht pak më i madh, sepse pluginu merr edhe imperfeksionin
   në të dy drejtimet).
4. **`VKKOLONA`**: kalo kolonat një nga një në dritare, rregullo ato që nuk kalojnë, pastaj DESIGN. Për çdo fletë K-K shiko:
   - kolonat e njëjta kanë një markë (K1, K2 …) dhe akset te titulli;
   - shufrat kat për kat: çdo shufër del rreth 1 m mbi soletë, kthesa 1:6 vetëm te nyja (asnjë mbivendosje në mes të kolonës);
   - krehri i stafave dhe zonat (StØ8/10 te nyjet, StØ8/20 në mes);
   - prerjet (një për çdo kat ose grup katesh), skicat e stafave dhe tabela ELEMENTI;
   - detajet e nyjeve: a përputhen me pamjen (l0, 1:6, kthimi 90° te maja);
   - formati: A2 për ndërtesat e zakonshme; më i madh vetëm kur kolona është shumë e lartë;
   - mesazhet "Detajet e nyjeve … nuk nxënë" (nëse dalin, shëno fletën).
5. **`VKMUR`** → DESIGN. Për çdo fletë K-M shiko:
   - kafazi i ashensorit: pamja e çdo muri, prerjet në plan për çdo kat, elementet skajore me stafa të mbyllura;
   - muret e bazamentit: fleta tip me prerjen e detajuar (izolimi, armimi);
   - arkitrat mbi dyer: detaji A1, A2 … dhe prerja a-a.
6. **Zgjedhja me dorë e fletës dhe e shkallës:** në dritare, te FLETA DHE SHKALLA, ose me `VKFLETA` → shkruaj p.sh.
   `K1` → formati (p.sh. `A1V`) → pamja `75` → prerjet `25` → detajet `50`. Fleta e K1 duhet të dalë në atë format dhe
   me ato shkallë, edhe pas DESIGN. Për muret: `MURI 1`, `KAFAZI 1` ose `K-M`. Me `Auto` hiqet zgjedhja.
7. **Me Claude:** kërkoji "hap dritaren e kolonave te K1" (`open_window`), "ndrysho fletën e K1 në A1V me detajet 1:50"
   (`set_sheet`), "ule tabelën e K1 20 mm" (`move_block`). Dritarja e hapur rifreskohet vetë. Pastaj `draw_columns`.
8. **Redaktimi në CAD:** `VKEDITO` → kliko një kolonë → ndrysho Ø ose hapin e stafave → shiko fletën dhe kontrollin.

Për çdo problem dërgo foton e fletës me kodin e saj (p.sh. K-K-03) dhe `VaekuCad.log`.

## 5. Kur diçka nuk shkon

Një element me të dhëna të çuditshme (kolonë, tra ose mur) tani kalohet me mesazhin `GABIM te …` dhe të tjerët
vazhdojnë. Edhe një fletë që nuk ndërtohet kalohet, dhe fletët e tjera vizatohen. Dërgo:

1. `%LOCALAPPDATA%\VAEKU\VaekuCad.log`: çdo komandë shkruan aty versionin dhe gabimin e plotë.
2. `%LOCALAPPDATA%\VAEKU\VKPROVA.txt`.
3. Nëse AutoCAD-i mbyllet vetë: Windows → Event Viewer → Windows Logs → Application. Merr rreshtat `.NET Runtime`
   dhe `Application Error` në atë orë.
4. `vk_cad.json` dhe dosjen `raw` të MIDAS-it, nga dosja në Desktop dhe jo në GitHub.
5. Një foto të ekranit të fletës që nuk duket mirë, me kodin e saj (p.sh. K-B-03).

## Tabela e provës

| Hapi | OK / problem | Shënim |
|------|--------------|--------|
| 0 instalimi, versioni | | |
| 1 VKPROVA pa model | | |
| 1 Demo VKKOLONA / VKPLAN | | |
| 2 eksporti Revit | | |
| 3 VKMIDAS | | |
| 4.1 VKIMPORT (mesazhet) | | |
| 4.2 VKINFO (numrat) | | |
| 4.3 VKPROVA me modelin | | |
| VKKONTROLLO | | |
| VKPLAN | | |
| VKKOLONA: dritarja hapet (lista, fleta, paneli) | | |
| Dritarja: nuk ngrin (klikime, ndryshime në panel) | | |
| Dritarja: paneli (shufrat, forma, krehri, l0, këmba/maja) | | |
| Dritarja: 3D, Eksporto tabelën | | |
| Dritarja: lëvizja e blloqeve, formati, Design → AutoCAD | | |
| Dritarja: skicat e stafave veçmas, Delete, ↺ | | |
| Dritarja: këmbët e stafave, seksioni, analiza (As,nev, MEd/MRd) | | |
| Design: vetëm disa kolona / mure | | |
| VKMIDAS: forcat e kolonave (FORCAT_KOLONAT.json) | | |
| VKKOLONA (shufrat, stafat, prerjet) | | |
| VKKOLONA (detajet e nyjeve) | | |
| VKMUR (kafazi, bazamenti) | | |
| VKMUR (arkitrat) | | |
| VKFLETA / set_sheet (formati, shkallët) | | |
| VKTRA | | |
| VKSOLETE | | |
| VKTHEMEL | | |
| VKSHKALLE / VKRAMPE / VKPISHINE / VKTRAVETA | | |
| VKPRERJA | | |
| VKEDITO / VKHEKUR / VKHEKURVIZ | | |
| Claude (drita, self_test) | | |
