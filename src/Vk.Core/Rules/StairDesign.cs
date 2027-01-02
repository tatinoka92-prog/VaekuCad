using Vk.Core.Checks;

namespace Vk.Core.Rules;

/// <summary>Pllaka në skajin e krahut: pushimi, soleta e katit ose radieri.</summary>
public sealed class StairPlate
{
    public bool Landing { get; init; }
    public bool Ground { get; init; }
    /// <summary>Kuota e faqes së sipërme (mm).</summary>
    public double Z { get; init; }
    public double T { get; init; }
    /// <summary>Pushimi: largësia horizontale nga ngritja e krahut deri te skaji i largët (mm).</summary>
    public double Depth { get; init; }
    /// <summary>Pushimi: gjerësia tërthore (e të gjithë pushimit, mm).</summary>
    public double Width { get; init; }
    /// <summary>Kontura me brinjë të pjerrëta ose me hark ndaj krahut: shufrat priten sipas konturës.</summary>
    public bool Skew { get; init; }
    /// <summary>Trau i supozuar ndjek kordën e skajit me hark ose të thyer, jo një brinjë të drejtë.</summary>
    public bool Chord { get; set; }
    public string Id { get; init; } = "";
    public List<P2> Outline { get; init; } = new();
    /// <summary>Mbështetja te skaji i largët i pushimit ("muri M3", "tra T2-1"…).</summary>
    public string Support { get; set; } = "";
    public bool SupportFound { get; set; }
    /// <summary>Pushimi pa mbështetje në model: aksi i traut të pushimit që supozohet te skaji i largët (25×40, faqja te skaji).</summary>
    public (P2 A, P2 B)? Supposed { get; set; }
    public const double SupposedB = 250, SupposedH = 400;
    /// <summary>Në këtë kuotë modeli nuk ka as pllakë, as tra, as mur: pllaka e vizatuar është e supozuar.</summary>
    public bool Missing { get; init; }
    /// <summary>Skajin e mban vetëm një tra ose mur (pa pllakë në vazhdim): mbështetje e thjeshtë, pa moment.</summary>
    public string Rest { get; init; } = "";
    /// <summary>Sa larg vazhdon betoni pas skajit të krahut: soleta deri te buza, trau ose muri deri te faqja e largët; pa kufi kur vazhdon mbi 3 m.</summary>
    public double Room { get; internal set; } = double.MaxValue;
    /// <summary>Boshllëku mes skajit të krahut dhe betonit të parë në këtë kuotë, te vija më e keqe e gjerësisë; pa kufi kur deri në 3 m nuk ka asgjë.</summary>
    public double Gap { get; internal set; }
    /// <summary>I njëjti boshllëk te vija më e mirë: krahu prek betonin vetëm me një pjesë të gjerësisë kur ky është zero.</summary>
    public double Near { get; internal set; }
    /// <summary>Betoni mbaron afër: shufrat ndalen te skaji i tij.</summary>
    public bool Ends => !Landing && Room < double.MaxValue;
    /// <summary>Soleta përtej vazhdon mjaft (≥ 0.2·l nga mbështetja) sa pesha e saj e mban momentin mbi mbështetje; ndryshe krahu llogaritet i thjeshtë.</summary>
    public bool Continues(double l) => Landing ? SupportFound : !Missing && Rest.Length == 0 && Room + 50 >= 0.2 * l;
    /// <summary>Betoni është vetëm pas ngritjes së parë (buza e hapjes): krahu lidhet anash me pllakën, nuk qëndron mbi të.</summary>
    public bool Beside { get; internal set; }
    /// <summary>Krahu me pllakë t qëndron mbi këtë pllakë: mbi themel ose mbi një pllakë më të trashë se 1.5 t që vazhdon nën të.</summary>
    public bool Holds(double t) => !Landing && !Beside && (Ground || T > 1.5 * t);
    public string Name => Landing ? "pushimi" : Ground ? "radieri" : "soleta";
    /// <summary>E njëjta pllakë me trashësi tjetër (vetëm për llogaritjen e trashësisë së nevojshme).</summary>
    internal StairPlate At(double t) => new()
    {
        Landing = Landing, Ground = Ground, Z = Z, T = t, Depth = Depth, Width = Width, Skew = Skew, Chord = Chord, Id = Id, Outline = Outline,
        Support = Support, SupportFound = SupportFound, Supposed = Supposed, Missing = Missing, Rest = Rest, Room = Room, Gap = Gap, Near = Near, Beside = Beside,
    };
}

/// <summary>Krahu i shkallës: n ngritje me lartësi r, shkelës g, gjerësi B, pllakë t (pingul me pjerrësinë).</summary>
public sealed class StairFlight
{
    public string Id { get; init; } = "";
    public string Mark { get; init; } = "";
    public string Type { get; init; } = "";
    public string Level { get; init; } = "";
    public int N { get; init; }
    public double R { get; init; }
    public double G { get; init; }
    public double B { get; init; }
    public double T { get; init; }
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    /// <summary>Rruga e ecjes në plan: ngritja e parë → ngritja e fundit.</summary>
    public P2 From { get; init; }
    public P2 To { get; init; }
    public List<P2> Outline { get; init; } = new();
    public StairPlate Lower { get; init; } = new();
    public StairPlate Upper { get; init; } = new();
    /// <summary>Mënyra e ndërtimit (monolite, sharrë, konsol, tërthore).</summary>
    public Vk.Core.Analysis.StairForm Form { get; init; }
    /// <summary>Faqet anësore të krahut: largësia pingul nga vija From → To (majtas pozitive).</summary>
    public double W0 { get; init; }
    public double W1 { get; init; }
    public P2 Dir => (To - From).Unit;
    /// <summary>Gjatësia horizontale e krahut (n − 1)·g.</summary>
    public double Lh => (N - 1) * G;
    public double CosA => G / Math.Sqrt(R * R + G * G);
    public double SinA => R / Math.Sqrt(R * R + G * G);
    public double Slope => R / G;
    /// <summary>Trashësia vertikale e pllakës t/cosα.</summary>
    public double Tv => T / CosA;
    /// <summary>I njëjti krah me pllakë t; pushimi monolit me të (e njëjta trashësi) trashet bashkë.</summary>
    internal StairFlight At(double t)
    {
        StairPlate Pl(StairPlate x) => x.Landing && Math.Abs(x.T - T) < 1 ? x.At(t) : x;
        return new()
        {
            Id = Id, Mark = Mark, Type = Type, Level = Level, N = N, R = R, G = G, B = B, T = t, Z0 = Z0, Z1 = Z1, From = From, To = To,
            Outline = Outline, Lower = Pl(Lower), Upper = Pl(Upper), Form = Form, W0 = W0, W1 = W1,
        };
    }
}

/// <summary>Projektimi i një krahu (me pllakat e skajeve): skema, momentet, shufrat dhe kontrollet.</summary>
public sealed class FlightDesign
{
    /// <summary>
    /// Pjesa e pjerrët e kryesores poshtë, ku vihen shpërndarëset. Skajet e shufrës ndryshojnë: këmbë te pushimi i shkurtër, ose vetëm dy pika
    /// kur krahu niset nga radieri dhe mbaron te trau.
    /// </summary>
    public (P2 A, P2 B) Slope()
    {
        var p = Bars[0].Path; var u = new P2(F.G, F.R).Unit;
        return Enumerable.Range(1, p.Count - 1).Select(i => (A: p[i - 1], B: p[i])).Where(s => (s.B - s.A).Len > 1).MinBy(s => Math.Abs((s.B - s.A).Unit.Cross(u)));
    }

    public StairFlight F { get; init; } = new();
    /// <summary>"a", "b", …: emri i prerjes.</summary>
    public string Cut { get; init; } = "a";
    public int Index { get; init; }
    public double Cover { get; init; }
    public double L { get; set; }
    public double PFlight { get; set; }
    public double PLanding { get; set; }
    public double M0 { get; set; }
    public double MSpan { get; set; }
    public double MSupLo { get; set; }
    public double MSupHi { get; set; }
    public double VEd { get; set; }
    public double VRdc { get; set; }
    public double D { get; set; }
    public double AsReq { get; set; }
    public double AsTopReq { get; set; }
    public double LdLimit { get; set; }
    public double LdActual => D > 0 ? L / D : 0;
    public double DiaB { get; set; }
    public double SB { get; set; }
    public double DiaT { get; set; }
    public double ST { get; set; }
    public double DiaD { get; set; }
    public double SD { get; set; }
    public double SDT { get; set; }
    public double Lbd { get; set; }
    /// <summary>Shtrirja e hekurit sipër në krah, në plan nga gjuri i poshtëm dhe nga i sipërmi (mm), dhe më e vogla e lejuar.</summary>
    public double ReachLo { get; set; }
    public double ReachHi { get; set; }
    public double ReachMin { get; set; }
    public bool HandReach { get; set; }
    /// <summary>Ankorimi pas kryqëzimit te gjuri më i keq dhe gjatësia e nevojshme (mm).</summary>
    public (double Got, double Need) Knee { get; set; }
    public bool MonoLo { get; set; }
    public bool MonoHi { get; set; }
    public bool Manual { get; set; }
    /// <summary>Shtrirja e pllakave në prerje (s): fillimi i pllakës së poshtme dhe fundi i së sipërmes.</summary>
    public double S0 { get; set; }
    public double S1 { get; set; }
    public List<PitBar> Bars { get; } = new();
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Fail => Checks.Any(c => !c.Ok);
    internal const string NoRest = "Mbështetja e krahut";
    /// <summary>Nuk kalon për vete (jo vetëm sepse soleta ose trau ku mbështetet nuk është vizatuar ende).</summary>
    public bool Thin => Checks.Any(c => !c.Ok && c.Name != NoRest);
    /// <summary>Kur krahu nuk kalon: trashësia më e vogël (hapi 1 cm) me të cilën kalon; 0 = kalon, ose trashësia nuk e zgjidh.</summary>
    public double TNeed { get; set; }
    /// <summary>Kontrollet që nuk kalojnë, shkurt ("l/30, ulja l/d").</summary>
    public string Why => string.Join(", ", Checks.Where(c => !c.Ok).Select(c => c.Name.StartsWith("Trashësia") ? (MonoLo && MonoHi ? "l/30" : "l/25")
        : c.Name.StartsWith("Ulja") ? "ulja l/d" : c.Name.Split(" (")[0]));
    public double AsProvB => Urim.Area(DiaB) * 1000 / SB;
    public double AsProvT => Urim.Area(DiaT) * 1000 / ST;
}

