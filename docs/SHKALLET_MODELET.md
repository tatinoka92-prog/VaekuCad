# Shkallët – katalogu i armimit

Rregullat për shkallët në beton të armuar: krahë me pllakë të pjerrët, pushime, gjunjë, shkallë tërthore, konsola,
helikoidale, spirale, mbi tokë, "sharrë", të parafabrikuara. Sipas EC2/EC8, NTC 2018 dhe praktikës italiane e shqiptare.
Shembujt e Urimit për shkallët janë fletët 39–40 të Objektit D. Urimi i rishikon vetë; këtu nuk janë përdorur.

Etiketat:
- [C] klauzolë kodi;
- [NDP] vlerë e rekomanduar që Aneksi Kombëtar mund ta ndryshojë;
- [P] praktikë;
- [U] e pakonfirmuar (duhet parë nga Urimi).

Gjendja:
- ✓ të bëra (`StairDesign`, `StairSheet`, `VKSHKALLE`): §1–§3 krah i drejtë, krah + pushim, U me pushim të ndërmjetëm; §5 gjuri (kryqëzim + lbd, shufër e përkulur në faqen konvekse, 2Ø8); §8 pushimi me tra ose mur te skaji, i supozuar kur mungon (shënim + paralajmërim MEF); krahu mbi radier.
- ✓ të bëra (`StairCurve`, `CurvedForces`, `StairCurveSheet`): §4 shkelësit e kthyer dhe §9 helikoidalja, me elementë të fundmë (R-SH21).
- ✓ të bëra (`StairOther`, `StairOtherSheet`): §6 tërthore, §7a shkelësit konsol nga muri, §12 sharrë (R-SH22).
- ◦ të planifikuara: §7b pllaka konsol tërthor, §7c tra gjuri, §10 spirale me kolonë në mes.

Shënimet:
- `α` = pjerrësia e krahut, `cosα = g/√(r²+g²)`;
- `r` = lartësia e ngritjes, `g` = gjatësia e shkelësit;
- `t` = trashësia e pllakës pingul me pjerrësinë;
- `l` = hapësira në projeksion horizontal;
- `B` = gjerësia e krahut.

---

## 0. Bazat e përbashkëta

### Gjeometria [P]
- **Blondel:** 2r + g = 60–65 cm.
  - r = 15–17.5 cm (≤ 17.5 në shkallët e përbashkëta);
  - g ≥ 28–30 cm.
- **Pushimi:** gjatësia ≥ B dhe ≥ 1.20 m.
- **Gjerësia e krahut:** B ≥ 1.00–1.20 m (nga rregullorja e zjarrit/arkitektura).
- **Trashësia e pllakës:**
  - t ≥ l/25 kur është e mbështetur thjesht; t ≥ l/30 kur ka vazhdimësi;
  - minimumi 12 cm;
  - tipike 15–18 cm për l = 3.5–4.5 m.
  - Dispensat italiane japin 10–15 cm, rrallë 20 cm. Këto vlera janë për krahë të shkurtër.

### Ngarkesat
- **Pesha e krahut** për m² të projeksionit horizontal: g1 = 25·(t/cosα + r/2) kN/m².
  - Shembull: r = 17, g = 29, t = 16 → cosα = 0.862 → g1 = 25·(0.186 + 0.085) = 6.8 kN/m².
- **Pushimi:** g1 = 25·t.
- **Veshja** (mermer në shkelës dhe ngritës, suva poshtë): G2 = 1.5 kN/m² në plan [P].
- **Ngarkesa e përkohshme:**
  - NTC 2018, Tab. 3.1.II, shkallët e përbashkëta: q = 4.0 kN/m² [C];
  - EN 1991-1-1, Tab. 6.2, kat. A shkallët: qk = 2.0–4.0 kN/m², Qk = 2.0–4.0 kN [NDP];
  - Qk vepron vetëm, në katror 50×50 mm, për kontrollin lokal (EN 1991-1-1 6.3.1.2) [C].
- **Ngarkesa e llogaritjes:** pEd = 1.35·(g1 + G2) + 1.5·q, në projeksion horizontal.

### Hapësira e llogaritjes
- **Hapësira efektive:** leff = ln + a1 + a2, me ai = min(t/2, gjerësia e mbështetjes/2) (EC2 5.3.2.2) [C].
- **Krahu i pjerrët:** llogaritet me projeksionin horizontal të hapësirës dhe ngarkesën për m² horizontal.
  M = pEd·l²/8 del i njëjtë me llogaritjen në gjatësinë e pjerrët [P].
- **Krahu mbështetet te pushime që punojnë tërthor:** l = gjatësia horizontale e krahut + (a1 + a2)/2, ku a = gjerësia e pushimit.
  Shtesa ai/2 në secilën anë kufizohet në ≤ 0.9–1.0 m [P: BS 8110 3.10.1.3, IS 456 33.1].
- **Pushimi në të njëjtin drejtim me krahun:** krahu dhe pushimi janë një pllakë e vetme. l = largësia horizontale ndërmjet aksit të mbështetjeve [P].
- **Shkallët me vrimë**, kur hapësirat kryqëzohen në kënd të drejtë (L): ngarkesa e zonës së përbashkët ndahet 50/50 në dy drejtimet [P: BS 8110 3.10.1.2].

### Materialet dhe mbulesa
- **Klasat:** C25/30–C30/37, B500C.
- **Brenda (XC1):** cmin,dur = 15 → cnom = 25 mm [C, NDP: Δcdev = 10].
- **Jashtë (XC3/XC4):** cnom = 35 mm [C].
- **Zjarri** (EC2-1-2 Tab. 5.8, pllakë njëdrejtimëshe) [C]:
  - REI 60: h ≥ 80, a ≥ 20 mm;
  - REI 90: h ≥ 100, a ≥ 30 mm;
  - REI 120: h ≥ 120, a ≥ 40 mm.
  - Shkalla e evakuimit merr klasën e ndërtesës [NDP].

### Kontrollet e përbashkëta
- **Prerja:** pllaka pa stafa, VEd ≤ VRd,c (EC2 6.2.2) [C]. Dispensat italiane: "la soletta non va armata a taglio".
- **Minimumi:** As,min = max(0.26·fctm/fyk, 0.0013)·b·d (9.3.1.1 → 9.2.1.1) [C].
  - C25/30: 0.00135·b·d;
  - C30/37: 0.00151·b·d.
- **Hapi:**
  - kryesoret, në zonën e momentit maksimal: ≤ min(2h, 250) [C, NDP 9.3.1.1(3)];
  - shpërndarëset: ≤ min(3.5h, 450) [C].
- **Shpërndarëset:** ≥ 20 % e kryesoreve (9.3.1.1(2)) [C].
- **Sipër te mbështetjet** kur ngujimi i pjesshëm nuk llogaritet: ≥ 25 % e momentit maksimal të hapësirës.
  Shtrihet ≥ 0.2·l nga faqja e mbështetjes (9.3.1.2(2)) [C].
