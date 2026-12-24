namespace Vk.Core.Rules;

/// <summary>
/// Hekuri i rampës në hark (docs/RAMPAT_MODELET.md §4, R-RA9): shufrat sipas harkut, secila me rrezen dhe gjatësinë e vet, dhe shufrat
/// radiale me hapin te harku i jashtëm; kur harku i brendshëm është më i shkurtër se gjysma e të jashtmit, çdo e dyta ndalet para tij.
/// </summary>
public static partial class RampDesign
{
    /// <summary>Rruga (s te vija e mesit) → rruga e vërtetë te rrezja me shtrirje k: harku ndryshon gjatësi, pjesët e drejta jashtë tij jo.</summary>
    static List<P2> Stretched(List<P2> path, double lh, double k)
    {
        var res = new List<P2>();
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0)
                foreach (double x in new[] { 0, lh }.Where(x => x > Math.Min(path[i - 1].X, path[i].X) + 1 && x < Math.Max(path[i - 1].X, path[i].X) - 1).OrderBy(x => Math.Abs(x - path[i - 1].X)))
                    res.Add(To(path[i - 1] + (path[i] - path[i - 1]) * ((x - path[i - 1].X) / (path[i].X - path[i - 1].X))));
            res.Add(To(path[i]));
        }
        return res;
        P2 To(P2 q) => new(q.X <= 0 ? q.X : q.X <= lh ? q.X * k : lh * k + q.X - lh, q.Y);
    }

    /// <summary>Shufrat sipas harkut te largësitë <paramref name="ws"/>: një pozicion për çdo copë, me gjatësitë e çdo rrezeje.</summary>
    static void ArcRuns(RampCase rc, Urim r, string name, double dia, double spacing, IEnumerable<double> ws, List<P2> path, double lap, double at)
    {
        var bars = ws.Select(w => { double k = rc.Stretch(w); return (W: w, K: k, Pc: Pieces(Stretched(path, rc.Lh, k), lap, r.MaxBarLength, at)); }).ToList();
        foreach (var g in bars.GroupBy(x => x.Pc.Count).OrderBy(g => g.Key))
            for (int i = 0; i < g.Key; i++)
            {
                var runs = g.OrderBy(x => x.K).Select(x => new ArcRun(x.W, rc.Radius(x.W), Num.Up(Len(x.Pc[i]) - 0.5, 50), Stretched(x.Pc[i], rc.Lh * x.K, 1 / x.K))).ToList();
                var mid = runs[runs.Count / 2]; double l0 = runs[0].Length, l1 = runs[^1].Length;
                var note = $"R {Num.Cm(Math.Round(runs[0].R / 10) * 10)}–{Num.Cm(Math.Round(runs[^1].R / 10) * 10)}, L var. {Num.Cm(l0)}–{Num.Cm(l1)}" + (g.Key > 1 ? $", mbivendosje {Num.Cm(lap)}" : "");
                rc.Bars.Add(new PitBar
                {
                    Name = name, Shape = "hark", Role = BarRole.Long, Dia = dia, Spacing = spacing, Count = runs.Count, Length = Math.Round(runs.Average(x => x.Length)), Path = mid.Path, Runs = runs,
                    Text = $"{Num.Cm(l0)}…{Num.Cm(l1)}", Note = note, Sketch = ArcSketch(mid.R, Math.Min(2.6, mid.Length / mid.R)),
                });
            }
    }

    /// <summary>Skica e tabelës (w, z): harku i shufrës së mesme me kordën horizontale.</summary>
    static List<P2> ArcSketch(double radius, double angle) =>
        Enumerable.Range(0, 13).Select(i => { double a = angle * (i / 12.0 - 0.5); return new P2(radius * (Math.Cos(a) - Math.Cos(angle / 2)), radius * (Math.Sin(a) + Math.Sin(angle / 2))); }).ToList();

    /// <summary>
    /// Shufrat radiale të një shtrese (z nga faqja e poshtme): hapi <paramref name="spacing"/> matet te harku i jashtëm. Aty ku skaji ka
    /// mur, shufra hyn në të; te skaji i lirë mbyllet brenda mbulesës.
    /// </summary>
    static void ArcCross(RampCase rc, bool top, string name, double dia, double spacing, double z, (double T0, double T1) range, double tL, double tR, double lbd)
    {
        var a = rc.Arc!; const double c = 30;
        double step = spacing * a.Rm / a.R1; int n = Math.Max(2, (int)Math.Floor((range.T1 - range.T0) / step + 1e-9) + 1);
        double rs = a.R1 / 2 - lbd; bool half = a.R0 / a.R1 < 0.5 && rs > a.R0 + 300;        // aty ku mbeten vetëm të gjatat, hapi i tyre është ≤ spacing
        if (half && n % 2 == 0) n--;                                                          // e para dhe e fundit të gjata
        double from = (range.T0 + range.T1 - (n - 1) * step) / 2;
        rc.InnerGap = Math.Min(rc.InnerGap ?? double.MaxValue, (half ? 2 : 1) * spacing * (a.R0 + c) / a.R1);
        var ln = Layer(rc, rc.H - z);
        // mbi mbushje pllaka nuk lidhet me muret; skaji i brendshëm me brez (ose me pak mur) mbyllet si skaj i lirë
        bool ground = rc.Scheme == RampScheme.Ground;
        bool On(bool left, double s) => !ground && !(left == rc.InnerLeft && (rc.Band is not null || (left ? rc.WallLeft : rc.WallRight) < 0.5)) && rc.Walls.Any(w => w.Left == left && s >= w.S0 - 60 && s <= w.S1 + 60);
        var all = Enumerable.Range(0, n).Select(j =>
        {
            double t = from + j * step, s = RampProfile.Along(ln, t).Q.X;
            return (T: t, Short: half && j % 2 == 1, L: On(true, s), R: On(false, s));
        }).ToList();
        foreach (var g in all.GroupBy(x => (x.Short, x.L, x.R)).OrderBy(g => g.Key.Short).ThenByDescending(g => g.Count()))
        {
            var (sh, wl, wr) = g.Key;
            bool cutL = sh && rc.InnerLeft, cutR = sh && !rc.InnerLeft;
            double x0 = cutL ? rc.B / 2 - rc.At(rs) : wl ? -Math.Max(10 * dia, tL - 55) : c, x1 = cutR ? rc.B / 2 - rc.At(rs) : rc.B - (wr ? -Math.Max(10 * dia, tR - 55) : c);
            var path = new List<P2>();
            double Leg(bool wall, double inWall) => wall ? Math.Max(Num.Up(lbd - inWall, 50), 150) : rc.H - rc.CoverTop - rc.CoverBot - dia;
            if (top && !cutL) path.Add(new P2(x0, z - Leg(wl, -x0)));
            path.Add(new P2(x0, z)); path.Add(new P2(x1, z));
            if (top && !cutR) path.Add(new P2(x1, z - Leg(wr, x1 - rc.B)));
            int k = rc.Bars.Count;
            rc.CrossBars.Add(k); rc.CrossRange[k] = range; rc.CrossAt[k] = g.Select(x => x.T).ToList(); rc.CrossKind[k] = (top, sh, wl, wr);
            bool outer = rc.InnerLeft ? wr : wl;
            rc.Bars.Add(Bar($"{name} (radiale{(sh ? ", çdo e dyta" : "")})", dia, spacing, g.Count(), path,
                            (sh ? $"nga jashtë deri te R {Num.Cm(Math.Round(rs / 10) * 10)}" : "") + (all.Select(x => rc.InnerLeft ? x.R : x.L).Distinct().Count() > 1 ? (sh ? ", " : "") + (outer ? "te muri" : "te skaji i lirë") : "")));
        }
    }

    /// <summary>
    /// Brezi i skajit të brendshëm kur mur ka vetëm jashtë: shufrat radiale mbështeten te muri dhe te ky brez, që shkon sipas harkut
    /// ndërmjet dy skajeve të rampës. Reaksioni i pykës së ngarkuar (më e gjerë jashtë) merret pa momentin e murit, në anën e sigurt.
    /// </summary>
    static RampBand BandOf(RampCase rc, Urim r)
    {
        var a = rc.Arc!; double b = Math.Min(1000, rc.B / 3), R0 = a.R0 / 1000, R1 = a.R1 / 1000, rb = R0 + b / 2000, h = rc.H;
        double load = rc.PEd * (R1 * R1 - R0 * R0) / 2, at = 2.0 / 3 * (Math.Pow(R1, 3) - Math.Pow(R0, 3)) / (R1 * R1 - R0 * R0);
        double q = load * (R1 - at) / (R1 - R0) / rb, l = rb * Math.Abs(a.Sweep) + h / 1000, m = q * l * l / 10;
        double d = h - rc.CoverBot - rc.DiaM - 8, req = m * 1e6 / (0.9 * d * r.Fyd);
        // shpërndarëset sipas harkut që bien brenda brezit punojnë bashkë me të; shufrat e brezit futen në mes të tyre
        double own = Math.Floor(b / rc.SD) * Urim.Area(rc.DiaD); int n = Math.Max(2, (int)Math.Floor(b / rc.SD));
        double dia = new double[] { 12, 14, 16, 18, 20, 22, 25 }.FirstOrDefault(x => own + n * Urim.Area(x) >= req, 25);
        return new RampBand(b, q, l * 1000, m, req, n, dia, own + n * Urim.Area(dia));
    }

    /// <summary>
    /// Pjesa pa mur e një skaji: brezi 1 m i pllakës e çon reaksionin e shufrave tërthore te muret/trarët fqinjë. Për hapësira të vogla
    /// mjaftojnë vetë shpërndarëset.
    /// </summary>
    static RampBand? EdgeStrip(RampCase rc, Urim r)
    {
        if (rc.FreeRun < 500) return null;
        double b = Math.Min(1000, rc.B / 3), q = rc.PEd * rc.B / 2000;
        if (rc.Arc is { } a)
        {
            double R0 = a.R0 / 1000, R1 = a.R1 / 1000, load = rc.PEd * (R1 * R1 - R0 * R0) / 2, at = 2.0 / 3 * (Math.Pow(R1, 3) - Math.Pow(R0, 3)) / (R1 * R1 - R0 * R0);
            q = load * (at - R0) / (R1 - R0) / R1;
        }
        double l = (rc.FreeRun + rc.H) / 1000, m = q * l * l / 8, d = rc.H - rc.CoverBot - rc.DiaM - 8, req = m * 1e6 / (0.9 * d * r.Fyd);
        return new RampBand(b, q, l * 1000, m, req, 0, rc.DiaD, Math.Floor(b / rc.SD) * Urim.Area(rc.DiaD));
    }

    /// <summary>Vendet e shufrave të brezit: në mes të shufrave sipas harkut, nga skaji i brendshëm.</summary>
    static List<double> BandPlaces(RampCase rc, int n, double spacing, List<double> ws)
    {
        var rs = ws.Select(rc.Radius).OrderBy(x => x).ToList();
        return Enumerable.Range(0, n).Select(i => rc.At(rs[0] + spacing * (i + 0.5))).ToList();
    }
}
