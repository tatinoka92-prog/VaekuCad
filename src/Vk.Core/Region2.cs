namespace Vk.Core;

/// <summary>
/// Sipërfaqe në plan e kufizuar nga vija (konture dhe vrima, çift–tek) dhe veprimet mes tyre: bashkimi, prerja, ndryshimi.
/// Vijat ndahen te takimet; mbetet ajo që ka brendinë vetëm në njërën anë.
/// </summary>
public static class Region2
{
    /// <summary>Largësia nga vija ku shihet ana e saj (mm); shiritat më të hollë se kaq humbasin.</summary>
    const double Side = 0.3;
    /// <summary>Një grup vijash (kontur me vrimat e veta) dhe kufiri i tij.</summary>
    public sealed class Set
    {
        public List<(P2 A, P2 B)> Segs { get; }
        public Box Box { get; }
        public Set(IEnumerable<(P2 A, P2 B)> segs) { Segs = segs.Where(s => (s.B - s.A).Len > 1e-3).ToList(); Box = Geo.BoundsOf(Segs.SelectMany(s => new[] { s.A, s.B })); }
        public bool Has(P2 q)
        {
            if (Segs.Count == 0 || !Box.Contains(q)) return false;
            bool c = false;
            foreach (var (a, b) in Segs)
                if (a.Y > q.Y != b.Y > q.Y && q.X < (b.X - a.X) * (q.Y - a.Y) / (b.Y - a.Y) + a.X) c = !c;
            return c;
        }
    }

    public static Set Of(IEnumerable<IReadOnlyList<P2>> loops) => new(loops.SelectMany(l => l.Select((q, i) => (q, l[(i + 1) % l.Count]))));
    public static Set Of(IReadOnlyList<P2> loop) => Of(new[] { loop });

    public static List<List<P2>> Union(IEnumerable<Set> a) => Combine(a, Array.Empty<Set>(), (x, _) => x);
    public static List<List<P2>> Minus(IEnumerable<Set> a, IEnumerable<Set> b) => Combine(a, b, (x, y) => x && !y);
    public static List<List<P2>> And(IEnumerable<Set> a, IEnumerable<Set> b) => Combine(a, b, (x, y) => x && y);

    /// <summary>Sipërfaqja (mm²): konturet mbledhin, vrimat zbresin.</summary>
    public static double Area(IEnumerable<IReadOnlyList<P2>> loops) => loops.Sum(l => Geo.Area(l));

    /// <summary>
    /// Vendet ku pika është brenda sipas <paramref name="keep"/>(në ndonjë nga a, në ndonjë nga b). Konturet dalin me brendinë majtas:
    /// i jashtmi kundër akrepave (sipërfaqe +), vrima me akrepat (−).
    /// </summary>
    public static List<List<P2>> Combine(IEnumerable<Set> a, IEnumerable<Set> b, Func<bool, bool, bool> keep)
    {
        var A = a.Where(s => s.Segs.Count > 0).ToList(); var B = b.Where(s => s.Segs.Count > 0).ToList();
        var all = A.Concat(B).SelectMany(s => s.Segs).ToList(); int n = all.Count;
        var box = all.Select(s => Geo.BoundsOf(new[] { s.A, s.B }).Inflate(0.05)).ToArray();
        var cut = new List<double>[n]; for (int i = 0; i < n; i++) cut[i] = new() { 0, 1 };
        var order = Enumerable.Range(0, n).OrderBy(i => box[i].MinX).ToArray();
        for (int x = 0; x < n; x++)
            for (int y = x + 1; y < n && box[order[y]].MinX <= box[order[x]].MaxX; y++)
            {
                int i = order[x], j = order[y];
                if (box[i].MinY > box[j].MaxY || box[j].MinY > box[i].MaxY) continue;
                Split(all[i], all[j], cut[i], cut[j]);
            }
        // copat, secila një herë
        var seen = new HashSet<(long, long, long, long)>(); var res = new List<(P2 A, P2 B)>();
        static long K(double v) => (long)Math.Round(v * 20);
        for (int i = 0; i < n; i++)
        {
            var (p, q) = all[i]; var ts = cut[i]; ts.Sort(); P2 At(double t) => p + (q - p) * t;
            for (int k = 1; k < ts.Count; k++)
            {
                var u = At(ts[k - 1]); var v = At(ts[k]); if ((v - u).Len < 0.05) continue;
                var ku = (K(u.X), K(u.Y)); var kv = (K(v.X), K(v.Y)); if (ku == kv) continue;
                if (!seen.Add(ku.CompareTo(kv) < 0 ? (ku.Item1, ku.Item2, kv.Item1, kv.Item2) : (kv.Item1, kv.Item2, ku.Item1, ku.Item2))) continue;
                var m = (u + v) / 2; var nr = (v - u).Unit.Perp * Side;
                bool In(P2 z) => keep(A.Any(s => s.Has(z)), B.Any(s => s.Has(z)));
                bool l = In(m + nr), r = In(m - nr);
                if (l != r) res.Add(l ? (u, v) : (v, u));
            }
        }
        return Chain(res);
    }

