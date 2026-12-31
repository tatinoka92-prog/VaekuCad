# Planet e strukturave (K-SP) dhe llojet e soletave

Planet e strukturave vizatohen si te Union Bank K-KP-07, me ngjyrat e tij, dhe sipas rregullave të Urimit. Mbi to dalin edhe fletët e armimit të soletave dhe të radierit (K-S, K-TH; §0b). Kodi i planeve është te `Vk.Core/Drawing/PlanSheet.cs`. Thirret me `Pipeline.PlanSheets`, me komandën `VKPLAN`, me mjetin `draw_plans` të Claude-it, ose me pamjet paraprake `vk-preview planet` dhe `vk-preview organike`.

---

## 0. Çfarë bën kodi tani (dhjetor 2026)

### Rregullat e Urimit
- **Shkalla:** plani del gjithmonë **1:100**. Fleta zgjidhet sipas planit: më e vogla horizontale që e nxë (A3 → A2H → A1 → A0). Vetëm kur plani nuk nxë as në A0 kalon në 1:150 ose 1:200, dhe fleta merr një paralajmërim.
- **Katet njëri mbi tjetrin:** të gjitha planet e një projekti dalin në të njëjtin format dhe në të njëjtin pozicion.
  - Akset vizatohen me një kornizë të përbashkët për të gjitha katet: vijat e akseve, kutitë dhe titulli bien në të njëjtin vend në çdo fletë.
  - Fletët vihen njëra mbi tjetrën (me dritë, ose në AutoCAD duke zhvendosur fletën me gjerësinë + 50 mm) dhe akset e kolonat bien saktë.
  - Dy kate dalin në një fletë vetëm kur nxënë pa e zmadhuar formatin. Atëherë vendosen njëri mbi tjetrin, me të njëjtin X.
- **Kuotat e jashtme:** zinxhiri i parë nis **2 m larg objektit** (`planDimOffset` = 2000 mm). Pastaj vijnë faqet e kolonave të rreshtit të jashtëm, akset dhe gjithsej, çdo 6 mm.
- **Legjenda dhe çelësi:** çelësi i kuotave rri në cepin poshtë djathtas dhe legjenda mbi të. Nuk ka brez poshtë, sepse e zmadhon fletën. Nuk ka tabelë elementesh.
- **Plani TIP:** katet e njëpasnjëshëm me strukturë identike bëhen një plan, p.sh. "PLANI I STRUKTURAVE TIP NË KUOTAT +6.60 ÷ +9.80 m (KATI 2 ÷ KATI 3)".

### Ngjyrat dhe shtresat (Union Bank K-KP-07)
| Shtresa | Ngjyra | Çfarë |
|---|---|---|
| `PlanSlab` | 243,237,226 | soleta (krem) |
| `PlanSlabOther` | 240,238,235 | soleta në kuotë tjetër, rampa, shkallët |
| `PlanPool` | 207,226,238 | fundi i pishinës |
| `PlanBeam` | 220,217,208 | trarët, kolonat dhe muret nën soletë |
| `PlanBeamEdge` | vijë HIDDEN | faqet e trarëve nën soletë |
| `PlanCut` | 226,154,105 | kolonat dhe muret e prera (sipër soletës) |
| `PlanEdge` | e zezë | skajet e soletës |
| `PlanGrid` | vijë CENTER | akset |
| `PlanBlock` | gri, HIDDEN | blloqet e travetave |
| `PlanMask` | e bardhë | sfondi i etiketave (mbulon akset) |

### Çfarë ka plani
- **Kolonat dhe muret e prera:** portokalli, me konturin e bashkuar dhe qoshet e mureve të mbyllura.
  - Etiketa e kolonës është stadium "K1 40x60" mbi kolonë.
  - Kuotat aks–faqe dalin për çdo aks që kalon nga kolona, edhe aks i pjerrët ose harkor.
- **Elementet nën soletë**, që mbarojnë në këtë nivel (p.sh. muret e bodrumit nën përdhesë), vizatohen si trarët. Kur ka soletë sipër janë të fshehur (me ndërprerje); kur nuk ka soletë sipër, shihen.
- **Trarët:** faqet me vijë të ndërprerë dhe etiketa "T12-3 30x50" nga ana e brendshme.
  Faqja pa soletë ngjitur (skaji i godinës, hapja) shihet nga lart: vijë e plotë. Skaji i soletës brenda traut nuk vizatohet, sepse betoni është monolit.
- **Panelet e soletës:**
  - rombi "S20 / h=20" në qendrën e panelit (pika më larg faqeve);
  - shigjetat tregojnë drejtimin e punës;
  - drita ndërmjet faqeve matet në të dy drejtimet.
