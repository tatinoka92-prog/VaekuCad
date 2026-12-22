# Analiza e referencës: Union Bank HQ (KLAS Engineering), fletët 1–57

Projekti konstruktiv i dhënë si referencë stili për pluginin, Pjesa 1 nga 4.
PDF-ja nuk ka tekst të zgjedhshëm, prandaj gjithçka më poshtë është lexuar
nga vizatimet. Pamjet e zmadhuara janë te `docs/referenca_ub/` vetëm në kopjen lokale (nuk publikohen, sepse janë nga projekti i dikujt tjetër).

## 1. Përmbajtja dhe formatet

| Faqet | Fletët | Përmbajtja | Formati |
|---|---|---|---|
| 1 | — | Kopertina: objekti, firma, inxhinieri, data | A2 H |
| 2–11 | K-TH-01…10 | Themeli: plani, gropa e ashensorit, armimi i radierit për shtresë dhe drejtim, shtesat | A1 H |
| 12–30 | K-KP-01…19 | Plani i kolonave për çdo nivel (1:100) | A1 H, A2 H |
| 31 | K-K-01 | Kolonat e bodrumit KP-1, KP-2, KP-D/6 (3 kolona në një fletë) | A2 H |
| 32–35 | K-K-02…05 | Muret e bodrumit, rampa, muret e Vault, kafazi (pamje 1:50) | A2 H |
| 36 | K-K-06 | Vetëm tabela: ELEMENTI për çdo mur/kolonë + përmbledhja e elementeve | A2 H |
| 37 | — | Pamja e plotë e bërthamës (të gjitha katet) | A0 V |
| 38–52 | K-K-08…22 | Kafazi: prerja horizontale 1:25 për çdo grup katesh | A1 H |
| 53–57 | K-K-23…27 | Kolonat e kullës (19 nivele) | A0 V |

Fletët e kolonave të kullës janë A0 vertikal, sepse lartësia (~77 m) në 1:75 kërkon ~1 m.

## 2. Fleta e kolonës: faqosja

**Kolona të ulëta (K-K-01, A2 horizontal):** deri në 3 kolona krah për krah. Për secilën:
- titulli `KOLLONA KP - 1`, i trashë dhe i nënvizuar, me `SH. 1:75` poshtë;
- pamja 1:75 lart;
- prerjet 1:25 poshtë, me skicat e stafave në të djathtë të prerjes.

**Kolona të larta (K-K-23/24, A0 vertikal):** dy grupe kolonash krah për krah.
- Çdo grup ka pamjen në të gjithë lartësinë dhe në të djathtë të saj korsitë e shufrave.
- Pranë pamjes janë tabela ELEMENTI (lart) dhe prerjet `PRERJA 7-7 … 1-1`. Prerjet radhiten nga lart poshtë si katet ku priten (1-1 poshtë, pranë nivelit 0).
- **Kolonat identike grupohen në një fletë.** Titulli i liston të gjitha: `KOLLONA K-A/3, K-A/4, K-A/5, K-B/6`. Në tabelë shënohet `Nr i elementeve (cope) = 4` dhe `Pesha Total`.

**Shënimet teknike** janë në krye të shiritit të titullit, jo në zonën e vizatimit.

## 3. Pamja 1:75

- **Nivelet:** majtas, rreth i zgjatur (stadium) me indeksin e nivelit (`0`, `-1`, `18`…).
  - Kuota (`+5.56`) shkruhet mbi një vijë të shkurtër me trekëndësh gjysmë të mbushur.
  - Vija e nivelit është e ndërprerë (dashed) dhe kalon nëpër pamje, zinxhirët dhe korsitë.
- **Zinxhirët e kuotave majtas:**
  - i jashtëm: lartësia e katit (`450`);
  - i brendshëm: soleta/trau (`60`) + lartësia e lirë (`390`).
  - Të gjitha në cm.
- **Trupi i kolonës:** gri shumë i hapur, me aksin si vijë pikë-vijë.
  - Soletat dalin anash me vijë ndërprerjeje (zigzag).
  - Themeli dhe trarët transferues: blloqe gri.
- **Pozicioni ndaj aksit:** te çdo kat, kuota aks–faqe (`45 | 45`, `90 | 64.5`, `45 | 109.5`) për të treguar ekscentricitetin.
- **Shenjat e prerjeve:** numri + shigjeta poshtë (`1 ↓`), në të dy anët e kolonës, në çdo kat që pritet.
- **Stafat (djathtas kolonës):**
  - Një zinxhir kuotash me gjatësinë e zonës; vlera e katit është me shkronja të trasha (`450`).
  - Pranë tij, një etiketë vertikale për çdo pozicion stafe: `(10) 45Ø12/10`, `(11) 45Ø12/10`, `(12) 90Ø12/10`.
  - Etiketa jep **numrin e stafave në zonë**, Ø dhe hapin; numri i pozicionit është në një kuti të rrumbullakosur poshtë tekstit.
  - **Zonat:** brenda trashësisë së soletës/trarit ka hap të rrallë (`3Ø10/30`). Në lartësinë e lirë hapi është **i njëjtë në gjithë katin** (`Ø10/10`, `Ø12/8`), pa zona kritike të veçanta.
