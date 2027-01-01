namespace Vk.Core.Analysis;

/// <summary>
/// Kolona, trarë, mure dhe soleta të modeluara dy herë në të njëjtin vend (një kopje mbi vete te Revit-i, ose dy vija mbi njëra-tjetrën te MIDAS-i): në fletë duken si një,
/// por hekuri, betoni dhe copat numërohen dy herë. Nuk hiqet asgjë: përdoruesi e di cila është e tepërta.
/// </summary>
public static class SamePlace
{
    /// <summary>Sa larg mund të jenë skajet (mm) që dy elemente të jenë i njëjti vend.</summary>
    const double Tol = 20;

    /// <summary>Elementet që qëndrojnë bashkë, çdo grup në radhën e modelit (i pari është ai që mbetet, të tjerët janë të tepërt).</summary>
    public static List<List<Element>> Find(VkProject p, Cat cat)
    {
        var l = p.Of(cat).Where(e => !e.P1.Near(e.P2)).Select((e, i) => (E: e, I: i, X: (e.P1.X + e.P2.X) / 2)).OrderBy(x => x.X).ToList(); var of = new Dictionary<Element, List<(Element E, int I)>>();
        for (int i = 0; i < l.Count; i++)
        {
            if (!of.TryGetValue(l[i].E, out var g)) of[l[i].E] = g = new() { (l[i].E, l[i].I) };
            for (int j = i + 1; j < l.Count && l[j].X - l[i].X <= Tol; j++) if (!of.ContainsKey(l[j].E) && Same(l[i].E, l[j].E)) { g.Add((l[j].E, l[j].I)); of[l[j].E] = g; }
        }
        return of.Values.Distinct().Where(g => g.Count > 1).Select(g => g.OrderBy(x => x.I).Select(x => x.E).ToList()).ToList();
    }

    static bool Same(Element a, Element b) => (a.P1.Near(b.P1) && a.P2.Near(b.P2) || a.P1.Near(b.P2) && a.P2.Near(b.P1) || Upright(a, b)) && Bend(a) == Bend(b);
    /// <summary>Kolona ose mure në të njëjtin vend në plan, që në lartësi mbulojnë njëra-tjetrën (njëra kalon disa kate, tjetra vetëm një prej tyre).</summary>
    static bool Upright(Element a, Element b)
    {
        if (a.Cat != b.Cat || a.Cat is not (Cat.Column or Cat.Wall) || !(Flat(a.P1, b.P1) && Flat(a.P2, b.P2) || Flat(a.P1, b.P2) && Flat(a.P2, b.P1))) return false;
        var (a0, a1) = Span(a); var (b0, b1) = Span(b); double both = Math.Min(a1, b1) - Math.Max(a0, b0); return both > 300 && both > Math.Min(a1 - a0, b1 - b0) / 2;
        static bool Flat(P3 p, P3 q) => Math.Abs(p.X - q.X) <= Tol && Math.Abs(p.Y - q.Y) <= Tol;
        static (double, double) Span(Element e) => e.Cat == Cat.Wall ? (Math.Min(e.P1.Z, e.P2.Z), Math.Min(e.P1.Z, e.P2.Z) + e.H) : (Math.Min(e.P1.Z, e.P2.Z), Math.Max(e.P1.Z, e.P2.Z));
    }
    static bool Near(this P3 a, P3 b) => Math.Abs(a.X - b.X) <= Tol && Math.Abs(a.Y - b.Y) <= Tol && Math.Abs(a.Z - b.Z) <= Tol;
    /// <summary>Dy trarë me hark midis të njëjtave skaje (një rrethi i plotë) nuk janë i njëjti tra.</summary>
    static (double, double) Bend(Element e) => e.Path is { Count: > 2 } q ? (Num.Round(q[q.Count / 2].X, 50), Num.Round(q[q.Count / 2].Y, 50)) : default;

    /// <summary>Soletat e së njëjtës kuotë që mbulojnë njëra-tjetrën (vrimat nuk numërohen), me sipërfaqen e përbashkët (mm²). <paramref name="only"/>: vetëm çiftet me një prej këtyre.</summary>
    public static List<(Element A, Element B, double Common)> Slabs(VkProject p, IReadOnlySet<string>? only = null)
    {
        const double Zone = 50, Least = 1e6; var res = new List<(Element, Element, double)>();
        var l = p.Of(Cat.Slab).Where(e => e.Outline.Count > 2 && e.Role.Length == 0).Select(e => (E: e, Z: e.Outline.Max(q => q.Z), Box: Geo.BoundsOf(e.Outline.Select(q => q.XY)))).ToList();
        Region2.Set Of(Element e) => Region2.Of(e.Holes.Where(h => h.Count > 2).Append(e.Outline).Select(q => (IReadOnlyList<P2>)q.Select(x => x.XY).ToList()));
        double Whole(Element e) => Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList()));
        for (int i = 0; i < l.Count; i++)
            for (int j = i + 1; j < l.Count; j++)
            {
                if (Math.Abs(l[i].Z - l[j].Z) > Zone || only is not null && !only.Contains(l[i].E.Id) && !only.Contains(l[j].E.Id)) continue; var (a, b) = (l[i].Box, l[j].Box);
                double w = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX), h = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY); if (w <= 0 || h <= 0 || w * h < Least) continue;
                var (u, v) = (Of(l[i].E), Of(l[j].E)); double both = Region2.Area(Region2.And(new[] { u }, new[] { v })); if (both < Least) continue;
                if (both >= 0.2 * Math.Min(Whole(l[i].E), Whole(l[j].E))) res.Add((l[i].E, l[j].E, both));
            }
        return res;
    }

    public static List<string> Warnings(VkProject p)
    {
        var res = new List<string>();
        if (Slabs(p) is { Count: > 0 } two)
        {
            const int few = 4; string Of(Element e) => $"{(e.Mark.Length > 0 ? e.Mark : e.Type)} (id {e.Id})";
            res.Add($"{Pipeline.Warn}{(two.Count == 1 ? "dy soleta mbulojnë njëra-tjetrën" : $"në {two.Count} vende dy soleta mbulojnë njëra-tjetrën")}: " +
                    string.Join("; ", two.Take(few).Select(x => $"{Of(x.A)} dhe {Of(x.B)} në {Num.Level(x.A.Outline.Max(q => q.Z))}, {Num.F(x.Common / 1e6, "0.0")} m²")) + (two.Count > few ? $"; dhe {two.Count - few} vende të tjera" : "") +
                    ". Pesha, hekuri dhe betoni aty numërohen dy herë: fshije njërën te plani.");
        }
        foreach (var (cat, one, many) in new[] { (Cat.Column, "kolonë është", "kolona janë"), (Cat.Beam, "tra është", "trarë janë"), (Cat.Wall, "mur është", "mure janë") })
        {
            var g = Find(p, cat); int extra = g.Sum(x => x.Count - 1); if (extra == 0) continue; const int few = 4;
            string Name(List<Element> x) => $"{Edit.PlanEdit.DefaultName(x[0])}{(x[0].BaseLevel.Length > 0 ? $" {x[0].BaseLevel}" : "")} (id {string.Join(" dhe ", x.Select(e => e.Id))})";
            res.Add($"{Pipeline.Warn}{extra} {(extra == 1 ? one : many)} në të njëjtin vend me një tjetër: {string.Join("; ", g.Take(few).Select(Name))}{(g.Count > few ? $"; dhe {g.Count - few} vende të tjera" : "")}. Hekuri dhe betoni i tyre numërohen dy herë: fshije të tepërtin te modeli ose te plani.");
        }
        return res;
    }
}
