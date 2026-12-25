# Stafat sipas Eurokodit: katalogu i llojeve

Ky katalog përmbledh çdo lloj ("model") stafe, lidhëseje dhe spiraleje që lejojnë ose kërkojnë **EN 1992-1-1:2004 (EC2)** dhe **EN 1998-1:2004 (EC8)** për elementet prej betoni të armuar. Është shkruar për projektimin në Shqipëri (EC2 + EC8, kryesisht **DCM**) dhe për pluginun VaekuCad.

Radha është kjo: kolonat, trarët, nyjet, muret, soletat dhe themelet.

Vlerat janë vlerat e rekomanduara të Eurokodeve. Shqipëria nuk ka Aneks Kombëtar me vlera të tjera.

**Si u verifikua.** Teksti zyrtar i standardeve nuk u hap dot direkt: makina nuk ka leje rrjeti për faqet që e mbajnë. Rregullat u kontrolluan me motorin e kërkimit, nga pjesë të tekstit të standardit (kopje të publikuara) dhe nga burime dytësore (manuale, shënime universitare, programe). Burimet janë në fund.

**Shenjat:**
- ✓ rregulli u konfirmua nga kërkimi (teksti i standardit ose një burim që e citon);
- ◦ rregulli vjen nga njohja e standardit, por teksti nuk u pa;
- **(pa verifikuar)** numri i nenit, i figurës ose vlera nuk u gjet. Duhet kontrolluar në tekstin zyrtar.

Shkurtimet: Ø ose dbL = diametri i shufrës gjatësore; Øst ose dbw = diametri i stafës; s = hapi; b0, h0, D0 = përmasat e bërthamës deri te vija qendrore e stafës; lcr = gjatësia e zonës kritike.

---

## 1. Tabela përmbledhëse

"Ngujim" = a llogaritet stafa në ngujimin e EC8 (mban shufra dhe hyn në ωwd). "Pluginu" = a e prodhon VaekuCad sot. "Biblioteka" = modelet që e tregojnë te **Biblioteka e armimit** (VAEKU struct ose komanda `VKBIBLIOTEKA`): figura, ku përdoret, si vendoset dhe llogaritja me vlerat e tua.

| # | Lloji (shqip / English) | Ku përdoret | Neni EC2 / EC8 | Ngujim EC8 | Pluginu | Biblioteka |
|---|---|---|---|---|---|---|
| 1 | Stafë e mbyllur drejtkëndëshe (closed rectangular hoop / link) | kolona, trarë, elemente skajore, nyje | EC2 8.5, 9.2.2(2), 9.2.3(1), 9.5.3 · EC8 5.6.1(2)P | Po | Po (kolona: "jashtme") | KS-01, TR-01 |
| 2 | Stafa të mbivendosura, stafë e brendshme rreth çifteve (overlapping hoops) | kolona, elemente skajore | EC8 5.4.3.2.2(8), (11) | Po | Po ("brendshme") | KS-02, KS-04 |
| 3 | Stafë rombike / katror i rrotulluar (diamond hoop) | kolona me 8 shufra (3×3), tetëkëndësh | EC8 5.4.3.2.2(11) | Po | Po ("rombike", "katrore") | KS-03 |
| 4 | Lidhëse një-këmbëshe me grepa, stafa C (single-leg cross-tie) | kolona, elemente skajore, mure | EC8 5.4.3.2.2(11)b · EN 1998-2 §6.2.1 | Po | Po: stafa **C** e hapur, 135° në të dy skajet | KS-05, NJ-01 |
| 5 | Lidhëse e mbyllur rreth dy shufrave (closed two-bar link) | kolona, elemente skajore | si nr. 1 + nr. 4 | Po | **Jo**: nuk përkulet dot; e zëvendëson nr. 4 | NJ-01 |
| 6 | Rreth i mbyllur me mbivendosje dhe grepa (lapped circular hoop) | kolona rrethore | EC8 5.4.3.2.2(8) αs, 5.6.1(2)P | Po | Po ("rreth") | KS-06 |
| 7 | Rreth i salduar (welded ring) | kolona rrethore, pilota | EC2 8.6, Tab. 8.1N · EC8 5.6.3(1)P | Po, me kushte (pa verifikuar) | Jo | NJ-06 |
| 8 | Spirale e vazhdueshme (spiral / helix) | kolona rrethore, pilota | EC2 9.5.3(1) · EC8 5.4.3.2.2(8) αs | Po | Po ("spirale") | KS-07, TH-02 |
| 9 | Stafë poligonale (polygonal hoop) + lidhëse | kolona 6- dhe 8-këndëshe | EC2 9.5.2(4), 9.5.3(6) · EC8 pa formulë α | Po (praktikë) | Po ("poligon") | KS-12 |
| 10 | Stafë ovale (oval / track hoop) | kolona ovale | si nr. 1 dhe nr. 6 | Po (praktikë) | Po ("ovale") | KS-13 |
| 11 | Stafa për krah (per-leg hoops), edhe trapez për L të pjerrët | kolona L, T, +, U, Z | praktikë; EC8 pa rregull për seksione të përbëra | Po (praktikë) | Po ("krah") | KS-08, KS-09, KS-10, KS-11 |
| 12 | Stafë U me kapak (U-link + cap, two-piece hoop) | trarë (sidomos me soletë), mure | EC2 9.2.2(2), (3), 9.2.3(1) · EC8 5.6.1(2)P | Po vetëm me 135° në të gjitha skajet (pa verifikuar) | Vetëm te biblioteka; "kapak" njihet te kontrolli | TR-03 |
| 13 | Stafë U e hapur (open U-link) | trarë jo-sizmikë, soleta | EC2 9.2.2(2) | **Jo** | Jo | NJ-02 |
| 14 | Stafë me mbivendosje në krah / dy U të mbivendosura (lapped link, two lapped U-bars) | trarë pa përdredhje | EC2 9.2.2(3), Fig. 9.6 | Jo në zonë kritike (pa verifikuar) | Jo | NJ-03 |
| 15 | Stafa të pjerrëta (inclined links) | trarë | EC2 9.2.2(1), (6) | Jo | Jo | NJ-04 |
| 16 | Shufra të përkulura (bent-up bars), si plotësim i stafave | trarë, soleta, shpim | EC2 9.2.2(2), (4), (7), 9.3.2, 9.4.3 | Jo | Jo | NJ-05 |
| 17 | Kafaze / shkallë të salduara, rrjetë e përkulur (welded cages, ladders, mesh links) | trarë, mure, elemente parafabrikate | EC2 8.5 Fig. 8.5 c), d), 8.6, 9.2.2(2) · EC8 5.4.1.1(4)P | pa verifikuar | Jo | NJ-07 |
| 18 | Stafa horizontale të nyjes (joint hoops) | nyje tra–kolonë | EC8 5.4.3.3 (DCM), 5.5.3.3 (DCH) | Po | Po (vazhdim i stafave të kolonës) | NY-01 |
| 19 | Stafa + lidhëse të elementit skajor të murit (boundary element hoops & ties) | mure duktile | EC8 5.4.3.4.2, 5.5.3.4.5 · EC2 9.6.4(1) | Po | Po (stafa të mbyllura; te bazamenti dhe kafazi) | MU-01, MU-02, MU-03 |
| 20 | Lidhëse "S" / karficë në mur (S-hooks, pins) | trupi i murit | EC2 9.6.4(2) | Jo | Po: lidhëse të mbyllura në rrjetë | NJ-01, MU-04 |
| 21 | Stafa rreth grupeve diagonale të traut lidhës (hoops around diagonal bundles) | trarë lidhës DCH | EC8 5.5.3.5 (pa verifikuar) | Po | Vetëm te biblioteka | MU-06 |
| 22 | Armatura kundër shpimit: këmbë stafash, kunja, shina (punching links, shear studs, rails, ladders) | soleta pa trarë, themele | EC2 9.4.3, Fig. 9.10, 9.3.2 | Jo | Po: kontrolli i shpimit; kunjat te biblioteka | SO-05 |
| 23 | Stafa me përmasa të ndryshueshme (variable hoops: kapitel, kolonë konike) | kapitele | praktikë | Jo (jashtë lcr) | Po (kapiteli) | KS-15 |

