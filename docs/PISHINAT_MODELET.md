# Pishinat – katalogu i armimit

Rregullat për pishinat në beton të armuar:
- pishina në tokë;
- pishina e varur mbi soletë ose në çati;
- muret si konsola mbajtëse;
- fundi;
- papërshkueshmëria (EN 1992-3);
- qoshet, nyjet me shirit ndalues uji, kanali i tejderdhjes, shkallët e brendshme;
- ngritja nga uji nëntokësor.

Burimet: EC2, EN 1992-3, EN 1997-1, EN 1998-4, EN 206 dhe praktika italiane/britanike.

Etiketat:
- [C] klauzolë kodi;
- [NDP] vlerë e rekomanduar që Aneksi Kombëtar mund ta ndryshojë;
- [P] praktikë;
- [U] e pakonfirmuar.

Gjendja:
- ✓ e bërë në plugin (`PoolDesign`, `PoolSheet`, fleta K-PI, `VKPISHINE` / `draw_pools`, redaktori `pishinë:id`);
- ◦ e planifikuar;
- në K-SP pishina vizatohet blu e çelët ("PISHINA", kuota e fundit, muret e prera); klikimi i fundit ose i një muri hap redaktorin e pishinës;
- muret e pishinës nuk dalin më te K-M dhe fundi nuk armohet te K-S (shënim "armimi në fletët K-PI").

Shënimet:
- `Hw` = thellësia e ujit (deri te tejderdhja ose 10–15 cm nën buzë te skimeri);
- `H` = lartësia e murit nga faqja e sipërme e fundit;
- `hw` = trashësia e murit;
- `hb` = trashësia e fundit.

---

## 0. Bazat e përbashkëta

### Llojet [P]
- **Pishina në tokë:**
  - banimi: 8×4 – 12×6 m, Hw = 1.2–1.6 m;
  - publike: 25×12.5 (16.67) m, Hw = 1.2–2.0 m;
  - kërcimi: 2.5–4.5 m.
- **Pishina e varur:** mbi soletë, në çati ose në godinë, me dhomë teknike poshtë.
- **Me skimer:** uji 10–15 cm nën buzë.
- **Me tejderdhje** (kanal përreth): uji në nivelin e buzës.
- **Infinity:** një mur më i ulët, me vaskë kapëse.

### Materialet dhe ekspozimi
- **Faqja nga uji:**
  - XD2 (EN 206: "swimming pools"); kloruret vijnë edhe nga acidi klorhidrik për pH [C];
  - C30/37 minimum (EC2 Aneksi E) [C/NDP];
  - EN 206: w/c ≤ 0.55, çimento ≥ 300 kg/m³ [NDP];
  - praktika: w/c ≤ 0.50, ≥ 320 kg/m³, kujdesja ≥ 7 ditë [P].
- **Faqja nga dheu:** XC2 (+ XA kur ka ujë agresiv).
- **Mbulesa** (EC2 4.4.1, Tab. 4.4N, S4) [C, NDP]:
  - faqja nga uji: XD2 → cmin,dur = 40 → cnom = 50 mm (45 me Δcdev = 5);
  - faqja nga dheu, me kallëp: XC2 → cnom = 35;
  - fundi poshtë mbi beton të varfër: ≥ 40;
  - drejt në dhé: ≥ 75.

### Ngarkesat
- **Uji:** γw = 10 kN/m³, p = γw·z, deri në nivelin e tejderdhjes.
- **Dheu në qetësi:** p = K0·(γ·z + q), K0 = 1 − sinφ′ (≈ 0.5), γ = 19 kN/m³ (EN 1997-1 9.5.2) [C].
- **Ngarkesa mbi tokë rreth pishinës** (pllakat, njerëzit): q = 5 kN/m² [P].
- **Uji nëntokësor:** p = K0·γ′·z + γw·(z − zw), me γ′ = γsat − γw.
- **Faktorët (STR):**
  - dheu: 1.35;
  - uji në nivelin e tejderdhjes: si i përhershëm 1.35 [P]. EN 1991-4 Aneksi A jep γF = 1.20 për lëngjet [NDP]; plugini merr 1.35 për siguri.
- **SLS** (gjerësia e plasaritjes): kombinimi pothuajse i përhershëm. Uji i plotë dhe dheu marrin ψ = 1.0.

