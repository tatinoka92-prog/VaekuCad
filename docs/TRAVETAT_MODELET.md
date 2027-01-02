# Soletat me traveta – katalogu i armimit

Rregullat për:
- soletat me traveta dhe blloqe (latero-cemento ose polisterol);
- soletat me brinjë të derdhura në vend;
- travetat e kryqëzuara (dydrejtimëshe);
- kasetonët (waffle).

Burimet: EC2, NTC 2018 (§4.1.9) me Qarkoren, EN 15037 dhe praktika italiane e shqiptare.
Ky dokument plotëson SOLETAT_ARMIMI.md §8 (R24) dhe PLANET_SOLETAT.md ("ST h=30", brinjë 12.5 çdo 62.5, blloqe 50×50).

Etiketat:
- [C] klauzolë kodi;
- [NDP] vlerë e rekomanduar që Aneksi Kombëtar mund ta ndryshojë;
- [P] praktikë;
- [U] e pakonfirmuar.

Gjendja:
- ✓ planet K-SP vizatojnë brinjët dhe blloqet;
- ✓ armimi i brinjëve dhe fleta e detajeve K-ST (`JoistDesign`, `JoistSheet`, `VKTRAVETA`, `draw_joists`): R-TR2–R-TR10, R-TR12, R-TR13;
- ✓ konsolat me traveta (shufrat sipër deri në majë, brezi 25 cm në majë, parapeti);
- ◦ R-TR11 (muret ndarëse, hapjet, rreth shkallëve) dhe R-TR14 (kasetonët mbi kolona).

## Brinja e derdhur në vend – rregulli i VAEKU-t (Objekti D, fleta K.29)

Kjo është zgjedhja e parë e programit (`JoistPrecast = false`). Traveta me tralicë mbetet opsion te rregullat (RV-03).

| Pjesa | Hekuri | Rregulli në program |
|---|---|---|
| Poshtë | 2Ø12/Tv | Nga trau në tra, mbivendosje l0 mbi tra; te skaji këmbë lart. Ø rritet (14, 16, 18) sipas As. `JoistRibDia` |
| Sipër | 2Ø12/Tv | Nga mesi i një hapësire në mes të tjetrës, mbivendosje l0 në mes të hapësirës, ku M− është zero; te skaji këmbë poshtë. `JoistRibTopDia` |
| Stafat | StØ8/25 të mbyllura | Në dy drejtime një për çdo bllok (hapi 62.5). Ku VEd > VRd,c: 20 / 15 / 12.5 / 10 cm (≤ 0.75d) në gjatësinë (VEd − VRd,c)/q + d, me cotθ = 1. `JoistStirrupDia`, `JoistStirrupSpacing` |
| Rrjeta | Ø8/20 ose Ø6/20 | Në të dy drejtimet, mbi blloqe |
| Shpërndarësja Tvl | 2Ø12 + 2Ø12, StØ8/25 | 20 cm e gjerë; 1 për l = 4.5–6.5 m, 2 mbi 6.5 m. `JoistDistWidth` |
| Brezi i konsolës | 3Ø12 + 3Ø12, StØ8/20 | 25 cm në majë. `JoistTipBand` |

- Brezi i plotë te trau bëhet vetëm kur nuk mjaftojnë as stafat, ose kur μ > 0.295 te mbështetja.
- **Konsoli:** M− = q·l²/2 + P·l, V = q·l + P. q merret me ngarkesën e ballkoneve (`SlabQOther`, 4 kN/m²). P është parapeti (`SlabEdgeG`, 1 kN/m) dhe betoni i brezit. Paneli pas traut merr të njëjtin moment te ai tra dhe punon si i lirë aty për M+ (lehtësimi nga konsoli nuk merret).
- Kur prerja në mbështetje është e njëjtë me atë në hapësirë, fleta jep një prerje të vetme për të dyja.

Në kod (dhjetor 2026):
- Rrumbullakimet: brezi i plotë me `JoistBandStep` = 25 cm (gjysmë blloku EPS); gjatësitë e shufrave në 5 cm.
- Ngarkesa e të kryqëzuarave ndahet me Marcus (kx·lx⁴ = ky·ly⁴ me k = 5 / 2 / 1 sipas skajeve) në vend të tabelave të pllakës.
- Fqinji me brinjë paralele me traun nuk jep vazhdim (monkona nuk ankorohet dot në shtresë): skaji merret monolit.
- Soleta e vizatuar në Revit deri 8 cm para faqes së traut ose murit mbështetet tek ai: drita shkon deri te faqja. Më larg se kaq skaji është i lirë (konsol).
- Fleta K-ST me tralicë: prerja tip 1:5 (jo 1:10) që të lexohen tralica dhe shtresat; plani i tipeve në shkallën që e mban ≤ 15 cm.
- Kati me shumë tipe (dy kulla, akse të parregullta): prerja gjatë brinjës që del e njëjtë te disa tipe vizatohet një herë; kur nuk nxë në një A1, fletët ndahen: detajet tip + TABELA E BRINJËVE + PLANI I TIPEVE (≤ 29 cm), pastaj prerjet tri në rresht, në fund TABELA E HEKURIT.

