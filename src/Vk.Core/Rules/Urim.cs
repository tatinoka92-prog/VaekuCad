namespace Vk.Core.Rules;

/// <summary>
/// Rregullat e armimit të VAEKU (Urim) sipas EN 1992-1-1 / EN 1998-1 dhe mënyrës së ndërtimit në Shqipëri.
/// Mund të mbishkruhen me vk_rregullat.json pranë vk_cad.json.
/// </summary>
public sealed class Urim
{
    public static Urim Default { get; } = new();

    // ---- materialet dhe klasa sizmike (merren nga projekti nëse nuk jepen) ----
    public string? Concrete { get; set; }
    public string? Steel { get; set; }
    /// <summary>Klasa e duktilitetit EC8 (DCM zakonisht në Shqipëri; DCH për ndërtesa të rëndësishme).</summary>
    public Ductility Class { get; set; } = Ductility.DCM;

    // ---- diametrat: pak diametra ----
    public int[] ColumnDia { get; set; } = { 18, 20, 22 };
    /// <summary>Diametrat rezervë kur 18/20/22 nuk mjaftojnë (seksione të ngarkuara).</summary>
    public int[] ColumnDiaExtra { get; set; } = { 25, 28 };
    public int[] BeamDia { get; set; } = { 16, 18, 20 };
    /// <summary>
    /// Ø gjatësor i trarëve që provohet i pari (Urimi, raporti dhjetor 2026: "nuk dua hekur 16 në trarë", Ø20). Më i vogël merret vetëm
    /// kur kolona është e ngushtë për të (EC8 5.6.2.2). 0 = më i vogli nga <see cref="BeamDia"/> që mjafton.
    /// </summary>
    public int BeamDiaMain { get; set; } = 20;
    public int[] WallEndDia { get; set; } = { 16, 18, 20 };
    public int WallBodyDia { get; set; } = 12;
    public int StirrupDia { get; set; } = 8;

    // ---- kolonat ----
    /// <summary>
    /// 0 = mbivendosja sipas EC2 8.7.3 (α6 = LapAlpha6). Vlerë &gt; 0 = mbivendosje fikse ×Ø (p.sh. 50).
    /// </summary>
    public double LapFactor { get; set; } = 0;
    /// <summary>α6 i EC2 Tab. 8.3: 1.5 kur të gjitha shufrat mbivendosen në një prerje (kolonat për kat).</summary>
    public double LapAlpha6 { get; set; } = 1.5;
    /// <summary>Pjerrësia e kthesës 1:6 (zhvendosja × 6 = lartësia e kthesës), EC2 9.5.3(4).</summary>
    public double CrankSlope { get; set; } = 6;
    /// <summary>Kthesa mbaron kaq poshtë kuotës së soletës (mm).</summary>
    public double CrankBelowFloor { get; set; } = 50;
    /// <summary>Gjatësia e shufrës në treg (Shqipëri: 12 m).</summary>
    public double StockLength { get; set; } = 12000;
    public double MaxBarLength { get; set; } = 12000;
    /// <summary>EC8 5.4.3.2.2(1): 1% ≤ ρ ≤ 4%.</summary>
    public double RhoMinColumn { get; set; } = 0.01;
    public double RhoMaxColumn { get; set; } = 0.04;
    /// <summary>
    /// Analiza e kolonës nga forcat e MIDAS-it (EC2 5.8.3.2): l0 = faktori × lartësia e lirë. 1.0 në anën e sigurt për kolonat e mbajtura
    /// (0.5…1.0); &gt; 1 për kornizat e lëvizshme.
    /// </summary>
    public double ColumnL0Factor { get; set; } = 1.0;
    /// <summary>Koeficienti efektiv i rrëshqitjes φef (EC2 5.8.4) për λlim dhe kurbaturën nominale.</summary>
    public double ColumnPhiEf { get; set; } = 1.0;
    /// <summary>Kornizë e lëvizshme (pa mure/bërthamë që e mbajnë): C = 0.7 te λlim (EC2 5.8.3.1(1)).</summary>
    public bool ColumnSway { get; set; }
    /// <summary>Largësia maksimale ndërmjet shufrave gjatësore (kufizohet edhe nga EC8: 200 DCM / 150 DCH).</summary>
    public double ColumnBarMaxSpacing { get; set; } = 200;
    /// <summary>EC2 8.2: hapësira e lirë ≥ max(Ø, dg + 5, 20); dg = 20 mm.</summary>
    public double MinClearSpacing { get; set; } = 25;
    /// <summary>EC8 5.4.3.2.2(2)P: të paktën një shufër e ndërmjetme në çdo faqe → ≥ 3 shufra për faqe.</summary>
    public int MinBarsPerFace { get; set; } = 3;
    /// <summary>Këmba e shufrave në themel: max(15Ø, kjo vlerë), rrumbullakosur 50 mm.</summary>
    public double FootMin { get; set; } = 300;
    /// <summary>Kthimi në majë të kolonës së fundit: max(15Ø, kjo vlerë).</summary>
    public double TopHookMin { get; set; } = 300;
    /// <summary>
    /// Hapi i gjatësive (mm): mbivendosja, këmba, kthimi dhe gjatësia e plotë e çdo shufre e stafe dalin shumëfish i tij
    /// (Urimi: 50 → 420, 425, 430 cm, jo 421 apo 432).
    /// </summary>
    public double LengthStep { get; set; } = 50;

    // ---- stafat: vetëm të mbyllura, grep 135° ----
    public double StirrupHookFactor { get; set; } = 10;   // EC8 5.6.1: 10 dbw
    public double StirrupHookMin { get; set; } = 70;
    /// <summary>Kufiri praktik i hapit në zonën kritike (EC8 DCM: 175; DCH: 125).</summary>
    public double StirrupCritMax { get; set; } = 175;
    /// <summary>Kufiri praktik i hapit jashtë zonës kritike (EC2 9.5.3: ≤ min(20Ø, b, 400)).</summary>
    public double StirrupNormalMax { get; set; } = 200;
    public double SpacingStep { get; set; } = 25;
    /// <summary>Stafa e parë kaq larg soletës/themelit (EC8: ≤ 50 mm).</summary>
    public double FirstStirrup { get; set; } = 50;
    /// <summary>αcc i EC2 3.1.6 (Aneksi Kombëtar; rekomanduar 1.0).</summary>
    public double AlphaCc { get; set; } = 1.0;

    // ---- kolonat çelik–beton (EN 1994-1-1) ----
    /// <summary>Klasa e çelikut të profileve kur Revit nuk e jep.</summary>
    public string ProfileSteel { get; set; } = "S355";
    /// <summary>γM0 i EN 1993-1-1 6.1 (rekomanduar 1.0).</summary>
    public double GammaM0 { get; set; } = 1.0;

    // ---- sizmika (EC8) ----
    /// <summary>q0 bazë (EC8 Tab. 5.1); 0 = korniza shumëkatëshe shumëhapëshe: 3.0·1.3 = 3.9 DCM, 4.5·1.3 = 5.85 DCH.</summary>
    public double Q0 { get; set; } = 0;
    /// <summary>Perioda T1 e ndërtesës dhe TC e spektrit (s); T1 = 0 → μφ = 2q0 − 1 (T1 ≥ TC).</summary>
    public double T1 { get; set; } = 0;
    public double Tc { get; set; } = 0.5;
    /// <summary>Kolonat rrethore me spirale në vend të rrathëve (përndryshe vetëm kur tipi përmban "spiral" ose VKHEKUR "SP Ø8/7.5").</summary>
    public bool Spiral { get; set; } = false;
    /// <summary>Tabela e hekurit me kolonën "Kodi" (kodi i formës BS 8666). Si parazgjedhje jo (fletët si Union Bank).</summary>
    public bool ShapeCodes { get; set; } = false;
    /// <summary>Spirat e sheshta shtesë në çdo skaj të spirales (ankorimi, praktikë / EC2 8.5).</summary>
    public double SpiralEndTurns { get; set; } = 1.5;
    /// <summary>Kontrolli kolonë e fortë – tra i dobët ΣMRc ≥ 1.3·ΣMRb (EC8 4.4.2.3(4)).</summary>
    public bool StrongColumn { get; set; } = true;
    /// <summary>ΣMRb i nyjes numëron edhe hekurin sipër të soletës brenda beff (EC8 5.2.3.3(3), 5.4.3.1.1(3)); shih <see cref="SlabFlange"/>.</summary>
    public bool SlabInMRb { get; set; } = true;

    // ---- kapiteli (soleta pa trarë) ----
    /// <summary>Shufrat e pjerrëta të kapitelit: Ø dhe hapi maksimal sipas perimetrit të sipërm.</summary>
    public int CapitalDia { get; set; } = 12;
    public double CapitalBarSpacing { get; set; } = 200;
    /// <summary>Hapi i stafave me përmasa të ndryshueshme në kapitel.</summary>
    public double CapitalHoopSpacing { get; set; } = 150;

