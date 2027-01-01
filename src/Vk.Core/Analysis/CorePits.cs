using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Këmba e mureve dhe e kolonave mbi radier, dhe gropa e ashensorit kur modeli nuk e ka:
/// - muret (kolonat) që në model fillojnë brenda radierit (p.sh. te fundi i tij) merren nga faqja e sipërme: metri brenda
///   radierit nuk është kat më vete, ankerat zbresin nga aty në themel;
/// - kafazi që zbret nën faqen e sipërme ndërsa elementet e tjera qëndrojnë mbi radier tregon gropën: kur s'ka element
///   "GROPA…", supozohet një me dritën e kafazit, me fund te këmba e mureve dhe pllakë <see cref="Slab"/>, dhe lajmërohet;
/// - kafazi i ashensorit mbi radier pa gropë: vetëm paralajmërim (thellësinë e vendos projektuesi).
/// </summary>
public static class CorePits
{
    /// <summary>Shënimi te tipi i gropës që nuk është në model.</summary>
    public const string Tag = "(supozuar)";
    /// <summary>Trashësia e pllakës së gropës së supozuar (mm).</summary>
    public const double Slab = 500;
    const double Deepest = 3000;
    static readonly string[] LiftWords = { "ASHENS", "LIFT", "ELEV" };

    public static bool Supposed(Element e) => e.Type.EndsWith(Tag);

    sealed record Raft(Element E, List<P2> Poly, double Top, double H);

    public static void Normalize(VkProject p, List<string> log)
    {
        var rafts = p.Elements.Where(e => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Raft)
            .Select(e => new Raft(e, e.Outline.Select(q => q.XY).ToList(), e.Outline.Max(q => q.Z), e.B > 0 ? e.B : Urim.Default.DefaultFoundation)).ToList();
        if (rafts.Count == 0) return;
        ClearOpening(p, rafts, log);
        Raft? On(P2 c) => rafts.Where(x => Geo.Inside(x.Poly, c)).OrderByDescending(x => x.Top).FirstOrDefault();
        double Foot(Element e) => Math.Min(e.P1.Z, e.P2.Z);
        // vetëm elementet që e presin faqen e sipërme të radierit: këmba nën të, koka mbi të
        bool Through(Element e, Raft f, double depth) =>
            Foot(e) < f.Top - 50 && Foot(e) >= f.Top - depth - 50 && (e.Cat == Cat.Wall ? Foot(e) + e.H : Math.Max(e.P1.Z, e.P2.Z)) > f.Top + 300;

        var verticals = p.Elements.Where(e => e.Cat is Cat.Wall or Cat.Column && !PileDesign.IsPile(e))
            .Select(e => (E: e, F: On(e.Cat == Cat.Wall ? (e.P1.XY + e.P2.XY) * 0.5 : e.P1.XY))).Where(x => x.F is not null).ToList();
        if (!verticals.Any(x => Through(x.E, x.F!, Deepest)) && !verticals.Any(x => LiftWords.Any(w => x.E.Type.ToUpperInvariant().Contains(w)))) return;

        // vaska e pishinës nën radier nuk është kafaz: nuk supozohet gropë ashensori nën të
        var pools = p.Elements.Where(PoolDesign.IsPoolSlab).SelectMany(s => PoolDesign.WallsOf(p, s)).Select(w => w.Id).ToHashSet();
        var cores = Walls.Build(p, new Urim()).Cores.Where(a => !a.Stacks.SelectMany(s => s.Storeys).SelectMany(s => s.Els).All(e => pools.Contains(e.Id))).ToList();
        var pits = p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Pit).ToList();
        var inCore = cores.SelectMany(a => a.Stacks).SelectMany(s => s.Storeys).SelectMany(s => s.Els).Select(e => e.Id).ToHashSet();
        // këmbët e elementeve jashtë kafazeve: kur shumica fillojnë te fundi i radierit, kështu është modeluar projekti
        var rest = verticals.Where(x => !inCore.Contains(x.E.Id) && Math.Abs(Foot(x.E) - x.F!.Top) <= x.F.H + 50).ToList();
        bool allLow = rest.Count > 0 && rest.Count(x => Through(x.E, x.F!, x.F!.H)) * 2 > rest.Count;

