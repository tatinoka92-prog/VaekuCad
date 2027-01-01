# Kolonat: të gjitha modelet dhe si armohen

Katalogu i modeleve të kolonave që pluginu duhet të njohë, me rregullat e armimit sipas **EN 1992-1-1 (EC2)**, **EN 1998-1 (EC8)** dhe praktikës së ndërtimit në Shqipëri. Të gjitha vlerat janë vlerat e rekomanduara të Eurokodeve, sepse Shqipëria nuk ka Aneks Kombëtar me vlera të tjera.

**Si u verifikuan rregullat.** Teksti zyrtar i EC2/EC8 nuk u lexua dot nga kjo makinë: faqet që e mbajnë nuk janë në rrjetin e lejuar. Rregullat më poshtë janë marrë nga dy burime:
- burime dytësore (shënime universitare, manuale programesh, praktikë), të listuara në fund;
- njohja e standardit.

Shtylla **Burimi** i tabelave tregon për çdo rregull nëse është konfirmuar nga kërkimi (✓) apo është vetëm nga standardi, pa e parë tekstin (◦).

---

## 1. Rregullat e përbashkëta për çdo kolonë

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Kolonë apo mur | kolonë kur h ≤ 4b; ndryshe mur (K-M) | EC2 5.3.1(7), 9.6.1 | ✓ |
| Ø minimal gjatësor | 8 mm (praktika VAEKU: Ø18/20/22) | EC2 9.5.2(1) | ◦ |
| ρ | 1% ≤ ρ ≤ 4% | EC8 5.4.3.2.2(1) | ✓ |
| As,max | 0.04 Ac; 0.08 Ac te mbivendosjet | EC2 9.5.2(3) | ✓ |
| Shufra në qoshe | të paktën një në çdo qoshe të seksionit poligonal | EC2 9.5.2(4) | ✓ |
| Kolona rrethore | të paktën 4 shufra (EC2); praktika: ≥ 6 | EC2 9.5.2(4) | ✓ |
| Shufër e ndërmjetme | të paktën një midis shufrave të qosheve në çdo faqe | EC8 5.4.3.2.2(2) | ◦ |
| Stafat: Ø | ≥ max(6, Ømax/4) | EC2 9.5.3(1) | ✓ |
| Stafat: hapi | scl,tmax = min(20Ø, bmin, 400) | EC2 9.5.3(3) | ✓ |
| Stafat: dendësimi | ×0.6 pranë trarëve/soletave dhe te mbivendosjet kur Ø > 14 | EC2 9.5.3(4) | ◦ |
| Stafat në mbivendosje | në gjithë gjatësinë e mbivendosjes mbi soletë: s ≤ min(h/4; 100 mm), h = përmasa më e vogël; një degë stafe Ast ≥ s·dbL/50 | EC8 5.6.3(3)c, 5.6.3(4) | ✓ |
| Ndryshimi i drejtimit të shufrave (kthesa) | pjerrësi > 1:12 → stafat llogariten për forcën anësore | EC2 9.5.3(5) | ✓ |
| Shufrat e mbajtura | çdo shufër në qoshe mbahet nga stafa; asnjë shufër në zonën e shtypur më larg se 150 mm nga një e mbajtur | EC2 9.5.3(6) | ✓ |
| Zona kritike lcr | DCM: max(hc, lcl/6, 450); DCH: max(1.5hc, lcl/6, 600); lcl/hc < 3 → e gjithë kolona | EC8 5.4.3.2.2(4)(5) | ✓ |
| Hapi në lcr | DCM: min(b0/2, 175, 8dbL); DCH: min(b0/3, 125, 6dbL) | EC8 5.4.3.2.2(11) | ◦ |
| Largësia e shufrave të mbajtura | ≤ 200 mm DCM; ≤ 150 mm DCH | EC8 5.4.3.2.2(11) | ◦ |
| Ngujimi | α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035 (te baza DCM, në çdo zonë kritike DCH; μφ = 2q0 − 1, ×1.5 për B500B); ωwd ≥ 0.08 DCM, ≥ 0.12 DCH | EC8 5.4.3.2.2(8)(9), 5.2.3.4 | ✓ |
| Forca aksiale | νd = NEd/(Ac·fcd) ≤ 0.65 DCM, ≤ 0.55 DCH (NEd nga MIDAS) | EC8 5.4.3.2.1(3)P, 5.5.3.2.1(3)P | ✓ |
| MRd për N dhe M në dy drejtime | diagrama parabolë–drejtkëndësh (`ConcreteLaw`), e integruar saktë në konturin e prerjes për çdo formë dhe kënd; 24 drejtime të aksit neutral për çdo N. Blloku drejtkëndor do të kërkonte ulje kur zona e shtypur ngushtohet (3.1.7(3)): te kolona shumë e shtypur që përkulet pjerrtas dilte deri 9% më e fortë. Njësoj te muret | EC2 3.1.7(1), 5.8.9, 6.1 | ✓ |
| Rendi i dytë | λ > 20·A·B·C/√n: 1/r = Kr·Kφ·εyd/(0.45·d), M2 = NEd·l0²/(10·r), MEd = max(M02; M0e + M2; M01 + 0.5·M2); d = h/2 + is kur shufrat janë edhe anash (is = rrezja e inercisë e gjithë hekurit) | EC2 5.8.3.1, 5.8.8 | ✓ |
| Kolonë e fortë – tra i dobët | ΣMRc ≥ 1.3·ΣMRb në çdo nyje, të dy drejtimet dhe kahet; jo në katin e fundit | EC8 4.4.2.3(4)(6) | ✓ |
| Prerja nga kapaciteti | VEd = γRd·ΣMRc·min(1, ΣMRb/ΣMRc)/lcl, γRd = 1.1 DCM / 1.3 DCH; VRd,s = Asw/s·z·fyd·cotθ, VRd,max | EC8 5.4.2.3, 5.5.2.2, EC2 6.2.3 | ✓ |
| Stafat në nyje | si në zonën kritike; trarë nga katër anët me b ≥ ¾ e kolonës → hapi ×2, ≤ 150 mm | EC8 5.4.3.3(1)(2) | ✓ |
| DCH | dbw ≥ 0.4·dbL,max; lcr ×1.5 në dy katet e poshtme; nyjet: Vjhd ≤ η·fcd·√(1 − νd/η)·bj·hjc dhe Ash·fywd ≥ γRd·(As1 + As2)·fyd·(1 − 0.8νd) | EC8 5.5.3.2.2(6)(12), 5.5.3.3 | ✓ |
| Grepat | 135° me krah 10Ø; stafa të mbyllura, dhe stafa C me 135° në të dy skajet kur lidhen vetëm dy shufra (rregulli i Urimit) | EC8 5.6.1, EC2 8.5 | ✓ |
| Stafa e parë | ≤ 50 mm nga soleta/themeli (praktikë, si rregulli i trarëve EC8 5.4.3.1.2(6)c; për kolonat EC8 s'jep nen) | praktikë | ◦ |

**Faktori i efektivitetit të ngujimit α = αn·αs** (EC8 5.4.3.2.2(8)):

| Lloji i stafës | αn | αs |
|---|---|---|
| Drejtkëndëshe | 1 − Σbi² / (6·b0·h0) | (1 − s/2b0)(1 − s/2h0) |
| Rreth i mbyllur | 1 | (1 − s/2D0)² |
| Spirale | 1 | (1 − s/2D0) |

- bi janë largësitë midis shufrave të njëpasnjëshme të mbajtura.
- D0, b0 dhe h0 maten te vija qendrore e stafës.
- **Ngujimi i seksionit rrethor:** ωwd = (4·Asp / (D0·s))·fyd/fcd.

---

## 2. Katalogu i seksioneve

### 2.1 Katrore dhe drejtkëndëshe (b × h, h ≤ 4b)

**Shufrat**
- ≥ 3 për faqe (një e ndërmjetme), me largësi ≤ 200/150 mm.
- Zgjidhet kombinimi me As më të vogël, me pak diametra.

**Stafat**
- Stafë e jashtme e mbyllur.
- Stafa të brendshme të mbyllura rreth çifteve të shufrave të mesit.
- Me 3×3 shufra: stafë rombike.

Ky model ishte gati që më parë.

### 2.2 Rrethore (D)

**Shufrat**
- n shufra në rreth me rreze R = D/2 − c − Øst − Ø/2.
- n ≥ 6 (praktika; EC2 kërkon ≥ 4) dhe largësia në hark ≤ 200/150 mm.

**Stafat**
- Rreth i mbyllur me mbivendosje ≈ 25Øst dhe dy grepa 135°/10Ø që kapin shufrat (Union Bank: Ø12, mbivendosje 30, grepa 12).
- Si opsion, spirale me hap s: në fillim dhe në fund ka një dredhë shtesë dhe grep 135°.
- **Spiralja nuk përdoret si parazgjedhje.** Urimi kërkon stafa të mbyllura, dhe spiralja vendoset vetëm me zgjedhje.

**Mbajtja e shufrave**
- Rrethi i vazhdueshëm i mban të gjitha shufrat, prandaj kufiri 200/150 mm zbatohet si largësi në hark.
- Për D ≥ 80 cm shtohet stafë katrore e brendshme (si te Union Bank, Ø90).

**Ngujimi:** αs = (1 − s/2D0)² për rreth dhe (1 − s/2D0) për spirale.

### 2.3 Ovale / "pistë" (Track: dy gjysmërrathë + brinjë të drejta)

- **Shufrat:** në dy brinjët e drejta (si drejtkëndëshi) dhe në gjysmërrathë, me largësi ≤ 200 mm.
- **Stafa e jashtme:** ovale e mbyllur, e kuotuar me L, R dhe grepa 10.
- **Stafat e brendshme:**
  - drejtkëndëshe rreth çifteve të shufrave të brinjëve të drejta;
  - një drejtkëndëshe e gjatë rreth gjithë pjesës së drejtë.
- Union Bank, K-K-01: stadium 150×50 me 11Ø25 për faqe, stafat 5, 6, 7.

### 2.4 Poligonale (gjashtëkëndëshe, tetëkëndëshe)

- **Shufrat:** një shufër në çdo qoshe (EC2 9.5.2(4)), plus të ndërmjetme kur brinja është > 200/150 mm.
- **Stafa:** poligonale e mbyllur që ndjek konturin.
- **Mbajtja e shufrave:**
  - qoshet me kënd ≤ 135° (gjashtëkëndësh 120°, tetëkëndësh 135°) i mbajnë shufrat;
  - për shumë qoshe (≥ 10) seksioni trajtohet si rreth.

### 2.5 Kolona L, T dhe kryq (+)

Seksioni ndahet në **krahë drejtkëndëshe** që mbivendosen në nyje:
- **L:** krahu horizontal i plotë + krahu vertikal i plotë.
- **T:** flanxha e plotë + trupi i plotë.
- **+:** shiriti horizontal + shiriti vertikal.

**Shufrat**
- Në çdo qoshe të konturit, përfshirë **qoshen e brendshme (rihyrëse)**.
- Në vijën e faqeve të krahut tjetër, që stafat e krahëve t'i kenë qoshet mbi shufra.
- Të ndërmjetme në çdo faqe, që largësia të jetë ≤ 200/150 mm.

**Stafat**
- **Çdo krah ka stafën e vet të mbyllur**, që kalon nëpër nyje; dy stafat kryqëzohen në nyje.
- Shufra e qoshes së brendshme qëndron në kryqëzimin e dy stafave, prandaj është e mbajtur.
- Shufrat e mesit të krahëve kapen me stafa të brendshme rreth çifteve, si në drejtkëndësh.

**Kufiri me murin**
- Çdo krah duhet të ketë gjatësi ≤ 4 × trashësinë që të mbetet "kolonë" (EC2 5.3.1(7)).
- Përndryshe elementi është mur me seksion L/T (EC8 5.4.3.4, "mure të përbëra"). Muret do të trajtohen te K-M.

**Ngujimi:** ωwd llogaritet për çdo krah si drejtkëndësh me b0, h0 të vetin. Kjo është praktika: EC8 nuk jep formulë për seksione të përbëra.

### 2.5a Kolona L me kënd jo 90° (60°, 120°, 135°…)

Shfaqet në qoshet e fasadave të pjerrëta. Pluginu e njeh vetë nga kontura: 6 kulme, një qoshe rihyrëse, krahë me faqe paralele dhe skaje pingule, këndi α ndërmjet krahëve 40°–150°. Emri në fletë: **"L 120° 90/90/30"** (këndi, faqet e jashtme të krahëve, trashësia; "25-35" kur krahët kanë trashësi të ndryshme).

**Krahët dhe nyja**
- Krahu i parë: nga qoshja e jashtme O deri te skaji, me faqe të jashtme dhe të brendshme paralele.
- Pjesa e krahut shtrihet deri te faqja e jashtme e krahut tjetër. Kulmi R është aty ku faqja e brendshme e krahut pret faqen e jashtme të krahut tjetër.
- Kështu çdo krah është një **trapez** O–skaji–R, me kënde 90°, 90°, **α** dhe **180° − α**. Dy trapezët mbivendosen në nyje (paralelogram).

**Stafat**
- **Çdo krah ka stafën e vet të mbyllur në formë trapezi**: 60°/120° për L 60° dhe 120°, 45°/135° për L 135°. Grepat 135° vihen në një qoshe 90° (te skaji i krahut).
- Dy stafat e krahëve kryqëzohen te qoshja e brendshme, prandaj shufra e asaj qosheje është e mbajtur, si te L-ja 90°.
- Shufra e mesit të skajit të krahut (EC8: një shufër e ndërmjetme në faqe) mbahet me **stafë C të gjatë** (grepa 135° në të dy skajet) përgjatë aksit të krahut, deri te shoqja në faqen e jashtme të krahut tjetër.
- Përgjatë krahut, shufrat e faqes së jashtme dhe të brendshme dalin **në çifte përballë**. Stafat e brendshme dalin pingul me krahun: drejtkëndësh rreth dy çifteve, ose stafë C rreth një çifti.

**Shufrat**
- Në 6 qoshet, te kulmet R të stafave dhe në mes të skajeve.
- Të ndërmjetme që largësia e shufrave të mbajtura të jetë ≤ 200/150 mm. Ku një faqe ka boshllëk, shufra e re vihet përballë një shufre të faqes tjetër, që të dalë çift.
- Te α = 135° nyja del më e dendur (faqja e jashtme e nyjes është më e gjatë): kjo është e pritshme.

**Në fletë**
- Prerja kuotohet sipas faqeve të jashtme të krahëve dhe trashësive në skaje. Këndi tregohet me hark te qoshja e brendshme ("120°").
- Në skicat e stafave çdo kënd që s'është 90° ka harkun dhe gradët ("60°", "120°"). Brinjët kuotohen jashtë–jashtë, si te drejtkëndëshi.
- Në tabelën ELEMENTI stafa vizatohet me brinjën më të gjatë poshtë, me çdo brinjë të kuotuar dhe "kënde 60°/120°" mbi "stafë e mbyllur".

### 2.6 Forma të tjera ortogonale (U, Z, shkallë)

- Ndahen automatikisht në drejtkëndëshat më të mëdhenj që i mbulojnë.
- Çdo drejtkëndësh merr stafën e vet, si te L/T.
- Shufrat vendosen në çdo qoshe dhe në faqe, me largësi ≤ 200/150 mm.

---

## 3. Kolona me reduktim seksioni në kat

Kur kolona e katit sipër është më e vogël (ose ka formë tjetër), shufrat e katit poshtë duhet ose të kthehen brenda, ose të ndalen.

| Rasti | Zgjidhja | Burimi |
|---|---|---|
| **a) Zhvendosja e faqes ≤ 75 mm** | Shufrat kthehen me pjerrësi **1:6** brenda nyjes. Kthesa mbaron 50 mm nën soletë dhe shufra vazhdon drejt për l0 mbi soletë. | ACI 318 10.7.4 / praktika ✓ |
| | Pjerrësia 1:6 > 1:12, prandaj **shtohen stafa te dy pikat e kthesës** (≤ 150 mm prej tyre). Ato llogariten për forcën anësore F = As,faqe·fyd·(e/lkthesë) (EC2 9.5.3(5)). | ✓ |
| **b) Zhvendosja > 75 mm** | Shufrat e poshtme **ndalen** në nyje dhe kthehen horizontalisht brenda nyjes, me ankorim lbd. | ACI / praktika ✓ |
| | Për katin sipër vihen **ankera të reja** (shufra pritëse) të të njëjtit Ø. Ato futen lbd në kolonën poshtë dhe dalin l0 mbi soletë. | ✓ |
| **c) Reduktim ekscentrik** (njëra faqe në një vijë) | Faqja e rrafshët vazhdon vetëm me kthesën e kontaktit (Ø). Faqet e tjera trajtohen si a) ose b) sipas zhvendosjes. | praktika ✓ |
| **d) Ndryshim forme** (drejtkëndësh → rreth, L → drejtkëndësh) | Gjithmonë si b): ndalim + ankera të reja. | praktika |
| **e) Më pak shufra sipër** | Shufrat e tepërta ndalen me kthim në nyje; të tjerat kthehen si a). | praktika |

