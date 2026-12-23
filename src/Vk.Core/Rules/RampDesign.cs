using Vk.Core.Checks;

namespace Vk.Core.Rules;

public enum RampScheme { Transverse, Longitudinal, Ground }
public enum RampEnd { Free, Slab, Thick, Support }

/// <summary>Muri anësor i rampës në koordinatat e rampës: s (gjatë pjerrësisë, nga skaji i poshtëm), w (tërthor, nga aksi).</summary>
public sealed record RampWall(double S0, double S1, double W, double T, string Name, bool Left);

/// <summary>Rampa e projektuar: gjeometria, skema, momentet, hekuri, pozicionet dhe kontrollet.</summary>
public sealed class RampCase
{
    public string Id { get; init; } = "";
    public string Mark { get; init; } = "";
    public string Level { get; init; } = "";
    public double H { get; init; }
    /// <summary>Gjerësia e lirë (ndërmjet faqeve të mureve), mm.</summary>
    public double B { get; init; }
    /// <summary>Gjatësia horizontale dhe ngritja, mm; i = Dz/Lh.</summary>
    public double Lh { get; init; }
    public double Dz { get; init; }
    public double I => Lh > 0 ? Dz / Lh : 0;
    public double CosA => 1 / Math.Sqrt(1 + I * I);
    public double SinA => I * CosA;
    public double Hv => H / CosA;
    public double Ls => Lh / CosA;
    public double ZBot { get; init; }
    public double ZTop => ZBot + Dz;
    /// <summary>Plani: pika në aksin e skajit të poshtëm, drejtimi lart pjerrësisë dhe pingul.</summary>
    public P2 Base { get; init; }
    public P2 Up { get; init; }
    public P2 Perp => Up.Perp;
    public List<P2> Outline { get; init; } = new();
    public List<RampWall> Walls { get; } = new();
    public RampScheme Scheme { get; set; }
    public RampEnd EndLo { get; set; }
    public RampEnd EndHi { get; set; }
    public double TLo { get; set; }
    public double THi { get; set; }
    public string LoName { get; set; } = "";
    public string HiName { get; set; } = "";
    /// <summary>Shtrirja e radierit poshtë rampës gjatë aksit (për prerjen), kur skaji i poshtëm është mbi radier.</summary>
    public double RaftS0 { get; set; }
    public double RaftS1 { get; set; }
    public double WallT => Walls.Count > 0 ? Walls.Average(w => w.T) : 0;

    public double CoverTop { get; set; }
    public double CoverBot { get; set; }
    public double L { get; set; }
    public double G { get; set; }
    public double Q { get; set; }
    public double PEd { get; set; }
    public double MSpan { get; set; }
    public double MSup { get; set; }
    public double VEd { get; set; }
    public double VRdc { get; set; }
    public double D { get; set; }
    public double AsReq { get; set; }
    public double AsMin { get; set; }
    public double AsTopReq { get; set; }
    public double SigmaS { get; set; }
    public double SMaxCrack { get; set; }
    /// <summary>Kryesoret poshtë (tërthore te skema tërthore, gjatësore te ajo gjatësore), sipër, shpërndarëset poshtë, dytësoret sipër.</summary>
    public double DiaM { get; set; }
    public double SM { get; set; }
    public double DiaT { get; set; }
    public double ST { get; set; }
    public double DiaD { get; set; }
    public double SD { get; set; }
    public double DiaDT { get; set; }
    public double SDT { get; set; }
    public bool Manual { get; set; }
    /// <summary>Këndi i thyerjeve (°) te skajet me soletë/radier.</summary>
    public double KneeDeg => Math.Atan(I) * 180 / Math.PI;
    public List<PitBar> Bars { get; } = new();
    /// <summary>Pozicionet që vizatohen si vija në prerjen gjatësore (koordinata s, z) dhe në prerjen tërthore (t, z).</summary>
    public HashSet<int> CrossBars { get; } = new();
    /// <summary>Shtrirja e tërthoreve gjatë pjerrësisë (t nga skaji i poshtëm, mm): nuk vihen brenda radierit/soletës së skajeve.</summary>
    public Dictionary<int, (double T0, double T1)> CrossRange { get; } = new();
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public double Weight => Bars.Sum(b => b.Weight);
    public bool Fail => Checks.Any(c => !c.Ok);
    public double AsProvM => Urim.Area(DiaM) * 1000 / SM;
    public double AsProvT => Urim.Area(DiaT) * 1000 / ST;
    public string SchemeName => Scheme switch
    {
        RampScheme.Transverse => "tërthor mbi muret anësore",
        RampScheme.Longitudinal => "gjatësor ndërmjet mbështetjeve të skajeve",
        _ => "mbi tokë",
    };
    public P2 PlanAt(double s, double w) => Base + Up * s + Perp * w;
}