    // ---- muret (docs/MURET_MODELET.md) ----
    /// <summary>Hapi i vertikaleve dhe i horizontaleve të trupit (mm); kufizohet nga min(3t, 400) EC2 dhe 250 DCH.</summary>
    public double WallBodySpacing { get; set; } = 200;
    /// <summary>Ø i trupit për mure të holla (t ≤ 200 mm).</summary>
    public int WallThinDia { get; set; } = 10;
    /// <summary>Hapi maksimal i shufrave të elementit skajor (mm).</summary>
    public double WallEndBarSpacing { get; set; } = 150;
    /// <summary>
    /// Bashkimet e mureve (T, +) armohen si koloncina: muri që kalon merr te takimi shufrat e skajit dhe stafat e mbyllura,
    /// si qoshet (L) dhe skajet. Krahu më i vogël i koloncinës përtej faqes së murit tjetër (mm).
    /// </summary>
    public bool WallJointColumns { get; set; } = true;
    /// <summary>
    /// Rregulli i Urimit: ku muri takon kolonë nuk bën koloncinë, sepse skajin e mban kolona; horizontalet hyjnë në kolonë deri te faqja e
    /// përtejme. Koloncinat mbeten te skajet e lira, te qoshet, L, T, + dhe te çdo thyerje pa kolonë.
    /// </summary>
    public bool WallColumnEnds { get; set; } = true;
    public double WallJointArm { get; set; } = 150;
    /// <summary>EC8 5.4.3.4.2(8): ρ ≥ 0.5% në elementin skajor.</summary>
    public double RhoWallBoundary { get; set; } = 0.005;
    /// <summary>Stafat e skajit jashtë hcr (mm).</summary>
    public double WallHoopNormal { get; set; } = 200;
    /// <summary>Lidhëset e mbyllura të trupit: Ø dhe rrjeta (shumëfish i hapit të trupit ≈ 400 mm → ≥ 4 copë/m²).</summary>
    public int WallLinkDia { get; set; } = 8;
    public double WallLinkGrid { get; set; } = 400;
    /// <summary>Kapëset U te maja dhe te skajet e lira: Ø dhe gjatësia e krahut (0 = mbivendosja l0).</summary>
    public int WallCapDia { get; set; } = 12;
    public double WallCapLeg { get; set; } = 0;
    /// <summary>Hekuri rreth hapjeve: Ø i shufrave anësore dhe i diagonaleve, numri për faqe.</summary>
    public int OpeningBarDia { get; set; } = 16;
    public int OpeningDiagDia { get; set; } = 12;
    /// <summary>Arkitra: Ø i shufrave lart/poshtë, numri për shtresë dhe hapi i stafave (mm).</summary>
    public int LintelDia { get; set; } = 16;
    public int LintelBars { get; set; } = 2;
    /// <summary>Sa nga prerja e tërmetit e një arkitre mund t'u kalojë arkitrave të kateve të tjera kur ajo nuk përballon dot vetë (EC8 5.4.2.4(3): deri 20%); 0 = jo.</summary>
    public double LintelShare { get; set; } = 0.20;
    public double LintelStirrupSpacing { get; set; } = 100;
    /// <summary>
    /// Opsion (jo i parazgjedhur): horizontalet e mureve sizmike si stafa të mbyllura për çdo krah muri; kur stafa
    /// del &gt; 12 m, dy U (një për faqe). Urimi: horizontalet në trup janë shufra shpërndarëse; stafat e mbyllura
    /// vihen vetëm te takimet e mureve dhe te skajet (elementet skajore), prandaj false.
    /// </summary>
    public bool WallHorHoops { get; set; } = false;
    /// <summary>
    /// Objekti D (K-11…K-16): horizontalet e mureve sizmike janë shufra të drejta deri te faqja e skajit/qoshes,
    /// të thyera (1:5) brenda stafave të elementit skajor; pa kapëse U dhe pa L kur skaji ka element skajor.
    /// </summary>
    public bool WallHorCrank { get; set; } = true;
    /// <summary>
    /// Urimi (dhjetor 2026): vertikalet e mureve kat për kat si te kolonat – çdo shufër del l0 mbi soletë dhe aty fillon
    /// shufra e katit sipër; asnjë mbivendosje në mes të murit. True = opsioni i Objektit D: vertikalet e mureve sizmike
    /// në grupe të zhvendosura (skajet alternojnë, trupi grup më vete), copa me gjatësi pjesëtues të 12 m: e para sipas
    /// grupit (WallVertFirst), të mesmet WallVertPiece.
    /// </summary>
    public bool WallVertStagger { get; set; } = false;
    public int[] WallVertFirst { get; set; } = { 3000, 4000, 4000 };
    public double WallVertPiece { get; set; } = 6000;
    /// <summary>Objekti D: stafat e skajeve jashtë zonës kritike dendësohen pranë soletave (s/2 në max(hlir/4, WallHoopEndMin)).</summary>
    public bool WallHoopEnds { get; set; } = true;
    /// <summary>Objekti D (K-15): prerjet e kafazit me horizontalet dhe skicat e stafave rreth prerjes, pranë vendit ku vihen.</summary>
    public bool WallCoreAround { get; set; } = true;
    /// <summary>
    /// Urimi: prerjet e mureve dhe të kafazit një për çdo kat (hekurat mund të ndryshojnë nga kati në kat), jo të bashkuara
    /// si "KATI 1 ÷ KATI 3". Muret e bazamentit kanë fletën e tyre tip.
    /// </summary>
    public bool WallSectionEveryStorey { get; set; } = true;
    /// <summary>Urimi: prerjet e kolonës një për çdo kat, secila te kuota e katit të vet, jo të bashkuara.</summary>
    public bool ColumnSectionEveryStorey { get; set; } = true;
    /// <summary>
    /// Urimi (dhjetor 2026): vertikalet e kolonës kat për kat – çdo shufër del l0 (≈ 1 m, 100–110 cm) mbi soletë dhe aty
    /// fillon shufra e katit sipër; asnjë mbivendosje apo përthyerje në mes të kolonës. True = opsioni i Objektit D (K-08):
    /// dy grupe të zhvendosura ○ ◐ me copa të gjata dhe mbivendosje në mes të katit (grupet në kate të ndryshme).
    /// </summary>
    public bool ColumnVertStagger { get; set; } = false;

    // ---- trarët (Urimi, dhjetor 2026: mënyra e Objektit D) ----
    /// <summary>Sa hapësira mbulon një copë e hekurit vazhdues ("çdo dy akse"); kur copa del &gt; 12 m, një hapësirë.</summary>
    public int BeamPieceSpans { get; set; } = 2;
    /// <summary>
    /// Fleta e trarëve (Urimi, si Objekti D K.30/K.31): pamja e trarit rri majtas me jo më shumë se kaq hapësira në një
    /// rresht; pjesa tjetër vazhdon në rreshtin poshtë. Prerjet dhe specifikimi i stafave në mes, tabelat djathtas.
    /// </summary>
    public int BeamRowSpans { get; set; } = 2;
    /// <summary>Modeli analitik: aksi i traut ose murit deri kaq larg nyjes së kolonës çohet te nyja; mbi këtë bëhet lidhje e ngurtë (mm).</summary>
    public double AnalyticMerge { get; set; } = 50;
    /// <summary>Skaji i lirë i traut që mbaron deri kaq (mm) para një mbështetjeje: programi pyet a duhet zgjatur.</summary>
    public double AnalyticAsk { get; set; } = 300;
    /// <summary>Hapi i rrjetës së pllakave te modeli i MIDAS-it (mm).</summary>
    public double MeshStep { get; set; } = 500;
    /// <summary>Ngurtësia e plasaritur: pjesa e E dhe G që mbetet (EC8 4.3.1(7)).</summary>
    public double CrackedE { get; set; } = 0.5;

