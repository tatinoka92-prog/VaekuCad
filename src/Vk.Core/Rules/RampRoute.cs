using Vk.Core.Analysis;
using Vk.Core.Checks;

namespace Vk.Core.Rules;

/// <summary>
/// Rampa në hark dhe rruga nga disa rampa (R1 → R2 → …): gjeometria sipas vijës së mesit, muret e lakuara, lidhja e rampave që vazhdojnë
/// njëra-tjetrën, mbushja poshtë, lartësia e lirë nën rampat e tjera dhe makina te kthesa.
/// </summary>
public static partial class RampDesign
{
    /// <summary>Hapësira nën pllakë deri ku rampa punon mbi mbushje (mm); më lart është e varur.</summary>
    const double MaxFill = 800;
    /// <summary>Hark: pjesa pa mur e skajit të jashtëm që e kapërcen vetë pllaka me një brez (mm, te skaji).</summary>
    const double MaxGap = 3500;

    static RampCase? ArcGeometry(VkProject p, Urim r, Element e, RampArc arc, string mark)
    {
        double lh = arc.Len(arc.Rm), zb = arc.ZLow, dz = arc.ZHigh - arc.ZLow;
        if (dz <= 40 || lh < 500) return null;
        var lv = p.Levels.OrderBy(l => Math.Abs(l.Elev - arc.ZHigh)).FirstOrDefault();
        var rc = new RampCase
        {
            Id = e.Id, Ids = new() { e.Id }, Mark = mark, Level = lv?.Name ?? Num.Level(arc.ZHigh), H = e.B > 0 ? e.B : 250, B = arc.Width, Lh = lh, Dz = dz, ZBot = zb,
            Arc = arc, Base = arc.At(0, arc.Rm), Up = arc.Up(0), Outline = Geo.Clean(e.Outline.Select(q => q.XY).ToList()),
        };
        var top = arc.Profile.Select(x => new P2(x.T * lh, x.Z - zb)).ToList();
        top[0] = new P2(0, 0); top[^1] = new P2(lh, dz);
        rc.Prof = new RampProfile(top, top.Count > 2);
        ArcWalls(p, rc);
        Ends(p, r, rc, new HashSet<string> { e.Id });
        return rc;
    }

    /// <summary>Një mur ose tra që mund të mbajë skajin e rampës: aksi në plan, trashësia dhe kuotat.</summary>
    sealed record Edge(IReadOnlyList<P2> Pts, double T, double Z0, double Z1, string Name, bool Beam);

    static IEnumerable<Edge> EdgeWalls(VkProject p) => p.Of(Cat.Wall).Where(w => (w.P2.XY - w.P1.XY).Len > 300).Select(w =>
    { double z = Math.Min(w.P1.Z, w.P2.Z); return new Edge(CurveAxis.Of(w)?.Pts ?? new[] { w.P1.XY, w.P2.XY }, w.B > 0 ? w.B : 250, z, z + w.H, w.Mark.Length > 0 ? w.Mark : w.Type, false); });
    static IEnumerable<Edge> EdgeBeamsOf(VkProject p) => p.Of(Cat.Beam).Where(b => (b.P2.XY - b.P1.XY).Len > 500 && b.B > 0).Select(b =>
        new Edge(new[] { b.P1.XY, b.P2.XY }, b.B, Math.Min(b.P1.Z, b.P2.Z) - b.H, Math.Max(b.P1.Z, b.P2.Z), "trau " + (b.Mark.Length > 0 ? b.Mark : b.Type), true));

