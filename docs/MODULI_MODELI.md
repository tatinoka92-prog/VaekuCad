# Moduli "Modeli": vizatimi i strukturës te VAEKU struct

Kërkesat e Urimit dhe gjendja e tyre. Vizatimi është fizik (kolona, trarë, mure, soleta…); lidhjet analitike dalin vetë.

| # | Kërkesa | Gjendja |
|---|---|---|
| 1 | Katet: sa janë, lartësitë, emrat; kat i ri sipër, poshtë, ndërmjet; fshirja | gati: butoni **Katet…** te Plani i strukturave |
| 2 | Kullat: disa objekte mbi nëntokë të përbashkët; emër për secilën; kulla tip ose 2–3 variante; plani paraqet kullën | gati |
| 3 | Trau me një vijë nga kolona e parë te e fundit: kolonat dhe muret e ndajnë vetë në pjesë | gati: **+ Tra** |
| 4 | Vija e vendosjes: mesi, faqja e jashtme ose e brendshme (mure dhe elemente të tjera) | gati te muret dhe trarët |
| 5 | Trau dhe kolona me 5 pika vendosjeje (qendra dhe 4 qoshet) | gati |
| 6 | Kopjimi në kate merr lartësinë e katit ku shkon | gati: **Kopjo në kate…** |
| 7 | Lartësia e murit ose e kolonës: shtohet ose zbritet, lart dhe poshtë | gati: karta **Lartësia** |
| 8 | Muri që takon kolonë nuk krijon koloncinë; qoshja, L, T, + dhe çdo thyerje këndi po | gati |
| 9 | Kafazi formohet nga muret; hapjet e mureve edhe në plan (lëvizen; dritare me përmasat dhe lartësinë nga dyshemeja) | gati: **+ Mur**, **+ Hapje** |
| 10 | Soleta: konsol, polilinjë me hark në kënd, pikë e re në mes, vija bëhet hark me rreze | gati: **+ Soletë**, pikat e konturës |
| 11 | Shkalla: këndi ndryshon; sheshpushimi me kënd, i thyer ose me hark | gati: **+ Shkallë**, pikat e shkallës, karta **Sheshpushimi** |
| 12 | Muret e bazamentit me ikonë më vete | gati: **+ Mur bazamenti** |
| 13 | Matja: largësi, sipërfaqe | gati: **Mat**, **Sipërfaqe** |
| 14 | Vijat: vijë, polilinjë, spline, katror, rreth; kthimi i tyre në kolonë, tra, mur, soletë | gati: **Vija**; format e kolonës te **+ Kolonë** |
| 15 | Filtri i zgjedhjes sipas elementit, përmasave etj. | gati: **Filtri** ose Ctrl+A |
| 16 | Lidhja analitike: kolona në mes; muri ose trau i vizatuar te cepi i kolonës lidhet vetë në vendin e duhur | gati: shtresa **Lidhjet analitike**, karta **Lidhja analitike** |
| 17 | Gërmimi dhe mbrojtja e gropës: pilota të kafshuara (1 me armim, 1 pa) dhe metodat e tjera | gati: **Gërmim**, fletët K-GR |
| 18 | Etiketat, shkrimet dhe kuotat lëvizin, rrotullohen, rreshtohen | gati (`PLANET_SOLETAT.md`) |
| 19 | Vizatimi **nga fillimi**, pa Revit, dhe dërgimi te MIDAS për analizë | hapat 1–6 gati (akset, vizatimi, ngarkesat, modeli analitik, dërgimi, forcat te kolonat dhe trarët); dërgimi dhe kthimi presin provën me MIDAS të vërtetë; muret, soletat dhe themelet ende pa forca |
| 20 | Qendra e masës dhe ekscentriciteti duken gjatë gjithë punës, pa dërguar te MIDAS | gati: CM, CR, ex, ey, drifti (kapitulli 9a) |
| 21 | Pikat dhe vijat analitike lëvizin me dorë ose vetë, që elementet të takohen në një nyje; struktura nuk lëviz | gati: hapi 4 → Plani, **Vendosi vetë**, karta **Pikat analitike** (kapitulli 9) |
| 22 | Grupimi i mureve: muret e lidhura që zgjidhen armohen bashkë, me koloncinat dhe hapjet | gati: **Ctrl+G**, karta **Armohen bashkë** (kapitulli 5a) |

## 0. Shiriti, galeria dhe paneli

- **Shiriti** ka ikonat e elementeve në grupe (Rrjeta, Elementet, Themelet dhe gropa, Hapjet, Ngarkesat, Vizato, Ndrysho, Mat, Zgjidh, Fleta).
- **Majtas** del galeria e modeleve të mjetit të ndezur (kolona katrore, L, T, + …; muri me radhë ose me hark; shkalla U, L …) dhe
  përmasat që përdoren më shpesh. Esc e kthen listën e shtresave dhe të ndryshimeve.
- **Djathtas** paneli i elementit të ri: seksioni, vendosja, **Kontrolli gjatë vizatimit** (para klikimit: l/12 e trarit, L/t e murit, raporti i
  kolonës, trarët që do priste hapja, ulja e soletës) dhe **Lidhja analitike**. E kuqe = rregull EC2/EC8 që nuk plotësohet; portokalli =
  praktikë, për t'u parë.
- **Poshtë** përmbledhja e elementit (përmasat, katet, betoni) dhe butoni **Vendos … (Enter)**.
- Rreshtat i llogarit `PlanEditor.Drawing()` (`Edit/Plan/PlanChecks.cs`) me elementin e vërtetë të provës, pa e shtuar te modeli.

## Hapi 1: projekt i ri, akset, katet, materialet

VAEKU struct → **Projekt i ri bosh** (Ctrl+N). Hapet plani me akset 1–5 / A–D dhe katet THEMELI … TARRACA; çdo gjë ndryshohet te paneli djathtas.

- **Akset**: hapësirat shkruhen me radhë, `6 6 5 6` ose `3x5.50` (metra). Më shumë numra = akse të reja, më pak = akset e fundit hiqen.
  Klik mbi aks: emri, largësia para dhe pas, fshirja; tërhiqet me maus; dy klikime në plan = aks i ri. Kur lëviz një aks, elementet që janë
  në të e ndjekin (kutia "elementet ndjekin aksin që lëviz").
- **Skajet dhe treguesit**: klik mbi emrin e aksit → rrethi i bardhë te skaji zvarritet vetëm përgjatë aksit (zgjatet ose shkurtohet, ngjitet te
  skajet e akseve fqinje); katrori pranë emrit ndez ose fik treguesin e atij skaji. Te paneli: **Dy | Lart | Poshtë | Asnjë** (te akset horizontale
  majtas/djathtas), sa cm zgjatet çdo skaj, "Të gjithë paralelët njësoj", "Kthe si ishte". Vlen për çdo kat dhe fletë K-SP; elementet nuk lëvizin.
- **Rrjetë tjetër**: e drejtë, e kthyer me kënd ose me hark (rreze dhe harqe), me parapamje para se të shtohet.
- **Katet**: emri dhe lartësia në tabelë, ose kuota që tërhiqet te figura "Katet në lartësi". **+ Kat sipër** hyn poshtë tarracës, **+ Nëntokë**
  mbi themel. **Kati tip**: ç'vizatohet te kati tip del vetë te katet e lidhura me të (kolona "tip", ose "Më vete" për ta ndarë).
- **Materialet e para**: betoni, hekuri dhe duktiliteti për gjithë projektin.
- **Nga plani i arkitektit**: hap DWG ose DXF; akset, emrat dhe hapësirat merren prej tij (shih 1a).
- **Si një objekt i mëparshëm**: akset, katet dhe rregullat nga një `.vaeku`, pa strukturën e tij.
- Pa rezultate nga MIDAS armimi është ai minimal i EC2/EC8: dritaret dhe kartat e shkruajnë "armim minimal, pa forca nga analiza".

Kodi: `Edit/Plan/NewProject.cs`, `PlanGrids.cs`, `PlanEditorAxes.cs`, `Vk.Ui/PlanPanelsAxes.cs`. Prova në Windows: pjesa `fillimi`.

## 1a. Plani i arkitektit në sfond

Butoni **Sfondi** (ose "Nga plani i arkitektit" te nisja e projektit) hap një DWG ose DXF nën planin e katit. Vijat duken gri, vetëm te plani ku
punohet: nuk dalin te fletët, te DWG-ja ose te PDF-ja.

| Çfarë | Si |
|---|---|
| Merr akset | te projekti bosh, vetë kur hapet: çdo vijë që mbaron te një rreth me emër (1, 2 … A, B …) bëhet aks; aksi i parë vertikal dhe ai horizontal bien te (0, 0). Vizatimi i kthyer drejtohet. Pa rrathë merren vijat e gjata të shtresës së akseve, me emra me radhë |
| Sipas akseve | te projekti me struktura: sfondi vendoset vetë kur akset e tij përputhen me ato të projektit, edhe kur është i kthyer ose me njësi tjetër |
| Me 1 pikë, Me 2 pika | kliko pikën te sfondi, pastaj ku bie te struktura; me dy pika edhe kthehet, dhe me shenjën përkatëse ndryshon madhësinë |
| Njësia | nga skedari; kur mungon ose jep një godinë me madhësi të pamundur, nga madhësia e vizatimit. Ndryshohet me mm, cm, m |
| Merr kolonat | kliko një kolonë: çdo kontur i mbyllur 15 deri 300 cm i asaj shtrese bëhet kolonë (katrore, e kthyer, rrethore, e çfarëdo forme) |
| Merr muret | kaloje miun mbi një mur: ngjyrosen muret që do merren, me trashësinë, gjatësinë dhe dyert e gjetura; një klik i vë. "Ky mur", "të lidhurit" (p.sh. gjithë kafazi) ose gjithë "shtresa"; vetëm ata me të njëjtën trashësi ose të gjithë. Trashësia mbetet si në vizatim ose shkruhet; dyert bëhen hapje me lartësinë e shkruar (220 cm); "mure bazamenti" i vë si të tillë |
| Merr vijën | kliko një vijë: bëhet vijë e planit dhe "Ktheje në" e bën mur, tra, kolonë ose soletë; harku i copëtuar bëhet përsëri hark |
| Ngjitja | çdo mjet ngjitet te skajet, meset, qendrat dhe vijat e sfondit; akset dhe elementet e strukturës kanë përparësi |
| Shtresat | ndizen e fiken një nga një; ato që ishin të fikura te skedari nisin të fikura |

- Një sfond mbi një kat, disa mbi të njëjtin kat, ose një "në çdo kat". Plani i katit tjetër bie vetë mbi akset kur hapet.
- Mur quhen dy vija paralele të së njëjtës shtrese 8 deri 65 cm larg njëra-tjetrës. Suvaja nuk numërohet, hapësira deri 70 cm te takimet T dhe + mbyllet,
  hapja 40 deri 200 cm me dy skaje bëhet derë, katrorët e vegjël të mbyllur mbeten kolona, dhe te qoshet boshtet zgjaten derisa takohen. Muri i marrë nuk
  propozohet më. Muri me faqet në dy shtresa të ndryshme nuk njihet: vizatohet me dorë mbi sfond ose me "Merr vijën".
- Lexohen vijat, polilinjat, vijat shumëfishe (MLINE, me hapjet), harqet, rrathët, elipsat, splinat, mbushjet SOLID, blloqet (edhe brenda njëri-tjetrit), kuotat dhe shkrimet e model space;
  mbushjet HATCH, imazhet dhe XREF-et jo. DWG nga R13 e këtej, DXF. Deri në 250 000 vija.
- Vizatimi i lexuar ruhet pranë projektit (`vk_sfondet.json`) dhe brenda `.vaeku`: skedari i arkitektit nuk duhet më. Vendosja, shtresat dhe ngjitja
  kthehen me Ctrl+Z.
- Te plugini i AutoCAD-it mjeti nuk hap skedarë: aty përdoret XREF.

## Hapi 3: ngarkesat

Hapi **3 Ngarkesat** ose ikona **Ngarkesë**. Plani mbetet i pastër: çdo fushë mes trarëve merr ngjyrën e përdorimit dhe vlerën Q.

- **Sipas dhomave**: klik mbi fushë (Shift ose dritare për disa; klik te legjenda i zgjedh të gjitha me atë përdorim), pastaj përdorimi, G2 dhe Q te
  paneli ose me një klik te **Vlerat e mia**. Emri i dhomës është i lirë. "Si te rregullat" (Del) e kthen vlerën e studios.
- **Zonë**: një pjesë e fushës me përdorim tjetër, me kulmet e saj.
- **Mur ndarës**, **Fasada**: dy pika. kN/m = pesha e faqes (tulla × trashësia + suvaja) × lartësia deri te trau sipër − hapjet. Muri që bie brenda
  fushës shkon te soleta si ngarkesë e njëtrajtshme e barazvlershme (× 2.0, rregulli **RS-17**) dhe pjesa e mureve te G2 (1.0 kN/m²) hiqet për
  atë fushë, që të mos numërohet dy herë.
- **Vëre në gjithë perimetrin** (te "Mur i ri"): fasada me një klikim. Muri qëndron mbi trarët e skajit dhe mban deri te trau sipër; ku kati sipër
  tërhiqet ose del konsol, ndjek trarët e tij. Ku ka mur betoni ose mur të vënë më parë, nuk shtohet. Një Ctrl+Z e heq të gjithën.
- **Në vijë** (kN/m) dhe **Në pikë** (kN): parapet, tubacion, bojler, me emër.
- **Harta e ngarkesës**: ngjyra sipas peshës gjithsej (soleta, shtresat, muret, e përkohshmja).
- **Vlen për**: vetëm ky kat ose gjithë katet; **K** i çon ngarkesat e katit te të gjitha katet pa tarracën. Kopja e katit dhe e kullës i merr me vete.
- **Shuma e katit** në kN dhe masa për tërmetin G + ψ2·Q. **Kontrolli**: fushë pa ngarkesë, mur në ajër ose më i lartë se kati, nëntokë me rampë që ka
  mbetur "banim".