- **Ulja** (EC2 7.4.2):
  - l/d sipas (7.16) me K = 1.0 (e mbështetur thjesht) ose 1.3 (vazhdimësi në një anë);
  - × 310/σs (≤ 1.5) [C];
  - për shkallët pa trarë anësorë, kur krahu zë ≥ 60 % të hapësirës: +15 % [P: BS 8110 3.10.2.2].
  - Shembull: l = 4.0 m, t = 16, Ø12/15, C30/37 → l/d lejuar ≈ 19 × 1.15 ≈ 22 < 29.9 aktual.
    Kalon vetëm me As,prov ≈ 1.5·As,req, ose me t = 18 cm. Plugini duhet ta bëjë këtë kontroll, sepse shpesh vendos trashësinë.

---

## 1. Krah i drejtë ndërmjet dy mbështetjeve (trarë, mure ose soleta)

### Skema statike
- Pllakë njëdrejtimëshe në drejtimin e ecjes, me hapësirë l (horizontale).
- **Mbështetje të lira:** M = pEd·l²/8.
- **Mbështetje monolite me soletat ose trarët** (vazhdimësi e pjesshme) [P]:
  - hapësira: Mspan = pEd·l²/10;
  - mbështetjet: Msup = pEd·l²/12.
  - Shembulli italian me "appoggi incastrati" jep momentet te ngujimi, te gjuri dhe në hapësirë.
- Forca aksiale N = V·sinα lihet jashtë [P].

### Armimi

| Poz. | Shufra | Rregulli |
|---|---|---|
| 1 | Kryesoret poshtë | Ø10–Ø16 me hap 10–20 cm, sipas M. Shkojnë nga mbështetja në mbështetje dhe ankorohen ≥ lbd në tra/soletë, ose me këmbë 90° sipër. Shtresa e jashtme poshtë. |
| 2 | Shpërndarëset poshtë | Ø8/20 (Ø8/25), ≥ 20 % e Poz. 1. Mbi kryesoret, pingul me ecjen. |
| 3 | Sipër te mbështetjet | ≥ 0.25·As e hapësirës dhe ≥ As,min (tipike Ø10/20). Gjatësia ≥ 0.2·l nga faqja (0.25·l kur llogaritet l²/12). Ankorohet lbd në tra/soletë. |
| 4 | Shpërndarëset sipër | Ø8/25 nën Poz. 3. |
| 5 | Shkelësit | Shih §14. |

### Shembull
- Të dhënat: l = 4.0 m, t = 16, r/g = 17/29, C30/37.
- Ngarkesa: pEd = 1.35·(6.8 + 1.5) + 1.5·4 = 17.2 kN/m².
- Momenti: M = 17.2·4²/8 = 34.4 kNm/m.
- Lartësia efektive: d = 160 − 20 − 6 = 134 mm.
- Hekuri: As = 34.4e6/(0.9·134·435) = 656 mm²/m.
- Rezultati: Ø12/15 (754) poshtë, Ø8/20 shpërndarëse, Ø10/20 sipër, L = 0.25·4.0 = 1.00 m nga faqja.

---

## 2. Krah + pushim në vijë (gjuri tek i njëjti drejtim)
- **Skema:** pllakë e thyer me një ose dy gjunjë, e mbështetur në skajet e jashtme. Hapësira është gjatësia horizontale e plotë.
- **Momenti:** diagrama e momentit merret nga trau i thjeshtë me projeksionin horizontal.
  Momenti te gjuri M(x_gju) ≠ 0, ndaj gjuri është në zonë tërheqjeje.
- **Armimi:**
  - kryesoret e krahut dhe të pushimit kanë të njëjtin hap;
  - te gjuri zbatohet detaji i §5.
- **Pushimi:** merr ngarkesën g1 = 25·t (pa ngritje); në llogaritje përdoret profili i ngarkesës me dy nivele [P].

---

## 3. Shkallë me dy krahë (U, "dog-leg") me pushim të ndërmjetëm

### 3a. Pushimi mbështetet në murin e kafazit, i ngujuar në 1 anë
- **Pushimi:** konsolë nga muri. M = pEd·a²/2 + R·a, ku R = reaksioni i krahëve në skajin e lirë (kN/m).
- **Armimi i pushimit:**
  - kryesoret sipër, Ø12–Ø14/15, të ankoruara në mur lbd me këmbë 90° poshtë;
  - poshtë Ø8–Ø10/20, si minimum.
- **Krahët:** varen në pushim. Pushimi është mbështetje elastike, ndaj krahu llogaritet edhe si i mbështetur thjesht.

### 3b. Pushimi mbështetet në 2 anë të kundërta (punon tërthor, nga muri në mur)
- **Pushimi:** pllakë ose tra i gjerë me hapësirë Bw (gjerësia e kafazit, 2·B + vrima). Mban:
  - ngarkesën e vet pEd·a;
  - reaksionet R të krahëve, si ngarkesë e njëtrajtshme mbi gjerësinë B të secilit krah.
- **Momenti:**
  - Mpushimi = (pEd·a + R)·Bw²/8 për gjithë brezin me gjerësi a (/10 kur muret e ngujojnë) [P];
  - kryesoret e pushimit janë tërthore, pingul me krahët.
- **Krahët:** hapësira deri te aksi i pushimit (§0: + a/2 ≤ 0.9–1.0 m).
- **Kryqëzimi i hekurave:**
  - shufrat e krahut hyjnë në pushim dhe ankorohen lbd përtej mesit të pushimit;
  - kryesoret e pushimit kalojnë sipër tyre poshtë (shtresa e dytë), sepse pushimi ka hapësirë më të madhe;
  - kur momenti i pushimit është më i madh se ai i krahut, pushimi merr shtresën e jashtme dhe krahu shtresën e dytë [P].

### 3c. Pushimi mbështetet në 3 anë (kafaz me mure)
- **Pllaka:** dydrejtimëshe me një skaj të lirë, ku hyjnë krahët. R e krahëve vepron si ngarkesë vije te skaji i lirë.
- **Llogaritja:** me tabela (Czerny/Bareš) ose MEF [P].
- **Skaji i lirë:** U Ø8–Ø10 me hapin e rrjetës dhe 2 shufra gjatësore (EC2 9.3.1.4) [C].

### 3d. Pushimi i lirë (pa mbështetje)
- Kjo është shkallë "dog-leg" me pushim pezull: dy krahët dhe pushimi formojnë një pllakë të thyer në hapësirë.
- Krahët punojnë me përkulje, përdredhje dhe forca në planin e tyre. Kërkohet MEF; skema 2D nuk mjafton [P].
- **Armimi [P]:**
  - t ≥ 20 cm;
  - dy shtresa në dy drejtimet, Ø12/15 sipër dhe poshtë në pushim dhe në 1.0 m të krahëve;
  - U të mbyllura Ø10/15 në skajin e lirë të pushimit;
  - gjunjët me §5 në të dy faqet, sepse momenti ndërron shenjë.
