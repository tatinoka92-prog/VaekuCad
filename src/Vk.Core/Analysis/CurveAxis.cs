namespace Vk.Core.Analysis;

/// <summary>
/// Boshti i lakuar i një muri në plan (hark ose kurbë tjetër), i matur sipas gjatësisë së vet: u = gjatësia nga skaji i parë,
/// v = largësia sipas normales (majtas drejtimit). Muri armohet dhe vizatohet i hapur (u, z), ndërsa plani, 3D dhe IFC e marrin
/// në vendin e vërtetë.
/// </summary>
public sealed class CurveAxis
{
    public IReadOnlyList<P2> Pts { get; }
    readonly double[] _s;
    readonly P2[] _n;

    readonly double _a0, _dir;   // harku i rrethit: këndi i skajit të parë dhe kahu (llogaritja e saktë, pa korda)

    CurveAxis(List<P2> pts, P2 c, double sweep) : this(pts)
    {
        Center = c; R = (pts[0] - c).Len; _a0 = Math.Atan2(pts[0].Y - c.Y, pts[0].X - c.X); _dir = Math.Sign(sweep);
        for (int i = 0; i < pts.Count; i++) { _s[i] = R.Value * Math.Abs(sweep) * i / (pts.Count - 1); _n[i] = (c - pts[i]).Unit * _dir; }
    }

    CurveAxis(List<P2> pts)
    {
        Pts = pts; _s = new double[pts.Count]; _n = new P2[pts.Count];
        for (int i = 1; i < pts.Count; i++) _s[i] = _s[i - 1] + (pts[i] - pts[i - 1]).Len;
        for (int i = 0; i < pts.Count; i++)
        {
            // normalja te kulmi: mesatarja e dy brinjëve; te skajet ajo e brinjës së vetme e kthyer me gjysmën e këndit
            if (i > 0 && i + 1 < pts.Count) _n[i] = ((pts[i] - pts[i - 1]).Unit + (pts[i + 1] - pts[i]).Unit).Unit.Perp;
        }
        _n[0] = End(pts[1] - pts[0], _n[1]); _n[^1] = End(pts[^1] - pts[^2], _n[^2]);
        static P2 End(P2 seg, P2 next) { var t = seg.Unit; double a = Math.Asin(Math.Clamp(t.Cross(new P2(next.Y, -next.X)), -1, 1)); return t.Rot(-a).Perp; }
    }

    public double Len => _s[^1];
    /// <summary>Rrezja e aksit kur kurba është hark rrethi (brenda 1 %), përndryshe null; qendra te <see cref="Center"/>.</summary>
    public double? R { get; private init; }
    public P2 Center { get; private init; }

    /// <summary>
    /// Boshti i murit nga <see cref="Element.Path"/>: forma e saj, me skajet te P1 dhe P2 të tanishme (muri i zhvendosur ose i
    /// kthyer e mban harkun). Null kur muri është i drejtë (shigjeta nën 20 mm).
    /// </summary>
    public static CurveAxis? Of(Element e)
    {
        if (e.Cat != Cat.Wall || e.Path is not { Count: >= 3 } path) return null;
        var q = new List<P2>();
        foreach (var x in path) if (q.Count == 0 || (q[^1] - x.XY).Len > 1) q.Add(x.XY);
        P2 a = e.P1.XY, b = e.P2.XY;
        if (q.Count < 3 || (b - a).Len < 50 || (q[^1] - q[0]).Len < 50) return null;
        if ((q[0] - a).Len + (q[^1] - b).Len > (q[0] - b).Len + (q[^1] - a).Len) q.Reverse();
        P2 o = q[0], c0 = q[^1] - o, c1 = b - a; double k = c1.Len / c0.Len, rot = Math.Atan2(c0.Cross(c1), c0.Dot(c1));
        if (Math.Abs(k - 1) > 1e-9 || Math.Abs(rot) > 1e-9 || (o - a).Len > 1e-6) q = q.Select(x => a + (x - o).Rot(rot) * k).ToList();
        return Through(q);
    }