Shënimet:
- `i` = interaksi i brinjëve;
- `bw` = gjerësia e brinjës;
- `hb` = lartësia e bllokut;
- `s` = shtresa e betonit sipër;
- `h = hb + s`;
- `l` = hapësira e llogaritjes;
- `q_r = pEd·i` = ngarkesa për brinjë.

---

## 0. Llojet dhe gjeometria

### Llojet [P]
- **A. Traveta me tralicë + blloqe tulle** ("solaio latero-cemento", travetto tralicciato).
  - Traveta: baza tulle 12×4 cm ose betoni 12×4/12×5; tralica h = 8–20 cm.
  - Tralica tipike h = 12.5: poshtë 2Ø5, sipër Ø7, diagonale Ø5. Në bazë, në fabrikë, shtohen 2Ø8–2Ø14.
  - Blloqet: 38–40 × 25 cm, me lartësi 12/16/20/24/28.
- **B. Traveta + blloqe polisteroli (EPS):** blloqet 50 (ose 48–60) të gjera, i = 60–62.5. Praktikë e zakonshme në Shqipëri:
  - "ST h=30" = 25 + 5;
  - në vizatimet e tenderave shqiptarë: "SOL ME TRAVETA H = 30 cm" pranë "SOL MONOLITE H = 18 cm".
- **C. Brinjë të derdhura në vend** me blloqe të humbura, mbi kallëp të plotë.
- **D. Traveta të paranderura** (9–12 cm). Hekurin e poshtëm e jep prodhuesi; plugini armon vetëm pjesën në vend.
- **E. Traveta të kryqëzuara:**
  - brinjë në dy drejtime, blloqe 50×50, i = 62.5 në X dhe Y;
  - përdoren në panelet afër katrorit, të mbyllura nga trarë ose mure (`planEmptyPanelsJoist`).
- **F. Kasetonë:**
  - kallëpe plastike që hiqen, modul 60/75/80/90 cm;
  - brinjë 12–15 cm të pjerrëta, h = 25–50;
  - koka të plota te kolonat.

### Kufijtë gjeometrikë
- **NTC 2018 §4.1.9 / Qarkorja 617/2009 C4.1.9** [C IT]:
  - shtresa s ≥ 4 cm;
  - bw ≥ max(i/8, 8 cm);
  - i ≤ 15·s;
  - h ≥ max(l/25, 12 cm); l/30 me traveta të paranderura;
  - blloqet nuk llogariten si rezistente.
- **EC2 5.3.1(6)** – pllaka me brinjë analizohet si pllakë e plotë kur [C]:
  - i ≤ 1500 mm;
  - lartësia e brinjës nën shtresë ≤ 4·bw;
  - s ≥ max(1/10 e dritës ndërmjet brinjëve, 50 mm). Me blloqe të përhershme: ≥ 40 mm;
  - brinjë tërthore me dritë ≤ 10·h.
  - Kontroll: i = 62.5, bw = 12.5 → drita 50 cm → s ≥ 50 mm ✓ (40 mm me blloqe).
- **Diafragma:**
  - NTC 2018 §7.2.6: latero-cementoja me shtresë ≥ 40 mm quhet diafragmë e ngurtë [C IT];
  - EN 1998-1 5.10, DCH: diafragma ≥ 70 mm [C].
  - Praktika: në zona me sizmicitet të lartë, s = 5–6 cm me Ø8/20 [P].

### Lartësitë tipike dhe pesha [P]

| Soleta | i | bw | Pesha (beton + blloqe) | Hapësira për h ≥ l/25 |
|---|---|---|---|---|
| 16+4 = 20 tulla | 50 | 12 | ≈ 2.5 kN/m² | ≤ 5.0 m |
| 20+4 = 24 tulla | 50 | 12 | ≈ 2.9 kN/m² | ≤ 6.0 m |
| 24+4 = 28 tulla | 50 | 12 | ≈ 3.3 kN/m² | ≤ 7.0 m |
| 20+5 = 25 EPS | 62.5 | 12.5 | ≈ 2.3 kN/m² | ≤ 6.25 m |
| 25+5 = 30 EPS ("ST h=30") | 62.5 | 12.5 | ≈ 2.5 kN/m² | ≤ 7.5 m |
| 25+5 = 30 kryqëzuar 50×50 | 62.5 × 62.5 | 12.5 | ≈ 3.5 kN/m² | ≤ 7.5 m (paneli) |

- Betoni për m²: 25·(bw·hb/i + s) për njëdrejtimëshe.
- Te të kryqëzuarat: 25·(s + hb·(2·bw·i − bw²)/i²).

---

## 1. Soletë njëdrejtimëshe me traveta (A, B, C, D)

### Skema
- Çdo brinjë është tra T me krah b = i:
  - beff = bw + Σ min(0.2·bi + 0.1·l0, 0.2·l0, bi) = i për l0 ≥ 1 m (EC2 5.3.2.1) [C].
