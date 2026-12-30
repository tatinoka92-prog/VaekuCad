using System.Globalization;
using System.Text;
using Vk.Core.Analysis;
using Vk.Core.Sources;

namespace Vk.Core.Rules;

/// <summary>Armimi që një kat i murit kërkon nga forcat e analizës (EC2 6.1, 6.2; EC8 5.4.2.4): vlera më e vogël e skajit dhe e rrjetës.</summary>
/// <param name="De">Ø i vertikaleve të skajit.</param><param name="Lc">Gjatësia më e vogël e skajit (mm); 0 = ajo e rregullave.</param>
/// <param name="Dv">Vertikalet e trupit në çdo faqe.</param><param name="Dh">Horizontalet në çdo faqe.</param>
/// <param name="Ds">Ø i stafave kur copat e shkurtra pranë dyerve e kërkojnë për prerjen; 0 = ajo e rregullave.</param><param name="Ss">Hapi i tyre më i madh; 0 = ai i rregullave.</param>
/// <param name="Se">Hapi më i madh i vertikaleve të skajit; 0 = ai i rregullave (<see cref="Urim.WallEndBarSpacing"/>).</param>
public sealed record WallNeed(int De, double Lc, int Dv, double Sv, int Dh, double Sh, int Ds = 0, double Ss = 0, double Se = 0);

/// <summary>Kontrolli i një prerjeje: përkulja me forcë normale dhe prerja, secila me kombinimin e saj më të keq.</summary>
public sealed record WallFit(WallSection Sec, double Util, string Combo, double N, double M, double Mo, double VEd, string VCombo, double VRds, double VRdMax)
{
    public bool Bends => Util <= 1.005;
    public bool Shears => VEd <= VRds * 1.005;
    public bool Crushes => VEd > VRdMax * 1.005;
    public bool Ok => Bends && Shears && !Crushes;
}

/// <summary>
/// Muri me forcat e MIDAS-it: çdo prerje (këmba dhe koka e çdo kati, çdo copë mes dyerve) kontrollohet në përkulje me forcë normale në të dy drejtimet
/// dhe në prerje; hekuri që mungon shtohet me radhën që kushton më pak. Prerja e tërmetit rritet 1.5 herë (EC8 5.4.2.4(7)), në DCH nga kapaciteti
/// (5.5.2.4.1(7)).
/// </summary>
public static class WallStrength
{
    /// <summary>Nga vjen NEd kur e ka dhënë analiza.</summary>
    public const string From = "MIDAS";
    /// <summary>Kontrollet që i zgjidh vetëm një mur më i trashë (lista "seksionet").</summary>
    public static readonly string[] Lines = { "N dhe M te muri", "Prerja e murit: horizontalet", "Prerja e murit: betoni", "νd i murit", "Trashësia e murit", "Trashësia e elementit skajor", "Arkitra: përkulja", "Arkitra: betoni", "Shtytja e dheut: vertikalet", "Shtytja e dheut: prerja", "Shtytja e dheut anash: horizontalet" };
    /// <summary>Muri i ka forcat e veta nga analiza e fundit.</summary>
    public static bool Known(VkProject p, Element e) => p.Results is { } f && f.Walls.ContainsKey(e.Id);
    const double ArmZ = 0.8;

    // ================================================================= pikat

    /// <summary>Muri mbahet nga një mur tjetër ose një kolonë te kjo faqe: kjo e shkurton gjatësinë e përkuljes jashtë rrafshit.</summary>
    static bool Held(WallLevel L, double u, int side)
    {
        if (L.St.Columns.Any(c => Math.Abs((side < 0 ? c.U1 : c.U0) - u) < 5)) return true; var e = side < 0 ? L.E0 : L.E1;
        return Math.Abs(e.Face - u) < 5 && (e.Meets || e.Kind == EndKind.Column);
    }

