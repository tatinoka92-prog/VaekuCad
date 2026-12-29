# VAEKU Armimi për AutoCAD

Plugin për AutoCAD 2025/2026 (.NET 8). Merr modelin dhe armimin nga **Revit** dhe/ose kërkesat nga **MIDAS**, armon kolonat sipas rregullave të VAEKU, kontrollon armimin e çdo elementi sipas **EN 1992-1-1 (EC2)** dhe **EN 1998-1 (EC8)**, optimizon prerjen nga shufrat 12 m dhe vizaton fletët e armimit.

> **Gjendja (v0.1):** kodi kompilohet dhe testohet (324 teste), dhe fletët dalin në pamjen paraprake SVG/PNG.
> Vetëprova kalon 13 demo × 5 zhvendosje (rrotullim 90°/23°/−37°, koordinata deri në 12 000 km) pa asnjë gabim.
> **Nuk është provuar ende me një projekt të vërtetë brenda AutoCAD-it apo Revit-it.** Për provën e parë ndiq
> **[TESTI_REAL.md](TESTI_REAL.md)**.

## Përmbajtja e dosjes

| Dosja | Çfarë ka |
|---|---|
| `src/Vk.Core` | Bërthama, pa AutoCAD: modeli, rregullat EC2/EC8, armimi i kolonave, kontrolli, prerja dhe vizatimi abstrakt i fletëve |
| `src/Vk.Ui` | Dritaret e përbashkëta (WPF, pa AutoCAD): armimi i kolonave dhe mureve, fleta live, 3D, paneli, ikonat |
| `src/Vk.Studio` | **VAEKU struct** (`VaekuStudio.exe`): programi më vete, pa AutoCAD |
| `src/Vk.Cad` | Pluginu i AutoCAD-it: komandat, ribbon-i, paleta e kontrollit, stilet VK-* dhe vizatimi në DWG |
| `src/Vk.Mcp` | `VkMcp.exe`: ura MCP që lidh Claude Desktop / Claude Code me pluginun në AutoCAD (shih "Lidhja me Claude te AutoCAD") dhe me VAEKU struct (shih "Lidhjet e VAEKU struct") |
| `src/Vk.Export` | Eksporti i fletëve pa AutoCAD: DWG, DXF (ACadSharp, MIT) dhe PDF vektorial; `SheetPack` (paketa e fletëve, `.vkpack`) është te `Vk.Core` |
| `src/Vk.Preview` | Mjet rreshti komandash që nxjerr fletët në SVG, plus `kontrolli.txt` dhe `prerja.txt`, pa AutoCAD |
| `revit/vk_cadexport.cs` | Moduli i Revit-it, për `vk_loader`, që shkruan `vk_cad.json` |
| `tests/Vk.Core.Tests` | Testet |
| `docs/REFERENCA_UNION_BANK.md` | Analiza e projektit Union Bank HQ: stafat, kolonat, fletët |
| `docs/shembuj/` | Shembuj të `vk_rregullat.json`, `vk_manual.json` dhe `vk_fletet.json` |

## Ndërtimi dhe instalimi (Windows)

