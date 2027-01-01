# Trarët: të gjitha situatat dhe si armohen

Katalogu i trarëve që pluginu duhet të njohë. Rregullat janë sipas **EN 1992-1-1 (EC2)**, **EN 1998-1 (EC8)** dhe praktikës së ndërtimit në Shqipëri dhe në Evropë. Shqipëria ka SSH EN 1992-1-1:2004 dhe SSH EN 1998-1. Vlerat janë vlerat e rekomanduara të Eurokodeve të brezit 2004.

**Si u verifikuan rregullat.**
- Asnjë faqe nuk u hap direkt. Rrjeti i makinës nuk i lejon (p.sh. `www.phd.eng.br`, `eclass.upatras.gr`). Përmbajtja u lexua vetëm nga pjesët që jep motori i kërkimit (25 kërkime).
- Kolona **Burimi**:
  - ✓ = vlera u gjet në një burim të lexuar në këtë kërkim ([B..] në fund);
  - ✓* = e verifikuar më parë te `STAFAT_EUROKODI.md`; këtu nuk u rikontrollua;
  - ◦ = vetëm nga njohja e standardit ose praktika, pa e parë tekstin.
- **praktikë VAEKU / Objekti D** = zgjedhje e studios, jo rregull kodi.
- Shënimet: bw gjerësia e trupit, hw (h) lartësia, d lartësia e dobishme, L hapësira aks–aks, Ln drita (faqe–faqe), hc përmasa e kolonës paralel me traun, bc gjerësia e kolonës pingul me traun, Ø diametri i shufrës, dbw diametri i stafës.

---

## 0. Çfarë bën kodi tani (dhjetor 2026)

Pjesët "Si e bën pluginu" më poshtë janë katalogu i plotë. Kjo është ajo që është zbatuar te `Vk.Core` (`Analysis/Beams.cs`, `Rules/BeamDetailer.cs`, `Checks/Checker.cs`, `Drawing/BeamSheet.cs`):

- **Linjat e trarëve:** trarët e njëpasnjëshëm në të njëjtin aks dhe nivel bëhen një linjë. Mbështetjet janë kolonat, muret ose trarët (trau sekondar). Hapësirat dalin me dritën, lartësinë dhe konsolin. Linjat me të njëjtën gjeometri dhe armim në disa kate marrin të njëjtën markë (T1, T2 …) dhe një fletë.
  - Muri është mbështetje edhe kur nuk është pingul me traun: muri i pjerrët që e pret boshtin e traut, dhe muri në drejtimin e traut kur trau mbaron te balli i tij (trau hyn 30 cm në mur). Muri që shkon përgjatë traut nuk quhet mbështetje pikë.
- **Poshtë:** copat mbulojnë dy hapësira ("çdo dy akse"). Mbivendosja l0 ka qendrën te aksi i mbështetjes, me copat krah për krah. Stafat përgjatë saj dendësohen (shih më poshtë). Te ndryshimi i lartësisë (p.sh. 30x70 → 30x50) copat nuk mbivendosen në kuota të ndryshme: secila futet deri te faqja e largët e kolonës dhe kthehet lart.
- **Sipër:** copat vazhduese ≈ dy hapësira, me mbivendosjen në mes të hapësirës. Shtesat mbi mbështetje shkojnë 0.3·L nga aksi (≥ W/2 + lbd). Në skaje dhe te konsoli kanë kthim poshtë.
- **Skajet:** kthim 90° brenda mbështetjes fundore: sipër poshtë, poshtë lart, me këmbë h − 2(c + Øst).
- **Mbivendosjet:** EC2 8.7.3 me α6 = 1.5. Për shufrat sipër merret ngjitja e dobët (η1 = 0.7). Gjatësitë janë në shumëfish të 5 cm dhe asnjë copë nuk kalon 12 m.
- **Stafat:** vetëm të mbyllura.
  - Zona e dendur max(lcr; drita/4), me hap min(hw/4; 24Øst; 225 | 175; 8 | 6 dbL) dhe ≤ 10 cm. Mesi ≤ min(0.75d; 20 cm). Të dyja kontrollohen me Asw/s nga MIDAS.
  - Stafa e parë është 5 cm nga faqja. Për b > 36 cm shtohet një stafë e brendshme (4 degë).
  - Në çdo kënd të stafës ka një shufër gjatësore (EC2 8.5(1)): kryesoret aq sa duhen, të vendosura te këndet dhe gjithmonë simetrike; këndet që mbeten i zë montimi Ø12 (`BeamFitDia`), vazhdues dhe i numëruar te As. Montimi rritet vetë kur 8·dbL (6·dbL te DCH) do t'i afronte stafat. `BeamFitDia = 0`: kryesore në çdo kënd.
  - **Te mbivendosjet** hapi ≤ min(h/4; 100), ku h është përmasa më e vogël e prerjes. Për b = 30 cm del 7.5 cm (EC8 5.6.3(4), `beamLapStirrups`).
  - Ku mbështetet trau sekondar vendosen stafa varëse (EC2 9.2.5).
- **Ø nëpër nyje (EC8 5.6.2.2(2)):** detajuesi zgjedh Ø që kalon kolonat e linjës, me νd të kolonës sipër nyjes (NEdMin nga MIDAS). Kontrolli e rillogarit me ρ' / ρmax të hekurit të vendosur.
- **Kontrolli për çdo hapësirë:** I / M / J sipër dhe poshtë (pa numëruar dy herë copat te mbivendosja), As,min, As,max, 2Ø14 (vetëm DCH), hekuri poshtë ≥ 0.5 · hekuri sipër te mbështetjet kritike, Ø nëpër nyje, mbivendosjet, copat ≤ 12 m dhe stafat (lcr, mesi, e para, Asw/s).
- **Fleta K-B (horizontale, shablloni VAEKU, organizimi i Objektit D K.30/K.31):**
  - majtas pamjet 1:50 njëra nën tjetrën, me akset sipër e poshtë. Çdo rresht ≤ 2 hapësira (`beamRowSpans`); pjesa tjetër vazhdon në rreshtin poshtë, e ndarë te një aks;
  - copat sipër dhe poshtë shkallë-shkallë: sipër copa e fundit afër traut, poshtë copa e parë afër traut. Çdo copë ka etiketën "(nr) nØd L=…", gjatësinë e drejtë, kthimet dhe kuotat e mbivendosjeve;
  - shtesat të kuotuara nga aksi;
  - nën tra zinxhiri i zonave të stafave dhe krehri: një dhëmb për çdo stafë, "(nr) StØ8/10" për çdo zonë;
  - në mes prerjet 1:20 (numëruar në vazhdim për gjithë fletën) dhe SPECIFIKIMI I STAFAVE: skica e çdo stafe në shkallën e prerjeve (brinjët, grepi, L) dhe vendosja e stafave të dyfishta (e njëjta stafë e disa trarëve të fletës: një skicë, me emrat dhe numrat sipër);
  - djathtas tabela e hekurit dhe përmbledhja për çdo tra; vendndodhja në cepin poshtë djathtas; shënimet në shiritin e titullit.

  **Formati (Urimi, raporti i dhjetorit 2026): vetëm A2 horizontale ose A1, kurrë A3** (`beamSheetMin`, `beamSheetMax`):
  - trarët e vegjël rrinë bashkë: pamjet vendosen në disa shtylla sa të mbushet fleta, më parë trarët e të njëjtit kat, pastaj të kateve të tjera;
  - trarët identikë (e njëjta markë, prerje, mbështetje dhe armim) në akse ose kate të ndryshme vizatohen një herë: "Akset A, B, C; 1–4 · 12 copë". Vendndodhja i tregon të gjithë;
  - trau që në 1:50 nuk nxë as në A1 vazhdon në fletën tjetër, i ndarë te një aks; rreshtat ndahen sa më njëlloj ndërmjet fletëve.
- **Trarët në kuota të ndryshme dhe në pjerrësi** (`Demo.BeamLevels`, `vk-preview trare-kuota`):
  - Linja ndjek aksin në plan edhe kur maja ndryshon kuotë ose pjerrësi. Bashkohen vetëm trarët që takohen te një kolonë me hap < h, ose pa kolonë me hap ≤ h − 15 cm. Hap ≥ h te kolona do të thotë dy linja të veçanta, secila e ankoruar në kolonë; kolona ndërmjet dy niveleve është kolonë e shkurtër (stafa në gjithë lartësinë).
  - Koordinata s është gjatësia e shtrirë përgjatë aksit. Çdo hapësirë ka majën e vet (Z0 → Z1). Thyerjet pa mbështetje ("knee") janë pika të linjës, jo akse: te etiketat dalin si "2–3 (1)", "2–3 (2)", ndërsa rreshtat e pamjes ndahen vetëm te akset.
  - **Nyja** (për çdo faqe, sipër dhe poshtë): hap ≤ 75 mm dhe 6·Δ ≤ W − 2c → shufra kalon me pjerrësi 1:6 brenda kolonës. Hap më i madh, faqja konkave te thyerja ose ndryshim gjerësie ≥ 5 cm → shufrat ndahen. Faqja konvekse → shufra përkulet e vazhduar.
  - **Ndarja:** shufra që bie brenda kafazit të pjesës fqinje vazhdon drejt lbd (α1 = 1, pa zvogëlimin për kthesë). Përndryshe mbaron te faqja e largët e kolonës me kthim: sipër poshtë, poshtë lart. Te hapi pa kolonë, pjesa e cekët hyn drejt lbd në të thellën; pjesa tjetër kthehet brenda vetes te faqja e hapit.
  - **Kulmi i çatisë** (dy ujëra): poshtë (konkave) shufrat kryqëzohen me lbd përtej faqes; sipër (konvekse) përkulen mbi kolonë.
  - **Stafat** pingul me aksin (EC2 9.2.2: 45°–90°). Te thyerja në hapësirë vendosen stafa të mbyllura në ±h/2 nga të dy anët: n ≥ max(3; 2·As·sin(Δθ/2)/(n_degë·AØ)).
  - **Kontrolli:** hekuri i një pjese fqinje që hyn në kafaz (hap, konsol në kuotë tjetër, kryqëzim te thyerja) nuk numërohet te hapësira ku nuk rri te faqja. Kontrolli numëron vetëm shufrat që rrinë te faqja e hapësirës.
  - **Fleta:** pamja e shtrirë përgjatë aksit ("pamje e shtrirë përgjatë aksit"), hapat e majës, kuotat te faqet, "i=14.5%" te etiketa e hapësirës. Rreshtat e copave dhe skicat e tabelës dalin me formën e vërtetë.