    /// <summary>Gjatësia e përkuljes jashtë rrafshit (mm): EC2 12.6.5.1, tabela 12.1, me skajet lart e poshtë të lidhura me soletat (× 0.85).</summary>
    internal static double Buckle(WallLevel L, WallSection s)
    {
        double h = Math.Max(L.St.Height - L.St.SlabDepth, 0.5 * L.St.Height), b = s.L; int n = (Held(L, s.A, -1) ? 1 : 0) + (Held(L, s.B, 1) ? 1 : 0);
        double beta = n == 2 ? b >= h ? 1 / (1 + h / b * (h / b)) : b / (2 * h) : n == 1 ? 1 / (1 + h / (3 * b) * (h / (3 * b))) : 1; return 0.85 * beta * h;
    }

    /// <summary>Momenti jashtë rrafshit me jashtëqendërsinë më të vogël, imperfeksionin dhe rendin e dytë (EC2 5.2(7), 6.1(4), 5.8.8).</summary>
    static double Out(double m, double nKn, double l0, WallSection s, double omega, Urim r)
    {
        double n = Math.Max(nKn, 0), t = s.T, med = m + n * l0 / 400 / 1000, nrel = Math.Max(n * 1000 / (s.L * t * r.Fcd), 1e-6), lam = l0 * Math.Sqrt(12) / t, lim = 20 / (1 + 0.2 * r.ColumnPhiEf) * 1.1 * 0.7 / Math.Sqrt(nrel);
        if (n > 0 && lam > lim) { double nu = 1 + omega, kr = Math.Clamp((nu - nrel) / (nu - 0.4), 0, 1), kf = Math.Max(1, 1 + (0.35 + r.Fck / 200 - lam / 150) * r.ColumnPhiEf); med += n * kr * kf * (r.Fyd / 200000) / (0.45 * (t - 50)) * l0 * l0 / 10 / 1000; }
        return Math.Max(med, n * Math.Max(t / 30, 20) / 1000);
    }

    static List<(double N, double M, double Mo, string Combo)> Points(WallLevel L, WallSection s, double omega, Urim r)
    {
        double l0 = Buckle(L, s), al = ArmZ * s.L * r.WallCot / 2000; var res = new List<(double, double, double, string)>(); bool low = s.K == 0 && !s.Top;
        foreach (var a in s.Acts)
            foreach (double n in a.NE > 0 ? new[] { a.NG + a.NE, a.NG - a.NE } : new[] { a.NG })
            {
                // zhvendosja e hekurit nga prerja (EC2 6.2.3(7)); te kombinimi sizmik e ka mbështjellësja, te këmba momenti është më i madhi
                double m = a.M + (a.Seismic || low ? 0 : Math.Abs(a.VG) * al); res.Add((n, m, Out(Math.Abs(a.OG) + a.OE, n, l0, s, omega, r), a.Combo));
            }
        return res;
    }

    // ================================================================= kapaciteti

    /// <summary>Vertikalet e planit në një prerje: u nga mesi i saj, v nga mesi i trashësisë, As.</summary>
    public static List<(double U, double V, double As)> Bars(WallPlan pl, WallLevel L, WallSection s)
    {
        var res = new List<(double, double, double)>(); var st = L.St; double c = (s.A + s.B) / 2;
        foreach (var (u, zone) in L.Us)
            if (u >= s.A - 1 && u <= s.B + 1)
                foreach (int f in new[] { 1, -1 }) res.Add(((zone?.At(u, f) ?? u) - c, pl.VVert(st, f, zone is not null) - st.Off, Urim.Area(zone is not null ? pl.EndDia(st) : pl.BodyDia(st, f))));
        return res;
    }

    static (double U, string Combo, double N, double M, double Mo) Bend(WallLevel L, WallSection s, List<(double U, double V, double As)> bars, Urim r)
    {
        double om = bars.Sum(b => b.As) * r.Fyd / (s.L * s.T * r.Fcd); var pts = Points(L, s, om, r); if (pts.Count == 0) return (0, "", 0, 0, 0);
        // skajet mund të kenë armim të ndryshëm: momenti provohet në të dy kahet
        var (u, at) = ColumnAnalysis.WallUtil(s.L, s.T, bars, pts.Select(q => (q.N, q.M, q.Mo)).Concat(Even(bars) ? Enumerable.Empty<(double, double, double)>() : pts.Select(q => (q.N, -q.M, q.Mo))).ToList(), r);
        if (at < 0) return (u, "", 0, 0, 0); var p = pts[at % pts.Count]; return (u, p.Combo, p.N, p.M, p.Mo);
    }

