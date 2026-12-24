# Rampat e makinave – katalogu i armimit

Rregullat për rampat e garazheve:
- rampë e varur ndërmjet trarëve ose mureve;
- rampë mbi muret anësore;
- rampë mbi tokë;
- rampë e lakuar ose helikoidale;
- kalimet e pjerrësisë, kanalet, sipërfaqja kundër rrëshqitjes dhe kontrolli i plasaritjes.

Burimet: EC2/EC8, EN 1991-1-1, NTC 2018, rregullat italiane e gjermane të garazheve dhe praktika.

Etiketat:
- [C] klauzolë kodi;
- [NDP] vlerë e rekomanduar që Aneksi Kombëtar mund ta ndryshojë;
- [P] praktikë;
- [U] e pakonfirmuar (duhet parë nga Urimi).

Gjendja:
- ✓ e bërë në plugin (`RampDesign`, `RampSheet`, `VKRAMPE`, fletët K-RA);
- ◦ e planifikuar;
- plani K-SP e vizaton rampën ("RAMPË R1 i=10/20/10%", kuotat në skaje dhe te kalimet); armimi del në fletët K-RA, jo më te K-S.

Shënimet:
- `i` = pjerrësia (tg α);
- `h` = trashësia;
- `l` = hapësira;
- `B` = gjerësia e rampës.

---

## 0. Bazat e përbashkëta

### Pjerrësia dhe kalimet (gjeometria që vizatohet)
- **Pjerrësia maksimale:**
  - Itali, DM 1/2/1986 pika 3.7.2, garazhe me > 9 makina: ≤ 20 %, e matur në mesin e rampës [C IT];
    - DM u shfuqizua me DM 15/05/2020 (RTV), por 20 % mbetet praktikë;
  - Gjermani, GaVO, garazhet e mesme dhe të mëdha: ≤ 15 % [C DE];
  - garazh privat i vogël: deri në 20 % [P];
  - vlera e paracaktuar e pluginit:
    - ≤ 15 % për garazhet publike ose të mëdha;
    - ≤ 20 % për ato private.
- **Kalimi te rruga (sipër):**
  - kur i > 10 %, ndërmjet rrugës dhe rampës duhet një sipërfaqe me pjerrësi ≤ 5 % dhe gjatësi ≥ 3 m (GaVO Brandenburg/Hesse) [C DE];
  - në praktikën italiane e shqiptare kjo është zona "e sheshtë" para portës [P].
- **Kalimi poshtë dhe sipër** (makina të mos prekin tokën) [P]:
  - pjerrësia e kalimit = i/2 (tipike 7–10 %) për ≥ 3.0–3.6 m (një makinë) në të dy skajet;
  - ose një kurbë vertikale me rreze ≥ 15–20 m.
  - Burimet e tjera: Singapori 1:20 për 1–1.5 m; India 1:8 maksimumi, 1:10 pa kalim.
- **✓ Kalimet në plugin** (`RampProfile`, rregulli RL-09, vlerat ndryshohen te Rregullat):
  - kur modeli e ka rampën me një pjerrësi dhe i > 10 %, skajet marrin gjysmën e pjerrësisë së mesit në 3.00 m poshtë dhe 3.00 m sipër;
    kuotat e skajeve nuk ndryshojnë, prandaj mesi bëhet më i pjerrët: im = Δz / (Lh − (l1 + l2)/2);
  - kur modeli i ka vetë thyerjet (pikat në kontur, ose disa soleta të pjerrëta njëra pas tjetrës), lexohen ato;
  - te paneli ndryshohen me dorë: "kalimi poshtë", "kalimi sipër" (cm; 0 = pa kalim) dhe "pjerrësia e kalimit" (%);
  - fleta K-RA, plani K-SP, 3D dhe IFC marrin të njëjtin profil.
