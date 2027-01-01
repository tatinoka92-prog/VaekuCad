using System.Text.Json.Serialization;

namespace Vk.Core;

/// <summary>
/// Modeli i shkëmbimit "vk-cad/1" (skedari vk_cad.json). E prodhon Revit-i
/// (moduli revit/vk_cadexport.cs) ose MIDAS-i (Sources/MidasSource.cs);
/// pluginu i AutoCAD-it lexon vetëm këtë. Të gjitha gjatësitë janë në mm.
/// </summary>
public sealed class VkProject
{
    public string Schema { get; set; } = "vk-cad/1";
    /// <summary>"revit", "midas" ose "revit+midas".</summary>
    public string Source { get; set; } = "";
    public ProjectInfo Info { get; set; } = new();
    public List<Level> Levels { get; set; } = new();
    public List<Grid> Grids { get; set; } = new();
    public List<Element> Elements { get; set; } = new();
    /// <summary>Kullat (objektet) mbi katet e përbashkëta; null = një objekt i vetëm.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Tower>? Towers { get; set; }
    /// <summary>Ngarkesat e vizatuara te plani; null = vetëm ato të rregullave. Lista zëvendësohet kur ndryshon (kopjet e gjeometrisë e ndajnë).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Analysis.LoadItem>? Loads { get; set; }
    /// <summary>Vendimet për modelin analitik (hapi 4): çfarë nuk shkon te MIDAS dhe cilat vërejtje u pranuan. Zëvendësohet kur ndryshon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Analysis.MidasChoice? Midas { get; set; }
    /// <summary>Muret që përdoruesi i grupoi të armohen bashkë; null = vetëm bashkimet që gjen programi. Lista zëvendësohet kur ndryshon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Analysis.WallGroup>? WallGroups { get; set; }

    /// <summary>Forcat e analizës së fundit te MIDAS (hapi 6), të lidhura me elementet sipas Id. E përbashkët për të gjitha kopjet; nuk ndryshohet.</summary>
    [JsonIgnore] public Sources.MidasForces? Results { get; set; }

    /// <summary>Ndryshimet e planit që nuk u zbatuan dot te ky model, me arsyen (<see cref="Edit.PlanEdit.ApplyAll"/>): elementi i tyre nuk ekziston më.</summary>
    [JsonIgnore] public IReadOnlyList<string> Skipped { get; set; } = Array.Empty<string>();

    /// <summary>Trarët pa forca nga analiza: forcat nga ngarkesat vertikale e gjithë ndërtesës (<see cref="Analysis.BeamGravity"/>), sipas Id-së.</summary>
    [JsonIgnore] internal Dictionary<string, Sources.MemberForces>? GravityForces { get; set; }
    /// <summary>N (kN) e kolonave vetëm nga ngarkesa e përhershme G, për nyjet pa forca nga MIDAS (<see cref="Analysis.Beams.NuDead"/>).</summary>
    [JsonIgnore] internal Dictionary<string, double>? DeadN { get; set; }
    /// <summary>Një pjesë e ndërtesës (prova e seksioneve): ngarkesat e soletave nuk janë të gjitha këtu, prandaj forcat merren nga ndërtesa e tërë.</summary>
    [JsonIgnore] internal bool GravityHeld { get; set; }
    /// <summary>
    /// Ndërtesa e tërë, kur ky model është vetëm një pjesë e saj (prova e seksioneve): nga ajo lexohet ç'ka përreth murit – ku është dheu, soletat që
    /// e mbajnë, themeli – përndryshe kafazi brenda bodrumit do të dilte si mur i jashtëm. Null = modeli është i plotë.
    /// </summary>
    [JsonIgnore] internal VkProject? Building { get; set; }
    /// <summary>Forcat normale nga ngarkesat vertikale të ndërtesës së tërë, sipas pjesës së ngarkesës së lëvizshme: llogariten një herë për të gjitha provat.</summary>
    [JsonIgnore] internal System.Collections.Concurrent.ConcurrentDictionary<double, Dictionary<string, double>>? BuildingLoads { get; set; }
    /// <summary>Elementet përreth: të ndërtesës së tërë kur ky model është pjesë e saj.</summary>
    [JsonIgnore] internal List<Element> Around => (Building ?? this).Elements;

    /// <summary>Panelet pa soletë u kthyen në soleta me traveta kur u lexua modeli (<see cref="Analysis.JoistPanels"/>): plani nuk i shton më vetë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool PanelsFilled { get; set; }

    public IEnumerable<Element> Of(Cat c) => Elements.Where(e => e.Cat == c);