/// <summary>
/// Armimi i rampave të makinave (docs/RAMPAT_MODELET.md, R-RA1…R-RA14):
/// - gjeometria nga konturi me kuota (plani i pjerrët): i, Lh, B; muret anësore paralele me pjerrësinë; skajet (radier, soletë, i lirë);
/// - skema: tërthor mbi dy mure anësore (B ≤ 7 m, rasti i bodrumeve), gjatësor ndërmjet mbështetjeve të skajeve, ose mbi tokë;
/// - ngarkesat kat. F: g = 25·h + veshja, q = 2.5 kN/m²; Mhap = pEd·l²/10, Mmb = pEd·l²/12 (monolite), VRd,c; plasaritja wk ≤ 0.3 mm
///   me hapin maksimal të tab. 7.3N; mbulesa sipër 35 + 10 mm (vijat kundër rrëshqitjes), poshtë 30;
/// - rrjeta e sipërme e plotë ≥ Ø10/20; shtrirja e shufrave në mure ≥ 10Ø (poshtë) dhe me këmbë poshtë në mur (sipër);
/// - gjunjët: radieri – shufrat futen drejt ≥ lbd; soleta – faqja konkave kryqëzohet ≥ max(lbd, 40Ø), konvekse e përkulur
///   (Δα ≤ 6°: të dyja të përkulura + kapëse); skaji i lirë: U me këmbë ≥ 2h + 2Ø12 (EC2 9.3.1.4); copat ≤ 12 m me mbivendosje.
/// </summary>
public static class RampDesign
{
    public const string Kind = "rampë";

    public static bool IsRamp(Element e) => e.Cat == Cat.Slab && Drawing.PlanSheet.KindOf(e) == Drawing.SlabKind.Ramp && e.Outline.Count >= 3
                                            && e.Outline.Max(q => q.Z) - e.Outline.Min(q => q.Z) > 100;