### Rastet që kontrollohen gjithmonë [P]

| Rasti | Muri | Fundi |
|---|---|---|
| A. Bosh + dhé + q (+ ujë nëntokësor) | Konsolë, tërheqje në faqen e dheut te baza | Ngritje kur ka ujë nëntokësor |
| B. Plot + pa dhé (prova e mbushjes para mbushjes së dheut) | Konsolë, tërheqje në faqen e ujit te baza (**moment që hap** qoshen e brendshme) | Momenti i murit kalon te fundi |
| C. Plot + dhé | Shtytjet zbriten. Rast normal, rrallë vendimtar | – |
| D. Bosh + ujë nëntokësor maksimal | – | Ngritja e përgjithshme (UPL) dhe përkulja e fundit lart |

### Shembull
- Të dhënat: H = 1.6 m, Hw = 1.5 m, hw = 25 cm.
- A: Mk = 0.5·19·1.6³/6 + 0.5·5·1.6²/2 = 6.5 + 3.2 = 9.7 kNm/m → MEd = 13.1.
- B: Mk = 10·1.5³/6 = 5.6 → MEd = 7.6.
- Hekuri nga momenti del i vogël (≈ 160 mm²/m). **Vendosin plasaritja dhe minimumi për ngurtësimin** (§1), jo momenti.

---

## 1. Papërshkueshmëria (EN 1992-3) – rregulli kryesor

### Klasat e papërshkueshmërisë (EN 1992-3 Tab. 7.105) [C]

| Klasa | Kërkesa | Gjerësia e plasaritjes |
|---|---|---|
| 0 | Pak rrjedhje pranohet | Si EC2 7.3.1 (0.3 mm) |
| 1 | Rrjedhje e kufizuar; pranohen njolla lagështie | Plasaritja që kalon gjithë trashësinë: wk1 sipas hD/h (më poshtë) |
| 2 | Rrjedhje minimale, pa njolla | Pa plasaritje që kalojnë gjithë trashësinë, ose me veshje/shirita |
| 3 | Pa rrjedhje | Masa të veçanta (veshje, paranderje) |

- **Pishina [P]:** klasa 1 si vlerë e paracaktuar.
  - Klasa 2 për pishinën mbi hapësirë të banuar pa membranë.
  - Me veshje PVC 1.5 mm ose membranë çimentoje fleksibile pranohet klasa 0/1.
- **Klasa 1** (7.3.1(111)) [C, NDP]:
  - wk1 = 0.20 mm kur hD/h ≤ 5; 0.05 mm kur hD/h ≥ 35; ndërmjet, interpolim linear;
  - formula ekuivalente: **wk1 = 0.225·(1 − hD/(45·h))**, kufizuar në [0.05; 0.20];
  - shembull: Hw = 1.5, h = 0.25 → hD/h = 6 → wk1 = 0.195 mm.
  - Plasaritjet nga përkulja që nuk e kalojnë trashësinë kontrollohen me EC2 7.3.1.
- **Klasa 2** (7.3.1(112)–(113)) [C, NDP]:
  - zona e shtypur nën kombinimin pothuajse të përhershëm ≥ xmin = min(50 mm, 0.2·h);
  - përndryshe veshje ose shirita.

### Hekuri minimal kundër ngurtësimit (EC2 7.3.2) [C]
- Për çdo faqe: As,min = kc·k·fct,eff·Act/fyk.
  - kc = 1.0 (tërheqje nga pengimi);
  - k = 1.0 (h ≤ 300) … 0.65 (h ≥ 800);
  - Act = h/2·1000 për faqe.
- **fct,eff:**
  - fctm(3 ditë) ≈ 0.6·fctm për plasaritjen e hershme (EC2 3.1.2(9), βcc(3) ≈ 0.6);
  - praktika e pishinave merr fctm sepse pishina jeton gjatë dhe ka ndryshime stinore [P].
- **Rezultati me C30/37 dhe fct,eff = fctm** (për çdo faqe):

