# Muret: të gjitha situatat dhe si armohen

Katalogu i mureve që pluginu njeh, me rregullat e armimit sipas **EN 1992-1-1 (EC2)**, **EN 1998-1 (EC8)**, **EN 1997-1** dhe praktikës së ndërtimit në Shqipëri. Shqipëria ka SSH EN 1992-1-1:2004 dhe SSH EN 1998-1 (2021). Vlerat janë vlerat e rekomanduara të Eurokodeve të brezit 2004.

**Si u verifikuan rregullat.**
- Teksti i plotë i EN 1998-1 dhe shembujt e JRC (EUR 25204) nuk u lexuan dot, sepse faqet nuk janë në rrjetin e lejuar. Rregullat janë kontrolluar me burime dytësore: shënime universitare, manuale programesh (Dlubal, Tekla, GeoStru, Prota) dhe praktikë. Burimet janë listuar në fund.
- Kolona **Burimi**: ✓ = vlera u gjet në një burim; ◦ = vetëm nga njohja e standardit, pa e parë tekstin.

---

## 1. Muri i zakonshëm (EC2 9.6)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Mur apo kolonë | mur kur l ≥ 4t | EC2 9.6.1 | ✓ |
| Vertikal | 0.002·Ac ≤ As,v ≤ 0.04·Ac (jashtë mbivendosjeve); gjysma në çdo faqe | EC2 9.6.2(1)(2) | ✓ |
| Hapi vertikal | ≤ min(3t, 400 mm) | EC2 9.6.2(3) | ✓ |
| Horizontal | As,h ≥ max(0.25·As,v; 0.001·Ac), në çdo faqe | EC2 9.6.3(1) | ✓ |
| Hapi horizontal | ≤ 400 mm (pluginu: ≤ min(3t, 400)) | EC2 9.6.3(2) | ✓ |
| Radha e shtresave | horizontalet jashtë vertikaleve (muret sizmike); te muri i bazamentit vertikalet jashtë (janë shufrat kryesore të përkuljes) | EC2 9.6.3 / praktikë | ✓ |
| Lidhëset | kur As,v > 0.02·Ac: si te kolonat (9.5.3). Kur vertikalet janë shtresa e jashtme: ≥ 4 lidhëse/m² | EC2 9.6.4(1)(2) | ✓ |

**Rregulli i Urimit:** vetëm lidhëse të mbyllura, asnjë "S" me një degë. Pluginu vendos lidhëse të mbyllura Ø8 rreth 2+2 shufrave, në rrjetë 2sv × 2sh (≈ 40×40 cm, ≥ 4 copë/m²).

## 2. Muret sizmike (diafragmat) – EC8 DCM 5.4 / DCH 5.5

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Trashësia e trupit | bw0 ≥ max(150 mm; hs/20) | EC8 5.4.1.2.3 | ✓ |
| Forca aksiale | νd ≤ 0.40 DCM; ≤ 0.35 DCH | EC8 5.4.3.4.1(2), 5.5.3.4.1(2) | ✓ |
| Zona kritike | hcr = max(lw; hw/6), ≤ 2lw, ≤ hs (n ≤ 6 kate) ose ≤ 2hs (n ≥ 7); baza = themeli ose maja e kutisë së ngurtë të bazamentit | EC8 5.4.3.4.2(1) | ✓ |
| Bazamenti nën bazë | EC8 s'ka rregull; praktikë: detajimi i elementeve skajore vazhdon edhe një kat poshtë në bazament | praktikë | ✓ |
| Elementi skajor (gjatësia) | lc ≥ max(xu·(1 − εcu2/εcu2,c); 0.15·lw; 1.5·bw), xu = (νd + ωv)·lw·bc/b0 | EC8 5.4.3.4.2(6) | ✓ |
| Elementi skajor (hekuri) | ρ ≥ 0.5% e lc·bw, ≤ 4% | EC8 5.4.3.4.2(8) | ✓ |
| Elementi skajor (trashësia) | bw ≥ 200 mm; ≥ hs/15 kur lc ≤ max(2bw; 0.2lw), ndryshe ≥ hs/10 | EC8 5.4.3.4.2(10) | ✓ |
| Ngujimi | α·ωwd ≥ 30μφ(νd + ωv)·εsy,d·bc/b0 − 0.035; ωwd ≥ 0.08 DCM / 0.12 DCH | EC8 5.4.3.4.2(4), 5.5.3.4.5 | ✓ |
| Stafat e elementit skajor | të mbyllura, të mbivendosura, çdo shufër e dytë e mbajtur; DCM: s ≤ min(b0/2; 175; 8dbL), shufrat e mbajtura ≤ 200 mm larg; DCH: s ≤ min(b0/3; 125; 6dbL), ≤ 150 mm | EC8 5.4.3.4.2(9) → 5.4.3.2.2(11) | ✓ |
| Kur mjafton EC2 | νd ≤ 0.15 (ose ≤ 0.20 me q −15%) | EC8 5.4.3.4.2(12) | ✓ |
| Fllanxha | bf ≥ hs/15 dhe lf ≥ hs/5 → s'ka nevojë për element skajor në fllanxhë (skajet e saj po) | EC8 5.4.3.4.2(10) | ✓ |
| Mbi hcr | EC2; ku εc > 0.2% → ρv ≥ 0.5%; DCH: elementet skajore vazhdojnë një kat mbi hcr me ≥ 50% të ngujimit | EC8 5.4.3.4.2(11), 5.5.3.4.5 | ✓ |
| Prerja DCM | VEd = 1.5·V′Ed | EC8 5.4.2.4(7) | ✓ |
| Prerja DCH | ε = q·√[(γRd/q·MRd/MEd)² + 0.1·(Se(TC)/Se(T1))²] ≤ q; muret e ulëta ε = γRd·MRd/MEd, γRd = 1.2 | EC8 5.5.2.4.1(7) | ✓ |
| Momenti (murët e hollë hw/lw > 2) | mbështjellëse lineare e zhvendosur lart me al = z/2·(cotθ − cotα) | EC8 5.4.2.4(5) | ✓ |
| DCH trupi | Ø ≥ 8 dhe ≤ bw0/8; s ≤ min(25d; 250 mm); ρh, ρv ≥ 0.2% | EC8 5.5.3.4.5 | ✓ |
| DCH rrëshqitja | VRd,s = Vdd + Vid + Vfd te nyjet e betonimit; muret e ulëta: shufra të pjerrëta ≥ VEd/2 te baza | EC8 5.5.3.4.4 | ✓ |
| Mbivendosja në hcr | jo e salduar; s ≤ min(h/4; 100) në mbivendosje | EC8 5.6.3 | ◦ |