    // ---- gërmimi dhe mbrojtja e gropës ----
    /// <summary>Vendi i punës mes radierit dhe mbrojtjes; betoni i varfër nën radier (mm).</summary>
    public double DigSpace { get; set; } = 1200;
    public double DigLean { get; set; } = 100;
    /// <summary>Tepërgërmimi (% e thellësisë, deri 50 cm; EC7 9.3.2.2).</summary>
    public double DigOver { get; set; } = 10;
    /// <summary>Fërkimi mur–dhe si pjesë e φ′ (EC7 9.5.1).</summary>
    public double DigDelta { get; set; } = 0.67;
    /// <summary>Ngarkesa e një kati të fqinjit (kN/m²).</summary>
    public double DigFloorLoad { get; set; } = 12;
    /// <summary>Zhvendosja e lejuar pranë fqinjit (mm).</summary>
    public double DigMoveNear { get; set; } = 20;
    /// <summary>Gabimi i vertikalitetit të shpimit (% e gjatësisë).</summary>
    public double DigTol { get; set; } = 0.5;
    /// <summary>Vrima e ankerit (mm).</summary>
    public double DigAnchorHole { get; set; } = 150;
    /// <summary>Berlinezi: profili betonohet nën gropë, dheu punon mbi gjithë vrimën.</summary>
    public bool DigBerlinConcrete { get; set; } = true;
    /// <summary>Shtesat sipër mbi mbështetje: largësia nga aksi = faktori × hapësira aks–aks (praktikë 0.25–0.33).</summary>
    public double BeamExtraFactor { get; set; } = 0.30;
    /// <summary>Hapi i stafave në zonat e dendura pranë mbështetjeve (praktikë VAEKU / Objekti D: 10 cm), ≤ kufiri i EC8.</summary>
    public double BeamStirrupCrit { get; set; } = 100;
    /// <summary>Hapi i stafave në mes të hapësirës (≤ 0.75d, EC2 9.2.2(6)).</summary>
    public double BeamStirrupMid { get; set; } = 200;
    /// <summary>Zona e dendur = max(lcr; pjesa × drita); Objekti D dhe Urban Homes: drita/4.</summary>
    public double BeamDenseFraction { get; set; } = 0.25;
    /// <summary>Hekuri anësor kur h ≥ (mm), Ø dhe hapi vertikal.</summary>
    public double BeamSkinMinH { get; set; } = 600;
    public int BeamSkinDia { get; set; } = 12;
    public double BeamSkinSpacing { get; set; } = 300;
    /// <summary>Gjerësia mbi të cilën trau merr stafë të dytë brenda (4 degë): b − 2c &gt; kjo vlerë.</summary>
    public double BeamLegSpacing { get; set; } = 300;
    /// <summary>Një shufër në çdo kënd të stafave të brendshme, sipër dhe poshtë (EC2 8.5(1)).</summary>
    public bool BeamCornerBars { get; set; } = true;
    /// <summary>
    /// Ø i montimit te këndet e stafave ku nuk ka shufër kryesore (si hekuri anësor). Rritet vetë kur do t'i afronte stafat e zonës kritike
    /// (8·dbL, 6·dbL te DCH). 0 = pa montim: çdo kënd merr shufër kryesore.
    /// </summary>
    public int BeamFitDia { get; set; } = 12;
    /// <summary>Stafa më e trashë e trarëve (Urimi: ≤ Ø10). Kur Ø8 me hap 7.5 cm nuk e mban prerjen, kalon në këtë Ø, pastaj në më shumë degë.</summary>
    public int BeamStirrupDiaMax { get; set; } = 10;
    /// <summary>cotθ i shtyllave të shtypura për prerjen e trarëve (EC2 6.2.3(2): 1–2.5). 1 (45°) si te DCH në zonat kritike (EC8 5.5.3.1.2(2)): më shumë stafa.</summary>
    public double BeamCot { get; set; } = 1.0;
    /// <summary>cotθ i shtyllëzave të shtypura te prerja e mureve (EC2 6.2.3; DCH: 1.0).</summary>
    public double WallCot { get; set; } = 1.0;
    /// <summary>
    /// Trarët me të njëjtën gjeometri (kate ose akse të ndryshme) marrin një armim të përbashkët kur hekuri i grupit rritet deri kaq % ndaj armimit një nga një;
    /// 0 = çdo tra vetëm me forcat e veta.
    /// </summary>
    public double BeamAlike { get; set; } = 10;
    /// <summary>E njëjta gjë për kolonat me të njëjtat kate, seksione dhe nyje (%).</summary>
    public double ColumnAlike { get; set; } = 10;
    /// <summary>Trau pa forca nga MIDAS armohet nga vlerësimi i ngarkesave vertikale (<see cref="Analysis.BeamGravity"/>); false = vetëm hekuri më i pakët.</summary>
    public bool BeamFromLoads { get; set; } = true;
    /// <summary>Ulja e traut nën G + ψ2·Q: jo më shumë se drita / kaq (EC2 7.4.1(4)). 0 = nuk kontrollohet.</summary>
    public double BeamSagLimit { get; set; } = 250;
    /// <summary>Ulja që vjen pas ndërtimit të mureve ndarëse: jo më shumë se drita / kaq (EC2 7.4.1(5)). 0 = nuk kontrollohet.</summary>
    public double BeamSagWalls { get; set; } = 500;
    /// <summary>Kur ulja pas mureve kalon kufirin: true = trau nuk kalon, false = vërejtje (kufiri është rekomandim dhe varet nga muret).</summary>
    public bool BeamSagStrict { get; set; }
    /// <summary>Sa nga zvarritja ka ndodhur kur ndërtohen muret (%): 40 një muaj pas heqjes së kallëpit, rreth 50 pas dy muajsh (EC2 shtojca B, B.7).</summary>
    public double BeamSagDone { get; set; } = 40;
    /// <summary>Hapja më e madhe e plasaritjes së trarëve wk (mm) me G + ψ2·Q (EC2 7.3.1, tabela 7.1N). 0 = nuk kontrollohet.</summary>
    public double BeamCrack { get; set; } = 0.3;
    /// <summary>Soleta pa trarë, momenti i kolonës te shpimi (EC2 6.4.3): 2 = tërmeti me zhvendosjet e plota × q deri te momenti që mban soleta (EC8 5.7), 1 = si del nga analiza, 0 = vetëm β = 1.15 / 1.4 / 1.5.</summary>
    public int PunchMoment { get; set; } = 2;
    /// <summary>Hapja më e madhe e plasaritjes së soletave mbi 20 cm wk (mm) me G + ψ2·Q (EC2 7.3.1); deri 20 cm mjaftojnë rregullat e hapit (7.3.3(1)). 0 = nuk kontrollohet.</summary>
    public double SlabCrack { get; set; } = 0.3;
    /// <summary>Ulja mbi kufirin merret me ngritjen e kallëpit në mes, deri sa vetë kufiri (EC2 7.4.1(4)); false = trau nuk kalon.</summary>
    public bool BeamCamber { get; set; } = true;
    /// <summary>Koeficienti i zvarritjes φ(∞, t0) për uljen (EC2 3.1.4, fig. 3.1): 2.0 për ambient të brendshëm, ngarkim pas 28 ditësh.</summary>
    public double BeamCreep { get; set; } = 2.0;
    /// <summary>Tkurrja e betonit εcs (‰) për uljen (EC2 3.1.4(6)).</summary>
    public double BeamShrink { get; set; } = 0.35;
    /// <summary>Kufiri i zhvendosjes së katit dr·ν/h (EC8 4.4.3.2(1)): 0.005 me mure mbushëse të brishta, 0.0075 duktile, 0.010 pa lidhje me strukturën.</summary>
    public double DriftLimit { get; set; } = 0.005;
    /// <summary>Largësia mesatare më e vogël ndërmjet degëve kur shtohen për prerjen (që betoni të kalojë); asnjëherë dy degë nën 5 cm.</summary>
    public double BeamLegMin { get; set; } = 80;
    /// <summary>EC8 5.6.3(4): stafa ≤ min(h/4; 100 mm) përgjatë mbivendosjeve të copave vazhduese (h = përmasa më e vogël).</summary>
    public bool BeamLapStirrups { get; set; } = true;
    /// <summary>
    /// 2Ø14 sipër dhe poshtë në gjithë gjatësinë edhe në DCM. EC8 5.5.3.1.3(5)P b e kërkon vetëm te DCH; Urimi punon me DCM,
    /// prandaj parazgjedhja është jo (minimumi i studios mbetet 2Ø16 nga <see cref="BeamDia"/>).
    /// </summary>
    public bool BeamMin2d14 { get; set; } = false;
    /// <summary>
    /// Formati më i madh për fletët e trarëve (A3, A2H, A1, A0). Urimi (dhjetor 2026): A1. Trau rri në një fletë; vetëm kur
    /// pamja 1:50 nuk nxë as në këtë format, vazhdon në fletët pasuese (ndarë te një aks, pjesë me sa më njëlloj rreshta).
    /// </summary>
    public string BeamSheetMax { get; set; } = "A1";
    /// <summary>Formati më i vogël për fletët e trarëve. Urimi (raporti, dhjetor 2026): "vetëm A1 ose A2, kurrë A3"; trarët e vegjël bashkë.</summary>
    public string BeamSheetMin { get; set; } = "A2H";
    /// <summary>Kolonat e vogla (pak kate) bashkë në një fletë A2 vertikale, njëra nën tjetrën (Urimi, dhjetor 2026).</summary>
    public bool ColumnsTogether { get; set; } = true;
    /// <summary>Soleta e plotë te kati me traveta (rripi pranë shkallës, ballkoni): deri kaq grupe shufrash X dhe Y e një shtrese dalin në një plan. 0 = gjithmonë veç.</summary>
    public int SlabOnePlan { get; set; } = 10;
    /// <summary>Stafa varëse në secilën anë të trarit sekondar (EC2 9.2.5; praktikë).</summary>
    public int BeamHangersPerSide { get; set; } = 2;
    public double WallHoopEndMin { get; set; } = 600;
    /// <summary>Stili VAEKU: vertikalet në majë kthehen 90° në soletë (këmba 10Ø ≥ 15 cm) në vend të kapëseve U.</summary>
    public bool WallTopHook { get; set; } = true;
    /// <summary>Arkitra: shufrat me kthim 90° në të dy anët (këmba 10Ø ≥ 15 cm) dhe shufra anësore kur h &gt; 500 mm.</summary>
    public bool LintelHooks { get; set; } = true;
    public int LintelSkinDia { get; set; } = 12;
    public double LintelSkinSpacing { get; set; } = 300;
    /// <summary>Kthesa e vertikaleve kur faqja hyn deri kaq (mm); më shumë → ndalen dhe vihen ankera të rinj.</summary>
    public double WallCrankMax { get; set; } = 60;