    /// <summary>Pjesët e skajit (s0, s1) që i mban një mur ose tra: faqja e tij ndjek skajin e pllakës në kuotën e saj.</summary>
    static IEnumerable<RampWall> Held(RampCase rc, IEnumerable<Edge> edges, bool left)
    {
        const double step = 100;
        int n = (int)Math.Ceiling(rc.Lh / step); double edge = left ? rc.B / 2 : -rc.B / 2;
        foreach (var x in edges.Where(x => x.Z0 < rc.ZTop + 50 && x.Z1 > rc.ZBot - rc.H - 50))
        {
            double from = double.NaN;
            for (int i = 0; i <= n + 1; i++)
            {
                double s = Math.Min(i * step, rc.Lh), z = rc.ZBot + rc.Prof.Z(s);
                if (i <= n && x.Z0 < z + 50 && x.Z1 > z - rc.H - 50 && Along(x, rc.PlanAt(s, edge), rc.UpAt(s))) { if (double.IsNaN(from)) from = s; continue; }
                if (double.IsNaN(from)) continue;
                double to = Math.Min((i - 1) * step, rc.Lh);
                if (to - from >= 500) yield return new RampWall(from, to, edge + (left ? x.T / 2 : -x.T / 2), x.T, x.Name, left) { Beam = x.Beam ? (x.Pts[0], x.Pts[^1]) : null };
                from = double.NaN;
            }
        }
        static bool Along(Edge x, P2 q, P2 u)
        {
            for (int i = 1; i < x.Pts.Count; i++)
            {
                var d = (x.Pts[i] - x.Pts[i - 1]).Unit; double at = (q - x.Pts[i - 1]).Dot(d);
                if (at > -150 && at < (x.Pts[i] - x.Pts[i - 1]).Len + 150 && Math.Abs((q - x.Pts[i - 1]).Cross(d)) <= x.T / 2 + 150 && Math.Abs(d.Dot(u)) > 0.8) return true;
            }
            return false;
        }
    }

    /// <summary>Trarët anësorë mbajnë skajin aty ku nuk ka mur.</summary>
    static void EdgeBeams(VkProject p, RampCase rc)
    {
        var beams = EdgeBeamsOf(p).ToList();
        foreach (bool left in new[] { true, false })
            foreach (var b in Held(rc, beams, left).ToList())
                foreach (var (s0, s1) in Minus(b.S0, b.S1, rc.Walls.Where(w => w.Left == left).Select(w => (w.S0, w.S1))))
                    if (s1 - s0 >= 500) rc.Walls.Add(b with { S0 = s0, S1 = s1 });
        static IEnumerable<(double, double)> Minus(double a, double b, IEnumerable<(double A, double B)> cut)
        {
            foreach (var (x, y) in cut.OrderBy(c => c.A).ToList()) { if (y <= a || x >= b) continue; if (x > a) yield return (a, x); a = Math.Max(a, y); }
            if (b > a) yield return (a, b);
        }
    }

    /// <summary>Muret dhe trarët sipas dy skajeve të harkut, sa mbulojnë dhe pjesa më e gjatë pa mbështetje e skajit të jashtëm.</summary>
    static void ArcWalls(VkProject p, RampCase rc)
    {
        var walls = EdgeWalls(p).ToList();
        foreach (bool left in new[] { true, false })
        {
            var held = Held(rc, walls, left).OrderByDescending(w => w.S1 - w.S0).ToList();
            foreach (var w in held) if (!rc.Walls.Any(x => x.Left == left && x.S0 <= w.S0 + 1 && x.S1 >= w.S1 - 1)) rc.Walls.Add(w);      // muri tjetër në vijim të të njëjtit skaj
        }
        EdgeBeams(p, rc);
        foreach (bool left in new[] { true, false })
        {
            var cover = rc.Walls.Where(w => w.Left == left).Select(w => (A: w.S0, B: w.S1)).ToList();
            if (left) rc.WallLeft = Union(cover) / rc.Lh; else rc.WallRight = Union(cover) / rc.Lh;
            if (left != rc.InnerLeft) rc.FreeRun = Free(rc, left) * rc.Stretch(left ? rc.B / 2 : -rc.B / 2);
        }
    }

    /// <summary>Pjesa më e gjatë pa mur e një ane (mm, te vija e mesit).</summary>
    static double Free(RampCase rc, bool left)
    {
        double free = 0, at = 0;
        foreach (var (a, b) in rc.Walls.Where(w => w.Left == left).Select(w => (w.S0, w.S1)).OrderBy(c => c.S0).Append((rc.Lh, rc.Lh))) { free = Math.Max(free, a - at); at = Math.Max(at, b); }
        return free;
    }

