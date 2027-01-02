# Katalogu i armimit të soletave (EC2/EC8, praktika italiane dhe shqiptare)

Ky katalog përmbledh kërkimin për të gjitha mënyrat e armimit të soletave: soleta të plota në një dhe dy drejtime, pa
trarë, transferuese, konsola, hapje, me brinjë, me traveta, të parafabrikuara, të paranderura, radier, soleta mbi
tokë, shkallë dhe diafragma. Rregullat R1–R62 janë gati për kod. Kolona **Plugin** tregon çfarë bën sot `VKSOLETE`:

- ✔ e zbatuar;
- ◐ pjesërisht ose vetëm si shënim në fletë;
- — ende jo.

Etiketat e burimit:

- **[EC2 …], [EC8 …], [NTC …]**: vlerat e rekomanduara të EN 1992-1-1:2004+A1:2014, EN 1998-1:2004 dhe NTC 2018.
  Aneksi Kombëtar mund t'i ndryshojë.
- **[P]**: praktikë, jo kod. Në plugin janë të ndryshueshme te `Urim`.

Kujdes: kërkimi nuk arriti të hapte tekstin e kodeve. Vlerat janë nga njohja e EN 1992-1-1 dhe nga burime dytësore
(leksione, manuale programesh, shembuj të zgjidhur). Para përdorimit në një projekt kontrollohen me tekstin e kodit,
sidomos:

- përqindjet e Aneksit I;
- ndërprerja e thjeshtuar (R13);
- mbivendosja e rrjetave (R10);
- kalorësit (R33);
- vlerat e soletës transferuese (R36–R51).

---

## 1. Soleta e plotë në një drejtim (mbi trarë ose mure)

- **Shtresat:**
  - B1 (poshtë, e jashtme): shufrat kryesore në drejtimin e dritës.
  - B2: shpërndarëset, ≥ 20% e kryesoreve (R3).
  - T1: shufrat sipër mbi mbështetjet, pingul me mbështetjen.
  - T2: shpërndarëset sipër, Ø6–8/25–30.
- **Përmasat tipike [P]:**
  - h = 12–25 cm;
  - kryesoret Ø8–Ø16/10–25;
  - shpërndarëset Ø6–Ø10/20–30;
  - minimumi Ø8 për kryesoret.
- **Mbështetja anësore:**
  - ≥ 50% e shufrave të hapësirës hyjnë në mbështetje (R11);
  - shufrat e poshtme shtrihen deri te faqja e largët − shtresa mbrojtëse;
  - shufrat sipër marrin 15% të momentit të hapësirës, me gjatësi ≥ 0.2·l, dhe ankorohen poshtë në tra ose në mur (R12).
- **Mbështetja e brendshme:**
  - shufrat e poshtme kalojnë ≥ 10Ø përtej faqes, ose vazhdojnë;
  - shufrat sipër ndjekin mbështjellësen e zhvendosur + lbd (R13), me të paktën 25% të momentit të hapësirës (R12).
- **Mbivendosjet:** shufrat e poshtme bashkohen mbi ose pranë mbështetjeve, ato sipër pranë mesit të hapësirës, të
  zhvendosura (R9).

## 2. Soleta e plotë në dy drejtime

- **Shtresat:**
  - poshtë: B1 = drita e shkurtër (d më i madh), B2 = drita e gjatë;
  - sipër: pingul me çdo mbështetje.
- **Hapat:** të dy drejtimet janë "kryesore": s ≤ min(3h, 400); te momentet maksimale 2h/250 (R4).
- **Shiritat [P]:** shiriti i mesit (¾ e gjerësisë) për momentin e plotë; shiritat anësorë (⅛) me As,min.
- **Qoshet** me ngritje të penguar: armim në qoshe (R15), ose shufra diagonale sipër + shufra poshtë pingul me
  diagonalen.
- **Skajet e lira:** U me këmbë 2h dhe shufra gjatësore në qoshet e U-së (R16).
- **Ngujimi i pjesshëm** në të gjitha brinjët: L sipër 25% (15% në skaj), gjatësi 0.2·lx (R12).
- **Përmasat tipike [P]:**
  - Ø8–Ø12/15–20;
  - h ≈ lx/35–40;
  - momentet nga tabelat (Czerny/Bares, BS 8110 tab. 3.14) ose FE.
- **Plugin:**
  - shpërndarja Marcus/Grashof (α = 5 / 2 / 1, konsoli 48) dhe momentet pl²/8, /11, /16;
  - rrjeta nga tra në tra në të dy shtresat;
  - shtesat sipër 0.25·ln nga faqja;
  - U te skajet e lira dhe te hapjet.

## 3. Soleta pa trarë (flat slab / flat plate) — ✔ në plugin

- **Shiritat (Aneksi I, R17):**
  - shiriti i kolonave = lx/4 në çdo anë të aksit të kolonave (lx = drita më e shkurtër);
  - shiriti i mesit = pjesa tjetër.
- **Momentet (plugin):**
  - M0 = p·l2·ln²/8 në secilin drejtim, ln = max(0.65·l1, l1 − c);
  - hapësira e skajit: −0.70 / +0.52 / −0.26 M0;
  - shiriti i kolonave merr 75% të negativit dhe 55% të pozitivit (`FlatColNeg`, `FlatColPos`);
  - shiriti i mesit merr pjesën tjetër.
- **Armimi tipik:**
  - poshtë: rrjetë e njëtrajtshme (≥ As,min), me shtesa në shiritin e kolonave kur duhen;
  - sipër: rrjetë e lehtë (Ø8–10/20–25) + shtesa Ø12–Ø20/10–15 mbi kolonat.
- **Shtesat sipër mbi kolonat (plugin):**
  - të njëtrajtshme në shiritin e kolonave, kështu gjysma bie brenda 0.125·l në çdo anë (R18);
  - shtrihen 0.30·l nga faqja (`FlatReach`);
  - vendosen ndërmjet shufrave të rrjetës, me një ose dy shufra në çdo hap.