- **Shufrat gjatësore (korsitë):**
  - Shufra të drejta me gjatësi standarde (`L=300/400/600`), të kuqe të errëta.
  - Janë në **dy grupe "Te alternuara"** me mbivendosje të zhvendosura (jo të gjitha në të njëjtën kuotë).
  - Pranë çdo korsie ka një zinxhir: mbivendosja (`112`, `122`), largësitë nga niveli (`18`, `47`, `119`, `147`) dhe gjatësia (`400`, `600`).
  - Etiketa vertikale: `(3) 8Ø32 L=600`.
  - Shufrat e para kanë këmbë në themel (`40`, `60`, `80`, shënuar poshtë).
  - Shufrat e fundit mbyllen në soletë me krah (forma L te tabela).

## 4. Prerjet 1:25 (1:33 për seksione të mëdha)

- Titulli `PRERJA 1 - 1`, i trashë dhe i nënvizuar, me `SH. 1:25` poshtë.
- Betoni mbushet me gri shumë të hapur (RGB 240,238,235) dhe ka kontur të zi.
- **Shufrat gjatësore në prerje janë pika të zeza**; vetëm stafat janë të kuqe (RGB 133,0,0).
- **Etiketat e shufrave:** krehër (vijë me dhëmbë drejt çdo shufre) mbi dhe nën prerje.
  - Shembuj: `(3) 11Ø25/10`, `(3) 5Ø25`, ose për grupe `2Ø25` me numrat `35, 31, 32…` vertikalisht.
  - Kolonat rrethore: `(4) 8Ø25`, `(5) 8Ø25`, `Te alternuara`.
- **Etiketat e stafave:** `StØ10/10 (5)`. Udhëzuesi është një vijë që kalon nëpër stafat e grupit, me shigjeta te secila.
- **Grepat 135°:** dy vija të shkurtra paralele diagonale në qoshe, të vizatuara te çdo stafë.
- Kuotat poshtë prerjes: zinxhiri i pjesëve (`25 | 100 | 25`) + gjithsej (`150`). Majtas: lartësia (`50`).

## 5. Llojet e stafave (katalogu)

Të gjitha vizatohen pranë prerjes, të kuqe, me kënde të rrumbullakosura.
- Brinjët kuotohen në cm; grepi ka gjatësinë në cm (`10` për Ø10, `12` për Ø12, pra **10Ø**).
- Poshtë skicës: `(5) StØ10 L=382`.

| Lloji | Ku përdoret | Shënimi në skicë |
|---|---|---|
| Drejtkëndëshe e mbyllur, grep 135° në një qoshe | kolona drejtkëndëshe, elementet skajore të mureve | brinjët `92 × 27`, grepi `10` |
| Stadium (ovale) e mbyllur | kolona me skaje gjysmërrethore | `100`, `R21`, skajet `69`, dy grepa `10` |
| Stafë e vogël e mbyllur rreth 2 shufrave | stafat e brendshme, të shpërndara përgjatë brinjës së gjatë | `24 × 42` |
| Rreth (hoop) me mbivendosje | kolona rrethore | `Ø82`, mbivendosja `30`, grepat `12` |
| Katror i brendshëm në kolonë rrethore | kolona rrethore | `59 × 59` |
| Lidhëse e drejtë me grep 135° + 90° | kolona rrethore/mure (një krah) | `12 / 82 / 12` |
| Lidhëse "C" | trupi i mureve, çdo 2 shufra (skema "Shperndarja e stafave C") | `10 / 27 / 10`, `StØ10 L=47` |
| Stafë me gjatësi të ndryshueshme | kolona të pjerrëta/transferuese | `Lmes=480`, diapazoni `13 - 148` |

Te muret (K-K-08) elementet skajore kanë stafa të mbyllura që mbivendosen me radhë (seri drejtkëndëshash, secili rreth ~4 shufrave), plus stafa të vogla të mbyllura.
- Shufrat horizontale të trupit (`(46) Ø12 L=700`) vizatohen poshtë prerjes si shufra më vete.
- Shufrat vertikale vizatohen anash, me shënimin `*Te alternuara`.

## 6. Tabelat

**ELEMENTI | Kollona K - D/2** (një për çdo grup elementesh)
- Kolonat: `Nr | Forma | Ø | L (cm) | Sasia | L (m) | P (kg)`.
- Forma është skicë e shkallëzuar me gjatësitë mbi vijë dhe krahët me tekst vertikal. Rreshtat janë më të lartë për stafat.
- Rreshtat e fundit: `Pesha / element (kg)`, `Nr i elementeve (cope)`, `Pesha Total (kg)`.