- **✓ Makina** kalohet çdo 5 cm mbi gjithë profilin, në të dy drejtimet:
  - fundi te kurrizi dhe parakolpët te lugina duhet të mbeten ≥ 2 cm mbi beton [P];
  - baza 3.00 m, konsola 0.95 m para dhe 1.15 m pas, parakolpët 18 / 20 cm: SUV e madhe [U, vlera të zgjedhura prej nesh];
  - fundi 12 cm mbi tokë, si makina B85 e AS/NZS 2890.1 (baza e saj 2.80 m) [P];
  - shembull: 17 m, Δz = 2.80 m: me një pjerrësi (16.5 %) prek (−0.3 cm); me 10/20/10 % mbeten 4.5 cm te kurrizi dhe 8.5 cm te lugina.
- **✓ Lartësia e lirë** ≥ 2.20 m, nga vija e rrotave (jo nga pllaka) te faqja e poshtme e soletave dhe trarëve mbi rampë [P].
- **Gjerësia** [P, udhëzuesi CNI 2020]:
  - drejt, një drejtim: 3.00–3.65 m;
  - dy drejtime: 5.50–7.00 m;
  - rampa e lakuar: rrezja e jashtme ≥ 7.5 m, me zgjerim të gjerësisë.
- **Pjerrësia tërthore:**
  - rampë e drejtë: 1–2 % drejt kanalit anësor;
  - rampë e lakuar: 2–5 % nga ana e brendshme (mbingritje) [P/U].

### Ngarkesat
- **Garazhe për makina ≤ 30 kN:**
  - NTC 2018 Tab. 3.1.II kat. F: qk = 2.5 kN/m², Qk = 2×10 kN në gjurmë 200×200 mm në largësi 1.80 m, Hk = 1.0 kN/m [C IT];
  - EN 1991-1-1 Tab. 6.8 kat. F: qk = 1.5–2.5 kN/m², Qk = 10–20 kN, gjurmë 100×100 mm [NDP];
  - qk dhe Qk nuk mblidhen [C].
- **Kamion zjarrfikës ose furgonë > 30 kN:**
  - kat. G: qk ≥ 5.0 kN/m², Qk = 40–90 kN [NDP];
  - ose modeli i rrugës (EN 1991-2) kur rampa është rrugë hyrjeje.
- **Rampa e hapur:** dëbora (EN 1991-1-3) dhe temperatura ±15–20 °C për nyjet dhe plasaritjen [P].
- **Pesha:** g1 = 25·h/cosα. Për i ≤ 20 %, cosα ≥ 0.98, kështu që 25·h mjafton [P].
  - Shtresat: 1.0–2.0 kN/m² (betoni me kuarc ose asfalt 5–7 cm).

### Materialet dhe mbulesa
- **Rampa e mbuluar:** XC3, C30/37. Mbulesa sipër cnom = 35 mm, poshtë 25–30 [C, NDP].
- **Rampa e hapur me kripë kundër akullit:**
  - XD3 + XF2/XF4 (EN 206: XD3 përmend "car park slabs") → cmin,dur = 45 → cnom = 55 mm;
  - 45 mm me membranë hidroizoluese [C, NDP];
  - betoni C35/45 me ajër të futur.
- **Vija kundër rrëshqitjes:** mbulesa matet nga fundi i vijës, pra mbulesës i shtohet thellësia e vijës (10–15 mm) [P].

### Kontrollet e përbashkëta
- **As,min, hapi dhe shpërndarëset:** si te soletat (EC2 9.3.1.1) [C].
- **Plasaritja:** EC2 Tab. 7.1N [C]:
  - XC2–XC4: wmax = 0.3 mm;
  - XD: 0.3 mm;
  - mbi hapësirë të banuar pa membranë: 0.2 mm [P].
- **Ngurtësimi i penguar** nga muret anësore: As,min sipas 7.3.2 me k = 1.0…0.65 [C].
- **Prerja:** pa stafa, VRd,c [C]. Shpimi nën rrotë (10 kN në 100×100 ose 200×200) nuk vendos kur h ≥ 20 cm.

---

## 1. Rampë e varur ndërmjet dy trarëve ose mureve (punon gjatë pjerrësisë)