Pa asnjë ngarkesë të vizatuar vlejnë rregullat e studios (RS-09) dhe projekti del njësoj si më parë. Ngarkesat shkojnë te armimi i soletave dhe i
travetave, dhe te N i kolonave e mureve kur nuk ka forca nga MIDAS. Kati tip armohet me katin më të ngarkuar. Bora, era, tërmeti, dheu dhe uji
hyjnë me dërgimin te MIDAS.

Kategoritë, vlerat Q dhe ψ ndjekin EN 1991-1-1 dhe EN 1990 tab. A1.1, por ende nuk janë krahasuar rresht për rresht me tekstin zyrtar dhe me
aneksin kombëtar: kontrolloji para përdorimit në projekt.

Kodi: `Analysis/Loads.cs`, `Analysis/LoadPlan.cs`, `Edit/Plan/PlanLoads.cs`, `Edit/Plan/PlanEditorLoads.cs`, `Vk.Ui/PlanPanelsLoads.cs`,
`Vk.Ui/PlanCanvasLoads.cs`, `Edit/Plan/PlanFacade.cs`. Provat: `LoadsTests`, `FacadeTests`; në Windows te pjesa `fillimi`.

## Hapi 4: modeli analitik

Hapi **4 Lidhjet analitike**. Nga ndërtesa e vizatuar del vetë modeli që shkon në analizë: kolonat dhe trarët si vija, muret dhe soletat si pllaka me
rrjetë, radieri mbi susta, skajet e poshtme të kolonave të inkastruara. Pamja është 3D; **Fizik | Analitik | Të dyja** ndërron çfarë shihet, dhe në plan
**Numrat** tregon numrat e elementeve siç dalin te MIDAS.

- **Zgjidhur vetë**: sa lidhje u bënë sipas llojit (tra te kolona, te muri, mbi tra; mure që takohen; kolona mbi kolonë, mbi tra, mbi mur; shkallë dhe
  rampa). Klikimi i thekson në 3D.
- **Për ty**: vetëm ajo që programi nuk e vendos dot vetë. P.sh. trau që mbaron 7 cm para një tjetri: **Zgjate te trau** ose **Lëre konsol**. Elementi që
  nuk takon asgjë është gabim dhe e ndal dërgimin: **Mos e dërgo** (mbetet te plani dhe te fletët) ose **Fshije**. Klikimi mbi rresht e hap në 3D me katet
  sipër të prera; klikimi i dytë kthen gjithë modelin. **Prano propozimet** i zbaton të gjitha bashkë; Ctrl+Z i kthen.
- **Pllaka e gjitha te rrjeta**: kontura e soletës ose e radierit mbyllet te akset e trarëve e mureve; kur mbetet një hapje e vogël, humbet vetëm ajo dhe jo fusha (`Analysis/MeshPlan.cs`). Nëse prapë mbi 1 m² pllakë mbetet jashtë, programi thotë sa m² dhe ku, para dërgimit.
- **Rregullat e lidhjes** (rregulli **RG-08**): bashko nyjet deri 5 cm, pyet deri 30 cm, rrjeta 50 cm, ngurtësia e plasaritur 0.5 E (EC8 4.3.1(7)).
- **Travetat në një drejtim**: peshën dhe ngarkesat i marrin trarët që mbajnë brinjët. Shtresa mbi blloqe shkon si pllakë pa peshë dhe pa ngarkesë, me trashësinë e saj, dhe e bën
  katin diafragmë: pa të çdo kornizë lëvizte më vete. Vrimat, pusetat dhe pjesët e ndara mbeten të ndara; asgjë nuk quhet e mbështetur mbi të. Hiqet te rregulli **RG-08**. Nën 7 cm
  diafragma verifikohet më vete (**RV-02**, EC8 5.10).
- Trau me aksin larg qendrës së kolonës merr lidhje të ngurtë, që përdredhja të llogaritet. Te **Plani** pikat dhe vijat lëvizen me dorë, ose
  **Vendosi vetë** i bashkon (kapitulli 9).

## Hapi 5: dërgimi te MIDAS

Hapi **5 MIDAS**. Majtas janë rastet e ngarkesës me shumën në kN (klikimi tregon shigjetat në 3D), sizmika me spektrin e projektimit, bora, era dhe
kombinimet; djathtas gjendja e lidhjes, kontrollet para dërgimit dhe sa nyje e elemente shkojnë.

1. Te MIDAS Gen NX: Apps → Connect, pastaj File → New Project. Çelësi MAPI-Key ngjitet një herë te **Lidhjet…**.
2. **Dërgo dhe analizo** → konfirmimi → dhjetë hapa: kontrolli, materialet dhe seksionet, nyjet, kolonat e trarët, muret e soletat, mbështetjet, ngarkesat,
   sizmika dhe kombinimet, ruajtja e modelit, analiza.

Programi shkruan **vetëm te një dokument bosh**. Kur modeli i hapur ka nyje ose elemente, ose përgjigjja nuk është e qartë, nuk dërgon; nuk fshin dhe nuk
hap dokument të ri vetë. **Ndale** ndalon mes dy tabelave; ajo që MIDAS e refuzon del te hapi i vet me arsyen. Numrat e elementeve ruhen te projekti
(`midas_elementet.json`, brenda `.vaeku`), që forcat të kthehen te i njëjti element.

| Rasti | Çfarë përmban |
|---|---|
| G1 | pesha vetjake: MIDAS për kolonat, trarët, muret dhe pllakat; travetat, shkallët dhe rampat si ngarkesë. Travetat me betonin e sasive (edhe brezat e plotë dhe shpërndarëset) dhe me tullat, kur blloku është tullë |
| G2, G3 | shtresat dhe parapetet; muret ndarëse |
| QA, QC, QF … | e përkohshmja, një rast për çdo kategori |
| S, WX, WY | bora; era sipas kateve (rregulli **RG-09**) |
| UW | nënpresioni i ujit nën radier, kur te rregulli **RM-17** është dhënë thellësia e ujit |
| EP, EPE | shtytja e dheut (dhe e ujit) në qetësi mbi muret e bazamentit; shtesa e saj nga tërmeti ΔP = α·S·γ·H (EC8-5 E.9) |
| EX, EY, TX, TY | spektri i projektimit EC8 (rregulli **RG-07**; TB, TC, TD nga toka ose nga studimi i sheshit), masa vetëm horizontale, dhe përdredhja e rastit 5 % |

Drejtimet e EX, EY, TX, TY, WX dhe WY janë akset e godinës: drejtimi me më shumë gjatësi aksesh të drejta (0° kur akset ndjekin X dhe Y ose kur nuk ka akse). Te rezultatet zhvendosjet dhe
masat modale kthehen te po ato drejtime. Kur projekti ka kulla me akse të ndryshme, vlen drejtimi i atyre më të gjata.

Kombinimet: SGJK (era kryesore 1.5·W dhe si shoqëruese 0.9·W te ngarkesa e përkohshme ose bora), SGJP, sizmike (E ± 0.3 E, me përdredhjen) dhe dy mbështjellëse për projektimin. Dheu hyn me 1.35 te SGJK, uji me 1.0; një
kombinim i veçantë 1.0·G + 1.35·UW kontrollon ngritjen e radierit. Notimi i gjithë ndërtesës, 0.9·G ≥ U (EC7 UPL), del te paneli dhe te raporti.

**Kujdes, para përdorimit në projekt:**

- Me MIDAS Gen NX të vërtetë është provuar vetëm një kornizë e vogël dykatëshe (tabela më poshtë); modelet e tjera vetëm me një server prove që imiton
  API-në e tij. MIDAS pranon deri 16 shkronja te emri i materialit: emrat shkurtohen vetë.
- `prova/midas` është mjeti i asaj prove: `MidasProva dergo kornize <dosja>` dërgon një ndërtesë të njohur te dokumenti bosh, e analizon dhe
  `MidasProva merr <dosja>` merr forcat, që krahasohen me llogaritjen e pavarur.
- Një projekt i rindërtuar (`projekt`) lexohet si te programi: `vk_plani.json`, `vk_projekti.json`, `vk_rregullat.json`, `vk_manual.json` dhe `vk_fletet.json` te
  dosja `projekti`. `MidasProva plani <dosja> <kati>` liston elementet; `MidasProva plani <dosja> hapat.json` bën ndryshime me të njëjtat hapa si `edit_plan`.
- Claude i vendos ngarkesat me `edit_plan`: `load {kind: field | zone | wall | line | point, points, use, g, q, h, open, on}`, `delete_load {id}`, `copy_loads`.
- ag, bora, era, γI, q, koeficientët ψ dhe susta e dheut janë vlera nisjeje: kontrollohen me aneksin kombëtar, sistemin e strukturës dhe raportin gjeologjik.
- Shkallët dhe rampat shkojnë si ngarkesë, jo si pllaka: krahu te dy skajet e tij, krahu konsol dhe ai tërthor te muri (trau) anash, shkelës për shkelës. Seksionet jo drejtkëndore shkojnë si drejtkëndësh i barazvlershëm (me vërejtje). Shtytja e dheut
  mbi muret e bazamentit nuk është në model.

Ende jo: skedari `.mgt`; dërgimi vetëm i ndryshimeve (modeli shkon i plotë, te një dokument i ri).

Kodi: `Analysis/StructModel.cs`, `StructBuild.cs`, `StructLoads.cs`, `MeshPlan.cs`, `Sources/MidasExport.cs`, `MidasSend.cs`, `MidasMap.cs`,
`Edit/Plan/PlanFixes.cs`, `Vk.Ui/PlanPanelsModel.cs`, `PlanPanelsMidas.cs`, `Analytic3D.cs`. Provat: `StructModelTests`; në Windows te pjesa `fillimi`.

## Hapi 6: rezultatet, armimi, fletët

Hapi **6 Rezultatet, armimi, fletët**. **Merr forcat** lexon nga MIDAS forcat e çdo kolone dhe trau për çdo rast, zhvendosjet dhe periodat. Kombinimet i bën
programi, me të njëjtët koeficientë që u dërguan. Forcat shkojnë te elementi nga i cili u krijua shufra e MIDAS-it, dhe armimi bëhet menjëherë me to.

- **Shfrytëzimi** ngjyros çdo element: deri 60 %, 60–90 %, 90–100 %, nuk kalon, pa forca. Përqindja është e **seksionit** (sa afër është kufiri ku duhet
  seksion më i madh); hekuri i vendosur ka rreshtin e vet, sepse programi e zgjedh aq sa duhet dhe është gjithmonë afër 100 %. Te muret seksioni matet nga
  prerja (VEd / VRd,max) dhe νd. Përqindje kanë edhe soletat, radieri, themelet, kokat, shkallët dhe çdo pilotë më vete.
- **Rezultat pa kuptim**: kur MIDAS-i kthen vlera që s'janë numra ose periodën e parë mbi 20 s, forcat nuk merren dhe programi thotë arsyen. Një pjesë që mund të
  rrotullohet lirisht (p.sh. kolonë e vetme mbi kokë me një pilotë) thuhet që te hapi 4, para dërgimit.
- **N, My, Vz** në 3D ose në plan, si mbështjellëse, SGJK ose sizmike; te plani vlerat shkruhen përgjatë trarëve. **Zhvendosjet** tregojnë kolonat e zhvendosura
  nga tërmeti sipas X ose Y dhe dr·ν/h të çdo kati.
- Majtas: elementet që nuk kalojnë, ata në kufi, periodat, zhvendosja më e madhe, masa modale. Klikimi e çon pamjen tek elementi.
- **Ndryshoje këtu**: seksioni i ri provohet menjëherë me forcat që ka; **Gjeje vetë** kërkon më të voglin që kalon (hapi 5 cm); **Vendos** e ndryshon te
  katet e zgjedhura, edhe te të gjitha kolonat e tjera me të njëjtin emër e masë.
- **Themelet me forcat e reja**: themelet e veçuara vizatohen para analizës, me ngarkesat e soletave dhe fitila të hollë. Pas analizës kolona ka tjetër forcë
  dhe hekur më të trashë, që do më shumë lartësi në themel. **Përshtati të gjitha** (ose **Vendos …** te një themel) i rrit aq sa duhet: gjerësia dhe lartësia
  me hap 10 cm, ato me të njëjtat përmasa mbeten një tip, asnjë nuk zvogëlohet. Kur dy themele do të prekeshin, programi e thotë dhe nuk i ndryshon.
- **Trashësia që kalon** te muri, soleta, radieri dhe shkalla, **Lartësia që kalon** te themeli i veçuar, shiriti dhe koka mbi pilota: provat njëra pas tjetrës dhe butoni
  **Zmadho**. Kur trashësia nuk ndihmon (p.sh. betoni nën kolonë te koka), karta thotë çfarë ndihmon.
- **Zhvendosja e kateve**: kur drifti kalon kufirin, karta thotë sa kate, më të keqin me drejtimin (X ose Y) dhe sa herë më e ngurtë duhet struktura.
- **Reaksionet**: shuma te mbështetjet krahasohet me ngarkesën e çdo rasti; hyjnë edhe nyjet që mbahen vetëm në plan (koka mbi një pilotë).
- Pas ndryshimit forcat janë ende të modelit të mëparshëm: programi thotë sa ndryshime nuk janë dërguar, dhe hapi MIDAS bëhet portokalli me "te MIDAS është ende modeli i vjetër". **Dërgo përsëri** (te një dokument bosh), pastaj
  **Merr forcat**.
- Forcat mbajnë mend me çfarë u bënë (elementet, ngarkesat, rregullat dhe shenjën e gjithë modelit). Kur projekti ka ndryshuar, ditari dhe raporti (kapitujt 8, 11 dhe 15)
  thonë "modeli ndryshoi pas analizës – ridërgo te MIDAS". Skedarët e versioneve të mëparshme hapen, por thonë "nuk dihet nëse modeli ndryshoi".

