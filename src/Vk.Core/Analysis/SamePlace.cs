namespace Vk.Core.Analysis;

/// <summary>
/// Kolona dhe trarë të modeluar dy herë në të njëjtin vend (një kopje mbi vete te Revit-i, ose dy vija mbi njëra-tjetrën te MIDAS-i): në fletë duken si një,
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

    static bool Same(Element a, Element b) => (a.P1.Near(b.P1) && a.P2.Near(b.P2) || a.P1.Near(b.P2) && a.P2.Near(b.P1)) && Bend(a) == Bend(b);
    static bool Near(this P3 a, P3 b) => Math.Abs(a.X - b.X) <= Tol && Math.Abs(a.Y - b.Y) <= Tol && Math.Abs(a.Z - b.Z) <= Tol;
    /// <summary>Dy trarë me hark midis të njëjtave skaje (një rrethi i plotë) nuk janë i njëjti tra.</summary>
    static (double, double) Bend(Element e) => e.Path is { Count: > 2 } q ? (Num.Round(q[q.Count / 2].X, 50), Num.Round(q[q.Count / 2].Y, 50)) : default;

    public static List<string> Warnings(VkProject p)
    {
        var res = new List<string>();
        foreach (var (cat, one, many) in new[] { (Cat.Column, "kolonë është", "kolona janë"), (Cat.Beam, "tra është", "trarë janë") })
        {
            var g = Find(p, cat); int extra = g.Sum(x => x.Count - 1); if (extra == 0) continue; const int few = 4;
            string Name(List<Element> x) => $"{Edit.PlanEdit.DefaultName(x[0])}{(x[0].BaseLevel.Length > 0 ? $" {x[0].BaseLevel}" : "")} (id {string.Join(" dhe ", x.Select(e => e.Id))})";
            res.Add($"{Pipeline.Warn}{extra} {(extra == 1 ? one : many)} në të njëjtin vend me një tjetër: {string.Join("; ", g.Take(few).Select(Name))}{(g.Count > few ? $"; dhe {g.Count - few} vende të tjera" : "")}. Hekuri dhe betoni i tyre numërohen dy herë: fshije të tepërtin te modeli ose te plani.");
        }
        return res;
    }
}
