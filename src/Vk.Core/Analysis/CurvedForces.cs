using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Forcat e krahut që kthehet dhe hekuri që duhet: dy gjendje skajesh (pllakat e kateve e mbajnë kthimin plotësisht / aspak), momentet dhe forcat e pllakës
/// ktheme në tërheqje të dy faqeve (përkulja, përdredhja dhe forca në plan bashkë), reaksionet dhe ulja me plasaritje e zvarritje.
/// </summary>
public sealed class CurvedForces
{
    /// <summary>Çfarë kërkon një fashë e gjerësisë: hekuri (mm²/m) poshtë dhe sipër në drejtimin e vet.</summary>
    public readonly record struct Need(CurvedFlight.Part Kind, int K, int Row, bool Along, double Bot, double Top, P2 At);

    public List<Need> Needs { get; } = new();
    /// <summary>Tërheqja e skeletit në tërthore (stafat) dhe përgjatë: më e madhja kudo (mm²/m).</summary>
    public double LongB { get; private set; }
    public double LongT { get; private set; }
    public double CrossB { get; private set; }
    public double CrossT { get; private set; }
    /// <summary>Moment më i madh përgjatë krahut në fushë dhe te mbështetjet (kNm/m), mesatare e fashës.</summary>
    public double MSpan { get; private set; }
    public double MSup { get; private set; }
    /// <summary>Përdredhja (kNm/m) dhe forca në plan (kN/m) më e madhe.</summary>
    public double MTwist { get; private set; }
    public double NMax { get; private set; }
    /// <summary>Shtypja më e madhe e një faqeje (kN/m).</summary>
    public double Press { get; private set; }
    /// <summary>Prerja e pllakës te mbështetja (kN/m); përdredhja e saj merret veç, nga stafat e mbyllura.</summary>
    public double VEd { get; private set; }
    public string VAt { get; private set; } = "";
    /// <summary>Përdredhja e gjithë seksionit (kNm): te skajet dhe përgjatë krahut.</summary>
    public double TEd { get; private set; }
    /// <summary>Tërheqja e pllakës te mbështetja e VEd (N/mm²), e ul VRd,c.</summary>
    public double Pull { get; private set; }
    public double Deflection { get; private set; }
    /// <summary>Reaksionet e skajeve (kN): pesha dhe shtytja horizontale, poshtë dhe lart.</summary>
    public (double V, double H) Low { get; private set; }
    public (double V, double H) High { get; private set; }
    public double Load { get; private set; }
    /// <summary>Skaji që ngrihet (kN): lidhja e tij duhet ta mbajë poshtë.</summary>
    public double Uplift { get; private set; }
    /// <summary>Pa kthimin e mbajtur nga pllakat e kateve krahu nuk qëndron: skaji duhet inkastruar.</summary>
    public bool NeedsFix { get; private set; }
    public bool Stable { get; private set; } = true;
    public bool MonoLo { get; private set; }
    public bool MonoHi { get; private set; }
    public double SideLen { get; private set; }
    public IReadOnlyList<(P2 A, P2 B, string Wall)> SideLines { get; private set; } = Array.Empty<(P2, P2, string)>();

    public sealed record Input(double PFlight, double PLanding, double QpFlight, double QpLanding, double Ecm, double Fck, double Fyd, double Z, double D, double AsB, double AsT);

    // kontrolli, fletët, sasitë dhe redaktori kërkojnë të njëjtin krah shumë herë: zgjidhja mbahet mend për sa kohë gjeometria dhe ngarkesat janë po ato
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, CurvedForces> Known = new(); const int Most = 400;

    static string KeyOf(CurvedFlight f, Input q, IReadOnlyList<Element> walls)
    {
        var s = new System.Text.StringBuilder(); var inv = System.Globalization.CultureInfo.InvariantCulture; void N(params double[] v) { foreach (double x in v) s.Append(x.ToString("R", inv)).Append(','); } void P(IEnumerable<P2> l) { foreach (var x in l) N(x.X, x.Y); s.Append('|'); }
        s.Append(f.Helical); N(f.N, f.T, f.Z0, f.Z1); P(f.Outline); P(f.Walk);
        foreach (var x in new[] { f.Lower, f.Upper }) { s.Append(x.Landing).Append(x.SupportFound).Append(x.Missing).Append(x.Rest.Length > 0); N(x.Z, x.T, x.Depth, x.Width); P(x.Outline); }
        N(q.PFlight, q.PLanding, q.QpFlight, q.QpLanding, q.Ecm, q.Fck, q.Fyd, q.Z, q.D, q.AsB, q.AsT);
        foreach (var w in walls) { s.Append(w.Id).Append(w.Mark).Append(w.Type); N(w.P1.X, w.P1.Y, w.P1.Z, w.P2.X, w.P2.Y, w.P2.Z, w.B, w.H); P((w.Path ?? new()).Select(x => x.XY)); foreach (var o in w.Openings) N(o.Offset, o.Width, o.Sill, o.Head); }
        return s.ToString();
    }

