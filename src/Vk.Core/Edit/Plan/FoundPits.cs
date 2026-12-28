using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Gropa e ashensorit që vizatohet (mm): thellësia nga faqja e radierit, fundi dhe anësoret; 0 = dalin vetë, sa trashësia e radierit.</summary>
public sealed record PitSpec(double Depth = 1400, double H = 0, double Wall = 0);

/// <summary>Pusi i mbyllur nga mure në këmbën e tyre: drita e tij në plan dhe muret rreth e qark.</summary>
public sealed record LiftWell(List<P2> Poly, List<Element> Walls)
{
    public double Area => Math.Abs(Geo.Area(Poly));
    /// <summary>"180×200" (cm), përgjatë mureve.</summary>
    public string Size { get { double a = PitDesign.Turn(Poly); var b = Geo.BoundsOf(Poly.Select(q => q.Rot(-a)).ToList()); return $"{Num.Cm(b.W)}×{Num.Cm(b.H)}"; } }
}

/// <summary>Një gropë e propozuar: drita, kuotat, trashësitë që dalin, ç'e pengon dhe armimi i fletës K-TH.</summary>
public sealed class PitPlan
{
    public List<P2> Poly { get; init; } = new();
    /// <summary>Kontura e jashtme, me anësoret.</summary>
    public List<P2> Outer { get; init; } = new();
    public PitSpec Spec { get; init; } = new();
    public Element? Raft { get; init; }
    /// <summary>Faqja e radierit dhe fundi i gropës.</summary>
    public double Z0 { get; init; }
    public double Zf => Z0 - Spec.Depth;
    public double H { get; init; }
    public double Wall { get; init; }
    public double Bx { get; init; }
    public double By { get; init; }
    /// <summary>"kafazi", "dy cepa".</summary>
    public string From { get; init; } = "";
    /// <summary>Muret e kafazit mbi gropë; bosh kur gropa nuk është nën një kafaz.</summary>
    public List<Element> Walls { get; init; } = new();
    public string Bad { get; init; } = "";
    /// <summary>Pilotat nën gropë, koka e të cilave del mbi fundin e saj, dhe a ulen vetë kur gropa vendoset.</summary>
    public int Piles { get; init; }
    public bool New { get; init; }
    public double PileHead { get; init; }
    /// <summary>Armimi si te fleta K-TH; null = radieri po llogaritet ende.</summary>
    public PitDesign? Design { get; set; }
    public bool Ok => Bad.Length == 0 && Design is not { Fail: true };
    /// <summary>"180×180 cm".</summary>
    public string Size => $"{Num.Cm(Bx)}×{Num.Cm(By)}";
    /// <summary>Betoni nën radier: fundi dhe anësoret deri te faqja e poshtme e tij.</summary>
    public double Volume { get { double hr = Raft?.B ?? 0; return Math.Abs(Geo.Area(Outer)) * Math.Max(0, Spec.Depth + H - hr) - Math.Abs(Geo.Area(Poly)) * Math.Max(0, Spec.Depth - hr); } }
}

public static partial class FoundDraw
{
    /// <summary>Pusi më i madh që merret si gropë (mm²): tre ashensorë në një rresht.</summary>
    const double WellMax = 25e6;

    /// <summary>
    /// Puset e mbyllura nga muret që nisin në këtë kuotë, pa ato që kanë shkallë brenda. Dy ashensorë me mur ndarës dalin edhe si një pus
    /// i përbashkët, edhe secili më vete; muri ndarës vazhdon poshtë deri te fundi (<see cref="PitDesign.Dividers"/>).
    /// </summary>
    public static List<LiftWell> Wells(VkProject p, double z)
    {
        var walls = WallFeet(p, z).Where(w => w.Path is null && (w.P2.XY - w.P1.XY).Len > 500).ToList(); var res = new List<LiftWell>(); if (walls.Count < 4) return res;
        var stairs = p.Of(Cat.Stair).Where(s => s.Outline.Count > 2 && Math.Max(s.P1.Z, s.P2.Z) > z - 100 && Math.Min(s.P1.Z, s.P2.Z) < z + 4000).Select(s => Geo.Centroid(s.Outline.Select(q => q.XY).ToList())).ToList();
        foreach (var c in CorePits.Cells(walls.Select(w => (w.P1.XY, w.P2.XY, w.B)).ToList()))
        {
            if (Math.Abs(Geo.Area(c)) > WellMax || stairs.Any(q => Geo.Inside(c, q))) continue; var mine = walls.Where(w => Around(c, w)).ToList(); if (mine.Count > 0) res.Add(new LiftWell(c, mine));
        }
        return res;
    }

