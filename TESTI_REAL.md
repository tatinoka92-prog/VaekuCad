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
3. `VKIMPORT` → `Demo`, pastaj `VKKOLONA` dhe `VKPLAN`. Kështu provohet vetë vizatimi në AutoCAD: shtresat, tekstet,
   kuotat dhe layout-et.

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

1. Hap modelin në MIDAS Gen NX, bëj analizën dhe projektimin.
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
| 3 | `VKKOLONA` | K-K: tipet e kolonave (të njëjtat → një markë), shufrat kat për kat, stafat, prerjet |
| 4 | `VKMUR` | K-M: kafazi i ashensorit, muret e bazamentit (fleta tip), prerjet për çdo kat |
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
| VKKOLONA | | |
| VKMUR | | |
| VKTRA | | |
| VKSOLETE | | |
| VKTHEMEL | | |
| VKSHKALLE / VKRAMPE / VKPISHINE / VKTRAVETA | | |
| VKPRERJA | | |
| VKEDITO / VKHEKUR / VKHEKURVIZ | | |
| Claude (drita, self_test) | | |
