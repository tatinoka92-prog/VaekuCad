using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Pjesët e fletës K-RA për rampën në hark: plani me harqet e vërteta (qendra, rrezet, këndi, shigjeta sipas harkut), planet e armimit
/// 1:50 (shufrat radiale dhe ato sipas harkut, poshtë e sipër) dhe tabela e gjatësive sipas rrezes. Orientimi është ai i planit K-SP.
/// </summary>
public static partial class RampSheet
{
    /// <summary>Rrezja (mm) nën të cilën shufra nuk lakohet dot në vend dhe porositet e parapërkulur (BS 8666, tab. 7).</summary>
    static double SiteRadius(double dia) => dia <= 8 ? 2750 : dia <= 10 ? 3500 : dia <= 12 ? 4250 : dia <= 16 ? 7500 : dia <= 20 ? 14000 : 30000;

    static string Meters(double mm) => Num.F(mm / 1000, "0.00") + " m";

    /// <summary>Pikat e planit me qendrën e harkut në origjinë.</summary>
    static Func<double, double, P2> At(RampCase rc, double k) => (s, w) => (rc.PlanAt(s, w) - rc.Arc!.C) * k;

    /// <summary>Harku te largësia w nga s0 te s1 (kordat ≤ 3°); jashtë rampës vija vazhdon drejt.</summary>
    static List<P2> ArcLine(Func<double, double, P2> m, RampCase rc, double s0, double s1, double w)
    {
        int n = Math.Max(2, (int)Math.Ceiling(Math.Abs(s1 - s0) / rc.Arc!.Rm * 180 / Math.PI / 3));
        return Enumerable.Range(0, n + 1).Select(i => m(s0 + (s1 - s0) * i / n, w)).ToList();
    }

    static double Upright(P2 u) { double a = Math.Atan2(u.Y, u.X); return a > Math.PI / 2 + 1e-6 || a <= -Math.PI / 2 + 1e-6 ? a + Math.PI : a; }

    /// <summary>Betoni i rampës dhe muret/trarët anësorë; kthen vijën më të jashtme (mm nga vija e mesit).</summary>
    static double ArcBase(Drawing d, RampCase rc, double k, bool fill)
    {
        var m = At(rc, k);
        var o = rc.Outline.Select(q => (q - rc.Arc!.C) * k).ToList();
        if (fill) d.Add(new Hatch(o, Layers.PlanSlabOther));
        d.Add(new PLine(o, true, Layers.Concrete));
        double max = rc.B / 2;
        foreach (var w in rc.Walls)
        {
            if (w.Beam is { } bm)
            {
                // trau anësor: i drejtë, vetëm copa pranë rampës
                P2 a = bm.A - rc.Arc!.C, u = (bm.B - bm.A).Unit; double len = (bm.B - bm.A).Len;
                double t0 = Math.Clamp((rc.PlanAt(w.S0, w.W) - bm.A).Dot(u), 0, len), t1 = Math.Clamp((rc.PlanAt(w.S1, w.W) - bm.A).Dot(u), 0, len); if (t0 > t1) (t0, t1) = (t1, t0);
                var q = new List<P2> { a + u * t0 + u.Perp * (w.T / 2), a + u * t1 + u.Perp * (w.T / 2), a + u * t1 - u.Perp * (w.T / 2), a + u * t0 - u.Perp * (w.T / 2) };
                if (w.Left != rc.InnerLeft) { d.Add(new PLine(q.Select(x => x * k).ToList(), true, Layers.Thin)); max = Math.Max(max, Math.Abs(w.W) + w.T / 2); }
                continue;
            }
            var band = ArcLine(m, rc, w.S0, w.S1, w.W - w.T / 2); band.AddRange(ArcLine(m, rc, w.S1, w.S0, w.W + w.T / 2));
            d.Add(new Hatch(band, Layers.ConcreteFill));
            d.Add(new PLine(band, true, Layers.Concrete));
            if (w.Left != rc.InnerLeft) max = Math.Max(max, Math.Abs(w.W) + w.T / 2);
        }
        foreach (var u in new[] { new P2(1, 0), new P2(0, 1) }) d.L(u * -2, u * 2, Layers.Thin);
        return max;
    }

