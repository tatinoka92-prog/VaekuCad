using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët K-SH të krahëve helikoidalë dhe me shkelës të kthyer: plani me hekurin poshtë dhe plani me hekurin sipër (shufrat në vendin e vërtetë),
/// prerja – te krahu helikoidal e shpalosur përgjatë vijës së ecjes, te krahu i kthyer nga një prerje për çdo këmbë – me shufrat e shpalosura
/// jashtë saj, prerja tërthore me stafën e mbyllur, kontrollet, TABELA E HEKURIT dhe TABELA PËRMBLEDHËSE.
/// </summary>
public static class StairCurveSheet
{
    const double Gap = PileSheet.Gap;

    public static List<Sheet> All(VkProject p, Urim r, List<CurveDesign> cases, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        Sheet One(CurveDesign c, SheetPick pk, Func<string> code) => PileSheet.Pack(new List<CurveDesign> { c }, (part, k) => Content(p, r, part[0], k), code, _ => pk)[0].Sheet;
        // kur nuk hyn në A2 me 1:25, fleta e madhe mbushet me 1:20 (nëse nxë): vizatim më i lexueshëm në vend të vendit bosh
        SheetPick Fill(CurveDesign c, SheetPick pk)
        {
            if (pk.Any || One(c, pk, () => "") is not { } sh || sh.Format.W * sh.Format.H < 1.2 * Formats.A2H.W * Formats.A2H.H) return pk;
            var big = new SheetPick(sh.Format, View: 20, Detail: 20); return One(c, big, () => "").Warnings.Count > sh.Warnings.Count ? pk : big;
        }
        var res = cases.Select(c => One(c, Fill(c, (opt ?? SheetOptions.Auto).For("K-SH", c.Mark)), next)).ToList();
        foreach (var sh in res) { opt?.Apply(sh, p, r); foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}"); }
        return res;
    }

    static string Name(CurveDesign c) => (c.Floors.Count > 1 ? $"{c.Mark} {c.Levels[0]}÷{c.Levels[^1]}" : $"{c.Mark} {c.Level}–{c.LevelTo}") + (c.At.Length > 0 ? $" ({c.At})" : "") + (c.Same > 1 ? $" (×{c.Same})" : "");

    static PileSheet.Content Content(VkProject p, Urim r, CurveDesign c, SheetPick pk)
    {
        int ss = pk.View ?? 25, sp = pk.Detail ?? 25, sx = pk.Section ?? 20;
        var low = Plan(c, false, sp); var top = Plan(c, true, sp); var cuts = Cuts(c, ss); var cross = Cross(c, sx);
        var sch = PileSheet.Schedule(c.Bars.Select(b => (b, c.Same))); string tt = "TABELA E HEKURIT – " + Name(c);
        Drawing[] Tabs(int n) { int per = (sch.Rows.Count + n - 1) / n; return Enumerable.Range(0, n).Select(k => Blocks.BarTable(sch, k == 0 ? tt : tt + " (vazhdim)", "shk.", k * per, per)).ToArray(); }
        var tabs = Tabs(sch.Rows.Count > 10 ? 2 : 1); var sum = Blocks.SummaryTable(sch); var check = Checks(c);
        var side = PileSheet.Stack(Gap, cross, sum); var items = new List<Drawing> { low, top, side }.Concat(cuts).Concat(tabs).Append(check).ToList();
        var alt = new List<List<Drawing>>
        {
            new List<Drawing> { low, top, side, check }.Concat(cuts).Concat(tabs).ToList(),
            new List<Drawing> { low, top, side }.Concat(tabs).Concat(cuts).Append(check).ToList(),
            new List<Drawing> { low, top }.Concat(cuts).Append(side).Concat(tabs).Append(check).ToList(),
            new List<Drawing> { low, top, PileSheet.Stack(Gap, cross, sum, check) }.Concat(cuts).Concat(tabs).ToList(),
            new List<Drawing> { PileSheet.Stack(Gap, low, top) }.Concat(cuts).Append(PileSheet.Stack(Gap, cross, check)).Concat(tabs).Append(sum).ToList(),
        };
        return new PileSheet.Content(items, Notes(p, r, c), $"SHKALLA {Name(c)} – ARMIMI", string.Join(", ", new[] { ss, sp, sx }.Distinct().Select(x => $"1:{x}")), c.Warnings.Select(w => $"{c.Mark}: {w}").Distinct().ToList()) { Key = $"{c.Mark} {c.Level}", Owners = new() { c.Mark }, Alt = alt };
    }

    static string Tag(CurveDesign c, int scale) => $"{StairDesign.Kind}:{c.F.Id}@{scale}";
    static string Text(PitBar b) => $"{b.Count}{(b.Role == BarRole.Stirrup ? "St" : "")}Ø{b.Dia:0}" + (b.Spacing > 0 ? $"/{Num.Cm5(b.Spacing)}" : "") + (b.Runs is not null || b.Note == "L mesatare" ? $" Lmes={Num.Cm(b.Length)}" : $" L={Num.Cm(b.Length)}");
    static char Leg(int k) => (char)('a' + k);

    // ==================================================================================================================
    // planet: shufrat në vendin e tyre
    // ==================================================================================================================