### Skema
- Pllakë njëdrejtimëshe me hapësirë l (projeksion horizontal), e mbështetur në tra/mur sipër dhe poshtë.
- **Mbështetur thjesht:** M = pEd·l²/8.
- **Monolite me soletat në të dy skajet:** Mspan = pEd·l²/10, Msup = pEd·l²/12 [P].
- **Shembull:**
  - l = 6.0 m, h = 25, pEd = 1.35·(6.25 + 1.0) + 1.5·2.5 = 13.5 kN/m²;
  - M = 60.8 kNm/m, d = 208;
  - As = 747 mm²/m → Ø12/15 ose Ø14/20.

### Trashësia [P]
- h ≥ max(l/25, 20 cm) kur është e mbështetur thjesht; h ≥ max(l/30, 20 cm) kur ka vazhdimësi.
- Tipike 20–30 cm.

### Armimi

| Poz. | Shufra | Rregulli |
|---|---|---|
| 1 | Poshtë, gjatë pjerrësisë | Sipas M, Ø12–Ø16/10–20, ≥ As,min. Ankorohen në tra/mur ≥ lbd, ose me këmbë 90° lart. |
| 2 | Poshtë, tërthor | ≥ 20 % e Poz. 1, ≥ Ø10/20 (rrotat). |
| 3 | Sipër, gjatë pjerrësisë | Mbi mbështetje sipas Msup, ≥ 0.25·Mspan, L ≥ 0.25·l. **Në zonë të hapur ose sizmike: rrjetë sipër në gjithë rampën, ≥ Ø10/20** [P]. |
| 4 | Sipër, tërthor | Ø10/20 (plasaritja dhe ngarkesa e rrotave). |
| 5 | Skaji anësor i lirë | U Ø10 me hapin e rrjetës + 2Ø12 (EC2 9.3.1.4) [C]. |
| 6 | Bordurat | 15–20 × 20–30 cm, fitila L Ø10/20 nga pllaka + 2Ø10 gjatësore [P]. |

---

## 2. Rampë mbi muret anësore (punon tërthor) – rasti më i shpeshtë në bodrume
- **Skema:** pllaka mbështetet te dy muret mbajtëse anësore, me hapësirë B (3.5–6.5 m). Mbështetet gjatë gjithë gjatësisë së rampës.
- **Momenti:**
  - M = pEd·B²/8;
  - /10–/12 kur muret janë monolite dhe të ngurtë [P].
- **Armimi:**
  - **kryesoret janë tërthore** (pingul me pjerrësinë), poshtë;
  - shpërndarëset gjatë pjerrësisë ≥ 20 %;
  - sipër te muret: Msup, ose 25 % me L ≥ 0.2·B [C].
  - Lidhja me murin: L-të e soletës hyjnë në mur ≥ lbd, ose fitilat e murit me këmbë në soletë [P].
- **Muret:** mbajtëse me lartësi të ndryshueshme. Shtytja e dheut + reaksioni i rampës (shih MURET_MODELET).
  Muri ka majë të pjerrët; fitilat dhe vertikalet priten sipas pjerrësisë [P].
- **Pjesa e poshtme mbi tokë:** kur rampa zbret nën kuotën e tokës, pjesa e fundit bëhet rampë mbi tokë (§3) ose radier.

---

## 3. Rampë mbi tokë (slab on grade)
- **Trashësia [P]:**
  - 15–20 cm për makina, 20–25 cm për furgonë;
  - nënshtresë çakëlli 15–30 cm, e ngjeshur;
  - beton i varfër 10 cm (në pjerrësi më mirë se fleta PE, që e lehtëson rrëshqitjen).
- **Hekuri [P]:**
  - një rrjetë sipër Ø8–Ø10/15–20 me mbulesë 40–50 kur h ≤ 20;
  - dy rrjeta kur h ≥ 20, kur rampa është e hapur ose kur ka ujë nëntokësor;
  - ρ ≈ 0.10–0.15 % kundër ngurtësimit.
  - Mbivendosja e rrjetës ≥ 2 kuadrate ose 30–45 cm.
