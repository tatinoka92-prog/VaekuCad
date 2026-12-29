using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Prerjet e objektit në lartësi te shkalla (K-SH, fleta e parë e çdo shkalle): prerja gjatësore A-A përgjatë krahëve dhe
/// prerja tërthore B-B, 1:50, nga radieri deri te kati i fundit, për çdo lloj shkalle (U, një krah, në vijë, L, tre krahë,
/// helikoidale, konsol, sharrë, tërthore).
/// Modeli ndahet në copa (kontur në plan + faqja sipër/poshtë): soletat, radieri, trarët, muret, kolonat, pushimet dhe çdo
/// shkelës i krahut. Prerja: betoni që pret plani – gri, pa vija ndarëse ndërmjet elementeve monolitë (si RUBINI); pas planit,
/// elementet që shihen me vija të holla, me vijat e fshehura të hequra (rrezja e shikimit: copa më e afërt fsheh më të largëtën).
/// </summary>
public static class StairHeight
{
    const double Gap = PileSheet.Gap;
    /// <summary>Copëzat e konturit (mm modeli) dhe largësia e provës për anët e brendshme.</summary>
    const double Step = 40, Eps = 3;
    /// <summary>Akset deri në këtë largësi nga shkalla futen në prerje dhe në plan.</summary>
    const double GridNear = 2000;

    // ==================================================================================================================
    // modeli: copat
    // ==================================================================================================================

    internal sealed class Piece
    {
        public string El = "";
        public List<P2> Foot = new();
        public List<List<P2>> Holes = new();
        public Func<P2, double> Top = _ => 0, Bot = _ => 0;
        /// <summary>Faqet sipër/poshtë janë plane: dy pika mjaftojnë në çdo interval.</summary>
        public bool Linear = true;
        /// <summary>Pllakë horizontale (soletë, pushim, radier).</summary>
        public bool Flat;
        public Box BB;
        public double ZMin, ZMax;
        public bool Convex;
    }

    /// <summary>Buza e shkelësit (vija që shihet kur krahu ngjitet larg shikuesit).</summary>
    internal sealed record Nosing(P2 A, P2 B, double Z, string El);

    internal sealed class Model3
    {
        public List<Piece> Pieces = new();
        public List<Nosing> Nosings = new();
        public List<StairFlight> Straight = new();
        public HashSet<string> StairIds = new();
    }

    static Piece Make(string el, List<P2> foot, Func<P2, double> top, Func<P2, double> bot, bool linear = true, List<List<P2>>? holes = null)
    {
        var pc = new Piece { El = el, Foot = foot, Top = top, Bot = bot, Linear = linear, Holes = holes ?? new() };
        pc.BB = Geo.BoundsOf(foot);
        var probe = foot.Concat(new[] { pc.BB.Center }).ToList();
        pc.ZMin = probe.Min(q => Math.Min(bot(q), top(q))) - 1;
        pc.ZMax = probe.Max(q => Math.Max(bot(q), top(q))) + 1;
        pc.Flat = linear && probe.All(q => Math.Abs(top(q) - top(foot[0])) < 1 && Math.Abs(bot(q) - bot(foot[0])) < 1);
        pc.Convex = holes is not { Count: > 0 } && IsConvex(foot);
        return pc;
    }

