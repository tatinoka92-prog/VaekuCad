namespace Vk.Core.Rules;

/// <summary>
/// Rampa në hark e lexuar nga konturi i pllakës (Revit): qendra, rrezja e brendshme dhe e jashtme, këndi dhe kuota si funksion i
/// këndit. Kulmet jashtë dy harqeve (dhëmbët te kolonat, cepat e prerë) nuk e prishin gjetjen.
/// </summary>
public sealed class RampArc
{
    public P2 C { get; private init; }
    /// <summary>Rrezja e brendshme dhe e jashtme (mm).</summary>
    public double R0 { get; private init; }
    public double R1 { get; private init; }
    /// <summary>Këndi i fundit të ulët dhe harku deri te fundi i lartë (radianë, + kundër orës).</summary>
    public double A0 { get; private init; }
    public double Sweep { get; private init; }
    readonly List<(double T, double Z)> _z = new();

    public double Rm => (R0 + R1) / 2;
    public double Width => R1 - R0;
    public double ZLow => _z[0].Z;
    public double ZHigh => _z[^1].Z;
    /// <summary>Kthesat e profilit: vendi t (0 = poshtë, 1 = lart) dhe kuota.</summary>
    public IReadOnlyList<(double T, double Z)> Profile => _z;
    /// <summary>Gjatësia e zhvilluar në rrezen r dhe pjerrësia mesatare aty.</summary>
    public double Len(double r) => r * Math.Abs(Sweep);
    public double Slope(double r) => (ZHigh - ZLow) / Len(r);
    public P2 At(double t, double r) => C + new P2(r, 0).Rot(A0 + Sweep * t);
    /// <summary>Drejtimi i ngjitjes te t.</summary>
    public P2 Up(double t) => new P2(0, Math.Sign(Sweep)).Rot(A0 + Sweep * t);

    /// <summary>Vendi t i një pike plani sipas këndit të saj (mund të dalë pak jashtë 0–1).</summary>
    public double T(P2 q)
    {
        double d = Math.Atan2(q.Y - C.Y, q.X - C.X) - (A0 + Sweep / 2);
        d -= 2 * Math.PI * Math.Round(d / (2 * Math.PI));
        return 0.5 + d / Sweep;
    }

    public double Z(double t)
    {
        if (t <= _z[0].T) return _z[0].Z; if (t >= _z[^1].T) return _z[^1].Z;
        int i = 1; while (_z[i].T < t) i++;
        var (a, b) = (_z[i - 1], _z[i]);
        return a.Z + (b.Z - a.Z) * (t - a.T) / (b.T - a.T);
    }
    public double Z(P2 q) => Z(T(q));

    public static RampArc? Of(IReadOnlyList<P3> outline)
    {
        int n = outline.Count; if (n < 8) return null;
        double zl = outline.Min(q => q.Z), zh = outline.Max(q => q.Z); if (zh - zl < 100) return null;
        var pts = outline.Select(q => q.XY).ToList();
        var bb = Geo.BoundsOf(pts); double size = Math.Max(bb.W, bb.H);
        // qendra: rrethi nëpër tri kulme që ka më shumë kulme në dy rreze
        (P2 C, List<int> In, double R0, double R1)? best = null; int step = n > 48 ? 2 : 1;
        for (int i = 0; i < n; i += step)
            for (int j = i + 1; j < n; j += step)
                for (int k = j + 1; k < n; k += step)
                {
                    if (Circle(pts[i], pts[j], pts[k]) is not { } c || (c - pts[i]).Len is var r && (r < 500 || r > 20 * size)) continue;
                    var ds = pts.Select(q => (q - c).Len).ToList();
                    int on = ds.Count(d => Math.Abs(d - r) < 6); if (on < 4) continue;
                    double r2 = ds.Where(d => Math.Abs(d - r) > 400).Select(d => (D: d, N: ds.Count(x => Math.Abs(x - d) < 6))).OrderByDescending(x => x.N).FirstOrDefault().D;
                    if (r2 <= 0) continue;
                    var inl = Enumerable.Range(0, n).Where(x => Math.Abs(ds[x] - r) < 6 || Math.Abs(ds[x] - r2) < 6).ToList();
                    if (inl.Count(x => Math.Abs(ds[x] - r2) < 6) < 3 || best is { } b && b.In.Count >= inl.Count) continue;
                    best = (c, inl, Math.Min(r, r2), Math.Max(r, r2));
                }
        if (best is not { } w || w.In.Count < 0.55 * n) return null;
        // këndet pa kërcim: harku i konturit fillon te boshllëku më i madh
        var ang = w.In.Select(i => Math.Atan2(pts[i].Y - w.C.Y, pts[i].X - w.C.X)).OrderBy(a => a).ToList();
        int g = Enumerable.Range(0, ang.Count).MaxBy(i => i + 1 < ang.Count ? ang[i + 1] - ang[i] : ang[0] + 2 * Math.PI - ang[i]);
        double start = ang[(g + 1) % ang.Count], sweep = ang[g] - start; if (sweep < 0) sweep += 2 * Math.PI;
        if (sweep < 0.2) return null;
        // të dy anët duhet të jenë harqe me kulme të dendura: drejtkëndëshi ka po ashtu dy rreze, por me korda të gjata
        foreach (double rr in new[] { w.R0, w.R1 })
        {
            double cover = 0;
            for (int i = 0; i < n; i++)
            {
                P2 a = pts[i] - w.C, b = pts[(i + 1) % n] - w.C;
                if (Math.Abs(a.Len - rr) < 6 && Math.Abs(b.Len - rr) < 6 && Math.Abs(Math.Atan2(a.Cross(b), a.Dot(b))) is var t and < 0.4) cover += t;
            }
            if (cover < 0.4 * sweep) return null;
        }
        double A(int i) { double a = Math.Atan2(pts[i].Y - w.C.Y, pts[i].X - w.C.X) - start; a -= 2 * Math.PI * Math.Round((a - sweep / 2) / (2 * Math.PI)); return a / sweep; }
        var tz = w.In.Select(i => (T: A(i), outline[i].Z)).OrderBy(x => x.T).ToList();
        bool up = tz.Where(x => x.T > 0.8).Average(x => x.Z) > tz.Where(x => x.T < 0.2).Average(x => x.Z);
        var arc = new RampArc { C = w.C, R0 = w.R0, R1 = w.R1, A0 = up ? start : start + sweep, Sweep = up ? sweep : -sweep };
        // profili: kuota mesatare për çdo kënd; kulmet në vijë të drejtë me fqinjët hiqen
        var z = new List<(double T, double Z)>();
        foreach (var gr in tz.Select(x => (T: up ? x.T : 1 - x.T, x.Z)).OrderBy(x => x.T).GroupBy(x => Math.Round(x.T, 3))) z.Add((gr.Average(x => x.T), gr.Average(x => x.Z)));
        for (bool cut = true; cut && z.Count > 2;)
        {
            cut = false;
            for (int i = 1; i + 1 < z.Count; i++)
            {
                double zi = z[i - 1].Z + (z[i + 1].Z - z[i - 1].Z) * (z[i].T - z[i - 1].T) / (z[i + 1].T - z[i - 1].T);
                if (Math.Abs(zi - z[i].Z) < 4) { z.RemoveAt(i); cut = true; break; }
            }
        }
        arc._z.AddRange(z);
        // kuota duhet të jetë funksion i këndit edhe te kulmet e tjera (pllaka e pjerrët në një rrafsh nuk është rampë në hark)
        return Enumerable.Range(0, n).All(i => Math.Abs(arc.Z(pts[i]) - outline[i].Z) < 40) ? arc : null;
    }

