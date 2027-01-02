using System.Text.RegularExpressions;
using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>
/// Themeli i veçuar, i përbashkët ose ekscentrik nën kolona (THn) dhe themeli shirit nën mur (TSn).
/// <para>
/// Presioni: zona efektive B' = B − 2e (EC7 Aneksi D) me N të kolonave; σ në shfrytëzim (NEd / 1.40 + pesha e themelit dhe
/// e dheut sipër) ≤ σlej e tokës. Themeli ekscentrik i lidhur me tra balancues (strap) merr presion të njëtrajtshëm me
/// R = N·l/(l − e) dhe trau merr momentin N·e. Përkulja: momenti i konsolit në prerjen 0.15·c brenda faqes së kolonës
/// (EC2 9.8.2.1), rrjeta e poshtme me këmbë lart (U), rrjeta e sipërme kur ka tërheqje sipër (themeli i përbashkët) ose
/// kur h ≥ 1.0 m. Prerja njëdrejtimëshe në d nga faqja (EC2 6.2.2), shpimi me reaksionin e tokës brenda perimetrit
/// (EC2 6.4.4(2)), fitilat e kolonës: h ≥ lb,rqd në shtypje (EC2 8.4.1(2): kthesat nuk ndihmojnë në shtypje).
/// </para>
/// </summary>
public sealed class FootingDesign
{
    /// <summary>Klasa e betonit kur ndryshon nga ajo e projektit (përndryshe bosh): elementet me klasa të ndryshme janë tipe të ndryshme.</summary>
    public string Concrete { get; init; } = "";
    public string Mark { get; set; } = "TH1";
    /// <summary>"i veçuar", "i përbashkët", "ekscentrik" ose "shirit" (nën mur).</summary>
    public string Kind { get; set; } = "i veçuar";
    public bool IsStrip => Kind == "shirit";
    public List<string> Ids { get; } = new();
    /// <summary>Sa herë del i njëjti armim (shiritat: sasitë janë të përmbledhura në pozicione, Same = 1).</summary>
    public int Same => IsStrip ? 1 : Ids.Count;
    public P2 O { get; init; }
    public P2 U { get; init; }
    public P2 V => U.Perp;
    /// <summary>Konturi në koordinatat lokale (u, v), origjina në qendrën e rëndesës, CCW.</summary>
    public List<P2> Outline { get; init; } = new();
    public double H { get; init; }
    public double ZTop { get; init; }
    public double Cover { get; init; }
    public Box Bounds => Geo.BoundsOf(Outline);
    public double Lu => Bounds.W;
    public double Lv => Bounds.H;
    public List<List<P2>> Columns { get; init; } = new();
    public List<string> ColumnMarks { get; init; } = new();
    public List<double> NCol { get; init; } = new();
    /// <summary>N në shfrytëzim e kolonave ose e murit (kN, kN/m); <see cref="Served"/>: G + Q nga analiza, jo NEd / 1.40.</summary>
    public double NServe { get; set; }
    public bool Served { get; set; }
    /// <summary>Shiriti: trashësia e murit dhe largësia e boshtit të tij nga qendra (v); gjatësia e të gjithë shiritave të tipit.</summary>
    public double WallT { get; set; }
    public double WallV { get; set; }
    public List<string> WallMarks { get; } = new();
    /// <summary>Krahu i një trau themeli (T i përmbysur): lartësia e brinjës mbi krah; 0 = shirit nën mur.</summary>
    public double RibH { get; set; }
    public double Length { get; set; }
    public double NEd { get; set; }
    public bool NKnown { get; set; } = true;
    /// <summary>Pesha e themelit dhe e dheut sipër tij (kN; shiriti kN/m).</summary>
    public double G { get; set; }
    /// <summary>Ekscentriciteti i ngarkesës nga qendra (lokal, mm).</summary>
    public P2 E { get; set; }
    /// <summary>Trau balancues: drejtimi ("u"/"v"), gjerësia, largësia e kolonave dhe ekscentriciteti.</summary>
    public string Strap { get; set; } = "";
    public string StrapMark { get; set; } = "";
    public double StrapB { get; set; }
    public double StrapL { get; set; }
    public double StrapE { get; set; }
    public double R { get; set; }
    public double SigmaSls { get; set; }
    public double SigmaEd { get; set; }
    public double SigmaAllow { get; set; }
    /// <summary>σ për t'u shkruar: kur themeli pothuajse përmbyset, zona e shtypur shkon te zero dhe numri nuk ka kuptim.</summary>
    public string SigmaText => Pressure(SigmaSls, SigmaAllow);
    internal static string Pressure(double s, double allow) => allow > 0 && s > 10 * allow ? $"> {10 * allow:0}" : $"{s:0}";
    /// <summary>Me momentet e kolonave nga MIDAS: momenti më i madh te fundi i themelit sipas u dhe v (kNm), kombinimi i tij dhe rritja γRd·Ω e tërmetit.</summary>
    public bool Moments { get; set; }
    public double MEdU { get; set; }
    public double MEdV { get; set; }
    public string MCombo { get; set; } = "";
    /// <summary>Rrëshqitja: kombinimi që vendos, prerja (kN), fërkimi µ·(N + G) (kN) dhe sa mbetet për trarët lidhës (kN).</summary>
    public (string Combo, double H, double Hold)? Slide { get; set; }
    /// <summary>Lidhet me trarë: ata e marrin atë që fërkimi nuk e mban.</summary>
    public bool Tied { get; set; }
    public bool Slides => SlideOver >= 0.5 && !Tied;
    public double SlideOver => Slide is { } s ? Math.Max(0, s.H - s.Hold) : 0;
    /// <summary>Ankorimi i shufrave poshtë (EC2 9.8.2.2): forca në vendin më të keq kundrejt asaj që mban copa deri te skaji, me këmbën.</summary>
    public double AnchorRatio { get; set; }
    /// <summary>Kombinimi që e përmbys themelin (ngarkesa del jashtë bërthamës që mbahet); bosh kur qëndron.</summary>
    public string Turn { get; set; } = "";
    public double Over { get; set; } = 1;
    internal string SoilText { get; set; } = "";
    /// <summary>Zona efektive (EC7 Aneksi D): kufijtë në u dhe v.</summary>
    public (double A, double B) EffU { get; set; }
    public (double A, double B) EffV { get; set; }
    /// <summary>Momentet (kNm në gjithë gjerësinë; shiriti kNm/m): poshtë për shufrat përgjatë u/v, sipër.</summary>
    public double Mu { get; set; }
    public double Mv { get; set; }
    public double MTopU { get; set; }
    public double MTopV { get; set; }
    public double Du { get; set; }
    public double Dv { get; set; }
    /// <summary>Rrjeta e poshtme: shufrat paralel me u (Ø, hapi) dhe me v; e sipërmja (0 = pa).</summary>
    public double DiaU { get; set; }
    public double SU { get; set; }
    public double DiaV { get; set; }
    public double SV { get; set; }
    public double TopDia { get; set; }
    public double TopSU { get; set; }
    /// <summary>As e nevojshme (mm²/m) e rrjetës së poshtme: u, v (shiriti: v = tërthoret).</summary>
    public double AsReqU { get; set; }
    public double AsReqV { get; set; }
    public double TopSV { get; set; }
    public bool TopNeeded { get; set; }
    /// <summary>Shiriti: gjatësoret (n, Ø).</summary>
    public int LongN { get; set; }
    public double LongDia { get; set; }
    public double Leg { get; set; }
    /// <summary>Shtresa e poshtme e rrjetës është ajo përgjatë u (përndryshe v).</summary>
    public bool ULow { get; set; } = true;
    /// <summary>Trarët lidhës që dalin nga kolonat e themelit (lokal: pika te kolona, drejtimi, b, h, kuota sipër, Id).</summary>
    public List<(P2 At, P2 Dir, double B, double H, double ZTop, string Id)> Ties { get; } = new();
    public double StarterDia { get; set; }
    public double StarterLb { get; set; }
    public double StarterAvail { get; set; }
    public double VRatio { get; set; }
    public double PunchRatio { get; set; }
    public List<PitBar> Bars { get; } = new();
    public List<string> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    /// <summary>Ndryshimet me dorë të themelit (redaktori live, vk_manual.json): "poshtë u", "poshtë v", "sipër", "tërthore", "gjatësore".</summary>
    public IReadOnlyDictionary<string, string> ManualV { get; set; } = new Dictionary<string, string>();
    public bool Fail { get; set; }
    public double Weight => Bars.Sum(b => b.Weight) * Same;

    public P2 Local(P2 g) => new((g - O).Dot(U), (g - O).Dot(V));
    public P2 Global(P2 l) => O + U * l.X + V * l.Y;

    /// <summary>Gjeometria dhe armimi i njëjtë (±10 mm), edhe kur themeli është i rrotulluar 90°/180°/270°.</summary>
    public bool Matches(FootingDesign o)
    {
        if (Concrete != o.Concrete || Kind != o.Kind || Math.Abs(H - o.H) > 10 || Bars.Count != o.Bars.Count) return false;
        if (IsStrip)
            return Math.Abs(Lv - o.Lv) <= 10 && Math.Abs(WallT - o.WallT) <= 10 && Math.Abs(Math.Abs(WallV) - Math.Abs(o.WallV)) <= 10
                   && DiaV == o.DiaV && Math.Abs(SV - o.SV) < 1 && LongN == o.LongN && LongDia == o.LongDia && Math.Abs(RibH - o.RibH) <= 10;
        for (int i = 0; i < Bars.Count; i++)
        {
            var a = Bars[i]; var b = o.Bars[i];
            if (a.Name != b.Name || a.Dia != b.Dia || Math.Abs(a.Spacing - b.Spacing) > 1 || a.Count != b.Count || Math.Abs(a.Length - b.Length) > 10) return false;
        }
        static bool Same(IEnumerable<P2> x, IEnumerable<P2> y) { var yl = y.ToList(); return x.All(q => yl.Any(v => (v - q).Len <= 10)); }
        foreach (var rot in new[] { 0, 1, 2, 3 })
        {
            P2 Rot(P2 q) => rot switch { 1 => new P2(-q.Y, q.X), 2 => new P2(-q.X, -q.Y), 3 => new P2(q.Y, -q.X), _ => q };
            if (rot % 2 == 1 && (Math.Abs(DiaU - DiaV) > 0.1 || Math.Abs(SU - SV) > 1)) continue;
            if (Outline.Count == o.Outline.Count && Same(Outline.Select(Rot), o.Outline)
                && Columns.Count == o.Columns.Count && Same(Columns.SelectMany(c => c).Select(Rot), o.Columns.SelectMany(c => c)))
                return true;
        }
        return false;
    }
}

/// <summary>Njohja, projektimi dhe grupimi i themeleve të veçuara, shiritave dhe trarëve lidhës.</summary>
public static class Footings
{
    /// <summary>
    /// Kolonat dhe muret që nuk kanë asgjë poshtë ndërsa të tjerat kanë themel (kafazi që nuk u vendos se pllaka e tij prek një themel tjetër, kolona e
    /// harruar), dhe muret me më pak se gjysmën e gjatësisë mbi themel. Bosh kur themelet nuk janë vizatuar ende.
    /// </summary>
    internal static List<(Element E, string Name, P3 At, double Share)> Bare(VkProject p, Urim r)
    {
        var res = new List<(Element, string, P3, double)>(); var plates = Edit.FoundDraw.Plates(p).ToList(); if (plates.Count == 0) return res;
        var floors = p.Of(Cat.Slab).Where(e => e.Outline.Count >= 3).Concat(plates).ToList();
        bool Under(P2 q, double z) => floors.Any(e => e.Outline.Max(o => o.Z) < z - 1500 && Analysis.Columns.Inside(e.Outline, q));
        foreach (var s in Analysis.Columns.Stacks(p, r).Where(s => s.Foundation is null && s.WallBelow is null && !Under(s.At, s.Storeys[0].Z0))) res.Add((s.Storeys[0].Col, $"{s.Storeys[0].Col.Mark} te {Analysis.GridRef.Label(p, s.At)}".Trim(), new(s.At.X, s.At.Y, s.Storeys[0].Z0), 0));
        var pools = PoolDesign.PoolWallIds(p);
        foreach (var s in Analysis.Walls.Build(p, r, true).Stacks.Where(s => s.Foundation is null or { Cat: Cat.Foundation } && !s.Base.Els.Any(e => pools.Contains(e.Id) || e.Role.Length > 0)))
        {
            var at = Enumerable.Range(0, 21).Select(i => s.At(s.U0 + (s.U1 - s.U0) * i / 20, s.Base.Off)).ToList(); var mid = at[10]; if (Under(mid, s.Base.Z0)) continue;
            double on = at.Count(q => plates.Any(f => Math.Abs(f.Outline.Max(o => o.Z) - s.Base.Z0) <= 300 && Analysis.Columns.Inside(f.Outline, q))) / 21.0;
            if (on < 0.5) res.Add((s.Base.El, $"{s.Mark} te {Analysis.GridRef.Label(p, mid)}", new(mid.X, mid.Y, s.Base.Z0), on));
        }
        return res;
    }

    /// <summary>Një rresht për kolonat dhe një për muret pa themel; bosh kur janë në rregull.</summary>
    internal static List<(string Text, List<(Element E, string Name, P3 At, double Share)> On)> BareTexts(VkProject p, Urim r) => Bare(p, r).GroupBy(x => x.E.Cat).OrderBy(g => g.Key).Select(g =>
    {
        var l = g.OrderBy(x => x.Name, Analysis.NaturalComparer.Instance).ToList(); int n = l.Count; bool w = g.Key == Cat.Wall; int some = l.Count(x => x.Share > 0);
        return ($"{n} {(w ? n == 1 ? "mur" : "mure" : n == 1 ? "kolonë" : "kolona")} pa themel{(some == n ? " nën më shumë se gjysmën e gjatësisë" : "")}: {string.Join(", ", l.Take(5).Select(x => x.Name))}{(n > 5 ? $" dhe {n - 5} të tjera" : "")}. Vizatoje themelin; kur nuk nxë pranë të tjerëve, një pllakë e përbashkët ose radier.", l);
    }).ToList();

    /// <summary>
    /// Kolonat që e kanë këmbën pjesërisht jashtë themelit (shiriti 60 cm nën kolonën 70x50): aty shufrat dhe ankerat e tyre nuk kanë beton. Një rresht për të
    /// gjitha; bosh kur rrinë të tëra mbi themel.
    /// </summary>
    internal static string OverText(VkProject p, Urim r)
    {
        var on = new List<(string Name, double Out)>();
        foreach (var s in Analysis.Columns.Stacks(p, r).Where(s => s.Foundation is { Cat: Cat.Foundation } && s.WallBelow is null))
        {
            var f = Analysis.Beams.ColumnFootprint(s.Storeys[0].Col); if (f.Count < 3) continue; double z = s.FoundTop - 150, most = 0; var near = Analysis.Concrete.Near(p, s.At, 2500, z - 100, z + 100);
            foreach (var q in f)
            {
                var v = s.At - q; double len = v.Len, t = 0; if (len < 1) continue; v = v.Unit; while (t < len && !near.Has(q + v * t, z)) t += 10; most = Math.Max(most, t);
            }
            if (most > 25) on.Add(($"{s.Storeys[0].Col.Mark} te {Analysis.GridRef.Label(p, s.At)}".Trim(), most));
        }
        if (on.Count == 0) return ""; on = on.OrderBy(x => x.Name, Analysis.NaturalComparer.Instance).ToList(); int n = on.Count;
        return $"{n} {(n == 1 ? "kolonë del" : "kolona dalin")} jashtë themelit: {string.Join(", ", on.Take(5).Select(x => x.Name))}{(n > 5 ? $" dhe {n - 5} të tjera" : "")}. Zgjero themelin, që shufrat e kolonës të kenë beton përreth.";
    }