        int n = 0;
        foreach (var a in cores)
        {
            var bases = a.Stacks.Where(s => s.Base.Z0 <= a.Stacks.Min(x => x.Base.Z0) + 300).ToList();
            var mid = bases.Select(s => s.At((s.U0 + s.U1) / 2)).Aggregate((x, y) => x + y) * (1.0 / bases.Count);
            if (On(mid) is not { } f) continue;
            if (pits.Any(g => Geo.Inside(g.Outline.Select(q => q.XY).ToList(), mid) || Cell(bases) is { } cp && Geo.Inside(cp.Poly, Geo.Centroid(g.Outline.Select(q => q.XY).ToList())))) continue;
            double zf = bases.Min(s => s.Base.Z0);
            bool lift = a.Stacks.SelectMany(s => s.Storeys).SelectMany(s => s.Els).Any(e => LiftWords.Any(w => (e.Type + " " + e.Mark).ToUpperInvariant().Contains(w)));
            string where = $"kafazi {(a.Stacks[0].Where.Length > 0 ? a.Stacks[0].Where : a.Mark)}";
            bool deep = zf <= f.Top - 300 && zf >= f.Top - Deepest && !allLow;
            var c = deep ? Cell(bases) : null;
            if (c is { } q)
            {
                p.Elements.Add(new Element
                {
                    Id = $"VKG{++n}", Cat = Cat.Foundation, Type = $"GROPA ASHENSORI {Num.Cm(Slab)} {Tag}", B = Slab,
                    Outline = q.Poly.Select(v => new P3(v.X, v.Y, zf)).ToList(),
                });
                log.Add($"KUJDES: {where} zbret deri te {Num.Level(zf)}, nën faqen e sipërme të radierit ({Num.Level(f.Top)}), por modeli nuk ka gropë. " +
                        $"U supozua gropa {Num.Cm(q.Bx)}×{Num.Cm(q.By)} cm me fund te {Num.Level(zf)} dhe pllakë {Num.Cm(Slab)} cm: konfirmo thellësinë dhe trashësinë ose modeloje në Revit.");
            }
            else if (deep || lift)
                log.Add($"KUJDES: {where} nuk ka gropë ashensori në model: radieri del i plotë nën të. Modelo gropën (soletë ose themel me emrin GROPA).");
        }

