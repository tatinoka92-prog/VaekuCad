namespace Vk.Core.Edit;

/// <summary>Kërkimi i shpejtë te vijat e një sfondi (dhjetëra mijëra): rrjetë qelizash 1 m në koordinatat e vizatimit.</summary>
public sealed class UnderIndex
{
    const double Cell = 1000;
    readonly List<(P2 A, P2 B, int L, int Path)> _seg = new();
    readonly List<(P2 C, int L, int Path)> _mid = new();
    readonly Dictionary<(int, int), List<int>> _cells = new(), _centers = new();
    static (int, int) At(P2 p) => ((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell));

    public UnderIndex(UnderDrawing d)
    {
        for (int k = 0; k < d.Paths.Count; k++)
        {
            var p = d.Paths[k]; int n = p.C ? p.Count : p.Count - 1;
            for (int i = 0; i < n; i++)
            {
                P2 a = p.At(i), b = p.At((i + 1) % p.Count); int s = _seg.Count; _seg.Add((a, b, p.L, k)); int m = (int)Math.Min(100000, Math.Ceiling((b - a).Len / (Cell / 2))); (int, int)? was = null;
                for (int j = 0; j <= m; j++) { var c = At(m == 0 ? a : a + (b - a) * ((double)j / m)); if (c == was) continue; was = c; Put(_cells, c, s); }
            }
            // qendra e rrathëve dhe e katrorëve të vegjël (kolonat e arkitektit)
            if (p.C && (p.Count >= 24 && Round(p.Pts.ToList()) is not null || p.Count is 4 && Geo.BoundsOf(p.Pts.ToList()) is { W: < 3000, H: < 3000 })) { var c = Round(p.Pts.ToList())?.C ?? Geo.Centroid(p.Pts.ToList()); Put(_centers, At(c), _mid.Count); _mid.Add((c, p.L, k)); }
        }
    }
    static void Put(Dictionary<(int, int), List<int>> d, (int, int) c, int i) { if (!d.TryGetValue(c, out var l)) d[c] = l = new(); l.Add(i); }

    /// <summary>Rrethi ku bien të gjitha pikat e një konture të mbyllur; null kur nuk është rreth.</summary>
    internal static (P2 C, double R)? Round(List<P2> p)
    {
        if (p.Count < 12) return null; var c = new P2(p.Average(x => x.X), p.Average(x => x.Y)); double r = p.Average(x => (x - c).Len); return p.All(x => Math.Abs((x - c).Len - r) < Math.Max(0.5, r * 0.002)) ? (c, r) : null;
    }

    IEnumerable<int> Near(Dictionary<(int, int), List<int>> d, P2 q) { var (x, y) = At(q); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (d.TryGetValue((x + i, y + j), out var l)) foreach (int k in l) yield return k; }

    /// <summary>Ngjitja më e afërt: kryqëzimet, qendrat, skajet dhe meset para vijës. Afërsia nuk kalon 1 m vizatim.</summary>
    public (P2 At, SnapMode Mode, P2 A, P2 B, int Path)? Find(P2 q, double tol, SnapMode modes, Func<int, bool> on)
    {
        tol = Math.Min(tol, Cell); (P2 At, SnapMode Mode, P2 A, P2 B, int Path)? best = null; double bd = tol;
        void Try(P2 at, SnapMode m, P2 a, P2 b, int path, double k = 1) { double d = (at - q).Len; if (d > tol || (d *= k) > bd - 1e-6) return; best = (at, m, a, b, path); bd = d; }
        var near = Near(_cells, q).Distinct().Where(i => on(_seg[i].L)).Select(i => (S: _seg[i], D: Dist(_seg[i], q))).Where(x => x.D <= tol).OrderBy(x => x.D).Take(60).ToList();
        if ((modes & SnapMode.Center) != 0) foreach (int i in Near(_centers, q)) if (on(_mid[i].L)) Try(_mid[i].C, SnapMode.Center, _mid[i].C, _mid[i].C, _mid[i].Path, 0.8);
        foreach (var (s, _) in near)
        {
            if ((modes & SnapMode.End) != 0) { Try(s.A, SnapMode.End, s.A, s.B, s.Path); Try(s.B, SnapMode.End, s.A, s.B, s.Path); }
            if ((modes & SnapMode.Mid) != 0 && (s.B - s.A).Len > 200) Try((s.A + s.B) / 2, SnapMode.Mid, s.A, s.B, s.Path, 1.2);
        }
        if ((modes & SnapMode.Cross) != 0)
            for (int i = 0; i < Math.Min(near.Count, 24); i++) for (int j = i + 1; j < Math.Min(near.Count, 24); j++)
                if (Geo.Intersect(near[i].S.A, near[i].S.B, near[j].S.A, near[j].S.B, out var x)) Try(x, SnapMode.Cross, near[i].S.A, near[i].S.B, near[i].S.Path, 0.9);
        if (best is not null || (modes & SnapMode.Face) == 0 || near.Count == 0) return best;
        var n = near[0].S; return (Foot(n, q), SnapMode.Face, n.A, n.B, n.Path);
    }
    static P2 Foot((P2 A, P2 B, int L, int Path) s, P2 q) { var u = s.B - s.A; double l = u.Dot(u); return l < 1e-9 ? s.A : s.A + u * Math.Clamp((q - s.A).Dot(u) / l, 0, 1); }
    static double Dist((P2 A, P2 B, int L, int Path) s, P2 q) => (Foot(s, q) - q).Len;

    /// <summary>
    /// Vija e sfondit si vijë e planit: harqet e thyera në copa bëhen përsëri harqe, rrathët rrathë, që të kthehen në mur, tra ose kolonë.
    /// </summary>
    public static PlanLine Line(UnderPath path, PlanUnder at)
    {
        var p = path.Pts.Select(at.Map).ToList(); if (path.C && Round(p) is { } o) return new PlanLine { Form = LineForm.Circle, P = { o.C }, R = o.R };
        if (p.Count == 2) return new PlanLine { Form = LineForm.Line, P = p };
        var v = new List<P2> { p[0] }; var b = new List<double>(); int i = 0, n = path.C ? p.Count : p.Count - 1; P2 Q(int k) => p[k % p.Count];
        while (i < n)
        {
            // sa copa me të njëjtën gjatësi dhe të njëjtën kthesë: një hark
            int k = 1; double l = (Q(i + 1) - Q(i)).Len, t = 0;
            while (i + k < n)
            {
                P2 u = Q(i + k) - Q(i + k - 1), w = Q(i + k + 1) - Q(i + k); double a = Math.Atan2(u.Cross(w), u.Dot(w)); if (Math.Abs(w.Len - l) > Math.Max(1, l * 0.02) || Math.Abs(a) < 0.005 || Math.Abs(a) > 0.36 || k > 1 && Math.Abs(a - t) > 0.02) break;
                t = a; k++;
            }
            if (k < 3) { k = 1; b.Add(0); } else b.Add(Math.Tan(t * k / 4)); i += k; if (i < p.Count || !path.C) v.Add(Q(i));
        }
        if (path.C && v.Count > n) v.RemoveAt(v.Count - 1);
        while (b.Count < v.Count) b.Add(0); return new PlanLine { Form = v.Count == 2 && !path.C && b[0] == 0 ? LineForm.Line : LineForm.Poly, P = v, Closed = path.C, Bulge = b.Any(x => x != 0) ? b.Take(v.Count).ToList() : null };
    }
}