- **Traveta (ST h=30):** brinjë 12.5 cm çdo 62.5 cm dhe blloqe 50x50 me vijë të ndërprerë, me zinxhirët e blloqeve. Hapi përsëritet në gjithë rreshtin, prandaj kuota që do të binte mbi një etiketë nuk shkruhet; në panelin e ngushtë mbetet vetëm një zinxhir. Panelet pa soletë, të mbyllura nga trarë ose mure, bëhen traveta të kryqëzuara (`planEmptyPanelsJoist`).
  - **Trau i pjerrët ose me hark (Urimi):** brinjët vazhdojnë deri te trau dhe blloqet e skajit priten sipas tij (trekëndësh, trapez), nuk hiqen. Pranë traut mbetet brez i plotë sa gjerësia e brinjës (12.5 cm). Pjesa më e ngushtë se 10 cm ose më e vogël se 10 % e bllokut derdhet beton.
  - Anash trarëve paralelë me brinjët pritet vetëm deri te gjysma e bllokut; më pak se aq derdhet i plotë. Panelet drejtkëndëshe mbeten me blloqe të plota, të qendërzuara (`PlanSheet.Blocks`).
  - Te Excel-i blloqet e prera kanë rreshtin e vet: "të prera (nga 50x25 cm)", me numrin dhe vëllimin.
- **Soletat në kuotë tjetër:** ballkonet −0.15, panelet e ulura, soleta jashtë −0.15. Kanë ngjyrën `PlanSlabOther` dhe kuotën nën romb ("+3.25"; te plani TIP: "−0.15 nga kati"). Travetat mbeten traveta edhe atje.
- **Soleta larg çdo kati** (`SlabLevels`): soleta e Revit-it më shumë se 60 cm larg çdo niveli (mbulesa e ashensorit mbi tarracë, mezanina pa Level) merr katin e vet kur lexohet modeli, me emrin "MBULESA E ASHENSORIT", "MBULESA" ose "KUOTA +x.xx"; kështu ka planin K-SP, armimin K-S dhe vendin te analiza. Mes dy kateve kjo bëhet vetëm mbi 15 m² (më e vogla është pushim ose raft). Kati riemërtohet ose fshihet te Katet; kati i bërë me dorë në të njëjtën kuotë ka përparësi.
- **Trarët, kolonat dhe muret në kuotë tjetër:** një rregull për të gjithë, i njëjtë me soletat (`PlanSheet.LevelOf`): elementi del në planin e nivelit të vet, përndryshe te niveli më i afërt deri 60 cm (kur është në mes, ai sipër).
  - Kuota shkruhet pas emrit: "T104-1 30x60 (-0.15)", "K27 80x50 (-0.15)".
  - Muri që mbaron pjesërisht në 0.00 dhe pjesërisht në −0.15 del me dy pjesë. Kur muri sipër është më i shkurtër, pjesa tjetër e murit poshtë del edhe ajo.
  - Vijat: faqja ku soleta në të njëjtën kuotë i ngjitet traut ose murit është e fshehur (beton monolit, vijë e ndërprerë); shkalla 0.00/−0.15 dhe faqja pa soletë kanë vijë të plotë.
  - Trau që kalon poshtë soletës pa e prekur (p.sh. 50 cm nën të) vizatohet, por nuk është mbështetje e saj.
- **Emri i katit:** kati që në Revit quhet bashkë me kuotën ("KATI 1 +2.72") shkruhet "KATI 1"; kuota del një herë, pranë emrit. Ndryshimet e ruajtura më parë e gjejnë prapë katin.
- **Radha e pamjes (përparësia):** kolona → muri → trau → soleta (shkallët dhe rampat si soletat).
  - Vija e elementit të parë mbetet e plotë; e tjetrit pritet te faqja e tij. Kolona brenda murit del me gjithë konturin.
  - E njëjta radhë vlen për mbushjet, për klikimin te dritarja e planit dhe për vijat e shkallëve.
  - Kolona 80x50 që Revit-i e ka prerë te muri i bashkuar (Join Geometry) merret me seksionin e plotë, edhe në armim (`Pipeline.CutColumns`).
- **Trarët dalin të plotë deri te mbështetja** (`PlanSheet.ReachSupports`), secila faqe e traut më vete:
  - trau që në model mbaron deri 25 cm para traut ose murit ku mbështetet;
  - trau i pjerrët: skaji pritet sipas faqes së mbështetjes, jo pingul;
  - trau më i gjerë se kolona (120x30 mbi 80x50): vazhdon përtej aksit të kolonës deri te trau ose muri anësor;
  - dy trarë që takohen në qoshe e mbyllin qoshen. Konsola e lirë mbetet si në model.
  - cepi i traut të pjerrët nuk del përtej murit ku trau mbaron (p.sh. brenda kafazit të ashensorit).
