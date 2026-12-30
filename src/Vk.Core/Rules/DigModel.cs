using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>Me çfarë mbrohet një anë e gropës.</summary>
public enum DigKind { Slope, Berms, Berlin, Secant, Tangent, Spaced, TwoRows, Diaphragm, SheetPile, Micropiles, Jet, Nails, Panels }

/// <summary>Çfarë e mban murin e gropës: asgjë (konsol), ankera në dhe, puntela mes dy anëve, soletat (top-down).</summary>
public enum DigHold { None, Anchors, Struts, Slabs }

/// <summary>
/// Dheu me vlera karakteristike: pesha (kN/m³), φ′ (°), c′ (kPa), Eoed (kPa), cu (kPa; 0 = i kullueshëm), ngjitja me trupin e ankerit (kPa).
/// Vlerat e listës janë të zakonshme për fazën e parë; te projekti zëvendësohen me ato të raportit gjeologjik.
/// </summary>
public sealed record DigSoil(string Name, double Gamma, double Phi, double C, double E, double Cu, double Bond)
{
    public static readonly DigSoil[] All =
    {
        new("mbushje", 18, 25, 0, 6000, 0, 50), new("argjilë e butë", 18, 20, 5, 3000, 25, 40), new("argjilë mesatare", 19, 22, 10, 8000, 60, 70),
        new("argjilë e ngurtë", 20, 24, 15, 20000, 120, 110), new("lym", 19, 26, 5, 8000, 0, 70), new("rërë e shkrifët", 18, 30, 0, 15000, 0, 90),
        new("rërë mesatare", 19, 33, 0, 35000, 0, 140), new("rërë e dendur", 20, 36, 0, 60000, 0, 190), new("zhavorr", 20, 37, 0, 80000, 0, 230),
        new("flish i tjetërsuar", 22, 28, 25, 60000, 0, 180), new("shkëmb i butë", 23, 35, 50, 200000, 0, 350),
    };
    public static DigSoil Of(string name) => All.FirstOrDefault(s => s.Name == name) ?? All.FirstOrDefault(s => name.Length > 2 && s.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) ?? All[3];
}

/// <summary>Një shtresë dheu nga lart: emri i listës, trashësia (mm; e fundit vazhdon poshtë) dhe vlerat e raportit gjeologjik kur jepen.</summary>
public sealed class DigLayer
{
    public string Soil { get; set; } = "argjilë e ngurtë";
    public double T { get; set; } = 3000;
    public double? Gamma { get; set; }
    public double? Phi { get; set; }
    public double? C { get; set; }
    public double? E { get; set; }
    [JsonIgnore] public DigSoil Values
    {
        get { var s = DigSoil.Of(Soil); return s with { Gamma = Gamma is > 8 and < 30 ? Gamma.Value : s.Gamma, Phi = Phi is > 5 and < 50 ? Phi.Value : s.Phi, C = C is >= 0 and < 500 ? C.Value : s.C, E = E is > 500 ? E.Value : s.E }; }
    }
    [JsonIgnore] public bool Own => Gamma is not null || Phi is not null || C is not null || E is not null;
    public DigLayer Copy() => (DigLayer)MemberwiseClone();
}

/// <summary>Mbrojtja e një ane të gropës (nga kulmi i te i + 1). 0 te përmasat = i zgjedh programi.</summary>
public sealed class DigSide
{
    public DigKind Kind { get; set; } = DigKind.Secant;
    public DigHold Hold { get; set; } = DigHold.None;
    /// <summary>Mbështetja e zgjedhur me dorë; null = programi vendos nëse duhen ankera.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DigHold? Held { get; set; }
    /// <summary>Përmasat i zgjedh programi dhe i ndryshon kur ndryshon thellësia, dheu ose rrethina; false = me dorë.</summary>
    public bool Auto { get; set; } = true;
    /// <summary>Diametri i pilotës, trashësia e diafragmës ose e betonit të spërkatur (mm).</summary>
    public double D { get; set; }
    /// <summary>Hapi mes pilotave fqinje, profileve ose gozhdëve (mm).</summary>
    public double Step { get; set; }
    /// <summary>Të kafshuara: sa pilota pa armim mes dy pilotave me armim (1 ose 2).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Plain { get; set; }
    /// <summary>Profili i çelikut (HEB240, PU18, Ø168x10); te pilotat e kafshuara profili vihet në vend të kafazit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Profile { get; set; }
    /// <summary>Gjatësia e murit nga toka (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Len { get; set; }
    /// <summary>Radhët e ankerave ose puntelave.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Rows { get; set; }
    /// <summary>Hapi horizontal i ankerave ose puntelave (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Along { get; set; }
    /// <summary>Pjerrësia e ankerit ose gozhdës nga horizontalja (°).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Tilt { get; set; }
    /// <summary>Shpati: horizontale për 1 vertikale (1 = 45°).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Ratio { get; set; }
    /// <summary>Shufrat e pilotës ose diafragmës me dorë, p.sh. "14Ø20".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Bars { get; set; }