    /// <summary>Plani i rampës në hark: qendra, R brenda/mes/jashtë, këndi, shigjeta poshtë pjerrësisë sipas harkut, kuotat dhe prerjet.</summary>
    static Drawing ArcPlan(RampCase rc, int scale)
    {
        double k = 1.0 / scale, B = rc.B, Lh = rc.Lh; var a = rc.Arc!; var m = At(rc, k); double sg = rc.InnerLeft ? -1 : 1;     // sg·w > 0 = jashtë
        var d = new Drawing("plani") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}" };
        double max = ArcBase(d, rc, k, true);
        ArcMarks(d, rc, m);
        // rrezet: nga qendra te harku i brendshëm, i mesit dhe i jashtëm; vlerat në krahun bosh të qendrës
        foreach (var (s, w) in new[] { (Lh * 0.06, -sg * B / 2), (Lh * 0.94, sg * B / 2) })
        {
            var q = m(s, w); var u = q.Unit;
            d.L(new P2(0, 0), q, Layers.Dim);
            d.Add(new Hatch(new List<P2> { q, q - u * 1.8 + u.Perp * 0.6, q - u * 1.8 - u.Perp * 0.6 }, Layers.Dim));
        }
        d.Add(new PLine(ArcLine(m, rc, 0, Lh, 0), false, Layers.Thin));
        var back = m(Lh / 2, 0).Unit * -1; bool right = back.X > 0; var bx = new P2(back.X * 5, back.Y * 5 + 5);
        var lines = new[] { $"R brenda = {Num.Cm(Math.Round(a.R0))}", $"R mes = {Num.Cm(Math.Round(a.Rm))}", $"R jashtë = {Num.Cm(Math.Round(a.R1))}", $"këndi {Num.F(Math.Abs(a.Sweep) * 180 / Math.PI, "0.#")}°, Lh (mes) = {Num.Cm(Math.Round(Lh))}" };
        for (int i = 0; i < lines.Length; i++) d.T(bx - new P2(0, i * 3.4), 1.9, lines[i], Layers.Dim, right ? HA.Left : HA.Right, VA.Top);
        // gjerësia te fundi i poshtëm, prerja a-a sipas vijës së mesit, b-b sipas rrezes
        var off = rc.UpAt(0) * (-900 * k);
        d.Add(new Dim(m(0, rc.InnerLeft ? B / 2 : -B / 2) + off, m(0, rc.InnerLeft ? -B / 2 : B / 2) + off, 0, scale, Layers.Dim));
        foreach (var (s, dir) in new[] { (-500.0, 1), (Lh + 500, -1) })
        {
            var q = m(s, sg * 500) ; var u = rc.UpAt(s) * dir; var look = (m(Lh / 2, sg * B / 2) - m(Lh / 2, -sg * B / 2)).Unit; if (Math.Abs(look.Dot(u)) > 0.95) look = u.Perp;
            CutMark(d, q, u, (u.Perp.Dot(look) >= 0 ? u.Perp : u.Perp * -1), "a");
        }
        double sb = CrossPlace(rc); var ub = rc.UpAt(sb);
        CutMark(d, m(sb, -sg * (B / 2 + 550)), (m(sb, sg * B / 2) - m(sb, -sg * B / 2)).Unit, ub, "b");
        CutMark(d, m(sb, sg * (max + 550)), (m(sb, -sg * B / 2) - m(sb, sg * B / 2)).Unit, ub, "b");
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PLANI I RAMPËS {rc.Mark}", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>
    /// Shënimet e rampës në hark (fleta K-RA dhe plani K-SP): shigjeta poshtë pjerrësisë sipas harkut, emri me i dhe h, kuotat në skaje dhe
    /// te kalimet, të shkruara gjatë rrezes. Kur vendi është zënë (<paramref name="used"/>), emri rrëshqet gjatë harkut dhe kuotat gjatë rrezes. Kthen kutitë e zëna.
    /// </summary>
    internal static List<Box> ArcMarks(Drawing d, RampCase rc, Func<double, double, P2> m, IReadOnlyList<P2[]>? used = null)
    {
        var quads = used?.ToList() ?? new();
        bool Clear(Text t) => used is null || PlanSheet.TextQuad(t) is not { } q || !quads.Any(o => PlanSheet.QuadsMeet(q, o, -0.2));
        double Lh = rc.Lh, B = rc.B, sg = rc.InnerLeft ? -1 : 1; var taken = new List<Box>();
        void Put(Text t) { var b = Box.Empty; t.Extend(ref b); d.Add(t); taken.Add(b); if (PlanSheet.TextQuad(t) is { } q) quads.Add(q); }
        var arrow = ArcLine(m, rc, Lh * 0.86, Lh * 0.30, 0);
        d.Add(new PLine(arrow, false, Layers.Text));
        for (int i = 1; i < arrow.Count; i++) taken.Add(Geo.BoundsOf(new[] { arrow[i - 1], arrow[i] }).Inflate(0.8));
        var tip = arrow[^1]; var dn = rc.UpAt(Lh * 0.30) * -1;
        d.Add(new Hatch(new List<P2> { tip + dn * 2, tip + dn.Perp * 0.7, tip - dn.Perp * 0.7 }, Layers.Text));
        Text[] Name(double at)
        {
            double sm = Lh * at, rot = Upright(rc.UpAt(sm)); var up = new P2(-Math.Sin(rot), Math.Cos(rot)); var pm = m(sm, 0);
            return new[] { new Text(pm + up * 1.6, 2.2, $"RAMPË {rc.Mark}", Layers.Text, HA.Center, VA.Bottom, rot, true), new Text(pm - up * 1.6, 2.0, $"i = {rc.SlopeText} %   h = {Num.Cm(rc.H)}", Layers.Text, HA.Center, VA.Top, rot, false) };
        }
        var names = new[] { 0.58, 0.5, 0.66, 0.42, 0.74 }.Select(Name).ToList();
        foreach (var t in names.FirstOrDefault(l => l.All(Clear)) ?? names[0]) Put(t);
        void Level(double s, double z)
        {
            var l = new[] { 0.24, -0.24, 0.36, -0.36, 0.1, -0.1 }.Select(f => new Text(m(s, sg * B * f), 1.9, Num.Level(z), Layers.Text, HA.Center, VA.Middle, Upright((m(s, sg * B / 2) - m(s, -sg * B / 2)).Unit), true)).ToList();
            Put(l.FirstOrDefault(Clear) ?? l[0]);
        }
        for (int j = 1; j < rc.Prof.Count; j++) { var t = rc.Prof.Top[j]; d.L(m(t.X, -B / 2), m(t.X, B / 2), Layers.Thin); Level(t.X + (j == 1 ? 260 : -260), rc.ZBot + t.Y); }
        Level(230, rc.ZBot); Level(Lh - 230, rc.ZTop);
        return taken;
    }

    /// <summary>Një shenjë prerjeje: vija drejt planit, shigjeta e shikimit dhe emri.</summary>
    static void CutMark(Drawing d, P2 q, P2 dir, P2 look, string name)
    {
        d.Add(new Line(q, q + dir * 3, Layers.Title));
        var tip = q + look * 3.5; d.L(q, tip, Layers.Title);
        d.Add(new Hatch(new List<P2> { tip, tip - look * 1.4 + look.Perp * 0.6, tip - look * 1.4 - look.Perp * 0.6 }, Layers.Title));
        d.T(q - dir * 1.8, 2.8, name, Layers.Title, HA.Center, VA.Middle, 0, true);
    }

    /// <summary>Vendi i prerjes tërthore b-b: aty ku është grupi më i madh i shufrave radiale (me mur), sa më afër mesit.</summary>
    static double CrossPlace(RampCase rc)
    {
        if (rc.Arc is null) return rc.Lh * 0.3;
        var at = rc.CrossBars.Where(rc.CrossAt.ContainsKey).Select(i => rc.CrossAt[i]).MaxBy(x => x.Count);
        return at is null ? rc.Lh / 2 : Math.Clamp(at.MinBy(t => Math.Abs(t - rc.Lh * 0.45)), 0, rc.Lh);
    }

    /// <summary>
    /// Armimi në plan i një shtrese 1:50: një shufër radiale për çdo pozicion me harkun e shpërndarjes jashtë rampës, shufrat sipas harkut
    /// (e para, e mesit, e fundit) me vijën e shpërndarjes radiale.
    /// </summary>
    static Drawing ArcBars(RampCase rc, bool top, int scale)
    {
        double k = 1.0 / scale, B = rc.B, Lh = rc.Lh, sg = rc.InnerLeft ? -1 : 1; var m = At(rc, k);
        var d = new Drawing(top ? "armimi sipër" : "armimi poshtë") { Tag = $"{RampDesign.Kind}:{rc.Id}@{scale}" };
        double max = ArcBase(d, rc, k, false);
        var labels = new List<(P2 At, List<int> Nr, string S)>();
        // shufrat radiale: e gjata dhe e shkurtra e të njëjtit grup bashkë
        var cross = rc.CrossBars.Where(i => rc.CrossKind.TryGetValue(i, out var q) && q.Top == top).ToList(); int lane = 0;
        foreach (var g in cross.GroupBy(i => (rc.CrossKind[i].L, rc.CrossKind[i].R)))
        {
            var all = g.SelectMany(i => rc.CrossAt[i].Select(t => (I: i, T: t))).OrderBy(x => x.T).ToList();
            double step = g.Min(i => rc.Bars[i].Spacing) * 1.6;
            var runs = new List<List<(int I, double T)>>();
            foreach (var x in all) { if (runs.Count == 0 || x.T - runs[^1][^1].T > step) runs.Add(new()); runs[^1].Add(x); }
            double wo = sg * (max + 250 + 200 * lane++); var big = runs.MaxBy(x => x.Count)!;
            foreach (var run in runs) 
            {
                d.Add(new PLine(ArcLine(m, rc, run[0].T, run[^1].T, wo), false, Layers.Dim));
                foreach (double t in new[] { run[0].T, run[^1].T }) { var q = m(t, wo); var u = q.Unit; d.L(q - u, q + u, Layers.Dim); }
            }
            int mid = big.Count / 2;
            foreach (int i in g)
            {
                var (_, t) = big.Where(x => x.I == i).DefaultIfEmpty(big[0]).MinBy(x => Math.Abs(x.T - big[mid].T));
                var b = rc.Bars[i]; double x0 = b.Path.Min(q => q.X), x1 = b.Path.Max(q => q.X);
                d.Add(new PLine(new List<P2> { m(t, B / 2 - x0), m(t, B / 2 - x1) }, false, Layers.Bar));
                d.Add(new Circle(m(t, wo), 0.5, Layers.Dim, true));
                d.L(m(t, sg > 0 ? B / 2 - x0 : B / 2 - x1), m(t, wo), Layers.Thin);
            }
            var b0 = rc.Bars[g.First()];
            labels.Add((m(big[mid].T, wo), g.Select(i => rc.Bars[i].Nr).ToList(),
                        $"{string.Join("+", g.Select(i => rc.Bars[i].Count))}Ø{b0.Dia:0}/{Num.Cm5(b0.Spacing)} L={string.Join(", ", g.Select(i => Num.Cm(rc.Bars[i].Length)))}"));
        }
        // shufrat sipas harkut
        var arcs = rc.Bars.Where(b => b.Runs is { Count: > 0 } && (b.Name.StartsWith("sipër") || b.Name.StartsWith("kryesoret sipër")) == top).ToList();
        var inner = new List<(P2 At, PitBar B)>(); int n = 0;
        foreach (var b in arcs)
        {
            var rs = b.Runs!; bool band = b.Spacing <= 0;
            foreach (int j in new[] { 0, rs.Count / 2, rs.Count - 1 }.Distinct())
                d.Add(new PLine(ArcLine(m, rc, rs[j].Path[0].X, rs[j].Path[^1].X, rs[j].W), false, Layers.Bar));
            // vija e shpërndarjes gjatë rrezes, brenda shtrirjes së shufrave
            double lo = Math.Max(0, rs.Max(x => x.Path.Min(q => q.X))), hi = Math.Min(Lh, rs.Min(x => x.Path.Max(q => q.X)));
            double s = lo + (hi - lo) * (band ? 0.75 : 0.22 + 0.06 * n++);
            P2 q0 = m(s, rs[0].W), q1 = m(s, rs[^1].W), u = (q1 - q0).Unit;
            d.L(q0, q1, Layers.Dim);
            foreach (int j in new[] { 0, rs.Count / 2, rs.Count - 1 }.Distinct()) d.Add(new Circle(m(s, rs[j].W), 0.5, Layers.Dim, true));
            inner.Add((q0, b));
        }
        // etiketat e harqeve në krahun bosh të qendrës, me vijë te shufra e brendshme
        var back = m(Lh / 2, 0).Unit * -1; bool right = back.X > 0; double y = back.Y * 8 + inner.Count * 2.5;
        foreach (var (q, b) in inner.OrderByDescending(x => x.At.Y))
        {
            var lt = new P2(back.X * 8, y); y -= 5;
            d.L(q, lt, Layers.Thin);
            PileSheet.Tag(d, lt, b.Nr, $"{b.Count}Ø{b.Dia:0}{(b.Spacing > 0 ? "/" + Num.Cm5(b.Spacing) : " te brezi")} L={b.Text}", right, 1.9);
        }
        // etiketat e radialeve jashtë, të shtyra që të mos preken
        foreach (var side in labels.Select(l => (L: l, U: l.At.Unit)).GroupBy(x => x.U.X >= 0))
        {
            double last = double.MaxValue;
            foreach (var (l, u) in side.OrderByDescending(x => x.L.At.Y))
            {
                var lt = l.At + u * 6; if (lt.Y > last - 5) lt = new P2(lt.X, last - 5); last = lt.Y;
                d.L(l.At, lt, Layers.Thin);
                double x = lt.X; foreach (int nr in l.Nr) { d.Bubble(new P2(x + (side.Key ? 2.2 : -2.2), lt.Y), nr, 1.8); x += side.Key ? 4.2 : -4.2; }
                d.T(new P2(x + (side.Key ? 0.6 : -0.6), lt.Y), 1.9, l.S, Layers.Bar, side.Key ? HA.Left : HA.Right, VA.Middle);
            }
        }
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"ARMIMI {(top ? "SIPËR" : "POSHTË")} – RAMPA {rc.Mark}", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>Rrezja dhe gjatësia e çdo shufre sipas harkut; ato që nuk lakohen dot në vend shënohen me *.</summary>
    static Drawing? RadiusTable(RampCase rc)
    {
        var bars = rc.Bars.Where(b => b.Runs is { Count: > 0 }).ToList(); if (bars.Count == 0) return null;
        var rs = bars.SelectMany(b => b.Runs!.Select(x => Math.Round(x.R))).Distinct().OrderBy(x => x).ToList();
        int parts = rs.Count > 14 ? 2 : 1, per = (rs.Count + parts - 1) / parts;
        var head = new List<string>(); var w = new List<double>();
        for (int j = 0; j < parts; j++) { head.Add("R"); w.Add(15); foreach (var b in bars) { head.Add($"({b.Nr})"); w.Add(12); } }
        var rows = Enumerable.Range(0, per).Select(i =>
        {
            var row = new List<string>();
            for (int j = 0; j < parts; j++)
            {
                int n = j * per + i; if (n >= rs.Count) { row.AddRange(Enumerable.Repeat("", bars.Count + 1)); continue; }
                double dia = bars.Where(b => b.Runs!.Any(x => Math.Round(x.R) == rs[n])).Max(b => b.Dia);
                row.Add($"{Num.F(rs[n] / 10, "0")}{(rs[n] < SiteRadius(dia) ? " *" : "")}");
                foreach (var b in bars) row.Add(b.Runs!.FirstOrDefault(x => Math.Round(x.R) == rs[n]) is { } x ? Num.Cm(x.Length) : "–");
            }
            return row.ToArray();
        }).ToList();
        return Blocks.Table($"GJATËSITË SIPAS RREZES – RAMPA {rc.Mark} (cm; * = e parapërkulur)", head.ToArray(), w.ToArray(), rows, null, 4.4);
    }

    /// <summary>Rruga e plotë nga rampa e parë te e fundit, me kuotat e skajeve.</summary>
    static string? RouteText(RampCase rc)
    {
        if (rc.Low is null && rc.High is null) return null;
        var first = rc; int n = 0; while (first.Low is { } l && n++ < 20) first = l;
        var marks = new List<string>(); var last = first;
        for (var x = first; x is not null && marks.Count < 20; x = x.High) { marks.Add(x.Mark); last = x; }
        return $"{Num.Level(first.ZBot)} → {string.Join(" → ", marks)} → {Num.Level(last.ZTop)}";
    }
}