- Në plugin: paralajmërim "pushim pa mbështetje – kërkon MEF".

---

## 4. Shkallë L (pushim në qoshe) dhe me tre krahë
- **Pushimi i qoshes** mbështetet në 2 anë fqinje (muret e qoshes):
  - pllaka është dydrejtimëshe me dy skaje të lira dhe merr reaksionet e të dy krahëve;
  - sipër, rrjetë në qoshen e ngujuar.
- **Zgjidhja e preferuar [P]:** pushimi bëhet pjesë e njërit krah (i vazhdueshëm në drejtimin e tij), ndërsa krahu tjetër mbështetet mbi të.
- **Ngarkesa e zonës së përbashkët:** 50 % në secilin drejtim [P: BS 8110].
- **Tre krahë rreth vrimës** (U me dy pushime):
  - çdo pushim trajtohet si 3a/3b/3c;
  - krahu i mesit (tërthor) mbështetet në dy pushimet: hapësira = gjatësia horizontale e tij + (a1 + a2)/2.
- **Pushimi i qoshes pa asnjë mbështetje:** MEF si 3d.

---

**Shkelësit e kthyer (me erashkë).** Kur ngritjet nuk nxënë në vijën e drejtë të ecjes (shkelësi < 20 cm, p.sh. 15 ngritje në 1.62 m),
ose kur vija e drejtë del jashtë konturit, programi e njeh si shkallë me shkelës të kthyer dhe e llogarit si pllakë të vetme që kthehet (R-SH21), jo si krah i drejtë.
Vija e ecjes lexohet nga kontura (në mes të krahut, me hark te qoshja), prandaj plani K-SP, plani dhe prerjet A-A / B-B të K-SH i
vizatojnë ngritjet rreth qoshes, me shkelësin e vërtetë në vijën e ecjes. A-A kalon përgjatë pjesës më të gjatë, B-B përgjatë pjesës
ku nis shkalla. Dy shkallë krah për krah në të njëjtin kat shkruhen "2 shkallë, një krah" dhe ngritjet e tyre nuk mblidhen. Të njëjtët
shkelës janë edhe në 3D, në IFC dhe te sasia e betonit.
Kur kontura nuk lexohet, mbetet rreshti i kuq "Shkalla e pa projektuar": korrigjo konturën ose numrin e ngritjeve, ose modeloje me krahë dhe pushim.

## 5. Gjuri – detaji klasik (rregull i detyrueshëm)

### Logjika
- Shufra e tërhequr e përkulur nxjerr një forcë radiale drejt qendrës së lakimit: F ≈ 2·Fs·sin(Δα/2).
- Te **faqja konkave** (brenda këndit, qoshja e brendshme), forca radiale shtyn shufrën jashtë betonit dhe e çan mbulesën.
- Te **faqja konvekse**, shufra shtyp betonin dhe mund të përkulet.
- Rregulli: **shufra e tërhequr nuk ndjek qoshen e brendshme.**

### Ku bie
- **Krahu → pushimi i sipërm** (krahu ngjitet dhe bëhet horizontal):
  - faqja e poshtme është konkave;
  - nën momentin pozitiv (poshtë në tërheqje), shufrat e poshtme kryqëzohen.
- **Pushimi i poshtëm → krahu** (fillimi i ngjitjes):
  - faqja e sipërme është konkave;
  - kur ka moment negativ te mbështetja, kryqëzohen shufrat e sipërme;
  - poshtë faqja është konvekse dhe shufrat e poshtme mund të përkulen.
- **Rregulli gjeometrik për pluginin:** te çdo thyerje, faqja në anën e brendshme të kthesës (qendra e lakimit) është konkave.
  Hekuri i asaj faqeje që është në tërheqje kryqëzohet.

### Detaji

| Poz. | Shufra | Rregulli |
|---|---|---|
| A | Shufra e krahut (faqja konkave) | Vazhdon drejt përtej gjurit, deri te faqja e kundërt e pushimit (mbulesa sipër). Gjatësia pas pikës së kryqëzimit të faqeve është ≥ lbd. Mund të marrë këmbë sipër. |
| B | Shufra e pushimit (faqja konkave) | Vazhdon drejt brenda krahut deri te faqja e kundërt, me ≥ lbd pas kryqëzimit. |
| C | Faqja konvekse | Shufra e vazhdueshme, e përkulur rreth gjurit. Mandrina ≥ 4Ø për Ø ≤ 16, ≥ 7Ø për Ø > 16 (EC2 8.3, Tab. 8.1N) [C]. Ose dy shufra të mbivendosura l0. |
| D | Shpërndarëset | 1–2 shufra Ø8 shtesë në kulmin e gjurit, në të dy faqet, që mbajnë kryqëzimin [P]. |

- **Soleta që mbaron afër krahut** (`StairPlate.Room`): programi mat sa beton ka pas skajit të krahut, në tre vija të gjerësisë.
  - Shufrat ndalen te buza e betonit dhe kthehen me këmbë; te krahu që mbërrin mbi një tra të vetëm, edhe shufra e sipërme kthehet poshtë.
  - Momenti i hapësirës ulet në 0.8·M0 vetëm kur soleta vazhdon ≥ 0.2·l pas mbështetjes: më e ngushtë nuk e mban momentin negativ.
  - Krahu që niset nga buza e një hapjeje lidhet anash me pllakën e trashë, nuk qëndron mbi të.
  - Kur mes krahut dhe soletës mbetet boshllëk ≥ 15 cm, kur e prek vetëm një pjesë e gjerësisë, ose kur krahu niset nga toka pa themel, programi e thotë
    te vërejtjet e modelit (me centimetra dhe me kuotën).
- **lbd** (EC2 8.4) [C]:
  - C25/30, kushte të mira: ≈ 40Ø (fbd = 2.7 MPa);
  - C30/37: ≈ 36Ø;
  - shufrat sipër (kushte të dobëta, η1 = 0.7): ≈ 51–57Ø.
- **Praktika:**
  - L pas kryqëzimit ≥ max(lbd, 40Ø), p.sh. Ø12 → 50 cm;
  - libri i projektimit me IS 456 jep 54Ø = 660 mm për Ø12 [P].
- **Forumet e inxhinierëve:** shufrat paralele të pandërprera "dalin nga fundi i shkallës" kur gjuri hapet.
  Kryqëzimi është detaji i pranuar. EC2 Aneksi J.2 (qoshet e kornizave me moment që hap) jep të njëjtën logjikë [C].

---

## 6. Shkallë që punon tërthor (ndërmjet dy mureve ose dy trarëve anësorë)
- **Skema:** pllaka ose çdo shkelës mbështetet te dy muret/trarët anësorë dhe punon në gjerësinë B.
  - M = pEd·B²/8;
  - /10 kur muret e ngujojnë [P].