- **Konsolët** (G, H te demoja): hekuri kryesor është sipër. Ai hyn në hapësirën e pasme ≥ max(lbd; gjatësia e konsolit) nga faqja, si i vazhduar ose si shtesë, dhe te skaji i lirë kthehet poshtë. Poshtë mbetet hekuri i shtypur, me stafa të dendura te rrënja. Kur konsoli është në kuotë tjetër (p.sh. 20 cm më poshtë), hekuri i sipërm i tij hyn drejt në kafazin e hapësirës së pasme. Konsoli i pjerrët (strehë −20%) përkul hekurin sipër mbi kolonë dhe kryqëzon atë poshtë. Trau që mbështetet te maja e konsolit (trau i ballkonit) nuk e kthen konsolin në hapësirë: konsoli mbetet konsol.
- **Prerje të ndryshme përgjatë aksit** (F: 30x70 → 60x25 i sheshtë → 40x60 → 25x45): te ndryshimi i gjerësisë secili tra ankorohet me kthim brenda kolonës, pa kalim të drejtë te tjetri. Trau i gjerë ka stafë të brendshme (4 degë).
- **Armimi me dorë** (`Rules/BeamHand.cs`, dritarja "Armimi"): shufrat dhe stafat që vizaton përdoruesi lidhen me mbështetjet dhe faqet e betonit, prandaj ndjekin seksionin. Kontrolli mbi to është i njëjti si mbi armimin e programit.
- **Mbulimi i momentit** (`Analysis/BeamCurve.cs`, EC2 9.2.1.3): diagrama e zhvendosur me al = 0.45·d·cotθ dhe forca e shufrës që rritet me lbd nga skaji i saj. Pa forca nga MIDAS, As mes I, M dhe J merret me formë të supozuar (lineare deri ¼ e dritës, pastaj parabolë) dhe skajet me grep brenda mbështetjes quhen plotësisht të ankoruara: këto dy janë zgjedhje të programit, jo tekst i kodit.
- **2Ø14:** vetëm te DCH (EC8 5.5.3.1.3(2)). Urimi punon me DCM, ku minimumi është ρmin; studioja vë gjithsesi të paktën 2Ø16 sipër dhe poshtë (`beamMin2d14: true` e kthen 2Ø14 edhe te DCM).

- **Kolonat dhe muret që mbillen mbi tra** (`Demo.PlantedOnBeams`, `vk-preview mbi-tra`; §12): kolona ose muri që fillon në majë të traut, pa kolonë, mur ose themel poshtë, njihet si "mbi tra". Ankerat e tij zbresin deri mbi hekurin poshtë të traut, me këmbë brenda stafave. Nën të vihen stafa të dendura dhe nuk lihet mbivendosje e shufrave kryesore. Pamja K-B e vizaton cungun me ankerat, dhe një prerje kalon nëpër të.

- **Ankorimi te mbështetja e skajit** (RT-16): shufrat sipër maten nga faqja e brendshme, horizontalja × 0.7 (lidhje e dobët) + këmba, kundrejt α1·(Ø/4)·σsd/fbd. Kur nuk mjafton, këmba zbret me 5 cm brenda kolonës ose murit; te skaji mbi tra ajo ndalet te mbulesa e tij dhe shtohet hekur sipër. Shufrat poshtë që mbarojnë te mbështetja mbajnë te faqja forcën VEd·cotθ/2 (EC2 9.2.1.4(2)), momentin pozitiv, ¼ e hekurit të mesit dhe, te nyja me kolonën, gjysmën e hekurit sipër (EC8 5.4.3.1.2(4)a); kur nuk mjafton, armimi merr më shumë shufra ose Ø më të vogël, sepse këmba lart ndalet te mbulesa.
- **Trari kontrollohet vetë pas armimit**: kur diçka nuk kalon, programi armon linjën përsëri me hekur të shtypur poshtë deri në dy shtresa (ρ ≤ ρmax), me copa që mbivendosen njëra mbi tjetrën ose me Ø20 / Ø25 kur shufrat nuk nxënë, me prerje që i lënë vend këmbës, ose me Ø më të vogël. Mbetet zgjidhja me më pak kontrolle të kuqe; kur as ajo nuk mjafton, kontrolli thotë të rritet seksioni.
- **Trarët e njëjtë, një armim** (RT-25, `Rules/BeamTypes.cs`): pas analizës çdo kat ka forcat e veta dhe i njëjti tra do të merrte markë dhe fletë më vete. Trarët me të njëjtën gjeometri armohen për mbështjellësen e kërkesave të tyre (As, V, M, T dhe kurbat përgjatë traut), sa kohë hekuri i grupit nuk rritet mbi 10% dhe shufrat nuk hollohen. Kontrolli i secilit mbetet me forcat e veta. Më vete rrinë trau me armim me dorë, ai që nuk kalon, ai që mban kolonë dhe trarët e themelit.
- **Përdredhja** (RT-23): mbi TRd,c stafat, hekuri gjatësor dhe shufrat anash llogariten bashkë me prerjen.
- **Trau më i gjerë se mbështetja** (RT-16, `Rules/BeamAnchor.cs`): çdo shufër ka rreshtin e vet. Numërohen vetëm ato që hyjnë në betonin e kolonës ose të murit; shtesat mblidhen mbi kolonë, brenda stafave të saj, dhe kur as kështu s'mjafton kontrolli e thotë. Trau në vijë me një mur deri 7 cm më të hollë: shufrat e cepit përkulen deri 3.5 cm nga brenda dhe hyjnë te muri.
- **Momenti i skajit pa MIDAS** (RT-22, `BeamGravity.Ease`, EC2 5.5): vlerësimi elastik që shufrat e skajit nuk e ankorojnë dot ulet (δ ≥ 0.7 te kolona, deri 0.3 te muri tërthor) dhe mesi e merr pjesën tjetër me ekuilibër: momenti shtohet vijë e drejtë, prerja ndryshon me ΔM/l. Trarët e njëjtë në disa kate e ndajnë të njëjtën ulje (më e madhja që i duhet njërit prej tyre), që të mbeten një tip me të njëjtën markë (`BeamTypes.Ease`). Me forcat e MIDAS-it nuk bëhet.
- **Ulja** (RT-24, `Analysis/BeamSag.cs`, EC2 7.4.3): nën G + ψ2·Q, nga forcat e MIDAS-it ose nga vlerësimi i ngarkesave. Kurbatura e çdo vendi merr hekurin që është vërtet aty, plasaritjen (ζ = 1 − 0.5·(Mcr/M)²), zvarritjen Ecm/(1 + φ), tkurrjen dhe, ku tërhiqet poshtë, soletën e trupëzuar (beff, 5.3.2.1; te travetat vetëm shtresën). Kufiri L/250; te konsoli L = 2 × dalja, me rrotullimin që i jep hapësira fqinje kur e ul majën. Kur kalohet, kallëpi ngrihet të paktën 1 cm, me hap 5 mm dhe jo më shumë se vetë kufiri (7.4.1(4)), dhe fleta K-B e shkruan te shënimet. Nuk hyjnë: ulja e traut që mban një tra tjetër, rrotullimi i kolonës te konsoli i vetëm dhe trarët me thyerje pa mbështetje.
- **Ulja pas mureve ndarëse** (RT-24, EC2 7.4.1(5)): ajo që ndodh pasi ngrihen muret, pra ulja e plotë minus atë që pesha vetjake dhe 40% e zvarritjes kanë bërë deri atëherë. Kufiri L/500. Ky është rekomandim, prandaj del si vërejtje portokalli "!" dhe trari kalon; me "si kontroll i prerë" te rregulli ai nuk kalon. Ngritja e kallëpit nuk ndihmon këtu: duhet tra më i lartë, ose mur i lehtë me fugë sipër. Te tarraca nuk matet, sepse sipër saj nuk ka mure.
- **Plasaritja** (RT-26, `Rules/Crack.cs`, EC2 7.3.4): wk ≤ 0.3 mm me G + ψ2·Q, poshtë dhe sipër, në çdo vend të traut, me hekurin, Ø dhe hapin që janë aty. Llogaritja e hekurit e merr parasysh me Ø më të trashë të studios; nën 0.7·Mcr betoni quhet i paplasaritur.

Nuk janë bërë ende: trarët T/L me soletën te përkulja (beff numërohet te ulja, dhe hekuri i soletës te ΣMRb i nyjes), trau i lartë, hapjet në tra, trau i lakuar, ankorimi i shufrave poshtë te skaji (EC2 9.2.1.4), kolona ose muri që mbillet në nyjen e dy trarëve dhe muri që e kalon traun tërthor. Kufiri ρ − ρ′ te zonat kritike kontrollohet vetëm përmes Ø nëpër nyje.

---

## 1. Rregullat e përbashkëta