    public static List<RampCase> Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info);
        var res = new List<RampCase>();
        int n = 0;
        foreach (var e in p.Elements.Where(IsRamp))
        {
            n++;
            var rc = Geometry(p, r, e, e.Mark.Length > 0 ? e.Mark : $"R{n}");
            if (rc is null) continue;
            Design(p, r, rc);
            res.Add(rc);
            if (!p.Chosen.ContainsKey($"{Kind}:{rc.Id}"))
                p.Chosen[$"{Kind}:{rc.Id}"] = new Dictionary<string, string>
                {
                    ["kryesoret"] = $"Ø{rc.DiaM:0}/{Num.Cm5(rc.SM)}", ["sipër"] = $"Ø{rc.DiaT:0}/{Num.Cm5(rc.ST)}",
                    ["shpërndarëse"] = $"Ø{rc.DiaD:0}/{Num.Cm5(rc.SD)}",
                };
        }
        if (res.Count > 0)
            log?.Add($"Rampat: {res.Count} ({string.Join(", ", res.Select(x => $"{x.Mark} i={x.I * 100:0.#}% {x.SchemeName}"))}), {res.Sum(x => x.Weight):0} kg hekur.");
        return res;
    }

    // ------------------------------------------------------------------------------------------------------------
    // gjeometria
    // ------------------------------------------------------------------------------------------------------------

    static RampCase? Geometry(VkProject p, Urim r, Element e, string mark)
    {
        // plani z = a + b·x + c·y (katrorët më të vegjël)
        var pts = e.Outline;
        double mx = pts.Average(q => q.X), my = pts.Average(q => q.Y), mz = pts.Average(q => q.Z);
        double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0;
        foreach (var q in pts)
        {
            double dx = q.X - mx, dy = q.Y - my, dz = q.Z - mz;
            sxx += dx * dx; sxy += dx * dy; syy += dy * dy; sxz += dx * dz; syz += dy * dz;
        }
        double det = sxx * syy - sxy * sxy;
        if (Math.Abs(det) < 1e-6) return null;
        double b = (sxz * syy - syz * sxy) / det, c = (syz * sxx - sxz * sxy) / det;
        var grad = new P2(b, c);
        if (grad.Len < 1e-4) return null;
        var up = grad.Unit; var perp = up.Perp;
        var ol = Geo.Clean(pts.Select(q => q.XY).ToList());
        double s0 = ol.Min(q => q.Dot(up)), s1 = ol.Max(q => q.Dot(up));
        double w0 = ol.Min(q => q.Dot(perp)), w1 = ol.Max(q => q.Dot(perp));
        var bas = up * s0 + perp * ((w0 + w1) / 2);
        double zb = pts.Min(q => q.Z), zt = pts.Max(q => q.Z);
        double h = e.B > 0 ? e.B : 250;
        var lv = p.Levels.OrderBy(l => Math.Abs(l.Elev - zt)).FirstOrDefault();
        var rc = new RampCase
        {
            Id = e.Id, Mark = mark, Level = lv?.Name ?? Num.Level(zt), H = h, B = w1 - w0, Lh = s1 - s0, Dz = zt - zb, ZBot = zb,
            Base = bas, Up = up, Outline = ol,
        };
        // muret anësore: paralel me pjerrësinë, me faqen te skaji i rampës
        foreach (var w in p.Of(Cat.Wall))
        {
            var wd = (w.P2.XY - w.P1.XY);
            if (wd.Len < 100 || Math.Abs(wd.Unit.Dot(up)) < 0.95) continue;
            double wz0 = Math.Min(w.P1.Z, w.P2.Z), wz1 = wz0 + w.H;
            if (wz1 < zb + 50 || wz0 > zt - 50) continue;
            double ww = (w.P1.XY - bas).Dot(perp), t = w.B > 0 ? w.B : 250;
            bool left = Math.Abs(ww - (-rc.B / 2 - t / 2)) < t / 2 + 120, right = Math.Abs(ww - (rc.B / 2 + t / 2)) < t / 2 + 120;
            if (!left && !right) continue;
            double a0 = (w.P1.XY - bas).Dot(up), a1 = (w.P2.XY - bas).Dot(up);
            double ws0 = Math.Max(0, Math.Min(a0, a1)), ws1 = Math.Min(rc.Lh, Math.Max(a0, a1));
            if (ws1 - ws0 < 500) continue;
            rc.Walls.Add(new RampWall(ws0, ws1, ww, t, w.Mark.Length > 0 ? w.Mark : w.Type, left));
        }
        double Cover(bool left) => Union(rc.Walls.Where(x => x.Left == left).Select(x => (x.S0, x.S1)).ToList());
        bool both = Cover(true) >= 0.8 * rc.Lh && Cover(false) >= 0.8 * rc.Lh;
        // skajet
        (RampEnd K, double T, string Name) End(bool hi)
        {
            var probe = rc.PlanAt(hi ? rc.Lh + 300 : -300, 0);
            double z = hi ? zt : zb;
            foreach (var f in p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3))
            {
                double fz = f.Outline.Max(q => q.Z);
                if (Math.Abs(fz - z) < 150 && Geo.Inside(f.Outline.Select(q => q.XY).ToList(), probe))
                    return (RampEnd.Thick, f.B > 0 ? f.B : r.DefaultFoundation, "radieri");
            }
            foreach (var sl in p.Of(Cat.Slab).Where(x => x.Id != e.Id && x.Outline.Count >= 3))
            {
                double sz = sl.Outline.Average(q => q.Z);
                if (Math.Abs(sz - z) < 150 && Geo.Inside(sl.Outline.Select(q => q.XY).ToList(), probe))
                    return (sl.B > 1.5 * h ? RampEnd.Thick : RampEnd.Slab, sl.B > 0 ? sl.B : r.DefaultSlab, "soleta");
            }
            var edge0 = rc.PlanAt(hi ? rc.Lh : 0, 0);
            foreach (var x in p.Of(Cat.Beam).Concat(p.Of(Cat.Wall)))
            {
                var xd = (x.P2.XY - x.P1.XY);
                if (xd.Len < 100 || Math.Abs(xd.Unit.Dot(perp)) < 0.9) continue;
                double xz = x.Cat == Cat.Beam ? Math.Max(x.P1.Z, x.P2.Z) : Math.Min(x.P1.Z, x.P2.Z) + x.H;
                if (Math.Abs(xz - z) > 300 && !(x.Cat == Cat.Wall && Math.Min(x.P1.Z, x.P2.Z) < z && Math.Min(x.P1.Z, x.P2.Z) + x.H > z)) continue;
                if (Geo.DistToSeg(edge0, x.P1.XY, x.P2.XY) > x.B / 2 + 200) continue;
                return (RampEnd.Support, x.H > 0 && x.Cat == Cat.Beam ? x.H : h, (x.Cat == Cat.Beam ? "trau " : "muri ") + (x.Mark.Length > 0 ? x.Mark : x.Type));
            }
            return (RampEnd.Free, h, "skaj i lirë");
        }
        (rc.EndLo, rc.TLo, rc.LoName) = End(false);
        (rc.EndHi, rc.THi, rc.HiName) = End(true);
        if (rc.EndLo == RampEnd.Thick)
        {
            // shtrirja e radierit poshtë rampës gjatë aksit
            var fnd = p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3 && Math.Abs(f.Outline.Max(q => q.Z) - zb) < 150).ToList();
            bool In(double s) => fnd.Any(f => Geo.Inside(f.Outline.Select(q => q.XY).ToList(), rc.PlanAt(s, 0)));
            double a = -100; while (a > -20000 && In(a - 100)) a -= 100;
            double bb = -100; while (bb < rc.Lh && In(bb + 100)) bb += 100;
            rc.RaftS0 = a; rc.RaftS1 = Math.Max(0, bb);
        }
        rc.Scheme = both && rc.B <= 7000 ? RampScheme.Transverse
                  : rc.EndLo != RampEnd.Free && rc.EndHi != RampEnd.Free ? RampScheme.Longitudinal
                  : RampScheme.Ground;
        return rc;
    }

    static double Union(List<(double A, double B)> iv)
    {
        double sum = 0, cur0 = double.NaN, cur1 = double.NaN;
        foreach (var (a, b) in iv.OrderBy(x => x.A))
        {
            if (double.IsNaN(cur0) || a > cur1) { if (!double.IsNaN(cur0)) sum += cur1 - cur0; cur0 = a; cur1 = b; }
            else cur1 = Math.Max(cur1, b);
        }
        if (!double.IsNaN(cur0)) sum += cur1 - cur0;
        return sum;
    }

    // ------------------------------------------------------------------------------------------------------------
    // projektimi
    // ------------------------------------------------------------------------------------------------------------

    static (int D, double S) Pick(double asReq, IEnumerable<double> dias, IEnumerable<double> spacings)
    {
        var sp = spacings.OrderByDescending(x => x).ToList();
        foreach (bool dense in new[] { false, true })
            foreach (var d in dias)
                foreach (var s in sp.Where(x => dense || x >= 125 || sp.All(y => y < 125)))
                    if (Urim.Area(d) * 1000 / s >= asReq - 1e-6) return ((int)d, s);
        return ((int)dias.Last(), sp.Min());
    }

    /// <summary>Hapi maksimal sipas EC2 tab. 7.3N (σs në N/mm², wk në mm).</summary>
    public static double CrackSpacing(double sigma, double wk)
    {
        double[] sg = { 160, 200, 240, 280, 320, 360 };
        double[] w4 = { 300, 300, 250, 200, 150, 100 }, w3 = { 300, 250, 200, 150, 100, 50 }, w2 = { 200, 150, 100, 50, 0, 0 };
        var col = wk >= 0.4 ? w4 : wk >= 0.3 ? w3 : w2;
        if (sigma <= sg[0]) return col[0];
        for (int i = 1; i < sg.Length; i++)
            if (sigma <= sg[i]) return col[i - 1] + (col[i] - col[i - 1]) * (sigma - sg[i - 1]) / (sg[i] - sg[i - 1]);
        return col[^1];
    }

    static void Design(VkProject p, Urim r, RampCase rc)
    {
        double fck = r.Fck, fyk = r.Fyk, fyd = r.Fyd, fctm = Eurocode.Fctm(fck);
        var man = p.Manual.Get(Kind, rc.Id);
        rc.CoverTop = r.RampCoverTop + r.RampGroove; rc.CoverBot = r.RampCoverBottom;
        double h = rc.H;
        rc.G = 25 * h / 1000 + r.RampFinish; rc.Q = r.RampLive;
        rc.PEd = 1.35 * rc.G + 1.5 * rc.Q;
        bool tr = rc.Scheme == RampScheme.Transverse;
        switch (rc.Scheme)
        {
            case RampScheme.Transverse:
                rc.L = rc.B + Math.Min(h, rc.WallT);
                rc.MSpan = rc.PEd * Math.Pow(rc.L / 1000, 2) / 10; rc.MSup = rc.PEd * Math.Pow(rc.L / 1000, 2) / 12;
                rc.VEd = 0.6 * rc.PEd * rc.L / 1000;
                break;
            case RampScheme.Longitudinal:
                rc.L = rc.Lh + h;
                bool mono = rc.EndLo != RampEnd.Support && rc.EndHi != RampEnd.Support;
                rc.MSpan = rc.PEd * Math.Pow(rc.L / 1000, 2) / (mono ? 10 : 8);
                rc.MSup = mono ? rc.PEd * Math.Pow(rc.L / 1000, 2) / 12 : 0.25 * rc.MSpan;
                rc.VEd = (mono ? 0.6 : 0.5) * rc.PEd * rc.L / 1000;
                break;
            default:
                rc.L = 0; rc.MSpan = 0; rc.MSup = 0; rc.VEd = 0;
                break;
        }
        double sMax = Math.Min(Math.Min(2 * h, 250), r.RampMaxSpacing);
        var spac = new double[] { 200, 175, 150, 125, 100 }.Where(s => s <= sMax + 1e-6).ToList();
        var dias = new double[] { 10, 12, 14, 16, 20 }.Where(d => d >= (rc.Scheme == RampScheme.Ground ? 10 : r.RampMinDia)).ToList();
        double dGuess = h - rc.CoverBot - 7;
        rc.AsMin = Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * dGuess;
        double asReq = rc.MSpan * 1e6 / (0.9 * dGuess * fyd);
        var (dm, sm) = Pick(Math.Max(asReq, rc.AsMin), dias, spac);
        double psi = (rc.G + 0.6 * rc.Q) / Math.Max(rc.PEd, 1e-6);
        for (int it = 0; it < 10 && rc.Scheme != RampScheme.Ground; it++)
        {
            double dd = h - rc.CoverBot - dm / 2, ar = rc.MSpan * 1e6 / (0.9 * dd * fyd), ap = Urim.Area(dm) * 1000 / sm;
            double sig = fyd * psi * ar / ap;
            if (sm <= CrackSpacing(sig, r.RampWk) + 1e-6) break;
            (dm, sm) = Pick(ap * 1.15, dias, spac);
        }
        if (ManualValues.Mesh(man, "kryesoret") is { } mk) { dm = mk.D; sm = mk.S; rc.Manual = true; }
        rc.DiaM = dm; rc.SM = sm;
        rc.D = h - rc.CoverBot - dm / 2;
        rc.AsReq = rc.MSpan * 1e6 / (0.9 * rc.D * fyd);
        rc.AsMin = Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * rc.D;
        rc.SigmaS = fyd * psi * rc.AsReq / rc.AsProvM;
        rc.SMaxCrack = CrackSpacing(rc.SigmaS, r.RampWk);
        // sipër: rrjeta e plotë ≥ Ø10/20 dhe Mmb
        double dT = h - rc.CoverTop - 6;
        rc.AsTopReq = Math.Max(rc.MSup * 1e6 / (0.9 * dT * fyd), r.RampTopMesh ? Urim.Area(10) * 1000 / 200 : 0.2 * rc.AsReq);
        var (dt, st) = Pick(rc.AsTopReq, new double[] { 10, 12, 14, 16 }, spac);
        if (ManualValues.Mesh(man, "sipër") is { } mt) { dt = mt.D; st = mt.S; rc.Manual = true; }
        rc.DiaT = dt; rc.ST = st;
        // shpërndarëset poshtë ≥ max(20 %, Ø10/20); dytësoret sipër Ø10/20
        var (dd0, sd0) = Pick(Math.Max(0.2 * rc.AsProvM, Urim.Area(10) * 1000 / 200), new double[] { 10, 12 }, spac);
        if (ManualValues.Mesh(man, "shpërndarëse") is { } md) { dd0 = md.D; sd0 = md.S; rc.Manual = true; }
        rc.DiaD = dd0; rc.SD = sd0;
        rc.DiaDT = 10; rc.SDT = Math.Min(200, sMax);
        if (rc.Scheme == RampScheme.Ground) { rc.DiaT = Math.Max(rc.DiaT, 10); }
        // prerja
        double k = Math.Min(2, 1 + Math.Sqrt(200 / rc.D)), rhoL = Math.Min(0.02, rc.AsProvM / (1000 * rc.D));
        double vrd = Math.Max(0.18 / 1.5 * k * Math.Pow(100 * rhoL * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck));
        rc.VRdc = vrd * rc.D;

        Bars(rc, r);

        // kontrollet
        var ch = rc.Checks;
        double hMin = rc.Scheme == RampScheme.Ground ? 150 : Math.Max(rc.L / 30, 200);
        ch.Add(new("Trashësia h", rc.Scheme == RampScheme.Ground ? "R-RA4 (mbi tokë)" : "R-RA4: max(l/30, 20 cm)", $"{Num.Cm(h)} cm",
                   $"≥ {Num.Cm(Num.Up(hMin, 10))} cm", h >= hMin - 0.5, $"rrit h në {Num.Cm(Num.Up(hMin, 10))} cm"));
        if (rc.Scheme != RampScheme.Ground)
            ch.Add(new($"As kryesoret (MEd = {rc.MSpan:0.0} kNm/m)", "EC2 6.1", $"{rc.AsProvM:0} mm²/m", $"≥ {rc.AsReq:0} mm²/m",
                       rc.AsProvM >= rc.AsReq - 1, $"Ø{rc.DiaM:0}/{Num.Cm5(rc.SM)} nuk mjafton"));
        ch.Add(new("As,min", "EC2 9.3.1.1", $"{rc.AsProvM:0} mm²/m", $"≥ {rc.AsMin:0} mm²/m", rc.AsProvM >= rc.AsMin - 1, "dendëso hapin"));
        ch.Add(new("Hapi i kryesoreve", "EC2 9.3.1.1(3) / R-RA6", $"{rc.SM:0} mm", $"≤ {sMax:0} mm", rc.SM <= sMax + 0.5, $"hapi ≤ {sMax:0} mm"));
        double dp = Urim.Area(rc.DiaD) * 1000 / rc.SD;
        ch.Add(new("Shpërndarëset ≥ 20 % dhe ≥ Ø10/20", "EC2 9.3.1.1(2) / R-RA6", $"{dp:0} mm²/m", $"≥ {Math.Max(0.2 * rc.AsProvM, 392.7):0} mm²/m",
                   dp >= Math.Max(0.2 * rc.AsProvM, 392.7) - 1, "Ø10/20"));
        ch.Add(new($"As sipër (Mmb = {rc.MSup:0.0} kNm/m, rrjetë e plotë)", "R-RA6 / EC2 9.3.1.2", $"{rc.AsProvT:0} mm²/m", $"≥ {rc.AsTopReq:0} mm²/m",
                   rc.AsProvT >= rc.AsTopReq - 1, $"duhen {rc.AsTopReq:0} mm²/m sipër"));
        if (rc.Scheme != RampScheme.Ground)
        {
            ch.Add(new($"Plasaritja wk ≤ {r.RampWk:0.0} mm (σs = {rc.SigmaS:0} N/mm²)", "EC2 7.3.3 tab. 7.3N", $"s = {rc.SM:0} mm", $"≤ {rc.SMaxCrack:0} mm",
                       rc.SM <= rc.SMaxCrack + 0.5, "dendëso hapin ose rrit Ø"));
            ch.Add(new("Prerja VEd ≤ VRd,c", "EC2 6.2.2", $"{rc.VEd:0.0} kN/m", $"≤ {rc.VRdc:0.0} kN/m", rc.VEd <= rc.VRdc + 0.05, "rrit h"));
        }
        double slope = rc.I * 100;
        ch.Add(new("Pjerrësia i", "R-RA1 (DM 1986 / GaVO)", $"{slope:0.#} %", $"≤ {r.RampMaxSlope:0} %", slope <= r.RampMaxSlope + 0.05, "zgjat rampën"));
        if (slope > 15 && slope <= r.RampMaxSlope + 0.05) rc.Warnings.Add($"i = {slope:0.#} % > 15 %: e pranueshme vetëm për garazh privat (≤ 20 %)");
        if (slope > 10 && rc.EndHi != RampEnd.Slab)
            rc.Warnings.Add($"i = {slope:0.#} % > 10 %: duhet kalim sipër me ≤ 5 % (ose i/2) për ≥ 3 m para rrugës – mungon në model");
        if (rc.Scheme == RampScheme.Ground) rc.Warnings.Add("rampë mbi tokë: nënshtresë çakëlli 15–30 cm e ngjeshur, beton i varfër 10 cm; nyje të prera çdo min(25h, 6 m)");
    }

    // ------------------------------------------------------------------------------------------------------------
    // shufrat
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>Vija e një shtrese gjatë rampës në prerjen gjatësore: largësia pingul nga faqja e sipërme.</summary>
    internal static (P2 P, P2 U) Layer(RampCase rc, double offTop) => (new P2(0, -offTop / rc.CosA), new P2(rc.CosA, rc.SinA));

    static P2 AtZ((P2 P, P2 U) l, double z) => l.P + l.U * ((z - l.P.Y) / l.U.Y);
    static P2 AtS((P2 P, P2 U) l, double s) => l.P + l.U * ((s - l.P.X) / l.U.X);

    static double Len(List<P2> pts) { double s = 0; for (int i = 1; i < pts.Count; i++) s += (pts[i] - pts[i - 1]).Len; return s; }

    static List<P2> Sub(List<P2> pts, double a, double b)
    {
        var res = new List<P2>(); double acc = 0;
        for (int i = 1; i < pts.Count; i++)
        {
            var p0 = pts[i - 1]; var p1 = pts[i]; double l = (p1 - p0).Len;
            double t0 = Math.Max(a, acc), t1 = Math.Min(b, acc + l);
            if (t1 > t0 + 1e-6)
            {
                var q0 = p0 + (p1 - p0) * ((t0 - acc) / l); var q1 = p0 + (p1 - p0) * ((t1 - acc) / l);
                if (res.Count == 0 || (res[^1] - q0).Len > 0.5) res.Add(q0);
                res.Add(q1);
            }
            acc += l;
        }
        return res;
    }

    static string SegText(List<P2> pts) => string.Join("+", Enumerable.Range(1, pts.Count - 1).Select(i => Num.Cm((pts[i] - pts[i - 1]).Len)));

    static PitBar Bar(string name, double dia, double spacing, int count, List<P2> path, string note = "")
    {
        double len = Num.Up(Len(path), 50);
        return new PitBar
        {
            Name = name, Shape = path.Count > 2 ? "e përkulur" : "drejt", Role = BarRole.Long, Dia = dia, Spacing = spacing, Count = count, Length = len,
            Path = path, Text = SegText(path), Note = note, Sketch = Edit.DrawnBars.ProfileSketch(path, false),
        };
    }

    /// <summary>Copa ≤ 12 m me mbivendosje; <paramref name="at"/> = pika e parë e bashkimit (pjesë e gjatësisë).</summary>
    static List<List<P2>> Pieces(List<P2> path, double lap, double max, double at)
    {
        double L = Len(path);
        if (L <= max) return new() { path };
        int n = (int)Math.Ceiling((L - lap) / (max - lap - 100));
        var res = new List<List<P2>>();
        if (n == 2)
        {
            double cut = Math.Clamp(at * L, L - max + lap / 2 + 50, max - lap / 2 - 50);
            res.Add(Sub(path, 0, cut + lap / 2)); res.Add(Sub(path, cut - lap / 2, L));
            return res;
        }
        double lp = (L + (n - 1) * lap) / n;
        for (int i = 0; i < n; i++) res.Add(Sub(path, i * (lp - lap), Math.Min(L, i * (lp - lap) + lp)));
        return res;
    }

    static void Bars(RampCase rc, Urim r)
    {
        bool tr = rc.Scheme == RampScheme.Transverse;
        double h = rc.H, ct = rc.CoverTop, cb = rc.CoverBot, cEnd = 30;
        // shtresat: kryesoret jashtë
        double dLongB = tr ? rc.DiaD : rc.DiaM, sLongB = tr ? rc.SD : rc.SM;
        double dLongT = tr ? rc.DiaDT : rc.DiaT, sLongT = tr ? rc.SDT : rc.ST;
        double dTrB = tr ? rc.DiaM : rc.DiaD, sTrB = tr ? rc.SM : rc.SD;
        double dTrT = tr ? rc.DiaT : rc.DiaDT, sTrT = tr ? rc.ST : rc.SDT;
        double offTrB = tr ? cb + dTrB / 2 : cb + dLongB + dTrB / 2;          // nga faqja e poshtme
        double offLongB = tr ? cb + dTrB + dLongB / 2 : cb + dLongB / 2;
        double offTrT = tr ? ct + dTrT / 2 : ct + dLongT + dTrT / 2;          // nga faqja e sipërme
        double offLongT = tr ? ct + dTrT + dLongT / 2 : ct + dLongT / 2;
        double Lbd(double d) => Math.Max(Num.Up(Eurocode.LbRqd(d, r.Fck, r.Fyk), 50), 40 * d);
        double lapB = Num.Up(r.Lap(dLongB), 50), lapT = Num.Up(r.Lap(dLongT), 50);
        double kneeDeg = rc.KneeDeg;
        var top = Layer(rc, offLongT);
        var bot = Layer(rc, h - offLongB);

        // ---- gjatësoret: nga skaji i poshtëm te i sipërmi
        List<P2> LongPath(bool isTop)
        {
            var ln = isTop ? top : bot; double off = isTop ? offLongT : offLongB, dia = isTop ? dLongT : dLongB, lbd = Lbd(dia);
            var path = new List<P2>();
            // skaji i poshtëm (luginë: faqja e sipërme konkave)
            switch (rc.EndLo)
            {
                case RampEnd.Thick:
                {
                    var enter = AtZ(ln, 0);            // ku hyn në radier
                    path.Add(enter - ln.U * lbd);
                    break;
                }
                case RampEnd.Slab:
                {
                    double zl = isTop ? -off : -rc.TLo + off;
                    var x = AtZ(ln, zl);
                    if (isTop && kneeDeg > 6)
                    {
                        // kryqëzim: drejt përtej pikës ≥ max(lbd, 40Ø), jo nën mbulesën e poshtme
                        double ext = Math.Max(lbd, 40 * dia);
                        var e = x - ln.U * ext;
                        double zMin = -rc.TLo + cb + 10;
                        if (e.Y < zMin) e = AtZ(ln, zMin);
                        path.Add(e);
                    }
                    else { path.Add(new P2(x.X - lbd, zl)); path.Add(x); }
                    break;
                }
                default:
                    path.Add(AtS(ln, cEnd));
                    break;
            }
            // skaji i sipërm (kurriz: faqja e poshtme konkave)
            switch (rc.EndHi)
            {
                case RampEnd.Slab:
                case RampEnd.Thick:
                {
                    double zl = isTop ? rc.Dz - off : rc.Dz - rc.THi + off;
                    var x = AtZ(ln, zl);
                    if (!isTop && kneeDeg > 6)
                    {
                        double ext = Math.Max(lbd, 40 * dia);
                        var e = x + ln.U * ext;
                        double zMax = rc.Dz - ct - 10;
                        if (e.Y > zMax) e = AtZ(ln, zMax);
                        path.Add(e);
                    }
                    else { path.Add(x); path.Add(new P2(x.X + lbd, zl)); }
                    break;
                }
                default:
                    path.Add(AtS(ln, rc.Lh - cEnd));
                    break;
            }
            return path;
        }
        int nLongB = (int)Math.Floor((rc.B - 2 * cEnd - dLongB) / sLongB + 1e-9) + 1;
        int nLongT = (int)Math.Floor((rc.B - 2 * cEnd - dLongT) / sLongT + 1e-9) + 1;
        string roleB = tr ? "shpërndarëse poshtë (gjatë pjerrësisë)" : "kryesoret poshtë (gjatë pjerrësisë)";
        string roleT = tr ? "sipër gjatë pjerrësisë" : "kryesoret sipër (gjatë pjerrësisë)";
        var pb = Pieces(LongPath(false), lapB, r.MaxBarLength, 0.42);
        foreach (var pc in pb) rc.Bars.Add(Bar(roleB, dLongB, sLongB, nLongB, pc, pb.Count > 1 ? $"mbivendosje {Num.Cm(lapB)}" : ""));
        var pt = Pieces(LongPath(true), lapT, r.MaxBarLength, 0.58);
        foreach (var pc in pt) rc.Bars.Add(Bar(roleT, dLongT, sLongT, nLongT, pc, pt.Count > 1 ? $"mbivendosje {Num.Cm(lapT)}" : ""));

        // ---- tërthoret: prerja tërthore (t nga faqja e majtë e murit, z nga faqja e poshtme e pllakës)
        // shtrirja gjatë pjerrësisë: nga ku shtresa del mbi radierin/soletën e poshtme deri te skaji i sipërm
        (double T0, double T1) Range(double offTop)
        {
            double t0 = cEnd, t1 = rc.Ls - cEnd;
            if (rc.EndLo is RampEnd.Thick or RampEnd.Slab)
                t0 = Math.Max(t0, Num.Up((Math.Max(0, (offTop / rc.CosA + 40) / rc.I)) / rc.CosA, 10));
            return (t0, t1);
        }
        int nTrR((double T0, double T1) rg, double s) => (int)Math.Floor((rg.T1 - rg.T0) / s + 1e-9) + 1;
        var rB = Range(h - offTrB); var rT = Range(offTrT);
        bool wl = rc.Walls.Any(w => w.Left), wr = rc.Walls.Any(w => !w.Left);
        double tL = wl ? rc.Walls.Where(w => w.Left).Max(w => w.T) : 0, tR = wr ? rc.Walls.Where(w => !w.Left).Max(w => w.T) : 0;
        double eL = wl ? Math.Max(10 * dTrB, tL - 30 - 25) : -cEnd, eR = wr ? Math.Max(10 * dTrB, tR - 30 - 25) : -cEnd;
        var trB = new List<P2> { new(-eL, offTrB), new(rc.B + eR, offTrB) };
        rc.CrossBars.Add(rc.Bars.Count); rc.CrossRange[rc.Bars.Count] = rB;
        rc.Bars.Add(Bar(tr ? "kryesoret poshtë (tërthore)" : "shpërndarëse poshtë (tërthore)", dTrB, sTrB, nTrR(rB, sTrB), trB));
        double lbdT = Lbd(dTrT);
        double eLt = wl ? Math.Max(10 * dTrT, tL - 30 - 25) : -cEnd, eRt = wr ? Math.Max(10 * dTrT, tR - 30 - 25) : -cEnd;
        double legL = wl ? Math.Max(Num.Up(lbdT - eLt, 50), 150) : h - ct - cb - dTrT;
        double legR = wr ? Math.Max(Num.Up(lbdT - eRt, 50), 150) : h - ct - cb - dTrT;
        double zt = h - offTrT;
        var trT = new List<P2> { new(-eLt, zt - legL), new(-eLt, zt), new(rc.B + eRt, zt), new(rc.B + eRt, zt - legR) };
        rc.CrossBars.Add(rc.Bars.Count); rc.CrossRange[rc.Bars.Count] = rT;
        rc.Bars.Add(Bar(tr ? "kryesoret sipër (tërthore, me këmbë në mur)" : "sipër tërthore", dTrT, sTrT, nTrR(rT, sTrT), trT));

        // ---- skajet e lira: U me këmbë ≥ 2h dhe 2Ø12 gjatë skajit (EC2 9.3.1.4)
        foreach (bool hi in new[] { false, true })
        {
            if ((hi ? rc.EndHi : rc.EndLo) != RampEnd.Free) continue;
            // U pingul me pllakën, rreth gjatësoreve, me këmbët gjatë pjerrësisë
            double leg = Num.Up(Math.Max(2 * h, 400), 50), dU = 10;
            double aOff = ct + dLongT + dU / 2 + 1, bOff = h - cb - dLongB - dU / 2 - 1, depth = bOff - aOff;
            double s = hi ? rc.Lh - cEnd - depth * rc.SinA : cEnd;
            var nU = new P2(-rc.SinA, rc.CosA);
            var a = AtS(Layer(rc, aOff), s); var b = a - nU * depth;
            var u = new P2(rc.CosA, rc.SinA) * (hi ? -1 : 1);
            var path = new List<P2> { a + u * leg, a, b, b + u * leg };
            rc.Bars.Add(Bar($"U skaji i lirë {(hi ? "sipër" : "poshtë")}", dU, sLongB, nLongB, path, "EC2 9.3.1.4"));
            var edge = new List<P2> { new(-eL, 0), new(rc.B + eR, 0) };
            rc.CrossBars.Add(rc.Bars.Count);
            rc.Bars.Add(Bar($"2Ø12 skaji i lirë {(hi ? "sipër" : "poshtë")}", 12, 0, 2, edge, "brenda U"));
        }
        // gjunjët me Δα ≤ 6°: kapëse U Ø8/20 rreth thyerjes
        foreach (bool hi in new[] { false, true })
        {
            var end = hi ? rc.EndHi : rc.EndLo;
            if (end != RampEnd.Slab || kneeDeg > 6) continue;
            var path = new List<P2> { new(0, 0), new(0, h - ct - cb), new(150, h - ct - cb), new(150, 0) };
            rc.Bars.Add(Bar($"kapëse U te gjuri {(hi ? "sipër" : "poshtë")}", 8, 200, 2 * nLongB, path, "Δα ≤ 6°"));
        }
        int nr = 1;
        foreach (var b in rc.Bars) b.Nr = nr++;
    }
}
