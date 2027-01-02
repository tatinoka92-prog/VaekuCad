using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Core.Analysis;

/// <summary>Veprimi i një kombinimi te një prerje muri (kN, kNm): pjesa e ngarkesave (G) dhe ajo e tërmetit (E, me ±). N: shtypja pozitive.</summary>
/// <param name="O">Momenti jashtë rrafshit të murit (rreth aksit të tij).</param>
public sealed record WallAct(string Combo, bool Seismic, double NG, double NE, double MG, double ME, double VG, double VE, double OG, double OE)
{
    /// <summary>ME me mbështjellësen e EC8 5.4.2.4(5): zhvendosja nga prerja dhe vija e drejtë nga baza deri në majë.</summary>
    public double Me { get; set; } = ME;
    /// <summary>Prerja nga analiza (kN) dhe kufiri i poshtëm i saj sipas figurës 5.4 të EC8, para rritjes.</summary>
    public double V => Math.Abs(VG) + VE;
    public double VLeast { get; set; }
    public double M => Math.Abs(MG) + Me;
}

/// <summary>Një prerje horizontale e murit nga hapja (ose skaji) te hapja tjetër, me veprimet e saj.</summary>
public sealed class WallSection
{
    /// <summary>Kati i murit (numri te <see cref="WallPlan.Levels"/>) dhe trashësia aty (mm).</summary>
    public int K { get; init; }
    public double T { get; init; }
    /// <summary>Faqet e betonit (u, mm), kuota dhe nëse është koka e copës.</summary>
    public double A { get; init; }
    public double B { get; init; }
    public double Z { get; init; }
    public bool Top { get; init; }
    public double L => B - A;
    public List<WallAct> Acts { get; } = new();
    /// <summary>N, M rreth mesit, V dhe momenti jashtë rrafshit për çdo rast ngarkese (radha e <see cref="MidasForces.Cases"/>).</summary>
    internal (double N, double M, double V, double O)[] Raw { get; init; } = Array.Empty<(double, double, double, double)>();
}

/// <summary>Veprimi i një kombinimi te një faqe e arkitrës (kN, kNm): ngarkesat (G) dhe tërmeti (E, me ±). M + kur tërhiqet fundi; N: shtypja pozitive.</summary>
/// <param name="Mid">Momenti i ngarkesave në mes të dritës.</param>
public sealed record LintelAct(string Combo, bool Seismic, double VG, double VE, double MG, double ME, double Mid, double NG, double NE)
{
    public double V => Math.Abs(VG) + VE;
    public double M => Math.Max(Math.Abs(MG) + ME, Math.Abs(Mid));
    /// <summary>Tërheqja përgjatë arkitrës (kN); shtypja nuk merret në ndihmë.</summary>
    public double Pull => Math.Max(0, NE - NG);
}

/// <summary>Arkitra mbi një hapje të katit <see cref="K"/>, me veprimet te të dyja faqet e saj.</summary>
public sealed class LintelSection
{
    public int K { get; init; }
    /// <summary>Numri i hapjes te kati: dyert, pastaj dritaret.</summary>
    public int I { get; init; }
    public List<LintelAct> Acts { get; } = new();
}

/// <summary>
/// Forcat e nyjeve të pllakave (<see cref="WallForces"/>) bëhen N, M dhe V të çdo prerjeje muri. Rastet statike mblidhen saktë. Spektri i jep forcat e
/// nyjeve pa shenjë (SRSS/CQC): po të mblidheshin, përkulja do të dukej si shtypje. Shuma dhe çifti i çdo pllake njihen saktë (<see cref="Field"/>), kurse
/// lidhja mes pllakave vlerësohet nga trajta e sforcimit përgjatë murit.
/// </summary>
public static class WallDemand
{
    /// <summary>Një nyje e një pllake: vendi i saj, vendi ku forca e saj lexohet si sforcim (h/3 brenda pllakës) dhe gjatësia që i takon (h/2).</summary>
    readonly record struct Spot(WallForces F, int I, double U, double X, double W, int Dir, P2 At, double K = 1);

    static IEnumerable<Spot> Spots(WallStack s, WallForces w) => Spots(q => s.Local(q).X, w);

    static IEnumerable<Spot> Spots(Func<P2, double> along, WallForces w)
    {
        for (int i = 0; i < w.Plates; i++)
        {
            var a = new P2(w.X[4 * i], w.X[4 * i + 1]); var b = new P2(w.X[4 * i + 2], w.X[4 * i + 3]); double ua = along(a), ub = along(b), h = Math.Abs(ub - ua); if (h < 1) continue; int d = ub > ua ? 1 : -1;
            yield return new(w, 2 * i, ua, ua + (ub - ua) / 3, h / 2, d, a + (b - a) / 3); yield return new(w, 2 * i + 1, ub, ub - (ub - ua) / 3, h / 2, d, b - (b - a) / 3);
        }
    }