### 1.1 Shufrat gjatësore

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| As,min (EC2) | 0.26·fctm/fyk·bt·d ≥ 0.0013·bt·d | EC2 9.2.1.1(1) | ◦ |
| As,max | 0.04·Ac, jashtë mbivendosjeve | EC2 9.2.1.1(3) | ◦ |
| ρmin sizmik, ana e tërhequr, në gjithë gjatësinë | 0.5·fctm/fyk (C25/30: 0.26 %; C30/37: 0.29 %) | EC8 5.4.3.1.2(5)P | ✓ [B1] |
| ρmax në zonën kritike | ρ ≤ ρ′ + 0.0018·fcd/(μφ·εsy,d·fyd) | EC8 5.4.3.1.2(4)b | ✓ [B1] (burimi shkruan ρ1 në vend të ρ′; standardi ka ρ′) |
| Si maten ρ dhe ρ′ | me b·d, ku b = gjerësia e fllanxhës së shtypur. Kur soleta është në tërheqje, hekuri i soletës brenda beff hyn te ρ. | EC8 5.4.3.1.2(4) | ◦ |
| Hekuri i shtypur në zonën kritike | ≥ 0.5 × hekuri i tërhequr, mbi atë që kërkon llogaria | EC8 5.4.3.1.2(4)a | ✓ [B2] |
| 2Ø14 lart dhe poshtë në gjithë traun | **vetëm DCH**. DCM nuk e kërkon. | EC8 5.5.3.1.3 | ✓ DCH [B2]; DCM ◦ |
| ¼ e hekurit maksimal të sipërm vazhdon në gjithë traun | **vetëm DCH** | EC8 5.5.3.1.3 | ✓ [B2] |
| Hekuri poshtë te mbështetja | ≥ 25 % e hekurit të hapësirës (β2) | EC2 9.2.1.4(1), 9.2.1.5(1) | ◦ |
| Hekuri lart te mbështetja e skajit | për ngulitjen e pjesshme: ≥ 15 % e momentit të hapësirës (β1). Udhëzuesit UK: ≥ 25 % mbi mbështetjet e brendshme. | EC2 9.2.1.2(1) | ✓ [B7] |
| Ku vihet hekuri i sipërm te T/L | kryesisht brenda trupit (brenda stafave). Një pjesë mund të dalë në soletë, brenda beff. | EC8 5.4.3.1.1(2) | ✓ [B3] |
| Çeliku | DCM: klasa B ose C. DCH: vetëm klasa C në zonat kritike. | EC8 5.4.1.1(3)P, 5.5.1.1(3)P | ◦ |
| Gjerësia minimale | DCH: bw ≥ 200 mm; h/b sipas EC2 (5.40b) | EC8 5.5.1.2.1 | ✓ [B5] |
| Qendërzimi tra–kolonë | ideale: kolona më e gjerë se trau ≥ 50 mm nga çdo anë. Ekscentriciteti ≤ bc/4. | EC8 5.4.1.2.1(2) | ✓ ideja [B3]; bc/4 ◦ |

**ρmax në praktikë.** Formula kufizon diferencën ρ − ρ′. Vlerat janë për B500 (fyd = 435 MPa, εsy,d = 0.00217), αcc = 1, T1 ≥ TC, μφ = 2q0 − 1, ×1.5 për çelik klasë B (EC8 5.2.3.4(4), si te KOLONAT), q0 = 3.9 DCM / 5.85 DCH (kornizë shumëkatëshe, αu/α1 = 1.3). Llogaritje e jona ◦.

| Betoni | DCM, B500C | DCM, B500B | DCH, B500C |
|---|---|---|---|
| C25/30 | ρ − ρ′ ≤ 0.47 % | 0.31 % | 0.30 % |
| C30/37 | 0.56 % | 0.37 % | 0.36 % |
| C35/45 | 0.65 % | 0.44 % | 0.42 % |

Shembull: tra 30×50, d = 45 cm, C25/30, B500C, DCM. Lejohet As,lart − As,poshtë ≤ 0.0047·300·450 ≈ 6.3 cm². Me 5Ø18 lart (12.7 cm²) duhen ≥ 6.4 cm² poshtë. 3Ø16 (6.0) nuk mjafton, 4Ø16 (8.0) po. Kur numërohet edhe hekuri i soletës, kufiri ngushtohet më shumë. Kur T1 < TC, μφ rritet dhe kufiri ngushtohet.

**Si e bën pluginu:**
- Gjatësoret Ø16/18/20 (praktikë VAEKU / Objekti D). Të paktën 2 shufra në qoshe, lart dhe poshtë, në gjithë traun (2Ø16 si minimum i studios; DCH kërkon ≥ 2Ø14).
- Kontrollon në gjithë traun ρ ≥ 0.5·fctm/fyk dhe As ≤ 0.04·Ac.
- Në zonën kritike kontrollon As,poshtë ≥ 0.5·As,lart dhe ρ − ρ′ ≤ kufiri. Kur s'plotësohet, shton hekur poshtë (jo lart).
- DCH: shufrat e vazhdueshme lart ≥ ¼ e As,lart maksimale te mbështetjet.

### 1.2 Largësitë dhe shtresa mbrojtëse

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Largësia e lirë midis shufrave | ≥ max(Ø; dg + 5 mm; 20 mm) | EC2 8.2(2) | ◦ |
| Disa shtresa shufrash | shufrat e shtresës së dytë mbi ato të së parës, në të njëjtën vertikale; hapësirë për vibratorin | EC2 8.2(3) | ◦ |
| Shtresa mbrojtëse | cnom = cmin + 10 mm; cmin = max(Ø; cmin,dur; 10 mm); XC1: 15, XC2/XC3: 25, XC4: 30 mm (S4) | EC2 4.4.1 | ◦ (vlerat janë ✓ te MURET §5) |

**Si e bën pluginu:**
- c = 30 mm deri te stafa (ndryshohet në konfigurim).
- Largësia e lirë ≥ max(Ø; 25 mm), me dg = 20 mm.
- Kur shufrat nuk hyjnë në një shtresë, hap shtresë të dytë 25 mm më lart, shufër mbi shufër.

### 1.3 Ndërprerja e shufrave dhe ankorimi

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Zhvendosja e mbështjellëses | al = z·(cotθ − cotα)/2; pa armaturë prerjeje al = d | EC2 9.2.1.3(2) | ◦ |
| Ankorimi pas pikës ku shufra s'nevojitet | ≥ lbd | EC2 9.2.1.3(3) | ◦ |
| Rregull i thjeshtë i sigurt | shufra zgjatet 1.13d përtej pikës ku s'nevojitet | Cairns [B11] | ✓ |
| Rregullat e thjeshta për tra të vazhduar (pa mbështjellëse) | hekuri lart: 60 % deri 0.15l + al (≥ lbd); 35 % (25 % për hapësira të barabarta) deri 0.30l + al | How to: Detailing, Fig. 8 | ✓ (OCR i figurës në një kopje Scribd; faqja [B10] jep vetëm titullin) |
| Mbështetja e skajit, hekuri poshtë | ≥ 25 % i As të hapësirës; forca FE = VEd·al/z + NEd; lbd matet nga vija e kontaktit | EC2 9.2.1.4 | ◦ |
| Mbështetja e ndërmjetme, hekuri poshtë | ≥ 25 %; ≥ 10Ø pas faqes (shufër e drejtë), ose ≥ diametri i mandrinës (grep, Ø ≥ 16) | EC2 9.2.1.5(1)(2) | ◦ |
| Vazhdimësia për veprime aksidentale | hekuri poshtë mbi mbështetje të jetë i vazhdueshëm (lejohet me mbivendosje) | EC2 9.2.1.5(3) | ◦ |
| Ngjitja e dobët | shufrat në 250 mm e sipërme (h > 250 mm) ose 300 mm (h > 600 mm): η1 = 0.7 | EC2 8.4.2, Fig. 8.2 | ✓ [B7] |
| lb,min | max(0.3·lb,rqd; 10Ø; 100 mm) | EC2 8.4.4 | ✓ [B7] |
| Shufrat që kalojnë nyjen e brendshme | ndërpriten ≥ lcr larg faqes së nyjes | EC8 5.6.2.2(4)P | ◦ |
| Shufrat e kthyera në nyje | gjithmonë brenda stafave të kolonës | EC8 5.6.2.2(1)P | ◦ |
| DCH: nga ku matet ankorimi në nyje | nga një pikë 5dbL brenda faqes së nyjes | EC8 5.6.2 (DCH) | ◦ |

**Kujdes sizmik.** Rregulli 10Ø i EC2 9.2.1.5 vlen për ngarkesat e rëndesës. Në traun sizmik shufra e poshtme te faqja e kolonës tërhiqet nga momenti pozitiv i tërmetit. Prandaj hekuri poshtë kalon i vazhduar nëpër nyje ose ankorohet plotësisht me lbd. ◦

**Si e bën pluginu:**
- Gjatësitë e shtesave dalin nga mbështjellësja e MIDAS: x0 + al, ≥ lbd, ≥ lcr nga faqja. Rrumbullakim lart në 5 cm.
- Pa mbështjellëse: rregullat e thjeshta (0.15l + al dhe 0.30l + al). Në praktikë del ≈ L/3 nga aksi.
- Hekuri poshtë nuk ndërpritet te mbështetjet e brendshme. Kalon nëpër nyje ose mbivendoset jashtë zonës kritike.

### 1.4 Mbivendosjet

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Gjatësia | l0 = α1·α2·α3·α5·α6·lb,rqd ≥ l0,min | EC2 8.7.3(1) | ✓ [B9] |
| α6 | (ρ1/25)^0.5, nga 1.0 deri 1.5: < 25 % → 1.0; 33 % → 1.15; 50 % → 1.4; > 50 % → 1.5. ρ1 = % e shufrave të mbivendosura brenda 0.65·l0 nga mesi i mbivendosjes. | EC2 8.7.3, Tab. 8.3 | ✓ [B8, B9] |
| l0,min | max(0.3·α6·lb,rqd; 15Ø; 200 mm) | EC2 8.7.3 | ✓ [B9] |
| Zhvendosja e mbivendosjeve fqinje | ≥ 0.3·l0 | EC2 8.7.2(3) | ✓ [B8] |
| Largësitë | e lirë midis dy shufrave të mbivendosura ≤ 4Ø ose 50 mm; midis mbivendosjeve fqinje ≥ 2Ø ose 20 mm | EC2 8.7.2(3) | ◦ |
| Sa shufra në një prerje | 100 % kur janë në një shtresë; 50 % kur janë në disa shtresa | EC2 8.7.2(4) | ◦ |
| Ku | jo ku momenti është i madh; simetrike | EC2 8.7.2(1) | ◦ |
| Stafat në mbivendosje (EC2) | Ø ≥ 20 ose > 25 % e mbivendosur: ΣAst ≥ As e një shufre; në skajet l0/3, hapi ≤ 150 mm | EC2 8.7.4.1 | ◦ |
| **Stafat në mbivendosje (EC8)** | s ≤ min(h/4; 100 mm), h = përmasa më e vogël e seksionit. Tra 30×50 → 75 mm. | EC8 5.6.3(3)P c) | ✓* |
| Saldimi | asnjë mbivendosje me saldim në zonat kritike | EC8 5.6.3(1)P | ◦ |
| Mbivendosje në zonën kritike | EC8-2004 nuk e ndalon shprehimisht te trarët. ACI 318 e ndalon në nyje dhe brenda 2h nga faqja. Mbivendosja pranë prerjes që rrjedh humbet duktilitetin. | – | ✓ rreziku [B12]; ndalimi ◦ |

