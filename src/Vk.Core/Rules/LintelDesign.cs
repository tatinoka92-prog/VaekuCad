using Vk.Core.Analysis;
using Vk.Core.Sources;

namespace Vk.Core.Rules;

/// <summary>Arkitra mbi një hapje: forcat e saj, hekuri që u zgjodh dhe çfarë mban ai. Nga këtu e marrin detajuesi, dritarja "Armimi" dhe kontrolli.</summary>
public sealed class LintelPlan
{
    /// <summary>Kati (numri te <see cref="WallPlan.Levels"/>), hapja dhe a është derë.</summary>
    public int K { get; init; }
    public WallOpening O { get; init; } = null!;
    public bool Door { get; init; }
    /// <summary>Trashësia, lartësia (nga koka e hapjes te maja e soletës) dhe drita (mm).</summary>
    public double T { get; init; }
    public double H { get; init; }
    public double L { get; init; }
    /// <summary>Punon si tra: shufra lart e poshtë dhe stafa të mbyllura. Dera gjithmonë; dritarja vetëm kur hekuri rreth saj nuk mjafton.</summary>
    public bool Beam { get; set; }
    /// <summary>Shufrat në secilën shtresë, stafat dhe hapi i tyre.</summary>
    public int Dia { get; set; }
    public int Bars { get; set; }
    /// <summary>Sa prej tyre janë te rreshti i parë; të tjerat rrinë mbi të (lart: nën të), <see cref="RowGap"/> larg.</summary>
    public int First { get; set; }
    public double RowGap => Dia + Math.Max(25, Dia);
    /// <summary>Prerja dhe momenti i tërmetit pas rishpërndarjes mes kateve, si pjesë e asaj të analizës (1 = pa rishpërndarje).</summary>
    public double Share { get; set; } = 1;
    public int Hoop { get; set; }
    public double Step { get; set; }
    /// <summary>Hapi më i madh i lejuar i stafave (EC8 5.4.3.1.2(6), 5.5.3.1.3(6)); mur jo sizmik: 0.75·d.</summary>
    public double StepMax { get; set; }
    /// <summary>Forcat erdhën nga MIDAS; përndryshe vlerësim nga ngarkesa e soletës.</summary>
    public bool Known { get; set; }
    /// <summary>Përkulja më e keqe (kNm), tërheqja bashkë me të (kN) dhe sa % e hekurit përdoret.</summary>
    public double MEd { get; set; }
    public double Pull { get; set; }
    public string MCombo { get; set; } = "";
    public double Util { get; set; }
    /// <summary>MRd e arkitrës pa tërheqje (kNm).</summary>
    public double MRd { get; set; }
    /// <summary>Momenti bashkë me horizontalet e murit që kalojnë ngjitur me shufrat e arkitrës (kNm): ai jep prerjen nga kapaciteti. 0 = njësoj si <see cref="MRd"/>.</summary>
    internal double MCap { get; set; }
    /// <summary>Prerja më e keqe (kN), nga vjen, dhe sa mbajnë stafat dhe betoni.</summary>
    public double VEd { get; set; }
    public string VFrom { get; set; } = "";
    public double VRds { get; set; }
    public double VRdMax { get; set; }
    /// <summary>EC8 5.5.3.5(3), vetëm DCH: shufra për çdo diagonale të trarit lidhës; null kur nuk duhen.</summary>
    public (int N, int Dia, double As)? Cross { get; set; }

    /// <summary>Shufrat përtej faqes së hapjes (mm): sa kanë te ana më e ngushtë dhe sa duhen (EC2 8.4.4).</summary>
    public double Past { get; set; }
    public double PastNeed { get; set; }
    internal List<LintelAct> Acts { get; set; } = new();
    internal LintelPlan Copy() => (LintelPlan)MemberwiseClone();

    public bool Bends => Util <= 1.005;
    public bool Shears => VEd <= VRds * 1.005;
    public bool Crushes => VEd > VRdMax * 1.005;
    public string Text => $"{Bars}+{Bars}Ø{Dia}, StØ{Hoop}/{Num.Cm5(Step)}";
}