    // ---- rrethina
    /// <summary>Ngarkesa mbi tokë te kjo anë (kN/m²): rruga, makineritë.</summary>
    public double Load { get; set; } = 10;
    /// <summary>Fqinji: largësia nga gropa (mm); negative = pa fqinj.</summary>
    public double Near { get; set; } = -1;
    public int NearFloors { get; set; } = 3;
    /// <summary>Thellësia e themelit të fqinjit nën tokë (mm).</summary>
    public double NearDepth { get; set; } = 1500;

    [JsonIgnore] public bool HasNear => Near >= 0 && NearFloors > 0;
    [JsonIgnore] public bool Open => Kind is DigKind.Slope or DigKind.Berms;
    /// <summary>Muri me pilota betoni.</summary>
    [JsonIgnore] public bool Piles => Kind is DigKind.Secant or DigKind.Tangent or DigKind.Spaced or DigKind.TwoRows;
    /// <summary>Muri i mban ujin jashtë.</summary>
    [JsonIgnore] public bool Tight => Kind is DigKind.Secant or DigKind.Diaphragm or DigKind.SheetPile or DigKind.Jet;
    /// <summary>Muri punon si tra i ngulur në dhe.</summary>
    [JsonIgnore] public bool Embedded => Kind is not (DigKind.Slope or DigKind.Berms or DigKind.Nails or DigKind.Panels);
    [JsonIgnore] public bool CanHold => Embedded;

    public DigSide Copy() => (DigSide)MemberwiseClone();
    /// <summary>Merr mbrojtjen e një ane tjetër, por mban rrethinën e vet (fqinjin, rrugën).</summary>
    public void Take(DigSide o) { var c = o.Copy(); (c.Load, c.Near, c.NearFloors, c.NearDepth) = (Load, Near, NearFloors, NearDepth); foreach (var p in typeof(DigSide).GetProperties().Where(p => p.CanWrite)) p.SetValue(this, p.GetValue(c)); }

    public static string NameOf(DigKind k) => k switch
    {
        DigKind.Slope => "shpat i lirë", DigKind.Berms => "shpat me berma", DigKind.Berlin => "berlinez", DigKind.Secant => "pilota të kafshuara", DigKind.Tangent => "pilota tangjente",
        DigKind.Spaced => "pilota me hapësirë", DigKind.TwoRows => "dy rreshta pilotash", DigKind.Diaphragm => "diafragmë", DigKind.SheetPile => "palankola", DigKind.Micropiles => "mikropilota",
        DigKind.Jet => "jet grouting", DigKind.Nails => "gozhdim toke", _ => "me parcela",
    };
    public static string NameOf(DigHold h) => h switch { DigHold.Anchors => "me ankera", DigHold.Struts => "me puntela", DigHold.Slabs => "top-down", _ => "konsol" };
}

/// <summary>
/// Gropa e gërmimit (moduli "Gërmimi"): kontura është faqja e brendshme e mbrojtjes, ku mbaron gërmimi; çdo anë ka mbrojtjen e vet. Ruhet te
/// shënimet e planit (<see cref="Drawing.PlanNotes.Digs"/>), nuk është pjesë e modelit të strukturës.
/// </summary>
public sealed class Dig
{
    public string Id { get; set; } = "";
    /// <summary>Kontura CCW, mm plani.</summary>
    public List<P2> P { get; set; } = new();
    /// <summary>Kuota e tokës dhe e fundit të gërmimit (mm).</summary>
    public double Ground { get; set; }
    public double Bottom { get; set; } = -4000;
    /// <summary>Kuota e ujit jashtë gropës (mm); null = pa ujë.</summary>
    public double? Water { get; set; }
    public List<DigLayer> Soil { get; set; } = new() { new DigLayer() };
    public List<DigSide> Sides { get; set; } = new();
    /// <summary>Vendi i punës mes radierit dhe mbrojtjes (mm) kur kontura del nga radieri.</summary>
    public double Space { get; set; } = 1200;
    /// <summary>Kontura ndjek radierin; false = e vizatuar ose e lëvizur me dorë.</summary>
    public bool FromRaft { get; set; }