- **Shtesat sipër mbi muret (plugin):**
  - pingul me murin në gjithë gjatësinë e tij, 0.30·l nga faqja në çdo anë; M = 0.70·q·l²/8, ose 0.26·q·l²/8 kur njëra anë është skaj;
  - te skaji i lirë muri shpon soletën si kolonë: shtesat kalojnë gjysmën e shiritit të kolonave përtej tij dhe një grup shkon edhe përgjatë murit;
  - mbi derën mes dy mureve në të njëjtin aks shkon një grup i vetëm, që hyn te të dy muret;
  - te qoshet, T dhe aty ku muri takon kolonë nuk ka grup përgjatë murit.
- **Integriteti (R19):**
  - ≥ 2 shufra poshtë nëpër çdo kolonë në çdo drejtim (9.4.1(3));
  - plugin-i kërkon edhe ΣAs·fyk ≥ VEd në situatën e jashtëzakonshme (G + 0.3Q, fib MC2010 7.3.5.6);
  - kur rrjeta nuk mjafton, shton "shufra integriteti" Ø ≥ 12, me gjatësi kolona + 2·max(l0, lbd).
- **Kolonat anësore dhe të qoshes:**
  - Mt ≤ 0.17·be·d²·fck (R20, —);
  - U në skajin e lirë, me shufrat sipër të mbivendosura në U (në plugin: këmbët e rrjetës).
- **Shpimi (R21, R52–R60) ✔:**
  - u1 në 2d; β = 1.15 / 1.4 / 1.5;
  - **momenti i vërtetë i kolonës** (`SlabActs`, rregulli RS-13 `PunchMoment`): me rezultatet e MIDAS-it V dhe M dalin nga ndryshimi mes majës së kolonës
    poshtë dhe këmbës së asaj sipër katit, për çdo kombinim. β = 1 + k·MEd·u1/(VEd·W1) (6.39) me W1 të perimetrit të vërtetë (skaji, qoshja, hapjet) dhe
    momentin rreth qendrës së tij; merret më e madhja me vlerën e thjeshtuar. Tërmeti: momenti × q (zhvendosjet e plota, EC8 5.7), por jo mbi atë që
    mban hekuri i soletës në c + 3h. Zgjedhjet: "× q" (vetvetiu), "si në analizë", "vetëm 1.15/1.4/1.5";
  - shenja e momentit të kolonës lexohet nga rasti i erës në vetë rezultatet (`ForceDesign.Turns`); kur nuk ka erë provohen të dyja anët;
  - vRd,c me ρl nga hekuri sipër te kolona, vRd,max te u0.
- **Para kunjave:**
  - plugin-i dendëson shtesat mbi kolonë deri në ρl = 0.75% (`PunchRhoMax`), siç bëhet zakonisht në Shqipëri;
  - kunjat me kokë në shina (ETA) vendosen vetëm kur kjo nuk mjafton;
  - në plan: shina nga faqja e kolonës, kunjat si rrathë të mbushur, etiketa SHn;
  - tabela "KONTROLLI I SHPIMIT (EC2 6.4)" del në fletën e rrjetës së sipërme X.
- **Drita/lartësia (R30) ✔:** K = 1.2, drita më e madhe; × 8.5/l mbi 8.5 m; paralajmërim kur kalohet.
- **Kapitelet dhe pllakat e trashësimit (R61) ✔:**
  - thellësia ≥ h/4, përmasa në plan ≥ l/3; atëherë shiriti i kolonave = gjerësia e pllakës (EC2 I.1.2(2));
    përndryshe pllaka merret vetëm për shpimin;
  - shtesat sipër: d + hD mbi pllakë, d e soletës te skaji i saj (momenti atje), kalojnë skajin me lbd;
  - pllaka ka rrjetën e vet poshtë me As,min dhe këmbë lart (U);
  - kapiteli: vetëm pjesa brenda konit 45° (lH ≤ hH); drita ln matet nga faqja e tij;
  - shpimi: lH < 2hH → vetëm jashtë kokës, rcont = 2d + min(0.56√(l1·l2), 0.69·l1) (6.36–6.37), te rrethi 2d + lH + c/2;
    lH ≥ 2hH → edhe brenda me dH = d + hH; vRd,max te faqja e kolonës me lartësinë e plotë;
  - në plan: konturi i fshehur, brinjët e piramidës, etiketa KPn; në fletën K-S detaji 1:25 i prerjes nëpër kolonë.
- **Hapjet brenda 6d nga kolona** zvogëlojnë u1 (R62, —).
- **Zjarri (EN 1992-1-2 tab. 5.9), hs/a në mm:** REI60 = 180/15, REI90 = 200/25, REI120 = 200/35.

## 4. Soleta transferuese — ✔ në plugin

Soleta mban kolona ose mure që nuk vazhdojnë poshtë. Plugin-i e njeh vetë: kolona sipër soletës pa kolonë poshtë
(`OnSlab`), ose tipi "Transfer…". Kolona e transferuar vizatohet me kryq në plan.

- **Trashësia [P]:**
  - ≈ l/8–l/12 për ngarkesa nga shumë kate, ≥ 60 cm;
  - kur drita/h < 3, soleta punon si element i thellë: shirita–tirantë (6.5) ose FE 3D, dhe armim sipas 9.7 / J.3.
- **Analiza [P]:**
  - pllakë e trashë (Mindlin) ose elemente 3D, me ngurtësi të plasaritur;
  - kolonat poshtë me ngurtësinë e tyre reale;
  - dy raste ndërtimi:
    - soleta mban gjithçka;
    - katet sipër ndihmojnë me efekt harku.
- **Rrjetat:**
  - në çdo faqe dhe drejtim ≥ As,min dhe ≥ 0.1% Ac, ≥ 150 mm²/m (9.7, R41) ✔;
  - kundër plasaritjes së hershme: R42 (—);
  - plugin-i përdor diametrat `TransferDia` = Ø16–Ø32.