    static bool Even(List<(double U, double V, double As)> l) { var a = l.Select(b => (Math.Round(b.U / 5), b.As)).Order().ToList(); return a.SequenceEqual(l.Select(b => (Math.Round(-b.U / 5), b.As)).Order()); }

    /// <summary>Prerja e murit, betoni i shtyllëzave: αcw·bw·z·ν1·fcd/(cotθ + tanθ), z = 0.8·lw; DCH 40 % te zona kritike (EC8 5.5.3.4.2(1)).</summary>
    public static double VRdMax(double lw, double t, bool critical, Urim r) =>
        t * ArmZ * lw * 0.6 * (1 - r.Fck / 250) * r.Fcd / (r.WallCot + 1 / r.WallCot) / 1000 * (critical && r.Class == Ductility.DCH ? 0.4 : 1);

    /// <summary>Prerja që mbajnë horizontalet (kN); <paramref name="ash"/> = mm²/mm në të dy faqet.</summary>
    public static double VRds(double lw, double ash, Urim r) => ash * ArmZ * lw * r.Fyd * r.WallCot / 1000;

    /// <summary>Horizontalet e një prerjeje (mm²/mm): rrjeta në të dy faqet, ose te shtyllëza pranë derës dy krahët e gjatë të stafave.</summary>
    static double Ash(WallPlan pl, WallLevel L, WallSection s)
    {
        if (!L.Stub(s.A, s.B)) return 2 * Urim.Area(pl.HorDia(L.St)) / pl.HStep(L.St);
        bool crit = L.Critical && s.Z < pl.CritTop + 1 && s.Z > pl.CritBot - 1; double d = pl.HasHand && L.Hand is not null ? pl.HoopDia(L.St) : pl.DstOf(L); return 2 * Urim.Area(d) / (L.Hand is { } h && (crit ? h.S1 : h.S2) is > 0 and var q ? q : crit ? pl.HoopCrit(L.St) : pl.HoopNorm(L.St));
    }

    /// <summary>Rritja ε e prerjes së tërmetit: DCM 1.5 (EC8 5.4.2.4(7)); DCH nga momenti që mban baza (5.5.2.4.1(7), (8)).</summary>
    static double Gain(WallPlan pl, WallSection s, MidasForces f, Dictionary<int, double> over, Urim r)
    {
        if (r.Class != Ductility.DCH) return 1.5; double q = Math.Max(1.5, f.Q), t1 = f.Modes.Select(m => m.T).DefaultIfEmpty(0).Max(), tc = r.Corners.TC, se = Math.Max(1, t1 / tc);
        double zb = pl.CritTop - pl.Hcr; double k = 1.2 * over.GetValueOrDefault(0, 1.2); return pl.S.Top - zb > 2 * s.L ? Math.Clamp(q * Math.Sqrt(k / q * (k / q) + 0.1 * se * se), 1.5, q) : Math.Clamp(k, 1, q);
    }

    static (double V, string Combo) Shear(WallSection s, double gain)
    {
        double v = 0; string c = ""; foreach (var a in s.Acts) { double x = a.Seismic ? gain * Math.Max(a.V, a.VLeast) : a.V; if (x > v) (v, c) = (x, a.Combo); } return (v, c);
    }

    /// <summary>MRd/MEd te baza e murit në kombinimin sizmik (vetëm DCH).</summary>
    static Dictionary<int, double> Over(WallPlan pl, Urim r)
    {
        var res = new Dictionary<int, double>(); if (r.Class != Ductility.DCH) return res; double zb = pl.CritTop - pl.Hcr; double best = 0;
        foreach (var s in pl.Sections.Where(x => !x.Top && Math.Abs(x.Z - zb) < 150)) { var L = pl.Levels[s.K]; var pts = s.Acts.Where(a => a.Seismic).SelectMany(a => new[] { (a.NG + a.NE, a.M, 0.0), (a.NG - a.NE, a.M, 0.0) }).ToList(); double u = ColumnAnalysis.WallUtil(s.L, s.T, Bars(pl, L, s), pts, r).U; if (u > 0.01) best = Math.Max(best, 1 / u); }
        res[0] = Math.Max(1, best); return res;
    }

