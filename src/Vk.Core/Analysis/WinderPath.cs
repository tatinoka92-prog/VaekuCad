using Vk.Core.Drawing;

namespace Vk.Core.Analysis;

/// <summary>
/// Vija e ecjes e krahut me shkelës të kthyer (L ose U në një krah të vetëm): Revit-i jep vetëm vijën e drejtë P1 → P2, ku ngritjet nuk
/// nxënë. Kontura thotë pjesën tjetër: vija kalon në mes të dy skajeve dhe te çdo qoshe rrotullohet rreth qoshes së brendshme, që
/// shkelësit të hapen si erashkë.
/// </summary>
public static class WinderPath
{
    /// <summary>
    /// Dy anët e krahut nga nisja te mbërritja: e djathta dhe e majta e ngjitjes, me nga një qoshe për çdo kthesë (e para dhe e fundit janë skajet).
    /// Null kur kontura nuk është krah i kthyer i lexueshëm.
    /// </summary>
    public static (List<P2> Right, List<P2> Left)? Sides(IReadOnlyList<P2> outline, P2 from, P2 to)
    {
        var o = Geo.Clean(outline); int n = o.Count; if (n < 6) return null;
        P2 At(int i) => o[((i % n) + n) % n];
        // skajet e krahut: brinjët me mesin te nisja dhe te mbërritja
        int Edge(P2 q) { int i = Enumerable.Range(0, n).MinBy(j => ((At(j) + At(j + 1)) / 2 - q).Len); return ((At(i) + At(i + 1)) / 2 - q).Len < 0.25 * (At(i + 1) - At(i)).Len ? i : -1; }
        int a = Edge(from), b = Edge(to); if (a < 0 || b < 0 || a == b) return null;
        List<P2> Chain(int i, int j) { var l = new List<P2>(); for (int q = i; q != j; q = (q + 1) % n) l.Add(At(q)); l.Add(At(j)); return l; }
        var one = Chain((a + 1) % n, b); var two = Chain((b + 1) % n, a); two.Reverse();
        int m = one.Count - 2; if (m < 1 || two.Count - 2 != m) return null;
        bool left = ((one[1] + two[1]) / 2 - from).Cross(one[0] - from) > 0; return left ? (two, one) : (one, two);
    }

    /// <summary>Vija nga poshtë lart në plan (mm); null kur kontura nuk është krah i kthyer i lexueshëm.</summary>
    public static List<P2>? Of(IReadOnlyList<P2> outline, P2 from, P2 to)
    {
        if (Sides(outline, from, to) is not { } sides) return null; var (one, two) = sides; int m = one.Count - 2;
        double Turn(List<P2> c, int i) => (c[i] - c[i - 1]).Unit.Cross((c[i + 1] - c[i]).Unit);
        var res = new List<P2> { from }; var mids = Enumerable.Range(1, m).Select(i => (one[i] + two[i]) / 2).ToList();
        for (int i = 1; i <= m; i++)
        {
            double t = Turn(one, i); if (Math.Abs(t) < 0.2 || Math.Sign(t) != Math.Sign(Turn(two, i))) return null;
            // "one" shkon nga nisja te mbërritja: te kthesa majtas qoshja e brendshme është ajo majtas
            P2 p = one[i], q = two[i], prev = i == 1 ? from : mids[i - 2], next = i == m ? to : mids[i];
            var inner = (p - prev).Cross(q - prev) * t > 0 ? q : p; var outer = inner.Equals(p) ? q : p;
            var c = inner + (inner - outer).Unit * 8;             // pak brenda boshllëkut: rrezja mbyllet te qoshja, jo te krahu tjetër
            P2 u = (mids[i - 1] - prev).Unit, v = (next - mids[i - 1]).Unit;
            P2 s = Foot(c, prev, u, (mids[i - 1] - prev).Len), e = Foot(c, mids[i - 1], v, (next - mids[i - 1]).Len);
            double r0 = (s - c).Len, r1 = (e - c).Len, g0 = Math.Atan2(s.Y - c.Y, s.X - c.X), dg = Math.Atan2((s - c).Cross(e - c), (s - c).Dot(e - c)); int k = Math.Max(4, (int)(Math.Abs(dg) / 0.12));
            for (int j = 0; j <= k; j++) { double f = j / (double)k, g = g0 + dg * f; Add(c + new P2(Math.Cos(g), Math.Sin(g)) * (r0 + (r1 - r0) * f)); }
        }
        Add(to); return res.Count > 3 ? res : null;

        static P2 Foot(P2 c, P2 a, P2 u, double len) => a + u * Math.Clamp((c - a).Dot(u), 0, len);
        void Add(P2 q) { if ((q - res[^1]).Len > 1) res.Add(q); }
    }

    /// <summary>Pika dhe drejtimi i vijës së ecjes në largësinë s nga nisja; drejtimi kalon butë nga një copë te tjetra.</summary>
    public static (P2 P, P2 Dir) At(IReadOnlyList<P2> path, double s)
    {
        P2 Seg(int i) => (path[i + 1] - path[i]).Unit; int last = path.Count - 2;
        P2 Knot(int i) => i <= 0 ? Seg(0) : i > last ? Seg(last) : (Seg(i - 1) + Seg(i)).Unit;
        for (int i = 0; i <= last; i++)
        {
            double l = (path[i + 1] - path[i]).Len; if (s > l && i < last) { s -= l; continue; }
            double a = l > 0 ? Math.Clamp(s / l, 0, 1) : 0; return (path[i] + Seg(i) * s, (Knot(i) * (1 - a) + Knot(i + 1) * a).Unit);
        }
        return (path[^1], Seg(last));
    }

    /// <summary>Ngritja në largësinë s: nga skaji i djathtë te i majti i konturit, pingul me ecjen.</summary>
    public static (P2 Right, P2 Left) Nosing(IReadOnlyList<P2> outline, IReadOnlyList<P2> path, double s)
    {
        var (c, u) = At(path, s); double end = Length(path); var (o, v) = At(path, Math.Clamp(s, 1, end - 1));      // te vetë skaji rrezja bie mbi brinjë
        double Side(P2 dir) => Geo.Ray(outline, o, dir) is { } h ? (h - o).Len : 0;
        return (c - u.Perp * Side(v.Perp * -1), c + u.Perp * Side(v.Perp));
    }

    /// <summary>Copa e krahut ndërmjet dy largësive të vijës së ecjes, me qoshet e konturit që bien brenda saj (erashka).</summary>
    public static List<P2> Foot(IReadOnlyList<P2> outline, IReadOnlyList<P2> path, double s0, double s1)
    {
        var (p0, u0) = At(path, s0); var (p1, u1) = At(path, s1); var a = Nosing(outline, path, s0); var b = Nosing(outline, path, s1); var m = (p0 + p1) / 2; var left = (u0 + u1).Perp;
        double far = 1.5 * Math.Max((a.Left - a.Right).Len, (b.Left - b.Right).Len);
        var mid = outline.Where(q => (q - p0).Dot(u0) > 1 && (q - p1).Dot(u1) < -1 && (q - m).Len < far).OrderBy(q => (q - p0).Dot(u0)).ToList();
        var res = new List<P2> { a.Right }; res.AddRange(mid.Where(q => (q - m).Dot(left) < 0)); res.Add(b.Right); res.Add(b.Left); res.AddRange(mid.Where(q => (q - m).Dot(left) >= 0).Reverse()); res.Add(a.Left);
        return Geo.Clean(res);
    }

    public static double Length(IReadOnlyList<P2> path) => Enumerable.Range(1, path.Count - 1).Sum(i => (path[i] - path[i - 1]).Len);
}