- **Prerja [P]:**
  - për siguri merret pllaka me trashësi t (pingul);
  - shkelësi rrit ngurtësinë, por nuk llogaritet.
- **Armimi:**
  - kryesoret poshtë tërthore (pingul me ecjen), Ø10/15;
  - shpërndarëset përgjatë ecjes Ø8/20 (≥ 20 %);
  - sipër te muret 25 %·M dhe 0.2·B [C 9.3.1.2];
  - futja në mur ≥ lbd ose me fitila nga muri.
- **Trarët anësorë** (stringer) në pjerrësi: trarë të pjerrët me ngarkesë = pEd·B/2 për secilin.

---

## 7. Shkallë në konsolë

### 7a. Shkelës konsolë nga muri (secili shkelës veç)
- **Skema:**
  - çdo shkelës është konsolë me hapësirë B = 0.8–1.2 m [P, dispensa italiane];
  - punon me përkulje të zhdrejtë dhe përdredhje në rrënjë.
- **Momenti:** M = pEd·g·B²/2 + 1.5·Qk·B (Qk në majë, kontroll lokal).
- **Armimi [P]:**
  - sipër 2Ø12 (≥ 2 shufra) për shkelës, të ankoruara në mur ≥ lbd me këmbë 90° poshtë, ose në kolonën-skaj të murit;
  - poshtë 2Ø8;
  - stafa të mbyllura Ø6/20;
  - trashësia në rrënjë ≥ 12–15 cm.
- **Muri:** merr momentin Σ(M) për lartësinë e shkallës. Kontrollohet si mur me moment jashtë planit.

### 7b. Pllaka e krahut konsolë tërthor nga muri
- **Armimi:**
  - kryesoret sipër, tërthore, Ø10–Ø14/15, të ankoruara në mur ≥ lbd me këmbë;
  - shpërndarëset sipër Ø8/20;
  - poshtë rrjetë Ø8/20.

### 7c. Tra gjuri (tra i pjerrët) me shkelës konsolë nga një anë
- Trau merr përkulje në planin vertikal dhe përdredhje t = pEd·B²/2 (kNm/m) gjatë gjithë gjatësisë.
- Përdredhja te mbështetjet: T = t·Lp/2, ku Lp = gjatësia e pjerrët.
- **Armimi** (EC2 6.3 dhe 9.2.3) [C]:
  - hekuri i përdredhjes mblidhet me atë të përkuljes;
  - stafa të mbyllura me grepa 135°, s ≤ uk/8 dhe ≤ min(b, h);
  - gjatësoret e përdredhjes shpërndahen në perimetër, me hap ≤ 350 dhe ≥ 1 shufër në çdo qoshe.
- **Gjuri i traut:** shufrat kryqëzohen (§5) edhe te trau [P].

---

## 8. Pushimi – tabela e rasteve

| Mbështetja | Skema | Kryesoret | Shënim |
|---|---|---|---|
| 1 anë (mur) | Konsolë | Sipër, Ø12–14/15, futja ≥ lbd + këmbë | R e krahëve në skaj |
| 2 anë të kundërta | Njëdrejtimëshe Bw | Poshtë, tërthore | Ngarkesa vijë nga krahët |
| 2 anë fqinje | Dydrejtimëshe me 2 skaje të lira | Rrjetë poshtë e sipër | Më mirë pushimi pjesë e krahut |
| 3 anë | Dydrejtimëshe, 1 skaj i lirë | Rrjetë poshtë, sipër te muret | U te skaji i lirë (9.3.1.4) |
| 4 anë | Dydrejtimëshe | Rrjetë poshtë, sipër 25 % | Rasti më i lehtë |
| Pa mbështetje | Pllakë e thyer në hapësirë | Dy shtresa në dy drejtimet | MEF, §3d |

---

## 9. Shkallë helikoidale (e lakuar)
- **Analiza:**
  - trau helikoidal është 6 herë statikisht i papërcaktuar (Morgan, Scordelis 1960);
  - koeficientët k1–k3 të Santathadaporn & Cusens (1966) janë në Reynolds & Steedman [P];
  - forcat: Mv (vertikal) në mes dhe në skaje, Mn (anësor), përdredhja T, shtytja horizontale H në mes, prerja V.
- **Zgjidhja e thjeshtuar:** Cusens & Trirojna (1964) treguan se projektimi në gjendjen e fundme vetëm me momentet vertikale ishte i sigurt për shkallën e provuar.
  Në plugin përdoret vetëm si para-dimensionim [P/U].
- **Armimi [P]:**
  - t ≥ 20–25 cm;
  - gjatësoret (sipas helikës) Ø12–Ø16/10–15 sipër dhe poshtë, sepse momentet ndërrojnë shenjë;
  - U të mbyllura tërthore Ø8–Ø10/15 për përdredhjen dhe prerjen;
  - 2Ø16 në skajin e brendshëm dhe të jashtëm;
  - skajet ankorohen në soletë/tra ≥ lbd me këmbë.
  - Skaji i brendshëm ka rreze më të vogël dhe hapi i gjatësoreve atje bëhet më i dendur.
- Në program: llogaritet me elementë të fundmë në hapësirë, armohet, vizatohet dhe hyn te sasitë (R-SH21).

---

## 10. Shkallë spirale rreth kolonës
- **Shkelësit:** konsola nga kolona qendrore (Ø ≥ 25–30 cm) ose nga një bërthamë.
- **Shkelësi [P]:**
  - sipër 2–3 Ø12;
  - shufrat kalojnë nëpër bërthamën e kolonës dhe përkulen poshtë ≥ lbd, ose lidhen me shufrën e shkelësit përballë;
  - poshtë 2Ø8;
  - stafa Ø6/20;
  - trashësia te kolona ≥ 15–20 cm.
- **Kolona:** përkulje nga ngarkesa e pabalancuar e shkelësve (gjysma e shkallës e ngarkuar) dhe përdredhje.
  Spirale Ø8/10, gjatësore ≥ 6Ø14 [P].
- **Variant:** bërthamë çeliku me shkelës të parafabrikuar. Del jashtë pluginit.

---

## 11. Shkallë mbi tokë ose mbi radier (krahu i parë)

- **a) Krahu mbi mbushje të ngjeshur:**
  - pllaka t = 12–15 cm, mbi beton të varfër C12/15 10 cm;
  - rrjetë Ø8/20 sipër, mbulesa 40;
  - nën ngritjen e parë, tra themeli 40×50 me 4Ø12 dhe Ø8/20 [P].
- **b) Krahu nis nga radieri ose soleta e bodrumit:**
  - fitilat nga radieri kanë të njëjtin Ø dhe hap si kryesoret e krahut;
  - ankorohen në radier ≥ lbd, me këmbë mbi rrjetën e poshtme;
  - mbivendosja l0 me Poz. 1 (EC2 8.7, α6 = 1.5 kur të gjitha mbivendosen në një prerje) [C];
  - fitila sipër Ø10/20.