    // ================================================================= kontrolli

    /// <summary>Kontrolli i çdo prerjeje të katit <paramref name="k"/>, me shufrat e planit ose me ato të dhëna (nga armimi i vërtetë).</summary>
    /// <param name="bars">Vertikalet e vërteta: (u përgjatë murit, v nga mesi i trashësisë, As).</param><param name="ash">Horizontalet e vërteta (mm²/mm, të dy faqet).</param>
    public static List<WallFit> Check(WallPlan pl, int k, Urim r, MidasForces f, IReadOnlyList<(double U, double V, double As)>? bars = null, double? ash = null)
    {
        var L = pl.Levels[k]; var over = Over(pl, r); var res = new List<WallFit>();
        foreach (var s in pl.Sections.Where(x => x.K == k))
        {
            double c = (s.A + s.B) / 2; var b = bars is null ? Bars(pl, L, s) : bars.Where(q => q.U >= s.A - 1 && q.U <= s.B + 1).Select(q => (q.U - c, q.V, q.As)).ToList(); var (u, combo, n, m, mo) = Bend(L, s, b, r); var (v, vc) = Shear(s, Gain(pl, s, f, over, r));
            res.Add(new(s, u, combo, n, m, mo, v, vc, VRds(s.L, L.Stub(s.A, s.B) || ash is null ? Ash(pl, L, s) : ash.Value, r), VRdMax(s.L, s.T, L.Critical, r)));
        }
        return res;
    }

    // ================================================================= zgjedhja e hekurit