- Tra i vazhduar mbi trarët ose muret, me ngarkesën q_r dhe me ngarkesë alternative të q-së.
- Rishpërndarja ≤ 15 % [P]. EC2 5.5 lejon deri në 30 % për B500C, me kushtet e δ [C].
- **Momenti negativ i mbështetjeve fundore** (monolite me trarët e skajit):
  - ≥ 0.15·Mspan për trarë (9.2.1.2(1), β1 [NDP]);
  - praktika e pluginit merr 0.25·Mspan, si te soletat (R12);
  - praktika italiane merr shpesh ql²/24 [P].
- **Hapësira e prerë nga brez i plotë ose tra i fshehur:** l merret ndërmjet mbështetjeve reale (trarë ose mure), jo ndërmjet brezave të plotë.
- **Tra ose mur në vazhdim të brinjës:** kur pas traut mbështetës nis një tra tjetër në të njëjtin drejtim me brinjën, gjerësia e mbështetjes është ajo e traut tërthor. Shufrat ankorohen aty, jo përgjatë gjithë traut tjetër.
- **Ballkoni ngjitur me panelin nga ana e ngushtë:** ballkoni i kryqëzuar mbahet nga ana e shkurtër. Paneli fqinj e merr si konsol vetëm deri te ajo gjatësi (p.sh. 1.75 m), jo sa gjithë ballkoni (6.55 m).

### Momenti pozitiv
- As = M/(0.9·d·fyd). Kur x ≤ s, prerja është drejtkëndëshe me b = i (rasti i zakonshëm).
- Kur x > s, llogaritet T [C].

### Shembull ("ST h=30", 25+5, EPS)
- **Ngarkesat:**
  - g = 2.5 + G2 3.0 = 5.5 kN/m², q = 2.0;
  - pEd = 10.4 kN/m² → q_r = 6.5 kN/m për brinjë.
- **Hapësira e thjeshtë l = 5.0 m:**
  - M = 20.3 kNm, d = 269;
  - As = 193 mm² → 2Ø12;
  - x = 12 mm < s ✓.
- **Dy hapësira:**
  - mbështetja ql²/8 = 20.3 → me 15 % rishpërndarje 17.3 kNm;
  - As,sipër = 161 mm² → 1Ø12 + 1Ø10.
- **Prerja te mbështetja e mesme:**
  - V = 0.625·q_r·l = 20.3 kN > VRd,c = 18.4 kN (bw = 125, ρ = 0.56 %, C25/30);
  - duhet brez i plotë ≥ (20.3 − 18.4)/6.5 = 0.29 m → 50 cm (një bllok).

### Prerja (EC2 6.2.1(4), 6.2.2) [C]
- Brinjët pa stafa: minimumi i stafave lihet jashtë "në soletat me brinjë kur ngarkesa shpërndahet tërthor".
- VEd,brinjë ≤ VRd,c = max(CRd,c·k·(100·ρl·fck)^⅓, vmin)·bw·d.
  - ρl = As i ankoruar te mbështetja / (bw·d);
  - CRd,c = 0.12, vmin = 0.035·k^1.5·√fck.
- Kur VEd > VRd,c: **brez i plotë** deri ku VEd(x) ≤ VRd,c. Brezi i plotë punon me gjerësinë e plotë i.
- VEd ≤ VRd,max kontrollohet gjithmonë.
- **Stafat në brinjë** (Ø6/20 ose tralica): vetëm kur brezi i plotë nuk mjafton ose kur ka ngarkesë të përqendruar [P].

### Ulja
- l/d sipas EC2 (7.16) × 0.8 kur b/bw > 3 (7.4.2(2)) [C].
- Përkufizimi i ρ te prerjet T kërkon kujdes [U]: plugini përdor ρ = As/(bw·d) dhe K e skemës.
- Kur nuk kalon: rritet As (≤ 1.5·As,req), pastaj h.
- Rregulli italian h ≥ l/25 vlen si kufi i poshtëm [C IT].
- Me mure ndarëse të brishta: l/500 për uljen pas mureve (7.4.1(5)) [C].

---

## 2. Armimi i brinjës (njëdrejtimëshe)