| Elementi | Çfarë llogaritet nga forcat |
|---|---|
| Kolonat | N + M dyaksial, νd, përkulshmëria, prerja, ngujimi, si me forcat e marra nga një model i MIDAS-it; te një nyje në mes (trau i sheshpushimit) momenti provohet poshtë dhe sipër saj |
| Trarët | hekuri sipër dhe poshtë në skaje e në mes, ρmax te çernierat, stafat nga analiza dhe nga kapaciteti, VRd,max |
| Ndërtesa | T1–T3, masa modale, dr·ν/h ≤ kufiri i rregullit **RG-10** ; P-Δ: θ = Ptot·dr/(Vtot·h) për çdo kat |

Rendi i dytë (EC8 4.4.2.2): deri θ = 0.10 nuk merret; 0.10–0.20 forcat e tërmetit të kolonave të katit dhe të trarëve mbi e nën të shumëzohen me 1/(1 − θ); mbi 0.20 nuk kalon; 0.30 është
kufiri i kodit. Vtot nuk vjen nga MIDAS: del nga masat modale dhe spektri (SRSS) dhe ndahet në lartësi si W·z. Peshat e kateve janë ato të modelit të dërguar. Te një kornizë prove me tetë
kate (llogaritës i pavarur) kjo prerje del deri 5 % më e madhe se e vërteta te katet 2–5 dhe 10–19 % më e vogël te dy të fundit; θ më i madh 0.166 kundrejt 0.169.

Çfarë nuk mbulon analiza, dhe e thotë raporti: ngarkesa e përkohshme është mbi të gjitha hapësirat njëherësh (EC2 5.1.3 kërkon edhe vendosjen e pjesshme; te hapësirat e skajit momenti
në mes mund të dalë më i madh), dhe zhvendosja e katit del si dallim i vlerave më të mëdha të nyjeve, që te katet e fundit të godinave të larta mund të jetë rreth 25 % më e vogël se e vërteta.

Programi refuzon kur te MIDAS është hapur model tjetër, kur analiza nuk ka krye, kur mungon një rast ose kur njësitë nuk janë kN dhe m. Forcat ruhen te projekti
(`midas_forcat.json`, brenda `.vaeku`); **Hiqi** i heq dhe armimi kthehet te sasitë minimale.

**Kujdes, para përdorimit në projekt:**

- Forcat e kolonave dhe të trarëve, periodat dhe zhvendosjet janë provuar me MIDAS Gen NX të vërtetë. Forcat e mureve dhe të arkitrave, momentet e soletave dhe reaksionet e pilotave
  vetëm me një server prove dhe një program të pavarur llogaritjeje.
- Travetat në një drejtim, shkallët dhe rampat armohen me llogaritjet e programit.
- Te trarët nuk merren parasysh pllaka e soletës dhe forca aksiale; përdredhja mbi TRd,c armohet bashkë me prerjen (stafat, Asl përgjysmë sipër e poshtë, shufrat anash) dhe betoni kontrollohet me T + V (rregulli RT-23).
- Trarët mbi muret e bazamentit marrin prerje lokale të madhe nga rrjeta e murit; rezultati është në anën e sigurisë.

Kodi: `Sources/MidasForces.cs`, `Analysis/ForceDesign.cs`, `Checks/Checker.cs`, `Edit/Plan/SectionSuggest.cs`, `Vk.Ui/PlanPanelsResults.cs`, `Result3D.cs`.
Provat: `ForceDesignTests`; në Windows te pjesa `fillimi`.

## 1. Katet

Plani i strukturave → **Katet…** (sipër listës së kateve). Dritarja ka tabelën majtas dhe prerjen e objektit djathtas; asgjë nuk ndryshon
te modeli para **Zbato**, dhe pastaj kthehet me një Ctrl+Z.

- **Mbi përdhesë** dhe **Nëntoka**: − / + ose numri. Katet e reja hyjnë para tarracës dhe kafazit, me lartësinë te "Lartësia e katit të ri".
- **Tabela**: emri, lartësia (cm) dhe kuota (m) e çdo kati. Lartësia lëviz katet sipër (nën tokë ato poshtë); kuota lëviz vetëm atë kat.
- **+ Kat sipër / + Kat poshtë** te kati i zgjedhur (me strukturën e tij), **+ Kat bosh** (vizatohet nga fillimi), **Fshi katin**.
- **Emërto me radhë**: KATI -1 ose NËNTOKA -1, PERDHE, KATI 1, KATI 2 …; tarraca e mban emrin. Kur emrat janë me radhë, rinumërohen vetë
  sa herë shtohet ose fshihet një kat; emrat e tjerë (MEZANIN, KATI I NDËRMJETËM) nuk preken.
- Nën prerje dalin pasojat: elementet e reja, ngjitja e shkallareve, hapjet që nuk nxënë, forcat e MIDAS-it që duhen bërë përsëri.
- Hekuri me dorë dhe shënimet e planit e ndjekin katin kur ndërron emrin.
- Claude: `edit_plan` me `levels {above, below, h}`, `level_add`, `level_delete`, `level_set {name, h, elev, rename}`, `level_names`.

Si punon (`Edit/Plan/LevelTable.cs`, `Edit/Plan/PlanLevels.cs`, `Vk.Ui/LevelsWindow.cs`):

Veprimi "katet" (`PlanOp` me `Levels`) ndryshon nivelet dhe elementet e ndjekin:

- **Lartësia:** kolonat, muret dhe shkallët e katit marrin lartësinë e re; trarët dhe soletat lëvizin me katin e tyre dhe e ruajnë zhvendosjen (p.sh. −15 cm).
- **Emri:** ndryshon kudo; kati mban çelësin e vet, prandaj ndryshimet e mëvonshme e gjejnë.
- **Kati i ri:** merr strukturën e një kati tjetër me lartësinë e vet; kolonat, muret dhe shkallët poshtë ndalen te ai. Pushimi i shkallës në mes të
  katit shkon me shkallën, në të njëjtin raport.
- **Kati i fshirë:** hiqen trarët, soletat, kolonat dhe muret e tij; ato poshtë zgjaten deri te kati tjetër kur kuotat nuk ulen.
- Refuzohet: kat pa emër, dy kate me të njëjtin emër, kat që kalon mbi tjetrin ose më afër se 10 cm.

## 2. Kullat

Plani i strukturave → **Kullat…** (pranë "Katet…"). Disa objekte mbi të njëjtën nëntokë: secili me emrin dhe katet e veta. Çdo veprim
zbatohet menjëherë dhe kthehet me një Ctrl+Z.

- **Gjej kullat**: programi i ndan vetë objektet që ngrihen mbi katin e fundit të përbashkët (pjesët që nuk preken mes tyre).
- **+ Kullë tip**: kopje që ndjek origjinalin – çdo ndryshim te KULLA A vlen edhe te KULLA C; planet dhe armimi vizatohen një herë, me të dy emrat në titull.
- **+ Kullë variant**: nis si origjinali dhe pastaj ndryshohet më vete. Tipi kthehet në variant dhe anasjelltas me një klik.
- **Vendi**: kulla zvarritet te pamja e vendosjes (kapet te kolonat e nëntokës dhe te akset) ose jepet me metra dhe kënd. Kopja e re del vetë aty ku
  bie mbi kolonat e nëntokës; mbi një kullë tjetër nuk vendoset.
- **Katet…** te kulla e zgjedhur: numri, lartësia dhe emrat e kateve të saj; katet e përbashkëta mbeten.
- Lista e planeve grupohet: KULLA A · ×2 (KULLA C), KULLA B, KATET E PËRBASHKËTA.
- Planet e kateve të përbashkëta tregojnë gjurmën dhe emrin e çdo kulle; fleta e kullës ka skemën VENDNDODHJA E KULLËS.
- Kolonat dhe muret e nëntokës nën kullën e re shtohen kur atje nuk ka; trarët ku bie një mur a kolonë marrin stafa të dendura.
- Claude: `edit_plan` me `towers`, `tower_add {from, type, dx, dy, angle}`, `tower_move`, `tower_rename`, `tower_link`, `tower_delete`; te `levels…` jepet `tower`.

Si punon (`Edit/Plan/PlanTowers.cs`, `Vk.Ui/TowersWindow.cs`): çdo kat i kullës mban emrin e saj (`Level.Tower`), dhe kulla mban konturin e vet
(`VkProject.Towers`). Elementi i takon kullës ku bie, prandaj dy kate në të njëjtën kuotë nuk përzihen. Kulla tip nuk ka ndryshime të vetat: zbatohet
gjithmonë e fundit, mbi modelin e ndryshuar të origjinalit. Kur kulla zhvendoset, hapjet e shkallëve te soletat e përbashkëta nuk lëvizin vetë (programi e thotë).

## 3. Trau dhe muri me një vijë

**+ Tra** dhe **+ Mur** te Plani i strukturave: dy klikime, nga kolona e parë te e fundit.

- **Trau ndahet vetë** te çdo kolonë dhe mur që e mban; para klikimit të dytë shihen pjesët me gjatësitë e tyre ("4 pjesë: 500 | 250 | 250 | 500 cm"). Pjesa
  që kalon jashtë kolonës së fundit mbetet konsol. Ku ka tashmë tra, pjesa nuk vihet dy herë. Kur një mur shkon gjatë vijës, trau ndalet te muri.
- **Vija e vendosjes**: mesi, faqja e jashtme ose e brendshme. Brenda është ana nga qendra e objektit. **Tab** e ndërron gjatë vizatimit; "Largësia" e zhvendos edhe më.
- **5 pikat**: te kolona qendra dhe 4 qoshet (cila bie te kursori); te trau faqja majtas/djathtas dhe lart/poshtë (poshtë = trau i përmbysur, mbi soletë).
- **Lidhja në cep**: skaji brenda një kolone shkon te qendra e saj, dhe dy mure ose trarë që takohen zgjaten deri te kryqëzimi i akseve, edhe kur
  vizatohen nga faqja.
- Muri vazhdon nga skaji i fundit derisa të shtypet Esc; te trau ndizet te paneli ose me Ctrl.
- Claude: `edit_plan` me `add_beam` / `add_wall` {`points` ose x, y, x2, y2, `line` "mid|outer|inner", `offset`, `upstand`, `split`} dhe `add_column` {`point`}.

Kodi: `Edit/Plan/LineDraw.cs` (ndarja, zhvendosja, lidhja), `Edit/Plan/PlanEditor.cs` (`LineOps`).

**Trau i gjatë nga Revit-i**: kur një tra i vetëm kalon mbi disa kolona, paneli tregon kartën **Hapësirat** me butonin **Ndaje te kolonat** (edhe te menuja
e klikut djathtas). Çdo hapësirë bëhet tra më vete, në të njëjtin vend dhe me të njëjtin hekur; pastaj lëviz vetëm ai që zgjidhet. Claude: `split {ids}`.
Kodi: `Edit/Plan/PlanEditorSpans.cs`.

## 4. Kopjimi në kate dhe lartësia

**Kopjo në kate…** (paneli i elementit ose klik i djathtë). Dritarja ka të gjitha katet me lartësinë që merr kolona ose muri te secili.

- Kolona dhe muri shkojnë nga ai kat deri te i pari sipër tij, me lartësinë e **atij** kati; zbritjet nga kati (p.sh. maja −15 cm) mbeten të njëjta. Dera mbetet në vendin e vet.
- Trau dhe soleta vihen në kuotën e katit. Shkalla shpërndahet në lartësinë e re; ngjitja e re e shkallareve tregohet te pasojat.
- Ku ka tashmë element në atë vend, kopja nuk vihet dhe thuhet cili është; me "zëvendëso" ai i vjetri hiqet.
- Themeli nuk preket: trau ose soleta e katit nuk kopjohet as nuk e zëvendëson traun, pllakën ose kokën e themelit poshtë saj.
- Soletë e vizatuar ose e kopjuar mbi një tjetër në të njëjtën kuotë: te pasojat del menjëherë me të kuqe sa m² mbulohen dy herë.
- Mbi katin e fundit kolonat dhe muret nuk kopjohen. Te kullat dalin vetëm katet e asaj kulle dhe të përbashkëtat.

**Lartësia** (karta te kolona dhe muri): **Maja** dhe **Fundi** në cm nga kati i vet (+ ngrihet, − ulet), ose **Lartësia** si vlerë.

- "Vlen për" zgjedh gjithë kolonën ose vetëm këtë kat. Kolona ose muri që vazhdon sipër a poshtë ndjek, që të mos mbetet boshllëk.
- Trau që mbetet pa mbështetje dhe hapja që nuk nxë më tregohen me të kuqe. Lartësi nën 20 cm refuzohet.
- Kolona dhe muri i ri: të njëjtat dy fusha para se të vizatohen.
- Claude: `copy_to_levels {ids, to: [katet] | "all" | "above" | "below", replace}` dhe `height {ids, base, top | h}`.

Kodi: `Edit/Plan/PlanFloors.cs`, `Vk.Ui/CopyFloorsWindow.cs`.

## 4a. Pasqyro, Varg dhe kolonat te kryqëzimet e akseve

**Pasqyro** (P, shiriti "Ndrysho" ose klik i djathtë): zgjidh elementet, pastaj boshtin.

- Boshti: dy klikime në plan, një klikim dhe këndi i shkruar në gradë, ose një klik mbi emrin e aksit te paneli.
- Origjinali **mbetet** (kopje e pasqyruar) ose **hiqet** (elementi kalon përtej boshtit; themeli i kolonës shkon me të).
- Kolona merr të gjitha katet e saj. Kolona në L, konsola, hapjet e mureve, travetat dhe kthesa e shkallës pasqyrohen vërtet, jo vetëm zhvendosen.
- Elementi që bie mbi vete (kolona mbi bosht) nuk dyfishohet.

**Varg** (V): e njëjta gjë disa herë.