- **c) Shkelësit mbi radier:**
  - beton mbushës mbi radier pa hekur strukturor;
  - ose rrjetë Ø8/20 kur h > 30 cm.
- **d) Krahu i parë mbi tokë dhe pjesa tjetër e varur:**
  - nyje ndarëse ose mbështetje në tra themeli;
  - kurrë pllakë e varur që "rri" në tokë pa nyje [P].

---

## 12. Shkallë "sharrë" (pa pllakë, folded plate)
- **Skema:**
  - ngritësit dhe shkelësit formojnë pllakë të palosur;
  - ngritësi punon si tra i lartë, shkelësi si pllakë;
  - analiza zakonisht me MEF; Cusens jep momentin në mes me energjinë e deformimit [P].
- **Armimi [P]:**
  - trashësia e ngritësit dhe e shkelësit ≥ 15 cm;
  - në çdo qoshe të brendshme shufrat kryqëzohen (§5), sepse çdo hap është një gjunjë;
  - lidhëse të mbyllura (çifte U) në çdo hap;
  - gjatësore Ø10–Ø12 në çdo qoshe, në gjithë gjerësinë;
  - studimet tregojnë se armimi në plan ose trekëndor rrit ndjeshëm kapacitetin.
- **Kontrolli:** shpesh vendos ulja dhe dridhjet, jo rezistenca. Duhen kontrolluar l/d dhe frekuenca f1 [P].

---

## 13. Shkallë të parafabrikuara (EN 14843)
- **Llojet:** krahë/pushime monolitë, ose shkelës të veçantë. Mbështetje të thjeshta (konsola, mure, trarë), bulona ose hekur me beton në vend [C].
- **Betoni** ≥ C30/37 për elementët e armuar [C, EN 14843].
- **Mbështetja:**
  - a = a1 + a2 + a3 + √(Δa2² + Δa3²) (EC2 10.9.5.2) [C];
  - për pllaka me σ ≤ 0.15·fcd: a1 = 25 mm;
  - praktikë ≥ 100 mm mbi konsolë, me jastëk elastomer 10 mm [P].
- **Nyja e përgjysmuar** (half joint): model shtylla-tërheqëse (EC2 6.5, 10.9.4.6), me U vertikale pranë nyjes dhe shufra horizontale në dhëmb [C].
- **Sizmika:**
  - një skaj i fiksuar me kunj Ø16–20;
  - skaji tjetër rrëshqitës, me vrimë të zgjatur dhe hapësirë ≥ dr + 10 mm (§15) [P].

---

## 14. Shkelësit (hundët)
- **Shkelësit e derdhur bashkë me pllakën** (praktika shqiptare) [P]:
  - 1Ø8 (Ø10) gjatësor në hundën e çdo shkelësi, në gjithë gjerësinë B;
  - kapëse në formë L ose Z Ø6/25 (Ø8/25) që ndjekin ngritësin dhe shkelësin dhe kapen në rrjetën e sipërme të pllakës.
- **Shkelësit me tulla ose beton të varfër** pas derdhjes: pa hekur. Trashësia t mbetet e vetmja strukturore.
- **Vizatimi italian:** "dettaglio tipico del gradino" dhe detaji i mbulesave në 1:10.

---

## 15. Sizmika (EC8)
- **Shkalla si shtyllë diagonale:**
  - krahët monolitë lidhin dy kate dhe marrin forca aksiale të mëdha;
  - modelohen në 3D (MIDAS) ose ndahen me mbështetje rrëshqitëse [P].
- **Kolonë e shkurtër:**
  - pushimi në gjysmë-kati, i mbështetur te kolonat, krijon kolona me lc/hc < 3;
  - gjithë lartësia e kolonës bëhet zonë kritike, me stafat e zonës kritike (EN 1998-1 5.4.3.2.2(5)P) [C];
  - prerja me projektimin sipas kapacitetit, si te mbushjet e pjesshme (5.9) [C].
- **Mbështetja rrëshqitëse [P]:**
  - një skaj i krahut mbi 2 shtresa PTFE ose neopren;
  - pa hekur që e kalon nyjen;
  - hapësira ≥ dr (zhvendosja relative ndërkatëshe e llogaritjes, EC8 4.4.3.2) + 10 mm, tipike 3–5 cm, e mbushur me material të shtypshëm.
- **Shkallët brenda kafazit me mure:** pushimet mbështeten te muret. Efekti diagonal është më i vogël, sepse muret janë shumë më të ngurtë.
- **Armimi në zonë sizmike [P]:**
  - kryesoret e krahut vazhdojnë në të dy faqet në 1.0 m te çdo mbështetje;
  - minimumi sipër Ø10/20, sepse momenti ndërron shenjë nën tërmet.

---

## 16. Vizatimi (fleta K-SH, propozim)
1. **Prerja gjatësore** sipas vijës së ecjes, 1:20 ose 1:25:
   - betoni, shkelësit, pushimet, trarët dhe soletat e mbështetjes, kuotat;
   - çdo shufër në formën e vërtetë me numrin e pozicionit;
   - gjunjët me kryqëzimin e dukshëm.
2. **Plani** 1:50:
   - krahët me shigjetën e ngjitjes;
   - shpërndarja e hekurave të pushimit dhe vijat e prerjes.
3. **Prerja tërthore** e krahut, 1:20: kryesoret si pika, shpërndarëset, shkelësit me hundët.
4. **Skicat e shufrave** të shpalosura me brinjët (si te fletët K-TH), tabela e hekurit dhe përmbledhja.
5. **Shënimet:** betoni, mbulesa, q, nyja rrëshqitëse.
6. **Prerjet e objektit në lartësi** (A-A gjatësore, B-B tërthore, 1:50, fleta vertikale, e para e çdo shkalle): gjithë lartësia e shkallës nga themeli te kati i fundit, me soletat, trarët, kolonat dhe muret pranë, betoni gri pa ndarje ndërmjet elementeve monolitë, pamja pas prerjes me vija të holla, kuotat e kateve dhe pushimeve, akset. Rregulli R-SH20.
- Shembulli italian (Rampe, scale e pianerottoli – Armatura):
  - prerja tip 1:20;
  - "dettaglio tipico del gradino";
  - detaji i mbulesave 1:10.

---

## Rregullat për pluginin

### R-SH1 Gjeometria
- **Të dhënat:** r, g, n, B, t, a1, a2, tipi i mbështetjeve.
- **Llogaritjet:**
  - α = atan(r/g);
  - lH = n·g (pa pushimet);
  - L = lH/cosα.
- **Paralajmërimet:**
  - 2r + g jashtë 60–65 cm;
  - r > 17.5 cm.

### R-SH2 Trashësia
- t ≥ max(l/25, 12 cm) kur është e mbështetur thjesht; t ≥ max(l/30, 12 cm) kur ka vazhdimësi.
- Rrumbullakoset lart në 1 cm.
- Vlerat e paracaktuara: 15 cm (l ≤ 3.75 m), 16 (≤ 4.0), 18 (≤ 4.5), 20 (≤ 5.0), 22 (≤ 5.5).