- **Brezat poshtë nën kolonat e transferuara (R40) ✔:**
  - gjerësia c + 2d, e prerë te skaji i soletës;
  - momenti 0.8·P·a·b/l ndërmjet mbështetjeve në drejtimin ku kolona bie ndërmjet tyre (`TransferBandFactor`);
  - P ndahet në të dy drejtimet kur kolona është në mes të panelit;
  - shufrat ankorohen lbd përtej faqes së brendshme të kolonës mbajtëse (nyja e tirantit);
  - reaksionet P·b/l dhe P·a/l u shtohen kolonave mbajtëse për shpimin.
- **Sipër:**
  - rrjetat T1/T2;
  - shtesa mbi kolonat mbajtëse (0.5·At brenda 0.125·l, ose sipas FE).
  - Nën kolonën e transferuar faqja sipër është e shtypur, ndaj nuk duhet brez sipër.
- **Prerja në brez (6.2) ✔:**
  - V = reaksioni më i madh;
  - kur V > VRd,c, stafa të mbyllura (Ø, hapi, numri i degëve) në shënimet e fletës;
  - paralajmërim kur V > VRd,max.
  - Afër mbështetjes lejohet β = av/2d për 0.5d ≤ av ≤ 2d, por gjithmonë VEd ≤ 0.5·bw·d·ν·fcd.
- **Shpimi:**
  - te kolonat mbajtëse, si te soleta pa trarë ✔;
  - nën kolonën e transferuar: VEd = P, ρl nga hekuri poshtë mbi c + 3d ✔;
  - kolonat shumë afër njëra-tjetrës: R44 (—).
- **Shufra mbi Ø32:** pa mbivendosje (përveç kur seksioni ≥ 1 m ose σs ≤ 0.8·fyd), ankorim i drejtë ose me kokë,
  armim sipërfaqësor (R43, R50).
- **Faqet anësore:**
  - U Ø16–Ø20/15–20, të mbivendosura l0 me të dy rrjetat;
  - shufra horizontale Ø12–Ø16/20–30;
  - për h > 1.2–1.5 m, rrjetë në mes të lartësisë Ø12–Ø16/30.
- **Shufrat e pritjes së kolonave të transferuara:**
  - zbresin deri te rrjeta e poshtme me këmbë 90° (ose kokë), të lidhura me të;
  - ankorimi në shtypje është i drejtë (lakimi nuk llogaritet);
  - stafat e kolonës vazhdojnë 2–3 rreshta në soletë.
- **Ndërtimi [P]:**
  - betonim në shtresa (2 × 0.6–1.0 m), me kontrollin e sipërfaqes së ndërprerjes (R45);
  - temperatura ≤ 70 °C dhe ΔT ≤ 20 °C (R46);
  - këmbalecë çeliku (L50–L80 ose Ø20–Ø25) çdo 1.0–1.5 m për rrjetën e sipërme.
- **EC8:**
  - ndërtesë jo e rregullt në lartësi: analizë modale, q0 × 0.8 (R47);
  - komponenti vertikal kur avg > 0.25g (R48);
  - forcat e projektimit nga kapaciteti, si për themelet (R49), ose projektim elastik (q ≈ 1–1.5);
  - diafragmë me γd = 1.3 kur shpërndan prerjen e mureve (efekti "backstay");
  - muret që nisin mbi soletën kanë zonën kritike nga kuota e saj.
- **Qëndrueshmëria [P]:**
  - element kyç (EN 1991-1-7, 34 kN/m²);
  - shufra integriteti poshtë me ΣAs·fyk ≥ reaksioni i jashtëzakonshëm;
  - zjarri zakonisht REI 120 ose më shumë.

## 5. Konsolat dhe ballkonet

- **Shufrat kryesore:**
  - sipër (T1), pingul me mbështetjen;
  - hyjnë prapa në soletë ≥ max(lbd nga faqja, drita e konsolës, sa duhet për ekuilibrin) [P];
  - kur h > 250, lidhja sipër është e dobët (R7).
- **Shtresat e tjera:** rrjetë poshtë ≥ As,min në të dy drejtimet; shpërndarëset sipër ≥ 20%.
- **Skaji i lirë:** U me këmbë 2h dhe 2–4 Ø10–12 gjatësore [9.3.1.4, P]; kanal pikimi 15–20 mm, 20–30 mm nga skaji.
- **Shtresa mbrojtëse:** XC3/XC4, ≈ 35–40 mm (R29).
- **Drita/lartësia:** l/d ≤ 6–8 (K = 0.4, R30).
- **Lidhjet me ndërprerje termike** (Isokorb, HIT etj.):
  - sipas aprovimit të produktit: mbivendosja me shufrat e soletës dhe U në të dy anët;
  - për forcat sizmike horizontale duhen module shtesë;
  - në plan vizatohen si blloqe me kodin.
- **Plugin:**
  - konsoli merr pl²/2 në rrjetën e sipërme;
  - ballkoni i vizatuar më vete pranë një solete pa trarë është konsol deri te vija e kolonave, dhe shufrat e tij të sipërme
    hyjnë në soletë sa drita e konsolit + lbd;
  - shiritat konsol përgjatë trarëve me kënde të ndryshme ndahen sipas segmentit më të afërt.

## 6. Hapjet — ◐ në plugin

- **Sipas madhësisë (R32):**
  - ≤ 15 cm: vetëm shmangen shufrat;
  - ≤ 45 cm: shufra rreth hapjes që zëvendësojnë 100% të hekurit të prerë;
  - ≤ 1 m: + 2Ø12 diagonale në çdo qoshe, sipër dhe poshtë, L = 2·lbd;
  - > 1 m ose > l/4: projektim i veçantë (trarë të fshehur, skajet si skaje të lira).
- **Soleta pa trarë:**
  - te kryqëzimi i dy shiritave të kolonave, hapja ≤ ⅛ e gjerësisë së shiritit;
  - shirit kolonash × shirit mesi: ≤ ¼ e shufrave të ndërprera;
  - hapja brenda 6d nga kolona zvogëlon u1 (R62).
