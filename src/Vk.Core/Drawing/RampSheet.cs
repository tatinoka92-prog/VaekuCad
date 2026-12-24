using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e rampave K-RA (docs/RAMPAT_MODELET.md §10, me ngjyrat VAEKU):
/// - prerja gjatësore a-a 1:50 sipas aksit: betoni (radieri/soleta te skajet), gjatësoret me gjunjët dhe bashkimet, tërthoret si
///   pika, gjatësoret e shpalosura jashtë prerjes me brinjët dhe "(n) nØd/s L=", kuotat, pjerrësia; plani 1:100 nën të;
/// - prerja tërthore b-b 1:20 me muret anësore, tërthoret me këmbët në mur dhe gjatësoret si pika;
/// - detajet 1:20 të skajeve (gjuri te radieri/soleta, skaji i lirë me U dhe 2Ø12);
/// - tabela e të dhënave, TABELA E HEKURIT, përmbledhja; shënimet në shiritin e titullit.
/// </summary>
public static class RampSheet
{
    const double Gap = PileSheet.Gap;

    public static List<Sheet> All(VkProject p, Urim r, List<RampCase> cases, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var res = cases.SelectMany(rc => PileSheet.Pack(new List<RampCase> { rc }, (part, pk) => Content(p, r, part[0], pk), next, x => (opt ?? SheetOptions.Auto).For("K-RA", x.Mark))).Select(x => x.Sheet).ToList();
        foreach (var sh in res)
        {
            opt?.Apply(sh);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    static PileSheet.Content Content(VkProject p, Urim r, RampCase rc, SheetPick pk)
    {
        int sl = pk.View ?? 50, sp = pk.Detail ?? 100, sx = pk.Section ?? 20;
        var items = new List<Drawing>
        {
            PileSheet.Stack(Gap, Long(rc, r, sl, null), Plan(rc, sp)),
            PileSheet.Beside(Gap * 1.5, Cross(rc, r, sx), Detail(rc, r, false, sx), Detail(rc, r, true, sx)),
        };
        var sch = PileSheet.Schedule(rc.Bars.Select(b => (b, 1)));
        string tt = $"TABELA E HEKURIT – RAMPA {rc.Mark}";
        var t2 = new List<Drawing> { PileSheet.Stack(Gap, DataTable(rc), Blocks.SummaryTable(sch)) };
        if (sch.Rows.Count > 10) { int half = (sch.Rows.Count + 1) / 2; t2.Add(Blocks.BarTable(sch, tt, "rampë", 0, half)); t2.Add(Blocks.BarTable(sch, tt + " (vazhdim)", "rampë", half)); }
        else t2.Add(Blocks.BarTable(sch, tt, "rampë"));
        items.Add(PileSheet.Beside(Gap * 1.5, t2.ToArray()));
        return new PileSheet.Content(items, Notes(p, r, rc), $"RAMPA {rc.Mark} – ARMIMI", $"1:{sl}, 1:{sp}, 1:{sx}", rc.Warnings.ToList()) { Key = rc.Mark, Owners = { rc.Mark } };
    }

    // ==================================================================================================================
    // gjeometria e prerjes gjatësore (s, z): s horizontale nga skaji i poshtëm, z nga kuota e poshtme
    // ==================================================================================================================

    sealed class LongGeo
    {
        public List<P2> Concrete = new();
        public List<(PitBar B, List<P2> P)> Lines = new();
        public List<(P2 C, double D, PitBar B)> Dots = new();
        public double SMin, SMax;
    }

    static LongGeo Geo2(RampCase rc)
    {
        var g = new LongGeo();
        double i = rc.I, hv = rc.Hv, Lh = rc.Lh, Dz = rc.Dz, stub = 1200;
        var poly = g.Concrete;
        double sR0 = Math.Max(rc.RaftS0, -1500), sR1 = rc.RaftS1;
        switch (rc.EndLo)
        {
            case RampEnd.Thick: poly.Add(new P2(sR0, 0)); poly.Add(new P2(0, 0)); break;
            case RampEnd.Slab: poly.Add(new P2(-stub, 0)); poly.Add(new P2(0, 0)); break;
            default: poly.Add(new P2(0, 0)); break;
        }
        poly.Add(new P2(Lh, Dz));
        if (rc.EndHi is RampEnd.Slab or RampEnd.Thick)
        {
            poly.Add(new P2(Lh + stub, Dz)); poly.Add(new P2(Lh + stub, Dz - rc.THi));
            double sm = (Dz - rc.THi + hv) / i;
            if (sm >= Lh) poly.Add(new P2(Math.Min(sm, Lh + stub), Dz - rc.THi));
            else { poly.Add(new P2(Lh, Dz - rc.THi)); poly.Add(new P2(Lh, Dz - hv)); }
        }
        else poly.Add(new P2(Lh, Dz - hv));
        switch (rc.EndLo)
        {
            case RampEnd.Thick:
            {
                double sm = hv / i;
                if (sR1 >= sm) { poly.Add(new P2(sm, 0)); poly.Add(new P2(sR1, 0)); }
                else poly.Add(new P2(sR1, i * sR1 - hv));
                poly.Add(new P2(sR1, -rc.TLo)); poly.Add(new P2(sR0, -rc.TLo));
                break;
            }
            case RampEnd.Slab:
            {
                double sm = (hv - rc.TLo) / i;
                if (sm >= 0) poly.Add(new P2(sm, -rc.TLo));
                else { poly.Add(new P2(0, -hv)); poly.Add(new P2(0, -rc.TLo)); }
                poly.Add(new P2(-stub, -rc.TLo));
                break;
            }
            default: poly.Add(new P2(0, -hv)); break;
        }
        g.SMin = poly.Min(q => q.X); g.SMax = poly.Max(q => q.X);
        // shufrat: gjatësoret (vija), tërthoret (pika te shtresat e tyre)
        for (int k = 0; k < rc.Bars.Count; k++)
        {
            var b = rc.Bars[k];
            if (!rc.CrossBars.Contains(k)) { g.Lines.Add((b, b.Path)); continue; }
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
            bool top = b.Path.Count > 2;
            double zLay = top ? b.Path[1].Y : b.Path[0].Y;        // nga faqja e poshtme e pllakës
            var ln = RampDesign.Layer(rc, rc.H - zLay);
            int n = b.Count;
            var rg = rc.CrossRange.TryGetValue(k, out var rr) ? rr : (30.0, rc.Ls - 30);
            for (int j = 0; j < n; j++)
            {
                double t = rg.Item1 + j * b.Spacing; if (t > rg.Item2 + 1) break;
                var q = ln.P + ln.U * t;
                g.Dots.Add((q, b.Dia, b));
            }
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
        var d = new Drawing("prerja a-a") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}" };
        P2 M(P2 q) => new((q.X - a) * k, q.Y * k);
        var cp = ClipX(g.Concrete, a, b).Select(M).ToList();
        cp = Geo.Clean(cp, 0.01);
        d.Add(new Hatch(cp, Layers.ConcreteFill));
        d.Add(new PLine(cp, true, Layers.Concrete));
        // prerjet e cungjeve
        var ext = Geo.BoundsOf(cp);
        foreach (double x in new[] { a, b })
        {
            var ys = cp.Where(q => Math.Abs(q.X - (x - a) * k) < 0.01).Select(q => q.Y).ToList();
            if (ys.Count >= 2 && (win is not null || x == g.SMin && rc.EndLo is RampEnd.Thick or RampEnd.Slab || x == g.SMax && rc.EndHi is RampEnd.Slab or RampEnd.Thick))
                PileSheet.Zig(d, new P2((x - a) * k, ys.Min() - 1.2), new P2((x - a) * k, ys.Max() + 1.2));
        }
        if (rc.EndLo == RampEnd.Thick && rc.RaftS1 < rc.Lh && rc.RaftS1 <= b && rc.RaftS1 >= a)
            d.T(M(new P2((rc.Hv / rc.I + rc.RaftS1) / 2, -rc.TLo / 2)), 1.6, "radieri", Layers.Text, HA.Center, VA.Middle);
        // hekurat
        foreach (var (bar, path) in g.Lines)
            foreach (var piece in ClipLine(path, a, b)) d.Add(new PLine(piece.Select(M).ToList(), false, Layers.Bar));
        double R(double dia) => Math.Max(0.3, dia / 2 * k);
        foreach (var (c, dia, _) in g.Dots.Where(x => x.C.X >= a && x.C.X <= b)) d.Add(new Circle(M(c), R(dia), Layers.Bar, true));
        var nrm = new P2(-rc.SinA, rc.CosA);     // pingul me pjerrësinë, lart
        if (win is null)
        {
            // etiketat e tërthoreve (pika): poshtë në hapësirën nën pllakë, sipër mbi pllakë (skajet e lira – te detaji 2)
            foreach (var grp in g.Dots.Where(x => !x.B.Name.StartsWith("2Ø12")).GroupBy(x => x.B.Nr))
            {
                var bar = grp.First().B;
                bool topDot = bar.Path.Count > 2;
                var list = grp.ToList();
                var pick = list[Math.Min(list.Count - 1, (int)(list.Count * (topDot ? 0.62 : 0.55)))];
                var at = M(pick.C);
                double off = (topDot ? rc.H - (rc.H - pick.C.Y + rc.I * pick.C.X) : rc.H) * k;
                // teksti horizontal: sipër mbi pllakë aq sa të mos e presë pjerrësia (≈ 35 mm tekst)
                var lt = at + (topDot ? nrm * (6 + off + 35 * rc.I) : new P2(2, -7));
                d.L(at, lt, Layers.Thin);
                PileSheet.Tag(d, lt, bar.Nr, $"Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)} tërthore", true, 1.8);
            }
            // gjatësoret: etiketa gjatë shufrës (sipër mbi pllakë, poshtë nën të), copat në vende të ndryshme
            var ua0 = new P2(rc.CosA, rc.SinA);
            foreach (var (bar, path) in g.Lines.Where(x => !x.B.Name.StartsWith("U ") && !x.B.Name.StartsWith("kapëse")))
            {
                bool top = bar.Name.StartsWith("sipër") || bar.Name.StartsWith("kryesoret sipër");
                double t = top ? 0.5 : 0.8;
                var p0 = path[0]; var p1 = path[^1];
                var q = M(p0 + (p1 - p0) * t);
                var lt = q + nrm * (top ? 5.5 : -5.5);
                d.L(q, lt, Layers.Thin);
                string str = $"{bar.Count}Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)} L={Num.Cm(bar.Length)}";
                var tx = d.T(lt + nrm * (top ? 0.4 : -0.4) + ua0 * 2.6, 1.9, str, Layers.Bar, HA.Left, top ? VA.Bottom : VA.Top, Math.Atan(rc.I));
                d.Bubble(lt + ua0 * 0.4 + nrm * (top ? 1.6 : -1.6), bar.Nr, 1.8);
            }
            // pjerrësia, kuotat dhe dimensionet
            var mid = M(new P2(rc.Lh * 0.5, rc.Dz * 0.5)) + nrm * 3.0;
            double ang = Math.Atan(rc.I);
            d.T(mid, 2.4, $"i = {rc.I * 100:0.#} %", Layers.Text, HA.Center, VA.Bottom, ang, true);
            var ua = new P2(Math.Cos(ang), Math.Sin(ang));
            var a0 = mid + nrm * 4.4 + ua * 12; var a1 = mid + nrm * 4.4 - ua * 12;
            d.L(a0, a1, Layers.Text);
            d.Add(new Hatch(new List<P2> { a1, a1 + ua * 2 + ua.Perp * 0.7, a1 + ua * 2 - ua.Perp * 0.7 }, Layers.Text));
            d.LevelMark(M(new P2(rc.EndLo == RampEnd.Free ? 300 : -600, 0)), $"{Num.Level(rc.ZBot)}  {rc.LoName}", "", false);
            d.LevelMark(M(new P2(rc.Lh - 300, rc.Dz)), $"{Num.Level(rc.ZTop)}  {rc.HiName}", "", true);
            var e = d.Extents;
            double yD = e.MinY - 6;
            d.Add(new Dim(new P2(M(new P2(0, 0)).X, yD), new P2(M(new P2(rc.Lh, 0)).X, yD), 0, scale, Layers.Dim, $"Lh = {Num.Cm(rc.Lh)}"));
            double xV = e.MaxX + 5;
            d.Add(new Dim(new P2(xV, M(new P2(0, rc.Dz)).Y), new P2(xV, M(new P2(0, 0)).Y), 0, scale, Layers.Dim, $"Δz = {Num.Cm(rc.Dz)}"));
            var ee = d.Extents;
            d.ViewTitle(new P2(ee.MinX, ee.MaxY + 4), $"PRERJA a-a – GJATË RAMPËS {rc.Mark}", $"SH. 1:{scale}");
        }
        return d;
    }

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
            ? (rc.Lh - 1800, rc.Lh + (end == RampEnd.Free ? 300 : 1000))
            : (end == RampEnd.Free ? -300 : -1000, Math.Max(1800, end == RampEnd.Thick ? rc.Hv / rc.I + 500 : 1200));
        var d = Long(rc, r, sc, win);
        var g = Geo2(rc);
        P2 M(P2 q) => new((q.X - win.A) * k, q.Y * k);
        // flluskat e shufrave të dukshme
        int side = 0;
        var seen = new HashSet<int>();
        foreach (var (bar, path) in g.Lines)
            foreach (var piece in ClipLine(path, win.A, win.B))
            {
                if (!seen.Add(bar.Nr) || RampDesignLen(piece) < 300) continue;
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
                var at = M(mq);
                var lt = at + new P2(side++ % 2 == 0 ? -4 : 4, up ? 7 : -7);
                d.L(at, lt, Layers.Thin);
                d.Bubble(lt, bar.Nr, 1.8);
            }
        foreach (var grp in g.Dots.Where(x => x.C.X > win.A + 200 && x.C.X < win.B - 200).GroupBy(x => x.B.Nr))
        {
            var c0 = grp.First();
            if (c0.B.Name.StartsWith("2Ø12"))
            {
                var lo = grp.OrderBy(x => x.C.Y).First();
                var a2 = M(lo.C); var l2 = a2 + new P2(hi ? -3 : 3, -14);
                d.L(a2, l2, Layers.Thin);
                PileSheet.Tag(d, l2, c0.B.Nr, "2Ø12 (sipër + poshtë)", !hi, 1.8);
                continue;
            }
            var at = M(c0.C);
            bool topDot = c0.B.Path.Count > 2;
            var lt = at + new P2(3, topDot ? 6 : -6);
            d.L(at, lt, Layers.Thin);
            d.Bubble(lt, c0.B.Nr, 1.8);
        }
        // shënimi i ankorimit / kryqëzimit
        string what = end switch
        {
            RampEnd.Thick => $"gjatësoret futen drejt në {rc.LoName} ≥ lbd",
            RampEnd.Slab => rc.KneeDeg > 6 ? "faqja konkave: kryqëzim ≥ max(lbd, 40Ø); konvekse e përkulur" : "Δα ≤ 6°: shufrat ndjekin thyerjen + kapëse U Ø8/20",
            RampEnd.Free => "skaj i lirë: U me këmbë ≥ 2h + 2Ø12 (EC2 9.3.1.4)",
            _ => "mbështetje: shufrat ankorohen në tra/mur ≥ lbd",
        };
        var e = d.Extents;
        d.T(new P2(e.MinX, e.MinY - 3), 1.7, what, Layers.Text, HA.Left, VA.Top);
        var ee = d.Extents;
        string title = hi ? (end == RampEnd.Free ? "DETAJI 2 – SKAJI I SIPËRM I LIRË" : "DETAJI 2 – GJURI SIPËR")
                          : end switch { RampEnd.Thick => "DETAJI 1 – GJURI TE RADIERI", RampEnd.Free => "DETAJI 1 – SKAJI I POSHTËM I LIRË", _ => "DETAJI 1 – GJURI POSHTË" };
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
        var d = new Drawing("prerja b-b") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}" };
        P2 M(double t, double z) => new(t * k, z * k);
        var slab = new List<P2> { M(0, 0), M(B, 0), M(B, h), M(0, h) };
        d.Add(new Hatch(slab, Layers.ConcreteFill));
        bool wl = rc.Walls.Any(w => w.Left), wr = rc.Walls.Any(w => !w.Left);
        double tL = wl ? rc.Walls.Where(w => w.Left).Max(w => w.T) : 0, tR = wr ? rc.Walls.Where(w => !w.Left).Max(w => w.T) : 0;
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
        foreach (var b in cross)
        {
            var pts = b.Path.Select(q => M(q.X, q.Y)).ToList();
            d.Add(new PLine(pts, false, Layers.Bar));
            bool top = b.Path.Count > 2;
            var mid = M(B * 0.35, top ? b.Path[1].Y : b.Path[0].Y);
            var lt = new P2(mid.X + 4, top ? h * k + 7 : -8);
            d.L(mid, lt, Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, $"{b.Count}Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} L={Num.Cm(b.Length)}", true, 1.8);
        }
        // gjatësoret (pika)
        var longs = rc.Bars.Where((b, i) => !rc.CrossBars.Contains(i) && !b.Name.StartsWith("U ") && !b.Name.StartsWith("kapëse")).GroupBy(b => b.Name).Select(g => g.First()).ToList();
        foreach (var b in longs)
        {
            bool top = b.Name.StartsWith("sipër") || b.Name.StartsWith("kryesoret sipër");
            var ln = cross.FirstOrDefault(x => (x.Path.Count > 2) == top);
            double zl = ln is null ? (top ? h - rc.CoverTop - b.Dia / 2 : rc.CoverBot + b.Dia / 2)
                                   : top ? ln.Path[1].Y - ln.Dia / 2 - b.Dia / 2 : ln.Path[0].Y + ln.Dia / 2 + b.Dia / 2;
            int n = b.Count; double t0 = 30 + b.Dia / 2;
            P2? pick = null;
            for (int j = 0; j < n; j++)
            {
                var c = M(t0 + j * b.Spacing, zl);
                d.Add(new Circle(c, Math.Max(0.3, b.Dia / 2 * k), Layers.Bar, true));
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
        d.Add(new Dim(new P2(0, -22), new P2(B * k, -22), 0, scale, Layers.Dim, $"B = {Num.Cm(B)}"));
        double xd = wr ? (B + tR) * k + 4 : B * k + 4;
        d.Add(new Dim(new P2(xd, h * k), new P2(xd, 0), 0, scale, Layers.Dim));
        if (wl) d.T(M(-tL / 2, -760), 1.6, rc.Walls.First(w => w.Left).Name, Layers.Text, HA.Center, VA.Top);
        if (wr) d.T(M(B + tR / 2, -760), 1.6, rc.Walls.First(w => !w.Left).Name, Layers.Text, HA.Center, VA.Top);
        d.T(M(B / 2, h / 2), 1.6, $"mbulesa sipër {Num.Cm(rc.CoverTop)} cm (me vijat), poshtë {Num.Cm(rc.CoverBot)} cm", Layers.Text, HA.Center, VA.Middle);
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "PRERJA b-b – TËRTHOR", $"SH. 1:{scale}");
        return d;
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
        // shigjeta poshtë pjerrësisë
        var a0 = M(Lh * 0.75, 0); var a1 = M(Lh * 0.45, 0);
        d.L(a0, a1, Layers.Text);
        d.Add(new Hatch(new List<P2> { a1, a1 + new P2(2, 0.7), a1 + new P2(2, -0.7) }, Layers.Text));
        d.T((a0 + a1) / 2 + new P2(0, 1.0), 2.0, $"RAMPË {rc.Mark}  i = {rc.I * 100:0.#} %  h = {Num.Cm(rc.H)}", Layers.Text, HA.Center, VA.Bottom, 0, true);
        d.T(M(250, -B / 2 + 250), 1.8, Num.Level(rc.ZBot), Layers.Text, HA.Left, VA.Bottom);
        d.T(M(Lh - 250, -B / 2 + 250), 1.8, Num.Level(rc.ZTop), Layers.Text, HA.Right, VA.Bottom);
        // prerjet
        double wmax = rc.Walls.Count > 0 ? rc.Walls.Max(w => Math.Abs(w.W) + w.T / 2) : B / 2;
        PileSheet.Cut(d, M(-700, B / 4), M(Lh + 700, B / 4), new P2(0, -1), "a");
        PileSheet.Cut(d, M(Lh * 0.3, -wmax - 600), M(Lh * 0.3, wmax + 600), new P2(1, 0), "b");
        d.Add(new Dim(M(0, -wmax - 1500), M(Lh, -wmax - 1500), 0, scale, Layers.Dim));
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
        double[] w = { 12, 36, 10, 7, 9, 10, 10, 10, 12, 15, 14, 14, 15, 11, 5 };
        var rows = new[]
        {
            new[]
            {
                rc.Mark, rc.SchemeName, Num.F(rc.L / 1000, "0.00"), Num.Cm(rc.H), Num.F(rc.I * 100, "0.0"), Num.F(rc.PEd, "0.0"), Num.F(rc.MSpan, "0.0"),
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
            $"Betoni {p.Info.Concrete} (XC3; rampa e hapur me kripë: C35/45 XD3/XF4, mbulesa 55 mm), çeliku {p.Info.Steel}. Gjatësitë në cm, kuotat në m.",
            $"Mbulesa sipër {Num.Cm(rc.CoverTop)} cm = 3.5 + {Num.Cm(r.RampGroove)} cm vijat kundër rrëshqitjes (\"kurriz peshku\" 10–15 mm çdo 10–15 cm), poshtë {Num.Cm(rc.CoverBot)} cm.",
            $"Ngarkesat kat. F (makina ≤ 30 kN): g = 25·h + {Num.F(r.RampFinish, "0.0")} kN/m², q = {Num.F(r.RampLive, "0.0")} kN/m², Qk = 2×10 kN (kontroll lokal); pEd = 1.35g + 1.5q.",
            rc.Scheme switch
            {
                RampScheme.Transverse => "Skema: pllakë tërthore mbi dy muret anësore, Mhap = pEd·l²/10, Mmb = pEd·l²/12; kryesoret tërthore poshtë hyjnë në mur ≥ 10Ø, " +
                                         "ato sipër me këmbë poshtë në mur ≥ lbd; gjatë pjerrësisë shpërndarëse ≥ 20 % dhe ≥ Ø10/20.",
                RampScheme.Longitudinal => "Skema: pllakë gjatë pjerrësisë ndërmjet mbështetjeve të skajeve, Mhap = pEd·l²/10, Mmb = pEd·l²/12 (monolite).",
                _ => "Rampë mbi tokë: nënshtresë çakëlli 15–30 cm e ngjeshur, beton i varfër 10 cm, nyje të prera h/4 çdo min(25h, 6 m), dhëmbë 30×40 kur i > 10 %.",
            },
            "Rrjeta e sipërme në gjithë rampën ≥ Ø10/20 (plasaritja, rrotat, ngrica). Plasaritja wk ≤ 0.3 mm me hapin e tab. 7.3N të EC2.",
            "Gjunjët: te radieri gjatësoret futen drejt ≥ lbd; te soleta faqja konkave kryqëzohet ≥ max(lbd, 40Ø), konvekse e përkulur; skaji i lirë me U (këmbë ≥ 2h) + 2Ø12.",
            "Kanal kullimi tërthor me grilë EN 1433 C250 në fund të rampës, para soletës së garazhit; pjerrësi tërthore 1–2 % drejt kanalit anësor.",
        };
        if (rc.Bars.Any(b => !string.IsNullOrEmpty(b.Note) && b.Note.StartsWith("mbivendosje")))
            n.Add("Gjatësoret mbi 12 m: dy copa me mbivendosje (EC2 8.7), bashkimet e shtresës së poshtme dhe të sipërme të zhvendosura.");
        return n;
    }
}