| h | As,min/faqe | Zgjedhja |
|---|---|---|
| 20 | 580 mm²/m | Ø12/15 (754) |
| 25 | 725 mm²/m | Ø12/15 (754) |
| 30 | 870 mm²/m | Ø14/15 (1026) ose Ø12/12.5 |
| 35 | 980 mm²/m | Ø14/15 (1026) |
| 40 | 1080 mm²/m | Ø14/12.5 (1232) ose Ø16/15 (1340) |

- Kjo përputhet me praktikën: Ø12–Ø16 në të dy faqet, në të dy drejtimet, me hap ≤ 150 mm.

### Gjerësia e plasaritjes nga pengimi (EN 1992-3 Aneksi L/M) [C]
- **Muri mbi fund** (pengim në skaj):
  - wk = sr,max·Rax·εfree (M.1);
  - εfree = αc·T1 + εca(3 d);
  - αc = 10·10⁻⁶/°C;
  - T1 ≈ 20–25 °C për mur 25–30 cm me kallëp druri dhe 350 kg CEM I [P/U, CIRIA C766];
  - εca(3 d) ≈ 2.5·(fck − 10)·10⁻⁶·(1 − e^(−0.2·√3)) ≈ 15·10⁻⁶ për C30 [C, EC2 3.1.4(6)];
  - Rax ≈ 0.5 te nyja me fundin (Aneksi L) [C/U].
- **Pllaka e penguar në të dy skajet** (pengim në fund):
  - εsm − εcm = 0.5·αe·kc·k·fct,eff·(1 + 1/(αe·ρ))/Es (M.2) [C];
  - me Ø12/15 jep wk ≈ 0.5 mm, prandaj fundi mbi tokë nuk trajtohet si i penguar në skaje: ka fërkim të vogël, me beton të varfër dhe membranë.
- **Hapësira e plasaritjeve:** sr,max = 3.4·c + 0.425·k1·k2·Ø/ρp,ef, me k1 = 0.8, k2 = 1.0 (tërheqje), hc,ef = min(2.5·(h − d), h/2) [C].
- **Shembull:**
  - mur 25, c = 50, Ø12/15 → ρp,ef = 754/125000 = 0.0060 → sr,max = 847 mm;
  - εfree = 215·10⁻⁶, Rax = 0.5 → wk = 0.09 mm ≤ 0.195 ✓.
- **Horizontalet e murit** (kontrollojnë plasaritjet vertikale nga pengimi i bazës) vendosen **në shtresën e jashtme**, më afër faqes [P].

### Nyjet [P]
- **Pa nyje lëvizjeje** në pishinat ≤ 25–30 m. Hekuri i vazhdueshëm kontrollon plasaritjen (EN 1992-3 Aneksi N, opsioni "i vazhdueshëm") [C/U].
- **Nyjet e derdhjes:** fundi me kicker 10–15 cm, derdhur bashkë. Muret brenda 7–10 ditësh.
- **Nyje vertikale në mure:** vetëm në pishinat e mëdha, çdo 10–15 m, me shirit ndalues uji.

---

## 2. Pishina në tokë – muret (konsolë nga fundi)

### Skema
- **Konsolë** e ngujuar në fund, kur L ≥ 2H (shumica e pishinave). M = ∫p(z)·(H − z)dz.
  - Rasti A: M = K0·γ·H³/6 + K0·q·H²/2 (+ uji nëntokësor);
  - Rasti B: M = γw·Hw³/6.
- **Afër qosheve** (brenda ≈ H nga qoshja) dhe kur L < 2H: pllakë dydrejtimëshe me 3 skaje të ngujuara dhe 1 të lirë, sipas tabelave PCA "Rectangular Concrete Tanks" ose MEF.
  Horizontalet te qoshja marrin momentin horizontal [P].
- **Prerja te baza:** VEd ≤ VRd,c (pa stafa) [C].

### Trashësia [P]
- hw = 25 cm kur H ≤ 1.8 m. Mund të jetë 20 cm në vila, pa shirit në mes.
- hw = 30 cm kur H ≤ 2.5 m.
- hw = 35–40 cm kur H ≤ 3.5 m.
- Me shirit ndalues PVC në mes të murit: hw ≥ 30 cm.

### Armimi