    /// <summary>Ndryshimet me dorë të inxhinierit (vk_manual.json): projektuesit i respektojnë kur armojnë.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Rules.ManualFile Manual { get; set; } = new();

    /// <summary>
    /// Zgjedhjet e fundit të projektuesve për çdo element ("tra:id", "mur:id", "soletë:id", "themel:id"), me çelësat dhe formatin e
    /// ndryshimeve me dorë ("sipër" = "3Ø16", "stafat" = "Ø8/10/20"…): redaktori live i tregon si vlerat aktuale.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public System.Collections.Concurrent.ConcurrentDictionary<string, Dictionary<string, string>> Chosen { get; } = new();
    /// <summary>Trarët me armim të përbashkët: çelësi i linjës → çelësat e tipit të saj (<see cref="Rules.BeamTypes"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal Dictionary<string, List<string>> BeamKin { get; } = new();
    /// <summary>Skajet ku momenti i vlerësuar i linjës u ul (<see cref="Analysis.BeamGravity.Ease"/>): prej tyre nis armimi i përbashkët i trarëve të njëjtë.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal System.Collections.Concurrent.ConcurrentDictionary<string, (int Span, bool Left, double K, bool Elastic, double Gain)[]> BeamEase { get; } = new();
    /// <summary>Kolonat me armim të përbashkët: elementi i poshtëm → armimi i tipit (<see cref="Rules.ColumnTypes"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal Dictionary<string, Rules.ColumnTypes.Share> ColumnShare { get; } = new();

    /// <summary>Niveli më i afërt me kuotën z (brenda tolerancës), përndryshe null.</summary>
    public Level? LevelAt(double z, double tol = 60) =>
        Levels.Where(l => Math.Abs(l.Elev - z) <= tol).OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault();

    /// <summary>Katet e një kulle nga poshtë lart, me të përbashkëtat; "" = vetëm të përbashkëtat (te një objekt i vetëm: të gjitha).</summary>
    public List<Level> LevelsOf(string tower) => Levels.Where(l => l.Tower.Length == 0 || l.Tower == tower).OrderBy(l => l.Elev).ToList();

    /// <summary>Kulla ku bie një pikë e planit; null = jashtë kullave (vetëm kate të përbashkëta) ose projekt pa kulla.</summary>
    public Tower? TowerAt(P2 q) => Towers?.FirstOrDefault(t => t.Zone.Count >= 3 && Geo.Inside(t.Zone, q));

    /// <summary>Katet që vlejnë te një vend i planit, nga poshtë lart: të përbashkëtat dhe ato të kullës që qëndron aty.</summary>
    public List<Level> LevelsAt(P2 q) => Towers is { Count: > 0 } ? LevelsOf(TowerAt(q)?.Name ?? "") : Levels.OrderBy(l => l.Elev).ToList();
    /// <summary>Niveli më i afërt me kuotën z te një vend i planit (dy kulla mund të kenë kate në të njëjtën kuotë).</summary>
    public Level? LevelAt(double z, P2 q, double tol = 60) => Towers is { Count: > 0 }
        ? LevelsAt(q).Where(l => Math.Abs(l.Elev - z) <= tol).OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault() : LevelAt(z, tol);
    /// <summary>Akset që vlejnë te një vend i planit: kulla me akse të vetat ka vetëm ato.</summary>
    public List<Grid> GridsAt(P2 q) => TowerAt(q) is { } t && Grids.Any(g => g.Tower == t.Name) ? Grids.Where(g => g.Tower == t.Name).ToList() : Grids.Where(g => g.Tower.Length == 0).ToList();

    /// <summary>
    /// Projekti siç shihet nga një kullë: katet e saj me të përbashkëtat dhe akset e saj (ato të projektit priten 3 m jashtë zonës). Elementet
    /// janë të gjitha. Te "" (pjesa e përbashkët) dhe te projekti pa kulla: vetë projekti.
    /// </summary>
    public VkProject Scope(string tower)
    {
        if (tower.Length == 0 || Towers?.FirstOrDefault(t => t.Name == tower) is not { } tw) return this;
        var b = Geo.BoundsOf(tw.Zone);
        var c = new VkProject { Source = Source, Info = Info, Levels = LevelsOf(tower), Grids = GridsAt(b.Center).Select(g => Edit.PlanTowers.Clip(g, tw.Zone, 3000)).OfType<Grid>().ToList(), Manual = Manual, Elements = Elements, Loads = Loads, Midas = Midas, WallGroups = WallGroups, PanelsFilled = PanelsFilled, Results = Results, Whole = Whole ?? this };
        foreach (var (k, v) in Chosen) c.Chosen[k] = v; foreach (var (k, v) in BeamKin) c.BeamKin[k] = v; foreach (var (k, v) in BeamEase) c.BeamEase[k] = v; foreach (var (k, v) in ColumnShare) c.ColumnShare[k] = v;
        return c;
    }

