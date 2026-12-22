# Planet e strukturave (K-SP) dhe llojet e soletave

Planet e strukturave vizatohen si te Union Bank K-KP-07, me ngjyrat e tij, dhe sipas rregullave të Urimit. Kodi është te `Vk.Core/Drawing/PlanSheet.cs`. Thirret me `Pipeline.PlanSheets`, me komandën `VKPLAN`, me mjetin `draw_plans` të Claude-it, ose me pamjet paraprake `vk-preview planet` dhe `vk-preview organike`.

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
- **Panelet e soletës:**
  - rombi "S20 / h=20" në qendrën e panelit (pika më larg faqeve);
  - shigjetat tregojnë drejtimin e punës;
  - drita ndërmjet faqeve matet në të dy drejtimet.
- **Traveta (ST h=30):** brinjë 12.5 cm çdo 62.5 cm dhe blloqe 50x50 me vijë të ndërprerë, me zinxhirët e blloqeve. Panelet pa soletë, të mbyllura nga trarë ose mure, bëhen traveta të kryqëzuara (`planEmptyPanelsJoist`).
- **Soletat në kuotë tjetër:** ballkonet −0.15, panelet e ulura, soleta jashtë −0.15. Kanë ngjyrën `PlanSlabOther` dhe kuotën nën romb ("+3.25"; te plani TIP: "−0.15 nga kati").
- **Shkallët:**
  - ngjitjet si vija tërthore dhe vija e ecjes me shigjetë;
  - teksti "SHK1 10×17/28" përgjatë krahut;
  - kuota në fillim të krahut dhe kuota e pushimit.
  - Hapja e shkallës del në çdo kat.
- **Rampa e makinave:**
  - shigjeta poshtë pjerrësisë dhe "RAMPË R1 i=16.5%", "h=25";
  - kuotat në të dy skajet ("±0.00" / "−2.80");
  - muret mbajtëse.
- **Pishina:** ngjyra blu e çelët, "PISHINA" dhe kuota e fundit ("−1.50"); muret e pishinës janë të prera.
- **Hapjet:** kafazi, shkallët dhe vrimat dalin të bardha.
- **Kafazi i ashensorit:** kuotohet sipas akseve të veta, edhe kur është i rrotulluar.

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