**Pa .NET SDK (më e thjeshta).** GitHub e ndërton pluginin vetë me çdo ndryshim
(`.github/workflows/ndertimi.yml`) dhe e boton te
[Releases → latest](https://github.com/tatinoka92-prog/VaekuCad/releases/tag/latest).
Mbyll AutoCAD-in dhe jep në PowerShell:

```powershell
$z = "$env:TEMP\VaekuCad.bundle.zip"
Invoke-WebRequest https://github.com/tatinoka92-prog/VaekuCad/releases/download/latest/VaekuCad.bundle.zip -OutFile $z
Expand-Archive $z "$env:APPDATA\Autodesk\ApplicationPlugins" -Force
```

Hape AutoCAD 2025: del skeda **VAEKU Armimi**. Për versionin e ri përsërit të njëjtat tre rreshta.

**Me .NET 8 SDK** (për ta ndërtuar vetë):

```powershell
dotnet build VaekuCad.sln -c Release
dotnet test  tests\Vk.Core.Tests -c Release
```

**Instalimi si bundle (ngarkohet vetë kur hapet AutoCAD):**

1. Krijo dosjen `%APPDATA%\Autodesk\ApplicationPlugins\VaekuCad.bundle\Contents`.
2. Kopjo `src\Vk.Cad\bin\Release\net8.0-windows\bundle\PackageContents.xml` te `VaekuCad.bundle\`.
3. Kopjo `VaekuCad.dll`, `Vk.Core.dll` dhe `Vk.Ui.dll` nga `src\Vk.Cad\bin\Release\net8.0-windows\` te `VaekuCad.bundle\Contents\`.
4. Rinis AutoCAD-in. Del skeda **VAEKU Armimi**.

**Ngarkim i përkohshëm:** `NETLOAD` → `VaekuCad.dll`. Nëse ribbon-i nuk shfaqet, jep `VKRIBBON`.

## VAEKU struct (programi më vete)

Programi kryesor: punon pa AutoCAD, hap projektin, tregon dritaret e armimit dhe nxjerr fletët në DWG, DXF ose PDF.
Instalimi dhe përditësimi, në PowerShell (del ikona "VAEKU struct" në desktop; nuk do as AutoCAD, as .NET të instaluar):

```powershell
irm https://raw.githubusercontent.com/tatinoka92-prog/VaekuCad/main/studio.ps1 | iex
```

I njëjti program vjen si `VaekuStudio.zip` te Releases → latest dhe brenda pluginit (`Contents\Studio`, komanda **VKSTUDIO**).

| Pjesa | Çfarë bën |
|---|---|
| Hap projektin | Merr nga MIDAS-i i hapur (API), merr nga Revit-i i hapur (MCP), `vk_cad.json` nga Revit, Revit + MIDAS, dosja raw e MIDAS-it, projekt demo, projektet e fundit, një skedar `.vaeku`; skedari mund të tërhiqet mbi dritare |
| Skedari | Hap, Ruaj, Ruaj si, përditëso modelin, ruajtja automatike, rikuperimi (më poshtë) |
| Kartat | Një kartë për çdo lloj fletësh që ka projekti (K-K, K-M, K-B, K-SP, K-S / K-TH, K-SH, K-RA, K-PI, K-ST) me sa elemente kalojnë dhe sa jo |
| Vërejtjet e modelit | Shiriti mbi karta: çfarë i mungon modelit dhe çfarë ka supozuar programi (pushim shkalle pa tra, brez pa tra midis dy soletave, tra pa mbështetje, kafaz pa gropë) |
| Hap armimin | Dritarja e kolonave dhe e mureve, e njëjta si te pluginu |
| Eksporto | DWG, DXF ose PDF, për një lloj fletësh ose për të gjithë projektin në një skedar |
| Biblioteka e armimit | Modelet e stafave dhe hekurave me figurë, vendosje dhe llogaritje (më poshtë); punon edhe pa projekt |
| Rregullat konstruktive | Rregullat EC2/EC8 dhe të studios me vlerat që ndryshohen (më poshtë); punon edhe pa projekt |
| Vizato në AutoCAD-in e hapur | Me dëshirë: fletët shkojnë direkt në vizatim, përmes pluginit (drita "AutoCAD i lidhur") |

Rreshti i komandës: `VaekuStudio.exe [projekti.vaeku | vk_cad.json] [--revit skedari] [--midas dosja] [--demo] [--biblioteka] [--rregullat] [--prova dosja]`.
`--prova` hap projektet demo, ruan pamjet e dritareve si PNG, eksporton gjithçka dhe del me 0 ose 1; e përdor CI-ja, dhe
pamjet botohen te [Releases → prova](https://github.com/tatinoka92-prog/VaekuCad/releases/tag/prova).

**Prova si përdorues** (`prova/`, workflow "Prova si përdorues"): pas çdo ndërtimi, dhjetë Windows të pastër e instalojnë
programin nga interneti dhe e përdorin me maus dhe tastierë: ndryshojnë armimin, zvarritin blloqe, ruajnë, mbyllin e rihapin
projektin, e mbyllin programin me forcë dhe rikuperojnë punën, eksportojnë me dialogun e Windows-it. Raporti dhe pamja e ekranit pas çdo hapi: [Releases → prova-ui](https://github.com/tatinoka92-prog/VaekuCad/releases/tag/prova-ui).

## Skedari i projektit `.vaeku` (VAEKU struct)

Menuja **Skedari** është lart majtas te Ballina dhe te çdo dritare armimi. Një skedar `.vaeku` mban gjithë projektin: modelin (Revit dhe/ose
MIDAS), hekurin me dorë, ndryshimet e planit, rregullat, fletët dhe të dhënat e projektit. Dyklikimi mbi të e hap programin.

| Komanda | Çfarë bën |
|---|---|
| Hap (Ctrl+O), Projektet e fundit | Hap një `.vaeku`, ruajtjen e mëparshme `.vaeku.bak` ose një `vk_cad.json` |
| Ruaj (Ctrl+S), Ruaj si (Ctrl+Shift+S) | Edhe ndryshimet që janë ende te dritaret hyjnë te skedari. Kur projekti ka skedar, "Ruaj ndryshimet" te një dritare e përditëson vetë. |
| Përditëso modelin | Modeli i ri nga MIDAS-i ose Revit-i te i njëjti projekt; plani, hekuri me dorë, rregullat dhe fletët mbeten |
| Ruajtja automatike | Çdo 2 minuta (1, 5, 10 ose joaktive) ruhen ndryshimet që janë ende te dritaret. Skedari yt nuk preket derisa të shtypësh Ruaj. |
| Rikupero punë të paruajtura | Pas një mbylljeje të papritur programi e ofron vetë në nisjen tjetër: rikupero, hidh poshtë ose më vonë |

- Ruajtja e mëparshme mbetet pranë si `.vaeku.bak`. Skedari zëvendësohet vetëm kur i riu është shkruar i plotë.
- Kur mbyll projektin ose programin me ndryshime që skedari nuk i ka, programi pyet: Po, Jo ose Anulo.
- Kur skedari u ndryshua nga dikush tjetër (p.sh. në një dosje të përbashkët), programi pyet para se ta zëvendësojë.
- Një projekt i hapur drejt nga `vk_cad.json` ose nga dosja raw i ruan ndryshimet pranë burimit, si te pluginu. Pas "Ruaj si" punon te skedari `.vaeku`, dhe burimi nuk preket më.
- Pluginu i AutoCAD-it nuk e hap ende `.vaeku`; fletët shkojnë te AutoCAD me "Vizato në AutoCAD-in e hapur" ose me DWG.
- Puna e hapur ndodhet te `%LOCALAPPDATA%\VAEKU\Punimi` dhe fshihet kur projekti mbyllet normalisht.

## Biblioteka e armimit (VAEKU struct, `VKBIBLIOTEKA`)

50 modele (43 që përdoren dhe 7 vetëm për njohje), me të 23 llojet e stafave të Eurokodit ([STAFAT_EUROKODI.md](docs/STAFAT_EUROKODI.md)):

| Grupi | Modelet |
|---|---|
| Stafat e kolonave | KS-01 … KS-15: e mbyllur, me stafa të brendshme, rombike, me shumë këmbë, C, rreth, spirale, L, T, +, L jo 90°, shumëkëndësh, ovale, e zbrazët, kapitel |
| Stafat e trarëve dhe nyja | TR-01 … TR-06, NY-01 |
| Muret | MU-01 … MU-07: elementet skajore, trupi, arkitra, diagonalet, U në skaj |
| Soletat dhe themelet | SO-01 … SO-05, TH-01, TH-02 |
| Hekurat | HE-01 … HE-07: ankorimi, mbivendosja, kthesa 1:6, tufat, gjatësia e prerjes, prerja nga 12 m |
| Vetëm për njohje | NJ-01 … NJ-07: format që Eurokodi i njeh, por që nuk i përdorim, me arsyen |

- Majtas lista me figura dhe kërkim, në mes fleta K-BIB (A3), djathtas vlerat dhe kontrollet. Çdo ndryshim llogaritet menjëherë.
- Llogaritja përdor të njëjtat rregulla si projekti (`Vk.Core.Rules`), me formulën, numrat dhe nenin.
- "Eksporto": një model ose gjithë biblioteka, në DWG, DXF, PDF ose direkt në AutoCAD. Çdo model ka gjithmonë të njëjtin kod dhe të njëjtin vend.
- Vlerat që nuk u konfirmuan dot në tekstin e standardit janë shënuar në fletë "kontrolloje në tekst".

## Rregullat konstruktive (VAEKU struct, `VKRREGULLAT`)

Një libër me të gjitha rregullat me të cilat programi armon dhe kontrollon: materialet, hekurat, kolonat, trarët, muret, soletat, travetat, themelet, pilotat, shkallët, rampat, pishinat dhe fletët.

- **Majtas** elementet dhe kërkimi (me fjalë ose me nen: "mbivendosja", "5.4.3"). **Në mes** rregullat: vlera e tanishme, neni i Eurokodit dhe sa elemente të projektit e plotësojnë. **Djathtas** rregulli i zgjedhur: shpjegimi, vlerat që ndryshohen, elementet që nuk kalojnë (një klik hap armimin e kolonës ose të murit) dhe figura nga biblioteka.
- Çdo rregull thotë çfarë bën programi: e zbaton dhe e kontrollon, vetëm e zbaton, ose "kontrolloje vetë".
- Vlera jashtë normës pranohet, por del me të kuqe dhe me arsyen.
- **"Zbato te projekti"**: vlerat ruhen te `vk_rregullat.json` pranë projektit dhe projekti riarmohet e rikontrollohet.
- **"Ruaj si rregulla të studios"**: vlerat ruhen te `%APPDATA%\VAEKU\vk_rregullat.json` dhe vlejnë për çdo projekt që nuk ka vlerë të vetën.
- **"Kthe vlerat"**: vlerat e paracaktuara VAEKU, ato të studios, ose ato para ndryshimeve.
- "Eksporto": fleta K-RR me të gjitha rregullat, në DWG, DXF, PDF ose direkt në AutoCAD.

Radha e vlerave: e paracaktuara VAEKU ← studio ← projekti. Skedari i projektit mban edhe vlerat që studio kishte ndryshuar kur u ruajt, që një projekt i vjetër të mos ndryshojë kur ndryshon studio. Ruajtja nga dritarja i heq komentet `//` të skedarit.

## Lidhjet e VAEKU struct: MIDAS, Revit, Claude, ChatGPT

Dritarja **Lidhjet** hapet nga Ballina (MJETET → "Lidhjet: MIDAS, Revit, Claude") ose me klik mbi dritat lart djathtas. Çdo lidhje ka
dritën e vet: jeshile = punon tani, portokalli = mungon një hap, gri = e palidhur.

| Lidhja | Si |
|---|---|
| **MIDAS** (API) | Te MIDAS-i i hapur: Apps → API Settings → Connect, kopjo MAPI-Key, ngjite te "Çelësi i ri" dhe shtyp **Ruaj dhe provo**. Çelësi i ri provohet para se të ruhet; një çelës që MIDAS-i nuk e pranon nuk e zëvendëson atë që punon. Ruhet i shifruar vetëm për përdoruesin tënd të Windows-it (`%APPDATA%\VAEKU\midas.key`) dhe nuk shfaqet asnjëherë. Pa të përdoret `MAPI_KEY` ose `midas_api_tools\.env`, si më parë. |
| **Revit** (MCP) | Programi përdor serverin MCP të Revit-it që ke te Claude Desktop ose Claude Code (zgjidhet te lista). **Merr modelin nga Revit-i i hapur** thërret modulin `vk_cadexport` dhe hap modelin. I njëjti dokument e përditëson skedarin e projektit të hapur (i vjetri mbetet `.bak`; hekuri me dorë, plani dhe rregullat mbeten); një dokument tjetër shkon te `Dokumentet\VAEKU\Revit\<dokumenti>`. |
| **Claude** | Shtyp **Lidh**, pastaj mbylle Claude Desktop plotësisht (edhe nga ikona pranë orës) dhe hape sërish. Shton vetëm serverin `vaeku-studio` te `claude_desktop_config.json` dhe lë një `.bak`. **Shkëput** e heq. |
| **ChatGPT** | Vetëm nëpërmjet Codex-it në këtë kompjuter (`%USERPROFILE%\.codex\config.toml`); faqja chatgpt.com nuk lidhet me programe në kompjuter. Nuk është provuar ende me aplikacionin e vërtetë. |

Claude punon mbi projektin që ke hapur, dhe ti e shikon direkt. Mjetet:

- lexojnë: `status`, `check`, `list_elements`, `list_sheets`, `sheet_image`, `window_image`, `get_rules`, `quantities`, `read_log`;
- hapin: `start` (programin e mbyllur), `load_midas`, `load_revit`, `load_files`, `load_demo`, `open_window`;
- ruajnë: `save_project` (te një skedar `.vaeku`);
- ndryshojnë: `edit_rebar`, `set_column_rebar`, `edit_plan`, `set_sheet`, `move_block`, `set_rules`, `set_project`;
- nxjerrin: `export` (DWG, DXF, dhe PDF vetëm kur e kërkon ti), `export_excel`, `export_ifc`, `draw_in_autocad`.

`edit_rebar` dhe `edit_plan` pa `apply` vetëm provojnë. Kur ke ndryshime të paruajtura në një dritare, Claude refuzohet derisa t'i ruash ose
t'i hedhësh poshtë; as projekt tjetër nuk hap mbi ndryshime që skedari `.vaeku` nuk i ka, pa ta thënë ti. Asnjë skedar ekzistues nuk mbishkruhet pa `overwrite`. Shembuj: *"Cilat kolona nuk kalojnë? Trego fletën e K1."*,
*"Zhvendos K2 20 cm djathtas dhe më thuaj çfarë ndryshon."*

Ura është `VkMcp.exe --studio`, e kopjuar te `%LOCALAPPDATA%\VAEKU\Claude`, që përditësimi i programit të mos e prishë lidhjen. Kanali është
lokal (named pipe `VAEKU_Studio_MCP`), vetëm për përdoruesin tënd. Pluginu i AutoCAD-it ka urën e vet, më poshtë; të dyja punojnë njëkohësisht.

## Lidhja me Claude te AutoCAD (ura MCP e pluginit)

Pluginu ka brenda një urë lokale: Claude (Claude Desktop ose Claude Code në të njëjtin kompjuter)
mund të ngarkojë modelin nga MIDAS-i, të kontrollojë armimin, të vizatojë kolonat dhe prerjen,
të fusë hekur me dorë, të ndryshojë rregullat dhe të shohë fletët si figurë, direkt në AutoCAD-in e hapur.

Si punon: `VkMcp.exe` (në bundle, pranë `VaekuCad.dll`) është server MCP që e nis Claude-i.
Ai i kalon kërkesat pluginit nëpërmjet një kanali lokal (named pipe `VAEKU_AutoCAD_MCP`), vetëm për
përdoruesin e Windows-it që e ka hapur AutoCAD-in. Nuk hapet asnjë port rrjeti. Thirrjet ekzekutohen
në thread-in kryesor të AutoCAD-it dhe refuzohen kur një komandë është në mes (shtyp Esc).

**Lidhja një herë (PowerShell), pasi është instaluar bundle-i:**

```powershell
& "$env:APPDATA\Autodesk\ApplicationPlugins\VaekuCad.bundle\Contents\VkMcp.exe" --install
```

Kjo shton `vaeku-autocad` te `claude_desktop_config.json` i Claude Desktop (ruan çdo gjë tjetër dhe lë një `.bak`).
Pastaj mbyll plotësisht Claude Desktop (edhe nga ikona pranë orës) dhe hape sërish.
Për Claude Code: `claude mcp add vaeku-autocad -s user -- "%APPDATA%\Autodesk\ApplicationPlugins\VaekuCad.bundle\Contents\VkMcp.exe"`.

Prova: me AutoCAD-in hapur, `VkMcp.exe --test` shkruan gjendjen e pluginit.

**Drita e Claude-it.** Te skeda "VAEKU Armimi" (paneli "Claude") dhe te shiriti i poshtëm i AutoCAD-it ka një dritë:
jeshile kur Claude është i lidhur, e kuqe kur nuk është. Ura i dërgon pluginit një sinjal çdo 3 s sa kohë që Claude
e mban hapur; pa sinjal për 10 s, ose kur Claude mbyllet, drita kthehet e kuqe. Klikimi jep `VKCLAUDE`.

| Mjeti | Çfarë bën |
|---|---|
| `status` | versionet, vizatimi, projekti i ngarkuar, kontrolli, fletët |
| `load_midas` | merr modelin nga MIDAS-i i hapur (si `VKMIDAS`) dhe e armon |
| `load_demo` / `load_files` | demo-ja (ose katalogu i modeleve; `walls=true` = demo e mureve, `beams=true` = demo e trarëve, `beam_levels=true` = trarë në kuota të ndryshme / në pjerrësi / konsolë, `planted=true` = kolonë dhe mur mbi tra, `raft=true` = demo e radierit, `piles=true` = demo e pilotave) / `vk_cad.json` + dosja raw e MIDAS-it |
| `check` | kalon / nuk kalon dhe sa duhet, me filtër sipas kategorisë ose kolonës |
| `draw_columns` | fletët K-K (format, layout po/jo) |
| `draw_walls` | fletët K-M: kafazi, muret, fleta tip e bazamentit (layout po/jo) |
| `draw_beams` | fletët K-B: pamja e traut me copat çdo dy akse, prerjet 1:20, tabelat (layout po/jo) |
| `draw_plans` | planet e strukturave K-SP në 1:100: të gjitha katet në të njëjtin format dhe pozicion (layout po/jo) |
| `draw_setting_out` | plani i piketimit K-KP: themeli në 1:100 dhe tabelat e largësive nga akset (kolonat, muret, themelet, çdo pilotë), pikat e topografit (layout po/jo) |
| `draw_slabs` | armimi i soletave K-S dhe i radierit K-TH mbi bazën K-SP: rrjeta e poshtme dhe e sipërme, X dhe Y, në A2/A1 me sa plane nxënë bashkë; tabela e hekurit sipër legjendës; radieri me shtesat poshtë, shpimin, kalorësit dhe detajin e skajit; fleta e gropës së ashensorit (A2 horizontale si K.06); fletët e pilotave dhe të kokave mbi pilota (layout po/jo) |
| `draw_index` | K-00 kopertina, lista e fletëve që janë në vizatim, specifikimet teknike; me dëshirë një layout për çdo fletë në rendin e listës |
| `set_project` | të dhënat e tabelës së fletës (objekti, investitori, vendndodhja, faza, projektuesi, kontrolloi, data), ruhen te `vk_projekti.json` |
| `draw_cutting` | fletët K-PR: hekuri i të gjithë projektit, plani i prerjes dhe firoja për çdo diametër |
| `list_sheets` / `sheet_image` | lista e fletëve / figurë PNG e një flete siç e shfaq AutoCAD-i |
| `set_column_rebar` | hekur me dorë për një kolonë (si `VKHEKUR`), ruhet te `vk_manual.json` |
| `draw_stairs` | fletët K-SH: për çdo shkallë së pari prerjet e objektit në lartësi A-A/B-B 1:50 (fletë vertikale), pastaj armimi: një tip shkalle në fletë A2 horizontale (katet e njëjta ×n), prerjet e krahëve 1:25 me hekurat e shpalosur, plani 1:50, prerja tërthore, tabelat (layout po/jo) |
| `draw_ramps` | armimi i rampave K-RA: një rampë në fletë (formati më i vogël horizontal), prerja gjatësore 1:50, plani 1:100, prerja tërthore dhe detajet 1:20, tabelat (layout po/jo) |
| `draw_pools` | armimi i pishinave K-PI (EN 1992-3): një pishinë në fletë (formati më i vogël horizontal), prerjet a-a/b-b 1:25, plani 1:50, detajet e qoshes dhe të nyjes mur–fund 1:10, tabelat (layout po/jo) |
| `draw_joists` | detajet e soletave me traveta K-ST: një fletë për çdo plan (ose plan TIP), fragmentet 1:20, prerjet në hapësirë dhe në mbështetje 1:10, stafat, prerjet gjatë brinjëve 1:20, tabela e brinjëve, tabela e hekurit dhe plani i tipeve (layout po/jo) |
| `draw_pack` | vizaton një paketë fletësh `.vkpack` të ndërtuar jashtë AutoCAD-it; e përdor VAEKU struct për "Vizato në AutoCAD" |
| `edit_rebar` | redaktori live (si klikimi në AutoCAD): fushat, kontrollet dhe vendimi i një elementi (`kolonë:id`, `tra:id`, `mur:id`, `soletë:id`, `themel:id`, `shkallë:id`, `rampë:id`, `pishinë:id`, `traveta:id`); `values` provon vlera të reja, `apply` i ruan dhe rivizaton, `reset` kthen pluginin |
| `open_window` | hap në AutoCAD dritaren e komponentëve (`columns` / `walls`, me `mark` për elementin) dhe kthen listën me KALON / NUK KALON; asgjë nuk vizatohet pa DESIGN |
| `move_block` | zhvendos me dorë një bllok të fletës së një elementi (`pamja`, `prerja1`…, `tabela`, `permbledhje`, `vendndodhja`, `nyja N1`…, `arkitra`) me `dx`/`dy` në mm letre; pa `block` kthen blloqet dhe pozicionet; `reset` i kthen në vend; ruhet në `vk_fletet.json` |
| `set_sheet` | zgjedh me dorë formatin dhe shkallët (pamja 1:50/75/100, prerjet 1:10/20/25, detajet 1:20/25/50) për një element ose lloj flete (K-K, K-M); `Auto` / 0 e fshin; ruhet në `vk_fletet.json` |
| `get_rules` / `set_rules` | lexon / ndryshon `vk_rregullat.json` dhe riarmon projektin |
| `run_command` | dërgon një komandë AutoCAD-it (p.sh. `_.ZOOM _E`) |
| `read_log` | rreshtat e fundit të `%LOCALAPPDATA%\VAEKU\VaekuCad.log` |

Shembull kërkese te Claude: *"Merr modelin nga MIDAS-i, vizato kolonat në A2 dhe më trego fletën e parë. Cilat kolona nuk kalojnë dhe pse?"*

Ura punon vetëm në kompjuterin ku është AutoCAD-i. Një seancë Claude në cloud nuk e arrin.

## Rrjedha e punës

1. **Revit.** Eksporto modelin me armimin 3D në `vk_cad.json`:
   ```csharp
   var c = VkLoad.Check("vk_cadexport"); if (!c.StartsWith("OK")) return c;
   return VkLoad.Run(new[]{"vk_cadexport"}, "VkCad.Export", app, D + "\\cad\\vk_cad.json") + "";
   ```
   Hekuri i modeluar në Revit lexohet nga gjeometria e tij (`Sources/RevitRebar.cs`), pa pasur nevojë për komente:
   - stafat me grepa ose me harqe përkuljeje bëhen unaza të mbyllura; lidhësja me një krah bëhet stafë e hapur C;
   - dy bashkësi të së njëjtës stafë me hap 2s, të zhvendosura me s, lexohen si një bashkësi me hap s dhe grepa të alternuar;
   - fitilat e modeluar te radieri ose themeli kalojnë te kolona ose muri mbi ta; te mbivendosja numërohet një shufër, jo dy;
   - shufrat e trarëve dhe të mureve marrin pjesën e tyre sipas vendit (sipër, poshtë, shtesë, anësore, stafë, varëse; skaj, trup, arkitra …).

   Kur kolona nuk ka fitila në themel, kontrolli thotë "mungojnë: n shufra nisin te kuota e themelit". Shpërndarja e stafave në eksport
   merret tani nga `GetBarPositionTransform`: versioni i vjetër i `vk_cadexport.cs` i jepte të gjitha stafat në një kuotë, prandaj **zëvendëso
   skedarin te `skriptet\moduli` dhe rieksporto**.
2. **MIDAS.** Ka dy rrugë:
   - **Një klik:** hap modelin në MIDAS Gen NX, lidhe API-në (Apps → API Settings → Connect) dhe shtyp **Merr nga MIDAS** (`VKMIDAS`).
     - Pluginu e gjen vetë `.env` te dosja `midas_api_tools`. Nëse s'e gjen, të pyet një herë dhe e mban mend.
     - Tabelat ruhen te `Dokumentet\VAEKU\MIDAS\raw` dhe projekti ngarkohet menjëherë. Pastaj vazhdon me **Kolonat**.
     - Çelësi `MAPI_KEY` nuk shfaqet asnjëherë.
   - Ose `VKIMPORT` → Midas me dosjen `raw` që ke shkarkuar më parë.
3. **AutoCAD.**
   1. `VKIMPORT`: zgjidh Revit, MIDAS ose të dyja. Pluginu armon kolonat që nuk kanë armim nga Revit dhe kontrollon gjithçka.
   2. Butonat e elementeve (Kolona, Trarë, Mure, Soleta, Themele) tregojnë cilat elemente kalojnë dhe cilat jo.
   3. `VKHEKUR`: fut vetë hekurin e një kolone. Pluginu e kontrollon menjëherë.
   4. `VKKOLONA` / `VKMUR`: hapet dritarja e komponentëve (shih "Dritarja e komponentëve" më poshtë). Aty kontrollon çdo element, zgjedh fletën dhe shkallët, lëviz blloqet dhe në fund shtyp **Design → AutoCAD** për t'i vizatuar.
   5. `VKPRERJA`: plani i prerjes K-PR-01.

Skedarët e konfigurimit ruhen në të njëjtën dosje me `vk_cad.json`, ose me dosjen `raw` të MIDAS-it.

**Modelet e vërteta.** Pas leximit, pluginu e përgatit modelin vetë:

- **Plani i rrotulluar ose larg origjinës.** Kjo ndodh p.sh. me koordinatat shtetërore KRGJSH-2010.
  - Gjen drejtimin kryesor të akseve: me peshë sipas gjatësisë, mod 90°.
  - E rrotullon planin që akset të dalin drejt.
  - E zhvendos origjinën te kryqëzimi i parë i akseve.
  - Koordinatat i rrumbullakos në 0.001 mm (0.01 mm pas rrotullimit), që zhurma numerike të mos ndajë elementet e
    njëjta në tipe të ndryshme.
  - Rrotullimi dhe origjina e modelit origjinal dalin te `VKINFO`.
- **Të dhënat e pavlefshme hiqen me `KUJDES`:**
  - elementet me koordinata jo numerike;
  - kolonat, trarët dhe muret me gjatësi zero;
  - kolonat dhe trarët pa B/H, muret pa trashësi;
  - soletat me më pak se 3 pika;
  - bashkësitë e shufrave pa Ø ose pa formë.
- **Çdo element izolohet.** Një kolonë, tra apo mur që shkakton gabim kalohet me `GABIM te …`, dhe të tjerët
  armohen. Në AutoCAD, edhe një fletë që nuk ndërtohet kalohet, dhe të tjerat vizatohen.

## Komandat dhe ikonat (skeda "VAEKU Armimi")

**Paneli "Claude"**

| Ikona | Komanda | Çfarë bën |
|---|---|---|
| Drita jeshile / e kuqe | `VKCLAUDE` | Jeshile: Claude Desktop ose Claude Code është i lidhur me pluginun. E kuqe: s'ka lidhje. Kliko për gjendjen, thirrjen e fundit dhe si lidhet |

**Paneli "Të dhënat"**

| Ikona | Komanda | Çfarë bën |
|---|---|---|
| Import | `VKIMPORT` | Ngarkon `vk_cad.json` dhe/ose `raw`, armon kolonat pa armim dhe kontrollon të gjitha elementet |
| MIDAS | `VKMIDAS` | Shkarkon tabelat nga MIDAS (API) |
| Info | `VKINFO` | Përmbledhje: versioni (0.1.0+commit), numri i elementeve, rrotullimi dhe origjina e planit, betoni, çeliku, klasa, mbivendosja Ø20, formati |
| Vetëprova | `VKPROVA` | Kalon projektin e ngarkuar (ose demon) nëpër armimin, kontrollin dhe të gjitha fletët pa vizatuar. Tregon fazën ose fletën që dështon, me rreshtin e kodit. Raporti ruhet te `%LOCALAPPDATA%\VAEKU\VKPROVA.txt`; për Claude-in është mjeti `self_test` |
| VAEKU struct | `VKSTUDIO` | Hap programin më vete me projektin e ngarkuar |
| Biblioteka | `VKBIBLIOTEKA` | Biblioteka e stafave dhe hekurave: figura, ku përdoret, si vendoset, llogaritja EC2/EC8 me vlerat e tua |
| Rregullat konstruktive | `VKRREGULLAT` | Rregullat EC2/EC8 dhe të studios: vlera, neni, cilat elemente nuk i plotësojnë; vlerat ndryshohen dhe projekti riarmohet |
| Stil | `VKSTIL` | Krijon shtresat VK-*, tekstet dhe kuotat VK-1-10 … VK-1-100 |

**Paneli "Elementet"**

| Ikona | Komanda | Çfarë bën |
|---|---|---|
| Kolona | `VKKOLONA` | Dritarja e kolonave: lista, fleta K-K live, paneli i armimit, fleta dhe shkallët; DESIGN i vizaton në AutoCAD (`VKKOLONACAD` i vizaton direkt, pa dritare) |
| Tra | `VKTRA` | Armimi i trarëve dhe fletët K-B (mbi rreshtin e mureve në model space), pastaj kontrolli për çdo hapësirë |
| Mur | `VKMUR` | Dritarja e mureve (kafazi, muret, bazamenti), si te kolonat; DESIGN vizaton fletët K-M mbi rreshtin e kolonave në model space (`VKMURCAD` direkt, pa dritare) |
| Soletë | `VKSOLETE` | Armimi i soletave K-S dhe i radierit K-TH mbi planet K-SP në 1:100 (mbi rreshtin e planeve në model space), rrjeta e poshtme/e sipërme, X/Y, në A2/A1 me sa plane nxënë bashkë; gropa e ashensorit, pilotat dhe kokat në fletët e tyre K-TH |
| Themel | `VKTHEMEL` | Kontrolli i themeleve |
| Shkallë | `VKSHKALLE` | Armimi i shkallëve dhe fletët K-SH (shih "Shkallët" më poshtë) |
| Rampë | `VKRAMPE` | Armimi i rampave të makinave dhe fletët K-RA (shih "Rampat" më poshtë) |
| Pishinë | `VKPISHINE` | Armimi i pishinave dhe fletët K-PI (shih "Pishinat" më poshtë) |
| Soletë me traveta | `VKTRAVETA` | Detajet e armimit të soletave me traveta K-ST (shih "Soletat me traveta" më poshtë) |

**Paneli "Planet"**

| Ikona | Komanda | Çfarë bën |
|---|---|---|
| Plan | `VKPLAN` | Planet e strukturave K-SP në 1:100 (mbi rreshtin e trarëve në model space). Të gjitha katet në të njëjtin format dhe pozicion: zhvendose një fletë me gjerësinë + 50 mm dhe bie saktë mbi tjetrën |
| Gërmimi dhe mbrojtja e gropës | `VKGERMIM` | K-GR: plani i gropës me pilota të kafshuara, berlinez, diafragmë etj. dhe prerjet me kontrollin EC7; gropa vizatohet te dritarja Plani (`docs/MODULI_MODELI.md`) |
| Prerjet e objektit 1-1 | `VKPRERJE` | K-PO: prerja e gjithë objektit ose e një kati, pa armim ose me armim, me kuotat, detajet dhe tabelën; vija vihet te dritarja Plani, pamja "Prerjet" (`docs/MODULI_MODELI.md`) |
| Detajet konstruktive | `VKDETAJE` | K-D: 82 detaje parametrike që marrin përmasat nga projekti, me fletë gati (nyjet, themelet, gërmimi …); zvarriten te fletët K-D ose te fleta e çdo elementi, te skeda "Detajet" (`docs/MODULI_MODELI.md`) |
| Plani i piketimit | `VKPIKETIM` | K-KP: themeli në 1:100 me largësitë e çdo kolone, muri, themeli dhe pilote nga akset (shih "Plani i piketimit") |

**Paneli "Kontrolli"**

| Ikona | Komanda | Çfarë bën |
|---|---|---|
| Kontrollo | `VKKONTROLLO` | Kontrollon të gjitha elementet, shkruan `kontrolli.txt` dhe `kontrolli.csv` dhe hap paletën |
| Armimi live | `VKEDITO` | Hap paletën "Armimi live" për elementin e zgjedhur (shih më poshtë) |
| — | `VKEDITOLIVE` | Ndiz/fik hapjen e paletës me një klikim mbi elementin (si parazgjedhje: ndezur) |
| Vizato hekur | `VKHEKURVIZ` | Vizaton vetë një hekur me PLINE dhe pluginu e njeh si hekur (shih më poshtë) |
| — | `VKHEKURVIZPASTRO` | Heq nga lista hekurat me dorë që i ke fshirë nga vizatimi |
| Hekur me dorë | `VKHEKUR` | Fut hekurin e një kolone (shih më poshtë) |

**Paneli "Prodhimi"**

| Ikona | Komanda | Çfarë bën |
|---|---|---|
| Prerja | `VKPRERJA` | Plani i prerjes nga shufrat 12 m: fletët K-PR (të gjitha elementet) dhe `prerja.txt` |
| Tabelat Excel | `VKEXCEL` | Tabelat e hekurit dhe të betonit të gjithë strukturës në një skedar `.xlsx` (shih më poshtë) |
| Fleta | `VKFLETA` | Formati i fletës dhe shkallët (pamja, prerjet, detajet e nyjeve/arkitrave): për të gjitha kolonat, për një element (K1, MURI 1, KAFAZI 1) ose për një lloj flete (K-K, K-M) |
| Lista e fletëve | `VKLISTA` | K-00 kopertina, K-01 lista e fletëve të vizatuara në këtë sesion dhe specifikimet teknike; një layout për çdo fletë, në rendin e listës (gati për PUBLISH) |
| Të dhënat e projektit | `VKPROJEKTI` | Objekti, investitori, vendndodhja, faza, projektuesi, kontrolloi dhe data: vendosen një herë dhe dalin në tabelën e çdo flete |

`VKNDIHME` jep listën e komandave në rreshtin e komandave.

## Kontrolli: kalon apo nuk kalon, dhe sa duhet

Çdo element (çdo kolonë për çdo kat, çdo tra, mur, soletë dhe themel) merr një nga tre statuset:

- **KALON**: jepet edhe rezerva, p.sh. "mjafton (rezervë 12%)".
- **NUK KALON**: jepet çfarë duhet, p.sh. "mungojnë 492 mm² ≈ 3Ø16; stafa Ø8/12.5 në zonat kritike".
- **PA ARMIM**: jepet sa duhet vënë, p.sh. "duhet sipër As ≥ 394 mm² (p.sh. 2Ø16)".

Paleta ka filtër (Të gjitha / Nuk kalojnë / Pa armim / Kalojnë). Klik i dyfishtë mbi një rresht të çon te elementi në vizatim. Hapja e rreshtit tregon çdo kontroll me vlerën, kufirin dhe nenin e Eurokodit.

**Kolonat**

| Kontrolli | Kufiri |
|---|---|
| As ≥ As,nev (analiza e pluginit nga forcat e MIDAS-it; pa forca: As,nev i MIDAS-it) | — |
| Përkulja biaksiale MEd/MRd (çdo kombinim, të dy skajet, imperfeksioni sipas b dhe h, rendi i dytë kur λ > λlim) | ≤ 100% |
| Seksioni mjafton për forcat (νd dhe ρmax) | përndryshe propozim seksioni |
| ρ | 1% … 4% |
| Shufra për faqe (drejtkëndësh) / në çdo qoshe (poligon, L/T/+) / numri (rreth, ovale) | ≥ 3 / EC2 9.5.2(4) / ≥ 6 |
| Hapësira e lirë | ≥ max(Ø, 25) |
| Largësia e shufrave të mbajtura | ≤ 200 (DCM) / 150 (DCH) |
| Shufrat jo të mbajtura | ≤ 150 mm nga një e mbajtur |
| Hapi i stafave, zona kritike | DCM: min(b0/2, 175, 8dbL); DCH: min(b0/3, 125, 6dbL) |
| Hapi i stafave jashtë zonës kritike | min(20Ø, b, 400); ×0.6 te mbivendosja |
| Hapi i stafave në mbivendosje (mbi soletë, gjithë gjatësia) | ≤ min(h/4; 100 mm), EC8 5.6.3(3)c |
| Stafa në mbivendosje | një degë Ast ≥ s·dbL/50, EC8 5.6.3(4) |
| ωwd | ≥ 0.08 DCM / 0.12 DCH |
| νd = NEd/(Ac·fcd) (NEd nga MIDAS) | ≤ 0.65 DCM / 0.55 DCH |
| Ngujimi i plotë (te baza DCM, kudo DCH) | α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035 |
| Kolonë e fortë – tra i dobët (jo kati i fundit) | ΣMRc ≥ 1.3·ΣMRb, EC8 4.4.2.3 |
| Prerja nga kapaciteti | VRd ≥ γRd·ΣMRc·min(1, ΣMRb/ΣMRc)/lcl, EC8 5.4.2.3 |
| Stafat në nyje | si zona kritike; trarë nga 4 anët → ×2 ≤ 150 mm (EC8 5.4.3.3) |
| DCH | Ø stafe ≥ 0.4·dbL; lcr ×1.5 në dy katet e poshtme; nyjet Vjhd dhe Ash (EC8 5.5.3.3) |
| Mbivendosja me katin sipër (edhe ankerat te reduktimet) | l0 = α6·lbd |
| Kthesa jashtë nyjes: forca anësore kundrejt stafave | EC2 9.5.3(5) |
| Kapiteli: shufra të pjerrëta + stafa; perimetri i shpimit u1 | EC2 6.4.2 (informacion) |
| Ankorimi në themel dhe në majë; kolona te skaji i traut mbështetet te trau | — |
| Kolona nis mbi murin e bazamentit: shufrat brenda murit, përndryshe zgjatet deri te themeli | EC8 4.2.3.3(2) |
| Gjatësia e shufrës | ≤ 12 m |
| Asw/s nga MIDAS | — |

**Trarët** (çdo hapësirë e çdo linje, "T7-2 Aksi C: 2–3"):
- As sipër dhe poshtë në I/M/J (faqja + min(0.1Ln, 50 cm)) kundrejt MIDAS; copat te mbivendosja numërohen një herë;
- As,min = max(0.26 fctm/fyk, 0.0013)·b·d, sipër dhe poshtë;
- As,max = 0.04·Ac;
- të paktën 2Ø14 sipër dhe poshtë vetëm te DCH (EC8 5.5.3.1.3(2)); te DCM vetëm me `beamMin2d14: true` (minimumi i studios mbetet 2Ø16);
- armimi i shtypur ≥ 0.5 × i tërhequri te mbështetjet kritike (EC8 5.4.3.1.2(4));
- Ø nëpër nyjen me kolonën: dbL/hc ≤ 7.5·fctm/(γRd·fyd)·(1 + 0.8νd)/(1 + 0.75kD·ρ'/ρmax) (EC8 5.6.2.2(2)), νd nga kolona sipër nyjes;
- shufrat mbulojnë momentin në çdo vend të hapësirës, jo vetëm në I/M/J: diagrama e As-së së kërkuar zhvendoset me al dhe çdo shufër fiton forcën gradualisht me lbd (EC2 9.2.1.3); shtesat sipër zgjaten vetë kur 0.3·L nuk mjafton;
- stafë e mbyllur në çdo vend të traut; lidhësja C vetëm si shtesë;
- mbivendosja e copave ≥ l0 (EC2 8.7.3, α6 = 1.5, ngjitje e dobët sipër); copat ≤ 12 m;
- hapi i stafave në zonën kritike (lcr = hw DCM / 1.5hw DCH), në mes ≤ min(0.75d, 300), e para ≤ 5 cm nga faqja, Asw/s nga MIDAS;
- hekuri poshtë te skaji i traut ankorohet për VEd·cotθ/2, për ¼ e hekurit të mesit dhe, te kolona, për gjysmën e hekurit sipër (EC2 9.2.1.4, EC8 5.4.3.1.2(4)); te mungesa programi shton shufra ose zgjedh Ø më të vogël;
- ulja nën G + ψ2·Q (EC2 7.4.3: plasaritja, zvarritja φ = 2, tkurrja, hekuri i vendosur) ≤ L/250; mbi të kallëpi ngrihet (≥ 1 cm, deri L/250) dhe ngritja shkruhet te fleta K-B dhe te raporti (RT-24). Ngritja mund të mos pranohet te Rregullat: atëherë trau del i kuq.

**Muret** (vetëm rrjeta e trupit; arkitrat, kapëset U, L-të e qosheve dhe shufrat e hapjeve nuk hyjnë në ρ):
- ρv ≥ 0.2%;
- sv ≤ min(3t, 400);
- horizontalet ≥ max(25% vert., 0.1%), me hap ≤ 400;
- νd = NEd/(Ac·fcd) ≤ 0.40 (DCH 0.35), me NEd të vlerësuar nga sipërfaqja e ndikimit ose të dhënë me dorë te paneli;
- kur νd > 0.15: ngujimi α·ωwd i skajeve, ωwd ≥ 0.08 (DCH 0.12) dhe gjatësia e skajit lc në zonën kritike (EC8 5.4.3.4.2).

## Fletët e mureve (`VKMUR`, K-M)

Rregullat e plota dhe kërkimi: `docs/MURET_MODELET.md`.

- **Prerjet në plan (kafazi dhe muret e tjera):** gjithmonë **1:25**, një për çdo tip kati. Te muri i vetëm prerjet dalin në fletën e murit, pas pamjes, horizontale dhe në të njëjtin drejtim si pamja; ato që nuk nxënë dhe prerjet e kafazit mbushin fletë horizontale (A3, A2 ose A1). Skicat e stafave, kapëseve U dhe L-ve janë në shkallën e prerjes, me brinjët në cm, në krah ose poshtë prerjes; kur përsëriten në të njëjtën fletë, shkruhet "si te prerja n-n".
- **Vendndodhja** rri gjithmonë **në cepin poshtë djathtas** të fletës (Urimi): te fletët e prerjeve, të mureve, të bazamentit, të kolonave dhe të trarëve.
- **Kafazi i ashensorit:**
  - çdo mur i kafazit në fletën e vet: pamja nga jashtë 1:50 (1:75 kur nuk nxë), me etiketat për çdo kat, korsitë e vertikaleve "nØd L=", tabela e hekurit të atij muri, përmbledhja dhe vendndodhja.
- **Muret e tjera** (të drejta, L, T): çdo mur në fletën e vet me pamjen dhe tabelën. Fleta e murit të fundit merr sa më shumë prerje të grupit pa e zmadhuar formatin; të tjerat shkojnë në fletët e prerjeve.
- **Stili i armimit (VAEKU, si Urban Homes, me rregullat e Urimit):**
  - horizontalet në trup janë shufra shpërndarëse të drejta në të dy faqet; stafat e mbyllura vihen vetëm te takimet e mureve (L, T, +) dhe te skajet e murit (elementet skajore); te skajet e lira kapëse U, te qoshet L;
  - vertikalet në majë kthehen 15–20 cm në soletë;
  - arkitrat kanë kthime 90° dhe shufra anësore kur janë > 50 cm;
  - `wallTopHook`, `lintelHooks` = false i kthejnë te stili i vjetër (kapëse U në majë, arkitra e drejtë); `wallHorHoops` = true jep stafa të mbyllura për çdo krah (opsion, jo i parazgjedhur). Shih `docs/MURET_MODELET.md` §9.
- **Mënyra e armimit dhe e fletëve si "Objekti D"** (me ngjyrat, kartushin dhe sistemin tonë; `docs/MURET_MODELET.md` §10):
  - horizontalet thyhen brenda stafave të elementit skajor, pa kapëse U dhe pa L atje;
  - **vertikalet kat për kat si te kolonat** (Urimi, dhjetor 2026): çdo shufër fillon te soleta (ose ankeri në themel) dhe del l0 mbi soletën sipër, ku fillon shufra e katit tjetër; asnjë mbivendosje në mes të murit. Grupet e zhvendosura ○ ◐ ● të Objektit D (copa 3/4/6 m nga 12 m) mbeten opsion (`wallVertStagger` = true);
  - stafat e skajit dendësohen pranë soletave (/10) dhe janë /20 në mes;
  - fleta e murit (K-11) ka rrjetën e plotë, zinxhirin e zonave të stafave, krehrat "StØ8/10" dhe "ShØ12/20", korsitë e vertikaleve për çdo kat me "nØd L=" dhe djathtas tyre zinxhiri ku fillon dhe mbaron çdo shufër (si te kolonat);
  - nën prerjen e murit vjen horizontalja e thyer, një për faqe, me brinjët;
  - prerjet e kafazit (K-15) kanë "nØd" te elementet skajore dhe kuotat me zonat. Rreth çdo muri vijnë horizontalet dhe skicat e stafave pranë vendit ku vihen (`wallCoreAround`).
- **Formati i fletëve (Urimi, dhjetor 2026):**
  - pamja e murit dhe e kolonës mbetet **1:50** dhe zë gjithë lartësinë e fletës: lartësia e elementit përcakton formatin (pak kate → A3 vertikal, më shumë → A2 → A1 vertikal → A0 vertikal); 1:75 vetëm kur 1:50 nuk nxë as në A0 vertikal;
  - **një prerje për çdo kat** te muret, kafazi dhe kolonat (`wallSectionEveryStorey`, `columnSectionEveryStorey`), sepse hekurat mund të ndryshojnë nga kati në kat;
  - dy mure të një kafazi të ulët rrinë bashkë në një A2 vertikale;
  - fletët e prerjeve në plan janë **horizontale** (A3, A2 horizontal ose A1, ai me më pak letër), prerjet krah për krah me hapësirë të barabartë; fleta mbushet sa nxë, pastaj fleta tjetër; vendndodhja në cepin poshtë djathtas;
  - te kolona, kur prerjet janë shumë, ELEMENTI shkon poshtë djathtas me përmbledhjen mbi VENDNDODHJEN në krah të saj.
- **Kolonat, pamja (Urimi, dhjetor 2026):**
  - shufrat **kat për kat**: secila del l0 ≈ 1 m mbi soletë dhe aty fillon shufra e katit sipër, pa mbivendosje apo përthyerje në mes të kolonës;
  - djathtas kolonës: zinxhiri i zonave dhe **krehri i stafave** me "StØ8/10 – StØ8/20" (si K-08 i Objektit D);
  - djathtas korsive: **zinxhiri ku fillon dhe ku mbaron çdo shufër**;
  - grupet ○ ◐ me mbivendosje në mes të katit (Objekti D) mbeten opsion: `columnVertStagger: true` (`docs/KOLONAT_MODELET.md` §4c).
- **Dy ashensorë**: `vk-preview muret --ashensore 2` jep një kafaz me dy ashensorë dhe murin ndarës të përbashkët (T te të dy skajet, me element skajor dhe stafa të mbyllura); `--ndare` jep dy kafaze të veçantë (KAFAZI 1, KAFAZI 2).
- **Muret e bazamentit:** gjithmonë **një fletë tip**, jo çdo mur:
  - detaji tip i prerjes vertikale 1:20: radieri dhe gjuha, kicker-i 15 cm me shiritin ujëndalës, hidroizolimi SBS 2×4 mm, XPS, membrana me kupa, gjeotekstili, drenazhi DN150 në zhavorr, mbushja, argjila dhe trotuari, hekurat me numrat;
  - pamja tip 1:50 me fugën e betonimit (≤ 6 m), detaji i qoshes 1:20;
  - tabela e hekurit për të gjitha muret e bazamentit, tabela e mureve (tipi, vendi, L, t, H, vertikalet, horizontalet, pesha) dhe shënimet me llogaritjen (K0, MEd, VEd ≤ VRd,c, σs, wk).

**Soletat dhe themelet:**
- As/m në çdo drejtim dhe shtresë kundrejt As,min dhe MIDAS;
- hapi kryesor ≤ min(3h, 400);
- hapi i dytë ≤ min(3.5h, 450).

## Fletët e trarëve (`VKTRA`, K-B)

Rregullat e plota dhe kërkimi: `docs/TRARET_MODELET.md`. Mënyra e armimit është ajo e Objektit D (K.30–K.35). Ngjyrat, kartushi, tabelat dhe sistemi janë shablloni ynë.

- **Linjat:** trarët e njëpasnjëshëm në një aks dhe nivel bëhen një linjë mbi kolonat, muret ose trarët mbështetës (trau sekondar). Linjat identike, edhe në akse dhe kate të ndryshme, marrin një markë (T1, T2 …) dhe vizatohen një herë ("Akset A, B, C; 1–4 · × n copë").
- **Fletët:** vetëm A2 horizontale ose A1; trarët e vegjël bashkë sa të mbushet fleta; trau shumë i gjatë vazhdon në fletën tjetër.
- **Copat çdo dy akse:**
  - hekuri vazhdues poshtë dhe sipër ndahet në copa që mbulojnë dy hapësira;
  - poshtë, mbivendosja ka qendrën te aksi i mbështetjes; sipër, në mes të hapësirës; gjatësia l0 = α6·lbd (α6 = 1.5);
  - copat vizatohen jashtë traut **shkallë-shkallë**, çdo copë një rresht më poshtë derisa të mbulohet gjithë trau (sipër copa e fundit afër traut, poshtë copa e parë afër traut), me kuotat e mbivendosjeve.
- **Shtesat sipër** mbi mbështetje 0.3·L nga aksi, të kuotuara nga aksi; në skaje dhe te konsoli me kthim poshtë.
- **Skajet:** kthim 90° brenda mbështetjes fundore: sipër kthehet poshtë, poshtë kthehet lart (Urimi), krahu h − 2(c + Øst), p.sh. 40 cm te trau 50 cm.
- **Ndryshimi i lartësisë** (p.sh. 30x70 → 30x50): shufrat poshtë e kalojnë kolonën deri te faqja e largët dhe kthehen lart, pa mbivendosje në kuota të ndryshme.
- **Stafat** vetëm të mbyllura:
  - dendur max(lcr; drita/4) me Ø8/10 pranë mbështetjeve, Ø8/20 në mes;
  - **te mbivendosjet ≤ min(h/4; 10 cm)** (EC8 5.6.3(4); për b = 30 cm del 7.5 cm, `beamLapStirrups`);
  - stafa e brendshme për b > 36 cm; stafa varëse ku mbështetet trau sekondar; hekur anësor Ø12/30 për h ≥ 60 cm.
  - kur prerja (Asw/s) kërkon më shumë se Ø8 me këtë hap: Ø10 (`beamStirrupDiaMax`), pastaj edhe 2 degë; hapi nuk zbret nën 7.5 cm dhe degët nuk janë më afër se 8 cm (`beamLegMin`).
- **Ø kryesor 20** (`beamDiaMain`): detajuesi e ul vetëm kur nuk kalon kolonën sipas EC8 5.6.2.2(2). Me 0 zgjedh Ø-në më të vogël që mjafton (Ø16 e lart).
- **Hapësira e lirë ≥ max(Ø; 25 mm)** (EC2 8.2(2)), edhe te mbivendosjet: shufrat që nuk nxënë kalojnë në shtresë të dytë, me copat, numrat dhe mbivendosjet e veta në fletë; kontrolli e tregon për çdo hapësirë të trarit.
- **Fleta (horizontale, A3 → A2H → A1 → A0), e organizuar si Objekti D K.30/K.31:**
  - **majtas pamjet 1:50**, njëra nën tjetrën. Çdo rresht ka **jo më shumë se 2 hapësira** (`beamRowSpans`); pjesa tjetër e trarit **vazhdon poshtë**, e ndarë te një aks. Copa që del pak përtej ndarjes (mbivendosja) vizatohet e tëra në rreshtin ku ka pjesën më të madhe; copa e gjatë pritet te aksi me "→ vazhdon poshtë" / "nga rreshti sipër ←";
  - në pamje: akset sipër e poshtë, kolonat e prera, etiketat "T7-1 30x70", shenjat e prerjeve mbi tra; **nën tra zinxhiri i zonave dhe krehri** me një dhëmb për çdo stafë dhe "(nr) StØ8/10" për çdo zonë; copat shkallë-shkallë sipër dhe poshtë;
  - **në mes prerjet 1:20** (numëruar në vazhdim për gjithë fletën) dhe **SPECIFIKIMI I STAFAVE**: çdo stafë në shkallën e prerjeve me brinjët jashtë–jashtë në cm, grepin 135° me gjatësinë dhe "(nr) StØ8 L=…"; kur fleta ka disa trarë, e njëjta stafë vizatohet një herë, me emrat (dhe numrat) e trarëve sipër; stafat e dyfishta (4 degë) edhe me skicën e vendosjes;
  - **djathtas** tabela e hekurit "ELEMENTI – T7 (2 copë)" dhe përmbledhja për çdo tra (skica e shufrës përgjatë trarit: këmbët e shufrave të poshtme lart, të sipërmeve poshtë, me gjatësitë në cm që mblidhen në L); vendndodhja në cepin poshtë djathtas;
  - disa trarë në një fletë kur nxënë pa e zmadhuar atë; trau që nuk nxë as në formatin më të madh (`beamSheetMax`, Urimi: **A1**) **vazhdon në fletën tjetër** ("PJESA 1/2", "→ fleta tjetër"), me rreshtat të ndarë sa më njëlloj ndërmjet fletëve, dhe çdo copë numërohet në tabelën e pjesës ku bie mesi i saj. Prova: `vk-preview trare --gjate` (12 hapësira në 6 rreshta, 3 rreshta në secilën nga dy fletët A1).
- **Trarë në kuota të ndryshme, në pjerrësi, konsolë dhe prerje të ndryshme** (`docs/TRARET_MODELET.md` §0 dhe §8):
  - hap ≤ 75 mm te kolona → shufra kalon me pjerrësi 1:6; hap më i madh → shufrat ndahen: drejt lbd brenda kafazit fqinj ose me kthim te faqja e largët; hap ≥ h → dy linja;
  - hap në mes të hapësirës (pa kolonë), thyerje në pjerrësi, çati me kulm: kryqëzim te faqja konkave, përkulje te konvekse, stafa pingul me aksin dhe stafa të mbyllura në ±h/2 te thyerja;
  - konsolë (horizontal, në kuotë tjetër, i pjerrët): hekuri kryesor sipër, ≥ max(lbd; gjatësia e konsolit) në hapësirën e pasme, kthim poshtë te skaji i lirë, stafa të dendura te rrënja;
  - ndryshim gjerësie (p.sh. 30x70 → 60x25 i sheshtë → 40x60): secili tra ankorohet me kthim brenda kolonës;
  - pamja K-B shtrihet përgjatë aksit, me hapat, kuotat te nyjet dhe "i=x%".

  Provë: `vk-preview trare-kuota dalja/` (8 akse: hapa te kolonat, kulm çatie, thyerje, hap pa kolonë, hap > h, prerje të ndryshme, konsolë). Te Claude: `load_demo` me `beam_levels=true`.
- **Kolonat dhe muret mbi tra:**
  - ankerat zbresin deri mbi hekurin poshtë të traut, me këmbë brenda stafave;
  - nën to stafa të dendura (gjatësia + 2h nga secila anë, EC8 5.4.3.1.2(2)), pa mbivendosje të shufrave kryesore;
  - kontrolli shton rreshtat e lidhjes;
  - te K-B dalin cungu me ankerat dhe një prerje nëpër të.

  Provë: `vk-preview mbi-tra dalja/` (kolonë 40x40 në mes të traut 50x90, mur t=25 mbi traun 40x80). Te Claude: `load_demo` me `planted=true`.

## Kopertina, lista e fletëve dhe të dhënat e projektit

- **Të dhënat e projektit** (VAEKU struct: butoni "Të dhënat e projektit…"; AutoCAD: `VKPROJEKTI`) vendosen një herë dhe ruhen te `vk_projekti.json` pranë `vk_cad.json`. Një fushë e zbrazur merr sërish vlerën e modelit.
- **Klasa e betonit dhe e çelikut** në shënimet e të gjitha fletëve është ajo me të cilën armohet: e rregullave, kur e ke ndryshuar atje, përndryshe e modelit.
- **Eksporto projektin** (DWG, DXF, PDF) i fillon fletët me K-00 KOPERTINA, K-01 LISTA E FLETËVE dhe SPECIFIKIMET TEKNIKE (materialet, shtresat mbrojtëse, mbivendosjet për çdo Ø, kthesat), të gjitha A3. Fletët dalin në rendin e listës: K-KP, K-SP, K-TH, K-K, K-M, K-B, K-S, K-ST, K-SH, K-RA, K-PI, K-PR.
- Në AutoCAD lista ndërtohet nga fletët që janë vizatuar në këtë sesion: vizatoji më parë, pastaj `VKLISTA`.

### Për oponencë: kolonat dhe trarët vetëm tipikë

- **Eksporto projektin → Për oponencë (vetëm tipikët)**: planet, themeli, muret, soletat dhe shkallët dalin të plota; nga kolonat dhe trarët del një përfaqësues për çdo prerje dhe skemë (një hapësirë, i vazhduar, me konsol, i pjerrët, që mban kolonë).
- Përfaqësuesi është ai me më shumë hekur për metër. Markat mbeten ato të projektit; fletët rigrupohen, prandaj numrat K-B dhe K-K mund të jenë të tjerë nga ata të projektit të zbatimit.
- Lista e fletëve tregon për çdo përfaqësues prerjen, sa copë janë dhe cilat marka mbulon.
- Te dritarja "Cilat fletë vizatohen / eksportohen?" butoni **Vetëm tipikët** i shënon ata; me Claude: `draw_columns` / `draw_beams` me `marks = "typical"`.

## Plani i piketimit (`VKPIKETIM`, K-KP)

- Plani i nivelit më të ulët në **1:100**: akset, zinxhirët, kuotat aks–faqe te çdo kolonë, themelet, kokat dhe pilotat. Trarët, soletat dhe shkallët nuk dalin.
- **Tabelat** në të njëjtën fletë, djathtas ose poshtë planit; zgjidhet letra më e vogël, dhe vetëm kur nuk nxënë vazhdojnë te K-KP-02:
  - kolonat, themelet dhe kokat: largësia e faqeve nga aksi vertikal ("majtas | djathtas") dhe nga ai horizontal ("poshtë | lart"); ato me largësi të njëjta janë një rresht me numrin dhe kryqëzimet; kolona e rrotulluar ka këndin (∠);
  - muret: trashësia, aksi, faqet, gjatësia dhe fillimi–fundi ("1+15 ÷ 3−15");
  - pilotat: një rresht për secilën, me të njëjtin numër si në plan; X dhe Y nga aksi te qendra, kreu dhe maja.
- **Pikat P1–P4** te qoshet e akseve (te planet radiale: qendra e harqeve): koordinatat lokale janë gati, X/Y KRGJSH-2010 i plotëson topografi.
- Kur forma është e gjitha në njërën anë të aksit, shkruhen të dyja faqet me shenjë: "+130 ÷ +170".

## Planet e strukturave (`VKPLAN`, K-SP)

Rregullat e plota dhe kërkimi për llojet e soletave: `docs/PLANET_SOLETAT.md`. Pamja dhe ngjyrat janë ato të Union Bank K-KP-07.

- **Shkalla:** gjithmonë **1:100**. Fleta zgjidhet sipas planit, më e vogla horizontale që e nxë. 1:150 ose 1:200 vetëm kur nuk nxë as në A0.
- **Katet njëri mbi tjetrin:** të gjitha planet e projektit dalin në të njëjtin format dhe pozicion, me akset, kutitë dhe titullin në të njëjtin vend. Dy kate në një fletë (njëri mbi tjetrin, me të njëjtin X) vetëm kur nxënë pa e zmadhuar formatin.
- **Kuotat e jashtme** nisin **2 m larg objektit**: faqet e kolonave, akset, gjithsej. Kuotat aks–faqe dalin te çdo kolonë, edhe në akse të pjerrëta ose harkore.
- **Djathtas poshtë:** çelësi i kuotave, me legjendën mbi të. Pa tabelë elementesh dhe pa brez poshtë.
- **Elementet:**
  - kolonat dhe muret e prera janë portokalli; trarët dhe elementet nën soletë janë gri me ndërprerje;
  - soletat janë krem, me rombin "S20 / h=20", shigjetat e drejtimit dhe dritat;
  - travetat kanë blloqet 50x50;
  - soletat në kuotë tjetër (−0.15, të ulura) kanë kuotën nën romb;
  - shkallët kanë ngjitjet dhe shigjetën; rampa ka pjerrësinë dhe kuotat; pishina ka kuotën e fundit;
  - katet identike bëhen një plan TIP.
- **Tekstet nuk mbivendosen:** etiketat kërkojnë vend të lirë dhe kuotat e ngushta dalin anash ose një rresht më lart. Prova `SheetClashTests` e kontrollon për çdo fletë të demove.
- **Pushimi i shkallës pa tra** te skaji i largët: trau 25x40 supozohet, vizatohet me vijë të kuqe të ndërprerë me shënimin "(supozuar)", del te legjenda dhe te SHËNIMET.
- **Shkrimet e planit** janë së paku 2.5 mm në letër; vetëm emri që nuk nxë në tra a në krah të shkallës zvogëlohet deri 1.8 mm.
- **Shkallët**: "LART" pranë kuotës ku nis shkalla dhe vija e prerjes rreth 1 m mbi kat. Shkallët pa markë nga Revit-i quhen SHK1, SHK2, … sipas vendit
  në plan (`StairTowers.Marks`); ato krejt të njëjta kanë të njëjtin emër.
- **Tra pa mbështetje** (`BeamEnds`): skaj i lirë mbi 2.5 m, copë deri 60 cm që del jashtë mbështetjes pa mbajtur gjë, ose tra pa asnjë mbështetje – te vërejtjet e modelit.
- **Brezi bosh** 12÷60 cm midis dy soletave (`PlanGaps`): del si vërejtje, me aksin dhe gjerësinë, sepse zakonisht mungon trau.
- **Planet organike:**
  - te akset radiale: qendra O dhe këndet në grade ("15°", gjithsej "75°", këndi me horizontalen);
  - te akset harkore: rrezet ("R=8.00");
  - zinxhiri sipas rrezes, 2 m larg;
  - kuotat e skajit të lirë në çdo aks radial;
  - rrezet e skajeve harkore të soletës ("R=7.00 (O)").

## Gropa e ashensorit (K-TH, me `VKSOLETE`)

Rregullat e plota: `docs/THEMELET_MODELET.md` §1.

- **Modeli:**
  - Elementi themel ose soletë me tipin "GROPA…" ose "PIT". Konturi është drita e gropës, kuota e tij është faqja e fundit; `B` = trashësia e fundit. Pllaka e modeluar më e madhe se hapja e radierit merret me përmasat e jashtme: drita është hapja.
  - Radieri merr hapjen e gropës. Anësoret marrin trashësinë e fundit, më të trasha se muret e kafazit.
- **Armimi** (si Objekti D K.06):
  - U-X dhe U-Y sipër e poshtë: e njëjta formë, e zhvendosur një Ø;
  - sythe të mbyllura në anësore;
  - gjatësoret X/Y në të dy faqet;
  - kalorës Ø14, 1 copë / 2 m².
- **Kontrollet:** fundi nga presioni i tokës (ql²/12), anësoret nga shtytja e dheut K0·(γz + q).
- **Dy ashensorë ngjitur:** muri ndarës i kafazit zbret deri te fundi i gropës, me sythet dhe gjatësoret e veta. Gropat e njëjta dalin një herë "(×n)".
- **Pa gropë në model:** kur kafazi zbret nën radier, gropa supozohet (fundi te këmba e mureve, pllaka 50 cm) dhe lajmërohet.
- **Fleta:** A2 vertikale (A1 kur nuk nxë).
  - Sipër: plani 1:50 dhe prerjet e betonit 1:50.
  - Poshtë: prerjet e armimit a-a dhe b-b 1:25, me U-në dhe gjatësoret e shpalosura në shkallë; në krah tabelat dhe skicat.

## Pilotat dhe kokat mbi pilota (K-TH, me `VKSOLETE`)

Rregullat e plota: `docs/THEMELET_MODELET.md` §5 dhe §6.

- **Njohja:**
  - pilotë: kolona ose themeli pa kontur me emrin PILOT/PILE/PALO ose marka PLn; nga MIDAS edhe kolona krejt nën nivelin më të ulët;
  - nga Revit edhe familjet e themelit "Pile" dhe pilotat brenda familjes së kokës ("Pile Cap-3 Pile");
  - koka: themeli me kontur që ka pilota nën të (KOKË, PILE CAP, PLINT ose ≤ 80 m²); radieri mbi pilota mbetet radier.
- **Pilota** (EC2 9.8.5, EN 1536, EC8-1 5.8.4):
  - gjatësoret As ≥ tab. 9.6N, ≥ 6Ø16, hapi i lirë 100…200; nën 10D vazhdon gjysma kur mjafton;
  - kafazi në copa të barabarta ≤ 12 m me mbivendosje l0, drejt lbd në kokë (me këmbë kur koka nuk mjafton);
  - spiralja e dendur në 2D nën kokë, unazat çdo 2.5 m, distancuesit, tubat sonikë;
  - NRd me diametrin e reduktuar (EC2 2.3.4.2); kapaciteti gjeoteknik mbetet te raporti gjeoteknik.
- **Koka** (EC2 9.8.1, 6.5):
  - shtylla–tërheqëse me z = 0.9d, θ ≥ 40°, nyjet dhe prerja te faqja e kolonës;
  - brezat poshtë mbi vijat e pilotave (≤ 1.5D), 3 pilota me breza anësore; As,min në çdo drejtim;
  - rrjeta U poshtë e sipër dhe kurora anësore e mbyllur.
- **Grupimi:** pilotat dhe kokat e njëjta dalin një herë "PLn (×n)", "KKn (×n)" (kokat edhe të rrotulluara).
- **Fletët K-TH** (A2 horizontale, A1 kur nuk nxë):
  - pilotat: pamja 1:50 me copat, spiralen, kuotat dhe zinxhirët, prerja 1:20, tabela e pilotave, e hekurit dhe përmbledhja;
  - kokat: plani 1:25 me brezat dhe rrjetën, prerjet a-a dhe b-b 1:25, tabela e hekurit dhe "KONTROLLI I KOKAVE".
- **Plani K-SP:** pilotat me vijë të ndërprerë dhe marka PLn, kokat me rombin KKn / h.
- **Kontrolli:** pilotat dhe kokat dalin në paletë me armimin e projektuar ("kalon"), jo si "pa armim".

## Themelet e veçuara, shiritat dhe trarët lidhës (K-TH me `VKSOLETE`, K-B me `VKTRA`)

Rregullat e plota: `docs/THEMELET_MODELET.md` §3 dhe §4.

- **Njohja:**
  - themel i veçuar: themeli me kontur me 1–4 kolona mbi të (VEÇUAR/PLINT/FOOTING/PAD/THn ose ≤ 40 m²);
  - shirit: themeli nën mure pa kolona (SHIRIT/STRIP ose L ≥ 2.5·B); nga Revit edhe `WallFoundation`;
  - tra lidhës: trau në nivelin e themelit, jo mbi radier (marka TLn).
- **Projektimi:**
  - toka me sipërfaqen efektive B′·L′ (EC7 Aneksi D), σlej nga rregullat (`SoilAllow`, `GroundType`, `SeismicAg` te `Urim.cs`);
  - themeli i veçuar, i përbashkët dhe ekscentrik me tra balancues (R = N·l/(l − e));
  - përkulja 0.15c brenda faqes, prerja, shpimi me perimetrin e prerë nga skajet, fitilat në shtypje;
  - trarët lidhës: ρ ≥ 0.4 % sipër e poshtë + forca lidhëse EC8-5 5.4.1.2, trau balancues edhe N·e.
- **Grupimi:** themelet e njëjta (edhe të rrotulluar) dalin një herë "THn (×n)", shiritat "TSn (×n)".
- **Fletët K-TH** (A2 horizontale): plani 1:25 me rrjetën, trarët lidhës, akset dhe kuotat; prerjet a-a/b-b 1:25 me fitilat dhe nivelet;
  prerja tip e shiritit 1:20; tabelat e themeleve, e hekurit dhe përmbledhja.
- **Plani K-SP:** themelet me romb THn / h dhe TSn / h, trarët lidhës TLn.
- **Kontrolli:** çdo themel del në paletë me presionin, prerjen, shpimin dhe fitilat.

## Armimi i soletave (`VKSOLETE`, K-S dhe K-TH)

Rregullat e plota: `docs/PLANET_SOLETAT.md` §0b.

- **Baza** është plani K-SP i katit (akset, kuotat e jashtme, kolonat, muret, trarët, hapjet, shkallët), në 1:100 dhe në të njëjtën kornizë: fletët bien saktë njëra mbi tjetrën.
- **Fletët A2 ose A1, sa më pak letër:** rrjeta e poshtme dhe e sipërme, X dhe Y. Një plan për fletë, X dhe Y bashkë, ose të katër planet e katit në një fletë kur ka pak soletë. Te ndërtesat e gjata tabelat dalin në brez nën plan. Katet identike dalin një herë ("TIP"). Radieri del si K-TH, soletat si K-S.
- **Djathtas, nga poshtë lart:** çelësi i kuotave, legjenda, tabela përmbledhëse dhe **tabela e hekurit** (sipër legjendës). Tabela e gjatë vazhdon në kolonën fqinje.
- **Projektimi (EC2):** panelet ndërmjet trarëve dhe mureve; një ose dy drejtime ose konsolë; momentet pl²/8…/16 dhe pl²/2; As nga momentet ose nga MIDAS kur jep më shumë; rrjeta minimale Ø8/20. Me rezultate analize merren momentet Mxx, Myy, Mxy të çdo pllake (Wood-Armer, rregulli RS-18), edhe te radieri dhe te travetat e kryqëzuara; shih `docs/SOLETAT_ARMIMI.md`.
- **Shufrat:** rrjetat nga trari në tra me këmbë (poshtë lart, sipër poshtë te skajet); gjatësitë me numra fiks (çdo 5 cm); mbi 12 m bashkime të zhvendosura; shtesat sipër mbi mbështetjet; 2Ø12 rreth hapjeve; format organike me L=var.
- **Në plan:** një shufër përfaqësuese për pozicion me vijën e shpërndarjes dhe etiketën "23Ø8/20 L=560", pa mbivendosje.
- **Soleta pa trarë:**
  - shiritat e kolonave sipas Aneksit I të EC2;
  - shtesa sipër mbi çdo kolonë (0.30·l nga faqja), shufra integriteti poshtë nëpër kolona;
  - kontrolli i shpimit për çdo kolonë: para kunjave dendësohen shtesat; kur duhen, dalin kunjat me kokë në shina (SHn)
    me tabelën "KONTROLLI I SHPIMIT".
- **Prerja e rrjetave të gjata** (radieri dhe çdo soletë mbi 12 m): në çdo rresht shufrat e mesit janë të plota 12 m, pritet vetëm e para dhe e fundit; bashkimet e rreshtave fqinjë zhvendosen ≥ 1.3·l0 (`SlabDesign.CutRows`).
- **Radieri** (K-TH) është soletë pa trarë e përmbysur nën presionin neto të tokës q = max(100 kN/m², ΣN/A):
  - rrjetat e njëjta poshtë e sipër, me U te skajet;
  - shtesat poshtë nën kolonat dhe nën muret, ndërmjet shufrave të rrjetës; kur janë 5 a më shumë pozicione (`raftExtraSheetMin`) dalin në fletën e tyre, bashkë me tabelën e shpimit;
  - te konturet e pjerrëta ose me hark rreshtat e rrjetës ndajnë të njëjtat vija mbivendosjeje, që të ketë pak pozicione (shufra të plota 12 m, skajet me hap 50 cm);
  - shpimi nën çdo kolonë me reaksionin e tokës brenda perimetrit (EC2 6.4.4(2)), tabela "SHPIMI NËN KOLONAT";
  - kalorësit (Ø16/Ø20/Ø22, 1 copë/m²) në tabelën e hekurit dhe detaji 1:20 i skajit (betoni i varfër, hidroizolimi, U, kalorësi, muri me fitilat).
- **Kapitelet dhe pllakat e trashësimit** (nga kolona poshtë soletës):
  - në plan me vijë të ndërprerë dhe etiketë KPn;
  - shpimi brenda dhe jashtë kokës (EC2 6.4.2(8)–(12)), shtesat sipër me d + hD, shiriti i kolonave sa pllaka;
  - rrjeta e pllakës me këmbë lart dhe detaji 1:25 i prerjes nëpër kolonë në fletën K-S.
- **Soleta transferuese:**
  - njihet nga kolonat që nuk vazhdojnë poshtë (kryq në plan);
  - rrjetat ≥ 0.1 % Ac, brezat poshtë nën kolonat e transferuara (c + 2d, 0.8·P·a·b/l);
  - kontrolli i prerjes në brez, shpimi nën kolonë dhe te mbështetjet, shënimet për pritjet, betonimin dhe EC8.
  - Provë: `vk-preview soletat`.
- **Katalogu i armimit të soletave**, me rregullat R1–R62 dhe çfarë zbaton plugin-i: `docs/SOLETAT_ARMIMI.md`.

## Shkallët (`VKSHKALLE`, K-SH)

Shkallët vijnë nga Revit-i: krahët (elemente `Stair` me ngritje) dhe pushimet (pa ngritje) me të njëjtën markë, p.sh. SHK1. Pluginu:

- **Njeh skajet** e çdo krahu: pushimi (kur prek një pushim në atë kuotë), soleta e katit ose radieri. Te skaji i largët i pushimit kërkon murin ose traun mbështetës; kur nuk ka, supozon tra pushimi 25×40 dhe e shkruan te shënimet (pa të duhet MEF).
- **Projekton** krahun dhe pushimin si një pllakë të thyer (EC2): ngarkesa krahu 25·(t/cosα + r/2), pushimi 25·t, veshja 1.5 dhe e përkohshmja 4.0 kN/m²; `Mhap = 0.8·M0` dhe `Mmb = M0·8/12` kur të dy skajet janë monolitë; l/d (7.4.2), VRd,c (6.2.2), As,min, hapi ≤ min(2t, 250), shpërndarëset ≥ 20 %.
- **Gjunjët** si në katalog (`docs/SHKALLET_MODELET.md` §5): në faqen konkave shufrat kryqëzohen dhe vazhdojnë drejt deri te mbulesa e faqes tjetër me ≥ lbd pas pikës ku priten faqet; në faqen konvekse shufër e përkulur; 2Ø8 shtesë te çdo gju. Krahu mbi radier futet drejt në radier ≥ lbd.
- **Pozicionet** për krah: kryesoret poshtë, poshtë pushimi/soleta → krah, sipër te gjuri i poshtëm, sipër pushimi/soleta → krah, sipër te gjuri i sipërm, shpërndarëse Ø8/20 poshtë e Ø8/25 sipër, 2Ø8 te gjunjët; pushimi tërthor Ø8/20 në të dy faqet. Gjatësitë në 5 cm.
- **Fleta K-SH** (A2 horizontale, edhe për shkallën me tre krahë; A1 vetëm kur nuk nxë; përmbajtja si RUBINI K-SH-04): prerja gjatësore e çdo krahu 1:25 me betonin, shkelësit, mbështetjen dhe hekurat në formën e vërtetë, plus hekurat e shpalosur jashtë prerjes me brinjët (cm) dhe "(n) nØd/s L="; plani 1:50 me vijat e prerjeve a-a/b-b; prerja tërthore 1:20; tabela e të dhënave (pEd, MEd, As, l/d, V/VRd), tabela e hekurit me skicat dhe përmbledhja. Një tip shkalle në fletë; shkallët e njëjta në disa kate bashkohen (×n).
- **Ndryshimet**: `VKEDITO` dhe kliko krahun në fletë ose në plan → kryesoret, sipër te gjunjët, shpërndarëset (Ø/hapi). Kontrollet dalin te `VKKONTROLLO` (kategoria Shkallë).
- **Prerjet në lartësi** (fleta e parë e çdo shkalle, p.sh. K-SH-01 "SHKALLA SHK1 – PRERJET NË LARTËSI"): dy prerje të objektit nëpër shkallë, nga radieri deri te kati i fundit, në 1:50:
  - **A-A gjatësore** përgjatë krahut më të gjatë, **B-B tërthore** nëpër mes të krahëve (te shkalla L: përgjatë krahut të dytë; te helikoidalja: nëpër qendër, pingul me njëra-tjetrën);
  - betoni i prerë gri, **pa vija ndarëse** ndërmjet elementeve monolitë (krah–pushim–soletë–tra–radier), si RUBINI; elementet pas planit të prerjes me vija të holla dhe pa vijat e fshehura (ato me ndërprerje vetëm kur duken nëpër një hapje);
  - kuotat e kateve dhe të pushimeve, "n×r=…" për çdo krah dhe lartësia e katit djathtas, zinxhiri poshtë (akset, shkelësit "(n−1)×g=…", pushimet), akset me rrathë, thyerjet te skajet;
  - hekurat kryesorë të krahëve të prerë (sipas fletës së armimit), plani 1:50 me vijat A-A/B-B dhe tabela e të dhënave (kati, paraqitja, mënyra, krahë, n × r / g, B, t);
  - fleta më e vogël vertikale që i nxë (A2 → A1V → A0V; 1:100 vetëm kur s'nxë as A0V).
- **Të gjitha llojet e shkallëve**: U me pushim në mes, një krah, në vijë me pushim, L me pushim në qoshe, tre krahë rreth vrimës, helikoidale (vija e ecjes e lakuar nga Revit-i, shkelësit radialë edhe në planin K-SP), konsol nga muri, sharrë (pllakë e palosur) dhe tërthore ndërmjet mureve. Prerjet dhe armimi dalin për të gjitha (`docs/SHKALLET_MODELET.md` §1–§12); shkalla që nuk lexohet del e kuqe te lista dhe te kontrolli, me arsyen.
- **Helikoidalja dhe shkelësit e kthyer**: krahu llogaritet me elementë të fundmë (përkulja, përdredhja dhe forcat në plan), me dy rrjeta dhe stafa të mbyllura; muri anash e mban krahun me lidhëse, ose jo, sipas rregullit RL-12. Fleta K-SH: plani i hekurit poshtë dhe sipër, prerja e çdo këmbe ose e shpalosur, tabela dhe kontrollet (`docs/SHKALLET_MODELET.md` R-SH21).
- **Konsol, sharrë dhe tërthore** (R-SH22, rregulli RL-13): muret anash gjenden vetë. Konsoli: çdo shkelës me hekurin sipër në mur, stafa të mbyllura, ulja e majës dhe momenti që merr muri; shufrat sipër lihen para derdhjes së murit. Sharra: stafa të mbyllura që kryqëzohen te çdo qoshe rreth 4 shufrave tërthore, ulja dhe frekuenca. Tërthorja: shufra nga muri në mur dhe U të lëna në të dy muret. Pushimet e tyre llogariten dhe vizatohen në të njëjtën fletë.

Provë pa AutoCAD: `vk-preview shkallet dalja/` (shkalla U e demos së planeve: mbi radier, në bodrum dhe 3 kate të njëjta → 4 fletë: prerjet + 3 të armimit); `vk-preview prerjet dalja/` (9 shkallë, një nga çdo lloj, në 3 kate mbi radier → 26 fletë K-SH dhe planet K-SP). Te Claude: `load_demo` me `stairs=true`.

## Rampat (`VKRAMPE`, K-RA)

Rampa është një soletë me tipin RAMP… ose me kuota të ndryshme në kontur (Revit: soleta me "Slope Arrow" ose konturi me z). Pluginu (`docs/RAMPAT_MODELET.md`, R-RA1…R-RA14):

- **Gjeometria** nga kuotat e konturit (plani më i afërt): pjerrësia i, gjatësia horizontale Lh, gjerësia e lirë B, kuotat e skajeve. Paralajmëron kur i > 15 % (i pranueshëm vetëm për garazh privat, ≤ 20 %) dhe kur mungon kalimi ≤ 5 % para rrugës për i > 10 %.
- **Skema** zgjidhet vetë: mure anësore paralel me pjerrësinë në të dy anët (≥ 80 % e gjatësisë) dhe B ≤ 7 m → pllakë **tërthore** mbi muret (rasti i bodrumeve); përndryshe **gjatësore** ndërmjet mbështetjeve të skajeve; ose **mbi tokë**.
- **Skajet**: radieri (pllakë e trashë në kuotën e skajit), soleta e katit, tra/mur tërthor ose skaj i lirë.
- **Projektimi** (EC2): g = 25·h + 1.5, q = 2.5 kN/m² (kat. F); `Mhap = pEd·l²/10`, `Mmb = pEd·l²/12`, l = B + min(h, t); As,min, hapi ≤ min(2h, 250), VRd,c, plasaritja wk ≤ 0.3 mm me hapin maksimal të tab. 7.3N (σs nga ngarkesa e përhershme); mbulesa sipër 3.5 + 1 cm për vijat kundër rrëshqitjes, poshtë 3 cm.
- **Hekurat**: kryesoret poshtë (tërthore, futen në mur ≥ 10Ø), sipër tërthore me këmbë poshtë në mur ≥ lbd, rrjeta e sipërme e plotë ≥ Ø10/20, shpërndarëset gjatë pjerrësisë ≥ 20 % dhe ≥ Ø10/20, copat ≤ 12 m me mbivendosje. Te radieri gjatësoret futen drejt ≥ lbd; te soleta faqja konkave kryqëzohet ≥ max(lbd, 40Ø) dhe konvekse përkulet (Δα ≤ 6°: të dyja të përkulura + kapëse U Ø8/20); skaji i lirë me U (këmbë ≥ 2h) dhe 2Ø12 (EC2 9.3.1.4). Tërthoret nuk vihen brenda radierit.
- **Fleta K-RA** (formati më i vogël horizontal; demo A2H): prerja a-a gjatë rampës 1:50 me betonin, radierin, të gjitha hekurat në formën e vërtetë, kuotat dhe pjerrësinë; plani 1:100 i rrotulluar sipas pjerrësisë me vijat e prerjeve; prerja b-b tërthore 1:20 me muret; detajet 1:20 të gjurit dhe të skajit të lirë; tabela e të dhënave, tabela e hekurit dhe përmbledhja.
- **Soletat**: rampa nuk armohet më si soletë te K-S; fleta e soletës ka shënimin "armimi në fletët K-RA".
- **Ndryshimet**: `VKEDITO` dhe kliko rampën në plan ose në fletë → kryesoret, rrjeta e sipërme, shpërndarëset (Ø/hapi). Kontrollet dalin te `VKKONTROLLO` (kategoria Soletë, rreshti "Rampa R1").

Provë pa AutoCAD: `vk-preview rampa dalja/` (rampa e demos së planeve: −2.80 → ±0.00, 16.5 %, mbi radier, mure anësore, skaji i sipërm i lirë).

## Pishinat (`VKPISHINE`, K-PI)

Pishina është një soletë me tipin PISHIN/POOL/BASEN me katër mure mbi të (vaskë drejtkëndëshe). Pluginu (`docs/PISHINAT_MODELET.md`, R-PI1…R-PI14, EN 1992-3):

- **Gjeometria**: përmasat e brendshme Lx × Ly, trashësia e murit hw dhe e fundit hb, lartësia H nga fundi te maja, niveli i ujit Hw = H − 12 cm (skimer), dalja e fundit jashtë murit; e varur kur ka trarë ose kolona nën fund (vetëm paralajmërim).
- **Rastet**: A – bosh me dhé (K0 = 0.5, γ = 19, q = 5 kN/m², uji nëntokësor nga `WaterDepth`); B – plot pa dhé (prova e mbushjes); muret si konsola nga fundi, faktori 1.35; VRd,c te baza.
- **Papërshkueshmëria** (klasa 1): hekuri në çdo faqe ≥ kc·k·fctm·(h/2)/fyk, Ø12–16, hapi ≤ 15 cm; plasaritja nga pengimi i bazës wk = sr,max·0.5·(αc·T1 + εca) dhe nga përkulja (EC2 7.3.4) ≤ wk1 = 0.225(1 − hD/45h); hapi zvogëlohet, pastaj rritet Ø. Mbulesa 5 cm uji, 3.5 cm dheu, 4 cm poshtë. UPL: 0.9·G ≥ ngritja kur jepet uji nëntokësor.
- **Hekurat**: vertikalet e të dy faqeve si fitila L me këmbë në rrjetën e poshtme ≥ lbd; horizontalet në shtresën e jashtme (copat ≤ 12 m me mbivendosje); qoshet me U horizontale 60Ø; shufrat e përkulura në pjerrësimet 15×15 (qoshet vertikale dhe nyja mur–fund); maja me U + 2Ø12; fundi me rrjetë poshtë dhe sipër, e sipërmja me këmbë lart te faqja e jashtme ≥ lbd; kalorës të mbyllur 1/m². Kicker 15 cm me kordon hidrofil.
- **Fleta K-PI** (formati më i vogël horizontal; demo A2H): prerjet a-a (me ndërprerje kur L > 4.2 m) dhe b-b 1:25 me betonin, kicker-in, membranën, nivelin e ujit, dheun dhe të gjitha hekurat; plani i fundit 1:50 me prerjet; D1 qoshja e mureve në plan 1:10; D2 nyja mur–fund 1:10; tabela e të dhënave (A/B, pengimi, wk/wk1, UPL), tabela e hekurit, përmbledhja dhe shënimet (betoni XD2, mbulesa, nyjet, vrimat, hidroizolimi, prova e mbushjes).
- **Muret dhe soletat**: muret e pishinës nuk armohen më te K-M dhe fundi nuk armohet te K-S (shënim "armimi në fletët K-PI"); në planet K-SP mbeten të vizatuara.
- **Ndryshimet**: `VKEDITO` dhe kliko fundin ose një mur të pishinës → vertikalet nga uji dhe nga dheu, horizontalet, rrjetat e fundit (Ø/hapi). Kontrollet dalin te `VKKONTROLLO` (kategoria Soletë, rreshti "Pishina P1").

Provë pa AutoCAD: `vk-preview pishina dalja/` (pishina e demos së planeve: 8.00 × 3.50 m, fundi −1.50, mure 25 cm, fund 30 cm).

## Soletat me traveta (`VKTRAVETA`, K-ST)

Soleta me traveta është soleta me tipin TRAVET / ST 30 / BLLOK / LATERO / POLIST / EPS (njëdrejtimëshe kur emri ka NJË DREJTIM / 1D, përndryshe e kryqëzuar), plus panelet bosh të mbyllura nga trarë (kudo që janë trarët, edhe jashtë akseve, L ose trapez) që planet K-SP i vizatojnë si traveta të kryqëzuara. K-SP dhe K-ST përdorin të njëjtat panele; te planet K-S secili ka shenjën "shih K-ST". Pluginu (`docs/TRAVETAT_MODELET.md`, R-TR2…R-TR13):

- **Këndi i travetave**: automatik sipas trarëve, ose me dorë te Plani i strukturave (sipas aksit, traut ose skajit, dy pika, gradë; blloku i parë; të gjitha katet). K-SP, K-ST, llogaritja, kontrolli dhe 3D-ja lexojnë të njëjtin kënd.
- **Panelet**: dritat ndërmjet faqeve të trarëve, skajet (skaj monolit / vazhdim / i lirë) dhe fqinjët; te panelet me forma të lira çdo brinjë shihet më vete dhe cepi pa mbështetje armohet si konsol; brinjët njëdrejtimëshe shkojnë sipas dritës së shkurtër. Kur fqinji ka brinjë paralele me traun, skaji merret monolit (monkona nuk ankorohet dot në shtresën 5 cm).
- **Ngarkesat dhe analiza**: g1 = 25·(bw·hb/i + s) (te të kryqëzuarat me brinjët në dy drejtime), G2 dhe q nga rregullat e soletave, q_r = pEd·i; M+ = q·l²/8, /11, /16; M− = q·lm²/9 te mbështetja e parë e brendshme, /11 te të tjerat, max(0.25·M+, q·l²/24) te skaji monolit; të kryqëzuarat ndajnë ngarkesën me Marcus (k = 5 / 2 / 1).
- **Hekurat për brinjë** (si Objekti D K.29, zgjedhja e parë): brinja derdhet në vend me 2Ø12 poshtë dhe 2Ø12 sipër për travetë (Ø më i madh sipas As), stafa të mbyllura StØ8/25 (në dy drejtime një për çdo bllok; ku VEd > VRd,c dendësohen vetë), rrjeta e shtresës, brinja shpërndarëse 20 cm me 4Ø12 dhe, te konsoli, brezi 25 cm në majë. Shufrat poshtë mbivendosen mbi tra, ato sipër në mes të hapësirës.
- **Me tralicë** (`JoistPrecast` = po): Poz. 1 traveta me tralicë dhe 2Ø10 në bazë (nga prodhuesi, `JoistPrecast`, `JoistBaseN`, `JoistBaseDia`); Poz. 2 shtesë poshtë 1–2 Ø10–Ø16 vetëm kur As,req > As,1; Poz. 3 lidhëse 1Ø12 nëpër çdo mbështetje (2·max(lbd, 0.15·l) + traun; te skaji L me këmbë lart); Poz. 4 monkonat sipër (max(0.25·l, brezi + lbd) nga faqja; te skaji 0.2·l me këmbë poshtë në tra); Poz. 5 rrjeta e shtresës Ø6/20 (Ø8/20 kur ag·S ≥ 0.25 g ose DCH); Poz. 6 brinjët shpërndarëse 2Ø12 + 1Ø12 (1 për l = 4.5–6.5 m, 2 më tej). Gjatësitë të rrumbullakosura në 5 cm.
- **Kontrollet**: s ≥ 4 cm (5 cm sizmike), bw ≥ max(i/8, 8 cm), i ≤ 15·s, h ≥ l/25; poshtë dhe sipër; prerja VEd ≤ VRd,c ose VRd,s me stafat – kur nuk kalon, brez i plotë i rrumbullakosur në 25 cm dhe i kontrolluar me b = i; ulja l/d × 0.8. Brinjët me të njëjtën dritë, skaje dhe hekura bëhen një tip (TR1, TR2…); katet me të njëjtat panele dalin në një fletë.
- **Fleta K-ST** (formati më i vogël horizontal): FRAGMENT SOLETE në një dhe në dy drejtime 1:20, PRERJE E SOLETËS NË HAPËSIRË / NË MBËSHTETJE 1:10, BRINJA SHPËRNDARËSE, BREZI I KONSOLËS dhe SPECIFIKIMI I STAFAVE 1:10; me tralicë: PRERJA TIP 1-1 1:5 (blloqet, brinjët me travetën dhe tralicën, Poz. 1/2/4/5, kuotat i/bw/hb/s), DETAJI 2 brinja shpërndarëse dhe DETAJI 3 kryqëzimi i brinjëve 1:10, PRERJA GJATË BRINJËS për çdo tip dhe drejtim 1:20 (trarët me stafat, Poz. 1–4 me numrat e tabelës, brezat e plotë, ndërprerje në mes), TABELA E BRINJËVE, tabela e hekurit (n/kat × katet), përmbledhja dhe PLANI I TIPEVE TË BRINJËVE poshtë djathtas me akset, kuotat, drejtimin e brinjëve, brinjët shpërndarëse dhe brezat. Prerjet e njëjta të disa tipeve dalin një herë me të gjitha markat (TR1–TR3, TR7 – X); kati që nuk nxë në një A1 ndahet në disa fletë A1 të mbushura (1/3, 2/3 …).
- **Soletat**: K-S nuk e armon panelin me traveta (shënim "në fletët K-ST"). Kur te kati me traveta soleta e plotë është vetëm një rrip dhe hekurat janë pak (deri 10 grupe për shtresë, rregulli RF-10), drejtimet X dhe Y dalin në të njëjtin plan.
- **Ndryshimet**: `VKEDITO` dhe kliko soletën me traveta në planin K-SP → shufrat poshtë, sipër, stafat (Ø / te mbështetja / mesi) dhe rrjeta. Kontrollet dalin te `VKKONTROLLO` (kategoria Soletë, rreshti "Traveta TR1").

Provë pa AutoCAD: `vk-preview travetat dalja/` (akset 5.00 / 6.00 / 5.00 × 7.50 / 5.50 m: njëdrejtimëshe e vazhduar dhe e kryqëzuar, KATI 1 ÷ KATI 2 TIP; fleta A1) ose `vk-preview travetat dalja/ --planet` (paneli i kryqëzuar i demos së planeve; fleta A2H).

## Armimi live (`VKEDITO`): kliko elementin dhe ndrysho hekurin

Pluginu i bën gjërat automatikisht; kur do të ndërhysh vetë, kliko një element në çdo fletë ose plan (kolonë, tra, mur, soletë, themel). Djathtas hapet paleta **"VAEKU – Armimi live"**:

- **Koka**: elementi, kati, seksioni dhe vendimi **KALON / NUK KALON (n/m kontrolle)** me ngjyrë.
- **ARMIMI**: fushat e elementit me vlerën e pluginit; ajo që ndryshon ti shënohet "me dorë".

| Elementi | Fushat |
|---|---|
| Kolona | hekuri gjatësor (`4x4Ø20`, `12Ø20`), stafat Ø / kritike / mes, shtrirja: vetëm ky kat / të gjitha katet |
| Trau | sipër i vazhdueshëm, Ø e shtesave, shtesat te çdo aks (numri), poshtë Ø, poshtë për çdo hapësirë, stafat; shtrirja: ky element / i gjithë tipi |
| Muri | vertikalet dhe horizontalet e trupit (Ø/hapi), elementet skajore Ø, stafat e skajeve |
| Soleta | rrjeta e poshtme X/Y, rrjeta e sipërme X/Y (Ø/hapi) |
| Themeli | rrjeta e poshtme në dy drejtime, rrjeta e sipërme; shiriti: tërthore dhe gjatësore; shtrirja: ky themel / i gjithë tipi |
| Shkalla | kryesoret poshtë, sipër te gjunjët, shpërndarëset (Ø/hapi) |
| Rampa | kryesoret poshtë, rrjeta e sipërme, shpërndarëset (Ø/hapi) |
| Pishina | vertikalet nga uji dhe nga dheu, horizontalet, rrjeta e poshtme dhe e sipërme e fundit (Ø/hapi) |

- **PRERJA (live)**: prerja e elementit rivizatohet pas çdo ndryshimi (0.35 s pas shkrimit).
- **KONTROLLET (EC2 / EC8 / MIDAS)**: çdo kontroll me ✓/✗ dhe çfarë duhet bërë kur nuk kalon. Te trau: të gjitha kontrollet e hapësirës së klikuar dhe vetëm ato që nuk kalojnë te hapësirat e tjera.
- **Zbato dhe rivizato**: ruan te `vk_manual.json`, riarmon projektin dhe rivizaton fletët e asaj kategorie që janë në vizatim. **Rikthe automatikun** heq ndryshimet e elementit.

Fletët dhe planet e pluginit i mbajnë shenjat e elementeve (`kolonë:id`, `tra:id`…) në XData, ndaj klikimi njeh elementin edhe pas rivizatimit. Me `VKEDITOLIVE` fiket hapja me një klikim; `VKEDITO` e hap gjithmonë.

Provë pa AutoCAD: `vk-preview redaktori dalja/` jep 10 panele (kolona automatike / me dorë / me pak hekur, trau që kalon dhe që nuk kalon, muri, soleta, themeli, trau me hekura të vizatuar me dorë dhe tabela e tyre).

## Hekurat e vizatuar me dorë (`VKHEKURVIZ`)

1. Vizato hekurin me `PLINE` (ose `LINE`) mbi pamjen ose prerjen e pluginit: drejt, L, U, me kthesë, ose stafë e mbyllur (`Close`).
2. `VKHEKURVIZ` dhe zgjidh vijat. Pluginu gjen entitetin e vet më afër dhe merr prej tij **elementin dhe shkallën** e pamjes (kur nuk gjen, pyet shkallën).
3. Jep Ø, sasinë (`4` = 4 shufra; `/20` = hap 20 cm, pastaj kliko gjatësinë ku shpërndahen) dhe një shënim opsional.

Pluginu nxjerr brinjët, kthimet, gjatësinë e prerjes (lart në 5 cm, stafat me dy grepa 135°), kodin e formës BS 8666 (00, 11, 21, 26, 51, 99) dhe peshën. Vija bëhet shufër VK me etiketën `(101) 2Ø16 L=315`, pozicionet me dorë numërohen 101, 102… për çdo fletë, dhe del tabela **"HEKURAT E VIZATUAR ME DORË"** me përmbledhjen poshtë fletës. Hekurat ruhen te `vk_manual.json` (`drawn`), dalin te paleta e elementit dhe hyjnë në planin e prerjes nga shufrat 12 m (`VKPRERJA`). Kur fshin një hekur të tillë, `VKHEKURVIZPASTRO` e heq edhe nga lista.

## Hekuri me dorë (`VKHEKUR`)

1. Zgjidh kolonën. Mund të japësh markën (`K1`), aksin (`B/3`) ose `*`.
2. Zgjidh katin, ose `*` për të gjitha katet.
3. Shkruaj hekurin gjatësor dhe stafat. Shkrimet që pranohen:

| Shkrimi | Kuptimi |
|---|---|
| `12Ø20` | 12 shufra Ø20, të ndara sipas b/h, të paktën 3 për faqe |
| `4x3Ø20` | 4 shufra në faqen b, 3 në faqen h |
| `Ø20 4x3` | njësoj si `4x3Ø20` |
| `Ø8/10/15` | stafa Ø8: hapi 10 cm në zonën kritike, 15 cm në mes |
| `Ø8/10` | stafa Ø8 me hap 10 cm kudo |

Pranohen edhe `%%C`, `FI`, `Φ`, `ø` dhe `D` në vend të `Ø`, dhe presja në vend të pikës.

Hekuri ruhet në `vk_manual.json` (shembulli: `docs/shembuj/vk_manual.json`), kolona riarmohet dhe kontrollohet menjëherë. Elementet me hekur të futur me dorë shënohen "(dorë)". Kur dy specifikime përputhen, fiton i fundit.

## Tabelat në Excel (`VKEXCEL`, VAEKU struct: Eksporto projektin → Excel)

Një skedar `.xlsx` për gjithë strukturën, ose vetëm për një lloj elementi (karta → Eksporto, ose "Eksporto tabelën" te dritarja e armimit). Excel-i nuk duhet të jetë i instaluar.

| Fleta | Çfarë ka |
|---|---|
| PËRMBLEDHJA | Betoni, kallëpi, hekuri dhe kg/m³ për çdo grup; betoni sipas klasës; hekuri sipas diametrit; blloqet e travetave |
| BETONI | Një rresht për çdo tip në çdo kat: seksioni, klasa, copët, m³, m² kallëp; me filtra |
| BETONI SIPAS KATEVE | m³ për çdo kat dhe grup |
| HEKURI THEMELI, KOLONAT, MURET, … | Një bllok për çdo element si në fletë: Nr, skica, forma, Ø, L, copët, L gjithsej, kg |
| PRERJA 12 m | Si priten shufrat e tregut dhe mbetjet |
| KONTROLLI | KALON / NUK KALON për çdo element dhe çfarë mungon |

- Shumat janë formula: kur ndryshon një numër në Excel, ndjekin edhe përmbledhja dhe hekuri sipas diametrit.
- **Betoni** llogaritet nga modeli 3D pa dyfishime. Te kryqëzimet e merr themeli, pastaj kolona, muri, trau dhe në fund soleta. Hapjet zbriten. Testet e krahasojnë me vëllimin e bashkimit të trupave (brenda 1%) dhe me një rast të llogaritur me dorë.
- **Kallëpi** është sipërfaqja që nuk prek beton tjetër: anët, fundi i trarëve, soletave dhe shkallëve, skajet e hapjeve. Pa fundin e themeleve dhe pa pilotat.
- **Betoni i varfër** (C12/15, 10 cm, 10 cm jashtë në çdo anë) nën themele del veçmas.
- **Hekuri** është ai i tabelave të fletëve, me mbivendosjet; firoja e prerjes jepet veçmas.

Kodi: `Vk.Core/Schedule/ConcreteTakeoff.cs`, `QuantityBook.cs`, `Xlsx.cs` (shkruan `.xlsx` pa librari tjetër).

## Prerja e hekurave (`VKPRERJA`)

- Copat e çdo diametri priten nga shufrat 12 m me një algoritëm që minimizon firon: procedura sekuenciale heuristike me knapsack.
- Skemat e njëjta bashkohen, p.sh. "120× 2×4.21 + 3.47".
- Mbetjet ≥ 1 m numërohen veçmas, si "të ripërdorshme". **Firo** quhet vetëm ajo nën 1 m.
- Hyjnë **të gjitha elementet**: themeli (radieri, gropa, pilotat, kokat, themelet), kolonat, muret, trarët, soletat, travetat, shkallët, rampat, pishinat dhe hekurat e vizatuar me dorë. Burimi është i njëjti me tabelat e fletëve.
- Fletët K-PR (A2 horizontale, e fundit A3 kur mjafton) kanë:
  - **HEKURI I PROJEKTIT**: kg për çdo Ø dhe grup elementesh, gjatësia, shufrat 12 m, blerja, mbetja ≥ 1 m dhe firoja;
  - **PLANI I PRERJES**: herë, skema, mbetja, skica e shufrës 12 m dhe pozicionet ("K1-3" = marka dhe numri në tabelën e saj). Kur pozicionet nuk nxënë në kolonë, shkruhet "… +n"; lista e plotë është te `prerja.txt`.
- Copa më e gjatë se 12 m del me të kuqe dhe si paralajmërim. Kurorat e kokave të mëdha ndahen vetë në copa me mbivendosje.
- Në VAEKU struct fletët dalin me **Eksporto projektin** (DWG, DXF, PDF; tabelat edhe në Excel).

## Dritarja e komponentëve (`VKKOLONA`, `VKMUR`)

Një dritare për të gjithë elementet, sipas mockup-it të Urimit. Asgjë nuk shkon në AutoCAD pa **Design → AutoCAD**.

- **Sipër.** VAEKU, një skedë për çdo element që ka projekti (**Plani · Kolonat · Trarët · Muret · Kafazi · Bazamenti · Soletat · Themeli · Shkallët · Rampa · Pishina**) dhe dritat **Claude / MIDAS / Revit** (jeshile = i lidhur).
- **Majtas: lista.**
  - Koka "KOLONAT · 14 tipe, 52 kolona", kërkimi (K1, A/1, 40×60 …) dhe filtrat: Të gjitha, Nuk kalojnë (n), Me dorë (n), Kati ▾.
  - Çdo rresht: pika (jeshile kalon, portokalli me dorë, e kuqe nuk kalon, gri pa armim), "K1 40×60 → 40×50", ×6 djathtas, "10Ø18 · Ø8/10/12.5/20 · THEMELI – KATI 6".
  - Poshtë rreshtit: "· ndryshuar me dorë", arsyeja kur nuk kalon ("× Hapi kritik 150 mm > 144 mm (KATI 2)"), ose "pa armim ende – shtyp Armo".
  - Te rreshti i zgjedhur: çipat e akseve (A/1 A/4 B/1 …); klikimi hap kolonën në atë aks.
  - Fundi: "● 50 kalojnë ● 1 nuk kalon ● 1 pa armim" dhe fleta e hapur "Fleta K-K-04: K5, K6 (A2)".
- **Në mes: fleta.**
  - **Fleta | Pamja | Prerjet | 3D**: e gjithë fleta, zmadhim te pamja në lartësi, zmadhim te prerjet, ose kolona/muri në 3D (e majta rrotullon, rrota zmadhon, e djathta lëviz, klikimi dyfish përshtat).
  - "K-K-01 · 12 fletë K-K" dhe − / Gjithë fleta / +.
  - **FLETA DHE SHKALLA**: Fleta (Auto = më e vogla që e nxë, A3 … A0 vertikal), Pamja (Auto, 1:50, 1:75, 1:100, me fletën që del për secilën), Prerjet (Auto, 1:10, 1:20, 1:25) dhe **Vlen për** (kjo kolonë/ky tip, grupi i kafazit, ose të gjitha K-K / K-M). Ruhet në `vk_fletet.json`.
  - Rrota zmadhon, butoni i mesit ose i djathtë lëviz fletën. E majta mbi një bllok (pamja, prerja 1-1, skica e stafës ⑥, tabela, nyja N1, arkitra …) e tërheq; shigjetat 1 mm, Shift 5 mm. **Delete** e fshin bllokun nga fleta. Zgjedhja e një prerjeje nuk e lëviz pamjen.
  - **Zgjedhje grupi:** Ctrl + klik shton ose heq një bllok; me të majtën në vend bosh hapet dritarja e zgjedhjes (majtas → djathtas vetëm blloqet brenda saj, djathtas → majtas edhe ato që prek); Ctrl+A të gjitha, Esc asnjë. Grupi tërhiqet, zhvendoset me shigjeta dhe fshihet bashkë; Ctrl+Z e kthen hapin e fundit.
  - **Trau në fletë:** ✂ **Prit** ndan vizatimin e traut te aksi që klikon (vija e kuqe) dhe pjesa tjetër vazhdon në rreshtin poshtë; ⧉ **Bashko** bën një rresht nga dy pjesët e zgjedhura (Ctrl+klik). Çdo rresht lëviz vetëm; trau në projekt dhe hekuri nuk ndryshojnë. Ctrl+Z e kthen.
  - **Rreshto (Align):** majtas, qendër, djathtas, sipër, mes, poshtë; ⟷ shpërndarje e barabartë ose me hap në mm (shkruaje te kutia "auto"); rrjetë. Blloku i zgjedhur i pari (korniza portokalli) nuk lëviz; te qendra dhe mesi prerjet rreshtohen sipas betonit, te skajet sipas skajit të vizatimit. "Sipas …" zgjedh bazën (i pari ose skaji i zgjedhjes) dhe drejtimin: horizontal/vertikal ose paralel me një aks të pjerrët.
  - **Grupo (Ctrl+G) / Zbërthe (Ctrl+Shift+G):** blloqet e grupuara zgjidhen me një klikim, lëvizin dhe rreshtohen si një copë; largësitë brenda grupit nuk ndryshojnë. Alt+klik merr vetëm njërin. Kur zgjidhet vetëm një grup, rreshtohen pjesët e tij ("Brenda grupit"); me disa, "Grupet mes tyre". Grupet ruhen me fletën. I njëjti shirit është te skeda Detajet, te fletët e bazës dhe te etiketat e kuotat e planit.
  - **Vija të holla:** në ekran të gjitha vijat janë të holla, si "Thin Lines" i Revit-it. Butoni tregon trashësitë reale; PDF-ja i ka gjithmonë reale, DWG dhe DXF i mbajnë te shtresat. Zhvendosjet dhe fshirjet ruhen te `vk_fletet.json` dhe vlejnë te Design. "↺ blloqet në vendet e pluginit" i kthen të gjitha, edhe ato të fshira.
  - Skicat e stafave janë blloqe më vete ("stafa6" …). Del vetëm një skicë për çdo lloj stafe të kolonës, te prerja e parë ku shfaqet, jo një për çdo kat.
  - Klikimi mbi një prerje e kalon panelin te kati i saj.
- **Djathtas: paneli i kolonës.**
  - "K1 – A/1  40×60 · tip për 6 kolona", skedat e kateve (THEMELI, KATI 1 …) dhe "Ndryshimi vlen për katet me të njëjtin seksion".
  - **Seksioni dhe analiza**: seksioni b × h (cm), që e ndryshon këtu (p.sh. 40x50 → 45x60, Enter). Poshtë tij: As,nev nga forcat e MIDAS-it, min/max, MEd/MRd me shufrat e tanishme (kombinimi dhe skaji që qeverisin), NEd dhe νd, hollësia λ/λlim sipas b dhe h, dhe VEd. Kur seksioni nuk mjafton, del arsyeja dhe butoni **Zmadho në 45×55**. "Kthe seksionin e modelit" e kthen në përmasat e Revit/MIDAS.
  - **Shufrat kryesore**: Ø, shufra sipas b dhe sipas h (− / +), As dhe ρ, kërkesa (nga analiza ose nga MIDAS) dhe figura e seksionit.
  - **Stafat**: Ø, grepat 135° (10Ø), forma (perimetri, çifte, romb, rrjetë) me figura, **këmbët** sipas b dhe sipas h (2 … numri i shufrave në atë faqe); "të gjitha shufrat të mbajtura ✓". Këmbët bëhen me stafa të mbyllura (çifte të mbivendosura); kur lidhen vetëm dy shufra përballë, me stafë C me grepa 135° në të dy skajet.
  - **Krehri**: zonat (mbivendosja mbi soletë, kritike poshtë, mesi, kritike lart + nyja) me kuotat, gjatësitë dhe hapat që ndryshohen (Enter).
  - **Mbivendosja dhe ankerat**: l0 = 40Ø … 70Ø, këmba te themeli (jashtë / brenda / drejt), maja (kthim 90° brenda / jashtë / drejt).
  - **Kontrolli (live)**: "✓ KALON 19 kontrolle · rezerva më e vogël 29% (As)" dhe çdo kontroll me vlerën.
  - "Kthe automatikun" dhe "Zbato te të 6 (K1)" (i gjithë tipi).
  - Te muret: paneli i redaktorit (shufrat, hapat, shtrirja) me "Kthe automatikun".
- **Poshtë.** Burimi (MIDAS me datën e tabelave dhe modelin, Revit `vk_cad.json`, betoni, çeliku, DCM/DCH), "Klik në fletë → zgjidhet në panel", **Ruaj ndryshimet** (Ctrl+S, te `vk_manual.json`), **Eksporto tabelën** (CSV për Excel) dhe **Design → AutoCAD (52 kolona, 12 fletë)**.
  - Design hap listën e elementeve me kutiza: **Të gjitha**, Asnjë, Ato që kalojnë, Vetëm K1, dhe "Krijo layout për çdo fletë".
  - Me të gjitha, rivizatohen të gjitha fletët. Me disa, vizatohen vetëm fletët e tyre, në vendin e zakonshëm në model space, dhe të tjerat nuk preken.
  - Një mur i kafazit vizaton gjithë kafazin.
  - Nga rreshti i komandës: `VKKOLONACAD` → Po/Jo → "K1,K3" (Enter = të gjitha).
- **3D.** Betoni dhe hekuri i elementit te çdo skedë: kolonat, trarët, muret dhe kafazi me shufrat e vendosura në model; soletat, radieri, themelet, shiritat, kokat, pilotat, gropa, shkallët, rampa, pishina dhe travetat me shufrat e projektimit, secila në kuotën dhe shtresën e saj. Pesha e hekurit në 3D përputhet me tabelën e fletës (test automatik); mbivendosjet e copave mbi 12 m vizatohen si shufër e vazhduar. Shkalla në 3D dhe IFC ka n ngritës dhe n − 1 shkelës, me faqen e poshtme dhe gjunjët si te prerjet K-SH.
- **Shpejtësia.** Çdo llogaritje (armimi i panelit, fleta, 3D, ruajtja) bëhet në sfond mbi një kopje të projektit; shfaqet vetëm rezultati i fundit dhe dritarja nuk ngrin. Ruajtja riarmon dhe rikontrollon vetëm kolonën (ose tipin) e ndryshuar. Fleta vizatohet si figurë dhe lëviz pa u rivizatuar.
- Claude e hap me `open_window`, lëviz blloqet me `move_block` (dhe i fshin me `delete=true`) dhe vizaton vetëm disa elemente me `draw_columns` / `draw_walls` `marks="K1,K3"`. Dritarja e hapur rifreskohet vetë pas `set_sheet`, `move_block` dhe `VKIMPORT`.

## Armimi i trarëve (dritarja "Armimi", veç fletës)

Kërkesa e Urimit: armimi ndryshohet veç fletës, me ikona për shufrat dhe stafat; te fleta mbeten vetëm vendosja, shkalla dhe tabelat. Te skeda **Trarët** pamja e parë është **Armimi**; Fleta, Pamja, Prerjet dhe 3D janë anash dhe e marrin armimin e ri vetë.

- **Segmenti.** Trau i zgjedhur hapet te lista në segmentet e tij (T7-1, T7-2 …) me një pikë: jeshile kalon, blu me dorë, e kuqe nuk kalon. Shiriti sipër tregon gjithë traun; klikimi mbi një segment e hap të madh.
- **Vlen për.** Vetëm segmenti, gjithë trau, dhe "të N trarët e njëjtë". Kur ndryshohet vetëm njëri nga trarët e njëjtë, ai merr markën e vet (T3 → T3a) dhe del si tip më vete te fleta dhe tabela.
- **Shufra.** Drejt, me grep, e përthyer, U, polilinjë dhe **Shtesë** (një klik: pranë mbështetjes del sipër, në mes poshtë, me gjatësinë nga momenti). Klik në fillim e në fund, ose shkruaj gjatësinë dhe Enter. Kapet te skajet, faqet e mbështetjeve, kufijtë e zonave dhe hapi 5 cm (Shift = i lirë). Gjatësitë janë shumëfish i 5 cm.
- **Stafa.** E mbyllur, 4 këmbë, C dhe me kënde: kliko shufrat te një prerje. **Zonë** e ndan segmentin; kufijtë blu tërhiqen me maus. Zona e mesit merr gjatësinë që mbetet. Stafa e jashtme e mbyllur mbetet gjithmonë (C vetëm si shtesë).
- **Ndrysho.** Zgjidh, zhvendos, kopjo, pasqyro, zgjat ose shkurto, prit (me mbivendosje l0), fshi, zbraps dhe përsërit. Shufra tërhiqet te skajet ose te mesi; pika e saj te prerja lëviz anash brenda mbulesës.
- **Kopjo armimin te….** Ikona hap djathtas listën e trarëve të tjerë me po aq hapësira (ata me të njëjtin seksion të parët). Shenja e provon armimin te ai tra dhe thotë "✓ kalon" ose arsyen pse jo; **Vendose te N trarë** e vë me "Ruaj ndryshimet". Shufrat dhe zonat ndjekin hapësirat e traut tjetër.
- **Kuotë.** Dy pika përgjatë traut (akset, faqet, skajet e shufrave, kufijtë e zonave, mesi; përndryshe 5 cm, Shift = 1 cm pa kapje), pastaj një klik sipër ose poshtë: aty del. Kuotat dalin në rreshta të vet jashtë shufrave, të shkurtrat më afër, ato skaj më skaj në një zinxhir; ndjekin shufrën, zonën ose kolonën dhe matin vetë. Dalin njësoj te fleta K-B (kur trau ndahet në dy rreshta, kuota ndahet te aksi). Tërhiqen në anën tjetër me maus, Delete i fshin. Etiketë më vete nuk ka: çdo shufër, prerje dhe zonë stafash e ka të vetën.
- **Diagrama.** As e kërkuar e zhvendosur (blu) dhe As e vendosur (e kuqe) përgjatë segmentit; ku e kuqja bie nën blunë, kontrolli bëhet i kuq.
- **Djathtas.** Shufra e zgjedhur (Ø, copë, gjatësi, skajet 90°/135°, vendi, shtresa dhe drita e lirë), stafat e segmentit në tabelë, **Kontrolli live** (EC2, EC8), kg/m³, dhe kthimi te armimi i programit për shufrat, stafat ose gjithë traun. "Vlerat e programit" ndryshojnë armimin automatik; kur shufrat janë me dorë, ato nuk prekin më asgjë.
- **Ruajtja.** Armimi me dorë ruhet te `vk_manual.json` (`beams`) i lidhur me mbështetjet dhe faqet, jo me koordinata: kur trau ndryshon seksion ose dritë, shufrat e ndjekin. Kur ndryshon numri i segmenteve, trau kthehet te programi dhe del një vërejtje. Një ndryshim që nuk kalon lejohet, por mbetet i kuq.
- Tastet: Delete fshin, Esc anulon, Enter mbyll, Ctrl+Z / Ctrl+Y, ← → 5 cm (Shift 1 cm), PageUp / PageDown segmenti tjetër, rrota zmadhon.

Kodi: `Rules/BeamHand.cs` (të dhënat dhe vendosja), `Analysis/BeamCurve.cs` (mbulimi i momentit), `Rules/BeamNotes.cs` (kuotat), `Edit/Beam/` (vizatimi dhe veglat, pa dritare), `Vk.Ui/BeamBench*.cs`.

## Armimi i kolonave (dritarja "Armimi", veç fletës)

E njëjta mënyrë te skeda **Kolonat**: segmenti këtu është **kati**. Majtas gjithë kolona me katet, në mes kati i zgjedhur në lartësi, djathtas prerja e madhe me kartat e stafave.

- **Kati.** Klik te lista ose te kolona majtas (PageUp / PageDown). Ndryshimet e paruajtura mbeten kur kalon nga kati në kat; Ctrl+Z i kthen me radhë dhe të çon te kati i vet. Pikat: jeshile kalon, blu me dorë, e kuqe nuk kalon.
- **Vlen për.** Vetëm ky kat, i njëjti seksion, gjithë kolona; dhe "gjithë tipi K1 (6)". Kur ndryshohet vetëm një nga kolonat e njëjta, ajo del si tip më vete pas ruajtjes.
- **Shufra.** Klik te faqja e prerjes shton një shufër; me **simetrike** del edhe në anët e tjera. Shufra tërhiqet përgjatë faqes, ose shkruhet largësia nga qoshja; Ø i vet për çdo shufër (4Ø20 + 8Ø16). **Shpërnda** i vë në largësi të barabarta. Shufrat e qosheve mbeten gjithmonë. Kur te paneli ndryshon vetëm Ø, vizatimi mbetet; numri tjetër e kthen prerjen te programi.
- **Stafa.** E mbyllur (dy ose më shumë shufra), 4 këmbë, C, romb, me kënde: kliko shufrat me radhë, Enter ose klik te e para e mbyll. Stafa që do dilte jashtë betonit (qoshja e brendshme e L, T, + ose boshllëku) nuk pranohet. Stafa e jashtme e mbyllur mbetet gjithmonë.
- **Kopjo armimin te….** Kolonat e tjera me të njëjtin seksion, me provën para se të vihet. Kopjohet kati i hapur; me "Vlen për: gjithë kolona" kopjohen të gjitha katet, secili me armimin e vet. Këmba te themeli dhe maja mbeten ato të kolonës tjetër.
- **Zonë.** Kufijtë blu te lartësia janë zona e dendur poshtë dhe lart; tërhiqen me maus, hapi shkruhet. Edhe mbivendosja tërhiqet.
- **Propozimi.** Kur një shufër nuk mbahet ose dy të mbajtura janë më larg se 20 cm (15 cm te DCH), prerja e tregon me të kuqe dhe karta blu propozon stafat ose shufrat që mungojnë; një klik i zbaton.
- **Ruajtja.** Te `vk_manual.json`, kolona sipas akseve dhe katit: `bars` (vendet e shufrave si pjesë e seksionit, p.sh. `16:0.5/1`), `hoops`, `zoneBot`, `zoneTop`. Kur seksioni ndryshon, shufrat dhe stafat e ndjekin. Kolonat çelik–beton dhe ato me armim nga Revit-i shihen, por nuk ndryshohen këtu.

Kodi: `Rules/ColumnHand.cs` (shufrat dhe stafat me dorë), `Edit/Column/` (vizatimi dhe veglat, pa dritare), `Vk.Ui/ColumnBench*.cs`, `Vk.Ui/BenchRibbon.cs` (shiriti i përbashkët me trarët, muret dhe soletat).

## Armimi i mureve dhe kafazit (dritarja "Armimi", veç fletës)

E njëjta mënyrë te skedat **Muret**, **Kafazi** dhe **Bazamenti**. Majtas muri me katet, në mes kati i zgjedhur **në lartësi**, poshtë saj **prerja 1-1 në plan** dhe **koloncina e zmadhuar** me kartat e stafave. Vizatohet te cila pamje është më e lehtë; të tria tregojnë të njëjtin hekur.

- **Kati.** Klik te lista ose te muri majtas (PageUp / PageDown). **Vlen për** "vetëm ky kat" ose "gjithë muri" (shiriti blu tregon katet). Muri i gjatë zmadhohet me rrotë ose me + / −.
- **Rrjeta e trupit.** Ø dhe hapi për vertikalet dhe horizontalet; te muri i bazamentit faqja nga dheu ka fushat e veta.
- **Koloncina.** Klik brenda koloncinës, te plani ose te prerja e zmadhuar: numri i shufrave, gjatësia lc (edhe duke tërhequr skajin), vendi i çdo rreshti (tërhiqet me maus ose shkruhet). Mjeti **Koloncinë** shton një në trup ose te një skaj pa të; ajo e shtuar hiqet, ajo që e kërkon EC8 (skaji i murit sizmik) jo. Stafat me dorë mbeten kur koloncina zgjatet.
- **Stafa.** **E mbyllur** (kliko dy rreshta), **C** (një rresht), **Zonë** (kufijtë e zonës së dendur tërhiqen; hapi shkruhet). Stafa e jashtme e mbyllur mbetet gjithmonë.
- **Shufra shtesë.** **Vertikale**, **Horizontale**, **Polilinjë** (Enter e mbyll), **Diagonale**: faqja (përpara, mbrapa, të dyja), copa, hapi, këndi 90° te skajet, gjatësia. Shufra zhvendoset me shigjeta, tërhiqet te pikat blu, kopjohet, pasqyrohet, fshihet.
- **Hapjet.** Klik te dera ose dritarja: shufrat rreth hapjes, diagonalet, arkitra (shufra, stafa, hapi).
- **Kontrolli.** Numri lart djathtas është kontrolli i katit, i njëjti që shkon te lista dhe te eksporti. Te zona kritike me νd > 0.15 stafat duhet të mbajnë çdo të dytën shufër dhe largësia mes të mbajturave ≤ 20 cm (15 cm te DCH), EC8 5.4.3.4.2(9). Aty programi shton vetë C ku mungon; te vizatimi me dorë karta blu propozon ç'mungon.
- **Ruajtja.** Te `vk_manual.json`, `walls`: muri sipas akseve dhe katit. Vendet ruhen si largësi nga skaji më i afërt i murit, prandaj ndjekin murin kur zgjatet. Katet pa ndryshime mbeten si i armon programi. Muret me armim nga Revit-i shihen, por nuk ndryshohen këtu.

Kodi: `Rules/WallHand.cs` (hekuri me dorë), `Edit/Wall/` (vizatimi dhe veglat, pa dritare), `Vk.Ui/WallBench*.cs`, `Vk.Ui/BenchPanel.cs` (paneli i përbashkët me trarët).

## Armimi i soletave dhe i radierit (dritarja "Armimi", veç fletës)

E njëjta mënyrë te skedat **Soletat** dhe **Themeli** (pllaka e themelit), por në **plan**. Majtas soletat sipas kateve, me shtresat e soletës së hapur; në mes plani i katit me shufrat; djathtas grupi i zgjedhur, rrjetat dhe kontrolli.

- **Shtresat.** Rrjeta poshtë X / Y, sipër X / Y, shtesat dhe shufrat rreth hapjeve ndizen te lista majtas (Ctrl + klik: disa bashkë). "Trego edhe rrjetën" e lë rrjetën gri poshtë shtesave.
- **Rrjetat.** Ø dhe hapi për secilën nga katër shtresat, për gjithë soletën ose vetëm për një panel (kliko panelin). Këndi i X shkruhet, ose merret nga aksi me "sipas aksit".
- **Zonat (pllaka mbi dy rrjeta aksesh).** Radieri dhe soleta pa trarë ndahen vetë në zona: në secilën shufrat janë paralele me akset dhe kolonat e saj. Kufiri propozohet nga programi, ku kolonat ndryshojnë kënd, dhe zhvendoset me maus (Shift te mesi e thyen, te kulmet lëviz një skaj) ose shkruhet largësia nga aksi. **Kufi zonash** vizaton një kufi tjetër; Delete i bashkon zonat; "Një kënd i vetëm për gjithë pllakën" e heq ndarjen. Te kufiri shufrat që e presin më drejt kalojnë matanë me l0 të plotë, të tjerat nisin aty: pa vend bosh dhe pa rrjetë dyfish. Fletët K-TH dhe K-S e tregojnë kufirin me vijë të ndërprerë dhe këndin në secilën anë.
- **Vizatimi.** **Drejt**, **Me grep**, **U**: dy klikime për shufrën, i treti deri ku shpërndahen; gjatësia ose numri mund të shkruhen. **Polilinjë**: shufër e përkulur në plan (p.sh. rreth një qosheje ose përgjatë një skaji me kënd): kliko kulmet, Enter ose klik i djathtë e mbyll, pastaj deri ku shpërndahet; kulmet tërhiqen edhe më vonë, Ctrl+Z gjatë vizatimit heq kulmin e fundit; tabela e hekurit jep skicën me gjatësinë e çdo ane dhe këndin. **Rrjetë**: dy qoshe. **Shtesë**: një klikim te trau, muri ose kolona. **Rreth hapjes**: diagonalet te qoshet.
- **Ndryshimi.** Grupi zgjidhet me klik ose me dritare. Zhvendoset, kopjohet, rrotullohet, pasqyrohet, zgjatet, pritet (mbivendosja l0 del vetë), fshihet; edhe me maus te katrorët blu dhe rrethi i këndit. Te paneli: Ø, hapi, gjatësia, këmbët, këndi, shtresa, zona, copa. Kur zgjidhet vetëm një grup, poshtë planit del prerja e tij. Ctrl+Z / Ctrl+Y.
- **Shënime.** **Etiketë**: kliko grupin, pastaj vendin e shkrimit; vija treguese shkon te shufra dhe etiketa ndjek grupin kur zhvendoset. **Kuotë**: dy pika (skaje shufrash, faqe trarësh, muresh e kolonash, akse) dhe vendi i vijës; ndjek elementet dhe shufrat dhe mat vetë. Të dyja dalin në të njëjtin vend te fleta K-S / K-TH, zhvendosen me maus dhe fshihen me Delete; etiketa e vendosur me dorë zë vendin e asaj të programit, jo dy herë.
- **Kontrolli.** I njëjti që shkon te lista dhe te eksporti. Kur një shtesë zhvendoset, fshihet ose shkurtohet, matet hekuri që mbetet te mbështetja, kolona ose mesi i hapësirës, në një shirit 1 m; del me të kuqe ku mungon dhe sa. Shufrat jashtë betonit shënohen, nuk ndalohen.
- **Ruajtja.** Te `vk_manual.json`, `slabs`: soleta sipas katit dhe akseve. Grupet kanë vendin e vet në plan dhe mbeten kur modeli lexohet përsëri; "Kthe…" i kthen te programi. Te kati tip ndryshimi vlen për të gjitha katet e tij.
- **Kufijtë.** Soletat me armim nga Revit-i shihen, por nuk ndryshohen këtu.

Kodi: `Rules/SlabHand.cs` (hekuri me dorë dhe matja e hekurit në një vend), `Rules/SlabZones.cs` (zonat dhe kufiri), `Rules/SlabNotes.cs` (etiketat dhe kuotat), `Edit/Slab/` (vizatimi dhe veglat, pa dritare), `Vk.Ui/SlabBench*.cs`.

## Armimi i shkallëve, rampave, pishinave, themeleve, pilotave dhe travetave (dritarja "Armimi", veç fletës)

Shkalla, rampa, pishina, gropa e ashensorit, themeli i veçuar ose shirit, pilota, koka mbi pilota dhe soleta me traveta kanë shufra të përcaktuara nga programi: vendin e jep llogaritja, përdoruesi ndryshon diametrin, hapin ose numrin. Në mes janë prerjet dhe planet e elementit, pa tabela dhe pa kornizë flete.

- **Zgjedhja.** Kliko një shufër në çdo pamje, ose ikonën e saj sipër. Të gjitha shufrat e atij grupi dalin blu, në të gjitha pamjet, dhe hapet karta e tyre djathtas.
- **Ø dhe hapi.** Me çipa te paneli, me numër, ose me shigjeta: ↑ ↓ diametri tjetër, ← → hapi (te pilota numri i shufrave). Delete e kthen grupin te programi; "Kthe të gjitha te armimi i programit" kthen elementin.
- **Gjatësia.** Shufrat sipër të shkallës dhe pjesët e kalimit të rampës zgjaten me pikën blu; pjerrësia e kalimit shkruhet në %.
- **Vlen për.** I gjithë tipi (të gjitha pilotat, kokat, themelet, gropat ose panelet e njëjta) ose vetëm ky element. Elementi me vlera të vetat bëhet tip më vete dhe merr markë tjetër; "i gjithë tipi" i bashkon sërish. Te shkalla zgjedhja është të gjitha katet ose vetëm një kat.
- **Kontrolli.** Për çdo grup shiriti "duhet … · ka …", pastaj të njëjtat kontrolle EC2/EC8 si te lista. Shufrat që varen nga një tjetër ndryshojnë bashkë me të (kalorësit e gropës, U-të e pishinës).
- **Rrjeta sipër e themelit** vendoset edhe kur programi nuk e kërkon. Te travetat hapi i stafave shkruhet në cm ("Ø8/62.5" = 62.5 cm).
- **Kufijtë.** Këto elemente nuk kanë vizatim shufrash të lira; hekuri shtesë vizatohet në AutoCAD me `VKHEKURVIZ`. Rampa me hark që vjen nga modeli i merr kalimet nga modeli dhe nuk ka pika blu.

Kodi: `Edit/FieldBench.cs` (zgjedhja, shigjetat, zbrapsja, pa dritare), `Rules/BarFields.cs` (cila shufër i përket cilës fushë), `Vk.Ui/FieldBench*.cs`.

## Fletët

- **Formati.**
  - `Auto` zgjedh fletën më të vogël që e mban përmbajtjen: A2 → A1 vertikal → A0 vertikal.
  - Pamja e kolonës tregon gjithmonë faqen e gjerë (40×60 → faqja 60), me të gjitha shufrat vertikale të asaj faqeje, në vendet e tyre si në prerje. Përjashtim bëjnë kolona e pjerrët (rrafshi i pjerrësisë) dhe kolona me konsol (profili anash).
  - Shkallët shkojnë në çifte, që kolona dhe prerjet të jenë në harmoni: pamja 1:50 me prerjet 1:20 (ose 1:25). Kur kolona nuk nxë në lartësi, kalon në 1:75 me prerjet 1:20 ose 1:25. Pamja 1:100 përdoret vetëm në A0 vertikal.
  - Me `VKFLETA` (ose `set_sheet` nga Claude) zgjedh vetë formatin, shkallën e pamjes, shkallën e prerjeve dhe shkallën e detajeve (nyjet e kolonës, arkitrat): për të gjitha kolonat, për një element (K1, MURI 1, KAFAZI 1) ose për një lloj flete (K-K, K-M). Zgjedhja e elementit vlen para asaj të llojit të fletës. Zgjedhja ruhet në `vk_fletet.json`. Tani vlen për kolonat dhe muret (edhe nga dritarja e komponentëve); trarët, soletat dhe planet do ta marrin më vonë.
  - Kur përmbajtja nuk hyn në formatin e zgjedhur, pluginu të njofton.
- **Faqosja e fletës së kolonës (K-K): rrjet i balancuar.**
  - Shtylla majtas: pamja e kolonës lart. Tabela ELEMENTI është poshtë saj, kështu shtylla mbushet nga lart deri poshtë. Kur kolona është shumë e lartë, pamja zë gjithë lartësinë dhe ELEMENTI kalon djathtas.
  - Pamja tregon kuotat, soletën, kapitelin/pllakën, shufrat sipas kateve në korsi, zonat e stafave dhe shenjat e prerjeve. Te grupi i kateve, shenja e prerjes vihet në katin e mesit.
  - Shtylla djathtas: prerjet nga lart poshtë, të shpërndara njëtrajtësisht në gjithë lartësinë, që hapësira e lirë të ndahet barabar.
  - **Detajet e nyjeve** (si detaji i arkitravës te muret): në shtyllën e lirë ngjitur me shiritin e titullit, nga lart poshtë, 1:25 (1:50 kur 1:25 nuk nxë). Një detaj për çdo tip: **DETAJI I NYJËS N…** (kolona poshtë dhe sipër soletës: kthesa 1:6 nën soletë, l0, stafat në nyje, ndryshimi i seksionit), **DETAJI I MAJËS** (kthimi 90° në soletën e fundit) dhe **DETAJI I KËMBËS** (këmba në themel, kur ka vend). Nyjet me të njëjtin beton, shufra dhe hapa stafash janë një tip ("KATI 4 ÷ KATI 6 (3 nyje)"); emri N1… shënohet edhe në pamje, brenda soletës. Detajet nuk e zmadhojnë fletën: kur nuk nxënë, fleta jep paralajmërim dhe me `VKFLETA` zgjedh një format më të madh.
    - Pranë çdo prerjeje: skicat e stafave **në të njëjtën shkallë me prerjen**, me krahët e kuotuar në cm, grepin dhe "(n) StØ8 L=…".
    - Në prerje: shufrat si pika, legjenda dhe "StØd/hapat".
  - Rreshti i fundit djathtas: TABELA PËRMBLEDHËSE | VENDNDODHJA.
  - Shënimet (SHËNIME) janë në brezin e titullit.
- **Pozicionet fikse.** Në çdo fletë të të njëjtit format, KOLONA, TABELA PËRMBLEDHËSE dhe VENDNDODHJA zënë saktësisht të njëjtin vend. ELEMENTI dhe prerjet nisin në të njëjtën X.
- **Pa mbivendosje.** Tekstet që mbivendosen zhvendosen vetë. Numrat në rrathë dhe titujt nuk lëvizin.
- **Korsi të baraslarguara.** Shufrat e çdo kati vizatohen në korsi me hap të njëjtë pranë kolonës.
- **Ngjyrat, si te Union Bank.**
  - Hekuri: e kuqe e errët 133,0,0.
  - Betoni: gri e lehtë.
  - Shufrat në prerje: pika të zeza.
  - Vijat e kuotave: me ndërprerje.

## Eksporti DWG / DXF / PDF (pa AutoCAD)

Fletët dalin edhe pa AutoCAD, nga e njëjta `Drawing` që vizaton pluginu (`Vk.Export`, e përdor VAEKU struct).

- **PDF** (`PdfExport.Write`): një faqe për çdo fletë, në madhësinë e vërtetë të letrës (A2 = 420×594 mm), vektorial. Ka ngjyrat VK, trashësitë e vijave, mbushjet, kuotat dhe tekstet (Helvetica; ë, ç, Ø, ≥ dhe shkronjat greke).
- **DWG dhe DXF** (`CadExport.Write`, AutoCAD 2018), me **materialet në përmasa reale dhe prerjet në shkallë**:
  - Çdo fletë shkon në model space, e zmadhuar me shkallën e pamjes kryesore S. S është shkalla e parë te fusha SHKALLA: planet 1:100 → ×100, pamja e kolonës 1:50 → ×50.
  - Plani ose pamja del në mm reale: një kolonë 40×60 është 400×600 dhe aksi 5 m është 5000.
  - Korniza, tabelat, shkrimet dhe shenjat zmadhohen bashkë me të, që printimi 1:S të dalë fiks si PDF-ja.
  - Prerjet 1:20/1:25 dhe detajet mbeten në shkallën e tyre ndaj fletës, që të dalin në shkallë kur printohen. Kuotat e tyre tregojnë përsëri cm e vërteta: stili `VK-1-20 NE 1-50` ka DIMSCALE 50 dhe DIMLFAC 20/500.
  - Kuotat janë kuota të vërteta të AutoCAD-it (DIMENSION me stilet VK-1-…), jo vija. Mbushjet janë SOLID me vrimat.
  - Shtresat VK-* kanë ngjyrat, trashësitë dhe tipet e vijave (CENTER, HIDDEN, DASHED). Tekstet janë me stilet VK dhe VK-B (Arial).
  - Çdo entitet ka XData "VAEKU" me kodin e fletës dhe shenjën e elementit, si kur e vizaton pluginu.
  - Çdo fletë ka layout-in e vet (K-K-01, K-SP-01, …), me letrën ISO "DWG To PDF.pc3" dhe një dritare 1:S mbi fletën. Printimi i layout-it 1:1 del si PDF-ja. Dritaret janë në shtresën VK-DRITARET, që nuk printohet.
- Kontrolli këtu, pa AutoCAD:
  - DXF-ja lexohet pa asnjë gabim nga ezdxf (audit).
  - DWG-ja lexohet nga LibreDWG dhe ACadSharp. DWG → DXF jep të njëjtat entitete dhe të njëjtat layout-e.
  - Hapja në AutoCAD provohet te kompjuteri.

## Rregullat (EC2 / EC8, mënyra shqiptare)

**Materialet dhe klasa.** Klasa DCM, ose DCH me `"class": "DCH"`. Betoni dhe çeliku merren nga projekti, përndryshe C30/37 dhe B500C.

**Betoni i çdo elementi.** Kur elementi ka klasën e vet te materiali (Revit, MIDAS ose plani), ajo vlen për analizën, armimin, kontrollin, volumet dhe shënimet:

- Kolona e merr klasën kat për kat; mbivendosja mes dy kateve llogaritet me më të ulëtën.
- Trau, muri ose kafazi, kati i soletës, shkalla, rampa dhe pishina llogariten me klasën më të ulët të pjesëve të tyre.
- Shufra që ankorohet në një element tjetër (themeli, nyja, trau që mban një kolonë) llogaritet me betonin më të dobët nga të dy.
- Shënimet e fletëve thonë ku përdoret secila klasë: "Betoni C30/37 te soletat; C35/45 te trarët".
- Në plan, karta "Betoni" ndryshon klasën e elementeve të zgjedhura. Klasa e projektit ndryshon vetëm elementet që kishin klasën e mëparshme.
- Një klasë e dhënë te rregullat (RG-02) vlen për gjithë projektin.

**Diametrat.**
- Kolonat: Ø18/20/22, me Ø25/28 vetëm kur këto nuk mjaftojnë.
- Trarët: Ø16/18/20.
- Stafat: Ø8.
- Muret: Ø12 në trup.

**Shufrat gjatësore të kolonave.**
- Ndërpriten në çdo kat dhe mbivendosen me kthesë 1:6.
- Mbivendosja llogaritet sipas EC2 8.7.3 me α6 = 1.5, e rrumbullakosur në 50 mm. Për shembull, me C30/37: Ø18 → 1000 mm, Ø20 → 1100 mm.
- Me `"lapFactor": 50` kalon në 50Ø fikse.

**Format e kolonave** (katalogu dhe rregullat: `docs/KOLONAT_MODELET.md`).
- Format që armon: drejtkëndësh, rreth, ovale, gjashtë- dhe tetëkëndësh, L, T, +, U, L me kënd jo 90° (60°, 120°, 135°…), poligon i çfarëdoshëm, **kolona e zbrazët**, **çelik–beton** (HEA/HEB/IPE, EN 1994), **rreth me spirale**, **kolona mbi tra transferues**, **kolona e pjerrët** dhe **kolona me konsol** (EC2 J.3) (shih `docs/KOLONAT_MODELET.md` §4a).
- **L me kënd jo 90°:** çdo krah ka stafën e vet në formë trapezi (α dhe 180° − α); stafat kryqëzohen te qoshja e brendshme. Në prerje dhe në skicat e stafave shkruhen gradët.
- **Reduktimet në kat:**
  - Zhvendosje e faqes ≤ 75 mm → kthesë 1:6.
  - Më shumë se 75 mm, ose ndryshim forme → shufrat poshtë mbyllen në nyje me grep, dhe kati sipër merr ankera (l0 poshtë + l0 sipër, ose me këmbë në soletë kur dalin jashtë kolonës poshtë).
  - Kthesa jashtë nyjes kontrollohet për forcën anësore (EC2 9.5.3(5)); stafat dendësohen.
- **Kapiteli dhe pllaka e trashësimit:**
  - Shufra të pjerrëta Ø12/20 të ankoruara në kolonë.
  - Stafa me përmasa që ndryshojnë, çdo 15 cm.
  - Kontrolli i perimetrit të shpimit u1 dhe shënimi EC8 për soletën pa trarë (element sekondar).

**Seksioni i kolonës.**
- Të paktën 3 shufra për faqe (drejtkëndësh); shufër në çdo qoshe (poligon, L/T/+); ≥ 6 shufra (rreth, ovale).
- ρ midis 1% dhe 4%.
- Zgjidhet seksioni me As më të vogël që plotëson kërkesat.

**Stafat.**
- Të mbyllura, me grep 135°/10Ø. Kur lidhen vetëm dy shufra përballë: stafë **C** e hapur me 135° në të dy skajet (e mbyllura e ngushtë nuk përkulet dot); numërohet me një këmbë.
- Stafat e brendshme mbajnë çiftet e shufrave të mesit; me 3×3 shufra përdoret stafa rombike.
- Asnjë shufër e mbajtur s'është më larg se 200 mm (DCM) ose 150 mm (DCH) nga tjetra.
- Zona kritike:
  - DCM: lcr = max(hc, lcl/6, 450).
  - DCH: lcr = max(1.5hc, lcl/6, 600).
  - Kur lcl/hc < 3, e gjithë kolona trajtohet si zonë kritike.
- Stafa e parë vihet 50 mm nga soleta (praktikë, si te trarët).
- Mbivendosja mbi soletë merr zonën e vet të stafave: nga soleta deri ku mbarojnë shufrat e katit poshtë (ose ankerat), me hap ≤ min(h/4; 100 mm) dhe Ast ≥ s·dbL/50 (EC8 5.6.3). P.sh. 60x60 me Ø25 poshtë: Ø8/10 në 155 cm; L me krahë 30 cm: Ø8/7.5.

**Analiza e kolonave në plugin** (nga forcat e MIDAS-it; hekuri i MIDAS-it nuk nevojitet më).
- `VKMIDAS` merr forcat e kolonave (BEAMFORCE, skajet I dhe J) për kombinimet e betonit (CBC), ose për ato të përgjithshme (CB) kur nuk ka CBC. Mbështjellëset e spektrit (max/min) kombinohen në të 8 qoshet (N, Mb, Mh). Ruhen te `FORCAT_KOLONAT.json`.
- Kombinimet sizmike njihen nga rastet RS dhe nga rastet statike të tipit E.
- Prerja llogaritet me deformimet (EC2 6.1): εcu3 = 3.5‰ dhe εc3 = 1.75‰, blloku drejtkëndësh λ = 0.8, η·fcd, çeliku elasto-plastik. Kontrolli biaksial bëhet me konturin e plotë MRd(N, θ) në 24 drejtime të aksit neutral, jo me formulën e përafërt.
- **Një armim për elementet e njëjta** (RK-28 kolonat, RT-25 trarët): pas analizës çdo element ka forcat e veta. Elementet me të njëjtën gjeometri marrin një armim për kërkesën më të madhe, sa kohë hekuri i grupit nuk rritet mbi 10% (ndryshohet te Rregullat; 0 = çdo element më vete). Kështu dalin me një markë dhe një fletë, dhe kontrolli i secilit mbetet me forcat e veta.
- Për çdo kombinim dhe për të dy skajet merret imperfeksioni ei = l0/400 sipas b dhe sipas h, me e0 = max(h/30, 20 mm).
- Kur λ > λlim = 20·A·B·C/√n (A = 1/(1 + 0.2φef), B = 1.1, C = 1.7 − rm), merret rendi i dytë me lakimin nominal (EC2 5.8.8): MEd = max(M02, M0e + M2, |M01| + 0.5·M2).
- As,nev është hekuri më i vogël me shpërndarjen e kolonës që i plotëson të gjitha pikat. Pastaj kontrollohet me shufrat e vërteta të zgjedhura dhe, po të duhet, shtohen shufra.
- Kur seksioni nuk mjafton (νd > νmax ose ρ > 4%), pluginu propozon seksionin më të vogël me hap 5 cm që del me ρ ≈ 2.5%. Seksioni zmadhohet në dritare dhe ruhet te `vk_manual.json`; forcat mbeten ato të modelit, prandaj rillogarite MIDAS-in me seksionin e ri para dorëzimit.
- Pa forca (Revit vetëm ose MIDAS pa analizë), vlen As,nev i tabelës së MIDAS-it si më parë.

**Sizmika dhe projektimi me kapacitet** (kur MIDAS jep NEd; trarët me hekur nga Revit ose me As,nev nga MIDAS).
- νd = NEd/(Ac·fcd) ≤ 0.65 (DCM) / 0.55 (DCH).
- Ngujimi i plotë α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035 te baza (DCM) ose në çdo zonë kritike (DCH): pluginu ul hapin ose kalon në Ø10 derisa të plotësohet. μφ = 2q0 − 1, me q0 = 3.9 (DCM) / 5.85 (DCH) kur s'jepet `"q0"`; ×1.5 me çelik B500B.
- Kolonë e fortë – tra i dobët: ΣMRc ≥ 1.3·ΣMRb në çdo nyje (jo në katin e fundit). MRc llogaritet nga prerja me N (bllok drejtkëndor, εcu = 0.0035); MRb = As·fyd·0.9d. Kur nuk plotësohet, pluginu shton hekur te kolona poshtë ose sipër nyjes (asaj me ρ më të vogël), deri në ρ = 4%.
- Prerja nga kapaciteti: VEd = γRd·ΣMRc·min(1, ΣMRb/ΣMRc)/lcl (γRd = 1.1 DCM / 1.3 DCH); hapi në zonat kritike ulet që VRd,s ≥ VEd.
- Nyjet: stafat vazhdojnë me hapin e zonës kritike; kur trarët hyjnë nga katër anët dhe janë të gjerë sa ¾ e kolonës, hapi dyfishohet deri në 150 mm. DCH: Vjhd dhe Ash në nyje.
- DCH: Ø stafe ≥ 0.4·dbL (Ø10 për Ø22+), zona kritike ×1.5 në dy katet e poshtme.

**Ankorimi.**
- Këmba në themel dhe kthimi në majë: max(15Ø, 300).
- Kontrollohen kundrejt lbd (EC2 8.4.4, α1 = 0.7).

**Gjatësia e shufrës:** ≤ 12 m, me numra fiks: çdo shufër dhe stafë del shumëfish i 5 cm (420, 425, 430…, jo 421 apo 432).
- Te shufrat gjatësore, diferenca (< 5 cm) shtohet te mbivendosja sipër, te krahu i kthimit ose te këmba. Kështu mbivendosja dhe ankorimi vetëm rriten.
- Te stafat, diferenca shkon te grepat.
- Hapi ndryshohet me `"lengthStep"` te `vk_rregullat.json`.

Të gjitha vlerat ndryshohen te dritarja "Rregullat konstruktive" (`VKRREGULLAT`), ose me dorë te `vk_rregullat.json` pranë `vk_cad.json` (shembulli: `docs/shembuj/vk_rregullat.json`).

## Pamja paraprake pa AutoCAD

```bash
dotnet run --project src/Vk.Preview -- demo [--kate 11] dalja/          # projekti demo (me numrin e kateve)
dotnet run --project src/Vk.Preview -- muret dalja/                    # demo e mureve: kafazi, muret me hapje, bazamenti (fletët K-M)
dotnet run --project src/Vk.Preview -- trare [--trare-info] dalja/      # demo e trarëve: 5 hapësira, konsol, ndryshim lartësie, tra i fshehur, tra sekondar (fletët K-B)
dotnet run --project src/Vk.Preview -- trare --gjate dalja/             # tra 12 hapësira × 6 m: vazhdon në fletën tjetër
dotnet run --project src/Vk.Preview -- rampa dalja/                     # fleta e rampës K-RA (rampa e demos së planeve)
dotnet run --project src/Vk.Preview -- pishina dalja/                   # fleta e pishinës K-PI (pishina e demos së planeve)
dotnet run --project src/Vk.Preview -- travetat dalja/                  # detajet e soletave me traveta K-ST (njëdrejtimëshe + e kryqëzuar); --planet për demon e planeve
dotnet run --project src/Vk.Preview -- planet dalja/                    # planet K-SP: bodrum, rampë, pishinë, shkallë, ballkone −0.15, panel i ulur, traveta, plan TIP
dotnet run --project src/Vk.Preview -- radieri dalja/                   # 10 kate mbi radier 100 cm: shtesat poshtë, shpimi, kalorësit, detaji i skajit (K-TH)
dotnet run --project src/Vk.Preview -- pilotat dalja/                   # 7 kate mbi 15 koka me 1/2/3/4/6 pilota Ø60/Ø80: kafazët dhe kokat (K-TH)
dotnet run --project src/Vk.Preview -- themelet dalja/                  # 5 kate mbi themele të veçuara, të përbashkët, ekscentrikë me tra balancues, shirita nën mure (K-TH, K-B)
dotnet run --project src/Vk.Preview -- organike dalja/                  # plan organik: akse radiale me grade, akse harkore, skaj i lirë, kafaz i rrotulluar
dotnet run --project src/Vk.Preview -- shkallet dalja/                  # fletët e shkallëve K-SH: shkalla U mbi radier, në bodrum dhe 3 kate të njëjta
dotnet run --project src/Vk.Preview -- prerjet dalja/                   # prerjet në lartësi A-A/B-B 1:50 për 9 lloje shkallësh + planet K-SP
dotnet run --project src/Vk.Preview -- redaktori dalja/                 # paleta "Armimi live": kolona, trau, muri, soleta, themeli dhe hekurat e vizatuar me dorë
dotnet run --project src/Vk.Preview -- modelet dalja/                   # modelet e kolonave (rreth, L, T, ovale, kapitel, L 60°/120°/135°, e zbrazët, çelik–beton, spirale, tra transferues)
dotnet run --project src/Vk.Preview -- biblioteka [KS-05,TR-01] dalja/   # fletët K-BIB të bibliotekës; "figurat" = figurat e vogla të listës
dotnet run --project src/Vk.Preview -- rregullat [vk_rregullat.json] dalja/   # fleta K-RR me të gjitha rregullat konstruktive
dotnet run --project src/Vk.Preview -- prova [--shpejt] dalja/            # vetëprova: 13 demo × (0, r90, r23, larg, r-37+larg) → prova.txt; krahason numrat me modelin e pazhvendosur
dotnet run --project src/Vk.Preview -- vk_cad.json --midas raw/ dalja/ --format A2
```

Dalin fletët `K-K-*.svg` dhe `K-PR-01.svg`, plus `kontrolli.txt`, `kontrolli.csv` dhe `prerja.txt`. Nëse në dosjen e daljes ka `vk_manual.json`, merret edhe hekuri me dorë.

## Çfarë mbetet

- Provë në AutoCAD dhe Revit të vërtetë me listën [TESTI_REAL.md](TESTI_REAL.md): ribbon-i, paleta, eksporti `vk_cad.json` (profili dhe kapiteli i kolonës).
- Vetëprova: me rrotullim të pastër 90° disa grupime varen ende nga drejtimi X/Y. Muret dhe themelet ndryshojnë
  me ±2 fletë; trarët dhe soletat me 0.5–1 % të shufrave. Me rrotullim të pjerrët ndryshojnë vetëm trarët e demos
  së kolonave dhe planet organike, me < 0.5 % të shufrave.
- Soletat dhe radieri (K-S, K-TH): provë në AutoCAD; hapjet afër kolonave (6d), hekuri me dorë për soletat (shih `docs/SOLETAT_ARMIMI.md`, rregullat "—").
- Themelet (`docs/THEMELET_MODELET.md`): gropa e ashensorit, radieri, pilotat, kokat, themelet e veçuara, shiritat, trarët lidhës dhe trarët e themelit (T i përmbysur, skarë mbi tokë elastike) janë bërë. Mbetet provë me familjet "Pile Cap" dhe `WallFoundation` të Revit-it.
- Trarët: T/L me soletën (beff), trau i lartë, hapjet, përdredhja, trau i lakuar dhe ai transferues (`docs/TRARET_MODELET.md` §0).
- Muret: hapjet e mureve duhen shtuar në eksportin e Revit-it (`wall.FindInserts`).
- Shkallët: prerjet në lartësi dalin për të gjitha llojet; armimi dhe fletët e armimit janë bërë për krahët e drejtë monolitë me pushime (U, një krah, në vijë, L, tre krahë, mbi radier), për helikoidalen dhe për shkelësit e kthyer. Mbetet armimi automatik i shkallëve tërthore ndërmjet mureve, konsol dhe "sharrë" (`docs/SHKALLET_MODELET.md` §6–§12); provë me shkallët e Revit-it (Runs/Landings dhe vija e ecjes e lakuar në eksport).
- Rampat: armimi dhe fleta K-RA janë bërë për rampat e drejta (tërthore mbi mure, gjatësore, mbi tokë). Mbeten rampat e lakuara/helikoidale (§4), kanali i kullimit me hollim (§6) dhe kalimet me pjerrësi të ndryshme brenda një soletë (konturi me disa plane); provë me rampat e Revit-it.
- Pishinat: armimi dhe fleta K-PI janë bërë për vaskën drejtkëndëshe në tokë. Mbeten pishina e varur (projektimi si trarë të lartë), kanali i tejderdhjes, shkallët e brendshme, format jo drejtkëndëshe dhe vrimat në vizatim; provë me pishinat e Revit-it.
- Soletat me traveta: detajet K-ST dalin për çdo panel me traveta të planit K-SP (drejtkëndësh, L, trapez, i pjerrët; konsolat). Mbeten hapjet brenda panelit (brinjë të dyfishta, R-TR11), muret ndarëse mbi soletë, kasetonët mbi kolona (R-TR14) dhe plani 1:50 me monkonat; provë me soletat e Revit-it.
- Planet: provë në AutoCAD dhe me një model të vërtetë nga Revit-i (shkallët dhe akset harkore në eksport).
- Armimi live dhe hekurat e vizatuar me dorë: provë në AutoCAD (paleta WPF dhe klikimi janë vetëm të përpiluar këtu). Trarët me hekur nga Revit nuk riarmohen, vetëm kontrollohen.