| Forma | Çfarë jep |
|---|---|
| Rresht | sa gjithsej (bashkë me origjinalin) dhe hapin, ose largësinë gjithsej |
| Rrjetë | në rresht × rreshta, me hapin mes rreshtave |
| Në rreth | qendrën me klik, numrin dhe këndin gjithsej; kopjet rrotullohen rreth saj |

Kopjet që bien mbi elemente të njëjta kapërcehen, dhe kjo shkruhet te mesazhi. E gjithë komanda është një rresht i listës së ndryshimeve dhe një Ctrl+Z.

**Trarë në çdo hapësirë të akseve**: te mjeti Tra, butoni "Në n hapësirat e lira të akseve" vendos seksionin e zgjedhur mes çdo dy mbështetjeve (kolonë ose mur) të një aksi të drejtë ku nuk ka ende tra, të ndarë te mbështetjet, në të gjitha katet e lidhura; një rresht i listës, një Ctrl+Z. Brenda kafazit dhe mbi 12 m nuk vihet tra vetë.

**Në cilin kat**: plani i një kati ka kolonat dhe muret që ngrihen mbi të. "Vetëm KATI 1" i vë mbi KATIN 1 (te plani i fundit: poshtë tij); "gjithë katet" merr katet e kolonës më të afërt. Kolona nuk vihet mbi një tjetër: klikimi i dyfishtë thotë "këtu ka tashmë kolonë". E njëjta ndërtesë del fiks e njëjtë njëherësh ose kat pas kati.

**Kolona te çdo kryqëzim**: te mjeti Kolonë, butoni "Te n kryqëzimet e lira të akseve" vendos seksionin e zgjedhur te çdo kryqëzim pa kolonë. Kur projekti ka dy rrjeta me kënd, merren vetëm kryqëzimet brenda së njëjtës rrjetë dhe kolona kthehet si akset e saj.

**ORTO (F8)** ndjek X, Y dhe akset e kthyera që kalojnë pranë pikës bazë; pa akse aty, këndin e elementit të zgjedhur.

Ngarkesat e vizatuara (zonat, vijat) dhe gërmimi nuk kopjohen me këto komanda.

- Claude: `mirror {ids, axis | x, y, angle, keep}`, `array {ids, n, dx, dy, m, row | x, y, angle}`, `add_column {at: "axes", b, h}`, `add_beam {at: "axes", b, h}`.

## 5. Kafazi, hapjet e mureve, muri i bazamentit, matja, filtri

Mjetet janë në dy rreshta: **NDRYSHO** (zgjidh, lëviz, kopjo, filtri, matja…) dhe **VIZATO** (kolonë, tra, mur, mur bazamenti, soletë, hapje, çarje).

**Kafazi** vizatohet me **+ Mur**, katër klikime ose distanca të shkruara. Muri i fundit e mbyll:

- vija ndalet vetë dhe soletat që kalojnë brenda kafazit hapen, sa brendësia e mureve; soleta mbi krye mbetet;
- muri që lidhet me një mur tjetër merr katet e tij, që kafazi të ngjitet njësoj; kontura mbi 5.5 m (p.sh. perimetri) nuk merret si kafaz;
- programi e njeh si KAFAZ: fleta vertikale, prerjet për çdo kat dhe koloncinat te qoshet dalin si te kafazet nga Revit-i.

**+ Hapje**: afro mausin te muri, shihen largësitë nga të dy faqet; klikimi hap dritaren **Hapja e murit** me pamjen e murit.

- Derë ose dritare; gjerësia, lartësia, lartësia **nga dyshemeja**, largësia majtas dhe djathtas, "Në mes". Hapja zvarritet edhe te pamja.
- "Vlen për" zgjedh gjithë murin (dera në çdo kat) ose vetëm këtë kat. Muri i gjatë i bazamentit poshtë nuk preket.
- Largësia mund të shkruhet direkt në plan (40 Enter = 40 cm nga faqja më e afërt), pa dritaren.
- Hapja e vendosur zgjidhet në plan, zvarritet përgjatë murit, ndryshohet te paneli ose me dy klikime, fshihet me Delete.
- Nuk pranohet hapja që del jashtë murit, prek murin tjetër të qoshes ose një hapje tjetër; arsyeja thuhet. Arkitra dhe armimi rreth hapjes llogariten vetë.

**+ Mur bazamenti**: si muri, me trashësinë e vet (30 cm) dhe vetëm te katet nën tokë; armohet si tip (MP).

**Mat** dhe **Sipërfaqe**: pikë pas pike, me ngjitje; Enter ose klik djathtas mbaron. Del gjatësia me pjesët, ose sipërfaqja me perimetrin.

**Filtri**: Ctrl+A ose zgjedhje me dritare, pastaj karta **Filtri i zgjedhjes**: elementi, përmasat dhe sa copë. Shenja e mban ose e heq; klikimi i
emrit mban vetëm atë. Kështu ndryshohen p.sh. të gjitha kolonat 40×50 bashkë.

### 5a. Grupi i mureve

Zgjidh një mur, pastaj të tjerët me Ctrl + klik ose me dritare. Karta **Armohen bashkë** tregon sa takime me koloncinë, sa kolona si skaje dhe sa hapje ka;
**Grupo n muret** ose **Ctrl+G** i bën grup.

- **Zgjidh muret e lidhura** (karta ose klik djathtas) i merr vetë të gjitha muret që takohen me murin e zgjedhur. Muret e bazamentit dhe ato që lidhen vetëm
  me tra shtohen me Ctrl.
- Grupi duket në plan me vijë vjollcë dhe etiketën "GRUPI 1 · 3 mure" kur zgjidhet njëri nga muret.
- Emri ndryshohet te karta. **Nxirr këtë mur** e heq nga grupi; **Shpërbëje** ose **Ctrl+Shift+G** i kthen muret te bashkimi automatik.
- Mur i ri me Ctrl te një grup dhe Ctrl+G: hyn te i njëjti grup.
- Skeda **Muret**: grupi del me emrin e vet, me prerjen e përbashkët dhe pamjet; muret e tjera janë te "Më vete".
- Ruhet te projekti; Ctrl+Z e kthen. Rregullat e armimit: `MURET_MODELET.md`, "Grupi i mureve".

Claude: `edit_plan` me `group_walls {ids, name}` dhe `ungroup_walls {ids, only}`.

Claude: `edit_plan` me `add_opening {id, x, y | from, w, h, sill, kind}`, `edit_opening`, `delete_opening`, `add_wall {basement}`, `measure {points, area}`.

Kodi: `Edit/Plan/PlanOpenings.cs`, `Edit/Plan/PlanEditorOpenings.cs`, `Edit/Plan/PlanFilter.cs`, `Edit/Plan/LineDraw.cs` (`Shaft`),
`Vk.Ui/OpeningWindow.cs`, `Vk.Ui/PlanPanelsTools.cs`.

## 6. Soleta: me një klikim, polilinjë, hark, konsol

**+ Soletë** vizaton në gjashtë mënyra, që zgjidhen sipër planit:

- **fusha (një klikim)**: klikohet brenda një fushe të mbyllur nga trarët, muret ose kolonat dhe soleta del vetë, me çdo kënd dhe hark. Skaji shkon deri te boshti i
  traut kur përtej tij ka fushë tjetër, deri te faqja e jashtme në skaj të objektit. Para klikimit shihet kontura, ulja l/d dhe sipërfaqja. Në kat pa trarë
  fushën e mbyllin kolonat (deri 12 m larg) dhe soleta shkon deri te faqet e tyre të jashtme. Kur kati ka trarë vetëm në një pjesë dhe fusha mbetet
  e hapur, mesazhi thotë mes cilave kolona mungon trau ("fusha është e hapur mes A/2 dhe A/3"). Kur një klikim nuk vendos gjë, arsyeja del
  pranë vendit të klikuar dhe te rreshti poshtë, për çdo mjet vizatimi;
- **gjithë kati**: një soletë e vetme për të gjitha fushat pa soletë. Pusi i ashensorit dhe shkalla që mbërrin në kat mbeten hapje; pishina dhe rampa nuk mbulohen;

- **polilinjë**: kulmet me radhë, me klikime ose distanca. Tab kalon nga vija te harku: klikohet fundi i harkut, pastaj një pikë e tij ose shkruhet rrezja në cm.
  Backspace heq pikën e fundit, Enter e mbyll;
- **drejtkëndësh**: dy cepa ose përmasat (500 Tab 300); **rreth**: qendra dhe rrezja;
- **konsol nga një skaj**: afrohet mausi te skaji i lirë i një solete (edhe me hark), shihet konsoli, klikimi e vendos. Dalja matet nga faqja e jashtme e traut ose
  murit; skaji merret i tëri ose vetëm mes dy mbështetjeve. Hekuri kryesor i konsolit llogaritet sipër dhe hyn në fushën fqinje.

"Hark në kënde" i rrumbullakos të gjitha këndet e soletës së re me një rreze. "Kuota" e ul ose e ngre nga kati (−15 cm te ballkoni ose terraca).

**Kontura e soletës që ka** ndryshohet te pikat e saj. Klikohet kulmi, mesi i brinjës ose harku, pastaj zgjidhet te paneli (ose me Tab):

| Pika | Çfarë bën |
|---|---|
| mesi i brinjës | lëviz brinjën · shto një pikë këtu · bëje hark (me maus ose me rreze) |
| kulmi | lëviz · hark në kulm me rreze · hiqet (Delete) |
| harku (pika portokalli) | ndryshon rrezen · lëviz · drejtohet |

- Harku ruhet si hark: kur lëviz kulmi ose brinja, forma e tij mbetet. Njihen edhe harqet që vijnë nga Revit-i ose IFC-ja si pika të dendura.
- Rrezja më e vogël se gjysma e brinjës, ose harku që nuk nxë në kulm, nuk pranohet; thuhet vlera e lejuar.

Claude: `edit_plan` me `add_slab {points [[x,y,R],…], h, drop, corner_radius | shape circle}`, `fill_slab {x, y | points | whole, h, drop}` (me një klikim), `add_cantilever {x, y, out, whole, h, drop}`, `contour {id, op, x, y, radius}`.

Kodi: `Edit/Plan/PlanBays.cs` (fushat), `Edit/Plan/PlanEditorBay.cs`, `Edit/Plan/Contour.cs`, `Edit/Plan/PlanEditorSlab.cs`, `Edit/Plan/PlanEdit.cs` (`Outline`), `Vk.Ui/PlanPanelsSlab.cs`.

## 7. Vija dhe format e kolonës

**Vija** vizaton **vijë**, **polilinjë** (vija dhe harqe, Tab i ndërron), **spline**, **katror / drejtkëndësh** (60 Tab 40, edhe me këndin e akseve) dhe
**rreth**. Vija nuk është pjesë e strukturës: ngjitja e kap (skajet, meset, qendrat, kryqëzimet me akset), ruhet me projektin, dhe te fleta, DWG ose PDF
del vetëm kur shënohet "del edhe te fleta". Zgjidhet, lëvizet, kopjohet, rrotullohet dhe fshihet si elementet, edhe bashkë me to; pikat e kapjes
ndryshojnë kulmet, harqet dhe rrezen. Duket në katin e vet ose në çdo kat; shtresa "Vijat" i fsheh.

**Ktheje në** (vija e zgjedhur), ose **Bëhet** (sapo mbaron së vizatuari), një Ctrl+Z:

| Elementi | Çfarë merr |
|---|---|
| kolonë | konturën e mbyllur: drejtkëndësh (edhe me kënd), rreth, L, T, + ose çdo poligon; në katet e kolonës më të afërt |
| tra | përgjatë vijës, i ndarë te kolonat dhe muret; harku bëhet me pjesë të drejta (shigjeta deri 5 cm) |
| mur, mur bazamenti | përgjatë vijës; harku bëhet mur me hark, kontura e mbyllur bëhet kafaz; "faqja e jashtme" = vija e vizatuar |
| soletë, çarje | konturën e mbyllur, edhe me harqe |

Përmasat (b×h, t, h, kuota) janë ato të mjeteve **+ Tra**, **+ Mur**, **+ Soletë**. Kur nuk bëhet (konturë e hapur, kolonë nën 15 cm, konturë që pret
vetveten) thuhet arsyeja dhe vija mbetet siç ishte.

**+ Kolonë** ka format: drejtkëndëshe, rrethore, L, T, +, U, ovale, 6- dhe 8-këndësh, me përmasat, trashësinë e krahut, këndin dhe pasqyrimin; **Vizatoje me
polilinjë…** e jep formën me dorë. Armimi, 3D, IFC dhe fletët marrin të njëjtën formë. Kolona me formë të veçantë nuk ndryshon përmasa pasi vendoset:
fshihet dhe vizatohet sërish.

Claude: `edit_plan` me `add_line {form, points | x, y, x2, y2 | radius | b, h, angle, closed, into}`, `convert_line {ids, to, keep}`, `delete_line {ids}`,
`add_column {shape, b, h, t, mirror}`.

Kodi: `Edit/Plan/PlanLines.cs` (`PlanLine`, `ColShapes`), `Edit/Plan/PlanEditorLines.cs`, `Vk.Ui/PlanPanelsLines.cs`.

## 8. Shkalla

**+ Shkallë** vizaton: **një krah**, **në vijë**, **U**, **L**, **me kënd** (çdo kthesë), **tre krahë**.

- **Kuti** (një krah, në vijë, U): dy cepa, ose 250 Tab 500. Ngjitja nis te cepi i parë dhe shkon sipas brinjës së gjatë; sheshpushimi mbush fundin e
  kutisë, gjerësia e krahëve del nga kutia.
- **Pikë dhe drejtim**: ngritja e parë (cepi i majtë, mesi ose cepi i djathtë), pastaj drejtimi (p.sh. 300<21.3). Kthehet majtas ose djathtas.
- Ngritjet dalin nga lartësia e katit (rreth 16.5 cm, jo mbi 17.5) ose jepen me dorë. Shkalla vendoset në çdo kat që ka soletë mbi të, ose vetëm në këtë;
  kati me lartësi tjetër merr ngritjet e veta dhe sheshpushimi mbetet mbi të njëjtin vend.
