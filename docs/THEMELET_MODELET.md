# Themelet – katalogu i armimit

Rregullat për radierin, gropën e ashensorit, themelet e veçuara, trarët e themelit, pilotat dhe kokat mbi pilota,
sipas EC2/EC8, EN 1536 dhe praktikës shqiptare/italiane, me shembujt që solli Urimi (Union Bank K-TH, Objekti D K.06).

Etiketat:
- [C] klauzolë kodi;
- [NDP] vlerë e rekomanduar që Aneksi Kombëtar mund ta ndryshojë;
- [P] praktikë;
- [U] e pakonfirmuar.

Gjendja: ✓ e bërë në plugin, ◦ e planifikuar.

## 1. Gropa e ashensorit (✓ `PitDesign`, fleta K-TH "GROPA E ASHENSORIT")

### Modeli
- Elementi themel ose soletë me tipin "GROPA…", "PIT", "LIFT PIT", "FOSSA" ose "UNTERFAHRT".
- Konturi është drita e gropës, kuota e konturit është faqja e sipërme e fundit.
- Trashësitë:
  - `B` = trashësia e fundit;
  - `H` = trashësia e anësoreve. Kur mungon, anësoret marrin trashësinë e fundit (`Urim.PitWall` = 0).
- Anësoret lidhin radierin me fundin e gropës. Janë më të trasha se muret e kafazit sipër (Objekti D: radier 60, fund 60, anësore 60, kafazi 30).
- Radieri sipër merr automatikisht hapjen e gropës.
- Në planin K-SP gropa del me mbushjen "kuotë tjetër", me rombin "GROPA" dhe kuotën e fundit, dhe me bllokun nën radier me vijë të ndërprerë.

### Ashensorë ngjitur
- Kur muri ndarës i kafazit e ndan gropën nga një faqe te tjetra, ai vazhdon poshtë si mur ndarës deri te fundi i gropës.
- Muri ndarës merr sythet e tij të mbyllura dhe gjatësoret në të dy faqet, të ankoruara deri te faqet e jashtme.
- Fundi llogaritet me qelizën më të madhe, jo me gjithë gropën.
- Ashensorët larg njëri-tjetrit japin gropa të veçanta. Gropat e njëjta dalin në një fletë "(×n)".

### Armimi (skema e Urimit, Objekti D K.06)

| Poz. | Shufra | Rregulli |
|---|---|---|
| 1 | U-X | U e poshtme me krahët lart dhe U e sipërme me krahët poshtë. Është e njëjta formë, e zhvendosur një Ø. Shtrihet nga faqja e jashtme e një anësoreje te tjetra. Ø ≥ max(14, Ø e radierit), hapi 15 → 12.5 → 10. Krahët dhe pjesa e mesme janë në cm të plota, që të mbledhin L. |
| 2 | U-Y | Si U-X, në shtresën e dytë. |
| 3 | Sythe të mbyllura | Në anësore, nga fundi i bllokut te faqja e sipërme e radierit. Ø12 kur anësorja ≤ 25 cm, Ø14 kur ≤ 40 cm, përndryshe Ø16. Hapi është 15 cm. |
| 4/5 | Gjatësoret X/Y | Në të dy faqet e anësoreve, brenda sytheve, me hap 20 cm. Faqja e jashtme ka gjatësore vetëm nën radier, sepse sipër saj është rrjeta e radierit. Gjatësoret janë ≥ 25 % e vertikaleve dhe ≥ 0.001·Ac. |
| (6/7) | Muri ndarës | Sythe të mbyllura dhe gjatësore në të dy faqet. Vetëm kur ashensorët janë ngjitur. |
| i fundit | Kalorës | Ø14 (ose Ø e U-ve − 4), 1 copë për 2 m² të bllokut (`Urim.PitChairArea`). Forma kapelë: këmbët 35, lartësia sa largësia ndërmjet rrjetave, sipër 50. |

### Kontrollet
- **Fundi:** q = max(100 kN/m², ΣN / A e radierit). Fundi është i ngulitur te anësoret:
  - M = ql²/12 te mbështetja dhe ql²/24 në hapësirë;
  - l = hapësira e shkurtër + trashësia e anësoreve.