    // ---- muret e bazamentit ----
    /// <summary>Shtresa mbrojtëse e faqes nga dheu (mm) – EC2 4.4.1.2: XC2–XC4 + Δcdev → 40–50.</summary>
    public double CoverEarth { get; set; } = 50;
    /// <summary>Shtytja e dheut në qetësi K0 = 1 − sin φ′; pesha e dheut (kN/m³); mbingarkesa (kPa).</summary>
    public double SoilK0 { get; set; } = 0.5;
    public double SoilGamma { get; set; } = 19;
    public double Surcharge { get; set; } = 10;
    /// <summary>Thellësia e ujit nën tokë (m); negative = pa ujë.</summary>
    public double WaterDepth { get; set; } = -1;
    /// <summary>Murit të bazamentit i shtohet shtytja sizmike e dheut, ΔP = α·S·γ·H (EC8-5 7.3.2 dhe Aneksi E.9).</summary>
    public bool SoilSeismic { get; set; } = true;
    /// <summary>Hapja e lejuar e çarjeve (mm): 0.3 XC2–XC4, 0.2 mur i papërshkueshëm (EN 1992-3 klasa 1).</summary>
    public double CrackWidth { get; set; } = 0.3;
    /// <summary>fct,eff / fctm për çarjet e moshës së hershme (EC2 7.3.2(2)).</summary>
    public double EarlyAgeFct { get; set; } = 0.5;
    /// <summary>Largësia e fugave të tkurrjes (mm).</summary>
    public double WallJointSpacing { get; set; } = 6000;
    /// <summary>Lartësia e kunjës (kicker) mbi radier me shiritin e ujit (mm).</summary>
    public double Kicker { get; set; } = 150;
    /// <summary>Terreni jashtë nën kuotën e majës së murit të bazamentit (mm): fundi i hidroizolimit del +30 cm mbi të.</summary>
    public double TerrainDrop { get; set; } = 300;
    /// <summary>Del themeli jashtë faqes së murit (mm) kur themeli nuk ka konturë.</summary>
    public double FootToe { get; set; } = 500;
    /// <summary>Diametrat e lejuar për vertikalet e bazamentit (nga shtytja e dheut).</summary>
    public int[] BasementDia { get; set; } = { 12, 14, 16 };

    // ---- planet e strukturave (K-SP) ----
    /// <summary>Soleta me traveta: gjerësia e brinjës (mm); brinjët çdo JoistRib + JoistBlock (62.5 cm).</summary>
    public double JoistRib { get; set; } = 125;
    /// <summary>Blloku ndërmjet brinjëve (50x50 cm).</summary>
    public double JoistBlock { get; set; } = 500;
    /// <summary>Lartësia e soletës me traveta (mm): "ST / h=30".</summary>
    public double JoistDepth { get; set; } = 300;
    /// <summary>Shtresa e betonit mbi blloqet (mm): "25+5" → 50 (NTC 4.1.9: ≥ 40; ≥ 50 në zonë sizmike).</summary>
    public double JoistTopping { get; set; } = 50;
    /// <summary>Te modeli i analizës shtresa mbi travetat në një drejtim lidh trarët dhe muret në planin e saj (diafragma, EC8 5.10).</summary>
    public bool JoistDiaphragm { get; set; } = true;
    /// <summary>
    /// false (Urimi, Objekti D K.29) = brinjë të derdhura në vend: 2Ø poshtë dhe 2Ø sipër për travetë me stafa të mbyllura.
    /// true = traveta të parafabrikuara me tralicë: hekuri i bazës nga prodhuesi (Poz. 1, As,1) llogaritet dhe plugini shton
    /// vetëm Poz. 2 kur duhet.
    /// </summary>
    public bool JoistPrecast { get; set; }
    /// <summary>Brinja e derdhur: Ø më i vogël i dy shufrave poshtë dhe i dy shufrave sipër për travetë ("2Ø12/Tv").</summary>
    public int JoistRibDia { get; set; } = 12;
    public int JoistRibTopDia { get; set; } = 12;
    /// <summary>
    /// Stafat e mbyllura të brinjës: Ø dhe hapi në hapësirë te travetat në një drejtim; te të kryqëzuarat një stafë për bllok
    /// (hapi i brinjëve). Ku VEd &gt; VRd,c dendësohen vetë (≤ 0.75d).
    /// </summary>
    public int JoistStirrupDia { get; set; } = 8;
    public double JoistStirrupSpacing { get; set; } = 250;
    /// <summary>Brinja shpërndarëse (Tvl): gjerësia (mm); 2Ø12 poshtë + 2Ø12 sipër dhe stafat e brinjëve.</summary>
    public double JoistDistWidth { get; set; } = 200;
    /// <summary>Brezi në majën e konsolës me traveta: gjerësia (mm; 0 = pa brez); 3Ø12 + 3Ø12, StØ8/20.</summary>
    public double JoistTipBand { get; set; } = 250;
    /// <summary>Hekuri i bazës së travetës (Poz. 1): n × Ø (p.sh. 2Ø10) dhe lartësia e tralicës (mm).</summary>
    public int JoistBaseN { get; set; } = 2;
    public int JoistBaseDia { get; set; } = 10;
    public double JoistLattice { get; set; } = 125;
    /// <summary>Mbushja e blloqeve: false = polisterol (pa peshë në llogaritje), true = tullë me vrima (<see cref="JoistBrickG"/> kN/m³ e hapësirës që mbush).</summary>
    public bool JoistBrick { get; set; }
    public double JoistBrickG { get; set; } = 7;
    /// <summary>Brezi i plotë te mbështetjet rrumbullakoset lart me kaq (mm): gjysmë blloku EPS.</summary>
    public double JoistBandStep { get; set; } = 250;
    /// <summary>
    /// Panelet pa soletë monolite, të mbyllura nga trarë ose mure (jo te niveli më i ulët), vizatohen si soletë me traveta të
    /// kryqëzuara (Revit-i shpesh nuk i modelon).
    /// </summary>
    public bool PlanEmptyPanelsJoist { get; set; } = true;
    /// <summary>Shkalla e planeve: 1:100; 1:150 / 1:200 vetëm kur plani nuk nxë as në A0.</summary>
    public int PlanScale { get; set; } = 100;
    /// <summary>Planet: zinxhiri i parë i kuotave të jashtme fillon kaq larg objektit (mm reale; Urimi: 2 m).</summary>
    public double PlanDimOffset { get; set; } = 2000;