**l0 me α1…α5 = 1 dhe σsd = fyd** (në anën e sigurt; α2 i shtresës e ul rreth 20 %). Llogaritje e jona ◦.

| Betoni | Ngjitja | lb,rqd | l0 (α6 = 1.4) | l0 (α6 = 1.5) | l0 Ø16 / Ø18 / Ø20 (α6 = 1.5) |
|---|---|---|---|---|---|
| C25/30 | e mirë (poshtë) | 40Ø | 56Ø | 60Ø | 97 / 109 / 121 cm |
| C25/30 | e dobët (lart) | 58Ø | 81Ø | 86Ø | 138 / 155 / 173 cm |
| C30/37 | e mirë | 36Ø | 51Ø | 54Ø | 87 / 98 / 109 cm |
| C30/37 | e dobët | 52Ø | 73Ø | 78Ø | 124 / 140 / 155 cm |

**Si e bën pluginu:**
- Shufrat e vazhdueshme lart: mbivendosja në 1/3 e mesme të hapësirës (praktikë VAEKU / Objekti D).
- Shufrat e vazhdueshme poshtë: mbivendosja me qendër te aksi i mbështetjes, nëpër nyje, si te Objekti D (K.30–K.35). Të dyja copat kalojnë nyjen, prandaj ankorimi i EC8 5.6.2.2 plotësohet. Përgjatë mbivendosjes stafat dendësohen sipas EC8 5.6.3(4). (Alternativa: mbivendosja jashtë zonës kritike, nga lcr + 5 cm, nuk është zgjedhur.)
- l0 me α6 = 1.5 dhe η1 = 0.7 për shufrat lart. Rrumbullakim lart në 5 cm.
- Stafat në gjithë gjatësinë e mbivendosjes: s ≤ min(bw/4; 100 mm).

### 1.5 Stafat

Hollësitë e grepave, mandrinës dhe formave janë te `STAFAT_EUROKODI.md`.

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| ρw,min | 0.08·√fck/fyk (C25/30: 0.08 %) | EC2 9.2.2(5) | ◦ |
| Pjesa me stafa | ≥ 50 % e armaturës së prerjes (β3) | EC2 9.2.2(4) | ◦ |
| Hapi gjatësor | sl,max = 0.75d·(1 + cotα) | EC2 9.2.2(6) | ✓* |
| Largësia midis degëve | st,max = 0.75d ≤ 600 mm | EC2 9.2.2(8) | ✓* |
| Zona kritike lcr | DCM: hw; DCH: 1.5hw; nga faqja e kolonës, në të dy skajet | EC8 5.4.3.1.2(1)P, 5.5.3.1.3 | ✓ [B1, B2] |
| Tra që mban element vertikal të ndërprerë | lcr = 2hw nga çdo anë e elementit | EC8 5.4.3.1.2(2) | ◦ |
| Hapi në lcr | DCM: min(hw/4; 24dbw; 225; 8dbL). DCH: min(hw/4; 24dbw; 175; 6dbL). dbL = Ø gjatësor më i vogël. | EC8 5.4.3.1.2(6)P, 5.5.3.1.3 | ✓ [B1, B2] |
| Diametri i stafës | ≥ 6 mm | EC8 5.4.3.1.2(6)P a) | ✓* |
| Stafa e parë | ≤ 50 mm nga faqja e kolonës | EC8 5.4.3.1.2(6)P c) | ✓* |
| Forma | stafë e mbyllur, grepa 135° me krah 10dbw | EC8 5.6.1(2)P | ✓* |
| Jashtë lcr | EC2: sl,max, st,max, ρw,min dhe llogaria e prerjes | EC2 9.2.2 | ◦ |

**Si e bën pluginu:**
- Vetëm stafa të mbyllura, asnjë lidhëse me një degë (praktikë VAEKU / Objekti D). Ø8; Ø10 kur Ø gjatësor ≥ 20 ose kur e kërkon prerja.
- Grepa 135°/10Ø, me qoshen e grepit të alternuar.
- Stafa e parë 5 cm nga faqja. Hapi në lcr rrumbullakohet poshtë në 1 cm.
- Shembull 30×50, Ø16, DCM: min(125; 192; 225; 128) = 125 mm → Ø8/12. Studioja zakonisht vë Ø8/10.
- Jashtë lcr: min(0.75d; llogaria) → zakonisht Ø8/20.
- Kur largësia midis degëve > 0.75d, ose kur lart ka > 4 shufra, shton stafë të brendshme të mbyllur rreth shufrave të mesit.

### 1.6 Prerja nga kapaciteti (EC8)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Forca prerëse | VEd = γRd·(MRb,1 + MRb,2)/lcl + VEd,G+ψ2Q; MRb,i × min(1; ΣMRc/ΣMRb) | EC8 5.4.2.2 | ◦ |
| γRd | 1.0 DCM; 1.2 DCH | EC8 5.4.2.2, 5.5.2.1 | ◦ |
| Dy kahet | momentet në të dy skajet, me të dy shenjat → VEd,max dhe VEd,min | EC8 5.4.2.2 | ◦ |
| DCH: këndi θ | në zonat kritike θ = 45° | EC8 5.5.3.1.2(1)P | ◦ |
| DCH: shufra diagonale | ζ = VEd,min/VEd,max. Kur ζ < −0.5 dhe VEd,max > (2 + ζ)·fctd·bw·d: gjysma e VEd,max merret me shufra të pjerrëta ±α, As·fyd·sinα = 0.5·VEd,max; gjysma tjetër me stafa. | EC8 5.5.3.1.2 | ✓ (tekst i prishur) [B2] |

**Si e bën pluginu:**
- Llogarit MRb nga shufrat e vëna realisht (te nyja me kolonën, ΣMRc ≥ 1.3·ΣMRb, lart edhe me hekurin e soletës brenda beff: ai i modelit, përndryshe më i pakti i rregullave).
- Merr VG+ψ2Q nga MIDAS. Nxjerr VEd dhe stafat në lcr.
- DCH me ζ < −0.5: paralajmërim dhe propozim për dy shufra diagonale X në çdo skaj.

### 1.7 Nyja tra–kolonë

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Shufrat që kalojnë nyjen e brendshme | dbL/hc ≤ 7.5·fctm/(γRd·fyd) · (1 + 0.8νd)/(1 + 0.75·kD·ρ′/ρmax) | EC8 5.6.2.2(2), (5.50a) | ✓ (formulë e prerë) [B2] |
| Shufrat e ankoruara në nyjen e jashtme | dbL/hc ≤ 7.5·fctm/(γRd·fyd) · (1 + 0.8νd) | EC8 5.6.2.2(2), (5.50b) | ✓ [B2] |
| Parametrat | γRd = 1.0 DCM / 1.2 DCH; kD = 2/3 DCM / 1 DCH; νd me forcën aksiale më të vogël të kombinimit sizmik; ρ′ = hekuri i shtypur i traut që kalon nyjen | EC8 5.6.2.2(2) | ✓ DCM [B2]; DCH ◦ |
| Kur hc nuk mjafton te nyja e jashtme | a) trau zgjatet pas kolonës si "stub"; b) shufra me kokë ose pllakë ankorimi; c) kthim ≥ 10dbL me stafa të ngjeshura brenda kthesës | EC8 5.6.2.2(3) | ◦ |
| Drejtimi i kthimit në nyjen e jashtme | shufrat lart kthehen poshtë, shufrat poshtë kthehen lart, brenda nyjes | praktikë / ACI; **Urimi: po** | ◦ |
| Stafat e nyjes | si te kolona | `KOLONAT_MODELET.md` §1 | ✓* |

**hc minimal i kolonës**, me νd = 0.1 dhe ρ′/ρmax = 0.5 (llogaritje e jona ◦):

| Betoni | Klasa | Nyje e jashtme Ø16 / Ø18 / Ø20 | Nyje e brendshme Ø16 / Ø18 / Ø20 |
|---|---|---|---|
| C25/30 | DCM | 33 / 37 / 41 cm | 41 / 47 / 52 cm |
| C25/30 | DCH | 40 / 45 / 50 cm | 55 / 61 / 68 cm |
| C30/37 | DCM | 30 / 33 / 37 cm | 37 / 42 / 46 cm |
| C30/37 | DCH | 36 / 40 / 44 cm | 49 / 55 / 61 cm |

Me νd më të vogël (katet e sipërme) hc rritet. Shembull: C25/30, DCM, νd = 0, nyje e brendshme, Ø20 → hc ≥ 56 cm. Pra Ø20 nuk kalon nëpër kolonë 50×50 në katet e sipërme.

**Si e bën pluginu:**
- Kontrollon dbL/hc për çdo shufër që kalon nyjen ose ankorohet në të.
- Kur s'plotësohet, ul Ø (20 → 18 → 16) dhe shton numrin e shufrave. νd merret nga kolona sipër nyjes (NEdMin i MIDAS). Pa forcë aksiale merret νd = 0, në anën e sigurt.
- Nyja e jashtme: shufra shkon deri te faqja e largët e kolonës, minus shtresën dhe hekurat e kolonës. Pastaj kthim 90° me krah h − 2(c + Øst), poshtë në 5 cm (40 cm për trarët 50 cm; praktikë VAEKU / Objekti D: "kthim poshtë"). Konfirmuar nga Urimi (dhjetor 2026): shufrat lart kthehen poshtë, shufrat poshtë kthehen lart. Kontrollon lbd (α1 = 0.7 për kthesën).

### 1.8 Shufrat anësore

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| h ≥ 1000 mm | armaturë anësore kundër çarjeve, midis hekurit të tërhequr dhe aksit neutral, brenda stafave; As sipas 7.3.2(2) me k = 0.5, σs = fyk | EC2 7.3.3(3) | ◦ |
| Shufra > Ø32 | armaturë sipërfaqësore As,surf ≥ 0.01·Act,ext | EC2 9.2.4, Aneksi J.1 | ◦ |
| Përdredhje | gjatësore në perimetër çdo ≤ 350 mm | EC2 9.2.3(4) | ✓ [B19] |
| Praktikë | h > 50–60 cm: Ø12 në çdo faqe, çdo ≤ 30 cm (si arkitrat te MURET §9) | praktikë | ◦ |