- **Plugin:**
  - n×Ø12 në çdo anë (`SlabTrimCount`, `SlabTrimDia`), poshtë dhe sipër, L = brinja + 2·lbd, pa dalë nga soleta ose në
    mur;
  - shufrat e rrjetës mbyllen me këmbë te hapja; rreshti që bie mbi buzën e saj ose të soletës zhvendoset brenda betonit, dhe
    copat para e pas hapjes mbeten të dyja;
  - rreshti që bie pikërisht mbi buzën e një kanali (ose më afër se mbulesa) ndalet tek ai, edhe kur kanali është më tej në të
    njëjtin rresht, pas një trau a muri, ose në soletën fqinje; rreshti pranë kolonës nuk merr gjatësinë e fqinjit kur ajo bie në hapje;
  - shtesa e mbyllur te dy hapje nuk kalon 12 m: krahu më i gjatë mbaron para buzës, pa këmbë;
  - shtesat sipër mbështetjes që takojnë hapjen ose skajin mbyllen aty me këmbë;
  - diagonalet te qoshet i vendos mjeti "Rreth hapjes" te dritarja "Armimi": 2 shufra për qoshe, 6 cm larg saj, më të
    shkurtra kur pranë ka hapje tjetër [P].

## 7. Soleta me brinjë dhe vafël

- **Si soletë e plotë** kur (R23):
  - brinjët janë ≤ 1.5 m larg njëra-tjetrës;
  - lartësia nën fllanxhë ≤ 4·bw;
  - fllanxha ≥ max(drita/10, 50 mm);
  - brinjët tërthore ≤ 10h.
- **Brinjët janë trarë (9.2):**
  - 1–2 shufra poshtë;
  - sipër mbi mbështetje në shtresën e sipërme;
  - stafa kur VEd > VRd,c (R14).
- **Shtresa e sipërme [P]:** Ø6–Ø8/20, ≥ As,min.
- **Vafël:** koka të plota te kolonat dhe shirita të plotë te skajet.

## 8. Soleta me traveta e blloqe (laterocemento) dhe me traveta të kryqëzuara

- **Kufijtë (R24):**
  - shtresa e sipërme ≥ 4 cm;
  - brinja ≥ max(i/8, 8 cm);
  - i ≤ 15 × shtresa e sipërme;
  - h ≥ max(l/25, 12 cm).
- **Tipike [P]:**
  - i = 50 (60) cm;
  - blloqe 16/20/24 + 4–5 cm;
  - traveta me tralicë Ø5–Ø7 dhe 2Ø8–2Ø14 në bazë.
- **Poshtë:**
  - hekuri i travetës + 1–2 Ø10–Ø16 për brinjë;
  - te mbështetjet 1Ø10–12 për brinjë ("ferri di ripresa"), lbd ≈ 40–50Ø në tra.
- **Sipër ("monkona"):**
  - 1–2 Ø10–Ø16 për brinjë;
  - 0.25·l nga faqja te mbështetjet e brendshme, 0.2·l te skajet, me të paktën 25% ngujim.
- **Shtresa e sipërme:**
  - Ø6/20 (Ø8/20 në zonë sizmike);
  - mbivendosje ≥ 2 kuadrate;
  - ankorohet në trarët perimetrikë që soleta të punojë si diafragmë.
- **Shiritat e plotë** te mbështetjet (15–60 cm) kur prerja ose momenti negativ e kërkon.
- **Brinjët tërthore:**
  - 1 kur l > 4.5 m, 2 kur l > 6.5 m;
  - 10–12 cm, 2Ø10–12 poshtë, 1–2Ø10 sipër.
- **Brezat ("cordoli")** në të gjitha muret mbajtëse.
- **Plugin:** planet K-SP vizatojnë travetat e kryqëzuara (brinjë 12.5, blloqe 50x50, "ST / h=30"); armimi i
  travetave mbetet për më vonë.

## 9. Soleta të parafabrikuara

- **Pllaka me zbrazëti (EN 1168, EC2 9.10):**
  - pa hekur tërthor;
  - vazhdimësia me fugat e mbushura, shufra në zbrazëtitë e hapura (Ø10–Ø16 çdo ≈ 1.2 m, ≥ lbd në soletë) dhe
    shtresë ≥ 50 mm me rrjetë;
  - mbështetja ≥ 75–100 mm;
  - diafragma: R31.
- **Predalle (EN 13747):**
  - pllaka ≥ 40 mm me hekurin e poshtëm;
  - tralica ≤ 600 mm;
  - fugat me Ø8–12/20, L = 2·l0;
  - te mbështetjet 25–50% e As si shufra pritjeje.
- **Kuvertë çeliku e përbërë (EN 1994-1-1, R25):**
  - h ≥ 80, hc ≥ 40;
  - ≥ 80 mm²/m në të dy drejtimet;
  - mbi mbështetje 0.2% (pa mbështetje të përkohshme) / 0.4%.

## 10. Soleta të paranderura (vetëm hekuri pasiv)

- Kabllot pa aderim: MRd ≥ 1.15·Mcr; As,min sipas 7.3.2; zona e ankorimit me këndin 33.7°.
- **Praktika (TR43):**
  - mbi kolona As ≥ 0.075% Ac brenda c + 1.5h, ≥ 4 shufra, s ≤ 300, L ≥ ln/6;
  - ≥ 2 kabllo nëpër çdo kolonë në çdo drejtim;
  - skajet 2Ø12 sipër dhe poshtë.

## 11. Radieri — ✔ në plugin

- **Rrjeta në të dy faqet:**
  - ≥ As,min (R1) + kundër plasaritjes së hershme (7.3.2);
  - tipike Ø16–Ø32/15–25, s ≤ 400 (250 nën kolona).
- **Ngarkesa e përmbysur:** shtesa poshtë nën kolona dhe mure, sipër në mes të panelit.
- **Shpimi:**
  - R28, me reaksionin e dheut brenda perimetrit të zbritur;
  - stafa që mbështjellin të dy rrjetat, kunja, ose pedestale.