    [JsonIgnore] public double H => Ground - Bottom;
    [JsonIgnore] public double Area => Math.Abs(Geo.Area(P));
    [JsonIgnore] public string Name => Id.Length > 1 ? "GROPA " + Id[1..] : "GROPA";
    /// <summary>Pse gropa nuk vlen; "" = në rregull.</summary>
    [JsonIgnore] public string Error => P.Count < 3 ? "gropa do të paktën tre anë" : Edit.PlanEdit.SelfCuts(P) ? "kontura e gropës pret vetveten" : H < 500 ? "gropa është më pak se 50 cm e thellë" : H > 30000 ? "gropa është më e thellë se 30 m" : "";

    public (P2 A, P2 B) Edge(int i) => (P[i], P[(i + 1) % P.Count]);
    /// <summary>Drejtimi jashtë gropës për anën i.</summary>
    public P2 Out(int i) { var (a, b) = Edge(i); return (b - a).Unit.Perp * -1; }
    /// <summary>Shtresat me thellësinë nga toka (m).</summary>
    public List<(double Z0, double Z1, DigSoil S)> Layers()
    {
        var res = new List<(double, double, DigSoil)>(); double z = 0; var l = Soil.Count > 0 ? Soil : new() { new DigLayer() };
        for (int i = 0; i < l.Count; i++) { double z1 = i == l.Count - 1 ? 1000 : z + Math.Max(0.1, l[i].T / 1000); res.Add((z, z1, l[i].Values)); z = z1; }
        return res;
    }

    /// <summary>Kontura CCW pa kulme të tepërta dhe një mbrojtje për çdo anë.</summary>
    public Dig Tidy(DigSide? like = null)
    {
        var old = P.Count == Sides.Count ? Enumerable.Range(0, P.Count).Select(i => (M: (P[i] + P[(i + 1) % P.Count]) / 2, S: Sides[i])).ToList() : new();
        P = Geo.Clean(P, 1); if (Geo.Area(P) < 0) P.Reverse();
        if (old.Count != P.Count || old.Count == 0 || Enumerable.Range(0, P.Count).Any(i => (old[i].M - (P[i] + P[(i + 1) % P.Count]) / 2).Len > 1))
        {
            var fresh = Enumerable.Range(0, P.Count).Select(i =>
            {
                var m = (P[i] + P[(i + 1) % P.Count]) / 2;
                return old.Count > 0 ? old.MinBy(o => (o.M - m).Len).S.Copy() : i < Sides.Count ? Sides[i] : (like ?? Sides.LastOrDefault() ?? new DigSide()).Copy();
            }).ToList();
            Sides = fresh;
        }
        return this;
    }

    /// <summary>Lëviz anën paralelisht me vetveten, s mm jashtë gropës; anët fqinje zgjaten ose shkurtohen.</summary>
    public void MoveEdge(int i, double s)
    {
        int n = P.Count, j = (i + 1) % n; P2 a = P[i], b = P[j], v = Out(i) * s, u = (b - a).Unit, prev = P[(i + n - 1) % n], next = P[(i + 2) % n];
        P2 At(P2 c, P2 other) { var e = (c - other).Unit; double k = e.Cross(u); var q = Math.Abs(k) < 0.17 ? c + v : c + e * (v.Cross(u) / k); return new P2(Math.Round(q.X, 1), Math.Round(q.Y, 1)); }
        (P[i], P[j]) = (At(a, prev), At(b, next));
    }

    /// <summary>Kontura e re me mbrojtjen e anës më të afërt të së vjetrës.</summary>
    public void Reshape(IReadOnlyList<P2> p)
    {
        var old = Enumerable.Range(0, P.Count).Select(i => (E: Edge(i), O: Out(i), S: Sides[i])).ToList(); P = p.ToList(); if (Geo.Area(P) < 0) P.Reverse();
        Sides = Enumerable.Range(0, P.Count).Select(i => { var (a, b) = Edge(i); var m = (a + b) / 2; var o = Out(i); return old.MinBy(x => Geo.DistToSeg(m, x.E.A, x.E.B) + 3000 * (1 - x.O.Dot(o))).S.Copy(); }).ToList();
    }

