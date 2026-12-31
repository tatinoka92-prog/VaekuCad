using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>Një hapësirë e traut të themelit: kërkesat për hekur dhe forcat (kNm, kN) nga llogaritja mbi tokë elastike.</summary>
public sealed record GroundSpan(double S0, double S1, SpanReq Req, double MBot, double MTop, double VEd, double VRdMax, double Mu);

/// <summary>
/// Trau i themelit (T i përmbysur): brinja është elementi "tra", krahu është pllaka e themelit poshtë saj (ose asgjë, kur trau
/// mbështetet drejtpërdrejt në tokë). Gjeometria del nga <see cref="GroundBeams.Normalize"/>, forcat nga <see cref="GroundBeams.Solve"/>.
/// </summary>
public sealed class GroundBeam
{
    /// <summary>Lartësia e plotë, nga maja e brinjës deri te fundi i krahut.</summary>
    public double H { get; set; }
    /// <summary>Krahu: gjerësia (0 = pa krah), trashësia, zhvendosja e aksit të tij nga brinja (në anën V të traut) dhe id e pllakës.</summary>
    public double Bf { get; set; }
    public double Hf { get; set; }
    public double Off { get; set; }
    public string Flange { get; set; } = "";

    public List<GroundSpan> Spans { get; set; } = new();
    /// <summary>Presioni neto i projektimit në tokë: më i madhi dhe mesatarja përgjatë linjës (kN/m²).</summary>
    public double SigmaMax { get; set; }
    public double SigmaAvg { get; set; }
    /// <summary>Presioni më i vogël (negativ = trau ngrihet nga toka).</summary>
    public double SigmaMin { get; set; }
    /// <summary>Kolonat e linjës e kanë NEd nga MIDAS / Revit; false = vlerësim nga sipërfaqja e ndikimit.</summary>
    public bool NKnown { get; set; } = true;
    public double NSum { get; set; }
}

/// <summary>
/// Trarët e themelit nën rreshtat e kolonave. Llogariten si skarë mbi tokë elastike (Winkler): çdo linjë ndahet në copa 10 cm me
/// matricën e saktë të traut mbi mbështetje elastike, dhe kolonat te kryqëzimet ndahen ndërmjet dy linjave që ulja të jetë e njëjtë.
/// Merret mbështjellësja për ks × 0.5, 1 dhe 2, sepse koeficienti i tokës nuk njihet saktë.
/// </summary>
public static class GroundBeams
{
    public const string Role = "tra themeli";

    static readonly Regex TieRx = new(@"LIDH[EË]S|BALANC|\bTIE\b|STRAP", RegexOptions.IgnoreCase);
    static readonly Regex RibRx = new(@"THEMEL|P[EË]RMBYSUR|FOUND|GROUND|ROVESC|GRADE", RegexOptions.IgnoreCase);
    /// <summary>Dalja më e madhe e krahut nga faqja e brinjës; më shumë se kaq është radier me trarë sipër.</summary>
    const double MaxWing = 1500;

    static P3 Base(Element c) => c.P1.Z <= c.P2.Z ? c.P1 : c.P2;
    static double Top(Element b) => Math.Max(b.P1.Z, b.P2.Z);

    // ==================================================================================================================
    // njohja
    // ==================================================================================================================