### R-SH3 Ngarkesat
- Krahu: g1 = 25·(t/cosα + r/2); pushimi: g1 = 25·t.
- G2 = 1.5 kN/m² (`StairFinish`).
- q = 4.0 kN/m² (`StairLive`; 2.0 brenda banesës).
- pEd = 1.35·(g1 + G2) + 1.5·q.

### R-SH4 Hapësira
- l = largësia horizontale aks–aks e mbështetjeve, ose ln + min(t, bsup)/2 në çdo skaj.
- Te pushimi tërthor: + min(a/2, 0.9 m) në çdo anë.

### R-SH5 Momentet
- Mbështetur thjesht: M = pEd·l²/8.
- Të dy skajet monolitë me soletë ose tra (h_mbështetjes ≥ t):
  - Mspan = max(pEd·l²/10, 0.8·pEd·l²/8);
  - Msup = pEd·l²/12.
- Mbështetjet e lira: Msup = 0.25·Mspan [C].
- Krah + pushim në vijë: momenti me profil ngarkese me dy nivele (trau i thjeshtë).

### R-SH6 Kryesoret poshtë
- As = M/(0.9·d·fyd), d = t − c − Ø/2.
- Merret Ø më i vogël nga {10, 12, 14, 16} me hap 100–200 (në hapa 25 mm).
- smax = min(2t, 250).
- As ≥ As,min (9.2.1.1).

### R-SH7 Shpërndarëset
- As ≥ 0.2·As,kryesore dhe ≥ Ø8/25.
- Vlera e paracaktuar: Ø8/20.
- smax = min(3.5t, 450).

### R-SH8 Sipër te mbështetjet
- As ≥ max(Msup/(0.9·d·fyd), As,min, Ø10/20).
- Gjatësia nga faqja: 0.2·l kur Msup = 0.25·Mspan, 0.25·l kur Msup = l²/12.
- Brenda mbështetjes: lbd + këmbë 10Ø.

### R-SH9 Gjuri
- Te çdo thyerje gjendet faqja konkave (ana e qendrës së kthesës).
- Shufrat e asaj faqeje kryqëzohen kur ajo faqe mund të jetë në tërheqje: poshtë gjithmonë te gjuri krah → pushim i sipërm; sipër kur Msup ≠ 0.
  - Secila shufër vazhdon drejt deri te mbulesa e faqes së kundërt dhe ≥ max(lbd, 40Ø) pas pikës ku priten faqet (Ø12 → 50 cm, Ø14 → 60 cm, Ø16 → 65 cm; sipër × 1.4).
- Faqja konvekse: shufra e përkulur, mandrina 4Ø (Ø ≤ 16) ose 7Ø.
- 2Ø8 shtesë në kulmin e gjurit.
- Pushimi që del < 30 cm përtej kokës së krahut (zakonisht i zhvendosur mbi vetë krahun) nuk kalon: kontrolli "Pushimi përtej krahut".

### R-SH10 Ankorimi në mbështetje
- Kryesoret poshtë hyjnë ≥ max(10Ø, lbd·(As,req/As,prov)) nga faqja.
- Kur tra/soleta nuk e nxë: këmbë 90° lart, 15Ø.
- Lartësia e këmbës = t − 2c.

### R-SH11 Ulja
- l/d sipas EC2 (7.16a/b) × K × min(1.5, 500·As,prov/(fyk·As,req)) × 1.15 (shkallë pa tra anësor, krahu ≥ 60 % i l).
- Kur nuk kalon: rritet As deri në 1.5·As,req, pastaj t me +1 cm.

### R-SH12 Prerja
- VEd = pEd·l/2 ≤ VRd,c (6.2.2), pa stafa.
- Kur nuk kalon: "✗ rrit t".

### R-SH13 Pushimet
Sipas §8:
- konsolë: M = pEd·a²/2 + R·a, sipër;
- 2 anë: M = (pEd·a + R)·Bw²/8 (ose /10);
- 3 anë: tabelë pllake me 1 skaj të lirë + U në skaj.
- Pa mbështetje: ✗ "kërkon MEF".

### R-SH14 Tërthor dhe konsolë
- Tërthor: M = pEd·B²/8 (ose /10).
- Shkelës konsolë: M = pEd·g·B²/2 + 1.5·Qk·B, 2Ø12 sipër për shkelës.
- Tra gjuri: përdredhja t = pEd·B²/2, stafa të mbyllura, s ≤ min(uk/8, b, h).
- Çfarë bën programi: R-SH22.

### R-SH15 Shkelësit
- 1Ø8 në hundë dhe kapëse Ø6/25, vetëm kur `StairStepsMonolithic` = true (vlera e paracaktuar).

### R-SH16 Mbi tokë
- Krahu me kuotë fillimi në radier: fitila me Ø dhe hap të kryesoreve, lbd në radier + këmbë 15Ø mbi rrjetën e poshtme.
- Mbivendosja l0 = α6·lbd, me α6 = 1.5.

### R-SH17 Sizmika
- Pushimi i mbështetur te kolona në gjysmë-kati: kolona merr flamurin "e shkurtër" → zona kritike në gjithë lartësinë.
- Opsioni `StairSliding`: skaji i sipërm pa hekura që kalojnë, hapësira = max(30 mm, dr + 10).

### R-SH18 Mbulesa
- XC1: 25 mm; jashtë: 35 mm.
- Zjarri: a ≥ 20/30/40 mm për REI 60/90/120.

### R-SH19 Paralajmërimet "kërkon MEF"
- Pushim i lirë dhe shkallë L me pushim të pambështetur; format e tjera (helikoidale, e kthyer, konsol, sharrë, tërthore) vetëm kur kontura, ngritjet ose vija e ecjes nuk lexohen.
- Shkalla që nuk projektohet del e kuqe te lista e shkallëve dhe te kontrolli, me arsyen; vizatohet vetëm gjeometria e saj dhe hekuri i saj nuk hyn te sasitë.

### R-SH20 Prerjet e objektit në lartësi
- **Fleta e armimit** është A2 horizontale: prerjet e krahëve, plani me prerjen tërthore, të dhënat me përmbledhjen dhe tabela e hekurit në një rresht (deri në 3 kolona). Kalon në A1 vetëm kur nuk nxë.
- Për çdo shkallë (markë) fleta e parë K-SH: A-A gjatësore dhe B-B tërthore, 1:50, nga themeli deri te kati i fundit, në fletë vertikale (A2 → A1V → A0V); për ndërtesat e ulëta në A2 horizontale, kur aty nxë dhe A1V do të mbetej gjysmë bosh.
- E njëjta markë në dy vende (kafazet e dy kullave): shkallët e njëjta, edhe të pasqyruara, vizatohen një herë me (×2) dhe hekuri numërohet për të dyja; të ndryshmet dalin veç, me aksin te emri, p.sh. SHK1 (C/4).
- Planet e prerjes:
  - A-A përgjatë boshtit të krahut më të gjatë (i pari nga poshtë), duke parë nga mesi i shkallës;
  - B-B përgjatë krahut të parë pingul (shkalla L); kur s'ka, tërthor nëpër mes të një shkelësi të krahut të parë (jo mbi vijën e ngritjes);
  - helikoidalja: A-A nëpër qendër, paralel me tangenten e ngritjes së parë; B-B nëpër qendër, pingul me të.
