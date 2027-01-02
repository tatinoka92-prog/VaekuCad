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
- Kur pllaka e gropës është modeluar me përmasat e jashtme (më e madhe se hapja e radierit ose se kafazi mbi të), drita merret nga
  hapja e radierit, ose nga faqet e brendshme të kafazit; pjesa rreth saj janë anësoret. Del një rresht te vërejtjet e hapjes.
- Kafazi me kënd në plan: gropa ka boshtet e veta. Përmasat, U-të, sythet dhe plani 1:50 janë paralel me muret e saj.
- Trashësitë:
  - `B` = trashësia e fundit;
  - `H` = trashësia e anësoreve. Kur mungon, anësoret marrin trashësinë e fundit (`Urim.PitWall` = 0).
- Anësoret lidhin radierin me fundin e gropës. Janë më të trasha se muret e kafazit sipër (Objekti D: radier 60, fund 60, anësore 60, kafazi 30).
- Radieri sipër merr automatikisht hapjen e gropës.
- Në planin K-SP gropa del me mbushjen "kuotë tjetër", me rombin me emrin e saj (G1, G2 … – i njëjti si te fleta K-TH) dhe kuotën e fundit, dhe me bllokun nën radier me vijë të ndërprerë.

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

### Fleta: A2 vertikale (rregulli i Urimit: gropa si elementet vertikale)
1. **Sipër:**
   - plani 1:50, me akset deri 1.2 m larg dhe flluska në të dy skajet;
   - prerjet e betonit a-a / b-b 1:50, njëra mbi tjetrën;
   Prerjet bien në mes të qelizës më të madhe, jo mbi murin ndarës.
2. **Poshtë:** prerjet e armimit a-a dhe b-b 1:25, njëra nën tjetrën. Në krah të a-a: tabela ELEMENTI me përmbledhësen; në krah të b-b: skicat e sytheve dhe të kalorësve (sythet 1:25).
   - Nën secilën vizatohet U e saj, e shpalosur në shkallë dhe e rreshtuar me prerjen, me krahët dhe pjesën e mesme. Shënimi "sipër e poshtë: e njëjta formë" mbulon U-në e sipërme.
   - Poshtë U-së vjen gjatësorja që në atë prerje del pikë.
3. Shënimet janë të shkurtra: përshkrimi, Poz. 1–2, sythet dhe gjatësoret, kalorësit, kontrollet, radieri, fitilat, betoni i varfër. Ato shkojnë te kutia e titullit.

Kur nuk nxë në A2 (p.sh. dy ashensorë ngjitur), fleta kalon në A1, pastaj në A0.

### Gropa e supozuar (`CorePits`)
Kur kafazi zbret nën faqen e sipërme të radierit dhe modeli nuk ka element "GROPA…", programi supozon një gropë me dritën e
kafazit, me fund te këmba e mureve dhe me pllakë 50 cm. Tipi mban shënimin "(supozuar)" dhe del një vërejtje: thellësia dhe
trashësia duhen konfirmuar, ose gropa modelohet. Kur kafazi i ashensorit qëndron mbi radier, del vetëm vërejtja.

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
- **Presioni:** q = max(`SoilNetMin` = 100 kN/m², ΣNEd e kolonave dhe mureve në themel / A e radierit), rrumbullakosur lart në 5 kN/m². Pa forca nga MIDAS, N merret
  paraprake nga ngarkesat e planeve: `SlsFactor`·(G + Q); po ashtu forca e mureve.
  Radieri është soletë pa trarë e përmbysur (Aneksi I): M0 = q·l2·ln²/8, shiriti i kolonave l/4 në çdo anë, 75 % e momentit mbi
  kolonë (poshtë) dhe 55 % e hapësirës (sipër). Rrjetat e poshtme dhe e sipërme janë të njëjta, ≥ As,min (9.3.1.1).
- **Shtesat poshtë**, ndërmjet shufrave të rrjetës:
  - nën kolonat e lira, në shiritin e kolonave, 0.30·l nga faqja në çdo anë; te skaji kthehen lart;
  - nën muret, pingul me murin: M = 0.70·q·l²/8 (0.26 te muret në skaj), ≥ q·e²/2 për konsolën.