    /// <summary>Muri mbyll një anë të pusit: ecën përgjatë saj, me faqen e brendshme te drita.</summary>
    static bool Around(IReadOnlyList<P2> c, Element w) => Enumerable.Range(0, c.Count).Any(i => Side(c, i, w));

    static bool Side(IReadOnlyList<P2> c, int i, Element w)
    {
        P2 a = w.P1.XY, b = w.P2.XY, u = (b - a).Unit, s = c[i], e = c[(i + 1) % c.Count], v = (e - s).Unit; if (Math.Abs(v.X * u.Y - v.Y * u.X) > 0.01 || Math.Abs(Math.Abs((a - s).Dot(v.Perp)) - w.B / 2) > 30) return false;
        double t0 = Math.Min((a - s).Dot(v), (b - s).Dot(v)), t1 = Math.Max((a - s).Dot(v), (b - s).Dot(v)); return Math.Min(t1, (e - s).Len) - Math.Max(t0, 0) > 300;
    }

    /// <summary>Gropat e vizatuara me radierin mbi to në këtë kuotë.</summary>
    public static IEnumerable<Element> Pits(VkProject p) => p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Pit);

    /// <summary>Radieri mbi këtë pikë, me faqen e sipërme te kuota e themelit.</summary>
    public static Element? RaftAt(VkProject p, P2 q, double z) => Plates(p).Where(f => PlanSheet.KindOf(f) == SlabKind.Raft && Math.Abs(f.Outline.Max(o => o.Z) - z) <= 300 && Geo.Inside(f.Outline.Select(o => o.XY).ToList(), q)).OrderByDescending(f => f.Outline.Max(o => o.Z)).FirstOrDefault();

    static List<P2> RaftPoly(Element f) => f.Outline.Select(q => q.XY).ToList();

    /// <summary>Gropa me këtë dritë: trashësitë, ç'e pengon dhe armimi i fundit dhe i anësoreve si te fleta K-TH.</summary>
    /// <param name="own">Gropa që po ndryshohet.</param>
    /// <param name="des">Projektimi i radierit: hekuri dhe presioni i tij hyjnë te gropa. Pa të armimi mungon (po llogaritet).</param>
    public static PitPlan Pit(VkProject p, Urim r, FootLoads n, IReadOnlyList<P2> light, PitSpec s, double z, string from, IReadOnlyList<Element>? walls = null, Element? own = null, IReadOnlyList<SlabFloorDesign>? des = null)
    {
        r = r.For(p.Info); var poly = Geo.Clean(light.ToList()); if (Geo.Area(poly) < 0) poly.Reverse(); var c = Geo.Centroid(poly); double ang = PitDesign.Turn(poly); var bb = Geo.BoundsOf(poly.Select(q => q.Rot(-ang)).ToList());
        var raft = RaftAt(p, c, z); double hr = raft is null ? 0 : raft.B > 0 ? raft.B : r.DefaultFoundation, z0 = raft?.Outline.Max(q => q.Z) ?? z, h = s.H > 0 ? s.H : Math.Max(hr, r.DefaultFoundation), tw = s.Wall > 0 ? s.Wall : r.PitWall > 0 ? r.PitWall : h;
        var outer = Geo.Offset(poly, -tw); string bad = ""; void Bad(string why) { if (bad.Length == 0) bad = why; }
        if (raft is null) Bad("këtu nuk ka radier: vizatoje më parë");
        if (Math.Min(bb.W, bb.H) < 1000) Bad($"drita {Num.Cm(bb.W)}×{Num.Cm(bb.H)} cm është më e vogël se 100 cm"); if (s.Depth < 300) Bad("thellësia duhet të paktën 30 cm");
        if (raft is not null)
        {
            var rp = RaftPoly(raft); if (outer.Any(q => !Geo.Inside(rp, q) && Geo.DistToPoly(rp, q) > 10)) Bad("anësorja del jashtë radierit: zgjate radierin");
            var col = Feet(p, z).FirstOrDefault(k => Geo.Inside(poly, Base(k).XY) || PlanEl.Outline(k).Any(q => Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) > 20)); if (col is not null) Bad($"kolona {GridRef.Label(p, Base(col).XY)} bie brenda gropës");
            var hit = WallFeet(p, z).FirstOrDefault(w => Within(poly, w)); if (hit is not null) Bad("një mur mbaron brenda gropës: muri ndarës duhet të shkojë nga njëra faqe te tjetra");
            var near = Pits(p).FirstOrDefault(g => g.Id != own?.Id && Region2.Area(Region2.And(new[] { Region2.Of(outer) }, new[] { Region2.Of(g.Outline.Select(q => q.XY).ToList()) })) > 1e4); if (near is not null) Bad($"mbivendoset me gropën {PitDesign.Marks(p, r).GetValueOrDefault(near.Id, near.Mark)}");
        }
        PitDesign? d = null; if (des is not null && raft is not null && Math.Min(bb.W, bb.H) >= 300 && s.Depth >= 100) try { d = Bars(p, r, own, poly, s, z0, h, tw, des); } catch (Exception x) when (x is InvalidOperationException or ArgumentException or NullReferenceException) { Bad(x.Message); }
        int piles = p.Of(Cat.Foundation).Count(x => PileDesign.IsPile(x) && Geo.Inside(outer, x.P2.XY) && x.P2.Z > z0 - s.Depth - h + r.PileEmbed + 20);
        return new PitPlan { Poly = poly, Outer = outer, Spec = s, Raft = raft, Z0 = z0, H = h, Wall = tw, Bx = bb.W, By = bb.H, From = from, Walls = (walls ?? Array.Empty<Element>()).ToList(), Bad = bad, Piles = piles, New = own is null, PileHead = z0 - s.Depth - h + r.PileEmbed, Design = d };
    }

    /// <summary>Po ai projektim si te fleta K-TH, para se gropa të vendoset: projekti me gropën e re në vend të asaj që ndryshohet.</summary>
    static PitDesign? Bars(VkProject p, Urim r, Element? own, List<P2> poly, PitSpec s, double z0, double h, double tw, IReadOnlyList<SlabFloorDesign> des)
    {
        string id = own?.Id ?? "prova"; var q = new VkProject { Info = p.Info, Levels = p.Levels, Grids = p.Grids, Manual = p.Manual }; q.Elements.AddRange(p.Elements.Where(e => e != own)); var g = PitElement(id, poly, s, z0, h, tw); g.Mark = own?.Mark ?? ""; q.Elements.Add(g);
        return PitDesign.Run(q, r, null, des).FirstOrDefault(x => x.Ids.Contains(id));
    }

    /// <summary>Muri hyn te drita e gropës pa e ndarë nga njëra faqe te tjetra.</summary>
    static bool Within(List<P2> poly, Element w)
    {
        if (w.Path is not null) return false; P2 a = w.P1.XY, b = w.P2.XY, u = (b - a).Unit; double len = (b - a).Len, on = 0; const double step = 100; for (double t = step / 2; t < len; t += step) { var q = a + u * t; if (Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) > w.B / 2 + 40) on += step; } if (on < 300) return false;
        bool End(P2 q) => Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) > 60; return End(a) || End(b);
    }

    /// <summary>Elementi i gropës, me tipin që njohin planet, fletët K-TH dhe analiza.</summary>
    public static Element PitElement(string id, IReadOnlyList<P2> poly, PitSpec s, double z0, double h, double wall) =>
        new() { Id = id, Cat = Cat.Foundation, Type = $"GROPA ASHENSORI {Num.Cm(h)}", B = h, H = wall, Outline = poly.Select(q => At(q, z0 - s.Depth)).ToList() };

    /// <summary>Përmasat e një grope të vizatuar.</summary>
    public static PitSpec SpecOf(VkProject p, Element pit)
    {
        double zf = pit.Outline.Max(q => q.Z); var c = Geo.Centroid(pit.Outline.Select(q => q.XY).ToList()); var raft = Plates(p).Where(f => PlanSheet.KindOf(f) == SlabKind.Raft && f.Outline.Max(o => o.Z) > zf + 100 && Geo.Inside(RaftPoly(f), c)).OrderBy(f => f.Outline.Max(o => o.Z)).FirstOrDefault();
        return new PitSpec(raft is null ? 1400 : Math.Round(raft.Outline.Max(o => o.Z) - zf, 1), pit.B, pit.H);
    }

    /// <summary>Gropat që ndjekin këto elemente: të gjitha muret rreth tyre janë mes tyre, dhe vetë gropa jo.</summary>
    public static List<string> PitsWith(VkProject p, IReadOnlyCollection<string> ids, double z)
    {
        var set = ids.ToHashSet(); if (!p.Of(Cat.Wall).Any(w => set.Contains(w.Id))) return new(); var res = new List<string>(); var walls = WallFeet(p, z);
        foreach (var g in Pits(p).Where(g => !set.Contains(g.Id)))
        {
            var poly = Geo.Clean(g.Outline.Select(q => q.XY).ToList()); var on = walls.Where(w => w.Path is null && Around(poly, w)).ToList();
            if (on.All(w => set.Contains(w.Id)) && Enumerable.Range(0, poly.Count).All(i => on.Any(w => Side(poly, i, w)))) res.Add(g.Id);
        }
        return res;
    }
}
