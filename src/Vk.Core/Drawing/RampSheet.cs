using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e rampave K-RA (docs/RAMPAT_MODELET.md §10, me ngjyrat VAEKU):
/// - prerja gjatësore a-a 1:50 sipas aksit: betoni (radieri/soleta te skajet), gjatësoret me gjunjët dhe bashkimet, tërthoret si
///   pika, gjatësoret e shpalosura jashtë prerjes me brinjët dhe "(n) nØd/s L=", kuotat, pjerrësia; plani 1:100 nën të;
/// - profili 1:100: pjerrësitë, kuotat dhe largësitë e kalimeve, makina në dy vendet më të ngushta (kurrizi, lugina), lartësia e lirë;
/// - prerja tërthore b-b 1:20 me muret anësore, tërthoret me këmbët në mur dhe gjatësoret si pika;
/// - detajet 1:20 të skajeve (gjuri te radieri/soleta, skaji i lirë me U dhe 2Ø12);
/// - tabela e të dhënave, TABELA E HEKURIT, përmbledhja; shënimet në shiritin e titullit.
/// </summary>
public static partial class RampSheet
{
    const double Gap = PileSheet.Gap;
    /// <summary>Sa shihet radieri para fillimit të rampës në prerjen gjatësore (mm).</summary>
    const double RaftStub = -700;