- **Kolona që kalon nga një kat pa nyje** (kati i ndërmjetëm) del e prerë edhe në atë plan, si te prerja e Revit-it 1 m mbi soletë.
- **Shkallët:**
  - ngjitjet si vija tërthore dhe vija e ecjes me shigjetë;
  - teksti "SHK1 10×17/28" përgjatë krahut; te krahu më i shkurtër se teksti (p.sh. 3 ngjitje ndërmjet dy pushimeve) ngjitjet shkruhen te vrima pranë tij;
  - kuota në fillim të krahut (larg faqeve të trarëve dhe shkrimeve të tjera) dhe kuota e pushimit.
  - Hapja e shkallës del në çdo kat.
- **Rampa e makinave:**
  - shigjeta poshtë pjerrësisë dhe "RAMPË R1 i=16.5%", "h=25";
  - kuotat në të dy skajet ("±0.00" / "−2.80");
  - muret mbajtëse.
- **Kuotat me gjysmë centimetri** shkruhen të plota (67.5 | 110 | 67.5 = 245), në fletë, PDF, DXF dhe DWG, që zinxhiri të mblidhet; të tjerat mbeten numra të plotë.
- **Pishina:** ngjyra blu e çelët, "PISHINA" dhe kuota e fundit ("−1.50"); muret e pishinës janë të prera.
- **Hapjet:** kafazi, shkallët dhe vrimat dalin të bardha.
- **Kafazi i ashensorit:** kuotohet sipas akseve të veta, edhe kur është i rrotulluar.

### Markat e planit = markat e armimit (dhjetor 2026)

- Kolonat dhe trarët në plan mbajnë emrat e fletëve K-K dhe K-B. Te marka hyn edhe hekuri: dy kolona 50x50 mund të jenë K1 dhe K3. Kur vizatohet diçka e re, emri është i
  përkohshëm derisa modeli armohet; pastaj plani merr markat vetë, pa e prishur punën (`PlanSession.UseMarks`).
- **Plani TIP** (KATI 2 ÷ KATI 6) vizatohet me trarët e katit të parë. Kur më lart një tra ka armim tjetër, shënimi e thotë: "KATI 4: T3 është T4; KATI 6 ÷ TARACA: T3 është T2".
  Te dritarja e planit kati i zgjedhur tregon markat e veta. Kodi: `Drawing/PlanMarks.cs`; testet: `PlanMarkTests`.

### Plani me formë organike (`vk-preview organike`)
- **Akset radiale** (tufë, ≥ 3 akse që priten në një pikë):
  - qendra **O** me kryq dhe rreth, dhe vija të holla nga O te akset;
  - **këndi ndërmjet çdo dy akseve** ("15°") dhe këndi gjithsej ("75°");
  - këndi i aksit të parë me horizontalen, kur aksi i parë nuk është horizontal;
  - kutitë e akseve vetëm në anën e lirë, kur skajet e brendshme takohen.
- **Akset harkore:** harku me kutitë në të dy skajet dhe rrezja "R=8.00" nën kutinë.
- **Zinxhiri sipas rrezes** te aksi i parë dhe i fundit i tufës, 2 m larg: O → skaji i brendshëm → A → B → C → skaji i jashtëm.
- **Skaji i lirë** (konsola me valë): kuota nga aksi harkor i fundit te skaji i soletës, në çdo aks radial.
- **Skajet harkore të soletës:** "R=7.00 (O)" me shigjetë drejt harkut. "(O)" del kur qendra është e tufës. Etiketa zë një vend të lirë përgjatë harkut.
- **Kolonat e rrotulluara** sipas rrezes dhe **trarët harkorë** si korda.
- Zinxhirët X/Y të akseve hiqen kur nuk ka akse vertikale ose horizontale. Mbetet vetëm gjithsej.

### Nga Revit (`revit/vk_cadexport.cs`)
- **Soletat:** "holes" janë të gjitha konturat e skicës përveç më të gjatës.
- **Akset harkore:** "c" është qendra; harku shkon nga "a" te "b" kundër orës.
- **Shkallët:** çdo krah dhe çdo pushim del si element "Stair":
  - rruga e ecjes `p1` (poshtë) → `p2` (lart);
  - `steps` (ngjitjet; 0 për pushimin);
  - gjurma `outline` dhe trashësia `b`.
- **Lloji i soletës** njihet nga emri i tipit:
  | Emri përmban | Lloji |
  |---|---|
  | PISHIN, POOL, BASEN | pishinë |
  | RAMP, ose konturi ka ndryshim kuote > 10 cm | rampë |
  | ALVEOL, HOLLOW, HC 20 | pllakë alveolare |
  | PREDAL, FILIGRAN | predala |
  | LLAMARIN, DECK | llamarinë |
  | WAFFLE, KASETON | kasetonë |
  | BUBBLE, U-BOOT, COBIAX | e zbrazët |
  | TRAVET, ST 30, BLLOK, LATERO, POLIST/EPS | traveta (njëdrejtimëshe me NJË DREJTIM / ONE-WAY) |

  Alveolarja, e zbrazëta, predala, llamarina dhe kasetonët vizatohen dhe ngarkohen, por **programi nuk i armon**: e thonë paneli kur zgjidhet lloji dhe kontrolli, me arsyen.