**Vlerat e pluginit:**
- Skaji: Ø16/18/20 (Urim), ρ ≥ 0.5%, shufrat ≤ 150 mm larg njëra-tjetrës.
- Stafat e skajit: Ø8 (Ø10 kur dbL ≥ 20). Brenda hcr hapi del nga formula (≈ 10 cm për t = 25–30 cm). Mbi hcr 15–20 cm.
- Trupi: Ø12/20 në çdo faqe për t = 25–30 cm. Ø10/20 për t ≤ 20 cm.

**NEd, νd dhe ngujimi (si i llogarit programi):**
- NEd e situatës sizmike (G + ψ2·Q, ψ2 = 0.3) vlerësohet kat për kat nga sipërfaqja e ndikimit (`Takedown`): çdo pikë e soletës shkon te kolona ose muri më i afërt. Te kafazi ngarkesa ndahet në gjithë prerjen.
- Kur projekti ka forca nga MIDAS, N, M dhe V merren prej tyre (pjesa tjetër). Pa to, N nga përmbysja sizmike **nuk hyn** në vlerësim. Kur e ke nga analiza, shkruaje te paneli i murit: "NEd te baza e murit". Katet e tjera merren në të njëjtin raport.
- νd ≤ 0.15: mjaftojnë stafat sipas hapit të EC2/EC8, pa llogaritje.
- νd > 0.15: programi ul hapin e stafave në zonën kritike deri 7.5 cm, pastaj kalon te Ø10 dhe Ø12, derisa α·ωwd të kalojë. Skaji zgjatet kur xu·(1 − εcu2/εcu2,c) është më i madh se bërthama e ngujuar.
- Mbi zonën kritike (në DCH një kat më lart) skaji kthehet te max(0.15·lw; 1.5·bw) dhe stafat te Ø i zakonshëm. Mbeten shufrat e para të katit poshtë, që mbivendosja të jetë drejt; të tjerat kthehen në soletë.
- Muri merret drejtkëndësh edhe te L, T dhe kafazi: fllanxha do ta ulte xu, pra rezultati është në anën e sigurt.
- Kontrolli (`WallEndChecks`) i lexon stafat dhe shufrat nga armimi i vërtetë i murit, edhe kur vjen nga Revit-i.
- **Shufrat e mbajtura** (EC8 5.4.3.4.2(9) → 5.4.3.2.2(11)b, tekst i kontrolluar): aty ku duhet ngujim (zona kritike, νd > 0.15) çdo rresht i dytë mbahet nga një stafë dhe largësia mes rreshtave të mbajtur është ≤ 200 mm (DCH ≤ 150 mm). Kur çiftet e stafave të brendshme lënë një rresht të lirë më larg se kufiri, programi shton një **C** te ai rresht; kontrolli del te rreshti "Shufrat e skajit të mbajtura". Te qoshet, T dhe + numërohen edhe shufrat që i mban stafa e murit tjetër (lexim i yni i nenit).

**Muret me forcat e MIDAS-it** (rregulli RM-23; `MidasWalls`, `WallDemand`, `WallStrength`):
- Muret dërgohen si pllaka. Bashkë me dërgimin ruhet lista e prerjeve: këmba dhe koka e çdo kati, me pllakat dhe nyjet e tyre. Një model i dërguar me një version më të vjetër i gjen prerjet vetë kur rezultatet merren përsëri, nëse modeli nuk ka ndryshuar.
- Forcat vijnë nga dy tabela: forcat e nyjeve për çdo pllakë (N, M dhe V statike dalin të sakta) dhe forcat për metër në mes të pllakës (prerja dhe N e tërmetit për çdo pllakë). Tabela e dytë pranohet vetëm kur pesha vetjake del njësoj nga të dyja, brenda 15 %; përndryshe mbeten shumat e nyjeve, që janë më të mëdha, dhe një shënim e thotë.
- Tërmeti jep vlera pa shenjë (CQC). Për çdo prerje N dhe M ndërtohen nga vlerat e pllakave; lidhja mes pllakave është **vlerësim**. Në provat me formën e saktë të lëkundjeve forca në skaj (N/2 + M/z) doli zakonisht 1.0–1.1 herë e sakta, me skaje 0.85–1.5.
- Çdo prerje dhe çdo copë mes dyerve kontrollohet për të gjitha kombinimet dhe të gjitha shenjat e tërmetit: përkulja në të dy drejtimet bashkë me rendin e dytë (EC2 6.1, 5.8.8), VRd,max dhe VRd,s (EC2 6.2.3), V × 1.5 në DCM ose nga kapaciteti në DCH, momenti nga mbështjellësja e zhvendosur te muret me hw/lw > 2.
- Hekuri që mungon shtohet me këtë radhë: Ø i skajit dhe gjatësia lc (deri 2 herë, jo më shumë se 0.4 e copës), pastaj shufra skaji më të dendura (12.5 dhe 10 cm në vend të 15), pastaj vertikalet e trupit, horizontalet. Zgjidhet më i lehti që kalon; kati poshtë nuk ka më pak se ai lart. Copat e shkurtra pranë dyerve (≤ 4t) nuk kanë rrjetë, ndaj prerjen e mbajnë stafat: 20 → 7.5 cm, pastaj Ø10 dhe Ø12.
- Zonat e stafave të skajit: aty ku zona kritike takon zonën e dendur nën soletë nuk mbetet një stafë ngjitur me tjetrën; kuotat e zonave në fletë janë në 5 cm të plotë, si te dritarja e armimit. Shënimi 4 i fletës jep hcr nga–deri kur muret e kafazit kanë gjatësi të ndryshme.
- Muri i bazamentit ka një rrjetë të vetme: ajo dendësohet derisa të kalojnë të gjitha prerjet, me momentin jashtë rrafshit nga dheu.
- Kur asnjë armim nuk mjafton mbetet ai me shfrytëzimin më të vogël dhe kontrolli e thotë; lista "seksionet" dhe karta "Trashësia që kalon" provojnë trashësi më të mëdha. Kur as trashësia nuk ndihmon, duhet mur më i gjatë, derë më e ngushtë ose mure të tjera që marrin pjesë nga tërmeti.
- **Nuk mbulohen ende:** në DCH prerja për αs < 2 (5.38) dhe rrëshqitja (5.40); diagonalet e trarëve lidhës DCH kërkohen nga kontrolli, por nuk vizatohen vetë.