    public static List<Sheet> All(VkProject p, Urim r, List<RampCase> cases, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var res = cases.SelectMany(rc => PileSheet.Pack(new List<RampCase> { rc }, (part, pk) => Content(p, r, part[0], pk), next, x => (opt ?? SheetOptions.Auto).For("K-RA", x.Mark))).Select(x => x.Sheet).ToList();
        foreach (var sh in res)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    static PileSheet.Content Content(VkProject p, Urim r, RampCase rc, SheetPick pk)
    {
        int sl = pk.View ?? 50, sp = pk.Detail ?? 100, sx = pk.Section ?? 20; bool arc = rc.Arc is not null;
        Drawing lg = Long(rc, r, sl, null), prof = Profile(rc, r, sp), plan = arc ? ArcPlan(rc, sp) : Plan(rc, sp), cross = Cross(rc, r, sx), d1 = Detail(rc, r, false, sx), d2 = Detail(rc, r, true, sx);
        var sch = PileSheet.Schedule(rc.Bars.Select(b => (b, 1)));
        string tt = $"TABELA E HEKURIT – RAMPA {rc.Mark}";
        var bars = new List<Drawing>();
        if (sch.Rows.Count > 12) { int half = (sch.Rows.Count + 1) / 2; bars.Add(Blocks.BarTable(sch, tt, "rampë", 0, half)); bars.Add(Blocks.BarTable(sch, tt + " (vazhdim)", "rampë", half)); }
        else bars.Add(Blocks.BarTable(sch, tt, "rampë"));
        Drawing data = DataTable(rc), sum = Blocks.SummaryTable(sch);
        if (arc) return ArcContent();
        var items = new List<Drawing>
        {
            PileSheet.Stack(Gap, lg, PileSheet.Beside(Gap * 1.5, prof, plan)),
            PileSheet.Beside(Gap * 1.5, cross, d1, d2),
            PileSheet.Beside(Gap * 1.5, new[] { PileSheet.Stack(Gap, data, sum) }.Concat(bars).ToArray()),
        };
        // në fletë më të vogël: tabela e hekurit krah prerjes gjatësore, të dhënat dhe përmbledhja në fund
        var alt = new List<List<Drawing>>
        {
            new() { PileSheet.Beside(Gap, new[] { lg }.Concat(bars).ToArray()), PileSheet.Beside(Gap, prof, plan), PileSheet.Beside(Gap, cross, d1, d2), PileSheet.Beside(Gap, data, sum) },
            new() { PileSheet.Beside(Gap, new[] { lg, PileSheet.Stack(Gap, sum, data) }), PileSheet.Beside(Gap, prof, plan), PileSheet.Beside(Gap, new[] { cross, d1, d2 }.Concat(bars).ToArray()) },
        };
        return Done(items, alt);

        PileSheet.Content Done(List<Drawing> rows, List<List<Drawing>> other) =>
            new(rows, Notes(p, r, rc), $"RAMPA {rc.Mark} – ARMIMI", $"1:{sl}, 1:{sp}, 1:{sx}", rc.Warnings.ToList()) { Key = rc.Mark, Owners = { rc.Mark }, Alt = other };

        // harku: planet e armimit poshtë dhe sipër, tabela e rrezeve; prerja e shtrirë sipas vijës së mesit
        PileSheet.Content ArcContent()
        {
            Drawing b0 = ArcBars(rc, false, sl), b1 = ArcBars(rc, true, sl); var rad = RadiusTable(rc);
            var tables = bars.Concat(rad is null ? Array.Empty<Drawing>() : new[] { rad }).ToArray();
            return Done(new() { PileSheet.Beside(Gap * 1.5, plan, b0, b1), PileSheet.Beside(Gap * 1.5, lg, prof), PileSheet.Beside(Gap * 1.5, cross, d1, d2), PileSheet.Beside(Gap * 1.5, new[] { PileSheet.Stack(Gap, data, sum) }.Concat(tables).ToArray()) },
                        new()
                        {
                            new() { PileSheet.Beside(Gap, plan, b0, b1), PileSheet.Beside(Gap, lg, prof, cross), PileSheet.Beside(Gap, d1, d2, PileSheet.Stack(Gap, sum, data)), PileSheet.Beside(Gap, tables) },
                            new() { PileSheet.Beside(Gap, new[] { plan, b0, b1 }), PileSheet.Beside(Gap, new[] { PileSheet.Stack(Gap, lg, PileSheet.Beside(Gap, d1, d2)), PileSheet.Stack(Gap, prof, cross) }.Concat(tables).ToArray()), PileSheet.Beside(Gap, data, sum) },
                            // harku i madh: dy planet e armimit në rreshtin e vet
                            new() { PileSheet.Beside(Gap, b0, b1), PileSheet.Beside(Gap, plan, PileSheet.Stack(Gap, lg, PileSheet.Beside(Gap, prof, cross))), PileSheet.Beside(Gap, new[] { PileSheet.Stack(Gap, d1, d2), PileSheet.Stack(Gap, data, sum) }.Concat(tables).ToArray()) },
                            new() { PileSheet.Beside(Gap, b0, b1), PileSheet.Beside(Gap, plan, PileSheet.Stack(Gap, prof, PileSheet.Beside(Gap, cross, d1, d2))), lg, PileSheet.Beside(Gap, new[] { PileSheet.Stack(Gap, data, sum) }.Concat(tables).ToArray()) },
                        });
        }
    }

    // ==================================================================================================================
    // gjeometria e prerjes gjatësore (s, z): s horizontale nga skaji i poshtëm, z nga kuota e poshtme
    // ==================================================================================================================

    sealed class LongGeo
    {
        public List<P2> Concrete = new();
        /// <summary>Vetëm pllaka, pa radierin në të cilin hyn, dhe deri ku shkon ai (s).</summary>
        public List<P2> Slab = new(); public double Meet;
        public List<(PitBar B, List<P2> P)> Lines = new();
        public List<(P2 C, double D, PitBar B)> Dots = new();
        public List<List<P2>> Coming = new();
        /// <summary>Rampa mbi radier: radieri poshtë dhe mbushja ndërmjet tyre.</summary>
        public List<P2> Raft = new(), Fill = new();
        public double SMin, SMax;
    }

    static LongGeo Geo2(RampCase rc)
    {
        var g = new LongGeo();
        double Lh = rc.Lh, Dz = rc.Dz, stub = 1200;
        bool filled = rc.Fill is not null && rc.EndLo is RampEnd.Thick or RampEnd.Free;      // pllaka ulet mbi radierin, nuk hyn në të
        var poly = g.Concrete; var under = rc.Bottom;
        double sR0 = Math.Max(rc.RaftS0, RaftStub), sR1 = rc.RaftS1;
        switch (rc.EndLo)
        {
            case RampEnd.Thick when !filled: poly.Add(new P2(sR0, 0)); break;
            case RampEnd.Slab: poly.Add(new P2(-stub, 0)); break;
            case RampEnd.Ramp: poly.Add(new P2(-stub, rc.Prof.Z(-stub))); break;
        }
        poly.AddRange(rc.Prof.Top);
        double hiX = Lh;           // deri ku shkon faqja e poshtme e rampës (më tej soleta sipër)
        if (rc.EndHi is RampEnd.Slab or RampEnd.Thick)
        {
            poly.Add(new P2(Lh + stub, Dz)); poly.Add(new P2(Lh + stub, Dz - rc.THi));
            double sm = RampProfile.AtZ(under, Dz - rc.THi).Q.X;
            if (sm >= Lh) poly.Add(new P2(Math.Min(sm, Lh + stub), Dz - rc.THi));
            else { poly.Add(new P2(Lh, Dz - rc.THi)); poly.Add(under[^1]); }
        }
        else
        {
            if (rc.EndHi == RampEnd.Ramp)
            {
                double z = rc.Prof.Z(Lh + stub);
                poly.Add(new P2(Lh + stub, z)); poly.Add(new P2(Lh + stub, z - rc.THi * Math.Sqrt(1 + rc.Prof.After * rc.Prof.After)));
            }
            poly.Add(under[^1]);
        }
        double loX = 0;
        var lo = new List<P2>();
        if (filled)
        {
            // faqja e poshtme deri aty ku takon radierin, pastaj mbi të deri te fillimi
            double zr = rc.FillZ, sm = zr > under[0].Y ? Math.Clamp(RampProfile.AtZ(under, zr).Q.X, 0, Lh) : 0;
            if (sm > 1) lo.Add(new P2(sm, zr)); else lo.Add(under[0]);
            if (zr < -1) lo.Add(new P2(0, Math.Max(zr, under[0].Y)));
            loX = sm; double t = Math.Min(rc.FillT, 500), end = Lh + (rc.EndHi == RampEnd.Free ? 300 : stub);
            g.Raft = new() { new P2(-stub, zr), new P2(end, zr), new P2(end, zr - t), new P2(-stub, zr - t) };
            g.Fill = new() { new P2(sm, zr) }; g.Fill.AddRange(under.Where(q => q.X > sm + 1)); g.Fill.Add(new P2(Lh, zr));
        }
        else switch (rc.EndLo)
        {
            case RampEnd.Thick:
            {
                double sm = RampProfile.AtZ(under, 0).Q.X;
                if (sR1 >= sm) { lo.Add(new P2(sm, 0)); lo.Add(new P2(sR1, 0)); loX = sm; }
                else { lo.Add(RampProfile.AtS(under, sR1).Q); loX = sR1; }
                lo.Add(new P2(sR1, -rc.TLo)); lo.Add(new P2(sR0, -rc.TLo));
                break;
            }
            case RampEnd.Slab:
            {
                double sm = RampProfile.AtZ(under, -rc.TLo).Q.X;
                if (sm >= 0) { lo.Add(new P2(sm, -rc.TLo)); loX = sm; }
                else { lo.Add(under[0]); lo.Add(new P2(0, -rc.TLo)); }
                lo.Add(new P2(-stub, -rc.TLo));
                break;
            }
            case RampEnd.Ramp:
                lo.Add(under[0]); lo.Add(new P2(-stub, rc.Prof.Z(-stub) - rc.TLo * Math.Sqrt(1 + rc.Prof.Before * rc.Prof.Before)));
                break;
            default: lo.Add(under[0]); break;
        }
        for (int j = under.Count - 2; j >= 1; j--) if (under[j].X > loX + 1 && under[j].X < hiX) poly.Add(under[j]);
        g.Slab = poly.Where((q, i) => i > 0 || rc.EndLo != RampEnd.Thick || filled).Append(under[0]).ToList(); g.Meet = loX;
        poly.AddRange(lo);
        g.SMin = poly.Concat(g.Raft).Min(q => q.X); g.SMax = poly.Concat(g.Raft).Max(q => q.X);
        // shufrat: gjatësoret (vija), tërthoret (pika te shtresat e tyre)
        for (int k = 0; k < rc.Bars.Count; k++)
        {
            var b = rc.Bars[k];
            if (rc.ClipAt.TryGetValue(k, out double at))
            {
                // kapëset te thyerja: dy U pingul me pllakën, nga të dyja anët e saj
                foreach (double s0 in new[] { at - 220, at + 70 })
                {
                    var (_, u) = RampProfile.Along(rc.Prof.Top, RampProfile.AtS(rc.Prof.Top, s0 + 75).T);
                    var o0 = RampProfile.AtS(under, s0).Q;
                    g.Lines.Add((b, b.Path.Select(q => o0 + u * q.X + u.Perp * q.Y).ToList()));
                }
                continue;
            }
            if (!rc.CrossBars.Contains(k)) { g.Lines.Add((b, b.Runs is { } rs ? rs[rs.Count / 2].Path : b.Path)); continue; }
            if (b.Name.StartsWith("2Ø12"))
            {
                // dy shufra te qoshet e U-së
                var u = rc.Bars.FirstOrDefault(x => x.Name.StartsWith("U skaji") && x.Name.EndsWith(b.Name[^6..].Trim()) && x.Name.Contains(b.Name.Split(' ')[^1]));
                if (u is not null && u.Path.Count >= 4)
                {
                    var dir = (u.Path[0] - u.Path[1]).Unit;
                    g.Dots.Add((u.Path[1] + dir * 18, b.Dia, b)); g.Dots.Add((u.Path[2] + dir * 18, b.Dia, b));
                }
                continue;
            }
            var ln = RampDesign.Layer(rc, rc.H - b.Path.Max(q => q.Y));        // nga faqja e poshtme e pllakës
            foreach (double t in rc.CrossPlaces(k, RampProfile.Length(ln))) g.Dots.Add((RampProfile.Along(ln, t).Q, b.Dia, b));
        }
        // shufrat e rampës së poshtme që hyjnë në këtë (mbivendosja e bashkimit)
        if (rc.Low is { } low)
            foreach (var b in low.Bars.Where((b, i) => !low.CrossBars.Contains(i) && !low.ClipAt.ContainsKey(i)))
            {
                var path = b.Runs is { } rs ? rs[rs.Count / 2].Path : b.Path;
                if (path.Max(q => q.X) > low.Lh + 100) g.Coming.Add(path.Select(q => q - new P2(low.Lh, low.Dz)).ToList());
            }
        return g;
    }

    /// <summary>Sutherland–Hodgman: poligoni i prerë ndërmjet x = a dhe x = b.</summary>
    static List<P2> ClipX(List<P2> poly, double a, double b)
    {
        List<P2> Side(List<P2> pts, double x, bool keepGreater)
        {
            var res = new List<P2>();
            bool In(P2 q) => keepGreater ? q.X >= x : q.X <= x;
            for (int i = 0; i < pts.Count; i++)
            {
                var p0 = pts[i]; var p1 = pts[(i + 1) % pts.Count];
                bool i0 = In(p0), i1 = In(p1);
                if (i0) res.Add(p0);
                if (i0 != i1) res.Add(p0 + (p1 - p0) * ((x - p0.X) / (p1.X - p0.X)));
            }
            return res;
        }
        return Side(Side(poly, a, true), b, false);
    }

    static List<List<P2>> ClipLine(List<P2> pts, double a, double b)
    {
        var res = new List<List<P2>>(); List<P2>? cur = null;
        for (int i = 1; i < pts.Count; i++)
        {
            var p0 = pts[i - 1]; var p1 = pts[i];
            double x0 = Math.Min(p0.X, p1.X), x1 = Math.Max(p0.X, p1.X);
            if (x1 < a || x0 > b) { cur = null; continue; }
            P2 Cl(P2 q, P2 o)
            {
                if (q.X < a) return q + (o - q) * ((a - q.X) / (o.X - q.X));
                if (q.X > b) return q + (o - q) * ((b - q.X) / (o.X - q.X));
                return q;
            }
            var q0 = Math.Abs(p1.X - p0.X) < 1e-9 ? p0 : Cl(p0, p1); var q1 = Math.Abs(p1.X - p0.X) < 1e-9 ? p1 : Cl(p1, p0);
            if (cur is null || (cur[^1] - q0).Len > 0.5) { cur = new List<P2> { q0 }; res.Add(cur); }
            cur.Add(q1);
        }
        return res;
    }

    // ==================================================================================================================
    // prerja gjatësore (e plotë ose detaj në dritare)
    // ==================================================================================================================

    static Drawing Long(RampCase rc, Urim r, int scale, (double A, double B)? win)
    {
        var g = Geo2(rc);
        double k = 1.0 / scale, a = win?.A ?? g.SMin, b = win?.B ?? g.SMax;
        var d = new Drawing("prerja a-a") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}", Parts = BarFields.Mark(RampDesign.Kind, rc.Bars) };
        P2 M(P2 q) => new((q.X - a) * k, q.Y * k);
        // detaji i majës: radieri metra më poshtë nuk i përket (do e bënte fletën dy herë më të madhe)
        bool far = win is not null && g.Raft.Count == 0 && rc.EndLo == RampEnd.Thick && a > g.Meet && RampProfile.AtS(rc.Bottom, Math.Clamp(a, 0, rc.Lh)).Q.Y > 400;
        var cp = ClipX(far ? g.Slab : g.Concrete, a, b).Select(M).ToList();
        cp = Geo.Clean(cp, 0.01);
        if (g.Raft.Count > 0)
        {
            var rp = ClipX(g.Raft, a, b).Select(M).ToList(); var fp = ClipX(g.Fill, a, b).Select(M).ToList(); double zr = rc.FillZ, t = g.Raft[0].Y - g.Raft[^1].Y;
            Box? name = null;
            if (fp.Count >= 3 && rc.Fill > 150)
            {
                double sx = win is null ? rc.Lh * 0.9 : b - 450, zu = RampProfile.AtS(rc.Bottom, Math.Clamp(sx, 0, rc.Lh)).Q.Y; if (win is not null && sx > rc.Lh) (sx, zu) = ((a + rc.Lh) / 2, rc.Bottom[^1].Y);
                if ((zu - zr) * k > 3) { var bx = Box.Empty; d.T(M(new P2(sx, (zu + zr) / 2)), 1.6, "mbushje", Layers.Text, HA.Center, VA.Middle).Extend(ref bx); name = bx.Inflate(0.6); }
            }
            if (fp.Count >= 3)
            {
                // zhavorri: kokrra në rrjetë të zhvendosur, brenda konturit
                d.Add(new PLine(fp, true, Layers.Thin)); var fb = Geo.BoundsOf(fp); int row = 0;
                for (double y = fb.MinY + 0.9; y < fb.MaxY; y += 1.7, row++)
                    for (double x = fb.MinX + 1 + (row % 2) * 1.3; x < fb.MaxX; x += 2.6)
                    {
                        var c = new P2(x, y); double q = 0.32 + 0.12 * ((row * 7 + (int)(x * 3)) % 3);
                        if (Geo.Inside(fp, c) && fp.Select((v, i) => Geo.DistToSeg(c, v, fp[(i + 1) % fp.Count])).Min() > q + 0.15 && !(name is { } nb && nb.Overlaps(new Box(x - q, y - q, x + q, y + q), 0))) d.Add(new Circle(c, q, Layers.Gravel));
                    }
            }
            d.Add(new Hatch(rp, Layers.ConcreteFill)); d.L(M(new P2(a, zr)), M(new P2(b, zr)), Layers.Concrete);
            foreach (double x in new[] { a, b }) PileSheet.Zig(d, M(new P2(x, zr - t)) - new P2(0, 1), M(new P2(x, zr)) + new P2(0, 1));
            PileSheet.Zig(d, M(new P2(a, zr - t)), M(new P2(b, zr - t)));
            d.T(M(new P2(win is null ? rc.Lh * 0.4 : (a + b) / 2, zr - t * 0.62)), 1.6, $"radieri {Num.Level(rc.ZBot + zr)}, t = {Num.Cm(rc.FillT)} (K-TH)", Layers.Text, HA.Center, VA.Middle);
        }
        d.Add(new Hatch(cp, Layers.ConcreteFill));
        d.Add(new PLine(cp, true, Layers.Concrete));
        // prerjet e cungjeve
        var ext = Geo.BoundsOf(cp);
        foreach (double x in new[] { a, b })
        {
            var ys = cp.Where(q => Math.Abs(q.X - (x - a) * k) < 0.01).Select(q => q.Y).ToList();
            if (ys.Count >= 2 && !(x == a && g.Raft.Count > 0) && (win is not null || x == g.SMin && rc.EndLo is RampEnd.Thick or RampEnd.Slab or RampEnd.Ramp || x == g.SMax && rc.EndHi is RampEnd.Slab or RampEnd.Thick or RampEnd.Ramp))
                PileSheet.Zig(d, new P2((x - a) * k, ys.Min() - 1.2), new P2((x - a) * k, ys.Max() + 1.2));
        }
        if (rc.EndLo == RampEnd.Thick && g.Raft.Count == 0 && rc.RaftS1 < rc.Lh && rc.RaftS1 <= b && rc.RaftS1 >= a)
            d.T(M(new P2((Math.Min(RampProfile.AtZ(rc.Bottom, 0).Q.X, rc.RaftS1) + Math.Max(rc.RaftS0, RaftStub)) / 2, -rc.TLo / 2)), 1.6, "radieri", Layers.Text, HA.Center, VA.Middle);
        // hekurat
        foreach (var (bar, path) in g.Lines)
            foreach (var piece in ClipLine(path, a, b)) d.Of(bar.Part, () => d.Add(new PLine(piece.Select(M).ToList(), false, Layers.Bar)));
        foreach (var path in g.Coming) foreach (var piece in ClipLine(path, a, b)) d.Add(new PLine(piece.Select(M).ToList(), false, Layers.Bar));
        double R(double dia) => Math.Max(0.3, dia / 2 * k);
        foreach (var (c, dia, bar) in g.Dots.Where(x => x.C.X >= a && x.C.X <= b)) d.Of(bar.Part, () => d.Add(new Circle(M(c), R(dia), Layers.Bar, true)));
        P2 Dir(double sx) => RampProfile.Along(rc.Prof.Top, RampProfile.AtS(rc.Prof.Top, Math.Clamp(sx, 0, rc.Lh)).T).U;   // pjerrësia te s
        if (win is null)
        {
            // kuota e poshtme djathtas vetëm kur shkrimi rri mbi faqen e rampës dhe nuk arrin te kuota e sipërme; përndryshe majtas
            var loAt = rc.EndLo == RampEnd.Ramp ? new P2(0, 0) : new P2(rc.EndLo == RampEnd.Free ? 300 : -600, 0); string loText = rc.Low is { } lw ? $"{lw.Mark} → {Num.Level(rc.ZBot)}" : $"{Num.Level(rc.ZBot)}  {rc.LoName}";
            double loEnd = loAt.X + (2.2 + TextMetrics.Width(loText, 2.2)) / k; bool loLeft = rc.EndLo == RampEnd.Ramp || rc.Prof.Z(Math.Clamp(loEnd, 0, rc.Lh)) * k > 2.6 || loEnd > rc.Lh - 400 && rc.Dz * k < 6;
            d.LevelMark(M(loAt), loText, "", loLeft);
            d.LevelMark(M(new P2(rc.EndHi == RampEnd.Ramp ? rc.Lh : rc.Lh - 300, rc.Dz)), rc.High is { } hw ? $"{Num.Level(rc.ZTop)} → {hw.Mark}" : $"{Num.Level(rc.ZTop)}  {rc.HiName}", "", false);
            // etiketat e tërthoreve (pika): poshtë në hapësirën nën pllakë, sipër mbi pllakë (skajet e lira – te detaji 2)
            // mbi radier: etiketat e shtresës së poshtme dalin nën radier
            void UnderRaft(P2 at, int nr, string s) => FreeText(d, new[] { 0.0, 5, 9.5 }, (t, dn) => { var lt = new P2(M(at).X + 2, M(g.Raft[^1]).Y - 5 - dn); t.L(M(at), lt, Layers.Thin); PileSheet.Tag(t, lt, nr, s, true, 1.8); });
            string cr = rc.Arc is null ? "tërthore" : "radiale (hapi te R jashtë)";
            foreach (var grp in g.Dots.Where(x => !x.B.Name.StartsWith("2Ø12")).GroupBy(x => x.B.Nr).Where(x => rc.Arc is null || MainCross(rc).Contains(x.Key)))
            {
                var bar = grp.First().B;
                bool topDot = bar.Path.Count > 2;
                if (!topDot && g.Raft.Count > 0) { UnderRaft(grp.ElementAt((int)(grp.Count() * 0.75)).C, bar.Nr, $"Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)} {cr}"); continue; }
                var list = grp.ToList();
                var pick = list[Math.Min(list.Count - 1, (int)(list.Count * (topDot ? 0.62 : 0.55)))];
                var at = M(pick.C);
                double off = topDot ? (pick.C.Y - rc.Prof.Z(pick.C.X)) * k : 0;
                // teksti horizontal: sipër mbi pllakë aq sa të mos e presë pjerrësia (≈ 35 mm tekst)
                FreeText(d, topDot ? new[] { 0.0, 5, 10 } : new[] { 0.0, -5 }, (t, up) =>
                {
                    var lt = at + (topDot ? Dir(pick.C.X).Perp * (6 + off + 35 * rc.IMax + up) : new P2(2, -7 + up));
                    t.L(at, lt, Layers.Thin);
                    PileSheet.Tag(t, lt, bar.Nr, $"Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)} {cr}", true, 1.8);
                });
            }
            // gjatësoret: etiketa gjatë shufrës (sipër mbi pllakë, poshtë nën të), copat në vende të ndryshme
            foreach (var (bar, path) in g.Lines.Where(x => !x.B.Name.StartsWith("U ") && !x.B.Name.StartsWith("kapëse") && !Band(x.B)))
            {
                bool top = bar.Name.StartsWith("sipër") || bar.Name.StartsWith("kryesoret sipër");
                string str = $"{bar.Count}Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)} L={(bar.Runs is null ? Num.Cm(bar.Length) : bar.Text)}";
                if (!top && g.Raft.Count > 0) { UnderRaft(RampProfile.Along(path, RampProfile.Length(path) * 0.3).Q, bar.Nr, str); continue; }
                // rampa e shkurtër: kur gjatë shufrës s'ka vend, etiketa kalon në një rresht më larg (10 + t)
                FreeText(d, top ? new[] { 0.5, 0.35, 0.65, 0.2, 0.75, 0.05, 10.5, 10.35, 10.65, 10.2, 10.05, 20.5, 20.2, 20.05 } : new[] { 0.8, 0.65, 0.5, 0.35, 0.2, 0.05, 10.8, 10.65, 10.5, 10.35, 10.2, 20.5, 20.2 }, (dt, at) =>
                {
                    int far = (int)(at / 10); double t = at - far * 10;
                    var (q0, ua0) = RampProfile.Along(path, RampProfile.Length(path) * t);
                    var q = M(q0); var nrm = ua0.Perp;
                    var lt = q + nrm * ((top ? 5.5 : -5.5) * (1 + far));
                    dt.L(q, lt, Layers.Thin);
                    dt.Of(bar.Part, () => dt.T(lt + nrm * (top ? 0.4 : -0.4) + ua0 * 2.6, 1.9, str, Layers.Bar, HA.Left, top ? VA.Bottom : VA.Top, Math.Atan2(ua0.Y, ua0.X)));
                    dt.Bubble(lt + ua0 * 0.4 + nrm * (top ? 1.6 : -1.6), bar.Nr, 1.8);
                });
            }
            // pjerrësia e çdo pjese, kuotat dhe dimensionet
            foreach (var (s0, s1, i) in rc.Prof.Segs)
            {
                double ang = Math.Atan(i), w = (s1 - s0) * k, half = Math.Min(12, w * 0.3);
                var ua = new P2(Math.Cos(ang), Math.Sin(ang)); var up = ua.Perp;
                FreeText(d, new[] { 0.5, 0.35, 0.65, 0.2, 0.8, 10.5, 10.3, 10.7, 20.5, 20.3, 20.7 }, (t, at) =>
                {
                    int far = (int)(at / 10); double sm = s0 + (s1 - s0) * (at - far * 10);
                    var mid = M(new P2(sm, rc.Prof.Z(sm))) + up * (3.0 + 5.5 * far);
                    t.T(mid, w > 40 ? 2.4 : 2.0, $"i = {Num.F(i * 100, "0.#")} %", Layers.Text, HA.Center, VA.Bottom, ang, true);
                    var a0 = mid + up * 4.4 + ua * half; var a1 = mid + up * 4.4 - ua * half;
                    t.L(a0, a1, Layers.Text);
                    t.Add(new Hatch(new List<P2> { a1, a1 + ua * 2 + ua.Perp * 0.7, a1 + ua * 2 - ua.Perp * 0.7 }, Layers.Text));
                });
            }
            var e = d.Extents;
            double yD = e.MinY - 6;
            if (rc.Prof.HasTransitions)
            {
                foreach (var (s0, s1, _) in rc.Prof.Segs) d.Add(new Dim(new P2(M(new P2(s0, 0)).X, yD), new P2(M(new P2(s1, 0)).X, yD), 0, scale, Layers.Dim));
                yD -= 7;
            }
            d.Add(new Dim(new P2(M(new P2(0, 0)).X, yD), new P2(M(new P2(rc.Lh, 0)).X, yD), 0, scale, Layers.Dim, $"Lh = {Num.Cm(rc.Lh)}" + (rc.Arc is null ? "" : $" (e shtrirë, R {Num.Cm(Math.Round(rc.Arc.Rm))})")));
            double xV = e.MaxX + 5;
            d.Add(new Dim(new P2(xV, M(new P2(0, rc.Dz)).Y), new P2(xV, M(new P2(0, 0)).Y), 0, scale, Layers.Dim, $"Δz = {Num.Cm(rc.Dz)}"));
            var ee = d.Extents;
            d.ViewTitle(new P2(ee.MinX, ee.MaxY + 4), rc.Arc is null ? $"PRERJA a-a – GJATË RAMPËS {rc.Mark}" : $"PRERJA E SHTRIRË a-a – SIPAS VIJËS SË MESIT, RAMPA {rc.Mark}", $"SH. 1:{scale}");
        }
        return d;
    }

    /// <summary>Vizaton etiketën në vendin e parë ku shkrimet e saj nuk bien mbi të tjerat; kur s'ka, në të parin.</summary>
    static void FreeText(Drawing d, double[] places, Action<Drawing, double> draw)
    {
        static IEnumerable<Box> Boxes(Drawing x) => x.Items.OfType<Text>().Select(t => { var b = Box.Empty; t.Extend(ref b); return b; });
        var taken = Boxes(d).ToList(); Drawing? first = null;
        static List<P2[]> Quads(Drawing x) => x.Items.Where(i => i is Text).Select(PlanSheet.TextQuad).OfType<P2[]>().ToList();
        var exact = Quads(d); bool found = false;
        // vendet pranë shufrës me kutitë e plota; pastaj çdo vend me konturin e saktë të shkrimit të pjerrët
        foreach (var (near, set) in new[] { (true, places.Where(p => p < 10)), (false, places) })
        {
            foreach (double p in set)
            {
                var t = new Drawing { Parts = d.Parts }; draw(t, p); first ??= t;
                if (near ? Boxes(t).Any(b => taken.Any(o => o.Overlaps(b, 0.3))) : Quads(t).Any(b => exact.Any(o => PlanSheet.QuadsMeet(b, o, -0.3)))) continue;
                first = t; found = true; break;
            }
            if (found) break;
        }
        foreach (var x in first!.Items) d.Add(x);
    }

    /// <summary>Shufrat shtesë të brezit të brendshëm (hapi 0): në prerjen gjatësore bien mbi shpërndarëset, etiketa vetëm te prerja dhe plani.</summary>
    static bool Band(PitBar b) => b.Runs is not null && b.Spacing <= 0;

    /// <summary>Hark: pozicioni radial më i shumtë i çdo shtrese, që prerja e shtrirë të mbajë një etiketë poshtë dhe një sipër.</summary>
    static HashSet<int> MainCross(RampCase rc) =>
        rc.CrossBars.Where(rc.CrossKind.ContainsKey).GroupBy(i => rc.CrossKind[i].Top).Select(g => rc.Bars[g.Where(i => !rc.CrossKind[i].Short).MaxBy(i => rc.Bars[i].Count)].Nr).ToHashSet();

    static PitBar Shift(PitBar b, double dx) => new()
    {
        Nr = b.Nr, Name = b.Name, Shape = b.Shape, Role = b.Role, Dia = b.Dia, Spacing = b.Spacing, Count = b.Count, Length = b.Length,
        Sketch = b.Sketch, Text = b.Text, Note = b.Note, Path = b.Path.Select(q => q + new P2(dx, 0)).ToList(),
    };

    /// <summary>Detaji 1:20 i një skaji: gjuri te radieri/soleta ose skaji i lirë.</summary>
    static Drawing Detail(RampCase rc, Urim r, bool hi, int sc = 20)
    {
        double k = 1.0 / sc;
        var end = hi ? rc.EndHi : rc.EndLo;
        (double A, double B) win = hi
            ? (rc.Lh - (end == RampEnd.Free ? 1300 : 1800), rc.Lh + (end == RampEnd.Free ? 300 : 1000))
            : (end == RampEnd.Free ? -300 : end == RampEnd.Thick ? -350 : -1000, Math.Max(1800, end == RampEnd.Thick ? Math.Min(RampProfile.AtZ(rc.Bottom, 0).Q.X, 2600) + 350 : 1200));
        var d = Long(rc, r, sc, win);
        var g = Geo2(rc);
        P2 M(P2 q) => new((q.X - win.A) * k, q.Y * k);
        // flluskat e shufrave të dukshme
        int side = 0;
        var seen = new HashSet<int>();
        // flluskat nuk bien mbi njëra-tjetrën: vendi i zakonshëm, përndryshe më anash
        var spots = new List<P2>();
        void Spot(P2 at, double dx, double dy, int nr)
        {
            var lt = new[] { dx, -dx, 2.2 * dx, -2.2 * dx, 3.4 * dx, -3.4 * dx }.Select(x => at + new P2(x, dy)).Concat(new[] { at + new P2(dx, 1.8 * dy) }).FirstOrDefault(q => spots.All(o => (o - q).Len > 4.4), at + new P2(dx, dy));
            spots.Add(lt); d.L(at, lt, Layers.Thin); d.Bubble(lt, nr, 1.8);
        }
        foreach (var (bar, path) in g.Lines)
            foreach (var piece in ClipLine(path, win.A, win.B))
            {
                if (Band(bar) || !seen.Add(bar.Nr) || RampDesignLen(piece) < 300) continue;
                if (bar.Name.StartsWith("U "))
                {
                    // U: te mesi i këmbës së sipërme, flluska mbi pllakë
                    var q0 = M((piece[0] + piece[1]) / 2);
                    var l0 = q0 + new P2(-3, 9);
                    d.L(q0, l0, Layers.Thin);
                    PileSheet.Tag(d, l0, bar.Nr, $"U Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)}", false, 1.8);
                    continue;
                }
                var mp = piece[piece.Count / 2 - (piece.Count % 2 == 0 ? 1 : 0)];
                var mq = piece.Count == 2 ? (piece[0] + piece[1]) / 2 : mp;
                bool up = bar.Name.StartsWith("sipër") || bar.Name.StartsWith("kryesoret sipër");
                Spot(M(mq), side++ % 2 == 0 ? -4 : 4, up ? 7 : -7, bar.Nr);
            }
        foreach (var grp in g.Dots.Where(x => x.C.X > win.A + 200 && x.C.X < win.B - 200).GroupBy(x => x.B.Nr).Where(x => rc.Arc is null || MainCross(rc).Contains(x.Key) || x.First().B.Name.StartsWith("2Ø12")))
        {
            var c0 = grp.First();
            if (c0.B.Name.StartsWith("2Ø12"))
            {
                var lo = grp.OrderBy(x => x.C.Y).First();
                FreeText(d, new[] { 0.0, 4.5, 9 }, (t, dn) =>
                {
                    var a2 = M(lo.C); var l2 = a2 + new P2(hi ? -3 : 3, -14 - dn);
                    t.L(a2, l2, Layers.Thin);
                    PileSheet.Tag(t, l2, c0.B.Nr, "2Ø12 (sipër + poshtë)", !hi, 1.8);
                });
                continue;
            }
            Spot(M(c0.C), 3, c0.B.Path.Count > 2 ? 6 : -6, c0.B.Nr);
        }
        // shënimi i ankorimit / kryqëzimit
        string what = end switch
        {
            RampEnd.Thick when g.Raft.Count > 0 => "pllaka ulet mbi radier; rrjeta e poshtme fillon aty ku pllaka ka trashësinë e plotë, e sipërmja te fillimi",
            RampEnd.Thick => $"gjatësoret futen drejt në {rc.LoName} ≥ lbd",
            RampEnd.Slab => (hi ? rc.KneeHi : rc.KneeLo) > 6 ? "faqja konkave: kryqëzim ≥ max(lbd, 40Ø); konvekse e përkulur" : "Δα ≤ 6°: shufrat ndjekin thyerjen + kapëse U Ø8/20",
            RampEnd.Free => "skaj i lirë: U me këmbë ≥ 2h + 2Ø12 (EC2 9.3.1.4)",
            RampEnd.Ramp when hi => $"gjatësoret vazhdojnë në rampën {rc.High?.Mark} me mbivendosje l0; te këndi i futur Δα > 6° kryqëzohen",
            RampEnd.Ramp => $"gjatësoret e rampës {rc.Low?.Mark} hyjnë këtu me mbivendosje l0; betonohen pa ndërprerje ose me nyje pune këtu",
            _ => "mbështetje: shufrat ankorohen në tra/mur ≥ lbd",
        };
        var e = d.Extents;
        d.T(new P2(e.MinX, e.MinY - 3), 1.7, what, Layers.Text, HA.Left, VA.Top);
        var ee = d.Extents;
        string title = end == RampEnd.Ramp ? (hi ? $"DETAJI 2 – BASHKIMI ME RAMPËN {rc.High?.Mark}" : $"DETAJI 1 – BASHKIMI ME RAMPËN {rc.Low?.Mark}") : hi ? (end == RampEnd.Free ? "DETAJI 2 – SKAJI SIPËR" : "DETAJI 2 – GJURI SIPËR")
                          : end switch { RampEnd.Thick when g.Raft.Count > 0 => "DETAJI 1 – FILLIMI MBI RADIER", RampEnd.Thick => "DETAJI 1 – GJURI TE RADIERI", RampEnd.Free => "DETAJI 1 – SKAJI POSHTË", _ => "DETAJI 1 – GJURI POSHTË" };
        d.ViewTitle(new P2(ee.MinX, ee.MaxY + 4), title, $"SH. 1:{sc}");
        return d;
    }

    static double RampDesignLen(List<P2> pts) { double s = 0; for (int i = 1; i < pts.Count; i++) s += (pts[i] - pts[i - 1]).Len; return s; }

    // ==================================================================================================================
    // prerja tërthore dhe plani
    // ==================================================================================================================

    /// <summary>Prerja tërthore 1:20 për panelin e redaktorit live.</summary>
    public static Drawing CrossView(RampCase rc, Urim r) => Cross(rc, r, 20);

    static Drawing Cross(RampCase rc, Urim r, int scale)
    {
        double k = 1.0 / scale, h = rc.H, B = rc.B;
        var d = new Drawing("prerja b-b") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}", Parts = BarFields.Mark(RampDesign.Kind, rc.Bars) };
        P2 M(double t, double z) => new(t * k, z * k);
        var slab = new List<P2> { M(0, 0), M(B, 0), M(B, h), M(0, h) };
        d.Add(new Hatch(slab, Layers.ConcreteFill));
        // te harku prerja bëhet në një vend të caktuar: muret dhe shufrat radiale që janë aty
        double sb = CrossPlace(rc); bool ground = rc.Arc is not null && rc.Scheme == RampScheme.Ground;
        var here = rc.Arc is null ? rc.Walls : rc.Walls.Where(w => !ground && w.Beam is null && sb >= w.S0 - 60 && sb <= w.S1 + 60).ToList();
        bool wl = here.Any(w => w.Left), wr = here.Any(w => !w.Left);
        double tL = wl ? here.Where(w => w.Left).Max(w => w.T) : 0, tR = wr ? here.Where(w => !w.Left).Max(w => w.T) : 0;
        // konturi: pllaka me muret si një trup
        var outl = new List<P2>();
        if (wl) { outl.AddRange(new[] { M(-tL, -700), M(0, -700), M(0, 0) }); } else outl.Add(M(0, 0));
        if (wr) { outl.AddRange(new[] { M(B, 0), M(B, -700), M(B + tR, -700), M(B + tR, h + 700), M(B, h + 700), M(B, h) }); }
        else { outl.Add(M(B, 0)); outl.Add(M(B, h)); }
        if (wl) { outl.AddRange(new[] { M(0, h), M(0, h + 700), M(-tL, h + 700) }); } else outl.Add(M(0, h));
        if (wl) d.Add(new Hatch(new List<P2> { M(-tL, -700), M(0, -700), M(0, h + 700), M(-tL, h + 700) }, Layers.ConcreteFill));
        if (wr) d.Add(new Hatch(new List<P2> { M(B, -700), M(B + tR, -700), M(B + tR, h + 700), M(B, h + 700) }, Layers.ConcreteFill));
        d.Add(new PLine(outl, true, Layers.Concrete));
        if (wl) { PileSheet.Zig(d, M(-tL - 60, -700), M(60, -700)); PileSheet.Zig(d, M(-tL - 60, h + 700), M(60, h + 700)); }
        if (wr) { PileSheet.Zig(d, M(B - 60, -700), M(B + tR + 60, -700)); PileSheet.Zig(d, M(B - 60, h + 700), M(B + tR + 60, h + 700)); }
        // tërthoret (vija) me etiketat
        var cross = rc.CrossBars.Select(i => rc.Bars[i]).Where(b => !b.Name.StartsWith("2Ø12")).ToList();
        if (rc.Arc is not null)
        {
            // grupi i asaj ane: shufra e gjatë dhe ajo që ndalet para harkut të brendshëm
            var near = rc.CrossBars.Where(rc.CrossKind.ContainsKey).GroupBy(i => (rc.CrossKind[i].Top, rc.CrossKind[i].Short)).Select(g => g.MinBy(i => rc.CrossAt[i].Min(t => Math.Abs(t - sb)))).ToList();
            cross = near.Select(i => rc.Bars[i]).ToList();
        }
        int ct = 0, cb = 0;
        foreach (var b in cross)
        {
            var pts = b.Path.Select(q => M(q.X, q.Y)).ToList();
            d.Of(b.Part, () => d.Add(new PLine(pts, false, Layers.Bar)));
            bool top = b.Path.Count > 2; int j = top ? ct++ : cb++, lane = rc.Arc is null || cross.Count(x => x.Path.Count > 2 == top) < 2 ? 0 : rc.InnerLeft ? j : 1 - j;   // majtas më lart: vijat nuk presin tekstet
            double xm = rc.Arc is null ? B * 0.35 : (b.Path.Min(q => q.X) + b.Path.Max(q => q.X)) / 2 + (rc.InnerLeft ? 1 : -1) * B * (0.12 - 0.22 * j);
            var mid = M(xm, b.Path.Max(q => q.Y));
            var lt = new P2(mid.X + 4, top ? h * k + 7 + 5 * lane : -8 - 5 * lane);
            d.L(mid, lt, Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, $"{b.Count}Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} L={Num.Cm(b.Length)}", true, 1.8);
        }
        // gjatësoret (pika)
        var longs = rc.Bars.Where((b, i) => !rc.CrossBars.Contains(i) && !b.Name.StartsWith("U ") && !b.Name.StartsWith("kapëse")).GroupBy(b => b.Name).Select(g => g.First()).ToList();
        foreach (var b in longs)
        {
            if (rc.Arc is not null) { ArcDots(b); continue; }
            bool top = b.Name.StartsWith("sipër") || b.Name.StartsWith("kryesoret sipër");
            var ln = cross.FirstOrDefault(x => (x.Path.Count > 2) == top);
            double zl = ln is null ? (top ? h - rc.CoverTop - b.Dia / 2 : rc.CoverBot + b.Dia / 2)
                                   : top ? ln.Path[1].Y - ln.Dia / 2 - b.Dia / 2 : ln.Path[0].Y + ln.Dia / 2 + b.Dia / 2;
            int n = b.Count; double t0 = 30 + b.Dia / 2;
            P2? pick = null;
            for (int j = 0; j < n; j++)
            {
                var c = M(t0 + j * b.Spacing, zl);
                d.Of(b.Part, () => d.Add(new Circle(c, Math.Max(0.3, b.Dia / 2 * k), Layers.Bar, true)));
                if (j == (int)(n * 0.72)) pick = c;
            }
            if (pick is { } pc)
            {
                var lt = new P2(pc.X + 3, top ? h * k + 14 : -15);
                d.L(pc, lt, Layers.Thin);
                var nrs = rc.Bars.Where(x => x.Name == b.Name).Select(x => x.Nr).ToList();
                PileSheet.Tag(d, lt, b.Nr, $"Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} gjatësore" + (nrs.Count > 1 ? $" (poz. {string.Join("+", nrs)})" : ""), true, 1.8);
            }
        }
        double yB = rc.Arc is null ? -22 : Math.Min(-22, d.Extents.MinY - 6);
        d.Add(new Dim(new P2(0, yB), new P2(B * k, yB), 0, scale, Layers.Dim, $"B = {Num.Cm(B)}"));
        if (rc.Arc is { } arc)
            foreach (var (x, rad, what) in new[] { (rc.InnerLeft ? 0 : B * k, arc.R0, "brenda"), (rc.InnerLeft ? B * k : 0, arc.R1, "jashtë") })
                d.T(new P2(x, yB - 2.5), 1.9, $"R {what} = {Num.Cm(Math.Round(rad))}", Layers.Dim, x == 0 ? HA.Left : HA.Right, VA.Top);
        void ArcDots(PitBar b)
        {
            bool top = b.Name.StartsWith("sipër") || b.Name.StartsWith("kryesoret sipër");
            var ln = cross.FirstOrDefault(x => (x.Path.Count > 2) == top); if (ln is null || b.Runs is null) return;
            double zl = ln.Path.Max(q => q.Y) + (ln.Dia / 2 + b.Dia / 2) * (top ? -1 : 1); var same = rc.Bars.Where(x => x.Name == b.Name).ToList();
            var runs = same.SelectMany(x => x.Runs!).Select(x => x.W).Distinct().OrderBy(w => w).ToList();
            foreach (double w in runs) d.Of(b.Part, () => d.Add(new Circle(M(B / 2 - w, zl), Math.Max(0.3, b.Dia / 2 * k), Layers.Bar, true)));
            bool band = Band(b); double wp = runs[(int)((runs.Count - 1) * (band ? 0.5 : rc.InnerLeft ? 0.3 : 0.7))]; var pc = M(B / 2 - wp, zl);
            var lt = new P2(pc.X + 3, top ? h * k + (band ? 22 : 17) : band ? -23 : -18);
            d.L(pc, lt, Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, band ? $"+{runs.Count}Ø{b.Dia:0} brezi i brendshëm" : $"Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} sipas harkut" + (same.Count > 1 ? $" (poz. {string.Join("+", same.Select(x => x.Nr))})" : ""), true, 1.8);
        }
        double xd = wr ? (B + tR) * k + 4 : B * k + 4;
        d.Add(new Dim(new P2(xd, h * k), new P2(xd, 0), 0, scale, Layers.Dim));
        if (wl) d.T(M(-tL / 2, -760), 1.6, here.First(w => w.Left).Name, Layers.Text, HA.Center, VA.Top);
        if (wr) d.T(M(B + tR / 2, -760), 1.6, here.First(w => !w.Left).Name, Layers.Text, HA.Center, VA.Top);
        d.T(M(B / 2, h / 2), 1.6, $"mbulesa sipër {Num.Cm5(rc.CoverTop)} cm (me vijat), poshtë {Num.Cm5(rc.CoverBot)} cm", Layers.Text, HA.Center, VA.Middle);
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), rc.Arc is null ? "PRERJA b-b – TËRTHOR" : "PRERJA b-b – SIPAS RREZES", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>
    /// Profili gjatësor: sipërfaqja me kalimet, makina te kurrizi dhe te lugina (aty ku afrohet më shumë), lartësia e lirë mbi vijën e
    /// rrotave, dhe poshtë brezi me pjerrësinë, largësinë dhe kuotën e çdo thyerjeje.
    /// </summary>
    internal static Drawing Profile(RampCase rc, Urim r, int scale)
    {
        double k = 1.0 / scale, flat = 2500, Lh = rc.Lh;
        var pr = rc.Prof; var car = RampCar.Of(r);
        var d = new Drawing("profili") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}" };
        P2 M(double x, double z) => new(x * k, z * k);
        double a = Math.Min(-flat, rc.Bumper.X1 - car.Length * 0.4), b = Math.Max(Lh + flat, Math.Max(rc.Belly.X2, rc.Belly.X1 + car.Base) + car.Length * 0.4);
        var top = pr.Knees.Where(q => q.X > a && q.X < b).Select(q => q.X).Concat(new[] { a, b }).OrderBy(x => x).Select(x => M(x, pr.Z(x))).ToList();   // edhe rampat fqinje
        var body = pr.Top.Select(q => M(q.X, q.Y)).Concat(rc.Bottom.AsEnumerable().Reverse().Select(q => M(q.X, q.Y))).ToList();
        d.Add(new Hatch(body, Layers.ConcreteFill));
        d.Add(new PLine(top, false, Layers.Concrete));
        d.Add(new PLine(rc.Bottom.Select(q => M(q.X, q.Y)).ToList(), false, Layers.Concrete));
        // lartësia e lirë
        var chord = pr.Chord(car.Base);
        var roof = new List<P2>();
        for (double t = 0; t <= Lh + 1; t += Math.Max(500, Lh / 40)) roof.Add(M(Math.Min(t, Lh), chord(Math.Min(t, Lh)) + r.RampHeadroom));
        d.Add(new PLine(roof, false, Layers.Thin));
        var rm = roof[roof.Count / 2];
        double ra = Math.Atan2(roof[^1].Y - roof[0].Y, roof[^1].X - roof[0].X);
        d.T(rm + new P2(-Math.Sin(ra), Math.Cos(ra)) * 1.0, 1.7, $"lartësia e lirë ≥ {Num.F(r.RampHeadroom / 1000, "0.00")} m" + (rc.Head is { } hd ? $" (ka {Num.F(hd.Free / 1000, "0.00")} m)" : ""), Layers.Text, HA.Center, VA.Bottom, ra);
        // makina te dy vendet më të ngushta; kur afër skajeve bien mbi njëra-tjetrën vizatohet vetëm më e keqja
        var poses = new List<(CarPose P, string What)> { (rc.Belly, "fundi") };
        if (Math.Abs(rc.Belly.X1 - rc.Bumper.X1) > car.Length + 500) poses.Add((rc.Bumper, "parakolpi")); else if (rc.Bumper.Gap < rc.Belly.Gap) poses[0] = (rc.Bumper, "parakolpi");
        foreach (var (ps, what) in poses)
        {
            double z1 = pr.Z(ps.X1), z2 = pr.Z(ps.X2); var u = new P2(ps.X2 - ps.X1, z2 - z1).Unit; var n = u.Perp;
            double W = car.Base, rear = ps.Up ? car.Rear : car.Front, front = ps.Up ? car.Front : car.Rear;
            // (x gjatë makinës nga rrota e pasme, y nga toka); makina që zbret është pasqyra e saj
            P2 C(double x, double y) { double xx = ps.Up ? x : W - x; var q = new P2(ps.X1, z1) + u * xx + n * y; return M(q.X, q.Y); }
            double F = car.Front, R = car.Rear, cb = car.Clear, cf = car.BumperFront, cr = car.BumperRear;
            var shape = new List<P2>
            {
                C(-R, cr), C(-R, 850), C(-R + 120, 1050), C(-R + 420, 1600), C(-R + 800, 1720), C(W * 0.52, 1740), C(W * 0.66, 1660), C(W * 0.90, 1130), C(W + F - 260, 980), C(W + F - 40, 800),
                C(W + F, 600), C(W + F, cf), C(W + 420, cf), C(W + 380, cb), C(380, cb), C(-420 + 40, cb), C(-420, cr),
            };
            d.Add(new PLine(shape, true, Layers.Text));
            d.Add(new PLine(new List<P2> { C(-R + 520, 1560), C(-R + 850, 1640), C(W * 0.51, 1660), C(W * 0.63, 1590), C(W * 0.82, 1130), C(-R + 330, 1130) }, true, Layers.Thin));
            foreach (double x in new[] { 0.0, W }) { d.Add(new Circle(C(x, 350), 350 * k, Layers.Text)); d.Add(new Circle(C(x, 350), 190 * k, Layers.Thin)); }
            // hapësira që mbetet
            var at = M(ps.At, pr.Z(ps.At)); bool ok = ps.Gap >= car.Gap - 0.5;
            // te lugina majtas fillimit të rampës, që vijat e brezit të mos e presin tekstin
            bool left = ps.At > 0 && ps.At < pr.Top[1].X && ps.At < 3000;
            var lt = left ? new P2(-4, at.Y - 7) : at + new P2(6, -9);
            d.L(at, lt, Layers.Dim);
            d.Add(new Circle(at, 0.8, Layers.Dim));
            d.T(lt + new P2(left ? -0.8 : 0.8, 0), 2.0, $"{what}: mbeten {Num.F(ps.Gap / 10, "0.0")} cm {(ok ? "✓" : "✗ PREK")}", Layers.Dim, left ? HA.Right : HA.Left, VA.Top, 0, true);
        }
        // brezi i profilit
        double y0 = d.Extents.MinY - 5, hr = 6, x0 = a * k, xe = b * k;
        string[] rows = { "PJERRËSIA", "LARGËSIA (cm)", "KUOTA (m)" };
        for (int j = 0; j <= rows.Length; j++) d.L(new P2(x0 - 26, y0 - j * hr), new P2(xe, y0 - j * hr), Layers.Thin);
        for (int j = 0; j < rows.Length; j++) d.T(new P2(x0 - 25, y0 - (j + 0.5) * hr), 1.8, rows[j], Layers.Text, HA.Left, VA.Middle);
        foreach (double x in new[] { x0 - 26, x0, xe }) d.L(new P2(x, y0), new P2(x, y0 - rows.Length * hr), Layers.Thin);
        // kuotat e dy thyerjeve të afërta (copë e shkurtër rampe) largohen nga njëra-tjetra
        double Wide(int j) => TextMetrics.Width(Num.Level(rc.ZBot + pr.Top[j].Y), 1.9, true); bool Near(int i, int j) => i >= 0 && j < pr.Top.Count && Math.Abs(pr.Top[j].X - pr.Top[i].X) * k < (Wide(i) + Wide(j)) / 2 + 0.6;
        for (int j = 0; j < pr.Top.Count; j++)
        {
            var t = pr.Top[j]; double x = t.X * k; var side = Near(j, j + 1) == Near(j - 1, j) ? 0 : Near(j, j + 1) ? -1 : 1;
            d.L(new P2(x, t.Y * k), new P2(x, y0 - 2 * hr), Layers.Thin);
            d.T(new P2(x + 0.2 * side, y0 - 2.5 * hr), 1.9, Num.Level(rc.ZBot + t.Y), Layers.Text, side < 0 ? HA.Right : side > 0 ? HA.Left : HA.Center, VA.Middle, 0, true);
            if (j == 0) continue;
            double xm = (t.X + pr.Top[j - 1].X) / 2 * k;
            d.T(new P2(xm, y0 - 0.5 * hr), 2.0, $"{Num.F(pr.Slope(j - 1) * 100, "0.#")} %", Layers.Text, HA.Center, VA.Middle, 0, true);
            d.T(new P2(xm, y0 - 1.5 * hr), 1.9, Num.Cm(t.X - pr.Top[j - 1].X), Layers.Text, HA.Center, VA.Middle);
        }
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PROFILI I RAMPËS {rc.Mark} – KALIMET DHE MAKINA", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>Pamja e panelit: profili me makinën sipër, prerja tërthore poshtë.</summary>
    public static Drawing PanelView(RampCase rc, Urim r) => PileSheet.Stack(8, Profile(rc, r, 100), Cross(rc, r, 20));

    /// <summary>Skeda "Armimi": prerja tërthore, prerja gjatësore te fundi dhe te maja, dhe profili me kalimet (i fundit).</summary>
    public static List<(string Title, Drawing D)> BenchViews(RampCase rc, Urim r, int sc)
    {
        var g = Geo2(rc); double w = Math.Min(3600, (g.SMax - g.SMin) / 2);
        return new()
        {
            ("", Cross(rc, r, Math.Min(sc, 30))), ("PRERJA GJATËSORE, FUNDI", Long(rc, r, sc, (g.SMin, g.SMin + w))), ("PRERJA GJATËSORE, MAJA", Long(rc, r, sc, (g.SMax - w, g.SMax))), ("", Profile(rc, r, 5 * sc)),
        };
    }

    static Drawing Plan(RampCase rc, int scale)
    {
        double k = 1.0 / scale, B = rc.B, Lh = rc.Lh;
        var d = new Drawing("plani") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}" };
        P2 M(double s, double w) => new(s * k, w * k);
        var o = new List<P2> { M(0, -B / 2), M(Lh, -B / 2), M(Lh, B / 2), M(0, B / 2) };
        d.Add(new Hatch(o, Layers.PlanSlabOther));
        d.Add(new PLine(o, true, Layers.Concrete));
        foreach (var w in rc.Walls)
        {
            var rr = new List<P2> { M(w.S0, w.W - w.T / 2), M(w.S1, w.W - w.T / 2), M(w.S1, w.W + w.T / 2), M(w.S0, w.W + w.T / 2) };
            d.Add(new Hatch(rr, Layers.ConcreteFill));
            d.Add(new PLine(rr, true, Layers.Concrete));
        }
        // thyerjet e kalimeve me kuotat
        for (int j = 1; j < rc.Prof.Count; j++)
        {
            var t = rc.Prof.Top[j];
            d.L(M(t.X, -B / 2), M(t.X, B / 2), Layers.Thin);
            d.T(M(t.X + (j == 1 ? 150 : -150), -B / 2 + 250), 1.8, Num.Level(rc.ZBot + t.Y), Layers.Text, j == 1 ? HA.Left : HA.Right, VA.Bottom);
        }
        // shigjeta poshtë pjerrësisë
        var a0 = M(Lh * 0.75, 0); var a1 = M(Lh * 0.45, 0);
        d.L(a0, a1, Layers.Text);
        d.Add(new Hatch(new List<P2> { a1, a1 + new P2(2, 0.7), a1 + new P2(2, -0.7) }, Layers.Text));
        d.T((a0 + a1) / 2 + new P2(0, 1.0), 2.0, $"RAMPË {rc.Mark}  i = {rc.SlopeText} %  h = {Num.Cm(rc.H)}", Layers.Text, HA.Center, VA.Bottom, 0, true);
        d.T(M(250, -B / 2 + 250), 1.8, Num.Level(rc.ZBot), Layers.Text, HA.Left, VA.Bottom);
        // rampa më e shkurtër se dy kuota krah për krah: e sipërmja një rresht më lart
        bool tight = (Lh - 500) * k < TextMetrics.Width(Num.Level(rc.ZBot), 1.8) + TextMetrics.Width(Num.Level(rc.ZTop), 1.8) + 1;
        d.T(M(Lh - 250, -B / 2 + 250) + new P2(0, tight ? 3.2 : 0), 1.8, Num.Level(rc.ZTop), Layers.Text, HA.Right, VA.Bottom);
        // prerjet
        double wmax = rc.Walls.Count > 0 ? rc.Walls.Max(w => Math.Abs(w.W) + w.T / 2) : B / 2;
        PileSheet.Cut(d, M(-700, B / 4), M(Lh + 700, B / 4), new P2(0, -1), "a");
        PileSheet.Cut(d, M(Lh * 0.3, -wmax - 600), M(Lh * 0.3, wmax + 600), new P2(1, 0), "b");
        if (rc.Prof.HasTransitions) foreach (var (s0, s1, _) in rc.Prof.Segs) d.Add(new Dim(M(s0, -wmax - 1500), M(s1, -wmax - 1500), 0, scale, Layers.Dim));
        d.Add(new Dim(M(0, -wmax - (rc.Prof.HasTransitions ? 2200 : 1500)), M(Lh, -wmax - (rc.Prof.HasTransitions ? 2200 : 1500)), 0, scale, Layers.Dim));
        d.Add(new Dim(M(-1100, B / 2), M(-1100, -B / 2), 0, scale, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PLANI I RAMPËS {rc.Mark} (i rrotulluar sipas pjerrësisë)", $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // tabela dhe shënimet
    // ==================================================================================================================

    static Drawing DataTable(RampCase rc)
    {
        string[] head = { "Rampa", "Skema", "l (m)", "h", "i %", "pEd", "MEd", "Mmb", "As nev.", "Kryesoret", "Sipër", "Shpërnd.", "s / s,max", "V/VRd", "" };
        double[] w = { 12, 36, 10, 7, 14, 10, 10, 10, 12, 15, 14, 14, 15, 11, 5 };
        var rows = new[]
        {
            new[]
            {
                rc.Mark, rc.SchemeName, Num.F(rc.L / 1000, "0.00"), Num.Cm(rc.H), rc.SlopeText + (rc.Arc is null ? "" : $" ({Num.F(rc.IMax * rc.Arc.Rm / rc.Arc.R0 * 100, "0.#")})"), Num.F(rc.PEd, "0.0"), Num.F(rc.MSpan, "0.0"),
                Num.F(rc.MSup, "0.0"), $"{rc.AsReq:0}", $"Ø{rc.DiaM:0}/{Num.Cm5(rc.SM)}", $"Ø{rc.DiaT:0}/{Num.Cm5(rc.ST)}", $"Ø{rc.DiaD:0}/{Num.Cm5(rc.SD)}",
                $"{rc.SM:0}/{rc.SMaxCrack:0}", Num.F(rc.VEd / Math.Max(rc.VRdc, 1e-6), "0.00"), rc.Fail ? "✗" : "✓",
            },
        };
        return Blocks.Table("TË DHËNAT E PROJEKTIMIT (pEd kN/m², M kNm/m, As mm²/m, s mm)", head, w, rows);
    }

    static List<string> Notes(VkProject p, Urim r, RampCase rc)
    {
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Join(p.Info, new[] { rc.Concrete })} (XC3; rampa e hapur me kripë: C35/45 XD3/XF4, mbulesa 55 mm), çeliku {p.Info.Steel}. Gjatësitë në cm, kuotat në m.",
            $"Mbulesa sipër {Num.Cm5(rc.CoverTop)} cm = 3.5 + {Num.Cm(r.RampGroove)} cm vijat kundër rrëshqitjes (\"kurriz peshku\" 10–15 mm çdo 10–15 cm), poshtë {Num.Cm5(rc.CoverBot)} cm.",
            $"Ngarkesat kat. F (makina ≤ 30 kN): g = 25·h + {Num.F(r.RampFinish, "0.0")} kN/m², q = {Num.F(r.RampLive, "0.0")} kN/m², Qk = 2×10 kN (kontroll lokal); pEd = 1.35g + 1.5q.",
            rc.Scheme switch
            {
                RampScheme.Transverse when rc.Band is not null => "Skema: shufrat radiale punojnë ndërmjet murit të jashtëm dhe brezit 1 m të skajit të brendshëm (Mhap = Mmb = pEd·l²/10); brezi i brendshëm shkon sipas " +
                                         "harkut ndërmjet dy skajeve të rampës dhe mban reaksionin e tyre. Kryesoret hyjnë në mur ≥ 10Ø, ato sipër me këmbë ≥ lbd.",
                RampScheme.Ground when rc.Fill is not null => "Rampë mbi radier: hapësira poshtë mbushet me zhavorr të ngjeshur ose beton C12/15 para betonimit; nyje e ndarë 2 cm nga muret anësore.",
                RampScheme.Transverse => "Skema: pllakë tërthore mbi dy muret anësore, Mhap = pEd·l²/10, Mmb = pEd·l²/12; kryesoret tërthore poshtë hyjnë në mur ≥ 10Ø, " +
                                         "ato sipër me këmbë poshtë në mur ≥ lbd; gjatë pjerrësisë shpërndarëse ≥ 20 % dhe ≥ Ø10/20.",
                RampScheme.Longitudinal => "Skema: pllakë gjatë pjerrësisë ndërmjet mbështetjeve të skajeve, Mhap = pEd·l²/10, Mmb = pEd·l²/12 (monolite).",
                _ => "Rampë mbi tokë: nënshtresë çakëlli 15–30 cm e ngjeshur, beton i varfër 10 cm, nyje të prera h/4 çdo min(25h, 6 m), dhëmbë 30×40 kur i > 10 %.",
            },
            "Rrjeta e sipërme në gjithë rampën ≥ Ø10/20 (plasaritja, rrotat, ngrica). Plasaritja wk ≤ 0.3 mm me hapin e tab. 7.3N të EC2.",
            rc.Prof.HasTransitions
                ? $"Kalimet: pjerrësia në skaje është gjysma e asaj të mesit ({rc.SlopeText} %), që makina të mos prekë (baza {Num.F(r.RampCarBase / 1000, "0.00")} m, fundi {Num.Cm(r.RampCarClear)} cm). " +
                  $"Kuotat e thyerjeve: {string.Join(", ", rc.Prof.Top.Skip(1).SkipLast(1).Select(q => Num.Level(rc.ZBot + q.Y)))}. Skajet e thyerjeve lëmohen në ±50 cm."
                : (rc.Low ?? rc.High) is not null
                ? $"Kalimet 3 m vendosen vetëm ku duhen: te skajet e kësaj rampe pjerrësia ndryshon ≤ {Num.F(rc.Prof.MaxKink * 100, "0.#")} % (makina kalon, mbeten {Num.F(Math.Min(rc.Belly.Gap, rc.Bumper.Gap) / 10, "0.0")} cm)."
                : $"Pa kalime: ndryshimi i pjerrësisë {Num.F(rc.Prof.MaxKink * 100, "0.#")} % (makina kalon, mbeten {Num.F(Math.Min(rc.Belly.Gap, rc.Bumper.Gap) / 10, "0.0")} cm).",
            "Gjunjët: te radieri gjatësoret futen drejt ≥ lbd; te soleta faqja konkave kryqëzohet ≥ max(lbd, 40Ø), konvekse e përkulur; skaji i lirë me U (këmbë ≥ 2h) + 2Ø12.",
            "Kanal kullimi tërthor me grilë EN 1433 C250 në fund të rampës, para soletës së garazhit; pjerrësi tërthore 1–2 % drejt kanalit anësor.",
        };
        if (RouteText(rc) is { } route) n.Insert(0, $"Rruga e rampave: {route}. Te bashkimet gjatësoret e rampës së poshtme vazhdojnë në të sipërmen me mbivendosje l0.");
        if (rc.Arc is { } a)
        {
            n.Insert(1, $"Hark: R brenda {Meters(a.R0)}, jashtë {Meters(a.R1)}, këndi {Num.F(Math.Abs(a.Sweep) * 180 / Math.PI, "0.#")}°. Pjerrësia {Num.F(rc.IMax * 100, "0.#")} % matet te vija e mesit; te skaji i brendshëm {Num.F(rc.IMax * a.Rm / a.R0 * 100, "0.#")} %.");
            n.Insert(2, "Hapi i shufrave radiale matet te harku i jashtëm" + (rc.CrossKind.Values.Any(q => q.Short) ? "; çdo e dyta ndalet para harkut të brendshëm, ku shufrat dendësohen" : "") +
                        ". Shufrat sipas harkut kanë secila rrezen dhe gjatësinë e vet (tabela); ato me * porositen të parapërkulura.");
        }
        if (rc.Bars.Any(b => !string.IsNullOrEmpty(b.Note) && b.Note.StartsWith("mbivendosje")))
            n.Add("Gjatësoret mbi 12 m: dy copa me mbivendosje (EC2 8.7), bashkimet e shtresës së poshtme dhe të sipërme të zhvendosura.");
        return n;
    }
}