    /// <summary>N, M rreth <paramref name="uc"/>, V dhe momenti jashtë rrafshit për një rast (kN, kNm).</summary>
    static (double N, double M, double V, double O) Sum(IReadOnlyList<Spot> l, int c, bool rs, double sign, double uc)
    {
        double n = 0, m = 0, v = 0, o = 0; foreach (var q in l) { var f = q.F.F[c]; int k = q.I * WallForces.Comp; n += f[k]; m += f[k] * (q.U - uc) / 1000 + q.Dir * f[k + 3]; v += q.Dir * f[k + 1]; o += q.Dir * f[k + 2]; }
        if (!rs) return (sign * n, sign * m, sign * v, sign * o);
        // pa shenjë: shumat e prerjes dhe të momentit jashtë rrafshit janë kufiri i sipërm; N dhe M nga trajta e sforcimit
        v = o = 0; foreach (var q in l) { var f = q.F.F[c]; int k = q.I * WallForces.Comp; v += f[k + 1]; o += f[k + 2]; }
        if (Field(l, c, uc) is { } g) return (g.N, g.M, v, o); var (ne, me) = Fit(l.Select(q => (q.X, q.W, q.F.F[c][q.I * WallForces.Comp], q.U)).ToList(), uc); return (ne, me, v, o);
    }

    static (double N, double M)? Field(IReadOnlyList<Spot> l, int c, double uc)
    {
        var p = new List<(double X, double W, double C, double A, double B)>();
        foreach (var g in l.GroupBy(q => (q.F, q.I / 2)))
        {
            var e = g.OrderBy(q => q.U).ToList(); int k = g.Key.Item2 * 2 * WallForces.Comp; var f = g.Key.F.F[c]; double V(Spot q) => f[q.I * WallForces.Comp];
            // një nyje e vetme: prerja kalon brenda pllakës, ndaj ajo merret si copë me sforcim të njëtrajtshëm
            if (e.Count < 2) { p.Add((e[0].X, e[0].W, V(e[0]), V(e[0]) / 2, V(e[0]) / 2)); continue; } double sum = f[k + 3]; if (sum <= 0 && V(e[0]) + V(e[1]) > 1e-6) return null;
            p.Add(((e[0].U + e[1].U) / 2, e[0].W + e[1].W, sum, V(e[0]), V(e[1])));
        }
        return Field(p, uc);
    }