| Poz. | Shufra | Rregulli |
|---|---|---|
| 1 | Vertikale, faqja e ujit | Ø12–Ø16/15. Nisin nga fundi si fitila L: këmba poshtë në rrjetën e poshtme të fundit, drejt qendrës së pishinës, ≥ lbd (rasti B, qoshe që hap). Mbivendosja l0 mbi kicker. |
| 2 | Vertikale, faqja e dheut | Ø12–Ø16/15. Fitila L me këmbë mbi rrjetën e poshtme, drejt jashtë. Momenti i rastit A. |
| 3 | Horizontale, të dy faqet | ≥ As,min (§1), Ø12/15. **Shtresa e jashtme.** Copa ≤ 12 m, mbivendosje 60Ø të zhvendosura. |
| 4 | U në majë të murit | Ø12/15 (si vertikalet), mbyll majën. 2Ø12 gjatësore brenda U-së. |
| 5 | Lidhëse | Ø8 me 4 copë/m² (S të hapura) ose kalorës, që mbajnë largësinë ndërmjet rrjetave [P]. |

---

## 3. Qoshet

### Muri–muri (qoshe vertikale)
- **Rasti B** (plot, pa dhé): momenti horizontal te qoshja tërheq faqen e ujit → **qoshe që hap** (EC2 Aneksi J.2.3) [C].
- **Rasti A:** tërheq faqen e jashtme → qoshe që mbyll (J.2.2).
- **Detaji [P]:**
  - U (fiba) horizontale, si horizontalet dhe me të njëjtin hap, në të dy faqet;
  - këmbët e U-së mbivendosen me horizontalet e të dy mureve: l0 = 1.5·lbd ≈ 60Ø;
  - **shufra diagonale** në faqen e brendshme: As,diag ≥ 0.5·As,h (Ø12–Ø16/15), gjatësia 2·lbd;
  - diagonalet vendosen në një pjerrësim 15×15 cm (lehtëson edhe pastrimin) [P, Jackson 1997, eng-tips].
- **Mos:** shufra të përkulura vetëm rreth qoshes së brendshme në tërheqje (si te gjuri i shkallës).

### Muri–fundi (qoshja e brendshme e vaskës)
- **Rasti B:** moment që hap.
  - Vertikalet e faqes së ujit përkulen në fund dhe shkojnë drejt qendrës ≥ lbd në shtresën e poshtme;
  - shufrat e sipërme të fundit hyjnë në mur dhe përkulen lart te faqja e jashtme, ≥ lbd;
  - dy shufrat kryqëzohen.
- **Diagonale** Ø12/15 në pjerrësimin 15×15 [P].
- **Te skaji i jashtëm i fundit:** U Ø12–14/15 rreth skajit (EC2 9.3.1.4). Kur ka dalje (këmbë) për ngritjen, fundi del 30–60 cm jashtë murit.

---

## 4. Fundi (pllaka e fundit)
- **Trashësia:**
  - hb ≥ max(hw, 25 cm), tipike 30 cm;
  - me ujë nëntokësor: nga kontrolli UPL (§7) [P].
- **Hekuri:**
  - të dy faqet, të dy drejtimet, ≥ As,min (§1);
  - tipike Ø12/15 (hb 25) dhe Ø14/15 (hb 30).
  - Fundi i pishinës (pishina e plotë) ka moment të vogël në tokë. Momentin e madh e marrin brezat pranë mureve (momenti i murit, rasti A/B): shtesa poshtë/sipër me L = H nga faqja e murit [P].
- **Ngritja** (bosh + ujë nëntokësor): p = γw·hw,nt − 25·hb lart.
  - Pllakë e ngujuar te muret: Mskaj = p·l²/12 (poshtë në tërheqje), Mmes = p·l²/24 (sipër në tërheqje), me l = hapësira e shkurtër [P];
  - ose me tabela pllake dydrejtimëshe.
- **Pjerrësia e fundit** (thellësi e ndryshueshme): gjunjë me rregullat e kryqëzimit të shkallëve kur Δα > 6° [P/U].
  Pjerrësitë 5–10 % e lejojnë shufrën të përkulet.
- **Gropa e pastrimit:** vrimë me U dhe shufra shtesë si te gropa e ashensorit [P].

---