- **Skajet:** U Ø12–Ø20 me hapin e rrjetës; rrjetë anësore kur h > 1 m.
- **Pritjet** e kolonave dhe mureve me këmbë L mbi rrjetën e poshtme.
- **Shtresa mbrojtëse:** ≥ 40 mm mbi betonin e varfër, ≥ 75 mm kur derdhet në dhé.
- **Plugin:**
  - rrjetat minimale K-TH (`RaftDia`), nga skaji në skaj, të prera > 12 m me bashkime të zhvendosura;
  - shtesat poshtë nën kolona dhe mure në fletën e shtesave; me rezultate analize sipas momenteve të MIDAS-it (pjesa "Soletat me momentet e MIDAS-it").

## 12. Soleta mbi tokë dhe rampat (jashtë EC2, TR34)

- **Rrjeta:**
  - një rrjetë A142–A393 kundër plasaritjes, 40–50 mm nga sipër;
  - mbivendosje ≥ 2 kuadrate ose 300–450 mm.
- **Fugat:**
  - fuga të prera çdo 4–6 m, h/4–h/3;
  - fugat e ndërtimit me kunja Ø20–25/30, L = 40–50 cm;
  - izolim rreth kolonave.
- **Qoshet e brendshme dhe gropat:** 2Ø12 L ≈ 1 m.
- **Rampat:** dy rrjeta, me kunja ose shufra sipër te lidhja rampë–soletë.
- **Plugin:** rampa armohet si soletë e pjerrët; gjatësia matet në pjerrësi.

## 13. Shkallët

- **Pllaka:**
  - Ø10–Ø16/10–20 poshtë sipas pjerrësisë;
  - shpërndarëse ≥ 20%, Ø8/20–25;
  - sipër në të dy skajet 25% e momentit, ≥ 0.2·l (R12).
- **Nyjet e gjurit:**
  - kur faqja tërheqëse është e brendshme (konkave), shufra nuk përkulet rreth qoshes;
  - dy shufra të kryqëzuara, secila me lbd përtej kryqëzimit.
- **Plugin:** fleta K-SH vjen më pas.

## 14. Tema të përbashkëta

- **Rrjetat e salduara ose shufrat e lira:**
  - rrjetat për fusha të njëtrajtshme (shtresa e sipërme, soleta mbi tokë, rrjeta bazë e soletës pa trarë);
  - shufrat e lira për hekurin sipër mbi mbështetje, rreth hapjeve, te skajet dhe të veçantat.
  - Fletët italiane 2.25 × 4.00 m: Ø6/20 ≈ 20.6 kg, Ø8/20 ≈ 36.7 kg.
- **Rendi i vendosjes:**
  - distancatorët poshtë → B1 → B2 → shinat e kunjave poshtë → instalimet → kalorësit → T2 → T1 → U, shufrat rreth
    hapjeve dhe të veçantat;
  - lartësitë efektive: dB1 = h − cb − ØB1/2; dB2 = dB1 − (ØB1 + ØB2)/2; e njëjta për sipër.
- **Diafragmat (R31):**
  - kordat në skajet pingul me tërmetin: T = M/z, z ≈ 0.8–0.9 × thellësia;
  - kolektorët përgjatë mureve dhe bërthamave;
  - shufra diagonale te hapjet dhe qoshet e brendshme.
- **Vizatimi:**
  - një shufër përfaqësuese në formën e vërtetë;
  - vija e shpërndarjes me shenja në skaje;
  - etiketa "Nr nØd/s L=";
  - planet e poshtme dhe të sipërme veç, X dhe Y veç kur është e ngarkuar;
  - tabela: Nr, Ø, skica, L, sasia, L gjithsej, kg për Ø (R34), me gjatësi të rrumbullakosura në 5 cm.
- **Plugin:**
  - fletët K-S/K-TH: një fletë për çdo kat, shtresë dhe drejtim, 1:100 mbi planin K-SP;
  - tabela e hekurit mbi legjendën; kur nuk nxë aty, vazhdon në kolona të shkurtra nën plan, që fleta të mbetet A1 1:100;
  - detaji i skajit të radierit që nuk nxë pranë asnjë plani merr fletën e vet, më të voglën që e mban;
  - etiketat pa mbivendosje: vendi i parë i lirë nga mesi i shufrës drejt skajeve, jo mbi tekste, kuota ose akse, brenda kufirit të planit;
    te vendet e ngushta më larg ose anash shufrës, me vijë treguese;
  - te skaji i lirë me hark ose i pjerrët çdo shufër merr këmbën; quhet vazhdim vetëm kur përtej skajit ka vërtet soletë.

---

## Soletat me momentet e MIDAS-it — ✔ te programi

Rregulli RS-18; `MidasSlabs`, `SlabDemand`, `SlabDesign`. Vlen për soletat mbi trarë, soletat pa trarë, travetat e kryqëzuara dhe radierin.
- **Marrja:** për çdo pllakë dhe çdo rast merren Mxx, Myy dhe Mxy në mes të pllakës. Boshtet dhe shenjat e tabelës nuk merren si të dhëna: një mostër e vogël pllakash
  provohet me forcat e nyjeve te pesha vetjake, dhe prej saj del si i shkruan MIDAS momentet. Kur mostra ndryshon më shumë se 20 % ose tabela nuk është e plotë,
  momentet nuk përdoren, një shënim e thotë dhe soletat mbeten me llogaritjen e programit.
- **Momenti i projektimit:** për çdo kombinim, me tërmetin në të dy shenjat, përdredhja shtohet sipas Wood-Armer (EC2 F.1) në drejtimin e hekurit, edhe kur rrjeta ka kënd.
- **Mesatarja:** maja e një pllake të vetme ndahet mes shufrave të një brezi me gjerësi max(1.0 m; 0.5·ln). Te soletat pa trarë dhe te radieri brezi është shiriti i kolonave [P].
- **Te mbështetja** vlera çohet me vijë të drejtë deri te faqja e traut, kolonës ose murit, deri 1.5 herë vlera e pllakës së parë.
- **Çfarë vendoset:** rrjeta poshtë dhe sipër, shtesat te trarët, te kolonat dhe te muret. Aty ku tërmeti e kthen momentin, edhe faqja tjetër te muri merr shtesa.
  Vlen më i madhi mes MIDAS-it dhe llogaritjes nga ngarkesat vertikale; rregulli lejon edhe "vetëm MIDAS" ose "vetëm programi".