Fardis (shënimet EC8) e përmend ndryshimin e seksionit midis kateve si vështirësi në detajim. Mbivendosja mbetet ajo e EC2 8.7.3 me α6 = 1.5, sepse të gjitha shufrat mbivendosen në një prerje.

---

## 4. Kolona me kapitel dhe pllakë trashësimi (soleta pa trarë)

| Modeli | Gjeometria | Armimi |
|---|---|---|
| **Kapitel i zgjeruar** (konik për kolonë rrethore, piramidal për drejtkëndëshe) | lartësia hH, përmasa sipër lH × lH (ose Ø) | Shufrat e kolonës vazhdojnë deri në majë të soletës. Shufra të pjerrëta ndjekin faqet e kapitelit: ankorohen lbd në kolonë dhe kthehen horizontalisht në soletë. Stafa horizontale me përmasa të ndryshueshme çdo 15–20 cm, si stafat me gjatësi të ndryshueshme te Union Bank. |
| **Pllakë trashësimi** (drop panel) | përmasa në plan dhe trashësi shtesë nën soletë | Armohet me rrjetat e soletës (K-S). Në fletën e kolonës vizatohet vetëm konturi. Shufrat e kolonës kalojnë deri në majë të soletës. |
| **Kapitel + pllakë** | të dyja | si më sipër |