    /// <summary>Trashësia më e vogël e themeleve me majën te kjo kuotë që kanë sipër një nga pikat (mm); 0 kur nuk ka.</summary>
    internal static double Shallowest(VkProject p, IEnumerable<P2> at, double top)
    {
        var q = at.ToList();
        return p.Around.Where(e => e.Cat == Cat.Foundation && e.B > 0 && e.Outline.Count >= 3 && !PileDesign.IsPile(e) && Math.Abs(e.Outline.Max(o => o.Z) - top) <= 50 && q.Any(x => Analysis.Columns.Inside(e.Outline, x))).Select(e => e.B).DefaultIfEmpty(0).Min();
    }

    /// <summary>Lloji i ndryshimeve me dorë në vk_manual.json (çelësi = id e themelit).</summary>
    public const string Kind = "themel";

    static readonly Regex RaftRx = new(@"RADIER|RAFT|PLATEA|\bMAT\b|PLLAK[EË]\s*(E\s*)?THEMEL|FOUNDATION\s*SLAB", RegexOptions.IgnoreCase);
    static readonly Regex FootRx = new(@"VE[CÇ]UAR|PLINT|FOOTING|\bPAD\b|ISOLAT|^\s*TH\s*\d|^\s*F\s*\d", RegexOptions.IgnoreCase);
    static readonly Regex StripRx = new(@"SHIRIT|STRIP|WALL\s*FOUND|CONTINU|NASTR", RegexOptions.IgnoreCase);

    public static bool IsPad(Element e) => e.Role == "themel";
    public static bool IsStrip(Element e) => e.Role == "shirit";
    public static bool IsTie(Element e) => e.Role == "lidhës";
    /// <summary>Trau i themelit (brinja e T-së së përmbysur).</summary>
    public static bool IsRib(Element e) => e.Role == GroundBeams.Role;

    static P3 Base(Element c) => c.P1.Z <= c.P2.Z ? c.P1 : c.P2;

    /// <summary>
    /// Roli i themeleve me kontur pa pilota: "themel" (1–4 kolona, ≤ 40 m², ose me emrin THEMEL I VEÇUAR/PLINT/FOOTING),
    /// "shirit" (nën mur, i zgjatur ose me emrin SHIRIT/STRIP); të tjerat mbeten radier. Trarët në nivelin e themelit mbi
    /// themele të veçuara ose koka marrin rolin "lidhës". Idempotent.
    /// </summary>
    static readonly Regex GroundRx = new(@"RADIER|RAFT|PLATEA|THEMEL|FOUNDATION", RegexOptions.IgnoreCase);

    /// <summary>
    /// Radieri i modeluar në Revit si "Floor" (soletë): bëhet themel kur nën të nuk vjen asnjë kolonë ose mur dhe emri e thotë, ose kur është
    /// ≥ 40 cm dhe mbi të ngrihen të paktën tre kolona ose mure. Pa këtë do të llogaritej si soletë kati (G2, Q), jo me presionin e tokës.
    /// </summary>
    public static List<Element> Recognise(VkProject p)
    {
        var res = new List<Element>(); var ups = p.Elements.Where(x => x.Cat is Cat.Column or Cat.Wall && x.Role.Length == 0 && Math.Abs(x.P1.Z - x.P2.Z) + x.H > 2000).ToList();
        (double Lo, double Hi, P2 C) Span(Element x) => x.Cat == Cat.Column ? (Math.Min(x.P1.Z, x.P2.Z), Math.Max(x.P1.Z, x.P2.Z), x.P1.XY) : (Math.Min(x.P1.Z, x.P2.Z), Math.Max(Math.Max(x.P1.Z, x.P2.Z), Math.Min(x.P1.Z, x.P2.Z) + x.H), (x.P1.XY + x.P2.XY) / 2);
        foreach (var s in p.Elements.Where(x => x.Cat == Cat.Slab && x.Outline.Count >= 3 && PlanSheet.KindOf(x) == SlabKind.Solid))
        {
            bool named = GroundRx.IsMatch(s.Type + " " + s.Mark); if (!named && s.B < 400) continue;
            double top = s.Outline.Max(q => q.Z), low = top - s.B; var poly = s.Outline.Select(q => q.XY).ToList(); var on = ups.Select(Span).Where(q => Geo.Inside(poly, q.C)).ToList();
            if (on.Any(q => q.Lo < low - 1000 && q.Hi > low - 300)) continue;
            if (named || on.Count(q => Math.Abs(q.Lo - top) <= 300) >= 3) { s.Cat = Cat.Foundation; res.Add(s); }
        }
        return res;
    }