    static void Split((P2 A, P2 B) s, (P2 A, P2 B) o, List<double> cs, List<double> co)
    {
        var d = s.B - s.A; var e = o.B - o.A; double ld = d.Len, le = e.Len, den = d.Cross(e);
        void On(P2 q, (P2 A, P2 B) z, double len, List<double> c)
        {
            double t = (q - z.A).Dot(z.B - z.A) / (len * len);
            if (t > 1e-9 && t < 1 - 1e-9 && (z.A + (z.B - z.A) * t - q).Len < 0.05) c.Add(t);
        }
        // skajet e njërës mbi tjetrën (edhe vijat që përputhen)
        On(o.A, s, ld, cs); On(o.B, s, ld, cs); On(s.A, o, le, co); On(s.B, o, le, co);
        if (Math.Abs(den) < 1e-9 * ld * le) return;
        double t = (o.A - s.A).Cross(e) / den, w = (o.A - s.A).Cross(d) / den;
        if (t is < 0 or > 1 || w is < 0 or > 1) return;
        cs.Add(t); co.Add(w);
    }

    /// <summary>Vijat e orientuara në konture të mbyllura; copat që nuk mbyllen bien.</summary>
    static List<List<P2>> Chain(List<(P2 A, P2 B)> segs)
    {
        var res = new List<List<P2>>(); var used = new bool[segs.Count];
        static (long, long) Cell(P2 q) => ((long)Math.Floor(q.X), (long)Math.Floor(q.Y));
        var from = new Dictionary<(long, long), List<int>>();
        for (int i = 0; i < segs.Count; i++) { var c = Cell(segs[i].A); if (!from.TryGetValue(c, out var l)) from[c] = l = new(); l.Add(i); }
        for (int s = 0; s < segs.Count; s++)
        {
            if (used[s]) continue;
            var loop = new List<P2>(); int i = s;
            while (i >= 0)
            {
                used[i] = true; loop.Add(segs[i].A); var end = segs[i].B; var dir = segs[i].B - segs[i].A;
                if ((end - segs[s].A).Len < 0.2) break;
                int next = -1; double best = double.MaxValue; var c = Cell(end);
                for (long x = -1; x <= 1; x++) for (long y = -1; y <= 1; y++)
                    foreach (int j in from.GetValueOrDefault((c.Item1 + x, c.Item2 + y)) ?? new())
                    {
                        if (used[j] || (segs[j].A - end).Len > 0.2) continue;
                        // te kryqëzimi: kthesa më e madhe majtas, që konturet të mbeten të ndarë
                        var e = segs[j].B - segs[j].A; double turn = -Math.Atan2(dir.Cross(e), dir.Dot(e));
                        if (turn < best) { best = turn; next = j; }
                    }
                i = next;
                if (i < 0) loop.Clear();
            }
            if (loop.Count < 3) continue;
            loop = Geo.Clean(loop, 0.2); if (loop.Count >= 3 && Math.Abs(Geo.Area(loop)) > 1) res.Add(loop);
        }
        return res;
    }
}
