using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët K-SH të shkallëve konsol, sharrë dhe tërthore: prerja përgjatë krahut me shufrat në vendin e tyre, prerja tërthore me muret
/// dhe shufrat e shpalosura, detaji i shkelësit (konsol) ose i qoshes (sharrë), plani, pushimi me skemën e vet, kontrollet,
/// TABELA E HEKURIT dhe TABELA PËRMBLEDHËSE. Krahët dhe pushimi i një shkalle mbushin të njëjtën fletë.
/// </summary>
public static class StairOtherSheet
{
    const double Gap = PileSheet.Gap;

    public static List<Sheet> All(VkProject p, Urim r, List<FormDesign> cases, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info); var res = new List<Sheet>();
        foreach (var g in cases.GroupBy(c => c.Mark)) res.AddRange(PileSheet.Pack(g.ToList(), (part, pk) => Content(p, r, part, pk), next, x => (opt ?? SheetOptions.Auto).For("K-SH", x.Mark)).Select(x => x.Sheet));
        foreach (var sh in res) { opt?.Apply(sh, p, r); foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}"); }
        return res;
    }

    static string Floors(FormDesign c) => (c.Floors.Count > 1 ? $"{c.Floors[0]}÷{c.Floors[^1]}" : c.IsLanding ? c.Level : $"{c.Level}–{c.LevelTo}") + (c.At.Length > 0 ? $" ({c.At})" : "") + (c.Same > 1 ? $" (×{c.Same})" : "");
    static string Name(FormDesign c) => $"{c.Part} {Floors(c)}";
    static string What(StairForm f) => f switch { StairForm.Konsol => "SHKELËS KONSOL", StairForm.Sharre => "SHARRË", _ => "KRAH TËRTHOR MES MUREVE" };

    static PileSheet.Content Content(VkProject p, Urim r, List<FormDesign> part, SheetPick pk)
    {
        int ss = pk.View ?? 25, sp = pk.Detail ?? 50, sx = pk.Section ?? 20; var c0 = part[0]; bool many = part.Count > 1;
        var parts = part.Select(c => (C: c, V: Views(c, ss, sp, sx, many))).ToList();
        var sch = PileSheet.Schedule(part.SelectMany(c => c.Bars.Select(b => (b, c.Same)))); string tt = $"TABELA E HEKURIT – {c0.Mark}" + (many ? "" : " " + Name(c0));
        int n = sch.Rows.Count > 12 ? 2 : 1, per = (sch.Rows.Count + n - 1) / n; var tabs = Enumerable.Range(0, n).Select(k => Blocks.BarTable(sch, k == 0 ? tt : tt + " (vazhdim)", "shk.", k * per, per)).ToList();
        var sum = Blocks.SummaryTable(sch); var checks = part.Select(c => Checks(c, many)).ToList(); var draw = parts.SelectMany(x => x.V).ToList();
        var small = draw.Where(d => d.Extents.H < 75).ToList(); var big = draw.Except(small).ToList();
        var items = draw.Concat(tabs).Append(sum).Concat(checks).ToList();
        var alt = new List<List<Drawing>>
        {
            big.Concat(small).Concat(tabs).Concat(checks).Append(sum).ToList(),
            draw.Concat(checks).Concat(tabs).Append(sum).ToList(),
            big.Append(PileSheet.Stack(Gap, small.Append(sum).ToArray())).Concat(checks).Concat(tabs).ToList(),
            draw.Append(PileSheet.Stack(Gap, checks.Append(sum).ToArray())).Concat(tabs).ToList(),
            draw.Append(PileSheet.Stack(Gap, tabs.Append(sum).ToArray())).Append(PileSheet.Stack(Gap, checks.ToArray())).ToList(),
        };
        return new PileSheet.Content(items, Notes(p, r, part), $"SHKALLA {c0.Mark} – {What(c0.Form)} – ARMIMI", string.Join(", ", new[] { ss, sp, sx }.Concat(part.Any(c => !c.IsLanding && c.Form != StairForm.Terthore) ? new[] { 10 } : Array.Empty<int>()).Distinct().OrderBy(x => x).Select(x => $"1:{x}")), part.SelectMany(c => c.Warnings.Select(w => $"{c.Mark} {c.Part}: {w}")).Distinct().ToList())
        { Key = StairOther.SheetKey(c0), Owners = new() { c0.Mark }, Alt = alt };
    }

    /// <summary>Vizatimet e një tipi: për fletën dhe për dritaren e armimit.</summary>
    internal static List<Drawing> Views(FormDesign c, int ss, int sp, int sx, bool named = false)
    {
        string of = named ? " – " + Name(c).ToUpperInvariant() : "";
        if (c.IsLanding) return new() { Plan(c, ss, of, false), Plan(c, ss, of, true), LandCut(c, false, sx), LandCut(c, true, sx) };
        return c.Form switch
        {
            StairForm.Konsol => new() { Along(c, ss, of), StepCut(c, sx), StepBox(c, 10), Plan(c, sp, of) },
            StairForm.Sharre => new() { Along(c, ss, of), Corner(c, 10), FoldCut(c, sx), Plan(c, sp, of) },
            _ => new() { Along(c, ss, of), WallCut(c, sx), Plan(c, sp, of) },
        };
    }

    static string Tag(FormDesign c, int scale) => $"{StairDesign.Kind}:{(c.IsLanding ? c.Landing!.L.Id : c.F.Id)}@{scale}";
    static string Text(PitBar b) => $"{b.Count}{(b.Role == BarRole.Stirrup ? "St" : "")}Ø{b.Dia:0}" + (b.Spacing > 0 ? $"/{Num.Cm5(b.Spacing)}" : "") + $" {(b.Note == "L mesatare" ? "Lmes" : "L")}={Num.Cm(b.Length)}";
    static double Dot(double dia, double k) => Math.Max(0.32, dia / 2 * k);

    // ==================================================================================================================
    // shufrat në një prerje: ato në planin e prerjes si vija, të tjerat si pika
    // ==================================================================================================================

    /// <summary>Vizaton shufrat në koordinatat e prerjes (X, z nga nisja e krahut) dhe kthen vendet ku kapen etiketat.</summary>
    static List<(PitBar Bar, List<P2> At)> Bars(Drawing d, FormDesign c, Func<P3, (double X, double Off)> pr, double cut, double k, bool links = false)
    {
        var res = new List<(PitBar, List<P2>)>(); P2 Q(P3 q) => new(pr(q).X, q.Z - c.F.Z0);
        foreach (var s in c.Sets)
        {
            d.Part = s.Bar.Part; var at = new List<P2>(); var flat = s.Lines.Where(l => l.Max(q => pr(q).Off) - l.Min(q => pr(q).Off) < 5).ToList();
            if (flat.Count > 0)
            {
                double min = flat.Min(l => Math.Abs(pr(l[0]).Off - cut));
                foreach (var l in flat.Where(l => Math.Abs(pr(l[0]).Off - cut) < min + 1))
                {
                    var pts = l.Select(Q).ToList(); d.Add(new PLine(pts.Select(q => q * k).ToList(), s.Closed, Layers.Bar));
                    var seg = Enumerable.Range(0, s.Closed ? pts.Count : pts.Count - 1).Select(i => (A: pts[i], B: pts[(i + 1) % pts.Count])).Where(x => (x.B - x.A).Len > 60).OrderBy(x => x.A.Y + x.B.Y).First(); at.Add((seg.A + seg.B) / 2);
                }
            }
            else foreach (var l in s.Lines)
            {
                var hit = new List<P2>(); for (int i = 0; i < (s.Closed ? l.Count : l.Count - 1); i++) { var a = l[i]; var b = l[(i + 1) % l.Count]; double da = pr(a).Off - cut, db = pr(b).Off - cut; if (da * db < 0) hit.Add(Q(a + (b - a) * (da / (da - db)))); }
                if (links && s.Closed && hit.Count == 2) { d.L(hit[0] * k, hit[1] * k, Layers.BarThin); at.Add(hit.MinBy(q => q.Y)); }
                else foreach (var q in hit) { d.Add(new Circle(q * k, Dot(s.Bar.Dia, k), Layers.Bar, true)); at.Add(q); }
            }
            if (at.Count > 0) res.Add((s.Bar, at));
        }
        d.Part = null; return res;
    }

    static (double X, double Off) Side(FormDesign c, P3 q) { var v = q.XY - c.F.From; return (v.Dot(c.F.Dir), v.Dot(c.F.Dir.Perp)); }
    static (double X, double Off) Front(FormDesign c, P3 q) { var (s, w) = Side(c, q); return (w, s); }

    /// <summary>
    /// Etiketat nën prerje: vija treguese zbret drejt, shkrimi djathtas saj; më e majta rri më poshtë, kështu asnjë vijë nuk pret shkrim.
    /// </summary>
    static void Under(Drawing d, IEnumerable<(PitBar Bar, List<P2> At)> bars, double k, double from, double to, List<List<P2>> solid, Func<PitBar, string>? text = null)
    {
        var list = bars.GroupBy(b => b.Bar.Nr).Select(g => (g.First().Bar, At: g.SelectMany(x => x.At).ToList())).OrderBy(b => b.At.Average(q => q.X)).ToList(); if (list.Count == 0) return; var got = new List<(PitBar Bar, P2 At)>();
        // shkrimet dhe rrathët e shufrave të shpalosura nën prerje: vija treguese nuk kalon mbi ta
        var busy = new List<Box>(); foreach (var x in d.Items) if (x is Vk.Core.Drawing.Text or Circle { R: > 1 }) { var bx = Box.Empty; x.Extend(ref bx); busy.Add(bx); } bool Hits(P2 a) => busy.Any(b => b.MaxY < a.Y * k && a.X * k > b.MinX - 0.8 && a.X * k < b.MaxX + 0.8);
        for (int i = 0; i < list.Count; i++)
        {
            // vendi i dëshiruar shpërndahet njëtrajtësisht; dy vija treguese rrinë së paku 3 mm larg
            double want = from + (to - from) * (i + 0.5) / list.Count; var q = list[i].At.OrderBy(a => Math.Abs(a.X - want) + (got.Any(g => Math.Abs(g.At.X - a.X) * k < 3) ? 1e5 : 0) + (Hits(a) ? 5e4 : 0) + 0.15 * a.Y).First(); got.Add((list[i].Bar, q));
        }
        double Low(double x) { double y = 1e9; foreach (var s in solid) for (int i = 0; i < s.Count; i++) { var a = s[i]; var b = s[(i + 1) % s.Count]; if (Math.Min(a.X, b.X) > x || Math.Max(a.X, b.X) < x) continue; y = Math.Min(y, Math.Abs(b.X - a.X) < 1e-6 ? Math.Min(a.Y, b.Y) : a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X)); } return y; }
        double last = 1e9;
        foreach (var (bar, at) in got.OrderByDescending(g => g.At.X))
        {
            string t = (text ?? Text)(bar); double w = (TextMetrics.Width(t, 1.8) + 8) / k, y = at.Y * k; for (int i = 0; i <= 24; i++) y = Math.Min(y, Low(at.X - 40 + (w + 40) * i / 24) * k); y = Math.Min(y - 6, last - 5); last = y;
            d.Part = bar.Part; var p = new P2(at.X * k, y); d.L(at * k, p, Layers.Thin); PileSheet.Tag(d, p, bar.Nr, t, true, 1.8);
        }
        d.Part = null;
    }

    /// <summary>Etiketat në një kolonë djathtas prerjes, sipas lartësisë së shufrës.</summary>
    static void Right(Drawing d, List<(PitBar Bar, P2 At, string Text)> tags, double x)
    {
        double y = 1e9; foreach (var (bar, at, t) in tags.OrderByDescending(t => t.At.Y).ThenBy(t => t.At.X)) { y = Math.Min(at.Y + 2, y - 5); d.Part = bar.Part; var q = new P2(x, y); d.L(at, q, Layers.Thin); PileSheet.Tag(d, q, bar.Nr, t, true, 1.8); } d.Part = null;
    }

    static void Fill(Drawing d, List<P2> poly, double k) { var o = Geo.Clean(poly.Select(q => q * k).ToList(), 0.01); d.Add(new Hatch(o, Layers.ConcreteFill)); d.Add(new PLine(o, true, Layers.Concrete)); }
    static void Title(Drawing d, string t, int scale) { var e = d.Extents; d.ViewTitle(new P2(e.MinX, e.MaxY + 4), t, $"SH. 1:{scale}"); }

    // ==================================================================================================================
    // prerja përgjatë krahut
    // ==================================================================================================================

    /// <summary>Betoni i prerjes përgjatë krahut (s, z nga nisja): krahu me pllakat e skajeve; konsolet si blloqe më vete.</summary>
    static List<List<P2>> Solid(FormDesign c, double a, double b, out bool thick, out double past)
    {
        var f = c.F; double zu = f.N * f.R, tl = f.Lower.T, tu = f.Upper.T, T = f.T, G = f.G, R = f.R, Lh = f.Lh; thick = !f.Lower.Landing && (f.Lower.Ground || tl > 1.5 * T); past = 0; var res = new List<List<P2>>();
        List<P2> Up() { var u = new List<P2> { new(a, 0) }; for (int i = 0; i < f.N; i++) { u.Add(new(i * G, i * R)); u.Add(new(i * G, (i + 1) * R)); } u.Add(new(b, zu)); return u; }
        if (f.Form == StairForm.Konsol)
        {
            res.Add(new() { new(a, 0), new(thick ? 600 : 0, 0), new(thick ? 600 : 0, -tl), new(a, -tl) }); past = thick ? 600 : 0;
            if (T <= R + 1) for (int i = 0; i < f.N - 1; i++) { double z = (i + 1) * R; res.Add(new() { new(i * G, z - T), new((i + 1) * G, z - T), new((i + 1) * G, z), new(i * G, z) }); }
            else { var u = Up(); u.RemoveAt(0); u.RemoveAt(0); u.RemoveAt(u.Count - 1); u.RemoveAt(u.Count - 1); u.Add(new(Lh, (f.N - 1) * R)); u = u.Distinct().ToList(); for (int i = f.N - 2; i >= 0; i--) { u.Add(new((i + 1) * G, (i + 1) * R - T)); u.Add(new(i * G, (i + 1) * R - T)); } res.Add(u); }
            res.Add(new() { new(Lh, zu - tu), new(b, zu - tu), new(b, zu), new(Lh, zu) }); return res;
        }
        var poly = Up(); poly.Add(new(b, zu - tu));
        if (f.Form == StairForm.Sharre)
        {
            poly.Add(new(Lh + T, zu - tu)); for (int i = f.N - 1; i >= 1; i--) { double z = i * R - T; poly.Add(new(i * G + T, z)); poly.Add(new((i - 1) * G + T, z)); }
            if (thick) { past = T + 500; if (R - T <= 0) { poly.RemoveAt(poly.Count - 1); poly.RemoveAt(poly.Count - 1); poly.Add(new(G + T, 0)); past = G + T + 300; } else poly.Add(new(T, 0)); poly.Add(new(past, 0)); poly.Add(new(past, -tl)); } else poly.Add(new(T, -tl));
        }
        else
        {
            double m = f.Slope, tv = f.Tv; poly.Add(new((zu - tu + tv) / m, zu - tu)); if (thick) { past = tv / m + 200; poly.Add(new(tv / m, 0)); poly.Add(new(past, 0)); poly.Add(new(past, -tl)); } else poly.Add(new((tv - tl) / m, -tl));
        }
        poly.Add(new(a, -tl)); res.Add(Geo.Clean(poly, 1)); return res;
    }

    static Drawing Along(FormDesign c, int scale, string of)
    {
        var f = c.F; double k = 1.0 / scale, zu = f.N * f.R; var d = new Drawing("prerja a") { Tag = Tag(c, scale) }; P2 M(double x, double z) => new(x * k, z * k); double cut = CutW(c);
        double deep = c.Form == StairForm.Terthore && !f.Lower.Landing && (f.Lower.Ground || f.Lower.T > 1.5 * f.T) ? (f.Lower.T + 100 + 200 * f.Slope) * f.CosA * k : 14, lo = c.Sets.SelectMany(s => s.Lines).SelectMany(l => l).Min(q => Side(c, q).X), hi = c.Sets.SelectMany(s => s.Lines).SelectMany(l => l).Max(q => Side(c, q).X);
        double a = f.Lower.Landing ? -f.Lower.Depth : Math.Min(-600, lo - 150), b = f.Upper.Landing ? f.Lh + f.Upper.Depth : Math.Max(f.Lh + 600, hi + 150); var solid = Solid(c, a, b, out bool thick, out double past);
        foreach (var s in solid) Fill(d, s, k); if (!f.Lower.Landing) PileSheet.Zig(d, M(a, -f.Lower.T - 60), M(a, 60)); if (!f.Upper.Landing) PileSheet.Zig(d, M(b, zu - f.Upper.T - 60), M(b, zu + 60)); if (thick) PileSheet.Zig(d, M(past, -f.Lower.T - 60), M(past, 60));
        var bars = Bars(d, c, q => Side(c, q), cut, k); var dir = new P2(f.G, f.R).Unit; var nrm = dir.Perp;
        if (c.Form == StairForm.Terthore)
        {
            // shufrat përgjatë dalin të shpalosura jashtë prerjes; tërthoret me nga një etiketë
            var notes = new List<StairSheet.BarTag>();
            foreach (bool top in new[] { false, true })
            {
                var used = new List<List<(double A, double B)>>();
                foreach (var s in c.Sets.Where(s => !s.Cross && s.Top == top && s.Bar.Name.StartsWith("mbajt") == false))
                {
                    var l = s.Lines[0].Select(q => new P2(Side(c, q).X, q.Z - f.Z0)).ToList(); var pr = l.Select(q => q.Dot(dir)).ToList(); (double A, double B) r0 = (pr.Min() - 300, pr.Max() + 300); int lv = 0; while (lv < used.Count && used[lv].Any(x => x.A < r0.B && r0.A < x.B)) lv++; if (lv == used.Count) used.Add(new()); used[lv].Add(r0);
                    var sh = l[0] - s.Bar.Path[0] + nrm * (top ? f.R * f.CosA + (14 + lv * 13) / k : -(deep + lv * 13) / k); notes.Add(StairSheet.Exploded(d, s.Bar, sh, k, top));
                    // etiketat e tërthoreve rrinë nën shufrat e shpalosura
                    if (!top) { var strip = s.Bar.Path.Select(q => q + sh - nrm * (4 / k)).ToList(); solid.Add(strip.Concat(Enumerable.Reverse(strip)).ToList()); }
                }
            }
            StairSheet.Settle(d, notes);
            bars = bars.Where(b => c.Sets.Any(s => s.Bar == b.Bar && (s.Cross || s.Bar.Name.StartsWith("mbajt")))).ToList();
        }
        Under(d, bars, k, thick ? past + 100 : f.G, f.Lh * 0.8, solid, x => c.Form == StairForm.Konsol && x.Spacing <= 0 ? $"{x.Count / (f.N - 1)}Ø{x.Dia:0} {(x.Part == "sipër" ? "sipër" : "poshtë")} për shkelës" : c.Form == StairForm.Konsol ? $"StØ{x.Dia:0}/{Num.Cm5(x.Spacing)}" : x.Part == "sipër" && c.Form == StairForm.Terthore ? $"UØ{x.Dia:0}/{Num.Cm5(x.Spacing)} te muret" : Text(x));
        // kuotat dhe nivelet
        var e = d.Extents; double yD = e.MinY - 6; if (f.Lower.Landing) d.Add(new Dim(new P2(a * k, yD), new P2(0, yD), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(0, yD), new P2(f.Lh * k, yD), 0, scale, Layers.Dim, $"{f.N - 1}×{Num.Step(f.G)}={Num.Cm(f.Lh)}")); if (f.Upper.Landing) d.Add(new Dim(new P2(f.Lh * k, yD), new P2(b * k, yD), 0, scale, Layers.Dim));
        double xV = e.MaxX + 6; d.Add(new Dim(new P2(xV, zu * k), new P2(xV, 0), 0, scale, Layers.Dim, $"{f.N}×{Num.Step(f.R)}={Num.Cm(zu)}"));
        string low = $"{Num.Level(f.Z0)}  {(f.Lower.Landing ? "pushimi" : c.Level)}"; var lm = M(a + 150, 0); d.LevelMark(lm, low, "", lm.X + 2.2 + TextMetrics.Width(low, 2.2) > -0.5); d.LevelMark(M(b - 150, zu), $"{Num.Level(f.Z1)}  {(f.Upper.Landing ? "pushimi" : c.LevelTo == Num.Level(f.Z1) ? "" : c.LevelTo)}".Trim(), "", true);
        Title(d, of.Length > 0 ? "PRERJA a-a" + of : "PRERJA a-a PËRGJATË KRAHUT", scale); return d;
    }

    /// <summary>Vija e prerjes a-a: te mesi, te krahu tërthor pranë murit (ku priten edhe U-të), te konsoli pranë rrënjës.</summary>
    static double CutW(FormDesign c) => c.Form switch { StairForm.Sharre => (c.F.W0 + c.F.W1) / 2, StairForm.Konsol => c.Side > 0 ? c.F.W1 - 200 : c.F.W0 + 200, _ => c.F.W1 - Math.Min(300, c.F.B / 4) };

    // ==================================================================================================================
    // prerjet tërthore dhe detajet
    // ==================================================================================================================

    /// <summary>Konsoli: shkelësi dhe muri, shufrat sipër dhe poshtë edhe të shpalosura.</summary>
    static Drawing StepCut(FormDesign c, int scale)
    {
        var f = c.F; double k = 1.0 / scale, B = f.B, T = f.T; var w = (c.Left ?? c.Right)!; var d = new Drawing("prerja b") { Tag = Tag(c, scale) }; double h = Math.Max(300, c.Hook + 100); P2 M(double x, double z) => new(x * k, z * k);
        Fill(d, new() { new(0, 0), new(B, 0), new(B, -h), new(B + w.T, -h), new(B + w.T, T + h), new(B, T + h), new(B, T), new(0, T) }, k); foreach (double z in new[] { -h, T + h }) PileSheet.Zig(d, M(B - 80, z), M(B + w.T + 80, z));
        var top = c.Sets.First(s => s.Bar.Part == "sipër").Bar; var low = c.Sets.First(s => s.Bar.Part == "kryesoret").Bar; var st = c.Sets.First(s => s.Closed); double tip = c.Side > 0 ? f.W0 : f.W1, o = c.Cover + c.DiaD / 2;
        d.Part = st.Bar.Part; var xs = st.Lines.Take(st.Bar.Count / (f.N - 1)).Select(l => Math.Abs(Side(c, l[0]).Off - tip)).OrderBy(x => x).ToList(); foreach (double x in xs) d.L(M(x, o), M(x, T - o), Layers.BarThin);
        foreach (var b in new[] { top, low }) { d.Part = b.Part; d.Add(new PLine(b.Path.Select(q => q * k).ToList(), false, Layers.Bar)); }
        StairSheet.Exploded(d, top, new P2(0, h + 9 / k), k, true); StairSheet.Exploded(d, low, new P2(0, -h - 11 / k), k, false);
        double xl = xs[xs.Count / 2]; d.Part = st.Bar.Part; d.L(M(xl, T - o), M(xl, T) + new P2(0, 6), Layers.Thin); PileSheet.Tag(d, M(xl, T) + new P2(0, 6), st.Bar.Nr, $"{xs.Count}StØ{c.DiaD:0}/{Num.Cm5(c.SD)}", false, 1.8); d.Part = null;
        double y = -7; d.Add(new Dim(new P2(0, y), new P2(B * k, y), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(-4, T * k), new P2(-4, 0), 0, scale, Layers.Dim)); double yw = -h * k - 5; d.Add(new Dim(new P2(B * k, yw), new P2((B + w.T) * k, yw), 0, scale, Layers.Dim)); d.T(M(B + w.T, T / 2) + new P2(2, 0), 1.8, w.Name.StartsWith("muri") ? "muri" : w.Name, Layers.Text, HA.Left, VA.Middle);
        Title(d, "PRERJA b-b – SHKELËSI NGA MURI", scale); return d;
    }

    /// <summary>Konsoli: shkelësi i prerë, me stafën dhe shufrat e tij.</summary>
    static Drawing StepBox(FormDesign c, int scale)
    {
        var f = c.F; double k = 1.0 / scale, G = f.G, T = f.T, o = c.Cover + c.DiaD / 2, i0 = c.Cover + c.DiaD; var d = new Drawing("shkelësi") { Tag = Tag(c, scale) }; P2 M(double x, double z) => new(x * k, z * k); Fill(d, new() { new(0, 0), new(G, 0), new(G, T), new(0, T) }, k);
        var st = c.Sets.First(s => s.Closed).Bar; d.Part = st.Part; d.Add(new PLine(new List<P2> { M(o, o), M(G - o, o), M(G - o, T - o), M(o, T - o) }, true, Layers.Bar)); var tags = new List<(PitBar, P2, string)> { (st, M(G - o, T / 2), $"StØ{c.DiaD:0}/{Num.Cm5(c.SD)}") };
        foreach (var (part, n, dia, top) in new[] { ("sipër", c.NT, c.DiaT, true), ("kryesoret", c.NB, c.DiaB, false) }) { var b = c.Sets.First(s => s.Bar.Part == part).Bar; d.Part = part; double e = i0 + dia / 2; for (int i = 0; i < n; i++) { var q = M(n > 1 ? e + (G - 2 * e) * i / (n - 1) : G / 2, top ? T - e : e); d.Add(new Circle(q, Dot(dia, k), Layers.Bar, true)); if (i == n - 1) tags.Add((b, q, $"{n}Ø{dia:0} {(top ? "sipër" : "poshtë")}")); } }
        Right(d, tags, G * k + 5); d.Add(new Dim(new P2(0, -6), new P2(G * k, -6), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(-4, T * k), new P2(-4, 0), 0, scale, Layers.Dim)); Title(d, "SHKELËSI", scale); return d;
    }

    /// <summary>Sharra: qoshet e një shkelësi me stafat e kryqëzuara dhe tërthoret.</summary>
    static Drawing Corner(FormDesign c, int scale)
    {
        var f = c.F; double k = 1.0 / scale, G = f.G, R = f.R, T = f.T, o = c.Cover + c.DiaB / 2, kn = c.Cover + c.DiaB + c.DiaD / 2, s0 = -0.45 * G, s1 = G + T + 0.35 * G; var d = new Drawing("detaji i qoshes") { Tag = Tag(c, scale) }; P2 M(double x, double z) => new(x * k, z * k);
        Fill(d, new() { new(s0, 0), new(0, 0), new(0, R), new(G, R), new(G, 2 * R), new(s1, 2 * R), new(s1, 2 * R - T), new(G + T, 2 * R - T), new(G + T, R - T), new(T, R - T), new(T, -T), new(s0, -T) }, k); PileSheet.Zig(d, M(s0, -T - 40), M(s0, 40)); PileSheet.Zig(d, M(s1, 2 * R - T - 40), M(s1, 2 * R + 40));
        var tread = c.Sets.First(s => s.Bar.Name == "stafat e shkelësit").Bar; var riser = c.Sets.First(s => s.Bar.Name == "stafat e ngritësit").Bar; var tr = c.Sets.First(s => s.Bar.Name == "tërthore te qoshet").Bar;
        void Loop(double a, double b, double z0, double z1) => d.Add(new PLine(new List<P2> { M(a + o, z0 + o), M(b - o, z0 + o), M(b - o, z1 - o), M(a + o, z1 - o) }, true, Layers.Bar));
        d.Part = tread.Part; Loop(0, G + T, R - T, R); Loop(0, T, -T, R); Loop(G, G + T, R - T, 2 * R); d.Add(new PLine(new List<P2> { M(s0, -T + o), M(T - o, -T + o), M(T - o, -o), M(s0, -o) }, false, Layers.Bar)); d.Add(new PLine(new List<P2> { M(s1, 2 * R - T + o), M(G + o, 2 * R - T + o), M(G + o, 2 * R - o), M(s1, 2 * R - o) }, false, Layers.Bar));
        d.Part = tr.Part; foreach (var (s, z) in new[] { (0.0, 0.0), (0.0, R), (G, R), (G, 2 * R) }) foreach (double x in new[] { s + kn, s + T - kn }) foreach (double y in new[] { z - kn, z - T + kn }) d.Add(new Circle(M(x, y), Dot(c.DiaD, k), Layers.Bar, true));
        var e = d.Extents; Right(d, new() { (riser, M(G + T - o, R + 0.35 * (R - T)), $"StØ{c.DiaB:0}/{Num.Cm5(c.SB)} {riser.Text}"), (tr, M(G + T - kn, R - T + kn), $"4Ø{c.DiaD:0} te çdo qoshe"), (tread, M(G * 0.75, R - T + o), $"StØ{c.DiaB:0}/{Num.Cm5(c.SB)} {tread.Text}") }, e.MaxX + 5);
        d.Add(new Dim(M(0, -T) + new P2(0, -5), M(G, -T) + new P2(0, -5), 0, scale, Layers.Dim)); d.Add(new Dim(M(s0, R) + new P2(-4, 0), M(s0, 0) + new P2(-4, 0), 0, scale, Layers.Dim)); d.Add(new Dim(M(s0, 0) + new P2(-4, 0), M(s0, -T) + new P2(-4, 0), 0, scale, Layers.Dim)); d.Add(new Dim(M(G, 2 * R) + new P2(0, 4), M(G + T, 2 * R) + new P2(0, 4), 0, scale, Layers.Dim)); Title(d, "DETAJI I QOSHEVE", scale); return d;
    }

    /// <summary>Sharra: shkelësi i prerë tërthor – stafat sipas hapit, tërthoret me vijë.</summary>
    static Drawing FoldCut(FormDesign c, int scale)
    {
        var f = c.F; double k = 1.0 / scale, B = f.B, T = f.T, o = c.Cover + c.DiaB / 2, kn = c.Cover + c.DiaB + c.DiaD / 2; var d = new Drawing("prerja b") { Tag = Tag(c, scale) }; P2 M(double x, double z) => new(x * k, z * k); Fill(d, new() { new(0, 0), new(B, 0), new(B, T), new(0, T) }, k);
        var st = c.Sets.First(s => s.Bar.Name == "stafat e shkelësit"); var tr = c.Sets.First(s => s.Bar.Name == "tërthore te qoshet").Bar; d.Part = tr.Part; foreach (double z in new[] { kn, T - kn }) d.L(M(c.Cover, z), M(B - c.Cover, z), Layers.Bar); d.Part = st.Bar.Part; double last = 0; foreach (double w in st.Lines.Take(st.Bar.Count / (f.N - 1)).Select(l => Side(c, l[0]).Off - f.W0)) { foreach (double z in new[] { o, T - o }) d.Add(new Circle(M(w, z), Dot(c.DiaB, k), Layers.Bar, true)); last = w; }
        Right(d, new() { (st.Bar, M(last, T - o), $"StØ{c.DiaB:0}/{Num.Cm5(c.SB)}"), (tr, M(B - c.Cover - 10, kn), $"Ø{c.DiaD:0} L={Num.Cm(tr.Length)}") }, B * k + 5); d.Add(new Dim(new P2(0, -6), new P2(B * k, -6), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(-4, T * k), new P2(-4, 0), 0, scale, Layers.Dim)); Title(d, "PRERJA b-b – SHKELËSI", scale); return d;
    }

    /// <summary>Krahu tërthor: pllaka mes dy mureve, pingul me pjerrësinë; shufrat edhe të shpalosura.</summary>
    static Drawing WallCut(FormDesign c, int scale)
    {
        var f = c.F; double k = 1.0 / scale, B = f.B, T = f.T, L = c.Left!.T, R = c.Right!.T, h = 300; var d = new Drawing("prerja b") { Tag = Tag(c, scale) }; P2 M(double x, double z) => new(x * k, z * k);
        // majtas në fletë muri djathtas (W0): shihet në drejtimin e ngjitjes, nga e majta te e djathta = nga W1 te W0
        Fill(d, new() { new(-L, -h), new(0, -h), new(0, 0), new(B, 0), new(B, -h), new(B + R, -h), new(B + R, T + h), new(B, T + h), new(B, T), new(0, T), new(0, T + h), new(-L, T + h) }, k); foreach (double z in new[] { -h, T + h }) { PileSheet.Zig(d, M(-L - 80, z), M(80, z)); PileSheet.Zig(d, M(B - 80, z), M(B + R + 80, z)); }
        double yb = c.Cover + c.DiaB / 2, yu = c.Cover + c.DiaT / 2; var main = c.Sets.First(s => s.Bar.Part == "kryesoret").Bar; d.Part = main.Part; d.L(M(c.Cover, yb), M(B - c.Cover, yb), Layers.Bar);
        var us = c.Sets.Where(s => s.Bar.Shape == "U").Select(s => s.Bar).ToList(); PitBar Of(double t) => us.MinBy(b => Math.Abs(b.Path[0].X - c.Leg - (t - 30)))!;
        foreach (var (t, left) in new[] { (L, true), (R, false) }) { var b = Of(t); d.Part = b.Part; double emb = t - 30; d.Add(new PLine(b.Path.Select(q => M(left ? q.X - emb : B + emb - q.X, yu + q.Y)).ToList(), false, Layers.Bar)); }
        var dist = c.Sets.First(s => s.Bar.Name == "përgjatë ecjes poshtë").Bar; var hold = c.Sets.First(s => s.Bar.Name.StartsWith("mbajt")); d.Part = dist.Part; double zd = Math.Max(yb + c.DiaB / 2, yu + c.DiaT / 2) + c.DiaD / 2, zh = T - c.Cover - c.DiaT - 4; P2 pd = default, ph = default;
        for (int i = 0; i < dist.Count; i++) { pd = M(B / 2 + (i - (dist.Count - 1) / 2.0) * dist.Spacing, zd); d.Add(new Circle(pd, Dot(c.DiaD, k), Layers.Bar, true)); } foreach (var l in hold.Lines) { var q = M(f.W1 - Side(c, l[0]).Off, zh); d.Add(new Circle(q, Dot(8, k), Layers.Bar, true)); if (q.X > ph.X && q.X < B * k * 0.75) ph = q; }
        d.Part = null; StairSheet.Exploded(d, main, new P2(c.Cover, -h - 9 / k), k, false); var ub = Of(L); OpenU(d, ub, M(-(L - 30), T + h) + new P2(0, 6), k);
        if (Of(R) is var ur && ur != ub) { d.Part = ur.Part; OpenU(d, ur, M(B / 2 + 100, T + h) + new P2(0, 6), k); }
        d.Part = dist.Part; var a1 = new P2(pd.X, -5); d.L(pd, a1, Layers.Thin); PileSheet.Tag(d, a1, dist.Nr, $"Ø{c.DiaD:0}/{Num.Cm5(c.SD)} përgjatë", false, 1.8); var a2 = new P2(ph.X, T * k + 5); d.L(ph, a2, Layers.Thin); PileSheet.Tag(d, a2, hold.Bar.Nr, $"Ø8/25 mbajtëse", false, 1.8); d.Part = null;
        double y = -11; d.Add(new Dim(new P2(0, y), new P2(B * k, y), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(-L * k, y), new P2(0, y), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(B * k, y), new P2((B + R) * k, y), 0, scale, Layers.Dim)); d.Add(new Dim(new P2(-L * k - 4, T * k), new P2(-L * k - 4, 0), 0, scale, Layers.Dim)); Title(d, "PRERJA b-b – PINGUL ME PJERRËSINË", scale); return d;
    }

    /// <summary>Shufra U e shpalosur: krahët dhe baza me gjatësitë, etiketa sipër.</summary>
    static void OpenU(Drawing d, PitBar b, P2 o, double k)
    {
        d.Part = b.Part; var pts = b.Path.Select(q => o + q * k).ToList(); d.Add(new PLine(pts, false, Layers.Bar)); double leg = b.Path[0].X, h = b.Path[2].Y; d.Part = null;
        d.T(new P2((pts[0].X + pts[1].X) / 2, pts[0].Y - 0.8), 1.7, Num.Cm(leg), Layers.Text, HA.Center, VA.Top); d.T(new P2(pts[1].X - 0.8, (pts[1].Y + pts[2].Y) / 2), 1.7, Num.Cm(h), Layers.Text, HA.Right, VA.Middle); d.T(new P2((pts[2].X + pts[3].X) / 2, pts[2].Y + 0.8), 1.7, Num.Cm(leg), Layers.Text, HA.Center, VA.Bottom);
        d.Part = b.Part; PileSheet.Tag(d, new P2(pts[1].X, pts[2].Y + 6), b.Nr, Text(b), true, 1.8); d.Part = null;
    }

    // ==================================================================================================================
    // pushimi: dy prerjet
    // ==================================================================================================================

    /// <summary>Pushimi i prerë përgjatë krahut (c-c) ose paralel me ngritjet (d-d).</summary>
    static Drawing LandCut(FormDesign c, bool across, int scale)
    {
        var lf = c.Landing!; var ld = lf.L; double k = 1.0 / scale, T = ld.T, zt = ld.Z - c.F.Z0, D = ld.Depth, W = lf.W1 - lf.W0; var d = new Drawing(across ? "prerja d" : "prerja c") { Tag = Tag(c, scale) };
        // s nga nisja e krahut: pushimi poshtë shkon majtas, ai lart djathtas
        double e0 = lf.Low ? 0 : c.F.Lh, sg = lf.Low ? -1 : 1; (double X, double Off) Pr(P3 q) { var (s, w) = Side(c, q); return across ? (w - lf.W0, s) : (s, w); }
        double x0 = across ? 0 : Math.Min(e0, e0 + sg * D), x1 = across ? W : Math.Max(e0, e0 + sg * D), h = 300; P2 M(double x, double z) => new(x * k, (z + zt) * k);
        var poly = new List<P2> { new(x0, zt - T), new(x1, zt - T), new(x1, zt), new(x0, zt) }; var walls = new List<(double A, double B)>();
        if (across) { if (lf.Right is { } hr) walls.Add((-hr.T, 0)); if (lf.Left is { } hl) walls.Add((W, W + hl.T)); if (lf.Band is { } bd && walls.Count == 0) { double at = bd.At - lf.W0; walls.Add((at - 125, at + 125)); } }
        foreach (var (a, b) in walls) if (a >= x1 || b <= x0) Fill(d, new() { new(a, zt - T - h), new(b, zt - T - h), new(b, zt + h), new(a, zt + h) }, k); else Fill(d, new() { new(a, zt - T - h), new(b, zt - T - h), new(b, zt - T), new(a, zt - T) }, k);
        Fill(d, poly, k); foreach (var (a, b) in walls) { PileSheet.Zig(d, M(a - 60, -T - h), M(b + 60, -T - h)); if (a >= x1 || b <= x0) PileSheet.Zig(d, M(a - 60, h), M(b + 60, h)); }
        var bars = Bars(d, c, Pr, across ? e0 + sg * Math.Min(D / 2, lf.Band is { } bb ? Math.Max(200, bb.Width / 2) : D / 2) : (lf.W0 + lf.W1) / 2 + 30, k); double clear = walls.Count == 0 ? T : T + h; var box = new List<List<P2>> { new() { new(x0 - 400, zt - clear), new(x1 + 400, zt - clear) } };
        Under(d, bars, k, x0 + 0.05 * (x1 - x0), x0 + 0.75 * (x1 - x0), box, b => $"{(b.Spacing > 0 ? $"Ø{b.Dia:0}/{Num.Cm5(b.Spacing)}" : $"{b.Count}Ø{b.Dia:0}")} {(b.Name.StartsWith("brezi") ? "brezi" : b.Shape == "U" ? "nga muri" : string.Join(" e ", c.Bars.Where(x => x.Nr == b.Nr).Select(x => x.Name.EndsWith("sipër") ? "sipër" : "poshtë").Distinct()))}");
        var e = d.Extents; d.Add(new Dim(new P2(x0 * k, e.MinY - 5), new P2(x1 * k, e.MinY - 5), 0, scale, Layers.Dim)); d.Add(new Dim(M(x0, 0) + new P2(-4, 0) + new P2(walls.Any(w => w.B <= x0) ? -(walls.Min(w => -w.A)) * k : 0, 0), M(x0, -T) + new P2(-4, 0) + new P2(walls.Any(w => w.B <= x0) ? -(walls.Min(w => -w.A)) * k : 0, 0), 0, scale, Layers.Dim));
        Title(d, across ? "PRERJA d-d E PUSHIMIT" : "PRERJA c-c E PUSHIMIT", scale); return d;
    }

    // ==================================================================================================================
    // plani
    // ==================================================================================================================

    /// <summary>Plani i krahut (ose i pushimit): muret, shkelësit, shufrat dhe vijat e prerjeve. <paramref name="top"/>: vetëm shufrat e asaj faqeje.</summary>
    static Drawing Plan(FormDesign c, int scale, string of, bool? top = null)
    {
        var f = c.F; double k = 1.0 / scale; var d = new Drawing(top == true ? "plani sipër" : top == false ? "plani poshtë" : "plani") { Tag = Tag(c, scale) }; var body = c.IsLanding ? c.Landing!.L.Outline : f.Outline; var lands = c.IsLanding ? new List<StairPlate>() : c.Around.ToList(); var bb = Geo.BoundsOf(body.Concat(lands.SelectMany(l => l.Outline)).ToList());
        P2 M(P2 q) => new((q.X - bb.MinX) * k, (q.Y - bb.MinY) * k); P2 At(double s, double w) => M(f.From + f.Dir * s + f.Dir.Perp * w); var zones = new List<List<P2>>(); var used = new List<Box>(); double barLo = 0, barHi = f.Lh;
        void Wall(double s0, double s1, double w0, double w1) { var o = new List<P2> { At(s0, w0), At(s1, w0), At(s1, w1), At(s0, w1) }; d.Add(new Hatch(o, Layers.ConcreteFill)); d.Add(new PLine(o, true, Layers.Concrete)); zones.Add(o); }
        foreach (var ld in lands) { var o = ld.Outline.Select(M).ToList(); d.Add(new Hatch(o, Layers.PlanSlabOther)); d.Add(new PLine(o, true, Layers.Concrete)); zones.Add(o); }
        var main = body.Select(M).ToList(); d.Add(new PLine(main, true, Layers.Concrete)); zones.Add(main); var u = f.Dir;
        if (!c.IsLanding)
        {
            if (c.Left is { } l) Wall(0, f.Lh, f.W1, f.W1 + l.T); if (c.Right is { } rr) Wall(0, f.Lh, f.W0 - rr.T, f.W0); for (int i = 0; i < f.N; i++) d.L(At(i * f.G, f.W0), At(i * f.G, f.W1), Layers.Thin);
            var a = At(0, 0); var b = At(f.Lh, 0); d.L(a, b, Layers.Thin); d.Add(new Circle(a, 0.6, Layers.Text, true)); d.Add(new Hatch(new List<P2> { b, b - u * 2.4 + u.Perp * 0.8, b - u * 2.4 - u.Perp * 0.8 }, Layers.Text));
        }
        else
        {
            var lf = c.Landing!; double e0 = lf.Low ? 0 : f.Lh, sg = lf.Low ? -1 : 1, D = lf.L.Depth; if (lf.Left is { } l) Wall(e0, e0 + sg * D, lf.W1, lf.W1 + l.T); if (lf.Right is { } rr) Wall(e0, e0 + sg * D, lf.W0 - rr.T, lf.W0); if (lf.Left is null && lf.Right is null && lf.Band is { } bd) { Wall(e0 - sg * 400, e0, bd.At - 125, bd.At + 125); }
            if (lf.L.SupportFound || lf.L.Supposed is not null) { string t = lf.L.SupportFound ? lf.L.Support : "tra (i supozuar)"; double tw = TextMetrics.Width(t, 1.6); var q = At(e0 + sg * D, lf.W0) + u * (sg * 2.4) + u.Perp * (tw / 2 + 2); d.T(q, 1.6, t, Layers.Text, HA.Center, VA.Middle, Upright(u.Perp)); used.Add(Rot(q, u.Perp, tw / 2 + 0.5, 1.2)); }
        }
        // shufrat: një vijë për secilën; te krahu tërthor një shufër tip me vijën e shpërndarjes; stafat e konsolit me vijë të hollë
        bool Within(P2 q) => zones.Any(z => Geo.Inside(z, q) || Geo.DistToPoly(z, q) < 2.6); var tags = new List<(PitBar Bar, P2 At, P2 Out)>();
        foreach (var s in c.Sets.Where(s => top is null ? (c.Form != StairForm.Konsol || s.Bar.Part != "kryesoret") && !s.Bar.Name.Contains("ngritës") && s.Bar.Name != "tërthore te qoshet" && !(c.Form == StairForm.Terthore && !s.Cross) : s.Bar.Name == "U nga muri te pushimi" || s.Top == top))
        {
            bool thin = s.Closed && c.Form == StairForm.Konsol; d.Part = s.Bar.Part; if (!c.IsLanding && c.Form == StairForm.Terthore) { Typical(s); continue; } if (!s.Cross) { barLo = Math.Min(barLo, s.Lines.Min(l => l.Min(q => Side(c, q).X))); barHi = Math.Max(barHi, s.Lines.Max(l => l.Max(q => Side(c, q).X))); } var seen = new HashSet<string>(); var lines = new List<(P2 A, P2 B)>();
            foreach (var l in s.Lines) { var pts = l.Select(q => q.XY).ToList(); var (a, b) = Far(pts); if ((b - a).Len < 30) continue; if (!seen.Add($"{Num.K(a.X, 5)},{Num.K(a.Y, 5)},{Num.K(b.X, 5)},{Num.K(b.Y, 5)}")) continue; lines.Add((M(a), M(b))); d.L(M(a), M(b), thin ? Layers.BarThin : Layers.Bar); }
            if (lines.Count == 0 || thin || tags.Any(t => t.Bar.Nr == s.Bar.Nr)) continue; var mid = Geo.Centroid(main); var ln = lines[Math.Min(lines.Count - 1, (int)(lines.Count * (0.42 + 0.16 * (tags.Count % 3))))]; var end = (ln.A - mid).Len > (ln.B - mid).Len ? ln.A : ln.B; var o = (end - (ln.A + ln.B) / 2).Unit; tags.Add((s.Bar, end - o * Math.Min(3, (ln.A - ln.B).Len * 0.2), o));
        }
        d.Part = null;
        foreach (var ld in lands) { string t = $"pushimi {Num.Level(ld.Z)}"; var q = Geo.Centroid(ld.Outline.Select(M).ToList()); double tw = TextMetrics.Width(t, 1.8) / 2 + 0.6; d.Add(new Hatch(new List<P2> { q + new P2(-tw, -1.5), q + new P2(tw, -1.5), q + new P2(tw, 1.5), q + new P2(-tw, 1.5) }, Layers.PlanMask)); d.T(q, 1.8, t, Layers.Text, HA.Center, VA.Middle); }
        // vijat e prerjeve
        if (!c.IsLanding) { double cw = CutW(c), l0 = lands.Any(l => l.Id == f.Lower.Id) ? f.Lower.Depth : 0, l1 = lands.Any(l => l.Id == f.Upper.Id) ? f.Upper.Depth : 0; Cut(At(Math.Min(-l0, barLo), cw) - u * 5, At(Math.Max(f.Lh + l1, barHi), cw) + u * 5, u.Perp * (c.Form == StairForm.Konsol ? c.Side : 1), "a"); double sm = f.G * (Math.Floor((f.N - 1) * 0.7) + 0.5), wl = c.Left?.T ?? 0, wr = c.Right?.T ?? 0; Cut(At(sm, f.W0 - wr) - u.Perp * 5, At(sm, f.W1 + wl) + u.Perp * 5, u, "b"); }
        else if (top == false) { var lf = c.Landing!; double e0 = lf.Low ? 0 : f.Lh, sg = lf.Low ? -1 : 1, D = lf.L.Depth, cw = (lf.W0 + lf.W1) / 2 + 30, sm = e0 + sg * Math.Min(D / 2, lf.Band is { } b ? Math.Max(200, b.Width / 2) : D / 2), wl = lf.Left?.T ?? 0, wr = lf.Right?.T ?? 0; Cut(At(e0, cw) - u * (sg * 5), At(e0 + sg * D, cw) + u * (sg * (lf.L.SupportFound || lf.L.Supposed is not null ? 9 : 5)), u.Perp, "c"); Cut(At(sm, lf.W0 - wr) - u.Perp * 5, At(sm, lf.W1 + wl) + u.Perp * 5, u, "d"); }
        // shkrimi shkon djathtas: e djathta rri më afër, që vija e së majtës të mos e presë
        foreach (var (bar, at, o) in tags.OrderBy(t => Math.Abs(t.Out.Y) > Math.Abs(t.Out.X) ? (t.Out.Y > 0 ? 1 : 2) : 0).ThenByDescending(t => t.At.X))
        {
            d.Part = bar.Part; string t = Text(bar); double w = TextMetrics.Width(t, 1.8) + 6; bool right = o.X >= -0.05; var best = at; for (int i = 0; i < 50; i++) { var q = at + o * (4 + i * 1.5); var bx = right ? new Box(q.X, q.Y - 1.9, q.X + w, q.Y + 1.9) : new Box(q.X - w, q.Y - 1.9, q.X, q.Y + 1.9); best = q; if (!Enumerable.Range(0, 9).Any(j => Within(new P2(bx.MinX + bx.W * j / 8, q.Y))) && !used.Any(x => x.Overlaps(bx, 0.6))) { used.Add(bx); break; } }
            d.Add(new Circle(at, 0.45, Layers.Bar, true)); d.L(at, best, Layers.Thin); PileSheet.Tag(d, best, bar.Nr, t, right, 1.8);
        }
        d.Part = null;
        // kuotat: gjerësia dhe gjatësia, jashtë shenjave
        {
            double s0 = c.IsLanding ? (c.Landing!.Low ? -c.Landing.L.Depth : f.Lh) : 0, s1 = c.IsLanding ? (c.Landing!.Low ? 0 : f.Lh + c.Landing.L.Depth) : f.Lh, w0 = c.IsLanding ? c.Landing!.W0 : f.W0, w1 = c.IsLanding ? c.Landing!.W1 : f.W1; var ex = d.Extents; double Reach(P2 n) { var cs = new[] { new P2(ex.MinX, ex.MinY), new P2(ex.MaxX, ex.MinY), new P2(ex.MinX, ex.MaxY), new P2(ex.MaxX, ex.MaxY) }; return cs.Max(q => q.Dot(n)); }
            bool skew = Math.Min(Math.Abs(u.X), Math.Abs(u.Y)) > 0.02; void Row(P2 a, P2 b, P2 n) { double off = skew ? 14 : Reach(n) - a.Dot(n) + 4; d.Add(new Dim(a, b, (b - a).Unit.Perp.Dot(n) > 0 ? off : -off, scale, Layers.Dim)); }
            Row(At(s0, w0), At(s1, w0), Pick(u.Perp)); Row(At(s0, w0), At(s0, w1), Pick(u));
        }
        Title(d, (c.IsLanding ? $"PUSHIMI {Num.Level(c.Landing!.L.Z)} – SHUFRAT {(top == true ? "SIPËR" : "POSHTË")}" : "PLANI" + of), scale); return d;

        // një shufër tip dhe vija e hollë ku shpërndahet, me pikë te shufra
        void Typical(CurveSet s)
        {
            bool uu = s.Bar.Shape == "U"; foreach (bool plus in uu ? new[] { true, false } : new[] { true })
            {
                var l = s.Lines.Where(l => !uu || Side(c, l[1]).Off > (f.W0 + f.W1) / 2 == plus).ToList(); if (l.Count == 0) continue; var x = l[(int)(l.Count * (uu ? 0.2 : 0.52))]; double sx = Side(c, x[0]).X, a = l.Min(q => q.Min(v => Side(c, v).X)), b = l.Max(q => q.Max(v => Side(c, v).X)), w0 = x.Min(q => Side(c, q).Off), w1 = x.Max(q => Side(c, q).Off), wm = uu ? (plus ? f.W1 - 120 : f.W0 + 120) : (f.W0 + f.W1) / 2 + 150;
                d.L(At(sx, w0), At(sx, w1), Layers.Bar); a = Math.Max(a, 0); b = Math.Min(b, f.Lh); d.L(At(a, wm), At(b, wm), Layers.Thin); foreach (double e in new[] { a, b }) d.L(At(e, wm) - u.Perp * 1.2, At(e, wm) + u.Perp * 1.2, Layers.Thin); d.Add(new Circle(At(sx, wm), 0.5, Layers.Bar, true));
                if (tags.All(t => t.Bar.Nr != s.Bar.Nr)) tags.Add((s.Bar, At(sx, plus ? w1 : w0) - u.Perp * (plus ? 1.5 : -1.5), u.Perp * (plus ? 1 : -1)));
            }
        }
        static Box Rot(P2 q, P2 dir, double half, double hh) { double ex = Math.Abs(dir.X) * half + Math.Abs(dir.Y) * hh, ey = Math.Abs(dir.Y) * half + Math.Abs(dir.X) * hh; return new Box(q.X - ex, q.Y - ey, q.X + ex, q.Y + ey); }
        void Cut(P2 a, P2 b, P2 look, string n) { PileSheet.Cut(d, a, b, look, n); foreach (var q in new[] { a, b }) used.Add(new Box(q.X - 4, q.Y - 4, q.X + 4, q.Y + 4)); }
        // kuotat poshtë dhe majtas
        static P2 Pick(P2 n) => Math.Abs(n.Y) > Math.Abs(n.X) ? (n.Y < 0 ? n : n * -1) : (n.X < 0 ? n : n * -1);
        static double Upright(P2 v) { v = v.Canon; return Math.Atan2(v.Y, v.X); }
        static (P2 A, P2 B) Far(List<P2> l) { (P2 A, P2 B) r = (l[0], l[^1]); double m = 0; for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) if ((l[i] - l[j]).Len > m) { m = (l[i] - l[j]).Len; r = (l[i], l[j]); } return r; }
    }

    // ==================================================================================================================
    // tabelat dhe shënimet
    // ==================================================================================================================

    static Drawing Checks(FormDesign c, bool named) => Blocks.Table("KONTROLLET" + (named ? " – " + Name(c).ToUpperInvariant() : ""), new[] { "Kontrolli", "Neni", "Vlera", "Kufiri", "" }, new double[] { 82, 32, 40, 46, 6 }, c.Checks.Select(k => new[] { k.Name, k.Ref, k.Value, k.Limit, k.Ok ? "✓" : "✗" }));

    static List<string> Notes(VkProject p, Urim r, List<FormDesign> part)
    {
        var c = part[0]; var f = c.F; var fl = part.FirstOrDefault(x => !x.IsLanding); var n = new List<string> { $"Betoni {(c.Concrete.Length > 0 ? c.Concrete : p.Info.Concrete)}, çeliku {p.Info.Steel}, mbulesa {Num.Cm5(c.Cover)} cm. Gjatësitë në cm, kuotat në m." };
        n.Add($"Krahu: {f.N}×{Num.Step(f.R)} / {Num.Step(f.G)} cm. Ngarkesat: pesha 25 kN/m³, veshja {Num.F(r.StairFinish, "0.0")} kN/m², e përkohshme {Num.F(r.StairLive, "0.0")} kN/m²" + (c.Form == StairForm.Konsol ? $" ose Qk = {Num.F(r.StairPoint, "0.#")} kN te maja e shkelësit (jo bashkë)" : "") + $"; pEd = {(fl is null ? Num.F(part[0].PLanding, "0.0") + " (pushimi)" : Num.F(fl.PFlight, "0.0") + " (krahu)" + (fl.PLanding > 0 && (fl.F.Lower.Landing || fl.F.Upper.Landing) ? $", {Num.F(fl.PLanding, "0.0")} (pushimi)" : ""))} kN/m².");
        if (fl is not null) n.Add(c.Form switch
        {
            StairForm.Konsol => "Çdo shkelës punon vetë si konsol nga muri. Shufrat sipër futen në mur para derdhjes së tij, deri te faqja tjetër, me këmbën poshtë; në mur kalojnë brenda rrjetës së tij.",
            StairForm.Sharre => $"Llogaritja: trau i palosur në vijë; seksioni punues është trashësia t. Te qoshet stafat e shkelësit dhe të ngritësit kryqëzohen rreth 4 shufrave tërthore; momenti i qoshes merret {Num.F(100 * r.StairFoldEta, "0")} % e seksionit.",
            _ => "Krahu punon tërthor, nga muri në mur: kryesoret janë paralel me ngritjet. Shufrat U lihen në mure para derdhjes së krahut dhe hapen në pllakë pas heqjes së kallëpit të murit.",
        });
        if (part.FirstOrDefault(x => x.IsLanding) is { Landing: { } lf }) n.Add($"Pushimi: {lf.Scheme}" + (lf.Band is { } b ? $"; brezi {Num.Cm(b.Width)} cm te skaji nga krahu e çon ngarkesën te muri." : "."));
        n.Add("Stafat të mbyllura, grepat 135°. Kallëpi hiqet pasi betoni i krahut dhe i mbështetjeve të ketë arritur fortësinë e plotë."); return n;
    }
}