**Arkitrat me forcat e MIDAS-it** (rregulli RM-16; `MidasLintels`, `WallDemand.Lintels`, `LintelDesign`):
- Mbi çdo derë dhe dritare modeli ka dy prerje vertikale, te faqet e hapjes, dhe një në mes të dritës. Prej tyre dalin N, M dhe V të arkitrës për çdo kombinim.
- Forcat statike janë shumat e nyjeve, pra të sakta. Tërmeti jep vlera pa shenjë: shenjat merren nga rasti statik i përdredhjes (TX, TY), që e lëkund arkitrën njësoj. Në provën me format e sakta të lëkundjeve M dhe V dolën 1.00–1.08 herë të saktat, N 1.0–1.9 (në anën e sigurt).
- Përkulja: hekuri lart dhe poshtë është i njëjtë, për M dhe gjysmën e tërheqjes. Prerja: VRd,s dhe VRd,max me cotθ = 1; në muret sizmike edhe prerja kur të dy skajet arrijnë MRd-në e shufrave të vendosura (EC8 5.4.2.2).
- Te prerja nga kapaciteti hyjnë edhe horizontalet e murit që kalojnë pranë shufrave të arkitrës (deri 6 cm), se e rritin MRd-në: stafat zgjidhen me to, dhe kontrolli del njësoj.
- Radha e zgjedhjes: 2Ø16, më shumë Ø16, Ø20, Ø20 në dy rreshta; stafat Ø8/10, pastaj hapi 7.5 cm, Ø10 dhe Ø12.
- Kur një arkitër nuk e përballon dot, deri 20 % e prerjes së tërmetit u kalon arkitrave të kateve të tjera mbi të njëjtën hapje (EC8 5.4.2.4(3), vlera `lintelShare`). Shuma e prerjeve nuk ndryshon. Kur as kështu nuk kalojnë të gjitha, mbahet hapi me më pak arkitra që nuk kalojnë dhe kontrolli i tregon me të kuqe.
- Dritarja merr arkitër me stafa vetëm kur shufrat rreth saj nuk mjaftojnë.
- Pa MIDAS: arkitra llogaritet me ngarkesën e soletës mbi hapjen.

**Me dorë** (dritarja "Armimi", shih README): inxhinieri ndryshon rreshtat, gjatësinë lc, stafat, rrjetën dhe hekurat rreth hapjeve kat për kat; programi armon pjesën tjetër dhe kontrollon gjithçka njësoj.

## 3. Muret me fllanxha dhe kafazi i ashensorit

| Situata | Si armohet | Burimi |
|---|---|---|
| Qoshja L | Horizontalet e faqes së jashtme kalojnë qoshen. Te faqja e brendshme vihet shufër L, e mbivendosur l0 në të dy krahët. Stafat e mbyllura të dy elementeve skajore mbivendosen në katrorin e qoshes. | ✓ |
| Kryqëzimi T | Horizontalet e murit që takon futen deri te faqja e largët e murit që kalon dhe kthehen në L (ose me shufra L të mbivendosura). | praktikë ✓ |
| Skaji i lirë | Kapëse U (hairpin) të mbivendosura l0 me horizontalet; jo shufra të gjata me grep në të dy skajet. Kapëset U punojnë më mirë se L. | ✓ |
| Prerja T/L/U | νd dhe ωv normalizohen me hc·bc, ku bc është gjerësia e fllanxhës së shtypur. Kur xu bie brenda fllanxhës, ngujohet fllanxha. | ◦ |
| Gjerësia efektive e fllanxhës | min(gjerësia; ½ e largësisë te trupi tjetër; 25% e lartësisë mbi nivel) | EC8 5.4.3.4.1 | ◦ |

**Fleta e kafazit** (UB K-K-02 / K-K-08, RUBINI K-K-02 / K-K-03):
- Prerjet në plan për çdo tip kati.
- Çdo mur parë nga jashtë në 1:50, me korsitë e vertikaleve sipas kateve (ankerat nga themeli/gropa, mbivendosja mbi çdo soletë), kufirin e hcr dhe etiketat e horizontaleve dhe stafave.
- Tabela e hekurit, përmbledhja dhe shënimet.

## 4. Hapjet, arkitrat dhe trarët lidhës

| Situata | Si armohet | Burimi |
|---|---|---|
| Rreth hapjes (dritare) | Në çdo faqe, në çdo anë: max(2Ø16; ½ e shufrave të ndërprera). Diagonale 2Ø12 në çdo qoshe. Të gjitha zgjaten 50Ø (≥ 600 mm) përtej skajeve. Kapëse U mbyllin buzët e hapjes. | ACI 318 11.7.5 / praktikë ✓ |
| Dera (deri te dyshemeja) | Ndan murin në shtylla (piers). Anët e derës janë skaje të lira me element skajor dhe kapëse U. | EC8 / UB K-K-08 |
| Arkitra (trau mbi derë) | Shufra lart dhe poshtë nga 2+2Ø16 (sa kërkojnë forcat, deri dy rreshta Ø20), të ankoruara ≥ 1.5·lbd përtej anëve. Stafa të mbyllura nga Ø8/10. Rrjeta anësore ≥ 0.1% në çdo faqe. | EC8 5.5.3.5 / EC2 9.7 ◦ |
| Detaji i arkitravës (fleta e murit) | Çdo tip arkitre merr **DETAJI I ARKITRAVËS A1, A2 …** në fletën e murit: pamja 1:25 (1:50 kur 1:25 do ta zmadhonte fletën) me shufrat lart e poshtë me kthimet, anësoret, stafat e mbyllura në gjithë derën, zgjatjet l0 \| dera \| l0 dhe lartësinë e arkitrës e soletës; prerja a-a 1:25 me stafën, shufrat dhe soletën pa vija ndarëse; etiketat "(nr) nØd L=…" me pozicionet e tabelës. Arkitrat me pozicione të njëjta janë një tip (×n copë), edhe kur soleta sipër ndryshon trashësi. Etiketa "arkitra …" në pamjen e murit tregon "– detaji A1". Kur detajet nuk nxënë te fleta e murit, dalin bashkë në fletën "DETAJET E ARKITRAVAVE" pas saj. | praktikë (Objekti D) |
| Trau lidhës DCH | Detajim i zakonshëm vetëm kur VEd ≤ fctd·bw·d ose l/h ≥ 3. Përndryshe kafaz diagonal X, VEd ≤ 2·Asi·fyd·sinα, ≥ 4 shufra për diagonale të ngujuara si kolonë DCH, ankorim 1.5× EC2. | EC8 5.5.3.5 ◦ / ✓ |
| Trau lidhës DCM | Llogaritet si tra DCM. Praktikë: diagonale kur l/h < 2 dhe VEd > fctd·bw·d. | ◦ |