- **Hapja në soletën sipër** krijohet bashkë me shkallën dhe e ndjek kur ajo ndryshon, lëviz ose fshihet. Hapja më e madhe që është në model nuk preket.

Klikimi i parë zgjedh gjithë shkallën, i dyti vetëm sheshpushimin ose krahun. Pikat e shkallës:

| Pika | Çfarë bën |
|---|---|
| rrethi portokalli te skaji i krahut | këndi mes krahëve: kap 15° dhe akset, Shift i lirë, ose shkruhen gradët |
| rrethi portokalli te ngritja e parë | krahu i parë kthehet rreth sheshpushimit, të tjerët rrinë |
| katrori i kaltër | thellësia e sheshpushimit |
| katrori blu | lëvizja |

Paneli ka të njëjtat me numra (këndi 45, 60, 90, 180, sipas aksit, ana tjetër; gjerësia, shkelja, ngritjet e çdo krahu, pllaka, vrima) dhe formën e
sheshpushimit: **i drejtë**, **me kënd** (skaji i pjerrët), **i thyer** (cepat e prerë), **me hark** (rrezja automatike ose e dhënë). **Ndrysho konturën me
maus** e hap sheshpushimin si konturën e soletës: pikë e re, hark në brinjë ose në kulm.

Kontrollet ndjekin mausin: 2r + g 60–65 cm, r ≤ 17.5 cm, krahu ≥ 120 cm, 18 ngritje pa pushim, sheshpushimi ≥ krahu, lartësia e lirë ≥ 2.10 m (edhe nën
trarët), përplasja me kolona dhe mure. Janë vlera të praktikës; vendos arkitekti.

Armimi: te sheshpushimi i pjerrët ose me hark thellësia matet përgjatë krahut, shufrat priten sipas konturës, dhe muri ose trau që rri nën skajin e
pjerrët merret si mbështetje; pa të, plani tregon tra të supozuar. Shkalla me krahë të lakuar nga Revit-i lëvizet, kopjohet dhe fshihet, por format e saj
ndryshohen atje.

Një shkallë në disa kate është një rresht te NDRYSHIMET dhe një Ctrl+Z; po ashtu vija që bëhet disa mure.

Claude: `edit_plan` me `add_stair {shape, x, y, x2, y2 | angle, turn, right, width, tread, t, risers, gap, landing, depth, radius, skew, opening}`,
`set_stair {id, turn, flight, steps, …}`.

Kodi: `Edit/Plan/StairPlan.cs`, `Edit/Plan/PlanEditorStairs.cs`, `Rules/StairDesign.cs` (`SkewPlate`), `Vk.Ui/PlanPanelsStairs.cs`.

Kur kutia e vizatuar është e shkurtër ose e ngushtë, karta e kontrollit thotë pse shkalla nuk futet dhe, kur mungon pak, shkeljen që do të futej ("ose shkelje g = 29.5 cm").

## 8a. Rampa

Butoni **Rampë** hap planin e katit ku del rampa (nga kati më i ulët kalon te ai sipër) dhe e lidh me katin poshtë. "Nis nga" dhe "Mbaron te"
ndërrohen te paneli; Tab para klikimit të parë kthen drejtimin.

| Modeli | Çfarë klikohet |
|---|---|
| E drejtë | ku nis, ku mbaron |
| Me kthesë | ku nis, ku kthen, ku mbaron; harku del nga rrezja jashtë |
| Kthesë 180° | ku nis, ku fillon kthesa, ana ku kthehet |
| Spirale | qendra dhe ku nis; këndi te paneli |
| Disa kthesa | polilinjë, çdo kulm bëhet hark; Enter e mbaron |

- Klikohet **vija e mesit** ose një **skaj** (p.sh. faqja e murit); Tab gjatë vizatimit ndërron vijën, dhe gjatësia shkruhet në cm.
- Gjatë vizatimit duken pjesët me pjerrësinë e tyre (kalimet me portokalli), muret, hapja, makina 4.90 × 1.90 m dhe prerja gjatësore.
- Kontrollet janë ato të fletës K-RA: pjerrësia, kalimet, kurrizi dhe lugina nën makinë, rrezja, gjerësia te kthesa, lartësia e lirë, trashësia;
  dhe kolonat ose muret që mbeten brenda rampës.
- Muret anash vihen kat për kat. Ku ka tashmë një mur (p.sh. ai i bazamentit), ai e mban rampën dhe i riu nuk vihet.
- Hapja në soletën sipër pritet vetëm ku mungon lartësia e lirë, dhe ndjek rampën kur ajo lëviz, rrotullohet, kopjohet ose fshihet.
- Te K-SP rampa del te plani ku duket nga sipër; pjesa që e mbulon soleta del te kati poshtë (`PlanSheet.Owner`).
- Kodi: `Edit/Plan/RampDraw.cs`, `PlanEditorRamp.cs`; me skript: `add_ramp`.

## 8a-1. Pishina

Butoni **Pishinë** vizaton vaskën nga faqja e ujit (ose nga faqja e jashtme e murit): dalin fundi, muret rreth e qark dhe hapja në soletën e katit.

| Modeli | Çfarë klikohet |
|---|---|
| Me dy cepa | dy cepat e drejtkëndëshit; përmasat edhe me numra, Tab kalon te tjetra |
| Rrethore | qendra dhe rrezja |
| Me polilinjë | çdo kulm; Tab ndërron vijë/hark, Enter e mbyll |

- Te paneli: thellësia, trashësia e murit dhe e fundit, dalja e fundit jashtë murit, sa bie maja nën kuotën e katit. Kur thellësia ndryshon, muri që
  ishte sa kërkon rregulli e ndjek atë.
- Gjatë vizatimit duken prerja e vaskës (poshtë djathtas), vëllimi i ujit dhe kontrollet: a del nga soleta, kolonat dhe trarët që bien brenda, lartësia e lirë nën fund.
- Klikimi i parë mbi fund merr gjithë pishinën (përmasat ndryshohen me numra, id-të mbeten), i dyti vetëm fundin. Hapja e ndjek kur pishina lëviz,
  rrotullohet, kopjohet ose fshihet; soleta mbi një depozitë të mbyllur nuk hapet.
- **Armimi**: vaska drejtkëndëshe del te fletët K-PI. Vaska me hark ose me polilinjë nuk ka projektim K-PI: programi e thotë te kontrolli.
- **MIDAS**: fundi i pishinës mbi një kat del te kuota e vet, i lidhur me muret, me ujin 10 kN/m³ × thellësia. Pishina mbi tokë brenda ndërtesës dhe ajo
  e oborrit nuk hyjnë në model; lista e lidhjeve i thotë me emër. Shtytja anësore e ujit te muret mbetet te K-PI.
- Kodi: `Edit/Plan/PoolDraw.cs`, `PlanEditorPool.cs`, `Vk.Ui/PlanPanelsPool.cs`, `PlanCanvasPool.cs`; me skript: `add_pool`, `set_pool`. Testet:
  `PoolDrawTests`; emrat e ikonave i ruan `IconTests`.

## 8a-2. Gropa e ashensorit

Butoni **Radier** → **Gropë ashensori**. Gropa ka gjithmonë dritën e kafazit mbi të; radieri merr hapjen vetë.

| Si | Çfarë bëhet |
|---|---|
| Klik brenda kafazit | gropa del me dritën e tij, edhe kur kafazi është me kënd |
| Enter (ose "Vendos gropat") | të gjithë kafazet pa shkallë dhe pa gropë, me një Ctrl+Z |
| Dy cepa, ose `180 Tab 200` | gropë pa kafaz mbi të; këndi te paneli |

- Te paneli: thellësia nga faqja e radierit (140 cm), fundi dhe anësoret (0 = sa radieri, ose vlera e rregullave), këndi. Dy ashensorë ngjitur marrin një
  gropë me murin ndarës deri te fundi.
- Kontrolli: kuota e fundit, hekuri i fundit dhe i anësoreve me **të njëjtat shifra si fleta K-TH**, anësorja jo më e hollë se muri mbi të. Hekuri varet
  nga rrjeta e radierit; te projektet e mëdha ajo llogaritet në sfond dhe rreshti thotë "po llogaritet…". Gropa nuk vendoset kur anësorja del jashtë
  radierit, kur një kolonë ose një mur bie brenda, ose kur mbivendoset me një tjetër.
- Klikimi mbi të e zgjedh: drita, thellësia dhe trashësitë ndryshohen me numra; "Sipas kafazit" e përshtat kur kafazi ka ndryshuar. Kur zgjidhen të
  gjitha muret e kafazit, gropa lëviz, rrotullohet, kopjohet, pasqyrohet dhe fshihet me to.
- **Pilotat**: koka e pilotave nën gropë ndjek fundin e saj: ulet kur gropa vendoset, thellohet ose vjen mbi to, dhe ngrihet te radieri kur gropa
  largohet ose fshihet. Maja e pilotës mbetet te kuota e vet. Te fletët K-TH këto pilota dalin si tip më vete ("gropa G1"). Kur modeli i Revit-it ka
  pilota që dalin mbi fundin e gropës, programi e thotë me kuotën ku duhet të jenë.
- **MIDAS**: fundi është pjesë e pllakës së radierit, në rrafshin e tij (jo te kuota e vet), mbi susta ose mbi pilotat; anësoret e gropës nuk modelohen.
- Kodi: `Edit/Plan/FoundPits.cs`, `PlanEditorPit.cs`, `Vk.Ui/PlanPanelsFound.cs`; me skript: `add_pit`, `set_pit`. Testet: `PitDrawTests`, `PitPileTests`.

## 8a-3. Themelet, kokat dhe pilotat

Mjeti **Themel** (nën kolona, shirit nën mur, trarë lidhës) dhe mjeti **Pilotë** (nën kolona, nën mur, nën radier) propozojnë menjëherë gjithë katin: madhësia, lartësia dhe
numri i pilotave dalin nga forcat që njihen, dhe kontrolli shkruhet te paneli para se të vendosen. Me **Trarë lidhës** të ndezur vendosen bashkë me themelet.

- **Përmasat me numra**: te një themel i zgjedhur, b × l dhe h te paneli. Kolona mbetet në vend; te kufiri i pronës mbetet edhe faqja. Disa themele njëherësh marrin të njëjtat përmasa.
- **Kokat dhe trarët lidhës**: momentin e kolonës në drejtimin ku koka ka një rresht pilotash e mbajnë trarët lidhës, prandaj propozimi i merr parasysh edhe ata që vendosen bashkë.
  Rreshti portokalli tregon sa moment marrin: ridërgoje te MIDAS, që trarët të armohen për të. Pa trarë lidhës zgjidhen vetë koka me të paktën tri pilota.
- **Pilota nën kafaz**: muret që mbyllen marrin një pllakë të përbashkët mbi pilota, me pilota aq sa duhen për ngarkesën dhe trashësinë që kalon të njëjtat kontrolle si radieri mbi
  pilota. Momenti i tërmetit te kafazi del vetëm nga analiza: programi e thotë, dhe te Rezultatet kontrollohet çdo pilotë.
- **Pilota nën radier**: numri del nga forca, jo nga sa pilota nxë radieri. Me **Vetë** pilotat vihen aty ku zbret ngarkesa – dy nën çdo kolonë, në vijë nën muret, rreth kafazit – dhe
  shtohen vetëm te grupi ku pilota më e ngarkuar do ta kalonte aftësinë e raportit gjeoteknik. **Nën kolona** dhe **Rrjetë** e detyrojnë njërën formë; largësia me numër jep rrjetën me atë
  hap. Para vendosjes shihet "Pilota më e ngarkuar N ≤ aftësia". Kur radieri i ka disa pilota, propozohen vetëm ato që mungojnë. Largësitë nga akset dalin shumëfish të 5 cm, që të piketohen.
- **Mure ende pa themel**: sa mure ose kafaze nuk kanë ende asgjë poshtë, dhe cili model i mban.
- Emrat e kokave dhe të themeleve në plan janë ata të fletëve K-TH; ndarja në tipa varet edhe nga forcat, prandaj numri mund të ndryshojë pas analizës.

Claude: `size {ids, b, l, h}` për përmasat. Kodi: `Edit/Plan/FoundPads.cs`, `FoundPiles.cs`, `FoundRaftPiles.cs`, `PlanEditorFound.cs`. Provat: `FoundDrawTests`, `FoundModelTests`.

## 8b. Shkrimi dhe shënimi

Shiriti → grupi **Shkruaj**: **Shkrim** (shkrim i lirë kudo në plan) dhe **Shënim** (shkrim me shigjetë).

- **Shkrim**: klik te vendi, shkruaj, Enter. **Shënim**: klik elementin ose pikën ku tregon shigjeta, klik vendin e shkrimit, shkruaj, Enter.
  Shift+Enter hap rresht të ri, Esc anulon, klikimi jashtë kutisë e mbaron.
- Shigjeta ndalet te faqja e kolonës, murit ose traut; te soleta mbaron me pikë. Shënimi mbetet i lidhur: kur elementi lëviz, lëviz edhe ai.
  Kur elementi fshihet, shënimi mbetet ku ishte.
- Më pas: klik e zgjedh; zvarrit e lëviz; rrethi mbi të ose R e rrotullon; katrori blu te maja e çon shigjetën te një element tjetër; klik i dyfishtë
  ndryshon tekstin; Ctrl+C bën kopje; Del e fshin. Te paneli: lartësia (2, 2.5, 3.5, 5 mm në letër), këndi, korniza, "del në çdo kat".
- **Etiketat e programit** (kolona, mur, tra) nuk shkëputen: e larguar merr vijë deri te elementi, edhe gjatë zvarritjes, dhe e ndjek kur ai lëviz.
- Çdo veprim është një Ctrl+Z; ruhen në `.vaeku` dhe dalin njësoj në fletën K-SP, DWG, DXF dhe PDF.
- Claude: hapat `add_text` (text, x, y; id = te elementi ose to = te pika; size, angle, frame, all) dhe `delete_text` (id).