/// <summary>Shkalla e një kati (një markë): krahët, pushimet dhe hekurat e pushimit; tipet e njëjta grupohen (Same).</summary>
public sealed class StairCaseDesign
{
    public string Mark { get; init; } = "";
    public string Level { get; init; } = "";
    public string LevelTo { get; init; } = "";
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    public List<FlightDesign> Flights { get; } = new();
    public List<StairPlate> Landings { get; } = new();
    public List<PitBar> LandingBars { get; } = new();
    public List<string> Ids { get; } = new();
    public List<string> Levels { get; } = new();
    public List<(string Level, double Z0, double Z1)> Storeys { get; } = new();
    /// <summary>Krahët e çdo kati, me radhën e <see cref="Storeys"/>.</summary>
    public List<List<string>> StoreyFlights { get; } = new();
    public int Same { get; set; } = 1;
    /// <summary>Katet pa përsëritje: dy shkallë të njëjta në të njëjtin kat (dy kafaze) janë ×2 në një kat.</summary>
    public List<string> Floors => Levels.Distinct().ToList();
    /// <summary>Vendi sipas akseve, vetëm kur e njëjta markë ka në këtë kat edhe një shkallë tjetër me armim ndryshe.</summary>
    public string At { get; set; } = "";
    public string Key { get; set; } = "";
    /// <summary>Betoni i llogaritjes: klasa më e ulët e krahëve dhe e pushimeve.</summary>
    public string Concrete { get; init; } = "";
    public List<string> Warnings { get; } = new();
    public IEnumerable<PitBar> Bars => Flights.SelectMany(f => f.Bars).Concat(LandingBars);
    public double Weight => Bars.Sum(b => b.Weight) * Same;
    public bool Fail => Flights.Any(f => f.Fail);
    public string Title => $"{Mark} {Level} → {LevelTo}" + (At.Length > 0 ? $" ({At})" : "");
}

/// <summary>
/// Armimi i shkallëve monolite (docs/SHKALLET_MODELET.md, R-SH1…R-SH19; RUBINI K-SH-04 i Urimit):
/// - njohja: krahët (elementet "Stair" me ngritje) dhe pushimet (pa ngritje) e së njëjtës markë; çdo skaj i krahut mbështetet
///   te pushimi (kur prek një pushim në atë kuotë) ose te soleta/radieri i katit;
/// - skema: krahu + pushimi në vijë, pllakë e thyer e mbështetur thjesht nga soleta te skaji i largët i pushimit, me ngarkesë
///   me dy nivele (krahu 25·(t/cosα + r/2), pushimi 25·t, + G2 + q); kur të dy skajet janë monolitë Mhap = 0.8·M0, Mmb = M0·8/12;
/// - kryesoret poshtë: Ø ≥ StairMinDia, s ≤ min(2t, 250), As ≥ As,min; ulja l/d (EC2 7.4.2), prerja VRd,c (6.2.2);
/// - gjunjët: faqja konkave nuk ndiqet – shufrat kryqëzohen dhe vazhdojnë drejt deri te mbulesa e faqes tjetër me ≥ lbd pas
///   pikës ku priten faqet (gjuri krah → pushimi i sipërm poshtë; pushimi i poshtëm → krah sipër); faqja konvekse: shufër e
///   përkulur; shpërndarëse Ø8/20 poshtë dhe Ø8/25 sipër, 2Ø8 shtesë te çdo gju konkav; pushimi tërthor Ø8/20 në të dy faqet.
/// </summary>
public static class StairDesign
{
    public const string Kind = "shkallë";
    /// <summary>Pushimi përtej kokës së krahut (mm): më pak se kaq hekuri i gjurit nuk hyn në beton.</summary>
    const double MinLanding = 300;
    /// <summary>Fushat e shtrirjes së hekurit sipër në krah (cm në plan).</summary>
    /// <summary>Kati ka vlerat e veta dhe ato janë të programit, edhe kur marka ka vlera me dorë.</summary>
    public const string KeyAuto = "programi";
    public const string KeyReachLo = "shtrirja poshtë", KeyReachHi = "shtrirja lart";
    /// <summary>Fushat që programi i zgjedh sipas një fushe tjetër: shpërndarëset nga kryesoret (20 %), gjatësia sipër nga Ø sipër (lbd).</summary>
    public static readonly IReadOnlyDictionary<string, string> Follows = new Dictionary<string, string> { ["shpërndarëse"] = "kryesoret", [KeyReachLo] = "sipër", [KeyReachHi] = "sipër" };

    static bool IsFlight(Element e) => e.Steps > 0 || Math.Abs(e.P2.Z - e.P1.Z) > 100;