- **Nyjet [P]:**
  - nyje tërthore të prera (h/4–h/3, brenda 24 orësh) çdo ≤ 25·h dhe ≤ 5–6 m;
  - nyje gjatësore kur B > 4.5–5 m;
  - nyjet e derdhjes me kunja të lëmuara Ø20–25/30, L = 50 cm, gjysma e lyer;
  - pa dhëmbë (keyway) në trafik me rrota.
- **Rrëshqitja:**
  - kur i > 10 %, dhëmbë (këmbë) 30×40 cm nën pllakë, në fund dhe çdo 6–10 m;
  - armimi i dhëmbit: 2+2Ø12, stafa Ø8/20, hekuri i pllakës hyn në dhëmb [P].
  - Rampa mbështetet poshtë te muri ose soleta e garazhit.
- **Lidhja me soletën e garazhit:** nyje me kunja; ose rampa vazhdon e lidhur dhe shufrat kryqëzohen te gjuri (§5).

---

## 4. Rampë e lakuar ose helikoidale
- **Pllaka punon në rreze** (ndërmjet murit të brendshëm dhe të jashtëm):
  - kryesoret janë radiale;
  - hapi matet te rrezja e jashtme dhe duhet ≤ smax;
  - kur hapi i jashtëm > smax, shtohen shufra të ndërmjetme me gjysmë gjatësie;
  - unazat (shpërndarëse) janë ≥ 20 %, me Ø dhe hap konstant [P].
- **Pllaka punon gjatë rrethit** ndërmjet mbështetjeve radiale (kolona, trarë radialë):
  - kryesoret janë rrethore;
  - pllaka e lakuar merr përdredhje, ndaj dy shtresa në dy drejtimet;
  - trarët ose bordurat e skajit kanë stafa të mbyllura për përdredhjen (EC2 6.3) [C].
- **Helikoidale rreth bërthamës** (dalje parkingjesh):
  - konsolë nga bërthama ose ndërmjet bërthamës dhe kolonave të jashtme;
  - modeli MEF me të gjithë spiralen [P].
- **Mbingritja:**
  - 2–5 % nga brenda [P/U];
  - plugini ndjek kuotat e skajeve të brendshme e të jashtme.
- **Shufrat e lakuara:** Ø ≤ 16 lakohen në vend me rreze ≥ 6 m. Për rreze më të vogla, shufra të parapërkulura në tabelë [P].

---

## 5. Gjuri te kalimet (sipër dhe poshtë rampës)
- E njëjta logjikë si te shkallët (SHKALLET_MODELET §5):
  - te faqja konkave (brenda kthesës) shufra e tërhequr nuk e ndjek qoshen;
  - shufrat kryqëzohen dhe vazhdojnë ≥ max(lbd, 40Ø) pas pikës ku priten faqet.
- **Rampa që zbret nga rruga në bodrum:**
  - **sipër** (horizontal → zbritje): faqja e poshtme është konkave.
    Nën moment pozitiv në hapësirë, **shufrat e poshtme kryqëzohen**; sipër mund të përkulen.
  - **poshtë** (zbritje → horizontal): faqja e sipërme është konkave.
    Te mbështetja (moment negativ) ose te rampa mbi tokë me rrjetë sipër, **shufrat e sipërme kryqëzohen**; poshtë mund të përkulen.
- **Ndryshimi i vogël i këndit Δα** (kalim 7–10 % ndërmjet 0 dhe 15–20 %) [P/U]:
  - Δα ≤ 6° (≈ 10 % ndryshim i pjerrësisë): shufrat mund ta ndjekin thyerjen;
    - forca radiale F = 2·As·fyd·sin(Δα/2) për m mbahet me kapëse U Ø8/20 në 50 cm rreth thyerjes;
  - Δα > 6°: kryqëzim i plotë.
  - Pragun 6° duhet ta konfirmojë Urimi.