- **Plani tip** merr më të madhin nga të gjitha katet që përfaqëson.
- **Radieri:** pjesa e tërmetit shumëzohet me γRd = 1.4 (EC8 4.4.2.6(8), themel i përbashkët), përveçse kur q ≤ 1.5.
- **Travetat e kryqëzuara:** momenti i pllakës së barazvlershme (kNm/m) shumëzohet me hapin e brinjëve.
- **Prova:** hekuri i vendosur u krahasua me momentin e çdo pllake te dy ndërtesa sintetike me element të fundëm. Nën kërkesë dolën 0.06 % e pikave te soletat pa trarë dhe
  1.1 % te soletat mbi trarë, këto ngjitur me trarët, ku gjysma e brezit bie mbi tra.
- **Nuk mbulohen ende:** travetat në një drejtim, shkallët dhe rampat (llogaritja e programit); shtesat te muret me hark; prerja e soletës nga MIDAS.

## Plasaritja — ✔ te programi

Rregulli RS-19 (EC2 7.3.4), i njëjti kontroll si te radieri (RB-11):

- Matet te soletat e plota mbi 20 cm dhe te soletat pa trarë. Deri 20 cm mjaftojnë hapat e shufrave (7.3.3(1)). Te travetat nuk matet.
- Momenti është ai me G + ψ2·Q: nga MIDAS-i kur ka, përndryshe momenti i llogaritjes × (G + ψ2·Q)/(1.35·G + 1.5·Q). ψ2 vjen nga përdorimi i dhomës te plani i ngarkesave. Pishina merr ψ2 = 1.
- Vendet: hapësira, mbi mbështetjet, konsoli, shiriti i mesit, mbi kolona (me kapitel ose pllakë trashësimi merret lartësia e tyre), te faqet dhe skajet e mureve.
- Kur wk kalon 0.3 mm, rritet rrjeta ose dendësohen shtesat. Nën 0.7·Mcr betoni quhet i paplasaritur dhe nuk shtohet asgjë.
- L/500 pas mureve ndarëse nuk ka kontroll më vete: e mban l/d i ulur me 7/l (pa trarë 8.5/l), 7.4.2(2).

## Shtesat mes shufrave të rrjetës (`SlabExtras`, rregulli RS-20) — ✔ te programi

Vlen për soletat mbi trarë, pa trarë, transferuese dhe për radierin.

1. Një shtesë për hap, në mes të dy shufrave të rrjetës, me Ø-në më të vogël që mjafton.
2. Dy shtesa për hap, vetëm kur mbetet hapësirë e lirë ≥ max(Ø; 25 mm) [EC2 8.2(2)]. Kur në çerekët e hapit nuk nxënë,
   vihen në të tretat: rrjeta dhe shtesat bëhen të gjitha të baraslarguara (Ø20/15 + 2Ø20 = një shufër çdo 5 cm). Këtë e shkruan shënimi i fletës.
3. Kur as kjo nuk mjafton, provohen Ø më të trashë (`ExtraDia`: 18, 20, 22, 25; te soleta deri h/10).
4. Kur asnjë nuk mjafton, vihet ajo me më shumë hekur ndër ato që nxënë, dhe kontrolli thotë sa mungon.
5. **Pak diametra** (RS-21, `ExtraDiaMax` = 2) [P]: shtesat e një shtrese mblidhen në dy diametra. I treti mbetet vetëm kur
   hekuri i shtresës do të rritej mbi 5 % (`ExtraDiaMore`).

**Shiritat e ngushtë pranë hapjeve**: pjesa e soletës që mbetet mes hapjes së shkallës dhe traut armohet si panel më vete kur është
≥ 30 cm; nën 30 cm derdhet me traun dhe nuk merr rrjetë, e kontrolli e shkruan këtë ("Buza rreth hapjes").

## Me dorë (dritarja "Armimi") — ✔ te programi

Inxhinieri ndryshon rrjetat, shtesat dhe çdo grup shufrash në plan (shih README); programi armon pjesën tjetër. Kontrolli
i hekurit me dorë:

- **As mbi mbështetje, te kolona dhe në fushë**: hekuri që kalon nëpër vendin e kërkuar, i matur në një shirit 1 m. Shufra
  me kënd ndaj drejtimit numërohet me cos²; pranë skajit të vet numërohet pjesërisht, sipas ankorimit që ka [P].
- **Zgjatja e shtesave**: shtesa kalon faqen e mbështetjes aq sa kërkon rregulli i saj (R10, R13). Dy copa me mbivendosje
  l0 të plotë vlejnë si një shufër e vazhduar [EC2 8.7.3].
- **Shtesat: hapësira e lirë**: ndërmjet shtesave dhe rrjetës mbetet ≥ max(Ø; 25 mm), që betoni të kalojë [EC2 8.2(2)].
- **Shufrat brenda betonit**: shufra që del jashtë soletës ose në hapje shënohet [EC2 4.4.1].
- **Hapi me dorë**: hapi i grupit ndaj hapit më të madh të lejuar [EC2 9.3.1.1(3)].

### Pllaka mbi dy rrjeta aksesh (radieri dhe soleta pa trarë)

- **Zonat** [P]: programi mbledh drejtimet e kolonave dhe mureve që takon pllaka dhe e ndan me një vijë aty ku drejtimi
  ndryshon. Vija kalon mes kolonave, ndjek aksin më të afërt dhe pranohet vetëm kur çdo anë ka të paktën 3 mbështetje me
  drejtimin e vet. Në secilën zonë X dhe Y janë paralele me akset e saj.