## 5. Shiritat ndalues të ujit dhe nyjet [P]
- **Kicker** 10–15 cm i derdhur me fundin.
- **Nyja mur–fund**, një nga:
  - (a) shirit PVC në mes (dumbbell 200–250 mm), kur hw ≥ 30;
  - (b) shirit PVC i jashtëm (rear-guard) në faqen nga dheu;
  - (c) kordon që fryhet (bentonit ose gomë hidrofile 20×25 mm) në mes të nyjes, me ≥ 70–80 mm beton nga secila faqe (sipas prodhuesit);
  - (d) tub injektimi.
- **Vlera e paracaktuar:** (c) + llaç kristalizues. Në pishina italiane përdoret shpesh shirit bentoniti.
- **Lidhëset e kallëpit:** me flanxhë ndaluese uji, të mbyllura me llaç pa tkurrje.
- **Kalimet** (dalja kryesore, hyrjet, dritat, skimeri): tuba me flanxhë të derdhura në vend. Pa shpime pas derdhjes.
- **Hidroizolimi:**
  - membranë çimentoje fleksibile 2–3 mm (2 shtresa me rrjetë në qoshe) + pllaka;
  - ose veshje PVC 1.5 mm.
  - Jashtë (me ujë nëntokësor): membranë ose bentonit.

---

## 6. Detaje të veçanta
- **Skimeri** (kuti 20×30 cm në mur) dhe vrimat:
  - shufrat e ndërprera zëvendësohen me të njëjtën sipërfaqe në të dy anët (min 2Ø12);
  - 1–2Ø12 diagonale L = 80–100 cm në çdo qoshe të vrimës [P].
- **Kanali i tejderdhjes** [P]:
  - kanal 25–35 × 30–40 cm, derdhur bashkë me murin e jashtëm;
  - fundi i kanalit 15 cm, buza e jashtme 15–20 cm;
  - U Ø10/15 rreth kanalit + 2Ø10 gjatësore;
  - vertikalet e murit kryesor vazhdojnë në buzë;
  - pjerrësia 0.5–1 % drejt daljeve;
  - muri i brendshëm ulet në nivelin e ujit, me grilë.
- **Infinity:** muri i rrjedhjes së ujit mban vaskën kapëse si konsolë ose si pllakë e varur. Pragu i rrjedhjes niveluar ±2 mm [P].
- **Shkallët dhe stolat brenda pishinës** [P]:
  - (a) monolite: fitila L Ø8–10/20 nga fundi dhe muri + rrjetë Ø8/20 në shkallë;
  - (b) me blloqe/beton mbushës pas derdhjes, mbi membranën.
  - Stoli si konsolë nga muri: sipër Ø10/15, ≥ lbd në mur.
- **Buza (kurora):** 30–40 cm, me fitila nga muri për pllakat dhe gurët e buzës.

---

## 7. Ngritja nga uji nëntokësor (UPL)
- **Kontrolli** (EN 1997-1 2.4.7.4, Tab. A.15) [C]:
  - 1.0·Vdst ≤ 0.9·Gstb + Rd;
  - Vdst = γw·(zw − zfund)·A_fundit (konturi i jashtëm);
  - Gstb = betoni (25 kN/m³) + dheu mbi daljet e fundit (γ′ nën ujë);
  - Rd = 0 (pa fërkim anësor) [P].
  - Pishina kontrollohet bosh: pastrimi, dimri, riparimet.
- **Kur nuk kalon [P]:**
  - dalja e fundit jashtë murit 30–60 cm me dheun sipër;
  - fundi më i trashë;
  - ankera ose pilota në tërheqje;
  - drenazh i përhershëm me valvulë lehtësimi hidrostatik në gropën e daljes kryesore.
- **Valvula** hapet me ≤ 30 mm diferencë uji (AS/NZS 1839). Mund të bllokohet, ndaj nuk zëvendëson kontrollin kur uji nëntokësor është i lartë [P].
- **Nën fund [P]:**
  - beton i varfër C12/15 10 cm;
  - shtresë çakëlli kullues 15–20 cm me gjeotekstil;
  - tub drenazhi perimetral Ø100–160 drejt pusetës.

---