**Kontrolli në shpim (EC2 6.4.2(8)–(11))**
- Kur lH < 2hH, perimetri i kontrollit merret në 2d nga skaji i kapitelit.
- Kur lH > 2hH, kontrollohen dy perimetra: brenda kapitelit dhe në soletë.
- Pluginu i jep këto si informacion. Llogaritja vRd,c bëhet te soletat (K-S).

**EC8:** kornizat me soleta pa trarë nuk mbulohen plotësisht si elemente sizmike kryesore (EN 1998-1 5.1.1). Në DCM/DCH ato llogariten si **elemente dytësore**: mbajnë ngarkesat vertikale nën zhvendosjet e tërmetit. Pluginu e shënon këtë në kontroll kur kolona ka kapitel.

---

## 4a. Modelet e shtuara në dhjetor 2026

### Kolona e zbrazët (p.sh. 120x120 me vrimë 70x70, mur 25)
- Profili nga Revit/JSON ka `Holes` (vrimat). Etiketa: "e zbrazët 120x120/25".
- **Shufrat:**
  - dy unaza: faqja e jashtme dhe rreth vrimës;
  - një shufër në çdo qoshe të të dyja unazave;
  - çifte përballë njëra-tjetrës nëpër mur.
- **Stafat**:
  - stafë e jashtme;
  - stafë rreth vrimës;
  - stafa C nëpër mur për çdo çift të mesit (lidhësja e mbyllur rreth dy shufrave nuk përkulet dot).