Gjithsej **23 lloje** të dallueshme. Llojet 1–11 janë format e prerjes së kolonës. Llojet 12–17 janë format e trarëve. Llojet 18–23 dallohen nga vendi ku përdoren.

---

## 2. Llojet një nga një

### A. Kolonat (edhe elementet skajore të mureve)

#### 2.1 Stafë e mbyllur drejtkëndëshe (closed rectangular hoop)

- **Ku:** stafa e jashtme e çdo kolone drejtkëndëshe; stafa e traut; elementi skajor i murit; nyja.
- **EC2:**
  - 8.5(1): stafat ankorohen me kthesa dhe grepa, ose me shufra tërthore të salduara. Brenda çdo grepi ose kthese duhet të ketë një shufër. ✓
  - 9.2.2(2): stafa që rrethon armaturën e tërhequr dhe zonën e shtypur (Fig. 9.5, "B – enclosing link"). ✓
  - 9.2.3(1): stafat e përdredhjes duhen të mbyllura, të ankoruara me mbivendosje ose grepa, pingul me aksin (Fig. 9.6). ✓
  - 9.5.3: stafat e kolonës (Ø, hapi, shufrat e mbajtura), shih §3. ✓
- **EC8:** 5.6.1(2)P: stafat në trarë, kolona dhe mure duhet të jenë **stafa të mbyllura me grepa 135° dhe krah 10dbw**. ✓
- **Ngujim:** po. Mban 4 shufrat e qosheve. Shufrat e mesit të faqeve kërkojnë stafë të brendshme (nr. 2, 3, 5) ose lidhëse (nr. 4).
- **Praktikë:** grepat vendosen në një qoshe, rreth një shufre. Qoshja e grepave ndërrohet nga stafa në stafë përgjatë lartësisë. EC8 nuk e kërkon këtë (pa verifikuar).
- **Kodi i formës:** BS 8666 shape 51 (stafë e mbyllur drejtkëndëshe me dy grepa). ✓
- **Pluginu:** po, si "jashtme" (`ColumnDesign.Hoops`). Grepat vizatohen në qoshen lart-majtas. Pozicioni i grepave nuk ndërrohet në lartësi.

#### 2.2 Stafa të mbivendosura: stafë e brendshme rreth çifteve (overlapping hoops)

- **Ku:** kolona me ≥ 4 shufra për faqe; elemente skajore.
- **EC8:**
  - 5.4.3.2.2(11)b (DCM): largësia midis dy shufrave të njëpasnjëshme të kapura nga stafa ose lidhëse ≤ **200 mm**, duke marrë parasysh EC2 9.5.3(6). ✓
  - 5.5.3.2.2(12)b (DCH): ≤ **150 mm**. ◦
  - Teksti i EN 1998-1 ka edhe fjalinë: "Overlapping hoops should be used, so that every other longitudinal bar is engaged by a hoop or cross-tie". ✓ Neni ku ndodhet: (pa verifikuar).
  - 5.4.3.2.2(10)P: forma e stafave të jetë e tillë që seksioni të përfitojë nga gjendja triaksiale. ◦
- **Ngujim:** po. Çdo shufër në qoshe të stafës së brendshme hyn në αn. Krahët e stafës së brendshme hyjnë në ωwd.
- **Raste tipike:**
  - 4 shufra për faqe (12 shufra): dy stafa të brendshme që kryqëzohen, ose një romb + drejtkëndësh;
  - 5 shufra për faqe: stafa rreth çifteve 2–3 dhe 3–4, ose dy drejtkëndësha që mbivendosen.
- **Pluginu:** po, "brendshme" rreth çifteve (`ColumnDesign.Pairs`), në të dy drejtimet.

#### 2.3 Stafë rombike / katror i rrotulluar (diamond hoop)

- **Ku:** kolonë katrore me 8 shufra (3×3). Te tetëkëndëshi: dy katrorë të rrotulluar 45°.
- **Kodi:** nuk ka nen të veçantë. Plotëson EC8 5.4.3.2.2(11)b, sepse çdo shufër e mesit është në qoshe 90° të rombit. ✓ (sipas rregullit të përgjithshëm)
- **Ngujim:** po. Të 8 shufrat janë të kapura, prandaj bi në αn janë të vogla.
- **Shënim:** rombi del i gjatë (√2 herë faqja). Për ωwd ka më shumë çelik se dy lidhëse.
- **Pluginu:** po ("rombike" për 3×3; "lidhëse" katrore te tetëkëndëshi).

#### 2.4 Lidhëse një-këmbëshe me grepa (single-leg cross-tie)

- **Ku:** mban shufrat e mesit të faqeve në kolona dhe elemente skajore. Në ACI quhet "crosstie".
- **EC8 për ndërtesat (EN 1998-1):**
  - 5.4.3.2.2(11)b e njeh shprehimisht: shufrat mund të kapen "by hoops **or cross-ties**". ✓
  - EN 1998-1 nuk jep rregull të veçantë për grepat e lidhëses. 5.6.1(2)P flet vetëm për stafat ("hoops"). ✓
  - Interpretimi i zakonshëm: grep 135° me krah 10dbw në **të dy skajet**, si te stafa (pa verifikuar në tekst).
- **EN 1998-2 (urat, §6.2.1; nën-paragrafi pa verifikuar):** ✓
  - grep 135° në njërin skaj, 135° ose 90° në tjetrin;
  - grepat 90° alternohen horizontalisht dhe vertikalisht;
  - kur ηk > 0,30, grepi 90° nuk lejohet;
  - lidhëset me 135° në të dy skajet mund të bëhen nga dy copa të mbivendosura.
- **ACI 318-19 (për krahasim):** ✓
  - 135° në njërin skaj, 90° në tjetrin, të alternuara nga lidhëse në lidhëse;
  - testet tregojnë se 90° punon më keq te kolonat me ngarkesë aksiale të lartë.
- **Ngujim:** po, për EC8. Shufra e kapur me grep 135° numërohet në αn. Këmba hyn në ωwd.
- **Rregulli i Urimit (dhjetor 2026):** kur lidhen vetëm dy shufra përballë, stafa e ngushtë e mbyllur (nr. 5) nuk përkulet dot, prandaj bëhet stafë **C** e hapur: një krah me grepa 135° dhe krah 10Ø në **të dy** skajet. Grepat 90° dhe "S"-ja nuk përdoren. Kudo tjetër mbeten stafat e mbyllura.
- **Pluginu:** po, "C" (`Hoop.Tie`): te L e pjerrët, shumëkëndëshi, kolona e zbrazët dhe shufrat që mbeten të lira. Numërohet me **një** këmbë te ωwd dhe te VRd.

#### 2.5 Lidhëse e mbyllur rreth dy shufrave (closed two-bar link)