    /// <summary>
    /// Rampat njëra pas tjetrës janë një rrugë: skajet e tyre lidhen (hekuri vazhdon, makina kalon mbi thyerjen e vërtetë), harku merr
    /// kalime vetëm te skajet e lira. Pas kësaj caktohen mbushja, skema, makina dhe lartësia e lirë.
    /// </summary>
    static void Route(VkProject p, Urim r, List<RampCase> all)
    {
        foreach (var a in all)
            foreach (var b in all)
            {
                if (a == b || a.High is not null || b.Low is not null || Math.Abs(a.ZTop - b.ZBot) > 60) continue;
                if ((a.PlanAt(a.Lh, 0) - b.PlanAt(0, 0)).Len > 400 || a.UpAt(a.Lh).Dot(b.UpAt(0)) < 0.9) continue;
                a.High = b; b.Low = a;
                a.EndHi = RampEnd.Ramp; a.THi = b.H; a.HiName = $"vazhdon rampa {b.Mark}";
                b.EndLo = RampEnd.Ramp; b.TLo = a.H; b.LoName = $"vazhdon rampa {a.Mark}";
            }
        foreach (var rc in all.Where(x => x.Arc is not null && !x.Prof.FromModel))
        {
            rc.Prof = RampProfile.Choose(r, rc.Lh, rc.Dz, rc.Low is null, rc.High is null);
            ByHand(p, rc);
        }
        static void Road(RampCase rc, RampProfile pr)
        {
            pr.Pre.Clear(); pr.Post.Clear();
            double x = 0, z = 0; int n = 0;
            for (var o = rc.Low; o is not null && n++ < 20; o = o.Low) { x -= o.Lh; z -= o.Dz; pr.Pre.InsertRange(0, o.Prof.Top.SkipLast(1).Select(q => new P2(q.X + x, q.Y + z))); }
            x = rc.Lh; z = rc.Dz; n = 0;
            for (var o = rc.High; o is not null && n++ < 20; o = o.High) { pr.Post.AddRange(o.Prof.Top.Skip(1).Select(q => new P2(q.X + x, q.Y + z))); x += o.Lh; z += o.Dz; }
        }
        // e drejta me një pjerrësi në model: kalimet vetëm ku ndryshon pjerrësia e rrugës
        foreach (var rc in all.Where(x => x.Arc is null && !x.Prof.FromModel && !x.Manual && (x.Low ?? x.High) is not null))
            rc.Prof = RampProfile.Between(r, rc.Lh, rc.Dz, rc.Low?.Prof.Last ?? 0, rc.High?.Prof.First ?? 0, pr => Road(rc, pr));
        foreach (var rc in all) Road(rc, rc.Prof);
        var ids = all.SelectMany(x => x.Ids).ToHashSet();
        var plates = p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && !ids.Contains(e.Id))
                      .Select(e => (Z: e.Outline.Max(q => q.Z), T: e.B > 0 ? e.B : r.DefaultFoundation, O: e.Outline.Select(q => q.XY).ToList(), H: e.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).ToList())).ToList();
        foreach (var rc in all)
        {
            rc.Fill = Under(rc, plates);
            bool ends = rc.EndLo != RampEnd.Free && rc.EndHi != RampEnd.Free, narrow = rc.B <= 7000;
            double outer = rc.InnerLeft ? rc.WallRight : rc.WallLeft;
            bool sides = rc.Arc is null && rc.WallLeft >= 0.5 && rc.WallRight >= 0.5 && narrow;
            if (rc.Fill is not null) rc.Scheme = RampScheme.Ground;
            else if (rc.WallLeft >= 0.8 && rc.WallRight >= 0.8 && narrow) rc.Scheme = RampScheme.Transverse;
            else if (rc.Arc is not null && (outer >= 0.8 || outer >= 0.5 && rc.FreeRun <= MaxGap) && ends && narrow) { rc.Scheme = RampScheme.Transverse; rc.Band = new RampBand(0, 0, 0, 0, 0, 0, 0, 0); }
            else if (ends && !(sides && rc.Lh > rc.B)) rc.Scheme = RampScheme.Longitudinal;
            else if (!ends && !Open(rc, plates, all)) rc.Scheme = RampScheme.Ground;
            else if (sides) rc.Scheme = RampScheme.Transverse;      // skaji pa mur kontrollohet si brez
            else { rc.Hanging = true; rc.Scheme = RampScheme.Longitudinal; }
            (rc.Belly, rc.Bumper) = rc.Prof.Drive(RampCar.Of(r));
        }
        foreach (var (rc, c) in all.Where(x => x.Scheme == RampScheme.Longitudinal && !x.Hanging).Select(x => (x, Chain(x))).ToList())
        {
            if (c.Free) rc.Hanging = true;
            if (c.L > rc.Lh + 1) rc.Chain = (c.L, c.Marks, c.Mono);
        }
        foreach (var rc in all) rc.Head = Headroom(p, r, rc, all);
    }

    /// <summary>
    /// Rampat gjatësore radhazi pa tra, mur ose soletë te bashkimi janë një pllakë e vetme: hapësira shkon deri te mbështetja e parë e vërtetë
    /// në çdo anë. Rampa fqinje që mbahet në gjithë gjatësinë e saj (mure anësore, mbushje) e mban skajin.
    /// </summary>
    static (double L, string Marks, bool Mono, bool Free) Chain(RampCase rc)
    {
        var on = new LinkedList<RampCase>(new[] { rc }); bool mono = true, free = false;
        foreach (bool up in new[] { false, true })
        {
            var c = rc; bool Held() => up ? c.HeldHi : c.HeldLo;
            while (on.Count < 20 && !Held() && (up ? c.High : c.Low) is { Scheme: RampScheme.Longitudinal } o && !(up ? o.HeldLo : o.HeldHi)) { c = o; if (up) on.AddLast(o); else on.AddFirst(o); }
            var end = up ? c.EndHi : c.EndLo; mono &= end != RampEnd.Support; free |= end == RampEnd.Free;
        }
        return (on.Sum(x => x.Lh), string.Join(" + ", on.Select(x => x.Mark)), mono, free);
    }

    /// <summary>Hapësira më e madhe nën pllakë deri te soleta/radieri poshtë, kur kudo është ≤ <see cref="MaxFill"/>.</summary>
    static double? Under(RampCase rc, List<(double Z, double T, List<P2> O, List<List<P2>> H)> plates)
    {
        double worst = 0;
        for (double s = 0; s <= rc.Lh + 1; s += Math.Max(250, rc.Lh / 20))
        {
            double top = rc.ZBot + rc.Prof.Z(s), under = top - rc.H; var q = rc.PlanAt(s, 0);
            var on = plates.Where(x => x.Z < top + 20 && x.Z > under - MaxFill - 1 && Geo.Inside(x.O, q) && !x.H.Any(h => Geo.Inside(h, q))).ToList();
            if (on.Count == 0) return null;
            var up = on.MaxBy(x => x.Z);
            if (s == 0 || up.Z - rc.ZBot < rc.FillZ) (rc.FillZ, rc.FillT) = (up.Z - rc.ZBot, up.T);
            worst = Math.Max(worst, under - up.Z);
        }
        if (rc.EndLo == RampEnd.Thick) rc.LoName = "radieri";
        return worst;
    }

    /// <summary>Poshtë së paku gjysmës së rampës ka hapësirë bosh (soletë, radier ose rampë tjetër më shumë se <see cref="MaxFill"/> nën të).</summary>
    static bool Open(RampCase rc, List<(double Z, double T, List<P2> O, List<List<P2>> H)> plates, List<RampCase> all)
    {
        int n = 0, open = 0;
        for (double s = rc.Lh * 0.05; s < rc.Lh; s += rc.Lh * 0.1)
        {
            double under = rc.ZBot + rc.Prof.Z(s) - rc.H; var q = rc.PlanAt(s, 0); n++;
            if (plates.Any(x => x.Z < under - MaxFill && Geo.Inside(x.O, q)) || all.Any(o => o != rc && Geo.Inside(o.Outline, q) && o.ZBot + o.Prof.Z(Math.Clamp(o.Of(q).S, 0, o.Lh)) < under - MaxFill)) open++;
        }
        return open * 2 >= n;
    }

    /// <summary>
    /// Lartësia e lirë nga vija e rrotave te faqja e poshtme e soletave, trarëve dhe rampave të tjera mbi rampë, vetëm aty ku e mbulojnë
    /// vërtet; rampa sipër merret me kuotën e saj në atë pikë.
    /// </summary>
    static (double Free, double S, string What)? Headroom(VkProject p, Urim r, RampCase rc, List<RampCase> all)
    {
        var chord = rc.Prof.Chord(r.RampCarBase);
        var over = new List<(double? Z, Func<P2, double> At, Func<P2, bool> In, string What)>();
        foreach (var x in p.Elements.Where(x => !rc.Ids.Contains(x.Id)))
        {
            if (x.Cat is Cat.Slab or Cat.Foundation && x.Outline.Count >= 3)
            {
                var o = x.Outline.Select(q => q.XY).ToList(); var hs = x.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).ToList();
                bool In(P2 q) => Geo.Inside(o, q) && !hs.Any(h => Geo.Inside(h, q));
                if (all.FirstOrDefault(c => c.Ids.Contains(x.Id)) is { } up)
                    over.Add((null, q => { double s = Math.Clamp(up.Of(q).S, 0, up.Lh); return up.ZBot + RampProfile.AtS(up.Bottom, s).Q.Y; }, In, "rampës " + up.Mark));
                else { double z = x.Outline.Min(q => q.Z) - (x.B > 0 ? x.B : r.DefaultSlab); over.Add((z, _ => z, In, "soletës" + (x.Mark.Length > 0 ? " " + x.Mark : ""))); }
            }
            else if (x.Cat == Cat.Beam && (x.P2.XY - x.P1.XY).Len > 100)
            { double z = Math.Min(x.P1.Z, x.P2.Z) - x.H; over.Add((z, _ => z, q => { var d = (x.P2.XY - x.P1.XY).Unit; double at = (q - x.P1.XY).Dot(d); return at > 0 && at < (x.P2.XY - x.P1.XY).Len && Math.Abs((q - x.P1.XY).Cross(d)) < x.B / 2; }, "traut " + (x.Mark.Length > 0 ? x.Mark : x.Type))); }
        }
        (double Free, double S, string What)? res = null;
        for (double t = 50; t < rc.Lh; t += 100)
        {
            double z = rc.ZBot + chord(t);
            foreach (double w in new[] { -rc.B / 2 + 150, 0, rc.B / 2 - 150 })
            {
                var q = rc.PlanAt(t, w);
                if (rc.Arc is not null && !Geo.Inside(rc.Outline, q)) continue;
                foreach (var o in over.Where(o => o.Z is not { } f || f > z + 500 && f < z + 6000))
                {
                    if (o.Z is { } f && res is { } b && f - z >= b.Free || !o.In(q)) continue;
                    double free = o.At(q) - z;
                    if (free > 500 && free < 6000 && (res is null || free < res.Value.Free)) res = (free, t, o.What);
                }
            }
        }
        return res;
    }

    /// <summary>
    /// Makina te kthesa: cepi i përparmë i jashtëm ec afër skajit të jashtëm, rrota e pasme e brendshme pret kthesën. Duhen rrezja e
    /// jashtme ≥ rrezja e kthesës së makinës, gjerësia për brezin që fshin makina, dhe pjerrësia te rrota e brendshme (aty rruga është
    /// më e shkurtër).
    /// </summary>
    static void CurveChecks(Urim r, RampCase rc)
    {
        if (rc.Arc is not { } a) return;
        double side = r.RampCarSide, lng = r.RampCarBase + r.RampCarFront;
        double Inner(double outer) => Math.Sqrt(Math.Max(0, outer * outer - lng * lng)) - r.RampCarWidth;
        string M(double mm) => Num.F(mm / 1000, "0.00") + " m";
        rc.Checks.Add(new("Makina te kthesa: rrezja e jashtme", "R-RA9", M(a.R1), $"≥ {M(r.RampCarTurn + side)}", a.R1 >= r.RampCarTurn + side - 5, "rrit rrezen e jashtme: makina nuk e merr kthesën pa manovër"));
        double ro = Math.Max(a.R1 - side, r.RampCarTurn), need = ro - Inner(ro) + 2 * side;
        rc.Checks.Add(new("Makina te kthesa: gjerësia", "R-RA9", M(rc.B), $"≥ {M(need)}", rc.B >= need - 5, "zgjero rampën te kthesa"));
        double rw = Math.Max(a.R0 + side, Inner(r.RampCarTurn)), iw = rc.IMax * a.Rm / rw * 100;
        rc.Checks.Add(new($"Pjerrësia te rrota e brendshme (R = {M(rw)})", "R-RA9", $"{Num.F(iw, "0.#")} %", $"≤ {Num.F(r.RampMaxSlope)} %", iw <= r.RampMaxSlope + 0.05, "zgjat harkun ose ul ngritjen e tij"));
        rc.Warnings.Add($"hark: R brenda {M(a.R0)}, jashtë {M(a.R1)}, këndi {Math.Abs(a.Sweep) * 180 / Math.PI:0}°; pjerrësia {Num.F(rc.IMax * 100, "0.#")} % te vija e mesit, {Num.F(rc.IMax * a.Rm / a.R0 * 100, "0.#")} % te skaji i brendshëm");
        if (a.R1 < 7000) rc.Warnings.Add($"R jashtë {M(a.R1)} < 7.00 m (rregulli italian DM 1/2/1986, 3.7.2, për rampa me një kah; 8.25 m me dy kahe)");
    }
}