- **Presioni i tokës:** σ në shfrytëzim (N i `Requirement.Serve` / A) krahasohet me σ e lejuar të raportit gjeoteknik (rregulli RB-01), rreshti
  "Presioni i tokës (shfrytëzim)". Radieri mbi pilota nuk e ka këtë rresht: atje kontrollohet çdo pilotë.
- **N i kolonave** është më i madhi i të gjitha kombinimeve (`Requirement.Foot`), jo vetëm i tërmetit.
- **Shpimi i mureve:** muret që preken mes tyre dhe me kolonat e tyre (kafazi, muri i shkurtër) shpojnë bashkë, me mbështjellësen konvekse të konturit
  (6.4.2(1)). Kolona e rrotulluar dhe ajo në L ose T merret me konturin e vet, jo me kutinë rreth saj.
- **Shpimi nën çdo kolonë:** VEd,red = VEd − (ΣNEd/A)·A(a) (presioni i vërtetë, jo minimumi), ku A(a) është sipërfaqja brenda perimetrit në largësinë a (0.25d … 2d,
  e mostruar brenda radierit); merret perimetri me raportin më të madh vEd/vRd, vRd = max(vRd,c, vmin)·2d/a; β = 1.15 / 1.4 / 1.5.
  Te faqja e kolonës kontrollohet VEd i plotë ≤ vRd,max. Kur nuk kalon, shtesat poshtë dendësohen deri te ρ = 0.75 %;
  pastaj del "✗ rrit h". Tabela "SHPIMI NËN KOLONAT DHE MURET (EC2 6.4.4)" del te fleta e shtesave, ose te rrjeta e poshtme X. Me forcat e MIDAS-it β vjen
  nga momenti i kolonës (6.51), jo nën vlerat e tipit, dhe pjesa e tërmetit shumëzohet me 1.4 (EC8 4.4.2.6(8)).
- **Fundi i lirë dhe qoshja e murit** (`WallNode`): punon copa 1.5d nga nyja, perimetri U rreth fundit ose nga jashtë te qoshja, β = 1.35 / 1.20
  (DIN EN 1992-1-1/NA, 6.4.3; EC2 nuk ka vlera për to). Ngarkesa është forca e asaj cope nga MIDAS, ose presioni i tokës mbi sipërfaqen që i takon. Hekuri i
  shpimit janë shtesat pingul me murin (edhe kur muri është i pjerrët ndaj rrjetës) dhe ato te fundi. Kështu kontrollohet edhe soleta pa trarë te muret.
- **Plasaritja** (`Crack`, EC2 7.3.4, rregulli RB-11): wk ≤ 0.3 mm (0.2 kur ka ujë, 0 = pa kontroll) me ngarkesat pothuajse të përhershme (G + ψ2·Q). Momenti merret
  nga MIDAS; pa të, momenti i llogaritjes ulet me raportin e ngarkesave. Kur nuk kalon, dendësohet rrjeta ose shtesat.
- **Shtesat** (`SlabExtras`, RS-20) vihen mes shufrave të rrjetës vetëm kur betoni kalon mes tyre (≥ max(Ø; 25 mm), EC2 8.2(2)). Kur Ø20 nuk mjafton
  ose nuk nxë, provohen Ø22 dhe Ø25. Shih SOLETAT_ARMIMI.md.