- **Kontrolli:**
  - largësia e shufrave të mbajtura matet për secilën unazë;
  - "shufër në çdo qoshe" numëron edhe qoshet e brendshme;
  - ωwd dhe α me bërthamën pa vrimën;
  - prerja me dy muret.
- **Shënim:** me rregullin e 200 mm çdo shufër e mesit merr stafë C, prandaj kolona e zbrazët del e rëndë në stafa. Në DCH, demo 120x120 pa trarë në drejtimin y nuk kalon VRd,max: duhet seksion më i madh.

### Kolona çelik–beton (EN 1994-1-1)
- Profili i mbështjellë (HEA/HEB 200–400, IPE 300–500), S355, në qendër; mund të rrotullohet 0°/90°.
- **Armimi:**
  - shufra në qoshe plus 2 për faqe, secila ≤ 150 mm nga një shufër e mbajtur (EC2 9.5.3(6));
  - vetëm stafa perimetrale, që asnjë stafë të mos e presë profilin.
- **Kontrolli:**
  - mbulesa e profilit ≥ max(40, bf/6) (6.7.5.1(2));
  - 0.3% ≤ ρs ≤ 6% (6.7.5.2(1), 6.7.3.1(3));
  - Npl,Rd (6.30) dhe 0.2 ≤ δ ≤ 0.9 (6.7.1(4));
  - NEd ≤ Npl,Rd.
- MRc dhe prerja përfshijnë profilin.
- Largësia 200 mm e EC8 jepet si informacion (EN 1998-1 7.6), po ashtu edhe α·ωwd.

### Kolona rrethore me spirale
- **Kur përdoret:** prerje rrethore dhe njëra nga këto:
  - tipi në Revit ka "spiral"/"spirale";
  - `"spiral": true` te `vk_rregullat.json`;
  - hekuri me dorë "SP Ø8/7.5".
- **Spiralja:**
  - një copë për çdo zonë (kritike / mes / mbivendosje / nyje), me hapin e zonës;
  - 1.5 spira të sheshta në skajet e çdo kati;
  - merret nga rrotulla, jo nga shufrat 12 m; në prerje del si "spirale nga rrotulla".