- **Çfarë është:** stafë e ngushtë e mbyllur që kap dy shufra përballë, me grepa 135°/10dbw. Zëvendëson lidhësen një-këmbëshe (nr. 4).
- **Kodi:** është stafë e mbyllur, prandaj plotëson EC8 5.6.1(2)P. ✓ (rrjedhim)
- **Ngujim:** po. Kap dy shufra. Ka dy këmbë në drejtimin e lidhëses (dyfishi i nr. 4), prandaj jep ωwd më të madh.
- **Pse nuk bëhet (Urimi, dhjetor 2026):** brendësia është sa një shufër, më e ngushtë se mandrina, prandaj makina nuk e përkul dhe grepat nuk futen.
- **Kufizim praktik:** brendësia e lidhëses duhet të lërë vend për mandrinën dhe për shufrat. Gjerësia e brendshme ≈ Ø + 2·(mandrina/2) (◦).
- **Pluginu:** jo më; në vend të saj vjen stafa C (nr. 4).

#### 2.6 Rreth i mbyllur me mbivendosje dhe grepa (lapped circular hoop)

- **Ku:** kolona rrethore; harqet e kolonës ovale.
- **EC8 5.4.3.2.2(8):** ✓
  - αn = 1;
  - αs = (1 − s/2D0)²;
  - ωwd = (4·Asp / (D0·s))·fyd/fcd (praktikë e njohur; burim: KOLONAT_MODELET.md).
- **EC8 5.6.1(2)P:** stafë e mbyllur me grepa 135° dhe krah 10dbw. ✓
- **Mbivendosja:** EC2 dhe EC8 nuk japin gjatësi mbivendosjeje për rrethin (pa verifikuar). Praktika:
  - mbivendosje ≥ 25Øst dhe ≥ 150 mm, me dy grepa 135° që kapin shufra;
  - mbivendosjet e rrathëve të njëpasnjëshëm ndërrojnë pozicion rreth perimetrit.
- **ACI 318-19:** rrethi mund të mbyllet me grepa 90°; stafat e tjera kërkojnë 135°. ✓ EC8 nuk e bën këtë dallim.
- **Ngujim:** po. Rrethi i mban të gjitha shufrat, prandaj kufiri 200/150 mm zbatohet si largësi në hark.
- **Kodi i formës:** BS 8666 shape 75 (rreth me mbivendosje), sipas disa burimeve (pa verifikuar: burimet nuk pajtohen).
- **Pluginu:** po, "rreth", mbivendosje max(150, 25Øst). Për D ≥ 800 mm shton stafë katrore të brendshme ("katror").

#### 2.7 Rreth i salduar (welded ring)

- **Çfarë është:** rreth i mbyllur me saldim ballor (butt weld) ose me saldim mbivendosjeje.
- **EC2:**
  - 8.5(2): saldimi bëhet sipas EN ISO 17660. ✓
  - Tab. 8.1N b): mandrina për armaturë të salduar: 5Ø ose 20Ø, sipas vendit të saldimit (vlerat u gjetën te Aneksi i Qipros; teksti bazë pa verifikuar).
- **EC8:**
  - 5.6.3(1)P: **nuk lejohet mbivendosje me saldim në zonat kritike**. ✓ Rregulli është për shufrat. Për rrathët: (pa verifikuar).
  - 5.4.1.1(3)P: çeliku në zonat kritike është klasë B ose C. ✓
- **Ngujim:** po, nëse saldimi zhvillon forcën e plotë të shufrës (pa verifikuar).
- **Praktika:** rrallë në ndërtesa në Shqipëri. Më i zakonshëm në parafabrikate.
- **Pluginu:** jo.

#### 2.8 Spirale e vazhdueshme (spiral / helix)

- **Ku:** kolona rrethore, pilota, kolona ovale (dy spirale që ndërthuren, kryesisht te urat).
- **EC2 9.5.3(1):** stafat tërthore mund të jenë stafa, laqe ose spirale ("links, loops or helical spiral reinforcement"). Ø ≥ max(6, Ømax/4). ◦
- **EC8 5.4.3.2.2(8):** αn = 1; **αs = (1 − s/2D0)** (më e madhe se te rrethi, sepse spiralja nuk ka ndërprerje). ✓
- **Ankorimi dhe vazhdimi:** EC2 dhe EC8 nuk japin rregull të veçantë (pa verifikuar). Praktika (ACI 318-19 25.7.3.4): ✓
  - **1,5 dredha shtesë** në çdo skaj të spirales;
  - vazhdimi me mbivendosje, me saldim ose me bashkues mekanik;
  - në fund, grep 135° që kap një shufër (praktikë; edhe Building Performance NZ, "Anchor your spiral").
- **Ngujim:** po.
- **Kodi i formës:** BS 8666 shape 77 (spirale), gjatësia = C·π(A − d), ku C = numri i dredhave. ✓
- **Pluginu:** po, "spirale" (`Urim.SpiralEndTurns` = 1.5 dredha në çdo skaj, vazhdimi me mbivendosje).

#### 2.9 Stafë poligonale (polygonal hoop) + lidhëse

- **Ku:** kolona gjashtëkëndëshe dhe tetëkëndëshe.
- **EC2:**
  - 9.5.2(4): një shufër në çdo qoshe të seksionit poligonal. ✓
  - 9.5.3(6): çdo shufër në qoshe mbahet nga stafa. ✓
- **EC8:** nuk ka formulë α për poligonet (pa verifikuar). Praktika:
  - qoshet me kënd të brendshëm ≤ 135° e mbajnë shufrën (rregull i ACI 25.7.2.3; EC2 nuk e jep këndin);
  - për shumë qoshe seksioni trajtohet si rreth.
- **Ngujim:** po (praktikë). Shufrat e mesit të brinjëve kapen me stafa C (nr. 4) ose me katrorë të rrotulluar (nr. 3).
- **Pluginu:** po, "poligon" + "C" ose "katrore" (`PolyHoops`, `TieHoops`).

#### 2.10 Stafë ovale (oval / track hoop)

- **Ku:** kolona ovale (dy gjysmërrathë + brinjë të drejta).
- **Kodi:** nuk ka nen të veçantë. Pjesa e drejtë trajtohet si drejtkëndësh (nr. 1, 2). Harqet trajtohen si rreth (nr. 6). (praktikë)
- **Ngujim:** po (praktikë). Pjesa e drejtë kërkon stafa të brendshme. Harqet i mbajnë shufrat si rrethi.
- **Pluginu:** po, "ovale" + "brendshme" (drejtkëndëshi i gjatë dhe çiftet).

#### 2.11 Stafa për krah (per-leg hoops): L, T, +, U, Z dhe L e pjerrët

- **Ku:** kolona me seksion të përbërë.
- **Kodi:** EC8 nuk jep rregull për seksione të përbëra (pa verifikuar). Praktika: çdo krah drejtkëndësh merr stafën e vet të mbyllur. Stafat kryqëzohen në nyjen e krahëve.
- **Shufra e qoshes së brendshme (rihyrëse):** qëndron në kryqëzimin e dy stafave, prandaj është e mbajtur (praktikë).
- **L e pjerrët (60°, 120°, 135°):** stafë trapez për çdo krah, me kënde α dhe 180° − α te nyja. Grepat 135° vihen në një qoshe 90°.
- **Ngujim:** po (praktikë). ωwd llogaritet për çdo krah si drejtkëndësh.
- **Kufiri me murin:** çdo krah ≤ 4 × trashësia; përndryshe është mur (EC2 5.3.1(7), 9.6.1). ✓
- **Pluginu:** po, "krah" (`OrthoHoops`, `SkewHoops`).

### B. Trarët

Rregullat e përbashkëta të trarëve janë te §3.4. Kujto:
- EC2 9.2.2(4): të paktën **β3 = 0,5** e armaturës së prerjes të jetë në formë stafash ✓;
- EC2 9.2.2(1): këndi i armaturës së prerjes me aksin është 45°–90° ✓.