    internal static Drawing Plan(CurveDesign c, bool top, int scale)
    {
        double k = 1.0 / scale; var f = c.F; var d = new Drawing(top ? "plani sipër" : "plani poshtë") { Tag = Tag(c, scale) };
        var lands = new[] { f.Lower, f.Upper }.Where(x => x.Landing).ToList(); var bb = Geo.BoundsOf(f.Outline.Concat(lands.SelectMany(l => l.Outline)).ToList()); P2 M(P2 q) => new((q.X - bb.MinX) * k, (q.Y - bb.MinY) * k);
        foreach (var ld in lands) { var o = ld.Outline.Select(M).ToList(); d.Add(new Hatch(o, Layers.PlanSlabOther)); d.Add(new PLine(o, true, Layers.Concrete)); d.T(Geo.Centroid(o), 2.0, $"pushimi {Num.Level(ld.Z)}", Layers.Text, HA.Center, VA.Middle); }
        d.Add(new PLine(f.Outline.Select(M).ToList(), true, Layers.Concrete));
        (P2 R, P2 L) Edge(double s) { if (f.Helical) return (f.At(s, -f.B / 2), f.At(s, f.B / 2)); var (a, b) = WinderPath.Nosing(f.Outline, f.Walk, s); return (a, b); }
        for (int i = 0; i < f.N; i++) { var (a, b) = Edge(Math.Min(i * f.G, f.Len)); d.L(M(a), M(b), Layers.Thin); }
        // vija e ecjes me shigjetë lart
        var walk = Enumerable.Range(0, 61).Select(i => M(f.At(f.Len * i / 60, 0))).ToList(); d.Add(new PLine(walk, false, Layers.Thin)); d.Add(new Circle(walk[0], 0.6, Layers.Text, true));
        { var b = walk[^1]; var u = (walk[^1] - walk[^2]).Unit; d.Add(new Hatch(new List<P2> { b, b - u * 2.4 + u.Perp * 0.8, b - u * 2.4 - u.Perp * 0.8 }, Layers.Text)); }
        // shufrat: kryesoret e faqes; te plani poshtë edhe stafat, me vijë të hollë; gjunjët duken te prerja
        var main = c.Sets.Where(s => !s.Cross && !s.Knee && s.Top == top).ToList(); var links = c.Sets.Where(s => s.Closed).ToList();
        if (!top) foreach (var s in links) { d.Part = s.Bar.Part; foreach (var l in s.Lines) d.L(M(l[2].XY), M(l[3].XY), Layers.BarThin); }
        foreach (var s in main) { d.Part = s.Bar.Part; foreach (var l in s.Lines) d.Add(new PLine(Geo.Clean(l.Select(q => M(q.XY)).ToList(), 0.02), false, Layers.Bar)); }
        d.Part = null;
        // etiketat: nga jashtë konturës, me vijë treguese deri te shufra më e afërt
        // te muri dalin lidhëset jashtë konturës: etiketat dhe shenjat rrinë përtej tyre
        var ties = top ? null : c.Sets.FirstOrDefault(s => s.Bar.Name.StartsWith("lidhëse")); double clear = ties is null ? 2.5 : 200 * k + 2.5; var used = new List<Box>();
        void Label(PitBar b, P2 at, P2 outw)
        {
            d.Part = b.Part; string t = Text(b); double w = TextMetrics.Width(t, 1.8) + 6; bool right = outw.X >= -0.05; var best = at;
            // rrethi i parë i lirë jashtë vizatimit, pa mbuluar etiketat e tjera
            for (int i = 0; i < 40; i++)
            {
                var q = at + outw * (5 + i * 1.5); var r = right ? new Box(q.X, q.Y - 1.9, q.X + w, q.Y + 1.9) : new Box(q.X - w, q.Y - 1.9, q.X, q.Y + 1.9); best = q;
                bool inside = Enumerable.Range(0, 9).Any(j => { var v = new P2(r.MinX + (r.MaxX - r.MinX) * j / 8, q.Y); return Within(v); }); if (!inside && !used.Any(o => o.MinX < r.MaxX + 0.5 && r.MinX < o.MaxX + 0.5 && o.MinY < r.MaxY + 0.5 && r.MinY < o.MaxY + 0.5)) { used.Add(r); break; }
            }
            d.Add(new Circle(at, 0.45, Layers.Bar, true)); d.L(at, best, Layers.Thin); PileSheet.Tag(d, best, b.Nr, t, right, 1.8); d.Part = null;
        }
        var zones = lands.Select(l => l.Outline.Select(M).ToList()).Append(f.Outline.Select(M).ToList()).ToList(); bool Within(P2 q) => zones.Any(z => Geo.Inside(z, q) || Geo.DistToPoly(z, q) < clear);
        if (f.Helical)
        {
            // ana e jashtme e harkut: atje ka vend për shkrime
            double turn = Enumerable.Range(1, f.Walk.Count - 2).Sum(i => (f.Walk[i] - f.Walk[i - 1]).Cross(f.Walk[i + 1] - f.Walk[i])); double side = turn > 0 ? -1 : 1; int n = 0;
            foreach (var s in main) { double lo = s.Lines.SelectMany(l => l).Min(q => f.S(q.XY)), hi = s.Lines.SelectMany(l => l).Max(q => f.S(q.XY)), at = main.Count == 1 ? 0.5 * f.Len : n++ == 0 ? Math.Max(0.28 * f.Len, lo + 200) : Math.Min(0.72 * f.Len, hi - 200); double w = side * (f.B / 2 - c.Cover - c.DiaD - s.Bar.Dia / 2); var q0 = f.At(at, w); Label(s.Bar, M(q0), WinderPath.At(f.Walk, at).Dir.Perp * side); }
            if (!top) foreach (var s in links) { double at = 0.8 * f.Len; var l = s.Lines[(int)Math.Round(0.8 * (s.Lines.Count - 1))]; var o = f.At(at, side); var q = ((l[2].XY - o).Dot(WinderPath.At(f.Walk, at).Dir.Perp * side) > 0 ? l[2] : l[3]).XY; Label(s.Bar, M(q), WinderPath.At(f.Walk, at).Dir.Perp * side); }
        }
        else
        {
            // vijat e prerjeve përgjatë çdo këmbe, përtej shufrave
            var ends = main.SelectMany(s => s.Lines).SelectMany(l => l).Select(q => q.XY).ToList();
            for (int i = 0; i < f.Legs.Count; i++)
            {
                var g = f.Legs[i]; var o = (g.R0 + g.L0 + g.R1 + g.L1) * 0.25; bool right = i < f.Turns.Count ? f.Turns[i].Right : f.Turns[^1].Right; o += g.U.Perp * ((right ? -1 : 1) * g.W * 0.18);
                double Far(P2 dir) { double x = 0; for (double y = 0; y < 15000; y += 50) if (Within(M(o + dir * y))) x = y; return Math.Max(x, ends.Where(q => Math.Abs((q - o).Dot(dir.Perp)) < g.W * 0.7).Select(q => (q - o).Dot(dir)).DefaultIfEmpty(0).Max()); }
                var a = M(o - g.U * Far(g.U * -1)) - g.U * 5; var b = M(o + g.U * Far(g.U)) + g.U * 5; PileSheet.Cut(d, a, b, g.U.Perp * (right ? 1 : -1), Leg(i).ToString()); foreach (var q in new[] { a, b }) used.Add(new Box(q.X - 4, q.Y - 4, q.X + 4, q.Y + 4));
            }
            for (int i = 0; i < f.Legs.Count; i++)
            {
                var g = f.Legs[i]; bool right = i < f.Turns.Count ? f.Turns[i].Right : f.Turns[^1].Right; var outw = g.U.Perp * (right ? 1 : -1);
                foreach (var s in main.Where(s => s.Leg == i)) { var l = s.Lines.MaxBy(l => l[l.Count / 2].XY.Dot(outw))!; var m = (g.R0 + g.L0 + g.R1 + g.L1) * 0.25 + g.U * (g.Len * 0.2); Label(s.Bar, M(m + outw * (l[l.Count / 2].XY - m).Dot(outw)), outw); }
                if (!top) foreach (var s in links.Where(s => s.Leg == i)) { var l = s.Lines[Math.Min(1, s.Lines.Count - 1)]; Label(s.Bar, M((l[2].XY.Dot(outw) > l[3].XY.Dot(outw) ? l[2] : l[3]).XY), outw); }
            }
            if (ties is { } s0) foreach (var s in new[] { s0 }) { d.Part = s.Bar.Part; foreach (var l in s.Lines) d.L(M(l[0].XY), M(l[1].XY), Layers.Bar); var q = s.Lines[s.Lines.Count / 2]; Label(s.Bar, M(q[1].XY), (q[1].XY - q[0].XY).Unit); }
        }
        // kuotat: gjerësia te nisja; te krahu i kthyer edhe brinjët e jashtme të konturës; te helikoidali rrezet
        var (r0, l0) = Edge(0); P2 back = WinderPath.At(f.Walk, 0).Dir * -1, ahead = WinderPath.At(f.Walk, f.Len).Dir; if (!f.Helical)
        {
            // përtej shufrave që hyjnë në pllakën e poshtme dhe shenjave të prerjes
            var a = M(r0); var b = M(l0); var (p0, _) = WinderPath.At(f.Walk, 0); double past = main.SelectMany(s => s.Lines).SelectMany(l => new[] { l[0], l[^1] }).Select(q => q.XY - p0).Where(q => Math.Abs(q.Dot(back.Perp)) < f.B / 2 && q.Dot(back) < 1500).Select(q => q.Dot(back)).DefaultIfEmpty(0).Max(), off = Math.Max(f.Lower.Landing ? f.Lower.Depth * k : 0, Math.Max(0, past) * k) + 13; d.Add(new Dim(a, b, (b - a).Unit.Perp.Dot(back) >= 0 ? off : -off, scale, Layers.Dim)); }
        if (f.Helical && Circle(f) is { } ci) { var q = M(f.At(f.Len / 2, 0)); var ce = M(ci.C); d.L(ce + new P2(-1.5, 0), ce + new P2(1.5, 0), Layers.Thin); d.L(ce + new P2(0, -1.5), ce + new P2(0, 1.5), Layers.Thin); var ex = d.Extents; d.T(new P2((ex.MinX + ex.MaxX) / 2, ex.MinY - 4), 1.8, $"Rrezet: brenda {Num.Cm(Num.Round(ci.R - f.B / 2, 5))}, boshti {Num.Cm(Num.Round(ci.R, 5))}, jashtë {Num.Cm(Num.Round(ci.R + f.B / 2, 5))} cm; këndi {Num.F(f.Len / ci.R * 180 / Math.PI, "0")}°", Layers.Text, HA.Center, VA.Top); }
        if (!f.Helical) foreach (var (a, b) in f.Outline.Select((q, i) => (q, f.Outline[(i + 1) % f.Outline.Count])).Where(x => (x.Item2 - x.q).Len > 300 && Hull(x.q, x.Item2)))
        {
            var u = (b - a).Unit; var n = u.Perp; if (Geo.Inside(f.Outline, (a + b) / 2 + n * 30)) n *= -1; if (n.Dot(back) > 0.9 && (a - r0).Dot(back) < 30 || n.Dot(ahead) > 0.9 && ((a + b) / 2 - f.At(f.Len, 0)).Len < 30) continue; if (lands.Any(l => Geo.DistToPoly(l.Outline, (a + b) / 2) < 30)) continue;
            double off = ties is null ? 6 : clear + 4; while (off < 60 && Enumerable.Range(0, 11).Any(j => { var q = M(a + (b - a) * (j / 10.0)) + n * off; return used.Any(o => q.X > o.MinX - 2 && q.X < o.MaxX + 2 && q.Y > o.MinY - 2 && q.Y < o.MaxY + 2); })) off += 2; d.Add(new Dim(M(a), M(b), (M(b) - M(a)).Unit.Perp.Dot(n) > 0 ? off : -off, scale, Layers.Dim));
        }
        bool Hull(P2 a, P2 b) => f.Outline.All(q => (b - a).Cross(q - a) >= -20 * (b - a).Len) || f.Outline.All(q => (b - a).Cross(q - a) <= 20 * (b - a).Len);
        var e = d.Extents; d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"SHKALLA {c.Mark} – PLANI I HEKURIT {(top ? "SIPËR" : "POSHTË")}", $"SH. 1:{scale}"); return d;
    }

    /// <summary>Rrethi i boshtit të krahut helikoidal, kur vija e ecjes është hark rrethi.</summary>
    static (P2 C, double R)? Circle(CurvedFlight f)
    {
        P2 a = f.At(0, 0), b = f.At(f.Len / 2, 0), c = f.At(f.Len, 0); if ((c - a).Len < 100) b = f.At(f.Len / 3, 0); double q = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y)); if (Math.Abs(q) < 1) return null;
        double A = a.X * a.X + a.Y * a.Y, B = b.X * b.X + b.Y * b.Y, D = c.X * c.X + c.Y * c.Y; var o = new P2((A * (b.Y - c.Y) + B * (c.Y - a.Y) + D * (a.Y - b.Y)) / q, (A * (c.X - b.X) + B * (a.X - c.X) + D * (b.X - a.X)) / q); double R = (a - o).Len; return Enumerable.Range(0, 9).All(i => Math.Abs((f.At(f.Len * i / 8, 0) - o).Len - R) < 0.03 * R) ? (o, R) : null;
    }

    // ==================================================================================================================
    // prerjet gjatësore
    // ==================================================================================================================

    /// <summary>Një prerje në plan vertikal (x përgjatë, z nga nisja e krahut): betoni, shufrat që shihen, pikat e atyre që priten.</summary>
    sealed class Profile
    {
        public bool First, Last; public double A, B, Len; public Func<double, double> S = x => x; public string Title = "", Cut = "";
        public List<(PitBar Bar, List<P2> L, bool Top)> Long { get; } = new(); public List<(PitBar Bar, P2 Lo, P2 Hi)> Links { get; } = new(); public List<(PitBar Bar, P2 At)> Dots { get; } = new();
    }

    internal static List<Drawing> Cuts(CurveDesign c, int scale)
    {
        var f = c.F; if (f.Helical) return new() { Draw(c, Developed(c), scale) };
        return Enumerable.Range(0, f.Legs.Count).Where(i => c.Sets.Any(s => s.Leg == i)).Select(i => Draw(c, LegCut(c, i), scale)).ToList();
    }

    static Profile Developed(CurveDesign c)
    {
        var f = c.F; var p = new Profile { First = true, Last = true, A = 0, B = f.Len, Len = f.Len, Title = "PRERJA E SHPALOSUR SIPAS VIJËS SË ECJES" }; double sn = f.Slope * f.CosA;
        foreach (var s in c.Sets)
        {
            if (!s.Cross) p.Long.Add((s.Bar, s.Bar.Path, s.Top));
            else if (s.Closed) for (int i = 0; i < s.Lines.Count; i++) { double x = f.Len * i / Math.Max(1, s.Lines.Count - 1), z = f.Slope * x, h = f.T - c.Cover - c.DiaD / 2, l = c.Cover + c.DiaD / 2; p.Links.Add((s.Bar, new(x + h * sn, z - h * f.CosA), new(x + l * sn, z - l * f.CosA))); }
            else foreach (var q in s.Marks) p.Dots.Add((s.Bar, q));
        }
        return p;
    }

    static Profile LegCut(CurveDesign c, int k)
    {
        var f = c.F; var g = f.Legs[k]; var u = g.U; var o = (g.R0 + g.L0) / 2; bool first = k == 0, last = k == f.Legs.Count - 1; var m = o + u * (g.Len / 2); var n = u.Perp;
        var p = new Profile { First = first, Last = last, Len = g.Len, Cut = Leg(k).ToString(), Title = $"PRERJA {Leg(k)}-{Leg(k)} – KËMBA {k + 1}", S = x => f.S(o + u * x) };
        p.A = first ? 0 : -(Geo.Ray(f.Outline, m, u * -1) is { } h0 ? (h0 - m).Len - g.Len / 2 : 0); p.B = last ? g.Len : Geo.Ray(f.Outline, m, u) is { } h1 ? (h1 - m).Len + g.Len / 2 : g.Len;
        P2 Pr(P3 q) => new((q.XY - o).Dot(u), q.Z - f.Z0);
        foreach (var s in c.Sets)
        {
            if (!s.Cross && s.Leg == k) { p.Long.Add((s.Bar, Geo2(s.Lines.MinBy(l => Math.Abs((l[l.Count / 2].XY - o).Dot(n)))!.Select(Pr)), s.Top)); continue; }
            foreach (var l in s.Lines)
            {
                var hit = new List<P2>(); int cnt = s.Closed ? l.Count : l.Count - 1; for (int i = 0; i < cnt; i++) { var a = l[i]; var b = l[(i + 1) % l.Count]; double da = (a.XY - o).Dot(n), db = (b.XY - o).Dot(n); if (da * db < 0) hit.Add(Pr(a + (b - a) * (da / (da - db)))); }
                if (s.Closed && hit.Count == 2 && s.Leg == k) p.Links.Add((s.Bar, hit.MinBy(q => q.Y), hit.MaxBy(q => q.Y))); else if (s.Closed) continue; else foreach (var q in hit) if (q.X > p.A - (first ? 1500 : 0) && q.X < p.B + (last ? 1500 : 0)) p.Dots.Add((s.Bar, q));
                // lidhëset e murit që shihen përgjatë: ato pranë vijës së prerjes
                if (!s.Closed && hit.Count == 0 && s.Bar.Name.StartsWith("lidhëse") && l.All(q => Math.Abs((q.XY - o).Dot(n)) < s.Bar.Spacing * 0.55) && !p.Long.Any(x => x.Bar == s.Bar)) p.Long.Add((s.Bar, l.Select(Pr).ToList(), true));
            }
        }
        return p;
        static List<P2> Geo2(IEnumerable<P2> l) { var res = new List<P2>(); foreach (var q in l) if (res.Count == 0 || (q - res[^1]).Len > 1) res.Add(q); return res; }
    }

    static Drawing Draw(CurveDesign c, Profile p, int scale)
    {
        var f = c.F; double k = 1.0 / scale; var d = new Drawing(p.Cut.Length > 0 ? $"prerja {p.Cut}" : "prerja e shpalosur") { Tag = Tag(c, scale) }; P2 M(P2 q) => q * k; P2 Mx(double x, double z) => new(x * k, z * k);
        double zu = f.Z1 - f.Z0, tl = f.Lower.T, tu = f.Upper.T, m = f.Slope, tv = f.Tv; bool thick = !f.Lower.Landing && (f.Lower.Ground || tl > 1.5 * f.T);
        double a = p.A, b = p.B; if (p.First) { a = f.Lower.Landing ? -f.Lower.Depth : Math.Min(-800, Num.Round(p.Long.SelectMany(x => x.L).Min(q => q.X) - 150, 50)); } if (p.Last) { b = f.Upper.Landing ? p.Len + f.Upper.Depth : Math.Max(p.Len + 800, Num.Round(p.Long.SelectMany(x => x.L).Max(q => q.X) + 150, 50)); }
        double S(double x) => x < 0 && p.First ? x : x > p.Len && p.Last ? f.Len + x - p.Len : p.S(x); double Step(double x) { double s = S(x); return s < 0 && p.First ? 0 : s >= f.Len - 1e-6 ? zu : Math.Min(f.N, Math.Floor(s / f.G + 1e-6) + 1) * f.R; }
        double Soffit(double x) { double z = m * S(x) - tv; if (p.First && !thick) z = Math.Max(z, -tl); if (p.First && thick) z = Math.Max(z, 0); if (p.Last) z = Math.Min(z, zu - tu); return z; }
        // betoni: shkelësit sipër (ngritjet gjenden me përgjysmim), faqja e poshtme e pllakës
        var up = new List<P2>(); double x0 = a, z0 = Step(a); up.Add(new(a, z0));
        for (double x = a + 5; ; x += 5) { x = Math.Min(x, b); double z = Step(x); if (Math.Abs(z - z0) > 1) { double lo = x0, hi = x; for (int i = 0; i < 12; i++) { double q = (lo + hi) / 2; if (Math.Abs(Step(q) - z0) > 1) hi = q; else lo = q; } up.Add(new(hi, z0)); up.Add(new(hi, z)); z0 = z; } x0 = x; if (x >= b) break; }
        up.Add(new(b, z0)); var down = new List<P2>(); double from = p.First && thick ? tv / m : a; int cells = (int)Math.Ceiling((b - from) / 25); for (int i = 0; i <= cells; i++) { double x = from + (b - from) * i / cells; down.Add(new(x, Soffit(x))); } down = Thin(down);
        var poly = up.Concat(Enumerable.Reverse(down)).ToList(); double sR = p.First && thick ? from + 600 : 0; if (p.First && thick) poly.AddRange(new P2[] { new(sR, 0), new(sR, -tl), new(a, -tl) });
        var pp = Geo.Clean(poly.Select(M).ToList(), 0.01); d.Add(new Hatch(pp, Layers.ConcreteFill)); d.Add(new PLine(pp, true, Layers.Concrete));
        if (p.First && !f.Lower.Landing) PileSheet.Zig(d, Mx(a, -tl - 60), Mx(a, 60)); if (p.Last && !f.Upper.Landing) PileSheet.Zig(d, Mx(b, zu - tu - 60), Mx(b, zu + 60)); if (p.First && thick) PileSheet.Zig(d, Mx(sR, -tl - 60), Mx(sR, 60));
        // hekurat: ato përgjatë me vijë, stafat anash, tërthoret me pika
        double Dot(double dia) => Math.Max(0.32, dia / 2 * k);
        foreach (var (bar, lo, hi) in p.Links) { d.Part = bar.Part; d.Add(new Line(M(lo), M(hi), Layers.BarThin)); }
        foreach (var (bar, l, _) in p.Long) { d.Part = bar.Part; d.Add(new PLine(l.Select(M).ToList(), false, Layers.Bar)); }
        foreach (var (bar, q) in p.Dots) { d.Part = bar.Part; d.Add(new Circle(M(q), Dot(bar.Dia), Layers.Bar, true)); }
        d.Part = null;
        // të shpalosura jashtë prerjes: ato poshtë nën krah, ato sipër mbi shkelësit
        var dir = new P2(f.G, f.R).Unit; var nrm = dir.Perp; double off0 = Math.Max(p.First && thick ? 24 : 16, (c.Cover + 600) * k); var under = new List<List<P2>>();
        int[] Levels(List<(PitBar Bar, List<P2> L, bool Top)> bs)
        {
            var lv = new int[bs.Count]; var used = new List<List<(double A, double B)>>();
            for (int i = 0; i < bs.Count; i++) { var pr = bs[i].L.Select(q => q.Dot(dir)).ToList(); (double A, double B) r0 = (pr.Min() - 300, pr.Max() + 300); int l = 0; while (l < used.Count && used[l].Any(x => x.A < r0.B && r0.A < x.B)) l++; if (l == used.Count) used.Add(new()); used[l].Add(r0); lv[i] = l; } return lv;
        }
        var notes = new List<StairSheet.BarTag>();
        foreach (bool top in new[] { false, true })
        {
            var bs = p.Long.Where(x => x.Top == top && !x.Bar.Name.StartsWith("lidhëse")).ToList(); var lv = Levels(bs);
            for (int i = 0; i < bs.Count; i++) { var bar = bs[i].Bar; var rel = bs[i].L[0] - bar.Path[0]; var sh = rel + nrm * (top ? f.R * f.CosA + 400 + lv[i] * 13 / k : -(off0 + lv[i] * 13) / k); notes.Add(StairSheet.Exploded(d, bar, sh, k, top)); if (!top) under.Add(bar.Path.Select(q => (q + sh) * k).ToList()); }
        }
        StairSheet.Settle(d, notes);
        // stafat, lidhëset dhe tërthoret: një etiketë për secilën, në trekëndëshin e lirë nën shufrat e shpalosura
        double tx = ((p.First ? 0 : a) + 0.62 * ((p.Last ? p.Len : b) - (p.First ? 0 : a))) * k; double Low(double x) => under.SelectMany(l => Enumerable.Range(1, l.Count - 1).Select(i => (A: l[i - 1], B: l[i]))).Where(s => Math.Min(s.A.X, s.B.X) <= x && Math.Max(s.A.X, s.B.X) >= x).Select(s => Math.Abs(s.B.X - s.A.X) < 1e-6 ? Math.Min(s.A.Y, s.B.Y) : s.A.Y + (s.B.Y - s.A.Y) * (x - s.A.X) / (s.B.X - s.A.X)).DefaultIfEmpty(Soffit(x / k) * k - 6).Min();
        var tags = new List<(PitBar Bar, P2 At)>(); if (p.Links.Count > 0) { var x = p.Links.MinBy(x => Math.Abs(x.Lo.X * k - tx)); tags.Add((x.Bar, M(x.Lo))); }
        foreach (var gr in p.Dots.GroupBy(x => x.Bar.Nr)) { var q = gr.MinBy(x => Math.Abs(x.At.X * k - tx) - 0.2 * x.At.Y * k); tags.Add((q.Bar, M(q.At))); } foreach (var x in p.Long.Where(x => x.Bar.Name.StartsWith("lidhëse"))) tags.Add((x.Bar, M(x.L[1])));
        double ty = Enumerable.Range(0, 12).Min(i => Low(tx + 2.5 * i)) - 10.5; foreach (var (bar, at) in tags.OrderBy(t => -t.At.X)) { d.Part = bar.Part; var q = new P2(tx, ty); tx -= 3; d.L(at, q, Layers.Thin); PileSheet.Tag(d, q, bar.Nr, bar.Name.StartsWith("shtesë") ? $"2Ø{bar.Dia:0} te çdo gju" : bar.Role == BarRole.Stirrup || bar.Name.StartsWith("lidhëse") ? Text(bar) : $"Ø{bar.Dia:0}/{Num.Cm5(bar.Spacing)} {(bar.Name.StartsWith("pushimi") ? "pushimi tërthor" : "")}".Trim(), true, 1.8); ty = q.Y - 4.5; }
        d.Part = null; var e = d.Extents; double yD = e.MinY - 6; var xs = new List<(double A, double B, string? T)>(); if (p.First && f.Lower.Landing) xs.Add((a, 0, null)); string? main = f.Helical ? $"{f.N - 1}×{Num.Step(f.G)}={Num.Cm(f.Len)} në bosht" : null;
        xs.Add((p.First ? 0 : a, p.Last ? p.Len : b, main)); if (p.Last && f.Upper.Landing) xs.Add((p.Len, b, null)); foreach (var x in xs) d.Add(new Dim(Mx(x.A, 0) with { Y = yD }, Mx(x.B, 0) with { Y = yD }, 0, scale, Layers.Dim, x.T));
        double za = p.First ? 0 : Step(a + 1), zb = p.Last ? zu : Step(b - 1), xV = e.MaxX + 6; if (zb - za > 1) d.Add(new Dim(new P2(xV, zb * k), new P2(xV, za * k), 0, scale, Layers.Dim, $"{Math.Round((zb - za) / f.R):0}×{Num.Step(f.R)}={Num.Cm(zb - za)}"));
        if (p.First) { string low = $"{Num.Level(f.Z0)}  {(f.Lower.Landing ? "pushimi" : c.Level)}"; d.LevelMark(Mx(a + 150, 0), low, "", Mx(a + 150, 0).X + 2.2 + TextMetrics.Width(low, 2.2) > -0.5); }
        if (p.Last) d.LevelMark(Mx(b - 150, zu), $"{Num.Level(f.Z1)}  {(f.Upper.Landing ? "pushimi" : c.LevelTo == Num.Level(f.Z1) ? "" : c.LevelTo)}".Trim(), "", true);
        var ee = d.Extents; d.ViewTitle(new P2(ee.MinX, ee.MaxY + 4), p.Title, $"SH. 1:{scale}"); return d;

        // hiq pikat në vijë të drejtë, që kontura të jetë me pak nyje
        static List<P2> Thin(List<P2> l) { var r = new List<P2>(l); for (int i = 1; i < r.Count - 1;) if (Geo.DistToSeg(r[i], r[i - 1], r[i + 1]) < 1.5) r.RemoveAt(i); else i++; return r; }
    }

    // ==================================================================================================================
    // prerja tërthore, tabelat dhe shënimet
    // ==================================================================================================================

    internal static Drawing Cross(CurveDesign c, int scale)
    {
        double k = 1.0 / scale; var f = c.F; var d = new Drawing("prerja tërthore") { Tag = Tag(c, scale) }; double B = f.Helical ? f.B : f.Legs.MaxBy(l => l.Len)!.W, T = f.T, o = c.Cover, dd = c.DiaD; int leg = f.Helical ? -1 : f.Legs.IndexOf(f.Legs.MaxBy(l => l.Len)!);
        var rc = new List<P2> { new(0, 0), new(B * k, 0), new(B * k, T * k), new(0, T * k) }; d.Add(new Hatch(rc, Layers.ConcreteFill)); d.Add(new PLine(rc, true, Layers.Concrete));
        var link = c.Sets.FirstOrDefault(s => s.Closed && s.Leg == leg) ?? c.Sets.First(s => s.Closed); d.Part = link.Bar.Part; double e = o + dd / 2; d.Add(new PLine(new List<P2> { new(e * k, e * k), new((B - e) * k, e * k), new((B - e) * k, (T - e) * k), new(e * k, (T - e) * k) }, true, Layers.Bar));
        P2 pb = default, pt = default; PitBar? bb = null, bt = null;
        foreach (bool top in new[] { false, true })
        {
            var s = c.Sets.First(s => !s.Cross && !s.Knee && s.Top == top && (s.Leg == leg || leg < 0)); d.Part = s.Bar.Part; int n = f.Helical ? (int)Math.Ceiling((B - 2 * (o + dd) - s.Bar.Dia) / s.Bar.Spacing - 1e-6) + 1 : s.Lines.Count; double x0 = o + dd + s.Bar.Dia / 2, x1 = B - x0, z = top ? T - x0 : x0; for (int i = 0; i < n; i++) { var q = new P2((x0 + (x1 - x0) * i / Math.Max(1, n - 1)) * k, z * k); d.Add(new Circle(q, Math.Max(0.4, s.Bar.Dia / 2 * k), Layers.Bar, true)); if (i == n - 2) { if (top) (pt, bt) = (q, s.Bar); else (pb, bb) = (q, s.Bar); } }
        }
        void Label(P2 at, P2 q, PitBar b, string t) { d.Part = b.Part; d.L(at, q, Layers.Thin); PileSheet.Tag(d, q, b.Nr, t, true, 1.8); }
        if (bt is not null) Label(pt, new P2(B * k + 4, T * k + 4), bt, $"Ø{bt.Dia:0}/{Num.Cm5(bt.Spacing)} sipër"); Label(new P2((B - e) * k, T * k / 2), new P2(B * k + 4, T * k / 2), link.Bar, $"StØ{link.Bar.Dia:0}/{Num.Cm5(link.Bar.Spacing)}"); if (bb is not null) Label(pb, new P2(B * k + 4, -4), bb, $"Ø{bb.Dia:0}/{Num.Cm5(bb.Spacing)} poshtë");
        d.Part = null; d.Add(new Dim(new P2(0, -9), new P2(B * k, -9), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(-4, T * k), new P2(-4, 0), 0, scale, Layers.Dim)); d.T(new P2(B * k / 2, T * k / 2), 1.6, "pingul me pjerrësinë", Layers.Text, HA.Center, VA.Middle);
        var x = d.Extents; d.ViewTitle(new P2(x.MinX, x.MaxY + 4), "PRERJA TËRTHORE E KRAHUT", $"SH. 1:{scale}"); return d;
    }

    static Drawing Checks(CurveDesign c) => Blocks.Table("KONTROLLET", new[] { "Kontrolli", "Neni", "Vlera", "Kufiri", "" }, new double[] { 74, 30, 34, 46, 6 }, c.Checks.Select(k => new[] { k.Name, k.Ref, k.Value, k.Limit, k.Ok ? "✓" : "✗" }));

    static List<string> Notes(VkProject p, Urim r, CurveDesign c)
    {
        var f = c.F; var n = new List<string>
        {
            $"Betoni {(c.Concrete.Length > 0 ? c.Concrete : p.Info.Concrete)}, çeliku {p.Info.Steel}, mbulesa {Num.Cm5(c.Cover)} cm. Gjatësitë në cm, kuotat në m.",
            $"Krahu: {f.N}×{Num.Step(f.R)} / {Num.Step(f.G)} cm në vijën e ecjes ({Num.F(f.Len / 1000, "0.00")} m në plan). Reaksionet llogaritëse poshtë {c.Forces.Low.V:0} kN, lart {c.Forces.High.V:0} kN.",
            $"Ngarkesat: krahu 25·(t/cosα + r/2), pushimi 25·t, veshja {Num.F(r.StairFinish, "0.0")} kN/m², e përkohshme {Num.F(r.StairLive, "0.0")} kN/m²; pEd = 1.35·G + 1.5·Q = {Num.F(c.PFlight, "0.0")} (krahu), {Num.F(c.PLanding, "0.0")} (pushimi) kN/m² në projeksion horizontal.",
            f.Helical ? "Llogaritja: krahu si sipërfaqe në hapësirë me elementë të fundmë (përkulja, përdredhja, përkulja anësore dhe forca normale bashkë); hekuri i çdo faqeje nga M, MT dhe N (EC2 6.1, 6.3)." : "Llogaritja: krahu si pllakë në plan me elementë të fundmë, me kthesat; hekuri i çdo faqeje nga M dhe MT (EC2 6.1, 6.3).",
            f.Helical ? "Kryesoret lakohen sipas rrezes së tyre: gjatësia e secilës te tabela; stafat vendosen radiale, hapi në vijën e ecjes." : "Kryesoret janë të drejta në çdo këmbë dhe vazhdojnë nëpër kthesë deri te faqja e jashtme, ku kthehen me këmbë; te kthesa shufrat e dy këmbëve kryqëzohen. \"L mesatare\": shufrat priten sipas konturës.",
            "Gjunjët: shufrat e faqes konkave kryqëzohen dhe vazhdojnë drejt ≥ lbd; faqja konvekse me shufër të përkulur (mandrina 4Ø). Stafat e mbyllura, grepat 135°.",
        };
        if (c.Forces.SideLen > 0) n.Add("Krahu mbështetet anash në mur: shufrat U lihen në mur para derdhjes së krahut, me krahët poshtë dhe sipër në pllakë."); if (c.Forces.NeedsFix) n.Add("Krahun e mban inkastrimi te pllakat e skajeve: formën (kallëpin) hiqe vetëm pasi betoni i pllakës dhe i krahut të ketë arritur fortësinë e plotë.");
        if (f.Helical && Math.Max(c.Forces.Low.H, c.Forces.High.H) > 1) n.Add($"Skajet shtyjnë horizontalisht {Math.Max(c.Forces.Low.H, c.Forces.High.H):0} kN: soletat dhe trarët e hapjes duhet ta marrin.");
        return n;
    }
}