- Gjatësia e kalimit dhe numri i gjunjëve vijnë nga gjeometria (kuotat). Çdo thyerje kontrollohet më vete.

---

## 6. Kanali i kullimit dhe hollimet
- **Vendi [P]:**
  - kanal tërthor me grilë në fund të rampës, para soletës së garazhit, në gjithë gjerësinë;
  - edhe sipër, para hyrjes, për ujin e rrugës;
  - në rampat e gjata, kanale anësore me pjerrësi tërthore 1–2 %.
- **Grila:** EN 1433, klasa C250 (makina në garazh); D400 kur kalojnë kamionë [C].
- **Hollimi i pllakës:**
  - pllaka ulet sa lartësia e kanalit + 10–15 cm beton rrethues;
  - poshtë hollimit, pllaka mbetet ≥ 15 cm ose shtohet një tra i përmbysur nën kanal [P].
- **Armimi rreth hollimit [P]:**
  - U Ø10/15 që mbyllin skajet e pllakës te hollimi (si skaj i lirë);
  - 2Ø12 gjatësore në çdo buzë të hollimit;
  - shufrat kryesore të ndërprera zëvendësohen me të njëjtën sipërfaqe në të dy anët;
  - hollimi është një "gjunjë i dyfishtë": shufrat e faqes konkave kryqëzohen.

---

## 7. Sipërfaqja kundër rrëshqitjes [P]
- **Vija "kurriz peshku":** thellësia 8–15 mm, gjerësia 10–15 mm, çdo 10–15 cm. Bëhen me kallëp në betonin e freskët.
- **Alternativa:** pluhur kuarci ose korundi 3–5 kg/m², fshesë tërthore, ose shtresë epoksi me kuarc.
- **Kabllo ngrohëse** (zona të ftohta): në një shtresë 5–7 cm sipër pllakës. Nuk prekin mbulesën strukturore.
- **Mbulesa:** shtohet thellësia e vijës (`RampGroove` = 10 mm).

---

## 8. Plasaritja dhe nyjet e rampës së varur
- **Rampa e hapur mbi bodrum** (çati e garazhit):
  - membranë hidroizoluese + mbrojtje, ose beton i papërshkueshëm me wk ≤ 0.2 mm (shih PISHINAT_MODELET për EN 1992-3) [P];
  - pa membranë: hapi ≤ 150 mm në të dy shtresat, Ø12 minimum.
- **Ngurtësimi i penguar** ndërmjet mureve: shufrat tërthore (paralele me muret) kontrollohen sipas 7.3.2 me kc = 1.0, fct,eff = fctm(3–7 ditë) ≈ 0.6–0.8·fctm [C/P].
- **Rampa e gjatë** (> 30–40 m) e lidhur me dy strukturat: nyje dilatacioni ose derdhje me breza, me fugë 1–2 m të mbyllur pas 28 ditësh [P].

---

## 9. Sizmika
- **Diagonale ndërmjet kateve:** rampa monolite e lidhur me dy kate punon si shtyllë diagonale. Modelohet në MIDAS [P].
- **Kolonat e shkurtra:** kolonat pranë rampës kanë gjatësi të lirë të shkurtuar (lc/hc < 3) → zonë kritike në gjithë lartësinë (EN 1998-1 5.4.3.2.2(5)P) [C].
- **Rampa e jashtme e veçuar:**
  - nyje sizmike me gjerësi ≥ √(d1² + d2²) (EN 1998-1 4.4.2.7) [C];
  - pa hekura që kalojnë nyjen.
- **Parkingje me gjysmë-kate (split-level):** gjunjët te çdo kat. Pllaka dhe trarët e kalimit marrin forca aksiale nga diafragma [P].

---

## 10. Vizatimi (propozim, si fletët K-S/K-K)
1. **Prerja gjatësore** sipas aksit të rampës, 1:50:
   - kuotat në çdo thyerje;
   - pjerrësitë ("i=15%", "i=7.5%") dhe gjatësitë e kalimeve;
   - shufrat sipër e poshtë me gjunjët dhe kryqëzimet;
   - kanalet dhe dhëmbët.