- αs = 1 − s/(2D0) (EC8 5.4.3.2.2(8)).

### Kolona mbi tra transferues
- **Kur njihet:** kolona nis mbi një tra (s'ka kolonë poshtë dhe s'është mbi themel). Edhe te skaji i traut, kur kolona është e zhvendosur pranë kolonës së katit poshtë.
- **Ankorimi:** shufrat zbresin deri në fund të traut dhe mbyllen me këmbë 90°. Kontrollohet "Ankorimi në traun transferues" (EC2 8.4.4).
- **Shënimi:** jepet si parregullsi në lartësi (EC8 4.2.3.3). Trau duhet projektuar për forcat e kolonës.
- **Në fletë:** "TRA TRANSFERUES 50x90".

### Kolona që nis mbi murin e bazamentit
- **Kur njihet:** poshtë kolonës është vetëm muri (p.sh. kulla mbi murin rrethues të nëntokës), pa themel, tra ose kolonë.
- **Kontrolli:** rresht i kuq "Kolona nis mbi murin …" kur shufrat bien jashtë trashësisë së murit (kolona 40x50 mbi murin 25 cm): nuk kanë ku të zbresin. Zgjidhja: kolona zgjatet deri te themeli dhe muri lidhet me të.

### Kolona e pjerrët (p.sh. 10° në dy katet e para, pastaj vertikale)
- **Kur njihet:** qendra e majës së katit nuk bie mbi qendrën e bazës. Boshti mund të ndryshojë pjerrësinë te soletat.
- **Shufrat:**
  - ndjekin boshtin dhe kthehen lehtë te soleta ku ndryshon pjerrësia ("kthim 10° te soleta" në tabelë);
  - gjatësia është ajo e vërtetë, sipas boshtit.
- **Stafat:**
  - janë horizontale (praktikë) dhe qendra e tyre ndjek boshtin;
  - kufijtë e hapit vlejnë sipas boshtit, prandaj hapi vertikal = s·cosθ, rrumbullakuar poshtë në 5 mm (p.sh. Ø8/9.5 për 10 cm sipas boshtit);
  - kontrolli shton rreshtin "Kolona e pjerrët θ = …°: hapi sipas boshtit s/cosθ".
- **Prerja:** merret në rrafshin horizontal (b × h). Prerja pingul me boshtin del b·cosθ në drejtimin e pjerrësisë, p.sh. 49.2 në vend të 50 cm në 10°. Mbulesa pingul del pak më e madhe, nga ana e sigurt.
- **Në fletë:** kolona vizatohet e pjerrët, me harkun "θ = …°" dhe kuotën e zhvendosjes në majë.

### Kolona me konsol (EC2 6.5 dhe Aneksi J.3)
- **Të dhënat:** për çdo konsol jepen këto (te `Corbels` e elementit në modelin JSON):
  - faqja (+x/−x/+y/−y) dhe kuota e majës;
  - bc, hc te faqja e kolonës, lartësia e jashtme (fundi mund të jetë i pjerrët) dhe lc;
  - ac (largësia e ngarkesës nga faqja);
  - FEd dhe HEd. Kur HEd s'jepet, merret 0.2·FEd (praktikë).
- **Llogaritja:**
  - d = hc − aH; z0 = min(z nga ekuilibri i nyjes, 0.9d);
  - 1.0 ≤ tanθ = z0/ac ≤ 2.5;
  - Ftd = FEd·ac/z0 + HEd·(1 + aH/z0); As,main = Ftd/fyd.
  - **Nyjet:** nën pllakë σ ≤ 0.85·ν'·fcd (6.5.4(4)b); te faqja e kolonës σ ≤ ν'·fcd (6.5.4(4)a).
  - **Lidhëset:**
    - ac ≤ 0.5hc → stafa horizontale të mbyllura brenda 2/3·d me ΣAs ≥ 0.25·As,main (J.3(2));
    - përndryshe, kur FEd > VRd,c → stafa vertikale ≥ 0.5·FEd/fyd (J.3(3)).
- **Hekuri:**
  - lidhja kryesore është sythe U horizontale ("lak") Ø16/Ø20, të paktën 2 kur bc ≥ 30 cm;
  - sythet zgjaten deri te faqja e largët e kolonës; kur pjesa e drejtë < lbd, këmbët kthehen poshtë (J.3(4), 8.4.4);
  - stafat e kolonës vazhdojnë nëpër zonën e konsolës.
- **Kontrolli:** nëntë rreshta për çdo konsol:
  - ac dhe tanθ;
  - As;
  - dy nyjet;
  - k1/k2;
  - ankorimi;
  - sythi përtej pllakës;
  - ho ≥ hc/2 (praktikë).
- **Në fletë:**
  - pamja ka konturin, sythet, lidhëset, shigjetën FEd/HEd dhe kuotat ac, lc, hc;
  - plani "KONSOLA … – PLANI SH. 1:20" shfaqet në kolonën e prerjeve;
  - sythi del në tabelë dhe ka shënimin e vet.
- **Nuk është bërë:**
  - lexuesit e Revit/MIDAS nuk i lexojnë ende konsolat, ashtu si kapitelet;
  - As minimale nuk kontrollohet;
  - në z të nyjes merret k1 = 1.0.

## 4b. Të voglat në fletë (dhjetor 2026)