- **Te kufiri**: shufrat e njërës zonë (ato që e presin vijën më drejt) kalojnë matanë me l0 të plotë, ato të zonës tjetër
  nisin te vija [EC2 8.7.3]. Çdo vend ka të dy drejtimet, poshtë dhe sipër; asnjë zonë nuk e merr rrjetën dy herë.
- **Shtesat** mbi kolona ndjekin këndin e kolonës dhe të zonës; te muret me kënd vihen pingul me murin.
- **Hapësira** është largësia e vërtetë kolonë–kolonë: nga çdo kolonë te më e afërta brenda ±45° nga drejtimi, kur mes tyre nuk ka
  mur dhe asnjë kolonë tjetër nuk bie në rrethin me diametër atë largësi [P]. Kështu rrjetat me kënd, të lakuara ose me kolona që
  mungojnë nuk dalin me hapësirë më të vogël se në objekt.
- **Copat e skajit** dhe ato te kufiri rrumbullakosen në 50 cm, që pozicionet të mbeten pak [P].
- **Radieri pa forca nga MIDAS**: shpimi dhe presioni llogariten me N paraprake nga ngarkesat e planeve, 1.4·(G + Q); fleta e
  shënon. Me forcat e MIDAS-it zëvendësohen vetë.

---

## Rregullat gati për kod