2. **Prerja tërthore** 1:20/1:25: muret, pllaka, bordurat, pjerrësia tërthore, kanali anësor.
3. **Plani** 1:50 ose 1:100: rrjetat X/Y, shufrat radiale dhe unazat te rampa e lakuar, vijat e prerjes.
4. **Detajet** 1:10/1:20:
   - gjuri sipër dhe poshtë;
   - hollimi i kanalit;
   - nyja me kunja;
   - dhëmbi kundër rrëshqitjes;
   - vijat kundër rrëshqitjes;
   - bordura.
5. **Tabelat:** tabela e hekurit, përmbledhja dhe shënimet:
   - betoni dhe klasa e ekspozimit;
   - mbulesa me vijat;
   - q dhe Qk;
   - klasa e grilës.

---

## Rregullat për pluginin

### R-RA1 Gjeometria ✓
- **Nga kuotat e konturit:**
  - i = Δz/Δx në çdo segment;
  - Δα = |atan(i1) − atan(i2)| në çdo thyerje.
- **Paralajmërimet:**
  - i > `RampMaxSlope` (15 %; 20 % kur `RampPrivate`);
  - mungon kalimi kur i > 10 % (sipër: ≤ 5 % për ≥ 3.0 m; poshtë: i/2 për ≥ 3.0 m).

### R-RA2 Skema ✓
Zgjidhet automatikisht:
- mure anësore paralel me pjerrësinë në të dy anët dhe B ≤ 7 m → **tërthor**, l = B;
- përndryshe trarë/mure në skajet e pjerrësisë → **gjatësor**, l = horizontalja ndërmjet tyre;
- pa mbështetje poshtë (konturi në tokë, nën nivelin më të ulët) → **mbi tokë**.

### R-RA3 Ngarkesat ✓
- g1 = 25·h + `RampFinish` (1.5 kN/m²).
- q = 2.5 kN/m² (`RampLive`; 5.0 për kat. G).
- pEd = 1.35·g + 1.5·q.
- Qk = 2×10 kN vetëm për kontrollin lokal.

### R-RA4 Trashësia ✓
- E varur: h ≥ max(l/25, 20 cm), ose max(l/30, 20 cm) me vazhdimësi.
- Mbi tokë: 20 cm (15 me `RampLight`).

### R-RA5 Momentet ✓
- E mbështetur thjesht: M = pEd·l²/8.
- Monolite në të dy skajet: Mspan = pEd·l²/10, Msup = pEd·l²/12.
- Tërthor me mure monolite: Mspan = pEd·B²/10, Msup = pEd·B²/12.

### R-RA6 Armimi i rampës së varur ✓
- **Poshtë:** As = M/(0.9·d·fyd).
  - Ø nga {12, 14, 16}, hapi 100–200;
  - smax = min(2h, 250);
  - ≥ As,min.
- **Shpërndarëset poshtë:** ≥ max(0.2·As, Ø10/20).
- **Sipër:**
  - rrjetë e plotë ≥ Ø10/20 në të dy drejtimet (`RampTopMesh` = true);
  - shtesa mbi mbështetje sipas Msup, L = 0.25·l nga faqja.

### R-RA7 Mbi tokë
- Rrjetë sipër Ø8/15 (h ≤ 20) ose dy rrjeta Ø10/20 (h > 20); mbulesa sipër 45.
- Nyjet tërthore çdo min(25·h, 6 m), të vizatuara me vijë të ndërprerë dhe "fugë e prerë h/4".
- Dhëmbët 30×40 (2+2Ø12, Ø8/20) në fund dhe çdo 8 m kur i > 10 %.

### R-RA8 Gjunjët
Te çdo thyerje:
- gjendet faqja konkave (ana e qendrës së kthesës);
- Δα > 6° → shufrat e asaj faqeje kryqëzohen, me L pas pikës ku priten faqet = max(lbd, 40Ø);
- Δα ≤ 6° → shufra e vazhdueshme e përkulur + kapëse U Ø8/20 në 2 × 25 cm rreth thyerjes.
- Faqja konvekse: shufra e përkulur (mandrina 4Ø/7Ø).