- **Radieri mbi pilota** (`PileDemand`):
  - Çdo pilotë merr ngarkesën e vet: reaksionet e sustave nga MIDAS (të gjitha kombinimet, tërmeti × 1.4). Pa MIDAS, ngarkesat e planeve ndahen sipas uljes së
    pllakës mbi susta (Westergaard), me barazim të plotë të forcave dhe momenteve; kundrejt elementeve të fundme gabimi mesatar është rreth 8 %.
  - N në shfrytëzim ≤ aftësia e pilotës e raportit gjeologjik (rregulli RP-08); përndryshe "shto pilota ose zgjati".
  - Pilota e shpon radierin nga poshtë: d nga koka e saj te rrjeta e sipërme, perimetri deri në mes të rrugës për te pilota fqinje.
  - **Vendosja automatike** (`FoundRaftPiles`): dy pilota nën çdo kolonë, në vijë nën muret, rreth kafazit; grupi rritet vetëm kur pilota më e ngarkuar do të kalonte 0.9 të
    aftësisë (0.1 mbetet për shpërndarjen që jep MIDAS). Mes grupeve shtohet pilotë vetëm kur hapësira do të kalonte 8·h të radierit (deri 6.5 m). Kur kolonat duan më shumë se 5
    pilota secila, provohet rrjeta e barabartë më e rrallë që mban; ajo merret kur ka deri 20 % më shumë pilota se grupet, sepse piketohet dhe armohet më thjesht.
  - Shpimi nën kolonë: zbriten vetëm reaksionet e pilotave që janë të tëra brenda perimetrit.
- **Planet:** fleta e shtesave dhe rrjetat kanë planin në të njëjtin vend; kur tabela e shpimit do më shumë vend, e lënë të gjitha fletët e grupit.
- **Kalorësit:** Ø16 kur h ≤ 80 cm, Ø20 kur ≤ 120 cm, përndryshe Ø22; këmbët 40, sipër ≥ 50, lartësia = h − 2c − 4Ø e rrjetave
  (poshtë në 10 mm); L me numër fiks (çdo 5 cm), 1 copë për `RaftChairArea` = 1 m². Dalin si rresht "kalorës" në tabelën e
  fletës së rrjetës së sipërme X.
- **Detaji i skajit 1:20** në çdo fletë të radierit: betoni i varfër C12/15 10 cm, hidroizolimi me llaç mbrojtës 5 cm,
  U-të e rrjetave me këmbët e mbivendosura, shufrat tërthore, kalorësi dhe, kur ka mur në skaj, muri me fitilat dhe stafat.
- **Preview:** `radieri` (10 kate mbi radier 100 cm, 4 × 3 hapësira, dy mure): shtesat nën kolona, shpimi me 4 tipe kolonash,
  645 kalorës Ø20.
- **Mbivendosjet** (8.7): zhvendosje ≥ 0.3·l0, α6 = 1.4 kur bashkohen 50 % [C].
- **Qoshet e brendshme:** shufrat kryqëzohen, nuk përkulen rreth qoshes; shtohen diagonale [P].

## 3. Themelet e veçuara dhe shiritat (✓ `Footings`, fletët K-TH "THEMELET …")
- **EC2 9.8.2:** Fs = R·ze/zi, e = 0.15b, zi = 0.9d [C]:
  - ankorimi brenda x nga skaji, xmin = h/2;
  - shufrat përkulen lart kur lb nuk mjafton;
  - φmin = 8 [NDP].
- **Fitilat:** me këmbë mbi rrjetën e poshtme, 2–3 stafa brenda themelit [P].
- **Gjeometria:** h ≥ 50 cm [P]; mbulesa 50–75.
- **Themeli i përbashkët:** sipër, gjatësore ndërmjet kolonave; poshtë, breza tërthorë nën kolona [P].
- **Shiriti nën mur:** tërthore poshtë; gjatësore ≥ 20 % e tërthoreve [P]. Mjeti e bën aq të gjerë sa kolonat e murit të rrinë mbi të me 10 cm anash; kur një kolonë del jashtë themelit të vizatuar, del paralajmërim.

### Si e bën plugini (`Rules/FootingDesign.cs`)
- **Njohja** (`Footings.Normalize`):
  - themeli me kontur, pa radier në emër, me 1–4 kolona mbi të: "themel" kur emri ka VEÇUAR/PLINT/FOOTING/PAD/THn ose sipërfaqja ≤ 40 m²;
  - themeli nën mure pa kolona: "shirit" kur emri ka SHIRIT/STRIP/WALL FOUNDATION ose L ≥ 2.5·B; nga Revit edhe `WallFoundation`;
  - trarët në nivelin e themelit (≤ maja e themeleve + 10 cm), jo mbi radier: "lidhës", marka TLn në fletët K-B.