/// <summary>
/// Arkitrat mbi dyer dhe dritare. Me forcat e MIDAS-it arkitra është trau që lidh dy copat e murit: tërmeti i jep momente të kundërta te dy faqet dhe
/// prerje pothuajse të njëtrajtshme (EC8 5.5.3.5). Pa to llogaritet ngarkesa e soletës dhe pesha e saj. Te muret sizmike stafat mbajnë prerjen që i
/// përgjigjet momentit të hekurit të vendosur (EC8 5.4.2.2), që arkitra të përkulet para se të këputet.
/// </summary>
public static class LintelDesign
{
    /// <summary>Nën këtë lartësi mbi hapje nuk vihet arkitër (mm).</summary>
    public const double Least = 200;
    const double Cot = 1;

    /// <summary>Distanca nga fundi i betonit te shufra e poshtme dhe ajo mes dy shtresave (mm).</summary>
    static (double Low, double Arm) Layers(WallPlan pl, WallStorey st, double h, int dia, int hoop)
    {
        double low = pl.CoverIn + hoop + dia / 2.0, top = pl.CoverTop + hoop + dia / 2.0 + pl.HorDia(st); return (low, Math.Max(40, h - low - top));
    }

    /// <summary>A kalon një palë horizontale e murit pranë kësaj kuote (deri <see cref="Beside"/>): ajo tërhiqet bashkë me shufrat e arkitrës.</summary>
    static bool MeshAt(WallPlan pl, WallStorey st, double z)
    {
        double s = Math.Max(1, pl.HStep(st)), z0 = st.Z0 + 50, k = Math.Clamp(Math.Round((z - z0) / s), 0, Math.Max(0, Math.Floor((st.Z1 - 50 - z0) / s + 1e-9))); return Math.Abs(z0 + k * s - z) < Beside + pl.HorDia(st);
    }
    const double Beside = 60;

    /// <summary>Sa shufra nxë një shtresë: mes tyre ≥ max(Ø; 25 mm) (EC2 8.2).</summary>
    static int Room(WallPlan pl, double t, int dia, int hoop) => Math.Max(2, (int)Math.Floor((t - 2 * pl.CoverIn - 2 * hoop - dia) / (dia + Math.Max(dia, 25.0)) + 1e-6) + 1);