    /// <summary>Krahët e projektit me pllakat e skajeve.</summary>
    public static List<StairFlight> Flights(VkProject p, Urim r)
    {
        var res = new List<StairFlight>();
        var all = p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3).ToList();
        var landings = all.Where(e => !IsFlight(e)).ToList();
        var book = new LevelBook(p); var marks = Vk.Core.Analysis.StairTowers.Marks(p);
        foreach (var e in all.Where(IsFlight))
        {
            var levels = book.For(e);
            // krahët e lakuar (helikoidale) nuk janë krahë të drejtë: vizatohen vetëm në prerjet në lartësi
            if (Vk.Core.Analysis.StairForms.Curved(e)) continue;
            bool up = e.P1.Z <= e.P2.Z;
            var from = up ? e.P1.XY : e.P2.XY; var to = up ? e.P2.XY : e.P1.XY;
            double z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z);
            int n = e.Steps > 0 ? e.Steps : Math.Max(2, (int)Math.Round((z1 - z0) / 170));
            var dir = (to - from).Unit; var perp = dir.Perp;
            var ol = Geo.Clean(e.Outline.Select(q => q.XY).ToList());
            double w0 = ol.Min(q => (q - from).Dot(perp)), w1 = ol.Max(q => (q - from).Dot(perp));
            double t = e.B > 0 ? e.B : 180;
            double g = n > 1 ? (to - from).Len / (n - 1) : 280;
            var lv = levels.LastOrDefault(l => l.Elev <= z0 + 50);
            res.Add(new StairFlight
            {
                Id = e.Id, Mark = marks[e.Id], Type = e.Type, Level = lv?.Name ?? Num.Level(z0),
                N = n, R = (z1 - z0) / n, G = g, B = w1 - w0, T = t, Z0 = z0, Z1 = z1, From = from, To = to, Outline = ol,
                Form = Vk.Core.Analysis.StairForms.Of(e), W0 = w0, W1 = w1,
                Lower = Plate(p, r, landings, z0, from, dir * -1, t, levels, -w1, -w0, Foot(t, (z1 - z0) / n, g)),
                Upper = Plate(p, r, landings, z1, to, dir, t, levels, w0, w1),
            });
        }
        return res;
    }

    /// <summary>
    /// Pushimet pa mbështetje në model, një herë për çdo pushim (dy krahët e tij kanë të njëjtin skaj të largët). Kur krahu i dytë
    /// kthehet me kënd te një pushim jo-drejtkëndësh, skajet e largëta janë dy: dalin të dy trarët. Kur ata do të kryqëzoheshin brenda
    /// pushimit (skaj me hark ose i thyer), del një tra i vetëm që i mban të dy krahët.
    /// </summary>
    public static List<(StairFlight Flight, StairPlate Landing)> Unsupported(VkProject p, Urim r) =>
        Flights(p, r).SelectMany(f => new[] { (f, f.Lower), (f, f.Upper) }).Where(x => x.Item2.Supposed is not null)
                     .GroupBy(x => x.Item2.Id).SelectMany(g =>
                     {
                         var o = g.OrderByDescending(x => x.Item2.Depth).ToList(); var res = o.Take(1).ToList();
                         foreach (var x in o.Skip(1).Where(x => x.Item2.Skew)) if (res.All(y => Math.Abs(Axis(x.Item2).Dot(Axis(y.Item2))) < 0.94)) res.Add(x);
                         return res.Count == 2 && Common(res[0], res[1]) is { } one ? new() { one } : res;
                     }).ToList();

    /// <summary>Një tra për të dy krahët, kur trarët e tyre kryqëzohen brenda pushimit: kalon ku vijat e mesit të krahëve dalin te skaji i largët.</summary>
    static (StairFlight, StairPlate)? Common((StairFlight F, StairPlate L) x, (StairFlight F, StairPlate L) y)
    {
        var ol = x.L.Outline; var (a, b) = x.L.Supposed!.Value; var (c, d) = y.L.Supposed!.Value; double h = StairPlate.SupposedB / 2;
        if (!x.L.Chord || !y.L.Chord || ol.Count < 3 || !Geo.Intersect(a, b, c, d, out var q) || !Geo.Inside(ol, q) && Geo.DistToPoly(ol, q) > h) return null;
        P2? Far((StairFlight F, StairPlate L) z)
        {
            var o = (z.F.To - z.F.From).Unit; bool up = ReferenceEquals(z.F.Upper, z.L); var at = (up ? z.F.To : z.F.From) + o.Perp * ((z.F.W0 + z.F.W1) / 2); if (!up) o *= -1; P2? far = null;
            for (int i = 0; i < ol.Count; i++) if (Geo.Intersect(at + o * 5, at + o * 1e5, ol[i], ol[(i + 1) % ol.Count], out var s) && (far is null || (s - at).Len > (far.Value - at).Len)) far = s;
            return far;
        }
        if (Far(x) is not { } p || Far(y) is not { } r || (r - p).Len < 300) return null;
        var u = (r - p).Unit; var n = (Geo.Centroid(ol) - p).Dot(u.Perp) >= 0 ? u.Perp : u.Perp * -1; var (l, e) = Chord(ol, (p + r) / 2 + n * h, u); if ((e - l).Len < 300) return null;
        x.L.Supposed = (l, e); return x;
    }

    static P2 Axis(StairPlate x) => (x.Supposed!.Value.B - x.Supposed.Value.A).Unit;

    /// <summary>Kontura me brinjë as paralele as pingul me krahun (sheshpushim me kënd, i thyer ose me hark).</summary>
    static bool Oblique(List<P2> ol, P2 dir)
    {
        for (int i = 0; i < ol.Count; i++) { var e = ol[(i + 1) % ol.Count] - ol[i]; if (e.Len > 60 && Math.Abs(e.Unit.Dot(dir)) is > 0.026 and < 0.99966) return true; }
        return false;
    }

    /// <summary>
    /// Pushimi jo-drejtkëndësh: thellësia matet në vazhdim të krahut (9 rreze mbi gjerësinë e tij), mbështetja kërkohet te skaji ku
    /// dalin rrezet; kur mungon, trau supozohet përgjatë atij skaji, ose te korda kur skaji është hark.
    /// </summary>
    static StairPlate SkewPlate(VkProject p, Element ld, List<P2> ol, double z, P2 at, P2 o, double t, double w0, double w1)
    {
        var perp = o.Perp; var c = Geo.Centroid(ol); var hits = new List<(P2 P, int E)>(); double mid = (w0 + w1) / 2, w = w1 - w0;
        for (int k = 0; k < 9; k++)
        {
            var q = at + perp * (mid + w * (k - 4) * 0.123) + o * 5; (P2 P, int E) best = (default, -1); double d0 = -1;
            for (int i = 0; i < ol.Count; i++) if (Geo.Intersect(q, q + o * 1e5, ol[i], ol[(i + 1) % ol.Count], out var x) && (x - q).Len > d0) { d0 = (x - q).Len; best = (x, i); }
            if (best.E >= 0) hits.Add(best);
        }
        double all = ol.Max(q => (q - at).Dot(o)), depth = hits.Count > 0 ? hits.Max(h => (h.P - at).Dot(o)) : Math.Max(0, all);
        var pl = new StairPlate { Landing = true, Skew = true, Z = z, T = t, Depth = depth, Width = depth > 1 ? Math.Abs(Geo.Area(ol)) / depth : 0, Id = ld.Id, Outline = ol };
        // mbështetja te skaji: të paktën dy nga tri pikat (skajet dhe mesi i krahut) mbi të njëjtin mur ose tra
        var pts = hits.Count >= 3 ? new[] { hits[0].P, hits[hits.Count / 2].P, hits[^1].P } : new[] { at + o * depth };
        bool Holds(P2 a, P2 b, double bw) => Math.Abs((b - a).Unit.Dot(o)) < 0.8 && pts.Count(q => Geo.DistToSeg(q, a, b) <= bw / 2 + 300) * 2 > pts.Length;
        var wall = p.Of(Cat.Wall).FirstOrDefault(x => { double zb = Math.Min(x.P1.Z, x.P2.Z); return z >= zb - 50 && z <= zb + x.H + 50 && Holds(x.P1.XY, x.P2.XY, x.B); });
        if (wall is not null) { pl.Support = "muri " + (wall.Mark.Length > 0 ? wall.Mark : wall.Type); pl.SupportFound = true; return pl; }
        var beam = p.Of(Cat.Beam).FirstOrDefault(x => Math.Abs(Math.Max(x.P1.Z, x.P2.Z) - z) <= 150 && Holds(x.P1.XY, x.P2.XY, x.B));
        if (beam is not null) { pl.Support = "tra " + (beam.Mark.Length > 0 ? beam.Mark : beam.Type); pl.SupportFound = true; return pl; }
        pl.Support = "tra pushimi (i supozuar)";
        if (hits.Count >= 2)
        {
            // brinja ku dalin më shumë rreze; hark ose brinjë e shkurtër: korda ndërmjet rrezeve të skajshme
            var g = hits.GroupBy(h => h.E).OrderByDescending(x => x.Count()).First(); P2 a = ol[g.Key], b = ol[(g.Key + 1) % ol.Count];
            if (g.Count() * 2 <= hits.Count || (b - a).Len < 0.75 * w) { a = hits[0].P; b = hits[^1].P; pl.Chord = true; }
            var u = (b - a).Unit; var n = (c - a).Dot(u.Perp) >= 0 ? u.Perp : u.Perp * -1; var m = (a + b) / 2 + n * (StairPlate.SupposedB / 2);
            var (l, h) = Chord(ol, m, u); if ((h - l).Len > 300) pl.Supposed = (l, h);
        }
        pl.Supposed ??= (at + o * Math.Max(depth - StairPlate.SupposedB / 2, 0) + perp * w0, at + o * Math.Max(depth - StairPlate.SupposedB / 2, 0) + perp * w1);
        return pl;
    }

    /// <summary>Pjesa e drejtëzës brenda konturës, rreth pikës <paramref name="m"/>.</summary>
    static (P2 A, P2 B) Chord(List<P2> ol, P2 m, P2 u)
    {
        P2 End(P2 d) { double best = 0; for (int i = 0; i < ol.Count; i++) if (Geo.Intersect(m, m + d * 1e5, ol[i], ol[(i + 1) % ol.Count], out var x) && (best == 0 || (x - m).Len < best)) best = (x - m).Len; return m + d * best; }
        return (End(u * -1), End(u));
    }

    /// <summary>Gjatësia horizontale e këmbës së krahut mbi pllakën poshtë: ku faqja e poshtme e pjerrët del mbi të.</summary>
    internal static double Foot(double t, double rise, double going) => rise > 1 ? t * Math.Sqrt(rise * rise + going * going) / rise : 0;

    /// <summary>A ka beton nën të gjithë këmbën e krahut (në gjerësi dhe deri ku del faqja e poshtme)?</summary>
    static bool Below(VkProject p, StairPlate x, P2 at, P2 inward, double w0, double w1, double foot)
    {
        var c = Vk.Core.Analysis.Concrete.Near(p, at, foot + 500, x.Z - x.T, x.Z);
        return new[] { w0 + 60, (w0 + w1) / 2, w1 - 60 }.All(w => new[] { Math.Min(50, foot / 2), Math.Max(foot - 30, foot / 2) }.All(s => c.Has(at + inward.Perp * w + inward * s, x.Z - x.T / 2)));
    }

    /// <summary>Boshllëku deri te betoni i parë dhe sa larg vazhdon ai pas skajit të krahut, në tre vija të gjerësisë së tij, te faqja e sipërme dhe e poshtme e pllakës.</summary>
    static (double Gap, double Near, double Room) Past(VkProject p, StairPlate x, P2 at, P2 outward, double w0, double w1)
    {
        const double far = 3000; double res = far, gap = 0, near = double.MaxValue; var c = Vk.Core.Analysis.Concrete.Near(p, at, far + 500, x.Z - x.T, x.Z);
        foreach (double w in new[] { w0 + 60, (w0 + w1) / 2, w1 - 60 })
        {
            double line = double.MaxValue;
            foreach (double z in new[] { x.Z - 50, x.Z - x.T + 50 })
            {
                var q = at + outward.Perp * w; double s = 0; while (s < far && !c.Has(q + outward * s, z)) s += 10;
                if (s < far) line = Math.Min(line, s); if (s < 400) res = Math.Min(res, s + c.Room(q + outward * s, z, outward, far));
            }
            gap = Math.Max(gap, line); near = Math.Min(near, line);
        }
        return (gap, near, res >= far ? double.MaxValue : res);
    }

    /// <summary>Krahu që nuk e prek pllakën ku duhet të mbështetet, ose niset nga toka pa themel: armimi e supozon pllakën, prandaj thuhet. Bosh kur është në rregull.</summary>
    public static string Loose(VkProject p, StairPlate x) => x.Landing || x.Missing || x.Gap < 150 ? ""
        : x.Near < 150 ? $"vetëm një pjesë e gjerësisë së krahut e prek {(x.Ground ? "themelin" : x.Rest.Length > 0 ? "mbështetjen" : "soletën")} te {Num.Level(x.Z)}: zgjate nën të gjithë gjerësinë"
        : x.Gap <= 3000 ? $"mes krahut dhe {(x.Ground ? "themelit" : x.Rest.Length > 0 ? "mbështetjes" : "soletës")} te {Num.Level(x.Z)} mbeten {Num.Cm5(Num.Round(x.Gap, 50))} cm pa beton: zgjate deri te shkalla, ose zhvendose shkallën"
        : x.Ground && p.Of(Cat.Foundation).Any() ? $"krahu niset te {Num.Level(x.Z)} pa themel poshtë: vizato një pllakë ose themel nën të" : "";

    internal static StairPlate Plate(VkProject p, Urim r, List<Element> landings, double z, P2 at, P2 outward, double tFlight, List<Level> levels, double w0, double w1, double foot = 0)
    {
        var x = PlateAt(p, r, landings, z, at, outward, tFlight, levels, w0, w1); if (!x.Landing && !x.Missing) (x.Gap, x.Near, x.Room) = Past(p, x, at, outward, w0, w1);
        if (foot > 0 && !x.Landing && !x.Missing && x.Gap < 150) x.Beside = !Below(p, x, at, outward * -1, -w1, -w0, foot); return x;
    }

    static StairPlate PlateAt(VkProject p, Urim r, List<Element> landings, double z, P2 at, P2 outward, double tFlight, List<Level> levels, double w0, double w1)
    {
        var probe = at + outward * 150;
        foreach (var ld in landings.Where(l => Math.Abs(Math.Min(l.P1.Z, l.P2.Z) - z) < 60))
        {
            var ol = Geo.Clean(ld.Outline.Select(q => q.XY).ToList());
            if (!Geo.Inside(ol, probe) && Geo.DistToPoly(ol, probe) > 120) continue;
            if (Oblique(ol, outward)) return SkewPlate(p, ld, ol, z, at, outward, ld.B > 0 ? ld.B : tFlight, w0, w1);
            double depth = Math.Max(0, ol.Max(q => (q - at).Dot(outward)));
            var perp = outward.Perp;
            double width = ol.Max(q => (q - at).Dot(perp)) - ol.Min(q => (q - at).Dot(perp));
            var pl = new StairPlate { Landing = true, Z = z, T = ld.B > 0 ? ld.B : tFlight, Depth = depth, Width = width, Id = ld.Id, Outline = ol };
            // mbështetja te skaji i largët: mur që përshkon kuotën e pushimit, ose tra në atë kuotë
            var far = at + outward * depth;
            foreach (var w in p.Of(Cat.Wall))
            {
                double zb = Math.Min(w.P1.Z, w.P2.Z), zt = zb + w.H;
                if (z < zb - 50 || z > zt + 50) continue;
                var wd = (w.P2.XY - w.P1.XY).Unit;
                if (Math.Abs(wd.Dot(outward)) > 0.3) continue;
                if (Geo.DistToSeg(far, w.P1.XY, w.P2.XY) > w.B / 2 + 300) continue;
                pl.Support = "muri " + (w.Mark.Length > 0 ? w.Mark : w.Type); pl.SupportFound = true; break;
            }
            if (!pl.SupportFound)
                foreach (var b in p.Of(Cat.Beam))
                {
                    double zt = Math.Max(b.P1.Z, b.P2.Z);
                    if (Math.Abs(zt - z) > 150) continue;
                    var bd = (b.P2.XY - b.P1.XY).Unit;
                    if (Math.Abs(bd.Dot(outward)) > 0.3) continue;
                    if (Geo.DistToSeg(far, b.P1.XY, b.P2.XY) > b.B / 2 + 300) continue;
                    pl.Support = "tra " + (b.Mark.Length > 0 ? b.Mark : b.Type); pl.SupportFound = true; break;
                }
            if (!pl.SupportFound)
            {
                pl.Support = "tra pushimi (i supozuar)";
                var ax = at + outward * Math.Max(depth - StairPlate.SupposedB / 2, 0);
                pl.Supposed = (ax + perp * ol.Min(q => (q - at).Dot(perp)), ax + perp * ol.Max(q => (q - at).Dot(perp)));
            }
            return pl;
        }
        // soleta e katit (ose radieri) ku mbështetet krahu
        var probe2 = at + outward * 400;
        foreach (var s in p.Of(Cat.Slab))
        {
            if (s.Outline.Count < 3 || Math.Abs(s.Outline[0].Z - z) > 60) continue;
            var ol = s.Outline.Select(q => q.XY).ToList();
            if (!Geo.Inside(ol, probe2) && !Geo.Inside(ol, probe) && Geo.DistToPoly(ol, probe2) > 300) continue;
            return new StairPlate { Z = z, T = s.B > 0 ? s.B : r.DefaultSlab, Id = s.Id };
        }
        foreach (var s in p.Of(Cat.Foundation))
        {
            if (s.Outline.Count < 3 || Math.Abs(s.Outline[0].Z - z) > 60) continue;
            var ol = s.Outline.Select(q => q.XY).ToList();
            if (!Geo.Inside(ol, probe2) && Geo.DistToPoly(ol, probe2) > 300) continue;
            return new StairPlate { Ground = true, Z = z, T = s.B > 0 ? s.B : r.DefaultFoundation, Id = s.Id };
        }
        bool lowest = levels.Count > 0 && Math.Abs(levels[0].Elev - z) < 60;
        // pllaka e modeluar pak më poshtë ose më lart (shtresat e dyshemesë) mbetet mbështetje; përndryshe tra ose mur te skaji i krahut
        bool near = lowest || p.Elements.Any(s => s.Cat is Cat.Slab or Cat.Foundation && s.Outline.Count >= 3 && s.Outline.Min(q => Math.Abs(q.Z - z)) <= 300 && s.Outline.Select(q => q.XY).ToList() is var o && (Geo.Inside(o, probe) || Geo.DistToPoly(o, probe) <= 500));
        var rest = near ? null : p.Elements.Where(x => x.Cat is Cat.Beam or Cat.Wall && (x.P2.XY - x.P1.XY).Len > 300 && Math.Abs((x.P2.XY - x.P1.XY).Unit.Dot(outward)) < 0.5 && Geo.DistToSeg(at, x.P1.XY, x.P2.XY) <= x.B / 2 + 400)
            .FirstOrDefault(x => x.Cat == Cat.Beam ? Math.Abs(Math.Max(x.P1.Z, x.P2.Z) - z) <= 400 : Math.Min(x.P1.Z, x.P2.Z) < z - 100 && Math.Min(x.P1.Z, x.P2.Z) + x.H > z - 400);
        return new StairPlate { Ground = lowest, Z = z, T = lowest ? r.DefaultFoundation : r.DefaultSlab, Missing = !near && rest is null, Rest = rest is null ? "" : (rest.Cat == Cat.Beam ? "tra " : "muri ") + (rest.Mark.Length > 0 ? rest.Mark : rest.Type) };
    }

    /// <summary>Çelësi i redaktorit: marka e shkallës (ndryshimet zbatohen në të gjitha katet).</summary>
    public static string Key(string mark) => mark;
    /// <summary>Çelësi i një kati të vetëm: marka dhe një krah i atij kati.</summary>
    public static string Key(string mark, string flight) => $"{mark}|{flight}";
    /// <summary>Çelësi me vlera me dorë vetëm për këtë kat; null = kati ndjek vlerat e markës.</summary>
    public static string? OwnKey(ManualFile m, string mark, IEnumerable<string> flights) => flights.Select(f => Key(mark, f)).FirstOrDefault(k => m.Get(Kind, k).Count > 0);
    /// <summary>Vlerat me dorë të një kati: të vetat, përndryshe ato të markës.</summary>
    internal static IReadOnlyDictionary<string, string> Hand(ManualFile m, string mark, IEnumerable<string> flights) => m.Get(Kind, OwnKey(m, mark, flights) ?? Key(mark));

    /// <summary>Katet e një shkalle (marka <paramref name="mark"/>) nga poshtë lart: emri dhe krahët. I njëjti kat dy herë (dy kafaze) merr edhe vendin.</summary>
    public static List<(string Name, List<string> Flights)> Storeys(VkProject p, Urim r, string mark)
    {
        var res = Groups(p, Flights(p, r.For(p.Info)).Where(f => f.Form == Vk.Core.Analysis.StairForm.Monolit && f.Mark == mark)).Select(g => (Name: g.First().Level, At: Geo.BoundsOf(g.SelectMany(f => f.Outline)).Center, Flights: g.Select(f => f.Id).ToList())).ToList();
        return res.Select(x => (res.Count(y => y.Name == x.Name) > 1 ? $"{x.Name} ({Vk.Core.Analysis.GridRef.Label(p, x.At, 1e9)})" : x.Name, x.Flights)).ToList();
    }
    /// <summary>Krahët sipas shkallës dhe katit: një grup = një shkallë e një kati.</summary>
    static List<List<StairFlight>> Groups(VkProject p, IEnumerable<StairFlight> flights)
    {
        // e njëjta markë në dy kafaze (dy objekte): çdo shkallë më vete, pastaj të njëjtat bashkohen ×2, jo të gjithë krahët në një fletë
        var marks = Vk.Core.Analysis.StairTowers.Marks(p); var spots = p.Of(Cat.Stair).GroupBy(e => marks[e.Id]).SelectMany(g => Vk.Core.Analysis.StairTowers.Spots(g)).ToDictionary(x => x.Key, x => x.Value);
        return flights.GroupBy(f => (f.Mark, f.Level, Tower: Tower(p, f), Spot: spots.GetValueOrDefault(f.Id))).OrderBy(g => g.Key.Mark).ThenBy(g => g.Key.Tower).ThenBy(g => g.Min(f => f.Z0)).ThenBy(g => g.Key.Spot)
                      .Select(g => g.OrderBy(f => f.Z0).ThenBy(f => f.Id).ToList()).ToList();
    }
    static string Tower(VkProject p, StairFlight f) => p.TowerAt((f.From + f.To) / 2)?.Name ?? "";
    /// <summary>Vlerat e programit ose me dorë të krahut, siç i shkruan paneli.</summary>
    public static Dictionary<string, string> Chosen(FlightDesign f) => new()
    {
        ["kryesoret"] = $"Ø{f.DiaB:0}/{Num.Cm5(f.SB)}", ["sipër"] = $"Ø{f.DiaT:0}/{Num.Cm5(f.ST)}", ["shpërndarëse"] = $"Ø{f.DiaD:0}/{Num.Cm5(f.SD)}",
        [KeyReachLo] = Num.Cm5(f.ReachLo), [KeyReachHi] = Num.Cm5(f.ReachHi),
    };
    static string? FieldOf(string bar) => bar.StartsWith("kryesoret") || bar.StartsWith("poshtë") ? "kryesoret" : bar.StartsWith("sipër") ? "sipër" : bar.StartsWith("shpërndarëse") || bar == "pushimi tërthor" ? "shpërndarëse" : null;

    /// <summary>Projektimi i të gjitha shkallëve; shkallët e njëjta (gjeometria dhe hekuri) bashkohen në një tip.</summary>
    public static List<StairCaseDesign> Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info);
        var flights = Flights(p, r);
        // këtu armohen krahët e drejtë; helikoidalët dhe të kthyerit te StairCurve, konsol, sharrë dhe tërthore te StairOther (docs §6, §7, §12)
        var curved = log is null ? new HashSet<string>() : StairCurve.Flights(p, r).Select(f => f.Id).Concat(StairOther.Flights(p, r).Select(f => f.Id)).ToHashSet();
        foreach (var g in p.Of(Cat.Stair).Where(e => !curved.Contains(e.Id)).Where(Vk.Core.Analysis.StairForms.IsFlight)
                           .Where(e => Vk.Core.Analysis.StairForms.Of(e) != Vk.Core.Analysis.StairForm.Monolit)
                           .GroupBy(e => (Mark: Vk.Core.Analysis.StairTowers.MarkOf(p, e), Form: Vk.Core.Analysis.StairForms.Of(e))))
            log?.Add($"Shkalla {g.Key.Mark} ({Vk.Core.Analysis.StairForms.Name(g.Key.Form)}): {Unsupported(g.Key.Form)} Vizatohen prerjet në lartësi; armimi nuk llogaritet automatikisht.");
        flights = flights.Where(f => f.Form == Vk.Core.Analysis.StairForm.Monolit).ToList();
        var told = new HashSet<string>();
        var cases = new List<StairCaseDesign>();
        var book = new LevelBook(p);
        foreach (var fl in Groups(p, flights))
        {
            var levels = book.Of(Tower(p, fl[0]));
            double z0 = fl.Min(f => f.Z0), z1 = fl.Max(f => f.Z1);
            var to = levels.FirstOrDefault(l => Math.Abs(l.Elev - z1) < 60)?.Name ?? Num.Level(z1);
            var lands = fl.SelectMany(f => new[] { f.Lower, f.Upper }).Where(x => x.Landing).GroupBy(x => x.Id).Select(g => g.First()).ToList();
            var rc = r.Of(p, fl.Select(f => f.Id).Concat(lands.Select(l => l.Id)));
            var sc = new StairCaseDesign { Concrete = rc.Concrete ?? "", Mark = fl[0].Mark, Level = fl[0].Level, LevelTo = to, Z0 = z0, Z1 = z1 };
            var man = Hand(p.Manual, sc.Mark, fl.Select(f => f.Id));
            for (int i = 0; i < fl.Count; i++)
            {
                var fd = Design(p, rc, fl[i], i, man);
                if (fd.Thin)
                {
                    for (double t = Math.Ceiling(fl[i].T / 10 + 0.05) * 10; t <= fl[i].T + 200 && fd.TNeed == 0; t += 10)
                        if (!Design(p, rc, fl[i].At(t), i, man).Thin) fd.TNeed = t;
                }
                sc.Flights.Add(fd);
                sc.Ids.Add(fl[i].Id);
            }
            // krahët dhe pushimi derdhen me një trashësi: i njëjti numër te të gjithë krahët, te kontrolli, te vërejtja dhe te "Trashësia që kalon"
            var weak = sc.Flights.Where(f => f.Thin).ToList(); double need = weak.Count > 0 && weak.All(f => f.TNeed > 0) ? weak.Max(f => f.TNeed) : 0;
            foreach (var fd in weak)
            {
                if (need > 0) fd.TNeed = need;
                if (fd.TNeed > 0) for (int j = 0; j < fd.Checks.Count; j++) if (!fd.Checks[j].Ok && fd.Checks[j].Fix.StartsWith("rrit t")) fd.Checks[j] = fd.Checks[j] with { Fix = $"rrit t në {Num.Cm(fd.TNeed)} cm" };
                fd.Warnings.Insert(0, $"krahu {fd.Cut} nuk kalon me t = {Num.Cm(fd.F.T)} cm (l = {fd.L / 1000:0.00} m; {fd.Why}): " +
                    (fd.TNeed > 0 ? $"duhen t = {Num.Cm(fd.TNeed)} cm – rrite pllakën te modeli ose shto një mbështetje." : "nuk mjafton as pllaka më e trashë; ndrysho skemën ose hekurin."));
            }
            foreach (var ld in lands)
            {
                sc.Landings.Add(ld);
                sc.Ids.Add(ld.Id);
            }
            sc.Storeys.Add((sc.Level, z0, z1));
            sc.Levels.Add(sc.Level); sc.StoreyFlights.Add(fl.Select(f => f.Id).ToList());
            Number(sc, rc);
            foreach (var f in sc.Flights) foreach (var w in f.Warnings) if (!sc.Warnings.Contains(w)) sc.Warnings.Add(w);
            sc.Key = rc.Own + Signature(sc);
            // zgjedhja e pluginit (redaktori)
            if (sc.Flights.Count > 0 && told.Add(sc.Mark))   // kati i parë i shkallës
                p.Chosen[$"{Kind}:{Key(sc.Mark)}"] = Chosen(sc.Flights[0]);
            var same = cases.FirstOrDefault(c => c.Key == sc.Key && c.Mark == sc.Mark);
            if (same is not null)
            {
                same.Same++; same.Levels.Add(sc.Level); same.Storeys.Add((sc.Level, z0, z1)); same.StoreyFlights.AddRange(sc.StoreyFlights); same.Ids.AddRange(sc.Ids);
                continue;
            }
            cases.Add(sc);
        }
        foreach (var c in cases)
            if (cases.Any(x => x != c && x.Mark == c.Mark && x.Levels.Intersect(c.Levels).Any()) && c.Flights.Count > 0)
                c.At = Vk.Core.Analysis.GridRef.Label(p, Geo.BoundsOf(c.Flights.SelectMany(f => f.F.Outline)).Center, 1e9);
        if (log is not null && cases.Count > 0)
            log.Add($"Shkallët: {flights.Count} krahë në {cases.Sum(c => c.Floors.Count)} kate, {cases.Count} tipe, {cases.Sum(c => c.Weight):0} kg hekur" +
                    (cases.Any(c => c.Fail) ? $"; NUK KALOJNË: {string.Join(", ", cases.Where(c => c.Fail).Select(c => c.Title))}" : "."));
        return cases;
    }

    /// <summary>Krahët që programi nuk i projekton (konsol, sharrë, tërthore, ose një i lakuar që forma e tij nuk lexohet), sipas markës dhe formës, me skemën që duhet llogaritur.</summary>
    public static List<(string Mark, Vk.Core.Analysis.StairForm Form, List<Element> Flights, string Why)> Undesigned(VkProject p, Urim r)
    {
        var curved = StairCurve.Flights(p, r).Select(f => f.Id).Concat(StairOther.Flights(p, r).Select(f => f.Id)).ToHashSet();
        return p.Of(Cat.Stair).Where(e => !curved.Contains(e.Id) && Vk.Core.Analysis.StairForms.IsFlight(e) && e.Rebar.Count == 0 && Vk.Core.Analysis.StairForms.Of(e) != Vk.Core.Analysis.StairForm.Monolit)
         .GroupBy(e => (Mark: Vk.Core.Analysis.StairTowers.MarkOf(p, e), Form: Vk.Core.Analysis.StairForms.Of(e))).Select(g => (g.Key.Mark, g.Key.Form, g.ToList(), Unsupported(g.Key.Form))).ToList();
    }

    static string Unsupported(Vk.Core.Analysis.StairForm f) => f switch
    {
        Vk.Core.Analysis.StairForm.Helikoidale => "kontura ose boshti i krahut helikoidal nuk lexohet: vizatoje me bosht në hark dhe konturë të plotë, dhe programi e llogarit me elementë të fundmë (§9).",
        Vk.Core.Analysis.StairForm.Konsol or Vk.Core.Analysis.StairForm.Terthore => "krahu ka më pak se 3 ngritje, shkelës nën 15 cm ose gjerësi nën 50 cm: korrigjo numrin e ngritjeve ose konturën (§6, §7).",
        Vk.Core.Analysis.StairForm.Sharre => "pllaka është pothuaj sa shkelësi, prandaj nuk del formë sharre: holloje pllakën ose bëje krah monolit (§12).",
        Vk.Core.Analysis.StairForm.Kthyer => $"ngritjet nuk nxënë në vijën e ecjes së modelit (shkelësi del nën {Num.Cm(Vk.Core.Analysis.StairForms.LeastTread)} cm): shkelësit kthehen, por kontura e krahut nuk lexohet (kërkohet formë L ose U me gjerësi të njëjtë). Korrigjo konturën ose numrin e ngritjeve, ose modeloje me krahë dhe pushim (§4).",
        _ => "",
    };

    static string Signature(StairCaseDesign sc) =>
        string.Join(";", sc.Flights.Select(f =>
            $"{f.F.N}|{Num.K(f.F.R, 1)}|{Num.K(f.F.G, 1)}|{Num.K(f.F.B, 10)}|{f.F.T}|" +
            $"{P(f.F.Lower)}|{P(f.F.Upper)}|" + string.Join(",", f.Bars.Select(b => $"{b.Dia}/{b.Spacing}/{b.Count}/{b.Length}"))))
        + "#" + string.Join(",", sc.LandingBars.Select(b => $"{b.Dia}/{b.Spacing}/{b.Count}/{b.Length}"));

    static string P(StairPlate x) => $"{(x.Landing ? "L" : x.Ground ? "G" : x.Missing ? "?" : x.Rest.Length > 0 ? "R" : "F")}{x.T}:{Num.K(x.Depth, 10)}{(x.Ends ? $"<{Num.K(x.Room, 50)}" : "")}{(x.Gap >= 150 ? "~" : "")}";

    /// <summary>Ø më i vogël me hapin më të madh që mjafton; hapat ≥ 12.5 cm para hapit 10 cm (Ø më i madh para shufrave shumë të dendura).</summary>
    internal static (int D, double S) Pick(double asReq, IEnumerable<double> dias, IEnumerable<double> spacings)
    {
        var sp = spacings.OrderByDescending(x => x).ToList();
        foreach (bool dense in new[] { false, true })
            foreach (var d in dias)
                foreach (var s in sp.Where(x => dense || x >= 125 || sp.All(y => y < 125)))
                    if (Urim.Area(d) * 1000 / s >= asReq - 1e-6) return ((int)d, s);
        return ((int)dias.Last(), sp.Min());
    }

    // ------------------------------------------------------------------------------------------------------------
    // një krah
    // ------------------------------------------------------------------------------------------------------------

    static FlightDesign Design(VkProject p, Urim r, StairFlight f, int index, IReadOnlyDictionary<string, string> man)
    {
        double c = p.Info.CoverSlab, fck = r.Fck, fyk = r.Fyk, fyd = r.Fyd;
        var fd = new FlightDesign { F = f, Cut = ((char)('a' + index)).ToString(), Index = index, Cover = c };
        double m = f.Slope, tv = f.Tv;
        // ngarkesat (kN/m² në plan)
        double g1f = 25 * (f.T / 1000 / f.CosA + f.R / 1000 / 2), tl = f.Upper.Landing ? f.Upper.T : f.Lower.Landing ? f.Lower.T : f.T;
        double g1l = 25 * tl / 1000;
        fd.PFlight = 1.35 * (g1f + r.StairFinish) + 1.5 * r.StairLive;
        fd.PLanding = 1.35 * (g1l + r.StairFinish) + 1.5 * r.StairLive;
        // mbështetjet (s horizontale, 0 = ngritja e parë)
        double sKLb = (tv - f.Lower.T) / m, sKUb = (f.Z1 - f.Z0 - f.Upper.T + tv) / m;
        double lo = f.Lower.Landing ? -f.Lower.Depth : sKLb, hi = f.Upper.Landing ? f.Lh + f.Upper.Depth : sKUb;
        fd.L = hi - lo + f.T;
        // ulja e momentit në fushë vetëm ku krahu vazhdon në një pllakë të vërtetë
        // (soleta që mbaron brenda zonës së momentit negativ, 0.2·l, nuk e mban krahun të inkastruar)
        fd.MonoLo = f.Lower.Continues(fd.L); fd.MonoHi = f.Upper.Continues(fd.L);
        // M0 e traut të thjeshtë me ngarkesë me dy nivele
        double a = lo - f.T / 2, b = hi + f.T / 2, L = (b - a) / 1000;
        int n = 400; double ds = (b - a) / n / 1000, W = 0, Mom = 0;
        var w = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = a + (i + 0.5) * (b - a) / n;
            w[i] = s >= 0 && s <= f.Lh ? fd.PFlight : fd.PLanding;
            W += w[i] * ds; Mom += w[i] * ds * ((s - a) / 1000);
        }
        double Rb = Mom / L, Ra = W - Rb, M = 0, acc = 0, accM = 0;
        for (int i = 0; i < n; i++)
        {
            double x = (i + 1) * ds;
            acc += w[i] * ds; accM += w[i] * ds * ((i + 0.5) * ds);
            M = Math.Max(M, Ra * x - (acc * x - accM));
        }
        fd.M0 = M;
        fd.VEd = Math.Max(Ra, Rb);
        fd.MSpan = fd.MonoLo && fd.MonoHi ? 0.8 * M : M;
        fd.MSupLo = fd.MonoLo ? M * 8 / 12 : 0.25 * fd.MSpan;
        fd.MSupHi = fd.MonoHi ? M * 8 / 12 : 0.25 * fd.MSpan;
        // kryesoret poshtë
        double fctm = Eurocode.Fctm(fck);
        double dGuess = f.T - c - 6;
        double asMin = Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * dGuess;
        double sMax = Math.Min(2 * f.T, 250);
        var spac = new double[] { 250, 200, 175, 150, 125, 100 }.Where(s => s <= sMax + 1e-6).ToList();
        var dias = new double[] { 10, 12, 14, 16, 18, 20 }.Where(d => d >= r.StairMinDia).ToList();
        double asReq = fd.MSpan * 1e6 / (0.9 * dGuess * fyd);
        var (db, sb) = Pick(Math.Max(asReq, asMin), dias, spac);
        // ulja: l/d sipas EC2 7.4.2 me As,prov/As,req ≤ 1.5
        double K = fd.MonoLo && fd.MonoHi ? 1.3 : 1.0;
        double LdLim(double dd, double asr, double asp)
        {
            double rho = Math.Max(asr, 1) / (1000 * dd), rho0 = Math.Sqrt(fck) * 1e-3;
            double baseLd = rho <= rho0
                ? K * (11 + 1.5 * Math.Sqrt(fck) * rho0 / rho + 3.2 * Math.Sqrt(fck) * Math.Pow(rho0 / rho - 1, 1.5))
                : K * (11 + 1.5 * Math.Sqrt(fck) * rho0 / rho);
            return baseLd * Math.Min(1.5, 500 / fyk * asp / Math.Max(asr, 1));
        }
        for (int it = 0; it < 12; it++)
        {
            double dd = f.T - c - db / 2, ar = fd.MSpan * 1e6 / (0.9 * dd * fyd);
            double ap = Urim.Area(db) * 1000 / sb;
            if (fd.L / dd <= LdLim(dd, ar, ap) || ap >= 1.5 * Math.Max(ar, asMin)) break;
            (db, sb) = Pick(ap * 1.15, dias, spac);
        }
        // hekuri me dorë (redaktori)
        if (ManualValues.Mesh(man, "kryesoret") is { } mk) { db = mk.D; sb = mk.S; fd.Manual = true; }
        fd.DiaB = db; fd.SB = sb;
        fd.D = f.T - c - db / 2;
        fd.AsReq = Math.Max(fd.MSpan * 1e6 / (0.9 * fd.D * fyd), 0);
        asMin = Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * fd.D;
        fd.LdLimit = LdLim(fd.D, fd.AsReq, fd.AsProvB);
        // sipër te gjunjët / mbështetjet
        double dT = f.T - c - r.StairTopMinDia / 2;
        fd.AsTopReq = Math.Max(Math.Max(fd.MSupLo, fd.MSupHi) * 1e6 / (0.9 * dT * fyd), 0.25 * fd.AsReq);
        var topSp = new double[] { 200, 175, 150, 125, 100 }.Where(s => s <= r.StairTopMaxSpacing + 1e-6).ToList();
        var (dt, st) = Pick(fd.AsTopReq, new double[] { 10, 12, 14, 16 }.Where(d => d >= r.StairTopMinDia), topSp);
        if (ManualValues.Mesh(man, "sipër") is { } mt) { dt = mt.D; st = mt.S; fd.Manual = true; }
        fd.DiaT = dt; fd.ST = st;
        // shpërndarëset ≥ 20 % e kryesoreve dhe ≥ Ø8/25
        double asD = Math.Max(0.2 * fd.AsProvB, Urim.Area(8) * 1000 / 250);
        var dSp = new double[] { r.StairDistSpacing, 175, 150, 125 }.Where(s => s <= r.StairDistSpacing + 1e-6).Distinct().ToList();
        var (dd0, sd0) = Pick(asD, new[] { r.StairDistDia, 10, 12 }, dSp);
        if (ManualValues.Mesh(man, "shpërndarëse") is { } md) { dd0 = md.D; sd0 = md.S; fd.Manual = true; }
        fd.DiaD = dd0; fd.SD = sd0; fd.SDT = Math.Max(sd0, r.StairDistTopSpacing);
        fd.Lbd = Math.Max(Num.Up(Eurocode.LbRqd(db, fck, fyk), 50), 40 * db);
        // prerja
        double k = Math.Min(2, 1 + Math.Sqrt(200 / fd.D)), rhoL = Math.Min(0.02, fd.AsProvB / (1000 * fd.D));
        double vrd = Math.Max(0.18 / 1.5 * k * Math.Pow(100 * rhoL * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck));
        fd.VRdc = vrd * fd.D;   // kN/m (N/mm² · mm = kN/m)

        // shtrirja e hekurit sipër në krah: 0.25·l dhe ankorimi, ose siç e do projektuesi (jo më shumë se vetë krahu)
        double lbT = Math.Max(Num.Up(Eurocode.LbRqd(dt, fck, fyk), 50), 40 * dt), auto = Math.Max(0.25 * fd.L, lbT);
        fd.ReachLo = fd.ReachHi = auto; fd.ReachMin = Math.Max(0.2 * fd.L, Math.Max(Eurocode.LbRqd(dt, fck, fyk), 100));
        double Hand(string key) { if (ManualValues.Num(man, key) is not { } cm || cm <= 0) return auto; fd.Manual = fd.HandReach = true; return Math.Clamp(cm * 10, Math.Min(200, f.Lh), f.Lh); }
        fd.ReachLo = Hand(KeyReachLo); fd.ReachHi = Hand(KeyReachHi);

        Bars(fd, r);

        // kontrollet
        double ln = fd.L / 1000;
        double tMin = Math.Max(fd.MonoLo && fd.MonoHi ? fd.L / 30 : fd.L / 25, 120);
        var ch = fd.Checks;
        ch.Add(new("Trashësia e pllakës t", fd.MonoLo && fd.MonoHi ? "R-SH2: l/30 (vazhdimësi)" : "R-SH2: l/25", $"{Num.Cm(f.T)} cm",
                   $"≥ {Num.Cm(Num.Up(tMin, 10))} cm (l = {ln:0.00} m)", f.T >= tMin - 0.5, $"rrit t në {Num.Cm(Num.Up(tMin, 10))} cm"));
        ch.Add(new($"As poshtë (MEd = {fd.MSpan:0.0} kNm/m)", "EC2 6.1", $"{fd.AsProvB:0} mm²/m", $"≥ {fd.AsReq:0} mm²/m",
                   fd.AsProvB >= fd.AsReq - 1, $"Ø{db:0}/{Num.Cm5(sb)} nuk mjafton: duhen {fd.AsReq:0} mm²/m"));
        ch.Add(new("As,min poshtë", "EC2 9.3.1.1 / 9.2.1.1", $"{fd.AsProvB:0} mm²/m", $"≥ {asMin:0} mm²/m", fd.AsProvB >= asMin - 1, "dendëso hapin"));
        ch.Add(new("Hapi i kryesoreve", "EC2 9.3.1.1(3)", $"{sb:0} mm", $"≤ {sMax:0} mm", sb <= sMax + 0.5, $"hapi ≤ {sMax:0} mm"));
        double dProv = Urim.Area(fd.DiaD) * 1000 / fd.SD;
        ch.Add(new("Shpërndarëset ≥ 20 % e kryesoreve", "EC2 9.3.1.1(2)", $"{dProv:0} mm²/m", $"≥ {0.2 * fd.AsProvB:0} mm²/m",
                   dProv >= 0.2 * fd.AsProvB - 1 && fd.SD <= Math.Min(3.5 * f.T, 450) + 0.5, "dendëso shpërndarëset"));
        ch.Add(new($"As sipër te gjunjët (Mmb = {Math.Max(fd.MSupLo, fd.MSupHi):0.0} kNm/m)", "EC2 9.3.1.2(2)", $"{fd.AsProvT:0} mm²/m",
                   $"≥ {fd.AsTopReq:0} mm²/m", fd.AsProvT >= fd.AsTopReq - 1, $"duhen {fd.AsTopReq:0} mm²/m sipër"));
        ch.Add(new("Ulja l/d", "EC2 7.4.2 (7.16)", Num.F(fd.LdActual, "0.0"), $"≤ {fd.LdLimit:0.0}", fd.LdActual <= fd.LdLimit + 0.05,
                   "rrit t me 1–2 cm ose hekurin poshtë") { Use = fd.LdActual / Math.Max(fd.LdLimit, 1), UseBy = "ulja l/d" });
        ch.Add(new("Prerja VEd ≤ VRd,c", "EC2 6.2.2", $"{fd.VEd:0.0} kN/m", $"≤ {fd.VRdc:0.0} kN/m", fd.VEd <= fd.VRdc + 0.05, "rrit t") { Use = fd.VEd / Math.Max(fd.VRdc, 1), UseBy = "V" });
        // ankorimi pas kryqëzimit, me sforcimin e vërtetë (8.4.4: lb,rqd·As,nev/As,vënë ≥ lb,min), te gjuri më i keq
        ch.Add(new("Gjunjët: kryqëzim ≥ lbd pas faqeve", "R-SH9 / EC2 8.4.4", $"{Num.Cm(fd.Knee.Got)} cm", $"≥ {Num.Cm(fd.Knee.Need)} cm", fd.Knee.Got >= fd.Knee.Need - 5, "zgjat pushimin ose zgjidh Ø më të vogël me hap më të dendur"));
        // pushimi që bie mbi vetë krahun: përtej kokës mbetet një rrip ku hekuri i gjurit nuk hyn
        foreach (var x in new[] { f.Lower, f.Upper }.Where(x => x.Landing && x.Depth < MinLanding))
            ch.Add(new("Pushimi përtej krahut", "R-SH9", $"{x.Depth / 10:0} cm", $"≥ {MinLanding / 10:0} cm", false, $"pushimi te {Num.Level(x.Z)} bie mbi krahun: zhvendose te koka e krahut ose zgjate"));
        if (fd.HandReach)
            ch.Add(new("Shtrirja e hekurit sipër", "EC2 9.3.1.2(2) / 8.4.4", $"{Num.Cm(Math.Min(fd.ReachLo, fd.ReachHi))} cm", $"≥ {Num.Cm(fd.ReachMin)} cm (0.2·l dhe lbd)", Math.Min(fd.ReachLo, fd.ReachHi) >= fd.ReachMin - 0.5, $"zgjate në {Num.Cm(Num.Up(fd.ReachMin, 50))} cm"));
        foreach (var x in new[] { f.Lower, f.Upper }.Where(x => x.Missing))
            ch.Add(new(FlightDesign.NoRest, "R-SH2", $"asgjë te {Num.Level(x.Z)}", "soletë, pushim, tra ose mur", false, "vizato soletën, pushimin ose traun ku mbështetet krahu; armimi supozon një pllakë që mungon në model"));
        foreach (var x in new[] { f.Lower, f.Upper }) if (Loose(p, x) is { Length: > 0 } gap) fd.Warnings.Add($"krahu {fd.Cut}: {gap}");
        // gjeometria (paralajmërime)
        double bl = 2 * f.R + f.G;
        if (bl < 590 || bl > 660) fd.Warnings.Add($"krahu {fd.Cut}: 2r + g = {Num.Cm(bl)} cm jashtë 60–65 cm (Blondel)");
        if (f.R > 177.5) fd.Warnings.Add($"krahu {fd.Cut}: r = {f.R / 10:0.0} cm > 17.5 cm");
        foreach (var x in new[] { f.Lower, f.Upper }.Where(x => x.Landing))
        {
            if (!x.SupportFound)
                fd.Warnings.Add($"pushimi në {Num.Level(x.Z)}: pa mbështetje në model te skaji i largët – supozohet tra pushimi 25×40 ose mur; " +
                                "pa të pushimi punon si pllakë e thyer e lirë dhe kërkon MEF (§3d)");
            if (x.Depth < Math.Min(1200, f.B) - 10) fd.Warnings.Add($"pushimi në {Num.Level(x.Z)}: thellësia {Num.Cm(x.Depth)} cm < max(B, 120 cm)");
        }
        return fd;
    }

    // ------------------------------------------------------------------------------------------------------------
    // shufrat e krahut në prerje (s, z): s horizontale nga ngritja e parë, z nga kuota e katit poshtë
    // ------------------------------------------------------------------------------------------------------------

    internal readonly record struct Ln(P2 P, P2 U)
    {
        public P2 X(Ln o)
        {
            double den = U.Cross(o.U);
            if (Math.Abs(den) < 1e-12) return P;
            double t = (o.P - P).Cross(o.U) / den;
            return P + U * t;
        }
        public P2 AtS(double s) => Math.Abs(U.X) < 1e-12 ? P : P + U * ((s - P.X) / U.X);
    }

    /// <summary>Gjeometria e prerjes së krahut: vijat e faqeve dhe të shtresave të hekurit.</summary>
    internal sealed class Geom
    {
        public readonly StairFlight F;
        public readonly double ZU, TL, TU, Tv, Cos;
        public readonly P2 U;
        public Geom(StairFlight f)
        {
            F = f; ZU = f.Z1 - f.Z0; TL = f.Lower.T; TU = f.Upper.T; Tv = f.Tv; Cos = f.CosA;
            U = new P2(f.G, f.R).Unit;
        }
        Ln FB(double off) => new(new P2(0, -Tv + off / Cos), U);
        Ln FT(double off) => new(new P2(0, -off / Cos), U);
        static Ln H(double z) => new(new P2(0, z), new P2(1, 0));
        Ln LB(double off) => H(-TL + off);
        Ln LT(double off) => H(-off);
        Ln UB(double off) => H(ZU - TU + off);
        Ln UT(double off) => H(ZU - off);
        public P2 SoffitLo => FB(0).X(LB(0));
        public P2 SoffitHi => FB(0).X(UB(0));
        internal Ln fb(double o) => FB(o); internal Ln ft(double o) => FT(o);
        internal Ln lb(double o) => LB(o); internal Ln lt(double o) => LT(o);
        internal Ln ub(double o) => UB(o); internal Ln ut(double o) => UT(o);
    }

    static double Len(List<P2> pts) { double s = 0; for (int i = 1; i < pts.Count; i++) s += (pts[i] - pts[i - 1]).Len; return s; }

    internal static string SegText(List<P2> pts) =>
        string.Join("+", Enumerable.Range(1, pts.Count - 1).Select(i => Num.Cm((pts[i] - pts[i - 1]).Len)));

    static PitBar Bar(string name, double dia, double spacing, int count, List<P2> path, string note = "", BarRole role = BarRole.Long)
    {
        double len = Num.Up(Len(path), 50);
        return new PitBar
        {
            Name = name, Part = FieldOf(name), Shape = path.Count > 2 ? "shkallë" : "drejt", Role = role, Dia = dia, Spacing = spacing, Count = count, Length = len,
            Path = path, Text = SegText(path), Note = note, Sketch = Edit.DrawnBars.ProfileSketch(path, false),
        };
    }

    /// <summary>Shufrat e krahut të shpalosur (helikoidal ose i kthyer), me të njëjtat gjunjë.</summary>
    internal static void BarsOf(FlightDesign fd, Urim r) => Bars(fd, r);

    static void Bars(FlightDesign fd, Urim r)
    {
        var f = fd.F; var g = new Geom(f);
        double c = fd.Cover, db = fd.DiaB, dt = fd.DiaT, dd = fd.DiaD;
        double ob = c + db / 2, ot = c + dt / 2, lbd = fd.Lbd, lbdT = Math.Max(Num.Up(Eurocode.LbRqd(dt, r.Fck, r.Fyk), 50), 40 * dt);
        double reach = Math.Max(0.25 * fd.L, lbdT);
        var u = g.U;
        int nMain(double s) => (int)Math.Floor((f.B - 2 * c - db) / s + 1e-9) + 1;
        double sLoEnd = f.Lower.Landing ? -f.Lower.Depth : -800, sHiEnd = f.Lh + (f.Upper.Landing ? f.Upper.Depth : 800);
        // soleta që mbaron afër (buza e katit, trau i vetëm): shufrat ndalen te skaji i betonit dhe kthehen me këmbë, si te pushimi
        bool stopLo = f.Lower.Landing || f.Lower.Ends, stopHi = f.Upper.Landing || f.Upper.Ends;
        // (në prerje buza duket kur është afër; më larg pllaka ndërpritet me vijë këputjeje)
        fd.S0 = f.Lower.Ends && f.Lower.Room <= 1300 ? -f.Lower.Room : sLoEnd; fd.S1 = f.Upper.Ends && f.Upper.Room <= 1300 ? f.Lh + f.Upper.Room : sHiEnd;
        if (f.Lower.Ends) sLoEnd = -f.Lower.Room; if (f.Upper.Ends) sHiEnd = f.Lh + f.Upper.Room;
        double Leg(double miss, double room) => miss < 20 || room < 50 ? 0 : Math.Min(Math.Max(miss, 100), room);
        // shufra horizontale në pllakën e katit: nga x deri te skaji, dhe këmba (lart > 0) për sa mungon
        List<P2> Run(double x, double z, double want, double end, double room) { double sg = Math.Sign(want - x), miss = (want - end) * sg, leg = miss > 0 ? Leg(miss, Math.Abs(room)) : 0; var l = new List<P2> { new(miss > 0 ? end : want, z) }; if (leg > 0) l.Insert(0, new P2(end, z + leg * Math.Sign(room))); return l; }
        double legTopB = c + dt + db / 2;                 // këmba lart e shufrës së poshtme: nën shtresën e sipërme
        double legBotT = c + db + dt / 2;                 // këmba poshtë e shufrës së sipërme: mbi shtresën e poshtme

        // Poz. 1: kryesoret poshtë të krahut – përkulen te gjuri konveks poshtë, kryqëzohen te gjuri konkav sipër
        // pllakë e trashë poshtë (radier, themel): shufrat e krahut futen drejt lbd pas faqes, pa zbritur te rrjeta e poshtme
        // (vetëm kur gjatësia e ankorimit nxë në trashësinë e saj dhe betoni nuk mbaron më parë)
        bool thickLo = f.Lower.Holds(f.T) && c + lbd * f.SinA <= g.TL - c - db / 2 && (!f.Lower.Ends || lbd * f.CosA <= f.Lower.Room - c);
        var A = thickLo ? g.fb(ob).X(g.lt(c)) - u * lbd : g.fb(ob).X(g.lb(ob));
        var p1 = new List<P2>();
        if (thickLo) { }
        else if (f.Lower.Landing)
        {
            double se = -f.Lower.Depth + c + db / 2;
            p1.Add(new P2(se, -legTopB)); p1.Add(new P2(se, -g.TL + ob));
        }
        else p1.AddRange(Run(A.X, -g.TL + ob, A.X - fd.Lbd, stopLo ? sLoEnd + c + db / 2 : double.MinValue, g.TL - ob - legTopB));
        p1.Add(A);
        var B1 = g.fb(ob).X(g.ut(legTopB));
        var X1 = g.fb(ob).X(g.ub(ob));
        double tail1 = Math.Max(10 * db, lbd - (B1 - X1).Len);
        // soleta vazhdon në model pas ngritjes së fundit: shufra ka vend sa i duhet; te pushimi ose te trau i vetëm ndalet te skaji
        double lim1 = stopHi || f.Upper.Rest.Length > 0 ? sHiEnd - c - db / 2 : double.MaxValue; if (B1.X > lim1) { B1 = g.fb(ob).AtS(lim1); tail1 = Math.Max(0, lbd - (B1 - X1).Len); }      // pushimi mbaron para se shufra të arrijë sipër
        double c1 = Math.Min(B1.X + tail1, lim1);
        p1.Add(B1); if (c1 > B1.X + 1) p1.Add(new P2(c1, B1.Y));
        // pushimi i shkurtër: pjesa që mungon kthehet poshtë te skaji i largët
        double leg1 = stopHi ? Leg(B1.X + tail1 - c1, B1.Y - (g.ZU - g.TU + ob + db)) : 0; if (leg1 > 0) p1.Add(new P2(c1, B1.Y - leg1));
        double got1 = (B1 - X1).Len + c1 - B1.X + leg1, got3 = double.MaxValue;
        fd.Bars.Add(Bar("kryesoret poshtë", db, fd.SB, nMain(fd.SB), p1, "kryqëzim te gjuri"));

        // Poz. 2: poshtë e pllakës së sipërme – vazhdon drejt në krah deri te mbulesa sipër
        var D2 = g.ub(ob).X(g.ft(c + dt + db / 2));
        double tail2 = Math.Max(10 * db, lbd - (D2 - X1).Len);
        // krahu me 2–3 shkelje: shufra që do të dilte në faqen tjetër të pllakës përkulet te rrjeta e saj
        List<P2> Tail(P2 from, double tail, P2 face, double end)
        {
            var d = face - from; double l = d.Len; if (l >= tail) return new() { from + d.Unit * tail };
            double sg = Math.Sign(d.X), x = face.X + sg * (tail - l); if ((x - end) * sg > 0) x = Math.Max(face.X * sg, end * sg) * sg;
            return Math.Abs(x - face.X) < 1 ? new() { face } : new() { face, new P2(x, face.Y) };
        }
        double endLoB = stopLo ? sLoEnd + c + db / 2 : -1e9, endHiT = stopHi ? sHiEnd - c - dt / 2 : 1e9;
        var p2 = new List<P2>();
        if (f.Upper.Landing)
        {
            double se = sHiEnd - c - db / 2;
            p2.Add(new P2(se, g.ZU - legTopB)); p2.Add(new P2(se, g.ZU - g.TU + ob));
        }
        else p2.AddRange(Run(X1.X, g.ZU - g.TU + ob, X1.X + lbd, stopHi ? sHiEnd - c - db / 2 : double.MaxValue, g.TU - ob - legTopB));
        p2.Add(D2); p2.AddRange(Tail(D2, tail2, g.ft(c + dt + db / 2).X(g.lb(ob)), endLoB));
        fd.Bars.Add(Bar(f.Upper.Landing ? "poshtë pushimi → krah" : "poshtë soleta → krah", db, fd.SB, nMain(fd.SB), p2, "kryqëzim te gjuri"));

        // Poz. 3: sipër te gjuri i poshtëm (konkav sipër): krahu → pllaka e poshtme
        var S3 = g.ft(ot).AtS(Math.Min(fd.ReachLo, g.ft(ot).X(g.ut(ot)).X));
        var Y3 = g.ft(ot).X(g.lt(ot));
        List<P2> p3;
        if (thickLo) p3 = new List<P2> { S3, Y3 - u * lbdT };
        else
        {
            var F3 = g.ft(ot).X(g.lb(legBotT));
            double tail3 = Math.Max(10 * dt, lbdT - (F3 - Y3).Len);
            double lim3 = stopLo || f.Lower.Rest.Length > 0 ? sLoEnd + c + dt / 2 : double.MinValue; if (F3.X < lim3) { F3 = g.ft(ot).AtS(lim3); tail3 = Math.Max(0, lbdT - (F3 - Y3).Len); }
            double g3 = Math.Max(F3.X - tail3, lim3);
            p3 = new List<P2> { S3, F3 }; if (g3 < F3.X - 1) p3.Add(new P2(g3, F3.Y));
            double leg3 = stopLo ? Leg(g3 - (F3.X - tail3), -(ot + dt) - F3.Y) : 0; if (leg3 > 0) p3.Add(new P2(g3, F3.Y + leg3));
            got3 = (F3 - Y3).Len + F3.X - g3 + leg3;
        }
        fd.Bars.Add(Bar("sipër te gjuri i poshtëm", dt, fd.ST, nMain(fd.ST), p3, "kryqëzim te gjuri"));

        // Poz. 4: sipër i pllakës së poshtme → krahu (kryqëzim)
        var H4 = g.lt(ot).X(g.fb(legBotT));
        double tail4 = Math.Max(10 * dt, lbdT - (H4 - Y3).Len);
        var p4 = new List<P2>();
        if (f.Lower.Landing)
        {
            double se = -f.Lower.Depth + c + dt / 2;
            p4.Add(new P2(se, -g.TL + legBotT)); p4.Add(new P2(se, -ot));
        }
        else p4.AddRange(Run(Y3.X, -ot, Y3.X - reach, stopLo ? sLoEnd + c + dt / 2 : double.MinValue, -(g.TL - ot - legBotT)));
        p4.Add(H4); p4.AddRange(Tail(H4, tail4, g.fb(legBotT).X(g.ut(ot)), endHiT));
        fd.Bars.Add(Bar(f.Lower.Landing ? "sipër pushimi → krah" : "sipër soleta → krah", dt, fd.ST, nMain(fd.ST), p4, "kryqëzim te gjuri"));

        // Poz. 5: sipër te gjuri i sipërm (konveks sipër): e përkulur
        var J5 = g.ft(ot).X(g.ut(ot));
        var S5 = g.ft(ot).AtS(Math.Max(J5.X - fd.ReachHi, Y3.X));
        double Need(double dia, double req, double prov) { double lb = Eurocode.LbRqd(dia, r.Fck, r.Fyk); return Math.Max(lb * Math.Min(1, req / Math.Max(prov, 1)), Math.Max(0.3 * lb, Math.Max(10 * dia, 100))); }
        double n1 = Need(db, fd.AsReq, fd.AsProvB), n3 = Need(dt, fd.AsTopReq, fd.AsProvT); fd.Knee = got1 / n1 <= got3 / n3 ? (got1, n1) : (got3, n3);
        var p5 = new List<P2> { S5, J5 };
        if (f.Upper.Landing)
        {
            double se = sHiEnd - c - dt / 2;
            p5.Add(new P2(se, g.ZU - ot)); p5.Add(new P2(se, g.ZU - g.TU + legBotT));
        }
        else if (stopHi && J5.X > sHiEnd - c - dt / 2)
        {
            // krahu mbërrin mbi vetë traun e fasadës: shufra kthehet poshtë para se të dalë nga betoni
            var q = g.ft(ot).AtS(sHiEnd - c - dt / 2); double down = Math.Min(Math.Max(reach, 100), q.Y - (g.ZU - g.TU + legBotT)); p5[1] = q; if (down > 20) p5.Add(new P2(q.X, q.Y - down));
        }
        else p5.AddRange(Enumerable.Reverse(Run(J5.X, g.ZU - ot, J5.X + reach, stopHi ? sHiEnd - c - dt / 2 : double.MaxValue, -(g.TU - ot - legBotT))));
        fd.Bars.Add(Bar(f.Upper.Landing ? "sipër te gjuri i sipërm → pushimi" : "sipër te gjuri i sipërm → soleta", dt, fd.ST, nMain(fd.ST), p5, "e përkulur"));

        // Poz. 6/7: shpërndarëset (tërthore, drejt) poshtë dhe sipër; 2Ø8 shtesë te çdo gju konkav
        double lw = Num.Up(f.B - 2 * c, 50);
        double lenB = (X1 - (thickLo ? g.fb(ob).X(g.lt(c)) : A)).Len;
        int nB = (int)Math.Floor(lenB / fd.SD + 1e-9) + 1;
        double lenT = (S3 - Y3).Len + (S5 - J5).Len;
        int nT = (int)Math.Ceiling(lenT / fd.SDT - 1e-9) + 2;
        var straight = new List<P2> { new(0, 0), new(lw, 0) };
        fd.Bars.Add(Bar("shpërndarëse poshtë", dd, fd.SD, nB, straight));
        fd.Bars.Add(Bar("shpërndarëse sipër", dd, fd.SDT, nT, straight));
        fd.Bars.Add(Bar("shtesë te gjunjtë", dd, 0, 4, straight, "2Ø8 te çdo gju"));
    }

    /// <summary>Numrat e pozicioneve dhe hekurat tërthorë të pushimit (në të dy faqet).</summary>
    static void Number(StairCaseDesign sc, Urim r)
    {
        // e njëjta shufër (Ø, forma, gjatësia) ka një numër të vetëm në të gjitha krahët dhe pushimet: në kantier është një copë
        int nr = 1; var seen = new Dictionary<string, int>();
        void Set(PitBar b)
        {
            string key = b.Runs is null ? $"{b.Dia}|{b.Shape}|{b.Role}|{Num.K(b.Length)}|{string.Join(";", b.Sketch.Select(q => $"{Num.K(q.X, 5)},{Num.K(q.Y, 5)}"))}" : $"#{nr}";
            if (!seen.TryGetValue(key, out int n)) seen[key] = n = nr++;
            b.Nr = n;
        }
        foreach (var f in sc.Flights) foreach (var b in f.Bars) Set(b);
        foreach (var ld in sc.Landings)
        {
            var f0 = sc.Flights.First(f => f.F.Lower.Id == ld.Id || f.F.Upper.Id == ld.Id);
            double c = f0.Cover, s = f0.SD;
            int n = (int)Math.Floor((ld.Depth - 2 * c) / s + 1e-9) + 1;
            double lw = Num.Up(ld.Width - 2 * c, 50);
            var b = Bar("pushimi tërthor", f0.DiaD, s, 2 * n, new List<P2> { new(0, 0), new(lw, 0) }, ld.Skew ? "poshtë e sipër; L mesatare, priten sipas konturës" : "poshtë e sipër");
            Set(b);
            sc.LandingBars.Add(b);
        }
    }
}