    /// <summary>
    /// Hekuri që mungon, nga kati i sipërm poshtë: secili kat ka të paktën Ø dhe hapin e atij mbi të. Për përkuljen provohen Ø e skajit (16/18/20), zgjatja e
    /// skajit deri 2 herë, shufrat e skajit më të dendura (12.5 dhe 10 cm), hapi dhe Ø i vertikaleve të trupit, sipas peshës; për prerjen horizontalet. Kur asnjë nuk mjafton mbetet më i forti dhe kontrolli e thotë.
    /// </summary>
    internal static Dictionary<int, WallNeed> Need(WallPlan pl, Urim r, MidasForces f, Action<WallLevel> lay, bool fixV, bool fixH, bool fixE, bool fixS)
    {
        for (int turn = 0; turn < 3; turn++)
        {
            bool changed = false; WallNeed? above = null;
            for (int k = pl.Levels.Count - 1; k >= 0; k--)
            {
                var L = pl.Levels[k]; var secs = pl.Sections.Where(s => s.K == k).ToList(); var old = pl.Needs.GetValueOrDefault(k); if (secs.Count == 0) { above = old ?? above; continue; }
                var now = new WallNeed(pl.EndDia(L.St), old?.Lc ?? 0, Math.Max(pl.BodyDia(L.St, 1), pl.BodyDia(L.St, -1)), pl.VStep(L.St), pl.HorDia(L.St), pl.HStep(L.St), old?.Ds ?? 0, old?.Ss ?? 0, old?.Se ?? 0); var start = now;
                if (above is not null) now = Over(pl, L, now, above, fixV, fixH, fixE); void Put(WallNeed n) { pl.Needs[k] = n; lay(L); } if (now != start) Put(now);
                double Worst() => secs.Select(s => Bend(L, s, Bars(pl, L, s), r).U).DefaultIfEmpty(0).Max();
                if (Worst() > 1.0)
                {
                    // së pari skajet (Ø dhe gjatësia, pastaj shufra më të dendura) me rrjetën e murit siç është; vetëm kur nuk mjaftojnë forcohet edhe trupi. Më i rëndi
                    // nuk është gjithmonë më i forti (skaji më i gjatë i rirreshton shufrat), ndaj kur mungon pak provohen disa nga fundi dhe, kur asnjë nuk mjafton,
                    // mbetet ai me shfrytëzimin më të vogël
                    var top = (U: Worst(), Need: now);
                    bool Pick(List<WallNeed> l, bool last)
                    {
                        double Try(int i) { Put(l[i]); double u = Worst(); if (u < top.U - 1e-6) top = (u, l[i]); return u; }
                        int lo = -1, hi = l.Count - 1, most = Math.Max(0, l.Count - 6); for (double u = 0; hi >= most && (u = Try(hi)) > 1.0; hi--) if (u > 1.4 && !last) return false;
                        if (hi < most) return false;
                        while (hi - lo > 1) { int m = (lo + hi) / 2; if (Try(m) <= 1.0) hi = m; else lo = m; } Put(now = l[hi]); return true;
                    }
                    var from = now; var dense = Denser(from.Se, r); var all = dense.Prepend(from.Se).ToArray();
                    if (!Pick(Ladder(pl, L, from, null, null, fixE, r), fixV && dense.Length == 0) && !(dense.Length > 0 && Pick(Ladder(pl, L, from, null, dense, fixE, r), fixV)) && !fixV)
                    { var web = Meshes(from.Dv, from.Sv, pl.Sv, r); if (!Pick(Ladder(pl, L, from, web.Where(w => w.D == from.Dv).ToList(), all, fixE, r), false)) Pick(Ladder(pl, L, from, web, all, fixE, r), true); }
                    if (top.U > 1.0) Put(now = top.Need);
                }
                if (!fixH)
                {
                    double gain = 1.5; if (r.Class == Ductility.DCH) gain = Gain(pl, secs[0], f, Over(pl, r), r);
                    double ash = secs.Where(s => !L.Stub(s.A, s.B)).Select(s => Shear(s, gain).V * 1000 / (ArmZ * s.L * r.Fyd * r.WallCot)).DefaultIfEmpty(0).Max(), asv = 2 * Urim.Area(now.Dv) / now.Sv; ash = Math.Max(ash, 0.25 * asv);
                    if (2 * Urim.Area(now.Dh) / now.Sh < ash) { var l = Meshes(now.Dh, now.Sh, pl.Sh, r); int i = l.FindIndex(q => 2 * Urim.Area(q.D) / q.S >= ash); if (l.Count > 0) { var h = i < 0 ? l.MaxBy(q => Urim.Area(q.D) / q.S) : l[i]; Put(now = now with { Dh = h.D, Sh = h.S }); } }
                }
                if (!fixS && secs.Any(s => L.Stub(s.A, s.B)))
                {
                    // copat e shkurtra pranë dyerve: prerjen e mbajnë krahët e gjatë të stafave, ndaj ato dendësohen dhe pastaj trashen
                    double gain = Gain(pl, secs[0], f, Over(pl, r), r); bool Short() => secs.Any(s => L.Stub(s.A, s.B) && Shear(s, gain).V > VRds(s.L, Ash(pl, L, s), r) * 1.0005);
                    int least = pl.DstOf(L); foreach (int d in new[] { least, 10, 12 }.Where(d => d >= least).Distinct()) { foreach (double s in new[] { 200.0, 150, 125, 100, 75 }) { if (!Short()) break; Put(now = now with { Ds = d > least || now.Ds > 0 ? d : 0, Ss = s }); } if (!Short()) break; }
                }
                if (now != start) changed = true; if (pl.Needs.ContainsKey(k)) above = pl.Needs[k];
            }
            if (!changed) break; foreach (var L in pl.Levels) lay(L);
        }
        return new(pl.Needs);
    }