    static bool IsConvex(List<P2> p)
    {
        int sign = 0;
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[i]; var b = p[(i + 1) % p.Count]; var c = p[(i + 2) % p.Count];
            double cr = Cross(b - a, c - b);
            if (Math.Abs(cr) < 1e-6 * Math.Max(1, (b - a).Len * (c - b).Len)) continue;
            int s = Math.Sign(cr);
            if (sign == 0) sign = s; else if (s != sign) return false;
        }
        return true;
    }

    static double Cross(P2 a, P2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>Plani i faqes sipër (katrorët më të vegjël): soletat e pjerrëta / rampat.</summary>
    static Func<P2, double> PlaneOf(IReadOnlyList<P3> pts)
    {
        double z0 = pts.Average(q => q.Z);
        if (pts.All(q => Math.Abs(q.Z - z0) < 1)) return _ => z0;
        double mx = pts.Average(q => q.X), my = pts.Average(q => q.Y);
        double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0;
        foreach (var q in pts) { double x = q.X - mx, y = q.Y - my, z = q.Z - z0; sxx += x * x; sxy += x * y; syy += y * y; sxz += x * z; syz += y * z; }
        double det = sxx * syy - sxy * sxy;
        if (Math.Abs(det) < 1e-9) return _ => z0;
        double b = (sxz * syy - syz * sxy) / det, c = (syz * sxx - sxz * sxy) / det;
        return q => z0 + b * (q.X - mx) + c * (q.Y - my);
    }

    internal static Model3 Build(VkProject p, Urim r, Box region, List<string> warn)
    {
        var m = new Model3();
        bool Near(IEnumerable<P2> pts) { var b = Geo.BoundsOf(pts); return !b.IsEmpty && b.MinX <= region.MaxX && b.MaxX >= region.MinX && b.MinY <= region.MaxY && b.MaxY >= region.MinY; }
        var straight = StairDesign.Flights(p, r).ToDictionary(f => f.Id);
        foreach (var e in p.Elements)
        {
            try
            {
                switch (e.Cat)
                {
                    case Cat.Slab or Cat.Foundation when e.Outline.Count >= 3:
                    {
                        var foot = e.Outline.Select(q => q.XY).ToList();
                        if (!Near(foot)) break;
                        var top = PlaneOf(e.Outline);
                        double t = e.B > 0 ? e.B : e.Cat == Cat.Foundation ? r.DefaultFoundation : r.DefaultSlab;
                        var holes = e.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).ToList();
                        m.Pieces.Add(Make(e.Id, foot, top, q => top(q) - t, true, holes));
                        break;
                    }
                    case Cat.Beam:
                    {
                        var a = e.P1.XY; var b = e.P2.XY; double L = (b - a).Len;
                        if (L < 1 || e.B <= 0) break;
                        var d = (b - a) / L; var n = d.Perp * (e.B / 2);
                        var foot = new List<P2> { a - n, b - n, b + n, a + n };
                        if (!Near(foot)) break;
                        double h = e.H > 0 ? e.H : 500, z1 = e.P1.Z, z2 = e.P2.Z;
                        double Top(P2 q) => z1 + (z2 - z1) * Math.Clamp((q - a).Dot(d) / L, 0, 1);
                        m.Pieces.Add(Make(e.Id, foot, Top, q => Top(q) - h));
                        break;
                    }
                    case Cat.Wall:
                    {
                        var a = e.P1.XY; var b = e.P2.XY; double L = (b - a).Len;
                        if (L < 1 || e.B <= 0) break;
                        var d = (b - a) / L; var n = d.Perp * (e.B / 2);
                        if (!Near(new[] { a - n, b + n })) break;
                        double z0 = e.P1.Z, z1 = Beams.WallTop(p, e);
                        List<P2> Seg(double s0, double s1) => new() { a + d * s0 - n, a + d * s1 - n, a + d * s1 + n, a + d * s0 + n };
                        // hapjet: muri ndahet përgjatë boshtit (poshtë parapetit dhe sipër arkitrës)
                        var ops = e.Openings.Where(o => o.Width > 0 && o.Offset < L).OrderBy(o => o.Offset).ToList();
                        double s = 0;
                        foreach (var o in ops)
                        {
                            double o0 = Math.Max(s, o.Offset), o1 = Math.Min(L, o.Offset + o.Width);
                            if (o1 <= o0) continue;
                            if (o0 > s + 1) m.Pieces.Add(Make(e.Id, Seg(s, o0), _ => z1, _ => z0));
                            if (o.Sill > 1) m.Pieces.Add(Make(e.Id, Seg(o0, o1), _ => z0 + o.Sill, _ => z0));
                            if (z0 + o.Head < z1 - 1) m.Pieces.Add(Make(e.Id, Seg(o0, o1), _ => z1, _ => z0 + o.Head));
                            s = o1;
                        }
                        if (L > s + 1) m.Pieces.Add(Make(e.Id, Seg(s, L), _ => z1, _ => z0));
                        break;
                    }
                    case Cat.Column:
                    {
                        var foot = Beams.ColumnFootprint(e);
                        if (foot.Count < 3 || !Near(foot)) break;
                        double z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z);
                        if (z1 - z0 < 1) break;
                        m.Pieces.Add(Make(e.Id, foot, _ => z1, _ => z0));
                        break;
                    }
                    case Cat.Stair when e.Outline.Count >= 3:
                    {
                        if (!Near(e.Outline.Select(q => q.XY))) break;
                        m.StairIds.Add(e.Id);
                        if (!StairForms.IsFlight(e))
                        {
                            var foot = e.Outline.Select(q => q.XY).ToList();
                            double zt = e.P1.Z, t = e.B > 0 ? e.B : r.DefaultSlab;
                            m.Pieces.Add(Make(e.Id, foot, _ => zt, _ => zt - t));
                        }
                        else if (StairForms.Curved(e)) Helical(m, e, e.Path!.ToList() is var ph && ph[0].Z > ph[^1].Z ? ph.AsEnumerable().Reverse().Select(q => q.XY).ToList() : ph.Select(q => q.XY).ToList(), false);
                        else if (StairForms.WinderWalk(e) is { } turn) Helical(m, e, turn, true);
                        else if (straight.TryGetValue(e.Id, out var f)) { Flight(m, f); m.Straight.Add(f); }
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                warn.Add($"Prerjet: elementi {e.Id} nuk u vizatua ({ex.Message}).");
            }
        }
        return m;
    }

    /// <summary>Krahu i drejtë: një copë për çdo shkelës (sipër horizontal, poshtë sipas mënyrës) + pyka nën pllakën e sipërme.</summary>
    static void Flight(Model3 m, StairFlight f)
    {
        if (f.N < 2 || f.G < 1) return;
        var dir = f.Dir; var perp = dir.Perp;
        double w0 = f.W0, w1 = f.W1, Z0 = f.Z0, zu = f.Z1 - f.Z0, R = f.R, G = f.G, sl = f.Slope, tv = f.Tv, T = f.T;
        int N = f.N; double Lh = (N - 1) * G;
        List<P2> Quad(double sa, double sb) => new() { f.From + dir * sa + perp * w0, f.From + dir * sb + perp * w0, f.From + dir * sb + perp * w1, f.From + dir * sa + perp * w1 };
        double S(P2 q) => (q - f.From).Dot(dir);
        void Add(double sa, double sb, double top, Func<P2, double> bot) { if (sb - sa > 0.5) m.Pieces.Add(Make(f.Id, Quad(sa, sb), _ => top, bot)); }
        switch (f.Form)
        {
            case StairForm.Sharre when T < G - 20:
                // pllaka e palosur: shkelësi dhe ngritësi me trashësi t; faqja poshtë = profili i shkallëve i zhvendosur (+t, −t)
                for (int i = 0; i < N - 1; i++)
                {
                    double a = i * G, top = Z0 + (i + 1) * R;
                    double zr = Z0 + i * R - T, zt = Z0 + (i + 1) * R - T;
                    Add(a, a + T, top, _ => zr);
                    Add(a + T, a + G, top, _ => zt);
                }
                Add(Lh, Lh + T, Z0 + zu, _ => Z0 + (N - 1) * R - T);
                break;
            case StairForm.Konsol:
                // shkelës të veçantë konsolë nga muri
                for (int i = 0; i < N - 1; i++)
                {
                    double top = Z0 + (i + 1) * R;
                    Add(i * G, (i + 1) * G, top, _ => top - T);
                }
                break;
            default:
            {
                // pllakë e pjerrët: poshtë = max(faqja e pjerrët, fundi i pllakës së poshtme); gjuri ndan copën
                bool thick = !f.Lower.Landing && (f.Lower.Ground || f.Lower.T > 1.5 * T);
                double baseZ = thick ? 0 : -f.Lower.T, sK = (tv + baseZ) / sl;
                double Soff(P2 q) => Z0 + sl * S(q) - tv;
                for (int i = 0; i < N - 1; i++)
                {
                    double a = i * G, b = (i + 1) * G, top = Z0 + (i + 1) * R;
                    if (sK > a + 1 && sK < b - 1) { Add(a, sK, top, _ => Z0 + baseZ); Add(sK, b, top, Soff); }
                    else if (sK >= b) Add(a, b, top, _ => Z0 + baseZ);
                    else Add(a, b, top, Soff);
                }
                double sKU = (zu - f.Upper.T + tv) / sl;
                if (sKU > Lh + 1) Add(Lh, sKU, Z0 + zu, Soff);
                break;
            }
        }
        for (int i = 0; i < N - 1; i++)
        {
            var c = f.From + dir * (i * G);
            m.Nosings.Add(new Nosing(c + perp * w0, c + perp * w1, Z0 + (i + 1) * R, f.Id));
        }
    }

    /// <summary>Krahu i lakuar: shkelësit si pyka ndërmjet normaleve të vijës së ecjes; faqja poshtë helikoide.</summary>
    static void Helical(Model3 m, Element e, List<P2> path, bool winder)
    {
        var pts = new List<P2> { path[0] };
        foreach (var q in path.Skip(1)) if ((q - pts[^1]).Len > 1) pts.Add(q);
        if (pts.Count < 2) return;
        double Z0 = Math.Min(e.P1.Z, e.P2.Z), Z1 = Math.Max(e.P1.Z, e.P2.Z);
        int N = e.Steps > 1 ? e.Steps : Math.Max(2, (int)Math.Round((Z1 - Z0) / 175));
        double R = (Z1 - Z0) / N, T = e.B > 0 ? e.B : 200;
        var cum = new List<double> { 0 };
        for (int i = 1; i < pts.Count; i++) cum.Add(cum[^1] + (pts[i] - pts[i - 1]).Len);
        double Lw = cum[^1], Gw = Lw / (N - 1), sl = R / Gw, tv = T * Math.Sqrt(1 + sl * sl);
        // tangjentet në kulme (mesatarja e brinjëve fqinje), të interpoluara përgjatë brinjës
        var seg = Enumerable.Range(0, pts.Count - 1).Select(i => (pts[i + 1] - pts[i]).Unit).ToList();
        var tv0 = new List<P2>();
        for (int i = 0; i < pts.Count; i++)
        {
            var t = i == 0 ? seg[0] : i == pts.Count - 1 ? seg[^1] : (seg[i - 1] + seg[i]);
            tv0.Add(t.Len > 1e-9 ? t.Unit : seg[Math.Min(i, seg.Count - 1)]);
        }
        (P2 P, P2 Tn) At(double s)
        {
            if (s <= 0) return (pts[0] + seg[0] * s, tv0[0]);
            if (s >= Lw) return (pts[^1] + seg[^1] * (s - Lw), tv0[^1]);
            int i = cum.FindLastIndex(c => c <= s); if (i >= pts.Count - 1) i = pts.Count - 2;
            double l = (cum[i + 1] - cum[i]), a = l > 0 ? (s - cum[i]) / l : 0;
            var tn = tv0[i] * (1 - a) + tv0[i + 1] * a;
            return (pts[i] + (pts[i + 1] - pts[i]) * a, tn.Len > 1e-9 ? tn.Unit : seg[i]);
        }
        // gjysmëgjerësitë nga konturi, në mes të vijës
        var ol = e.Outline.Select(q => q.XY).ToList();
        var (pm, tm) = At(Lw / 2 + 0.37);
        double Hit(P2 dir) { var h = Geo.Ray(ol, pm, dir); return h is { } x ? (x - pm).Len : 600; }
        double wl = Hit(tm.Perp), wr = Hit(tm.Perp * -1);
        // shkelësit e kthyer (L, U): gjerësia ndryshon te qoshja, prandaj çdo ngritje shkon deri te kontura
        double Side(double s, bool left)
        {
            if (!winder) return left ? wl : wr;
            var (c, tn) = At(Math.Clamp(s, 1, Lw - 1)); return Geo.Ray(ol, c, tn.Perp * (left ? 1 : -1)) is { } h ? (h - c).Len : left ? wl : wr;
        }
        // kulmet e konturit ndërmjet dy normaleve (qoshja e jashtme e erashkës)
        IEnumerable<P2> Corners(P2 p0, P2 t0, P2 p1, P2 t1, bool left) => !winder ? Array.Empty<P2>()
            : ol.Where(q => (q - p0).Dot(t0) > 1 && (q - p1).Dot(t1) < -1 && (q - (p0 + p1) / 2).Dot((t0 + t1).Perp) * (left ? 1 : -1) > 0 && (q - (p0 + p1) / 2).Len < 2.5 * (wl + wr));
        void Wedge(double sa, double sb, Func<double, double> top, bool kneeTop)
        {
            int k = Math.Clamp((int)Math.Ceiling(Math.Acos(Math.Clamp(At(sa).Tn.Dot(At(sb).Tn), -1, 1)) / (5 * Math.PI / 180)), 1, 8);
            for (int j = 0; j < k; j++)
            {
                double s0 = sa + (sb - sa) * j / k, s1 = sa + (sb - sa) * (j + 1) / k;
                var (p0, t0) = At(s0); var (p1, t1) = At(s1);
                var foot = new List<P2> { p0 - t0.Perp * Side(s0, false) };
                foot.AddRange(Corners(p0, t0, p1, t1, false).OrderBy(q => (q - p0).Dot(t0))); foot.Add(p1 - t1.Perp * Side(s1, false)); foot.Add(p1 + t1.Perp * Side(s1, true));
                foot.AddRange(Corners(p0, t0, p1, t1, true).OrderByDescending(q => (q - p0).Dot(t0))); foot.Add(p0 + t0.Perp * Side(s0, true));
                double Sq(P2 q)
                {
                    double da = (q - p0).Dot(t0), db = (q - p1).Dot(t1);
                    double lam = Math.Abs(da - db) > 1e-9 ? Math.Clamp(da / (da - db), 0, 1) : 0.5;
                    return s0 + lam * (s1 - s0);
                }
                double zTop = top(s0);
                m.Pieces.Add(Make(e.Id, foot, _ => zTop, q => Z0 + Math.Max(sl * Sq(q) - tv, kneeTop ? double.MinValue : -T), false));
            }
        }
        for (int i = 0; i < N - 1; i++) { int ii = i; Wedge(i * Gw, (i + 1) * Gw, _ => Z0 + (ii + 1) * R, false); }
        double sKU = (N * R - T + tv) / sl;
        if (sKU > Lw + 1) Wedge(Lw, sKU, _ => Z1, true);
        for (int i = 0; i < N - 1; i++)
        {
            var (c, tn) = At(i * Gw);
            m.Nosings.Add(new Nosing(c - tn.Perp * Side(i * Gw, false), c + tn.Perp * Side(i * Gw, true), Z0 + (i + 1) * R, e.Id));
        }
    }

    // ==================================================================================================================
    // plani i prerjes dhe gjeometria në (t, z)
    // ==================================================================================================================

    /// <summary>Plani vertikal: O në plan, U = drejtimi djathtas i vizatimit, V = drejtimi i shikimit (thellësia).</summary>
    internal readonly record struct CutPlane(P2 O, P2 U, P2 V)
    {
        public double T(P2 q) => (q - O).Dot(U);
        public double D(P2 q) => (q - O).Dot(V);
        public P2 At(double t, double d) => O + U * t + V * d;
        /// <summary>Shikimi drejt V: djathtas është V e rrotulluar −90° (pamja nuk pasqyrohet).</summary>
        public static CutPlane Looking(P2 o, P2 v) { v = v.Unit; return new CutPlane(o + v * 0.37, new P2(v.Y, -v.X), v); }
    }

    /// <summary>Intervalet e vijës o + dir·λ brenda konturit (pa vrimat).</summary>
    static List<(double A, double B)> Spans(Piece pc, P2 o, P2 dir)
    {
        var ts = new List<double>();
        foreach (var loop in pc.Holes.Prepend(pc.Foot))
            for (int i = 0; i < loop.Count; i++)
            {
                var a = loop[i]; var b = loop[(i + 1) % loop.Count]; var e = b - a;
                double den = Cross(dir, e);
                if (Math.Abs(den) < 1e-12) continue;
                var w = a - o;
                double lam = Cross(w, dir) / den;
                if (lam < 0 || lam >= 1) continue;
                ts.Add(Cross(w, e) / den);
            }
        ts.Sort();
        var res = new List<(double, double)>();
        for (int i = 0; i + 1 < ts.Count; i++)
        {
            if (ts[i + 1] - ts[i] < 0.5) continue;
            var mid = o + dir * ((ts[i] + ts[i + 1]) / 2);
            if (!Geo.Inside(pc.Foot, mid) || pc.Holes.Any(h => Geo.Inside(h, mid))) continue;
            if (res.Count > 0 && Math.Abs(res[^1].Item2 - ts[i]) < 0.5) res[^1] = (res[^1].Item1, ts[i + 1]);
            else res.Add((ts[i], ts[i + 1]));
        }
        return res;
    }

    /// <summary>Prerja e copës në thellësinë d: poligonet në (t, z).</summary>
    static List<List<P2>> CutAt(Piece pc, CutPlane pl, double d)
    {
        var res = new List<List<P2>>();
        foreach (var (a, b) in Spans(pc, pl.At(0, d), pl.U))
        {
            if (b - a < 1) continue;
            int n = pc.Linear ? 2 : Math.Clamp((int)Math.Ceiling((b - a) / 60) + 1, 3, 30);
            var lo = new List<P2>(); var hi = new List<P2>();
            for (int i = 0; i < n; i++)
            {
                double t = a + (b - a) * i / (n - 1);
                var q = pl.At(t, d);
                double zb = pc.Bot(q), zt = pc.Top(q);
                lo.Add(new P2(t, zb)); hi.Add(new P2(t, Math.Max(zt, zb)));
            }
            if (lo.Zip(hi).All(x => x.Second.Y - x.First.Y < 1)) continue;
            hi.Reverse();
            var poly = Geo.Clean(lo.Concat(hi).ToList(), 0.2);
            if (poly.Count >= 3 && Math.Abs(Geo.Area(poly)) > 1) res.Add(poly);
        }
        return res;
    }

    /// <summary>Gjurma e copës pas planit (thellësia 0 … dMax), në (t, z).</summary>
    static List<List<P2>> Seen(Piece pc, CutPlane pl, double dMax)
    {
        var res = new List<List<P2>>();
        if (pc.Convex)
        {
            var f = ClipHalf(pc.Foot, q => pl.D(q) - 0.5);
            f = ClipHalf(f, q => dMax - pl.D(q));
            if (f.Count < 3) return res;
            var v = new List<P2>();
            foreach (var q in f) { v.Add(new P2(pl.T(q), pc.Top(q))); v.Add(new P2(pl.T(q), pc.Bot(q))); }
            if (!pc.Linear)
                for (int i = 0; i < f.Count; i++)
                {
                    var a = f[i]; var b = f[(i + 1) % f.Count];
                    for (int j = 1; j < 4; j++) { var q = a + (b - a) * (j / 4.0); v.Add(new P2(pl.T(q), pc.Bot(q))); }
                }
            var h = Hull(v);
            if (h.Count >= 3 && Math.Abs(Geo.Area(h)) > 1) res.Add(h);
            return res;
        }
        // jo konvekse: prerje në thellësi të njëpasnjëshme; pllakat horizontale – bashkimi i intervaleve
        double dd = pc.Flat ? 80 : 200;
        var ivs = new List<(double A, double B)>();
        for (double d = 1; d <= dMax; d += dd)
        {
            if (pc.Flat) ivs.AddRange(Spans(pc, pl.At(0, d), pl.U));
            else res.AddRange(CutAt(pc, pl, d));
        }
        if (pc.Flat)
        {
            var c = pc.BB.Center; double zt = pc.Top(c), zb = pc.Bot(c);
            foreach (var (a, b) in Merge(ivs)) res.Add(new List<P2> { new(a, zb), new(b, zb), new(b, zt), new(a, zt) });
        }
        return res;
    }

    static List<(double A, double B)> Merge(List<(double A, double B)> ivs)
    {
        var res = new List<(double A, double B)>();
        foreach (var iv in ivs.OrderBy(x => x.A))
        {
            if (res.Count > 0 && iv.A <= res[^1].B + 1) res[^1] = (res[^1].A, Math.Max(res[^1].B, iv.B));
            else res.Add(iv);
        }
        return res;
    }

    static List<P2> ClipHalf(List<P2> poly, Func<P2, double> f)
    {
        var res = new List<P2>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            double fa = f(a), fb = f(b);
            if (fa >= 0) res.Add(a);
            if (fa >= 0 != fb >= 0) res.Add(a + (b - a) * (fa / (fa - fb)));
        }
        return res;
    }

    static List<P2> ClipBox(List<P2> poly, Box w)
    {
        var r = ClipHalf(poly, q => q.X - w.MinX);
        r = ClipHalf(r, q => w.MaxX - q.X);
        r = ClipHalf(r, q => q.Y - w.MinY);
        return ClipHalf(r, q => w.MaxY - q.Y);
    }

    /// <summary>Mbështjellësja konvekse (zinxhiri monoton).</summary>
    static List<P2> Hull(List<P2> pts)
    {
        var p = pts.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
        if (p.Count < 3) return p;
        var h = new List<P2>();
        for (int pass = 0; pass < 2; pass++)
        {
            int start = h.Count;
            foreach (var q in pass == 0 ? p : Enumerable.Reverse(p))
            {
                while (h.Count >= start + 2 && Cross(h[^1] - h[^2], q - h[^2]) <= 1e-9) h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
        }
        return h;
    }

    /// <summary>Thellësia e parë ku rrezja e shikimit në (t, z) godet copën (null = nuk e godet).</summary>
    static double? DepthAt(Piece pc, CutPlane pl, double t, double z)
    {
        if (z < pc.ZMin || z > pc.ZMax) return null;
        foreach (var (a0, b) in Spans(pc, pl.At(t, 0), pl.V))
        {
            if (b <= 0) continue;
            double a = Math.Max(a0, 0);
            int n = pc.Linear ? 1 : Math.Clamp((int)Math.Ceiling((b - a) / 80), 2, 20);
            double g1p = 0, g2p = 0;
            for (int i = 0; i <= n; i++)
            {
                double d = a + (b - a) * i / n;
                var q = pl.At(t, d);
                double g1 = z - pc.Bot(q) + 1, g2 = pc.Top(q) - z + 1;
                if (i == 0) { if (g1 >= 0 && g2 >= 0) return d; }
                else
                {
                    // segmenti (i−1, i): pjesa ku të dyja ≥ 0
                    double lo = 0, hi = 1;
                    foreach (var (ga, gb) in new[] { (g1p, g1), (g2p, g2) })
                    {
                        if (ga >= 0 && gb >= 0) continue;
                        if (ga < 0 && gb < 0) { lo = 2; break; }
                        double x = ga / (ga - gb);
                        if (ga < 0) lo = Math.Max(lo, x); else hi = Math.Min(hi, x);
                    }
                    if (lo <= hi) return a + (b - a) * (i - 1 + lo) / n;
                }
                g1p = g1; g2p = g2;
            }
        }
        return null;
    }

    // ==================================================================================================================
    // vijat: konturi i bashkimit, me pjesët e fshehura të hequra
    // ==================================================================================================================

    sealed class Poly
    {
        public List<P2> P = new();
        public Box BB;
        public Poly(List<P2> p) { P = p; BB = Geo.BoundsOf(p); }
        public bool In(P2 q) => q.X >= BB.MinX && q.X <= BB.MaxX && q.Y >= BB.MinY && q.Y <= BB.MaxY && Geo.Inside(P, q);
    }

    /// <summary>Vendi i shenjës së kuotës mbi pushim (mm letër): sa më afër mesit, në anën ku shkrimi dhe trekëndëshi priten nga sa më pak vija.</summary>
    internal static (P2 At, bool Left) ClearMark(P2 from, double len, string text, IReadOnlyList<(P2 A, P2 B)> lines)
    {
        double w = TextMetrics.Width(text, 2.2); var near = lines.Where(l => Math.Max(l.A.Y, l.B.Y) > from.Y + 0.3 && Math.Min(l.A.Y, l.B.Y) < from.Y + 6).ToList();
        static bool Cut(Box b, P2 p, P2 q)
        {
            double t0 = 0, t1 = 1; var d = q - p;
            foreach (var (o, v, lo, hi) in new[] { (p.X, d.X, b.MinX, b.MaxX), (p.Y, d.Y, b.MinY, b.MaxY) })
            {
                if (Math.Abs(v) < 1e-9) { if (o < lo || o > hi) return false; continue; }
                double a = (lo - o) / v, c = (hi - o) / v; t0 = Math.Max(t0, Math.Min(a, c)); t1 = Math.Min(t1, Math.Max(a, c));
            }
            return t0 <= t1;
        }
        (P2 At, bool Left) best = (from + new P2(len / 2, 0), false); double low = double.MaxValue;
        int n = Math.Max(1, (int)Math.Round((len - 2.4) / 0.5));
        for (int i = 0; i <= n && len > 2.4; i++)
            foreach (bool left in new[] { false, true })
            {
                var at = from + new P2(1.2 + (len - 2.4) * i / n, 0); double x0 = left ? at.X - 2.2 - w : at.X + 2.2;
                var txt = new Box(x0 - 0.4, at.Y + 2.4, x0 + w + 0.4, at.Y + 5.4); var tri = new Box(at.X - 1.2, at.Y + 0.4, at.X + 1.2, at.Y + 2.3);
                double s = near.Count(l => Cut(txt, l.A, l.B)) * 100 + near.Count(l => Cut(tri, l.A, l.B)) * 30 + Math.Abs(at.X - from.X - len / 2) + (left ? 0.1 : 0);
                if (s < low - 1e-9) { low = s; best = (at, left); }
            }
        return best;
    }

    /// <summary>Brinjët e bashkimit të poligoneve (pa brinjët e brendshme dhe pa ato në kufirin e dritares).</summary>
    static List<(P2 A, P2 B)> Outline(List<Poly> polys, Box win, Func<P2, bool> hidden, HashSet<(long, long)> seen)
    {
        var res = new List<(P2 A, P2 B)>();
        bool InAny(P2 q) => polys.Any(x => x.In(q));
        foreach (var pg in polys)
        {
            var p = pg.P;
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                double len = (b - a).Len;
                if (len < 0.5) continue;
                var u = (b - a) / len; var nrm = u.Perp;
                // brinja në kufirin e dritares: aty vendoset vija e thyerjes
                bool onEdge = Math.Abs(a.X - b.X) < 0.5 && (Math.Abs(a.X - win.MinX) < 0.5 || Math.Abs(a.X - win.MaxX) < 0.5)
                           || Math.Abs(a.Y - b.Y) < 0.5 && (Math.Abs(a.Y - win.MinY) < 0.5 || Math.Abs(a.Y - win.MaxY) < 0.5);
                if (onEdge) continue;
                int n = Math.Clamp((int)Math.Ceiling(len / Step), 1, 4000);
                P2? run = null; P2 last = a;
                for (int j = 0; j < n; j++)
                {
                    var s0 = a + u * (len * j / n); var s1 = a + u * (len * (j + 1) / n); var mid = (s0 + s1) / 2;
                    var key = ((long)Math.Round(mid.X / 4), (long)Math.Round(mid.Y / 4));
                    bool draw = !(InAny(mid + nrm * Eps) && InAny(mid - nrm * Eps)) && !hidden(mid) && seen.Add(key);
                    if (draw) { run ??= s0; last = s1; }
                    else if (run is { } r0) { res.Add((r0, last)); run = null; }
                }
                if (run is { } r1) res.Add((r1, last));
            }
        }
        return res;
    }

    // ==================================================================================================================
    // pamja e prerjes
    // ==================================================================================================================

    internal sealed record SectionResult(Drawing D, int CutCount, int SeenCount);

    internal static SectionResult Section(VkProject p, Model3 m, StairTower tw, CutPlane pl, string name, int scale,
                                          Dictionary<string, (FlightDesign Fd, StairFlight F)> bars, string? barsRef, bool flightDims = true)
    {
        double k = 1.0 / scale;
        var d = new Drawing($"prerja {name}") { Tag = $"{StairDesign.Kind}:{tw.Flights[0].Id}@{scale}" };
        P2 M(P2 q) => new(q.X * k, q.Y * k);
        // dritarja: shkalla ±0.90 m dhe akset deri në 1.50 m larg saj (+0.50 m), nga nën radierin te mbi katin e fundit
        var towerPts = tw.All.SelectMany(e => e.Outline.Select(q => q.XY)).ToList();
        double tA = towerPts.Min(pl.T), tB = towerPts.Max(pl.T);
        double t0 = tA - 900, t1 = tB + 900;
        var gridT = new List<(double T, string Name)>();
        foreach (var g in p.Grids.Where(g => g.C is null))
        {
            var gd = g.B - g.A; double den = Cross(pl.U, gd);
            if (Math.Abs(den) < 1e-9 * gd.Len) continue;
            var w = g.A - pl.O; double lam = Cross(w, pl.U) / den;
            if (lam < -0.05 || lam > 1.05) continue;
            double t = Cross(w, gd) / den;
            if (t > tA - GridNear && t < tB + GridNear) gridT.Add((t, g.Name));
        }
        if (gridT.Count > 0) { t0 = Math.Min(t0, gridT.Min(x => x.T) - 300); t1 = Math.Max(t1, gridT.Max(x => x.T) + 300); }
        gridT = gridT.Where(x => x.T >= t0 && x.T <= t1).GroupBy(x => Math.Round(x.T / 50)).Select(g => g.First()).OrderBy(x => x.T).ToList();
        double z0 = tw.Z0 - 900, z1 = tw.Z1 + 800;
        var win = new Box(t0, z0, t1, z1);
        var dBox = towerPts.Select(pl.D).ToList();
        double dMax = Math.Max(400, dBox.Max() + 400);

        // ---- copat e prera (d = 0) dhe ato që shihen
        var cut = new List<(Piece Pc, Poly Pg)>();
        foreach (var pc in m.Pieces)
        {
            var dd = pc.Foot.Select(pl.D).ToList();
            if (dd.Min() > 0.5 || dd.Max() < -0.5) continue;
            foreach (var pg in CutAt(pc, pl, 0)) { var c = ClipBox(pg, win); if (c.Count >= 3 && Math.Abs(Geo.Area(c)) > 1) cut.Add((pc, new Poly(c))); }
        }
        var cutPolys = cut.Select(x => x.Pg).ToList();
        bool InCut(P2 q) => cutPolys.Any(x => x.In(q));
        // kutitë (t, z, thellësia) për provat e shpejta të fshehjes
        var boxOf = m.Pieces.ToDictionary(pc => pc, pc =>
        {
            var ts = pc.Foot.Select(pl.T).ToList(); var ds = pc.Foot.Select(pl.D).ToList();
            return (Pc: pc, T0: ts.Min(), T1: ts.Max(), D0: ds.Min(), D1: ds.Max());
        });
        var boxes = boxOf.Values.Where(b => b.D1 > -0.5 && b.D0 < dMax + 2000).ToList();
        var probes = new[] { (0.0, 0.0), (0.0, Eps), (0.0, -Eps), (Eps, 0.0), (-Eps, 0.0) };
        // thellësia e elementit vetë te pika e konturit të tij (rrezja ngjitur, ose skaji i tij më i afërt)
        double Front(List<Piece> own, double t, double z)
        {
            double best = double.MaxValue;
            foreach (var pc in own)
            {
                var b = boxOf[pc];
                if (t < b.T0 - Eps - 1 || t > b.T1 + Eps + 1) continue;
                foreach (var (dt, dz) in probes)
                    if (DepthAt(pc, pl, t + dt, z + dz) is { } x && x < best) best = x;
            }
            if (best == double.MaxValue) best = Math.Max(0, own.Min(pc => boxOf[pc].D0));
            return best;
        }
        bool Hidden(double t, double z, double dA)
        {
            foreach (var b in boxes)
            {
                if (t < b.T0 - 1 || t > b.T1 + 1 || z < b.Pc.ZMin || z > b.Pc.ZMax || b.D0 > dA - 30) continue;
                if (DepthAt(b.Pc, pl, t, z) is { } x && x < dA - 30) return true;
            }
            return false;
        }

        // vijat e akseve (nën gjithçka)
        foreach (var (t, _) in gridT) d.L(M(new P2(t, z0 - 300)), M(new P2(t, z1)), Layers.Grid);
        // ---- të shikuarat: për çdo element bashkimi i gjurmëve, pa pjesët pas betonit të prerë dhe pas elementeve më të afërt
        var seenLines = new List<(P2 A, P2 B)>();
        var dup = new HashSet<(long, long)>();
        int seenCount = 0;
        foreach (var g in m.Pieces.GroupBy(pc => pc.El))
        {
            var own = g.ToList();
            var polys = new List<Poly>();
            foreach (var pc in own)
            {
                var dd = pc.Foot.Select(pl.D).ToList();
                if (dd.Max() <= 0.5 || dd.Min() > dMax) continue;
                foreach (var s in Seen(pc, pl, dMax)) { var c = ClipBox(s, win); if (c.Count >= 3 && Math.Abs(Geo.Area(c)) > 1) polys.Add(new Poly(c)); }
            }
            if (polys.Count == 0) continue;
            var lines = Outline(polys, win, q => InCut(q) || Hidden(q.X, q.Y, Front(own, q.X, q.Y)), dup);
            if (lines.Count > 0) seenCount++;
            seenLines.AddRange(lines);
        }
        // buzët e shkelësve (krahët që ngjiten larg shikuesit)
        foreach (var ns in m.Nosings)
        {
            double ta = pl.T(ns.A), tb = pl.T(ns.B);
            if (Math.Abs(tb - ta) < 5 || ns.Z < z0 || ns.Z > z1) continue;
            int n = Math.Clamp((int)Math.Ceiling(Math.Abs(tb - ta) / Step), 1, 400);
            P2? run = null; P2 last = default;
            for (int j = 0; j < n; j++)
            {
                double f0 = (double)j / n, f1 = (double)(j + 1) / n, fm = (f0 + f1) / 2;
                var qm = ns.A + (ns.B - ns.A) * fm; double dq = pl.D(qm);
                var s0 = new P2(ta + (tb - ta) * f0, ns.Z); var s1 = new P2(ta + (tb - ta) * f1, ns.Z);
                var mid = (s0 + s1) / 2;
                bool ok = dq > 0.5 && dq <= dMax && mid.X > t0 && mid.X < t1 && !InCut(mid) && !Hidden(mid.X, mid.Y, dq);
                if (ok) { run ??= s0; last = s1; } else if (run is { } r0) { seenLines.Add((r0, last)); run = null; }
            }
            if (run is { } r1) seenLines.Add((r1, last));
        }
        foreach (var (a, b) in seenLines) d.L(M(a), M(b), Layers.Thin);

        // ---- betoni i prerë: mbushja gri, pastaj konturi i bashkimit (pa vija ndarëse ndërmjet elementeve monolitë)
        foreach (var (_, pg) in cut) d.Add(new Hatch(pg.P.Select(M).ToList(), Layers.ConcreteFill));
        foreach (var (a, b) in Outline(cutPolys, win, _ => false, new HashSet<(long, long)>())) d.L(M(a), M(b), Layers.Concrete);
        // vijat e thyerjes në kufijtë e dritares
        foreach (var side in new[] { 0, 1 })
        {
            double x = side == 0 ? t0 : t1;
            var iv = new List<(double A, double B)>();
            foreach (var pg in cutPolys)
            {
                var on = pg.P.Where(q => Math.Abs(q.X - x) < 0.5).Select(q => q.Y).ToList();
                if (on.Count >= 2) iv.Add((on.Min(), on.Max()));
            }
            foreach (var (a, b) in Merge(iv)) if (b - a > 20) PileSheet.Zig(d, M(new P2(x, a - 80)), M(new P2(x, b + 80)));
        }

        // ---- hekurat e krahëve të prerë paralel me planin (projektimi i K-SH)
        int nBars = 0;
        foreach (var (id, (fd, f)) in bars)
        {
            if (Math.Abs(f.Dir.Dot(pl.U)) < 0.95) continue;
            double dd = pl.D(f.From + f.Dir.Perp * ((f.W0 + f.W1) / 2));
            if (Math.Abs(dd) > (f.W1 - f.W0) / 2) continue;
            foreach (var b in fd.Bars.Where(b => b.Path.Count >= 2 && (b.Name.StartsWith("kryesoret") || b.Name.StartsWith("poshtë") || b.Name.StartsWith("sipër"))))
            {
                var pts = b.Path.Select(q => M(new P2(pl.T(f.From + f.Dir * q.X), f.Z0 + q.Y))).ToList();
                if (pts.Any(q => q.X < t0 * k - 1 || q.X > t1 * k + 1)) continue;
                d.Add(new PLine(pts, false, Layers.Bar)); nBars++;
            }
        }

        // ---- kuotat, nivelet, akset
        var e0 = d.Extents;
        foreach (var lv in p.LevelsOf(tw.Tower).Where(l => l.Elev >= z0 && l.Elev <= z1))
            d.LevelMark(new P2(t0 * k - 3, lv.Elev * k), Num.Level(lv.Elev), lv.Name, true);
        // pushimet e prera: kuota mbi pushim, ku shkrimi nuk e pret vija e krahut, e kangjellës ose e aksit
        var over = seenLines.Concat(Outline(cutPolys, win, _ => false, new HashSet<(long, long)>())).Concat(gridT.Select(g => (new P2(g.Item1, z0 - 300), new P2(g.Item1, z1)))).Select(x => (A: M(x.Item1), B: M(x.Item2))).ToList();
        foreach (var ld in tw.Landings)
        {
            var mine = cut.Where(x => x.Pc.El == ld.Id).ToList();
            if (mine.Count == 0) continue;
            var bb = Geo.BoundsOf(mine.SelectMany(x => x.Pg.P));
            if (p.LevelsOf(tw.Tower).Any(l => Math.Abs(l.Elev - ld.P1.Z) < 30)) continue;
            var (at, left) = ClearMark(M(new P2(bb.MinX, bb.MaxY)) + new P2(0, 0.2), bb.W * k, Num.Level(ld.P1.Z), over);
            d.LevelMark(at, Num.Level(ld.P1.Z), "", left);
        }
        // vertikalet djathtas: krahët (n×r) dhe katet; në shkallë të vogël "10×17=170" që nuk hyn mes shenjave mbetet "170"
        string? Short(string s, double len) => scale <= 50 || TextMetrics.Width(s, 1.8) + 1 <= len * k ? s : null;
        double xV = t1 * k + 7, xS = flightDims ? xV + 11 : xV;
        var fl = tw.Flights.Select(f => (Z0: Math.Min(f.P1.Z, f.P2.Z), Z1: Math.Max(f.P1.Z, f.P2.Z), N: f.Steps)).OrderBy(x => x.Z0).ToList();
        foreach (var x in fl.GroupBy(x => Math.Round(x.Z0 / 10)).Select(g => g.First()).Where(_ => flightDims))
        {
            int n = x.N > 0 ? x.N : Math.Max(1, (int)Math.Round((x.Z1 - x.Z0) / 175));
            d.Add(new Dim(new P2(xV, x.Z1 * k), new P2(xV, x.Z0 * k), 0, scale, Layers.Dim, Short($"{n}×{Num.F((x.Z1 - x.Z0) / n / 10, "0.0#")}={Num.Cm(x.Z1 - x.Z0)}", x.Z1 - x.Z0)));
        }
        var lvs = p.LevelsOf(tw.Tower).Select(l => l.Elev).Where(z => z >= tw.Z0 - 30 && z <= tw.Z1 + 30).OrderBy(z => z).ToList();
        for (int i = 0; i + 1 < lvs.Count; i++) d.Add(new Dim(new P2(xS, lvs[i + 1] * k), new P2(xS, lvs[i] * k), 0, scale, Layers.Dim));
        // horizontalet poshtë: akset dhe skajet e shkallës së prerë
        var marks = new List<(double T, string? Ov, double To)>();
        foreach (var (t, _) in gridT) marks.Add((t, null, 0));
        foreach (var f in m.Straight.Where(f => tw.Flights.Any(e => e.Id == f.Id)))
        {
            var mine = cut.Where(x => x.Pc.El == f.Id).ToList();
            if (mine.Count == 0) continue;
            double ta = mine.Min(x => x.Pg.BB.MinX), tb = mine.Max(x => x.Pg.BB.MaxX);
            bool par = Math.Abs(f.Dir.Dot(pl.U)) > 0.95;
            if (par)
            {
                double r0 = pl.T(f.From), r1 = pl.T(f.To);
                marks.Add((Math.Min(r0, r1), Short($"{f.N - 1}×{Num.Step(f.G)}={Num.Cm((f.N - 1) * f.G)}", Math.Abs(r1 - r0)), Math.Max(r0, r1)));
                marks.Add((Math.Max(r0, r1), null, 0));
            }
            else { marks.Add((ta, null, 0)); marks.Add((tb, null, 0)); }
        }
        foreach (var e in tw.Flights.Where(e => StairForms.WinderWalk(e) is not null))
        {
            var mine = cut.Where(x => x.Pc.El == e.Id).ToList(); if (mine.Count == 0) continue;
            marks.Add((mine.Min(x => x.Pg.BB.MinX), null, 0)); marks.Add((mine.Max(x => x.Pg.BB.MaxX), null, 0));
        }
        foreach (var ld in tw.Landings)
            foreach (var x in cut.Where(x => x.Pc.El == ld.Id)) { marks.Add((x.Pg.BB.MinX, null, 0)); marks.Add((x.Pg.BB.MaxX, null, 0)); }
        var ms = marks.Where(x => x.T > t0 + 1 && x.T < t1 - 1).OrderBy(x => x.T).ToList();
        var chain = new List<(double T, string? Ov, double To)>();
        foreach (var x in ms)
        {
            if (chain.Count > 0 && Math.Abs(chain[^1].T - x.T) < 30) { if (x.Ov is not null && chain[^1].Ov is null) chain[^1] = x; continue; }
            chain.Add(x);
        }
        double yD = z0 * k - 7;
        for (int i = 0; i + 1 < chain.Count; i++)
        {
            string? ov = chain[i].Ov is { } o && Math.Abs(chain[i].To - chain[i + 1].T) < 30 ? o : null;
            d.Add(new Dim(new P2(chain[i].T * k, yD), new P2(chain[i + 1].T * k, yD), 0, scale, Layers.Dim, ov));
        }
        foreach (var (t, nm) in gridT) d.GridBubble(new P2(t * k, yD - 9), nm, 3);
        var ee = d.Extents;
        bool sub = nBars > 0 && barsRef is not null;
        d.ViewTitle(new P2(ee.MinX, ee.MaxY + (sub ? 8 : 5)), $"PRERJA {name}-{name} – SHKALLA {tw.Name}", $"SH. 1:{scale}");
        if (sub) d.T(new P2(ee.MinX, ee.MaxY + 2), 1.8, $"hekurat e krahëve të prerë sipas {barsRef}", Layers.Text);
        return new SectionResult(d, cut.Select(x => x.Pc.El).Distinct().Count(), seenCount);
    }

    // ==================================================================================================================
    // planet e prerjeve: A-A përgjatë krahut të parë, B-B tërthor (ose përgjatë krahut pingul)
    // ==================================================================================================================

    internal static (CutPlane A, CutPlane B) Planes(StairTower tw, Model3 m)
    {
        var first = tw.Storeys.Count > 0 ? tw.Storeys[0].Flights : tw.Flights;
        var bb = tw.Bounds; var c = bb.Center;
        var curved = first.FirstOrDefault(StairForms.Curved);
        if (curved is not null)
        {
            // helikoidale: qendra nga rrethi nëpër tri pika të vijës së ecjes; A-A pingul me ngjitjen e parë, B-B pingul me të
            var path = curved.Path!;
            var o = Circum(path[0].XY, path[path.Count / 2].XY, path[^1].XY) ?? c;
            // A-A përgjatë rrezes së ngritjes së parë (nëpër qendër), B-B pingul me të
            var low = path[0].Z <= path[^1].Z ? path[0].XY : path[^1].XY;
            var u = (low - o).Len > 1 ? (low - o).Unit : StairForms.Dir(curved).Perp;
            var t0 = StairForms.Dir(curved);
            var vA = u.Perp; if (vA.Dot(t0) < 0) vA = vA * -1;
            return (CutPlane.Looking(o, vA), CutPlane.Looking(o, u * -1));
        }
        // me shkelës të kthyer: A-A përgjatë pjesës më të gjatë të vijës së ecjes, B-B përgjatë pjesës ku nis (ose tërthor)
        if (first.OrderBy(e => Math.Min(e.P1.Z, e.P2.Z)).Select(StairForms.WinderWalk).FirstOrDefault(w => w is not null) is { } walk)
        {
            var legs = Enumerable.Range(1, walk.Count - 1).Select(i => (A: walk[i - 1], B: walk[i])).ToList(); var g = legs.MaxBy(x => (x.B - x.A).Len); var u = (g.B - g.A).Unit; var mg = (g.A + g.B) / 2;
            var vA = u.Perp; if ((c - mg).Dot(vA) < -1) vA = vA * -1;
            var side = legs.Where(x => Math.Abs((x.B - x.A).Unit.Dot(u)) < 0.2 && (x.B - x.A).Len > 150).Select(x => ((P2, P2)?)x).FirstOrDefault();
            if (side is not { } sd) return (CutPlane.Looking(mg, vA), CutPlane.Looking(mg, u));
            var ms = (sd.Item1 + sd.Item2) / 2; var vB = (sd.Item2 - sd.Item1).Unit.Perp; if ((mg - ms).Dot(vB) < -1) vB = vB * -1;
            return (CutPlane.Looking(mg, vA), CutPlane.Looking(ms, vB));
        }
        var fs = first.Select(e => m.Straight.FirstOrDefault(f => f.Id == e.Id)).Where(f => f is not null).Select(f => f!).ToList();
        if (fs.Count == 0)
            return (CutPlane.Looking(c, new P2(0, 1)), CutPlane.Looking(c, new P2(1, 0)));
        var f1 = fs.OrderByDescending(f => (f.N - 1) * f.G).ThenBy(f => f.Z0).First();
        var mid = f1.From + f1.Dir.Perp * ((f1.W0 + f1.W1) / 2);
        // A-A: përgjatë krahut, shikimi drejt qendrës së shkallës (krahët e tjerë shihen pas planit)
        var v = f1.Dir.Perp;
        if ((c - mid).Dot(v) < -1) v = v * -1;
        var A = CutPlane.Looking(mid, v);
        // B-B: përgjatë krahut pingul (L, tre krahë); përndryshe tërthor në mes të krahut të parë, duke parë lart
        var perp = fs.Where(f => Math.Abs(f.Dir.Dot(f1.Dir)) < 0.2).OrderBy(f => f.Z0).FirstOrDefault();
        if (perp is not null)
        {
            var mp = perp.From + perp.Dir.Perp * ((perp.W0 + perp.W1) / 2);
            var vb = perp.Dir.Perp;
            if ((c - mp).Dot(vb) < -1) vb = vb * -1;
            return (A, CutPlane.Looking(mp, vb));
        }
        // në mes të një shkelësi (jo mbi vijën e ngritjes)
        var mb = f1.From + f1.Dir * ((Math.Floor((f1.N - 1) / 2.0) + 0.5) * f1.G) + f1.Dir.Perp * ((f1.W0 + f1.W1) / 2);
        return (A, CutPlane.Looking(mb, f1.Dir));
    }

    static P2? Circum(P2 a, P2 b, P2 c)
    {
        double d = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
        if (Math.Abs(d) < 1e-9) return null;
        double a2 = a.X * a.X + a.Y * a.Y, b2 = b.X * b.X + b.Y * b.Y, c2 = c.X * c.X + c.Y * c.Y;
        return new P2((a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d, (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d);
    }

    // ==================================================================================================================
    // plani i vendosjes së prerjeve
    // ==================================================================================================================

    internal static Drawing KeyPlan(VkProject p, Model3 m, StairTower tw, CutPlane a, CutPlane b, int scale)
    {
        double k = 1.0 / scale;
        var d = new Drawing("plani i prerjeve") { Tag = $"{StairDesign.Kind}:{tw.Flights[0].Id}@{scale}" };
        var bb = tw.Bounds;
        var win = new Box(bb.MinX - 900, bb.MinY - 900, bb.MaxX + 900, bb.MaxY + 900);
        // akset deri në 1.50 m larg shkallës futen në dritare (+0.50 m)
        foreach (var g in p.Grids.Where(g => g.C is null))
        {
            var u = (g.B - g.A).Unit;
            if (Math.Abs(u.X) < 0.02 && g.A.X > bb.MinX - GridNear && g.A.X < bb.MaxX + GridNear) { win.MinX = Math.Min(win.MinX, g.A.X - 400); win.MaxX = Math.Max(win.MaxX, g.A.X + 400); }
            if (Math.Abs(u.Y) < 0.02 && g.A.Y > bb.MinY - GridNear && g.A.Y < bb.MaxY + GridNear) { win.MinY = Math.Min(win.MinY, g.A.Y - 400); win.MaxY = Math.Max(win.MaxY, g.A.Y + 400); }
        }
        P2 M(P2 q) => new((q.X - win.MinX) * k, (q.Y - win.MinY) * k);
        var st = tw.Storeys.Count > 0 ? tw.Storeys[0] : (Level: "", Z0: tw.Z0, Z1: tw.Z1, Layout: "", Flights: tw.Flights);
        double zc = st.Z0 + 1200;
        // soleta sipër (konturet e prera me dritaren): hapja e shkallës
        foreach (var s in p.Elements.Where(e => e.Cat == Cat.Slab && e.Outline.Count >= 3 && Math.Abs(e.Outline.Average(q => q.Z) - st.Z1) < 700))
            foreach (var loop in s.Holes.Prepend(s.Outline))
            {
                var poly = ClipBox(loop.Select(q => q.XY).ToList(), win);
                if (poly.Count < 3) continue;
                for (int i = 0; i < poly.Count; i++)
                {
                    var q0 = poly[i]; var q1 = poly[(i + 1) % poly.Count];
                    bool edge = Math.Abs(q0.X - q1.X) < 0.5 && (Math.Abs(q0.X - win.MinX) < 0.5 || Math.Abs(q0.X - win.MaxX) < 0.5)
                             || Math.Abs(q0.Y - q1.Y) < 0.5 && (Math.Abs(q0.Y - win.MinY) < 0.5 || Math.Abs(q0.Y - win.MaxY) < 0.5);
                    if (!edge) d.L(M(q0), M(q1), Layers.Hidden);
                }
            }
        // kolonat dhe muret e prera në lartësinë e planit
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall))
        {
            List<P2> foot;
            double ez0 = Math.Min(e.P1.Z, e.P2.Z), ez1 = e.Cat == Cat.Wall ? Beams.WallTop(p, e) : Math.Max(e.P1.Z, e.P2.Z);
            if (zc < ez0 || zc > ez1) continue;
            if (e.Cat == Cat.Column) foot = Beams.ColumnFootprint(e);
            else
            {
                var a0 = e.P1.XY; var b0 = e.P2.XY; if ((b0 - a0).Len < 1) continue;
                var n = (b0 - a0).Unit.Perp * (e.B / 2);
                foot = new() { a0 - n, b0 - n, b0 + n, a0 + n };
            }
            var c = ClipBox(foot, win);
            if (c.Count < 3) continue;
            var o = c.Select(M).ToList();
            d.Add(new Hatch(o, Layers.PlanCut));
            d.Add(new PLine(o, true, Layers.Concrete));
        }
        // pushimet dhe krahët e katit të parë
        foreach (var ld in tw.Landings.Where(l => l.P1.Z >= st.Z0 - 30 && l.P1.Z <= st.Z1 + 30))
        {
            var o = ld.Outline.Select(q => M(q.XY)).ToList();
            d.Add(new Hatch(o, Layers.PlanSlabOther));
            d.Add(new PLine(o, true, Layers.Concrete));
            d.T(Geo.Centroid(o), 1.8, Num.Level(ld.P1.Z), Layers.Text, HA.Center, VA.Middle);
        }
        foreach (var e in st.Flights)
        {
            d.Add(new PLine(e.Outline.Select(q => M(q.XY)).ToList(), true, Layers.Concrete));
            var f = m.Straight.FirstOrDefault(x => x.Id == e.Id);
            List<P2> walk;
            if (f is not null)
            {
                var perp = f.Dir.Perp;
                for (int i = 0; i < f.N; i++) { var c = f.From + f.Dir * (i * f.G); d.L(M(c + perp * f.W0), M(c + perp * f.W1), Layers.Thin); }
                double wm = (f.W0 + f.W1) / 2;
                walk = new() { f.From + perp * wm + f.Dir * 100, f.To + perp * wm };
            }
            else
            {
                foreach (var ns in m.Nosings.Where(n => n.El == e.Id)) d.L(M(ns.A), M(ns.B), Layers.Thin);
                if (StairForms.WinderWalk(e) is { } turn) walk = turn;
                else
                {
                    var path = e.Path!.ToList();
                    if (path[0].Z > path[^1].Z) path.Reverse();
                    walk = path.Select(q => q.XY).ToList();
                }
            }
            var wp = walk.Select(M).ToList();
            d.Add(new PLine(wp, false, Layers.Text));
            var ud = (wp[^1] - wp[^2]).Unit; var tip = wp[^1];
            d.Add(new Hatch(new List<P2> { tip + ud * 1.8, tip + ud.Perp * 0.7, tip - ud.Perp * 0.7 }, Layers.Text));
            d.Add(new Circle(wp[0], 0.6, Layers.Text, true));
        }
        // akset
        foreach (var g in p.Grids.Where(g => g.C is null))
        {
            var seg = ClipSeg(g.A, g.B, win);
            if (seg is not { } s) continue;
            d.L(M(s.A), M(s.B), Layers.Grid);
            var u = (g.B - g.A).Unit;
            var end = (s.A - g.A).Dot(u) < (s.B - g.A).Dot(u) ? s.A : s.B;
            d.GridBubble(M(end) - u * 3.5, g.Name, 3);
        }
        // vijat e prerjeve
        foreach (var (pl, nm) in new[] { (a, "A"), (b, "B") })
        {
            var s = ClipSeg(pl.At(-1e5, 0), pl.At(1e5, 0), new Box(win.MinX + 300, win.MinY + 300, win.MaxX - 300, win.MaxY - 300));
            if (s is not { } x) continue;
            PileSheet.Cut(d, M(x.A), M(x.B), pl.V, nm);
        }
        var ext = d.Extents;
        d.ViewTitle(new P2(ext.MinX, ext.MaxY + 5), $"PLANI – SHKALLA {tw.Name} ({st.Level})", $"SH. 1:{scale}");
        return d;
    }

    static (P2 A, P2 B)? ClipSeg(P2 a, P2 b, Box w)
    {
        double t0 = 0, t1 = 1; var dd = b - a;
        foreach (var (p, q) in new[] { (-dd.X, a.X - w.MinX), (dd.X, w.MaxX - a.X), (-dd.Y, a.Y - w.MinY), (dd.Y, w.MaxY - a.Y) })
        {
            if (Math.Abs(p) < 1e-12) { if (q < 0) return null; continue; }
            double r = q / p;
            if (p < 0) t0 = Math.Max(t0, r); else t1 = Math.Min(t1, r);
            if (t0 > t1) return null;
        }
        return (a + dd * t0, a + dd * t1);
    }

    // ==================================================================================================================
    // fleta
    // ==================================================================================================================

    /// <summary>Fleta e prerjeve në lartësi për një shkallë (vertikale: A3V → A2 → A1V → A0V, dhe A2 horizontale për shkallët e ulëta që do të linin gjysmën e A1V bosh; 1:50, në ndërtesat shumë të larta 1:100).</summary>
    public static Sheet? Sheet(VkProject p, Urim r, StairTower tw, List<StairCaseDesign> cases, IReadOnlyList<string> armRefs, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var warn = new List<string>();
        var bb = tw.Bounds;
        var region = new Box(bb.MinX - 6000, bb.MinY - 6000, bb.MaxX + 6000, bb.MaxY + 6000);
        var m = Build(p, r, region, warn);
        if (!m.Pieces.Any(pc => tw.Flights.Any(f => f.Id == pc.El))) return null;
        var (A, B) = Planes(tw, m);
        // hekurat: krahu → projektimi i tipit (katet e njëjta ndajnë të njëjtin projektim)
        var bars = new Dictionary<string, (FlightDesign, StairFlight)>();
        foreach (var g in m.Straight.Where(f => f.Form == StairForm.Monolit && tw.Flights.Any(e => e.Id == f.Id)).GroupBy(f => f.Level))
        {
            var sc = cases.FirstOrDefault(c => c.Mark == tw.Mark && c.Ids.Contains(g.First().Id)) ?? cases.FirstOrDefault(c => c.Mark == tw.Mark && c.Levels.Contains(g.Key));
            if (sc is null) continue;
            var fl = g.OrderBy(f => f.Z0).ThenBy(f => f.Id).ToList();
            for (int i = 0; i < fl.Count && i < sc.Flights.Count; i++) bars[fl[i].Id] = (sc.Flights[i], fl[i]);
        }
        string? refTxt = armRefs.Count > 0 ? string.Join(", ", armRefs) : null;
        // zgjedhja me dorë e kësaj flete ka çelësin e vet (jo të fletëve të armimit të shkallës)
        string own = HeightKey(tw.Name);
        var pk = (opt ?? SheetOptions.Auto).For(own);
        var scales = pk.View is int vs ? new[] { vs } : new[] { 50, 100 };
        foreach (var scale in scales)
        {
            var sa = Section(p, m, tw, A, "A", scale, bars, refTxt);
            var sb = Section(p, m, tw, B, "B", scale, bars, refTxt, flightDims: false);
            double span = Math.Max(bb.W, bb.H) + 2400;
            int ks = span / 50 <= 140 ? 50 : 100;
            var key = KeyPlan(p, m, tw, A, B, ks);
            var table = DataTable(tw);
            // plani dhe tabela njëra nën tjetrën (krah prerjeve) ose krah njëra-tjetrës (rreshti i dytë)
            var layouts = new[]
            {
                new List<Drawing> { sa.D, sb.D, PileSheet.Stack(Gap, key, table) },
                new List<Drawing> { sa.D, sb.D, PileSheet.Beside(Gap * 1.5, key, table) },
            };
            var notes = Notes(p, tw, refTxt);
            foreach (var f in pk.Format is { } ff ? new[] { ff } : scale == 50 || pk.View is not null ? new[] { Formats.A3V, Formats.A2, Formats.A2H, Formats.A1V, Formats.A0V } : new[] { Formats.A0V })
                foreach (var items in layouts)
                {
                    var content = PileSheet.Shelf(f, items);
                    if (content is null || !TitleBlock.NotesFit(f, notes)) continue;
                    return Done(f, content);
                }
            if (scale == scales[^1])
                return Done(pk.Format ?? Formats.A0V, PileSheet.Shelf(pk.Format ?? Formats.A0V, layouts[0], force: true)!,
                            pk.Any ? $"Zgjedhja me dorë ({pk.Text}) nuk e nxë përmbajtjen – zgjidh një format më të madh, shkallë më të vogël ose Auto." : "A0 vertikal: nuk nxë.");

            Sheet Done(SheetFormat f, Drawing content, string? extra = null)
            {
                var sh = new Sheet
                {
                    Format = f, Content = content, Scales = $"1:{scale}, 1:{ks}",
                    Title = $"SHKALLA {tw.Title} – PRERJET NË LARTËSI", Key = own, OptKey = own, Owners = { tw.Mark },
                };
                sh.Notes.AddRange(notes);
                foreach (var w in warn.Concat(Warnings(tw))) sh.Warnings.Add(w);
                if (extra is not null) sh.Warnings.Add(extra);
                if (sa.CutCount == 0 || sb.CutCount == 0) sh.Warnings.Add("Një nga prerjet nuk pret asnjë element.");
                opt?.Apply(sh, p, r);
                return sh;
            }
        }
        return null;
    }

    /// <summary>Çelësi i fletës së prerjeve në lartësi për zgjedhjet me dorë: "SHK1 – prerjet".</summary>
    public static string HeightKey(string mark) => mark + " – prerjet";

    static IEnumerable<string> Warnings(StairTower tw) =>
        tw.Forms.Where(f => f != StairForm.Monolit).Select(f => $"{tw.Mark} – {StairForms.Name(f)}: armimi nuk llogaritet automatikisht (detaj i veçantë).");

    static Drawing DataTable(StairTower tw)
    {
        string[] head = { "Kati", "Paraqitja", "Mënyra", "Krahë", "n × r / g", "B", "t" };
        double[] w = { 30, 34, 20, 11, 24, 9, 8 };
        var rows = tw.Storeys.Select(s =>
        {
            var f = s.Flights;
            // shkallët binjake ose dy krahë krah për krah nuk mblidhen: ngritjet janë ato të një ngjitjeje
            int n = StairForms.Climb(f).Sum(e => e.Steps), twins = StairForms.Twins(f);
            double h = s.Z1 - s.Z0, rr = n > 0 ? h / n : 0;
            var g = f.Where(e => !StairForms.Curved(e) && e.Steps > 1).Select(e => (e.P2.XY - e.P1.XY).Len / (e.Steps - 1)).DefaultIfEmpty(0).Average();
            if (g < 1 && f.FirstOrDefault(StairForms.Curved) is { } c)
            {
                double L = 0; for (int i = 1; i < c.Path!.Count; i++) L += (c.Path[i].XY - c.Path[i - 1].XY).Len;
                g = c.Steps > 1 ? L / (c.Steps - 1) : 0;
            }
            if (g < 1 || f.Any(e => StairForms.WinderWalk(e) is not null))
                g = f.Where(e => e.Steps > 1).Select(e => (W: StairForms.WinderWalk(e), e.Steps)).Where(x => x.W is not null).Select(x => WinderPath.Length(x.W!) / (x.Steps - 1)).DefaultIfEmpty(g).Average();
            double B = f.Select(e => { var d = StairForms.Dir(e).Perp; var ol = e.Outline.Select(q => q.XY).ToList(); return ol.Max(q => q.Dot(d)) - ol.Min(q => q.Dot(d)); }).Min();
            if (f.Any(StairForms.Curved)) B = f.Where(StairForms.Curved).Select(CurvedWidth).Min();
            else if (f.All(e => StairForms.WinderWalk(e) is not null)) B = f.Select(CurvedWidth).Min();
            return new[]
            {
                $"{s.Level} → {Num.Level(s.Z1)}", s.Layout, string.Join(", ", f.Select(StairForms.Of).Distinct().Select(StairForms.Short)),
                (f.Count / twins).ToString(), $"{n}×{Num.F(rr / 10, "0.0#")} / {Num.Cm(g)}", Num.Cm(B), Num.Cm(f.Average(e => e.B)),
            };
        });
        return Blocks.Table($"TË DHËNAT E SHKALLËS {tw.Title} (cm)", head, w, rows);
    }

    static double CurvedWidth(Element e)
    {
        var path = StairForms.WinderWalk(e) ?? e.Path!.Select(q => q.XY).ToList(); int i = path.Count / 2; var mid = path[i];
        var t = (path[Math.Min(path.Count - 1, i + 1)] - path[Math.Max(0, i - 1)]).Unit;
        // krahu me kthesë: gjerësia te pjesa më e gjatë e drejtë, jo te qoshja
        if (e.Path is not { Count: > 1 }) { int j = Enumerable.Range(1, path.Count - 1).MaxBy(q => (path[q] - path[q - 1]).Len); mid = (path[j] + path[j - 1]) / 2; t = (path[j] - path[j - 1]).Unit; }
        var ol = e.Outline.Select(q => q.XY).ToList();
        double w = 0;
        foreach (var dir in new[] { t.Perp, t.Perp * -1 }) if (Geo.Ray(ol, mid, dir) is { } h) w += (h - mid).Len;
        return w;
    }

    static List<string> Notes(VkProject p, StairTower tw, string? refTxt)
    {
        var n = new List<string>
        {
            "Prerjet nga modeli: betoni i prerë gri, pa vija ndarëse ndërmjet elementeve monolitë; vijat e holla – elementet pas planit " +
            "të prerjes (vijat e fshehura të hequra). Kuotat në m, përmasat në cm.",
            $"Shkalla {tw.Mark}: {tw.Layout}; {tw.FormText}. Ngritjet dhe shkelësit sipas tabelës; 2r + g = 60–65 cm.",
        };
        n.Add(refTxt is not null
            ? $"Armimi i krahëve dhe i pushimeve: {refTxt} (prerjet 1:25). Në prerjen A-A hekurat e krahëve të prerë paralel me planin."
            : "Armimi: detaj i veçantë – kjo mënyrë shkalle nuk armohet automatikisht nga pluginu.");
        foreach (var f in tw.Forms.Where(f => f != StairForm.Monolit))
            n.Add(f switch
            {
                StairForm.Helikoidale => "Helikoidale: pllaka punon si tra hapësinor (përkulje + përdredhje); llogaritja me MEF, armimi i dyfishtë, " +
                                         "stafat e mbyllura përgjatë skajeve, ankorimi te soletat.",
                StairForm.Konsol => "Shkelësit konsolë: armimi kryesor sipër, i ankoruar ≥ lbd në mur; muri kontrollohet në përdredhje dhe shtypje lokale.",
                StairForm.Sharre => "Sharrë: pllaka e palosur pa pllakë poshtë; te çdo qoshe e brendshme shufrat kryqëzohen (si gjunjët), rrjeta në të dy faqet.",
                StairForm.Terthore => "Tërthore: pllaka mbështetet te dy muret anësore; kryesoret tërthore poshtë, sipër te muret me ankorim.",
                StairForm.Kthyer => "Me shkelës të kthyer: ngritjet janë ndarë njësoj në vijën e ecjes, në mes të krahut; ndarja e shkelësve te qoshja merret nga arkitektura.",
                _ => "",
            });
        return n.Where(x => x.Length > 0).ToList();
    }
}