| Poz. | Shufra | Rregulli |
|---|---|---|
| 1 | Hekuri i travetës | Nga prodhuesi: tralica + 2Ø8–2Ø14 në bazë. Plugini e merr si As,1 (`JoistBaseBars`, p.sh. 2Ø10). |
| 2 | Shtesë poshtë në brinjë | 1–2 Ø10–Ø16, kur As > As,1. Max 2Ø14 + traveta në brinjë 12 cm; më shumë → brinjë e dyfishtë (2 traveta ngjitur) ose h më e madhe [P]. Kur traveta mungon (C), gjithë hekuri i poshtëm është këtu. |
| 3 | Hekur lidhës poshtë te mbështetja | 1Ø12 për brinjë ("ferro di ripresa"). ≥ 25 % e As të hapësirës hyn në mbështetje (9.2.1.4/9.2.1.5, β2 = 0.25 [NDP]). Te mbështetja e mesme kalon mbështetjen dhe shkon 2·max(lbd, 0.15·l) gjithsej (simetrik). Te skaji: L me këmbë 90° lart në tra, lbd nga faqja (FE = VEd·al/z, al = d). |
| 4 | Sipër te mbështetjet ("monkona") | 1–2 Ø10–Ø16 për brinjë, në shtresë mbi brinjë. Mbështetja e mesme: As nga M−, L nga faqja = max(0.25·l_fqinj, x0 + d + lbd). Skaji: ≥ 0.25·Mspan, L = 0.2·l [C 9.3.1.2], me këmbë 90° poshtë në tra ≥ lbd. |
| 5 | Rrjeta e shtresës | Ø6/20×20 (Ø8/20 në zonë sizmike të lartë). Tërthorja ≥ 20 % e hekurit kryesor për m (9.3.1.1(2)) [C]. Mbivendosje 2 kuadrate ose ≥ 30 cm. Hyn në trarët e skajit ose lidhet me L Ø8/40 (diafragma) [P]. |
| 6 | Brinja shpërndarëse | Shih §3. |
| 7 | Brezi i plotë | Shih §4. |

- **Rendi i vendosjes:** traveta → blloqet → Poz. 2 dhe 3 → brinjët shpërndarëse → rrjeta → monkonat mbi brinjë.
- **Mbulesa:**
  - poshtë traveta jep 20–25 mm. Për XC1, cnom = 25 nën hekurin e shtuar [C, NDP];
  - sipër 20–25 mm nga shtresa.

---

## 3. Brinjët shpërndarëse (tërthore)
- **Numri:**
  - l ≤ 4.5 m: asnjë. Mbi 4.5 m, brinja tërthore kërkohet kur nervaturat derdhen ose plotësohen në vend, kur ka ngarkesa të përqendruara ose kur soleta punon si pllakë (Qarkorja 617/2009 C4.1.9; DM 1985 për soletat pa shtresë) [C IT];
  - 4.5 < l ≤ 6.5 m: 1 në mes;
  - l > 6.5 m: 2 në të tretat [P].
  - EC2 5.3.1(6): kur soleta analizohet si e plotë, drita ndërmjet brinjëve tërthore ≤ 10·h [C].
- **Gjerësia:** 10–15 cm, ose një rresht blloqesh i hequr (25 cm te tullat).
  Me EPS: një bllok i prerë, ose "kurorë" e derdhur.
- **Armimi [P]:**
  - 2Ø12 poshtë dhe 1–2 Ø10–Ø12 sipër (≥ hekuri i një brinje kryesore);
  - stafa Ø6/25 opsionale;
  - ankorohet në trarët ose muret anësore, ose në brinjën e skajit, me lbd.
- **Nën murin ndarës pingul me brinjët:** brinja shpërndarëse vendoset nën murin [P].

---

## 4. Brezat e plotë (fascia piena) dhe zonat e veçanta
- **Te mbështetjet** për prerjen ose për shtypjen nga momenti negativ:
  - gjatësia = distanca ku VEd > VRd,c ose x(M−) > s;
  - rrumbullakoset lart në gjatësinë e bllokut (25 cm tulla, 50 cm EPS);
  - zakonisht 15–60 cm [P].
  - Blloqet mund të vihen edhe "me krehër" (të alternuara), që të krijohet brez gjysmë i plotë [P].
- **Nën murin ndarës paralel me brinjët** [P]:
  - brinjë e dyfishtë (2 traveta) ose brez i plotë 25 cm;
  - + 2Ø12 poshtë;
  - ngarkesa e murit kalon vetëm te ajo brinjë.
- **3D dhe prerjet e objektit:** paneli jo drejtkëndësh armohet si brinja më e gjatë, por çdo brinjë i mban shufrat brenda betonit të vet: te hapja dhe te buza ndalen me këmbë,
  rrjeta ndahet para dhe pas hapjes, brinja që bie mbi buzë derdhet ngjitur me të.
- **Rreth hapjeve:**
  - brinjët e prera mbështeten në brinjë tërthore ose trarë të fshehur;
  - brinjët anësore të hapjes dyfishohen, me hekurin e brinjëve të prera [P].
  - Programi, te travetat në një drejtim: kanali deri 2 m që pret deri 4 brinjë merr brinjë tërthore në të dyja buzët (sa brinja shpërndarëse, 20 × h) dhe një brinjë të
    dytë në secilën anë, nga trau në tra. Brinja tërthore llogaritet si tra i thjeshtë me gjysmën e ngarkesës së çdo brinjeje të prerë: 2Ø12 (ose më shumë) poshtë,
    2Ø12 sipër, stafa të mbyllura; del në plan, në K-ST (prerja "BRINJA TËRTHORE TE HAPJA", Poz. 9 në tabelë), te kontrolli dhe në 3D. Kur brinjët anash
    dalin më të ngarkuara se brinja e zakonshme, paneli merr momentin e tyre.
  - Hapja deri 30 cm që bie brenda një blloku nuk i prek brinjët; kur bie mbi një brinjë, ajo ndahet në dy brinjë ngjitur me hapjen. Travetat e kryqëzuara: brinjët e drejtimit tjetër i mbajnë ato të prera.
    Brinja që do të hynte te hapja vetëm me një pjesë të gjerësisë derdhet ngjitur me buzën e saj, edhe te të kryqëzuarat; kur nuk ka vend (hapje tjetër përballë), ndahet te hapja.
  - Hapja më e madhe se 2 m, ose pa brinjë të plotë a tra anash: brinja e prerë mbetet konsol derisa të vihet tra në buzë (vërejtja "shto tra").