- **Anësoret:** shtytja e dheut në qetësi p = K0·(γz + q), e ngulitur te radieri dhe te fundi, M = ph²/12.
- **Minimumi:** As,min sipas EC2 9.2.1.1 dhe 9.6.

### Fleta: A2 horizontale si K.06 (si fletët e tjera K-TH)
1. **Sipër:**
   - plani 1:50, me akset deri 1.2 m larg dhe flluska në të dy skajet;
   - prerjet e betonit a-a / b-b 1:50, njëra mbi tjetrën;
   - skicat e sytheve dhe të kalorësve (sythet në shkallën 1:25);
   - tabela ELEMENTI me tabelën përmbledhëse poshtë saj.
   Prerjet bien në mes të qelizës më të madhe, jo mbi murin ndarës.
2. **Poshtë:** prerjet e armimit a-a dhe b-b 1:25.
   - Nën secilën vizatohet U e saj, e shpalosur në shkallë dhe e rreshtuar me prerjen, me krahët dhe pjesën e mesme. Shënimi "sipër e poshtë: e njëjta formë" mbulon U-në e sipërme.
   - Poshtë U-së vjen gjatësorja që në atë prerje del pikë.
3. Shënimet janë të shkurtra: përshkrimi, Poz. 1–2, sythet dhe gjatësoret, kalorësit, kontrollet, radieri, fitilat, betoni i varfër. Ato shkojnë te kutia e titullit.

Kur nuk nxë në A2H (p.sh. dy ashensorë ngjitur), fleta kalon në A1, pastaj në A0.

### Etiketat
- Sythet: etiketa jashtë, sipër.
- U përgjatë prerjes: etiketa nga brenda gropës.
- U tërthore: etiketa nga poshtë.
- Gjatësoret: krehër me "nØd" vertikal.
- Radieri: shufrat e holla, me shënimin "shufrat e pllakës (K-TH-…)".

### Praktika
- Fundi ≥ h e radierit [P].
- Fitilat e kafazit nisin nga fundi i gropës me këmbë mbi rrjetën e poshtme [P].
- Shirit ndalues uji te nyja radier–gropë [P].
- Beton i varfër C12/15 10 cm, i pjerrët 45° rreth bllokut [P].
- Thellësia vjen nga EN 81-20 5.2.5.8; tipike 1.1–1.6 m [U].

## 2. Radieri (✓ rrjetat, shtesat, shpimi, kalorësit dhe detaji i skajit në K-TH)
- **Minimumi dhe maksimumi:** As,min = 0.26·fctm/fyk·b·d ≥ 0.0013·b·d (EC2 9.3.1.1 → 9.2.1.1); As,max = 0.04·Ac [C].
- **Hapi:**
  - kryesor ≤ 3h dhe ≤ 400; dytësor ≤ 3.5h dhe ≤ 450 [C];
  - nën ngarkesa të përqendruara ≤ 2h dhe ≤ 250 [C].
- **Plasaritja nga ngurtësimi:** EC2 7.3.2, k = 1.0 (h ≤ 300) … 0.65 (h ≥ 800) [C].
- **Mbulesa** (EC2 4.4.1.3(4)) [C, NDP]:
  - ≥ 40 mm mbi beton të varfër;
  - ≥ 65 mm drejt në tokë;
  - cnom ≈ 50 / 75.
- **Skaji i lirë** (EC2 9.3.1.4): U me Ø e rrjetës dhe shufra gjatësore në qoshe [C]. Kur h ≳ 600, edhe 2–4 shufra anësore [P]. ✓ detaji "DETAJ – SKAJI I RADIERIT" 1:20 (shih më poshtë).
- **Shtesat:** radieri trajtohet si soletë pa trarë e përmbysur [C]:
  - poshtë nën kolona dhe mure;
  - sipër në hapësira;
  - shiriti i kolonave = 0.25·l (Aneksi I);
  - gjysma e As brenda 0.125·l (9.4.1(2));
  - ≥ 2 shufra të vazhduara nëpër kolonë (9.4.1(3));
  - ndërprerja aℓ = d + lbd.