- **Grepat:** grepat e stafave alternohen në qoshe nga stafa në stafë. Prerja e vizaton grepin te qoshja e stafës së parë dhe e thotë në shënim.
- **Skicat:**
  - brinjët e skicave rrumbullakosen në 5 mm dhe shuma e tyre jep L;
  - i njëjti pozicion ka të njëjtat përmasa në çdo prerje.
- **Mbivendosja e stafës rrethore:** max(150; 25Ø) është **praktikë**, jo nen i EC2.
- **Kodi BS 8666 (opsional):** `"shapeCodes": true` te `vk_rregullat.json` shton kolonën "Kodi" në tabelë:

  | Forma | Kodi |
  |---|---|
  | drejt | 00 |
  | L | 11 |
  | U | 21 |
  | me kthesë | 26 |
  | stafë e mbyllur | 51 |
  | stafë C, 135° në të dy skajet | pa kod: shënohet "stafë C" me përmasën |
  | rreth | 75 |
  | spirale | 77 |
  | tjetër | 99 |

  Kodet duhen verifikuar me standardin BS 8666 para përdorimit.

## 4c. Shufrat kat për kat, krehri i stafave dhe kuotat e shufrave (Urimi, dhjetor 2026)

- **Shufrat kat për kat** (rregulli i Urimit): çdo shufër del **l0 ≈ 1 m** mbi soletë (100 cm për Ø18, 110 cm për Ø20, EC2 8.7.3 me α6 = 1.5) dhe aty fillon shufra e katit sipër. Asnjë mbivendosje apo përthyerje në mes të kolonës: kthesa 1:6 është vetëm nën soletë, te nyja.
- **Pamja 1:50** zë gjithë lartësinë e fletës, si te muret; lartësia e kolonës përcakton formatin.
- **Elementet e njëjta, e njëjta markë:** kolona me të njëjtat përmasa, kate dhe armim është një tip edhe kur në plan është e kthyer 180° (te katrori edhe 90°). Shënimet e fletës thonë te cilat akse kolona është e kthyer. Kur këmbët e shufrave ndjekin një tra me kënd tjetër, tipi është tjetër.
- **Kolonat e vogla bashkë (Urimi, raporti i dhjetorit 2026):** kolonat me pak kate rrinë dy, tri ose katër (njëkatëshet e ulëta, me tabelën ELEMENTI nën pamje) në një A2 vertikale, njëra nën tjetrën, secila me pamjen, prerjet, tabelën ELEMENTI, detajet e nyjeve dhe vendndodhjen e vet ("ARMIMI I KOLONAVE K1, K2, K3"). Kolona me format ose shkallë të zgjedhur me dorë ka fletën e vet. Rregulli `columnsTogether` (Rregullat → Fletët, RF-09) e fik.
- **Vendi i kolonës** shkruhet gjithmonë me të dy akset: "D/2", "D–E/2" ndërmjet dy akseve, "A−1.20/2" kur del 1.20 m jashtë aksit të fundit. Akset harkore maten nga qendra e tyre. Kur dy kolona do të merrnin të njëjtin emër (fuga, dy kolona ndërmjet të njëjtave akse), shkruhet largësia: "B/2−0.40" dhe "B/2+0.40"; emri është edhe çelësi i hekurit me dorë.
- **Djathtas kolonës** (si Objekti D, K-08):
  - zinxhiri i zonave të stafave për çdo kat (nyja | zona kritike | mesi | mbivendosja);
  - **krehri i stafave**: një dhëmb për çdo stafë dhe "StØ8/10", "StØ8/20" të rrotulluar në çdo zonë.
- **Zonat e stafave kanë një numër të vetëm** (`Columns.StirrupBorders`): kuotat e fletës K-K, vizatimi te dritarja "Armimi" dhe tabela "Shpërndarja e stafave"
  (Nga – deri, Gjatësia) lexojnë të njëjtët kufij, në 5 cm të plotë. Zona e dendur mbaron te stafa e saj e fundit, sipër nis te e para; asnjë zonë nuk del jashtë katit.
- **Majtas:** lartësia e katit dhe kuotat e niveleve.
- **Korsitë e shufrave:** forma e çdo pozicioni me "nØd L=". Djathtas tyre vjen një **zinxhir kuotash ku fillon dhe ku mbaron çdo shufër**: këmba në themel, soleta, l0 mbi soletë, maja.
- **Prerjet:** rreshtat e legjendës me hap 5.5 mm. Kur fleta nuk nxë, tabela ELEMENTI provohet me rreshta 8 mm para se të kalojë në fletë më të madhe.
- **Opsioni i Objektit D** (`columnVertStagger: true` te `vk_rregullat.json`; jo i paracaktuar):
  - vertikalet ndahen në dy grupe ○ ◐ që alternojnë rreth perimetrit, me copa të gjata (≤ 12 m) nëpër katet ku vija vazhdon drejt;
  - mbivendosja l0 bëhet në mes të katit: grupi ○ në një kat, grupi ◐ në tjetrin. Te reduktimi dhe te ndryshimi i Ø mbetet kthesa mbi soletë;
  - në mbivendosje stafat dendësohen sipas EC8 5.6.3(3)c dhe EC2 9.5.3(4), dhe kontrolli e verifikon;
  - pamja ka korsitë ○ ◐ me zinxhirin e copave, prerjet kanë simbolet e grupeve.

## 4d. Detajet e nyjeve në fletën e kolonës (Urimi, dhjetor 2026)

Si detaji i arkitravës te muret, çdo fletë K-K merr detajet e nyjeve, një për çdo tip:

| Detaji | Çfarë tregon | Burimi |
|--------|--------------|--------|
| **DETAJI I NYJËS N…** | Kolona poshtë dhe sipër soletës: shufrat e katit poshtë me kthesën **1:6** te nyja (një Ø, që shufra e katit sipër të rrijë ngjitur; më e madhe kur seksioni zvogëlohet), shufrat e katit sipër që fillojnë në soletë dhe mbivendosja **l0** mbi të; stafat në nyje dhe zonat me hapat ("StØ8/10"); ndryshimi i seksionit (p.sh. 40x60 → 40x50). | EC2 8.7.3, 9.5.3(5), EC8 5.4.3.3 ✓ |
| **DETAJI I MAJËS N…** | Kati i fundit: shufrat me kthim **90°** në soletë, me gjatësinë e këmbës. | EC2 8.4, praktikë ✓ |
| **DETAJI I KËMBËS N…** | Themeli: këmba e shufrave në themel. Del kur ka vend; nuk jep paralajmërim. | EC2 8.4, praktikë ◦ |

- **Tipet:** nyjet me të njëjtin seksion poshtë e sipër, të njëjtat shufra për faqe (Ø, numri) dhe të njëjtën renditje hapash stafash janë një tip. Titulli tregon katet ("KATI 4 ÷ KATI 6 (3 nyje)").
- **Shkalla:** 1:25. Kur nuk nxënë, kalojnë në 1:50 dhe pastaj hiqen sipas radhës: këmba, pastaj maja, pastaj nyjet me më pak kate. Me `VKFLETA` / `set_sheet` (`detail_scale`) zgjidhet 1:20, 1:25 ose 1:50.
- **Vendi:** shtylla e lirë ngjitur me shiritin e titullit, nga lart poshtë. Kur nuk ka vend, skicat e stafave mblidhen më ngushtë; kur nuk nxënë as ashtu në A3, kolona kalon në A2 vertikale. Mbi A2 fleta nuk zmadhohet për detajet: del paralajmërimi "Detajet e nyjeve … nuk nxënë në fletë".
- **Në pamje:** emri N1… shënohet brenda soletës (ose themelit) të çdo nyjeje.
- **Nuk dalin** te kolonat e pjerrëta, me kapitel, çelik–beton, të zbrazëta, me spirale dhe te opsioni i Objektit D (mbivendosjet në mes të katit).

## 5. Modele që vijnë më vonë

Të gjitha modelet e listës janë bërë. Mbetet të lexohen konsolat dhe kapitelet drejtpërdrejt nga eksporti i Revit-it.

---

## 6. Si i merr pluginu modelet

**Revit** (`revit/vk_cadexport.cs`, `VkCad.Export`)
- Për çdo kolonë, solidi pritet horizontalisht në mes të lartësisë (`CutWithHalfSpace`). Kontura e jashtme del në `"profile"` me koordinata lokale (u, v) në mm.
  - Rrethi del si `{"kind":"Circle","d":…}`.
  - Drejtkëndëshi b × h i qendërzuar nuk shkruhet, se vlen parazgjedhja.
  - Çdo formë tjetër del si konturë.
- Pluginu e njeh vetë llojin:
  - 4 kulme me kënde të drejta → drejtkëndësh;
  - shumë kulme në rreth → rreth;
  - dy gjysmërrathë → ovale;
  - 6 / 8 / 12 kulme ortogonale → L / T / +;
  - të tjerat → poligon.
- Kapitelet dhe pllakat e trashësimit dalin në `"capital"`. Ka dy raste:
  1. **Elemente më vete.** Merren kolonat, modelet e përgjithshme, soletat dhe themelet që kanë në emrin e familjes, të tipit ose në koment `KAPITEL`, `CAPITAL`, `DROP`, `TRASHESIM` ose `PLLAKE TRASH`. Një element i tillë i caktohet kolonës kur mbulon qendrën e saj dhe maja e tij është brenda 2.5 m nën majën e kolonës.
     - `DROP`, `TRASH` ose `PLLAK` → pllakë trashësimi; të tjerat → kapitel.
     - `RRETH`, `ROUND`, `KON` → kapitel i rrumbullakët.
     - Këto elemente nuk dalin si soleta apo kolona të veçanta.
  2. **Koka brenda familjes së kolonës.** Pjesa e solidit që del jashtë prerjes në mes merret si kapitel. Burimi shënohet "kontrollo".

**MIDAS** (`db/SECT`, DB/User; `vSIZE` sipas dokumentacionit të MIDAS API)

| SHAPE | vSIZE | Prerja |
|---|---|---|
| `SB` | [H, B] | drejtkëndësh |
| `SR` | [D] | rreth |
| `L` | [H, B, tw, tf] | L: krahu vertikal tw, krahu horizontal tf |
| `T` | [H, B, tw, tf] | T: fllanxha B × tf sipër, brinja tw |
| `SOCT` | [H, B] | tetëkëndësh i rregullt brenda B × H |
| `STRK` | [H, B] | ovale: gjysmërrathë në skajet e anës së gjatë |
| `SHTRK` | [H, B] | gjysmë-ovale |

- Për kolonë vertikale me β = 0, z lokal ∥ X dhe y lokal ∥ −Y. Prandaj H shkon sipas b të kolonës.
- Profili vendoset me qendrën e rëndesës te nyja (offset `CC`). Për offset tjetër del një shënim te log-u.
- Format e zbrazëta (`OCT`, `TRK`, `B`, `P`) dhe çdo kod tjetër merren si drejtkëndësh H × B, me shënim te log-u.
- Kapitelet nuk vijnë nga MIDAS: shtohen nga Revit ose me dorë te `vk_cad.json`.