### R-RA9 Rampa e lakuar dhe rruga e rampave ✓
Modeli i provës: `Demo.RampLoop` (dy nënkate, gjashtë rampa në hark dhe të drejta).

**Gjeometria**
- Harqet gjenden nga konturi: qendra, R brenda, R jashtë, këndi. Largësia matet te vija e mesit (gjatësia e shtrirë).
- Pjerrësia jepet te vija e mesit, te skaji i brendshëm dhe te rrota e brendshme e makinës.

**Rruga**
- Rampat njëra pas tjetrës (skaji në të njëjtin vend, kuota ± 6 cm, i njëjti drejtim) janë një rrugë e vetme.
- Te bashkimi hekuri gjatësor i rampës së poshtme vazhdon te e sipërmja me mbivendosje l0.
- Kalimet vihen vetëm ku pjerrësia e rrugës ndryshon më shumë se 10 % ose ku makina prek; te kalimi merret mesatarja e dy pjerrësive fqinje.
- Kur kalimet do ta çonin rampën mbi 20 % dhe makina kalon edhe pa to, rampa mbetet me një pjerrësi.

**Skema**
- Mure në të dy anët: radiale ndërmjet mureve.
- Mur vetëm jashtë: radiale ndërmjet murit dhe një brezi 1 m te skaji i brendshëm. Brezi shkon sipas harkut ndërmjet dy skajeve të rampës dhe mban reaksionin e radialeve (M = q·l²/10).
- Skaj i jashtëm pa mur ≥ 50 cm: kontrollohet si brez me M = q·l²/8. Kur nuk kalon, programi kërkon tra ose mur.
- Hapësira poshtë ≤ 80 cm mbi radier: rampë mbi mbushje.

**Hekuri**
- Radialet: hapi matet te harku i jashtëm. Çdo e dyta ndalet para harkut të brendshëm, ku shufrat dendësohen; atje kontrollohet hapi ≥ 5 cm.
- Sipas harkut: çdo shufër ka rrezen dhe gjatësinë e vet (shumëfish i 5 cm, ≤ 12 m). Tabela "GJATËSITË SIPAS RREZES" i jep një nga një; * = e parapërkulur.
- Pesha dhe prerja nga 12 m llogariten me gjatësinë e vërtetë të secilës.

**Makina te kthesa**
- Rrezja e jashtme ≥ 6.00 + 0.25 m (rrethi i kthesës i një makine, supozim); nën 7.00 m del paralajmërim (DM 1/2/1986, 3.7.2, një kah).
- Gjerësia ≥ makina 1.90 m + zgjerimi i kthesës + 2 × 0.25 m.

**Lartësia e lirë** matet vetëm te pjesa e mbuluar vërtet, nga vija e çatisë deri te faqja e poshtme (edhe e pjerrët) e rampës, soletës ose traut sipër.

### R-RA10 Kanali
- Hollimi = hkanal + 15 cm.
- U Ø10/15 në të dy buzët, 2Ø12 gjatësore për buzë.
- Shufrat e ndërprera zëvendësohen 1:1.
- Shënimi "Grilë EN 1433 C250".

### R-RA11 Mbulesa
- E mbuluar: sipër 35 + `RampGroove` (10), poshtë 25.
- E hapur (`RampExposed`): sipër 55 (45 me membranë), C35/45 XD3/XF4.

### R-RA12 Plasaritja
- wmax = 0.3 mm (0.2 kur rampa është çati mbi hapësirë të banuar pa membranë).
- Shufrat paralele me muret anësore ≥ As,min sipas 7.3.2 me kc = 1.0, k sipas h, fct,eff = 0.7·fctm.

### R-RA13 Sizmika
- Kolonat që priten nga rampa me lc/hc < 3 marrin zonë kritike në gjithë lartësinë.
- Rampa e veçuar me nyje: gjerësia ≥ √(d1² + d2²), minimumi 5 cm.