- **Shpimi** (EC2 6.4.4(2)): a ≤ 2d, VEd,red = VEd − ΔVEd, vRd = CRd,c·k·(100ρfck)^⅓·2d/a ≥ vmin·2d/a [C].
- **Kalorësit:** ≤ 1 m larg njëri-tjetrit; te radieri i trashë, këmbalecë Ø16–25 [P]. Union Bank: "Distanciatore Ø22 L=370", forma 40–120–50–120–40.

### Si e bën pluginu (`SlabDesign` blloku 3c + `SlabSheet`)
- **Presioni:** q = max(`SoilNetMin` = 100 kN/m², ΣNEd e kolonave në themel / A e radierit), rrumbullakosur lart në 5 kN/m².
  Radieri është soletë pa trarë e përmbysur (Aneksi I): M0 = q·l2·ln²/8, shiriti i kolonave l/4 në çdo anë, 75 % e momentit mbi
  kolonë (poshtë) dhe 55 % e hapësirës (sipër). Rrjetat e poshtme dhe e sipërme janë të njëjta, ≥ As,min (9.3.1.1).
- **Shtesat poshtë**, ndërmjet shufrave të rrjetës:
  - nën kolonat e lira, në shiritin e kolonave, 0.30·l nga faqja në çdo anë; te skaji kthehen lart;
  - nën muret, pingul me murin: M = 0.70·q·l²/8 (0.26 te muret në skaj), ≥ q·e²/2 për konsolën.
- **Shpimi nën çdo kolonë:** VEd,red = VEd − q·A(a), ku A(a) është sipërfaqja brenda perimetrit në largësinë a (0.25d … 2d,
  e mostruar brenda radierit); merret perimetri me raportin më të madh vEd/vRd, vRd = max(vRd,c, vmin)·2d/a; β = 1.15 / 1.4 / 1.5.
  Te faqja e kolonës kontrollohet VEd i plotë ≤ vRd,max. Kur nuk kalon, shtesat poshtë dendësohen deri te ρ = 0.75 %;
  pastaj del "✗ rrit h". Tabela "SHPIMI NËN KOLONAT (EC2 6.4.4)" del te fleta e rrjetës së poshtme X.
- **Kalorësit:** Ø16 kur h ≤ 80 cm, Ø20 kur ≤ 120 cm, përndryshe Ø22; këmbët 40, sipër ≥ 50, lartësia = h − 2c − 4Ø e rrjetave
  (poshtë në 10 mm); L me numër fiks (çdo 5 cm), 1 copë për `RaftChairArea` = 1 m². Dalin si rresht "kalorës" në tabelën e
  fletës së rrjetës së sipërme X.
- **Detaji i skajit 1:20** në çdo fletë të radierit: betoni i varfër C12/15 10 cm, hidroizolimi me llaç mbrojtës 5 cm,
  U-të e rrjetave me këmbët e mbivendosura, shufrat tërthore, kalorësi dhe, kur ka mur në skaj, muri me fitilat dhe stafat.
- **Preview:** `radieri` (10 kate mbi radier 100 cm, 4 × 3 hapësira, dy mure): shtesat nën kolona, shpimi me 4 tipe kolonash,
  645 kalorës Ø20.
- **Mbivendosjet** (8.7): zhvendosje ≥ 0.3·l0, α6 = 1.4 kur bashkohen 50 % [C].
- **Qoshet e brendshme:** shufrat kryqëzohen, nuk përkulen rreth qoshes; shtohen diagonale [P].

## 3. Themelet e veçuara dhe shiritat (◦)
- **EC2 9.8.2:** Fs = R·ze/zi, e = 0.15b, zi = 0.9d [C]:
  - ankorimi brenda x nga skaji, xmin = h/2;
  - shufrat përkulen lart kur lb nuk mjafton;
  - φmin = 8 [NDP].
- **Fitilat:** me këmbë mbi rrjetën e poshtme, 2–3 stafa brenda themelit [P].
- **Gjeometria:** h ≥ 50 cm [P]; mbulesa 50–75.
- **Themeli i përbashkët:** sipër, gjatësore ndërmjet kolonave; poshtë, breza tërthorë nën kolona [P].
- **Shiriti nën mur:** tërthore poshtë; gjatësore ≥ 20 % e tërthoreve [P].