**Me dorë:** `vk_manual.json` / `VKHEKUR`.
- Kolonat drejtkëndëshe: `4x3Ø20`, `12Ø20`.
- Çdo formë tjetër: numri dhe diametri, p.sh. `8Ø20`. Shufrat ndahen njëlloj në perimetër, me një në çdo qoshe.

**Shufrat dhe stafat një nga një** vizatohen te dritarja "Armimi" (README, "Armimi i kolonave"): çdo shufër me vendin dhe Ø e vet, stafa e mbyllur, C, romb ose me kënde rreth shufrave që klikohen. Rregullat që mbeten për çdo model:
- shufrat e qosheve dhe stafa e jashtme e mbyllur (te L, T, + dhe e zbrazëta: stafat e krahëve) nuk hiqen;
- stafa kalon vetëm nëpër beton: te L me kënd, C-ja lidh vetëm dy shufra që kanë beton mes tyre;
- shufra më larg se 150 mm nga një e mbajtur, ose dy të mbajtura më larg se 200 mm (DCM) / 150 mm (DCH), del e kuqe (EC2 9.5.3(6), EC8 5.4.3.2.2(11));
- drita e lirë mes shufrave ≥ 25 mm; të tjerat (ρ, ωwd, α·ωwd, hapat) si te kontrolli i zakonshëm.

**Provë pa Revit/MIDAS:** `dotnet run --project src/Vk.Preview -- modelet dalja/` nxjerr 16 kolona demo, një për çdo model, me fletët K-K-01…16:
- katrore me reduktim qendror dhe ekscentrik;
- rreth;
- ovale;
- L, T, +;
- gjashtëkëndësh;
- katror → rreth;
- tetëkëndësh me kapitel + pllakë;
- rreth me kapitel konik;
- drejtkëndësh i rrotulluar 30°;
- rreshti D: L 60°, L 120°, L 135° dhe L 120° me krahë 25 dhe 35 cm (fletët K-K-01…04).

---

## Burimet e kërkimit

- [Fardis – Detailed seismic design of concrete buildings to EC8 (shënime, kap. 5)](https://eclass.upatras.gr/modules/document/file.php/CIV1516/Chapter%205_seismic%20design%20of%20rc%20buildings%20to%20ec8%20Notes%20MNFardis.pdf)
- [Fardis – Seismic design to EC8, JRC Lisbon](https://eurocodes.jrc.ec.europa.eu/sites/default/files/2022-06/S4_EC8-Lisbon_M%20FARDIS.pdf)
- [EC8 – rregullat e dimensionimit (Uniwa)](https://eclass.uniwa.gr/modules/document/file.php/PEY118/Kanones%20diastasiologisis%20EC8%20POLY%20KALO.pdf)
- [CalcpadCE – reinforced concrete seismic detailing](https://imartincei.github.io/CalcpadCE/examples/reinforced-concrete-seismic-detailing.html)
- [Structville – Detailing of columns to Eurocode 2](https://structville.com/2020/04/detailing-of-columns-to-eurocode-2.html)
- [Tekla – Design parameters for longitudinal bars (EC2)](https://support.tekla.com/doc/tekla-structural-designer/2025/ref_designparametersforlongitudinalbarscolumnsec2)
- [Tekla – Limitations (Concrete wall: EC2)](https://support.tekla.com/doc/tekla-structural-designer/2025/ref_limitationsconcretewallsec2)
- [Eng-Tips – Definition of dimensions for columns and walls EC2](https://eng-tips.com/threads/definition-of-dimensions-for-columns-and-walls-eurocode2.501222)
- [Chalmers – EC2 detailing (1:12 për ndryshimin e drejtimit)](https://publications.lib.chalmers.se/records/fulltext/188834/188834.pdf)
- [The Constructor – Offset bent columns](https://theconstructor.org/practical-guide/offset-bent-columns/31589/)
- [Build-Construct – Offset bent longitudinal reinforcement](https://build-construct.com/practical-guide/offset-bent-longitudinal-reinforcement-in-columns)
- [Eng-Tips – Column transfer / profile changes](https://www.eng-tips.com/threads/column-transfer-profile-changes-reinforcement-detailing.438184)
- [Eng-Tips – Installing column rebar at < 90°](https://www.eng-tips.com/threads/installing-column-rebar-at-lt-90-angle.413275)
- [Building Performance NZ – Anchor your spiral](https://www.building.govt.nz/building-code-compliance/b-stability/b1-structure/practice-advisory-8)
- [ACI – Columns confined by circular spirals and hoops](https://www.concrete.org/publications/internationalconcreteabstractsportal/m/details/id/3949)
- [Polimi – Flat slab design, WCEE 2024](https://re.public.polimi.it/retrieve/68e0d915-60be-46bc-9fc2-afda97967751/WCEE2024%20Flat%20SLab%20design.pdf)
- [Springer – Flat slabs under seismic action](https://link.springer.com/article/10.1007/s10518-021-01302-x)
- [Hilti – Punching, column heads](https://files-ask.hilti.com/original/xt/xtaf04uycc.pdf)
- [MIDAS – Shape DB (kodet SB, SR, OCT, TRK)](https://support.midasuser.com/hc/en-us/articles/32881610259865-Shape-DB)
- [midasapi-python – Section](https://midas-rnd.github.io/midasapi-python/Section/01_user/) (renditja e `vSIZE`: SB [H, B], SR [D], L/T [H, B, tw, tf]; lexuar nga burimi në GitHub `midas-rnd/midasapi-python`)
- Union Bank HQ (KLAS), fletët K-K: `docs/REFERENCA_UNION_BANK.md`
