using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e pishinave K-PI (docs/PISHINAT_MODELET.md §10, me ngjyrat VAEKU):
/// - prerjet a-a (gjatësore, me ndërprerje kur L > 4.2 m) dhe b-b (tërthore) 1:25: fundi, muret, pjerrësimet 15×15, kicker-i me kordonin
///   hidrofil, betoni i varfër, membrana, niveli i ujit, fitilat L, U-të e majës, diagonalet, rrjetat e fundit, horizontalet si pika;
/// - plani i fundit 1:50 me prerjet dhe shufrat përfaqësuese; detaji D1 i qoshes së mureve (plan 1:20) dhe D2 i nyjes mur–fund (1:10);
/// - tabela e të dhënave (rastet A/B, pengimi, wk/wk1, UPL), TABELA E HEKURIT, përmbledhja; shënimet në shiritin e titullit.
/// </summary>
public static class PoolSheet
{
    const double Gap = PileSheet.Gap;

    public static List<Sheet> All(VkProject p, Urim r, List<PoolCase> cases, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var res = cases.SelectMany(pc => PileSheet.Pack(new List<PoolCase> { pc }, (part, pk) => Content(p, r, part[0], pk), next, x => (opt ?? SheetOptions.Auto).For("K-PI", x.Mark))).Select(x => x.Sheet).ToList();
        foreach (var sh in res)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    static PileSheet.Content Content(VkProject p, Urim r, PoolCase pc, SheetPick pk)
    {
        int ss = pk.View ?? 25, sp = pk.Detail ?? 50, sx = pk.Section ?? 10;
        var items = new List<Drawing>
        {
            PileSheet.Beside(Gap * 1.5, Section(pc, r, true, ss), Section(pc, r, false, ss)),
            PileSheet.Beside(Gap, Plan(pc, sp), Corner(pc, r, sx), Joint(pc, r, sx)),
        };
        var sch = PileSheet.Schedule(pc.Bars.Select(b => (b, 1)));
        string tt = $"TABELA E HEKURIT – PISHINA {pc.Mark}";
        var t2 = new List<Drawing> { PileSheet.Stack(Gap, DataTable(pc), Blocks.SummaryTable(sch)) };
        if (sch.Rows.Count > 10) { int half = (sch.Rows.Count + 1) / 2; t2.Add(Blocks.BarTable(sch, tt, "pish.", 0, half)); t2.Add(Blocks.BarTable(sch, tt + " (vazhdim)", "pish.", half)); }
        else t2.Add(Blocks.BarTable(sch, tt, "pish."));
        items.Add(PileSheet.Beside(Gap * 1.5, t2.ToArray()));
        return new PileSheet.Content(items, Notes(p, r, pc), $"PISHINA {pc.Mark} – ARMIMI", $"1:{ss}, 1:{sp}, 1:{sx}", pc.Warnings.ToList()) { Key = pc.Mark, Owners = { pc.Mark } };
    }

    // ==================================================================================================================
    // gjeometria e prerjes (x nga faqja e ujit e murit të majtë, z nga faqja e poshtme e fundit), pa shkallë
    // ==================================================================================================================

    sealed class Geo3
    {
        public double L;
        public List<P2> Concrete = new();
        public List<(List<P2> P, string Layer, bool Fill)> Shapes = new();
        public List<(List<P2> P, PitBar B, bool Left)> Lines = new();
        public List<(P2 C, double D, PitBar B, bool Left)> Dots = new();
    }

    static PitBar B(PoolCase pc, string start) => pc.Bars.First(b => b.Name.StartsWith(start));
    /// <summary>Pozicioni i murit me trashësi t (muret e pishinës mund të mos jenë njësoj).</summary>
    static PitBar B(PoolCase pc, string start, double t) => pc.Bars.First(b => b.Name.StartsWith(start) && pc.On(b, t));
    static (double L, double R) Tw(PoolCase pc, bool alongX) => alongX ? (pc.T[0], pc.T[1]) : (pc.T[2], pc.T[3]);

    static Geo3 Build(PoolCase pc, Urim r, bool alongX)
    {
        var g = new Geo3();
        double L = g.L = alongX ? pc.Lx : pc.Ly, hb = pc.Hb, pr = pc.Proj, top = pc.ZWallTop, hc = r.PoolHaunch, kick = r.PoolKicker;
        var (tl, tr) = Tw(pc, alongX); var c = g.Concrete;
        c.Add(new P2(-tl - pr, 0)); c.Add(new P2(L + tr + pr, 0)); c.Add(new P2(L + tr + pr, hb));
        if (pr > 0) c.Add(new P2(L + tr, hb));
        c.Add(new P2(L + tr, top)); c.Add(new P2(L, top)); c.Add(new P2(L, hb + hc)); c.Add(new P2(L - hc, hb));
        c.Add(new P2(hc, hb)); c.Add(new P2(0, hb + hc)); c.Add(new P2(0, top)); c.Add(new P2(-tl, top));
        if (pr > 0) c.Add(new P2(-tl, hb));
        c.Add(new P2(-tl - pr, hb));
        // betoni i varfër dhe çakëlli
        g.Shapes.Add((new List<P2> { new(-tl - pr - 100, -100), new(L + tr + pr + 100, -100), new(L + tr + pr + 100, 0), new(-tl - pr - 100, 0) }, Layers.LeanFill, true));
        // nyja e derdhjes mbi kicker dhe kordoni hidrofil
        foreach (bool left in new[] { true, false })
        {
            double X(double x) => left ? x : L - x; double t = left ? tl : tr;
            g.Shapes.Add((new List<P2> { new(X(-t), hb + kick), new(X(0), hb + kick) }, Layers.Thin, false));
            double xm = -t / 2;
            var strip = new List<P2> { new(X(xm - 10), hb + kick - 12), new(X(xm + 10), hb + kick - 12), new(X(xm + 10), hb + kick + 12), new(X(xm - 10), hb + kick + 12) };
            g.Shapes.Add((strip, Layers.InsulationFill, true));
            // membrana në faqen e ujit
            g.Shapes.Add((new List<P2> { new(X(8), top), new(X(8), hb + hc + 3), new(X(hc + 3), hb + 8), new(X(L / 2), hb + 8) }, Layers.Membrane, false));
        }
        // hekurat e mureve (muri i majtë si në tabelë, i djathti pasqyrë)
        string wallSet = alongX ? "muret e shkurtra" : "muret e gjata";
        var hW = B(pc, "horizontale uji – " + wallSet); var hE = B(pc, "horizontale dheu – " + wallSet);
        var two = B(pc, "2Ø12 në majë – " + (alongX ? "muret e shkurtra" : "muret e gjata"));
        foreach (bool left in new[] { true, false })
        {
            P2 F(P2 q) => left ? q : new P2(L - q.X, q.Y);
            double t = left ? tl : tr; var uTop = B(pc, "U në majë", t);
            foreach (var bar in new[] { B(pc, "vertikale faqja e ujit"), B(pc, "vertikale faqja e dheut", t), uTop, B(pc, "diagonale mur–fund") })
                g.Lines.Add((bar.Path.Select(F).ToList(), bar, left));
            int rows = (int)Math.Floor((pc.H - 50 - 75) / pc.SH + 1e-9) + 1;
            for (int j = 0; j < rows; j++)
            {
                double z = hb + 75 + j * pc.SH;
                if (z < hb + hc + 20) z = hb + hc + 20 + j * 0;
                g.Dots.Add((F(new P2(pc.XHW, z)), pc.DiaH, hW, left));
                g.Dots.Add((F(new P2(pc.XHE(t), z)), pc.DiaH, hE, left));
            }
            double dU = uTop.Dia, zt = uTop.Path[1].Y;
            g.Dots.Add((F(new P2(uTop.Path[2].X - dU / 2 - 7, zt - dU / 2 - 7)), 12, two, left));
            g.Dots.Add((F(new P2(uTop.Path[1].X + dU / 2 + 7, zt - dU / 2 - 7)), 12, two, left));
        }
        // fundi: shufrat gjatë prerjes (vija) dhe ato tërthor (pika)
        string dir = alongX ? "X" : "Y", oth = alongX ? "Y" : "X";
        foreach (var nm in new[] { "fundi poshtë " + dir, "fundi sipër " + dir })
        {
            var bar = B(pc, nm);
            var path = bar.Path;
            // copat: vija e plotë nga skaji në skaj (këmba e dytë pasqyrë e së parës)
            if (bar.Note.Contains("copa")) { P2 Mr(P2 q) => new(L + tr - tl - q.X, q.Y); path = path.Count == 2 ? new List<P2> { path[0], Mr(path[0]) } : new List<P2> { path[0], path[1], Mr(path[1]), Mr(path[0]) }; }
            g.Lines.Add((path, bar, true));
        }
        var bo = B(pc, "fundi poshtë " + oth); var to = B(pc, "fundi sipër " + oth);
        double zbo = alongX ? pc.ZBY : pc.ZBX, zto = alongX ? pc.ZTY : pc.ZTX;
        for (double x = -tl - pr + 50; x <= L + tr + pr - 50 + 1; x += bo.Spacing) g.Dots.Add((new P2(x, zbo), bo.Dia, bo, true));
        for (double x = -tl - pr + 50; x <= L + tr + pr - 50 + 1; x += to.Spacing) g.Dots.Add((new P2(x, zto), to.Dia, to, true));
        // një kalorës në mes
        var ch = B(pc, "kalorës");
        double zc = (alongX ? pc.ZBY : pc.ZBX) + pc.DiaBB / 2 + 6, xc = Math.Min(L * 0.5, 1150) - 125;
        g.Lines.Add((ch.Path.Select(q => new P2(q.X + xc, q.Y + zc)).ToList(), ch, true));
        return g;
    }

    // ---- prerja e poligoneve dhe vijave me një drejtkëndësh
    static List<P2> ClipPoly(List<P2> poly, Box b)
    {
        List<P2> Side(List<P2> pts, Func<P2, bool> inside, Func<P2, P2, P2> cut)
        {
            var res = new List<P2>();
            for (int i = 0; i < pts.Count; i++)
            {
                var p0 = pts[i]; var p1 = pts[(i + 1) % pts.Count];
                bool i0 = inside(p0), i1 = inside(p1);
                if (i0) res.Add(p0);
                if (i0 != i1) res.Add(cut(p0, p1));
            }
            return res;
        }
        P2 AtX(P2 a, P2 c, double x) => a + (c - a) * ((x - a.X) / (c.X - a.X));
        P2 AtY(P2 a, P2 c, double y) => a + (c - a) * ((y - a.Y) / (c.Y - a.Y));
        var r = poly;
        r = Side(r, q => q.X >= b.MinX, (a, c) => AtX(a, c, b.MinX)); if (r.Count == 0) return r;
        r = Side(r, q => q.X <= b.MaxX, (a, c) => AtX(a, c, b.MaxX)); if (r.Count == 0) return r;
        r = Side(r, q => q.Y >= b.MinY, (a, c) => AtY(a, c, b.MinY)); if (r.Count == 0) return r;
        r = Side(r, q => q.Y <= b.MaxY, (a, c) => AtY(a, c, b.MaxY));
        return r;
    }

    static List<List<P2>> ClipLine(List<P2> pts, Box b)
    {
        var res = new List<List<P2>>(); List<P2>? cur = null;
        for (int i = 1; i < pts.Count; i++)
        {
            var p0 = pts[i - 1]; var d = pts[i] - p0;
            double t0 = 0, t1 = 1; bool ok = true;
            void Edge(double pp, double qq) { if (!ok) return; if (Math.Abs(pp) < 1e-12) { if (qq < 0) ok = false; return; } double t = qq / pp; if (pp < 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t); if (t0 > t1) ok = false; }
            Edge(-d.X, p0.X - b.MinX); Edge(d.X, b.MaxX - p0.X); Edge(-d.Y, p0.Y - b.MinY); Edge(d.Y, b.MaxY - p0.Y);
            if (!ok) { cur = null; continue; }
            var a = p0 + d * t0; var c = p0 + d * t1;
            if (cur is null || (cur[^1] - a).Len > 0.5) { cur = new List<P2> { a }; res.Add(cur); }
            cur.Add(c);
            if (t1 < 1) cur = null;
        }
        return res.Where(x => x.Count >= 2).ToList();
    }

    /// <summary>Vizaton gjeometrinë e prerjes në dritaret e dhëna (x0..x1 → zhvendosja në letër), në shkallën 1:s.</summary>
    static void Render(Drawing d, Geo3 g, double k, IEnumerable<(Box W, double Shift)> wins)
    {
        foreach (var (w, sh) in wins)
        {
            P2 M(P2 q) => new((q.X - sh) * k, q.Y * k);
            var cp = ClipPoly(g.Concrete, w);
            if (cp.Count >= 3) { d.Add(new Hatch(cp.Select(M).ToList(), Layers.ConcreteFill)); d.Add(new PLine(cp.Select(M).ToList(), true, Layers.Concrete)); }
            foreach (var (pts, layer, fill) in g.Shapes)
            {
                if (fill) { var cc = ClipPoly(pts, w); if (cc.Count >= 3) d.Add(new Hatch(cc.Select(M).ToList(), layer)); }
                else foreach (var pc in ClipLine(pts, w)) d.Add(new PLine(pc.Select(M).ToList(), false, layer));
            }
            foreach (var (pts, bar, _) in g.Lines)
                foreach (var pc in ClipLine(pts, w)) d.Of(bar.Part, () => d.Add(new PLine(pc.Select(M).ToList(), false, Layers.Bar)));
            foreach (var (c, dia, bar, _) in g.Dots)
                if (c.X >= w.MinX && c.X <= w.MaxX && c.Y >= w.MinY && c.Y <= w.MaxY) d.Of(bar.Part, () => d.Add(new Circle(M(c), Math.Max(0.3, dia / 2 * k), Layers.Bar, true)));
        }
    }

    // ==================================================================================================================
    // prerjet a-a dhe b-b
    // ==================================================================================================================

    static Drawing Section(PoolCase pc, Urim r, bool alongX, int scale)
    {
        var g = Build(pc, r, alongX);
        double k = 1.0 / scale, L = g.L, pr = pc.Proj, hb = pc.Hb, top = pc.ZWallTop;
        var (tl, tr) = Tw(pc, alongX); bool brk = L > 4200; double keep = 1500;
        var d = new Drawing(alongX ? "prerja a-a" : "prerja b-b") { Tag = $"{PoolDesign.Kind}:{pc.Id}@{scale}", Parts = BarFields.Mark(PoolDesign.Kind, pc.Bars) };
        double xa = -tl - pr - 150, xb = L + tr + pr + 150;
        var wins = brk
            ? new List<(Box, double)> { (new Box(xa, -300, keep, top + 10), 0), (new Box(L - keep, -300, xb, top + 10), L - 2 * keep) }
            : new List<(Box, double)> { (new Box(xa, -300, xb, top + 10), 0) };
        Render(d, g, k, wins);
        double X(double x) => !brk || x <= keep ? x : x - (L - 2 * keep);
        P2 M(double x, double z) => new(X(x) * k, z * k);
        if (brk)
        {
            PileSheet.Zig(d, M(keep, -150), M(keep, hb + 120));
        }
        // dheu jashtë mureve (pishina në tokë)
        if (!pc.Suspended)
            foreach (bool left in new[] { true, false })
            {
                double x0 = left ? -tl - pr : L + tr + pr, sg = left ? -1 : 1;
                var g0 = M(x0, top); var g1 = M(x0 + sg * 700, top);
                d.L(g0, g1, Layers.Soil);
                for (double t = 0.6; t < Math.Abs(g1.X - g0.X); t += 1.6) d.L(g0 + new P2(sg * t, 0), g0 + new P2(sg * t - 0.8, -0.8), Layers.Soil);
                d.L(M(left ? -tl : L + tr, top), M(left ? -tl : L + tr, hb), Layers.Membrane);
            }
        // niveli i ujit
        double zw = hb + pc.Hw;
        d.Add(new PLine(new List<P2> { M(60, zw), M(L - 60, zw) }, false, Layers.Hidden));
        // kuotat
        d.LevelMark(M(L + tr + pr + 380, top), $"{Num.Level(pc.ZTop)}  maja e murit", "", false);

        // ---- etiketat
        double ly = 0;
        void Left(P2 at, PitBar b, string s, double z)
        {
            var lt = new P2(M(-tl - pr, 0).X - 9, z);
            d.L(at, lt + new P2(0.4, 0), Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, s, false, 1.8);
        }
        void In(P2 at, PitBar b, string s, double z)
        {
            var lt = new P2(M(Math.Min(L * 0.5, 900) + 0, 0).X, z);
            d.L(at, lt + new P2(-0.4, 0), Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, s, true, 1.8);
        }
        string Ms(PitBar b) => b.Spacing > 0 ? $"Ø{b.Dia:0}/{Num.Cm5(b.Spacing)}" : $"{b.Count}Ø{b.Dia:0}";
        var vW = B(pc, "vertikale faqja e ujit"); var vE = B(pc, "vertikale faqja e dheut", tl); var uT = B(pc, "U në majë", tl); var dg = B(pc, "diagonale mur–fund");
        string wallSet = alongX ? "muret e shkurtra" : "muret e gjata";
        var hW = B(pc, "horizontale uji – " + wallSet); var hE = B(pc, "horizontale dheu – " + wallSet); var two = B(pc, "2Ø12 në majë – " + wallSet);
        double zTop = M(0, top).Y, zB = M(0, hb).Y;
        // muri i djathtë me trashësi tjetër: pozicioni i tij te e njëjta etiketë
        string Rt(string start) => tl == tr ? "" : B(pc, start, tr) is { } q ? $"; djathtas ({q.Nr}) L={Num.Cm(q.Length)}" : "";
        // majtas, jashtë murit: dheu, horizontalet e dheut, U e majës, 2Ø12
        Left(M(vE.Path[2].X, hb + pc.H * 0.62), vE, $"{Ms(vE)} L={Num.Cm(vE.Length)}{Rt("vertikale faqja e dheut")}", zB + (zTop - zB) * 0.62);
        Left(M(pc.XHE(tl), hb + 75 + pc.SH * 2), hE, $"{Ms(hE)} horizontale", zB + (zTop - zB) * 0.36);
        Left(M((uT.Path[1].X + uT.Path[2].X) / 2, uT.Path[1].Y), uT, $"{Ms(uT)} L={Num.Cm(uT.Length)}{Rt("U në majë")}", zTop + 4.5);
        Left(M(two.Path.Count > 0 ? -tl / 2 : 0, top - 120), two, "2Ø12", zTop + 9);
        // brenda pishinës: uji, horizontalet e ujit, diagonalja
        In(M(vW.Path[2].X, hb + pc.H * 0.78), vW, $"{Ms(vW)} L={Num.Cm(vW.Length)}", zB + (zTop - zB) * 0.80);
        In(M(pc.XHW, hb + 75 + pc.SH * 4), hW, $"{Ms(hW)} horizontale", zB + (zTop - zB) * 0.58);
        In(M((dg.Path[1].X + dg.Path[2].X) / 2, (dg.Path[1].Y + dg.Path[2].Y) / 2), dg, $"{Ms(dg)} L={Num.Cm(dg.Length)}", zB + (zTop - zB) * 0.36);
        // fundi: sipër brenda pishinës, poshtë nën betonin e varfër
        string dir = alongX ? "X" : "Y", oth = alongX ? "Y" : "X";
        var bt = B(pc, "fundi sipër " + dir); var bb = B(pc, "fundi poshtë " + dir); var bto = B(pc, "fundi sipër " + oth); var bbo = B(pc, "fundi poshtë " + oth);
        var ch = B(pc, "kalorës");
        double xs = brk ? keep * 0.62 : L * 0.62;
        In(M(xs, bt.Path[1].Y), bt, $"{Ms(bt)} L={Num.Cm(bt.Length)}", zB + (zTop - zB) * 0.16);
        var below = zB - hb * k - 100 * k;
        void Under(P2 at, PitBar b, string s, double dx, double dz)
        {
            var lt = new P2(at.X + dx, below - dz);
            d.L(at, lt + new P2(-0.4, 0), Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, s, true, 1.8);
        }
        Under(M(xs - 250, bb.Path[0].Y), bb, $"{Ms(bb)} L={Num.Cm(bb.Length)}", 3, 4);
        var dotB = g.Dots.Where(x => x.B == bbo && x.C.X > 300 && x.C.X < (brk ? keep : L) - 300).Select(x => x.C).FirstOrDefault();
        Under(M(dotB.X, dotB.Y), bbo, $"{Ms(bbo)} (tërthor)", 3, 9.5);
        var dotT = g.Dots.Where(x => x.B == bto && x.C.X > 700 && x.C.X < (brk ? keep : L) - 300).Select(x => x.C).FirstOrDefault();
        Under(M(dotT.X, dotT.Y), bto, $"{Ms(bto)} (tërthor)", 6, 15);
        var chp = g.Lines.First(x => x.B == ch).P;
        Under(M(chp[3].X, chp[3].Y), ch, "kalorës Ø12, 1 copë/m²", 9, 20.5);
        // niveli i ujit dhe fundi: brenda pishinës te vendi i parë ku nuk prekin etiketat; pishina e ngushtë – jashtë djathtas, me vijë te niveli i tyre
        double xOut = M(L + tr + pr + 380, 0).X;
        void Level(IEnumerable<double> xs, double z, Action<Drawing, P2> mark)
        {
            List<Box> Words(IEnumerable<Prim> l) => l.Select(x => { var b = Box.Empty; if (x is Text or Circle { R: > 1 } or Hatch { Layer: Layers.Text }) x.Extend(ref b); return b; }).Where(b => b.MaxX > b.MinX).ToList();
            var taken = Words(d.Items);
            foreach (bool outside in new[] { false, true })
                foreach (double x in outside ? new[] { 0, 30.0, 42, 54 }.Select(v => xOut + v) : xs.Select(v => M(v, 0).X))
                {
                    var t = new Drawing("kuota"); mark(t, new P2(x, z)); var w = Words(t.Items);
                    if (w.Any(b => taken.Any(o => o.Overlaps(b, 0.2)) || !outside && (b.MinX < M(0, 0).X || b.MaxX > M(L, 0).X))) continue;
                    if (outside) d.L(new P2(xOut - 380 * k + 1, z), new P2(x + 1, z), Layers.Thin);
                    d.Items.AddRange(t.Items); return;
                }
            mark(d, new P2(M(xs.First(), 0).X, z));
        }
        var spots = new[] { 0.72, 0.8, 0.86, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1, 0.05 }.Select(f => L * f).ToList();
        Level(new[] { brk ? keep * 0.55 : L * 0.55 }.Concat(spots), zw * k, (t, q) =>
        {
            t.Add(new Hatch(new List<P2> { q, q + new P2(-0.9, 1.4), q + new P2(0.9, 1.4) }, Layers.Text));
            t.T(q + new P2(1.4, 0.4), 1.8, $"{Num.Level(pc.ZBot + pc.Hw)} niveli i ujit", Layers.Text, HA.Left, VA.Bottom);
        });
        Level(new[] { brk ? L - keep + 650 : L * 0.72 }.Concat(spots), hb * k, (t, q) => t.LevelMark(q, $"{Num.Level(pc.ZBot)}  fundi", "", false));
        // kuotat
        var e = d.Extents;
        double xr = M(L + tr + pr, 0).X + 4;
        d.Add(new Dim(new P2(xr, 0), new P2(xr, hb * k), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(xr, hb * k), new P2(xr, top * k), 0, scale, Layers.Dim));
        double yd = e.MinY - 4;
        d.Add(new Dim(new P2(M(-tl, 0).X, yd), new P2(M(0, 0).X, yd), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(M(0, 0).X, yd), new P2(M(L, 0).X, yd), 0, scale, Layers.Dim, brk ? $"{Num.Cm(L)}" : null));
        d.Add(new Dim(new P2(M(L, 0).X, yd), new P2(M(L + tr, 0).X, yd), 0, scale, Layers.Dim));
        d.T(new P2(M(-tl, 0).X, yd - 4), 1.6, $"kicker {Num.Cm(r.PoolKicker)} cm me kordon hidrofil; pjerrësim {Num.Cm(r.PoolHaunch)}×{Num.Cm(r.PoolHaunch)}; beton i varfër C12/15 10 cm mbi çakëll 15–20 cm",
            Layers.Text, HA.Left, VA.Top);
        var ee = d.Extents;
        d.ViewTitle(new P2(ee.MinX, ee.MaxY + 4), alongX ? $"PRERJA a-a – GJATË PISHINËS {pc.Mark}" : $"PRERJA b-b – TËRTHOR", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>Prerja tërthore b-b 1:25 për redaktorin live.</summary>
    public static Drawing SectionView(PoolCase pc, Urim r) => Section(pc, r, false, 25);
    /// <summary>Skeda "Armimi": të dy prerjet.</summary>
    public static List<(string Title, Drawing D)> BenchViews(PoolCase pc, Urim r, int sc) => new() { ("", Section(pc, r, true, sc)), ("", Section(pc, r, false, sc)) };

    // ==================================================================================================================
    // plani dhe detajet
    // ==================================================================================================================

    static Drawing Plan(PoolCase pc, int scale)
    {
        double k = 1.0 / scale, Lx = pc.Lx, Ly = pc.Ly, t0 = pc.T[0], t1 = pc.T[1], t2 = pc.T[2], t3 = pc.T[3], pr = pc.Proj, hc = 150;
        var d = new Drawing("plani") { Tag = $"{PoolDesign.Kind}:{pc.Id}@{scale}" };
        P2 M(double x, double y) => new(x * k, y * k);
        List<P2> R(double x0, double y0, double x1, double y1) => new() { M(x0, y0), M(x1, y0), M(x1, y1), M(x0, y1) };
        var outer = R(-t0 - pr, -t2 - pr, Lx + t1 + pr, Ly + t3 + pr);
        d.Add(new Hatch(R(-t0, -t2, Lx + t1, Ly + t3), Layers.ConcreteFill));
        var inner = new List<P2> { M(hc, 0), M(Lx - hc, 0), M(Lx, hc), M(Lx, Ly - hc), M(Lx - hc, Ly), M(hc, Ly), M(0, Ly - hc), M(0, hc) };
        d.Add(new Hatch(inner, Layers.PlanPool));
        d.Add(new PLine(R(-t0, -t2, Lx + t1, Ly + t3), true, Layers.Concrete));
        if (pr > 0) d.Add(new PLine(outer, true, Layers.Concrete));
        d.Add(new PLine(inner, true, Layers.Concrete));
        d.T(M(Lx / 2, Ly * 0.62), 2.2, $"PISHINA {pc.Mark}", Layers.Text, HA.Center, VA.Bottom, 0, true);
        d.T(M(Lx / 2, Ly * 0.62) + new P2(0, -1.0), 1.8, $"fundi {Num.Level(pc.ZBot)}, h = {Num.Cm(pc.Hb)}; uji {Num.Level(pc.ZBot + pc.Hw)}", Layers.Text, HA.Center, VA.Top);
        // shufrat përfaqësuese të fundit (poshtë)
        var bx = B(pc, "fundi poshtë X"); var by = B(pc, "fundi poshtë Y");
        d.L(M(-t0 - pr + 50, Ly * 0.3), M(Lx + t1 + pr - 50, Ly * 0.3), Layers.Bar);
        PileSheet.Tag(d, M(Lx * 0.55, Ly * 0.3) + new P2(0, 1.6), bx.Nr, $"{bx.Count}Ø{bx.Dia:0}/{Num.Cm5(bx.Spacing)} L={Num.Cm(bx.Length)} poshtë", true, 1.8);
        d.L(M(Lx * 0.18, -t2 - pr + 50), M(Lx * 0.18, Ly + t3 + pr - 50), Layers.Bar);
        PileSheet.Tag(d, M(Lx * 0.18, Ly * 0.8) + new P2(0.8, 0), by.Nr, $"{by.Count}Ø{by.Dia:0}/{Num.Cm5(by.Spacing)} L={Num.Cm(by.Length)}", true, 1.8);
        // prerjet dhe detaji
        PileSheet.Cut(d, M(-t0 - pr - 1000, Ly * 0.5), M(Lx + t1 + pr + 1000, Ly * 0.5), new P2(0, 1), "a");
        PileSheet.Cut(d, M(Lx * 0.7, -t2 - pr - 1000), M(Lx * 0.7, Ly + t3 + pr + 450), new P2(-1, 0), "b");
        d.Add(new Circle(M(0, Ly), 600 * k, Layers.Thin));
        d.T(M(0, Ly) + new P2(-600 * k - 0.8, 600 * k * 0.7), 2.2, "D1", Layers.Title, HA.Right, VA.Bottom, 0, true);
        // kuotat
        double yd = M(0, -t2 - pr).Y - 6;
        d.Add(new Dim(new P2(M(-t0, 0).X, yd), new P2(M(0, 0).X, yd), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(M(0, 0).X, yd), new P2(M(Lx, 0).X, yd), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(M(Lx, 0).X, yd), new P2(M(Lx + t1, 0).X, yd), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(M(-t0, 0).X, yd - 5), new P2(M(Lx + t1, 0).X, yd - 5), 0, scale, Layers.Dim));
        double xd = M(Lx + t1 + pr, 0).X + 6;
        d.Add(new Dim(new P2(xd, M(0, Ly).Y), new P2(xd, M(0, 0).Y), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(xd + 5, M(0, Ly + t3).Y), new P2(xd + 5, M(0, -t2).Y), 0, scale, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "PLANI I FUNDIT TË PISHINËS", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>D1: qoshja e mureve në plan – horizontalet e të dy faqeve, U-të horizontale me këmbët l0 dhe diagonalja në pjerrësim.</summary>
    static Drawing Corner(PoolCase pc, Urim r, int scale)
    {
        double k = 1.0 / scale, ta = pc.T[3], tb = pc.T[0], hc = r.PoolHaunch, ext = 750;
        var d = new Drawing("detaji D1") { Tag = $"{PoolDesign.Kind}:{pc.Id}@{scale}" };
        P2 M(double x, double y) => new(x * k, y * k);
        // qoshja e brendshme në (0,0); muri A gjatë x (y ∈ [−ta, 0]), muri B gjatë y (x ∈ [−tb, 0]); uji në x > 0, y > 0
        var poly = new List<P2> { M(-tb, -ta), M(ext, -ta), M(ext, 0), M(hc, 0), M(0, hc), M(0, ext), M(-tb, ext) };
        d.Add(new Hatch(poly, Layers.ConcreteFill));
        d.Add(new PLine(poly, true, Layers.Concrete));
        PileSheet.Zig(d, M(ext, -ta - 60), M(ext, 60));
        PileSheet.Zig(d, M(-tb - 60, ext), M(60, ext));
        // membrana në faqen e ujit
        d.Add(new PLine(new List<P2> { M(ext, 8), M(hc + 3, 8), M(8, hc + 3), M(8, ext) }, false, Layers.Membrane));
        var hWA = B(pc, "horizontale uji – muret e gjata"); var hEA = B(pc, "horizontale dheu – muret e gjata");
        var hWB = B(pc, "horizontale uji – muret e shkurtra"); var hEB = B(pc, "horizontale dheu – muret e shkurtra");
        var u = B(pc, "U horizontale", ta); var dg = B(pc, "diagonale te qoshet"); var vW = B(pc, "vertikale faqja e ujit"); var vE = B(pc, "vertikale faqja e dheut", tb);
        double yw = pc.XHW, ye = pc.XHE(ta), xe = pc.XHE(tb), dh = pc.DiaH;
        void Ln(params P2[] q) => d.Add(new PLine(q.ToList(), false, Layers.Bar));
        // horizontalet (A gjatë x, B gjatë y): të ujit mbarojnë te mbulesa e murit tjetër, të dheut kthejnë qoshen me U
        Ln(M(pc.CW, yw), M(ext, yw)); Ln(M(-tb + pc.CE, ye), M(ext, ye));
        Ln(M(yw, pc.CW), M(yw, ext)); Ln(M(xe, -ta + pc.CE), M(xe, ext));
        // U-të: këmbët pranë horizontaleve, kthesa brenda murit tjetër
        double leg = u.Path[0].X, o = 16;
        double xb = -tb + pc.CE + dh + o, yb = -ta + pc.CE + dh + o;
        Ln(M(xb + leg, yw - o), M(xb, yw - o), M(xb, ye + o), M(xb + leg, ye + o));
        Ln(M(yw - o, yb + leg), M(yw - o, yb), M(xe + o, yb), M(xe + o, yb + leg));
        // shufra e pjerrësimit (e përkulur, këmbët ≥ lbd)
        Ln(dg.Path.Select(q => M(q.X, q.Y)).ToArray());
        var a0 = dg.Path[1]; var a1 = dg.Path[2];
        // vertikalet si pika
        double R(double dia) => Math.Max(0.35, dia / 2 * k);
        for (double s = pc.CW + 60; s < ext - 40; s += pc.SVW) { d.Add(new Circle(M(s, pc.XVW), R(pc.DiaVW), Layers.Bar, true)); d.Add(new Circle(M(pc.XVW, s), R(pc.DiaVW), Layers.Bar, true)); }
        for (double s = -tb + pc.CE + 40; s < ext - 40; s += pc.SVE) d.Add(new Circle(M(s, pc.XVE(ta)), R(pc.DiaVE), Layers.Bar, true));
        for (double s = -ta + pc.CE + 40 + pc.SVE; s < ext - 40; s += pc.SVE) d.Add(new Circle(M(pc.XVE(tb), s), R(pc.DiaVE), Layers.Bar, true));
        string Ms(PitBar b) => $"Ø{b.Dia:0}/{Num.Cm5(b.Spacing)}";
        // etiketat: horizontalet në skajet e ndërprerjeve, të tjerat në një kolonë brenda pishinës
        PileSheet.Tag(d, M(ext, yw) + new P2(1.5, 0), hWA.Nr, $"{Ms(hWA)} uji", true, 1.8);
        PileSheet.Tag(d, M(ext, ye) + new P2(1.5, 0), hEA.Nr, $"{Ms(hEA)} dheu", true, 1.8);
        var tw = M(yw, ext) + new P2(0, 2.5); d.L(M(yw, ext), tw, Layers.Thin);
        PileSheet.Tag(d, tw, hWB.Nr, $"{Ms(hWB)} uji", true, 1.8);
        var te = M(xe, ext) + new P2(0, 6.5); d.L(M(xe, ext), te, Layers.Thin);
        PileSheet.Tag(d, te, hEB.Nr, $"{Ms(hEB)} dheu", false, 1.8);
        double xt = M(ext * 0.36, 0).X;
        void Col(P2 at, double yt, PitBar b, string s) { var lt = new P2(xt, M(0, yt).Y); d.L(at, lt + new P2(-0.4, 0), Layers.Thin); PileSheet.Tag(d, lt, b.Nr, s, true, 1.8); }
        var dm = (a0 + a1) / 2;
        Col(M(dm.X, dm.Y), ext * 0.56, dg, $"{Ms(dg)} L={Num.Cm(dg.Length)} pjerrësimi");
        Col(M(xb + leg * 0.8, yw - o), ext * 0.40, u, $"U {Ms(u)}, këmbët {Num.Cm(leg)}");
        Col(M(ext * 0.72, pc.XVW), ext * 0.24, vW, $"{Ms(vW)} vertikale uji");
        d.T(M(ext * 0.36, ext * 0.72), 1.6, $"pjerrësim {Num.Cm(hc)}×{Num.Cm(hc)} cm", Layers.Text, HA.Left, VA.Middle);
        d.L(M(hc * 0.55, hc * 0.55), M(ext * 0.36, ext * 0.72) + new P2(-0.4, 0), Layers.Thin);
        var ve = M(pc.XVE(tb), ext * 0.55); var vt = ve + new P2(-6, 0);
        d.L(ve, vt + new P2(0.4, 0), Layers.Thin);
        PileSheet.Tag(d, vt, vE.Nr, $"{Ms(vE)}", false, 1.8);
        // kuotat
        d.Add(new Dim(M(-tb, -ta - 120) + new P2(0, -3), M(0, -ta - 120) + new P2(0, -3), 0, scale, Layers.Dim));
        d.Add(new Dim(M(0, -ta - 120) + new P2(0, -3), M(hc, -ta - 120) + new P2(0, -3), 0, scale, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "DETAJI D1 – QOSHJA E MUREVE (PLAN)", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>D2: nyja mur–fund – fitilat L, rrjeta e sipërme me këmbë lart, diagonalja, kicker-i me kordonin, membrana.</summary>
    static Drawing Joint(PoolCase pc, Urim r, int scale)
    {
        var g = Build(pc, r, true);
        double k = 1.0 / scale, tw = pc.T[0], hb = pc.Hb;
        var w = new Box(-tw - pc.Proj - 120, -150, 600, hb + 560);
        var d = new Drawing("detaji D2") { Tag = $"{PoolDesign.Kind}:{pc.Id}@{scale}" };
        Render(d, g, k, new[] { (w, w.MinX * 0) });
        P2 M(double x, double z) => new(x * k, z * k);
        PileSheet.Zig(d, M(w.MaxX, -120), M(w.MaxX, hb + 60));
        PileSheet.Zig(d, M(-tw - 60, w.MaxY), M(60, w.MaxY));
        void T(P2 at, P2 lt, PitBar b, string s, bool right) { d.L(at, lt, Layers.Thin); PileSheet.Tag(d, lt, b.Nr, s, right, 1.8); }
        var vW = B(pc, "vertikale faqja e ujit"); var vE = B(pc, "vertikale faqja e dheut", tw); var dg = B(pc, "diagonale mur–fund");
        var bt = B(pc, "fundi sipër X"); var bb = B(pc, "fundi poshtë X");
        T(M(vW.Path[2].X, hb + 360), M(vW.Path[2].X, hb + 360) + new P2(12, 3), vW, $"Ø{vW.Dia:0}/{Num.Cm5(vW.Spacing)} fitil L, këmba {Num.Cm(vW.Path[0].X - vW.Path[1].X)}", true);
        T(M(vE.Path[2].X, hb + 430), M(vE.Path[2].X, hb + 430) + new P2(-8, 0), vE, $"Ø{vE.Dia:0}/{Num.Cm5(vE.Spacing)}", false);
        var dm = (dg.Path[1] + dg.Path[2]) / 2;
        T(M(dm.X, dm.Y), M(dm.X, dm.Y) + new P2(16, 12), dg, $"Ø{dg.Dia:0}/{Num.Cm5(dg.Spacing)} L={Num.Cm(dg.Length)}", true);
        T(M(330, bt.Path[1].Y), M(330, bt.Path[1].Y) + new P2(2, 7), bt, $"Ø{bt.Dia:0}/{Num.Cm5(bt.Spacing)}", true);
        T(M(400, bb.Path[0].Y), M(400, bb.Path[0].Y) + new P2(3, -8), bb, $"Ø{bb.Dia:0}/{Num.Cm5(bb.Spacing)}", true);
        var kp = M(-tw / 2, hb + r.PoolKicker); var kt = new P2(M(-tw - pc.Proj, 0).X - 4, kp.Y + 3);
        d.L(kp, kt + new P2(0.4, 0), Layers.Thin);
        d.T(kt, 1.6, "kordon hidrofil mbi kicker", Layers.Text, HA.Right, VA.Middle);
        var mp = M(8, hb + 520); var mt = mp + new P2(10, -1);
        d.L(mp, mt + new P2(-0.4, 0), Layers.Thin);
        d.T(mt, 1.6, "membranë çimentoje 2–3 mm + pllaka", Layers.Text, HA.Left, VA.Middle);
        d.T(M(-tw - pc.Proj - 100, -140) + new P2(0, -1), 1.5, $"c = {pc.CW:0} (uji), {pc.CE:0} (dheu), {pc.CB:0} (poshtë) mm", Layers.Text, HA.Left, VA.Top);
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "DETAJI D2 – NYJA MUR–FUND", $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // tabela dhe shënimet
    // ==================================================================================================================

    static Drawing DataTable(PoolCase pc)
    {
        string[] head = { "Elementi", "Rasti", "MEd", "VEd/VRd", "As nev.", "As,min", "Hekuri", "wk / wk1", "" };
        double[] w = { 30, 40, 11, 14, 13, 13, 17, 22, 5 };
        string ok(bool b) => b ? "✓" : "✗";
        var rows = new List<string[]>();
        if (!pc.Suspended)
            rows.Add(new[] { "Muri, faqja e dheut", "A: bosh + dhé + q", Num.F(pc.MA, "0.0"), Num.F(pc.VA / pc.VRdc, "0.00"), $"{pc.AsReqE:0}", $"{pc.AsMinWall:0}",
                             $"Ø{pc.DiaVE:0}/{Num.Cm5(pc.SVE)}", $"{pc.WkFlexE:0.00} / {pc.Wk1:0.00}", ok(pc.WkFlexE <= pc.Wk1 + 1e-6) });
        rows.Add(new[] { "Muri, faqja e ujit", "B: plot, pa dhé", Num.F(pc.MB, "0.0"), Num.F(pc.VB / pc.VRdc, "0.00"), $"{pc.AsReqW:0}", $"{pc.AsMinWall:0}",
                         $"Ø{pc.DiaVW:0}/{Num.Cm5(pc.SVW)}", $"{pc.WkFlexW:0.00} / {pc.Wk1:0.00}", ok(pc.WkFlexW <= pc.Wk1 + 1e-6) });
        rows.Add(new[] { "Horizontalet", "pengimi i bazës", "–", "–", "–", $"{pc.AsMinWall:0}", $"Ø{pc.DiaH:0}/{Num.Cm5(pc.SH)}", $"{pc.WkRestraint:0.00} / {pc.Wk1:0.00}",
                         ok(pc.WkRestraint <= pc.Wk1 + 1e-6) });
        rows.Add(new[] { "Fundi poshtë", "A (brezi te muret)", Num.F(pc.MA, "0.0"), "–", "–", $"{pc.AsMinBot:0}", $"Ø{pc.DiaBB:0}/{Num.Cm5(pc.SBB)}", "–", ok(true) });
        rows.Add(new[] { "Fundi sipër", "B (brezi te muret)", Num.F(pc.MB, "0.0"), "–", "–", $"{pc.AsMinBot:0}", $"Ø{pc.DiaBT:0}/{Num.Cm5(pc.SBT)}", "–", ok(true) });
        if (!double.IsNaN(pc.Upl))
            rows.Add(new[] { "Ngritja (UPL)", "D: bosh + ujë nëntokësor", "–", "–", "–", "–", $"{pc.Upl:0} ≤ {0.9 * pc.Stb:0} kN", "–", ok(pc.Upl <= 0.9 * pc.Stb + 0.5) });
        return Blocks.Table($"TË DHËNAT E PROJEKTIMIT (EN 1992-3 klasa 1; M kNm/m, As mm²/m, wk mm)", head, w, rows);
    }

    static List<string> Notes(VkProject p, Urim r, PoolCase pc) => new List<string>
    {
        $"Betoni C30/37 XD2 (faqja e ujit) / XC2 (dheu), w/c ≤ 0.50, çimento ≥ 320 kg/m³, kujdesja ≥ 7 ditë; çeliku {p.Info.Steel}. Gjatësitë në cm, kuotat në m.",
        $"Mbulesa: faqja e ujit {pc.CW / 10:0} cm, faqja e dheut {pc.CE / 10:0.#} cm, fundi poshtë {pc.CB / 10:0} cm (mbi beton të varfër). Horizontalet në shtresën e jashtme.",
        $"Papërshkueshmëria EN 1992-3 klasa {r.PoolTightness}: wk1 = {pc.Wk1:0.00} mm; hekuri në çdo faqe ≥ kc·k·fctm·(h/2)/fyk (EC2 7.3.2), hapi ≤ {r.PoolMaxSpacing / 10:0} cm. Pa nyje lëvizjeje.",
        $"Rastet: A – bosh me dhé (K0 = {r.SoilK0:0.0}, γ = {r.SoilGamma:0} kN/m³, q = {r.PoolSurcharge:0} kN/m²); B – plot pa dhé (prova e mbushjes); faktori 1.35.",
        $"Nyja mur–fund: kicker {r.PoolKicker / 10:0} cm i derdhur me fundin, kordon hidrofil (bentonit/gomë 20×25) në mes, ≥ 75 mm beton nga çdo faqe; muret brenda 7–10 ditësh.",
        "Fitilat L: vertikalet e të dy faqeve me këmbë në rrjetën e poshtme ≥ lbd; rrjeta e sipërme e fundit me këmbë lart te faqja e jashtme ≥ lbd; diagonale në pjerrësimet 15×15.",
        "Qoshet e mureve: U horizontale në të dy faqet me këmbët 60Ø dhe diagonale në faqen e brendshme (EC2 Aneksi J). Maja: U + 2Ø12. Lidhëset vetëm të mbyllura (kalorës).",
        "Vrimat (skimer, dritat, hyrjet) me tuba me flanxhë të derdhura në vend: shufrat e ndërprera zëvendësohen në çdo anë (min 2Ø12) + 2Ø12 diagonale L = 100 cm në qoshe.",
        "Hidroizolimi: membranë çimentoje fleksibile 2–3 mm me rrjetë në qoshe + pllaka. Nën fund: beton i varfër 10 cm, çakëll kullues 15–20 cm me gjeotekstil, drenazh perimetral.",
        pc.Ts.Count > 1 ? $"Muret nuk kanë të njëjtën trashësi ({pc.TText} cm): pozicionet «muri …» në tabelë u takojnë mureve me atë trashësi; rrjeta është e njëjtë." : "",
        "Prova e mbushjes para mbushjes së dheut: mbushje deri në nivelin e tejderdhjes, 7 ditë stabilizim + 7 ditë provë; ulja ≤ min(Hw/500, 10 mm).",
    }.Where(x => x.Length > 0).ToList();
}