---

### Etiketat, shkrimet dhe kuotat lëvizin me maus (dritarja e planit: KAP → Shënimet)

Vlen për çdo shkrim të planit: etiketat e kolonave, mureve, kafazit dhe trarëve, rombet e soletave, shënimet e shkallëve, dritat, titulli dhe
të gjitha kuotat. Në modalitetin "Elementet": klik i djathtë mbi etiketën → "Kap etiketën".

- **Lëviz:** zvarrit; Shift vetëm X ose Y; shigjetat e tastierës. Etiketa e larguar merr vijë drejt elementit.
- **Rrotullo:** rrethi mbi etiketë (kapet te 0°, 45°, 90° dhe te këndi i elementit; Shift i lirë), këndi me shifra, R = 0°/90°, "Sipas elementit".
  Shigjetat e rombit mbeten në drejtimin e mbajtjes së soletës: rrotullohet vetëm shkrimi.
- **Në qendër të soletës:** për të zgjedhurat ose "Të gjitha në qendër të soletës". Kuota e travetave që do kalonte nën romb zhvendoset vetë, paralel.
- **Disa bashkë:** Ctrl, dritare me maus ose "Zgjidh të gjitha si kjo"; shiriti "Rreshto" i rreshton majtas, në qendër, djathtas, sipër, në mes ose poshtë me të parën (ose me skajin e zgjedhjes), i shpërndan njëlloj ose me hap në mm, edhe paralel me një aks të pjerrët. **Ctrl+G** i grupon (lëvizin dhe rreshtohen si një copë), Ctrl+Shift+G i zbërthen, Alt+klik merr vetëm njërën.
- **Kuota lëviz vetëm paralel me elementin që mat** dhe ndalet para se të dalë jashtë tij: ajo e travetave dhe e dritës brenda panelit, aks–faqe pranë
  kolonës, ajo e murit pranë murit. Drita e panelit matet sërish në vendin e ri.
- "Kthe në vend" e kthen te vendi i programit. Çdo veprim është një Ctrl+Z; ruhen në `.vaeku` dhe dalin njësoj në fletë, DWG, DXF dhe PDF.

Kodi: `Drawing/PlanNotes.cs`, `Edit/Plan/PlanNotePick.cs`, `Vk.Ui/PlanCanvas.cs`.

### Hapjet e soletave

Hapja drejtkëndëshe 0.2–5 m që nuk është shkallë ose kafaz ashensori vizatohet me diagonalet dhe përmasën në mes ("180x190", gjerësia × lartësia në
plan, cm); te hapja e ngushtë përmasa shkruhet përgjatë brinjës së gjatë, te ajo fare e vogël vetëm diagonalet. Rreshti "Hapje në soletë" del te legjenda
vetëm kur plani ka hapje. Fiket te KAP → Shënimet → "Hapjet e soletave". Te plani i piketimit nuk dalin.

Kati me soleta shumë të vogla (mbulesa e ashensorit) ka kornizën e vet dhe titullin në disa rreshta, që të katër rrjetat të hyjnë në një fletë.

### Nga IFC-ja e Revit-it (Skedari → Përditëso modelin → Plotëso nga IFC-ja e Revit-it…)

Elementet njihen nga id-ja e Revit-it (IFC2x3 ose IFC4). Nga trupi i tyre merren:

- **vendi**: trari ose muri që te Revit-i është i zhvendosur nga vija e vendosjes (justification, offset) shkon aty ku është trupi;
- **konturi i soletës** me hapjet, kur ndryshon nga i modelit (pjesët që Revit-i ua lë kolonave, mureve dhe trarëve nuk hiqen);
- dyert dhe dritaret e mureve, boshti i mureve me hark, klasa e betonit e çdo elementi.

Në fund çdo kontur i planeve K-SP krahasohet me prerjen e trupave të Revit-it në të njëjtën kuotë dhe programi shkruan ku ndryshon.
Te skajet ndryshon me qëllim: Revit-i e pret trarin para mbështetjes ose e lë të dalë përtej murit (p.sh. brenda pusit të ashensorit);
plani e çon deri te mbështetja dhe nuk e nxjerr përtej saj.

## 0b. Armimi i soletave dhe i radierit (K-S, K-TH)