    // ---- armimi i soletave (K-S, K-TH) ----
    /// <summary>Ngarkesa e përhershme shtesë mbi peshën e soletës: shtresat + muret ndarëse (kN/m²).</summary>
    public double SlabG2 { get; set; } = 3.0;
    /// <summary>Ngarkesa e përkohshme e soletave të banimit/zyrave (kN/m², EC1 kat. A/B).</summary>
    public double SlabQ { get; set; } = 2.0;
    /// <summary>Ngarkesa lineare në skajin e lirë të konsolit (kN/m, karakteristike: parapet, parmak, veshje); 0 = pa.</summary>
    public double SlabEdgeG { get; set; } = 1.0;
    /// <summary>Ballkone, tarraca, soletat në kuotë tjetër (kN/m²).</summary>
    public double SlabQOther { get; set; } = 4.0;
    /// <summary>Fundi i pishinës: uji (kN/m²).</summary>
    public double SlabQPool { get; set; } = 15.0;
    // ---- ngarkesat (hapi 3 i planit, docs/MODULI_MODELI.md) ----
    /// <summary>Sa nga <see cref="SlabG2"/> janë ndarëset e lehta (kN/m²): hiqet te fusha ku muret janë vizatuar.</summary>
    public double SlabPartition { get; set; } = 1.0;
    /// <summary>Muri, vija dhe pika mbi soletë: sa herë më shumë se e njëjta ngarkesë e shpërndarë (P·l/4 kundrejt P·l/8).</summary>
    public double SlabLineFactor { get; set; } = 2.0;
    /// <summary>Murature me tulla me vrima (kN/m³), blloqe të lehta (kN/m³), suva në të dy anët, kartongips dhe fasadë xhami (kN/m² faqe).</summary>
    public double MasonryG { get; set; } = 7.0;
    public double AeratedG { get; set; } = 6.0;
    public double PlasterG { get; set; } = 0.8;
    public double DrywallG { get; set; } = 0.5;
    public double FacadeG { get; set; } = 0.6;
    // ---- rampat (docs/RAMPAT_MODELET.md, R-RA) ----
    /// <summary>Rampa (docs/RAMPAT_MODELET.md R-RA): veshja kN/m², e përkohshme kN/m² (kat. F; 5.0 për kat. G).</summary>
    public double RampFinish { get; set; } = 1.5;
    public double RampLive { get; set; } = 2.5;
    /// <summary>Pjerrësia maksimale %: 15 garazh publik/i madh, 20 privat (vlera e paracaktuar: privat, banesa).</summary>
    public double RampMaxSlope { get; set; } = 20;
    /// <summary>
    /// Kalimet e rampës: kur pjerrësia kalon RampKink (%), skajet marrin gjysmën e pjerrësisë së mesit në RampTransLow (poshtë) dhe
    /// RampTransHigh (sipër), mm, që makina të mos prekë.
    /// </summary>
    public bool RampTransitions { get; set; } = true;
    public double RampKink { get; set; } = 10;
    public double RampTransLow { get; set; } = 3000;
    public double RampTransHigh { get; set; } = 3000;
    /// <summary>Makina e llogaritjes (mm): SUV e madhe, baza 3.00 m, fundi 12 cm mbi tokë; mbetet e lirë së paku RampCarGap.</summary>
    public double RampCarBase { get; set; } = 3000;
    public double RampCarFront { get; set; } = 950;
    public double RampCarRear { get; set; } = 1150;
    public double RampCarClear { get; set; } = 120;
    public double RampCarBumperFront { get; set; } = 180;
    public double RampCarBumperRear { get; set; } = 200;
    public double RampCarGap { get; set; } = 20;
    /// <summary>Makina te kthesa (mm): gjerësia, rrezja më e vogël e cepit të jashtëm dhe hapësira anësore nga secila anë.</summary>
    public double RampCarWidth { get; set; } = 1900;
    public double RampCarTurn { get; set; } = 6000;
    public double RampCarSide { get; set; } = 250;
    /// <summary>Lartësia e lirë mbi rampë (mm), e matur mbi vijën e rrotave.</summary>
    public double RampHeadroom { get; set; } = 2200;
    /// <summary>Mbulesa sipër (35 + thellësia e vijave kundër rrëshqitjes) dhe poshtë, mm; rampa e hapur me kripë: 55.</summary>
    public double RampCoverTop { get; set; } = 35;
    public double RampGroove { get; set; } = 10;
    public double RampCoverBottom { get; set; } = 30;
    /// <summary>Rrjeta e sipërme në gjithë rampën (zonë e hapur ose sizmike) dhe minimumi i rrjetave Ø/hapi.</summary>
    public bool RampTopMesh { get; set; } = true;
    public double RampMinDia { get; set; } = 12;
    public double RampMaxSpacing { get; set; } = 200;
    /// <summary>Hapja e lejuar e plasaritjes wk (mm): 0.3; 0.2 kur rampa është çati mbi hapësirë të banuar pa membranë.</summary>
    public double RampWk { get; set; } = 0.3;
    // ---- pishinat (docs/PISHINAT_MODELET.md, R-PI; EN 1992-3) ----
    /// <summary>Lartësia e lirë mbi ujë (mm): 120 me skimer, 0 me tejderdhje.</summary>
    public double PoolFreeboard { get; set; } = 120;
    /// <summary>Mbulesat (mm): faqja e ujit XD2 (40 + Δcdev), faqja e dheut XC2, fundi mbi beton të varfër.</summary>
    public double PoolCoverWater { get; set; } = 50;
    public double PoolCoverEarth { get; set; } = 35;
    public double PoolCoverBottom { get; set; } = 40;
    /// <summary>Mbingarkesa rreth pishinës (kN/m²): pllakat dhe njerëzit.</summary>
    public double PoolSurcharge { get; set; } = 5;
    /// <summary>Klasa e papërshkueshmërisë EN 1992-3 tab. 7.105: 1 (vlera e paracaktuar) ose 2 (mbi hapësirë të banuar pa membranë).</summary>
    public int PoolTightness { get; set; } = 1;
    /// <summary>Hapi maksimal i shufrave (mm) dhe Ø minimale; pjerrësimi i qosheve (mm); kicker-i (mm).</summary>
    public double PoolMaxSpacing { get; set; } = 150;
    public double PoolMinDia { get; set; } = 12;
    public double PoolHaunch { get; set; } = 150;
    public double PoolKicker { get; set; } = 150;
    /// <summary>Rritja e temperaturës nga hidratimi T1 (°C) për mure ≤ 30 cm dhe ≤ 40 cm (CIRIA C766, kallëp druri).</summary>
    public double PoolT1Thin { get; set; } = 20;
    public double PoolT1Thick { get; set; } = 25;
    /// <summary>Kanali i tejderdhjes rreth pishinës (R-PI13).</summary>
    public bool PoolOverflow { get; set; } = false;
    // ---- shkallët (docs/SHKALLET_MODELET.md, R-SH) ----
    /// <summary>Veshja e shkallëve G2 (kN/m² në plan): mermer në shkelës e ngritës, suva poshtë.</summary>
    public double StairFinish { get; set; } = 1.5;
    /// <summary>Ngarkesa e përkohshme e shkallëve q (kN/m²): 4.0 e përbashkëta, 2.0 brenda banesës.</summary>
    public double StairLive { get; set; } = 4.0;
    /// <summary>Ø më i vogël i kryesoreve të krahut (VAEKU / RUBINI: Ø12).</summary>
    public double StairMinDia { get; set; } = 12;
    /// <summary>Hekuri sipër te gjunjët dhe mbështetjet: Ø më i vogël dhe hapi më i madh (RUBINI: Ø10/15).</summary>
    public double StairTopMinDia { get; set; } = 10;
    public double StairTopMaxSpacing { get; set; } = 150;
    /// <summary>Shpërndarëset: poshtë Ø8/20, sipër Ø8/25 (RUBINI).</summary>
    public double StairDistDia { get; set; } = 8;
    public double StairDistSpacing { get; set; } = 200;
    public double StairDistTopSpacing { get; set; } = 250;
    /// <summary>Krahu helikoidal ose me shkelës të kthyer: stafat e mbyllura tërthore (Ø dhe hapi, mm).</summary>
    public double StairLinkDia { get; set; } = 8;
    public double StairLinkSpacing { get; set; } = 150;
    /// <summary>Krahu që kthehet mbështetet edhe anash te muret që e prekin, me shufra të lidhura në mur; jo = fugë te muri.</summary>
    public bool StairWallHold { get; set; } = true;
    /// <summary>Shkelësi konsol: ngarkesa e përqendruar Qk (kN) te maja, veç nga ajo e shpërndarë (EC1 6.3.1.2, shkallët 2–4 kN).</summary>
    public double StairPoint { get; set; } = 4.0;
    /// <summary>Shkalla sharrë: sa e mban momentin qoshja me stafa të kryqëzuara (0.8 = 80 % e seksionit) dhe Ø e shufrave tërthore te qoshet.</summary>
    public double StairFoldEta { get; set; } = 0.8;
    public double StairFoldDia { get; set; } = 10;