#### 2.12 Stafë U me kapak (U-link + cap / two-piece hoop)

- **Çfarë është:** një U me grepa sipër dhe një kapak (shufër e drejtë me grepa ose U e përmbysur) që e mbyll. Përdoret kur armatura e sipërme vendoset pas stafave, ose te trarët me soletë.
- **EC2:**
  - 9.2.2(2): stafat duhet të rrethojnë armaturën e tërhequr dhe zonën e shtypur. ✓
  - 9.2.2(3): stafat ankorohen mirë. Mbivendosja në krahun pranë faqes së trupit lejohet, **kur stafa nuk mban përdredhje**. ✓
  - 9.2.3(1): për përdredhje stafa duhet **e mbyllur**, me mbivendosje ose grepa (Fig. 9.6). ✓
- **EC8:**
  - 5.6.1(2)P kërkon stafa të mbyllura me 135°/10dbw. Nuk e përmend stafën dy-pjesëshe (pa verifikuar).
  - Interpretimi i sigurt: U-ja dhe kapaku kanë **grepa 135°/10dbw në të katër skajet**, secili rreth një shufre qosheje.
  - ACI 318-19 18.6.4.3 e lejon shprehimisht stafën dy-pjesëshe në trarë (U me grepa sizmikë + lidhëse sipër). Grepat 90° të kapakëve alternohen; kur soleta e ngujon vetëm një anë, grepi 90° vihet nga ana e soletës. ✓
- **Ngujim:** po, vetëm kur të gjitha skajet kanë 135° (pa verifikuar).
- **Kodi i formës:** U = BS 8666 shape 21 ose 13 (pa verifikuar); kapaku sipas formës.
- **Pluginu:** jo. Kontrolli i trarëve e njeh formën "kapak" kur vjen nga Revit.

#### 2.13 Stafë U e hapur (open U-link)

- **Çfarë është:** U pa kapak. Krahët ankorohen në zonën e shtypur (te soleta) me grep ose kthesë.
- **EC2 9.2.2(2):** lejohet si armaturë prerjeje, kur rrethon armaturën e tërhequr dhe ankorohet në zonën e shtypur (Fig. 9.5, "A – inner link alternatives"). ✓
- **EC2 9.2.3(1):** **nuk lejohet për përdredhje**, sepse stafa e përdredhjes duhet e mbyllur. ✓
- **EC8:** nuk plotëson 5.6.1(2)P. **Nuk përdoret në zonat kritike** të elementeve sizmike kryesore. ✓ (rrjedhim)
- **Ngujim:** jo.
- **Pluginu:** jo.

#### 2.14 Stafë me mbivendosje në krah / dy U të mbivendosura (lapped link, two lapped U-bars)

- **Çfarë është:** stafë e mbyllur që mbyllet me mbivendosje përgjatë një krahu, në vend të grepave. Ose dy U që mbivendosen në krahët anësorë.
- **EC2:**
  - 9.2.2(3): mbivendosja në krahun pranë faqes lejohet, kur stafa nuk mban përdredhje. ✓
  - Fig. 9.6: për përdredhje, forma me mbivendosje sipër kërkon **mbivendosje të plotë** përgjatë krahut të sipërm (pa verifikuar: shënimi i figurës nuk u pa).
- **EC8:** stafa e zonës kritike kërkon grepa 135°/10dbw. Stafa vetëm me mbivendosje nuk e plotëson (pa verifikuar).
- **EN 1998-2 (urat):** lidhëset me 135° në të dy skajet mund të jenë dy copa të mbivendosura. ✓
- **Ngujim:** jo në zonë kritike (pa verifikuar).
- **Kodi i formës:** BS 8666 shape 63 sipas disa burimeve (pa verifikuar: burimet nuk pajtohen).
- **Pluginu:** jo.

#### 2.15 Stafa të pjerrëta (inclined links)

- **EC2:**
  - 9.2.2(1): këndi α midis 45° dhe 90°. ✓
  - 9.2.2(6): sl,max = 0,75d(1 + cot α). ✓
- **EC8:** nuk përdoren në zonat kritike (praktikë; ngarkesa sizmike ndryshon shenjë). (pa verifikuar)
- **Ngujim:** jo.
- **Pluginu:** jo.

#### 2.16 Shufra të përkulura (bent-up bars)

Nuk janë stafa, por janë armaturë prerjeje që punon bashkë me stafat.
- **EC2:**
  - 9.2.2(2): lejohen bashkë me stafat. ✓
  - 9.2.2(4): të paktën β3 = 0,5 e armaturës së prerjes në stafa. ✓
  - 9.2.2(7): sb,max = 0,6d(1 + cot α). ✓
  - 9.3.2: te soletat, kur VEd ≤ VRd,max/3, armatura e prerjes mund të jetë vetëm shufra të përkulura (◦). Hapi gjatësor i shufrave të përkulura: d (◦).
- **EC8:** nuk përdoren në trarë sizmikë (praktikë). (pa verifikuar)
- **Pluginu:** jo.

#### 2.17 Kafaze dhe shkallë të salduara, rrjetë e përkulur (welded cages, ladders, mesh links)

- **EC2:**
  - 9.2.2(2): armatura e prerjes mund të jetë kafaz ose shkallë e betonuar pa rrethuar armaturën gjatësore, nëse ankorohet mirë në zonën e shtypur dhe të tërhequr. ✓
  - 8.5 Fig. 8.5 c) dhe d): ankorimi i stafës me dy ose me një shufër tërthore të salduar. Shtresa mbrojtëse ≥ max(3Ø, 50 mm) për c) dhe d). ✓
  - 9.5.3(1): telat e rrjetës së salduar si stafa ≥ 5 mm. ◦
- **EC8:**
  - 5.4.1.1(2)P: në zonat kritike vetëm shufra me brinjë, **përveç stafave të mbyllura dhe lidhëseve**. ✓
  - 5.4.1.1(4)P: rrjetat e salduara lejohen, kur janë me brinjë dhe klasë B ose C. ✓
- **Ngujim:** pa verifikuar.
- **Pluginu:** jo.

### C. Nyjet tra–kolonë

#### 2.18 Stafa horizontale të nyjes (joint hoops)

- **EC8 DCM, 5.4.3.3:**
  - (1): ngujimi horizontal në nyje ≥ ai i zonës kritike të kolonës (5.4.3.2.2(8)–(11)). ✓
  - (2): kur trarët hyjnë nga të katër anët dhe gjerësia e secilit ≥ ¾ e përmasës paralele të kolonës, hapi mund të dyfishohet, **por ≤ 150 mm**. ✓
  - (3): të paktën një shufër e ndërmjetme vertikale në çdo faqe të nyjes. ◦
- **EC8 DCH, 5.5.3.3:** ✓
  - stafat horizontale llogariten. Nyje e brendshme: Ash·fywd ≥ γRd·(As1 + As2)·fyd·(1 − 0,8νd). Nyje e jashtme: vetëm As2. Kontrollo simbolet në tekst (pa verifikuar);
  - stafat shpërndahen njëtrajtësisht në lartësinë hjw, midis armaturës së sipërme dhe të poshtme të traut;
  - te nyjet e jashtme, stafat rrethojnë skajet e kthyera të shufrave të traut.
- **Ngujim:** po.
- **Pluginu:** po, si vazhdim i stafave të kolonës deri 50 mm nën majën e soletës, me hapin e zonës kritike. Lehtësimi i 5.4.3.3(2) nuk përdoret. Kontrolli Ash i DCH mungon.

### D. Muret

#### 2.19 Stafa dhe lidhëse të elementit skajor (confined boundary element)