    /// <summary>Te pamja e një kulle (<see cref="Scope"/>): projekti i plotë me të gjitha kullat.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal VkProject? Whole { get; private init; }

    /// <summary>I njëjti projekt me vetëm këto elemente (të njëjtat objekte, jo kopje).</summary>
    internal VkProject With(List<Element> only)
    {
        var c = new VkProject { Source = Source, Info = Info, Levels = Levels, Grids = Grids, Towers = Towers, Manual = Manual, Elements = only, Loads = Loads, Midas = Midas, WallGroups = WallGroups, PanelsFilled = PanelsFilled, Results = Results }; foreach (var (k, v) in Chosen) c.Chosen[k] = v; foreach (var (k, v) in BeamKin) c.BeamKin[k] = v; foreach (var (k, v) in BeamEase) c.BeamEase[k] = v; foreach (var (k, v) in ColumnShare) c.ColumnShare[k] = v; return c;
    }

    public Tower? TowerOf(Element e) => Towers is not { Count: > 0 } ? null : TowerAt(e.Outline.Count >= 3 ? Geo.Centroid(e.Outline.Select(q => q.XY).ToList()) : (e.P1.XY + e.P2.XY) / 2);
}

/// <summary>
/// Katet sipas vendit në plan. Te një projekt me disa kulla dy kate të ndryshme mund të jenë në të njëjtën kuotë: elementi i kullës A
/// krahasohet vetëm me katet e përbashkëta dhe ato të A-së. Pa kulla: të gjitha katet, pa asnjë llogaritje.
/// </summary>
public sealed class LevelBook
{
    readonly VkProject _p; readonly Dictionary<string, List<Level>> _by = new(); readonly bool _one;
    /// <summary>Të gjitha katet nga poshtë lart; te kullat: të përbashkëtat, pastaj kulla pas kulle.</summary>
    public List<Level> All { get; }
    public VkProject Project => _p;
    public LevelBook(VkProject p)
    {
        _p = p; _one = p.Towers is not { Count: > 0 };
        if (_one) { All = p.Levels.OrderBy(l => l.Elev).ToList(); return; }
        foreach (var t in p.Towers!) _by[t.Name] = p.LevelsOf(t.Name);
        _by[""] = p.LevelsOf(""); All = _by[""].ToList();
        foreach (var t in p.Towers!) All.AddRange(p.Levels.Where(l => l.Tower == t.Name).OrderBy(l => l.Elev));
    }
    public List<Level> Of(string tower) => _one ? All : _by.GetValueOrDefault(tower) ?? _by[""];
    public List<Level> At(P2 q) => _one ? All : Of(_p.TowerAt(q)?.Name ?? "");
    public List<Level> For(Element e) => _one ? All : Of(_p.TowerOf(e)?.Name ?? "");
}

public sealed class ProjectInfo
{
    public string Name { get; set; } = "";
    /// <summary>OBJEKTI në tabelën e fletës.</summary>
    public string Object { get; set; } = "";
    public string Location { get; set; } = "";
    public string Investor { get; set; } = "";
    public string Designer { get; set; } = "VAEKU";
    public string Engineer { get; set; } = "";
    public string Checker { get; set; } = "";
    public string Phase { get; set; } = "PROJEKT ZBATIMI";
    public string Date { get; set; } = "";
    /// <summary>Betoni dhe çeliku që shkruhen në fletë: të rregullave kur janë dhënë, përndryshe të modelit (<see cref="Materials"/>).</summary>
    public string Concrete { get; set; } = "C30/37";
    public string Steel { get; set; } = "B500C";
    /// <summary>Siç erdhën nga Revit/MIDAS, para se rregullat t'i zëvendësonin (null = ende të pazëvendësuara).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ModelConcrete { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ModelSteel { get; set; }
    /// <summary>Klasën e betonit e japin rregullat: vlen për çdo element, edhe për ata me klasë të vetën te modeli.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool OneConcrete { get; set; }
    public double CoverColumn { get; set; } = 30;
    public double CoverBeam { get; set; } = 30;
    public double CoverWall { get; set; } = 25;
    public double CoverSlab { get; set; } = 25;
    public double CoverFoundation { get; set; } = 50;
    /// <summary>Rrotullimi i modelit origjinal (°) që u hoq gjatë ngarkimit (ModelFrame.Align); 0 = akset ishin horizontale.</summary>
    public double FrameRotation { get; set; }
    /// <summary>Ku ishte origjina e re (kryqëzimi i parë i akseve) në koordinatat e modelit origjinal (mm).</summary>
    public P2 FrameOrigin { get; set; }