        // këmba te faqja e sipërme e radierit; te kafazi edhe kur zbret më poshtë se radieri (anësoret e gropës i jep gropa)
        int walls = 0, cols = 0; double lo = 0, top = 0;
        foreach (var (e, f) in verticals)
        {
            if (!Through(e, f!, inCore.Contains(e.Id) ? Deepest : f!.H)) continue;
            double dz = f!.Top - Foot(e); lo = Foot(e); top = f.Top;
            if (e.Cat == Cat.Wall)
            {
                e.P1 = new P3(e.P1.X, e.P1.Y, e.P1.Z + dz); e.P2 = new P3(e.P2.X, e.P2.Y, e.P2.Z + dz); e.H -= dz;
                foreach (var o in e.Openings) { o.Sill = Math.Max(0, o.Sill - dz); o.Head -= dz; }
                e.Openings.RemoveAll(o => o.Head <= 0);
                walls++;
            }
            else
            {
                // boshti i pjerrët pritet te kuota e re
                var (b, t) = e.P1.Z <= e.P2.Z ? (e.P1, e.P2) : (e.P2, e.P1);
                double k = dz / (t.Z - b.Z); var cut = new P3(b.X + (t.X - b.X) * k, b.Y + (t.Y - b.Y) * k, f.Top);
                if (e.P1.Z <= e.P2.Z) e.P1 = cut; else e.P2 = cut;
                cols++;
            }
        }
        if (walls + cols > 0)
            log.Add($"{(walls > 0 ? $"{walls} mure" : "")}{(walls > 0 && cols > 0 ? " dhe " : "")}{(cols > 0 ? $"{cols} kolona" : "")} fillonin brenda radierit " +
                    $"({Num.Level(lo)}): këmba u mor te faqja e sipërme ({Num.Level(top)}).");
    }

    /// <summary>
    /// Pllaka e gropës e modeluar me përmasat e jashtme, nën radier: hapja e radierit (ose, pa hapje, kafazi mbi të) jep dritën e
    /// gropës, pjesa rreth saj anësoret. Kudo tjetër konturi i gropës është drita e saj – pa këtë hapja dilte sa gjithë pllaka dhe muret e
    /// kafazit mbeteshin në ajër.
    /// </summary>
    static void ClearOpening(VkProject p, List<Raft> rafts, List<string> log)
    {
        List<Element>? cores = null;
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Pit))
        {
            var poly = Geo.Clean(e.Outline.Select(q => q.XY).ToList()); var c = Geo.Centroid(poly); double zf = e.Outline.Max(q => q.Z);
            if (rafts.Where(x => Geo.Inside(x.Poly, c) && x.Top > zf + 100).OrderBy(x => x.Top).FirstOrDefault() is not { } f) continue;
            double ang = PitDesign.Turn(poly); var ob = Geo.BoundsOf(poly.Select(q => q.Rot(-ang)).ToList());
            var holes = f.E.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).Where(h => Geo.Inside(poly, Geo.Centroid(h))).ToList();
            string from = "hapja e radierit";
            if (holes.Count == 0)
            {
                // radieri pa hapje: faqet e brendshme të mureve të kafazit që qëndrojnë mbi pllakën e gropës
                cores ??= p.Of(Cat.Wall).Where(w => (w.P2.XY - w.P1.XY).Len > 500).ToList();
                var on = cores.Where(w => Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - f.Top) <= Deepest && Geo.Inside(poly, w.P1.XY) && Geo.Inside(poly, w.P2.XY)).ToList();
                if (on.Count < 3 || Cell(on.Select(w => (A: w.P1.XY, B: w.P2.XY, T: w.B)).ToList()) is not { } cell) continue;
                holes.Add(cell.Poly); from = "drita e kafazit";
            }
            var hb = Geo.BoundsOf(holes.SelectMany(h => h).Select(q => q.Rot(-ang)).ToList());
            var side = new[] { hb.MinX - ob.MinX, ob.MaxX - hb.MaxX, hb.MinY - ob.MinY, ob.MaxY - hb.MaxY };
            if (side.Min() < 100 || holes.Sum(h => Math.Abs(Geo.Area(h))) < 0.6 * hb.W * hb.H) continue;       // konturi është vetë drita
            e.Outline = new[] { new P2(hb.MinX, hb.MinY), new P2(hb.MaxX, hb.MinY), new P2(hb.MaxX, hb.MaxY), new P2(hb.MinX, hb.MaxY) }
                .Select(q => q.Rot(ang)).Select(q => new P3(q.X, q.Y, zf)).ToList();
            e.H = Num.Round(side.Average(), 10);
            log.Add($"Gropa e ashensorit te {GridRef.Label(p, c, 1e9)}: pllaka {Num.Cm(ob.W)}×{Num.Cm(ob.H)} cm është fundi me anësoret; drita e gropës {Num.Cm(hb.W)}×{Num.Cm(hb.H)} cm u mor nga {from}, anësoret {Num.Cm(e.H)} cm.");
        }
    }

    /// <summary>
    /// Drita e kafazit te këmba: katërkëndëshi më i madh i mbyllur nga mure në të katër anët (muret ndarëse mbeten brenda,
    /// muret e lidhura jashtë tij nuk numërohen), te boshtet e murit më të gjatë – kafazi mund të jetë me kënd në plan. Null kur
    /// kafazi është i hapur në një anë.
    /// </summary>
    static (List<P2> Poly, double Bx, double By)? Cell(List<WallStack> stacks) => Cell(stacks.Select(s => (A: s.At(s.Base.U0, s.Base.Off), B: s.At(s.Base.U1, s.Base.Off), T: s.Base.T)).ToList());

    static (List<P2> Poly, double Bx, double By)? Cell(List<(P2 A, P2 B, double T)> segs)
    {
        if (segs.Count == 0) return null;
        var main = segs.OrderByDescending(s => (s.B - s.A).Len).First(); double ang = Turn(main.A, main.B);
        (List<P2> Poly, double Bx, double By, double Area)? best = null;
        foreach (var c in Quads(segs, ang)) if (best is not { } b || c.Area > b.Area) best = c;
        return best is { } q ? (q.Poly, q.Bx, q.By) : null;
    }

    static double Turn(P2 a, P2 b) { var d = b - a; double ang = Math.Atan2(d.Y, d.X); ang -= Math.Round(ang / (Math.PI / 2)) * Math.PI / 2; return Math.Abs(ang) < 1e-3 ? 0 : ang; }

    /// <summary>Dritat e të gjithë katërkëndëshave të mbyllur nga këto mure, në çdo drejtim të tyre.</summary>
    internal static List<List<P2>> Cells(List<(P2 A, P2 B, double T)> segs)
    {
        var angs = new List<double>(); foreach (var s in segs) { double a = Turn(s.A, s.B); if (!angs.Any(x => Math.Abs(x - a) < 2e-3 || Math.PI / 2 - Math.Abs(x - a) < 2e-3)) angs.Add(a); }
        return angs.SelectMany(a => Quads(segs, a)).Select(c => c.Poly).ToList();
    }

    static IEnumerable<(List<P2> Poly, double Bx, double By, double Area)> Quads(List<(P2 A, P2 B, double T)> segs, double ang)
    {
        if (ang != 0) segs = segs.Select(s => (A: s.A.Rot(-ang), B: s.B.Rot(-ang), s.T)).ToList();
        var vs = segs.Where(s => Math.Abs(s.A.X - s.B.X) < 5).Select(s => (At: s.A.X, Lo: Math.Min(s.A.Y, s.B.Y), Hi: Math.Max(s.A.Y, s.B.Y), s.T)).ToList();
        var hs = segs.Where(s => Math.Abs(s.A.Y - s.B.Y) < 5).Select(s => (At: s.A.Y, Lo: Math.Min(s.A.X, s.B.X), Hi: Math.Max(s.A.X, s.B.X), s.T)).ToList();
        // ana e mbyllur: muret në atë vijë e mbulojnë gjatësinë e saj (pa gjysmat e trashësive te qoshet)
        static bool Covers(List<(double At, double Lo, double Hi, double T)> l, double at, double lo, double hi)
        {
            double got = l.Where(s => Math.Abs(s.At - at) < 50).Sum(s => Math.Max(0, Math.Min(s.Hi, hi) - Math.Max(s.Lo, lo)));
            return got >= 0.85 * (hi - lo);
        }
        foreach (var l in vs) foreach (var r in vs.Where(v => v.At > l.At + 1000))
            foreach (var b in hs) foreach (var t in hs.Where(h => h.At > b.At + 1000))
            {
                double ar = (r.At - l.At) * (t.At - b.At);
                if (ar > 60e6) continue;
                if (!Covers(vs, l.At, b.At, t.At) || !Covers(vs, r.At, b.At, t.At) || !Covers(hs, b.At, l.At, r.At) || !Covers(hs, t.At, l.At, r.At)) continue;
                double x0 = l.At + l.T / 2, y0 = b.At + b.T / 2, x1 = r.At - r.T / 2, y1 = t.At - t.T / 2; var poly = new List<P2> { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };
                yield return (ang == 0 ? poly : poly.Select(v => v.Rot(ang)).ToList(), x1 - x0, y1 - y0, ar);
            }
    }
}