| Nr | Rregulli | Burimi | Plugin |
|---|---|---|---|
| R1 | As,min = max(0.26·fctm/fyk, 0.0013)·b·d | EC2 9.2.1.1(1), 9.3.1.1(1) | ✔ |
| R2 | As,max = 0.04·Ac jashtë mbivendosjeve | 9.2.1.1(3) | — |
| R3 | Një drejtim: dytësori ≥ 0.20·As,kryesor | 9.3.1.1(2) | ✔ |
| R4 | Hapi: kryesoret min(3h, 400), dytësoret min(3.5h, 450); te momentet maksimale min(2h, 250) / min(3h, 400) | 9.3.1.1(3) | ✔ |
| R5 | Hapësira e lirë ≥ max(Ø, dg + 5, 20) | 8.2(2) | ✔ |
| R6 | Mandrina 4Ø (Ø ≤ 16), 7Ø (Ø > 16) | tab. 8.1N | ✔ |
| R7 | fbd = 2.25·η1·η2·fctd; η1 = 0.7 për lidhje të dobët (sipër, h > 250) | 8.4.2 | ✔ |
| R8 | lbd = Πα·lb,rqd ≥ max(0.3·lb,rqd, 10Ø, 100) | 8.4.3–8.4.4 | ✔ |
| R9 | l0 = α1α2α3α5α6·lb,rqd; bashkimet e zhvendosura ≥ 1.3·l0 | 8.7.2–8.7.3 | ✔ |
| R10 | Mbivendosja e rrjetave të salduara (tab. 8.4) | 8.7.5 | — |
| R11 | ≥ 50% e As në mbështetje; FE = VEd·al/z; ≥ 10Ø në mbështetjet e brendshme | 9.3.1.1(4), 9.2.1.4–5 | ✔ |
| R12 | Ngujimi i pjesshëm: 25% (15% në skaj) e momentit, ≥ 0.2·l | 9.3.1.2(2) | ◐ |
| R13 | Ndërprerja: mbështjellësja e zhvendosur + lbd; Ballkan: 0.25·l (0.2·l në skaj) | 9.2.1.3, [P] | ✔ |
| R14 | Stafa në soletë vetëm kur h ≥ 200; sl ≤ 0.75d; ρw,min = 0.08√fck/fyk | 9.3.2 | ◐ |
| R15 | Qoshet e soletës në dy drejtime: 4 shtresa, 0.2·lx, 0.75·As,mes | [P] BS 8110 | — |
| R16 | Skaji i lirë: U me këmbë ≥ 2h + ≥ 2 shufra gjatësore Ø ≥ 10 | 9.3.1.4 | ◐ |
| R17 | Shiritat: kolonat 0.25·lx në çdo anë; negativ 60–80% (75%), pozitiv 50–70% (55%) | Aneksi I | ✔ |
| R18 | 0.5·At brenda 0.125·l në çdo anë të kolonës së brendshme | 9.4.1(2) | ✔ |
| R19 | ≥ 2 shufra poshtë nëpër kolonë në çdo drejtim; REI ≥ 90: ≥ 20% e hekurit sipër i vazhduar | 9.4.1(3), EN 1992-1-2 | ✔ |
| R20 | Kolona anësore/qoshe: be; Mt ≤ 0.17·be·d²·fck | 9.4.2, I.1.2(5) | — |
| R21 | Shpimi: u1 në 2d, β, vRd,c, vRd,max = 0.4νfcd, vRd,cs | 6.4 | ✔ |
| R22 | Kunjat: s0 ≤ 0.5d, sr ≤ 0.75d, st ≤ 1.5d brenda 2d, ≥ 2 rreshta, i fundit ≤ 1.5d nga uout,ef | 9.4.3, 6.4.5 | ✔ |
| R23 | Me brinjë si soletë e plotë: kushtet e 5.3.1(6) | 5.3.1(6) | — |
| R24 | Traveta e blloqe: kufijtë NTC | NTC 4.1.9 | — |
| R25 | Kuvertë çeliku: h ≥ 80, ≥ 80 mm²/m, 0.2/0.4% mbi mbështetje | EN 1994-1-1 | — |
| R26 | Lidhjet: perimetri 10 kN/m ≤ 70 kN, brenda 20 kN/m, kolonat ≥ 150 kN | 9.10.2 | — |
| R27 | Paranderja: MRd ≥ 1.15·Mcr; 0.075% Ac mbi kolona | 9.2.1.1(4), [P] | — |
| R28 | Radieri: c ≥ 40/75; shpimi me reaksionin e dheut të zbritur, edhe te fundet e mureve dhe nga pilotat; wk ≤ 0.3 mm | 4.4.1.3(4), 6.4.4(2), 7.3.4 | ✔ |
| R29 | Shtresa mbrojtëse: cnom = cmin + 10 | 4.4.1 | ✔ |
| R30 | Drita/lartësia (7.16): K = 1.0/1.3/1.5/1.2/0.4; × 8.5/l | 7.4.2 | ◐ (pa trarë) |
| R31 | Diafragmat EC8: h ≥ 70, γd = 1.3/1.1 | EC8 4.3.1, 4.4.2.5, 5.10 | — |
| R32 | Hapjet sipas madhësisë: 150 / 450 / 1000 mm | [P] | ◐ |
| R33 | Distancatorët ≤ min(50Ø, 1000); kalorësit ≈ 1/m² | [P] BS 7973 | ◐ (shënim) |
| R34 | Pesha Ø²/162 kg/m; shufra 12 m | — | ✔ |
| R35 | n = floor(L/s) + 1; e para ≤ s/2 nga faqja | [P] | ✔ |
| R36 | Shtytësit: σRd,max = fcd (pa plasaritje), 0.6ν'fcd (me plasaritje) | 6.5.2 | — |
| R37 | Nyjet: CCC 1.0, CCT 0.85, CTT 0.75 × ν'fcd | 6.5.4 | — |
| R38 | Tërheqja tërthore: T = ¼·(b − a)/b·F, ose ¼·(1 − 0.7a/h)·F | 6.5.3(3) | — |
| R39 | Sipërfaqe e ngarkuar pjesërisht: FRdu = Ac0·fcd·√(Ac1/Ac0) ≤ 3fcd·Ac0 | 6.7 | — |
| R40 | Brezi nën kolonën/murin e transferuar: c + 2d | [P] | ✔ |
| R41 | Element i thellë: ≥ 0.1% Ac dhe ≥ 150 mm²/m në çdo faqe dhe drejtim; s ≤ min(2b, 300) | 9.7 | ✔ |
| R42 | Plasaritja e hershme: As,min = kc·k·fct,eff·Act/σs | 7.3.2 | — |
| R43 | Ø > 32: armim sipërfaqësor 0.01·Act,ext; h ≥ 1 m: hekur anësor | 9.2.4, 7.3.3(3) | — |
| R44 | Kolonë e transferuar afër kolonës mbajtëse: S > 4d veç; 1.5d–4d perimetra të rinj; < 1.5d shirita–tirantë | IStructE 2024 | — |
| R45 | Sipërfaqja e ndërprerjes ndërmjet shtresave të betonimit: vRdi | 6.2.5 | ◐ (shënim) |
| R46 | Temperatura ≤ 70 °C, ΔT ≤ 20 °C | [P] | ◐ (shënim) |
| R47 | EC8 jo e rregullt në lartësi: q0 × 0.8, analizë modale | EC8 4.2.3 | ◐ (shënim) |
| R48 | Komponenti vertikal kur avg > 0.25g | EC8 4.3.3.5.2 | ◐ (shënim) |
| R49 | Transferuesja nga kapaciteti: EFd = EF,G + γRd·Ω·EF,E | [P] ~EC8 4.4.2.6 | — |
| R50 | Ø > 32 pa mbivendosje (përveç kushteve), ankorim i drejtë ose me kokë | 8.8 | — |
| R51 | Stafat në soletë të trashë: sl ≤ 0.75d, st ≤ 1.5d, mbështjellin shufrat e jashtme | 9.3.2, 9.2.2 | ◐ (brezat) |
| R52 | u1: drejtkëndësh 2(c1 + c2) + 4πd; rreth π(D + 4d); d = (dy + dz)/2 | 6.4.2 | ✔ |
| R53 | β i saktë: 1 + k·(MEd/VEd)·u1/W1 me forcat e MIDAS-it; i thjeshtuar 1.15/1.4/1.5 | 6.4.3 | ✔ |
| R54 | vRd,c = 0.18/γc·k·(100ρl·fck)^(1/3) ≥ 0.035k^1.5√fck; ρl mbi c + 3d | 6.4.4(1) | ✔ |
| R55 | u0: perimetri (brenda), c2 + 3d ≤ c2 + 2c1 (anë), 3d ≤ c1 + c2 (qoshe) | 6.4.5(3) | ✔ |
| R56 | vRd,cs = 0.75vRd,c + 1.5(d/sr)·Asw·fywd,ef/(u1·d), fywd,ef = 250 + 0.25d | 6.4.5(1) | ✔ |
| R57 | uout,ef = β·VEd/(vRd,c·d); perimetri i fundit ≤ 1.5d brenda tij | 6.4.5(4) | ✔ |
| R58 | s0 0.3d–0.5d; sr ≤ 0.75d; st ≤ 1.5d (≤ 2d jashtë); Asw,min | 9.4.3 | ✔ |
| R59 | Kunjat: VRd,max = kmax·VRd,c (≈ 1.9–2.0 sipas ETA); hs ≈ h − ct − cb | ETA | ◐ (hs) |
| R60 | Shinat minimale: brenda ≥ 8, anë ≥ 5–6, qoshe ≥ 3 | [P] | ✔ |
| R61 | Kapitele/pllaka trashësimi: rcont sipas lH dhe hH | 6.4.2(8)–(11) | ✔ |
| R62 | Hapje brenda 6d: pjesa e u1 ndërmjet tangjenteve hiqet | 6.4.2(3) | — |

## Burimet kryesore

- EN 1992-1-1:2004+A1:2014, EN 1992-1-2, EN 1998-1:2004, EN 1994-1-1, NTC 2018 dhe Circolare 2019.
- Fardis, "Seismic design of RC buildings to EC8" (shënimet e kapitujve 4 dhe 5).
- The Concrete Centre, "How to design concrete structures using Eurocode 2" (Detailing, Flat slabs).
- IStructE, "Standard method of detailing structural concrete" dhe "Design of transfer slabs" (2024).
- Concrete Society TR43 (soleta të paranderura) dhe TR34 (soleta mbi tokë).
- Manualet e kunjave me kokë (ETA) dhe të programeve (Tekla Structural Designer, RAM Concept, Dlubal) për shpimin.
- fib Model Code 2010, 7.3.5.6 (integriteti).