    public static CurvedForces Of(CurvedFlight f, Input q, IEnumerable<Element>? walls)
    {
        // vetëm muret pranë krahut dhe pushimeve të tij mund ta mbajnë
        var box = Geo.BoundsOf(f.Outline.Concat(f.Lower.Outline).Concat(f.Upper.Outline).ToList()); var near = (walls ?? Array.Empty<Element>()).Where(w => { var b = Geo.BoundsOf((w.Path is { Count: > 1 } l ? l.Select(x => x.XY) : new[] { w.P1.XY, w.P2.XY }).ToList()); double e = w.B / 2 + 300; return b.MinX - e < box.MaxX && b.MaxX + e > box.MinX && b.MinY - e < box.MaxY && b.MaxY + e > box.MinY; }).ToList();
        string key = KeyOf(f, q, near); if (Known.TryGetValue(key, out var had)) return had; if (Known.Count >= Most) Known.Clear(); return Known[key] = Solve(f, q, near);
    }

    static CurvedForces Solve(CurvedFlight f, Input q, IReadOnlyList<Element> walls)
    {
        const double phi = 2.0;
        var res = new CurvedForces(); var mesh = f.Build(q.Ecm, walls); var fe = mesh.Fe; int dofs = fe.Nodes.Count * 6;
        bool Mono(StairPlate x) => x.Landing ? x.SupportFound : !x.Missing && x.Rest.Length == 0; res.MonoLo = Mono(f.Lower); res.MonoHi = Mono(f.Upper); res.SideLen = mesh.SideLen; res.SideLines = mesh.SideLines;
        double[] Loads(double pf, double pl)
        {
            var v = new double[dofs]; for (int i = 0; i < fe.Tris.Count; i++) { var (a, b, c, _) = fe.Tris[i]; double w = mesh.Area[i].A * (mesh.Area[i].Landing ? pl : pf) / 1000 / 3; v[a * 6 + 2] -= w; v[b * 6 + 2] -= w; v[c * 6 + 2] -= w; } return v;
        }
        var uls = Loads(q.PFlight, q.PLanding); var qp = Loads(q.QpFlight, q.QpLanding); res.Load = -uls.Sum() / 1000;
        List<ShellFe.Answer>? Run(bool clamp)
        {
            fe.Fixed.Clear(); if (!f.Helical) for (int i = 0; i < fe.Nodes.Count; i++) fe.Fix(i, 0, 1, 5);
            foreach (var (row, mono) in new[] { (mesh.Start, res.MonoLo), (mesh.End, res.MonoHi) }) foreach (int n in row) { fe.Fix(n, 0, 1, 2); if (clamp && mono) fe.Fix(n, 3, 4, 5); }
            foreach (int n in mesh.Side) fe.Fix(n, 2);
            try { return fe.Solve(new[] { uls, qp }); } catch (InvalidOperationException) { return null; }
        }
        static double Top(ShellFe.Answer a) { double m = 0; for (int i = 2; i < a.U.Length; i += 6) m = Math.Max(m, Math.Abs(a.U[i])); return m; }
        bool any = res.MonoLo || res.MonoHi; var fix = any ? Run(true) : null; var free = Run(false);
        if (fix is not null && !double.IsFinite(Top(fix[0]))) fix = null;
        // krah që rrotullohet rreth vijës së mbështetjeve (p.sh. U me dy skajet në të njëjtën vijë): ulja del pa kufi
        if (free is not null && (!double.IsFinite(Top(free[0])) || Top(free[0]) > (fix is not null ? Math.Max(40 * Top(fix[0]), f.Len / 20) : f.Len / 4))) free = null;
        // skaji që duhet mbajtur poshtë: pa inkastrim krahu do përmbysej (çift i madh mes dy vijave gati në një drejtim), prandaj e mban vetëm inkastrimi
        double Lift(ShellFe.Answer a) => new[] { mesh.Start, mesh.End }.Max(row => -row.Sum(n => a.R[n * 6 + 2])) / 1000;
        if (free is not null && fix is not null && Lift(free[0]) > 0.02 * res.Load) free = null;
        res.NeedsFix = free is null; if (fix is null && free is null) { res.Stable = false; return res; }
        // gjendjet: (përzierja e dyjave); dy skaje të vazhduara: në fushë 0.3·inkastruar + 0.7·i lirë = 0.8·M0, si te krahu i drejtë
        var states = new List<(double Fix, double Free)>();
        if (fix is not null) states.Add((1, 0)); if (free is not null) states.Add(fix is not null && res.MonoLo && res.MonoHi ? (0.3, 0.7) : (0, 1));
        (double, double, double, double, double, double) Pair(int t, P3 dir, (double Fix, double Free) s, int load)
        {
            double[] v = new double[6];
            foreach (var (a, k) in new[] { (fix, s.Fix), (free, s.Free) }) if (a is not null && k != 0) foreach (int i in new[] { t, t + 1 }) { var x = a[load].F[i].Along(dir); v[0] += k / 2 * x.Ma; v[1] += k / 2 * x.Mb; v[2] += k / 2 * x.Mab; v[3] += k / 2 * x.Na; v[4] += k / 2 * x.Nb; v[5] += k / 2 * x.Nab; }
            return (v[0], v[1], v[2], v[3], v[4], v[5]);
        }
        // tërheqja e një faqeje (N/mm): F + |Fxy|, dhe rasti kur njëri drejtim është i shtypur mjaftueshëm (Baumann)
        static (double X, double Y) Steel(double x, double y, double t) { t = Math.Abs(t); if (x < -t) return (0, Math.Max(0, y + t * t / -x)); if (y < -t) return (Math.Max(0, x + t * t / -y), 0); return (Math.Max(0, x + t), Math.Max(0, y + t)); }
        foreach (var b in mesh.Blocks)
        {
            int nu = b.Id.GetLength(0) - 1, nv = b.Id.GetLength(1) - 1; bool turn = b.Kind == CurvedFlight.Part.Turn;
            foreach (var st in states)
            {
                // drejtimi "përgjatë" i copës; te kthesa të dy këmbët kanë shufrat e veta
                foreach (bool second in turn ? new[] { false, true } : new[] { false })
                {
                    int rows = second ? nu : nv, wide = second ? nv : nu; double across = second ? b.Lv : b.Lu; int win = Math.Clamp((int)Math.Round(Math.Max(across / 3, 2 * f.T) / (across / wide)), 1, wide);
                    for (int j = 0; j < rows; j++)
                    {
                        var d = turn ? (second ? new P3(b.Out.X, b.Out.Y, 0) : new P3(b.In.X, b.In.Y, 0)) : b.Dir[j]; var bot = new (double X, double Y)[wide]; var top = new (double X, double Y)[wide]; var m = new double[wide]; var at = new P2(0, 0); double tw = 0;
                        for (int i = 0; i < wide; i++)
                        {
                            int t = second ? b.Tri[j, i] : b.Tri[i, j]; var (ma, mb, mt, na, nb, nt) = Pair(t, d, st, 0); at += fe.Tris[t] is var tr ? (fe.Nodes[tr.A].XY + fe.Nodes[tr.C].XY) * (0.5 / wide) : default;
                            bot[i] = Steel(na / 2 + ma / q.Z, nb / 2 + mb / q.Z, nt / 2 + mt / q.Z); top[i] = Steel(na / 2 - ma / q.Z, nb / 2 - mb / q.Z, nt / 2 - mt / q.Z); m[i] = ma / 1000;
                            tw += mt / wide; res.MTwist = Math.Max(res.MTwist, Math.Abs(mt) / 1000); res.NMax = Math.Max(res.NMax, Math.Max(Math.Abs(na), Math.Abs(nb)));
                            foreach (double s in new[] { 1.0, -1 }) { double x = na / 2 + s * ma / q.Z, y = nb / 2 + s * mb / q.Z, g = nt / 2 + s * mt / q.Z; res.Press = Math.Max(res.Press, -((x + y) / 2 - Math.Sqrt((x - y) * (x - y) / 4 + g * g))); }
                        }
                        double Peak(Func<int, double> v) { double max = 0; for (int i = 0; i + win <= wide; i++) { double s = 0; for (int k = 0; k < win; k++) s += v(i + k); max = Math.Max(max, s / win); } return max; }
                        double lb = Peak(i => bot[i].X) / q.Fyd * 1000, lt = Peak(i => top[i].X) / q.Fyd * 1000, cb = Peak(i => bot[i].Y) / q.Fyd * 1000, ct = Peak(i => top[i].Y) / q.Fyd * 1000, mean = m.Average();
                        res.Needs.Add(new(b.Kind, b.K, j, true, lb, lt, at)); res.LongB = Math.Max(res.LongB, lb); res.LongT = Math.Max(res.LongT, lt); res.MSpan = Math.Max(res.MSpan, mean); res.MSup = Math.Max(res.MSup, -mean);
                        // përdredhja e seksionit nga momenti përdredhës i pllakës (gjysma tjetër vjen nga prerja te skajet)
                        if (b.Kind == CurvedFlight.Part.Leg) res.TEd = Math.Max(res.TEd, 2 * Math.Abs(tw) / 1e6 * across);
                        // te kthesa tërthorja e njërës këmbë janë shufrat e tjetrës; te pushimi shufrat tërthore janë me vete, si te krahët e drejtë
                        if (b.Kind == CurvedFlight.Part.Leg) { res.Needs.Add(new(b.Kind, b.K, j, false, cb, ct, at)); res.CrossB = Math.Max(res.CrossB, cb); res.CrossT = Math.Max(res.CrossT, ct); }
                    }
                }
            }
        }
        // reaksionet: prerja e pllakës te çdo mbështetje, mesatare mbi fashë
        double Mix(int dof, (double Fix, double Free) s) => (fix is null ? 0 : s.Fix * fix[0].R[dof]) + (free is null ? 0 : s.Free * free[0].R[dof]);
        foreach (var s in states)
        {
            foreach (var (row, name, low) in new[] { (mesh.Start, "poshtë", true), (mesh.End, "lart", false) })
            {
                double w = (fe.Nodes[row[0]] - fe.Nodes[row[^1]]).Len; int n = row.Length - 1, win = Math.Clamp((int)Math.Round(Math.Max(w / 3, 2 * f.T) / (w / n)), 1, n);
                // në çdo ndarje të skajit hyn gjysma e reaksionit të dy nyjeve (nyja e cepit e tëra)
                // prerja është pjesa pingul me pllakën; te krahu helikoidal forca në plan ka edhe ajo pjesë vertikale
                var (_, dh) = WinderPath.At(f.Walk, low ? 0 : f.Len); double sn = f.Helical && !(low ? f.Lower : f.Upper).Landing ? f.Slope * f.CosA : 0; var norm = new P3(-dh.X * sn, -dh.Y * sn, Math.Sqrt(1 - sn * sn));
                double Perp(int i) => new P3(Mix(row[i] * 6, s), Mix(row[i] * 6 + 1, s), Mix(row[i] * 6 + 2, s)).Dot(norm);
                double Cell(int i) => ((i == 0 ? 1 : 0.5) * Perp(i) + (i == n - 1 ? 1 : 0.5) * Perp(i + 1)) / (w / n);
                // reaksionet që vetëm përdredhin seksionin (çift te dy skajet e gjerësisë) i marrin stafat e mbyllura: prerja e pllakës është pjesa tjetër
                var c0 = (fe.Nodes[row[0]] + fe.Nodes[row[^1]]) * 0.5; var ax = (fe.Nodes[row[^1]] - fe.Nodes[row[0]]) * (1 / w); double Off(int i) => (fe.Nodes[row[i]] - c0).Dot(ax); double couple = Enumerable.Range(0, n + 1).Sum(i => Perp(i) * Off(i)), cell = w / n, edge = couple / (w - cell) / cell;
                double Worst(double take) { double big = 0; for (int i = 0; i + win <= n; i++) { double v = 0; for (int k = 0; k < win; k++) v += Cell(i + k) - (i + k == n - 1 ? take : i + k == 0 ? -take : 0); big = Math.Max(big, Math.Abs(v) / win); } return big; }
                double vb = Math.Min(Worst(0), Worst(edge)); if (vb > res.VEd) { res.VEd = vb; res.VAt = name; }
                // përdredhja rreth boshtit të krahut te skaji: çifti i reaksioneve dhe momentet e inkastrimit
                var axis = new P3(dh.X * f.CosA, dh.Y * f.CosA, f.Slope * f.CosA); double tq = 0;
                foreach (int i in row) { P3 rv = fe.Nodes[i] - c0, R = new(Mix(i * 6, s), Mix(i * 6 + 1, s), Mix(i * 6 + 2, s)), Q = new(Mix(i * 6 + 3, s), Mix(i * 6 + 4, s), Mix(i * 6 + 5, s)); tq += (new P3(rv.Y * R.Z - rv.Z * R.Y, rv.Z * R.X - rv.X * R.Z, rv.X * R.Y - rv.Y * R.X) + Q).Dot(axis); }
                if (!(low ? f.Lower : f.Upper).Landing) res.TEd = Math.Max(res.TEd, Math.Abs(tq) / 1e6);
                double Sum(int c) => row.Sum(i => Mix(i * 6 + c, s)) / 1000; double hx = Sum(0), hy = Sum(1), vz = Sum(2), h = f.Helical ? Math.Sqrt(hx * hx + hy * hy) : 0;
                res.Uplift = Math.Max(res.Uplift, -vz); if (low) res.Low = (Math.Max(res.Low.V, vz), Math.Max(res.Low.H, h)); else res.High = (Math.Max(res.High.V, vz), Math.Max(res.High.H, h));
            }
            if (mesh.Side.Count > 0) { double v = mesh.Side.Sum(i => Math.Max(0, Mix(i * 6 + 2, s))) / mesh.SideLen; if (v > res.VEd) { res.VEd = v; res.VAt = "te muri"; } }
        }
        if (f.Helical) { var ends = mesh.Blocks.Where(b => b.Kind == CurvedFlight.Part.Leg).SelectMany(b => new[] { 0, b.Dir.Length - 1 }.SelectMany(j => Enumerable.Range(0, b.Tri.GetLength(0)).Select(i => (T: b.Tri[i, j], D: b.Dir[j])))).ToList(); res.Pull = states.Max(s => ends.Average(x => Math.Max(0, Pair(x.T, x.D, s, 0).Item4))) / f.T; }
        // ulja: elastike me Ecm/(1 + φ), e shtuar sipas energjisë së përkuljes në pjesët e plasaritura (ζ me β = 0.5, EC2 7.4.3)
        var sv = states[^1]; double w0 = 0; for (int i = 2; i < dofs; i += 6) w0 = Math.Max(w0, Math.Abs((fix is null ? 0 : sv.Fix * fix[1].U[i]) + (free is null ? 0 : sv.Free * free[1].U[i])));
        double fctm = Eurocode.Fctm(q.Fck), n0 = 200000 / (q.Ecm / (1 + phi)), Ig = Math.Pow(f.T, 3) / 12, ener = 0, extra = 0;
        double Soft(double asT, double asC) { double a = n0 * Math.Max(asT, 1) / 1000, x = -a + Math.Sqrt(a * a + 2 * a * q.D), icr = x * x * x / 3 + a * (q.D - x) * (q.D - x); return Ig / Math.Min(icr, Ig); }
        double kb = Soft(q.AsB, q.AsT), kt = Soft(q.AsT, q.AsB);
        foreach (var b in mesh.Blocks) for (int i = 0; i < b.Tri.GetLength(0); i++) for (int j = 0; j < b.Tri.GetLength(1); j++)
        {
            int t = b.Tri[i, j]; var (ma, mb, mt, na, nb, _) = Pair(t, new P3(1, 0, 0), sv, 1); double area = mesh.Area[t].A + mesh.Area[t + 1].A, c = (ma + mb) / 2, r = Math.Sqrt((ma - mb) * (ma - mb) / 4 + mt * mt), big = Math.Abs(c) + r;
            double u = area * (ma * ma + mb * mb - 0.4 * ma * mb + 2.4 * mt * mt), sig = big * 6 / (f.T * f.T) + Math.Max(0, Math.Max(na, nb)) / f.T, z = sig > fctm ? 1 - 0.5 * (fctm / sig) * (fctm / sig) : 0;
            ener += u; extra += u * (1 + z * ((c >= 0 ? kb : kt) - 1));
        }
        // krahu i kthyer llogaritet në plan: gjatësia e vërtetë përgjatë pjerrësisë është 1/cosα më e madhe
        res.Deflection = w0 * (1 + phi) * (ener > 0 ? extra / ener : 1) / (f.Helical ? 1 : f.CosA);
        return res;
    }
}