- **Konsolat** (ballkonet):
  - pllakë e plotë e ulur (−0.15), si sot në planin K-SP [P];
  - kur konsola ka traveta të derdhura: si tabela sipër (shufrat sipër vazhdojnë nga paneli pas traut);
  - kur konsola ka traveta me tralicë: brez i plotë 50 cm te mbështetja dhe monkona të ankoruara ≥ max(1.5·lkonsol, lbd + 30 cm) mbrapa [P/U].
- **Trarët e fshehur** (në trashësinë e soletës):
  - bw ≤ min(bc + hw, 2·bc) (EN 1998-1 5.4.1.2.1(3)P) [C];
  - brinjët që mbështeten te trau i fshehur janë mbështetje indirekte (EC2 9.2.5): stafa varëse në tra për Σ V të brinjëve [C].

---

## 5. Lidhja me trarët (detajet e mbështetjes)
- **Trau i skajit (monolit):**
  - traveta futet 5–10 cm në tra (ose mbështetet te kallëpi);
  - Poz. 3 hyn në tra me lbd dhe këmbë lart;
  - monkona sipër me këmbë poshtë brenda stafave të traut;
  - rrjeta e shtresës kalon mbi tra ose ankorohet me L.
- **Trau i mesëm:**
  - Poz. 3 kalon nëpër tra nga brinja në brinjë;
  - monkonat kalojnë mbi tra brenda stafave;
  - brezi i plotë në të dy anët kur kërkohet.
- **Muri mbajtës** (murature): brezi b/a ("cordolo") në të gjitha muret mbajtëse, h ≥ h e soletës.
  Brinjët ankorohen te brezi [P].
- **Gjatësitë e vizatimit:**
  - Poz. 3: L = 2 × max(lbd, 0.15·l), rrumbullakosur në 5 cm;
  - Poz. 4: nga faqja, rrumbullakosur lart në 5 cm.
- **Mbështetja mes dy paneleve:** shufrat mbi të numërohen një herë dhe kanë një numër të vetëm në të dy prerjet, edhe kur dritat e
  paneleve ndryshojnë ose një panel ka disa fqinjë në të njëjtën anë.

---

## 6. Traveta të kryqëzuara (dydrejtimëshe, E)
- **Analiza:**
  - pllakë dydrejtimëshe (EC2 5.3.1(6) plotësohet me i = 62.5, s ≥ 40–50);
  - momentet për m: mx, my me tabela (Czerny/Bareš) ose MEF;
  - për brinjë: Mx,r = mx·i, My,r = my·i [C/P].
- **Shtresat:**
  - X poshtë, Y sipër saj (d më i vogël me Ø);
  - drejtimi me hapësirë më të shkurtër merr shtresën e jashtme [P].
- **Prerja:** për brinjë, si në §1. Te skajet, brez i plotë kur nuk kalon.
- **Qoshet:** kur skajet e pllakës janë monolite, sipër dhe poshtë në qoshe në 0.2·l (EC2 9.3.1.3) [C].
  Plugini shton në rrjetën e shtresës Ø8/20 në dy drejtime në 0.2·lx × 0.2·lx.
- **Mbi kolona** (pa tra, soletë pa trarë me brinjë) [P]:
  - koka e plotë rreth kolonës, me anë ≥ l/8–l/6 nga aksi i kolonës në çdo drejtim (Wikipedia: gjerësia ≈ l/8);
  - shpimi te kolona (6.4) dhe te perimetri i kokës (vetëm brinjët që dalin, me bw të tyre) [P/U];
  - monkonat e shiritit të kolonës brenda kokës.

---

## 7. Kasetonët (F)
- **Gjeometria [P]:**
  - modul 60/75/80/90 cm;
  - brinjë 12.5–15 cm poshtë, të pjerrëta 1:10;
  - h e kallëpit 22.5–42.5 + shtresë 5–10 cm;
  - h ≈ l/25 (Wikipedia).
  - Kokat e kolonave kanë të njëjtën lartësi me brinjët (The Concrete Centre).
- **Armimi:**
  - 1–2 shufra poshtë për brinjë, në çdo drejtim;
  - sipër, në shiritin e kolonave, brenda kokës;
  - rrjeta e shtresës Ø6–Ø8/20.
- **Stafat:** stafa të mbyllura Ø6–Ø8 në brinjët pranë kokës, kur VEd > VRd,c [C 6.2].
- **Skajet:** shirita të plotë ose trarë në skaj.