    public ProjectInfo Copy() => (ProjectInfo)MemberwiseClone();

    /// <summary>
    /// Betoni dhe çeliku i rregullave (vk_rregullat.json) edhe në shënimet e fletëve, jo ai që gjendet te modeli (p.sh. betoni i varfër
    /// nga Revit-i): një klasë për gjithë projektin. Kur rregulli hiqet, kthehen klasat e modelit, edhe ato të elementeve.
    /// </summary>
    public void Materials(string? concrete, string? steel)
    {
        OneConcrete = concrete is not null;
        if (concrete is not null || ModelConcrete is not null) { ModelConcrete ??= Concrete; Concrete = concrete ?? ModelConcrete; }
        if (steel is not null || ModelSteel is not null) { ModelSteel ??= Steel; Steel = steel ?? ModelSteel; }
    }
}

public sealed class Level
{
    public string Name { get; set; } = "";
    /// <summary>Kuota në mm (0 = ±0.00).</summary>
    public double Elev { get; set; }
    /// <summary>Kulla së cilës i takon kati; "" = i përbashkët (nëntoka) ose projekt me një objekt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Tower { get => _tower; set => _tower = value ?? ""; }
    string _tower = "";
    /// <summary>Çelësi që mbetet kur kati riemërtohet te plani; "" = emri nga burimi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Key { get => _key; set => _key = value ?? ""; }
    string _key = "";
    /// <summary>Kati tip që përsërit ky kat (çelësi i tij): ç'vizatohet te njëri del edhe te tjetri; "" = kat më vete.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Tip { get => _tip; set => _tip = value ?? ""; }
    string _tip = "";
    [JsonIgnore] public string Id => _key.Length > 0 ? _key : Name;
}

/// <summary>Një kullë (objekt) e projektit: ngrihet mbi katet e përbashkëta, me katet, lartësitë dhe emrat e vet.</summary>
public sealed class Tower
{
    public string Name { get; set; } = "";
    /// <summary>Zona në plan (kontur i mbyllur): elementet brenda saj, mbi katet e përbashkëta, i takojnë kullës.</summary>
    public List<P2> Zone { get; set; } = new();
    /// <summary>Kulla tip: e njëjtë me këtë kullë (një projekt, dy ose më shumë ndërtime); "" = kullë më vete ose variant.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Like { get => _like; set => _like = value ?? ""; }
    string _like = "";
    /// <summary>Çelësi i kopjes (id-të e elementeve të saj mbarojnë me "@çelësi"); "" = kullë nga modeli.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Key { get => _key; set => _key = value ?? ""; }
    string _key = "";
}

public sealed class Grid
{
    public string Name { get; set; } = "";
    public P2 A { get; set; }
    public P2 B { get; set; }
    /// <summary>Aksi harkor: qendra e harkut (harku nga A te B, kundër orës); null = aks i drejtë.</summary>
    public P2? C { get; set; }
    /// <summary>Kulla së cilës i takon aksi; "" = i gjithë projekti.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Tower { get => _tower; set => _tower = value ?? ""; }
    string _tower = "";
}

[JsonConverter(typeof(JsonStringEnumConverter<Cat>))]
/// <summary>Kategoritë; Stair = krah ose pushim shkalle (P1 → P2 = shtegu i ngjitjes, Outline = gjurma në plan).</summary>
public enum Cat { Column, Beam, Wall, Slab, Foundation, Other, Stair }