**Si e bën pluginu:**
- h ≤ 50 cm: pa shufra anësore, përveç rastit me përdredhje (§10).
- 50 < h < 100 cm: Ø12 në çdo faqe, hapi ≤ 30 cm.
- h ≥ 100 cm: llogaria sipas 7.3.3(3).
- Kur shufrat anësore merren për përdredhje, ankorohen me lbd. Ndryshe zgjaten deri te faqja e kolonës.

---

## 2. Tra drejtkëndësh në kornizë, me shumë hapësira

Skema tipike në Shqipëri dhe në Evropë:
- **Lart:** shufra të vazhdueshme (≥ 2Ø16; DCH ≥ ¼ e As,sup) dhe shtesa mbi çdo mbështetje.
- **Poshtë:** shufra të vazhdueshme dhe, kur duhet, shtesa në hapësirë.
- **Stafat:** të dendura në lcr në të dy skajet, më të rralla në mes.

| Elementi | Rregulli | Burimi |
|---|---|---|
| Shtesat lart mbi mbështetje të brendshme | nga faqja ≥ max(x0 + al; lbd; lcr). Pa mbështjellëse: 0.30·l + al. Praktika: ≈ L/3 nga aksi (0.25–0.30·L). | ✓ [B10] / praktikë ◦ |
| Shtesat lart te mbështetja e skajit | kthim në kolonë; zgjatje si më lart, nga mbështjellësja | ◦ |
| Shtesat poshtë në hapësirë | ndalen al + lbd pas pikës teorike | ◦ |
| Hekuri poshtë te mbështetja | ≥ 25 % i hapësirës (EC2) dhe ≥ 50 % i hekurit lart (EC8, zona kritike) | ✓ [B2] |
| Gjatësia e shufrave | ≤ 12 m (shufra magazine) | praktikë VAEKU / Objekti D |
| Ndarja e shufrave të vazhdueshme | poshtë: copa që mbulojnë ≈ 2 hapësira, mbivendosja te mbështetja, jashtë lcr; lart: mbivendosja në mes të hapësirës | praktikë VAEKU / Objekti D |

**Algoritmi i ndarjes në copa ≤ 12 m (propozim):**
1. **Shufrat poshtë.** Fillon nga skaji i majtë, me kthimin. Shton hapësira sa kohë copa (me kthimin dhe me l0) është ≤ 12 m. Zakonisht hyjnë 2 hapësira. Copa mbaron në hapësirën pasuese, në lcr + 5 cm + l0 nga faqja. Copa tjetër fillon në lcr + 5 cm nga faqja.
2. Kur edhe një hapësirë e vetme e kalon 12 m, mbivendosja vihet në 1/3 e mesme të asaj hapësire (paralajmërim).
3. **Shufrat lart të vazhdueshme.** Mbivendosja në mes të hapësirës, jashtë shtesave të mbështetjes.
4. Kur ka ≥ 4 shufra, mbivendosjet e shufrave fqinje mund të zhvendosen ≥ 0.3·l0 ose të kalojnë në hapësira të ndryshme (opsion; atëherë α6 = 1.4).
5. Gjatësitë rrumbullakohen lart në 5 cm. Copat e njëjta marrin të njëjtin pozicion. Stafat e njëjta në vende të ndryshme të prerjes (dy të brendshmet e traut 70 cm) janë një pozicion me sasinë e të gjithave. Te kolona e pjerrët, e rrumbullakët ose te qoshja e dy mureve betoni mbaron për çdo shufër në një vend tjetër: shufrat e së njëjtës pjesë që do ndryshonin deri 20 cm mbarojnë bashkë, te më e shkurtra, me të njëjtën këmbë, kur mbeten në beton dhe asnjë kontroll i traut nuk prishet. Këmba mbetet më e gjatë vetëm aty ku poshtë ka mur ose kolonë dhe ankorimi e kërkon.
6. Kthimet në skaje: 45 cm për trarët 50 cm (praktikë VAEKU / Objekti D).

**Si e bën pluginu:** ndjek skemën dhe algoritmin më lart. Shtesat mbi mbështetje vizatohen si pozicione të veçanta, të kuotuara nga aksi. Mbivendosjet kuotohen me l0.

---

## 3. Trarë T dhe L (monolitë me soletën)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| beff | beff = Σbeff,i + bw ≤ b; beff,i = min(0.2·bi + 0.1·l0; 0.2·l0; bi) | EC2 5.3.2.1(3) | ✓ [B13] |
| l0 (largësia midis pikave me moment zero) | 0.85·l1 hapësira e skajit; 0.70·l2 hapësirë e brendshme; 0.15·(l1 + l2) mbi mbështetje; 0.15·l2 + l3 te konsoli | EC2 5.3.2.1(2), Fig. 5.2 | ◦ |
| beff sizmik te kolona | kolonë e jashtme: bc pa tra tërthor; bc + 2hf nga çdo anë me tra tërthor të ngjashëm. Kolonë e brendshme: këto gjerësi + 2hf nga çdo anë (deri bc + 4hf nga çdo anë). | EC8 5.4.3.1.1(3), Fig. 5.5 | ✓ vetëm etiketat 2hf / 4hf [B4]; vlerat ◦ |
| Hekuri i soletës brenda beff | hyn te ρ (kontrolli ρmax) dhe te MRb (prerja nga kapaciteti, kolonë e fortë – tra i dobët) | EC8 5.4.3.1.2(4), 4.4.2.3 | ◦ |
| Hekuri lart mbi mbështetje | EC2 lejon shpërndarjen në beff; EC8 e do kryesisht brenda trupit | EC2 9.2.1.2(2); EC8 5.4.3.1.1(2) | ◦ / ✓ [B3] |
| Prerja trup–fllanxhë | vEd = ΔFd/(hf·Δx); Asf·fyd/sf ≥ vEd·hf/cotθf; cotθf = 1.0–2.0 për fllanxhë të shtypur, 1.0–1.25 për të tërhequr. S'duhet armaturë kur vEd ≤ 0.4·fctd. Me përkuljen tërthore: më e madhja nga (6.21) dhe gjysma e (6.21) + përkulja. | EC2 6.2.4 | ◦ |

**Si e bën pluginu:**
- Armon trupin si tra drejtkëndësh. Stafat rrethojnë vetëm trupin.
- Hekuri lart i traut mbetet brenda trupit.
- Hekuri i soletës nuk vizatohet në fletën e traut. Merret parasysh te ΣMRb i nyjes me kolonën (rregulli RK-17).
- Kontrollon 6.2.4 me hekurin e soletës dhe paralajmëron kur nuk mjafton.
- Trau L (buzë): njësoj, me një fllanxhë; shih edhe §10 për përdredhjen.

---

## 4. Konsoli

| Rregulli | Vlera | Burimi |
|---|---|---|
| Hekuri kryesor | lart | – |
| Zgjatja në hapësirën e pasme | nga faqja e mbështetjes ≥ max(gjatësia e konsolit lk; lbd + al; pika me moment zero + lbd) | praktikë ◦ |
| Ngjitja | shufrat lart janë në ngjitje të dobët: lbd × 1/0.7 | EC2 8.4.2 ✓ [B7] |
| Maja e konsolit | shufrat lart kthehen poshtë deri te hekuri poshtë | praktikë ◦ |
| Poshtë | ≥ 2Ø16 (në shtypje), të ankoruara lbd në mbështetje | praktikë ◦ |
| Stafat | të mbyllura; të dendura në gjatësinë h nga faqja; më tej ≤ 0.75d | ◦ |
| Ulja | Tab. 7.4N: K = 0.4; l/d bazë ≈ 6 (ρ = 1.5 %) deri 8 (ρ = 0.5 %) | EC2 7.4.2 ◦ |
| Sizmika vertikale | merret parasysh për konsola horizontale ≥ 5 m kur avg > 0.25g | EC8 4.3.3.5.2 ◦ |

**Si e bën pluginu:**
- Shufrat lart të konsolit vazhdojnë si shtesa të mbështetjes. Zgjaten në hapësirën e pasme ≥ max(lk; Ln,pasme/3; lbd) nga faqja.
- Në majë: kthim poshtë deri te hekuri poshtë.
- Poshtë: 2Ø16 të vazhdueshme, të ankoruara lbd në nyje.
- Stafat Ø8/10 në gjatësinë h nga faqja, pastaj Ø8/15–20.
- Paralajmërim kur lk/d > 7.

---

## 5. Tra i fshehur / tra i gjerë (në trashësinë e soletës)

Shumë i zakonshëm në Shqipëri.

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Gjerësia maksimale, element sizmik primar | bw ≤ min(bc + hw; 2bc) | EC8 5.4.1.2.1(3)P | ✓ [B6] |
| Hekuri lart jashtë kolonës | EC8-2004: "kryesisht brenda trupit", pa % për trarët e gjerë. Propozim: ≥ 75 % e hekurit lart brenda bc. | – | ◦ (75 % nuk u gjet në EC8-2004) |
| Shufrat jashtë bërthamës | ankorohen në traun tërthor ose në soletë. Trau tërthor kontrollohet për përdredhjen. | – | ◦ |
| Degët e stafave | st ≤ 0.75d ≤ 600 → për d = 25 cm: ≤ 19 cm. Disa stafa të mbyllura të mbivendosura në gjerësi. | EC2 9.2.2(8) | ✓* |
| Hapi në lcr | hw/4 → 6–7.5 cm për hw = 25–30 cm (DCM) | EC8 5.4.3.1.2(6)P | ✓ [B1] |
| Kodet kufizojnë gjerësinë | sepse vetëm një pjesë e gjerësisë punon në përkulje | – | ✓ [B23] |
| Shpimi | soleta rreth kolonës kontrollohet për shpim (perimetri 2d); kolonat e buzës dhe të qoshes janë kritike | EC2 6.4 | ◦ |
| Ulja | trau i cekët zakonisht vendoset nga ulja | EC2 7.4 | ◦ |

Në praktikë trau i fshehur si element sizmik primar del i vështirë (stafa çdo 6–7 cm, kufiri i gjerësisë). Shpesh tërmetin e marrin muret dhe trarët e fshehur janë elemente sekondare. ◦