- **Ku:** skajet e mureve duktile, në lartësinë kritike hcr.
- **EC8 DCM, 5.4.3.4.2:**
  - gjatësia e pjesës së ngujuar lc ≥ max(0,15lw; 1,5bw) ✓;
  - trashësia bw ≥ 200 mm. Kur lc ≤ max(2bw; 0,2lw): bw ≥ hs/15; përndryshe bw ≥ hs/10 ✓;
  - brenda elementit skajor zbatohen 5.4.3.2.2(9) dhe (11) të kolonave: **ωwd ≥ 0,08**, s ≤ min(b0/2; 175; 8dbL), shufrat e kapura ≤ 200 mm ✓;
  - ρ i armaturës gjatësore në elementin skajor ≥ 0,005 (paragrafi (8)) ✓;
  - nuk kërkohet element skajor mbi një fllanxhë mjaft të trashë dhe të gjerë (hs/15, hs/5) (pa verifikuar plotësisht).
- **EC8 DCH, 5.5.3.4.5:** ωwd ≥ 0,12 ✓; hapi dhe largësia sipas kolonave DCH (125 mm / 150 mm) ◦.
- **EC2 9.6.4(1):** kur armatura vertikale e dy faqeve > 0,02Ac, stafat jepen si te kolonat (9.5.3). ✓
- **Format:** stafë e mbyllur (nr. 1), stafa të mbivendosura (nr. 2), lidhëse (nr. 4) ose lidhëse e mbyllur (nr. 5). Me rregullin e Urimit: nr. 1 dhe 2.
- **Ngujim:** po.
- **Pluginu:** po (`WallDesign`): stafa në skajet dhe te bashkimet, me hapin e zonës kritike.

#### 2.20 Lidhëse "S" / karficë në trupin e murit (S-hooks, pins)

- **EC2 9.6.4(2):** kur armatura kryesore është afër faqeve, jepen lidhëse tërthore, të paktën **4 për m²** të murit. ✓ Shënimi: nuk duhen kur përdoret rrjetë e salduar dhe shufra Ø ≤ 16 me shtresë > 2Ø ◦.
- **Forma:** lidhëse e drejtë me grepa që kap rrjetat e dy faqeve ("S" ose karficë).
- **Ngujim:** jo. Mban rrjetat në vend dhe frenon epjen e shufrave.
- **Pluginu:** jo.

#### 2.21 Stafa rreth grupeve diagonale të traut lidhës (coupling beam diagonal hoops)

- **EC8 DCH, 5.5.3.5:** armatura diagonale vendoset në elemente si kolona, me stafa që pengojnë epjen e shufrave (sipas rregullave të kolonave DCH). (pa verifikuar)
- **Ngujim:** po.
- **Pluginu:** jo.

### E. Soletat dhe themelet

#### 2.22 Armatura kundër shpimit dhe stafat e soletave (punching links, studs, rails)

- **EC2 9.4.3:** ✓
  - të paktën **dy perimetra** këmbësh stafash (Fig. 9.10); me shufra të përkulura mjafton një perimetër;
  - hapi radial i perimetrave ≤ **0,75d**;
  - hapi i këmbëve në perimetër ≤ **1,5d** brenda perimetrit të parë të kontrollit (2d nga faqja), ≤ **2d** jashtë tij;
  - sipërfaqja minimale e këmbës: shprehja (9.11) (formula pa verifikuar).
- **EC2 9.3.2:** soleta me armaturë prerjeje ka trashësi ≥ 200 mm ◦; hapi gjatësor i stafave ≤ 0,75d(1 + cot α) ◦; hapi tërthor ≤ 1,5d ◦.
- **Format:** stafa të mbyllura, këmbë stafash (U), "shkallë" të salduara, kunja me kokë (shear studs) në shina. Kunjat dhe shinat janë produkte me miratim teknik evropian (praktikë).
- **Themelet:** trarët e themelit dhe plintat përdorin format e trarëve (nr. 1, 12–14).
- **Ngujim:** jo.
- **Pluginu:** jo.

### F. Të veçanta

#### 2.23 Stafa me përmasa të ndryshueshme (variable hoops)

- **Ku:** kapitele të zgjeruara, kolona konike.
- **Kodi:** nuk ka nen të veçantë (praktikë).
- **Pluginu:** po. Te kapiteli vë stafa çdo 15 cm, me përmasë që rritet me lartësinë (rreth me mbivendosje te kapiteli konik).

---

## 3. Rregullat e përbashkëta

### 3.1 Grepat dhe kthesat

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Ankorimi i stafës | kthesa, grepa ose shufra tërthore të salduara; një shufër brenda çdo grepi/kthese | EC2 8.5(1) | ✓ |
| Grep (a) | krah i drejtë **5Ø, por ≥ 50 mm** | EC2 8.5(2), Fig. 8.5 a) | ✓ vlera; çiftimi me grepin ≥ 135°: ◦ |
| Kthesë 90° (b) | krah i drejtë **10Ø, por ≥ 70 mm** | EC2 Fig. 8.5 b) | ✓ vlera; çiftimi me 90°: ◦ |
| Dy shufra tërthore të salduara (c) | përmasat e figurës (pa verifikuar) | EC2 Fig. 8.5 c) | ◦ |
| Një shufër tërthore e salduar (d) | shufra tërthore ≥ 1,4Ø; largësitë ≥ 20 mm dhe ≤ 50 mm | EC2 Fig. 8.5 d) | ✓ vlerat; cila përmasë cila: ◦ |
| Shtresa për c) dhe d) | ≥ max(3Ø; 50 mm) | EC2 Fig. 8.5, shënim | ✓ |
| Kthesë apo grep | kthesë: 90° ≤ α < 150°; grep: α ≥ 150° | EC2 Fig. 8.1 | ✓ |
| **Stafat sizmike** | **grep 135° me krah 10dbw** (Ø8 → 80 mm, Ø10 → 100 mm) | **EC8 5.6.1(2)P** | ✓ |
| Lidhëse një-këmbëshe | EN 1998-1: pa rregull të veçantë; EN 1998-2: 135° + 135°/90°, pa 90° kur ηk > 0,30 | EN 1998-2 §6.2.1 | ✓ (neni: pa verifikuar) |

### 3.2 Mandrina (diametri i përkuljes)

| Rasti | Diametri minimal i mandrinës | Neni | Burimi |
|---|---|---|---|
| Ø ≤ 16 mm (shumica e stafave) | **4Ø** (Ø8 → 32 mm, Ø10 → 40 mm) | EC2 8.3, Tab. 8.1N a) | ✓ |
| Ø > 16 mm | **7Ø** | EC2 Tab. 8.1N a) | ✓ |
| Armaturë e salduar, e përkulur pas saldimit | 5Ø ose 20Ø, sipas vendit të saldimit | EC2 Tab. 8.1N b) | vlerat nga Aneksi i Qipros; teksti bazë pa verifikuar |
| Kur s'duhet kontrolluar betoni brenda kthesës | ankorimi s'kërkon më shumë se 5Ø pas kthesës, dhe kushtet e 8.3(3) | EC2 8.3(3) | ✓ |
| BS 8666 (oficina) | rrezja 2d për d ≤ 16, 3,5d për d ≥ 20 (= diametër 4d / 7d) | BS 8666 | ✓ |

### 3.3 Diametri i stafës