- Betoni i prerë gri me konturin e bashkimit: asnjë vijë ndërmjet krahut, pushimit, soletës, traut dhe radierit (monolitë, si RUBINI).
- Pamja pas planit: konturet e elementeve me vija të holla; pjesët e fshehura pas elementeve më afër hiqen; ato që duken vetëm nëpër hapje (vrima e shkallës) me ndërprerje.
- Kuotat: katet majtas me emrin, pushimet pa emër; djathtas "n×r=…" për çdo krah dhe lartësia e katit; poshtë akset, "(n−1)×g=…" i krahëve të prerë dhe pushimet; akset me rrathë poshtë.
- Hekurat: kryesoret e krahëve të prerë paralel me planin, nga fleta e armimit (shënim "hekurat e krahëve të prerë sipas K-SH-…").
- Plani 1:50 (1:100 kur është i madh) me vijat A-A/B-B, kolonat e muret e prerë, pushimet me kuotë, shkelësit dhe vija e ecjes; tabela: kati, paraqitja, mënyra, krahë, n × r / g, B, t.
- Llojet: monolite (U, një krah, në vijë, L, tre krahë), helikoidale (vija e ecjes e lakuar nga Revit-i), konsol (shkelës të veçuar nga muri), sharrë (pllakë e palosur, t konstante), tërthore (pllakë shkelësish ndërmjet mureve). Mënyra njihet nga tipi i Revit-it (HELIK/SPIRAL, KONSOL, SHARR/PALOS, TËRTHOR) ose nga vija e lakuar.
- Llojet konsol, sharrë dhe tërthore kanë fletët e veta të armimit (R-SH22); prerjet në lartësi i referohen atyre.

### R-SH21 Krahu helikoidal dhe krahu me shkelës të kthyer
- **Modeli:** pllaka ndahet në trekëndësha (6 zhvendosje për nyje, përkulja dhe forcat në plan bashkë; `ShellFe`). Helikoidalja llogaritet në hapësirë, në lartësinë e vet; krahu i kthyer në plan, me trashësinë pingul, ndërsa ulja shumëzohet me 1/cosα. Modeli u krahasua me pllakën katrore të tabelave, konsolin e drejtë e të pjerrët, shufrën në përdredhje dhe një helikoidale të llogaritur si ramë në hapësirë.
- **Ngarkesat:** si krahët e drejtë: krahu 25·(t/cosα + r/2), pushimi 25·t, veshja, e përkohshmja; 1.35G + 1.5Q.
- **Skajet:** dy gjendje, pllaka e katit e mban kthimin plotësisht ose pjesërisht; hekuri del nga më e keqja për çdo vend. Kur pa inkastrim krahu do përmbysej (U me dy skajet gati në një vijë), e mban vetëm inkastrimi dhe programi e shkruan te fleta: hekuri sipër vazhdon në soletë, aty duhet tra ose pllakë që e merr momentin.
- **Muri anash** e mban krahun kur e prek (rregulli RL-12, "Muri anash mban krahun"): dalin lidhëse StØ/hap, që lihen kur derdhet muri. Me fugë ose me mur tulle hiqe, dhe krahu llogaritet vetëm mbi skajet.
- **Hekuri:** çdo faqe si skelet në tërheqje: M/z, N/2 dhe përdredhja MT/z bashkë. Dy rrjeta me stafa të mbyllura (RL-12: StØ8/15 si më e pakta); kryesoret e krahut të kthyer janë të drejta në çdo këmbë dhe kalojnë kthesën deri te faqja e jashtme, te helikoidalja lakohen sipas rrezes së vet.
- **Kontrollet:** trashësia (≥ 16 cm, helikoidalja ≥ 18 cm), As poshtë, sipër dhe tërthore, betoni në shtypje, VRd,c, këmbët e stafave për përdredhjen, TEd/TRd,max + VEd/VRd,max, ulja me plasaritje dhe zvarritje ≤ L/250, gjunjët, mbështetja. Kur nuk kalon, programi provon pllakë më të trashë dhe shkruan t që mjafton; kur as ajo nuk mjafton, duhet mur ose tra.
- **Shtytja horizontale** e helikoidales te skajet shkruhet në fletë: e marrin soletat dhe trarët e hapjes.
- **Fleta K-SH:** plani i hekurit poshtë dhe sipër 1:25, prerja e çdo këmbe (ose prerja e shpalosur sipas vijës së ecjes) me shufrat e nxjerra anash (kur nuk hyn në A2, fleta e madhe mbushet me 1:20), prerja tërthore 1:20, tabela e hekurit, përmbledhja, kontrollet. Shufrat me gjatësi të ndryshme në një pozicion shkruhen me gjatësinë mesatare.
- **Sizmika** nuk llogaritet te krahu: forcat e tërmetit i marrin muret dhe kornizat.

### R-SH22 Shkelësit konsol, shkalla sharrë dhe krahu tërthor
- **Muret anash** gjenden vetë: muri ose trau paralel me skajin e krahut, që e prek në ≥ 85 % të gjatësisë. Pa mur, shkalla nuk kalon ("Mbështetja e shkelësve", "Mbështetja në të dy anët").
- **Konsol** (çdo shkelës veç, §7a):
  - M në rrënjë = më e madhja nga pEd·g·l²/2 dhe G + forca Qk te maja (RL-13, 4 kN), me l nga faqja e murit + t/2;
  - sipër nØ për shkelës, me këmbë 90° në mur ≥ lbd; poshtë 2Ø8; stafa të mbyllura që marrin prerjen dhe përdredhjen nga ngarkesa jashtë boshtit;
  - ulja e majës me plasaritje dhe zvarritje; momenti që i japin shkelësit murit (kNm/m) dhe vertikalet që i duhen murit në faqen e shkallës, pa llogaritur ndihmën e N-së;
  - shufrat sipër lihen në mur **para** derdhjes së tij; prandaj vendi i çdo shkelësi del në fletë.
- **Sharrë** (§12): krahu punon në gjatësi si pllakë e palosur me trashësi t; ngritësit zgjasin rrugën e ngurtësisë dhe ulja shtohet me atë pjesë.
  - Hekuri i çdo faqeje janë stafa të mbyllura, një për shkelësin dhe një për ngritësin, që kryqëzohen te qoshja rreth 4 shufrave tërthore;
  - qoshja mban vetëm një pjesë të momentit të seksionit (RL-13, 80 %), kështu As rritet me 1/0.8;
  - kontrollohen edhe ulja ≤ L/250 dhe frekuenca f1 ≥ 5 Hz.