    /// <summary>Diametrat e rrjetave të soletës (mm), nga më i vogli.</summary>
    public int[] SlabDia { get; set; } = { 8, 10, 12, 14, 16 };
    /// <summary>Hapat e rrjetave (mm): 20, 15, 12.5, 10 cm.</summary>
    public int[] SlabSpacing { get; set; } = { 200, 150, 125, 100 };
    /// <summary>Diametrat e shtesave (soletë, radier) kur diametrat e rrjetës nuk mjaftojnë ose nuk nxënë; te soleta deri h/10.</summary>
    public int[] ExtraDia { get; set; } = { 18, 20, 22, 25 };
    /// <summary>Sa diametra shtesash lejohen në një fletë (kati, shtresa); 0 = pa kufi.</summary>
    public int ExtraDiaMax { get; set; } = 2;
    /// <summary>Sa mund të rritet hekuri i shtresës që shtesat të bien në <see cref="ExtraDiaMax"/> diametra; mbi të lejohet një më shumë.</summary>
    public double ExtraDiaMore { get; set; } = 0.05;
    /// <summary>Diametrat e radierit (mm).</summary>
    public int[] RaftDia { get; set; } = { 12, 14, 16, 18, 20 };
    /// <summary>
    /// Rrjeta bazë e radierit, e njëjtë poshtë e sipër në të dy drejtimet (p.sh. Ø16/12); shtesat vihen vetëm ku duhet më
    /// shumë. Ø 0 = automatik (rrjeta më e vogël që mjafton). Kur baza nuk mjafton në hapësirë, zgjidhet automatikja me paralajmërim.
    /// </summary>
    public int RaftMeshDia { get; set; } = 0;
    public double RaftMeshSpacing { get; set; } = 120;
    /// <summary>
    /// Shtesat e poshtme të radierit dalin në fletë K-TH më vete (X dhe Y bashkë) kur janë të paktën kaq grupe; më pak se kaq
    /// mbeten te fleta e rrjetës, që të mos dalë fletë bosh. 0 = gjithmonë te fleta e rrjetës.
    /// </summary>
    public int RaftExtraSheetMin { get; set; } = 5;
    /// <summary>Rrjeta minimale e soletës (Ø8/20): drejtimi dytësor dhe rrjeta e sipërme.</summary>
    public double SlabMinDia { get; set; } = 8;
    public double SlabMinSpacing { get; set; } = 200;
    /// <summary>Shufrat rreth hapjeve: n×Ø në çdo anë (EC2 9.3.1.4 dhe praktika: 2Ø12).</summary>
    public double SlabTrimDia { get; set; } = 12;
    public int SlabTrimCount { get; set; } = 2;
    /// <summary>Hapja deri në këtë gjerësi (mm) nuk e ndërpret hapësirën: shiritin e prerë e mbajnë shufrat anash saj; më e gjerë → skaj i lirë.</summary>
    public double SlabHoleNarrow { get; set; } = 1000;
    /// <summary>Ulja l/d (EC2 7.4.2): hekuri i hapësirës rritet deri kaq herë që të kalojë; më shumë se 1.5 nuk pranohet.</summary>
    public double SlabDeflMore { get; set; } = 1.5;
    /// <summary>Shtesat mbi mbështetje: shtrihen kaq herë drita më e madhe nga faqja (0.25·ln).</summary>
    public double SlabExtraReach { get; set; } = 0.25;
    /// <summary>Soleta transferuese: diametrat e rrjetave dhe të brezave (mm).</summary>
    public int[] TransferDia { get; set; } = { 16, 20, 25, 28, 32 };
    /// <summary>Soleta pa trarë (EC2 Aneksi I, tab. I.1): pjesa e shiritit të kolonave te momenti negativ / pozitiv.</summary>
    public double FlatColNeg { get; set; } = 0.75;
    public double FlatColPos { get; set; } = 0.55;
    /// <summary>Shtesat sipër mbi kolonat e soletës pa trarë: kaq herë drita nga faqja e kolonës (0.30·l).</summary>
    public double FlatReach { get; set; } = 0.30;
    /// <summary>Kunjat kundër shpimit (shina me kunja me kokë): diametrat (mm) dhe numri minimal i shinave (brenda/anë/qoshe).</summary>
    public int[] StudDia { get; set; } = { 10, 12, 14, 16, 20 };
    public int[] StudRailsMin { get; set; } = { 8, 6, 3 };
    /// <summary>Shpimi: para kunjave, shtesat sipër mbi kolonë dendësohen deri në këtë ρl (praktika: 0.75%).</summary>
    public double PunchRhoMax { get; set; } = 0.0075;
    /// <summary>Momentet e soletave dhe radierit kur ka rezultate nga MIDAS: 0 = më e madhja mes MIDAS-it dhe llogaritjes së programit, 1 = vetëm MIDAS, 2 = vetëm programi.</summary>
    public int SlabMidas { get; set; }
    /// <summary>Gjerësia ku mesatarizohet momenti i MIDAS-it te soletat me trarë: kjo pjesë e dritës së vogël, por jo nën <see cref="SlabMidasWide"/> (mm); pa trarë dhe te radieri: shiriti i kolonave.</summary>
    public double SlabMidasStrip { get; set; } = 0.5;
    public double SlabMidasWide { get; set; } = 1000;
    /// <summary>Themelet e përbashkëta (radieri): pjesa e tërmetit × γRd, me Ω = 1 (EC8 4.4.2.6(8)).</summary>
    public double RaftOver { get; set; } = 1.4;
    /// <summary>wk e radierit (mm) në kombinimin pothuajse të përhershëm (EC2 tabela 7.1N, XC2: 0.3); 0 = pa kontroll.</summary>
    public double RaftCrack { get; set; } = 0.3;
    /// <summary>Me kunja: vEd në u1 deri kaq herë vRd,c (EC2 6.4.5(1), kmax = 1.5).</summary>
    public double PunchKMax { get; set; } = 1.5;
    /// <summary>Brezi poshtë nën kolonën e transferuar: faktori i vazhdimësisë së momentit P·a·b/l (praktika: 0.8).</summary>
    public double TransferBandFactor { get; set; } = 0.8;

    // ---- gropa e ashensorit (K-TH) ----
    /// <summary>
    /// Trashësia e anësoreve të gropës (lidhin radierin me fundin e gropës) kur modeli nuk e jep (mm); 0 = sa fundi i gropës
    /// (Objekti D K.06: radier 60, fund 60, anësore 60 – më të trasha se muret 30 të kafazit sipër).
    /// </summary>
    public double PitWall { get; set; } = 0;
    /// <summary>Kalorësit e fundit të gropës: 1 copë për kaq m² (Objekti D: Ø14, 1/2 m²).</summary>
    public double PitChairArea { get; set; } = 2.0;
    /// <summary>Hapi i U-ve të fundit dhe i sytheve të mureve të gropës (mm; Objekti D / Union Bank: 15 cm).</summary>
    public double PitSpacing { get; set; } = 150;
    /// <summary>Hapi vertikal i gjatësoreve të mureve të gropës (mm).</summary>
    public double PitLongSpacing { get; set; } = 200;
    /// <summary>Kalorësit e radierit: 1 copë për kaq m² (Urimi: Ø16, 1 copë/m²; Ø20 mbi 80 cm, Ø22 mbi 120 cm si Union Bank).</summary>
    public double RaftChairArea { get; set; } = 1.0;
    /// <summary>Presioni neto minimal i tokës nën radier/gropë (kN/m²) kur ngarkesat e modelit japin më pak.</summary>
    public double SoilNetMin { get; set; } = 100;

    // ---- pilotat dhe kokat mbi pilota (K-TH) ----
    /// <summary>Diametrat e gjatësoreve të pilotave (EC2 9.8.5(3): φ ≥ 16).</summary>
    public int[] PileDia { get; set; } = { 16, 18, 20, 22, 25, 28 };
    /// <summary>Numri minimal i gjatësoreve të pilotës (EC2 9.8.5(3): 6).</summary>
    public int PileMinBars { get; set; } = 6;
    /// <summary>Hapi i lirë ndërmjet gjatësoreve: ≥ 100 mm (EN 1536) dhe ≤ 200 mm (EC2 9.8.5(3)).</summary>
    public double PileClearMin { get; set; } = 100;
    public double PileClearMax { get; set; } = 200;
    /// <summary>Mbulesa e kafazit (EN 1536: ≥ 60 mm kur D &gt; 0.6 m, ≥ 50; 75 te CFA dhe në tokë të butë).</summary>
    public double PileCover { get; set; } = 75;
    /// <summary>Zona e kokës me të gjitha gjatësoret: kaq herë D nga koka; poshtë saj vazhdon gjysma kur mjafton.</summary>
    public double PileHeadZone { get; set; } = 10;
    /// <summary>ρ minimal në zonën e kokës (0 = EC2 tab. 9.6N dhe MIDAS; praktika italiane/NTC: 0.01).</summary>
    public double PileHeadRho { get; set; } = 0;
    /// <summary>ρ minimal poshtë zonës së kokës (0 = EC2 tab. 9.6N).</summary>
    public double PileLowRho { get; set; } = 0;
    /// <summary>Ø e spirales (0 = 8 kur D ≤ 60 cm, 10 kur D ≤ 100 cm, përndryshe 12; ≥ ¼ e gjatësores).</summary>
    public int PileSpiralDia { get; set; } = 0;
    /// <summary>Hapi maksimal i spirales jashtë zonës kritike (mm).</summary>
    public double PileSpiralMax { get; set; } = 250;
    /// <summary>Zona kritike nën kokë, kaq herë D (EC8-1 5.8.4(1)P: 2d; 3d kur pilota projektohet pa projektimin sipas kapacitetit, (2)P), me ngujimin si te kolonat DCM.</summary>
    public double PileCritZone { get; set; } = 2;
    /// <summary>Unazat ngurtësuese brenda kafazit: hapi (mm); Ø16 kur D ≤ 100 cm, përndryshe Ø20.</summary>
    public double PileRingSpacing { get; set; } = 2500;
    /// <summary>Futja e pilotës në kokë (mm, praktika 50–100).</summary>
    public double PileEmbed { get; set; } = 100;
    /// <summary>kf i EC2 2.4.2.5(2) për pilotat e derdhura në vend pa këmishë (γc·kf).</summary>
    public double PileKf { get; set; } = 1.1;
    /// <summary>Diametrat e brezave të kokave (tërheqëset mbi vijat e pilotave).</summary>
    public int[] CapDia { get; set; } = { 16, 20, 25, 28, 32 };
    /// <summary>Rrjeta e kokës (poshtë dhe sipër, U me krahët deri te faqja tjetër): Ø dhe hapi.</summary>
    public double CapMeshDia { get; set; } = 16;
    public double CapMeshSpacing { get; set; } = 200;
    /// <summary>Kurorat anësore (stafa horizontale të mbyllura rreth kokës): Ø dhe hapi vertikal.</summary>
    public double CapSideDia { get; set; } = 12;
    public double CapSideSpacing { get; set; } = 200;
    /// <summary>Gjerësia e brezit mbi vijën e pilotave, kaq herë D (EC2 9.8.1(3): tërheqëset të përqendruara mbi pilota).</summary>
    public double CapBandWidth { get; set; } = 1.5;
    /// <summary>Këndi minimal i shtyllës së shtypur kolonë–pilotë (°; Blévot 45°–55°); nën të: rrit h.</summary>
    public double CapThetaMin { get; set; } = 40;
    /// <summary>Dalja minimale e kokës nga faqja e pilotës (mm).</summary>
    public double CapEdgeMin { get; set; } = 150;
    /// <summary>Pilota që vizatohet nga zero: aftësia në shfrytëzim (kN, nga raporti gjeoteknik), gjatësia (mm) dhe largësia mes boshteve, kaq herë D.</summary>
    public double PileCapacity { get; set; } = 1100;
    /// <summary>Aftësia e një pilote me diametër dhe gjatësi tjetër (kN), sipas sipërfaqes anësore: Ø60 me gjatësinë e zakonshme ka <see cref="PileCapacity"/>.</summary>
    public double PileCap(double d, double length) => Math.Max(10, Math.Round(PileCapacity * d / 600 * (length > 0 ? length : PileLength) / PileLength / 10) * 10);
    public double PileLength { get; set; } = 18000;
    public double PileSpacing { get; set; } = 3;
    /// <summary>Ulja e pilotës nën aftësinë e saj të plotë (mm): jep sustën vertikale te MIDAS, Kp = aftësia / ulja.</summary>
    public double PileSettle { get; set; } = 10;
    /// <summary>Sa del radieri jashtë faqes së murit ose të kolonës së skajit (mm).</summary>
    public double RaftOut { get; set; } = 500;