## 5. Muret e bazamentit (podrumit)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Shtytja e dheut | në qetësi K0 = 1 − sin φ′ (≈ 0.5); γ = 19–20 kN/m³; mbingarkesa q = 10 kPa | EN 1997-1 9.5.2 | ✓ |
| Uji | hidrostatik deri te niveli i ujit nga raporti gjeoteknik | EN 1997-1 | ✓ |
| Sizmika e murit të ngurtë | ΔPd = α·S·γ·H², rezultantja në mes të lartësisë: ΔP = α·S·γ·H e njëtrajtshme, H deri te fundi i themelit (rregulli RM-17) | EN 1998-5 E.9 | ✓ |
| Prerja | VEd në largësinë d nga faqja ≤ VRd,c; vertikalet nga dheu dendësohen derisa muri kalon pa stafa prerjeje, përndryshe kontrolli kërkon mur më të trashë | EC2 6.2.1(8), 6.2.2(1) | ✓ |
| Skema statike | trarë vertikalë të vazhduar, të mbështetur te soletat; te radieri: i ngulitur. Mbushja me dhé lejohet vetëm pasi të jetë hedhur soleta lart. | praktikë | ✓ |
| ULS | dheu 1.35, mbingarkesa 1.50 | EN 1990 | ✓ |
| Çarjet | wk ≤ 0.3 mm (XC2–XC4); wk ≤ 0.2 mm për mure të papërshkueshme (EN 1992-3 klasa 1: 0.20 mm kur hD/h ≤ 5) | EC2 7.3.1 / EN 1992-3 7.3.1 | ✓ |
| Hekuri minimal kundër çarjeve | As,min·σs = kc·k·fct,eff·Act. Pengimi te baza: kc = 1.0. k = 1.0 (h ≤ 300) deri 0.65 (h ≥ 800). fct,eff = fctm(t) e moshës së hershme (≈ 3 ditë). σs nga Tab. 7.2N. | EC2 7.3.2 | ✓ |
| Horizontalet | Zakonisht vendimtare, sepse radieri pengon tkurrjen (R ≈ 0.5) dhe lind çarje vertikale. ρh ≈ 0.4–0.6% gjithsej (p.sh. t = 30: Ø12/15 – Ø14/15 në çdo faqe). | EN 1992-3 L / CIRIA C766 | ✓ |
| Shtresa mbrojtëse | brenda 25–30 mm; faqja nga dheu 40–50 mm; mbi betonin e varfër ≥ 40 mm; drejt mbi dhé 75 mm | EC2 4.4.1.2, 4.4.1.3(4) | ✓ |
| Fugat | Copa 6–8 m (rregulli VAEKU / UB: 6 m). Shirit uji (waterstop) PVC në fugat e lëvizjes. Shirit hidrofil + tub injektimi në fugat e betonimit. Kunja (kicker) 15 cm me shirit uji. | praktikë | ✓ |
| Gropa e ashensorit | si muri i bazamentit, 25–30 cm, monolit me radierin, me të njëjtin izolim nën pllakën e gropës | praktikë | ◦ |

**Vlerat e pluginit:**
- t = 30 cm. Vertikalet llogariten nga shtytja e dheut: brenda nga momenti i hapësirës, jashtë nga momenti te mbështetjet. Minimumi Ø12/20, me Ø12–Ø16.
- Horizontalet Ø12/15 në çdo faqe, ose sa jep kontrolli i çarjeve.
- wk = 0.2 mm.

## 6. Izolimi dhe drenazhi (prerja tip, nga jashtë brenda)

| # | Shtresa | Specifikimi |
|---|---|---|
| 1 | Mbushja | dhé i ngjeshur në shtresa 20–30 cm (≥ 95% Proctor) |
| 2 | Gjeotekstil filtri | 150–300 g/m², mbështjell gjithë zhavorrin |
| 3 | Drenazhi | tub i shpuar DN100–160 në kuotën e themelit, pjerrësi ≥ 0.5% (1–2%); zhavorr 16/32, ≥ 15 cm rreth tubit; pus kontrolli në çdo kthesë |
| 4 | Membranë me kunja (HDPE) | kunja 8–20 mm, me pëlhurë filtri |
| 5 | Termoizolim XPS | 60–120 mm, ≥ 300 kPa, ngjitur me pika |
| 6 | Pllakë mbrojtëse | 3–6 mm, kur s'ka XPS |
| 7 | Hidroizolimi | 2 × 4 mm membranë bitumi SBS, e ngjitur me flakë, mbivendosje ≥ 10/15 cm, e zhvendosur. Alternativa: bentonit 5–6 mm, veshje kristalore, PVC/TPO 1.5–2 mm. |
| 8 | Abetari (primer) | primer bitumi ≈ 0.3 l/m² |
| 9 | Muri | C30/37, w/c ≤ 0.50 |

- Te qoshja mur–themel: fileto (hollesë) 5 cm.
- Nën radier:
  - betoni i varfër C12/15, 10 cm;
  - mbi të membrana, me një shtresë mbrojtëse 5 cm;
  - membrana ngrihet te buza e radierit dhe mbivendoset ≥ 15–20 cm me membranën e murit.
- Maja e hidroizolimit: ≥ 15 cm mbi tokë (DIN 18533), praktikë 30 cm, me profil fiksimi, mastik dhe llamarinë.

## 7. Ndryshimi i trashësisë, maja, ankerat, muret mbi tra