public sealed class Element
{
    public string Id { get; set; } = "";
    public Cat Cat { get; set; }
    /// <summary>Marka: K1, T1-1, M1, S20… (nga Revit ose e caktuar nga pluginu).</summary>
    public string Mark { get; set; } = "";
    public string Type { get; set; } = "";
    /// <summary>Kolona: b sipas aksit lokal x; tra: gjerësia; mur/soletë: trashësia.</summary>
    public double B { get; set; }
    /// <summary>Kolona: h sipas aksit lokal y; tra: lartësia.</summary>
    public double H { get; set; }
    /// <summary>Kolona: qendra e bazës; tra/mur: fillimi i aksit (kolona/tra: në kuotën e sipërme të trarit).</summary>
    public P3 P1 { get; set; }
    /// <summary>Kolona: qendra e majës; tra/mur: fundi i aksit.</summary>
    public P3 P2 { get; set; }
    /// <summary>Rrotullimi i kolonës në plan (radianë).</summary>
    public double Angle { get; set; }
    /// <summary>Konturi i soletës/themelit (në kuotën e sipërme).</summary>
    public List<P3> Outline { get; set; } = new();
    /// <summary>Soleta/themeli: hapjet (shahti i ashensorit, shkallët, vrimat), konturë të mbyllura në kuotën e sipërme.</summary>
    public List<List<P3>> Holes { get; set; } = new();
    /// <summary>Shkallët: numri i ngjitjeve (rizerëve) të krahut; 0 = pushim.</summary>
    public int Steps { get; set; }
    /// <summary>
    /// Shkallët: vija e ecjes së krahut të lakuar (helikoidale/spirale) – pikat në plan nga ngritja e parë te e fundit, z rritet
    /// njëtrajtësisht nga kuota e poshtme te e sipërmja. Muret: boshti me hark, nga P1 te P2 (<see cref="Analysis.CurveAxis"/>).
    /// Mungon (null) te krahët dhe muret e drejtë: aty vija është P1 → P2.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<P3>? Path { get; set; }
    /// <summary>Kolona: profili i prerjes (rreth, L, T, ovale…). Mungon → drejtkëndësh B × H.</summary>
    public Profile? Profile { get; set; }
    /// <summary>Kolona: kapiteli / pllaka e trashësimit në majë (nën soletë).</summary>
    public Capital? Capital { get; set; }
    /// <summary>Kolona: konsolat e këtij kati (EC2 J.3).</summary>
    public List<Corbel> Corbels { get; set; } = new();
    /// <summary>Muri: hapjet (dyer, dritare) – nga Revit (inserts) ose të dhëna me dorë.</summary>
    public List<Opening> Openings { get; set; } = new();
    public string BaseLevel { get; set; } = "";
    public string TopLevel { get; set; } = "";
    public string Material { get; set; } = "";
    /// <summary>Kolona: përmasat origjinale (Revit/MIDAS) kur seksioni ndryshohet në plugin (ManualSpec.Section); 0 = pa ndryshim.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double SrcB { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double SrcH { get; set; }
    /// <summary>Kërkesat për hekur nga MIDAS (mm², mm²/m).</summary>
    public Requirement? Req { get; set; }
    /// <summary>Elementet MIDAS që i përgjigjen këtij elementi.</summary>
    public List<int> MidasIds { get; set; } = new();
    public List<RebarSet> Rebar { get; set; } = new();
    /// <summary>Hekuri i Revit-it i lënë mënjanë, kur armimin e bën programi (<see cref="Sources.RevitRebar.Use"/>).</summary>
    [JsonIgnore] public List<RebarSet>? Aside { get; set; }

    /// <summary>
    /// Roli i themelit i gjetur nga pluginu (PileDesign.Normalize): "pilotë" (P1 = maja, P2 = koka, B = D) ose "kokë"
    /// (koka mbi pilota: konturi, B = h). Bosh për elementet e tjera.
    /// </summary>
    [JsonIgnore] public string Role { get; set; } = "";
    /// <summary>Soleta me traveta: përmasat e saj kur ndryshojnë nga rregullat (dritarja e planit); null = sipas rregullave.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JoistSpec? Joist { get; set; }
    /// <summary>Kërkesat origjinale nga MIDAS-i kur Req plotësohet nga rregullat (trarët lidhës).</summary>
    [JsonIgnore] public Requirement? MidasReq { get; set; }
    /// <summary>Trau i themelit (Role "tra themeli"): krahu, lartësia e plotë dhe kërkesat mbi tokë elastike (Rules.GroundBeams).</summary>
    [JsonIgnore] public Rules.GroundBeam? Ground { get; set; }
    /// <summary>Trau pa forca nga analiza: momentet dhe prerja nga ngarkesat vertikale (<see cref="Analysis.BeamGravity"/>); nuk ruhet, rillogaritet sa herë.</summary>
    [JsonIgnore] public Analysis.BeamDemand? Gravity { get; set; }

    /// <summary>Kopje e cekët pa armimin.</summary>
    public Element Shell() { var c = (Element)MemberwiseClone(); c.Rebar = new(); return c; }

    [JsonIgnore] public double Length => (P2 - P1).Len;
    /// <summary>Muri: gjatësia e boshtit në plan (harku i matur sipas lakimit); të tjerat: largësia P1–P2 në plan.</summary>
    [JsonIgnore] public double PlanLength => Analysis.CurveAxis.Of(this)?.Len ?? (P2 - P1).XY.Len;
}