    /// <summary>
    /// N dhe M (kN, kNm) nga vlerat pa shenjë të pllakave: shuma C dhe forcat A, B te nyja e parë dhe e dytë. Vlera e kombinuar CQC është formë kuadratike,
    /// prandaj nga këto të tria dihen saktë edhe çifti i pllakës dhe lidhja e tij me shumën. Lidhja mes dy pllakave merret nga sforcimi më i afërt linear
    /// (katrori i tij është a + 2bx + cx²); forca normale nuk merret nën atë që mbetet te pllakat pa pjesën e përkuljes, as mbi atë që lejon energjia e sforcimeve kur M dihet.
    /// </summary>
    internal static (double N, double M)? Field(IReadOnlyList<(double X, double W, double C, double A, double B)> p, double uc)
    {
        int n = p.Count; if (n == 0) return null; double len = p.Sum(q => q.W) / 1000, xc = p.Sum(q => q.X * q.W) / p.Sum(q => q.W); if (len <= 0) return null;
        var w = p.Select(q => q.W / 1000).ToArray(); var x = p.Select(q => (q.X - uc) / 1000).ToArray(); var y = p.Select(q => (q.X - xc) / 1000).ToArray(); var d = p.Select((q, i) => Math.Sqrt(Math.Max(0, 2 * q.A * q.A + 2 * q.B * q.B - q.C * q.C)) * w[i] / 2).ToArray();
        if (n == 1) return (p[0].C, Math.Abs(p[0].C * x[0]) + d[0]); double s2 = len * len / 12;
        var rows = p.Select((q, i) => (new[] { 1, 2 * y[i], y[i] * y[i] }, q.C / w[i] * (q.C / w[i]), w[i] / len)).ToList(); if (n < 4) for (int i = 0; i < n; i++) rows.Add((new[] { 0, 0, s2 }, Math.Pow(12 * d[i] / Math.Pow(w[i], 3), 2) * s2, 0.2 * w[i] / len));
        if (Least(rows) is not { } k) return null; double a = Math.Max(0, k[0]), c = Math.Max(0, k[2]), lim = Math.Sqrt(a * c), b = Math.Clamp(k[1], -lim, lim); if (a + c <= 0) return null;
        double S(int i) => Math.Sqrt(Math.Max(1e-12, a + 2 * b * y[i] + c * y[i] * y[i])); var s = Enumerable.Range(0, n).Select(S).ToArray(); double n2 = 0, m2 = 0, mc = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                double cc = p[i].C * p[j].C * (i == j ? 1 : Math.Clamp((a + b * (y[i] + y[j]) + c * y[i] * y[j]) / (s[i] * s[j]), -1, 1)), dd = d[i] * d[j];
                double cd = i == j ? (p[i].B * p[i].B - p[i].A * p[i].A) * w[i] / 2 : c > 0 ? p[i].C * d[j] * Math.Clamp((b + c * y[i]) / (s[i] * Math.Sqrt(c)), -1, 1) : 0; n2 += cc; m2 += cc * x[i] * x[j] + 2 * x[i] * cd + dd; mc += cc * y[i] * y[j] + 2 * y[i] * cd + dd;
            }
        double all = p.Select((q, i) => q.C * q.C / w[i] + 12 * d[i] * d[i] / Math.Pow(w[i], 3)).Sum(), most = Math.Max(0, len * (all - 12 * Math.Max(0, mc) / Math.Pow(len, 3))), sum = p.Sum(q => q.C), bend = 12 * Math.Sqrt(Math.Max(0, mc)) / Math.Pow(len, 3);
        // copat e shkurtra (2–3 pllaka) nuk e tregojnë vetë lidhjen: pllakat e pavarura dhe një e treta e rrugës deri te shuma e plotë
        double sq = n < 4 ? 0.7 * p.Sum(q => q.C * q.C) + 0.3 * sum * sum : p.Select((q, i) => Math.Max(0, q.C * q.C - Math.Pow(bend * y[i] * w[i], 2))).Sum();
        return (Math.Min(sum, Math.Sqrt(Math.Max(n2, Math.Min(most, sq)))), Math.Sqrt(Math.Max(0, m2)));
    }

    /// <summary>
    /// N dhe M (kN, kNm) nga forcat pa shenjë F të nyjeve U me gjatësi W, që janë sforcimi te vendet X (mm). Spektri i humb shenjat: këtu kthehen ato që e
    /// bëjnë sforcimin sa më të drejtë përgjatë prerjes, me një ndërrim shenje të shumtën. Kur disa vende të ndërrimit janë pothuajse njësoj të mundshme
    /// (copat e shkurtra pranë dyerve kanë vetëm dy pllaka) merret ai që jep forcën më të madhe në skaj, N/2 + M/z: ajo e zgjedh hekurin.
    /// </summary>
    internal static (double N, double M) Fit(IReadOnlyList<(double X, double W, double F, double U)> l, double uc)
    {
        double len = l.Sum(q => q.W), nMax = l.Sum(q => q.F), mMax = l.Sum(q => Math.Abs(q.U - uc) * q.F) / 1000; if (len <= 0 || nMax <= 0) return (0, 0);
        var p = l.OrderBy(q => q.X).ToList(); if (p.Select(q => Math.Round(q.X / 5)).Distinct().Count() < 3) return (nMax, mMax);
        double xc = p.Sum(q => q.X * q.W) / len, sxx = p.Sum(q => q.W * (q.X - xc) * (q.X - xc)), all = p.Sum(q => q.F * q.F / q.W); var by = new List<(double Off, double N, double M)>();
        for (int j = 0; j < p.Count; j++)
        {
            double n = 0, m = 0, at = 0; for (int i = 0; i < p.Count; i++) { double f = i < j ? -p[i].F : p[i].F; n += f; m += f * (p[i].X - xc); at += f * (p[i].U - uc); }
            by.Add((all - n * n / len - m * m / sxx, Math.Abs(n), Math.Abs(at) / 1000));
        }
        double near = by.Min(q => q.Off) + (p.Count <= 6 ? 0.2 : 0.03) * all, z = 0.8 * len / 1000; var (_, N, M) = by.Where(q => q.Off <= near + 1e-9).MaxBy(q => q.N / 2 + q.M / z); return (N, M);
    }

    /// <summary>Katrorët më të vegjël me peshë; null kur vendet nuk mjaftojnë.</summary>
    static double[]? Least(List<(double[] P, double Y, double W)> l)
    {
        int n = l[0].P.Length; var a = new double[n, n + 1]; foreach (var (p, y, w) in l) for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) a[i, j] += w * p[i] * p[j]; a[i, n] += w * p[i] * y; }
        double top = 0; for (int i = 0; i < n; i++) top = Math.Max(top, a[i, i]);
        for (int i = 0; i < n; i++)
        {
            int k = i; for (int j = i + 1; j < n; j++) if (Math.Abs(a[j, i]) > Math.Abs(a[k, i])) k = j; if (Math.Abs(a[k, i]) < 1e-9 * top) return null; for (int j = 0; j <= n; j++) (a[i, j], a[k, j]) = (a[k, j], a[i, j]);
            for (int j = 0; j < n; j++) if (j != i) { double f = a[j, i] / a[i, i]; for (int q = i; q <= n; q++) a[j, q] -= f * a[i, q]; }
        }
        return Enumerable.Range(0, n).Select(i => a[i, n] / a[i, i]).ToArray();
    }

    /// <summary>
    /// Prerjet e një kati muri; null kur ndonjë copë e tij nuk ka forca. Muri që vazhdon pa u ndarë në kuotën e një kulle tjetër merr aty prerjen më të
    /// afërt nën dhe mbi të, sepse te modeli i analizës është një copë.
    /// </summary>
    static List<WallForces>? Of(WallStorey st, MidasForces f)
    {
        var l = new List<WallForces>();
        foreach (var e in st.Els)
        {
            if (!f.Walls.TryGetValue(e.Id, out var w)) return null; var own = w.Where(c => c.Z > st.Z0 - 100 && c.Z < st.Z1 + 100).ToList(); l.AddRange(own);
            if (!own.Any(c => !c.Top)) { var low = w.Where(c => !c.Top && c.Z <= st.Z0).ToList(); if (low.Count > 0) { double z = low.Max(c => c.Z); l.AddRange(low.Where(c => c.Z > z - 1)); } }
            if (!own.Any(c => c.Top)) { var up = w.Where(c => c.Top && c.Z >= st.Z1).ToList(); if (up.Count > 0) { double z = up.Min(c => c.Z); l.AddRange(up.Where(c => c.Z < z + 1)); } }
        }
        return l.Count > 0 ? l : null;
    }

    /// <summary>Çfarë i ndryshon veprimet e një muri veç gjeometrisë së tij: rritja nga P-Δ e çdo kati.</summary>
    internal static string LoadKey(VkProject p, WallPlan pl) { if (p.Results is not { } f) return ""; var up = new ForceDesign.Second(p, f); return string.Join(";", pl.Levels.Select(L => up.WallKey(L.St.Z1)).Distinct()); }

    /// <summary>Prerjet e gjithë murit nga poshtë lart, me veprimet e çdo kombinimi; bosh kur muri nuk ka forca nga MIDAS.</summary>
    public static List<WallSection> Sections(VkProject p, WallPlan pl)
    {
        var res = new List<WallSection>(); if (p.Results is not { Walls.Count: > 0 } f || f.Mixes.Count == 0) return res; var s = pl.S; var up = new ForceDesign.Second(p, f); var rs = f.Types.Select(t => t == "RS").ToArray();
        foreach (var L in pl.Levels)
        {
            var st = L.St; if (Of(st, f) is not { } cuts) continue; var mix = up.Wall(st.Z1);
            foreach (var g in cuts.GroupBy(c => (Z: Math.Round(c.Z / 20) * 20, c.Top)).OrderBy(g => g.Key.Z).ThenBy(g => g.Key.Top))
            {
                double z = g.First().Z, zin = z + (g.Key.Top ? -60 : 60); double sign = f.WallSign * (g.Key.Top ? -1 : 1); var all = g.SelectMany(w => Spots(s, w)).OrderBy(q => q.X).ToList(); if (all.Count == 0) continue;
                // copat pa hapje mes tyre, të ndara edhe te mesi i kolonave që muri takon në trup
                var runs = new List<List<Spot>>(); double end = double.MinValue; foreach (var q in all) { if (runs.Count == 0 || q.X - q.W > end + 80) runs.Add(new()); runs[^1].Add(q); end = Math.Max(end, q.X + q.W); }
                var mids = st.Columns.Where(c => c.U0 > L.Ue0 + 1 && c.U1 < L.Ue1 - 1).Select(c => (c.U0 + c.U1) / 2).ToList(); var holes = L.OpeningsAt(zin).ToList();
                foreach (var run in runs) foreach (var part in mids.Count == 0 ? new List<List<Spot>> { run } : run.GroupBy(q => mids.Count(m => m < q.X)).OrderBy(x => x.Key).Select(x => x.ToList()).ToList())
                    {
                        double x0 = part.Min(q => Math.Min(q.U, q.X)), x1 = part.Max(q => Math.Max(q.U, q.X));
                        double Near(double x, IEnumerable<double> of) { var o = of.OrderBy(v => Math.Abs(v - x)).ToList(); return o.Count > 0 && Math.Abs(o[0] - x) <= Math.Max(600, 2 * st.T) ? o[0] : x; }
                        double a = Near(x0, holes.Select(o => o.U1).Concat(st.Columns.Select(c => c.U1)).Append(L.Ue0)), b = Near(x1, holes.Select(o => o.U0).Concat(st.Columns.Select(c => c.U0)).Append(L.Ue1)); if (b - a < 100) continue;
                        var sum = Enumerable.Range(0, f.Cases.Count).Select(c => Sum(part, c, rs[c], sign, (a + b) / 2)).ToArray(); var sec = new WallSection { K = L.K, T = st.T, A = a, B = b, Z = z, Top = g.Key.Top, Raw = sum };
                        foreach (var c in mix)
                        {
                            double G(Func<(double N, double M, double V, double O), double> of) { double v = 0; for (int i = 0; i < sum.Length; i++) if (c.Static[i] != 0) v += c.Static[i] * of(sum[i]); return v; }
                            double E(Func<(double N, double M, double V, double O), double> of) { double v = 0; for (int i = 0; i < sum.Length; i++) if (c.Quake[i] != 0) v += Math.Abs(c.Quake[i] * of(sum[i])); return v; }
                            sec.Acts.Add(new(c.Name, c.Seismic, G(x => x.N), E(x => x.N), G(x => x.M), E(x => x.M), G(x => x.V), E(x => x.V), G(x => x.O), E(x => x.O)));
                        }
                        res.Add(sec);
                    }
            }
        }
        if (pl.Seismic) Envelope(res, pl, pl.CritTop - pl.Hcr, pl.S.Top); return res;
    }

    /// <summary>
    /// Arkitra mbi çdo hapje: N, M dhe V te dy faqet e saj për çdo kombinim, nga nyjet e pllakave mbi hapje deri te maja e katit. Bosh kur modeli nuk i ka dhënë.
    /// </summary>
    public static List<LintelSection> Lintels(VkProject p, WallPlan pl)
    {
        var res = new List<LintelSection>(); if (p.Results is not { Lintels.Count: > 0 } f || f.Mixes.Count == 0) return res; var s = pl.S; var up = new ForceDesign.Second(p, f); double sign = f.WallSign; int nc = f.Cases.Count;
        foreach (var L in pl.Levels)
        {
            var st = L.St; var all = st.Els.SelectMany(e => f.Lintels.GetValueOrDefault(e.Id) ?? new()).ToList(); if (all.Count == 0) continue; var mix = up.Wall(st.Z1);
            var holes = L.Doors.Concat(L.Windows).ToList(); for (int no = 0; no < holes.Count; no++)
            {
                var o = holes[no]; double Mid(LintelForces x) => (s.Local(new P2(x.X[0], x.X[1])).X + s.Local(new P2(x.X[2], x.X[3])).X) / 2; if (all.Where(x => Math.Abs(x.Z - o.Z1) < 80 && Mid(x) > o.U0 && Mid(x) < o.U1).MinBy(x => Math.Abs(Mid(x) - (o.U0 + o.U1) / 2)) is not { } w) continue;
                double zc = (o.Z1 + st.Z1) / 2, len = (new P2(w.X[2], w.X[3]) - new P2(w.X[0], w.X[1])).Len / 1000; var view = new WallForces { F = w.F };
                // nyjet e një faqeje: kuota luan rolin e gjatësisë; pllakat mbi majën e katit i takojnë parapetit sipër
                List<Spot> Face(int side)
                {
                    var l = new List<Spot>(); for (int i = side * w.Left; i < (side + 1) * w.Left; i++) { double a = w.H[2 * i], b = w.H[2 * i + 1], h = b - a; if (h < 1 || a > st.Z1 - 1) continue; l.Add(new(view, 2 * i, a, a + h / 3, h / 2, 1, default)); l.Add(new(view, 2 * i + 1, b, b - h / 3, h / 2, 1, default)); }
                    return l;
                }
                var sides = new[] { Face(0), Face(1) }; var middle = Face(2); if (sides.Any(q => q.Count == 0)) continue; var raw = new (double N, double M, double V)[2, nc];
                for (int c = 0; c < nc; c++)
                {
                    if (f.Types[c] == "RS")
                    {
                        var F = w.F[c]; double nm = w.Line ? middle.Sum(x => F[x.I * WallForces.Comp]) : middle.Where((_, i) => i % 2 == 0).Sum(x => F[x.I * WallForces.Comp + 3]); bool signed = true;
                        for (int q = 0; q < 2; q++)
                        {
                            // shenjat e nyjeve i jep rasti statik i përdredhjes me forcën më të madhe te kjo faqe
                            double Size(int k) => sides[q].Sum(x => Math.Abs(w.F[k][x.I * WallForces.Comp])); int t = Enumerable.Range(0, nc).Where(k => f.Types[k] == "E").OrderByDescending(Size).FirstOrDefault(-1); var sg = t >= 0 && Size(t) > 0.5 ? w.F[t] : null; signed &= sg is not null; raw[q, c] = Shaken(sides[q], F, sg, nm, zc);
                        }
                        if (signed) continue;
                        // pa ngarkesë mbi të, dy momentet e skajeve mbajnë prerjen: M1 + M2 ≥ V·l
                        double both = raw[0, c].M + raw[1, c].M, vl = Math.Max(raw[0, c].V, raw[1, c].V) * len; if (both < vl) { double k = both > 0.05 * vl ? vl / both : 0; for (int q = 0; q < 2; q++) raw[q, c].M = k > 0 ? raw[q, c].M * k : vl / 2; }
                        continue;
                    }
                    // me shenjë: shtypja +, momenti + kur tërhiqet fundi, prerja si te trari (majtas +, djathtas −)
                    for (int q = 0; q < 2; q++)
                    {
                        double n = 0, m = 0, v = 0; foreach (var x in sides[q]) { var F = w.F[c]; int k = x.I * WallForces.Comp; n += F[k]; m += F[k] * (x.U - zc) / 1000 - F[k + 3]; v += F[k + 1]; } double d = q == 0 ? sign : -sign; raw[q, c] = (d * n, d * m, d * v);
                    }
                }
                var sec = new LintelSection { K = L.K, I = no };
                foreach (var c in mix)
                {
                    double G(int q, Func<(double N, double M, double V), double> of) { double v = 0; for (int i = 0; i < nc; i++) if (c.Static[i] != 0) v += c.Static[i] * of(raw[q, i]); return v; }
                    double E(int q, Func<(double N, double M, double V), double> of) { double v = 0; for (int i = 0; i < nc; i++) if (c.Quake[i] != 0) v += Math.Abs(c.Quake[i] * of(raw[q, i])); return v; }
                    double vl = G(0, x => x.V), vr = G(1, x => x.V), mid = G(0, x => x.M) + vl * len / 2 - (vl - vr) * len / 8;
                    for (int q = 0; q < 2; q++) sec.Acts.Add(new(c.Name, c.Seismic, G(q, x => x.V), E(q, x => x.V), G(q, x => x.M), E(q, x => x.M), mid, G(q, x => x.N), E(q, x => x.N)));
                }
                res.Add(sec);
            }
        }
        return res;
    }

    /// <summary>
    /// N, M dhe V të spektrit te një faqe e arkitrës. Vlerat e nyjeve janë pa shenjë, por arkitra lëkundet gjithmonë njësoj: dy copat e murit rrëshqasin lart e poshtë njëra
    /// ndaj tjetrës. Prandaj shenjat merren nga rasti statik i përdredhjes (<paramref name="sg"/>); N nuk merret nën atë të mesit të dritës, ku momenti është afër zeros.
    /// Pa atë rast: me sforcim linear çifti simetrik i nyjeve jep T² + T′² = 2(αN)² + 2(βM)², dhe kufiri i sipërm i M është Σ T·|z|.
    /// </summary>
    static (double N, double M, double V) Shaken(List<Spot> l, double[] f, double[]? sg, double n, double zc)
    {
        double At(Spot x, int i) => f[x.I * WallForces.Comp + i]; double v = l.Sum(x => At(x, 1)), own = l.Sum(x => At(x, 2)), most = l.Sum(x => At(x, 0) * Math.Abs(x.U - zc)) / 1000, all = l.Sum(x => At(x, 0)); if (all <= 0) return (0, own, v);
        if (sg is not null)
        {
            double ns = 0, ms = 0; foreach (var x in l) { int k = x.I * WallForces.Comp; double t = Math.Sign(sg[k]) * f[k]; ns += t; ms += t * (x.U - zc) / 1000 - Math.Sign(sg[k + 3]) * f[k + 2]; } return (Math.Min(all, Math.Max(Math.Abs(ns), n)), Math.Abs(ms), v);
        }
        if (n <= 0) { var (a, b) = Fit(l.Select(x => (x.X, x.W, At(x, 0), x.U)).ToList(), zc); return (a, b + own, v); }
        n = Math.Min(n, all); double h = l.Sum(x => x.W) / 1000, mid = l.Sum(x => x.X * x.W) / l.Sum(x => x.W), up = 0, low = 0;
        // sforcimi N/h + 12·M·y/h³ te nyja e pllakës me lartësi w: vendi i rezultantes së nyjes është X, gjysma e pllakës W
        foreach (var x in l) { double w = x.W / 1000, a = w / h, b = 12 * w * (x.X - mid) / 1000 / (h * h * h); up += At(x, 0) * At(x, 0) - a * a * n * n; low += b * b; }
        return (n, Math.Min(most, low > 0 ? Math.Sqrt(Math.Max(0, up) / low) : most) + own, v);
    }

    /// <summary>
    /// EC8 5.4.2.4 te muret e hollë (hw/lw &gt; 2), mbi bazën <paramref name="zb"/>: momenti i tërmetit merret aq më poshtë sa zhvendosja nga prerja dhe jo nën vijën
    /// nga baza në majë (5.4.2.4(5)); prerja në dy të tretat e sipërme jo nën vijën nga ajo e hw/3 te gjysma e bazës (5.4.2.4(8), figura 5.4).
    /// </summary>
    static void Envelope(List<WallSection> all, WallPlan pl, double zb, double top)
    {
        double hw = top - zb; if (hw < 1000) return;
        foreach (var o in all.Where(x => !x.Top && Math.Abs(x.Z - zb) < 150).ToList())
        {
            if (hw <= 2 * o.L) continue; const double z = 0.8; double al = z * o.L / 2 * 1.0;
            var line = all.Where(x => x.Z > zb - 150 && Math.Min(x.B, o.B) - Math.Max(x.A, o.A) > 0.7 * Math.Max(x.L, o.L)).OrderBy(x => x.Z).ThenBy(x => x.Top ? 0 : 1).ToList();
            for (int c = 0; c < o.Acts.Count; c++)
            {
                if (!o.Acts[c].Seismic) continue; var pts = line.Select(x => (x.Z, x.Acts[c].ME, x.Acts[c].V)).ToList();
                double At(double q, Func<(double Z, double ME, double V), double> of)
                {
                    if (q <= pts[0].Z) return of(pts[0]); double best = 0; for (int i = 0; i + 1 < pts.Count; i++) { double d = pts[i + 1].Z - pts[i].Z; if (q < pts[i].Z - 1 || q > pts[i + 1].Z + 1) continue; best = Math.Max(best, d < 1 ? Math.Max(of(pts[i]), of(pts[i + 1])) : of(pts[i]) + (of(pts[i + 1]) - of(pts[i])) * Math.Clamp((q - pts[i].Z) / d, 0, 1)); }
                    return best;
                }
                double m0 = o.Acts[c].ME, v0 = o.Acts[c].V, z3 = zb + hw / 3, v3 = At(z3, x => x.V);
                foreach (var x in line)
                {
                    var a = x.Acts[c]; double h = x.Z - zb; a.Me = Math.Max(a.ME, Math.Max(At(x.Z - al, q => q.ME), m0 * Math.Clamp(1 - (h - al) / hw, 0, 1)));
                    if (x.Z > z3) a.VLeast = v3 + (v0 / 2 - v3) * (x.Z - z3) / Math.Max(1, top - z3);
                }
            }
        }
    }

    /// <summary>
    /// Forca normale e kombinimit sizmik (kN) në këmbën e një kati për disa mure që punojnë si një prerje: pjesa e ngarkesave dhe ajo e tërmetit, që te kafazi
    /// mbyllet mes krahëve të tij. Null kur ndonjë mur nuk ka forca ose s'ka kombinim sizmik.
    /// </summary>
    public static (double G, double E)? Axial(VkProject p, IReadOnlyList<WallStorey> at, WallStack s)
    {
        if (p.Results is not { Walls.Count: > 0 } f || f.Mixes.Where(m => m.Seismic).ToList() is not { Count: > 0 } seis || at.Count == 0) return null; var l = new List<Spot>();
        foreach (var st in at) { if (Of(st, f) is not { } w) return null; double z = w.Where(c => !c.Top).Select(c => c.Z).DefaultIfEmpty(double.NaN).Min(); if (double.IsNaN(z)) return null; foreach (var c in w.Where(c => !c.Top && Math.Abs(c.Z - z) < 20)) l.AddRange(Plan(c)); }
        if (l.Count == 0) return null; double sign = f.WallSign; var n = Quake(l, f); double g0 = seis[0].Static.Select((k, i) => k == 0 ? 0 : k * sign * l.Sum(q => q.F.F[i][q.I * WallForces.Comp])).Sum(); return (g0, seis.Max(m => m.Quake.Select((k, i) => k * n[i]).Sum()));
    }

    /// <summary>
    /// Forca që muret mbi themelin i japin atij (kN, shtypja pozitive), te gjitha nyjet ose vetëm te një copë e tyre: më e madhja e kombinimeve me tërmetin
    /// × <paramref name="over"/>, ajo e ngarkesave pa tërmet dhe ajo e shfrytëzimit. Null kur ndonjë mur nuk ka forca nga MIDAS.
    /// Part: sa nga copa a–b e murit merret (0…1).
    /// </summary>
    public static (double Last, double Dead, double Serve)? Foot(MidasForces? f, IEnumerable<(string Id, Func<P2, P2, double>? Part)> parts, double over)
    {
        if (f is not { Walls.Count: > 0 } || f.Mixes.Count == 0) return null; var l = new List<Spot>();
        foreach (var (id, part) in parts)
        {
            if (!f.Walls.TryGetValue(id, out var w) || w.Where(c => !c.Top).ToList() is not { Count: > 0 } low) return null; double z = low.Min(c => c.Z);
            foreach (var c in low.Where(c => c.Z < z + 20)) l.AddRange(part is null ? Plan(c) : Plan(c).Select(q => { int k = q.I / 2 * 4; P2 a = new(c.X[k], c.X[k + 1]), b = new(c.X[k + 2], c.X[k + 3]), m = (a + b) / 2; double s = Math.Clamp(q.I % 2 == 0 ? part(a, m) : part(m, b), 0, 1); return q with { K = s, W = q.W * s }; }).Where(q => q.K > 0.001));
        }
        if (l.Count == 0) return null; double sign = f.WallSign; var stat = Enumerable.Range(0, f.Cases.Count).Select(i => sign * l.Sum(q => q.K * q.F.F[i][q.I * WallForces.Comp])).ToArray(); var n = Quake(l, f);
        double G(MidasForces.Mix m) => m.Static.Select((k, i) => k * stat[i]).Sum(); double E(MidasForces.Mix m) => m.Quake.Select((k, i) => Math.Abs(k) * n[i]).Sum(); var serve = f.Mixed("SGJP");
        return (f.Mixes.Max(m => G(m) + over * E(m)), f.Mixes.Where(m => !m.Seismic).Select(G).DefaultIfEmpty(f.Mixes.Max(G)).Max(), serve.Count > 0 ? serve.Max(G) : f.Mixes.Max(G) / 1.4);
    }

    /// <summary>
    /// Këmba e mureve mbi themel, për çdo kombinim të gjendjes së fundit dhe të shfrytëzimit (e njëjta radhë si te kolonat, <see cref="ForceDesign"/>): një
    /// trup për çdo copë pa hapje, të ndarë kur kalon <paramref name="most"/> mm. Null kur ndonjë mur nuk ka forca nga MIDAS.
    /// </summary>
    public static List<FootBody>? Feet(VkProject p, IReadOnlyList<Element> walls, double most)
    {
        if (p.Results is not { Walls.Count: > 0 } f || f.Mixes.Count == 0 || walls.Count == 0) return null; ForceDesign.Second? second = null; var res = new List<FootBody>();
        // mbahet mend te rezultatet: provat e përmasave (një projekt i vogël me murin dhe themelin) marrin po ato forca si projekti i plotë
        foreach (var w in walls) { if (f.Memo(FormattableString.Invariant($"këmba|{w.Id}|{w.P1.X:0}|{w.P1.Y:0}|{w.P2.X:0}|{w.P2.Y:0}|{most:0}"), () => new Lazy<List<FootBody>?>(() => Feet(f, second ??= new(p, f), w, most))).Value is not { } one) return null; res.AddRange(one); }
        return res;
    }

    static List<FootBody>? Feet(MidasForces f, ForceDesign.Second up, Element w, double most)
    {
        var serve = f.Mixed("SGJP"); double sign = f.WallSign; var rs = f.Types.Select(t => t == "RS").ToArray(); var res = new List<FootBody>();
        {
            if (!f.Walls.TryGetValue(w.Id, out var cuts) || cuts.Where(c => !c.Top).ToList() is not { Count: > 0 } low) return null; double z = low.Min(c => c.Z); P2 o = w.P1.XY, u = (w.P2.XY - o).Unit;
            var all = low.Where(c => c.Z < z + 20).SelectMany(c => Spots(q => (q - o).Dot(u), c)).GroupBy(q => (q.F, q.I / 2)).OrderBy(g => g.Min(q => q.U)).SelectMany(g => g).ToList(); if (all.Count == 0) return null;
            var runs = new List<List<Spot>>(); double end = double.MinValue; foreach (var q in all.Chunk(2)) { if (runs.Count == 0 || q.Min(x => x.U) > end + 80) runs.Add(new()); runs[^1].AddRange(q); end = Math.Max(end, q.Max(x => x.U)); }
            var mix = up.Wall(Math.Max(w.P1.Z, w.P2.Z) + Math.Max(0, w.H)); foreach (var run in runs)
            {
                double a = run.Min(q => q.U), b = run.Max(q => q.U); int k = (int)Math.Ceiling((b - a) / most - 1e-6);
                // copat e murit të gjatë ndahen mes pllakave, jo brenda tyre
                foreach (var part in run.GroupBy(q => (q.F, q.I / 2)).GroupBy(g => Math.Clamp((int)((g.Average(q => q.U) - a) / (b - a) * k), 0, Math.Max(0, k - 1))).Select(g => g.SelectMany(q => q).ToList()))
                {
                    double x0 = part.Min(q => q.U), x1 = part.Max(q => q.U), mid = (x0 + x1) / 2, big = 0; var sum = Enumerable.Range(0, f.Cases.Count).Select(c => Sum(part, c, rs[c], sign, mid)).ToArray(); var acts = new List<FootAct>(); static double R(double v) => Math.Round(v, 3);
                    foreach (var (c, sls) in mix.Select(c => (c, false)).Concat(serve.Select(c => (c, true))))
                    {
                        double G(Func<(double N, double M, double V, double O), double> of) { double v = 0; for (int i = 0; i < sum.Length; i++) if (c.Static[i] != 0) v += c.Static[i] * of(sum[i]); return v; }
                        double E(Func<(double N, double M, double V, double O), double> of) { double v = 0; for (int i = 0; i < sum.Length; i++) if (c.Quake[i] != 0) v += Math.Abs(c.Quake[i] * of(sum[i])); return v; }
                        // V është ajo që themeli i jep murit: mbi themel vepron me shenjë të kundërt dhe e rrit momentin me thellësinë
                        acts.Add(new(c.Name, c.Seismic, sls, R(G(x => x.N)), R(G(x => x.M)), 0, R(-G(x => x.V)), 0, R(E(x => x.N)), R(E(x => x.M)), 0, R(E(x => x.V)), 0) { Sure = true }); if (!sls) big = Math.Max(big, Math.Abs(G(x => x.O)));
                    }
                    res.Add(new(o + u * mid, Math.Atan2(u.Y, u.X), acts) { Len = x1 - x0, Wall = w, Out = big });
                }
            }
        }
        return res;
    }

    /// <summary>N e çdo rasti tërmeti (pa shenjë) për disa nyje bashkë; te spektri vlerat e nyjeve nuk mblidhen verbërisht, sepse një pjesë mbyllet mes tyre.</summary>
    static double[] Quake(List<Spot> l, MidasForces f)
    {
        double len = l.Sum(q => q.W); var o = l.Aggregate(new P2(0, 0), (a, q) => a + q.At * (q.W / len)); double big = Math.Max(1, l.Max(q => (q.At - o).Len));
        double N(int c)
        {
            double Fz(Spot q) => q.K * q.F.F[c][q.I * WallForces.Comp]; if (f.Types[c] != "RS") return Math.Abs(l.Sum(Fz)); double all = l.Sum(Fz); if (all <= 0) return 0;
            double[] P(Spot q) { var d = (q.At - o) / big; return new[] { 1, d.X, d.Y, d.X * d.X, d.X * d.Y, d.Y * d.Y }; } double Y(Spot q) => Math.Pow(Fz(q) / q.W, 2);
            // një mur i vetëm shtrihet në një vijë: atëherë mjafton trajta përgjatë saj
            if (l.Count < 8 || Least(l.Select(q => (P(q), Y(q), q.W)).ToList()) is not { } k) { var u = l.OrderByDescending(q => (q.At - l[0].At).Len).First().At - l[0].At; return u.Len < 1 ? all : Fit(l.Select(q => { double x = (q.At - o).Dot(u.Unit); return (x, q.W, Fz(q), x); }).ToList(), 0).N; }
            double fit = l.Sum(q => { var x = P(q); return q.W * Math.Sqrt(Math.Max(0, Enumerable.Range(0, 6).Sum(i => k[i] * x[i]))); }); return fit <= 0 ? all : Math.Min(all, Math.Sqrt(Math.Max(0, k[0])) * len * all / fit);
        }
        return Enumerable.Range(0, f.Cases.Count).Select(N).ToArray();
    }

    static IEnumerable<Spot> Plan(WallForces w)
    {
        for (int i = 0; i < w.Plates; i++) { var a = new P2(w.X[4 * i], w.X[4 * i + 1]); var b = new P2(w.X[4 * i + 2], w.X[4 * i + 3]); double h = (b - a).Len; if (h < 1) continue; yield return new(w, 2 * i, 0, 0, h / 2, 1, a + (b - a) / 3); yield return new(w, 2 * i + 1, 0, 0, h / 2, 1, b - (b - a) / 3); }
    }
}