    // ---- themelet e veçuara, shiritat dhe trarët lidhës (K-TH, K-B) ----
    /// <summary>Sforcimi i lejuar i tokës në shfrytëzim (kN/m²; 2.0 kg/cm²) – nga raporti gjeoteknik.</summary>
    public double SoilAllow { get; set; } = 200;
    /// <summary>Raporti ngarkesë projektimi / shfrytëzimi për σ në tokë (NEd / 1.40 ≈ G + Q).</summary>
    public double SlsFactor { get; set; } = 1.40;
    /// <summary>Fërkimi i projektimit nën themel µ = tan δk / γ (EC7 6.5.3, EC8-5 5.4.1.1; δk = 30°, γ = 1.25 → 0.46) – nga raporti gjeoteknik. 0 = rrëshqitja nuk kontrollohet.</summary>
    public double SoilFriction { get; set; } = 0.40;
    /// <summary>Pesha e dheut mbi themel (kN/m³) dhe kuota e tokës/soletës mbi të (mm).</summary>
    public double SoilWeight { get; set; } = 18;
    public double GroundLevel { get; set; } = -150;
    /// <summary>Koeficienti i tokës për trarët e themelit (kN/m³; ≈ 100·σlej) – nga raporti gjeoteknik.</summary>
    public double SoilKs { get; set; } = 20000;
    /// <summary>Diametrat e rrjetës së themelit dhe hapat (mm): Ø12…25, 10…20 cm.</summary>
    public int[] FootDia { get; set; } = { 12, 14, 16, 18, 20, 22, 25 };
    public double FootMinSpacing { get; set; } = 100;
    public double FootMaxSpacing { get; set; } = 200;
    /// <summary>Rrjeta e sipërme konstruktive kur h ≥ kaq (mm) ose kur ka tërheqje sipër: Ø12/20.</summary>
    public double FootTopFrom { get; set; } = 1000;
    public int FootTopDia { get; set; } = 12;
    public double FootTopSpacing { get; set; } = 200;
    /// <summary>Lartësia minimale e themelit të veçuar (mm) [P].</summary>
    public double FootMinH { get; set; } = 500;
    /// <summary>1 = themeli dhe koka e pilotave marrin edhe momentin dhe prerjen e kolonës nga MIDAS; 0 = vetëm N (momentin e mbajnë trarët lidhës).</summary>
    public int FootMoment { get; set; } = 1;
    /// <summary>Ø i fitilave të kolonës kur kolona nuk ka armim nga Revit (për kontrollin e ankorimit në themel).</summary>
    public int FootStarterDia { get; set; } = 20;
    /// <summary>Gjatësoret e shiritit nën mur: ≥ kaq e tërthoreve [P] dhe të paktën Ø12/20.</summary>
    public double StripLongRatio { get; set; } = 0.20;
    /// <summary>Sizmiciteti: ag/g në tokën A, klasa e tokës (A–E) dhe S (EC8 tab. 3.2, spektri tip 1).</summary>
    public double SeismicAg { get; set; } = 0.25;
    public string GroundType { get; set; } = "C";
    /// <summary>Faktori i sjelljes q dhe i rëndësisë γI për spektrin e projektimit që shkon te MIDAS (EC8 3.2.2.5, 4.2.5).</summary>
    public double SpectrumQ { get; set; } = 3.0;
    public double ImportanceI { get; set; } = 1.0;
    /// <summary>TB, TC dhe TD të spektrit (s) kur i jep studimi i sheshit; 0 = sipas tokës (EC8 tab. 3.2, tipi 1).</summary>
    public double SpectrumTB { get; set; }
    public double SpectrumTC { get; set; }
    public double SpectrumTD { get; set; }
    /// <summary>TB, TC, TD që përdor spektri i projektimit: ato të studimit, përndryshe ato të tokës.</summary>
    public (double TB, double TC, double TD) Corners
    {
        get
        {
            var (b, c, d) = GroundType switch { "A" => (0.15, 0.4, 2.0), "B" => (0.15, 0.5, 2.0), "D" => (0.2, 0.8, 2.0), "E" => (0.15, 0.5, 2.0), _ => (0.2, 0.6, 2.0) };
            if (SpectrumTB > 0) b = SpectrumTB; if (SpectrumTC > 0) c = Math.Max(SpectrumTC, b); if (SpectrumTD > 0) d = Math.Max(SpectrumTD, c); return (Math.Min(b, c), c, d);
        }
    }
    /// <summary>Hekuri i modeluar në Revit: true = mbahet dhe vetëm kontrollohet; false = programi e bën armimin nga e para.</summary>
    public bool RevitRebar { get; set; }
    /// <summary>Bora mbi çati μ·sk (kN/m²), EN 1991-1-3.</summary>
    public double SnowS { get; set; } = 0.8;
    /// <summary>Era: shpejtësia bazë vb (m/s) dhe terreni 0, I–IV (EN 1991-1-4).</summary>
    public double WindVb { get; set; } = 25;
    public string WindTerrain { get; set; } = "III";
    /// <summary>EC8-5 5.4.1.2: koeficienti i forcës lidhëse 0.3 (B), 0.4 (C), 0.6 (D).</summary>
    public double TieCoef => GroundType switch { "A" => 0.3, "B" => 0.3, "C" => 0.4, _ => 0.6 };
    public double SoilS => GroundType switch { "A" => 1.0, "B" => 1.2, "C" => 1.15, "D" => 1.35, _ => 1.4 };
    /// <summary>EC8-1 5.8.2: ρ ≥ 0.4 % sipër dhe poshtë në trarët lidhës, bw ≥ 250, h ≥ 400 (≤ 3 kate) / 500.</summary>
    public double TieRhoMin { get; set; } = 0.004;
    public double TieMinB { get; set; } = 250;

    // ---- përgjithshme ----
    public double DefaultSlab { get; set; } = 200;
    public double DefaultFoundation { get; set; } = 600;