**Si e bën pluginu:**
- Kur lartësia e traut = trashësia e soletës dhe bw > bc: modeli "tra i fshehur".
- Kur trau është primar sizmik, kontrollon bw ≤ min(bc + hw; 2bc). Ndryshe jep paralajmërim.
- Vendos ≥ 75 % të hekurit lart brenda bc; pjesa tjetër simetrike në dy anët.
- Stafat: stafa të mbyllura të mbivendosura, aq sa degët të jenë ≤ 0.75d (p.sh. 80 cm → 2 stafa të mbivendosura me 6 degë).
- Hapi në lcr = min(hw/4; …), zakonisht Ø8/7.
- Paralajmërim për shpimin te kolonat e buzës dhe për uljen.

---

## 6. Tra i lartë / tra-mur (l/h < 3)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Përkufizimi | hapësira < 3h | EC2 5.3.1(3) | ◦ |
| Rrjeta në çdo faqe | 0.1 % e Ac, por ≥ 150 mm²/m, në çdo faqe dhe në çdo drejtim | EC2 9.7(1) | ✓ [B14] |
| Hapi i rrjetës | ≤ min(2·bw; 300 mm) | EC2 9.7(2) | ✓ [B14] |
| Tirantet | ankorohen plotësisht në nyje: me kthim, me U ose me pajisje; ose me lbd midis nyjes dhe skajit | EC2 9.7(3) | ◦ |
| Llogaria | modeli tirant–shtyllë | EC2 6.5 | ◦ |
| Ngarkesa e varur poshtë | armaturë varëse vertikale deri lart | – | ◦ |

**Si e bën pluginu:**
- Kur Ln/h < 3: modeli "tra i lartë".
- Rrjetë Ø10/20 ose Ø12/20 në çdo faqe (≥ 0.1 % dhe ≥ 150 mm²/m; hapi ≤ min(2bw; 30 cm)).
- Vertikalet e rrjetës si stafa të mbyllura. Horizontalet mbyllen me U në skaje.
- Tiranti poshtë: shufrat kryesore në pjesën e poshtme, me U ose kthim mbi mbështetje.
- Paralajmërim: "kontrollo me tirant–shtyllë".

---

## 7. Tra dytësor mbi tra kryesor (mbështetje indirekte)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Kur është indirekte | kur fundi i traut të mbajtur është më afër fundit të traut mbajtës se h2: (h1 − h2) < h2 | FRILO / DIN | ✓ [B16] |
| Armatura varëse | stafa që rrethojnë hekurin kryesor të traut mbajtës, shtesë mbi stafat e prerjes | EC2 9.2.5(1)(2) | ✓ [B15, B16, B18] |
| Ku vendoset | në zonën e kryqëzimit; një pjesë mund të dalë jashtë saj, sipas Fig. 9.7. Figura ka përmasat ≤ h1/3, h1/2, h2/2, h2/3. | EC2 Fig. 9.7 | ✓ vetëm etiketat [B15]; ku shkon secila ◦ |
| Sa | As,var·fyd ≥ reaksioni VEd i traut të mbajtur (në anën e sigurt; modeli tirant–shtyllë jep më pak kur trau i mbajtur është lart) | – | ✓ modeli [B17]; vlera ◦ |
| Shufrat e traut dytësor | poshtë: kalojnë mbi shufrat poshtë të traut kryesor. Lart: kalojnë nën shufrat lart të kryesorit. | praktikë | ◦ |
| Ankorimi i shufrave poshtë | ≥ 25 % e hekurit të hapësirës; lbd pa efektin e shtypjes tërthore (α5 = 1) | EC2 9.2.1.4(3), Fig. 9.3 b) | ◦ |
| Trau dytësor dhe EC8 | trau që nuk lidhet me kolonë nuk është pjesë e kornizës; mjafton EC2 | – | ◦ |

**Si e bën pluginu:**
- Kur trau mbështetet te një tra tjetër, d i dytësorit ulet me Ø e kryesorit, lart dhe poshtë.
- Shton në traun kryesor stafa varëse të mbyllura Ø8/Ø10, me As = VEd/fyd. I vendos brenda gjerësisë b2 + 2·h2/3 (vlera më e vogël e figurës, në anën e sigurt). Etiketë "stafa varëse".
- Shufrat poshtë të dytësorit shkojnë deri te faqja e largët e kryesorit, minus shtresën. Kthim 90° lart kur lbd nuk mjafton.
- Dytësori armohet me EC2, por me stafa të mbyllura dhe grepa 135° si gjithë trarët.

---

## 8. Ndryshim lartësie ose gjerësie, fund i pjerrët (vutë), tra i pjerrët

| Situata | Si armohet | Burimi |
|---|---|---|
| Hap në fund (maja e njëjtë) | shufrat poshtë të pjesës së cekët dhe të pjesës së thellë nuk përkulen rreth qoshes së brendshme. Secila zgjatet lbd përtej kryqëzimit. Stafa të mbyllura të dendura te hapi ngrenë forcën. | praktikë ◦ |
| Hap lart (maja ndryshon) | njësoj: shufrat lart kryqëzohen dhe ankorohen me lbd; te pjesa e lartë kthehen poshtë | ◦ |
| Qoshja e brendshme (këndi i betonit > 180°) | asnjë shufër e tërhequr e përkulur rreth saj: shufra kërkon të drejtohet dhe shkul shtresën. Dy shufra të ndara që kryqëzohen; diagonale te qoshja. | ◦; diagonalja ✓ [B22] |
| Qoshja e jashtme | shufra përkulet me mandrinë (4Ø për Ø ≤ 16, 7Ø për Ø > 16) | EC2 8.3 ✓* |
| Ndryshim gjerësie | shufrat anësore të pjesës së gjerë ankorohen me lbd në pjesën e ngushtë, ose përkulen me pjerrësi ≤ 1:6 | praktikë ◦ |
| Vutë (fund i pjerrët te mbështetja) | hekuri poshtë i drejtë vazhdon. Një shufër e veçantë ndjek vutën dhe kryqëzohet te thyerja, me lbd. Stafat pingul me aksin, me lartësi të ndryshueshme. | ◦ |
| Tra i pjerrët (shkallë, çati) | shufrat paralel me aksin; stafat pingul me aksin. Në thyerje: shufrat e faqes së brendshme kryqëzohen, ato të faqes së jashtme vazhdojnë të përkulura. Stafa të dendura në thyerje. | ◦ |
| Forca tërthore në thyerje | merret me stafa | ◦ (kolonat: pjerrësi > 1:12 → stafat llogariten, EC2 9.5.3(5) ✓*) |

**Si e bën pluginu tani** (shih §0 "Trarët në kuota të ndryshme"): nyja 1:6 për hap ≤ 75 mm, ndarje me lbd ose kthim te faqja e largët, kryqëzim te faqja konkave, përkulje te konvekse, stafa pingul me aksin dhe stafa devijimi te thyerja. Ndryshimi i gjerësisë ankoron secilin tra me kthim në nyje.

**Plani fillestar (për vutën ende i pazbatuar):**
- Për çdo thyerje (lartësi, nivel, pjerrësi) gjen qoshen e brendshme.
- Atje ndan shufrat në dy copa që kryqëzohen me lbd (rrumbullakim 5 cm). Shton 3 stafa të mbyllura në 0.5h te thyerja.
- Në vutë përdor "stafa me përmasa të ndryshueshme" (`STAFAT_EUROKODI.md` nr. 23).

---

## 9. Tra me hapje (për instalimet)

| Rregulli | Vlera | Burimi |
|---|---|---|
| Kodi | EC2 nuk ka rregull të veçantë për hapjet e vogla në trarë. Udhëzimet vijnë nga literatura (Mansur, Tan). | ✓ [B21] |
| Vendi | jashtë zonave kritike (≥ max(lcr; h) nga faqja), mundësisht në 1/3 e mesme të hapësirës; qendra afër mesit të lartësisë | ◦ |
| Hapje "e vogël" | ≤ 0.25h–0.4h: llogaria e traut nuk ndryshon. Më e madhe → dy brezat llogariten veç (Vierendeel). | ◦ |
| Brezat sipër dhe poshtë | ≥ 0.25h dhe ≥ 100–150 mm | ◦ |
| Largësia midis hapjeve | ≥ 2 × përmasa e hapjes, ose ≥ h | ◦ |
| Shufrat rreth hapjes | sipër dhe poshtë 2Ø12 (rreth) / 2Ø14 (drejtkëndësh), të zgjatura lbd (≥ 50 cm) përtej hapjes; diagonale Ø12 te qoshet e hapjes drejtkëndëshe | ◦ |
| Stafat | stafat e ndërprera zëvendësohen nga të dyja anët, gjysma në çdo anë, brenda ≈ d/2 nga faqja e hapjes; stafa të vogla të mbyllura në breza | ✓ ideja "gjysma në çdo anë" (forum, për soletat) [B21]; vlerat ◦ |
| Gypi | gyp PVC i futur para betonimit; asnjë prerje e shufrave ose stafave | ◦ |

**Si e bën pluginu:**
- Lexon hapjet nga modeli. Kontrollon vendin dhe përmasën.
- Brenda lcr ose më e madhe se 0.4h: paralajmërim i kuq, "kërkon llogari".
- Vizaton 2 + 2 shufra rreth hapjes dhe 2 stafa shtesë në çdo anë.

---

## 10. Tra buze me përdredhje

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Stafat | të mbyllura, të ankoruara me mbivendosje ose grepa (Fig. 9.6), pingul me aksin; sizmikë: 135°/10Ø | EC2 9.2.3(1); EC8 5.6.1(2)P | ◦ / ✓* |
| Hapi i stafave | ≤ u/8; ≤ 9.2.2(6); ≤ përmasa më e vogël e seksionit | EC2 9.2.3(3) | ✓ [B19] |
| Gjatësoret e përdredhjes | një në çdo qoshe; të tjerat njëtrajtësisht në perimetrin e brendshëm, çdo ≤ 350 mm | EC2 9.2.3(4) | ✓ [B19] |
| Sasia | AslT = TEd·uk·cotθ/(2·Ak·fyd) | EC2 6.3.2(3) | ✓ [B20] |
| Përdredhje nga përputhja (soleta rrotullohet) | mund të neglizhohet në ULS, por vihet armatura minimale | EC2 6.3.1(2) | ◦ |
| Tra 30×50 | u = 1600 mm → hapi ≤ 200 mm. Lart–poshtë ≈ 40 cm > 35 cm → një shufër anësore në mes të çdo faqeje. | llogaritje e jona | ◦ |