---

## 8. Sizmika dhe diafragma
- **Shtresa:** ≥ 40 mm (NTC 7.2.6, diafragmë e ngurtë) [C IT]; ≥ 70 mm vetëm për DCH (EC8 5.10) [C].
  Plugini paralajmëron kur s < 50 në zonë me ag·S ≥ 0.25 g [P].
- **Rrjeta:**
  - Ø6/20 minimum, Ø8/20 në zonë të lartë;
  - hyn ≥ lbd në trarët e skajit (kordat dhe kolektorët);
  - kordat T = M/z te trarët e skajit (SOLETAT_ARMIMI R31).
- **Hapjet e mëdha** (shkallë, ashensor): rreth tyre brez i plotë ≥ 50 cm me 2Ø12 [P].
- **Brinjët paralele me trarët e kornizës:** brenda beff (EC8 5.4.3.1.1(3)) llogaritet edhe hekuri i sipërm i shtresës në kapacitetin e traut [C].

---

## 9. Vizatimi (propozim, K-S për soletat me traveta)
1. **Plani 1:50:**
   - drejtimi i brinjëve me shigjeta;
   - blloqet (si sot në K-SP);
   - brezat e plotë me vijëzim;
   - brinjët shpërndarëse me vijë të trashë;
   - monkonat si segmente mbi trarë me "1Ø12/brinjë L=…";
   - tipet e brinjëve T1, T2… me shtesat poshtë.
2. **Prerja tip tërthore** 1:10 ose 1:20: blloqet, brinjët me travetën dhe tralicën, shtesat, rrjeta, kuotat i, bw, hb, s.
3. **Prerja gjatësore sipas brinjës** 1:20:
   - mbështetja e skajit dhe e mesme me trarët dhe stafat;
   - Poz. 2–4 me gjatësitë;
   - brezi i plotë.
4. **Detaji i brinjës shpërndarëse** 1:10, prerje dhe plan.
5. **Tabelat:** tabela e brinjëve (tipi, l, h, poshtë, sipër majtas/djathtas, brezi i plotë, V/VRd,c), tabela e hekurit, përmbledhja dhe shënimet:
   - traveta dhe tralica;
   - mbulesa;
   - mbështetjet e përkohshme çdo ≤ 1.5–1.8 m, me ngritje l/500 [P].

---

## Rregullat për pluginin

### R-TR1 Njohja
- **Nga emri i tipit** (PLANET_SOLETAT):
  - TRAVET / ST / BLLOK / LATERO / POLIST / EPS → njëdrejtimëshe;
  - KRYQ / 2D / 50x50 → e kryqëzuar;
  - WAFFLE / KASETON → kasetonë.
- **Të dhënat** nga emri "hb+s" ose "h=": i (62.5 EPS / 50 tulla), bw (12.5 / 12).
- **Drejtimi:** nga `NJË DREJTIM`, ose hapësira më e shkurtër.

**Panelet bosh** (pa soletë në model): kati rasterizohet çdo 100 mm; zona e mbyllur nga trarët/muret që nuk del jashtë bëhet panel me traveta. Nuk mbushen
hapjet e soletave, vendi i shkallëve dhe pusi i ashensorit (rrethuar kryesisht nga mure). Konturi del nga faqet e sakta të trarëve.

**Panelet jo-drejtkëndëshe** (L, trapez, trarë të pjerrët):
- drejtimi i brinjëve = ai i shumicës së mbështetjeve (një tra i vetëm i pjerrët nuk i rrotullon travetat);
- çdo brinjë shihet më vete, nga faqja në faqe: ku mbështetet, ku është konsol dhe kush e mban;
- llogaritja dhe tabela janë për brinjën më të ngarkuar (l²/8, /11 ose /16) nga ato me dy mbështetje; numri i brinjëve = gjatësia e përgjithshme / kjo brinjë
  (rrumbullakuar lart);
- **cepi i lirë** (pjesa ku asnjë brinjë nuk ka dy mbështetje, p.sh. pranë kafazit): konsol në drejtimin më të shkurtër, deri te mbështetja ose te brinjët pingul që
  mbahen vetë, me shufrat e veta sipër ("te cepi i lirë", fusha "konsola"). Ku nuk mban asnjë drejtim: "Mbështetja e brinjëve" nuk kalon → shto tra;
- **ballkoni në L**: çdo pjesë mbahet nga mbështetja më e afërt, pa ndarje ngarkese;
- vazhdimi te trau merret me dritën e brinjës përballë, në atë vend (jo me më të gjatën e fqinjit);
- rripi më i ngushtë se një bllok me brinjët e tij (buza e soletës përtej traut) derdhet i plotë: nuk ka traveta dhe nuk është vazhdim;
- edhe paneli drejtkëndësh me një anë të mbështetur vetëm përgjysmë trajtohet kështu;
- fusha drejtkëndëshe me një kanal brenda i mban blloqet të qendërzuara, drejtimin, brinjët shpërndarëse dhe zinxhirin e kuotave si pa kanalin;
- në plan hyjnë vetëm blloqet e plota; pjesa te trau i pjerrët derdhet e plotë; shufrat priten sipas formës (paralajmërim në fletë).