- **Tipi:** i veçuar, i përbashkët (2+ kolona, akset u përgjatë rreshtit të kolonave), ekscentrik (kolona > 0.1·B nga qendra), shirit.
  Themelet ortogonale vizatohen në akset X/Y të planit.
- **Toka** (EC7 6.5.2, Aneksi D): σ = (NEd/1.40 + G + Gdheu)/A′, A′ = (B − 2eB)(L − 2eL); σlej = `SoilAllow` (200 kN/m²), dheu 18 kN/m³
  mbi themel deri te kuota `GroundLevel` (−0.15).
- **Themeli ekscentrik me tra balancues:** kur ka tra lidhës nga kolona drejt kolonës së brendshme, l ≥ 2e dhe ≥ 1.5 m:
  R = N·l/(l − e) me presion të njëtrajtshëm; trau merr M = N·e te themeli (linear deri në 0 te kolona tjetër) dhe V = N·e/(l − e).
- **Momenti i kolonës** (`FootStates`, rregulli RB-02): me rezultatet e MIDAS-it themeli merr N, M dhe V të çdo kombinimi te fundi i tij (M + V·h). Pjesa e tërmetit
  shumëzohet me γRd·Ω (EC8 4.4.2.6; Ω = MRd/MEd e kolonës ≤ q). Dalin presioni me A′, përmbysja (e ≤ B/3, tërmeti 0.45·B), përkulja, prerja dhe shpimi me β e vërtetë.
  Zgjedhja "vetëm N" vlen kur momentin e mbajnë trarët lidhës. Momentet dalin te tabela e fletës (Mu / Mv).
- **Rrëshqitja** (RB-12, EC7 6.5.3, EC8-5 5.4.1.1): prerja e kolonave te këmba, me tërmetin × γRd·Ω, kundrejt µ·(N + G); µ = tan δk/γ = 0.40
  (nga raporti gjeoteknik), rezistenca e tokës anash nuk merret. Themeli me trarë lidhës: pjesa që mbetet u shtohet si tërheqje trarëve të tij.
  Themeli pa trarë: "nuk kalon".
- **Trarët lidhës dhe trarët e themelit** armohen pas kolonave: forca e tyre varet nga aftësia e kolonës (EC8 4.4.2.6), pra nga shufrat që kolona ka në fund.
- **Ankorimi i shufrave poshtë** (EC2 9.8.2.2): Fs = R·ze/zi për çdo x nga h/2 deri te prerja 0.15c brenda faqes, kundrejt copës x − c me këmbën lart.
- **Përkulja:** profili numerik i presionit minus ngarkesa e kolonës, momenti 0.15c brenda faqes (EC2 9.8.2.1), As ≥ As,min,
  shufrat Ø12…Ø25 me hap 10–20 cm (rrumbullakosur poshtë në 2.5 cm); rrjeta e sipërme kur ka tërheqje sipër ose h ≥ 1.0 m (Ø12/20).
- **Prerja:** një-drejtimëshe në d nga faqja, VRd,c (EC2 6.2.2).
- **Shpimi** (EC2 6.4.4(2)): perimetri i kontrollit me qoshe të rrumbullakosura në a ≤ 2d, i prerë nga skajet e themelit; zbritet reaksioni
  i tokës brenda tij (prerja e poligonit); β = 1.15 / 1.4 / 1.5; te faqja e kolonës vEd ≤ vRd,max.
- **Fitilat:** me këmbë mbi rrjetën e poshtme; pjesa e drejtë ≥ lbd në shtypje (EC2 8.4.4, me σsd = fyd·As,req/As,prov) brenda
  h − c − Øu − Øv; 2 stafa të mbyllura brenda themelit.