| Elementi | Vlera | Neni | Burimi |
|---|---|---|---|
| Kolonë (EC2) | ≥ max(6 mm; Ømax/4) | EC2 9.5.3(1) | ✓ |
| Telat e rrjetës si stafa | ≥ 5 mm | EC2 9.5.3(1) | ◦ |
| Kolonë DCM, zonë kritike | ≥ 6 mm | EC8 5.4.3.2.2(10)P | ◦ |
| Kolonë DCH | dbw ≥ 0,4·dbL,max·√(fydL/fydw) | EC8 5.5.3.2.2 | (pa verifikuar: një burim jep 0,35) |
| Tra DCM/DCH, zonë kritike | ≥ 6 mm | EC8 5.4.3.1.2(6)P a) | ✓ |

### 3.4 Hapat maksimalë

| Elementi / zona | Hapi maksimal | Neni | Burimi |
|---|---|---|---|
| Kolonë, jashtë zonës kritike | scl,tmax = min(20Ømin; bmin; 400 mm) | EC2 9.5.3(3) | ✓ |
| Kolonë, pranë traut/soletës (në largësi = përmasa më e madhe) dhe te mbivendosjet kur Ø > 14 | 0,6·scl,tmax; ≥ 3 stafa në gjatësinë e mbivendosjes | EC2 9.5.3(4) | ✓ (3 stafat: ◦) |
| Kolonë DCM, zonë kritike | **min(b0/2; 175; 8dbL)** | EC8 5.4.3.2.2(11)a | ✓ |
| Kolonë DCH, zonë kritike | min(b0/3; 125; 6dbL) | EC8 5.5.3.2.2(12)a | ✓ |
| **Zona e mbivendosjes së shufrave (çdo element)** | **min(h/4; 100 mm)**, h = përmasa më e vogël e seksionit | **EC8 5.6.3(3)P c)** | ✓ |
| Sipërfaqja e stafave në mbivendosjen e kolonës | Ast = s·(dbL/50)·(fyld/fywd) | EC8 5.6.3(4) | ✓ pjesërisht (formula e prerë) |
| Tra, gjatësor | sl,max = 0,75d(1 + cot α) | EC2 9.2.2(6) | ✓ |
| Tra, tërthor (midis këmbëve) | st,max = 0,75d ≤ 600 mm | EC2 9.2.2(8) | ✓ |
| Tra, shufra të përkulura | sb,max = 0,6d(1 + cot α) | EC2 9.2.2(7) | ✓ |
| Tra, përdredhje | ≤ u/8, ≤ 9.2.2(6), ≤ përmasa më e vogël e seksionit | EC2 9.2.3(3) | ✓ (në tekstin 2023; teksti 2004: ◦) |
| Tra DCM, zonë kritike | **min(hw/4; 24dbw; 225; 8dbL)** | EC8 5.4.3.1.2(6)P b) | ✓ |
| Tra DCH, zonë kritike | min(hw/4; 24dbw; 175; 6dbL) | EC8 5.5.3.1.3 | ✓ |
| Nyje DCM, trarë nga 4 anët (≥ ¾ e kolonës) | 2 × hapi i kolonës, ≤ 150 mm | EC8 5.4.3.3(2) | ✓ |
| Element skajor i murit | si kolona DCM/DCH | EC8 5.4.3.4.2 → 5.4.3.2.2(11) | ✓ |
| Shpim, radial / në perimetër | 0,75d / 1,5d (brenda 2d), 2d (jashtë) | EC2 9.4.3(1) | ✓ |
| Mur, lidhëse tërthore | ≥ 4 për m² | EC2 9.6.4(2) | ✓ |

### 3.5 Stafa e parë

- **Trarët:** stafa e parë **≤ 50 mm** nga faqja e mbështetjes (EC8 5.4.3.1.2(6)P c)). ✓ Figura përkatëse: (pa verifikuar; një burim jep "Figure 5.6").
- **Kolonat:** nuk u gjet rregull i EC8 për stafën e parë (pa verifikuar). Praktika është 50 mm nga soleta/themeli, si te trarët. KOLONAT_MODELET.md tani e shënon si praktikë (u hoq citimi "EC8 5.4.3.2.2(11)").

### 3.6 Zonat kritike

| Elementi | lcr | Neni | Burimi |
|---|---|---|---|
| Kolonë DCM | max(hc; lcl/6; 450 mm); kur lcl/hc < 3, e gjithë kolona | EC8 5.4.3.2.2(4), (5) | ✓ |
| Kolonë DCH | max(1,5hc; lcl/6; 600 mm) | EC8 5.5.3.2.2 | ✓ |
| Kolonë DCH, dy katet e poshtme | stafat e zonës kritike zgjaten edhe ½ lcr (gjithsej 1,5·lcr) | EC8 5.5.3.2.2 | ✓ (burim dytësor) |
| Tra DCM | hw | EC8 5.4.3.1.2(1)P | ✓ |
| Tra DCH | 1,5hw | EC8 5.5.3.1.3(1)P | ✓ |
| Tra që mban element vertikal të ndërprerë | 2hw nga çdo anë | EC8 5.4.3.1.2(2) | ◦ |
| Mur | hcr = max(lw; hw/6), me kufij sipas lw dhe hs | EC8 5.4.3.4.2(1) | ◦ |
| Nyje | e gjithë lartësia e nyjes | EC8 5.4.3.3, 5.5.3.3 | ✓ |

### 3.7 Ngujimi (EC8 5.4.3.2.2(8))

- Kushti: **α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0,035**. ✓
- ωwd = (vëllimi i stafave ngujuese / vëllimi i bërthamës)·fyd/fcd. ✓
- ωwd minimal te baza e kolonës: **0,08 (DCM)**; **0,12 (DCH)** te baza, 0,08 në zonat e tjera kritike (DCH). ✓
- Elementet skajore të mureve: 0,08 (DCM), 0,12 (DCH). ✓

| Lloji i stafës | αn | αs | Burimi |
|---|---|---|---|
| Drejtkëndëshe (nr. 1–5, 9–11) | 1 − Σbi² / (6·b0·h0) | (1 − s/2b0)(1 − s/2h0) | ✓ |
| Rreth i mbyllur (nr. 6, 7) | 1 | (1 − s/2D0)² | ✓ |
| Spirale (nr. 8) | 1 | (1 − s/2D0) | ✓ |

- bi = largësitë midis shufrave të njëpasnjëshme të **kapura** nga stafat ose lidhëset. Sa më shumë shufra të kapura, aq më i madh αn.
- Lidhëset një-këmbëshe (nr. 4) dhe lidhëset e mbyllura (nr. 5) i kapin shufrat njëlloj për αn. Lidhësja e mbyllur ka dy këmbë, prandaj jep ωwd më të madh.
- Për poligon, ovale dhe L/T/+ EC8 nuk jep formulë. Praktika i trajton si drejtkëndësha (për krah) ose si rreth.

### 3.8 Cilat shufra janë "të mbajtura" (restrained / engaged)

- **EC2 9.5.3(6):** çdo shufër në qoshe mbahet nga stafa. Asnjë shufër në zonën e shtypur më larg se **150 mm** nga një shufër e mbajtur. ✓
- **EC8 5.4.3.2.2(11)b:** shufrat e kapura nga stafa ose lidhëse janë ≤ **200 mm** larg njëra-tjetrës (DCM); ≤ 150 mm (DCH, ◦). ✓
- Një shufër është e mbajtur kur është (praktikë):
  - në qoshe të stafës me kënd të brendshëm ≤ 135° (ACI 25.7.2.3; EC2 nuk e jep këndin);
  - e kapur nga grepi 135° i një lidhëseje;
  - përgjatë rrethit ose spirales;
  - në kryqëzimin e dy stafave të mbyllura (qoshja rihyrëse e L/T; praktikë e pluginit).

### 3.9 Mbivendosja e stafave dhe e shufrave