/// <summary>
/// Travetat e një solete: brinja, blloku dhe mbushja e tij (polisterol ose tulla), betoni sipër dhe drejtimi (mm). 0 / bosh = si te
/// rregullat e studios.
/// </summary>
public sealed class JoistSpec
{
    /// <summary>Gjerësia e travetës (brinjës).</summary>
    public double Rib { get; set; }
    /// <summary>Hapësira ndërmjet travetave = gjerësia e bllokut.</summary>
    public double Block { get; set; }
    /// <summary>Betoni sipër blloqeve (kapaku).</summary>
    public double Topping { get; set; }
    /// <summary>"polisterol" ose "tullë".</summary>
    public string Fill { get; set; } = "";
    /// <summary>Traveta njëdrejtimëshe: "x", "y" ose bosh (drita e shkurtër).</summary>
    public string Dir { get; set; } = "";
    /// <summary>Traveta të parapërgatitura me tralicë (true), të derdhura në vend (false), si te rregullat (null).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? Precast { get; set; }
    [JsonIgnore] public bool Brick => Fill.StartsWith("tull", StringComparison.OrdinalIgnoreCase);
    /// <summary>Këndi i travetave dhe nisja e blloqeve, të vëna me dorë te panelet e kësaj solete (dritarja e planit); bosh = automatik.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<JoistTurn>? Turns { get; set; }
    public JoistSpec Copy() { var c = (JoistSpec)MemberwiseClone(); c.Turns = Turns?.Select(t => t.Copy()).ToList(); return c; }
}

/// <summary>Këndi i travetave me dorë për një panel (<see cref="At"/>: një pikë brenda tij) ose për gjithë soletën (At bosh).</summary>
public sealed class JoistTurn
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public P2? At { get; set; }
    /// <summary>Gradë nga X, kundër orës; bosh = automatik (sipas trarëve).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Angle { get; set; }
    /// <summary>Cepi ku nis blloku i parë; bosh = blloqet të qendërzuara te paneli.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public P2? Start { get; set; }
    [JsonIgnore] public bool Empty => Angle is null && Start is null;
    public JoistTurn Copy() => (JoistTurn)MemberwiseClone();
}

/// <summary>
/// Hapja në mur: <see cref="Offset"/> nga P1 përgjatë aksit deri te faqja e parë e hapjes, gjerësia,
/// parapeti dhe koka nga baza e murit (mm). Dera: Sill = 0.
/// </summary>
public sealed class Opening
{
    public double Offset { get; set; }
    public double Width { get; set; }
    public double Sill { get; set; }
    public double Head { get; set; }
    /// <summary>"derë" ose "dritare".</summary>
    public string Kind { get; set; } = "derë";
}

public sealed class Requirement
{
    /// <summary>Kolona: sipërfaqja totale e hekurit gjatësor (mm²).</summary>
    public double AsLong { get; set; }
    /// <summary>Tra: hekuri i sipërm/poshtëm në I, M, J (mm²).</summary>
    public double[]? AsTop { get; set; }
    public double[]? AsBot { get; set; }
    /// <summary>Stafat: Asw/s (mm²/m).</summary>
    public double AsShear { get; set; }
    /// <summary>Kolona: forca aksiale e projektimit, shtypja më e madhe (kN, pozitive në shtypje).</summary>
    public double NEd { get; set; }
    /// <summary>Kolona: shtypja më e vogël në kombinimet sizmike (kN), negative = tërheqje; 0 = e panjohur → merret NEd.</summary>
    public double NEdMin { get; set; }
    public string Source { get; set; } = "";
    /// <summary>
    /// Kolona: forcat e skajeve në kombinimet e MIDAS-it (tabela BEAMFORCE), në boshtet e kolonës. Kur ka forca, pluginu e projekton vetë
    /// kolonën (Rules.ColumnAnalysis) dhe AsLong, NEd, NEdMin dalin nga analiza.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Rules.ColumnForce>? Forces { get; set; }
    /// <summary>As,nev nga tabela e projektimit të MIDAS-it (mm²), e ruajtur kur analiza e pluginit e zëvendëson AsLong.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double MidasAs { get; set; }
    /// <summary>Rezultati i analizës së fundit (kesh; rillogaritet kur ndryshon seksioni ose rregullat).</summary>
    [JsonIgnore] public Rules.ColumnAnalysisResult? Analysis { get; set; }
    /// <summary>Analizat e bëra me këto forca, për çdo seksion dhe rregull të provuar: ndahen mes kopjeve të projektit.</summary>
    [JsonIgnore] internal System.Collections.Concurrent.ConcurrentDictionary<string, Rules.ColumnAnalysisResult>? Cache { get; set; }
    /// <summary>Trau: mbështjellëset nga forcat e MIDAS-it, përgjatë gjithë gjatësisë.</summary>
    [JsonIgnore] public Analysis.BeamDemand? Beam { get; set; }
    /// <summary>Kolona: veprimi i këmbës së saj mbi themelin për çdo kombinim të analizës (N, momentet dhe prerja).</summary>
    [JsonIgnore] public List<Rules.FootAct>? Feet { get; set; }
    /// <summary>Kolona: e njëjta gjë te maja e saj, për momentin që merr nga soleta pa trarë.</summary>
    [JsonIgnore] public List<Rules.FootAct>? Heads { get; set; }