- **Shiriti:** tërthoret U me momentin e konsolit, gjatësoret ≥ 20 % e tërthoreve në copa ≤ 12 m me mbivendosje. Boshti i tij është ai i murit, edhe kur shiriti është më i gjerë se i gjatë.
- **Shiriti me forcat e MIDAS-it** (`WallDemand.Feet`, `StripSoil`): N, M në planin e murit dhe V i çdo kombinimi, te fundi i shiritit (M + V·h), pjesa e tërmetit × 1.4 (themel i
  përbashkët, EC8 4.4.2.6(8)). Çdo copë muri deri 8 m me kolonat e saj punon si trup i ngurtë mbi pjesën e vet të shiritit, e zgjatur deri h përtej skajit (45°): σ = (N + G)/(B′·L′),
  L′ = L − 2e, kundrejt σlej (tërmeti × 1.40); përmbyset kur L′ < L/3 (tërmeti L/10). Pjesa përtej murit armohet edhe për së gjati si konsol. Momenti jashtë rrafshit të murit dhe ai i
  kolonave pingul me të nuk u jepen shiritit (i mbajnë pllaka e dyshemesë ose trarët lidhës): thuhet te kontrollet. Rregulli RB-02 "vetëm N" vlen edhe këtu. Pa MIDAS mbetet aftësia e
  tokës, me paralajmërimin "Pa N te muri". Mjeti "nën mur" i gjen përmasat me po këtë llogaritje: kur muri e përmbys shiritin, ai zgjatet përtej murit bashkë me lartësinë; kolona e
  qoshes i takon shiritit që e ka nën vete.
- **Grupimi:** themelet e njëjta (edhe të rrotulluar 90/180/270°, ±1 cm) dalin një herë "THn (×n)"; shiritat "TSn (×n)".