Kodi: `Vk.Core/Rules/SlabDesign.cs` (projektimi) dhe `Vk.Core/Drawing/SlabSheet.cs` (fletët). Thirret me `Pipeline.SlabSheets`, me komandën `VKSOLETE`, me mjetin `draw_slabs` të Claude-it, ose me pamjet paraprake `vk-preview planet` / `organike` / `soletat` (shkruajnë edhe `soletat.txt`, me kontrollin e shpimit, shënimet dhe paralajmërimet; me `--gjurmo` edhe `soletat_gjurma.txt` me çdo vijë shufre dhe skajet e saj). Katalogu i plotë i mënyrave të armimit dhe rregullat R1–R62: `docs/SOLETAT_ARMIMI.md`.

### Rregullat e Urimit
- **Baza:** plani i strukturave K-SP i të njëjtit kat, pa kuotat e kolonave, etiketat dhe rombet (vetëm akset, kuotat e jashtme, kolonat, muret, trarët, hapjet, shkallët). Shkalla 1:100. Zinxhirët e kuotave dalin vetëm lart dhe majtas; poshtë dhe djathtas vetëm rrathët e akseve, që plani të zërë sa më pak vend. Të gjitha fletët e një ndërtese kanë të njëjtin format dhe pozicion: katet bien saktë njëri mbi tjetrin.
- **Fleta: A2 ose A1 (Urimi, raporti i dhjetorit 2026), sa më pak letër gjithsej.** Programi provon vetë renditjet dhe zgjedh atë me sipërfaqen më të vogël:
  - një plan për fletë: "RRJETA E POSHTME / E SIPËRME, DREJTIMI X / Y";
  - X dhe Y të së njëjtës rrjetë në një fletë, krah për krah ose njëra nën tjetrën;
  - katër planet e katit në një fletë, kur ka pak soletë ("RRJETA E POSHTME DHE E SIPËRME"). Numrat fillojnë nga 1 në secilën rrjetë, prandaj dalin dy tabela; përmbledhja është një;
  - te ndërtesat e gjata tabelat dalin në brez nën planet;
  - kati shumë i vogël (p.sh. kulla e ashensorit, nën 45% e katit më të madh) del më vete, me akset që kalojnë nëpër të.

  Katet identike dalin një herë ("TIP NË KUOTAT … ÷ …"). Radieri: "ARMIMI I RADIERIT …".
- **Kolona djathtas, nga poshtë lart:** çelësi i kuotave → legjenda → tabela përmbledhëse → **tabela e hekurit** (Urimi: tabela sipër legjendës). Tabela e gjatë ndahet në kolona ("TABELA E HEKURIT (vazhdim)"). Te brezi nën plan çelësi, legjenda dhe përmbledhja rrinë në cepin poshtë djathtas, tabela majtas tyre.
- **Kodet:** K-TH-01… për radierin, K-S-01… për soletat.

### Projektimi (EC2)
- **Panelet:** qelizat e soletës ndërmjet trarëve dhe mureve (si te K-SP); një panel për radierin. Shiritat konsolë rreth një skaji organik ndahen sipas segmentit të trarit më të afërt, që shufrat kryesore të jenë pingul me trarin.
- **Skajet e çdo shufre:** mbështetje (tra/mur, edhe me boshllëk ≤ 8 cm në model), vazhdim te paneli fqinj (edhe përtej kolonës ose me shkallë si ballkoni −0.15), buzë e ngushtë përtej mbështetjes, skaj i lirë, hapje. Muri paralel me shufrën: mbështetje me gjerësi 25 cm.
- **Ngarkesat:** g = 25·h + G2 (G2 = 3 kN/m²), q = 2 kN/m² (4 për të tjerat, 15 për pishinën); pEd = 1.35g + 1.5q.
- **Shpërndarja:** α = 5/2/1 për 0/1/2 skaje të vazhdueshme, konsola 48; pjesa ∝ 1/(α·leff⁴). Kur ly/lx > 2, drejtimi i shkurtër merr gjithçka.
- **Momentet:** hapësira pl²/8, /11, /16; mbështetjet e vazhdueshme pl²/11 ose /16; konsola pl²/2.
- **As:** d1 = h − c − Ø/2 (drejtimi kryesor), d2 = d1 − Ø; As ≥ As,min; MIDAS (`Req.AsBot/AsTop` X/Y) kur jep më shumë; shpërndarësi ≥ 20 %; rrjeta minimale Ø8/20 (251 mm²/m) në të dy shtresat; sipër ≥ 25 % e së poshtmes; konsola merr As e plotë sipër. Radieri: minimumi në të dy shtresat (shtesat nga MIDAS).
- **Zgjedhja Ø/hapi:** Ø8–16 (radieri Ø12–20), hapi 20/15/12.5/10; zgjidhet sipërfaqja më e vogël, me penalitet për hapat e dendur (Ø12/10 nuk zgjidhet kur mjafton Ø10/15).