    public static void Normalize(VkProject p)
    {
        var cols = p.Of(Cat.Column).Where(c => c.Role.Length == 0).ToList();
        var walls = p.Of(Cat.Wall).ToList();
        GroundBeams.Normalize(p, cols);
        foreach (var f in p.Elements.Where(x => x.Cat == Cat.Foundation && x.Outline.Count >= 3 && x.Role.Length == 0))
        {
            if (PlanSheet.KindOf(f) == SlabKind.Pit) continue;
            string t = f.Type + " " + f.Mark;
            if (RaftRx.IsMatch(t)) continue;
            var poly = f.Outline.Select(q => q.XY).ToList();
            double top = f.Outline.Max(q => q.Z), area = Math.Abs(Geo.Area(poly));
            int nc = cols.Count(c => Math.Abs(Base(c).Z - top) <= 200 && Geo.Inside(poly, Base(c).XY));
            var ws = walls.Where(w => Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - top) <= 200 && Geo.Inside(poly, (w.P1.XY + w.P2.XY) / 2)).ToList();
            var (lu, lv) = Sizes(poly);
            if (ws.Count > 0 && (nc == 0 && lu >= 2.5 * lv || StripRx.IsMatch(t))) f.Role = "shirit";
            else if (nc >= 1 && (FootRx.IsMatch(t) || nc <= 4 && area <= 40e6)) f.Role = "themel";
        }
        // trarët lidhës: në nivelin e themelit (≤ niveli më i ulët + 10 cm), jo mbi radier
        var found = p.Elements.Where(x => IsPad(x) || x.Role == "kokë" || IsRib(x)).ToList();
        if (found.Count == 0) return;
        double zLow = p.Levels.Count > 0 ? p.Levels.Min(l => l.Elev) : found.Max(ZTopOf);
        double zTop = Math.Max(zLow, found.Max(ZTopOf));
        var rafts = p.Elements.Where(x => x.Cat == Cat.Foundation && x.Outline.Count >= 3 && x.Role.Length == 0 && PlanSheet.KindOf(x) == SlabKind.Raft)
                     .Select(x => x.Outline.Select(q => q.XY).ToList()).ToList();
        // me themele në disa kuota (bodrum vetëm nën një pjesë) trarët e katit në të njëjtën lartësi me themelet e sipërme mbeten trarë kati:
        // mbi themelin më të ulët është lidhës vetëm ai që fillon ose mbaron te një themel i asaj kuote, ose te një lidhës i tillë
        double zBase = Math.Max(zLow, found.Min(ZTopOf)); var open = new List<Element>(); var ties = new List<Element>();
        foreach (var b in p.Of(Cat.Beam).Where(b => b.Role.Length == 0 || IsTie(b)))
        {
            double z = Math.Max(b.P1.Z, b.P2.Z); b.Role = "";
            // trau që rri mbi faqen e sipërme të themeleve në të dy skajet: poshtë tij nuk ka kat
            bool rests = Ends(b).All(q => found.Any(f => z - b.H <= ZTopOf(f) + 100 && z >= ZTopOf(f) - 100 && Reaches(f, q)));
            if (z > zTop + 100 && !rests) continue;
            var mid = (b.P1.XY + b.P2.XY) / 2;
            if (rafts.Any(rf => Geo.Inside(rf, mid))) continue;
            if (z <= zBase + 100 || rests || found.Any(f => Math.Abs(ZTopOf(f) - z) <= 1500 && Ends(b).Any(q => Reaches(f, q)))) { b.Role = "lidhës"; ties.Add(b); }
            else open.Add(b);
        }
        for (bool more = open.Count > 0; more;)
        {
            more = false;
            foreach (var b in open.Where(b => !Held(p, b) && ties.Any(t => Math.Abs(Math.Max(t.P1.Z, t.P2.Z) - Math.Max(b.P1.Z, b.P2.Z)) <= 200 && Ends(b).Any(q => Reaches(t, q)))).ToList())
            { b.Role = "lidhës"; ties.Add(b); open.Remove(b); more = true; }
        }
        static P2[] Ends(Element b) => new[] { b.P1.XY, b.P2.XY };
        static bool Reaches(Element f, P2 q) => f.Outline.Count >= 3 ? Geo.Inside(f.Outline.Select(o => o.XY).ToList(), q) || Geo.DistToPoly(f.Outline.Select(o => o.XY).ToList(), q) <= 300
                                                                     : Analysis.Columns.DistToSeg(q, f.P1.XY, f.P2.XY) <= f.B / 2 + 300;
    }

    /// <summary>Trau mbahet nga poshtë: një kolonë ose mur i katit poshtë arrin te ai (edhe pak larg aksit, kur kolona e poshtme është zhvendosur).</summary>
    internal static bool Held(VkProject p, Element b, double off = 300)
    {
        double z0 = Math.Max(b.P1.Z, b.P2.Z) - b.H; P2 a = b.P1.XY, c = b.P2.XY;
        return p.Elements.Any(e => e.Role.Length == 0 && (e.Cat is Cat.Column && Math.Max(e.P1.Z, e.P2.Z) >= z0 - 100 && Base(e).Z < z0 - 1000 && Analysis.Columns.DistToSeg(Base(e).XY, a, c) <= b.B / 2 + off
                                   || e.Cat is Cat.Wall && Base(e).Z < z0 - 1000 && Base(e).Z + e.H >= z0 - 100 && new[] { a, c, (a + c) / 2 }.Any(q => Analysis.Columns.DistToSeg(q, e.P1.XY, e.P2.XY) <= e.B / 2 + 300)));
    }

    static double ZTopOf(Element x) => x.Outline.Count > 0 ? x.Outline.Max(q => q.Z) : Math.Max(x.P1.Z, x.P2.Z);

    /// <summary>Gjatësia dhe gjerësia përgjatë brinjës më të gjatë.</summary>
    static (double Lu, double Lv) Sizes(List<P2> poly)
    {
        var u = LongEdge(poly);
        var us = poly.Select(q => q.Dot(u)).ToList(); var vs = poly.Select(q => q.Dot(u.Perp)).ToList();
        return (us.Max() - us.Min(), vs.Max() - vs.Min());
    }

    static P2 LongEdge(IReadOnlyList<P2> poly)
    {
        P2 u = new(1, 0); double best = -1;
        for (int i = 0; i < poly.Count; i++)
        {
            var ed = poly[(i + 1) % poly.Count] - poly[i];
            if (ed.Len < 1) continue;
            var dir = ed.Unit;
            dir = dir.Canon;
            double sc = Math.Round(ed.Len) * 1000 + Math.Abs(dir.X);
            if (sc > best + 1e-6) { best = sc; u = dir; }
        }
        if (Math.Abs(u.X) > 0.999) u = new P2(1, 0);
        if (Math.Abs(u.Y) > 0.999) u = new P2(0, 1);
        return u;
    }

    // ==================================================================================================================
    // projektimi
    // ==================================================================================================================

    /// <summary>Themelet e veçuara/të përbashkëta (THn), shiritat (TSn) dhe kërkesat e trarëve lidhës (në Element.Req).</summary>
    public static (List<FootingDesign> Pads, List<FootingDesign> Strips) Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info);
        Normalize(p);
        var cols = p.Of(Cat.Column).Where(c => c.Role.Length == 0).ToList();
        var ties = p.Elements.Where(IsTie).ToList();
        var strap = new Dictionary<string, (double M, double V, double E, P2 At)>();
        var one = new List<FootingDesign>();
        foreach (var f in p.Elements.Where(IsPad)) one.Add(Pad(p, r.Of(f), f, cols, ties, strap));
        var push = new Dictionary<string, double>(); foreach (var fd in one.Where(x => x.SlideOver > 1 && x.Ties.Count > 0)) foreach (var t in fd.Ties) push[t.Id] = Math.Max(push.GetValueOrDefault(t.Id), fd.SlideOver / fd.Ties.Count);
        var pads = Group(one, "TH", log);
        foreach (var fd in pads) foreach (var id in fd.Ids) { var e = p.Elements.First(x => x.Id == id); e.Mark = fd.Mark; }

        GroundBeams.Solve(p, r, log);
        var sOne = new List<FootingDesign>();
        foreach (var f in p.Elements.Where(IsStrip)) sOne.Add(Strip(p, r.Of(f), f));
        var strips = new List<FootingDesign>();
        foreach (var s in sOne.OrderByDescending(x => x.Lv).ThenByDescending(x => Math.Round(x.SigmaSls, 1)))   // përfaqësuesi: më i ngarkuari
        {
            var g = strips.FirstOrDefault(x => x.Matches(s));
            if (g is null) { strips.Add(s); continue; }
            g.Ids.AddRange(s.Ids); g.Length += s.Length; g.WallMarks.AddRange(s.WallMarks.Where(m => !g.WallMarks.Contains(m)));
            g.NEd = Math.Max(g.NEd, s.NEd); g.SigmaSls = Math.Max(g.SigmaSls, s.SigmaSls); g.VRatio = Math.Max(g.VRatio, s.VRatio); g.Fail |= s.Fail; if (g.Turn.Length == 0) g.Turn = s.Turn;
            foreach (var w in s.Warnings) if (!g.Warnings.Contains(w)) g.Warnings.Add(w);
        }
        for (int i = 0; i < strips.Count; i++)
        {
            strips[i].Mark = $"TS{i + 1}";
            StripPositions(strips[i], r.With(strips[i].Concrete));
            foreach (var id in strips[i].Ids) p.Elements.First(x => x.Id == id).Mark = strips[i].Mark;
            foreach (var w in strips[i].Warnings) log?.Add($"Shiriti {strips[i].Mark}: {w}");
        }
        int nr = 1;
        foreach (var fd in pads.Concat(strips)) foreach (var b in fd.Bars) b.Nr = nr++;
        Ties(p, r, ties, cols, strap, push, log);
        if (pads.Count + strips.Count > 0)
            log?.Add($"Themelet: {pads.Sum(x => x.Same)} të veçuara në {pads.Count} tipe, {strips.Sum(x => x.Ids.Count)} shirita në {strips.Count} tipe, "
                     + $"{ties.Count} trarë lidhës; {pads.Sum(x => x.Weight) + strips.Sum(x => x.Weight):0} kg hekur.");
        return (pads, strips);
    }

    static List<FootingDesign> Group(List<FootingDesign> one, string prefix, List<string>? log)
    {
        var res = new List<FootingDesign>();
        foreach (var c in one.OrderByDescending(x => x.Columns.Count).ThenByDescending(x => Math.Abs(Geo.Area(x.Outline))).ThenBy(x => x.Kind))
        {
            var f = res.FirstOrDefault(x => x.Matches(c));
            if (f is null) { res.Add(c); continue; }
            f.Ids.AddRange(c.Ids);
            f.NEd = Math.Max(f.NEd, c.NEd); f.SigmaSls = Math.Max(f.SigmaSls, c.SigmaSls);
            f.PunchRatio = Math.Max(f.PunchRatio, c.PunchRatio); f.VRatio = Math.Max(f.VRatio, c.VRatio);
            if (Math.Max(c.MEdU, c.MEdV) > Math.Max(f.MEdU, f.MEdV)) { f.MCombo = c.MCombo; f.Over = c.Over; } f.MEdU = Math.Max(f.MEdU, c.MEdU); f.MEdV = Math.Max(f.MEdV, c.MEdV); f.Moments |= c.Moments;
            static double Worst(FootingDesign x) => x.Slide is { } s ? s.H / Math.Max(1, s.Hold) + (x.Slides ? 1e6 : 0) : 0; if (Worst(c) > Worst(f)) { f.Slide = c.Slide; f.Tied = c.Tied; } f.AnchorRatio = Math.Max(f.AnchorRatio, c.AnchorRatio);
            f.Fail |= c.Fail; if (f.Turn.Length == 0) f.Turn = c.Turn;
            foreach (var w in c.Warnings) if (!f.Warnings.Contains(w)) f.Warnings.Add(w);
            foreach (var m in c.ColumnMarks) if (!f.ColumnMarks.Contains(m)) f.ColumnMarks.Add(m);
        }
        for (int i = 0; i < res.Count; i++)
        {
            res[i].Mark = $"{prefix}{i + 1}";
            foreach (var w in res[i].Warnings) log?.Add($"Themeli {res[i].Mark}: {w}");
        }
        return res;
    }

    static FootingDesign Pad(VkProject p, Urim r, Element f, List<Element> cols, List<Element> ties, Dictionary<string, (double M, double V, double E, P2 At)> strap)
    {
        var poly = Geo.Clean(f.Outline.Select(q => q.XY).ToList());
        if (Geo.Area(poly) < 0) poly.Reverse();
        double top = f.Outline.Max(q => q.Z), h = f.B > 0 ? f.B : r.DefaultFoundation;
        var above = cols.Where(c => Math.Abs(Base(c).Z - top) <= 200 && Geo.Inside(poly, Base(c).XY)).ToList();
        // themeli ortogonal: u = X globale (plani del si në planin e përgjithshëm); përndryshe brinja më e gjatë
        var u = LongEdge(poly);
        bool ortho = poly.Select((q, i) => poly[(i + 1) % poly.Count] - q).Where(e => e.Len > 1).All(e => Math.Abs(e.Unit.X) < 1e-4 || Math.Abs(e.Unit.Y) < 1e-4);
        if (ortho) u = new P2(1, 0);
        else if (above.Count >= 2)
        {
            var far = above.SelectMany(a => above.Select(b => (a, b))).OrderByDescending(x => (x.a.P1.XY - x.b.P1.XY).Len).First();
            // u: brinja më afër vijës së kolonave
            var dir = (far.b.P1.XY - far.a.P1.XY).Unit;
            if (Math.Abs(dir.Dot(u)) < Math.Abs(dir.Cross(u))) u = u.Perp;
            u = u.Canon;
        }
        var o = Geo.Centroid(poly);
        P2 L(P2 g) => new((g - o).Dot(u), (g - o).Dot(u.Perp));
        var fd = new FootingDesign
        {
            Concrete = r.Own, O = o, U = u, Outline = poly.Select(L).ToList(), H = h, ZTop = top, Cover = p.Info.CoverFoundation,
            Columns = above.Select(c => Analysis.Beams.ColumnFootprint(c).Select(L).ToList()).ToList(),
            ColumnMarks = above.Select(c => c.Mark).ToList(),
            NCol = above.Select(c => c.Req?.Foot ?? 0).ToList(), NServe = above.Sum(c => c.Req?.Serve(r.SlsFactor) ?? 0), Served = above.Any(c => c.Req is { NSls: > 0 }),
        };
        fd.Ids.Add(f.Id);
        fd.ManualV = p.Manual.Get(Kind, f.Id);
        fd.Kind = above.Count >= 2 ? "i përbashkët" : "i veçuar";
        double n = fd.NCol.Sum();
        var centers = fd.Columns.Select(c => Geo.Centroid(c)).ToList();
        fd.E = n > 0 ? new P2(centers.Select((c, i) => c.X * fd.NCol[i]).Sum() / n, centers.Select((c, i) => c.Y * fd.NCol[i]).Sum() / n)
             : centers.Count > 0 ? new P2(centers.Average(c => c.X), centers.Average(c => c.Y)) : new P2(0, 0);
        foreach (var t in ties)
            foreach (var c in above)
            {
                var cg0 = Base(c).XY;
                bool atA = (t.P1.XY - cg0).Len < 400, atB = (t.P2.XY - cg0).Len < 400;
                if (!atA && !atB) continue;
                var dg = (atA ? t.P2.XY - t.P1.XY : t.P1.XY - t.P2.XY).Unit;
                fd.Ties.Add((L(cg0), new P2(dg.Dot(u), dg.Dot(u.Perp)), t.B > 0 ? t.B : 300, t.H > 0 ? t.H : 600, Math.Max(t.P1.Z, t.P2.Z), t.Id));
            }
        var bb = fd.Bounds; (string? Id, double L, double E, P2 C) own = default;
        if (above.Count == 1 && (Math.Abs(fd.E.X) > 0.1 * bb.W || Math.Abs(fd.E.Y) > 0.1 * bb.H))
        {
            fd.Kind = "ekscentrik";
            // trau balancues: tra lidhës që del nga kolona drejt qendrës së themelit
            var cg = Base(above[0]).XY;
            var eg = fd.Global(fd.E) - o;                                  // ekscentriciteti në koordinata globale
            foreach (var t in ties)
            {
                var a = t.P1.XY; var b = t.P2.XY;
                bool atA = (a - cg).Len < 400, atB = (b - cg).Len < 400;
                if (!atA && !atB) continue;
                var dir = (atA ? b - a : a - b).Unit;                       // nga kolona drejt fundit tjetër
                if (dir.Dot(eg.Unit * -1) < 0.9) continue;                  // duhet të shkojë drejt qendrës
                double l = (atA ? b - a : a - b).Len, es = Math.Abs(eg.Dot(dir));
                if (l < 2 * es || l < 1500) continue;
                fd.Strap = Math.Abs(dir.Dot(u)) > 0.7 ? "u" : "v";
                fd.StrapB = t.B > 0 ? t.B : 300; fd.StrapL = l; fd.StrapE = es; fd.StrapMark = t.Mark;
                own = (t.Id, l, es, cg);
                break;
            }
        }
        Design(fd, r, above);
        // momenti i traut balancues me N që mori themeli (nga analiza, ose nga kapaciteti i tokës kur mungon)
        if (own.Id is { } sid) { double m = fd.NCol.Sum() * own.E / 1000 + (fd.Strap == "u" ? fd.MEdU : fd.MEdV); strap[sid] = (m, own.L > own.E ? m * 1000 / (own.L - own.E) : 0, own.E, own.C); }
        var ch = new Dictionary<string, string>
        {
            ["poshtë u"] = $"Ø{fd.DiaU:0}/{Num.F(fd.SU / 10, "0.#")}", ["poshtë v"] = $"Ø{fd.DiaV:0}/{Num.F(fd.SV / 10, "0.#")}",
        };
        if (fd.TopDia > 0) ch["sipër"] = $"Ø{fd.TopDia:0}/{Num.F(fd.TopSU / 10, "0.#")}";
        p.Chosen[Kind + ":" + f.Id] = ch;
        return fd;
    }

    /// <summary>Forcat te prerja t përgjatë drejtimit: V(t) dhe M(t) nga skaji i djathtë (kN, kNm), presioni − ngarkesat.</summary>
    static (double[] T, double[] V, double[] M) Profile(FootingDesign fd, bool alongU, double sigma, List<(double A, double B, double N)> loads,
                                                     (double A, double B) effPerp, (double A, double B) effAlong, double self = 0)
    {
        var dir = alongU ? new P2(1, 0) : new P2(0, 1);
        var other = alongU ? new P2(0, 1) : new P2(1, 0);
        var bb = fd.Bounds;
        double t0 = alongU ? bb.MinX : bb.MinY, t1 = alongU ? bb.MaxX : bb.MaxY;
        double step = 10;
        int n = Math.Max(2, (int)Math.Ceiling((t1 - t0) / step));
        step = (t1 - t0) / n;
        var T = new double[n + 1]; var V = new double[n + 1]; var M = new double[n + 1];
        // çdo hap: presioni dhe ngarkesat e kolonave me pjesën e tyre të saktë brenda hapit (barazpesha ruhet)
        double v = 0, m = 0;
        T[n] = t1;
        for (int i = n - 1; i >= 0; i--)
        {
            double ta = t0 + i * step, tb = ta + step, tm = (ta + tb) / 2, pp = 0, pm = 0;
            void Put(double f, double at) { pp += f; pm += f * (at - ta); }     // kN, kN·mm rreth ta
            double ea = Math.Max(ta, effAlong.A), eb = Math.Min(tb, effAlong.B);
            if (eb > ea)
            {
                var (a, b) = CapDesign.Clip(fd.Outline, dir * ((ea + eb) / 2), other);
                Put(sigma * Math.Max(0, Math.Min(b, effPerp.B) - Math.Max(a, effPerp.A)) / 1e6 * (eb - ea), (ea + eb) / 2);
            }
            if (self > 0) { var (a, b) = CapDesign.Clip(fd.Outline, dir * tm, other); Put(-self * Math.Max(0, b - a) / 1e6 * step, tm); }
            foreach (var (a, b, nn) in loads)
                if (b > a) { double la = Math.Max(ta, a), lb = Math.Min(tb, b); if (lb > la) Put(-nn * (lb - la) / (b - a), (la + lb) / 2); }
            m += v * step + pm;
            v += pp;
            T[i] = ta; V[i] = v; M[i] = m / 1000;                               // kNm
        }
        return (T, V, M);
    }

    /// <summary>As (mm²) për momentin M (kNm) në gjerësinë b dhe lartësinë e dobishme d (bllok drejtkëndor, EC2 3.1.7).</summary>
    public static double AsFor(double m, double b, double d, Urim r, out bool over)
    {
        over = false;
        if (m <= 0 || b <= 0 || d <= 0) return 0;
        double mu = m * 1e6 / (b * d * d * r.Fcd);
        if (mu > 0.295) { over = true; mu = 0.295; }
        double xi = (1 - Math.Sqrt(1 - 2 * mu)) / 0.8;
        double z = Math.Min(0.95 * d, d * (1 - 0.4 * xi));
        return m * 1e6 / (z * r.Fyd);
    }

    /// <summary>Ø dhe hapi (në 2.5 cm) për As/m: Ø më i vogël me hap ≥ 10 cm, hapi ≤ 20 cm.</summary>
    static (double Dia, double S) Mesh(double asPerM, Urim r, double minDia = 0)
    {
        foreach (var d in r.FootDia.Where(x => x >= minDia).OrderBy(x => x))
        {
            double s = Math.Min(r.FootMaxSpacing, Num.Down(Urim.Area(d) * 1000 / Math.Max(asPerM, 1), 25));
            if (s >= r.FootMinSpacing) return (d, s);
        }
        return (r.FootDia.Max(), r.FootMinSpacing);
    }

    static double Spacing(double dia, double asPerM, Urim r) =>
        Math.Max(r.FootMinSpacing, Math.Min(r.FootMaxSpacing, Num.Down(Urim.Area(dia) * 1000 / Math.Max(asPerM, 1), 25)));

    /// <summary>vRd,c (MPa) sipas EC2 6.2.2(1): CRd,c·k·(100ρ·fck)^(1/3) ≥ vmin.</summary>
    static double VRdc(double d, double rho, double fck)
    {
        double k = Math.Min(2, 1 + Math.Sqrt(200 / d));
        double vmin = 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck);
        return Math.Max(0.18 / 1.5 * k * Math.Pow(100 * Math.Min(0.02, rho) * fck, 1.0 / 3), vmin);
    }

    /// <summary>Një gjendje me presionin e saj: R me peshën e themelit, zona efektive dhe σ (kN/m²).</summary>
    sealed record Pressed(string Combo, bool Seismic, double[] N, P2[] M, double R, double Sigma, (double A, double B) EffU, (double A, double B) EffV, double Factor)
    {
        public double Sum { get; } = N.Sum();
    }

    /// <summary>
    /// Zona efektive e një gjendjeje: rezultantja e forcave, e momenteve dhe e peshës së themelit në mes të saj (EC7 Aneksi D). Null kur themeli
    /// ngrihet. Trau balancues e merr momentin në drejtimin e tij me çiftin e reaksioneve të dy kolonave.
    /// </summary>
    static Pressed? Press(FootingDesign fd, FootState s, List<P2> at)
    {
        var bb = fd.Bounds; double w = bb.W, h = bb.H, sum = s.Sum; var N = s.N; var M = s.M; double R = sum;
        if (fd.Strap.Length > 0)
        {
            double along = M.Sum(m => Math.Abs(fd.Strap == "u" ? m.X : m.Y)); R = (sum * fd.StrapL + along * 1000) / Math.Max(fd.StrapL - fd.StrapE, 0.5 * fd.StrapL);
            if (sum > 1) N = N.Select(x => x * R / sum).ToArray(); M = M.Select(m => fd.Strap == "u" ? new P2(0, m.Y) : new P2(m.X, 0)).ToArray();
        }
        double all = R + fd.G; if (all <= 0.02 * Math.Abs(R) || all <= 0.1 * fd.G) return null; var c = (s with { N = N, M = M }).About(at); double x = c.X * 1000 / all, y = c.Y * 1000 / all;
        if (fd.Strap == "u") x = (bb.MinX + bb.MaxX) / 2; if (fd.Strap == "v") y = (bb.MinY + bb.MaxY) / 2;
        (double A, double B) Eff(double q, double a, double b) { double e = Math.Max(0.02 * (b - a), 2 * Math.Min(q - a, b - q)); return q > (a + b) / 2 ? (b - e, b) : (a, a + e); }
        var u = Eff(x, bb.MinX, bb.MaxX); var v = Eff(y, bb.MinY, bb.MaxY); double eff = Math.Abs(Geo.Area(fd.Outline)) * (u.B - u.A) / w * (v.B - v.A) / h; return new(s.Combo, s.Seismic, N, M, all, all / (eff / 1e6), u, v, s.Factor);
    }

    /// <summary>
    /// Toka për çdo kombinim me momentet e kolonave (EC7 6.5.2, 6.5.4; në tërmet deri <see cref="Urim.SlsFactor"/>·σlej), dhe gjendjet më të këqija për
    /// hekurin: përkulja nga të dyja anët, ngritja, shpimi. Pjesa tjetër nuk mund t'i kalojë ato.
    /// </summary>
    static List<Pressed?> Settle(FootingDesign fd, Urim r, List<FootState> last, List<FootState> serve)
    {
        var bb = fd.Bounds; var at = fd.Columns.Select(q => Geo.Centroid(q)).ToList(); double g = fd.G / (Math.Abs(Geo.Area(fd.Outline)) / 1e6); fd.Moments = true;
        var most = last.MaxBy(s => { var m = s.M.Aggregate(new P2(0, 0), (a, b) => a + b); return m.Len; })!; foreach (var s in last) { var m = s.M.Aggregate(new P2(0, 0), (a, b) => a + b); fd.MEdU = Math.Max(fd.MEdU, Math.Abs(m.X)); fd.MEdV = Math.Max(fd.MEdV, Math.Abs(m.Y)); }
        fd.MCombo = most.Combo; fd.Over = last.Where(s => s.Seismic).Select(s => s.Factor).DefaultIfEmpty(1).Max(); fd.NEd = last.Max(s => s.Sum);
        fd.Checks.Add($"Momenti i kolonës te fundi i themelit (me prerjen × h): Mu = {fd.MEdU:0}, Mv = {fd.MEdV:0} kNm ({fd.MCombo})" + (fd.Over > 1.001 ? $"; pjesa e tërmetit × γRd·Ω, deri {fd.Over:0.00} ({(fd.Columns.Count > 1 ? "themel i përbashkët, EC8 4.4.2.6(8)" : "Ω = MRd/MEd e kolonës, EC8 4.4.2.6")})." : "."));
        // ---- toka
        (Pressed P, double Lim)? worst = null; string turn = ""; double thin = 0;
        foreach (var (s, sls) in serve.Select(s => (s, true)).Concat(last.Select(s => (s, false))))
        {
            if (Press(fd, s, at) is not { } q) { turn = $"{s.Combo}: N = {s.Sum:0} kN e ngre themelin (pesha e tij me dheun {fd.G:0} kN)"; continue; }
            double fu = (q.EffU.B - q.EffU.A) / bb.W, fv = (q.EffV.B - q.EffV.A) / bb.H, least = Math.Min(fu, fv); if (least < (s.Seismic ? 0.1 : 1.0 / 3) - 1e-6 && (thin == 0 || least < thin)) { thin = least; turn = $"{s.Combo}: ekscentriciteti {Num.Cm((1 - least) / 2 * (fu < fv ? bb.W : bb.H))} cm > {(s.Seismic ? "0.45·B" : "B/3")}"; }
            if (!sls && !s.Seismic) continue; double lim = r.SoilAllow * (s.Seismic ? r.SlsFactor : 1); if (worst is null || q.Sigma / lim > worst.Value.P.Sigma / worst.Value.Lim) worst = (q, lim);
        }
        if (turn.Length > 0) { fd.Turn = turn; fd.Fail = true; fd.Warnings.Add($"Themeli përmbyset – {turn}: rrit përmasat ose lidhe me trarë (EC7 6.5.4)."); }
        if (worst is var (p, l))
        {
            double au = p.EffU.B - p.EffU.A, av = p.EffV.B - p.EffV.A; fd.SigmaSls = p.Sigma / l * r.SoilAllow; fd.EffU = p.EffU; fd.EffV = p.EffV; fd.R = p.R - fd.G; bool ok = p.Sigma <= l + 0.5;
            fd.SoilText = $"Toka: σ = (N + G)/A' = ({fd.R:0} + {fd.G:0})/{Num.F(p.R / p.Sigma, "0.00")} = {FootingDesign.Pressure(p.Sigma, l)} kN/m² {(ok ? "≤" : ">")} {(p.Seismic ? $"{Num.F(r.SlsFactor, "0.00")}·σlej" : "σlej")} = {l:0} kN/m² ({p.Combo}; A' = B'·L' = {Num.Cm(au)}x{Num.Cm(av)} cm me momentin, EC7 Aneksi D).";
        }
        else { fd.SigmaSls = 10 * r.SoilAllow; fd.SoilText = "Toka: themeli ngrihet në çdo kombinim ✗."; }
        // ---- gjendjet që e kërkojnë hekurin
        var all = last.Select(s => Press(fd, s, at)).OfType<Pressed>().ToList(); if (all.Count == 0) return new() { null }; fd.SigmaEd = all.Max(s => s.Sigma) - g; var cb = fd.Columns.Select(q => Geo.BoundsOf(q)).ToList(); var pick = new List<Pressed>();
        void Worst(Func<Pressed, double> of) { var x = all.MaxBy(of)!; if (!pick.Contains(x)) pick.Add(x); }
        foreach (bool u in new[] { true, false })
            foreach (bool plus in new[] { true, false })
            {
                double x0 = cb.Select(c => { double a = u ? c.MinX : c.MinY, b = u ? c.MaxX : c.MaxY; return plus ? b - 0.15 * (b - a) : a + 0.15 * (b - a); }).Aggregate(plus ? Math.Max : Math.Min), end = plus ? (u ? bb.MaxX : bb.MaxY) : (u ? bb.MinX : bb.MinY), wide = u ? bb.H : bb.W;
                double Bend(Pressed s)
                {
                    var e = u ? s.EffU : s.EffV; var c = u ? s.EffV : s.EffU; double a = plus ? Math.Max(e.A, x0) : e.A, b = plus ? e.B : Math.Min(e.B, x0), len = Math.Max(0, b - a);
                    return (s.Sigma * (c.B - c.A) * len * Math.Abs((a + b) / 2 - x0) - g * wide * (end - x0) * (end - x0) / 2) / 1e9;
                }
                Worst(Bend); Worst(s => -Bend(s));
            }
        for (int i = 0; i < fd.Columns.Count; i++) { int k = i; Worst(s => s.N[k]); Worst(s => s.N[k] + 1800 * (Math.Abs(s.M[k].X) / (cb[k].W + 2 * fd.H) + Math.Abs(s.M[k].Y) / (cb[k].H + 2 * fd.H))); }
        if (fd.Columns.Count > 1) { Worst(s => s.Sum); Worst(s => -s.Sum); }
        return pick.Cast<Pressed?>().ToList();
    }

    static void Design(FootingDesign fd, Urim r, List<Element> above)
    {
        double fck = r.Fck, c = fd.Cover, H = fd.H;
        var bb = fd.Bounds;
        double A = Math.Abs(Geo.Area(fd.Outline)), Am = A / 1e6;
        double ac = fd.Columns.Sum(q => Math.Abs(Geo.Area(q)));
        fd.G = 25 * Am * H / 1000 + r.SoilWeight * (A - ac) / 1e6 * Math.Max(0, r.GroundLevel - fd.ZTop) / 1000;
        double n = fd.NCol.Sum();
        fd.NEd = n;
        if (n <= 0)
        {
            fd.NKnown = false;
            n = Math.Max(0, r.SoilAllow * Am - fd.G) * r.SlsFactor; fd.NServe = n / r.SlsFactor;
            fd.Warnings.Add("Pa N te kolona: themeli u projektua me kapacitetin e tokës (σlej) – jep NEd nga MIDAS.");
            if (fd.NCol.Count > 0) for (int i = 0; i < fd.NCol.Count; i++) fd.NCol[i] = n / fd.NCol.Count;
        }
        var (last, serve) = FootStates.Of(above, fd.Columns.Select(q => Geo.Centroid(q)).ToList(), fd.U, H, r);
        // ---- presioni: zona efektive B' = B − 2e (EC7 Aneksi D); trau balancues e kthen në të njëtrajtshëm
        var e = fd.E;
        double R = n;
        if (fd.Strap.Length > 0)
        {
            R = n * fd.StrapL / Math.Max(fd.StrapL - fd.StrapE, 0.5 * fd.StrapL);
            e = fd.Strap == "u" ? new P2(0, e.Y) : new P2(e.X, 0);
            fd.Checks.Add($"Trau balancues{(fd.StrapMark.Length > 0 ? " " + fd.StrapMark : "")}: e = {Num.Cm(fd.StrapE)} cm, l = {Num.F(fd.StrapL / 1000, "0.00")} m → R = N·l/(l − e) = {R:0} kN, "
                          + $"presion i njëtrajtshëm; trau merr M = N·e = {n * fd.StrapE / 1000:0} kNm.");
        }
        fd.R = R;
        double bu = Math.Max(bb.W - 2 * Math.Abs(e.X), 0.25 * bb.W), bv = Math.Max(bb.H - 2 * Math.Abs(e.Y), 0.25 * bb.H);
        double cu = (bb.MinX + bb.MaxX) / 2 + e.X, cv = (bb.MinY + bb.MaxY) / 2 + e.Y;
        fd.EffU = (Math.Max(bb.MinX, cu - bu / 2), Math.Min(bb.MaxX, cu + bu / 2));
        fd.EffV = (Math.Max(bb.MinY, cv - bv / 2), Math.Min(bb.MaxY, cv + bv / 2));
        double aEff = A * (fd.EffU.B - fd.EffU.A) / bb.W * (fd.EffV.B - fd.EffV.A) / bb.H;
        fd.SigmaAllow = r.SoilAllow;
        double rs = R * fd.NServe / Math.Max(1e-6, n); fd.SigmaSls = (rs + fd.G) / (aEff / 1e6);
        fd.SigmaEd = R / (aEff / 1e6);
        bool okS = fd.SigmaSls <= r.SoilAllow + 0.5;
        fd.Checks.Add($"Toka: σ = ({(fd.Served ? "N" : "NEd/" + Num.F(r.SlsFactor, "0.00"))} + G)/A' = ({rs:0} + {fd.G:0})/{Num.F(aEff / 1e6, "0.00")} = {fd.SigmaSls:0} kN/m² "
                      + (okS ? "≤" : ">") + $" σlej = {r.SoilAllow:0} kN/m²" + (Math.Abs(e.X) + Math.Abs(e.Y) > 10 ? $" (A' = B'·L', e = {Num.Cm(e.Len)} cm, EC7 Aneksi D)." : "."));
        // me momentet e kolonave: çdo kombinim ka zonën e vet efektive
        int soil = fd.Checks.Count - 1; var states = last.Count > 0 && fd.NKnown ? Settle(fd, r, last, serve) : null;
        if (r.FootMoment == 0 && above.Any(c => c.Req?.Feet is { } fl && fl.Any(a => Math.Abs(a.Mb) + Math.Abs(a.Mh) + a.MbE + a.MhE > 5))) fd.Checks.Add("Momenti i kolonës nuk merret te themeli (rregulli RB-02): e mbajnë trarët lidhës.");
        if (states is not null) fd.NEd = Math.Max(n, fd.NEd);
        if (states is not null && fd.Strap.Length > 0) fd.Checks.Add($"Trau balancues merr edhe momentin e kolonës sipas {fd.Strap}: M = N·e + {(fd.Strap == "u" ? fd.MEdU : fd.MEdV):0} kNm.");
        if (r.SoilFriction > 0 && fd.NKnown) foreach (var s in last)
            if (s.H.Len is > 0.5 and var push && r.SoilFriction * Math.Max(0, s.Sum + fd.G) is var hold && (fd.Slide is not { } w || push * Math.Max(1, w.Hold) > w.H * Math.Max(1, hold))) fd.Slide = (s.Combo, push, hold);
        if (fd.Slide is { } sl)
        {
            fd.Tied = fd.Ties.Count > 0; bool stays = fd.SlideOver < 0.5; fd.Checks.Add($"Rrëshqitja (EC7 6.5.3): H = {sl.H:0} kN {(stays ? "≤" : ">")} µ·(N + G) = {Num.F(r.SoilFriction, "0.00")}·{sl.Hold / r.SoilFriction:0} = {sl.Hold:0} kN ({sl.Combo})" + (stays ? "." : fd.Tied ? $"; {fd.SlideOver:0} kN i çojnë trarët lidhës te themelet e tjera." : " – NUK KALON."));
            if (fd.Slides) { fd.Warnings.Add($"Rrëshqitja: H = {sl.H:0} > {sl.Hold:0} kN – lidhe themelin me trarë ose rrit përmasat."); fd.Fail = true; }
        }
        if (states is not null) { if (fd.SoilText.Length > 0) fd.Checks[soil] = fd.SoilText; okS = fd.SigmaSls <= r.SoilAllow + 0.5; }
        if (!okS) { fd.Warnings.Add($"σ = {(fd.SigmaText.StartsWith('>') ? "" : fd.SigmaText + " ")}> σlej = {r.SoilAllow:0} kN/m²: rrit përmasat e themelit."); fd.Fail = true; }
        if (Math.Abs(e.X) > bb.W / 6 + 1 || Math.Abs(e.Y) > bb.H / 6 + 1)
            fd.Warnings.Add($"Ekscentriciteti e = {Num.Cm(e.Len)} cm > B/6: toka shtypet vetëm nën një pjesë – shto tra balancues.");
        if (H < r.FootMinH) fd.Warnings.Add($"h = {Num.Cm(H)} cm < {Num.Cm(r.FootMinH)} cm.");

        // ---- ngarkesat e kolonave (ose e traut balancues) për profilet
        List<(double A, double B, double N)> Loads(bool alongU, Pressed? s = null, bool halves = false)
        {
            var res = new List<(double, double, double)>();
            for (int i = 0; i < fd.Columns.Count; i++)
            {
                var cs = fd.Columns[i].Select(q => alongU ? q.X : q.Y).ToList();
                // kolona e rrotulluar: gjerësia e barasvlershme, jo kutia rreth saj
                { double mid = (cs.Min() + cs.Max()) / 2, half = Geo.Across(fd.Columns[i], alongU ? new P2(1, 0) : new P2(0, 1)) / 2; cs = new() { mid - half, mid + half }; }
                double ni = s is null ? fd.NCol[i] * (n > 0 ? R / n : 1) : s.N[i], mi = s is null || !halves ? 0 : alongU ? s.M[i].X : s.M[i].Y;
                // momenti i kolonës: çift forcash në dy gjysmat e gjerësisë së saj
                void Put(double a, double b) { double f = mi * 1000 / ((b - a) / 2); if (Math.Abs(f) < 0.05) res.Add((a, b, ni)); else { res.Add((a, (a + b) / 2, ni / 2 - f)); res.Add(((a + b) / 2, b, ni / 2 + f)); } }
                // trau balancues pingul me drejtimin: ngarkesa shpërndahet në gjithë gjatësinë e themelit nën trau
                if (fd.Strap.Length > 0 && (fd.Strap == "u") == alongU)
                {
                    double lo = alongU ? bb.MinX : bb.MinY, hi = alongU ? bb.MaxX : bb.MaxY;
                    res.Add((lo, hi, ni));
                    continue;
                }
                if (fd.Strap.Length > 0)
                {
                    double ctr = (cs.Min() + cs.Max()) / 2, w = Math.Max(fd.StrapB, cs.Max() - cs.Min());
                    Put(ctr - w / 2, ctr + w / 2);
                    continue;
                }
                Put(cs.Min(), cs.Max());
            }
            return res;
        }

        // ---- përkulja: prerjet 0.15·c brenda faqes (EC2 9.8.2.1) dhe tërheqja sipër ndërmjet kolonave
        (double Bot, double Top, double[] T, double[] V) Bend(bool alongU, Pressed? s = null)
        {
            var loads = Loads(alongU, s);
            var (T, Vv, M) = s is null ? Profile(fd, alongU, fd.SigmaEd, loads, alongU ? fd.EffV : fd.EffU, alongU ? fd.EffU : fd.EffV)
                                       : Profile(fd, alongU, s.Sigma, Loads(alongU, s, true), alongU ? s.EffV : s.EffU, alongU ? s.EffU : s.EffV, fd.G / Am);
            double bot = 0, topM = 0; double At(double t) { int k = Array.FindIndex(T, q => q >= t); if (k <= 0) return 0; double f = (t - T[k - 1]) / (T[k] - T[k - 1]); return M[k - 1] + f * (M[k] - M[k - 1]); }
            foreach (var x in loads) { double c15 = 0.15 * (x.B - x.A); foreach (double t in new[] { x.A + c15, x.B - c15 }) if (!loads.Any(y => t > y.A + 0.15 * (y.B - y.A) + 1 && t < y.B - 0.15 * (y.B - y.A) - 1)) bot = Math.Max(bot, At(t)); }
            for (int i = 0; i < T.Length; i++)
            {
                double t = T[i];
                bool inner = loads.Any(x => t > x.A + 0.15 * (x.B - x.A) + 1 && t < x.B - 0.15 * (x.B - x.A) - 1);
                if (inner) continue;
                bot = Math.Max(bot, M[i]);
                bool inside = loads.Any(x => t >= x.A && t <= x.B);
                if (!inside) topM = Math.Max(topM, -M[i]);
            }
            return (bot, topM, T, Vv);
        }
        var runs = (states ?? new List<Pressed?> { null }).Select(s => (S: s, U: Bend(true, s), V: Bend(false, s))).ToList();
        fd.Mu = runs.Max(x => x.U.Bot); fd.Mv = runs.Max(x => x.V.Bot); fd.MTopU = runs.Max(x => x.U.Top); fd.MTopV = runs.Max(x => x.V.Top);
        // skaji që ngrihet nën një kolonë të vetme: pesha e dheut mbi të e përkul poshtë, dhe betoni pa hekur e mban vetë (EC2 12.6.1)
        if (states is not null && fd.Columns.Count == 1)
        {
            double plain = 0.8 * 0.7 * Eurocode.Fctm(fck) / 1.5 * H * H / 6 / 1000; if (fd.MTopU <= plain * bb.H / 1000) fd.MTopU = 0; if (fd.MTopV <= plain * bb.W / 1000) fd.MTopV = 0;
        }

        // ---- rrjeta e poshtme: shtresa e poshtme = drejtimi me momentin më të madh për metër
        double dia0 = 16;
        bool uLow = fd.Mu / bb.H >= fd.Mv / bb.W;
        double asU = 0, asV = 0, minU = 0, minV = 0;
        for (int it = 0; it < 3; it++)
        {
            fd.Du = H - c - (uLow ? dia0 / 2 : 1.5 * dia0);
            fd.Dv = H - c - (uLow ? 1.5 * dia0 : dia0 / 2);
            asU = AsFor(fd.Mu, bb.H, fd.Du, r, out bool o1) / (bb.H / 1000);
            asV = AsFor(fd.Mv, bb.W, fd.Dv, r, out bool o2) / (bb.W / 1000);
            if (o1 || o2) { fd.Warnings.Add("Momenti tejkalon kapacitetin e prerjes (μ > 0.295): rrit h."); fd.Fail = true; }
            minU = Eurocode.AsMinFlexure(1000, fd.Du, fck, r.Fyk); minV = Eurocode.AsMinFlexure(1000, fd.Dv, fck, r.Fyk);
            var (dU, _) = Mesh(Math.Max(asU, minU), r);
            var (dV, _) = Mesh(Math.Max(asV, minV), r);
            double dd = Math.Max(dU, dV);
            if (Math.Abs(dd - dia0) < 0.1) break;
            dia0 = dd;
        }
        fd.DiaU = fd.DiaV = dia0;
        fd.ULow = uLow;
        fd.SU = Spacing(dia0, Math.Max(asU, minU), r);
        fd.SV = Spacing(dia0, Math.Max(asV, minV), r);
        fd.AsReqU = Math.Max(asU, minU); fd.AsReqV = Math.Max(asV, minV);
        // ndryshimet me dorë (redaktori live): kontrollet më poshtë i gjykojnë
        if (ManualValues.Mesh(fd.ManualV, "poshtë u") is { } mu) { fd.DiaU = mu.D; fd.SU = mu.S; }
        if (ManualValues.Mesh(fd.ManualV, "poshtë v") is { } mvv) { fd.DiaV = mvv.D; fd.SV = mvv.S; }
        if (fd.ManualV.Count > 0)
        {
            fd.Du = H - c - (uLow ? fd.DiaU / 2 : fd.DiaV + fd.DiaU / 2);
            fd.Dv = H - c - (uLow ? fd.DiaU + fd.DiaV / 2 : fd.DiaV / 2);
            if (Urim.Area(fd.DiaU) * 1000 / fd.SU < Math.Max(asU, minU) - 1) { fd.Warnings.Add($"Rrjeta u me dorë Ø{fd.DiaU:0}/{Num.Cm5(fd.SU)} < As,nev {Math.Max(asU, minU):0} mm²/m."); fd.Fail = true; }
            if (Urim.Area(fd.DiaV) * 1000 / fd.SV < Math.Max(asV, minV) - 1) { fd.Warnings.Add($"Rrjeta v me dorë Ø{fd.DiaV:0}/{Num.Cm5(fd.SV)} < As,nev {Math.Max(asV, minV):0} mm²/m."); fd.Fail = true; }
        }
        double provU = Urim.Area(fd.DiaU) * 1000 / fd.SU, provV = Urim.Area(fd.DiaV) * 1000 / fd.SV;
        fd.Checks.Add($"Përkulja u: M = {fd.Mu:0} kNm (prerja 0.15·c brenda faqes, EC2 9.8.2.1) → As = {asU:0} mm²/m, As,min = {minU:0} → Ø{fd.DiaU:0}/{Num.Cm5(fd.SU)} ({provU:0} mm²/m).");
        fd.Checks.Add($"Përkulja v: M = {fd.Mv:0} kNm → As = {asV:0} mm²/m, As,min = {minV:0} → Ø{fd.DiaV:0}/{Num.Cm5(fd.SV)} ({provV:0} mm²/m).");

        // ---- ankorimi i shufrave poshtë (EC2 9.8.2.2): forca Fs = R·ze/zi te çdo prerje x ≥ h/2 nga skaji; shufra ka copën x − c dhe këmbën lart
        double legs = Num.Down(H - 2 * c - fd.DiaU - fd.DiaV, 10); string anchorAt = "";
        foreach (var (s, alongU) in runs.SelectMany(x => new[] { (x.S, true), (x.S, false) }))
        {
            double lo = alongU ? bb.MinX : bb.MinY, hi = alongU ? bb.MaxX : bb.MaxY, wide = alongU ? bb.H : bb.W, dEff = alongU ? fd.Du : fd.Dv, dia = alongU ? fd.DiaU : fd.DiaV, sp = alongU ? fd.SU : fd.SV, prov = alongU ? provU : provV;
            var (ea, eb) = s is null ? alongU ? fd.EffU : fd.EffV : alongU ? s.EffU : s.EffV; var (oa, ob) = s is null ? alongU ? fd.EffV : fd.EffU : alongU ? s.EffV : s.EffU; double sig = s is null ? fd.SigmaEd : Math.Max(0, s.Sigma - fd.G / Am);
            var on = Loads(alongU, s); if (on.Count == 0 || prov <= 0) continue; double lb = Eurocode.LbRqd(dia, fck, r.Fyk) * (Math.Min(c, (sp - dia) / 2) > 3 * dia ? 0.7 : 1);
            foreach (int side in new[] { 1, -1 })
            {
                double edge = side > 0 ? hi : lo, face = side > 0 ? on.Max(x => x.B - 0.15 * (x.B - x.A)) : on.Min(x => x.A + 0.15 * (x.B - x.A)), arm = Math.Abs(edge - face);
                for (double x = H / 2; x <= arm; x += Math.Max(25, arm / 20))
                {
                    double t0 = Math.Max(side > 0 ? edge - x : edge, ea), t1 = Math.Min(side > 0 ? edge : edge + x, eb); if (t1 <= t0) continue; double R1 = sig * (t1 - t0) / 1000 * (ob - oa) / 1000, ze = Math.Abs((t0 + t1) / 2 - face), fs = R1 * ze / (0.9 * dEff), holds = prov * wide / 1000 * r.Fyd / 1000 * Math.Min(1, (x - c + legs) / lb);
                    if (fs / holds > fd.AnchorRatio) { fd.AnchorRatio = fs / holds; anchorAt = $"x = {Num.Cm(x)} cm nga skaji, Fs = {fs:0} kN, copa {Num.Cm(x - c)} + këmba {Num.Cm(legs)} cm"; }
                }
            }
        }
        if (anchorAt.Length > 0) fd.Checks.Add($"Ankorimi i shufrave poshtë (EC2 9.8.2.2): {anchorAt}: Fs/FRd = {fd.AnchorRatio:0.00}" + (fd.AnchorRatio <= 1.005 ? " – kalon." : " – NUK KALON: Ø më i vogël ose më dendur."));
        if (fd.AnchorRatio > 1.005) { fd.Warnings.Add($"Ankorimi i shufrave poshtë Fs/FRd = {fd.AnchorRatio:0.00} > 1: Ø më i vogël ose më dendur."); fd.Fail = true; }

        // ---- rrjeta e sipërme: tërheqje sipër (themeli i përbashkët) ose h ≥ 1.0 m
        double topU = fd.MTopU > Math.Max(5, 0.05 * fd.Mu) ? AsFor(fd.MTopU, bb.H, H - c - 8, r, out _) / (bb.H / 1000) : 0;
        double topV = fd.MTopV > Math.Max(5, 0.05 * fd.Mv) ? AsFor(fd.MTopV, bb.W, H - c - 20, r, out _) / (bb.W / 1000) : 0;
        fd.TopNeeded = topU > 0 || topV > 0;
        var topHand = ManualValues.Mesh(fd.ManualV, "sipër");      // rrjeta që kërkon përdoruesi vihet edhe kur programi s'do ta vinte
        if (fd.TopNeeded || H >= r.FootTopFrom || topHand is not null)
        {
            double tMin = Urim.Area(r.FootTopDia) * 1000 / r.FootTopSpacing;
            double need = Math.Max(Math.Max(topU, topV), tMin);
            if (fd.TopNeeded) need = Math.Max(need, Eurocode.AsMinFlexure(1000, H - c - 10, fck, r.Fyk));
            var (td, _) = Mesh(need, r, r.FootTopDia);
            fd.TopDia = td;
            fd.TopSU = Spacing(td, Math.Max(fd.TopNeeded ? Math.Max(topU, Eurocode.AsMinFlexure(1000, H - c - 10, fck, r.Fyk)) : tMin, tMin), r);
            fd.TopSV = Spacing(td, Math.Max(fd.TopNeeded ? Math.Max(topV, Eurocode.AsMinFlexure(1000, H - c - 10, fck, r.Fyk)) : tMin, tMin), r);
            if (topHand is { } mt) { fd.TopDia = mt.D; fd.TopSU = fd.TopSV = mt.S; }
            fd.Checks.Add(fd.TopNeeded
                ? $"Sipër (ndërmjet kolonave): M = {Math.Max(fd.MTopU, fd.MTopV):0} kNm → Ø{fd.TopDia:0}/{Num.Cm5(fd.TopSU)} u, /{Num.Cm5(fd.TopSV)} v."
                : $"Rrjeta e sipërme konstruktive Ø{fd.TopDia:0}/{Num.Cm5(fd.TopSU)} ({(H >= r.FootTopFrom ? $"h ≥ {Num.Cm(r.FootTopFrom)} cm" : "e vendosur me dorë")}).");
        }

        // ---- prerja njëdrejtimëshe në d nga faqja (EC2 6.2.2)
        double vMax = 0;
        foreach (var (s, alongU, prof, d, rho) in runs.SelectMany(x => new[] { (x.S, true, x.U, fd.Du, provU / 1000 / fd.Du), (x.S, false, x.V, fd.Dv, provV / 1000 / fd.Dv) }))
        {
            var loads = Loads(alongU, s);
            var dir = alongU ? new P2(1, 0) : new P2(0, 1);
            foreach (var x in loads)
                foreach (double t in new[] { x.A - d, x.B + d })
                {
                    int i = Array.FindIndex(prof.T, q => q >= t);
                    if (i <= 0 || i >= prof.T.Length - 1) continue;
                    var (w0, w1) = CapDesign.Clip(fd.Outline, dir * t, dir.Perp);
                    double w = w1 - w0;
                    if (w <= 0) continue;
                    double vEd = Math.Abs(prof.V[i - 1] + (prof.V[i] - prof.V[i - 1]) * (t - prof.T[i - 1]) / (prof.T[i] - prof.T[i - 1])) * 1000;      // N
                    double vRd = VRdc(d, rho, fck) * w * d;
                    vMax = Math.Max(vMax, vEd / vRd);
                }
        }
        fd.VRatio = vMax;
        fd.Checks.Add($"Prerja në d nga faqja (EC2 6.2.2): VEd/VRd,c = {vMax:0.00}" + (vMax <= 1 ? " – kalon." : " – NUK KALON: rrit h."));
        if (vMax > 1) { fd.Warnings.Add($"Prerja VEd/VRd,c = {vMax:0.00} > 1: rrit h."); fd.Fail = true; }

        // ---- shpimi (EC2 6.4.4(2), 6.4.5(3)): perimetri a ≤ 2d i prerë nga skajet e themelit, VEd,red = VEd − σ·A(a)
        double dm = (fd.Du + fd.Dv) / 2, rhoL = Math.Sqrt(provU / 1000 / fd.Du * (provV / 1000 / fd.Dv));
        double vRdMax = 0.4 * 0.6 * (1 - fck / 250) * r.Fcd;
        double punch = 0; string punchAt = "";
        foreach (var s in states ?? new List<Pressed?> { null })
        {
        var (effU, effV) = s is null ? (fd.EffU, fd.EffV) : (s.EffU, s.EffV); double net = s is null ? fd.SigmaEd : s.Sigma, self = s is null ? 0 : fd.G / Am;
        var effBox = new List<P2> { new(effU.A, effV.A), new(effU.B, effV.A), new(effU.B, effV.B), new(effU.A, effV.B) };
        var pressed = ClipPoly(fd.Outline, effBox); double was = punch;
        for (int i = 0; i < fd.Columns.Count; i++)
        {
            var col = fd.Columns[i];
            if (Geo.Area(col) < 0) col = Enumerable.Reverse(col).ToList();
            var cb = Geo.BoundsOf(col);
            bool round = col.Count > 8;
            double ni = s is null ? fd.NCol[i] * (n > 0 ? R / n : 1) : s.N[i]; if (ni <= 0) continue; P2 mc = s is null ? new P2(0, 0) : s.M[i];
            // faqja: brinjët e kolonës brenda themelit (brinja mbi skaj nuk llogaritet)
            double u0 = 0; int open = 0;
            for (int k = 0; k < col.Count; k++)
            {
                var a = col[k]; var b = col[(k + 1) % col.Count];
                var mid = (a + b) / 2; var nrm = (b - a).Unit.Perp * -1;      // jashtë (kolona CCW)
                if (Geo.Inside(fd.Outline, mid + nrm * 5)) u0 += (b - a).Len; else if (!round) open++;
            }
            double beta = open == 0 ? 1.15 : open == 1 ? 1.4 : 1.5; bool own = s is not null; var cc = Geo.Centroid(col);
            // momenti i njohur (EC2 6.51): pjesa k·MEd/(W·d) në çdo perimetër; koeficienti i tabelës mbetet kufi te skaji dhe qoshja
            double ku = PunchK(cb.W, cb.H, round), kv = PunchK(cb.H, cb.W, round), least = !own ? beta : open == 0 ? 1.1 : beta;
            if (own) { var far = Contour(col, cb, round, 2 * dm); var (u2, wu, wv) = Edge(far, null, cc); beta = Math.Max(least, 1 + Bent(mc, wu, wv, ku, kv) * u2 / ni / 1000); }
            punch = Math.Max(punch, beta * ni * 1000 / (Math.Max(u0, 1) * dm) / vRdMax);
            for (double a = 0.1 * dm; a <= 2 * dm + 1; a += 0.05 * dm)
            {
                var ct = Contour(col, cb, round, a);
                var (u1, wu, wv) = Edge(ct, fd.Outline, cc);
                if (u1 < 1) break;
                var inPoly = ClipPoly(pressed, ct);
                double area = inPoly.Count >= 3 ? Math.Abs(Geo.Area(inPoly)) : 0;
                var mass = self > 0 ? ClipPoly(fd.Outline, ct) : new List<P2>(); double cover = mass.Count >= 3 ? Math.Abs(Geo.Area(mass)) : 0;
                double vRed = ni - (net * area - self * cover) / 1e6;
                if (vRed <= 0) break;
                // perimetri që del jashtë themelit: copat e mbetura nuk e mbajnë gjithë momentin e kolonës, po atë që i mbetet pas tokës brenda perimetrit
                var mr = mc; if (own && u1 < Geo.Perimeter(ct) - 1) { var on = (area > 0 ? (Geo.Centroid(inPoly) - cc) * (net * area / 1e9) : new P2(0, 0)) - (cover > 0 ? (Geo.Centroid(mass) - cc) * (self * cover / 1e9) : new P2(0, 0)); mr = new(Math.Min(Math.Abs(mc.X), Math.Abs(mc.X - on.X)), Math.Min(Math.Abs(mc.Y), Math.Abs(mc.Y - on.Y))); }
                double vEd = own ? Math.Max(least * vRed * 1000 / (u1 * dm), vRed * 1000 / (u1 * dm) + Bent(mr, wu, wv, ku, kv) / dm) : beta * vRed * 1000 / (u1 * dm);
                double vRd = VRdc(dm, rhoL, fck) * 2 * dm / a;
                punch = Math.Max(punch, vEd / vRd);
            }
        }
        if (s is not null && punch > was) punchAt = s.Combo;
        }
        fd.PunchRatio = punch;
        fd.Checks.Add($"Shpimi (EC2 6.4.4(2), reaksioni i tokës brenda perimetrit a ≤ 2d, faqja ≤ vRd,max{(punchAt.Length > 0 ? $"; β nga momenti, 6.51, {punchAt}" : "")}): vEd/vRd = {punch:0.00}" + (punch <= 1 ? " – kalon." : " – NUK KALON: rrit h."));
        if (punch > 1) { fd.Warnings.Add($"Shpimi vEd/vRd = {punch:0.00} > 1: rrit h."); fd.Fail = true; }

        // ---- fitilat e kolonës: pjesa e drejtë në themel ≥ lbd në shtypje (EC2 8.4.1(2): kthesat nuk ndihmojnë), σsd = fyd·As,nev/As,vënë
        var longs = above.SelectMany(x => x.Rebar).Where(x => x.Shape is not ("stafe" or "C" or "kapak" or "rreth" or "spirale" or "tjeter")).ToList();
        double sd = longs.Select(x => x.Dia).DefaultIfEmpty(r.FootStarterDia).Max();
        double ratio = 1;
        if (longs.Count > 0)
        {
            double prov = longs.Sum(x => Urim.Area(x.Dia) * Math.Max(1, x.Count)) / Math.Max(1, above.Count);
            double req = above.Select(x => x.Req?.AsLong ?? 0).DefaultIfEmpty(0).Max();
            if (req > 0 && prov > 0) ratio = Math.Min(1, req / prov);
        }
        double lbFull = Eurocode.LbRqd(sd, fck, r.Fyk);
        fd.StarterDia = sd;
        fd.StarterLb = Math.Max(Math.Max(ratio * lbFull, 0.6 * lbFull), Math.Max(10 * sd, 100));
        fd.StarterAvail = H - c - fd.DiaU - fd.DiaV;
        bool okA = fd.StarterAvail >= fd.StarterLb - 0.5;
        fd.Checks.Add($"Fitilat Ø{sd:0}: pjesa e drejtë në themel {Num.Cm(fd.StarterAvail)} cm " + (okA ? "≥" : "<") + $" lbd = {Num.Cm(fd.StarterLb)} cm në shtypje"
                      + (ratio < 0.999 ? $" (σsd = {ratio:0.00}·fyd)" : "") + " (EC2 8.4.4); këmba mbi rrjetën e poshtme.");
        if (!okA) { fd.Warnings.Add($"Fitilat Ø{sd:0}: {Num.Cm(fd.StarterAvail)} < lbd {Num.Cm(fd.StarterLb)} cm – rrit h ose Ø më i vogël."); fd.Fail = true; }
        // nyja plastike te këmba e kolonës: shufrat dalin në tërheqje dhe kthesa e tyre ndihmon (EC2 tab. 8.2: α1 = 0.7)
        if (states is not null && r.SpectrumQ > 1.5)
        {
            double all = fd.StarterAvail + r.Foot(sd), need = Math.Max(0.7 * lbFull, Math.Max(0.3 * lbFull, Math.Max(10 * sd, 100))); bool okT = all >= need - 0.5;
            fd.Checks.Add($"Fitilat Ø{sd:0} në tërheqje (tërmeti): pjesa e drejtë + këmba {Num.Cm(all)} cm {(okT ? "≥" : "<")} lbd = 0.7·lb,rqd = {Num.Cm(need)} cm (EC2 8.4.4)."); if (!okT) { fd.Warnings.Add($"Fitilat Ø{sd:0} në tërheqje: {Num.Cm(all)} < lbd {Num.Cm(need)} cm – rrit h ose këmbën."); fd.Fail = true; }
        }
        double proj = MaxProjection(fd);
        if (fd.Strap.Length == 0)
            fd.Checks.Add($"Dalja më e madhe nga kolona {Num.Cm(proj)} cm " + (proj <= 2 * H ? "≤" : ">") + $" 2h = {Num.Cm(2 * H)} cm: "
                          + (proj <= 2 * H ? "themel i ngurtë, presioni i njëtrajtshëm." : "themel i butë – presioni i njëtrajtshëm është përafrim."));
        PadPositions(fd, r);
    }

    /// <summary>k e tabelës 6.1 të EC2: c1 paralel me ekscentricitetin.</summary>
    internal static double PunchK(double c1, double c2, bool round = false) { if (round) return 0.6; double x = c1 / Math.Max(1, c2); return x <= 0.5 ? 0.45 : x <= 1 ? 0.45 + 0.3 * (x - 0.5) : x <= 2 ? 0.6 + 0.1 * (x - 1) : x <= 3 ? 0.7 + 0.1 * (x - 2) : 0.8; }

    /// <summary>Gjatësia e perimetrit brenda konturit dhe W sipas u dhe v (EC2 6.40): shuma e |e|·dl rreth qendrës së kolonës.</summary>
    internal static (double U, double Wu, double Wv) Edge(IReadOnlyList<P2> ct, IReadOnlyList<P2>? within, P2 c)
    {
        double u = 0, wu = 0, wv = 0;
        for (int k = 0; k < ct.Count; k++)
        {
            var p0 = ct[k]; var p1 = ct[(k + 1) % ct.Count]; int ns = Math.Max(1, (int)Math.Ceiling((p1 - p0).Len / 25)); double dl = (p1 - p0).Len / ns;
            for (int j = 0; j < ns; j++) { var q = p0 + (p1 - p0) * ((j + 0.5) / ns); if (within is not null && !Geo.Inside(within, q)) continue; u += dl; wu += Math.Abs(q.X - c.X) * dl; wv += Math.Abs(q.Y - c.Y) * dl; }
        }
        return (u, wu, wv);
    }

    /// <summary>k·MEd/W për të dy drejtimet bashkë (N/mm; pjesëtohet me d): M në kNm, W në mm².</summary>
    internal static double Bent(P2 m, double wu, double wv, double ku, double kv) => Math.Sqrt(Math.Pow(ku * m.X * 1e6 / Math.Max(1, wu), 2) + Math.Pow(kv * m.Y * 1e6 / Math.Max(1, wv), 2));

    /// <summary>Konsoli më i gjatë i themelit përtej kolonës së fundit (në çdo drejtim).</summary>
    static double MaxProjection(FootingDesign fd)
    {
        if (fd.Columns.Count == 0) return 0;
        var bb = fd.Bounds;
        var cbs = fd.Columns.Select(q => Geo.BoundsOf(q)).ToList();
        return new[] { cbs.Min(q => q.MinX - bb.MinX), cbs.Min(q => bb.MaxX - q.MaxX), cbs.Min(q => q.MinY - bb.MinY), cbs.Min(q => bb.MaxY - q.MaxY) }.Max();
    }

    /// <summary>Perimetri i kontrollit në largësinë a nga kolona (kontura e saj me qoshe të rrumbullakëta ose rreth), CCW.</summary>
    internal static List<P2> Contour(IReadOnlyList<P2> col, Box cb, bool round, double a)
    {
        var pts = new List<P2>();
        if (round)
        {
            var c = new P2((cb.MinX + cb.MaxX) / 2, (cb.MinY + cb.MaxY) / 2);
            double rr = cb.W / 2 + a;
            for (int k = 0; k < 72; k++) { double t = 2 * Math.PI * k / 72; pts.Add(c + new P2(Math.Cos(t), Math.Sin(t)) * rr); }
            return pts;
        }
        // edhe kolona e rrotulluar ose në L, T: mbështjellja konvekse (EC2 6.4.2(1))
        var h = Dig.Hull(col); if (h.Count < 3) return pts; if (Geo.Area(h) < 0) h.Reverse();
        for (int i = 0; i < h.Count; i++)
        {
            P2 c = h[i], n0 = (c - h[(i + h.Count - 1) % h.Count]).Unit.Perp * -1, n1 = (h[(i + 1) % h.Count] - c).Unit.Perp * -1; double a0 = Math.Atan2(n0.Y, n0.X), da = Math.Atan2(n0.Cross(n1), n0.Dot(n1)); int m = Math.Max(1, (int)Math.Ceiling(da / (Math.PI / 24) - 1e-6));
            for (int k = 0; k <= m; k++) { double t = a0 + da * k / m; pts.Add(c + new P2(Math.Cos(t), Math.Sin(t)) * a); }
        }
        return pts;
    }

    /// <summary>Sutherland–Hodgman: poligoni <paramref name="subject"/> i prerë nga dritarja konvekse CCW <paramref name="window"/>.</summary>
    public static List<P2> ClipPoly(IReadOnlyList<P2> subject, IReadOnlyList<P2> window)
    {
        var outp = subject.ToList();
        for (int i = 0; i < window.Count && outp.Count > 0; i++)
        {
            var a = window[i]; var e = window[(i + 1) % window.Count] - a;
            if (e.Len < 1e-9) continue;
            var inp = outp; outp = new List<P2>();
            bool In(P2 q) => e.Cross(q - a) >= -1e-9;
            for (int j = 0; j < inp.Count; j++)
            {
                var p = inp[j]; var q = inp[(j + 1) % inp.Count];
                bool ip = In(p), iq = In(q);
                if (ip) outp.Add(p);
                if (ip != iq) { var d = q - p; double t = (a - p).Cross(e) / d.Cross(e); outp.Add(p + d * t); }
            }
        }
        return outp;
    }

    /// <summary>Shufrat e rrjetës paralele me drejtimin brenda konturit (mbulesa): largësia pingul dhe skajet.</summary>
    public static List<(double Off, double T0, double T1)> Rows(FootingDesign fd, bool alongU, double s, double inset)
    {
        var res = new List<(double, double, double)>();
        if (s <= 0) return res;
        var inner = CapDesign.Inset(fd.Outline, inset);
        var dir = alongU ? new P2(1, 0) : new P2(0, 1);
        var perp = dir.Perp;
        var ib = Geo.BoundsOf(inner);
        double lo = alongU ? ib.MinY : ib.MinX, hi = alongU ? ib.MaxY : ib.MaxX;
        // shufra e parë dhe e fundit afër skajeve; hapi i njëjtë nga mesi
        int n = Math.Max(2, (int)Math.Floor((hi - lo) / s + 1e-9) + 1);
        double span = (n - 1) * s, o0 = (lo + hi) / 2 - span / 2;
        for (int k = 0; k < n; k++)
        {
            double o = o0 + k * s;
            var at = alongU ? new P2(0, o) : new P2(o, 0);
            var (t0, t1) = CapDesign.Clip(inner, at, dir);
            if (t1 - t0 < 200) continue;
            res.Add((o, t0, t1));
        }
        return res;
    }

    static void PadPositions(FootingDesign fd, Urim r)
    {
        fd.Bars.Clear();
        double c = fd.Cover;
        bool top = fd.TopDia > 0;
        double leg = Num.Down(fd.H - 2 * c - fd.DiaU - fd.DiaV - (top ? 2 * fd.TopDia : 0), 10);
        fd.Leg = leg;
        void Add(string name, bool alongU, double dia, double s, string note)
        {
            var rows = Rows(fd, alongU, s, c);
            if (rows.Count == 0) return;
            var lens = rows.Select(x => Num.Down(x.T1 - x.T0, 10)).ToList();
            bool var = lens.Max() - lens.Min() > 50;
            double avg = lens.Average(), hz = var ? avg : Num.Down(2 * leg + lens.Max(), 50) - 2 * leg;
            fd.Bars.Add(new PitBar
            {
                Name = name, Shape = "U", Dia = dia, Spacing = s, Count = rows.Count, Length = var ? Num.Round(2 * leg + avg, 10) : 2 * leg + hz,
                Sketch = new() { new(leg, 0), new(0, 0), new(0, hz), new(leg, hz) }, Text = $"{Num.Cm(leg)}+{Num.Cm(hz)}+{Num.Cm(leg)}",
                Note = (var ? $"L var. {Num.Cm(2 * leg + lens.Min())}–{Num.Cm(2 * leg + lens.Max())}; " : "") + note,
            });
        }
        Add("poshtë u", true, fd.DiaU, fd.SU, "poshtë, këmbët lart");
        Add("poshtë v", false, fd.DiaV, fd.SV, "poshtë, këmbët lart");
        if (top)
        {
            Add("sipër u", true, fd.TopDia, fd.TopSU, "sipër, këmbët poshtë");
            Add("sipër v", false, fd.TopDia, fd.TopSV, "sipër, këmbët poshtë");
        }
    }

    // ==================================================================================================================
    // shiriti nën mur
    // ==================================================================================================================

    static FootingDesign Strip(VkProject p, Urim r, Element f)
    {
        var poly = Geo.Clean(f.Outline.Select(q => q.XY).ToList());
        if (Geo.Area(poly) < 0) poly.Reverse();
        double top = f.Outline.Max(q => q.Z), h = f.B > 0 ? f.B : r.DefaultFoundation;
        var u = LongEdge(poly);
        var o = Geo.Centroid(poly);
        P2 L(P2 g) => new((g - o).Dot(u), (g - o).Dot(u.Perp));
        var ws = p.Of(Cat.Wall).Where(w => Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - top) <= 200 && Geo.Inside(poly, (w.P1.XY + w.P2.XY) / 2)).ToList();
        // shiriti i gjerë nën një mur të shkurtër: gjatësia e tij është ajo e murit, edhe kur brinja tjetër është më e gjatë
        if (ws.MaxBy(w => w.PlanLength) is { } wl && Math.Abs((wl.P2.XY - wl.P1.XY).Unit.Dot(u)) < 0.7) u = u.Perp.Canon;
        // krahu i trarëve të themelit: brinja në vend të murit; pllaka në formë skare llogaritet te krahu më i rëndë
        var ribs = p.Elements.Where(x => IsRib(x) && x.Ground?.Flange == f.Id).ToList();
        var rib = ribs.OrderByDescending(x => x.Ground!.SigmaMax * Math.Pow(x.Ground.Bf - x.B, 2)).FirstOrDefault();
        var outline = poly.Select(L).ToList(); double total = 0;
        if (rib is { Ground: { } g0 })
        {
            total = ribs.Sum(x => (x.P2.XY - x.P1.XY).Len);
            u = (rib.P2.XY - rib.P1.XY).Unit.Canon;
            var mid = (rib.P1.XY + rib.P2.XY) / 2 + (rib.P2.XY - rib.P1.XY).Unit.Perp * g0.Off;
            var ls = poly.Select(q => (q - mid).Dot(u)).ToList();
            bool rect = f.Holes.Count == 0 && Math.Abs(Math.Abs(Geo.Area(poly)) - (ls.Max() - ls.Min()) * g0.Bf) < 0.02 * Math.Abs(Geo.Area(poly));
            double x0 = rect ? ls.Min() : -(rib.P2.XY - rib.P1.XY).Len / 2, x1 = rect ? ls.Max() : -x0;
            if (rect) total = x1 - x0;
            o = mid;
            outline = new() { new(x0, -g0.Bf / 2), new(x1, -g0.Bf / 2), new(x1, g0.Bf / 2), new(x0, g0.Bf / 2) };
        }
        var fd = new FootingDesign { Kind = "shirit", Concrete = r.Own, O = o, U = u, Outline = outline, H = h, ZTop = top, Cover = p.Info.CoverFoundation };
        fd.Ids.Add(f.Id);
        fd.ManualV = p.Manual.Get(Kind, f.Id);
        fd.WallT = ws.Select(w => w.B).DefaultIfEmpty(250).Max();
        fd.WallV = ws.Count > 0 ? ws.Average(w => L((w.P1.XY + w.P2.XY) / 2).Y) : 0;
        if (Math.Abs(fd.WallV) < 5) fd.WallV = 0;
        fd.WallMarks.AddRange(ws.Select(w => w.Mark).Where(m => m.Length > 0).Distinct());
        var bb = fd.Bounds;
        fd.Length = total > 0 ? total : bb.W;
        if (rib is { Ground: { } g1 })
        {
            fd.WallT = rib.B; fd.RibH = g1.H - h;
            fd.WallV = ((rib.P1.XY + rib.P2.XY) / 2 - o).Dot(u.Perp);
            if (Math.Abs(fd.WallV) < 5) fd.WallV = 0;
        }
        double B = bb.H, c = fd.Cover, fck = r.Fck;
        double lw = ws.Sum(w => (w.P2.XY - w.P1.XY).Len);
        // kolonat brenda murit të bazamentit: muri i lartë e shpërndan forcën e tyre mbi gjithë shiritin; kolona e qoshes ndahet mes dy shiritave
        P2 At(Element k) => (k.P1.Z <= k.P2.Z ? k.P1 : k.P2).XY; var cs = rib is not null || ws.Count == 0 ? new List<Element>() : p.Of(Cat.Column).Where(k => k.Role.Length == 0 && Math.Abs(Math.Min(k.P1.Z, k.P2.Z) - top) <= 200 && Geo.Inside(poly, At(k))).ToList();
        double Share(Element k) => 1.0 / Math.Max(1, p.Elements.Count(x => IsStrip(x) && x.Outline.Count > 2 && Geo.Inside(x.Outline.Select(q => q.XY).ToList(), At(k))));
        double nc = cs.Sum(k => (k.Req?.Foot ?? 0) * Share(k));
        double nm = (ws.Sum(w => w.Req?.Foot ?? 0) + nc) / Math.Max(lw / 1000, 0.1);          // kN/m
        fd.NServe = (ws.Sum(w => w.Req?.Serve(r.SlsFactor) ?? 0) + cs.Sum(k => (k.Req?.Serve(r.SlsFactor) ?? 0) * Share(k))) / Math.Max(lw / 1000, 0.1); fd.Served = ws.Concat(cs).Any(e => e.Req is { NSls: > 0 });
        if (nc > 0) fd.Checks.Add($"{cs.Count} kolona mbi mur ({string.Join(", ", cs.Select(k => k.Mark).Where(m => m.Length > 0).Distinct().Take(4))}): N = {nc:0} kN shpërndahet nga muri në gjithë gjatësinë.");
        fd.G = 25 * B / 1000 * h / 1000 + r.SoilWeight * (B - fd.WallT) / 1000 * Math.Max(0, r.GroundLevel - top) / 1000;
        var base_ = rib is null ? StripBodies(p, ws, cs.Select(k => (k, Share(k))).ToList(), r) : null; StripSoil? act = null;
        if (rib is { Ground: { } g2 })
        {
            // presioni më i madh nën tra (toka elastike), si ngarkesë për metër
            nm = Math.Max(0, g2.SigmaMax) * B / 1000; fd.NServe = nm / r.SlsFactor; fd.Served = false;
            fd.NKnown = g2.NKnown;
            if (!g2.NKnown) fd.Warnings.Add("Pa NEd nga MIDAS te kolonat: presioni u vlerësua nga zbritja e ngarkesave (G + Q, × SlsFactor).");
            if (g2.SigmaMin < -1) fd.Warnings.Add($"Trau ngrihet nga toka në një pjesë (σ = {g2.SigmaMin:0} kN/m²): kontrollo gjatësinë e konsolit ose lartësinë.");
            var worst = ribs.SelectMany(x => x.Ground!.Spans).ToList();
            if (worst.Count > 0)
            {
                fd.Checks.Add($"Trau mbi tokë elastike: ks = {r.SoilKs / 1000:0.#} MN/m³ (mbështjellësja 0.5–2·ks), σ neto mesatare {g2.SigmaAvg:0}, më e madhe {g2.SigmaMax:0} kN/m²; "
                              + $"M poshtë te kolona {worst.Max(x => x.MBot):0} kNm, M sipër në hapësirë {worst.Max(x => x.MTop):0} kNm, V = {worst.Max(x => x.VEd):0} kN.");
                if (worst.Any(x => x.Mu > 0.295)) { fd.Warnings.Add($"Trau i themelit: μ = {worst.Max(x => x.Mu):0.00} > 0.295 – rrit lartësinë ose bw."); fd.Fail = true; }
                if (worst.Any(x => x.VEd > x.VRdMax)) { fd.Warnings.Add($"Trau i themelit: VEd = {worst.Max(x => x.VEd):0} > VRd,max = {worst.Min(x => x.VRdMax):0} kN – rrit bw."); fd.Fail = true; }
            }
        }
        else if (base_ is not null && Spread(fd, base_, L, r) is { } got)
        {
            act = got; nm = got.N; fd.NServe = got.Serve; fd.Served = true;
        }
        else if (nm <= 0)
        {
            fd.NKnown = false;
            nm = Math.Max(0, r.SoilAllow * B / 1000 - fd.G) * r.SlsFactor; fd.NServe = nm / r.SlsFactor;
            fd.Warnings.Add("Pa N te muri: shiriti u projektua me kapacitetin e tokës (σlej).");
        }
        fd.NEd = nm;
        fd.SigmaAllow = r.SoilAllow;
        double e = fd.WallV;
        double bEff = Math.Max(B - 2 * Math.Abs(e), 0.25 * B);
        fd.SigmaSls = act?.Sigma ?? (fd.NServe + fd.G) / (bEff / 1000);
        fd.SigmaEd = act?.Ed ?? nm / (bEff / 1000);
        bool okS = fd.SigmaSls <= r.SoilAllow + 0.5;
        if (act is not null)
        {
            fd.Checks.RemoveAll(x => x.Contains("kolona mbi mur")); fd.Checks.Add(act.Force); fd.Checks.Add(act.Soil); if (act.Side.Length > 0) fd.Checks.Add(act.Side);
            if (act.Turn.Length > 0) { fd.Turn = act.Turn; fd.Fail = true; fd.Warnings.Add($"Shiriti përmbyset – {act.Turn}: zgjate përtej murit, lidhe me trarë ose bëje radier (EC7 6.5.4)."); }
        }
        else fd.Checks.Add($"Toka: σ = ({(fd.Served ? "nk" : "n/" + Num.F(r.SlsFactor, "0.00"))} + g)/B' = {fd.SigmaSls:0} kN/m² " + (okS ? "≤" : ">") + $" σlej = {r.SoilAllow:0} kN/m² ({(fd.Served ? $"nk = {fd.NServe:0}" : $"n = {nm:0}")} kN/m).");
        if (!okS) { fd.Warnings.Add($"σ = {(fd.SigmaText.StartsWith('>') ? "" : fd.SigmaText + " ")}> σlej = {r.SoilAllow:0} kN/m²: rrit gjerësinë{(act is not null ? " ose zgjate përtej murit" : "")}."); fd.Fail = true; }
        // konsoli nga faqja e murit + 0.15t
        double l1 = bb.MaxY - (e + fd.WallT / 2), l2 = (e - fd.WallT / 2) - bb.MinY;
        double lc = Math.Max(l1, l2) + 0.15 * fd.WallT;
        double sig = fd.SigmaEd;
        fd.Mv = sig * lc * lc / 2 / 1e6;                                     // kNm/m
        double d = h - c - 8;
        double asT = AsFor(fd.Mv, 1000, d, r, out bool over);
        if (over) { fd.Warnings.Add("Momenti tejkalon kapacitetin e prerjes: rrit h."); fd.Fail = true; }
        double asMin = Eurocode.AsMinFlexure(1000, d, fck, r.Fyk);
        var (dt, st) = Mesh(Math.Max(asT, asMin), r);
        d = h - c - dt / 2;
        asT = AsFor(fd.Mv, 1000, d, r, out _);
        (dt, st) = Mesh(Math.Max(asT, asMin), r);
        fd.DiaV = dt; fd.SV = st; fd.Dv = d;
        fd.AsReqV = Math.Max(asT, asMin);
        if (ManualValues.Mesh(fd.ManualV, "tërthore") is { } mtr)
        {
            fd.DiaV = dt = mtr.D; fd.SV = st = mtr.S; fd.Dv = d = h - c - dt / 2;
            if (Urim.Area(dt) * 1000 / st < Math.Max(asT, asMin) - 1) { fd.Warnings.Add($"Tërthoret me dorë Ø{dt:0}/{Num.Cm5(st)} < As,nev {Math.Max(asT, asMin):0} mm²/m."); fd.Fail = true; }
        }
        double prov = Urim.Area(dt) * 1000 / st;
        fd.Checks.Add($"Tërthoret: M = σ·l²/2 = {fd.Mv:0} kNm/m (l = {Num.Cm(lc)} cm nga 0.15·t brenda murit) → As = {asT:0}, As,min = {asMin:0} mm²/m → Ø{dt:0}/{Num.Cm5(st)}.");
        // gjatësoret: ≥ 20 % e tërthoreve dhe ≥ Ø12/20
        double lNeed = r.StripLongRatio * prov * B / 1000, lBend = 0;
        // shiriti që del përtej murit punon si konsol edhe për së gjati
        if (act is { Past: > 50 }) { double ml = sig * bEff / 1000 * act.Past * act.Past / 2 / 1e6; lBend = AsFor(ml, B, d - dt, r, out bool deep); if (deep) { fd.Warnings.Add("Shiriti përtej murit: momenti tejkalon kapacitetin e prerjes, rrit h."); fd.Fail = true; } }
        bool bent = lBend > lNeed; lNeed = Math.Max(lNeed, lBend);
        int nl = Math.Max(4, (int)Math.Floor((B - 2 * c) / r.FootMaxSpacing) + 1);
        double ld = r.FootDia.OrderBy(x => x).FirstOrDefault(x => nl * Urim.Area(x) >= lNeed); if (ld == 0) { ld = r.FootDia.Max(); nl = (int)Math.Ceiling(lNeed / Urim.Area(ld)); }
        if (ManualValues.Bars(fd.ManualV, "gjatësore") is { } gl)
        {
            nl = gl.N; ld = gl.D;
            if (nl * Urim.Area(ld) < lNeed - 1) { fd.Warnings.Add($"Gjatësoret me dorë {nl}Ø{ld:0} < {lNeed:0} mm²."); fd.Fail = true; }
        }
        fd.LongN = nl; fd.LongDia = ld; fd.DiaU = ld;
        fd.Checks.Add($"Gjatësoret: {nl}Ø{ld:0} ≥ " + (bent ? $"{lNeed:0} mm² nga shiriti që del {Num.Cm(act!.Past)} cm përtej murit." : $"{Num.F(r.StripLongRatio * 100, "0")} % e tërthoreve ({lNeed:0} mm²)."));
        // prerja në d nga faqja
        double v = sig * Math.Max(0, Math.Max(l1, l2) - d) / 1000;         // kN/m
        fd.VRatio = v * 1000 / (VRdc(d, prov / 1000 / d, fck) * 1000 * d);
        fd.Checks.Add($"Prerja në d nga faqja: VEd/VRd,c = {fd.VRatio:0.00}" + (fd.VRatio <= 1 ? " – kalon." : " – NUK KALON: rrit h."));
        if (fd.VRatio > 1) { fd.Warnings.Add($"Prerja VEd/VRd,c = {fd.VRatio:0.00} > 1: rrit h."); fd.Fail = true; }
        p.Chosen[Kind + ":" + f.Id] = new Dictionary<string, string>
        {
            ["tërthore"] = $"Ø{fd.DiaV:0}/{Num.F(fd.SV / 10, "0.#")}", ["gjatësore"] = $"{fd.LongN}Ø{fd.LongDia:0}",
        };
        return fd;
    }

    /// <summary>Copat e mureve më të gjata se kjo ndahen: shiriti nuk punon si një trup i ngurtë për gjithë gjatësinë.</summary>
    internal const double StripUnit = 8000;

    /// <summary>Muret mbi shirit dhe kolonat brenda tyre me veprimet nga MIDAS; null kur ndonjë prej tyre nuk i ka.</summary>
    static List<FootBody>? StripBodies(VkProject p, List<Element> ws, List<(Element C, double Share)> cs, Urim r)
    {
        if (Analysis.WallDemand.Feet(p, ws, StripUnit) is not { Count: > 0 } res || cs.Any(x => x.C.Req?.Feet is not { Count: > 0 } a || a.Count != res[0].Acts.Count)) return null;
        res.AddRange(cs.Select(x => new FootBody((x.C.P1.Z <= x.C.P2.Z ? x.C.P1 : x.C.P2).XY, x.C.Angle, x.C.Req!.Feet!.Select(a => a.Part(x.Share)).ToList(), x.C)));
        // rregulli RB-02 "vetëm N": momentet i mbajnë trarët lidhës
        return r.FootMoment == 0 ? res.Select(b => b with { Acts = b.Acts.Select(a => a with { Mb = 0, Mh = 0, Sb = 0, Sh = 0, MbE = 0, MhE = 0, SbE = 0, ShE = 0 }).ToList() }).ToList() : res;
    }

    /// <summary>Toka nën shirit me forcat e murit: n (kN/m) dhe σ neto për hekurin, σ e krahasuar me σlej, sa del shiriti përtej murit, dhe tekstet.</summary>
    sealed record StripSoil(double N, double Serve, double Sigma, double Ed, double Past, string Force, string Soil, string Side, string Turn);

    /// <summary>
    /// Presioni nën shirit nga N dhe momenti në planin e murit për çdo kombinim: çdo copë muri me kolonat e saj është një trup i ngurtë mbi pjesën e vet
    /// të shiritit, e zgjatur deri h përtej skajit (45°), me zonën efektive L' = L − 2e (EC7 Aneksi D). Tërmeti × 1.4 (themel i përbashkët, EC8 4.4.2.6(8)).
    /// </summary>
    static StripSoil? Spread(FootingDesign fd, List<FootBody> on, Func<P2, P2> local, Urim r)
    {
        var bb = fd.Bounds; double b = Math.Max(bb.H - 2 * Math.Abs(fd.WallV), 0.25 * bb.H) / 1000, g = fd.G / (bb.H / 1000);
        var l = on.Select(x => { double half = x.Wall is not null ? x.Len / 2 * Math.Abs(new P2(Math.Cos(x.Angle), Math.Sin(x.Angle)).Dot(fd.U)) : Geo.Across(Analysis.Beams.ColumnFootprint(x.Column!), fd.U) / 2; double at = local(x.At).X; return (B: x, At: at, A: at - half, Z: at + half); }).OrderBy(x => x.A).ToList();
        // trupat që preken (ose që ndahen nga më pak se 2h) punojnë bashkë, deri në gjatësinë e një trupi të ngurtë; kolona shkon me murin e saj
        var units = new List<List<(FootBody B, double At, double A, double Z)>>();
        foreach (var x in l.Where(x => x.B.Wall is not null)) { if (units.Count > 0 && x.A - units[^1].Max(q => q.Z) <= 2 * fd.H && Math.Max(x.Z, units[^1].Max(q => q.Z)) - units[^1].Min(q => q.A) <= StripUnit + 1000) units[^1].Add(x); else units.Add(new() { x }); }
        if (units.Count == 0) return null; foreach (var x in l.Where(x => x.B.Wall is null)) units.MinBy(q => Math.Max(0, Math.Max(q.Min(y => y.A) - x.At, x.At - q.Max(y => y.Z))))!.Add(x);
        (double Use, double S, double R, double L, bool Quake, string Combo)? worst = null; double ed = 0, serveN = 0, past = 0, tilt = 0; string turn = "", side = ""; double thin = 1; (double N, double M, string Combo) most = (0, -1, "");
        for (int i = 0; i < units.Count; i++)
        {
            var q = units[i]; double a0 = q.Min(x => x.A), z0 = q.Max(x => x.Z), ga = i > 0 ? a0 - units[i - 1].Max(x => x.Z) : a0 - bb.MinX, gz = i + 1 < units.Count ? units[i + 1].Min(x => x.A) - z0 : bb.MaxX - z0; bool tied = i > 0 && ga < 50 || i + 1 < units.Count && gz < 50;
            double pa = Math.Clamp(i > 0 ? ga / 2 : ga, 0, fd.H), pz = Math.Clamp(i + 1 < units.Count ? gz / 2 : gz, 0, fd.H), a = a0 - pa, z = z0 + pz, len = (z - a) / 1000, mid = (a + z) / 2, own = g * len * bb.H / 1000; if (len < 0.1) continue; past = Math.Max(past, Math.Max(pa, pz));
            var at = q.Select(x => new P2(x.At - mid, 0)).ToList(); var (last, serve) = FootStates.Of(q.Select(x => x.B).ToList(), at, fd.U, fd.H, r, FootStates.Common);
            foreach (var (s, sls) in serve.Select(s => (s, true)).Concat(last.Select(s => (s, false))))
            {
                double all = s.Sum + own, m = s.About(at).X; tilt = Math.Max(tilt, Math.Abs(s.About(at).Y) - Math.Max(0, all) * bb.H / 6000); if (!sls && Math.Abs(m) > most.M) most = (s.Sum, Math.Abs(m), s.Combo);
                double eff = all > 0.1 * own ? 1 - 2 * Math.Abs(m) / all / len : 0, least = s.Seismic ? 0.1 : 1.0 / 3;
                // copa e një muri që vazhdon: fqinjët e mbajnë, ndaj kontrollohet vetëm kur shtypet
                if (tied) { if (all <= own) continue; eff = Math.Max(eff, 1.0 / 3); }
                else if (eff < least - 1e-6) { if (eff < thin) { thin = eff; turn = all > 0.1 * own ? $"{s.Combo}: ekscentriciteti {Num.Cm(Math.Abs(m) / all * 1000)} cm > {(s.Seismic ? "0.45·L" : "L/3")}, L = {Num.Cm(len * 1000)} cm" : $"{s.Combo}: N = {s.Sum:0} kN e ngre shiritin"; } eff = Math.Max(eff, 0.02); }
                double sig = Math.Max(0, all) / (len * eff * b), lim = r.SoilAllow * (s.Seismic ? r.SlsFactor : 1); if (sls) serveN = Math.Max(serveN, s.Sum / len); else ed = Math.Max(ed, sig - g * bb.H / 1000 / b);
                if ((sls || s.Seismic) && (worst is null || sig / lim > worst.Value.Use)) worst = (sig / lim, sig, all, len * eff, s.Seismic, s.Combo);
            }
            foreach (var x in q.Where(x => x.B.Wall is not null)) { double n = x.B.Acts.Where(s => !s.Seismic && !s.Service).Select(s => s.N).DefaultIfEmpty(0).Max(); if (x.B.Out > Math.Max(10, n * bb.H / 6000)) side = $"Momenti jashtë rrafshit të murit ({x.B.Out / (x.B.Len / 1000):0} kNm/m te {(x.B.Wall!.Mark.Length > 0 ? x.B.Wall.Mark : x.B.Wall.Id)}) nuk i jepet shiritit: e mbajnë pllaka e dyshemesë ose trarët lidhës."; }
        }
        if (side.Length == 0 && tilt > 10) side = "Momenti i kolonave pingul me murin nuk i jepet shiritit: e mbajnë pllaka e dyshemesë ose trarët lidhës.";
        if (worst is not var (use, s0, r0, l0, quake, combo)) return null;
        string what = r.FootMoment == 0 ? "momenti nuk merret (rregulli RB-02): e mbajnë trarët lidhës" : $"M = {Math.Max(0, most.M):0} kNm në planin e tij"; double over = r.SpectrumQ <= 1.5 ? 1 : FootStates.Common;
        return new(ed * b, serveN, use * r.SoilAllow, ed, past, $"Forcat e murit nga MIDAS te fundi i shiritit: N = {most.N:0} kN, {what} ({most.Combo})" + (over > 1 ? $"; pjesa e tërmetit × {Num.F(over, "0.00")} (themel i përbashkët, EC8 4.4.2.6(8))." : "."),
                   $"Toka: σ = (N + G)/(B'·L') = {r0:0}/({Num.F(b, "0.00")}·{Num.F(l0, "0.00")}) = {FootingDesign.Pressure(s0, r.SoilAllow)} kN/m² {(use <= 1 + 0.5 / r.SoilAllow ? "≤" : ">")} {(quake ? $"{Num.F(r.SlsFactor, "0.00")}·σlej = {r.SlsFactor * r.SoilAllow:0}" : $"σlej = {r.SoilAllow:0}")} kN/m² ({combo}; L' = L − 2e, EC7 Aneksi D).", side, turn);
    }

    static void StripPositions(FootingDesign fd, Urim r)
    {
        fd.Bars.Clear();
        double c = fd.Cover, B = fd.Lv;
        double leg = Num.Down(fd.H - 2 * c - fd.DiaV - fd.LongDia, 10);
        fd.Leg = leg;
        double hz = Num.Down(B - 2 * c, 10);
        // tërthoret: U me këmbët lart, në gjithë gjatësinë e shiritave të tipit
        int nT = (int)Math.Floor((fd.Length - 2 * c * fd.Ids.Count) / fd.SV + 1e-9) + fd.Ids.Count;
        fd.Bars.Add(new PitBar
        {
            Name = "tërthore", Shape = "U", Dia = fd.DiaV, Spacing = fd.SV, Count = nT, Length = 2 * leg + hz,
            Sketch = new() { new(leg, 0), new(0, 0), new(0, hz), new(leg, hz) }, Text = $"{Num.Cm(leg)}+{Num.Cm(hz)}+{Num.Cm(leg)}",
            Note = "poshtë, këmbët lart",
        });
        // gjatësoret: copa ≤ 12 m me mbivendosje l0 (mesatarja e gjatësive të shiritave)
        double avg = fd.Length / fd.Ids.Count - 2 * c, lap = r.Lap(fd.LongDia), S = r.StockLength;
        int k = avg <= S ? 1 : (int)Math.Ceiling((avg - lap) / (S - lap) - 1e-9);
        double lp = k == 1 ? Num.Down(avg, 10) : Num.Up((avg + (k - 1) * lap) / k, 50);
        fd.Bars.Add(new PitBar
        {
            Name = "gjatësore", Shape = "drejt", Dia = fd.LongDia, Spacing = 0, Count = fd.LongN * k * fd.Ids.Count, Length = lp,
            Sketch = new() { new(0, 0), new(0, lp) }, Text = Num.Cm(lp),
            Note = (fd.Ids.Count > 1 ? "L mesatare; " : "") + (k > 1 ? $"{k} copa, l0 = {Num.Cm(lap)}" : "poshtë"),
        });
    }

    // ==================================================================================================================
    // trarët lidhës
    // ==================================================================================================================

    /// <summary>
    /// Kërkesat e trarëve lidhës në Element.Req (max me MIDAS-in): ρ ≥ 0.4 % sipër e poshtë në gjithë gjatësinë
    /// (EC8-1 5.8.2(5)), forca lidhëse N = c·α·S·NEd (EC8-5 5.4.1.2, c = 0.3/0.4/0.6 për tokën B/C/D) e ndarë sipër/poshtë,
    /// momenti N·e i traut balancues (sipër, linear deri në 0) me prerjen V = N·e/(l − e); përmasat bw ≥ 25, h ≥ 40/50 cm.
    /// </summary>
    static void Ties(VkProject p, Urim r, List<Element> ties, List<Element> cols, Dictionary<string, (double M, double V, double E, P2 At)> strap, Dictionary<string, double> push, List<string>? log)
    {
        if (ties.Count == 0) return;
        int storeys = Math.Max(1, new LevelBook(p) is var bk && p.Towers is { Count: > 0 } tws ? tws.Max(t => bk.Of(t.Name).Count(l => l.Elev >= -100)) - 1 : p.Levels.Count(l => l.Elev >= -100) - 1);
        double hMin = storeys <= 3 ? 400 : 500;
        double alpha = r.SeismicAg;
        var bad = new List<string>();
        foreach (var t in ties)
        {
            if (t.MidasReq is null && t.Req is not null && !t.Req.Source.StartsWith("lidhës")) t.MidasReq = t.Req;
            var mid = t.MidasReq;
            double b = t.B > 0 ? t.B : 300, h = t.H > 0 ? t.H : 600;
            double d = h - p.Info.CoverFoundation - 8 - 10;
            double asMin = r.TieRhoMin * b * d;
            var ends = new[] { t.P1.XY, t.P2.XY };
            var nEnds = ends.Select(q => cols.Where(c => (Base(c).XY - q).Len < 400).Select(c => c.Req?.Foot ?? 0).DefaultIfEmpty(0).Max()).ToList();
            double nMean = nEnds.Where(x => x > 0).DefaultIfEmpty(0).Average();
            double nTie = Math.Max(r.TieCoef * alpha * r.SoilS * nMean, push.GetValueOrDefault(t.Id));   // edhe ajo që themeli nuk e mban me fërkim
            double asN = nTie * 1000 / r.Fyd;
            double[] top = { asN / 2, asN / 2, asN / 2 }, bot = { asN / 2, asN / 2, asN / 2 };
            double shear = 0;
            if (strap.TryGetValue(t.Id, out var st))
            {
                // M = N·e mbi themel, linear deri në 0 te kolona tjetër: M(l/2) = N·e·(l/2)/(l − e); V = N·e/(l − e)
                double l = (t.P2.XY - t.P1.XY).Len;
                double asM = st.M * 1e6 / (0.9 * d * r.Fyd);
                int i0 = (t.P1.XY - st.At).Len <= (t.P2.XY - st.At).Len ? 0 : 2;
                top[i0] += asM; top[1] += asM * Math.Min(1, l / 2 / Math.Max(l - st.E, 1));
                shear = st.V * 1000 / (0.9 * d * r.Fyd) * 1000;                    // mm²/m (cotθ = 1)
                double mu = st.M * 1e6 / (b * d * d * r.Of(t).Fcd);
                if (mu > 0.295) bad.Add($"{(t.Mark.Length > 0 ? t.Mark : t.Id)} si tra balancues (M = {st.M:0} kNm, μ = {mu:0.00} > 0.295)");
            }
            for (int i = 0; i < 3; i++) { top[i] = Math.Max(top[i], asMin); bot[i] = Math.Max(bot[i], asMin); }
            if (mid is { AsTop.Length: 3, AsBot.Length: 3 })
                for (int i = 0; i < 3; i++) { top[i] = Math.Max(top[i], mid.AsTop[i]); bot[i] = Math.Max(bot[i], mid.AsBot[i]); }
            t.Req = new Requirement
            {
                AsTop = top, AsBot = bot, AsShear = Math.Max(shear, mid?.AsShear ?? 0), NEd = nTie,
                Source = "lidhës" + (mid is not null ? " + MIDAS" : ""),
            };
            if (b < r.TieMinB - 1 || h < hMin - 1) bad.Add($"{(t.Mark.Length > 0 ? t.Mark : t.Id)} {Num.Cm(b)}x{Num.Cm(h)}");
        }
        log?.Add($"Trarët lidhës: {ties.Count} copë, ρ ≥ {Num.F(r.TieRhoMin * 100, "0.0")} % sipër e poshtë, N = {Num.F(r.TieCoef, "0.0")}·α·S·NEd (toka {r.GroundType}, α = {Num.F(alpha, "0.00")}).");
        if (bad.Count > 0) log?.Add($"Trarët lidhës nën minimumin bw ≥ {Num.Cm(r.TieMinB)} cm, h ≥ {Num.Cm(hMin)} cm (EC8-1 5.8.2): {string.Join(", ", bad.Distinct())}.");
    }
}