Kodi: `Drawing/PlanTexts.cs`, `Edit/Plan/PlanEditorText.cs`, `Vk.Ui/PlanCanvasText.cs`, `PlanPanelsText.cs`; akset: `Drawing/AxisEnds.cs`,
`Vk.Ui/PlanCanvasAxes.cs`. Testet: `PlanTextsTests`, `AxisEndsTests`, `PlanNotesTests`. Prova në Windows: pjesët `rampa` dhe `shkrimi`.

## 8c. Fleta K-SP: shkalla, prerja, kuotat e mia

Butoni **Fleta** sipër planit hap fletën ku del kati, dhe ajo punohet njësoj si plani: etiketat, kuotat dhe shkrimet kapen e lëvizin aty.

- **Vlen për**: *të gjitha planet* (e njëjta fletë për çdo kat, që katet të bien njëri mbi tjetrin) ose *vetëm këtë* (kati merr fletën e vet).
- **Shkalla**: Auto (1:100), 1:50, 1:75, 1:100, 1:150, 1:200 ose me dorë 1:20 … 1:500. **Formati**: Auto (më i vogli që e nxë) ose A3 … A0.
  Kur plani nuk nxë në formatin e zgjedhur, del paralajmërim dhe fleta mbetet siç u kërkua.
- **Prit pamjen…**: zvarrit anët e kutisë, ose vizato një të re; Enter e vendos, Esc e anulon. Plani, soletat dhe kuotat priten te vija; akset
  marrin rrathë dhe largësi të reja rreth pjesës që duket. **Gjithë plani** e kthen.
- Doreza te cepi i planit e lëviz planin në letër; legjenda dhe çelësi i kuotave zvarriten vetë. Mund të fiken, dhe planet mund të dalin një për fletë.
- **Kuotë** (shiriti → Shkruaj, ose *+ Kuotë* te fleta; vlen edhe te Plani): kliko elementin dhe vendin. Kuota është gjithmonë paralele me elementin
  e parë: anash del gjatësia, te koka gjerësia, Tab e kthen. Elemente ose akse të tjera e zgjatin. Trau mbi disa kolona del me dritat e çdo
  hapësire. *Mat*: Faqet, Qendrat, Gjithsej. Kur elementi lëviz ose ndryshon përmasa, kuota matet vetë përsëri.
- **Fshirja**: klik mbi një kuotë dhe Del fshin vetëm atë pjesë; Shift+Del fik gjithë rreshtin. Vlen për kuotat e programit dhe për të miat.
- Çdo veprim është një Ctrl+Z; ruhet në `.vaeku` dhe del njësoj në DWG, DXF dhe PDF. Pa zgjedhje me dorë fletët janë si më parë.
- Claude: hapat `add_dim`, `delete_dim` dhe `sheet` te `edit_plan`.

Kodi: `Drawing/PlanPages.cs`, `PlanLayout.cs`, `PlanCrop.cs`, `PlanDims.cs`, `Edit/Plan/PlanPaper.cs`, `PlanEditorDims.cs`,
`Vk.Ui/PlanCanvasSheet.cs`, `PlanPanelsSheet.cs`. Testet: `PlanPagesTests`, `PlanDimsTests`.

## 8d. Optimizo fletët: të gjitha në A3, A2 ose A1

Butoni **Optimizo fletët** është te fleta e çdo elementi, te fleta e planit dhe në faqen e parë. Zgjidh formatin, dhe fletët rregullohen vetë.

- **Auto** është si i vendos programi (formati më i vogël që e nxë çdo fletë). **A3 / A2 / A1**: fletët e vogla bashkohen, të mëdhatë ndahen ose
  marrin një shkallë më të vogël. Drejtimi mbetet sipas rregullit: planet, soletat dhe trarët horizontalisht, elementet vertikale vertikalisht.
- **Vlen për**: vetëm ky lloj (muret, trarët, planet …) ose *të gjitha llojet*.
- **Shiko si dalin** numëron fletët për çdo format dhe sa janë të mbushura, pa ndryshuar asgjë; *Ndale* e ndërpret. **Optimizo** e vendos.
- **Radha**: pamja e elementit hap fletën e parë, vendndodhja rri poshtë djathtas, tabelat e gjata priten me kokën e tyre dhe titulli shkruan (1/2), (2/2).
  Kur dy elemente bien në një fletë, çdo prerje mban edhe emrin e elementit ("PRERJA 6-6 – K10").
- **Asgjë nuk humbet**: kur një pamje, prerje ose detaj nuk do të dilte, ai rregullim nuk merret. Hekuri nuk ndryshon.
- **Fletët me dorë** mbeten si janë: elementi me format ose shkallë të zgjedhur, ose me blloqe të lëvizura te Auto. Zhvendosjet mbahen veç për çdo
  format: ajo që lëviz në A3 vlen për A3, dhe kthehet kur kthehet A3.
- Fleta që nuk nxë as me shkallën më të vogël shënohet **nuk nxë** dhe mbetet në formatin që i duhet.
- Skedarët e eksportit marrin emrin e objektit dhe llojet e fletëve, p.sh. `Vila_A_K-SP_K-KP_20261230.dwg`; pa emër objekti, emrin e skedarit `.vaeku`.
- Eksporti (DWG, DXF, PDF), Design → AutoCAD dhe dritaret marrin të njëjtat fletë. Zgjedhja ruhet në `.vaeku`; te planet Ctrl+Z e kthen.
- Claude: argumenti `fit` te mjeti i fletëve (A3, A2, A1, A0 ose Auto).

Kodi: `Drawing/SheetFit.cs` (bashkimi, ndarja, emrat), `SheetOptions.Fit`, `Sheet.EditKey`, `Vk.Ui/SheetFitPanel.cs`, `SheetFitWindow.cs`,
`ComponentWindowFit.cs`, `PlanPanelsSheet.cs` (`FitCard`). Testet: `SheetFitTests`. Prova në Windows: pjesët `muret` dhe `plani3`.

- **Formati me dorë që nuk e nxë më përmbajtjen**: fleta e thotë me shkrim të kuq dhe butoni **Auto për T1: fleta më e vogël që e nxë** e kthen te Auto me një klikim.

## 8d-1. Dritaret gjatë punës

- **Skedat** (Plani, Kolonat, Trarët …) ruajnë vendin dhe madhësinë e dritares. Sa ngarkohet elementi i ri, lista dhe paneli i vjetër nuk mbeten: del "Duke ngarkuar…".
- **Projekt i ri**: skeda ndizet sapo vizatohet elementi i parë i atij lloji. Klikimi e ruan planin dhe hap dritaren përpara tij.
- **Soletë** dhe **Traveta** nisin me "Fusha" (një klikim) kur kati ka fusha të mbyllura pa soletë, përndryshe me "Polilinjë". Mënyra që zgjidhet me dorë mbahet.
- **Gjatë lëvizjes** në plan dalin vetëm mesazhet që duan veprim (p.sh. "T3-1 · nuk mbështetet më te K2"); të tjerat lexohen te paneli.
- **Vlen për**: "gjithë kolona (n kate)" numëron katet e vërteta, edhe kur kolona është një copë e vetme në model.
- **Projektet e fundit** me të njëjtin emër tregojnë edhe dosjen.

## 8e. Një element nga fletë tjetër

Kur një fletë ka vend bosh (p.sh. një tra i vogël vetëm), një element tjetër sillet aty. Te **Fleta** e çdo elementi, mbi listën majtas, kalo nga
*Elementet* te **Fletët**: çdo fletë me pamjen e vogël, formatin, elementet dhe sa është e mbushur (nën 40 % del me portokalli).

- **Sill**: hap fletën që ka vend, pastaj tërhiq mbi të një element nga lista, shtyp *Sille këtu*, ose Ctrl+C te njëra fletë dhe Ctrl+V te tjetra.
- **Prova**: fleta duket menjëherë siç do të dalë, me elementin e ri në kornizë blu, dhe shkruhet nëse nxë, nëse rritet formati dhe sa fletë dalin.
  *Zhvendose* (Enter) e heq nga fleta e vjetër, *Bëj kopje* e lë edhe atje, *Anulo* (Esc) nuk ndryshon gjë.
- **Radhitja**: pamjet majtas, prerjet në mes, tabelat djathtas, vendndodhja në cep. Prerjet me të njëjtin numër marrin emrin e elementit. Fleta
  rritet vetëm kur nuk ka vend; me *Optimizo fletët* mbahet formati i zgjedhur.
- **Kthimi**: Ctrl+Z, ose ✕ te emri i elementit nën fletë. Fletët rinumërohen vetë.
- Hekuri nuk ndryshon: kopja është vetëm vizatim dhe te sasitë numërohet një herë.
- Sillen vetëm elemente të të njëjtit lloj fletësh (tra te trarët, mur te muret dhe kafazi). Planet, piketimi, gërmimi dhe hekuri kanë faqen e vet.
- Claude: te mjeti i fletëve `mark` është fleta (T14 ose K-B-10), `bring` çfarë sillet, `copy` për kopje, `send_back` për kthim.

Kodi: `Drawing/SheetGroups.cs` (zgjedhja, ruhet në `.vaeku`), `SheetPlace.cs` (lista dhe prova), `SheetFit.Bind` dhe `Columns` (vendosja),
`Vk.Ui/SheetListPane.cs`, `ComponentWindowSheets.cs`. Testet: `SheetPlaceTests`. Prova në Windows: pjesa `dritaret`.

## 8f. Prerjet e objektit 1-1

Pamja **Prerjet** e dritares Plani: majtas plani me vijën, djathtas prerja e gjallë në fletë. Vija vihet në plan, dhe nga e njëjta vijë dalin sa
fletë të duash: gjithë objekti ose vetëm një kat, pa armim ose me armim.

- **Vija**: *Prerja* me dy klikime, *Me thyerje* me disa pika (Enter e mbaron), ose *Përgjatë objektit* / *Tërthor*, ku vendin e zgjedh programi
  (kërkon shkallën ose ashensorin dhe shmang prerjen brenda një trau). Tab kthen shikimin. Vija, skajet dhe thellësia që shihet pas vijës zvarriten
  ose shkruhen në cm; prerja djathtas ndjek mausin.
- **Katet**: kutitë majtas zgjedhin cilat kate dalin; klik mbi emrin lë vetëm atë kat. Klik i dyfishtë mbi një kat te prerja bën fletë të re të
  atij kati me armim. *+ 1-1 me armim* bën fletën tjetër nga e njëjta vijë.
- **Çfarë del**: kuotat e niveleve, akset, lartësitë e kateve, hapësirat, përmasat e elementeve, etiketat, toka, çfarë duket pas vijës, vendi i
  prerjes. Secila ndizet ose fiket te paneli.
- **Hekuri** është ai i vërteti i projektit: shufrat që pret vija dalin si pika, ato përgjatë saj si vija, stafat te vendi i tyre. Çdo pozicion ka
  numër te prerja dhe rresht te tabela. Soletat, trarët, kolonat, muret dhe themeli ndizen veç e veç. Pas një ndryshimi në plan prerja del për pak
  çaste pa armim, deri sa elementi të armohet përsëri.
- **Detajet**: programi zmadhon nyjat kryesore aq sa ka vend; me *Detaj* vizatohet kutia mbi prerje dhe del nyja 1:10, 1:20 ose 1:25.
- **Fleta** (K-PO-01, 02 …): shkalla dhe formati dalin vetë, i tërë objekti zakonisht 1:100 dhe një kat 1:50, ose zgjidhen me dorë. Prerja, detajet,
  tabela dhe vendndodhja zvarriten mbi fletë; Del i heq. *Optimizo fletët* vlen edhe këtu.
- Eksporti: *Nxirr fletën…* për fletën e hapur, *Eksporto* për të gjitha; në AutoCAD `VKPRERJE`. Ctrl+Z kthen çdo hap, dhe prerjet ruhen në `.vaeku`.
- Claude: te `edit_plan` hapi `section` (vija me pika ose `along`, `levels`, `bars`, `look`, `depth`, `details`, `sheet: "new"`) dhe `delete_section`.

Kufijtë: shkallët, travetat dhe themelet dalin te tabela pa gjatësi shufre (gjatësitë janë te fletët e tyre); në fletën e prerjes nuk shtohen ende kuota
ose shkrime me dorë; shenja 1-1 duket te plani në ekran, jo te fletët K-SP.

Kodi: `Drawing/ObjectCut.cs` (vija dhe fletët, ruhen me shënimet e planit), `CutModel.cs` (betoni i prerë), `CutBars.cs` (hekuri), `CutView.cs`,
`CutSheet.cs`, `Edit/Plan/PlanEditorCut.cs`, `PlanScriptCut.cs`, `Vk.Ui/PlanCanvasCut.cs`, `PlanPanelsCut.cs`. Testet: `ObjectCutTests`. Prova në
Windows: pjesa `plani3`.

## 8g. Detajet konstruktive (fletët K-D)

Skeda **Detajet**: majtas biblioteka me 82 detaje (trarë, kolona, mure, soleta, themele, pilota, gërmim, shkallë, hidroizolim dhe fuga, pishinë dhe
rampë, të përgjithshme), në mes fleta, djathtas paneli. E njëjta bibliotekë hapet edhe te *Fleta* e çdo elementi, me butonin *Detajet* mbi listën.

- **Vendosja**: detaji zvarritet mbi fletë. Hija tregon ku ulet, ngjitet te të tjerët, dhe thotë kur bie mbi diçka; atëherë programi i gjen vend
  vetë. Shift e lë pikërisht aty ku është mausi. Klik i dyfishtë e vë te vendi i parë bosh.