    /// <summary>Vendi më i ngushtë mes radierit dhe anës së gropës (mm); negative = radieri del jashtë; null = pa radier.</summary>
    public double? Room(VkProject p)
    {
        var f = Base(p).SelectMany(e => e.Outline.Select(q => q.XY)).ToList(); if (f.Count == 0 || P.Count < 3) return null;
        return Math.Round(f.Min(q => { double d = Enumerable.Range(0, P.Count).Min(i => Geo.DistToSeg(q, Edge(i).A, Edge(i).B)); return Geo.Inside(P, q) ? d : -d; }));
    }

    public Dig Copy() { var c = (Dig)MemberwiseClone(); c.P = P.ToList(); c.Soil = Soil.Select(s => s.Copy()).ToList(); c.Sides = Sides.Select(s => s.Copy()).ToList(); return c; }

    // ================================================================= nga radieri

    /// <summary>Radieri ose themelet nga ku del gropa: ato më të ulëtat; gropat e ashensorit nuk e thellojnë gjithë gërmimin.</summary>
    public static List<Element> Base(VkProject p)
    {
        var f = p.Of(Cat.Foundation).Where(e => e.Outline.Count >= 3 && !PileDesign.IsPile(e)).ToList();
        if (f.Count == 0 && p.Levels.Count > 0)
        {
            double z = p.Levels.Min(l => l.Elev);
            f = p.Of(Cat.Slab).Where(e => e.Outline.Count >= 3 && Math.Abs(e.Outline[0].Z - z) < 1500 && e.B >= 250).ToList();
        }
        if (f.Count == 0) return f;
        // kuota e pjesës më të madhe; pjesët e vogla më poshtë janë gropa ashensori
        double main = f.MaxBy(e => Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList())))!.Outline[0].Z;
        return f.Where(e => Math.Abs(e.Outline[0].Z - main) < 1500).ToList();
    }

    /// <summary>
    /// Gropa rreth radierit: kontura e tij e zgjeruar me vendin e punës, pa dhëmbëzime më të vogla se 1.5 m; fundi = nën betonin e varfër.
    /// Null kur modeli nuk ka themel.
    /// </summary>
    public static Dig? AroundRaft(VkProject p, Urim r, double? space = null)
    {
        var f = Base(p); if (f.Count == 0) return null; double sp = space ?? r.DigSpace;
        var loops = Region2.Union(f.Select(e => Region2.Of(e.Outline.Select(q => q.XY).ToList()))).Where(l => l.Count >= 3).ToList();
        if (loops.Count == 0) return null;
        // disa themele të veçuara: një gropë për të gjitha
        var outer = loops.Where(l => Geo.Area(l) > 0).ToList(); if (outer.Count == 0) outer = loops;
        double all = outer.Sum(l => Math.Abs(Geo.Area(l))); var big = outer.MaxBy(l => Math.Abs(Geo.Area(l)))!;
        var poly = Math.Abs(Geo.Area(big)) > 0.8 * all ? big : Box(Hull(outer.SelectMany(l => l)), p.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1).Select(g => (g.B - g.A).Unit));
        poly = Smooth(Geo.Clean(poly, 5)); if (Geo.Area(poly) < 0) poly.Reverse();
        poly = Smooth(Geo.Clean(Geo.Offset(poly, -sp), 5));
        double bottom = f.Min(e => e.Outline[0].Z - e.B) - r.DigLean;
        double ground = p.Levels.Count == 0 ? 0 : p.Levels.Select(l => l.Elev).Where(z => z > bottom + 1500).DefaultIfEmpty(0).MinBy(Math.Abs);
        return new Dig { P = poly.Select(q => new P2(Math.Round(q.X), Math.Round(q.Y))).ToList(), Ground = ground, Bottom = Math.Round(bottom / 10) * 10, Space = sp, FromRaft = true };
    }

    /// <summary>Heq dhëmbëzimet e vogla (nën 1.5 m) duke e çuar konturën vetëm jashtë: gropa nuk hyn kurrë te radieri.</summary>
    internal static List<P2> Smooth(List<P2> raw, double tol = 1500)
    {
        var p = raw.ToList(); if (Geo.Area(p) < 0) p.Reverse();
        for (int guard = 0; guard < 400 && p.Count > 4; guard++)
        {
            int n = p.Count, at = -1; double best = double.MaxValue; List<P2>? next = null;
            for (int i = 0; i < n; i++)
            {
                P2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n], d = p[(i + 2) % n];
                // kulm i futur: prerja e drejtë e mbush
                if ((b - a).Cross(c - b) < 0 && Math.Min((b - a).Len, (c - b).Len) < tol && Try(p.Where((_, k) => k != i).ToList(), out double g1) && g1 < best) { best = g1; at = i; next = p.Where((_, k) => k != i).ToList(); }
                // brinjë e shkurtër: fqinjët zgjaten deri sa takohen
                if ((c - b).Len < tol && Geo.Intersect(a, b, d, c, out _) is false && Meet(a, b, d, c) is { } x && (x - b).Len < 2 * tol && (x - c).Len < 2 * tol)
                {
                    var q = p.ToList(); q[i] = x; q.RemoveAt((i + 1) % n); if (Try(q, out double g2) && g2 < best) { best = g2; at = i; next = q; }
                }
                // kthesë pothuaj e drejtë
                if (Math.Abs((b - a).Unit.Cross((c - b).Unit)) < 0.05) { var q = p.Where((_, k) => k != i).ToList(); if (Try(q, out double g3, -0.002) && g3 < best) { best = g3; at = i; next = q; } }
            }
            if (at < 0 || next is null) break; p = next;
        }
        return p;
        bool Try(List<P2> q, out double gain, double loss = 0) { gain = Geo.Area(q) - Geo.Area(p); return q.Count >= 3 && gain >= Math.Min(-1, loss * Geo.Area(p)) && !Edit.PlanEdit.SelfCuts(q) && gain < 0.05 * Geo.Area(p) + 5e6; }
        static P2? Meet(P2 a, P2 b, P2 c, P2 d) { var u = b - a; var v = d - c; double k = u.Cross(v); if (Math.Abs(k) < 1e-6 * u.Len * v.Len) return null; double t = (c - a).Cross(v) / k; double s = (c - a).Cross(u) / k; return t >= 1 - 1e-9 && s >= 1 - 1e-9 ? a + u * t : null; }
    }

    /// <summary>
    /// Themele të veçuara dhe koka pilotash jo në një vijë: mbështjellja do të kishte anë pak të thyera, kurse gërmimi hapet drejt. Drejtkëndëshi (më parë
    /// sipas akseve) merret kur shton më pak se 15% gërmim; objektet në L ose me hark mbeten me mbështjelljen.
    /// </summary>
    internal static List<P2> Box(List<P2> hull, IEnumerable<P2> dirs)
    {
        if (hull.Count < 5) return hull; double area = Math.Abs(Geo.Area(hull));
        List<P2> Of(P2 u) { var v = u.Perp; double a = hull.Min(q => q.Dot(u)), b = hull.Max(q => q.Dot(u)), c = hull.Min(q => q.Dot(v)), d = hull.Max(q => q.Dot(v)); return new() { u * a + v * c, u * b + v * c, u * b + v * d, u * a + v * d }; }
        var axes = dirs.Select(Of).OrderBy(b => Math.Abs(Geo.Area(b))).FirstOrDefault(); if (axes is not null && Math.Abs(Geo.Area(axes)) <= 1.15 * area) return axes;
        var own = Enumerable.Range(0, hull.Count).Select(i => hull[(i + 1) % hull.Count] - hull[i]).Where(e => e.Len > 1000).Select(e => Of(e.Unit)).OrderBy(b => Math.Abs(Geo.Area(b))).FirstOrDefault();
        return own is not null && Math.Abs(Geo.Area(own)) <= 1.10 * area ? own : hull;
    }

    internal static List<P2> Hull(IEnumerable<P2> pts)
    {
        var s = pts.OrderBy(q => q.X).ThenBy(q => q.Y).ToList(); if (s.Count < 3) return s;
        List<P2> Half(IEnumerable<P2> l) { var h = new List<P2>(); foreach (var q in l) { while (h.Count > 1 && (h[^1] - h[^2]).Cross(q - h[^1]) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); } h.RemoveAt(h.Count - 1); return h; }
        return Half(s).Concat(Half(s.AsEnumerable().Reverse())).ToList();
    }
}