**Këndi me dorë** (Plani i strukturave → soleta → karta "Këndi i travetave"):
- *Automatik*: sipas trarëve ku mbështeten; kur nuk janë paralelë, sipas hapësirës më të shkurtër;
- *Sipas aksit*, *Sipas traut / skajit* (klik), *Dy pika*, ose gradët te kutia;
- *Blloku i parë*: cepi ku nis rrjeta e blloqeve; *Në mes* i qendërzon;
- vlen për panelin e klikuar ose për gjithë soletën, dhe me një klik për panelet e njëjta në të gjitha katet;
- këndi ruhet te modeli (jo te vizatimi): dritat, hekuri, kontrolli, K-SP, K-ST, 3D/IFC dhe sasitë dalin me të. Mbetet kur ndryshon blloku ose trashësia dhe
  ndjek soletën kur ajo lëviz ose rrotullohet;
- Claude: `edit_plan` me `{"do":"joists","ids":[…],"angle":21.3 | "auto","start":[x,y] | "center","x":…,"y":…,"all_floors":true}`.

### R-TR2 Kontrollet gjeometrike
- s ≥ 4 cm (≥ 5 kur ag·S ≥ 0.25 g).
- bw ≥ max(i/8, 8 cm).
- i ≤ 15·s.
- h ≥ max(l/25, 12 cm) (l/30 me `JoistPrestressed`).
- Kur nuk plotësohen: paralajmërim.

### R-TR3 Ngarkesat
- g1 = 25·(bw·hb/i + s) + blloqet (tulla: 0.035·hb[cm] kN/m²; EPS: 0).
- G2 = 3.0 kN/m², q sipas përdorimit.
- q_r = pEd·i.

### R-TR4 Analiza
- Tra i vazhduar me mbështetjet reale, ngarkesë alternative e q-së.
- Rishpërndarja 15 % te mbështetjet e mesme.
- Mbështetjet fundore monolite: M− = max(0.25·Mspan, q_r·l²/24).
- Muri ose brezi i murit: M− = 0.15·Mspan.

### R-TR5 Poshtë
- As,req = Mspan/(0.9·d·fyd), d = h − 25 − Ø/2.
- As,shtesë = As,req − As,1 (`JoistBaseBars`).
- Zgjidhet 1 ose 2 shufra Ø10–Ø16 (≤ 2Ø14 + traveta).
- Kur s'mjafton: brinjë e dyfishtë (`T×2`) ose "✗ rrit h".

### R-TR6 Hekuri lidhës poshtë
- 1Ø12 për brinjë (≥ 0.25·As,span).
- Mbështetja e mesme: L = 2·max(lbd, 0.15·lmax).
- Skaji: lbd nga faqja + këmbë 10Ø lart.

### R-TR7 Sipër (monkona)
- As = M−/(0.9·d·fyd), d = h − 25 − Ø/2.
- 1 ose 2 shufra Ø10–Ø16 për brinjë.
- L nga faqja: 0.25·max(l_majtas, l_djathtas) te mbështetja e mesme, 0.20·l te skaji.
- Këmbë 90° poshtë në tra = h − 2c.

### R-TR8 Prerja
- VRd,c me bw, d dhe ρl të Poz. 3/4.
- Brezi i plotë = ceil((VEd,faqe − VRd,c)/q_r, blloku), kur > 0.
- Brezi i plotë kontrollohet me b = i.
- VEd > VRd,max → "✗".

### R-TR9 Brinjët shpërndarëse
- 0 kur l ≤ 4.5 m, 1 kur ≤ 6.5 m, 2 kur > 6.5 m.
- Kur `JoistPlate` (analizë si pllakë): drita ≤ 10·h.
- Gjerësia 12.5 cm; 2Ø12 poshtë, 1Ø12 sipër; ankorohen lbd në skajet.

### R-TR10 Rrjeta e shtresës
- Ø6/20 (Ø8/20 kur ag·S ≥ 0.25 g ose DCH).
- Tërthorja ≥ 0.2·(As,poshtë/i).
- Mbivendosja 30 cm.
- L Ø8/40 te trarët e skajit kur rrjeta nuk hyn në tra.

### R-TR11 Brezat e veçantë
- **Nën murin ndarës paralel me brinjët:** brinjë e dyfishtë + 2Ø12; nën murin pingul, brinjë shpërndarëse.
- **Rreth hapjes > 1 bllok:** brinjë të dyfishta anash, brinjë tërthore te skajet (llogariten vetë deri 2 m).
- **Rreth shkallës/ashensorit:** brez i plotë 50 cm, 2Ø12 poshtë dhe sipër.

### R-TR12 Ulja
- l/d × 0.8 (b/bw > 3), ρ = As/(bw·d), K sipas skemës.
- Kur nuk kalon, sipas radhës: As × ≤ 1.5, pastaj h + 5 cm (bllok më i lartë).