## 4. Trarët e themelit dhe lidhës (◦)
- **Përmasat** (EC8-1 5.8.2) [NDP]: bw ≥ 0.25 m; hw ≥ 0.40 m (≤ 3 kate) / 0.50 m.
- **Armimi:** ρ ≥ 0.4 % sipër DHE poshtë në gjithë gjatësinë [C].
- **Pllaka si lidhëse:** t ≥ 0.20, ρ ≥ 0.2 % [C].
- **Forca lidhëse** (EC8-5 5.4.1.2): N = ±0.3 / 0.4 / 0.6·α·S·NEd për tokën B / C / D [C].
- **Stafat:** ρw,min = 0.08·√fck/fyk, s ≤ 0.75d [C].
- **T i përmbysur:** tërthoret e krahëve poshtë, stafa të mbyllura; anësore kur h ≳ 700 [P].

## 5. Pilotat (◦)
- **Llojet:**
  - me shpim, me këmishë ose bentonit, Ø600–2000;
  - CFA, Ø300–1200; kafazi futet në betonin e freskët;
  - me zhvendosje ose vidë;
  - të parafabrikuara;
  - mikropilota (Ø < 300).
- **Gjatësoret** (EC2 9.8.5, tab. 9.6N) [C]:
  - Ac ≤ 0.5 m² → 0.5 %·Ac; 0.5–1.0 m² → 25 cm²; > 1.0 m² → 0.25 %·Ac;
  - φ ≥ 16, ≥ 6 shufra, hapi i lirë ≤ 200.
- **Minimumi sipas EN 1536:** 4Ø12, hapi ≤ 400, hapi i lirë ≥ 100 [C].
- **Tërthoret** (EN 1536): Ø ≥ 6 dhe ≥ ¼·φmax [C].
- **NTC:** 0.3 % në gjithë gjatësinë; 1 % në kokë (≥ 10D).
- **Zonat kritike** (EC8-1 5.8.4): 2d nën kokë dhe 2d në të dy anët e kufirit të shtresave me ngurtësi shumë të ndryshme; ngujimi si te kolonat DCM [C].
- **Mbulesa** (EN 1536) [C]:
  - ≥ 60 kur D > 0.6 m, ≥ 50 kur D ≤ 0.6 m;
  - 75 te CFA dhe në tokë të butë;
  - 40 me këmishë të përhershme.
- **Kafazi** [P]:
  - distancues çdo 3–4 m;
  - tubat sonikë, 1 për çdo 250–300 mm të D, të paktën 3–4;
  - futja 50–100 mm në kokë, shufrat drejt lbd.

## 6. Kokat mbi pilota (◦)
- **EC2 9.8.1:**
  - modeli strut-and-tie ose përkulje;
  - tërheqëset të përqendruara ndërmjet pilotave;
  - reaksioni shpërndahet nën 45° [C].
- **Brezi efektiv:** kur hapi > 3D, vetëm brenda 1.5D nga qendra e pilotës [P].
- **Gjeometria** [P]:
  - dalja ≥ 150 mm;
  - h = 2D + 100 për D ≤ 550;
  - hapi i pilotave ≈ 3D.
- **Paraqitja sipas numrit të pilotave** [P]:
  - 1 pilotë: rrjetë sipër e poshtë dhe trarë lidhës në 2 drejtime;
  - 2 pilota: brez mbi vijën e pilotave;
  - 3 pilota: breza në 3 anët;
  - 4–6 pilota: breza në çdo vijë, rrjetë, U anësore Ø12–16/200–300.

## 7. Fletët e themelit
1. Plani i themelit.
2. Rrjetat poshtë dhe sipër, X dhe Y (✓).
3. Shtesat.
4. Prerjet tip: skaji, kolona, hapi, gropa, nyja.
5. Gropa (✓).
6. Tabela e pilotave dhe pamja e kafazit, me zonat e stafave.
7. Kokat.
8. Trarët lidhës.
9. Hidroizolimi.
10. Shënimet: C30/37, B500C, mbulesat, beton i varfër C12/15 10 cm.