**Si e bën pluginu:**
- Kur MIDAS jep TEd të rëndësishëm, ose kur trau është në buzë të soletës, shton Ø12 anësore në çdo faqe, çdo ≤ 30 cm.
- Stafat Ø8 me hap ≤ u/8.
- Gjatësoret e përdredhjes ankorohen me lbd në kolonë.

---

## 11. Tra i lakuar në plan

| Rregulli | Vlera | Burimi |
|---|---|---|
| Forca radiale | një shufër me forcë Fs në rreze R shtyn me q = Fs/R për njësi gjatësie. Shufra e tërhequr shtyn drejt qendrës së lakimit (kërkon të drejtohet). Shufra e shtypur shtyn jashtë. | ◦ |
| Stafat | degët horizontale të stafave të mbyllura e marrin forcën radiale: Asw/s ≥ ΣFs/(R·fyd), shtesë mbi prerjen | ◦ |
| Përdredhja | trau i lakuar ka gjithmonë përdredhje (ngarkesa nuk bie mbi kordë) → stafa të mbyllura dhe gjatësore në perimetër si te §10 | ◦ |
| Shufrat | përkulen në rreze: me R të madhe në vend, me R të vogël në punishte | ◦ |
| Stafat në plan | radiale (pingul me aksin); hapi matet në aksin e traut dhe kontrollohet në faqen e jashtme | ◦ |

**Si e bën pluginu:** vizaton shufrat si harqe me rreze R dhe stafat radiale. Kontrollon Asw/s për forcën radiale dhe për përdredhjen. Paralajmërim kur forca radiale kërkon më shumë se stafat e prerjes.

---

## 12. Tra transferues (mban kolonë)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Zona kritike | 2hw nga çdo anë e kolonës së mbajtur | EC8 5.4.3.1.2(2) | ◦ |
| Rregullsia | kolona e ndërprerë e bën ndërtesën të parregullt në lartësi | EC8 4.2.3.3 | ◦ (shih MURET §7) |
| Forcat | forcë aksiale e madhe dhe moment nga kolona; projektim me kapacitet ose me forca të rritura | – | ◦ |
| Lartësia | e madhe; kur Ln/h < 3 → §6 (tirant–shtyllë) | EC2 5.3.1(3) | ◦ |
| Shufrat e kolonës sipër | futen deri te fundi i traut (mbi hekurin poshtë), me kthim 90° dhe lbd | praktikë | ◦ |
| Stafat | të dendura nën kolonë dhe në 2hw; stafa me shumë degë | – | ◦ |
| Varëse | duhen vetëm kur ngarkesa hyn nga poshtë (kolonë e varur, tra që lidhet poshtë) | – | ◦ |
| Shtypja lokale | kontrollohet nën kolonë | EC2 6.7 | ◦ |

**Si e bën pluginu (dhjetor 2026):**
- **Njohja** (`Beams.PlantedOn`, `BeamLine.Planted`). Kolona njihet kur fundi i saj bie në majë të traut (±150 mm), brenda B/2 + 50 nga aksi, pa kolonë, mur ose themel poshtë, dhe jo te një mbështetje. Muri njihet kur është paralel me traun dhe trau e mban në të paktën gjysmën e gjatësisë (`Beams.CarrierBeam`). Muri merr traun si bazë (`WallStack.OnBeam`), kolona si "tra transferues" (`ColumnStack.OnTransferBeam`).
- **Ankerat:**
  - Shufrat e kolonës dhe vertikalet e murit zbresin deri mbi hekurin poshtë të traut: fundi i traut + c + Øst + Ømax i traut + Ø/2.
  - Këmba e kolonës shtrihet përgjatë aksit të traut, larg qendrës, dhe nuk del nga gjerësia e traut. Këmba e murit kthehet nga brendia e traut, brenda stafave; kur nuk ka vend për 4Ø, shufra mbetet e drejtë.
  - Muri mbi tra nuk ka kunjë (kicker).
- **Stafat e traut** (`BeamDetailer`, zona "K"):
  - Hapi kritik në gjatësinë e elementit + h nga secila anë.
  - Kur kjo zonë bie afër zonës së dendur te kolona (< 3 hapa mesi), të dyja bashkohen dhe nuk mbeten copa të shkurtra mesi ndërmjet tyre.
  - Kur MIDAS nuk jep Asw, hapi del nga NEd e elementit: VEd = N·max(a, L − a)/L, Asw/s ≥ VEd/(0.9d·fywd) me cotθ = 1.
- **Mbivendosjet:** mbivendosja sipër në mes të hapësirës zhvendoset anash kolonës (≥ l0/2 + 0.2·ln nga faqet). Poshtë copat mbivendosen gjithmonë te mbështetjet. Nën murin e gjatë mbivendosja sipër lejohet, sepse aty betoni është i shtypur dhe muri vazhdon sipër.
- **Kontrolli:**
  - Te trau: "Stafa të dendura nën …", "Pa mbivendosje të shufrave kryesore nën …", "Gjerësia e traut nën … ≥ t", "Asw/s nga NEd" (kur MIDAS nuk jep Asw), dhe shënimi EC8 4.2.3.3 për parregullsinë.
  - Te kolona: "Ankorimi në traun transferues".
  - Te muri: "Ankerat në traun … (muri mbi tra)".
- **Fleta K-B:**
  - Pamja vizaton cungun e kolonës ose të murit mbi tra (hatch, me ndërprerje sipër) dhe ankerat e tij që zbresin deri poshtë, me etiketën "K 40x40 MBI TRA".
  - Prerja e mesit kalon nëpër elementin dhe tregon ankerat me këmbë ("K 40x40 – ankerat Ø18 deri te hekuri poshtë").
  - Fleta merr shënimin "Kolonat / muret mbi tra …".
- **Varëset nuk vihen:** kolona dhe muri e japin ngarkesën nga sipër, me shtypje. Varëset duhen vetëm kur ngarkesa hyn nga poshtë (§7).
- **Kujdes, nuk janë bërë:** kontrolli tirant–shtyllë kur Ln/h < 3 (§6), shtypja lokale EC2 6.7, dhe projektimi me kapacitet i traut dhe i kolonave që e mbajnë. MIDAS duhet t'i japë forcat; kontrolli vetëm i shënon.

---

## 13. Skaj i prerë (dapped end) dhe tra mbi konsolë

| Situata | Si armohet | Burimi |
|---|---|---|
| Skaj i prerë (half joint) | Llogaritet me tirant–shtyllë. Stafa varëse vertikale të mbyllura menjëherë pas qoshes së brendshme, për gjithë reaksionin. U horizontale në "hundë", të ankoruara lbd në traun e plotë. Shufra diagonale te qoshja e brendshme: pa to çarjet dalin deri 6 herë më të gjera. | EC2 6.5, 10.9.4.6 ◦; diagonalja ✓ [B22] |
| Tra mbi konsolë (korbel) | Konsola llogaritet me tirant–shtyllë. Tiranti lart me U ose me shufër tërthore të salduar. Stafa horizontale të mbyllura. Mbështetje elastomerike. | EC2 6.5, Aneksi J.3 ◦ |

**Si e bën pluginu:** vetëm paralajmërim dhe një skicë tip. Armimi bëhet me dorë.

---

## 14. Trarë lidhës dhe arkitrat në mure

Shih `MURET_MODELET.md` §4. Arkitrat dhe trarët lidhës armohen nga moduli i mureve. DCH: kafaz diagonal X sipas EC8 5.5.3.5, përveç kur VEd ≤ fctd·bw·d ose l/h ≥ 3.

---

## 15. Trarë lidhës të themelit (më vonë)

| Rregulli | Vlera | Neni | Burimi |
|---|---|---|---|
| Forca aksiale | ±0.3·α·S·NEd (truall B), ±0.4 (C), ±0.6 (D); NEd = mesatarja e elementeve vertikale që lidh | EN 1998-5 5.4.1.2 | ◦ |
| Përmasat minimale | bw ≥ 0.25 m; h ≥ 0.4 m (≤ 3 kate), ≥ 0.5 m (≥ 4 kate) | EN 1998-5 5.4.1.2 | ◦ |
| Hekuri | ρ ≥ 0.4 % lart dhe poshtë, në gjithë gjatësinë | EN 1998-5 5.4.1.2 | ◦ |

**Si e bën pluginu (më vonë):** tra drejtkëndësh me shufra simetrike lart dhe poshtë (≥ 0.4 %), stafa të mbyllura Ø8/15–20, kthim në themel, α6 = 1.5.

---

## 16. Fleta e armimit të trarëve

Praktika evropiane dhe ballkanike; ◦ përveç kur shënohet ndryshe.

1. **Pamja (elevacioni)** 1:50 (1:25 për trarë të shkurtër): akset me emrat, kolonat në prerje, soleta me vijë, kuotat aks–aks dhe drita, niveli.
2. **Shufrat** vizatohen të ndara, sipër dhe poshtë traut, çdo pozicion me etiketë "n Ød L=…" (p.sh. "3Ø16 L=1185"). Kthimet kuotohen (p.sh. 45).
3. **Kuotat:** gjatësitë e shtesave nga aksi, vendi dhe gjatësia e mbivendosjeve (l0), gjatësitë e kthimeve.
4. **Stafat:** zonat me vijë kuote dhe etiketë, p.sh. "St Ø8/10" në lcr dhe "St Ø8/20" në mes, me numrin e stafave në çdo zonë ("6 St Ø8/10 | 12 St Ø8/20 | 6 St Ø8/10").
5. **Prerjet:** shenjat 1–1, 2–2 te mbështetjet dhe në mes. Prerjet 1:20 ose 1:25, me shufrat, formën e stafës me përmasa dhe shtresën mbrojtëse.
6. **Trau i gjatë ndahet në rreshta.** Çdo rresht mbulon pjesën midis dy akseve të zgjedhura ("çdo dy akse"). Rreshtat vendosen njëri poshtë tjetrit derisa të plotësohet trau. Aksi i ndarjes përsëritet në fillim të rreshtit tjetër. Shufrat që kalojnë ndarjen shënohen "vazhdon". (praktikë VAEKU / Objekti D)
7. **Tabela e hekurit:** Poz | Ø | forma (skicë me përmasa) | L (cm) | copë | gjatësia gjithsej | pesha. Përmbledhja sipas Ø (kg) dhe pesha gjithsej.
8. **Shënimet:** betoni, çeliku, shtresa mbrojtëse, l0 tip për çdo Ø, grepa 135°/10Ø, mbivendosjet jashtë zonave kritike.
9. **Emërtimi:** sipas katit dhe aksit (p.sh. T-1-A/1–5). Trarët e njëjtë grupohen në një vizatim me "× n".