| Situata | Si armohet |
|---|---|
| Faqja hyn ≤ 50–75 mm | vertikalet kthehen 1:6 brenda trashësisë së soletës |
| Faqja hyn më shumë | shufrat poshtë ndalen me ankorim lbd në soletë; ankera të rinj futen lbd në murin poshtë |
| Maja e murit | kapëse U Ø12 të mbivendosura l0 me vertikalet, ose vertikalet kthehen 90° në soletë me krah ≥ lbd. Elementet skajore mbyllen me stafa. Rregulli i Urimit: asnjë shufër nuk mbaron në ajër. |
| Ankerat nga radieri | L e mbështetur te rrjeta e poshtme. Krahu 20–30Ø (≥ 300 mm). Del mbi kunjë l0 (+100 mm tolerancë). DCH: në hcr shmang mbivendosjen e shufrave të skajit ose përdor bashkues. |
| Diafragma mbi murin e bazamentit (më të gjatë) | armohet më vete nga ±0.00: shufrat dhe stafat e elementeve skajore zbresin brenda murit të bazamentit deri te rrjeta e poshtme e themelit (stafat me hapin kritik); vertikalet e trupit ankorohen l0. Muri i bazamentit armohet si mur dheu. (praktikë; EC8 s'ka rregull për zonën kritike në bazament) |
| Muri mbi tra transferues | EC8 4.2.3.3: sistemi anësor duhet të vazhdojë pa ndërprerje. Përndryshe ndërtesa është e parregullt në lartësi dhe q ulet 20%. Trau projektohet me kapacitet. |

**Pluginu (dhjetor 2026):** muri që fillon mbi tra (pa mur ose themel poshtë) e merr traun si bazë. Ankerat zbresin deri mbi hekurin poshtë të traut me këmbë drejt brendisë, brenda stafave, pa kunjë. Kontrolli i murit shton "Ankerat në traun …", ndërsa trau merr stafa të dendura nën mur dhe kontrollin e gjerësisë (shih TRARET_MODELET §12). Kur në Revit muri është një element i vetëm për shumë kate, ankerat numërohen një herë, te kati i parë.

## 8. Mbivendosja (EC2 8.7)

- Formula: l0 = α1α2α3α5α6·lb,rqd ≥ max(0.3α6·lb,rqd; 15Ø; 200 mm).
- α6:
  - 1.0 kur mbivendosen < 25% e shufrave;
  - 1.15 për 33%;
  - 1.4 për 50%;
  - 1.5 për > 50%.
- Pluginu: α6 = 1.5, sepse të gjitha shufrat e faqes mbivendosen mbi soletë.

| Betoni | lb,rqd | l0 (α6 = 1.4) | l0 (α6 = 1.5) |
|---|---|---|---|
| C25/30 | 40Ø | 56Ø | 60Ø |
| C30/37 | 36Ø | 51Ø | 54Ø |
| C35/45 | 33Ø | 46Ø | 49Ø |

- Lidhja e dobët (horizontalet pranë majës së betonimit) jep ×1.43.
- Ø12, C30/37 → 700 mm, njësoj si UB ("horizontalet mbivendosen 70 cm, me shufra këndi 70 cm").

---

## 9. Stili VAEKU (Urban Homes, K-10…K-14) – i parazgjedhur

Merret nga projekti i studios "Objekt shërbimi dhe banimi 7–8 kate me 2 kate parkim nëntokë" (DIAFRAGMA 1–3, prerja A-A e murit të bodrumit). Ngjyrat dhe formatimi i fletëve mbeten tonat; ndryshon mënyra e armimit:

| Pjesa | Stili VAEKU | Rregulli (`vk_rregullat.json`) |
|---|---|---|
| Horizontalet e mureve sizmike | **Shufra shpërndarëse** të drejta në të dy faqet, në gjithë trupin e murit. **Stafat e mbyllura vihen vetëm te takimet e mureve (L, T, +) dhe te skajet e murit** (elementet skajore), jo sa gjithë krahu (Urimi, dhjetor 2026). Te skajet e lira dhe anët e dyerve horizontalet mbyllen me kapëse U; te qoshet me L jashtë dhe brenda. Opsion: `wallHorHoops` = true jep stafë të mbyllur për çdo krah (dy U kur > 12 m), si disa diafragma te Urban Homes. | `wallHorHoops` = false |
| Maja e vertikaleve | Kthim 90° në soletë: 15 cm për Ø12, 20 cm për Ø16–Ø20 (10Ø ≥ 15 cm), nga ana ku është soleta. Pa kapëse U. Kapëset U mbeten vetëm te dritaret. | `wallTopHook` = true |
| Arkitrat | Shufrat lart e poshtë me kthim 90° (20 cm) në të dy anët, zgjatur l0 përtej hapjes; shufra anësore Ø12 çdo ≤ 30 cm kur arkitra > 50 cm; stafa të mbyllura. | `lintelHooks`, `lintelSkinDia`, `lintelSkinSpacing`, `lintelShare` |
| Elementet skajore | Stafa të mbyllura Ø8/10 në skaje dhe qoshe (si më parë). | – |
| Lidhëset | Në projektin e studios janë kapëse Ø8/50 me një degë; këtu mbeten **të mbyllura** (rregulli i Urimit: asnjë lidhëse me një degë), me të njëjtën dendësi (≥ 4/m²). | `wallLinkGrid` |
| Muret e bazamentit | Horizontalet të drejta, të ankoruara te muret anësore (L te qoshet), vertikalet me këmbë poshtë dhe kthim në soletë lart. | – |

Kontrolli: kur përdoret opsioni `wallHorHoops`, stafa e mbyllur numërohet si një shufër në secilën faqe (As horizontal i dy faqeve).

Fletët: prerjet në plan janë gjithmonë 1:25; fleta mbushet me prerje me radhë (muri i vetëm: në fletën e vet, pas pamjes) dhe pastaj vazhdon fleta tjetër; vendndodhja rri gjithmonë në cepin poshtë djathtas të fletës.

## 10. Mënyra e armimit si te projekti i referencës "Objekti D" (dhjetor 2026)

Urimi: "i dua ekzaktësisht si kjo, por vetëm me ngjyrat dhe sistemin tonë".

| Pjesa | Si armohet | Rregulli |
|---|---|---|
| Horizontalet | Shufra të drejta për çdo faqe, deri te faqja e skajit ose e qoshes (te qoshja dhe T-ja deri te faqja e largët e murit tjetër). Në trup rrinë jashtë vertikaleve; para elementit skajor thyhen (1:5) dhe hyjnë brenda stafave, ndërmjet stafës dhe vertikaleve të skajit. Pa kapëse U dhe pa L kur skaji ka element skajor. Krahët pingulë te qoshja zhvendosen +Ø në lartësi. | `wallHorCrank` = true |
| Vertikalet | **Urimi (dhjetor 2026): kat për kat si te kolonat** – çdo shufër fillon te soleta (ose ankeri në themel) dhe del l0 mbi soletën sipër (gjatësia me numër fiks, p.sh. 410), ku fillon shufra e katit tjetër; asnjë mbivendosje në mes të murit. Opsioni i Objektit D (`wallVertStagger` = true): çdo vijë vertikale (ankeri + katet që vazhdojnë drejt) është një shufër e vazhdueshme e prerë në copa: e para 3 m ose 4 m sipas grupit, të mesmet 6 m, e fundit me kthimin në soletë. Gjatësitë 3/4/6 m dalin nga 12 m pa firo. Grupet: vertikalet e skajeve alternojnë (○ ◐), trupi është grup më vete (●), kështu që mbivendosjet nuk bien në të njëjtën kuotë. Te dritaret dhe te ndryshimi i trashësisë vertikalja ndahet si më parë. | `wallVertStagger` = false (Urimi); opsioni: `wallVertFirst` = [3000, 4000, 4000], `wallVertPiece` = 6000 |
| Elementet skajore | Stafa të mbyllura (Ø8/10 në zonën kritike, /20 jashtë saj); vertikalet e skajit futen Ø e stafës + Ø e horizontales. | – |
| Lidhëset | Te projekti i referencës janë kapëse S dhe C me grepa; këtu mbeten të mbyllura (rregulli i Urimit). | – |

Kontrolli i rrjetës vertikale merr të gjitha copat e murit që presin mesin e katit (copat kalojnë katet).

### Fleta e murit (si K-11 te Objekti D, me ngjyrat dhe kartushin tonë)

- **Pamja 1:50**: rrjeta e plotë e faqes së dukshme (të gjitha vertikalet dhe horizontalet, vija të holla), copat e soletave në të dy anët, kuotat e kateve majtas.
- **Djathtas murit**, nga e majta në të djathtë:
  - zinxhiri i zonave të stafave për kat (soleta | skaji | mesi | skaji);
  - krehri i stafave me "StØ8/10" dhe "StØ8/20";
  - krehri i horizontaleve me "(nr) ShØ12/20".
  - Jashtë zonës kritike stafat dendësohen pranë soletave: s/2 në max(hlir/4, 60 cm), si te kolonat (`wallHoopEnds`).
- **Korsitë kat për kat** (Urimi): për çdo kat forma e çdo pozicioni vertikal me "(nr) nØd L=", numri mbi mbivendosjen më të gjatë; djathtas korsive zinxhiri ku fillon dhe mbaron çdo shufër (ankeri në themel, soleta, l0 mbi soletë, maja), si te kolonat.
- **Korsitë sipas grupeve** ○ ◐ ● (vetëm me `wallVertStagger` = true): copat e çdo grupi njëra mbi tjetrën me "nØd L=" dhe kuotën e mbivendosjes. Sipër vihet legjenda "M1 – grupet e vertikaleve: ○ 16Ø16 ◐ 8Ø16 ● 20Ø12".
- **Prerjet e kafazit (K-15)**:
  - "nØd" pingul te çdo element skajor, midis murit dhe kuotave;
  - zinxhiri i kuotave me lc të elementeve skajore;
  - "Ø12/20" brenda kafazit.
  - Rreth çdo muri, jashtë kuotave:
    - horizontalet e kuotës së prerjes, një për faqe, me thyerjet drejt njëra-tjetrës, brinjët dhe "(nr) ShØ12/20 L=";
    - më tej, skicat e stafave dhe lidhëseve në shkallën e prerjes, secila pranë vendit ku vihet, me "(nr) StØ8/10(20)" dhe "L=".
  - Legjenda ○ ◐ ● del sipër prerjes (`wallCoreAround`).
- **Prerjet 1:25**: vertikalet me simbolin e grupit (○ ◐ ●). Nën prerje vjen horizontalja e thyer në shkallën e prerjes, një për faqe, me brinjët (44 | 10 | 185 | 10 | 40.5) dhe "(nr) ShØ12/20 L=290". Pas saj vijnë skicat e stafave.

### Formati, prerjet për çdo kat dhe dy ashensorë (Urimi, dhjetor 2026)

- Pamja 1:50 zë gjithë lartësinë e fletës dhe e përcakton formatin (A3V → A2 → A1V → A0V); shkalla nuk zvogëlohet për ta futur në fletë më të vogël.
- Një prerje për çdo kat (muret, kafazi, kolonat), jo "KATI 1 ÷ KATI 5".
- **Prerjet mbushin fletën e murit (raporti i dhjetorit 2026):** muri i vetëm ka në fletën e vet pamjen, tabelën ELEMENTI dhe aq prerje sa nxënë. Fleta zmadhohet (deri A1V) vetëm kur gjithsej del më pak letër sesa me fletë më vete për prerjet; ato që mbeten shkojnë në fletë horizontale A3, A2H ose A1. Kur pamja dhe tabelat nuk nxënë krah për krah, tabelat dhe prerjet mbushin vendin e lirë rreth pamjes.
- **Prerja e murit të vetëm vizatohet gjithmonë horizontale**, në të njëjtin drejtim si pamja: majtas në prerje = majtas në pamje. Pamja shihet nga poshtë planit; muri vertikal në plan shihet nga e djathta.
- **Skicat e stafave dalin një herë për fletë:** prerja me të njëjtat pozicione shkruan "Skicat 9, 10, 11: si te prerja 1-1".
- **Kafazi i lartë:** kur pamja 1:50 do A1 vertikale, muret me radhë rrinë krah për krah në të njëjtën fletë sa ka vend; djathtas, për secilin, tabela, përmbledhja dhe vendndodhja. Rregulli RF-09 e heq (një mur, një fletë).
- **Muret e lidhura me prerjet në fletë më vete:** kur prerjet e grupit nuk nxënë te fletët e pamjeve, edhe pamjet e këtyre mureve rrinë krah për krah, dhe një mur më tej në radhë kalon përpara kur nxë. Provohen të gjitha vendosjet dhe mbahet ajo me më pak letër.
- **Kafazi i ulët:** kur dy mure nxënë në një A2 vertikale, rrinë njëri nën tjetrin ("KAFAZI – MURI 1, MURI 2"), secili me tabelën, përmbledhjen, arkitrat dhe vendndodhjen e vet. Muri me format ose shkallë të zgjedhur me dorë ka fletën e vet.
- **Prerjet e kafazit** janë në fletë horizontale: A2 horizontal ose A1, ai me më pak letër; fleta e fundit merr formatin më të vogël që nxë. Vendndodhja në cepin poshtë djathtas.
- Koloncinat e bashkimeve: ku një mur e takon (T) ose e kalon (+) një tjetër, muri që kalon merr shufrat e skajit (Ø16–20) dhe stafat e mbyllura në katrorin e takimit dhe në të dy krahët: gjithsej lc ≥ max(0.15·lw; 1.5·bw), krahu ≥ 15 cm (rregulli RM-07). Horizontalet thyhen brenda stafave si te skajet. Kur bashkimi është pranë skajit, qoshes ose derës, të dyja bëhen një element i vetëm. Te kryqi shufrat e katrorit i ka vetëm njëri mur, që të mos dalin dyfish.
- **Muri që takon kolonë nuk krijon koloncinë** (rregulli i Urimit, RM-07, hiqet me "Pa koloncinë ku muri takon kolonë"): skajin e mban kolona me shufrat dhe stafat e saj.
  - Vertikalet e murit nisin te faqja e kolonës; asnjë shufër e murit nuk bie brenda saj.
  - Horizontalet hyjnë deri te faqja e përtejme, brenda shufrave të kolonës, dhe mbyllen me U. Kur kolona është në mes të murit vazhdojnë nëpër të.
  - Kolona L, T ose +: e mban skajin vetëm kur krahu i saj mbush trashësinë e murit. Kur përballë murit bie pjesa bosh, muri ka skajin e vet; kur muri del pjesërisht jashtë krahut, horizontalja e asaj faqeje mbaron ku mbaron betoni.
  - Muret që takohen me njëri-tjetrin pa kolonë (qoshe, L, T, +) dhe kthesat mbajnë koloncinën si më parë.
  - Kontrolli "Kolona si skaj i murit": kur νd > 0.15, sipërfaqja e kolonës duhet të jetë ≥ lc·bw.
  - Në fletë kolona del bashkë me murin, me emrin e saj ("K5 40x60"); te muret e bazamentit ka edhe dy detaje 1:20: qoshja me kolonë dhe muri te kolona.
- Muret që lidhen me kafazin numërohen dhe armohen bashkë me të. Kuotat dhe skicat e çdo muri vihen te ana e lirë e tij; kur aty del një mur tjetër, skicat rrëshqasin pak përgjatë murit ose zhvendosen jashtë tij, dhe vijat e kuotave nuk kalojnë mbi to. Në pamje, muret e lidhura dalin me vija të ndërprera dhe emrin poshtë.
- Kafazi me dy ashensorë: muri ndarës takon murin jugor dhe verior në trup (T). Te çdo T ka element skajor me stafa të mbyllura; horizontalet e murit ndarës thyhen brenda tij. Etiketa "Ø12/20" e trupit vihet në mes të pjesës më të gjatë të trupit, larg T-ve.

## Si i njeh pluginu muret

1. **Copat:**
   - Revit: një mur për kat ose për disa kate. MIDAS: pllaka të rrjetës.
   - Copat bashkohen sipas vijës së aksit dhe ndahen në kate te nivelet.
   - Hapjet merren nga Revit-i (`openings`) ose nga boshllëqet e pllakave të MIDAS-it. Boshllëku që fillon te dyshemeja është derë; ai mbi dysheme është dritare.
2. **Lidhjet:** skaji i një muri brenda trashësisë së një tjetri:
   - në skaj të tij → qoshe **L**;
   - në mes → **T**;
   - në të njëjtën vijë me trashësi ose aks tjetër → vazhdim **I**: dy mure, secili me faqet dhe markën e vet, horizontalet e njërit hyjnë te tjetri. Copa që jashtë kolonave ka më pak se 30 cm mbetet pjesë e fqinjit: aty nuk ka vend për hekurat e vet. Ajo merr trashësinë e fqinjit; mes dy mureve të ndryshëm shkon me më të hollin.
3. **Klasifikimi:**
   - **Kafaz:** emri përmban ASHENSOR/KAFAZ/LIFT/CORE, ose ≥ 3 mure të lidhura brenda 1.2–5.5 m.
   - **Bazament:** të gjitha katet nën tokë dhe dheu në njërën anë (s'ka element tjetër të bazamentit përpara faqes), ose emri PODRUM/BAZAMENT/MP.
   - **Muri që ngjitet mbi tokë është diafragmë**, edhe kur tipi i tij quhet "bazament" (i njëjti tip përdoret shpesh te muret e shkallëve deri në tarracë). Mbetet mur kundër dheut vetëm kur atje lart marka është MP… ose tipi thotë "mbajtës". Kur takon kafazin, armohet me të.
   - **Dheu te diafragma:** kur njëra anë e saj nën tokë është pa ndërtesë, katet nën tokë llogariten edhe si mur bazamenti: e njëjta rrjetë në të dy faqet (hapi i kateve lart mbahet kur mjafton një Ø më i madh), mbulesa 5 cm nga dheu, dy rreshta te kontrolli (vertikalet dhe prerja) dhe shënim në fletë. Muri me ndërtesë në të dyja anët nuk merr shtytje dheu, as në modelin e MIDAS-it.
   - Të tjerat: **mur sizmik**.
   - Kur muri i katit poshtë është krejt nën tokë, të paktën dy herë më i gjatë dhe pa hapje poshtë murit lart, ai është **mur tjetër**: muri i bazamentit dhe diafragma mbi të armohen dhe vizatohen veç e veç.
4. **Fletët:**
   - Kafazi: prerje në plan dhe pamje vertikale për çdo mur.
   - Bazamenti: **një fletë tip** me tabelën e të gjitha mureve të bazamentit dhe prerjen tip me izolimin.
   - Muret sizmike: pamje dhe prerje për çdo grup të njëjtë.
   - Muri i bazamentit që takon mure të tjera (kafazin, diafragmat) armohet dhe numërohet vetëm te fleta tip, jo edhe te muret që takon.
   - Te prerja e një bashkësie dalin edhe 80 cm e para të mureve fqinje që armohen diku tjetër, me vijë këputjeje dhe emrin e tyre.

## Grupi i mureve (zgjedhja e Urimit)

Kërkesa: "tek muret funksioni i grupimit, që unë zgjedh ca mure që janë të lidhur me njëra-tjetrën dhe ato armohen bashkë me koloncinat, me hapjet
e nevojshme". Pa grup, programi i bashkon vetë muret që takohen (L, T, +). Me grup vendos Urimi:

| Çfarë | Rregulli |
|---|---|
| Kush hyn | Muret që takohen, mbajnë të njëjtën kolonë, qëndrojnë njëri mbi tjetrin ose i lidh një tra. Muret e palidhura refuzohen me arsyen. |
| Sa kate | Muri hyn i gjithë, në të gjitha katet e tij, edhe kur zgjidhet vetëm në një kat. |
| Armimi | Koloncinat te qoshet, L, T, + si zakonisht; te kolona skajin e mban kolona. Hapjet me arkitrat dhe shufrat rreth tyre. |
| Fletët | Një prerje e përbashkët për çdo kat, pastaj pamja e secilit mur (një mur, një fletë), me tabelën e grupit. |
| Muret jashtë grupit | Nuk armohen aty; te prerja duket fillimi i tyre. |
| Muri i bazamentit | Kur Urimi e fut në një grup, del nga fleta tip dhe armohet me grupin. |
| Emrat | Emri i grupit jepet lirisht ("GRUPI 1", "BËRTHAMA B"); grupi me një kafaz brenda merr emrin e kafazit. Muret e mbajnë emrin e tyre. |
| N te baza | Mesatarja e σ mbi muret e grupit që takohen, si te kafazi (zgjedhje e programit, jo e normës). |

Kodi: `Analysis/WallGroups.cs`, `Edit/Plan/PlanEditorGroups.cs`, `Drawing/WallSheet.cs` (`Neighbours`), testet `WallGroupsTests.cs`.

---

## Burimet

- [S1] Dlubal RF-CONCRETE Surfaces – minimum reinforcement of walls: https://dlubal.com/en/downloads-and-information/documents/online-manuals/rf-concrete-surfaces/004706
- [S2] Tekla Structural Designer – vertical bars walls EC2: https://support.tekla.com/doc/tekla-structural-designer/2024/ref_designparametersforverticalbarswallsec2
- [S3] Designers' Guide to EC2: https://issuu.com/ericrazanabola/docs/designer_guide_ec2/207
- [S5] Tekla – horizontal bars walls EC2: https://support.tekla.com/doc/tekla-structural-designer/2025/ref_designparametersforhorizontalbarswallsec2
- [S6] Structville – detailing of columns to EC2: https://structville.com/2020/04/detailing-of-columns-to-eurocode-2.html
- [S7] Eng-Tips – links in walls EC2: https://www.eng-tips.com/threads/how-to-know-the-size-dimensions-of-transverse-links-to-be-provided-for-concrete-walls-eurocode-2.501322
- [S8] UniWA – rregullat e dimensionimit EC8: https://eclass.uniwa.gr/modules/document/file.php/PEY118/Kanones%20diastasiologisis%20EC8%20POLY%20KALO.pdf
- [S9] HKU IRASD19 – Looi: https://www.civil.hku.hk/IRASD19/pdf/IRASD19%20LOOI_D.pdf
- [S10] GeoStru – duktiliteti lokal i mureve: https://help.geostru.eu/rc-sec-en/en/dutilita_locale_pareti.htm
- [S12] Dlubal – EC8 shear walls: https://www.dlubal.com/en/support-and-learning/support/knowledge-base/001971
- [S13] Prota – EC8 shearwall design envelope: https://support.protasoftware.com/portal/en/kb/articles/eurocode-8-shearwall-moment-shear-design-envelope
- [S14] UPatras – EC8 Kapitulli 5: https://eclass.upatras.gr/modules/document/file.php/CIV1516/Chapter%205.pdf
- [S15] EN 1998-1:2004 (tekst): https://vdoc.pub/documents/en-1998-1-2004-eurocode-8-design-of-structures-for-earthquake-resistance-part-1-general-rules-seismic-actions-and-rules-for-buildings-bs-en-1998-1-2004-29cij48nf2dg
- [S16] GeoStru – prerja e mureve: https://help.geostru.eu/rcsec/en/verifiche_a_taglio_pareti.htm
- [S19] NZ Natural Hazards – laps in walls (2024): https://www.naturalhazards.govt.nz/assets/Publications-Resources/3925-Final-Report-July-2024.pdf
- [S21] STRUCTURE magazine – wall corners: https://structuremag.org/?p=14910
- [S22] Eng-Tips – retaining wall reinforcement: https://eng-tips.com/threads/retaining-wall-reinforcement.479389
- [S23] DergiPark – coupling beams: https://dergipark.org.tr/en/download/article-file/2888705
- [S25] ACI – openings in walls: https://www.concrete.org/publications/internationalconcreteabstractsportal/m/details/id/51664056
- [S26] Camden – basement impact assessment: https://camdocs.camden.gov.uk/CMWebDrawer/Record/8280628/file/document
- [S27] UMass Lowell – earth pressures: https://faculty.uml.edu/spaikowsky/Teaching/14.533/documents/EarthPressures_2013_updated.pdf
- [S29] CLW – EN 1992-3 tightness classes: https://clw.consulting/knowledge/eurocode-2-3-tightness-class-crack-width-waterproof-concrete/
- [S31] The Concrete Centre – BS 8102:2022: https://concretecentre.com/News/2022/Watertight-concrete-structures-to-BS-8102-2022.aspx
- [S33] Baunetz Wissen – Weiße Wanne: https://www.baunetzwissen.de/beton/fachwissen/weisse-wannen/bauteildicke-und-fugenausbildung-151086/gallery-1/1
- [S35] Dlubal – minimum reinforcement for crack control: https://dlubal.com/en/downloads-and-information/documents/online-manuals/rf-concrete-surfaces/004745
- [S36] White Rose – walls restrained at their base: https://eprints.whiterose.ac.uk/140901/3/Imposed%20loading%20effects%20on%20reinforced%20concrete%20walls%20restrained%20at%20their%20base.pdf
- [S39] Eurocode Applied – concrete cover: https://eurocodeapplied.com/design/en1992/concrete-cover/details/ec2-concrete-cover-detailed-calculation
- [S42] For Construction Pros – wall cracks: https://www.forconstructionpros.com/concrete/equipment-products/repair-rehabilitation-products/article/21952625/how-to-control-concrete-wall-cracks
- [S44] JRC – Eurokodet në Shqipëri: https://eurocodes.jrc.ec.europa.eu/sites/default/files/2025-02/CR_Albania.pdf
- [S45] Baustoffshop – perimetri i izoluar: https://www.baustoffshop.de/infothek/kellerdaemmung-von-aussen/
- [S47] BNP / Soprema – below-grade waterproofing: https://continuingeducation.bnpmedia.com/courses/soprema-inc/below-grade-waterproofing-systems-and-design/3
- [S48] Forum Verlag – DIN 4095 drenazhi: https://www.forum-verlag.com/fachwissen/bau-und-geb%C3%A4udemanagement/din-4095-drainage-aktuelle-vorgaben-zu-draenanlagen
- [S51] Dresden – izolimi i elementeve në kontakt me dheun: https://www.dresden.de/de/stadtraum/umwelt/umwelt/klima-und-energie/klimaanpassung/inklibau/anpassungsmassnahmen/inklibau_abdichtung_erdberuehrter_bauteile.php
- [S52] The Concrete Centre – detailing lecture: https://concretecentre.com/TCC/media/TCCMediaLibrary/PDF%20attachments/Lecture-9-Detailing-PHG-A1-Rev-12-16-Nov-17.pdf