### Shufrat
- **Rrjetat nga trari në tra.** E poshtmja: në mbështetje deri te faqja e largët − c; te skaji i lirë, buza ose hapja me **këmbë lart**. E sipërmja: te mbështetja anësore me **këmbë poshtë**; mbi mbështetjen e vazhdueshme kalon lap/2 te paneli tjetër (konsola: max(lap, ln)). Këmba = max(10, h − 2c) cm.
- **Gjatësitë me numra fiks:** shumëfish i 5 cm (lart kur skaji zgjatet, poshtë dhe në mes kur jo). Rampa matet në pjerrësi.
- **> 12 m:** copa me bashkim (lap) të zhvendosur 1.3·l0 rresht pas rreshti; copa më e gjatë ≤ 11.40 m.
- **Shtesat sipër** mbi mbështetjet e vazhdueshme (jo te konsolat): As = max e dy anëve − aftësia e rrjetës; një ose dy shufra për hap, të gjitha me të njëjtën gjatësi max(0.25·ln, ankorimi) në çdo anë, në mes të shufrave të rrjetës.
- **Hapjet ≥ 30 cm:** 2Ø12 në çdo anë (poshtë dhe sipër), gjatësia = ana + 2·ankorimi, e prerë te pengesat.
- **Pozicionet:** shufrat e njëpasnjëshme me të njëjtën formë bëhen një pozicion; skaji i pjerrët ose i lakuar jep **L=var a–b**; shufra e parë/e fundit që ndalet te faqja e kolonës merr formën e fqinjëve; copat e vogla (≤ 2 shufra) hyjnë te pozicioni fqinj. Rreshtat me bashkim të zhvendosur janë pozicione Ø/40 më vete.
- **Numërimi:** për çdo shtresë, X para Y; rrjeta → shtesat → hapjet; nga lart poshtë, nga e majta djathtas; shufrat identike marrin të njëjtin numër.

### Soleta pa trarë dhe soleta transferuese (`vk-preview soletat`)
- **Njohja:**
  - **pa trarë:** soletë me ≥ 2 kolona mbajtëse brenda saj që nuk takojnë asnjë tra;
  - **transferuese:** soletë që mban kolona pa kolonë poshtë (`OnSlab`, me kryq në plan dhe rresht në legjendë), ose
    me tip "Transfer…".
  - Të dyja janë një panel i vetëm, me rrjeta nga skaji në skaj. Muret (bërthama) janë mbështetje: shufra hyn deri te
    faqja e largët.
- **Shiritat (EC2 Aneksi I):**
  - M0 = p·l2·ln²/8, me −0.70 / +0.52 / −0.26 M0;
  - shiriti i kolonave (l_min/4 në çdo anë) merr 75 % të negativit dhe 55 % të pozitivit;
  - rrjeta e sipërme mban shiritin e mesit.
- **Shtesat sipër mbi çdo kolonë:**
  - të njëtrajtshme në shiritin e kolonave (gjysma brenda 0.125·l), 0.30·l nga faqja, ndërmjet shufrave të rrjetës;
  - te skaji priten me këmbë poshtë.
  - Para kunjave dendësohen deri në ρl = 0.75 % që vRd,c ≥ vEd.
- **Integriteti:**
  - ≥ 2 shufra poshtë nëpër çdo kolonë në çdo drejtim;
  - ΣAs·fyk ≥ VEd(G + 0.3Q);
  - kur rrjeta nuk mjafton, dalin "shufra integriteti" Ø ≥ 12.
- **Shpimi (EC2 6.4, 9.4.3):**
  - për çdo kolonë: lloji (e brendshme / anësore / qoshe sipas skajit < 2d), u0, u1, β 1.15 / 1.4 / 1.5, vRd,c,
    vRd,max;
  - kunjat me kokë në shina: s0 = 0.4d, sr ≤ 0.75d, numri sipas uout,ef, shinat sipas st ≤ 1.5d dhe minimumit 8 / 6 / 3,
    Ø10–Ø20, h = h − 2c;
  - në fletën e rrjetës së sipërme X: shinat me kunjat, etiketa SHn dhe tabela "KONTROLLI I SHPIMIT (EC2 6.4)" (kolonat
    e njëjta në një rresht ×n).