### Fletët K-TH të themeleve (A2 horizontale)
- Për çdo tip: plani 1:25 me rrjetën e poshtme, copat e trarëve lidhës, akset me rrathë, kuotat (faqe, akse, gjithsej) dhe vijat e prerjes;
  prerja a-a (dhe b-b kur themeli s'është simetrik) 1:25 me betonin e varfër, dheun, fitilat, stafat, nivelet dhe trarët lidhës.
- Shiritat: prerja tip 1:20 me murin, tërthoret U dhe gjatësoret.
- Tabelat: themelet e veçuara (B×L×h, kolona, N, σ/σlej, armimi, V/VRd, shpimi), shiritat, hekuri dhe përmbledhja.
- Tipet mbushin fletën me rreshta (më të lartët së pari), kështu 8 tipe dalin në 4 fletë A2H.
- Plani K-SP i themelit: themelet me ngjyrën e themelit dhe një romb THn / h ose TSn / h për secilin.

## 4. Trarët e themelit dhe lidhës (✓ lidhësit, trau balancues dhe T i përmbysur)
- **Përmasat** (EC8-1 5.8.2) [NDP]: bw ≥ 0.25 m; hw ≥ 0.40 m (≤ 3 kate) / 0.50 m.
- **Armimi:** ρ ≥ 0.4 % sipër DHE poshtë në gjithë gjatësinë [C].
- **Pllaka si lidhëse:** t ≥ 0.20, ρ ≥ 0.2 % [C].
- **Forca lidhëse** (EC8-5 5.4.1.2): N = ±0.3 / 0.4 / 0.6·α·S·NEd për tokën B / C / D [C].
- **Stafat:** ρw,min = 0.08·√fck/fyk, s ≤ 0.75d [C].
- **T i përmbysur:** tërthoret e krahëve poshtë, stafa të mbyllura; anësore kur h ≳ 700 [P].

### Si e bën plugini (`Footings.Ties` + fletët K-B)
- Çdo tra lidhës merr kërkesën: N = `TieCoef`·α·S·NEd,mes (toka C: 0.4·0.25·1.15) e ndarë sipër/poshtë, jo nën ρ = 0.4 % sipër dhe poshtë
  (minimumi dhe nevoja nuk mblidhen); trau balancues edhe M = N·e (sipër te themeli ekscentrik) dhe V = N·e/(l − e).
- N nuk është më e vogël se prerja që themeli nuk e mban me fërkim (RB-12), e ndarë te trarët e tij.
- Kërkesa e MIDAS-it ruhet më vete (`MidasReq`) dhe merret më e madhja; thirrjet e përsëritura nuk i mbledhin kërkesat.
- Kontrollet: bw ≥ 25 cm, h ≥ 40/50 cm, μ ≤ 0.295 te trau balancues.
- Trarët dalin në fletët K-B me markat TLn, me armimin si trarët e tjerë (copat çdo dy akse, stafat e mbyllura). Mbështetjet janë kolonat
  mbi themelet: kolona nis nga maja e traut, prandaj njihet edhe pse nuk vjen nga poshtë.

### Trarët e themelit, T i përmbysur (`GroundBeams` + `Footings.Strip` + fletët K-B dhe K-TH)
- **Njohja:** trau mbi një pllakë themeli me krahë ≤ 1.5 m nga faqja e tij, ose trau pa pllakë ku mbështeten kolona pa themel tjetër.
  Emrat LIDHËS / BALANCUES / TIE / STRAP mbeten trarë lidhës. Pllaka e gjerë mbetet radier.
- **Forcat:** skarë mbi tokë elastike (Winkler). Çdo linjë ndahet në copa 10 cm; kolona te kryqëzimi ndahet ndërmjet dy linjave që ulja të
  jetë e njëjtë, dhe sipërfaqja e përbashkët e krahëve numërohet një herë. Merret mbështjellësja për ks × 0.5, 1 dhe 2
  (`SoilKs` = 20 MN/m³, rregulli RB-10; vlera e saktë vjen nga raporti gjeoteknik). N merret nga NEd i MIDAS-it; pa të, 1.5·(G + ψ2·Q).
- **Brinja:** armohet si tra i kthyer përmbys: hekuri i vazhduar dhe shtesat poshtë te kolonat, shufrat e hapësirës sipër, ρ ≥ 0.4 % kudo,
  stafat e mbyllura deri te hekuri i krahut, mbulesa e themelit. Markat TT1, TT2…
- **Krahu:** konsol nga faqja e brinjës me presionin më të madh; U tërthore poshtë, gjatësoret ≥ 20 %. Markat TSn, prerja tip 1:20 me brinjën.
- **Kolona:** fitilat zbresin deri te hekuri poshtë i krahut.
- **Kontrollet:** VRd,max (cotθ = 1), μ ≤ 0.295, ngritja nga toka, σ ≤ σlej, dhe të gjitha kontrollet e trarëve me sipër ↔ poshtë të kthyera.
- **Kufijtë:** nuk përfshihen përmbysja dhe forcat e kapacitetit nga tërmeti (EC8-1 4.4.2.6, 5.8.1), as përdredhja te kryqëzimet; linjat me
  lartësi të ndryshme armohen pa u kthyer përmbys, me kërkesat më të mëdha.

## 5. Pilotat (✓ `PileDesign`, fletët K-TH "PILOTAT …")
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
- **NTC:** 0.3 % në gjithë gjatësinë; 1 % në kokë (≥ 10D) [U]: në plugin është opsionale (`PileHeadRho`, `PileLowRho` = 0).
- **Zonat kritike** (EC8-1 5.8.4): 2d nën kokë dhe 2d në të dy anët e kufirit të shtresave me ngurtësi shumë të ndryshme; ngujimi si te kolonat DCM [C].
- **Mbulesa** (EN 1536) [C]:
  - ≥ 60 kur D > 0.6 m, ≥ 50 kur D ≤ 0.6 m;
  - 75 te CFA dhe në tokë të butë;
  - 40 me këmishë të përhershme.
- **Kafazi** [P]:
  - distancues çdo 3–4 m;
  - tubat sonikë, 1 për çdo 250–300 mm të D, të paktën 3–4;
  - futja 50–100 mm në kokë, shufrat drejt lbd.

### Si e bën plugini
- **Njohja** (`PileDesign.Normalize`):
  - pilotë është kolona ose themeli pa kontur me emrin PILOT, PILE, PALO, MIKROPILOT ose marka PLn;
  - nga MIDAS, edhe kolona pa emër krejt nën nivelin më të ulët (> 2 m);
  - koka është themeli me kontur që ka pilota nën të, me emrin KOKË/PILE CAP/PLINT ose ≤ 80 m²;
  - radieri mbi pilota mbetet radier, pilotat dalin nën të;
  - nga Revit, edhe pilotat si familje themeli dhe cilindrat brenda familjes së kokës (`revit/vk_cadexport.cs`).
- **Gjatësoret:** As = max(As,min, As i MIDAS-it, tërheqja); Ø më i vogël nga 16/18/20/22/25/28 që nxë hapin e lirë 100…200
  (60 kur D < 450), numri çift. Nën zonën e kokës (10D) vazhdon gjysma kur mjafton (≥ 6 shufra, hapi ≤ 200).
- **Kafazi:** copa të barabarta ≤ 12 m, mbivendosja ≥ l0 (të gjitha në një prerje, α6 = 1.5); sipër drejt lbd në kokë, me këmbë
  kur koka nuk mjafton; poshtë deri te maja − mbulesa 75.
- **Spiralja:** Ø8/10/12 sipas D (≥ φ/4); në zonën kritike 2D nën kokë hapi ≤ min(8φ, 175, D0/2) në 2.5 cm; jashtë ≤ min(20φ, D, 400, 250).
- **Unazat** Ø16/Ø20 çdo 2.5 m, distancuesit 4 copë në nivel çdo 3 m, tubat sonikë Ø50 (2 deri Ø60, 3 deri Ø120, pastaj 4).
- **NRd** = Ac,red·fck/(γc·kf) + As·fyd me diametrin e reduktuar (EC2 2.3.4.2) dhe kf = 1.1; aftësia nga terreni jepet nga raporti gjeoteknik (RP-08) dhe krahasohet me N në shfrytëzim.
- **Këmba te koka:** del jashtë kafazit, 15Ø; te koka e ngushtë (p.sh. 90 cm mbi Ø60) shkurtohet që të mbetet 5 cm brenda betonit, jo më pak se harku + 5Ø.
- **Grupimi:** pilotat me të njëjtin D, gjatësi, kokë dhe armim janë një tip PLn (×n).

### Fleta K-TH e pilotave (vertikale: A2 → A1; një tip i vetëm edhe A3 kur nxë)
- Pilota është element vertikal, prandaj fleta është vertikale si te kolonat. Deri 3 tipe në një A2: pamja, prerja nën të, tabelat në
  brezin e poshtëm. Me 3 tipe pamja ndërpritet në pjesën e njëtrajtshme, vetëm sa të nxërë brezi i tabelave.
- Për çdo tip: pamja 1:50 me copat e kafazit, spiralen zig-zag, unazat, kuotat (sipër kokës, fundi, maja), zinxhirët e zonave
  të spirales dhe të copave me l0, ankorimin në kokë; prerja 1-1 (dhe 2-2 kur gjysma vazhdon) 1:20.
- Tabela e pilotave (marka, n, Ø, L, koka, maja, gjatësoret, spiralja, NEd/NRd), tabela e hekurit dhe përmbledhja, shënimet.

## 6. Kokat mbi pilota (✓ `CapDesign`, fletët K-TH "KOKAT MBI PILOTA …")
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

### Si e bën plugini
- **Reaksionet:** koka e ngurtë, N i kolonave + pesha ×1.35, me ekscentricitetin nga qendra e pilotave; me MIDAS edhe momenti i kolonës dhe N, M, V i murit (në planin e tij) për çdo kombinim. Koka me 1 pilotë ose
  me pilotat në një rresht nuk e mban momentin pingul me rreshtin: del paralajmërim "shto tra lidhës".
  Vendi i ngarkesës është qendra e forcave të kolonave dhe të mureve mbi kokë (pa forca: e sipërfaqeve të tyre); nga muri që vazhdon mbi kokën tjetër merret
  vetëm pjesa mbi këtë kokë, dhe një pilotë e vetme nën mur sheh vetëm zhvendosjen pingul me murin. Pilotat josimetrike llogariten me boshtet kryesore të grupit.
- **Shtylla–tërheqëse:** z = 0.9d, H = R·l/z për çdo pilotë; θmin ≥ 40° (përndryshe "rrit h").
- **Brezat** mbi vijat e pilotave (tolerancë 0.3D), gjerësia ≤ 1.5D, Ø 16/20/25/28/32, hapi 7.5…15 cm; 3 pilota: brezat anësore
  me ekuilibrin e nyjës; brezat paralelë dalin të njëjtë.
- **As,min** (9.2.1.1) për çdo drejtim me brezat dhe rrjetën jashtë tyre; drejtimi pa breza merr rrjetë më të dendur.
- **Rrjeta** U Ø16/20 poshtë (vetëm jashtë brezave) dhe sipër, kurora anësore e mbyllur Ø12/20.
- **Kontrollet:** nyjet (EC2 6.5.4), prerja te faqja e kolonës me β = av/2d (6.2.2(6)), dalja ≥ 150, hapi i pilotave ≥ 2.5D.
- **Grupimi:** kokat e njëjta (±10 mm, rrotullimet 0/90/180/270, i njëjti armim) janë një tip KKn (×n), me vlerat e kokës më të ngarkuar.

### Fleta K-TH e kokave (A2 horizontale → A1)
- Për çdo tip: plani 1:25 me rrjetën e poshtme, brezat dhe etiketat, kuotat e konturit dhe të pilotave, prerjet a-a dhe b-b 1:25
  me U-të, kurorën, pilotat e prera me gjatësoret deri te ankorimi dhe fitilat e kolonës.
- Tabela e hekurit, përmbledhja, tabela "KONTROLLI I KOKAVE" (n, pilotat, h, θmin, R max, nyja, V/VRd) dhe shënimet.
- **Plani K-SP** i nivelit më të ulët: pilotat me vijë të ndërprerë dhe kryq, marka PLn një herë për kokë, kokat me rombin KKn / h.
- **Preview:** `pilotat` (7 kate, 15 koka me 1/2/3/4/6 pilota Ø60/Ø80 deri −18.00 dhe −21.00): 5 tipe pilotash, 5 tipe kokash, 19 t hekur.

Dy koka me dy pilota hyjnë në të njëjtin A2: secila në rreshtin e vet (plani, a-a, b-b), kurse tabela e hekurit,
përmbledhësja dhe kontrolli dalin krah njëra-tjetrës në fund të fletës.

### Pllaka e kafazit mbi pilota (dhe çdo pllakë e vogël themeli)
Kur radieri i katit është vetëm një pllakë e vogël (deri 9 m, nën 1/5 e planit), fleta nuk vizaton gjithë katin: një A2 i vetëm
"ARMIMI I PLLAKËS SË KAFAZIT" në 1:25 me rrjetën e poshtme dhe të sipërme (X dhe Y bashkë), aksin më të afërt në çdo drejtim,
kuotat aks–faqe–faqe dhe qendrat e pilotave, detajin e skajit, shpimin dhe tabelat. Shkalla me dorë te dritarja vlen si te fletët e tjera.

## 7. Fletët e themelit
1. Plani i themelit.
2. Rrjetat poshtë dhe sipër, X dhe Y (✓).
3. Shtesat. Detaji që nuk nxë te fleta e vet (shtesat nën kolonat, skaji) kalon te vendi bosh i një plani tjetër të radierit, më parë te rrjeta e poshtme; te fleta e shtesave shkruhet "Detaji i shtesave nën kolonat: fleta K-TH-01". Vetëm kur nuk ka vend askund del në fletën e vet më të vogël.
4. Prerjet tip: skaji, kolona, hapi, gropa, nyja.
5. Gropa (✓).
6. Tabela e pilotave dhe pamja e kafazit, me zonat e stafave (✓).
7. Kokat (✓).
8. Trarët lidhës.
9. Hidroizolimi.
10. Shënimet: C30/37, B500C, mbulesat, beton i varfër C12/15 10 cm.