## 8. Pishina e varur (mbi soletë, në çati, në godinë)
- **Ngarkesa:** γw·Hw (15–20 kN/m²) + veshja (1.5–2.0) + pesha. Fundi është soletë mbi trarë ose kolona.
- **Muret:** trarë të lartë sipër soletës, që mbajnë ndërmjet kolonave. Poshtë tyre, tërheqëse në fund [P].
- **Ulja:** ≤ l/500 pas veshjes (pllakat), EC2 7.4.1(5) [C]. Shpesh vendos h.
- **Papërshkueshmëria:** klasa 2 ose klasa 1 + membranë. Dhoma teknike poshtë lejon kontrollin [P].
- **Sizmika:**
  - masa impulsive lëviz me strukturën;
  - masa konvektive dhe lëkundja e ujit sipas EN 1998-4 Aneksi A;
  - lartësia e lirë ≥ dmax e valës [C].
  - Masa e ujit futet në modelin MIDAS si masë impulsive + konvektive [P].
- **Nyjet e strukturës:** asnjë nyje lëvizjeje nuk e pret pishinën [P].

---

## 9. Prova e mbushjes [P/U]
- **Kur:** para mbushjes së dheut dhe para veshjes.
- **Procedura:**
  - mbushje deri në nivelin e tejderdhjes;
  - stabilizim 7 ditë;
  - provë 7 ditë.
- **Kriteri** (BS 8007 §9): ulja ≤ min(Hw/500, 10 mm) pas zbritjes së avullimit.
- Rasti B (§0) është pikërisht kjo gjendje.

---

## 10. Vizatimi (propozim, fleta K-PI)
1. **Plani i fundit** 1:50: rrjetat poshtë/sipër, shtesat te muret, gropa e daljes, shkallët, vijat e prerjes.
2. **Pamjet e mureve** 1:50: vertikalet, horizontalet, U-të e majës, vrimat e skimerëve/dritave me shufrat shtesë.
3. **Prerjet** a-a dhe b-b 1:25, në mes të pishinës dhe pranë qoshes:
   - fundi, kicker-i me shiritin ndalues;
   - fitilat L, diagonalja në pjerrësim;
   - kanali i tejderdhjes, betoni i varfër, drenazhi.
4. **Detajet** 1:10/1:20:
   - qoshja mur–mur (plan: U + diagonale);
   - nyja mur–fund me shiritin;
   - kanali, skimeri, shkallët;
   - valvula.
5. **Tabelat:**
   - tabela e hekurit dhe përmbledhja;
   - tabela e kontrolleve: rastet A/B/D, wk/wk1, UPL, klasa e papërshkueshmërisë;
   - shënimet: C30/37 XD2, w/c ≤ 0.50, mbulesa 50/35/40, prova e mbushjes.

---

## Rregullat për pluginin

### R-PI1 Njohja ✓
- Soleta me tipin PISHIN/POOL/BASEN, ose konturi i mbyllur nga muret me emrin PISHIN.
- Kuota e fundit dhe e buzës → H, Hw = H − `PoolFreeboard`:
  - 0.12 m me skimer;
  - 0 me tejderdhje.
- **Në tokë:** fundi poshtë kuotës së tokës dhe pa soletë poshtë.
- **E varur:** ka trarë ose soletë poshtë.

### R-PI2 Trashësitë ✓ (kontroll; trashësia nuk ndryshohet vetë)
- hw = 25 cm (H ≤ 1.8), 30 cm (≤ 2.5), 35 cm (≤ 3.0), përndryshe 40 cm.
- hb = max(hw, 25), dhe ≥ nga UPL.
- Shiriti PVC në mes kërkon hw ≥ 30.

### R-PI3 Shtytjet ✓ (uji nëntokësor nga rregulli `WaterDepth`)
- **Rasti A:** p(z) = K0·(γ·z + q) + uji nëntokësor.
  - K0 = 0.5, γ = 19, q = 5 kN/m²;
  - zw = `GroundWater` (asnjë = pa ujë).
- **Rasti B:** p(z) = 10·z, z ≤ Hw.
- Faktori 1.35 në të dyja.
- Mbase = ∫p·(H − z)dz.

### R-PI4 Armimi minimal për faqe ✓
- As = max(As(MEd), kc·k·fctm·(h/2)·1000/fyk), me kc = 1.0 dhe k = 1.0 → 0.65 (h 300 → 800).
- Ø nga {12, 14, 16}, hapi ∈ {100, 125, 150}. **smax = 150**.
- Të njëjtat në të dy faqet dhe në të dy drejtimet, kur momenti nuk kërkon më shumë.