    // ---- materialet efektive ----
    public double Fck => Eurocode.Fck(Concrete ?? "C30/37");
    public double Fyk => Eurocode.Fyk(Steel ?? "B500C");
    public double Fcd => AlphaCc * Fck / Eurocode.GammaC;
    public double Fyd => Fyk / Eurocode.GammaS;
    public double Q0Eff => Q0 > 0 ? Q0 : Class == Ductility.DCH ? 5.85 : 3.9;
    /// <summary>Çeliku i klasës B (B500B): EC8 5.2.3.4(4) kërkon μφ ×1.5.</summary>
    public bool SteelClassB => (Steel ?? "B500C").Trim().ToUpperInvariant().EndsWith("B");
    /// <summary>Duktiliteti i kurbaturës μφ (EC8 5.2.3.4(3)(4)).</summary>
    public double MuPhi => Eurocode.MuPhi(Q0Eff, T1, Tc) * (SteelClassB ? 1.5 : 1);
    /// <summary>γRd i projektimit me kapacitet për prerjen e kolonave (EC8 5.4.2.3: 1.1 DCM; 5.5.2.2: 1.3 DCH).</summary>
    public double GammaRdShear => Class == Ductility.DCH ? 1.3 : 1.1;
    /// <summary>γRd i trarëve (EC8 5.4.2.2: 1.0 DCM; 5.5.2.1: 1.2 DCH).</summary>
    public double GammaRdBeam => Class == Ductility.DCH ? 1.2 : 1.0;

    /// <summary>Kopje me betonin/çelikun e projektit (kur nuk janë dhënë në vk_rregullat.json).</summary>
    public Urim For(ProjectInfo info)
    {
        var c = (Urim)MemberwiseClone();
        if (c.Concrete is null) { c.Concrete = info.Concrete; c._model = info.OneConcrete ? null : info.Concrete; }
        c.Steel ??= info.Steel;
        return c;
    }

    /// <summary>Klasa e projektit kur betonin e jep modeli: elementet me klasë të vetën llogariten me të. Null = një klasë kudo (e dhënë te rregullat).</summary>
    string? _model;
    /// <summary>Betoni nuk është dhënë te rregullat, por u mor nga modeli (<see cref="For"/>).</summary>
    internal bool ConcreteFromModel => _model is not null;

    /// <summary>Rregullat me betonin e elementit (<see cref="ConcreteClass"/>); të njëjtat rregulla kur elementi nuk ka klasë të vetën.</summary>
    public Urim Of(Element? e) => _model is null ? this : With(ConcreteClass.In(e?.Material) ?? _model);
    /// <summary>Disa elemente që llogariten bashkë: klasa më e ulët e tyre.</summary>
    public Urim Of(IEnumerable<Element> els) => _model is null ? this : With(els.Select(e => ConcreteClass.In(e.Material) ?? _model).Distinct().OrderBy(Eurocode.Fck).FirstOrDefault() ?? _model);
    /// <summary>Rregullat për elementet me këto Id (krahu dhe pushimet e shkallës, fundi dhe muret e pishinës).</summary>
    internal Urim Of(VkProject p, IEnumerable<string> ids) { if (_model is null) return this; var s = ids.ToHashSet(); return Of(p.Elements.Where(e => s.Contains(e.Id))); }
    /// <summary>Rregullat me klasën më të ulët nga disa klasa ("" = ajo e projektit).</summary>
    internal Urim Lowest(IEnumerable<string> cls) => _model is null ? this : With(cls.Select(c => c.Length > 0 ? c : _model).Distinct().OrderBy(Eurocode.Fck).FirstOrDefault() ?? _model);
    /// <summary>Klasa e këtyre rregullave kur ndryshon nga ajo e projektit, përndryshe bosh (për tipat, markat dhe shënimet).</summary>
    internal string Own => _model is null || Concrete == _model ? "" : Concrete ?? "";
    /// <summary>Klasa e betonit që i përket elementit (për modelin analitik, qendrat dhe volumet).</summary>
    public string ClassOf(Element? e) => (_model is not null || Concrete is null ? ConcreteClass.In(e?.Material) : null) ?? _model ?? Concrete ?? "C30/37";
    /// <summary>Rregullat me një klasë të zgjedhur më parë nga <see cref="Of(IEnumerable{Element})"/>; bosh = këto rregulla.</summary>
    internal Urim With(string cls) { if (cls.Length == 0 || _model is null) return this; if (cls == Concrete) return this; var c = (Urim)MemberwiseClone(); c.Concrete = cls; return c; }

    /// <summary>Kopje me tjetër Ø stafe (hekuri me dorë).</summary>
    public Urim WithStirrup(int d) { var c = (Urim)MemberwiseClone(); c.StirrupDia = d; return c; }
    /// <summary>Rregullat e një solete me traveta të zgjedhur në plan: brinja, blloku, shtresa, mbushja, tralica; bosh = këto rregulla.</summary>
    public Urim WithJoist(JoistSpec? j)
    {
        if (j is null) return this;
        var c = (Urim)MemberwiseClone();
        if (j.Rib > 0) c.JoistRib = j.Rib;
        if (j.Block > 0) c.JoistBlock = j.Block;
        if (j.Topping > 0) c.JoistTopping = j.Topping;
        if (j.Fill.Length > 0) c.JoistBrick = j.Brick;
        if (j.Precast is { } pre) c.JoistPrecast = pre;
        return c;
    }
    /// <summary>Kopje e cekët (ndryshimet me dorë të një kolone).</summary>
    public Urim Copy() => (Urim)MemberwiseClone();

    /// <summary>Forma e stafave të kolonave drejtkëndëshe: bosh = sipas shufrave; perimetri, çifte, romb, rrjetë.</summary>
    public string ColumnTies { get; set; } = "";
    /// <summary>Këmbët e stafave sipas b / h (vendet ku kalojnë krahët e stafave); 0 = sipas formës (<see cref="ColumnTies"/>).</summary>
    public int ColumnLegsB { get; set; }
    public int ColumnLegsH { get; set; }
    /// <summary>Këmba e shufrave të kolonës te themeli: jashtë (Urimi), brenda, drejt.</summary>
    public string ColumnFoot { get; set; } = "jashtë";
    /// <summary>Maja e kolonës: kthim 90° brenda (Urimi), jashtë, drejt.</summary>
    public string ColumnTop { get; set; } = "brenda";

    public static double Area(double d) => Math.PI * d * d / 4.0;
    /// <summary>Pesha njësi (kg/m) e shufrës Ø d: d²/162.</summary>
    public static double KgPerM(double d) => d * d * 0.00617;

    /// <summary>Mbivendosja e shufrave të kolonës (mm), sipas EC2 me α6, rrumbullakosur 50 mm.</summary>
    public double Lap(double d) => LapFactor > 0
        ? Num.Up(LapFactor * d, 10)
        : Num.Up(Eurocode.Lap(d, Fck, Fyk, LapAlpha6), LengthStep);
    /// <summary>Mbivendosja shprehur në Ø (për shënimet).</summary>
    public double LapInDia(double d) => Lap(d) / d;
    /// <summary>Gjatësia e ankorimit me kthesë (EC2 8.4.4, α1 = 0.7).</summary>
    public double Anchorage(double d) => Num.Up(Eurocode.Anchorage(d, Fck, Fyk, bent: true), 10);
    public double Foot(double d) => Num.Up(Math.Max(15 * d, FootMin), LengthStep);
    public double TopHook(double d) => Num.Up(Math.Max(15 * d, TopHookMin), LengthStep);
    public double StirrupHook(double d) => Num.Up(Math.Max(StirrupHookFactor * d, StirrupHookMin), 10);
    /// <summary>Mbivendosja e mureve (EC2 8.7.3, α6 = 1.5: e gjithë faqja mbivendoset mbi soletë).</summary>
    /// <summary>
    /// Mbivendosja e trarëve (EC2 8.7.3, α6 = 1.5): sipër kushte të dobëta lidhjeje (η1 = 0.7) kur h &gt; 250 mm,
    /// poshtë kushte të mira.
    /// </summary>
    public double BeamLap(double d, bool top, double h = 500) => LapFactor > 0
        ? Num.Up(LapFactor * d, 10)
        : Num.Up(Eurocode.Lap(d, Fck, Fyk, LapAlpha6, goodBond: !(top && h > 250)), LengthStep);
    public double WallLap(double d) => Num.Up(Eurocode.Lap(d, Fck, Fyk, 1.5), LengthStep);
    /// <summary>Krahu i kapëses U (mm).</summary>
    public double CapLeg(double d) => WallCapLeg > 0 ? WallCapLeg : WallLap(d);
    /// <summary>Këmba e kthimit të mureve dhe arkitrave (VAEKU: 15 cm për Ø12, 20 cm për Ø16–Ø20).</summary>
    public double WallHook(double d) => Num.Up(Math.Max(10 * d, 150), LengthStep);
    /// <summary>Largësia maksimale ndërmjet shufrave të mbajtura nga stafat.</summary>
    public double MaxRestrained => Math.Min(ColumnBarMaxSpacing, Eurocode.MaxRestrainedDistance(Class));

    public static Urim LoadOrDefault(string? path)
    {
        if (path is null || !File.Exists(path)) return Default;
        return System.Text.Json.JsonSerializer.Deserialize<Urim>(File.ReadAllText(path), VkJson.Options) ?? Default;
    }
}