### R-TR13 Të kryqëzuara
- mx, my me tabelat e pllakës (njësoj si `SlabDesign`), × i për brinjë.
- Shtresa X poshtë, Y sipër.
- Brezi i plotë 50 cm rreth gjithë panelit kur VEd > VRd,c.
- Qoshet: Ø8/20 në dy drejtime, 0.2·lx.

### R-TR14 Kasetonë mbi kolona
- Koka e plotë me anë = max(l/8, 1.0 m) nga aksi.
- Shpimi në faqen e kolonës dhe te perimetri i kokës.
- Stafa Ø8/15 në brinjët e para jashtë kokës kur VEd > VRd,c.

---

## Burimet

Shënim: mjeti WebFetch ishte i bllokuar për host-et e jashtëm. Burimet u lexuan përmes përmbledhjeve të WebSearch.
EC2/EC8 janë nga teksti i kodit.

- https://moodle2.units.it/pluginfile.php/817799/mod_resource/content/1/05b%20COSTRUZIONI_CA%202025-26%20rev2.0.pdf – s ≥ 4 cm, i ≤ 15s, bw ≥ i/8 dhe ≥ 8 cm, baza 12×4×1 cm
- https://www.unife.it/ing/civile/insegnamenti/pec/materiale-didattico-fino-al-2016-17/pec-702-solai.pdf – brinja tërthore kur l > 4.5 m (Qarkorja 617/2009), As ≥ 0.07·h
- https://ediltecnico.it/predimensionamento-solaio/ – max 2Ø14, ideal 2Ø12 në brinjë 12 cm
- https://ediltecnico.it/70944/solaio-laterocemento-interventi-recupero/ – brinja shpërndarëse ("correa di ripartizione"), blloqet "me krehër", DM 1985
- https://www.zanuttaspa.it/wp-content/uploads/2017/05/9.pdf – tralica h 12.5: 2Ø5 poshtë, Ø7 sipër, Ø5 diagonale
- https://web.unica.it/unica/protected/537845/0/def/ref/MAT537844/ – shpërndarëse 20 % në shtresë, rrjetë e salduar
- https://www.infobuild.it/approfondimenti/i-blocchi-di-alleggerimento-nei-solai-secondo-le-nuove-norme-tecniche/ – blloqet jo bashkëpunuese (NTC 2018 4.1.9)
- https://www.regione.fvg.it/rafvg/cms/RAFVG/infrastrutture-lavori-pubblici/lavori-pubblici/prezzario-2025/?cod=23.3.EQ4.01 – traveta me tralicë me interaks ≤ 60 cm
- https://re.public.polimi.it/bitstream/11311/1276002/1/Cap.%208_Strutture%20di%20elevazione%20orizzontale_Puglisi.pdf – soletat horizontale
- https://www.scribd.com/document/354927608/Slabs-EC2-pdf – EC2 5.3.1(6), soletat me brinjë si pllakë
- https://standards.iteh.ai/catalog/standards/cen/618b09ce-56d4-4b4e-a6ac-e549db083f34/en-15037-1-2008 – EN 15037-1 traveta (h 60–300, i ≤ 1 m)
- https://knowledge.bsigroup.com/products/precast-concrete-products-beam-and-block-floor-systems-clay-blocks – EN 15037-3 blloqet tulle
- https://concretecentre.com/Building-Elements/Floors/Ribbed-Waffle-Slabs.aspx – kasetonë: kokat me lartësinë e brinjëve
- https://Www.Wikipedia.org/wiki/Waffle_slab – h ≈ l/25, koka ≈ l/8
- https://www.slideshare.net/slideshow/economic-concrete-frame-elements-to-eurocode-2/88044157 – The Concrete Centre, soletat me brinjë dhe kasetonët
- https://structurepoint.org/publication/html/DE-Two-Way-Joist-Concrete-Slab-Floor-Waffle-Slab-System-Analysis-and-Design-ACI-318-14-spSlab-v550/Waflle-Slab-ACI-318-14/01/01.htm – kasetonë, para-dimensionimi (ACI, dytësor)
- https://www.openprocurement.al/tenders/projekti/169813577153126proj.pdf – vizatim tenderi shqiptar: "SOL ME TRAVETA H = 30 cm", "SOL MONOLITE H = 18 cm"
- https://openprocurement.al/tenders/specifikim_teknik/169761464453064spec.pdf – specifikim shqiptar: "Soleta të armuara tip SAP", "Soleta të parapërgatitura"

Kodet (pa URL):
- EN 1992-1-1: 5.3.1(6), 5.3.2.1, 5.5, 6.2.1(4), 6.2.2, 6.4, 7.4.1, 7.4.2(2), 9.2.1.2–9.2.1.5, 9.2.5, 9.3.1.1–9.3.1.3;
- EN 1998-1: 5.4.1.2.1(3), 5.4.3.1.1, 5.10;
- NTC 2018: 4.1.9, 7.2.6;
- Qarkorja 617/2009 C4.1.9.