### R-PI5 Plasaritja ✓ (klasa 2: vetëm paralajmërim)
- Klasa `PoolTightness` = 1 → wk1 = clamp(0.225·(1 − Hw/(45·h)), 0.05, 0.20).
- Kontrolli me EC2 7.3.4 për rastet A/B (pothuajse i përhershëm).
- Pengimi në mur: wk = sr,max·0.5·(10e-6·T1 + εca(3)), T1 = 20 °C (h ≤ 30) / 25 °C (h ≤ 40).
- Kur wk > wk1: ulet hapi (150 → 125 → 100), pastaj rritet Ø.
- Klasa 2: kontrollohet x ≥ min(50, 0.2h); përndryshe "membranë e nevojshme".

### R-PI6 Mbulesa ✓
- Faqja e ujit: 50 (`PoolCoverWater`).
- Faqja e dheut: 35.
- Fundi poshtë: 40 (mbi beton të varfër).
- Betoni: C30/37 XD2 (paralajmërim kur materiali i projektit është më i ulët).

### R-PI7 Fitilat dhe nyja mur–fund ✓
Në kod: këmba e faqes së dheut shkon brenda (rreth qoshes së jashtme, ≥ max(lbd, hw + 30)); kur fundi del jashtë murit, skaji mbyllet me U (EC2 9.3.1.4).
- Vertikalet e të dy faqeve nisin si L nga rrjeta e poshtme e fundit.
  - Faqja e ujit: këmba drejt qendrës ≥ lbd.
  - Faqja e dheut: këmba drejt jashtë deri te skaji i fundit, ku mbyllet me U.
- Mbivendosja mbi kicker: l0 = 1.5·lbd.
- Kicker 15 cm.
- Shiriti (vlera e paracaktuar: kordon hidrofil) në mes të nyjes, i shënuar në prerje.

### R-PI8 Qoshet ✓
Në kod: shufrat e pjerrësimit janë të përkulura (segmenti paralel me pjerrësimin në mbulesën e ujit, këmbët ≥ lbd brenda shtresave të faqes së ujit), sepse një shufër e drejtë 2·lbd del te faqja e dheut pa mbulesë.
- Në çdo qoshe vertikale: U horizontale në të dy faqet, Ø dhe hap si horizontalet, këmbët 60Ø.
- Diagonale në faqen e brendshme: As ≥ 0.5·As,h, L = 2·lbd, në pjerrësimin 15×15 (`PoolHaunch` = 15 cm).
- E njëjta te qoshja mur–fund, me diagonale përgjatë gjithë perimetrit.

### R-PI9 Maja e murit ✓
- U Ø si vertikalet, me hap të njëjtë.
- 2Ø12 gjatësore brenda.

### R-PI10 Vrimat ◦ (vetëm shënim në fletë)
Për çdo vrimë > 15 cm:
- shufrat e ndërprera ×1 në çdo anë (min 2Ø12);
- 2Ø12 diagonale L = 100 cm në qoshet e vrimës.

### R-PI11 UPL ✓ (kontroll; zgjidhjet dalin si "Fix", përkulja e fundit nga ngritja ◦)
- Kur zw mbi fundin: 0.9·G ≥ 1.0·10·(zw − zfund)·A.
- Kur nuk kalon, sipas radhës:
  - (1) dalja e fundit 50 cm jashtë murit, me dhé sipër;
  - (2) hb +5 cm, deri në 60;
  - (3) "✗ ankera/drenazh".
- Përkulja e fundit nga ngritja: ql²/12 te skajet, ql²/24 në mes.

### R-PI12 E varur ◦ (njihet dhe paralajmërohet)
- Ngarkesa 10·Hw + 2.0 (veshja) mbi soletën e pishinës.
- Muret si trarë të lartë me tërheqëse poshtë.
- Ulja l/500.
- Paralajmërim "EN 1998-4: masa konvektive" kur Hw·A > 50 m³.

### R-PI13 Kanali i tejderdhjes ◦
- Kur `PoolOverflow` = true: kanal 30×35, U Ø10/15 + 2Ø10, të vizatuara në prerje.