- **Përmasat** merren nga projekti: *Merri nga* zgjedh kolonën, traun, murin, soletën ose themelin (vetë: ai i fletës, përndryshe më i shpeshti).
  Kur elementi ndryshon, ndryshon edhe detaji. Çdo fushë shkruhet edhe me dorë; ↺ e kthen te vlera e projektit.
- **Në fletë**: shkalla (*Auto* ose me dorë), titulli, me ose pa kuota dhe shkrime. Te fletët e elementeve detajet numërohen D1, D2 …; te K-D 1, 2 ….
- **Gërmimi**: kur projekti ka gropë, fleta me detajet e mbrojtjes del vetë pas prerjeve K-GR (kapitulli 10) dhe hapet edhe këtu.
- **Fletë gati**: gërmimi, themelet, hidroizolimi, fugat, nyjet, muret, soletat, shkallët, të përgjithshmet. Një klik bën fletën me detajet që i
  duhen projektit. Formati del vetë (A3 → A1) ose zgjidhet me dorë; kur nuk nxënë, vazhdojnë te fleta tjetër.
- **Kur fleta e elementit është plot**, detaji del një shkallë më i vogël; kur nuk nxë as ashtu, programi e thotë dhe *Zhvendose te një fletë K-D* e
  çon te fletët e detajeve.
- **Detajet e mia**: zgjidh një ose disa blloqe te një fletë → *+ Ruaj një detaj timin*. Ruhet te kompjuteri (`%APPDATA%\VAEKU\detajet`) dhe del te
  *Të miat* në çdo projekt; projekti që e përdor mban edhe një kopje brenda `.vaeku`.
- Eksporti: *Eksporto në CAD / PDF…* për fletët K-D, ose bashkë me gjithë projektin; në AutoCAD `VKDETAJE`. Ctrl+Z kthen çdo hap.
- Claude: mjeti `details` (kërkon, tregon fushat, vendos te një fletë e re, te K-B-03 ose te fleta e T3, ndryshon dhe heq).

Kufijtë: te planet K-SP detajet vendosen vetëm me Claude, jo ende me maus (te K-KP dhe K-GR po); fleta e një elementi nuk zmadhohet vetë për një detaj.
Përmasat që projekti nuk i ka (shtresat, membranat, zhavorri, fugat, largësitë e ankorave) janë vlera praktike të zakonshme: kontrollohen për çdo objekt.

Kodi: `Details/DetailModel.cs`, `DetailPen.cs`, `Details*.cs` (vizatimet), `DetailSources.cs` (përmasat nga projekti), `DetailSheet.cs`, `DetailDrop.cs`,
`DetailScript.cs`, `Drawing/SheetDetails.cs`; `Vk.Ui/DetailsWindow.cs`, `DetailLibraryPane.cs`, `DetailPanel.cs`, `ComponentWindowDetails.cs`. Testet:
`DetailTests`. Prova në Windows: pjesa `eksporti`.

## 9. Lidhjet analitike

Vizatimi mbetet fizik: trau ose muri rri ku u vizatua (te mesi, te faqja ose te cepi i kolonës). Modeli analitik del vetë prej tij, për çdo kat.

| Rasti | Ku lidhet |
|---|---|
| Kolona | nyja është në mes të seksionit |
| Tra ose mur deri 5 cm nga nyja | aksi çohet te nyja, pa lidhje të ngurtë |
| Tra ose mur te faqja, te cepi | lidhje e ngurtë nga mesi i kolonës te aksi i elementit, sa zhvendosja |
| Trau mbi kolonë të ndërmjetme | nyje edhe aty; trau mbetet një element |
| Tra që mbaron te muri | aksi i murit, ku e pret trau; në vazhdim të murit: skaji i tij |
| Tra dytësor | aksi i traut që e mban |
| Dy mure | kryqëzimi i akseve |
| Kolonë më e vogël mbi një më të madhe | lidhje e ngurtë mes dy mesve |
| Kolonë mbi tra, mbi mur, mbi soletë | aksi i traut ose i murit; soleta në atë pikë |
| Skaj konsoli | skaj i lirë |
| Skaj që nuk takon asgjë | **nuk lidhet**, me të kuqe |

- Shtresa **Lidhjet analitike** (te SHTRESAT, në fillim e fikur) zbeh planin dhe tregon aksin analitik (blu), lidhjen e ngurtë me zhvendosjen në cm
  (jeshile) dhe nyjet (të kuqe). Kur vizatohet ose lëviz një tra ose mur, lidhja e re duket para klikimit.
- Karta **Lidhja analitike** e elementit të zgjedhur: ex, ey dhe lloji për çdo element që takon. Te kolona ex ndjek anën b, ey anën h.
- Trau me aksin mbi bc/4 nga aksi i kolonës (EC8 5.4.1.2.1) del me të kuqe; pa zgjedhje, paneli i rendit të gjitha dhe klikimi shkon te trau.
- 5 cm është rregulli **RG-08** (Rregullat → Materialet dhe klasa).

### Pikat dhe vijat me dorë (hapi 4 → Plani)

Te hapi **4 Lidhjet analitike**, pamja **Plani**, pikat dhe vijat analitike kapen me maus. Lëviz vetëm modeli që shkon te MIDAS; kolonat, trarët dhe muret
mbeten ku u vizatuan, në plan dhe në fletë.

- **Pika e kolonës** zvarritet brenda seksionit të saj. Ngjitet te qendra, te akset e trarëve dhe mureve që vijnë, te kryqëzimi i tyre, te cepat dhe mesi i
  faqeve. E merr gjithë kolona, nga themeli te taraca.
- **Skaji i traut ose i murit** zgjatet ose shkurtohet, deri 2 m jashtë trupit. Ngjitet te nyja e kolonës, te akset e tjera dhe te vendi automatik.
- **Vija e tërë** (pika në mes) lëviz anash brenda trashësisë. Muret që qëndrojnë mbi njëri-tjetrin, edhe muri i bazamentit që i mban, kanë një vijë
  të vetme: lëvizin bashkë, sa lejon më i holli.
- Gjatë zvarritjes duket modeli i ri dhe sa lidhje të ngurta mbeten ("32 → 30"). Shigjetat lëvizin 1 cm, me Shift 10 cm; **Delete** e kthen pikën te vendi
  automatik; Esc e lë; Ctrl+Z e zbrapset me një hap. Karta **Pikat analitike** merr numrat në cm.
- **Vendosi vetë** çon pikat ku takohen akset, për gjithë projektin; **Kthe të gjitha te automatiku** i heq. Propozimi i zëvendëson edhe pikat me dorë.

**Çfarë ndryshon në llogari.** Vendi automatik (nyja në mes të kolonës dhe lidhja e ngurtë te aksi i traut) e mban momentin V·e nga ekscentriciteti. Kur nyja
çohet te aksi i traut, ai moment nuk hyn më te kolona: modeli del më i thjeshtë, por jo më i saktë. Prandaj **Vendosi vetë** nuk e largon nyjen më shumë se
një të katërtën e seksionit (kufiri bc/4 është zgjedhje e VAEKU-t, sipas frymës së EC8 5.4.1.2.1), dhe kontrolli i ekscentricitetit mbetet mbi strukturën e
vërtetë. Kopjet dhe pjesët e një trau të prerë marrin vendin automatik; vija e murit me hark nuk lëviz me dorë.

Lidhjet e gjithë ndërtesës dhe dërgimi: hapat 4 dhe 5 më sipër.

Claude: `list_elements` me `kind: plan` jep përmbledhjen e katit dhe çdo lidhje që nuk është direkte.

Kodi: `Analysis/Analytic.cs`, `Analysis/NodeMoves.cs`, `Edit/Plan/PlanEditorLinks.cs`, `Edit/Plan/PlanEditorNodes.cs`, `Vk.Ui/PlanPanelsLinks.cs`,
`Vk.Ui/PlanPanelsNodes.cs`, `Vk.Ui/PlanCanvasNodes.cs`.

## 9a. Qendra e masës dhe e ngurtësisë gjatë punës

Struktura rregullohet para se të shkojë te MIDAS: plani tregon gjatë gjithë kohës ku është **CM** (qendra e masës, rreth blu i ndarë në katër) dhe
**CR** (qendra e ngurtësisë, romb i kuq) i katit që mbajnë kolonat dhe muret e këtij plani.

- **Ndërsa vizaton ose lëviz** një mur, kolonë, tra a soletë, dy pikat lëvizin para klikimit; vendi i vjetër mbetet i zbehtë me shigjetë, dhe kutia shkruan
  "ishte …". Pas klikimit ose Ctrl+Z numrat vlejnë për modelin e ri.
- **Fusha me vija** rreth CR është ±0.30·r: sa kohë CM është brenda saj, ekscentriciteti pranohet. Jashtë saj gjithçka del me të kuqe.
- **Kutia** poshtë majtas: ex dhe ey në cm me kufirin, rrezja e përdredhjes r kundrejt ls, drifti më i madh i katit, T1 dhe a është lëkundje apo
  përdredhje. Klikimi kalon te plani poshtë kutisë; kutia zbehet kur mausi është aty.