    /// <summary>I njëjti hark me një profil tjetër (kalimet që shton programi): vendi t dhe kuota.</summary>
    public RampArc With(IEnumerable<(double T, double Z)> profile)
    {
        var a = new RampArc { C = C, R0 = R0, R1 = R1, A0 = A0, Sweep = Sweep }; a._z.AddRange(profile); return a;
    }

    static P2? Circle(P2 a, P2 b, P2 c)
    {
        double d = 2 * (b - a).Cross(c - a); if (Math.Abs(d) < 2e4) return null;
        P2 u = b - a, v = c - a; double uu = u.Dot(u), vv = v.Dot(v);
        return a + new P2(v.Y * uu - u.Y * vv, u.X * vv - v.X * uu) / d;
    }

    /// <summary>Pllaka si copa trekëndëshe në kuotat e vërteta: konturi i prerë çdo ≈ 5° dhe te kthesat e profilit.</summary>
    public List<List<P3>> Facets(IReadOnlyList<P2> outline)
    {
        var res = new List<List<P3>>();
        int n = Math.Max(2, (int)Math.Ceiling(Math.Abs(Sweep) * 180 / Math.PI / 5));
        double lo = Math.Min(0, outline.Min(T)), hi = Math.Max(1, outline.Max(T));
        var ts = Enumerable.Range(0, n + 1).Select(i => lo + (hi - lo) * i / n).Concat(_z.Select(x => x.T).Where(t => t > lo && t < hi)).OrderBy(t => t).ToList();
        for (int i = ts.Count - 1; i > 0; i--) if (ts[i] - ts[i - 1] < 0.004) ts.RemoveAt(i == ts.Count - 1 ? i - 1 : i);
        for (int i = 1; i < ts.Count; i++)
        {
            var q = Half(Half(outline, ts[i - 1], +1), ts[i], -1);
            if (q.Count < 3) continue;
            foreach (var (a, b, c) in Edit.Solid.Triangulate(Geo.Area(q) < 0 ? Enumerable.Reverse(q).ToList() : q, Array.Empty<List<P2>>()))
                if (Math.Abs((b - a).Cross(c - a)) > 200) res.Add(new() { P(a), P(b), P(c) });
        }
        return res;
        P3 P(P2 q) => new(q.X, q.Y, Z(q));
        // gjysmëplani i rrezes në këndin t (pjesa me t më të madh kur side = +1)
        List<P2> Half(IReadOnlyList<P2> poly, double t, int side)
        {
            var r = new List<P2>(); if (poly.Count < 3) return r;
            var up = Up(t) * side; double S(P2 q) => (q - C).Dot(up);
            for (int i = 0; i < poly.Count; i++)
            {
                P2 a = poly[i], b = poly[(i + 1) % poly.Count]; double sa = S(a), sb = S(b);
                if (sa >= -1e-6) r.Add(a);
                if (sa > 1e-6 && sb < -1e-6 || sa < -1e-6 && sb > 1e-6) r.Add(a + (b - a) * (sa / (sa - sb)));
            }
            return r;
        }
    }
}