- **Stafa me mbivendosje në krah:** lejohet nga EC2 9.2.2(3) vetëm pa përdredhje. ✓ EC8 kërkon grepa 135° në zonat kritike.
- **Rrathët:** EC2/EC8 nuk japin gjatësi mbivendosjeje (pa verifikuar). Praktika: ≥ 25Øst dhe ≥ 150 mm + grepa 135°. Mbivendosjet e rrathëve të njëpasnjëshëm alternohen.
- **Spiralet:** EC2/EC8 pa rregull (pa verifikuar). Praktika (ACI 25.7.3): 1,5 dredha shtesë në skaje; vazhdim me mbivendosje, saldim ose bashkues.
- **Shufrat gjatësore:** EC8 5.6.3(1)P ndalon mbivendosjen me saldim në zonat kritike ✓. EC8 5.6.3(2)P lejon bashkuesit mekanikë në kolona dhe mure, kur janë të testuar ✓.
- **Stafat në zonën e mbivendosjes së shufrave:** EC8 5.6.3(3)P: ✓
  - a) kur shufrat e mbivendosura janë në një rrafsh paralel me stafat, merret ΣAsL e të gjitha shufrave të mbivendosura;
  - b) kur janë në rrafsh pingul me stafat, merret AsL i shufrës më të madhe;
  - c) **s ≤ min(h/4; 100 mm)**.

### 3.10 Çeliku i stafave

- EC8 5.4.1.1(2)P: në zonat kritike vetëm shufra me brinjë, **përveç stafave të mbyllura dhe lidhëseve**, që mund të jenë të lëmuara. ✓
- EC8 5.4.1.1(3)P: klasë B ose C (EC2 Tab. C.1). ✓
- EC8 5.4.1.1(4)P: rrjetat e salduara lejohen, kur janë me brinjë dhe klasë B ose C. ✓
- Praktika në Shqipëri: B500C për gjithçka.

### 3.11 Gjenerata e dytë (vetëm ç'u gjet)

- **EN 1992-1-1:2023** është botuar. Sipas kopjeve jozyrtare (pa verifikuar në tekstin zyrtar):
  - ankorimi i stafave zhvendoset te **12.3.2, Fig. 12.2**: kthesa, grepa, **koka** (headed bars) ose shufra tërthore të salduara;
  - kthesat dhe grepat te 11.4.4, laqet te 11.4.6;
  - stafat e përdredhjes: të mbyllura, me mbivendosje ose grepa, këndi brenda **±10°** nga 90°; hapi ≤ u/8 dhe ≤ min(b; h).
- **prEN 1998-1-2** (EC8 i ri për betonin): klasat bëhen DC1/DC2/DC3 në vend të DCL/DCM/DCH ✓. Rregullat e reja për stafat nuk u verifikuan.

---

## 4. Çfarë i mungon pluginit

Pluginu sot gjeneron stafa **vetëm për kolonat**. Trarët dhe muret vetëm kontrollohen.

**Rregulla që mungojnë te kolonat**
1. ~~Hapi në zonën e mbivendosjes së shufrave (EC8 5.6.3(3)P c)~~ — **u shtua (dhjetor 2026):** zona e mbivendosjes mbi soletë merr stafat e veta me s ≤ min(h/4; 100 mm), në gjithë gjatësinë deri ku mbarojnë shufrat e katit poshtë; kontrolli ka rreshtin "Hapi i stafave në mbivendosje".
2. ~~Kontrolli i Ast në zonën e mbivendosjes (EC8 5.6.3(4))~~ — **u shtua:** s ≤ 50·Ast/dbL në gjenerim dhe rreshti "Stafa në mbivendosje: Ast ≥ s·Ø/50" në kontroll.
3. ~~Kushti i plotë i ngujimit α·ωwd~~ — **u shtua:** NEd lexohet nga MIDAS; kontrollohen νd dhe α·ωwd (αn, αs sipas formës), dhe gjenerimi e plotëson.
4. ~~DCH: dbw ≥ 0,4·dbL,max; 1,5·lcr në dy katet e poshtme~~ — **u shtua.**
5. ~~Spiralja (nr. 8)~~ — **u shtua.**
6. ~~Ndërrimi i qoshes së grepave nga stafa në stafë~~ — **u shtua** (shënimi "grepat alternohen në qoshe").

**Nyjet**
7. ~~Lehtësimi i EC8 5.4.3.3(2)~~ — **u shtua** (gjenerim dhe kontroll).
8. ~~Kontrolli Ash i nyjeve DCH (5.5.3.3)~~ — **u shtua**, bashkë me prerjen e nyjes Vjhd. Mbetet: stafat që rrethojnë skajet e kthyera të shufrave te nyjet e jashtme.

**Trarët** (sot vetëm kontrolli i hapit në lcr dhe në mes)
9. Gjenerimi i stafave të trarëve: stafë e mbyllur (nr. 1), U + kapak (nr. 12), stafë e mbyllur për përdredhje.
10. Kontrolli i stafës së parë ≤ 50 mm (EC8 5.4.3.1.2(6)P c).
11. Kontrolli i hapit tërthor të këmbëve st,max = 0,75d ≤ 600 mm, i ρw,min dhe i β3 = 0,5.
12. Kontrolli i formës së stafës: U e hapur (nr. 13) ose stafë me mbivendosje (nr. 14) nuk lejohen në lcr dhe te përdredhja.

**Muret**
13. Elementet skajore (nr. 19): lc, bw, ωwd, stafa dhe lidhëse të mbyllura.
14. Lidhëset S / karficat (nr. 20): ≥ 4 për m²; stafat e kolonës kur ρv > 2% (EC2 9.6.4).
15. Trarët lidhës me diagonale (nr. 21).

**Soletat dhe themelet**
16. Armatura kundër shpimit (nr. 22).

**Me qëllim nuk bëhen** (te biblioteka janë te grupi "Vetëm për njohje", me arsyen)
- lidhëse e mbyllur rreth dy shufrave (nr. 5), lidhëse me grep 90° dhe "S" (nr. 20): në vend të tyre stafa C me 135° në të dy skajet;
- U e hapur, stafë me mbivendosje pa grepa, rrathë dhe kafaze të salduara.

**Të vogla**
- Kodet e formës (BS 8666: 51 stafë, 75 rreth, 77 spirale) nuk dalin në tabelën e hekurit. Mund të shtohen si kolonë opsionale.
- Mbivendosja e rrethit max(150; 25Øst) është praktikë, jo vlerë e Eurokodit. Mund të mbetet, por shënimi në fletë duhet ta thotë "praktikë".

---

## 5. Burimet

Asnjë nga këto faqe nuk u hap direkt: rrjeti i makinës nuk i lejon. Përmbajtja u lexua nga pjesët që jep motori i kërkimit.

