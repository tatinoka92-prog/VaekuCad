namespace Vk.Core.Analysis;

/// <summary>Emërtimi i pozicionit sipas akseve: "B/3" (aksi me shkronjë / aksi me numër).</summary>
public static class GridRef
{
    /// <summary>
    /// Shkronja / numri i akseve ku bie pika: "D/2" (deri <paramref name="tol"/> mm larg aksit), "D–E/2" ndërmjet dy akseve,
    /// "A−1.20/2" jashtë aksit të fundit (m). Akset harkore maten nga qendra e tyre. <paramref name="exact"/>: largësia nga aksi më i
    /// afërt shkruhet gjithmonë ("D+1.35/2"), kur dy kolona do të merrnin të njëjtin emër.
    /// </summary>
    public static string Label(VkProject p, P2 at, double tol = 600, bool exact = false)
    {
        var fams = Families(p, at);
        var parts = new List<string>();
        foreach (var fam in fams)
        {
            var l = fam.Any(x => x.Covers) ? fam.Where(x => x.Covers).ToList() : fam;
            var near = l.OrderBy(x => Math.Abs(x.T)).First();
            if (exact) { parts.Add(near.Name + (Math.Abs(near.T) < 50 ? "" : Off(l, near))); continue; }
            if (Math.Abs(near.T) <= tol) { parts.Add(near.Name); continue; }
            var lo = l.Where(x => x.T >= 0).OrderBy(x => x.T).FirstOrDefault();
            var hi = l.Where(x => x.T < 0).OrderByDescending(x => x.T).FirstOrDefault();
            if (lo.Name is null || hi.Name is null) { parts.Add(near.Name + Off(l, near)); continue; }
            var pair = new[] { lo.Name, hi.Name }.OrderBy(x => x, NaturalComparer.Instance).ToArray();
            parts.Add($"{pair[0]}–{pair[1]}");
        }
        return parts.Count == 0 ? $"x={at.X / 1000:0.00}, y={at.Y / 1000:0.00}" : string.Join("/", parts);
    }

    /// <summary>Largësia nga aksi: "+" drejt aksit që vjen pas në renditje, "−" drejt atij përpara.</summary>
    static string Off(List<(string Name, double T, bool Covers)> l, (string Name, double T, bool Covers) near)
    {
        var o = l.OrderBy(x => x.Name, NaturalComparer.Instance).ToList();
        // T zvogëlohet nga aksi i parë te i fundit (ose anasjelltas): drejtimi i rritjes së emrave
        double grow = o.Count < 2 ? 1 : Math.Sign(o[0].T - o[^1].T);
        return $"{(near.T * grow >= 0 ? "+" : "−")}{(Math.Abs(near.T) / 1000).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Dy familjet e akseve me largësinë me shenjë të pikës nga secili: shkronjat, pastaj numrat; kur emrat nuk i ndajnë, sipas drejtimit.
    /// Covers = vija e aksit arrin deri te pika (akset e një krahu tjetër të ndërtesës nuk numërohen kur ka të afërta).
    /// </summary>
    static List<List<(string Name, double T, bool Covers)>> Families(VkProject p, P2 at)
    {
        var all = new List<(string Name, double T, bool Covers, P2 U)>();
        foreach (var g in p.Towers is { Count: > 0 } ? p.GridsAt(at) : p.Grids)
        {
            if (g.Name.Length == 0) continue;
            if (g.C is { } c)
            {
                double rad = (g.A - c).Len, d = (at - c).Len;
                if (rad < 1) continue;
                var u0 = d < 1 ? new P2(1, 0) : (at - c).Unit;
                all.Add((g.Name, d - rad, true, u0.Perp));
                continue;
            }
            var dir = g.B - g.A;
            if (dir.Len < 1) continue;
            var u = dir.Unit;
            if (u.X < -1e-6 || Math.Abs(u.X) <= 1e-6 && u.Y < 0) u = u * -1;          // i njëjti drejtim për të gjithë familjen
            double s = (at - g.A).Dot(dir.Unit);
            all.Add((g.Name, (at - g.A).Dot(u.Perp), s > -3000 && s < dir.Len + 3000, u));
        }
        static bool Num(string n) => char.IsDigit(n[0]);
        var res = new List<List<(string, double, bool)>>();
        void Add(IEnumerable<(string Name, double T, bool Covers, P2 U)> l) { var x = l.Select(q => (q.Name, q.T, q.Covers)).ToList(); if (x.Count > 0) res.Add(x); }
        if (all.Any(x => Num(x.Name)) && all.Any(x => !Num(x.Name))) { Add(all.Where(x => !Num(x.Name))); Add(all.Where(x => Num(x.Name))); }
        else if (all.Count > 0)
        {
            var u0 = all[0].U;
            Add(all.Where(x => Math.Abs(x.U.Dot(u0)) >= 0.7)); Add(all.Where(x => Math.Abs(x.U.Dot(u0)) < 0.7));
        }
        return res;
    }

    /// <summary>"A/3, A/4, B/6" – renditur natyrshëm.</summary>
    public static string List(IEnumerable<string> labels) =>
        string.Join(", ", labels.Distinct().OrderBy(x => x, NaturalComparer.Instance));
}

/// <summary>Renditje natyrore: A2 &lt; A10.</summary>
public sealed class NaturalComparer : IComparer<string>
{
    public static readonly NaturalComparer Instance = new();
    public int Compare(string? x, string? y)
    {
        x ??= ""; y ??= "";
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
            {
                int si = i, sj = j;
                while (i < x.Length && char.IsDigit(x[i])) i++;
                while (j < y.Length && char.IsDigit(y[j])) j++;
                var c = long.Parse(x[si..i]).CompareTo(long.Parse(y[sj..j]));
                if (c != 0) return c;
            }
            else
            {
                var c = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                if (c != 0) return c;
                i++; j++;
            }
        }
        return (x.Length - i).CompareTo(y.Length - j);
    }
}