- **Drita/lartësia (EC2 7.4.2, K = 1.2):** paralajmërim kur kalohet.
- **Kapitelet dhe pllakat e trashësimit** (`Capital` i kolonës poshtë soletës: "kapitel", "pllake", "kapitel+pllake"):
  - në plan (K-SP dhe K-S): konturi me vijë të ndërprerë, brinjët e piramidës te kapiteli katror, etiketa KP1, KP2… (tipet e
    njëjta në gjithë projektin), rresht në legjendë dhe shënim me përmasat; pllaka te skaji pritet me konturin e soletës;
  - ln nga faqja e kapitelit (kon 45°: lH ≤ hH); pesha e kokës i shtohet VEd;
  - pllaka me hD ≥ h/4 dhe gjerësi ≥ l/3: shiriti i kolonave = gjerësia e pllakës (EC2 I.1.2(2)), shtesat sipër me
    d + hD dhe me d te skaji i pllakës (M(ξ)/Mneg = 1 − 4(ξ − ξ²)/0.70), të gjata deri përtej skajit + lbd; përndryshe
    paralajmërim dhe pllaka vetëm për shpimin;
  - shpimi (EC2 6.4.2(8)–(12)): kapiteli vetëm jashtë tij; pllaka jashtë saj dhe, kur lH ≥ 2hD, brenda me dH = d + hD;
    rrethi ekuivalent 2d + min(0.56√(l1·l2), 0.69·l1); tabela ka kolonën "Kontrolli" (te kolona / jashtë kapitelit /
    jashtë pllakës / brenda pllakës);
  - rrjeta e poshtme e pllakës (pozicion "pllakë"): ≥ As,min me lartësinë e pllakës, ≥ Ø10/20, me këmbë lart te skajet;
  - detaji 1:25 nën plan (prerje nëpër kolonë): soleta, pllaka, kapiteli, kolona; rrjetat, shtesa, U e pllakës, shufrat e
    pjerrëta dhe stafat e kapitelit, hekuri i kolonës, kuotat. Tabela e shpimit del nën plan kur ka vend, që fleta të mbetet A2.
- **Soleta transferuese:**
  - rrjetat ≥ 0.1 % Ac, ≥ As,min, Ø16–Ø32 (EC2 9.7);
  - ngarkesa e kolonave të transferuara e shpërndarë për rrjetat;
  - **brez poshtë** nën çdo kolonë të transferuar, në drejtimin ku ajo bie ndërmjet mbështetjeve: gjerësia c + 2d (e prerë
    te skaji), M = 0.8·P·a·b/l, shufrat lbd përtej faqes së brendshme të kolonës mbajtëse;
  - prerja në brez: stafa të mbyllura në shënime kur V > VRd,c;
  - reaksionet u shtohen kolonave mbajtëse; shpimi nën kolonën e transferuar me hekurin e poshtëm;
  - shënimet: shufrat e pritjes me këmbë te rrjeta e poshtme, faqet anësore, këmbalecët, betonimi në shtresa dhe
    temperatura, EC8 (q0 × 0.8, komponenti vertikal).
- **Demo:** `Demo.SlabCases()`:
  - PERDHE: soletë pa trarë 22 cm, 6 × 6 m, me dy hapje; kokat: pllaka 240x240 +15 (2/B, 4/C), kapitel 140x140 h=40 (2/C),
    kapitel konik Ø150 h=45 (3/C), kapitel 120x120 + pllakë (4/B); 3/B dhe kolonat anësore pa kokë (kunja);
  - KATI 1: soletë transferuese 80 cm, me kolonat 2' dhe 3' që nuk vazhdojnë poshtë;
  - katet sipër: soletë 20 cm mbi trarë.

### Në plan
- Një **shufër përfaqësuese** për pozicion (e kuqe, e trashë), me këmbët e palosura në plan; zgjidhet që të mos bjerë në një vijë me fqinjin (bashkimet duken).
- **Vija e shpërndarjes** (e hollë, me shenja 45° te shufra e parë dhe e fundit).
- **Etiketa:** rrethi me numrin dhe "23Ø8/20 L=560" përgjatë shufrës; pa mbivendosje me njëra-tjetrën dhe me tekstet e bazës; kur nuk ka vend afër, me vijë drejtuese.
- **Legjenda dhe shënimet:** soleta/radieri, kolonat dhe muret e prera, trarët e fshehur, shufra përfaqësuese, shpërndarja, numri, hapjet, akset; njësitë, materialet, mbulesa, rrjetat, bashkimet sipas Ø, > 12 m, shtesat, ngarkesat, kalorësit (radieri: Ø16, betoni i varfër).

---

## 1. Llojet e soletave (kërkimi)

Rregullat janë sipas EN 1992-1-1 (EC2), EN 1998-1 (EC8) dhe praktikës shqiptare. Si te dokumentet e tjera, vlerat janë të rekomanduarat e brezit 2004 dhe janë lexuar nga pjesët që jep motori i kërkimit.