### R-PI14 Shkallët e brendshme ◦
- Monolite kur `PoolStepsMonolithic`: fitila L Ø10/20 nga fundi dhe muri, rrjetë Ø8/20.

---

## Burimet

Shënim: mjeti WebFetch ishte i bllokuar për host-et e jashtëm. Burimet u lexuan përmes përmbledhjeve të WebSearch.
Klauzolat e EN 1992-3 janë nga teksti i kodit.

- https://cdn.eurocodeapplied.com/design/en1992/concrete-cover – XD2 "swimming pools", mbulesa
- https://www.aparejadoresmadrid.es/documents/20181/0/GT874.pdf – kloruret nga acidi klorhidrik në pishina, XD2
- https://genorma.com/en/standards/en-1992-3-2006 – EN 1992-3 (fusha, gjendja)
- https://www.din.de/de/mitwirken/normenausschuesse/nabau/veroeffentlichungen/wdc-beuth:din21:134861376/toc-1741651/download – EN 1992-3, përmbajtja (Aneksi M, plasaritja nga pengimi)
- https://build-construct.com/fluid-mechanics/bs8007-allowable-crack-width-of-0-2mm-for-severe-exposure-in-water-retaining-structures/ – BS 8007, 0.2/0.1 mm
- https://www.scribd.com/document/550845551/BS-8007-1987-Concrete – BS 8007
- https://www.milanosport.it/workspace/uploads/012014_r13_relazione_calcolo_str_vasca_di_compenso.pdf – vaskë pishine: shtytja e ujit me 1.5 m, modeli shell
- https://www.regione.sicilia.it/system/files/2022-01/08PET1PE01RD0003.1B%20-%20Relazione%20Sulle%20Strutture%20con%20allegati_0.pdf – vaskë me ujë nëntokësor, dy rrjeta
- https://va.mite.gov.it/File/Documento/114953 – vaskë: K0, ngarkesat dhe kombinimet
- https://www.ingenio-web.it/articoli/piscine-interrate-come-garantire-l-impermeabilita-contro-acqua-interna-e-falda-grazie-ai-prodotti-volteco/ – papërshkueshmëria e pishinave në tokë (shirit bentoniti, kristalizues)
- https://www.ingenio-web.it/articoli/impermeabilizzazione-di-vasche-e-piscine-con-litokol/ – hidroizolimi i vaskave
- https://www.bsvillage.com/gestione/userfiles/File/MONTAGGIO%20CASSERI%20SMOOTH%20BLOK.pdf – fund 20 cm, rrjetë 20×20, mbulesa 3 cm (pishinë me blloqe kallëpi, vlerë minimale)
- https://www.eng-tips.com/threads/reinforcing-hook-development-length-under-opening-moments-in-tanks.340685 – U të mbivendosura te qoshet me moment që hap
- https://www.istructe.org/journal/volumes/volume-75-(published-in-1997)/issue-23/design-of-reinforced-concrete-corners-with-diagona/ – qoshet me diagonale
- https://www.aquamagazine.com/home/article/15119622/pressure-points – ngritja e pishinës bosh, valvulat
- https://patents.google.com/patent/US5036881 – valvula e lehtësimit hidrostatik
- https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/9845608 – AS/NZS 1839: valvula ≤ 30 mm
- https://eng-tips.com/threads/swimming-pools-subgrade.463946 – rreziku i ngritjes kur pishina zbrazet
- https://watershapes.com/?p=27006 – pesha e ujit në projektim
- https://concretepipe.org/wp-content/uploads/ACPA-Design-Data-22-CPDDCP002-1.pdf – koeficienti i sigurisë ndaj ngritjes (analogji)

Kodet (pa URL):
- EN 1992-3: 7.3.1 Tab. 7.105, (111)–(113), 7.3.2, 7.3.3, Aneksi L, M, N;
- EN 1992-1-1: 3.1.2, 3.1.4(6), 4.4.1, 7.3.2, 7.3.4, 7.4.1, 9.3.1.4, Aneksi J;
- EN 1997-1: 2.4.7.4, Tab. A.15, 9.5.2;
- EN 1998-4 Aneksi A;
- EN 1991-4 Aneksi A;
- EN 206 Tab. 1/F.1;
- BS 8007 §9;
- CIRIA C766.