    /// <summary>Kati nuk ka më pak hekur se ai mbi të: Ø dhe gjatësia e skajit, dhe rrjeta me të njëjtin Ø ose më të madh.</summary>
    static WallNeed Over(WallPlan pl, WallLevel L, WallNeed n, WallNeed up, bool fixV, bool fixH, bool fixE)
    {
        static (int, double) Mesh(int d, double s, int du, double su) => Urim.Area(d) / s >= Urim.Area(du) / su * 0.999 && d >= du ? (d, s) : (Math.Max(d, du), d > du ? s : su); var (dv, sv) = Mesh(n.Dv, n.Sv, up.Dv, up.Sv); var (dh, sh) = Mesh(n.Dh, n.Sh, up.Dh, up.Sh);
        return n with { De = fixE ? n.De : Math.Max(n.De, up.De), Lc = Math.Max(n.Lc, Math.Min(up.Lc, Longest(pl, L))), Dv = fixV ? n.Dv : dv, Sv = fixV ? n.Sv : sv, Dh = fixH ? n.Dh : dh, Sh = fixH ? n.Sh : sh, Se = n.Se > 0 && up.Se > 0 ? Math.Min(n.Se, up.Se) : Math.Max(n.Se, up.Se) };
    }

    /// <summary>
    /// Skaji më i gjatë që lejon trashësia te zona kritike: mbi max(2·bw; 0.2·lw) EC8 5.4.3.4.2(10) kërkon bw ≥ hs/10. Muri më i hollë forcohet te trupi.
    /// </summary>
    static double Longest(WallPlan pl, WallLevel L)
    {
        if (!L.Critical || L.Nu <= WallConfinement.NuFree || L.St.T >= L.St.Height / 10 - 1) return double.MaxValue;
        // kur vetë ngujimi kërkon më shumë, trashësia nuk mjafton gjithsesi: skaji i zgjatur mbetet më i mirë se trupi i rënduar, që e shton zonën e shtypur
        double most = Math.Max(2 * L.St.T, 0.2 * L.Piers.Select(q => L.Run(q.A, q.B)).DefaultIfEmpty(L.Lw).Max()); return pl.LcMin > most ? double.MaxValue : most;
    }

    /// <summary>Rrjetat më të forta se ajo e tanishme (Ø d0 çdo s0), më i dendur me të njëjtin Ø, pastaj Ø14 dhe Ø16; hapi jo mbi <paramref name="most"/>.</summary>
    internal static List<(int D, double S)> Meshes(int d0, double s0, double most, Urim r)
    {
        double step = Math.Max(1, r.SpacingStep); var l = new List<(int D, double S)>();
        foreach (int d in new[] { d0, 14, 16 }.Where(d => d >= d0).Distinct()) foreach (double s in new[] { s0, 200, 150, 125, 100 }.Distinct().Where(s => s == s0 || s <= most && Math.Abs(s / step - Math.Round(s / step)) < 1e-6)) if (Urim.Area(d) / s > Urim.Area(d0) / s0 * 1.001) l.Add((d, s));
        return l.OrderBy(q => q.D).ThenByDescending(q => q.S).ToList();
    }

    /// <summary>Hapat më të dendur të vertikaleve të skajit: 12.5 dhe 10 cm. Mes shufrave Ø20 që mbivendosen mbeten të paktën 6 cm (EC2 8.2).</summary>
    static double[] Denser(double se, Urim r) { double s0 = se > 0 ? se : r.WallEndBarSpacing, step = Math.Max(1, r.SpacingStep); return new[] { 125.0, 100 }.Where(s => s < s0 - 1 && Math.Abs(s / step - Math.Round(s / step)) < 1e-6).ToArray(); }