    /// <summary>
    /// Trarët e themelit marrin rolin "tra themeli": mbi një pllakë themeli të ngushtë (krahu ≤ 1.5 m nga faqja), ose pa pllakë, kur
    /// në ta mbështeten kolona që nuk kanë themel tjetër. Pllaka poshtë merr rolin "shirit". Idempotent; përmasat rifreskohen.
    /// </summary>
    public static void Normalize(VkProject p, List<Element> cols)
    {
        var found = p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3 && f.Role is "" or "shirit" && f.B > 0).ToList();
        foreach (var b in p.Of(Cat.Beam).Where(b => b.Role is "" or Role && b.B > 0 && b.H > 0 && !TieRx.IsMatch(b.Type + " " + b.Mark)))
        {
            var a = b.P1.XY; var u = b.P2.XY - a;
            if (u.Len < 300 || Math.Abs(b.P1.Z - b.P2.Z) > 20) continue;
            u = u.Unit;
            double top = Top(b), len = (b.P2.XY - a).Len;
            GroundBeam? g = null;
            foreach (var f in found)
            {
                double zf = f.Outline.Max(q => q.Z);
                if (top < zf + 100 || top - b.H > zf + 50 || top - zf > 3000 || PlanSheet.KindOf(f) == SlabKind.Pit) continue;
                if (Wings(f, a, u, len, b.B) is not { } w) continue;
                g = new GroundBeam { H = top - zf + f.B, Bf = w.L + w.R, Hf = f.B, Off = (w.L - w.R) / 2, Flange = f.Id };
                f.Role = "shirit";
                break;
            }
            if (g is null)
            {
                // pa krah: kolonat mbështeten te trau dhe nuk kanë themel tjetër, e poshtë traut nuk ka asgjë që e mban
                double z0 = top - b.H;
                bool Under(P2 q) => found.Any(f => Math.Abs(f.Outline.Max(o => o.Z) - top) < 1500 && Columns.Inside(f.Outline, q));
                var on = cols.Where(c => Base(c).Z >= z0 - 50 && Base(c).Z <= top + 150 && Columns.DistToSeg(Base(c).XY, a, b.P2.XY) <= b.B / 2 + 50 && !Under(Base(c).XY)).ToList();
                if (on.Count < (RibRx.IsMatch(b.Type) ? 1 : 2)) { if (b.Role == Role) { b.Role = ""; b.Ground = null; } continue; }
                bool held = p.Elements.Any(e => e.Cat is Cat.Column && Math.Max(e.P1.Z, e.P2.Z) >= z0 - 100 && Base(e).Z < z0 - 100 && Columns.DistToSeg(Base(e).XY, a, b.P2.XY) <= b.B / 2 + 300
                                                || e.Cat is Cat.Wall && Base(e).Z < z0 - 100 && Base(e).Z + e.H >= z0 - 100
                                                   && new[] { a, b.P2.XY, (a + b.P2.XY) / 2 }.Any(q => Columns.DistToSeg(q, e.P1.XY, e.P2.XY) <= e.B / 2 + 300));
                // mbi një kat tjetër (kolona e poshtme e zhvendosur ose e fshirë) është tra kati që s'mbështetet mirë, jo tra themeli mbi tokë
                held = held || Footings.Held(p, b, 1500) || p.Elements.Any(e => e != b && e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && e.Outline.Max(q => q.Z) < z0 - 1000
                                                                            && Geo.Inside(e.Outline.Select(q => q.XY).ToList(), (a + b.P2.XY) / 2));
                if (held) { if (b.Role == Role) { b.Role = ""; b.Ground = null; } continue; }
                g = new GroundBeam { H = b.H };
            }
            b.Role = Role;
            if (b.Ground is { } o) { o.H = g.H; o.Bf = g.Bf; o.Hf = g.Hf; o.Off = g.Off; o.Flange = g.Flange; }
            else b.Ground = g;
        }
        // roli pa të dhënat e veta (p.sh. një kopje te një kat tjetër, ose kati poshtë u fshi): tra i zakonshëm
        foreach (var b in p.Of(Cat.Beam)) if (b.Role == Role && b.Ground is null) b.Role = "";
    }

    /// <summary>Daljet e pllakës majtas dhe djathtas aksit të traut (mesatarja në tri vende), ose null kur pllaka nuk është krah.</summary>
    static (double L, double R)? Wings(Element f, P2 a, P2 u, double len, double bw)
    {
        var loops = new List<List<P2>> { f.Outline.Select(q => q.XY).ToList() };
        loops.AddRange(f.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()));
        double sl = 0, sr = 0; int n = 0;
        foreach (double t in new[] { 0.25, 0.5, 0.75 })
        {
            var q = a + u * (len * t);
            if (!Geo.Inside(loops[0], q) || loops.Skip(1).Any(h => Geo.Inside(h, q))) { if (t == 0.5) return null; continue; }
            double l = Ray(loops, q, u.Perp), rr = Ray(loops, q, u.Perp * -1);
            if (l > bw / 2 + MaxWing || rr > bw / 2 + MaxWing) { if (t == 0.5) return null; continue; }   // te kryqëzimi me një krah tjetër
            sl += l; sr += rr; n++;
        }
        if (n == 0) return null;
        double L = Num.Round(sl / n, 5), R = Num.Round(sr / n, 5);
        return L + R < bw + 50 ? null : (L, R);
    }

    static double Ray(List<List<P2>> loops, P2 q, P2 d)
    {
        double best = double.MaxValue;
        foreach (var lp in loops)
            for (int i = 0; i < lp.Count; i++)
            {
                var a = lp[i]; var e = lp[(i + 1) % lp.Count] - a;
                double den = d.Cross(e);
                if (Math.Abs(den) < 1e-9) continue;
                double t = (a - q).Cross(e) / den, s = (a - q).Cross(d) / den;
                if (t > 1e-6 && s >= -1e-9 && s <= 1 + 1e-9) best = Math.Min(best, t);
            }
        return best;
    }

    /// <summary>Trau i themelit nën një pikë (kolona ose muri me bazë në kuotën z0), më i larti.</summary>
    public static Element? At(VkProject p, P2 q, double z0) =>
        p.Of(Cat.Beam).Where(b => b.Role == Role && b.Ground is not null && Top(b) - b.H - 50 <= z0 && z0 <= Top(b) + 150 && Columns.DistToSeg(q, b.P1.XY, b.P2.XY) <= b.B / 2 + 50)
                      .OrderByDescending(b => b.Ground!.H).FirstOrDefault();

    // ==================================================================================================================
    // skara mbi tokë elastike
    // ==================================================================================================================

    /// <summary>Një linjë e skarës: nyjet, ngurtësia, gjerësia e takimit dhe matrica e faktorizuar.</summary>
    sealed class Line
    {
        public BeamLine Ln = null!;
        public double[] X = Array.Empty<double>();
        /// <summary>Gjerësia e takimit me tokën dhe EI për çdo copë.</summary>
        public double[] B = Array.Empty<double>(), EI = Array.Empty<double>();
        public readonly List<(double S, double N)> Own = new();
        public readonly List<(double S0, double S1, double N)> Dist = new();
        double[,] f = new double[0, 0];
        double ks;

        /// <summary>Matrica e ngurtësisë (gjerësia e brezit 4), Cholesky.</summary>
        public void Factor(double k)
        {
            ks = k;
            int n = X.Length, m = 2 * n;
            f = new double[m, 4];
            for (int e = 0; e + 1 < n; e++)
            {
                double L = X[e + 1] - X[e], a = EI[e] / (L * L * L), s = k * B[e] * L / 420;
                double[,] q =
                {
                    { 12 * a + 156 * s, 6 * L * a + 22 * L * s, -12 * a + 54 * s, 6 * L * a - 13 * L * s },
                    { 0, 4 * L * L * a + 4 * L * L * s, -6 * L * a + 13 * L * s, 2 * L * L * a - 3 * L * L * s },
                    { 0, 0, 12 * a + 156 * s, -6 * L * a - 22 * L * s },
                    { 0, 0, 0, 4 * L * L * a + 4 * L * L * s },
                };
                for (int i = 0; i < 4; i++) for (int j = i; j < 4; j++) f[2 * e + i, j - i] += q[i, j];
            }
            for (int i = 0; i < m; i++)
            {
                double d = Math.Sqrt(f[i, 0]);
                for (int j = 0; j < 4; j++) f[i, j] /= d;
                for (int j = 1; j < 4 && i + j < m; j++)
                    for (int l = j; l < 4 && i + l < m; l++) f[i + j, l - j] -= f[i, j] * f[i, l];
            }
        }

        public int Elem(double s) => Math.Clamp(Array.BinarySearch(X, s) is var i && i >= 0 ? i : ~i - 1, 0, X.Length - 2);

        static double[] Shape(double t, double L) => new[]
        {
            1 - 3 * t * t + 2 * t * t * t, L * (t - 2 * t * t + t * t * t), 3 * t * t - 2 * t * t * t, L * (t * t * t - t * t),
        };

        public void Point(double[] rhs, double s, double n)
        {
            int e = Elem(s); double L = X[e + 1] - X[e];
            var h = Shape(Math.Clamp((s - X[e]) / L, 0, 1), L);
            for (int i = 0; i < 4; i++) rhs[2 * e + i] += n * h[i];
        }

        public double[] Solve(double[] rhs)
        {
            int m = rhs.Length; var y = (double[])rhs.Clone();
            for (int i = 0; i < m; i++)
            {
                y[i] /= f[i, 0];
                for (int j = 1; j < 4 && i + j < m; j++) y[i + j] -= f[i, j] * y[i];
            }
            for (int i = m - 1; i >= 0; i--)
            {
                for (int j = 1; j < 4 && i + j < m; j++) y[i] -= f[i, j] * y[i + j];
                y[i] /= f[i, 0];
            }
            return y;
        }

        public double W(double[] u, double s)
        {
            int e = Elem(s); double L = X[e + 1] - X[e];
            var h = Shape(Math.Clamp((s - X[e]) / L, 0, 1), L);
            return h[0] * u[2 * e] + h[1] * u[2 * e + 1] + h[2] * u[2 * e + 2] + h[3] * u[2 * e + 3];
        }

        public IEnumerable<(double S, double N)> Loads() => Own.Concat(Dist.SelectMany(q =>
        {
            int k = Math.Max(1, (int)Math.Ceiling((q.S1 - q.S0) / 200));
            return Enumerable.Range(0, k).Select(i => (q.S0 + (i + 0.5) * (q.S1 - q.S0) / k, q.N / k));
        }));

        /// <summary>Forcat te nyjet nga ekuilibri (N, mm): momenti pozitiv = tërheqje poshtë; prerja nga e majta.</summary>
        public (double[] M, double[] V, double[] Sig) Forces(double[] u, IEnumerable<(double S, double N)> loads)
        {
            int n = X.Length; var M = new double[n]; var V = new double[n]; var sig = new double[n];
            var ps = loads.OrderBy(q => q.S).ToList(); int k = 0;
            double v = 0, mo = 0;
            for (int i = 0; i < n; i++) sig[i] = ks * u[2 * i];
            for (int e = 0; e + 1 < n; e++)
            {
                double L = X[e + 1] - X[e], b = ks * B[e], w1 = u[2 * e], t1 = u[2 * e + 1], w2 = u[2 * e + 2], t2 = u[2 * e + 3];
                // ∫q dx dhe ∫q·(L − x) dx me formën kubike të uljes
                double q0 = b * (L / 2 * (w1 + w2) + L * L / 12 * (t1 - t2));
                double q1 = b * L * L * (7 * w1 / 20 + 3 * w2 / 20 + L * (t1 / 20 - t2 / 30));
                double dm = v * L + q1, dv = q0;
                while (k < ps.Count && (ps[k].S <= X[e + 1] || e + 2 == n)) { double s = Math.Clamp(ps[k].S, X[e], X[e + 1]); dv -= ps[k].N; dm -= ps[k].N * (X[e + 1] - s); k++; }
                v += dv; mo += dm;
                V[e + 1] = v; M[e + 1] = mo;
            }
            return (M, V, sig);
        }
    }

    /// <summary>Kryqëzimi i dy linjave: pozitat te secila dhe ngarkesa e kolonës aty (N).</summary>
    sealed record Cross(int A, int B, double Sa, double Sb, double N);

    static double Inertia(double bw, double h, double bf, double hf)
    {
        if (bf <= bw || hf <= 0) return bw * h * h * h / 12;
        double a1 = bw * h, a2 = (bf - bw) * hf, y1 = h / 2, y2 = hf / 2, y = (a1 * y1 + a2 * y2) / (a1 + a2);
        return bw * h * h * h / 12 + a1 * (y1 - y) * (y1 - y) + (bf - bw) * hf * hf * hf / 12 + a2 * (y2 - y) * (y2 - y);
    }

    /// <summary>Forcat dhe kërkesat e të gjithë trarëve të themelit, në <see cref="GroundBeam.Spans"/>.</summary>
    public static void Solve(VkProject p, Urim r, List<string>? log = null)
    {
        if (!p.Elements.Any(e => e.Role == Role)) return;
        foreach (var e in p.Elements) if (e.Role == Role) e.Ground!.Spans.Clear();
        var bls = Beams.Lines(p).Where(l => l.Spans.Count > 0 && l.Elements.Any(e => e.Role == Role)).ToList();
        Dictionary<string, double>? take = null;
        bool known = true;
        double N(Element e)
        {
            // baza: shtypja më e madhe e projektimit; pa MIDAS vlerësohet nga sipërfaqja e ndikimit
            if (e.Req is { Foot: > 0 } q) return q.Foot * 1000;
            known = false;
            take ??= Takedown.Of(p, r, 1);
            return Math.Max(0, take.GetValueOrDefault(e.Id)) * r.SlsFactor * 1000;
        }

        var lines = new List<Line>(); var knownOf = new List<bool>();
        double Ecm(Element e) => 22000 * Math.Pow((r.Of(e).Fck + 8) / 10.0, 0.3);
        foreach (var ln in bls)
        {
            int n = Math.Clamp((int)Math.Ceiling(ln.Length / 100), 20, 1500);
            var q = new Line { Ln = ln, X = Enumerable.Range(0, n + 1).Select(i => ln.S0 + ln.Length * i / n).ToArray(), B = new double[n], EI = new double[n] };
            for (int i = 0; i < n; i++)
            {
                var sp = ln.SpanAt((q.X[i] + q.X[i + 1]) / 2); var g = sp.El.Ground;
                q.B[i] = Math.Max(sp.B, g?.Bf ?? 0);
                q.EI[i] = Ecm(sp.El) * Inertia(sp.B, sp.H, g?.Bf ?? 0, g?.Hf ?? 0);
            }
            lines.Add(q);
        }
        // kryqëzimet
        var xs = new List<Cross>(); var used = new HashSet<(int, string)>();
        for (int i = 0; i < lines.Count; i++)
            for (int j = i + 1; j < lines.Count; j++)
            {
                var a = lines[i].Ln; var b = lines[j].Ln;
                double den = a.U.Cross(b.U);
                if (Math.Abs(den) < 0.2 || Math.Abs(a.Z - b.Z) > 600) continue;
                double sa = (b.A - a.A).Cross(b.U) / den, sb = (b.A - a.A).Cross(a.U) / den;
                if (sa < a.S0 - 300 || sa > a.S1 + 300 || sb < b.S0 - 300 || sb > b.S1 + 300) continue;
                sa = Math.Clamp(sa, a.S0, a.S1); sb = Math.Clamp(sb, b.S0, b.S1);
                var col = a.Supports.FirstOrDefault(x => x.Kind is SupportKind.Column && x.El is not null && b.Supports.Any(y => y.El == x.El))?.El;
                if (col is not null) { used.Add((i, col.Id)); used.Add((j, col.Id)); }
                xs.Add(new Cross(i, j, sa, sb, col is null ? 0 : N(col)));
            }
        // sipërfaqja e përbashkët te kryqëzimi mban një herë: gjysma te secila linjë
        foreach (var c in xs)
        {
            double ba = lines[c.A].Ln.Elements.Max(e => Math.Max(e.B, e.Ground?.Bf ?? 0)), bb = lines[c.B].Ln.Elements.Max(e => Math.Max(e.B, e.Ground?.Bf ?? 0));
            void Half(Line q, double s, double w) { for (int i = 0; i < q.B.Length; i++) if (Math.Abs((q.X[i] + q.X[i + 1]) / 2 - s) < w / 2) q.B[i] *= 0.5; }
            Half(lines[c.A], c.Sa, bb); Half(lines[c.B], c.Sb, ba);
        }
        // ngarkesat e secilës linjë
        for (int i = 0; i < lines.Count; i++)
        {
            known = true;
            var q = lines[i];
            foreach (var x in q.Ln.Supports.Where(x => x.El is not null && x.Kind is SupportKind.Column or SupportKind.Wall))
            {
                double nx = N(x.El!);
                if (used.Contains((i, x.El!.Id))) continue;
                q.Own.Add((x.S, nx));
            }
            foreach (var w in p.Of(Cat.Wall))
            {
                double z = Math.Min(w.P1.Z, w.P2.Z);
                if (Math.Abs(z - q.Ln.Z) > 200 || Math.Abs((w.P2.XY - w.P1.XY).Unit.Cross(q.Ln.U)) > 0.05) continue;
                if (Math.Abs(((w.P1.XY + w.P2.XY) / 2 - q.Ln.A).Dot(q.Ln.V)) > q.Ln.Spans.Max(s => s.B) / 2 + 100) continue;
                double s0 = (w.P1.XY - q.Ln.A).Dot(q.Ln.U), s1 = (w.P2.XY - q.Ln.A).Dot(q.Ln.U);
                if (s0 > s1) (s0, s1) = (s1, s0);
                double lo = Math.Max(s0, q.Ln.S0), hi = Math.Min(s1, q.Ln.S1);
                if (hi - lo > 200) q.Dist.Add((lo, hi, N(w) * (hi - lo) / Math.Max(s1 - s0, 1)));
            }
            knownOf.Add(known);
        }

        // mbështjellësja për ks × 0.5, 1, 2
        var env = lines.Select(q => (Mp: new double[q.X.Length], Mn: new double[q.X.Length], V: new double[q.X.Length])).ToList();
        foreach (double fk in new[] { 0.5, 2.0, 1.0 })
        {
            double ks = r.SoilKs * 1e-6 * fk;                                                    // N/mm³
            foreach (var q in lines) q.Factor(ks);
            var X = Share(lines, xs);
            for (int i = 0; i < lines.Count; i++)
            {
                var q = lines[i];
                var loads = q.Loads().ToList();
                for (int c = 0; c < xs.Count; c++)
                {
                    if (xs[c].A == i) loads.Add((xs[c].Sa, X[c]));
                    if (xs[c].B == i) loads.Add((xs[c].Sb, xs[c].N - X[c]));
                }
                var rhs = new double[2 * q.X.Length];
                foreach (var (s, n) in loads) q.Point(rhs, s, n);
                var u = q.Solve(rhs);
                var (M, V, sig) = q.Forces(u, loads);
                for (int j = 0; j < M.Length; j++)
                {
                    env[i].Mp[j] = Math.Max(env[i].Mp[j], M[j]); env[i].Mn[j] = Math.Max(env[i].Mn[j], -M[j]);
                    env[i].V[j] = Math.Max(env[i].V[j], Math.Abs(V[j]));
                }
                if (fk != 1.0) continue;
                foreach (var g in q.Ln.Elements.Select(e => e.Ground).Where(g => g is not null))
                {
                    g!.SigmaMax = sig.Max() * 1000; g.SigmaMin = sig.Min() * 1000; g.SigmaAvg = sig.Average() * 1000;   // N/mm² → kN/m²
                    g.NKnown = knownOf[i]; g.NSum = loads.Sum(z => z.N) / 1000;
                }
            }
        }
        for (int i = 0; i < lines.Count; i++)
        {
            var sp = lines[i].Ln.Spans.Select(s => Demand(p, r, lines[i], env[i], s)).ToList();
            foreach (var e in lines[i].Ln.Elements) if (e.Ground is { } g) g.Spans = sp;
        }
        if (log is null) return;
        var all = bls.SelectMany(l => l.Elements).Where(e => e.Ground is not null).ToList();
        log.Add($"Trarët e themelit: {lines.Count} linja mbi tokë elastike (ks = {r.SoilKs / 1000:0.#} MN/m³, mbështjellësja për 0.5–2·ks), "
                + $"σ neto {all.Min(e => e.Ground!.SigmaAvg):0}–{all.Max(e => e.Ground!.SigmaMax):0} kN/m²" + (knownOf.All(x => x) ? "." : "; pa NEd nga MIDAS: N e kolonave u vlerësuan nga zbritja e ngarkesave (G + Q, × SlsFactor)."));
    }

    /// <summary>Pjesa e kolonës që merr linja e parë te çdo kryqëzim, që ulja e të dyjave të jetë e njëjtë.</summary>
    static double[] Share(List<Line> lines, List<Cross> xs)
    {
        int m = xs.Count;
        if (m == 0) return Array.Empty<double>();
        double S(int c, int i) => xs[c].A == i ? xs[c].Sa : xs[c].Sb;
        var K = new double[m, m]; var R = new double[m];
        for (int i = 0; i < lines.Count; i++)
        {
            var on = Enumerable.Range(0, m).Where(c => xs[c].A == i || xs[c].B == i).ToList();
            if (on.Count == 0) continue;
            var q = lines[i];
            // ulja nga ngarkesat e veta dhe nga N e plotë te kryqëzimet ku linja është e dyta
            var rhs = new double[2 * q.X.Length];
            foreach (var (s, n) in q.Loads()) q.Point(rhs, s, n);
            foreach (int c in on) if (xs[c].B == i) q.Point(rhs, xs[c].Sb, xs[c].N);
            var u0 = q.Solve(rhs);
            foreach (int c in on) R[c] -= (xs[c].A == i ? 1 : -1) * q.W(u0, S(c, i));
            foreach (int k in on)
            {
                var un = new double[2 * q.X.Length];
                q.Point(un, S(k, i), xs[k].A == i ? 1 : -1);
                var u = q.Solve(un);
                foreach (int c in on) K[c, k] += (xs[c].A == i ? 1 : -1) * q.W(u, S(c, i));
            }
        }
        // Gauss me pivot
        for (int c = 0; c < m; c++)
        {
            int pv = c; for (int i = c + 1; i < m; i++) if (Math.Abs(K[i, c]) > Math.Abs(K[pv, c])) pv = i;
            if (Math.Abs(K[pv, c]) < 1e-30) continue;
            if (pv != c) { for (int j = 0; j < m; j++) (K[c, j], K[pv, j]) = (K[pv, j], K[c, j]); (R[c], R[pv]) = (R[pv], R[c]); }
            for (int i = c + 1; i < m; i++)
            {
                double z = K[i, c] / K[c, c]; if (z == 0) continue;
                for (int j = c; j < m; j++) K[i, j] -= z * K[c, j];
                R[i] -= z * R[c];
            }
        }
        var x = new double[m];
        for (int i = m - 1; i >= 0; i--)
        {
            double s = R[i]; for (int j = i + 1; j < m; j++) s -= K[i, j] * x[j];
            x[i] = Math.Abs(K[i, i]) < 1e-30 ? xs[i].N / 2 : s / K[i, i];
        }
        return x;
    }

    /// <summary>
    /// Hekuri i një hapësire. Poshtë te kolona: momenti në faqe (EC2 5.3.2.2(3)); poshtë në mes: çfarë mbetet kur shtesat (0.3·L nga
    /// aksi) mbarojnë, me momentin e zhvendosur aℓ; sipër: momenti i hapësirës. Kudo ρ ≥ 0.4 % (EC8-1 5.8.2(5)). Prerja në d nga faqja, cotθ = 1.
    /// </summary>
    static GroundSpan Demand(VkProject p, Urim r, Line q, (double[] Mp, double[] Mn, double[] V) env, BeamSpan sp)
    {
        r = r.Of(sp.El); double c = p.Info.CoverFoundation, d = sp.H - c - r.StirrupDia - 12, bw = sp.B;
        double bf = sp.El.Ground?.Bf ?? 0, beff = Math.Max(bw, Math.Min(bf, bw + 0.2 * 0.7 * Math.Max(sp.L, 1000)));
        double asMin = r.TieRhoMin * bw * d, mu = 0;
        double As(double m, double b) { if (m <= 0) return 0; mu = Math.Max(mu, m / (b * d * d * r.Fcd)); return Footings.AsFor(m / 1e6, b, d, r, out _); }
        double f0 = sp.Face0, f1 = sp.Face1, mid = sp.Mid, al = 0.45 * d, lbd = 36 * 20;
        double At(double[] a, double s) { int e = q.Elem(s); double t = Math.Clamp((s - q.X[e]) / (q.X[e + 1] - q.X[e]), 0, 1); return a[e] + (a[e + 1] - a[e]) * t; }
        double MaxOn(double[] a, double s0, double s1) => Enumerable.Range(0, 41).Max(i => At(a, s0 + (s1 - s0) * i / 40));
        double mI = sp.Left is null ? 0 : MaxOn(env.Mp, f0, mid), mJ = sp.Right is null ? 0 : MaxOn(env.Mp, mid, f1);
        double aI = Math.Max(asMin, As(mI, bw)), aJ = Math.Max(asMin, As(mJ, bw)), aM = asMin;
        for (int i = 0; i <= 80 && !sp.Cantilever; i++)
        {
            double s = f0 + (f1 - f0) * i / 80;
            foreach (int side in new[] { 0, 1 })
            {
                double x = side == 0 ? s - sp.S0 : sp.S1 - s;                                   // nga aksi i mbështetjes
                if (x > sp.L / 2 + 1) continue;
                double back = side == 0 ? Math.Max(f0, s - al) : Math.Min(f1, s + al);
                double need = As(At(env.Mp, back), bw), have = side == 0 ? aI : aJ, w = Math.Clamp((0.3 * sp.L - x) / lbd, 0, 1);
                if (w < 0.999) aM = Math.Max(aM, (need - have * w) / (1 - w));
            }
        }
        double mT = MaxOn(env.Mn, f0, f1), aT = Math.Max(asMin, As(mT, beff));
        double v0 = sp.Left is null ? f0 : f0 + d, v1 = sp.Right is null ? f1 : f1 - d;
        double v = v1 > v0 ? MaxOn(env.V, v0, v1) : At(env.V, mid), vf = MaxOn(env.V, f0, f1);
        double z = 0.9 * d, vMax = 0.5 * bw * z * 0.6 * (1 - r.Fck / 250.0) * r.Fcd;
        double asw = v / (z * r.Fyd) * 1000;
        return new GroundSpan(sp.S0, sp.S1, new SpanReq(asMin, aT, asMin, aI, aM, aJ, asw, true), Math.Max(mI, mJ) / 1e6, mT / 1e6, vf / 1000, vMax / 1000, mu);
    }
}