    /// <summary>Prerja që mban betoni pa stafa (EC2 6.2.2), kN; për dritaren me hekurin e zakonshëm rreth saj.</summary>
    static double VRdC(double b, double d, double As, Urim r)
    {
        if (d <= 0) return 0; double k = Math.Min(2, 1 + Math.Sqrt(200 / d)), rho = Math.Min(0.02, As / (b * d)); return Math.Max(0.12 * k * Math.Pow(100 * rho * r.Fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(r.Fck)) * b * d / 1000;
    }

    internal static void Run(VkProject p, Walls.Result res, WallPlan pl, Urim r)
    {
        pl.Lintels.Clear(); if (!pl.Levels.Any(L => L.Doors.Concat(L.Windows).Any(o => L.St.Z1 - o.Z1 >= Least))) return;
        var forces = p.Results is { Lintels.Count: > 0 } f ? f.Memo("L" + WallStrength.GeoKey(p, pl), () => WallDemand.Lintels(p, pl)) : new();
        foreach (var L in pl.Levels)
        {
            var holes = L.Doors.Concat(L.Windows).ToList(); for (int i = 0; i < holes.Count; i++)
            {
                var o = holes[i]; var st = L.St; double h = st.Z1 - o.Z1, l = o.U1 - o.U0; if (h < Least) continue; bool door = L.Doors.Contains(o); var own = WallDetailer.Own(L.Hand, st, o);
                var acts = forces.FirstOrDefault(x => x.K == L.K && x.I == i)?.Acts.ToList(); bool known = acts is { Count: > 0 }; acts ??= new();
                if (!known) { double w = Line(p, res, pl, L, r) * r.SlsFactor + 1.35 * 25 * st.T * h / 1e6, m = w * l * l / 8e6; acts.Add(new("ngarkesat", false, w * l / 2000, 0, m, 0, m, 0, 0)); }
                var x = new LintelPlan { K = L.K, O = o, Door = door, T = st.T, H = h, L = l, Known = known, Acts = acts }; pl.Lintels.Add(x); Choose(pl, L, x, own, r);
            }
        }
        if (pl.Seismic && r.LintelShare > 0) Balance(pl, r);
    }

    /// <summary>
    /// EC8 5.4.2.4(3): kur një arkitër nuk e përballon dot prerjen e vet, deri 20% e saj u kalon arkitrave të kateve të tjera mbi të njëjtën hapje. Shuma e prerjeve në
    /// lartësi nuk ndryshon, prandaj forca normale e tërmetit te copat e murit mbetet ajo e analizës.
    /// </summary>
    static void Balance(WallPlan pl, Urim r)
    {
        foreach (var g in pl.Lintels.Where(x => x.Known && x.Beam).GroupBy(x => (Math.Round((x.O.U0 + x.O.U1) / 400), Math.Round(x.L / 100), x.Door)))
        {
            var l = g.ToList(); if (l.Count < 2 || l.All(x => x.Bends && x.Shears && !x.Crushes)) continue; var acts = l.Select(x => x.Acts).ToList(); var v = acts.Select(a => a.Max(q => q.VE)).ToList(); double top = v.Max(); if (top <= 1) continue;
            (int Bad, double Worst) Set(int step)
            {
                double cut = Math.Max((1 - Math.Min(0.2, r.LintelShare) * step / 4) * top, v.Average()); var to = v.Select(q => Math.Min(q, cut)).ToList(); double rest = v.Sum() - to.Sum();
                for (int turn = 0; turn < 20 && rest > 0.01; turn++) { var free = Enumerable.Range(0, v.Count).Where(i => to[i] < cut - 0.01).ToList(); double all = free.Sum(i => to[i]); if (all <= 0) break; double k = rest / all; foreach (int i in free) { double n = Math.Min(cut, to[i] * (1 + k)); rest -= n - to[i]; to[i] = n; } }
                for (int i = 0; i < l.Count; i++)
                {
                    var x = l[i]; double k = v[i] > 0 ? to[i] / v[i] : 1; x.Share = k; x.Acts = acts[i].Select(a => a with { VE = a.VE * k, ME = a.ME * k }).ToList(); var L = pl.Levels.First(q => q.K == x.K); Choose(pl, L, x, WallDetailer.Own(L.Hand, L.St, x.O), r);
                }
                return (l.Count(x => !x.Bends || !x.Shears || x.Crushes), Math.Round(l.Max(x => Math.Max(x.Util, x.VEd / Math.Max(1, Math.Min(x.VRds, x.VRdMax)))), 3));
            }
            // hapi më i vogël që i kalon të gjitha; kur asnjë nuk mjafton, ai me më pak arkitra që nuk kalojnë (0 = si në analizë)
            var best = (Step: 0, Bad: int.MaxValue, Worst: 0.0);
            for (int step = 0; step <= 4 && best.Bad > 0; step++) { var q = Set(step); if (q.Bad < best.Bad || q.Bad == best.Bad && q.Worst < best.Worst - 0.005) best = (step, q.Bad, q.Worst); }
            if (best.Bad > 0) Set(best.Step);
        }
    }

    /// <summary>Ngarkesa që i vjen murit nga soleta dhe pjesët mbi të në majë të katit (kN/m, G + Q pa faktorë).</summary>
    static double Line(VkProject p, Walls.Result res, WallPlan pl, WallLevel L, Urim r)
    {
        var all = res.FullLoads ??= Takedown.Of(p, r, 1); double N(WallStorey st) => st.Els.Sum(e => all.GetValueOrDefault(e.Id)); var st = L.St; var up = pl.S.Storeys.FirstOrDefault(x => Math.Abs(x.Z0 - st.Z1) < 150 && x != st);
        double area = st.Length * st.Height - st.Openings.Sum(o => (o.U1 - o.U0) * (o.Z1 - o.Z0)), n = N(st) - (up is null ? 0 : N(up)) - 25 * st.T * Math.Max(0, area) / 1e9; return Math.Max(0, n) / Math.Max(0.5, st.Length / 1000);
    }

    /// <summary>Hekuri i një shtrese (mm²) nga momenti dhe gjysma e tërheqjes.</summary>
    static double Need(LintelAct a, double arm, Urim r) => a.M * 1e6 / (r.Fyd * arm) + a.Pull * 1000 / (2 * r.Fyd);

    static void Bend(LintelPlan x, double As, double arm, Urim r)
    {
        arm = Math.Max(40, arm); var w = x.Acts.MaxBy(a => Need(a, arm, r))!; (x.MEd, x.Pull, x.MCombo, x.Util, x.MRd) = (w.M, w.Pull, w.Combo, Need(w, arm, r) / Math.Max(1, As), As * r.Fyd * arm / 1e6);
    }

    /// <param name="asw">Stafat, mm² për mm gjatësi.</param>
    /// <param name="d">Lartësia e punës (mm).</param>
    static void Shear(WallPlan pl, LintelPlan x, double asw, double d, Urim r)
    {
        double z = 0.9 * d; x.VRds = asw * z * r.Fyd * Cot / 1000; x.VRdMax = x.T * z * 0.6 * (1 - r.Fck / 250) * r.Fcd / (Cot + 1 / Cot) / 1000; x.VEd = 0; x.VFrom = "";
        foreach (var a in x.Acts)
        {
            // EC8 5.4.2.2: prerja kur të dy skajet arrijnë momentin e hekurit të vendosur; pa forca nga analiza me ngarkesat pa faktorë
            double v = a.V; string from = a.Combo; if (pl.Seismic && (a.Seismic || !x.Known)) { double c = (r.Class == Ductility.DCH ? 1.2 : 1) * 2 * Math.Max(x.MRd, x.MCap) * 1000 / x.L + Math.Abs(a.VG) * (x.Known ? 1 : 0.6); if (c > v) (v, from) = (c, a.Combo + ", nga MRd e shufrave"); }
            if (v > x.VEd) (x.VEd, x.VFrom) = (v, from);
        }
    }

    /// <summary>E njëjta arkitër me shufrat që ka vërtet muri (nga programi, me dorë ose nga Revit) në mes të hapjes.</summary>
    internal static LintelPlan Check(WallPlan pl, WallLevel L, LintelPlan plan, IEnumerable<RebarSet> bars, Urim r)
    {
        var x = plan.Copy(); x.MCap = 0; var s = pl.S; var st = L.St; double u = (x.O.U0 + x.O.U1) / 2, lo = x.O.Z1, hi = st.Z1 + 60; var rows = new List<(double Z, double As, double Past, double V)>(); var hoops = new List<(double U, double As)>();
        foreach (var b in bars.Where(b => b.Curve.Count > 1))
            for (int k = 0; k < Math.Max(1, b.Count); k++)
            {
                var off = b.Offset(k); var q = b.Curve.Select(c => { var w = c + off; var a = s.Local(w.XY); return (U: a.X, V: a.Y - st.Off, w.Z); }).ToList(); if (q.Any(c => Math.Abs(c.V) > st.T / 2 + 5)) continue; double ua = q.Min(c => c.U), ub = q.Max(c => c.U), za = q.Min(c => c.Z), zb = q.Max(c => c.Z);
                if (ub - ua < 20) { if (ua > x.O.U0 && ua < x.O.U1 && za > lo && zb < hi && zb - za > 0.6 * x.H && q.Count >= 4) hoops.Add((ua, Urim.Area(b.Dia))); continue; }
                for (int i = 1; i < q.Count; i++) if (Math.Min(q[i - 1].U, q[i].U) < u && Math.Max(q[i - 1].U, q[i].U) > u && Math.Abs(q[i].Z - q[i - 1].Z) < 0.05 * Math.Abs(q[i].U - q[i - 1].U) && q[i].Z > lo && q[i].Z < hi) rows.Add((q[i].Z, Urim.Area(b.Dia), Math.Min(x.O.U0 - ua, ub - x.O.U1), q[i].V));
            }
        if (rows.Count == 0) { (x.Util, x.MRd, x.VRds, x.Past) = (99, 0, 0, 0); return x; }
        // horizontalja e murit që mbivendoset mbi derë mbaron brenda hapjes: dy copat janë një shufër, as dy herë As, as shufër e paankoruar
        if (rows.Any(q => q.Past >= 0)) { var cut = rows.Where(q => q.Past < 0).ToList(); rows = rows.Select(q => q.Past >= 0 ? q : (q.Z, cut.Count(o => Math.Abs(o.Z - q.Z) < 45 && Math.Abs(o.V - q.V) < 45) is > 1 and var n ? q.As / n : q.As, double.MaxValue, q.V)).ToList(); }
        double z0 = rows.Min(q => q.Z), z1 = rows.Max(q => q.Z); var low = rows.Where(q => q.Z < z0 + Beside).ToList(); var top = rows.Where(q => q.Z > z1 - Beside).ToList(); Bend(x, Math.Min(low.Sum(q => q.As), top.Sum(q => q.As)), top.Sum(q => q.Z * q.As) / top.Sum(q => q.As) - low.Sum(q => q.Z * q.As) / low.Sum(q => q.As), r); x.Past = low.Concat(top).Min(q => q.Past); x.PastNeed = PastOf(x, r);
        var at = hoops.Select(q => q.U).Order().ToList(); double step = at.Count < 2 ? x.L : Math.Max(at[0] - x.O.U0, Math.Max(x.O.U1 - at[^1], at.Zip(at.Skip(1), (a, b) => b - a).Max())); Shear(pl, x, at.Count == 0 ? 0 : 2 * hoops.Min(q => q.As) / step, st.Z1 - low.Sum(q => q.Z * q.As) / low.Sum(q => q.As), r); if (at.Count > 1) x.Step = step; return x;
    }

    /// <summary>Ankorimi me kthim 90° për sforcimin e vërtetë: 0.7·lb,rqd·(As e nevojshme / As), jo më pak se 10Ø dhe 10 cm.</summary>
    static double PastOf(LintelPlan x, Urim r) => Math.Max(Math.Max(10 * x.Dia, 100), (r.LintelHooks ? 0.7 : 1) * Eurocode.LbRqd(x.Dia, r.Fck, r.Fyk) * Math.Min(1, x.Util));

    static void Choose(WallPlan pl, WallLevel L, LintelPlan x, HandOpening? own, Urim r)
    {
        var acts = x.Acts; var st = L.St; bool dch = r.Class == Ductility.DCH, quake = pl.Seismic; double t = x.T, h = x.H, l = x.L; int hoop = own?.Hoop ?? r.StirrupDia; int Base(int d) => WallDetailer.LintelCount(t, h, l, d, r);
        double Need(LintelAct a, double arm) => LintelDesign.Need(a, arm, r);
        // rreshti i dytë e ul krahun e forcave të brendshme: qendra e shufrave zhvendoset drejt mesit
        double Inner() => x.Bars > x.First ? x.RowGap * (x.Bars - x.First) / x.Bars : 0;
        void Bend(int d, int n)
        {
            (x.Dia, x.Bars, x.First) = (d, n, Math.Min(n, Room(pl, t, d, hoop))); var (low, arm) = Layers(pl, st, h, d, hoop); LintelDesign.Bend(x, n * Urim.Area(d), arm - 2 * Inner(), r);
            x.MCap = MeshAt(pl, st, st.Z1 - h + low) && MeshAt(pl, st, st.Z1 - h + low + arm) ? x.MRd * (1 + 2 * Urim.Area(pl.HorDia(st)) / (n * Urim.Area(d))) : 0;
        }
        void Shear(int d, double s) { (x.Hoop, x.Step) = (d, s); LintelDesign.Shear(pl, x, 2 * Urim.Area(d) / s, h - Layers(pl, st, h, x.Dia, d).Low - Inner(), r); }
        double Most(int d, int hp) => !quake ? 0.75 * (h - 50) : Math.Min(Math.Min(h / 4, 24 * hp), Math.Min(dch ? 175 : 225, (dch ? 6 : 8) * d)); double Round(double s) => Math.Max(50, Math.Floor(s / 25 + 1e-6) * 25);
        bool any = own is { Bars: not null } or { BarDia: not null } or { Hoop: not null } or { Step: not null };
        if (!x.Door && !any)
        {
            // dritarja: shufrat rreth saj dhe rrjeta e murit; vetëm kur nuk mjaftojnë arkitra armohet si tra
            int dt = own?.Dia ?? r.OpeningBarDia, nt = own?.N ?? WallDetailer.Trims(pl, L, x.O, dt); double low = 2 * nt * Urim.Area(dt), top = Math.Max(low, 2 * Urim.Area(pl.HorDia(st)) * Math.Max(1, Math.Floor(h / 2 / pl.HStep(st)))), d = h - 70; (x.Dia, x.Bars) = (dt, 2 * nt); x.Known &= acts.Count > 0;
            var w = acts.MaxBy(a => Need(a, 0.9 * d))!; (x.MEd, x.Pull, x.MCombo, x.Util, x.MRd) = (w.M, w.Pull, w.Combo, Need(w, 0.9 * d) / Math.Max(1, Math.Min(low, top)), Math.Min(low, top) * r.Fyd * 0.9 * d / 1e6); var v = acts.MaxBy(a => a.V)!; (x.VEd, x.VFrom, x.VRds, x.VRdMax) = (v.V, v.Combo, VRdC(t, d, low, r), t * 0.9 * d * 0.3 * (1 - r.Fck / 250) * r.Fcd / 1000);
            if (d > 0 && x.Util <= 1 && x.VEd <= x.VRds) return;
        }
        x.Beam = true; int big = Math.Max(r.LintelDia, r.WallEndDia.DefaultIfEmpty(20).Max());
        for (int turn = 0; turn < 2; turn++)
        {
            // Ø i rregullës me numrin e vet; pastaj Ø i madh, nga dy shufra deri sa nxë trashësia
            var bars = new List<(int D, int N)>(); int d0 = own?.BarDia ?? r.LintelDia; bars.Add((d0, own?.Bars ?? Base(d0)));
            if (own?.BarDia is null && own?.Bars is null) bars.AddRange(Enumerable.Range(Base(big), Math.Max(1, Math.Min(8, 2 * Room(pl, t, big, hoop)) - Base(big) + 1)).Select(n => (big, n)).Where(q => q.n * Urim.Area(big) > bars[0].N * Urim.Area(d0)));
            foreach (var (d, n) in bars) { Bend(d, n); if (x.Util <= 1) break; }
            x.StepMax = Most(x.Dia, hoop); double s0 = Math.Min(r.LintelStirrupSpacing, Round(x.StepMax)); var hoops = new[] { hoop, 10, 12 }.Where(d => d >= hoop && (own?.Hoop is null || d == hoop)).Distinct().SelectMany(d => (own?.Step is { } g ? new[] { g } : new[] { s0, 75, 50 }.Where(s => s <= s0 && (s >= 75 || s0 < 75))).Distinct().Select(s => (D: d, S: s))).ToList();
            foreach (var (d, s) in hoops) { Shear(d, s); if (x.Shears) break; }
            if (x.Hoop == hoop) break; hoop = x.Hoop;
        }
        double cov = pl.CoverIn > 0 ? pl.CoverIn : 30; x.Past = Math.Min(r.WallLap(x.Dia), Math.Min(x.O.U0 - L.Ue0, L.Ue1 - x.O.U1) - cov); x.PastNeed = PastOf(x, r);
        // EC8 5.5.3.5(2), (3): trau lidhës i shkurtër i klasës së lartë, kur betoni do plasej sipas të dyja diagonaleve
        x.Cross = null; if (dch && quake && x.Known && l / h <= 3)
        {
            double v = acts.Where(a => a.Seismic).Select(a => a.V).DefaultIfEmpty(0).Max(), fctd = 0.7 * Eurocode.Fctm(r.Fck) / 1.5, d = h - 60; if (v * 1000 <= fctd * t * d) return;
            double sin = Math.Sin(Math.Atan2(Math.Max(50, h - 2 * (pl.CoverIn + t / 4)), l)), As = v * 1000 / (2 * r.Fyd * sin); var pick = (from n in new[] { 4, 6, 8 } from dia in r.WallEndDia.Append(25).Distinct() where n * Urim.Area(dia) >= As orderby n * Urim.Area(dia) select (n, dia)).FirstOrDefault(); x.Cross = (pick.n, pick.dia, As);
        }
    }
}