| Lloji | Përshkrimi | Rregullat kryesore | Në plan |
|---|---|---|---|
| **Soletë e plotë njëdrejtimëshe** | ly/lx > 2; punon në drejtimin e shkurtër | EC2 9.3.1: As,min si te trarët; hapi ≤ min(3h, 400) kryesori, ≤ min(3.5h, 450) shpërndarësi; shpërndarësi ≥ 20 % | romb me shigjeta në një drejtim |
| **Soletë e plotë dydrejtimëshe** | ly/lx ≤ 2, mbështetur në katër anë | si më sipër në të dy drejtimet; në qoshet e lira, hekur kundër përdredhjes | romb me shigjeta në dy drejtime |
| **Soletë e sheshtë (flat slab)** | pa trarë, mbi kolona (me ose pa kapitel / drop panel) | EC2 6.4 shpimi; EC2 9.4 dhe Aneksi I: shiritat e kolonave dhe të mesit; EC8: nuk llogaritet si pjesë e sistemit sizmik kryesor | pa trarë, kapitelet me ndërprerje |
| **Soletë me brinjë (ribbed)** | brinjë në një drejtim me pllakë sipër | EC2 5.3.1(6): brinjët çdo ≤ 1500 mm; brinja h ≤ 4·b; pllaka ≥ max(1/10 e dritës, 50 mm), ose 40 mm me blloqe të përhershme; brinjë tërthore kur drita ndërmjet tyre > 10·h | brinjët me ndërprerje |
| **Kasetonë (waffle)** | brinjë në dy drejtime, me forma të lëvizshme | si brinjët, në dy drejtime; brez i plotë rreth kolonave | rrjeta e kasetave |
| **Traveta dhe blloqe ("ST h=30")** | brinjë 12.5 cm çdo 50–60 cm, blloqe pllake ose polisteroli, betoni sipër ≥ 4 cm | praktika shqiptare: interaks 50/60 cm; mbi 4–4.5 m brinjë shpërndarëse tërthore; brez i plotë pranë mbështetjeve dhe nën muret e ndarjes | blloqe 50x50, romb "ST / h=30" |
| **Traveta të kryqëzuara** | brinjë në dy drejtime me blloqe 50x50 | si më sipër, në dy drejtime (paneli afër katrorit) | blloqe në rrjetë |
| **Pllaka alveolare (hollow-core)** | elemente të parapërgatitura të paranderura, h 15–50 cm | sipër shtresë betoni e armuar për diafragmën; ankorim te trarët me shufra në kanalet e mbushura | drejtimi i pllakave |
| **Predala (predalles)** | pllakë e parapërgatitur 4–6 cm me kapriatë, beton në vend | punon si soletë e plotë pasi forcohet; nyjet ndërmjet pllakave me hekur lidhës | si soleta e plotë |
| **Soletë mbi llamarinë (steel deck)** | llamarinë e valëzuar si kallëp dhe hekur, beton sipër | EN 1994; betoni mbi valë ≥ 50 mm | drejtimi i valëve |
| **Soletë e paranderur (post-tensioned)** | kabllo të paranderura | EC2 5.10, 8.10; trashësi më e vogël për drita të mëdha | kabllot sipas projektit |
| **Soletë e zbrazët (BubbleDeck / U-Boot)** | topa ose kuti plastike brenda soletës | brez i plotë rreth kolonave dhe mureve (shpimi); gjerësia sipas prodhuesit | zona pa zbrazëti me ndërprerje |
| **Radier** | pllakë themeli | si soleta e përmbysur; trashim nën kolona; shtesat poshtë kolonave | "Themel / h=…" |
| **Konsolë / ballkon** | soletë e lirë në një anë, shpesh −0.15 | hekuri kryesor sipër, ankoruar brenda; izolim termik në kalim (thyerje e urës termike) | kuota "−0.15" nën romb |
| **Trarë të fshehur** | trarë brenda trashësisë së soletës | EC8 5.4.1.2.1: bw ≤ min(bc + hw, 2·bc); duktilitet i kufizuar | trau me ndërprerje, i njëjtë me soletën |

### Diafragma (EC8)
- EC8 4.2.1.5 dhe 5.10: soleta duhet ta çojë forcën sizmike te elementet vertikale. Diafragma prej betoni ka trashësi **≥ 70 mm** dhe armim në të dy drejtimet.
- Te soletat me traveta, shtresa e betonit sipër blloqeve (zakonisht 4–5 cm) duhet të ketë rrjetë (p.sh. Ø6/20 ose Ø8/25). NTC 2018 kërkon ≥ 40 mm, por EC8 pranon si diafragmë vetëm pllakë të plotë ≥ 70 mm. Për zona sizmike të forta, shtresa sipër bëhet 5–7 cm, ose diafragma kontrollohet me forcat e saj (EC8 4.4.2.5).
- Hapjet e mëdha (shkallët, ashensori) dobësojnë diafragmën. Rreth tyre vihet hekur shtesë dhe kontrollohen forcat në skajet e hapjeve.