    /// <summary>N në shfrytëzim (G + Q, kN) kur e jep analiza; 0 = e panjohur → <see cref="Foot"/> / <see cref="Rules.Urim.SlsFactor"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double NSls { get; set; }
    /// <summary>Forca që i jepet themelit: shtypja më e madhe e të gjitha kombinimeve; <see cref="NEd"/> i kolonës është vetëm ai i tërmetit (νd).</summary>
    [JsonIgnore] public double Foot => Forces is { Count: > 0 } f ? Math.Max(NEd, f.Max(x => x.N)) : NEd;
    /// <summary>N për tokën: G + Q, ose N e tërmetit / <paramref name="factor"/> kur është më e madhe (në tërmet toka lejohet deri factor·σlej).</summary>
    public double Serve(double factor) => NSls > 0 ? Math.Max(NSls, (Forces?.Where(x => x.Seismic).Select(x => x.N).DefaultIfEmpty(0).Max() ?? 0) / factor) : Foot / factor;

    /// <summary>Kopje e pavarur; swap = ndërron drejtimet b ↔ h të forcave (kolona e Revit-it e kthyer 90° ndaj MIDAS-it).</summary>
    public Requirement Clone(bool swap) => new()
    {
        AsLong = AsLong, AsTop = AsTop?.ToArray(), AsBot = AsBot?.ToArray(), AsShear = AsShear, NEd = NEd, NEdMin = NEdMin, NSls = NSls,
        Source = Source, MidasAs = MidasAs, Beam = Beam, Cache = swap ? null : Cache, Feet = swap ? Feet?.Select(f => f.Swapped()).ToList() : Feet, Heads = swap ? Heads?.Select(f => f.Swapped()).ToList() : Heads,
        Forces = Forces?.Select(f => swap ? f.Swapped() : f.Copy()).ToList(),
    };
}

/// <summary>
/// Një bashkësi shufrash identike (si Rebar në Revit): forma e shufrës së parë
/// (vija qendrore), sasia dhe vektori i shpërndarjes (nga shufra e parë te e fundit).
/// </summary>
public sealed class RebarSet
{
    public string Id { get; set; } = "";
    public double Dia { get; set; }
    public int Count { get; set; } = 1;
    /// <summary>Hapi (mm); 0 kur shufrat nuk kanë hap të njëtrajtshëm.</summary>
    public double Spacing { get; set; }
    /// <summary>drejt | kthese | hark (shufra e drejtë që ndjek murin me hark) | L | U | stafe | kapak | tjeter</summary>
    public string Shape { get; set; } = "drejt";
    /// <summary>Gjatësia e një shufre (mm). Nëse 0, llogaritet nga vija qendrore.</summary>
    public double Length { get; set; }
    /// <summary>Vija qendrore e shufrës së parë (kulmet e poliliniesë, mm).</summary>
    public List<P3> Curve { get; set; } = new();
    /// <summary>Zhvendosja nga shufra e parë te e fundit (0 kur Count = 1).</summary>
    public P3 Dist { get; set; }
    public string Comment { get; set; } = "";
    public string Partition { get; set; } = "";
    /// <summary>Numri i pozicionit nga Revit (nëse ka).</summary>
    public string Mark { get; set; } = "";
    /// <summary>"" = nga Revit (i modeluar), "auto" = rregullat VK, "dore" = i futur me dorë në AutoCAD (VKHEKUR).</summary>
    public string Origin { get; set; } = "";
    /// <summary>Muret: pjesa e armimit (shih Rules.WallPart: V, VS, H, AN, SS, LD, KU, KS, LQ, HA, HD, AR, SA); bosh te të tjerat.</summary>
    public string Part { get; set; } = "";
    /// <summary>Kolonat: zona e stafave (mbivendosja, kritike poshtë, mesi, kritike lart, nyja); null te të tjerat.</summary>
    public string? Zone { get; set; }
    /// <summary>Muret: grupi i vertikaleve të zhvendosura (1 ○, 2 ◐ – skajet; 3 ● – trupi); 0 = pa grup.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Group { get; set; }
    /// <summary>
    /// Stafat: grepat 135° (te rrethi mbivendosja) alternohen nga stafa në stafë – stafa k ka grepat në qoshen
    /// (q0 + k) mod n, ku q0 është qoshja e stafës së parë (në prerje: lart-majtas). Shih <see cref="HookCorner"/>.
    /// </summary>
    public bool HooksAlternate { get; set; }