**Si e bën pluginu:** nxjerr fletën me pikat 1–9 dhe me ngjyrat dhe kartushin tonë. Shkalla e pamjes zgjidhet që rreshti të hyjë në gjerësinë e fletës.

**Fleta mbushet** (Urimi: "del nje flet me nje tra te vogel dhe rrin bosh"): trarët me radhë hyjnë në tri kolonat (pamjet | prerjet | tabelat) sa nxënë. Trau që
nuk hyn më aty vendoset i plotë në vendin bosh që mbetet: pamja me prerjet në krah ose nën të si një bllok, tabela e elementeve me përmbledhjen e vet nën të, me të
njëjtin numërim prerjesh dhe një vendndodhje të përbashkët (`BeamSheet.Tuck`). Fleta nuk zmadhohet dhe trarët e tjerë nuk lëvizin. Kur fleta ka një përmbledhje të
përbashkët, ajo e mban edhe këtë tra. Kur fleta A2 mbetet gjysmë bosh (blloqet zënë nën 60 % të fushës), provohet A1 me trarët pasues dhe mbahet vetëm kur del më e
mbushur, p.sh. trarë me tri hapësira: tre në një A1, jo secili në një A2 bosh përgjysmë. Formati që zgjidhet me dorë ose te rregulli RF-05 nuk zmadhohet.

---

## 16b. Trau pa forca nga analiza (rregulli RT-22)

Projekti i sapo nxjerrë nga Revit-i nuk ka forca. Më parë trarët armoheshin vetëm me minimumin dhe kontrolli thoshte "kalon"; tani:

- Trarët e katit llogariten si grilë mbi kolonat dhe muret (`BeamGravity`), me ngarkesën e soletës te trau më i afërt, muret mbi tra dhe kolonat që
  mbillen mbi të (N nga katet sipër). Kombinimi 1.35·G + 1.5·Q, me Q në të gjitha fushat dhe në fushat një po, një jo.
- Armimi, stafat dhe dendësimi zgjidhen nga këto forca. Te kontrolli shkruhet "vlerësim" dhe rreshti "Forcat e traut: vlerësim nga ngarkesat
  vertikale, pa tërmet". Tërmeti nuk hyn te momentet; prerja nga kapaciteti llogaritet gjithmonë (EC8 5.4.2.2).
- Forcat e MIDAS-it e zëvendësojnë vlerësimin sapo merren. `kontrolli.txt` dhe raporti thonë sa elemente janë ende pa forca nga analiza.
- Rregulli fiket te Rregullat → RT-22; atëherë mbetet vetëm hekuri minimal dhe kontrolli e thotë.

## 17. Kujdes: ku mund të gabojë pluginu

- **2Ø14 në gjithë traun është rregull DCH**, jo DCM. DCM kërkon vetëm ρmin = 0.5·fctm/fyk (2Ø14 nuk e plotëson për 30×50 me C25/30).
- **ρmax në zonën kritike është i ngushtë:** ρ − ρ′ ≈ 0.3–0.5 % për C25/30. Hekuri i soletës brenda beff numërohet te ρ.
- **dbL/hc:** Ø20 nuk kalon nëpër kolonë të brendshme 50 cm në DCM me C25/30 (hc ≥ 52 cm me νd = 0.1; 56 cm me νd = 0). Në DCH edhe Ø16 kërkon hc ≥ 55 cm.
- **10Ø te mbështetja e ndërmjetme** është rregull për rëndesën. Në traun sizmik hekuri poshtë vazhdon ose ankorohet plotësisht.
- **Stafat në mbivendosje:** s ≤ min(bw/4; 100) → 7.5 cm për tra 30 cm.
- **l0 i shufrave lart** është ×1.43 (ngjitje e dobët). Me α6 = 1.5: Ø16, C25/30 → ≈ 1.40 m.
- **lcr matet nga faqja e kolonës**, jo nga aksi.
- **Prerja nga kapaciteti** përdor hekurin e vënë realisht, jo atë të kërkuar nga llogaria.
- **Armatura varëse** te trarët dytësorë është shtesë mbi stafat e prerjes.
- **Qoshet e brendshme:** shufrat e tërhequra nuk përkulen rreth tyre.
- **Kthimet në nyjen e jashtme:** praktika e studios thotë "45 cm poshtë". Për shufrat poshtë propozohet kthimi lart, brenda nyjes. Duhet konfirmuar me Urimin.

---

## Burimet

Asnjë faqe nuk u hap direkt. Përmbajtja u lexua nga pjesët që jep motori i kërkimit.

**EC8: tekst dhe shënime**
- [B1] CalcpadCE – reinforced concrete seismic detailing (tra DCM): https://imartincei.github.io/CalcpadCE/examples/reinforced-concrete-seismic-detailing.html
- [B2] Uniwa – rregullat e dimensionimit EC8 (tabela e trarëve dhe e nyjeve): https://eclass.uniwa.gr/modules/document/file.php/PEY118/Kanones%20diastasiologisis%20EC8%20POLY%20KALO.pdf
- [B3] Fardis – Chapter 5, detailed seismic design of concrete buildings (Patras): https://eclass.upatras.gr/modules/document/file.php/CIV1516/Chapter%205_seismic%20design%20of%20rc%20buildings%20to%20ec8%20Notes%20MNFardis.pdf
- [B4] Fardis – EC8, JRC Lisbon 2011 (S4): https://eurocodes.jrc.ec.europa.eu/sites/default/files/2022-06/S4_EC8-Lisbon_M%20FARDIS.pdf
- [B5] EN 1998-1:2004 (tekst, vdoc.pub): https://vdoc.pub/documents/en-1998-1-2004-eurocode-8-design-of-structures-for-earthquake-resistance-part-1-general-rules-seismic-actions-and-rules-for-buildings-bs-en-1998-1-2004-29cij48nf2dg
- [B6] Seismic Design of Buildings to Eurocode 8 (vdoc.pub): https://vdoc.pub/documents/seismic-design-of-buildings-to-eurocode-8-448pc9u4ejh0
- [B23] Gómez-Martínez et al. – trarët e gjerë (Bristol / UPV): https://research-information.bris.ac.uk/ws/files/65647997/G_mez_Mart_nez_et_al_POST_print.pdf

**EC2: udhëzues dhe shënime**
- [B7] Practical Design to Eurocode 2 – Lecture 7, Detailing (SlideShare): https://www.slideshare.net/slideshow/lecture7detailingphga1rev102nov16printpptx/266801852
- [B8] The Concrete Centre – Lecture 9, Detailing: https://concretecentre.com/TCC/media/TCCMediaLibrary/PDF%20attachments/Lecture-9-Detailing-PHG-A1-Rev-12-16-Nov-17.pdf
- [B9] Eurocode Applied – anchorage and lap length table: https://cdn.eurocodeapplied.com/design/en1992/anchorage-and-lap-length-table
- [B10] The Concrete Centre – Eurocode 2, Detailing (Fig. 8, rregullat e thjeshta): https://concretecentre.com/Codes/Eurocode-2/Detailing.aspx
- [B11] Cairns – Comparing detailing provisions in EC2 & BS 8110 (ndërprerja e shufrave): https://researchportal.hw.ac.uk/en/publications/comparing-reinforcement-detailing-provisions-in-ec-2-amp-bs-8110--2/
- [B12] Haavisto et al. 2023 – mbivendosjet pas rrjedhjes së shufrave: https://trepo.tuni.fi/bitstream/10024/147039/1/Structural_Concrete_2023_Haavisto_Behavior_of_lap_splices_in_reinforced_concrete_beams_after_bar_yielding.pdf
- [B13] Tekla – Flanged concrete beams (beff): https://support.tekla.com/doc/tekla-structural-designer/2021/chb_flangedconcretebeams
- [B14] Dlubal – deep beams, armatura minimale: https://dlubal.com/en/support-and-learning/support/knowledge-base/001685 dhe https://dlubal.com/en/downloads-and-information/documents/online-manuals/rf-concrete-surfaces/004706
- [B19] GeoStru – torsion check (EC2 9.2.3): https://help.geostru.eu/rcsec/en/torsion_check.htm
- [B20] Tekla – additional reinforcement for torsion (EC2): https://support.tekla.com/topic/en/62065/72222/GUID-3A103DAD-D5C7-45D3-AAA3-404298D06C08

**Mbështetja indirekte, hapjet, qoshet**
- [B15] mb-news 2/2018 – Aufhängebewehrung, Bild 9.7: https://v12.mbaec.de/fileadmin/documents/mb-news/2018/mb-news_02-18_S387de.pdf
- [B16] FRILO – manual (mbështetja indirekte): https://www.frilo.eu/wp-content/uploads/DE/Manuals/tb-bia.pdf
- [B17] SciELO – design of indirect supports in RC beams: https://www.scielo.br/j/riem/a/bNfwCFNCnGvT3kfDzTZPXTk/?lang=en
- [B18] Structural Guide – hanger reinforcement: https://www.structuralguide.com/hanger-reinforcement-bars/
- [B21] Eng-Tips – hapje të vogla rrethore në trarë: https://www.eng-tips.com/threads/small-circular-horizontal-openings-in-reinforced-concrete-beams.463773 dhe shufrat rreth hapjeve: https://www.eng-tips.com/threads/trimmer-bars-for-large-slab-openings.529022
- [B22] Brunel – half-joint beams (diagonalet te qoshja e brendshme): https://bura.brunel.ac.uk/bitstream/2438/16107/1/Fulltext.pdf

**Dokumentet e pluginit**
- `docs/STAFAT_EUROKODI.md` (rregullat ✓* të stafave dhe të mbivendosjes EC8 5.6.3)
- `docs/KOLONAT_MODELET.md` (nyjet, kolona e fortë – tra i dobët)
- `docs/MURET_MODELET.md` (arkitrat, trarët lidhës, mbivendosja, shtresa mbrojtëse)