    /// <summary>
    /// Çfarë provohet për përkuljen, sipas peshës: Ø dhe gjatësia e skajit, me rrjetën e tanishme të trupit ose me <paramref name="web"/>, me hapin e tanishëm të
    /// shufrave të skajit ose me <paramref name="steps"/>.
    /// </summary>
    static List<WallNeed> Ladder(WallPlan pl, WallLevel L, WallNeed n, List<(int D, double S)>? web, double[]? steps, bool fixE, Urim r)
    {
        double lc = Math.Max(n.Lc, L.Zones.Where(z => z.Bars.Count > 1).Select(z => z.Lc).DefaultIfEmpty(0).Max()); int nz = Math.Max(1, L.Zones.Count);
        var de = fixE || L.Zones.Count == 0 ? new[] { n.De } : r.WallEndDia.Where(d => d >= n.De).Append(n.De).Distinct().Order().ToArray(); double lw = L.Piers.Select(q => L.Run(q.A, q.B)).DefaultIfEmpty(L.Lw).Max(), lc0 = WallDesign.BoundaryLength(lw, L.St.T);
        // skaji zgjatet deri 2.5 herë, por jo mbi 0.4 e copës më të gjatë: mes dy skajeve mbetet trupi. Kufiri provohet edhe vetë, përndryshe
        // muri i trashë (lc = 1.5·bw) do të mbetej pa asnjë zgjatje dhe do të dilte më i dobët se ai më i hollë
        double most = Num.Down(Math.Min(0.4 * lw, Longest(pl, L)), 50);
        var len = L.Zones.Count == 0 ? new[] { n.Lc } : new[] { 1.5, 2, 2.5 }.Select(q => Math.Min(Num.Up(q * lc0, 50), most)).Where(q => q > lc + 1).Distinct().Prepend(n.Lc).ToArray();
        double Weight(WallNeed q) { double z = q.Lc > n.Lc ? q.Lc : lc; return nz * 2 * (z / (q.Se > 0 ? q.Se : r.WallEndBarSpacing) + 1) * Urim.Area(q.De) + 2 * Math.Max(0, L.Lw - nz * z) / q.Sv * Urim.Area(q.Dv); }
        return (from d in de from c in len from w in web ?? new() { (n.Dv, n.Sv) } from g in steps ?? new[] { n.Se } select n with { De = d, Lc = c, Dv = w.D, Sv = w.S, Se = g }).Where(q => q != n).OrderBy(Weight).ToList();
    }

    // ================================================================= shenja për ruajtjen e rezultatit

    /// <summary>Gjithçka që përcakton prerjet e murit te modeli i analizës.</summary>
    internal static string GeoKey(VkProject p, WallPlan pl)
    {
        var b = new StringBuilder(); void A(double v) => b.Append(v.ToString("0.#", CultureInfo.InvariantCulture)).Append(','); A(pl.CritTop); A(pl.Hcr); A(pl.S.Top); A(pl.S.O.X); A(pl.S.O.Y); b.Append(pl.Seismic ? 's' : 'b');
        foreach (var L in pl.Levels) { b.Append('|'); foreach (var e in L.St.Els) b.Append(e.Id).Append(' '); A(L.St.Z0); A(L.St.Z1); A(L.St.T); A(L.Ue0); A(L.Ue1); foreach (var o in L.St.Openings) { A(o.U0); A(o.U1); A(o.Z0); A(o.Z1); } b.Append('c'); foreach (var c in L.St.Columns) { A(c.U0); A(c.U1); } }
        return b.Append('#').Append(WallDemand.LoadKey(p, pl)).ToString();
    }

    /// <summary>Armimi i planit para shtesave dhe rregullat që e zgjedhin atë.</summary>
    internal static string BarKey(WallPlan pl, Urim r)
    {
        var b = new StringBuilder(); void A(double v) => b.Append(v.ToString("0.###", CultureInfo.InvariantCulture)).Append(','); foreach (var v in new[] { r.Fck, r.Fyk, r.AlphaCc, r.WallCot, r.ColumnPhiEf, r.WallEndBarSpacing, r.SpacingStep, r.Corners.TC, pl.CoverIn, pl.CoverOut, pl.SCrit, pl.SNorm, pl.Dst, pl.DstUp, pl.LcMin, pl.Dl, pl.CritBot }) A(v); b.Append(r.Class).Append(string.Join('/', r.WallEndDia));
        foreach (var L in pl.Levels) { b.Append('|'); A(pl.EndDia(L.St)); A(pl.BodyDia(L.St, 1)); A(pl.BodyDia(L.St, -1)); A(pl.VStep(L.St)); A(pl.HorDia(L.St)); A(pl.HStep(L.St)); A(pl.DstOf(L)); A(pl.HoopCrit(L.St)); A(pl.HoopNorm(L.St)); foreach (var (u, z) in L.Us) { A(u); b.Append(z is null ? '-' : 'z'); } }
        return b.ToString();
    }
}