- **Tërthore** (§6): pllaka me trashësi t punon nga muri në mur, M = pEd·l²/8; te muret 25 % e tij sipër.
  - Shufrat e drejta poshtë mbivendosen me shufra U që lihen në mure (këmbët në të dy faqet), futja ≥ lbd dhe mbivendosja ≥ l0;
  - përgjatë ecjes ≥ 20 % e kryesoreve.
- **Pushimet** e krahëve konsol dhe tërthorë projektohen veç: nga muri në mur, me brez të fshehur te skaji pa mbështetje, ose konsol nga muri i largët. Pushimi i sharrës hyn te krahu, si te shkallët e zakonshme.
- **Me dorë:** konsol: sipër nØ, poshtë nØ, stafat Ø/hapi; sharrë: stafat Ø/hapi dhe Ø e tërthoreve; tërthore: poshtë, U-të dhe përgjatë ecjes, Ø/hapi. Hekurin e pushimit e zgjedh programi.
- **Fleta K-SH:** prerja gjatësore, prerja tërthore, detaji i shkelësit ose i qoshes, plani me shufrat, tabela dhe kontrollet; krahu dhe pushimi bashkë, katet e njëjta një herë.
- **Te modeli i analizës (MIDAS)** ngarkesa e krahut konsol dhe tërthor shkon te muri (trau) që e mban, shkelës për shkelës; e sharrës te dy skajet, si te krahu i zakonshëm. Momenti që shkelësi i jep murit kontrollohet te shkalla, jo te modeli.
- **Nuk llogaritet:** përdredhja e traut kur shkelësit dalin nga trau (vetëm paralajmërim) dhe tërmeti te krahu.

---

## Burimet

Shënim: mjeti WebFetch ishte i bllokuar për host-et e jashtëm. Këto burime u lexuan përmes përmbledhjeve të WebSearch.
Vlerat e EC2/EC8/EN 1991 janë nga teksti i kodeve (klauzolat në tekst).

- https://moodle2.units.it/pluginfile.php/817800/mod_resource/content/1/05c%20COSTRUZIONI_CA%202024-25%20rev2.0.pdf – soletta rampante, pa armim prerjeje, trashësitë 10–15 cm
- https://www.cittametropolitana.me.it/servizi/servizi-alle-imprese/bandi-di-gara/iv-direzione-servizi-tecnici-di-viabilit-1-distretto/allegati/12-C03---Calcolo-Scala-a-soletta-rampante-2.pdf – shembull llogaritjeje, mbështetjet e ngujuara, momentet te gjuri
- https://www.cittametropolitana.me.it/servizi/servizi-alle-imprese/bandi-di-gara/iv-direzione-servizi-tecnici-di-viabilit-1-distretto/allegati/12-C02---Calcolo-Scala-a-soletta-rampante-1.pdf – pushim 20 cm, shpërndarëse Ø10/20
- https://www.unife.it/ing/lm.civile/insegnamenti/progetti-di-strutture/materiale-didattico/scale/scale-in-c-a.pdf – shkelës konsolë 0.8–1.2 m, tra gjuri me përdredhje
- https://moodle2.units.it/pluginfile.php/562718/mod_resource/content/1/10_Controventi%20e%20scale.pdf
- https://varianti.regione.emilia-romagna.it/varianti/Tecnopolo%20DAMA%20-%20Lotto%205%20Lotto%201%20%E2%80%93%20Perizia%20di%20Variante%20n.%205/Progetto/D_Elaborati%20Strutturali/TC5.100.SA.0028.CEA.2.S058.S0.00%20-%20Nucleo%205-6%20Rampe,%20scale%20e%20pianerottoli%20(Armatura).pdf – fleta reale e armimit të shkallëve (prerja 1:20, detaji i shkelësit, mbulesat 1:10)
- https://studiomadera.it/news/99-scale-ca – shkallë a ginocchio NTC 18
- https://biblus.acca.it/come-progettare-le-scale/
- https://www.eng-tips.com/threads/stair-landing-reinforcing.373206 – shufrat kryqëzohen te gjuri
- https://www.scribd.com/document/601029208/RCC-Chap-21-p837 – gjatësia e shufrave të kryqëzuara 54Ø
- https://www.istructe.org/journal/volumes/volume-75-(published-in-1997)/issue-23/design-of-reinforced-concrete-corners-with-diagona/ – qoshet me moment që hap dhe diagonalet
- https://www.taylorfrancis.com/books/9781315273440/chapters/10.1201/9781315273440-17 – hapësira + gjysma e pushimit
- https://www.istructe.org/journal/volumes/volume-93-(2015)/issue-8/concrete-design-guide-no-8-deflection/ – l/d sipas EC2
- https://www.slideshare.net/slideshow/economic-concrete-frame-elements-to-eurocode-2/88044157 – The Concrete Centre, 6.2 Stairs
- https://structville.com/2020/12/design-of-helical-staircase.html – helikoidale, tabelat R&S
- https://www.concrete.org/publications/internationalconcreteabstractsportal/m/details/id/7768 – Cusens & Trirojna, helikoidale
- https://structville.com/2018/05/structural-design-of-slabless-sawtooth-staircase.html – shkallë sharrë
- https://doaj.org/article/49d95d31e1034d38b564de9186996459 – shkallë pa pllakë si pllakë e palosur
- https://www.structuresworkshop.com/blog/1624 – shkallë sharrë: vendos ulja dhe dridhjet
- https://knowledge.bsigroup.com/products/precast-concrete-products-stairs – EN 14843
- https://standards.iteh.ai/catalog/standards/cen/1e70c38e-b769-42fc-8f97-4aa55718c0ec/en-14843-2007 – EN 14843 (llojet, mbështetjet, ≥ C30/37)
- https://studiomadera.it/news/356-carichi – NTC 2018, ngarkesat
- https://www.lavoripubblici.it/documenti2018/lvpb3/NTC/CapC03_23lug18.pdf – Qarkorja C3.1.4
- https://www.slideshare.net/ghostrider369/22-27079725 – kolonat e shkurtra në tërmet

Kodet (pa URL):
- EN 1992-1-1: 5.3.2.2, 6.2.2, 6.3, 7.4.2, 8.3, 8.4, 8.7, 9.2.3, 9.3.1.1–9.3.1.4, 10.9.4.6, 10.9.5.2, Aneksi J;
- EN 1992-1-2 Tab. 5.8;
- EN 1998-1: 4.4.3.2, 5.4.3.2.2, 5.9;
- EN 1991-1-1 Tab. 6.2;
- NTC 2018 Tab. 3.1.II;
- BS 8110-1 3.10;
- IS 456 33.1.