- **Karta "Qendrat e kateve"** djathtas (kur s'është zgjedhur gjë): gjithë katet; klikimi mbi një kat hap planin që e mban.
- Shtresa **Qendrat CM · CR** te SHTRESAT i ndez dhe i fik (mbahet mend). Në fletë dhe në eksport nuk dalin.

| Kontrolli | Kufiri | Burimi |
|---|---|---|
| ex, ey | ≤ 0.30·rx, 0.30·ry | EC8 4.2.3.2(6) |
| r | ≥ ls (rrezja e inercisë së masës) | EC8 4.2.3.2(6): ndryshe ndërtesa përdridhet lehtë, q ulet (5.2.2.1) |
| Drifti dr·ν / h | ≤ 0.50 % (rregulli **RG-10**) | EC8 4.4.3.2, ν = 0.5; te kolona ose muri që lëviz më shumë |
| T1 | lëkundje në X ose Y | përdredhja si formë e parë del me të kuqe |

**Si llogaritet** (`Analysis/Centers.cs`): kolonat, muret dhe trarët, bashkë me një rrip solete, bëhen kornizë hapësinore me ngurtësi 0.5·E·I; çdo kat
lëviz si pllakë e ngurtë (ux, uy, θ). CR është pika ku një forcë në atë kat nuk e përdredh. Masa është G + ψ2·Q nga ngarkesat e hapit 3 (ose vlerat e
rregullave kur s'janë vënë). Format e lëkundjes dhe spektri i projektit japin driftin (CQC), si te kombinimet e analizës: 100 % e një drejtimi, 30 % e
tjetrit dhe përdredhja rastësore me 5 % të brinjës (EC8 4.3.3.3.3, 4.3.3.5.1).

Pikat analitike të zhvendosura me dorë ose me **Vendosi vetë** (kapitulli 9) nuk i ndryshojnë CM dhe CR, sepse struktura rri ku ishte; vetëm skaji i zgjatur
ose i shkurtuar mbi 5 cm hyn në llogari.

**Është vlerësim**: baza merret e ngulur, katet të ngurta, shkallët dhe rampat nuk mbajnë. Kundrejt një modeli me elemente të fundme të demove CR del
mesatarisht 1 – 3 % të brinjës së ndërtesës larg (ndonjë kat deri 6 %) dhe tri periodat e para brenda rreth 12 %. Drifti më i madh i ndërtesës del
brenda rreth 10 – 20 % të atij të analizës; te themelet e veçuara dhe kokat analiza jep më shumë, sepse atje baza lëviz pak. Te ndërtesa me krah të gjatë CR del 9 %
larg (deri 16 %), sepse atje soleta përkulet në planin e vet. Numrat e projektit vijnë nga analiza (hapat 5 dhe 6).

Kodi: `Analysis/Centers.cs`, `Vk.Ui/PlanPanelsCenters.cs`, `Vk.Ui/PlanCanvasCenters.cs`; modeli me elementin nën maus është `PlanEditor.Trial`.

## 10. Gërmimi dhe mbrojtja e gropës

Butoni **Gërmim** te Plani i strukturave. Gropa duket te nëntokat dhe te kati i tokës, nën planin; modeli i strukturës nuk ndryshon.

- **Kontura**: rreth radierit (ose themeleve) me vendin e punës 120 cm, drejtkëndësh, ose polilinjë. Vija mund të jetë faqja e gropës ose kontura e themelit.
- **Me maus**: kulmet, anët dhe mesi janë doreza; gjatësia shkruhet në cm. Klik te një anë e zgjedh vetëm atë, Shift ose Ctrl zgjedh disa.
- **Çdo anë ka mbrojtjen e vet**, me fqinjin dhe rrugën e saj. Kutitë thonë pse mënyra shkon ose jo me vendin (uji, fqinji, thellësia).
- **Programi i zgjedh përmasat** më të vogla që kalojnë çdo kontroll dhe i ndryshon me gropën. Një numër me dorë i mban siç janë; "Le t’i zgjedhë programi" i liron.

| Mënyra | Kur |
|---|---|
| Shpat i lirë, me berma | ka vend, pa ujë |
| Berlinez (profile HEB dhe dërrasa) | pa ujë, larg fqinjit |
| **Pilota të kafshuara**: 1 pa armim, 1 me armim (ose 2 pa) | kudo, edhe me ujë dhe te fqinji |
| Pilota tangjente, me hapësirë, në dy rreshta | pa ujë |
| Diafragmë | gropë e thellë, ujë |
| Palankola | ujë, dhe i butë, larg fqinjit |
| Gozhdim toke | pa ujë, dhe që qëndron vetë |
| Mikropilota | vend i ngushtë për makineri |
| Jet grouting | dhe i butë, ujë |
| Me parcela 1-3-2-4 | nën themelin e fqinjit, deri 4 m |

Muri mbahet si konsol, me ankera, me puntela ose nga soletat (top-down).

**Llogaritja** (EC7, mënyra 1, për çdo anë):

- Kombinimi 1: veprimet × 1.35. Kombinimi 2: tan φ′ dhe c′ / 1.25, ngarkesat e ndryshueshme × 1.3.
- Gërmohet 10 % më poshtë, deri 50 cm (9.3.2.2). Fërkimi mur–dhe 2/3 φ.
- Ngulitja me ekuilibër kufi. Momenti, prerja dhe zhvendosja me faza gërmimi, dheu si susta mes shtytjes aktive dhe pasive.
- Zhvendosja: deri 2 cm te fqinji më afër se dy thellësi; përndryshe H/200, nga 2.5 deri 5 cm.
- Pilotat e kafshuara: hapi deri 0.85 e diametrit, dhe kafshimi mbetet edhe në fund me gabim shpimi 0.5 %.
- Hekuri i pilotës: të paktën 6 shufra, 8 deri 20 cm mes tyre (EC2 9.8.5), spirale; 50 cm brenda traut të kokës.
- Ankerat: kavo 0.6″, trupi deri 12 m, koka e lirë të paktën 5 m. Me ujë kontrollohet ngritja e fundit.

**Fletët K-GR**: plani i gërmimit me tabelat (anët, dheu, vëllimet, renditja e shpimit) dhe një prerje për çdo lloj ane, me dheun, detajin në plan,
diagramet, fazat, kontrollet dhe hekurin, dhe në fund **detajet e mbrojtjes**. Në AutoCAD me `VKGERMIM`. Rregullat: **RL-10** dhe **RL-11**.

**Detajet e mbrojtjes** dalin vetë, vetëm ato që i duhen gropës, me përmasat e llogaritura (pilota, trau kurorë, pjerrësia dhe fijet e ankorës, tubi i puntelës, këndi i shpatit).
Kur ndryshon mbrojtja, ndryshojnë edhe detajet; ai që ka marrë një përmasë, shkallë ose vend me dorë mbetet siç u la.

| Mbrojtja | Detajet |
|---|---|
| Pilota, diafragmë, mikropilota | trau kurorë, muri i bazamentit ngjitur, lidhja e pllakës; me ankera ose puntela edhe koka e tyre; pilotat me hapësirë edhe betoni i spërkatur mes tyre |
| Berlinez, palankola | koka e ankorës |
| Gozhdim toke | koka e gozhdës dhe betoni i spërkatur |
| Shpat, me berma | prerja e shpatit |
| Çdo gropë | drenazhi me pusin, shtresat nën pllakën e themelit |

### Fletët e bazës

Te plani, skeda **Fleta**, nën katet: **FLETAT E BAZËS** – piketimi (K-KP, vetëm për kuotën e themelit), plani i gërmimit, prerjet dhe detajet. Një klik i hap.

- Tabelat, plani, prerjet dhe detajet tërhiqen me maus; Delete i heq, Ctrl+Z e kthen, "Blloqet në vendet e programit" i rikthen të gjitha.
- "+ Detaj nga biblioteka…" hap bibliotekën majtas: detaji zvarritet mbi fletë si te fletët e elementeve (kapitulli 8g).
- Te fleta zgjidhet vetëm paraqitja; mbrojtja ndryshohet te plani ("Ndrysho mbrojtjen e gropës te plani").

**Kujdes, vlera për t’u konfirmuar nga projektuesi:** dheu i listës (γ, φ′, c′, Eoed) dhe lidhja e ankerave janë vlera të zakonshme për fazën e parë, jo
raport gjeologjik; "Vlerat e raportit gjeologjik…" i zëvendëson. Tabelat e palankolave dhe të tubave, formula e sustës së dheut dhe kufiri 4 m i parcelave
janë marrë nga praktika, jo nga teksti i një standardi. Qëndrueshmëria e përgjithshme (rrëshqitja e thellë) dhe tërmeti nuk llogariten.

Ende jo: gropa në 3D dhe IFC; kur radieri ndryshon, gropa nuk ndjek vetë (butoni "Sipas radierit").

Claude: `edit_plan` me `dig {id, points, by_base, space, depth, water, soil, sides}` dhe `delete_dig {id}`; `list_elements kind: plan` jep çdo anë me kontrollet.

Kodi: `Rules/DigModel.cs`, `Rules/DigDesign.cs`, `Rules/DigWall.cs`, `Drawing/DigSheet.cs`, `Edit/Plan/PlanEditorDig.cs`, `Details/DetailsDigs.cs`, `Vk.Ui/PlanPanelsDig.cs`, `Vk.Ui/PlanPanelsBase.cs`.

### Prova me MIDAS Gen NX të vërtetë (25.12.2026)

Modeli `kornize` i mjetit `prova/midas`: dy kate, 6 × 5 m, kolona 40x40, trarë 30x50, soletë 20 cm; 290 nyje, 336 elemente, 8 raste, 30 kombinime.
U dërgua te një dokument bosh, u ruajt dhe u analizua nga programi; forcat u kthyen te 16 elementet. Dërgimi me analizë zgjati 33 s.

| Çfarë | MIDAS | Programi / llogaritësi i pavarur |
|---|---|---|
| Pesha vetjake G1 | 518.40 kN | 518.40 kN |
| G2 / Q / bora | 180.00 / 120.00 / 24.00 kN | 180.00 / 120.00 / 24.00 kN |
| Era X / Y | 16.25 / 19.26 kN | 16.25 / 19.26 kN |
| T1 / T2 / T3 | 0.3463 / 0.3355 / 0.2199 s | 0.346 / 0.335 / 0.219 s |
| N, My, Mz (norma e të gjitha shufrave, G dhe Q) | | ndryshim deri 0.3 % |
| My nga tërmeti EX, Mz nga EY | | ndryshim 0.2 % dhe 0.0 % |
| Prerja Vz e trarëve | | ndryshim 1.6–2.8 % nga G dhe Q, deri 7 % nga përdredhja e rastit |

Llogaritësi i pavarur është një program tjetër me elemente të fundme që lexon të njëjtat tabela; arsyeja e mundshme e ndryshimit te Vz janë pllakat,
që te ai llogariten si të holla (nuk është vërtetuar). Forcat shumë të vogla (deri 5 kN: N nga përdredhja e rastit, Vy anësore nga EX) ndryshojnë deri 23 %. Prova gjeti dy gabime, të ndrequra: tabela e kateve `STOR` kërkon të gjitha fushat, dhe rasti `G1(ST)` kthehet si `G1`.

Pas çdo marrjeje të forcave programi krahason vetë reaksionet e MIDAS-it me ngarkesën që dërgoi (hapi 6, "Reaksionet").

**Ndërtesat e mëdha** (të njëjtit shembuj që përdor edhe programi), secila në një dokument të ri bosh:

| Modeli | Nyje / elemente | Dërgimi me analizë | Reaksionet e 8 rasteve | T1 MIDAS / llogaritësi | Ndryshimi i N, My, Mz nga G1 (norma) |
|---|---|---|---|---|---|
| Mure dhe kafaz (`mure`) | 14 837 / 14 984 | 151 s | të barabarta | 1.184 / 1.160 s | 0.1 %, 10 %, 8 % |
| Pilota me koka (`pilota`) | 12 446 / 11 824 | 132 s | të barabarta | 2.314 / 2.200 s | 0.3 %, 7 %, 8 % |
| Radier mbi tokë (`radier`) | 31 244 / 30 345 | 395 s | të barabarta | 2.769 / 2.670 s | 0.2 %, 7 %, 7 % |
| Themele të veçuara, trarë lidhës (`themele`) | 5 842 / 5 639 | 76 s | të barabarta | 1.078 / 1.040 s | 0.4 %, 0.1 %, 3.5 % |

"Të barabarta" = ndryshim nën 0.02 kN. Momentet e kolonave ndryshojnë më shumë aty ku një soletë pa trarë mbështetet direkt mbi kolonë (deri 14 % te kolonat e
skajit): ngurtësia e soletës në një pikë varet nga madhësia e rrjetës, sot 50 cm. Prej saj vjen edhe ndryshimi i periodave 3–5 % dhe i forcave të tërmetit deri 10 %.

Çfarë ndreqi kjo provë:

- **Ngarkesat zero.** MIDAS refuzon një forcë me vlerë zero (përdredhja e rastit te nyja në qendër të një godine simetrike): nuk dërgohen më.
- **Masa vetëm sipas X dhe Y** (`STYP`, "Convert to X, Y"). Me masë vertikale shumica e formave ishin lëkundje të soletave dhe masa modale mbetej nën 90 % (EC8 4.3.3.3.1(3)).
  Te MIDAS-i i vërtetë `mure` shkoi nga 75 në 96 %. Sipas llogaritësit të pavarur `pilota` shkon nga 86 në 93 % dhe `radier` nga 92 në 99.8 %.
- **Përdredhja e rastit me periodën e vërtetë.** TX dhe TY dërgohen me periodën e përafërt 0.05·H^0.75, sepse para analizës e vërteta nuk dihet. Kur forcat kthehen, programi i
  shumëzon me Sd(T1 e MIDAS-it) / Sd(T e përafërt); te `pilota` faktori është rreth 0.24. Faktorët shihen te hapi 6, "Përdredhja 5 %". Kombinimet brenda MIDAS-it mbeten me vlerën
  e parë, në anën e sigurisë te ndërtesat e buta. Me disa kulla në një projekt faktori mbetet 1.

Mjeti `prova/midas ri <dosja>` hap një dokument të ri vetëm kur te MIDAS është hapur modeli i asaj prove (krahasohen të gjitha nyjet), pasi e ruan atë. Vetë programi nuk hap dhe
nuk mbyll dokumente te MIDAS.

## 11. Raporti teknik (Word)

`Vk.Core/Report` nxjerr raportin teknik si `.docx` që redaktohet, nga i njëjti model, kontroll dhe analizë si fletët. Asnjë numër nuk shkruhet me dorë.

| Kapitulli | Çfarë merr vetë |
|---|---|
| 1–4 | objekti, katet, normat, materialet, shtresa mbrojtëse, toka |
| 5–7 | ngarkesat për çdo sipërfaqe dhe kat, spektri i projektimit, masa sizmike, rastet dhe kombinimet |
| 8 | modeli llogaritës, pesha e modelit kundrejt sasive, ngarkesat = reaksionet e MIDAS-it |
| 9–11 | qendra e masës dhe e ngurtësisë, format e lëkundjes, forca në bazë, zhvendosjet relative |
| 12–13 | për çdo grup elementesh një llogaritje e plotë (më i ngarkuari) dhe tabela përmbledhëse; themelet |
| 14–15 | sasitë, rezultati i kontrollit, elementet që nuk kalojnë dhe çfarë duhet |
| A–D | planet, kontrolli i të gjitha elementeve, diagramat e forcave, të dhënat hyrëse |

- Çfarë mungon thuhet me shirit të verdhë ("Për t'u plotësuar") dhe mblidhet te kapitulli 15: pa analizë, kapitujt 10, 11 dhe C mbeten bosh me shënim, nuk shpiken numra.
- Kapitulli 15 thotë "i plotëson" vetëm kur çdo kontroll u bë dhe mban: elementet, reaksionet, masa modale ≥ 90 %, zhvendosjet dhe q. Ajo që MIDAS nuk e dha quhet e pakontrolluar, jo
  në rregull; çdo arsye del me kapitullin e saj.
- Kapitulli 9 krahason q me sistemin (EC8 5.2.2.2, tab. 5.1): kur r < ls te një kat, q nuk kalon 2.0 në DCM (3.0 në DCH); te kornizat 3.0·αu/α1 (4.5·αu/α1); −20 % kur masat në
  lartësi nuk janë të rregullta. Muret e palidhura (3.0 në DCM) i konfirmon projektuesi.
- Të dhënat që i di vetëm projektuesi (përdorimi, ekspozimi, zjarri, studimi gjeologjik, uji, burimi i a_g, uljet) ruhen te `vk_raporti.json` në dosjen e projektit.
- Te programi: **Eksporto projektin → Raporti teknik (Word)…**. Majtas kapitujt, me shenjë cilët dalin dhe çfarë u mungon; djathtas të dhënat e projektuesit. Hapja e dritares nuk e bën projektin të paruajtur. Claude: `export_report`.
- Kur markat janë shumë (mbi 40), përmbledhja e kapitullit 12 mblidhet sipas seksionit dhe armimit; lista e plotë mbetet te Shtojca B.
- Mjeti i provës: `MidasProva raport <dosja>` → `Raporti.docx`. Përmbajtja merr numrat e faqeve kur Word-i pyet për përditësimin e fushave (Po).
- Mjeti i provës: `MidasProva seksionet <dosja>` → `seksionet.txt`: kolonat dhe trarët që nuk kalojnë, kontrolli që bie me vlerën dhe kufirin, seksioni më i vogël që kalon dhe,
  te trarët e sheshtë, sa duhet zgjeruar me të njëjtën lartësi. Seksioni provohet me armimin e plotë dhe kontrollin mbi pjesën e strukturës rreth tij, me forcat e gjithë ndërtesës.
  Soletat, radieri dhe shkallët dalin me trashësinë më të vogël që kalon (soleta dhe shkalla me hap 1 cm, travetat dhe radieri 5 cm); krahët e një shkalle me sheshpushimet
  marrin të njëjtën trashësi. Elementet e tjera që nuk kalojnë (themele, rampa) dhe ato pa armim shkruhen në fund, pa propozim. I njëjti propozim del te paneli
  **Kontrolli** i planit ("Trashësia që kalon"), te hapi **Rezultatet** dhe te "Zmadho të gjitha sipas analizës". Pjesa e provuar sheh gjithë ndërtesën rreth saj (N, efektet
  e rendit të dytë, muret nëntokë, trarët lidhës), ndaj prova e seksionit të tanishëm jep të njëjtin verdikt me kontrollin e projektit.
  `MidasProva seksionet <dosja> zbato 1,3,4g` i vë te modeli rreshtat e zgjedhur (g = më i gjerë); `7=18` ose `1=50x90` vë përmasën që jep inxhinieri, në cm. Kur seksionet ndryshojnë, modeli dërgohet dhe analizohet përsëri.