**Teksti i standardeve (kopje)**
- [EN 1992-1-1:2004 (phd.eng.br)](https://www.phd.eng.br/wp-content/uploads/2015/12/en.1992.1.1.2004.pdf)
- [BS EN 1992-1-1:2004 (regbar.com)](https://regbar.com/wp-content/uploads/2019/09/BS-EN-1992-1-1-2004-Eurocode-2-Part-1.1.pdf)
- [EN 1992-1-1:2023 (iTeh, katalogu)](https://standards.iteh.ai/catalog/standards/cen/22675aa4-413a-411c-95fc-d709513845de/en-1992-1-1-2023)
- [BS EN 1992-1-1:2023 (Scribd)](https://www.scribd.com/document/709421799/Eurocode-2-Design-of-Concrete-Structures-BS-en-1992-1-1-2023)
- [BS EN 1992-1-1:2023 (Scribd, kopje tjetër)](https://www.scribd.com/document/762392014/BS-EN-1992-1-1-2023)
- [EN 1998-1:2004 (phd.eng.br)](https://www.phd.eng.br/wp-content/uploads/2015/02/en.1998.1.2004.pdf)
- [BS EN 1998-1:2004 (confinedmasonry.org)](https://www.confinedmasonry.org/wp-content/uploads/2009/09/Eurocode-8-1-Earthquakes-general.pdf)
- [EN 1998-1:2004 (vdoc.pub)](https://vdoc.pub/documents/en-1998-1-2004-eurocode-8-design-of-structures-for-earthquake-resistance-part-1-general-rules-seismic-actions-and-rules-for-buildings-bs-en-1998-1-2004-29cij48nf2dg)
- [EN 1998-1 (ULB)](https://structuraldynamics.ulb.be/DOS/Eurocode8.pdf)
- [EN 1998-2:2005 (phd.eng.br)](https://www.phd.eng.br/wp-content/uploads/2014/12/en.1998.2.2005.pdf)
- [EN 1998-2 (is-argebau.de)](https://www.is-argebau.de/Dokumente/42310426.pdf)
- [Aneksi Kombëtar i Qipros për EC2 (Tab. 8.1)](https://www.cys.org.cy/wp-content/uploads/2024/08/Cyprus_National_Annex_EN_1992-1-1.pdf)
- [Aneksi Kombëtar i Britanisë për EC2](https://ia801508.us.archive.org/29/items/bs.na.en.1992.1.1.2004/bs.na.en.1992.1.1.2004.html)

**EC2: udhëzues dhe shënime**
- [The Concrete Centre – Concise Eurocode 2 for Bridges (Fig. 14.2, ankorimi i stafave)](https://www.concretecentre.com/TCC/media/TCCMediaLibrary/Events/Online%20course/CCIP_EC2_Bridges.pdf)
- [JRC – Arrieta, EC2 Detailing](https://eurocodes.jrc.ec.europa.eu/sites/default/files/2022-06/05_EC2WS_Arrieta_Detailing.pdf)
- [Chalmers – Guidelines and rules for detailing of reinforcement](https://publications.lib.chalmers.se/records/fulltext/188834/188834.pdf)
- [How to design concrete structures using Eurocode 2](https://icci.vn/storage/documents/November2023/How%20to%20design%20concrete%20structures%20using%20Eurocode%202.pdf)
- [calculocivil – EC2 armatura minimale e prerjes (β3, Fig. 9.5)](https://calculocivil.com/eu/ec2/tran_reinforcement/base)
- [usingeurocodes – 9.2.2(6)](https://usingeurocodes.com/en/eurocode-2-1-1/Clause/NDP/922_6)
- [Graitec – Transversal reinforcement (EC2 9.5.3)](https://graitec.com/Help/Advance_Design_RC_Column/En/Transversal_reinforcement_calculation.htm)
- [Structville – Detailing of columns to Eurocode 2](https://structville.com/2020/04/detailing-of-columns-to-eurocode-2.html)
- [Engipedia – Punching shear Eurocode](https://www.engipedia.com/webapps/articles/punching-shear-proof-eurocode/)
- [HKIE – Commentary notes on RC detailing](https://hkie.org.hk/hkietransactions/upload/2019-01-22/Some_explanatory_commentary_notes_on_reinforced_concrete_detailing.pdf)

**EC8: udhëzues dhe shënime**
- [Fardis – Chapter 5, seismic design of RC buildings to EC8 (Patras)](https://eclass.upatras.gr/modules/document/file.php/CIV1516/Chapter%205_seismic%20design%20of%20rc%20buildings%20to%20ec8%20Notes%20MNFardis.pdf)
- [Fardis – EC8, JRC Lisbon](https://eurocodes.jrc.ec.europa.eu/sites/default/files/2022-06/S4_EC8-Lisbon_M%20FARDIS.pdf)
- [Uniwa – rregullat e dimensionimit EC8](https://eclass.uniwa.gr/modules/document/file.php/PEY118/Kanones%20diastasiologisis%20EC8%20POLY%20KALO.pdf)
- [Pisa – Seismic design of new RC structures (2015)](https://www2.ing.unipi.it/geotecnica/05_Eventi/Seismic%20Design%20EC8.pdf)
- [Euroguide – EC8 5.6.1(2)P](https://www.euroguide.org/earthquake-resistance-eurocode-9/coupling-elements-of-coupled-walls.html)
- [eurocode.us – Detailing for local ductility (trarët)](https://www.eurocode.us/earthquake-resistance-eurocode-9/detailing-for-local-ductility.html)
- [17WCEE – hapi i stafave të trarëve](https://wcee.nicee.org/wcee/article/17WCEE/3a-0004.pdf)
- [IITK – Beam-column joints (EC8 5.4.3.3)](https://www.iitk.ac.in/nicee/RP/2006_SEM_BeamColumnJoints.pdf)
- [SeismoBuild – Joints horizontal hoops area](https://help.seismosoft.com/seismobuild/2026/en/codes/eurocodes/capacity_models_for_assessment_and_checks/joints_horizontal_hoops_area.htm)
- [2CroCEE – rregullat e mureve sipas EC8](https://crocee.grad.hr/event/2/contributions/312/attachments/216/320/2CroCEE_29.pdf)
- [Leaflet for Med Countries – DCH, dy katet e poshtme](https://www.is-argebau.de/Dokumente/42310386.pdf)
- [Scribd – EC8 5.4.1.1 (çeliku në zonat kritike)](https://www.scribd.com/document/438248425/Clause-for-Seismic-Design)
- [Krahasim EC8 gjenerata 1 dhe 2 – korniza](https://www.researchgate.net/publication/378970338_Comparative_analysis_of_the_impact_of_design_and_detailing_provisions_for_RC_moment_resisting_frames_under_the_first-and_second-generation_of_Eurocode_8)
- [Krahasim EC8 gjenerata 1 dhe 2 – mure](https://www.researchgate.net/publication/381826811_RC_wall_building_structures_Comparison_of_first_and_second_generation_Eurocode_8_seismic_design_and_detailing_strategies)

**ACI dhe praktika (për krahasim)**
- [NEHRP Seismic Design Technical Brief No. 1](https://www.atcouncil.org/pdfs/nistgcr8-917-1.pdf)
- [ideCAD – hooks, seismic hooks, crossties sipas ACI 318-19](https://idecad.atlassian.net/wiki/spaces/IKP/pages/1547732384)
- [Open exam prep – kolona, stafa, spirale (ACI 318)](https://open-exam-prep.com/study-guides/icc-reinforced-concrete-inspector/framing-seismic/columns-compression-detailing)
- [Building Performance NZ – Anchor your spiral](https://www.building.govt.nz/building-code-compliance/b-stability/b1-structure/practice-advisory-8)

**Kodet e formës (BS 8666)**
- [Heaton – BS 8666 shape codes](https://heatonmanufacturing.co.uk/rebar-shape-codes-uk-bs-8666-2005/)
- [RebarCalcPro – Shape code 51](https://rebarcalcpro.com/blog/posts/bs8666-shape-code-51-stirrup-guide.html)
- [BIRFA – Shape codes BS 8666:2005](https://birfa.org.uk/downloads/Shape%20codes.pdf)
- [Steel Reinforcement Suppliers – shape codes](https://www.steelreinforcementsuppliers.co.uk/reinforcement-shape-codes/)

**Pluginu**
- `src/Vk.Core/Rules/SectionDesign.cs`, `ColumnDesign.cs`, `ColumnDetailer.cs`, `Urim.cs`, `Eurocode.cs`, `src/Vk.Core/Checks/Checker.cs`
- `docs/KOLONAT_MODELET.md`
