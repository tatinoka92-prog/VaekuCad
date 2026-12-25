# Moduli "Modeli": vizatimi i strukturës te Vaeku Studio

Kërkesat e Urimit dhe gjendja e tyre. Vizatimi është fizik (kolona, trarë, mure, soleta…); lidhjet analitike dalin vetë.

| # | Kërkesa | Gjendja |
|---|---|---|
| 1 | Katet: sa janë, lartësitë, emrat; kat i ri sipër, poshtë, ndërmjet; fshirja | gati: butoni **Katet…** te Plani i strukturave |
| 2 | Kullat: disa objekte mbi nëntokë të përbashkët; emër për secilën; kulla tip ose 2–3 variante; plani paraqet kullën | në punë (`Level.Tower`) |
| 3 | Trau me një vijë nga kolona e parë te e fundit: kolonat dhe muret e ndajnë vetë në pjesë | – |
| 4 | Vija e vendosjes: mesi, faqja e jashtme ose e brendshme (mure dhe elemente të tjera) | – |
| 5 | Trau dhe kolona me 5 pika vendosjeje (qendra dhe 4 qoshet) | – |
| 6 | Kopjimi në kate merr lartësinë e katit ku shkon | – |
| 7 | Lartësia e murit ose e kolonës: shtohet ose zbritet, lart dhe poshtë | – |
| 8 | Muri që takon kolonë nuk krijon koloncinë; qoshja, L, T, + dhe çdo thyerje këndi po | – |
| 9 | Kafazi formohet nga muret; hapjet e mureve edhe në plan (lëvizen; dritare me përmasat dhe lartësinë nga dyshemeja) | – |
| 10 | Soleta: konsol, polilinjë me hark në kënd, pikë e re në mes, vija bëhet hark me rreze | – |
| 11 | Shkalla: këndi ndryshon; sheshpushimi me kënd, i thyer ose me hark | – |
| 12 | Muret e bazamentit me ikonë më vete | – |
| 13 | Matja: largësi, sipërfaqe | – |
| 14 | Vijat: vijë, polilinjë, spline, katror, rreth | – |
| 15 | Filtri i zgjedhjes sipas elementit, përmasave etj. | – |
| 16 | Lidhja analitike: kolona në mes; muri ose trau i vizatuar te cepi i kolonës lidhet vetë në vendin e duhur | – |
| 17 | Gërmimi dhe mbrojtja e gropës: pilota të kafshuara (1 me armim, 1 pa) dhe metodat e tjera | – |
| 18 | Etiketat, shkrimet dhe kuotat lëvizin, rrotullohen, rreshtohen | gati (`PLANET_SOLETAT.md`) |

## 1. Katet

Plani i strukturave → **Katet…** (sipër listës së kateve). Dritarja ka tabelën majtas dhe prerjen e objektit djathtas; asgjë nuk ndryshon
te modeli para **Zbato**, dhe pastaj kthehet me një Ctrl+Z.

- **Mbi përdhesë** dhe **Nëntoka**: − / + ose numri. Katet e reja hyjnë para tarracës dhe kafazit, me lartësinë te "Lartësia e katit të ri".
- **Tabela**: emri, lartësia (cm) dhe kuota (m) e çdo kati. Lartësia lëviz katet sipër (nën tokë ato poshtë); kuota lëviz vetëm atë kat.
- **+ Kat sipër / + Kat poshtë** te kati i zgjedhur (me strukturën e tij), **+ Kat bosh** (vizatohet nga fillimi), **Fshi katin**.
- **Emërto me radhë**: KATI -1 ose NËNTOKA -1, PERDHE, KATI 1, KATI 2 …; tarraca e mban emrin. Kur emrat janë me radhë, rinumërohen vetë
  sa herë shtohet ose fshihet një kat; emrat e tjerë (MEZANIN, KATI I NDËRMJETËM) nuk preken.
- Nën prerje dalin pasojat: elementet e reja, ngjitja e shkallareve, hapjet që nuk nxënë, forcat e MIDAS-it që duhen bërë përsëri.
- Hekuri me dorë dhe shënimet e planit e ndjekin katin kur ndërron emrin.
- Claude: `edit_plan` me `levels {above, below, h}`, `level_add`, `level_delete`, `level_set {name, h, elev, rename}`, `level_names`.

Si punon (`Edit/Plan/LevelTable.cs`, `Edit/Plan/PlanLevels.cs`, `Vk.Ui/LevelsWindow.cs`):

Veprimi "katet" (`PlanOp` me `Levels`) ndryshon nivelet dhe elementet e ndjekin:

- **Lartësia:** kolonat, muret dhe shkallët e katit marrin lartësinë e re; trarët dhe soletat lëvizin me katin e tyre dhe e ruajnë zhvendosjen (p.sh. −15 cm).
- **Emri:** ndryshon kudo; kati mban çelësin e vet, prandaj ndryshimet e mëvonshme e gjejnë.
- **Kati i ri:** merr strukturën e një kati tjetër me lartësinë e vet; kolonat, muret dhe shkallët poshtë ndalen te ai. Pushimi i shkallës në mes të
  katit shkon me shkallën, në të njëjtin raport.
- **Kati i fshirë:** hiqen trarët, soletat, kolonat dhe muret e tij; ato poshtë zgjaten deri te kati tjetër kur kuotat nuk ulen.
- Refuzohet: kat pa emër, dy kate me të njëjtin emër, kat që kalon mbi tjetrin ose më afër se 10 cm.