    /// <summary>Indeksi i qoshes së grepave të stafës k (0..Count-1) ndër n qoshet e mundshme, duke nisur nga q0.</summary>
    public int HookCorner(int k, int n, int q0 = 0) => n <= 0 ? 0 : HooksAlternate ? (q0 + k) % n : q0 % n;

    /// <summary>Trarët: shufra me dorë (<see cref="Rules.HandBar.Id"/>) nga vjen kjo bashkësi.</summary>
    [JsonIgnore] public string Bar { get; set; } = "";
    [JsonIgnore] public double BarLength => Length > 0 ? Length : CurveLength;
    /// <summary>
    /// Spirale (kolonë rrethore): Count = numri i spirave (rrathë në hapin Spacing, si stafat, për kontrollet),
    /// Length = gjatësia e plotë e spirales së kësaj zone (një copë nga rrotulla, jo Count copa).
    /// </summary>
    [JsonIgnore] public bool IsSpiral => Shape == "spirale";
    /// <summary>Copat e prera: spiralja është një copë; të tjerat Count copa.</summary>
    [JsonIgnore] public int Pieces => IsSpiral ? 1 : Count;
    [JsonIgnore]
    public double CurveLength
    {
        get { double s = 0; for (int i = 1; i < Curve.Count; i++) s += (Curve[i] - Curve[i - 1]).Len; return s; }
    }

    public RebarSet Copy() { var c = (RebarSet)MemberwiseClone(); c.Curve = Curve.ToList(); return c; }

    /// <summary>Muri me hark: boshti dhe hapi i shpërndarjes përgjatë tij (Dist mban vetëm kordën nga e para te e fundit).</summary>
    [JsonIgnore] public Analysis.CurveAxis? Axis { get; set; }
    [JsonIgnore] public double AxisStep { get; set; }

    /// <summary>Pozita e shufrës së k-të (0..Count-1) e zhvendosur nga e para.</summary>
    public P3 Offset(int k) => Count <= 1 ? new P3(0, 0, 0)
        : Axis is null || AxisStep == 0 || Curve.Count == 0 ? Dist * (k / (double)(Count - 1)) : Along(Curve[0], k) - Curve[0];
    P3 Along(P3 q, int k) { var l = Axis!.Local(q.XY); var g = Axis.At(l.X + k * AxisStep, l.Y); return new P3(g.X, g.Y, q.Z); }
    /// <summary>Vija e shufrës së k-të; te muri me hark kthehet bashkë me boshtin.</summary>
    public List<P3> CurveAt(int k)
    {
        if (Axis is not null && AxisStep != 0 && Count > 1) return Curve.Select(q => Along(q, k)).ToList();
        var d = Offset(k); return Curve.Select(q => q + d).ToList();
    }

    [JsonIgnore]
    public BarRole Role
    {
        get
        {
            if (Shape is "stafe" or "C" or "kapak" or "rreth" or "spirale") return BarRole.Stirrup;
            if (Shape == "lak") return BarRole.Other;     // lidhja kryesore e konsolës: lak horizontal (U në plan)
            if (Curve.Count < 2) return BarRole.Other;
            double zr = Curve.Max(p => p.Z) - Curve.Min(p => p.Z);
            var b = Box.Empty; foreach (var p in Curve) b.Add(p.XY);
            double xy = Math.Max(b.W, b.H);
            // U dhe L në plan (kapëset e mureve, L e qosheve) dhe horizontalet e thyera janë shufra të hapura, jo stafa
            if (zr < 1 && Curve.Count >= 4 && Shape is not ("U" or "L" or "kthese" or "hark")) return BarRole.Stirrup;
            if (zr > 3 * xy) return BarRole.Long;
            // fitili me këmbë të gjatë (themel i hollë) dhe shufra e kolonës së shkurtër me këmbë e kapak: pjesa më e gjatë është vertikale dhe është
            // shumica e shufrës
            var m = Curve.Zip(Curve.Skip(1)).Select(g => g.Second - g.First).OrderByDescending(v => v.Len).First();
            return Curve.Count is 3 or 4 && Math.Abs(m.Z) > 3 * m.XY.Len && m.Len > 0.5 * CurveLength ? BarRole.Long : BarRole.Other;
        }
    }
}

public enum BarRole { Long, Stirrup, Other }