    /// <summary>Boshti nëpër pikat; harku i rrethit ndahet në copa jo më të mëdha se 3.75°.</summary>
    public static CurveAxis? Through(IReadOnlyList<P2> pts)
    {
        P2 a = pts[0], u = (pts[^1] - a).Unit;
        if (pts.Max(x => Math.Abs((x - a).Dot(u.Perp))) < 20) return null;
        if (Circle(a, pts[pts.Count / 2], pts[^1]) is { } c)
        {
            double r = (a - c).Len;
            if (pts.All(x => Math.Abs((x - c).Len - r) < 0.01 * r) && r < 1e6)
            {
                double Ang(P2 x) => Math.Atan2((x - c).Y, (x - c).X);
                double sweep = 0; for (int i = 1; i < pts.Count; i++) { double d = Ang(pts[i]) - Ang(pts[i - 1]); d -= 2 * Math.PI * Math.Round(d / (2 * Math.PI)); sweep += d; }
                int n = Math.Max(8, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 48)));
                return new CurveAxis(Enumerable.Range(0, n + 1).Select(i => c + (a - c).Rot(sweep * i / n)).ToList(), c, sweep);
            }
        }
        return new CurveAxis(pts.ToList());
    }

    static P2? Circle(P2 a, P2 b, P2 c)
    {
        double d = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
        if (Math.Abs(d) < 1e-6) return null;
        double A = a.Dot(a), B = b.Dot(b), C = c.Dot(c);
        return new P2((A * (b.Y - c.Y) + B * (c.Y - a.Y) + C * (a.Y - b.Y)) / d, (A * (c.X - b.X) + B * (a.X - c.X) + C * (b.X - a.X)) / d);
    }

    int Seg(double u) { int i = Array.BinarySearch(_s, u); if (i < 0) i = ~i - 1; return Math.Clamp(i, 0, _s.Length - 2); }

    /// <summary>Drejtimi i boshtit te u (skajet zgjaten drejt).</summary>
    public P2 Dir(double u) { var n = Normal(u); return new P2(n.Y, -n.X); }
    P2 Normal(double u)
    {
        if (u <= 0) return _n[0]; if (u >= Len) return _n[^1];
        if (R is { } r) return new P2(-_dir, 0).Rot(_a0 + _dir * u / r);
        int i = Seg(u); double t = (u - _s[i]) / (_s[i + 1] - _s[i]);
        return (_n[i] * (1 - t) + _n[i + 1] * t).Unit;
    }

    public P2 At(double u, double v = 0)
    {
        var n = Normal(u); P2 q;
        if (u < 0) q = Pts[0] + new P2(n.Y, -n.X) * u;
        else if (u > Len) q = Pts[^1] + new P2(n.Y, -n.X) * (u - Len);
        else if (R is { } r) return Center + new P2(r - _dir * v, 0).Rot(_a0 + _dir * u / r);
        else { int i = Seg(u); q = Pts[i] + (Pts[i + 1] - Pts[i]) * ((u - _s[i]) / (_s[i + 1] - _s[i])); }
        return q + n * v;
    }

    /// <summary>Koordinatat (u, v) të një pike plani: pika më e afërt e boshtit, përtej skajeve sipas tangjentes.</summary>
    public P2 Local(P2 q)
    {
        if (R is { } rr && (q - Center).Len is var ql && ql > 1)
        {
            double d = _dir * (Math.Atan2(q.Y - Center.Y, q.X - Center.X) - _a0), mid = Len / rr / 2;
            d -= 2 * Math.PI * Math.Round((d - mid) / (2 * Math.PI));
            if (d >= 0 && d * rr <= Len) return new P2(d * rr, _dir * (rr - ql));
        }
        double best = double.MaxValue; var r = new P2(0, 0);
        for (int i = 0; i + 1 < Pts.Count; i++)
        {
            P2 a = Pts[i], d = Pts[i + 1] - a; double L = d.Len, t = (q - a).Dot(d) / (L * L);
            bool first = i == 0, last = i + 2 == Pts.Count;
            double tc = Math.Clamp(t, 0, 1); var p = a + d * tc; double dist = (q - p).Len;
            if (dist >= best - 1e-9) continue;
            best = dist; double side = (d / L).Cross(q - a) >= 0 ? 1 : -1;
            if (first && t < 0) { var u = Dir(0); r = new P2((q - Pts[0]).Dot(u), (q - Pts[0]).Dot(u.Perp)); }
            else if (last && t > 1) { var u = Dir(Len); r = new P2(Len + (q - Pts[^1]).Dot(u), (q - Pts[^1]).Dot(u.Perp)); }
            else r = new P2(_s[i] + tc * L, side * dist);
        }
        return r;
    }

    /// <summary>Vlerat u të kulmeve ndërmjet dy kufijve (për vijat që ndjekin harkun).</summary>
    public IEnumerable<double> Between(double u0, double u1)
    {
        var r = _s.Where(s => s > Math.Min(u0, u1) + 1 && s < Math.Max(u0, u1) - 1);
        return u1 >= u0 ? r : r.Reverse();
    }

    /// <summary>Shiriti nga u0 te u1 ndërmjet largësive v0 dhe v1 (kontur kundër orës kur v1 &gt; v0 dhe u1 &gt; u0).</summary>
    public List<P2> Band(double u0, double u1, double v0, double v1)
    {
        var us = new List<double> { u0 }; us.AddRange(Between(u0, u1)); us.Add(u1);
        return us.Select(u => At(u, v0)).Concat(Enumerable.Reverse(us).Select(u => At(u, v1))).ToList();
    }
}