### R-RA14 Bordurat
- 20×20 me fitila L Ø10/20 dhe 2Ø10, kur `RampCurb` = true (vlera e paracaktuar në rampat mbi mure).

---

## Burimet

Shënim: mjeti WebFetch ishte i bllokuar për host-et e jashtëm. Burimet u lexuan përmes përmbledhjeve të WebSearch.

- https://biblus.acca.it/wp-content/uploads/2018/08/dm-1-febbraio-1986.pdf – DM 1/2/1986, 3.7.2 (pjerrësia ≤ 20 %)
- https://benevento.ordingegneri.it/wp-content/uploads/sites/74/2022/03/CIRC_%20CNI%20587-PROT_%204711U-02_07_2020-LINEA%20GUIDA%20CARATTERISTICHE%20DIMENSIONALI%20DELLE%20AUTORIMESSE.pdf – udhëzuesi CNI 2020: 20 %, gjerësitë 3.65/7.00 m, rrezja 7.5 m
- https://pescara.ordingegneri.it/wp-content/uploads/sites/71/2021/08/CIRC%20CNI%20682-Prot.CNI%2080U-07.01.21.pdf – shfuqizimi i DM 1986 me DM 15/05/2020
- https://forum.edilclima.it/viewtopic.php?p=147588 – zbatimi i pikës 3.7.2
- https://www.aik-sh.de/wp-content/uploads/2023/08/20200422-GarVO.pdf – GaVO Schleswig-Holstein: ≤ 15 %
- https://bravors.brandenburg.de/de/verordnungen-261812 – GaVO Brandenburg: kalimi ≤ 5 % për ≥ 3 m kur i > 10 %
- https://verkuendung.hessen.de/sites/verkuendung.hessen.de/files/veroeffentlichungsplattform_plugin/published/274/GVBl_2024_Nr_18_Regelungstext.pdf – Hesse, e njëjta rregull
- https://www.gesetze-bayern.de/Content/Document/BayGaV/true?view=Print – Bavaria, ≤ 15 %
- https://www.istructe.org/resources/guidance/car-park-design/ – IStructE Car park design (2023)
- https://www.studiomatrx.org/guides/parking-ramp-design-india – kalimi me gjysmë pjerrësie, mbingritja te rampat helikoidale
- https://infralens.in/thumbrules/parking-ramp-slope-max – 1:8 / 1:10, kalimi ≥ 3 m
- https://www.lta.gov.sg/content/dam/ltagov/who_we_are/statistics_and_publications/quick_guide_for_development_proposals/quick_guide_17.pdf – kalimi 1–1.5 m me 1:20
- https://assets.publishing.service.gov.uk/media/5a7f8124e5274a2e87db6400/enhancing_the_whole_life_structural_performance_of_multi-storey_car_parks.pdf – defektet e mbulesës, kullimi në fund të rampës
- https://studiomadera.it/news/356-carichi – NTC 2018 kat. F 2.5 kN/m², 2×10 kN
- https://www.lavoripubblici.it/documenti2018/lvpb3/NTC/CapC03_23lug18.pdf
- https://www.structuremag.org/wp-content/uploads/2021/03/282104-C-StructuralComponents-Cate.pdf – pa dhëmbë në trafik me rrota (ACI 302/306)
- https://www.eng-tips.com/threads/dowels-to-transfer-large-wheel-loads.393069 – kunjat te nyjet
- https://cdn.eurocodeapplied.com/design/en1992/concrete-cover – klasat e ekspozimit dhe mbulesa

Kodet (pa URL):
- EN 1991-1-1 Tab. 6.8;
- EN 206 (XD3 "car park slabs");
- EN 1992-1-1: 4.4.1, 6.3, 7.3.1 Tab. 7.1N, 7.3.2, 8.3, 9.3.1.1, 9.3.1.4;
- EN 1998-1: 4.4.2.7, 5.4.3.2.2;
- EN 1433.