**TABELE PERMBLEDHESE E SHUFRAVE** (poshtë tabelës së elementit)
- Kolonat: `Diametri | P. Spec (kg/ml) | Gjatesia (ml) | Pesha (kg)`.
- Radha nga Ø më i madh te më i vogli.
- Pesha specifike me 3 shifra (`3.851`, `2.983`, `0.887`).

**TABELE PERMBLEDHESE E ELEMENTEVE** (fleta K-K-06)
- Kolonat: `Emertimi i Elementit | Sasia (cope) | Pesha Elem. (kg) | …`.
- Rreshti i fundit: `Pesha Total (kg)`.

Kokat dhe titujt e tabelave kanë mbushje gri të hapur.

## 7. Plani i kolonave K-KP (1:100)

- Titulli: `PLANI I KOLLONAVE NE NIVELIN 2` + `SH. 1:100`.
- **Emërtimi sipas akseve:** `K - F/2`, `K - D/6`, `K - A/3`.
  - Bodrumi: `KP - 1`, `KP - 2`, `KP - D/6`.
  - Muret: `M - 4`, `MP - B`; kafazi: `KAFAZI`.
  - Emri shkruhet në një kuti të rrumbullakosur pranë kolonës.
- Elementet e prera mbushen me portokalli (RGB 226,154,105), soleta me bezhë (243,237,226), brezi skajor me gri (220,217,208).
- Akset kanë rrathë stadium në të dy skajet.
- Kuotat:
  - dy zinxhirë lart dhe poshtë (akset `650` dhe gjithsej `3653.5`), si dhe anash;
  - për çdo kolonë: `45 | 45` aks–faqe dhe largësia nga aksi tjetër;
  - rrezet e konturit (`R 397`);
  - dimensionet e kafazit (mure, hapje).

## 8. Shiriti i titullit dhe shënimet

Nga lart poshtë: **SHENIME TEKNIKE**, OBJEKTI, POROSITESI, EMERTIMI I FLETES, NR. I FLETES (shumë i madh: `K - K - 01`), KONSTRUKSIONI (firma + "VULA, FIRMA"), FAZA, SHKALLA | FORMATI, PERPUNOI | REVIZION, DATE.

SHENIME TEKNIKE (lista me pika):
- dimensionet në cm dhe kuotat në m;
- betoni sipas elementit (pllaka, mure, soleta, kolona; C32/40, C45/55, C50/60);
- çeliku B500C;
- shtresat nën themel;
- shtresat mbrojtëse sipas elementit (pllaka 5, muret e podrumit 4, kolonat 4, trarët 3.5, soletat 2.5–5 cm…).

## 9. Grafika

| Elementi | Vlera |
|---|---|
| Hekuri dhe stafat | e kuqe e errët RGB 133,0,0 |
| Shufrat në prerje | pika të zeza |
| Betoni në prerje/pamje | RGB 240,238,235 |
| Elementet e prera në plan | RGB 226,154,105 |
| Kutitë e pozicioneve, niveleve, akseve | stadium (drejtkëndësh me skaje të rrumbullakosura) |
| Titujt | të trashë, të nënvizuar, shkalla poshtë me tekst të vogël |
| Vijat e niveleve | të ndërprera, në të gjithë gjerësinë e pamjes |

## 10. Krahasimi me rregullat e Urimit (RUBINI) dhe çfarë mund të marrë pluginu

| Tema | Union Bank (KLAS) | Rregullat e Urimit sot | Propozim |
|---|---|---|---|
| Mbivendosja e kolonave | shufra të drejta me gjatësi standarde, dy grupe të alternuara, mbivendosje të zhvendosura | për kat, me kthesë 1:6 dhe 50Ø | **vendim i yti** |
| Stafat me një krah | përdoren (lidhëse të drejta, lidhëse "C") | vetëm të mbyllura | **vendim i yti** |
| Zonat e stafave | hap i njëtrajtshëm në lartësinë e lirë + hap i rrallë në soletë | lcr poshtë/lart (EC8) | **vendim i yti** |
| Emërtimi | sipas akseve (K-F/2) | K1, K2 sipas grupeve | **vendim i yti** |
| Shufrat në prerje | pika të zeza | të kuqe | merret (vetëm pamja) |
| Etiketat | krehër + kuti stadium, `nØd/s` me numër | rreth me numër | merret |
| Skicat e stafave | me kuotat e brinjëve, grepat `10Ø`, `R`, `L=` | të thjeshta | merret |
| Tabelat | ELEMENTI + PERMBLEDHESE E SHUFRAVE + E ELEMENTEVE | TABELA E HEKURIT + përmbledhje | merret |
| Shënimet | në shiritin e titullit | në zonën e vizatimit | merret |
| Pozicioni ndaj aksit | kuota aks–faqe në pamje dhe në plan | vetëm te K-KP | merret |
