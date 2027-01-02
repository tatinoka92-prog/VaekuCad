using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e shkallëve K-SH (si RUBINI K-SH-04 dhe Objekti D K.36, me ngjyrat VAEKU):
/// - për çdo krah prerja gjatësore 1:25 me betonin, shkelësit, pllakat e skajeve dhe mbështetjen e pushimit; hekurat në formën
///   e vërtetë (gjunjët me kryqëzim) dhe të shpalosur jashtë prerjes me brinjët në cm dhe "(n) nØd/s L=";
/// - plani 1:50 me krahët, shkelësit, rrugën e ecjes, pushimin dhe vijat e prerjeve; prerja tërthore 1:20;
/// - tabela e të dhënave të projektimit, TABELA E HEKURIT me skicat dhe TABELA PËRMBLEDHËSE; shënimet në shiritin e titullit.
/// Shkallët e njëjta në disa kate bashkohen (×n) dhe tabela numëron copat për të gjitha.
/// </summary>
public static class StairSheet
{
    const double Gap = PileSheet.Gap, TH = 2.0;

    public static List<Sheet> All(VkProject p, Urim r, List<StairCaseDesign> cases, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        // një tip shkalle në fletë (pozicionet 1.. të vetat); tipet e njëjta në disa kate janë bashkuar më parë (×n)
        var res = cases.SelectMany(sc => PileSheet.Pack(new List<StairCaseDesign> { sc }, (part, pk) => Content(p, r, part, pk), next, x => (opt ?? SheetOptions.Auto).For("K-SH", x.Mark))).Select(x => x.Sheet).ToList();
        foreach (var sh in res)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    static PileSheet.Content Content(VkProject p, Urim r, List<StairCaseDesign> part, SheetPick pk)
    {
        int ss = pk.View ?? 25, sp = pk.Detail ?? 50, sx = pk.Section ?? 20;
        // prerjet e krahëve me radhë, pastaj plani me prerjen tërthore, pastaj tabelat: rreshtat thyhen vetë sipas gjerësisë së
        // fletës (Urimi: fleta më e vogël që nxë – A2 horizontale në vend të A1/A0)
        var draws = part.Select(sc => (Cuts: sc.Flights.Select(fd => Section(sc, fd, ss)).ToList(), Plan: Plan(sc, sp), Cross: Cross(sc.Flights[0], sx))).ToList();
        var sch = PileSheet.Schedule(part.SelectMany(sc => sc.Bars.Select(b => (b, sc.Same))));
        string tt = "TABELA E HEKURIT – " + string.Join(", ", part.Select(Name));
        // tabela në 1, 2 ose 3 kolona
        Drawing[] Tabs(int n)
        {
            int per = (sch.Rows.Count + n - 1) / n;
            return Enumerable.Range(0, n).Select(k => Blocks.BarTable(sch, k == 0 ? tt : tt + " (vazhdim)", "shk.", k * per, per)).ToArray();
        }
        var tabs = Tabs(sch.Rows.Count > 10 ? 2 : 1);
        var sum = Blocks.SummaryTable(sch);
        var data = DataTable(part);
        var a = draws.SelectMany(x => x.Cuts.Append(PileSheet.Stack(Gap, x.Plan, x.Cross))).ToList();
        var b = draws.SelectMany(x => x.Cuts.Append(x.Plan).Append(x.Cross)).ToList();
        var items = a.Append(PileSheet.Stack(Gap, data, sum)).Concat(tabs).ToList();
        var alt = new List<List<Drawing>>
        {
            // krahu i parë me planin, i dyti me të dhënat: kur dy prerjet nuk nxënë krah për krah
            draws.SelectMany(x => x.Cuts.Take(1).Append(PileSheet.Stack(Gap, x.Plan, x.Cross)).Concat(x.Cuts.Skip(1))).Append(PileSheet.Stack(Gap, data, sum)).Concat(tabs).ToList(),
            a.Concat(tabs).Append(PileSheet.Stack(Gap, data, sum)).ToList(),
            b.Append(PileSheet.Stack(Gap, data, sum)).Concat(tabs).ToList(),
            draws.SelectMany(x => x.Cuts.Append(x.Plan)).Append(PileSheet.Stack(Gap, draws.Select(x => x.Cross).Append(data).Append(sum).ToArray())).Concat(tabs).ToList(),
            a.Append(data).Append(sum).Concat(tabs).ToList(),
        };
        if (sch.Rows.Count > 12)
        {
            var three = Tabs(3);
            foreach (var l in alt.Prepend(items).ToList()) alt.Add(l.Where(x => !tabs.Contains(x)).Concat(three).ToList());
        }
        var warns = part.SelectMany(sc => sc.Warnings.Select(w => $"{sc.Mark}: {w}")).Distinct().ToList();
        string title = part.Count == 1 ? $"SHKALLA {Name(part[0])} – ARMIMI" : $"SHKALLËT {string.Join(", ", part.Select(Name))} – ARMIMI";
        return new PileSheet.Content(items, Notes(p, r, part), title, $"1:{ss}, 1:{sp}, 1:{sx}", warns)
        {
            Key = string.Join(", ", part.Select(x => $"{x.Mark} {x.Level}")), Owners = part.Select(x => x.Mark).Distinct().ToList(), Alt = alt,
        };
    }

    static string Name(StairCaseDesign sc) =>
        (sc.Floors.Count > 1 ? $"{sc.Mark} {sc.Levels[0]}÷{sc.Levels[^1]}" : $"{sc.Mark} {sc.Level}–{sc.LevelTo}") + (sc.At.Length > 0 ? $" ({sc.At})" : "") + (sc.Same > 1 ? $" (×{sc.Same})" : "");

    // ==================================================================================================================
    // prerja gjatësore e krahut
    // ==================================================================================================================

    internal static Drawing Section(StairCaseDesign sc, FlightDesign fd, int scale)
    {
        var f = fd.F; double k = 1.0 / scale;
        var d = new Drawing($"prerja {fd.Cut}") { Tag = $"{StairDesign.Kind}:{fd.F.Id}@{scale}" };
        P2 M(P2 q) => new(q.X * k, q.Y * k);
        P2 Mx(double s, double z) => new(s * k, z * k);
        double zu = f.Z1 - f.Z0, tl = f.Lower.T, tu = f.Upper.T, m = f.Slope, tv = f.Tv;
        double s0 = fd.S0, s1 = fd.S1;
        // cungjet e soletës/radierit sa të mbajnë shufrat që futen në to
        var allS = fd.Bars.Where(b => b.Path.Count > 0).SelectMany(b => b.Path.Select(q => q.X)).ToList();
        bool openLo = !f.Lower.Landing && !(f.Lower.Ends && s0 <= -f.Lower.Room + 1), openHi = !f.Upper.Landing && !(f.Upper.Ends && s1 >= f.Lh + f.Upper.Room - 1);
        if (openLo && allS.Count > 0) s0 = Math.Min(s0, Math.Max(Num.Round(allS.Min() - 150, 50), -f.Lower.Room));
        if (openHi && allS.Count > 0) s1 = Math.Max(s1, Math.Min(Num.Round(allS.Max() + 150, 50), f.Lh + f.Upper.Room));
        // ---- betoni
        var top = new List<P2>();
        for (int i = 0; i < f.N; i++) { top.Add(new P2(i * f.G, i * f.R)); top.Add(new P2(i * f.G, (i + 1) * f.R)); }
        var soffHi = new P2((zu - tu + tv) / m, zu - tu);
        var poly = new List<P2>();
        bool thick = f.Lower.Holds(f.T);
        double sR = 0;
        if (thick)
        {
            var soff0 = new P2(tv / m, 0);
            sR = soff0.X + 600;
            poly.Add(new P2(s0, -tl)); poly.Add(new P2(s0, 0)); poly.AddRange(top);
            poly.Add(new P2(s1, zu)); poly.Add(new P2(s1, zu - tu)); poly.Add(soffHi); poly.Add(soff0);
            poly.Add(new P2(sR, 0)); poly.Add(new P2(sR, -tl));
        }
        else
        {
            var soffLo = new P2((tv - tl) / m, -tl);
            poly.Add(new P2(s0, -tl)); poly.Add(new P2(s0, 0)); poly.AddRange(top);
            poly.Add(new P2(s1, zu)); poly.Add(new P2(s1, zu - tu)); poly.Add(soffHi); poly.Add(soffLo);
        }
        var pp = Geo.Clean(poly.Select(M).ToList(), 0.01);
        d.Add(new Hatch(pp, Layers.ConcreteFill));
        d.Add(new PLine(pp, true, Layers.Concrete));
        // skajet e prera (soleta / radieri vazhdojnë)
        if (openLo) PileSheet.Zig(d, Mx(s0, -tl - 60), Mx(s0, 60));
        if (openHi) PileSheet.Zig(d, Mx(s1, zu - tu - 60), Mx(s1, zu + 60));
        if (thick) PileSheet.Zig(d, Mx(sR, -tl - 60), Mx(sR, 60));
        // mbështetja e pushimit
        foreach (var (pl, lower) in new[] { (f.Lower, true), (f.Upper, false) })
        {
            if (!pl.Landing) continue;
            double edge = lower ? s0 : s1, zt = lower ? 0 : zu, dir = lower ? -1 : 1;
            if (pl.Support.StartsWith("muri"))
            {
                var a = Mx(edge, zt - pl.T - 700); var b = Mx(edge + dir * 250, zt + 500);
                var rc = new List<P2> { a, new P2(b.X, a.Y), b, new P2(a.X, b.Y) };
                d.Add(new Hatch(rc, Layers.ConcreteFill));
                d.Add(new PLine(rc, true, Layers.Concrete));
                PileSheet.Zig(d, new P2(a.X, a.Y), new P2(b.X, a.Y));
                PileSheet.Zig(d, new P2(a.X, b.Y), new P2(b.X, b.Y));
                // emri i murit larg shufrave të shpalosura: te pushimi i sipërm ato bien poshtë tij, te i poshtmi sipër tij
                if (lower) d.T(Mx(edge + dir * 125, zt - pl.T - 760), 1.7, pl.Support, Layers.Text, HA.Center, VA.Top);
                else d.T(Mx(edge + dir * 125, zt + 560), 1.7, pl.Support, Layers.Text, HA.Center, VA.Bottom);
            }
            else
            {
                // trau i pushimit (i modeluar ose i supozuar: me vijë të ndërprerë)
                double bw = 250, bh = 400;
                var a = Mx(edge - dir * bw, zt - bh); var b = Mx(edge, zt - pl.T);
                var rc = new List<P2> { a, new P2(b.X, a.Y), b, new P2(a.X, b.Y) };
                d.Add(new PLine(rc, false, pl.SupportFound ? Layers.Concrete : Layers.Hidden));
                if (pl.SupportFound) d.Add(new Hatch(new List<P2> { a, new P2(b.X, a.Y), b, new P2(a.X, b.Y) }, Layers.ConcreteFill));
                // teksti jashtë skajit, në mes të lartësisë së traut (larg shufrave të shpalosura poshtë)
                d.T(Mx(edge + dir * 120, zt - bh + 60), 1.7, pl.SupportFound ? pl.Support : "tra pushimi 25×40 (i supozuar)", Layers.Text, dir > 0 ? HA.Left : HA.Right, VA.Bottom);
            }
        }
        // ---- hekurat në prerje
        double rDot(double dia) => Math.Max(0.32, dia / 2 * k);
        var main = fd.Bars.Where(b => b.Name.StartsWith("kryesoret") || b.Name.StartsWith("poshtë") || b.Name.StartsWith("sipër")).ToList();
        foreach (var b in main) { d.Part = b.Part; d.Add(new PLine(b.Path.Select(M).ToList(), false, Layers.Bar)); }
        d.Part = fd.Bars.First(b => b.Name == "shpërndarëse poshtë").Part;
        // shpërndarëset (pika) mbi kryesoret poshtë dhe nën ato sipër, në krah; pushimi tërthor në të dy faqet
        var u = new P2(f.G, f.R).Unit; var nrm = u.Perp;
        var distB = fd.Bars.First(b => b.Name == "shpërndarëse poshtë");
        var distT = fd.Bars.First(b => b.Name == "shpërndarëse sipër");
        var extra = fd.Bars.First(b => b.Name.StartsWith("shtesë"));
        var p3 = main.First(b => b.Name.StartsWith("sipër te gjuri i poshtëm")).Path;
        var p5 = main.First(b => b.Name.StartsWith("sipër te gjuri i sipërm")).Path;
        var (bA, bB) = fd.Slope();
        double offB = (fd.DiaB + fd.DiaD) / 2, offT = (fd.DiaT + fd.DiaD) / 2;
        P2? firstDotB = null, firstDotT = null;
        int nb = distB.Count;
        for (int i = 0; i < nb; i++)
        {
            var q = bA + (bB - bA).Unit * (i * fd.SD) + nrm * offB;
            if ((q - bA).Len > (bB - bA).Len) break;
            d.Add(new Circle(M(q), rDot(fd.DiaD), Layers.Bar, true));
            if (i == nb / 2) firstDotB = M(q);
        }
        foreach (var seg in new[] { (p3[0], p3[1]), (p5[0], p5[1]) })
        {
            double len = (seg.Item2 - seg.Item1).Len;
            int n = (int)Math.Floor(len / fd.SDT) + 1;
            for (int i = 0; i < n; i++)
            {
                var q = seg.Item1 + (seg.Item2 - seg.Item1).Unit * (i * fd.SDT) - nrm * offT;
                d.Add(new Circle(M(q), rDot(fd.DiaD), Layers.Bar, true));
                if (firstDotT is null && i == n / 2) firstDotT = M(q);
            }
        }
        d.Part = null;
        // 2Ø8 te gjunjtë konkavë (te kryqëzimet)
        var kneeTop = M(new P2(0, -fd.Cover - fd.DiaT - fd.DiaD / 2));
        var kneeBot = M(StairDesignAccess.KneeHi(f, fd.Cover) + new P2(0, fd.Cover + fd.DiaB + fd.DiaD / 2));
        foreach (var q in new[] { kneeTop, kneeBot }) { d.Add(new Circle(q, rDot(8), Layers.Bar, true)); d.Add(new Circle(q + new P2(1.0, 0), rDot(8), Layers.Bar, true)); }
        // pushimi tërthor (pika) – në prerjen e pushimit
        var landBar = sc.LandingBars.FirstOrDefault(); d.Part = landBar?.Part;
        foreach (var (pl, lower) in new[] { (f.Lower, true), (f.Upper, false) })
        {
            if (!pl.Landing || landBar is null) continue;
            double zt = lower ? 0 : zu, a0 = lower ? s0 : (f.N - 1) * f.G, a1 = lower ? 0 : s1;
            double zb = zt - pl.T + fd.Cover + fd.DiaB + fd.DiaD / 2, ztt = zt - fd.Cover - fd.DiaT - fd.DiaD / 2;
            int n = (int)Math.Floor((a1 - a0 - 2 * fd.Cover) / landBar.Spacing) + 1;
            for (int i = 0; i < n; i++)
            {
                double s = a0 + fd.Cover + i * landBar.Spacing;
                d.Add(new Circle(Mx(s, zb), rDot(landBar.Dia), Layers.Bar, true));
                d.Add(new Circle(Mx(s, ztt), rDot(landBar.Dia), Layers.Bar, true));
            }
            // etiketa jashtë skajit të pushimit, në mes të trashësisë
            double sEdge = lower ? s0 : s1, sDot = lower ? a0 + fd.Cover : a0 + fd.Cover + (n - 1) * landBar.Spacing;
            var at = Mx(sDot, ztt);
            double past = pl.Support.StartsWith("muri") ? 250 * k + 3 : 5;      // përtej murit që mban pushimin, jo mbi të
            var lt = Mx(sEdge, zt - pl.T / 2) + new P2(lower ? -past : past, 0);
            d.L(at, lt, Layers.Thin);
            PileSheet.Tag(d, lt, landBar.Nr, $"Ø{landBar.Dia:0}/{Num.Cm5(landBar.Spacing)} poshtë e sipër", !lower, 1.8);
        }

        d.Part = null;
        // ---- të shpalosura jashtë prerjes: poshtë (−n) kryesoret e poshtme, sipër (+n) ato të sipërme
        var bottoms = main.Where(b => !b.Name.StartsWith("sipër")).ToList();
        var tops = main.Where(b => b.Name.StartsWith("sipër")).ToList();
        double off0 = Math.Max(16, (fd.Cover + 600) * k);
        // nivelet: shufrat që nuk mbivendosen përgjatë krahut ndajnë të njëjtin nivel
        int[] Levels(List<PitBar> bs)
        {
            var lv = new int[bs.Count];
            var used = new List<List<(double A, double B)>>();
            for (int i = 0; i < bs.Count; i++)
            {
                var pr = bs[i].Path.Select(q => q.Dot(u)).ToList();
                (double A, double B) r0 = (pr.Min() - 300, pr.Max() + 300);
                int l = 0;
                while (l < used.Count && used[l].Any(x => x.A < r0.B && r0.A < x.B)) l++;
                if (l == used.Count) used.Add(new());
                used[l].Add(r0); lv[i] = l;
            }
            return lv;
        }
        var lb = Levels(bottoms); var lt0 = Levels(tops);
        var tags = new List<BarTag>();
        for (int i = 0; i < bottoms.Count; i++) tags.Add(Exploded(d, bottoms[i], nrm * -(off0 + lb[i] * 13) / k, k, false));
        for (int i = 0; i < tops.Count; i++) tags.Add(Exploded(d, tops[i], nrm * ((f.R * f.CosA + 400) + lt0[i] * 13 / k), k, true));
        Settle(d, tags);
        // shpërndarëset: etiketa te pikat
        d.Part = distB.Part;
        if (firstDotB is { } fb)
        {
            var lt = fb + new P2(6, -5);
            d.L(fb, lt, Layers.Thin);
            PileSheet.Tag(d, lt, distB.Nr, $"{distB.Count}Ø{distB.Dia:0}/{Num.Cm5(distB.Spacing)}", true, 1.8);
        }
        {
            // poshtë-majtas, nën pllakën e poshtme (larg shufrave të shpalosura): 2Ø8 te gjuri dhe shpërndarëset sipër
            var lt = new P2(kneeTop.X - 9, -f.Lower.T * k - 6);
            d.Part = null; d.L(kneeTop, lt, Layers.Thin);
            PileSheet.Tag(d, lt, extra.Nr, $"2Ø{extra.Dia:0} te çdo gju", false, 1.8);
            d.Part = distT.Part;
            if (firstDotT is { } ft)
            {
                var l2 = lt + new P2(0, -4.5);
                d.L(ft, l2, Layers.Thin);
                PileSheet.Tag(d, l2, distT.Nr, $"{distT.Count}Ø{distT.Dia:0}/{Num.Cm5(distT.Spacing)} sipër", false, 1.8);
            }
        }

        // ---- kuotat dhe nivelet
        d.Part = null;
        var e = d.Extents;
        double yD = e.MinY - 6;
        var xs = new List<(double A, double B, string? Ov)>();
        if (f.Lower.Landing) xs.Add((s0, 0, null));
        xs.Add((0, (f.N - 1) * f.G, $"{f.N - 1}×{Num.Step(f.G)}={Num.Cm(f.Lh)}"));
        if (f.Upper.Landing) xs.Add(((f.N - 1) * f.G, s1, null));
        foreach (var x in xs) d.Add(new Dim(Mx(x.A, 0) with { Y = yD }, Mx(x.B, 0) with { Y = yD }, 0, scale, Layers.Dim, x.Ov));
        double xV = Math.Max(e.MaxX, Mx(s1, 0).X) + 6;
        d.Add(new Dim(new P2(xV, Mx(0, zu).Y), new P2(xV, Mx(0, 0).Y), 0, scale, Layers.Dim, $"{f.N}×{Num.Step(f.R)}={Num.Cm(zu)}"));
        // kuota e poshtme: djathtas kur nxë para shkallares së parë, përndryshe majtas (emri i gjatë i katit)
        string low = $"{Num.Level(f.Z0)}  {(f.Lower.Landing ? "pushimi" : f.Level)}";
        d.LevelMark(Mx(s0 + 150, 0), low, "", Mx(s0 + 150, 0).X + 2.2 + TextMetrics.Width(low, 2.2) > Mx(0, 0).X - 0.5);
        d.LevelMark(Mx(s1 - 150, zu), $"{Num.Level(f.Z1)}  {(f.Upper.Landing ? "pushimi" : sc.LevelTo)}", "", true);
        var ee = d.Extents;
        string what = sc.Flights.Count > 1 ? $" – KRAHU {fd.Index + 1}" : "";
        d.ViewTitle(new P2(ee.MinX, ee.MaxY + 4), $"PRERJA {fd.Cut}-{fd.Cut}{what}", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>Etiketa e një shufre të shpalosur: elementet e saj në vizatim (nga <see cref="From"/>, teksti i pari), drejtimi dhe sa mund të rrëshqasë në të dy anët.</summary>
    internal readonly record struct BarTag(int From, int Count, P2 U, double Back, double Fore);

    /// <summary>Etiketat që bien mbi një masë, një etiketë ose një shufër tjetër të shpalosur rrëshqasin gjatë shufrës së vet deri te vendi i parë i lirë.</summary>
    internal static void Settle(Drawing d, List<BarTag> tags)
    {
        foreach (var t in tags)
        {
            bool Own(int i) => i >= t.From && i < t.From + t.Count;
            var words = Enumerable.Range(0, d.Items.Count).Where(i => !Own(i) && d.Items[i] is Text).Select(i => PlanSheet.TextQuad(d.Items[i])).OfType<P2[]>().ToList();
            var lines = Enumerable.Range(0, d.Items.Count).Where(i => !Own(i) && d.Items[i] is PLine { Layer: Layers.Bar }).SelectMany(i => ((PLine)d.Items[i]).Pts is var p ? p.Zip(p.Skip(1)) : Array.Empty<(P2, P2)>()).ToList();
            var mine = Enumerable.Range(t.From, t.Count).Select(i => PlanSheet.TextQuad(d.Items[i])).OfType<P2[]>().ToList();
            // teksti dhe flluska si një brez i vetëm
            var n = t.U.Perp; var all = mine.SelectMany(q => q).ToList(); double a0 = all.Min(q => q.Dot(t.U)) - 1.2, a1 = all.Max(q => q.Dot(t.U)) + 0.3, b0 = mine[0].Min(q => q.Dot(n)), b1 = mine[0].Max(q => q.Dot(n));
            bool Hit(double s)
            {
                var me = new[] { t.U * (a0 + s) + n * b0, t.U * (a1 + s) + n * b0, t.U * (a1 + s) + n * b1, t.U * (a0 + s) + n * b1 };
                return words.Any(w => PlanSheet.QuadsMeet(me, w, 0)) || lines.Any(l => Enumerable.Range(0, 13).Any(i => { var z = l.First + (l.Second - l.First) * (i / 12.0); return z.Dot(t.U) > a0 + s && z.Dot(t.U) < a1 + s && z.Dot(n) > b0 && z.Dot(n) < b1; }));
            }
            if (!Hit(0)) continue;
            var to = Enumerable.Range(1, 120).SelectMany(i => new[] { i * 0.5, -i * 0.5 }).Where(s => s <= t.Fore && s >= -t.Back).Select(s => (double?)s).FirstOrDefault(s => !Hit(s!.Value))
                     // shufra e shkurtër: etiketa del pak jashtë skajit të saj
                     ?? Enumerable.Range(1, 24).SelectMany(i => new[] { -t.Back - i * 0.5, t.Fore + i * 0.5 }).Select(s => (double?)s).FirstOrDefault(s => !Hit(s!.Value));
            if (to is { } v) for (int i = t.From; i < t.From + t.Count; i++) d.Items[i] = d.Items[i].Move(t.U * v);
        }
    }

    /// <summary>Shufra e shpalosur: e zhvendosur pingul me krahun, me brinjët (cm) dhe "(n) nØd/s L=".</summary>
    internal static BarTag Exploded(Drawing d, PitBar b, P2 shift, double k, bool above)
    {
        string? was = d.Part; d.Part ??= b.Part;
        var pts = b.Path.Select(q => (q + shift) * k).ToList();
        d.Add(new PLine(pts, false, Layers.Bar));
        // brinjët: shuma = L (diferenca te brinja më e gjatë)
        var seg = Enumerable.Range(1, pts.Count - 1).Select(i => Num.Round((b.Path[i] - b.Path[i - 1]).Len, 10)).ToList();
        int li = seg.IndexOf(seg.Max());
        double diff = b.Length - seg.Sum();
        if (Math.Abs(diff) <= 100) seg[li] += diff;
        int s0 = d.Items.Count;
        for (int i = 1; i < pts.Count; i++)
        {
            var a = pts[i - 1]; var c = pts[i];
            if ((c - a).Len < 2.5) { d.T(c + new P2(0.6, 0), 1.6, Num.Cm(seg[i - 1]), Layers.Text, HA.Left, VA.Middle); continue; }
            var uu = (c - a).Unit; uu = uu.Canon;
            // brinjët nga ana e brendshme (drejt prerjes), etiketa nga ana e jashtme
            var nn = uu.Perp * (above ? -1 : 1);
            double ang = Math.Atan2(uu.Y, uu.X);
            bool upSide = nn.Dot(uu.Perp) > 0;
            d.T((a + c) / 2 + nn * 0.9, 1.7, Num.Cm(seg[i - 1]), Layers.Text, HA.Center, upSide ? VA.Bottom : VA.Top, ang);
            // brinja e shkurtër pas një kthese: numri që bie mbi atë të brinjës fqinje kalon nga ana e jashtme
            if (PlanSheet.TextQuad(d.Items[^1]) is { } q && Enumerable.Range(s0, d.Items.Count - 1 - s0).Any(j => PlanSheet.TextQuad(d.Items[j]) is { } o && PlanSheet.QuadsMeet(q, o, 0)))
            {
                d.Items.RemoveAt(d.Items.Count - 1); d.T((a + c) / 2 - nn * 0.9, 1.7, Num.Cm(seg[i - 1]), Layers.Text, HA.Center, upSide ? VA.Top : VA.Bottom, ang);
            }
        }
        // etiketa te brinja më e gjatë
        var p0 = pts[li]; var p1 = pts[li + 1];
        var u = (p1 - p0).Unit; if (u.X < 0) u = u * -1;
        var n = u.Perp * (above ? 1 : -1);
        double an = Math.Atan2(u.Y, u.X);
        string s = $"{b.Count}Ø{b.Dia:0}" + (b.Spacing > 0 ? $"/{Num.Cm5(b.Spacing)}" : "") + $" L={Num.Cm(b.Length)}";
        var mid = p0 + (p1 - p0) * 0.62 + n * 3.6;
        // etiketa më e gjatë se brinja nuk bie mbi brinjën fqinje që kthehet nga ana e saj: rrëshqet nga ana e lirë
        double tw = TextMetrics.Width(s, TH), g0 = mid.Dot(u) - tw / 2 - 4.4, g1 = mid.Dot(u) + tw / 2; bool fwd = p1.Dot(u) >= p0.Dot(u); double e0 = Math.Min(p0.Dot(u), p1.Dot(u)), e1 = Math.Max(p0.Dot(u), p1.Dot(u));
        bool Near(bool left) { int k0 = left == fwd ? li - 1 : li + 2, at = left == fwd ? li : li + 1; return k0 >= 0 && k0 < pts.Count && (pts[k0] - pts[at]).Dot(n) > 0.5; }
        bool lo = Near(true) && g0 < e0 + 1, hi = Near(false) && g1 > e1 - 1; if (lo && !Near(false)) mid += u * (e0 + 1 - g0); else if (hi && !Near(true)) mid -= u * (g1 - e1 + 1);
        int i0 = d.Items.Count;
        var t = d.T(mid, TH, s, Layers.Bar, HA.Center, VA.Middle, an);
        d.Bubble(mid - u * (t.Width / 2 + 2.6), b.Nr, 1.8); d.Part = was;
        return new(i0, d.Items.Count - i0, u, Math.Max(0, mid.Dot(u) - tw / 2 - 4.4 - e0), Math.Max(0, e1 - mid.Dot(u) - tw / 2));
    }

    // ==================================================================================================================
    // plani 1:50 dhe prerja tërthore 1:20
    // ==================================================================================================================

    internal static Drawing Plan(StairCaseDesign sc, int scale)
    {
        double k = 1.0 / scale;
        var d = new Drawing("plani") { Tag = $"{StairDesign.Kind}:{sc.Flights[0].F.Id}@{scale}" };
        var pts = sc.Flights.SelectMany(f => f.F.Outline).Concat(sc.Landings.SelectMany(l => l.Outline)).ToList();
        var bb = Geo.BoundsOf(pts);
        P2 M(P2 q) => new((q.X - bb.MinX) * k, (q.Y - bb.MinY) * k);
        foreach (var ld in sc.Landings)
        {
            var o = ld.Outline.Select(M).ToList();
            d.Add(new Hatch(o, Layers.PlanSlabOther));
            d.Add(new PLine(o, true, Layers.Concrete));
            var c = Geo.Centroid(o);
            d.T(c, 2.0, $"pushimi {Num.Level(ld.Z)}", Layers.Text, HA.Center, VA.Middle);
        }
        var cutEnds = new List<P2>();        // shkronjat e prerjeve: krahët me kënd takohen te pushimi, aty dy shenja nuk bien mbi njëra-tjetrën
        P2 End(P2 q, P2 away) { for (int i = 0; i < 4 && cutEnds.Any(z => (z - q).Len < 7); i++) q += away * 4; cutEnds.Add(q); return q; }
        foreach (var fd in sc.Flights)
        {
            var f = fd.F;
            var o = f.Outline.Select(M).ToList();
            d.Add(new PLine(o, true, Layers.Concrete));
            var perp = f.Dir.Perp;
            double w0 = f.Outline.Min(q => (q - f.From).Dot(perp)), w1 = f.Outline.Max(q => (q - f.From).Dot(perp));
            for (int i = 0; i < f.N; i++)
            {
                var c = f.From + f.Dir * (i * f.G);
                d.L(M(c + perp * w0), M(c + perp * w1), Layers.Thin);
            }
            // rruga e ecjes me shigjetë
            double wm = (w0 + w1) / 2;
            var a = M(f.From + perp * wm + f.Dir * 100); var b = M(f.To + perp * wm);
            d.L(a, b, Layers.Text);
            var ud = (b - a).Unit;
            d.Add(new Hatch(new List<P2> { b + ud * 1.8, b + ud.Perp * 0.7, b - ud.Perp * 0.7 }, Layers.Text));
            d.Add(new Circle(a, 0.6, Layers.Text, true));
            // vija e prerjes përgjatë krahut (në anën e jashtme të gjerësisë)
            double e0 = (f.Lower.Landing ? f.Lower.Depth : 0) + 700, e1 = (f.Upper.Landing ? f.Upper.Depth : 0) + 700;
            var c0 = M(f.From + perp * (wm + (w1 - w0) * 0.3) - f.Dir * e0);
            var c1 = M(f.To + perp * (wm + (w1 - w0) * 0.3) + f.Dir * e1);
            var cu = (c1 - c0).Unit; c0 = End(c0, cu * -1); c1 = End(c1, cu);
            PileSheet.Cut(d, c0, c1, cu.Perp * -1, fd.Cut);
            // kuotat: gjerësia dhe gjatësia; gjatësia te ana ku nuk bie mbi krahun ose pushimin tjetër (krahët me kënd, kthimi djathtas)
            var near = sc.Flights.Where(x => x != fd).Select(x => x.F.Outline).Concat(sc.Landings.Select(l => l.Outline)).Select(q => q.Select(M).ToList()).ToList();
            bool Hits(double w, double off) => Enumerable.Range(1, 9).Select(i => M(f.From + (f.To - f.From) * (i / 10.0) + perp * w) + perp * off).Any(q => near.Any(o => Geo.Inside(o, q) || Geo.DistToPoly(o, q) < 2.5));
            bool left = Hits(w0, -5) && !Hits(w1, 5);
            var fa = M(f.From + perp * (left ? w1 : w0)); var fb = M(f.To + perp * (left ? w1 : w0));
            d.Add(new Dim(fa, fb, left ? 4 : -4, scale, Layers.Dim, $"{f.N - 1}×{Num.Step(f.G)}={Num.Cm(f.Lh)}"));
            // gjerësia në skajin nga soleta (jo brenda pushimit)
            var endP = f.Lower.Landing ? f.To : f.From; double sg = f.Lower.Landing ? 1 : -1;
            var wa = M(endP + perp * w0); var wb = M(endP + perp * w1);
            d.Add(new Dim(wa, wb, sg * ((wb - wa).Unit.Perp.Dot(f.Dir) >= 0 ? 5 : -5), scale, Layers.Dim));
        }
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PLANI I SHKALLËS {sc.Mark}", $"SH. 1:{scale}");
        return d;
    }

    /// <summary>Prerja tërthore e krahut (pingul me pjerrësinë): kryesoret poshtë si pika, shpërndarëset sipër tyre.</summary>
    internal static Drawing Cross(FlightDesign fd, int scale)
    {
        double k = 1.0 / scale;
        var f = fd.F;
        var d = new Drawing("prerja c-c") { Tag = $"{StairDesign.Kind}:{f.Id}@{scale}" };
        double B = f.B, T = f.T, c = fd.Cover;
        var rc = new List<P2> { new(0, 0), new(B * k, 0), new(B * k, T * k), new(0, T * k) };
        d.Add(new Hatch(rc, Layers.ConcreteFill));
        d.Add(new PLine(rc, true, Layers.Concrete));
        var main = fd.Bars[0]; var dist = fd.Bars.First(b => b.Name == "shpërndarëse poshtë");
        int n = main.Count;
        double x0 = c + fd.DiaB / 2, x1 = B - c - fd.DiaB / 2, zb = c + fd.DiaB / 2;
        for (int i = 0; i < n; i++)
        {
            double x = n > 1 ? x0 + (x1 - x0) * i / (n - 1) : B / 2;
            d.Add(new Circle(new P2(x * k, zb * k), Math.Max(0.35, fd.DiaB / 2 * k), Layers.Bar, true));
        }
        double zd = c + fd.DiaB + fd.DiaD / 2;
        d.L(new P2((c) * k, zd * k), new P2((B - c) * k, zd * k), Layers.Bar);
        // etiketat
        var pb = new P2(x0 * k + 4, zb * k);
        var lb = new P2(pb.X + 3, -5);
        d.L(pb, lb, Layers.Thin);
        PileSheet.Tag(d, lb, main.Nr, $"{main.Count}Ø{main.Dia:0}/{Num.Cm5(main.Spacing)}", true, 1.8);
        var pd = new P2(B * k * 0.7, zd * k);
        var ld = new P2(pd.X + 2, T * k + 5);
        d.L(pd, ld, Layers.Thin);
        PileSheet.Tag(d, ld, dist.Nr, $"Ø{dist.Dia:0}/{Num.Cm5(dist.Spacing)}", true, 1.8);
        d.Add(new Dim(new P2(0, -9), new P2(B * k, -9), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(-4, T * k), new P2(-4, 0), 0, scale, Layers.Dim));
        d.T(new P2(B * k / 2, T * k / 2), 1.6, "pingul me pjerrësinë", Layers.Text, HA.Center, VA.Middle);
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "PRERJA TËRTHORE E KRAHUT", $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // tabela e të dhënave dhe shënimet
    // ==================================================================================================================

    static Drawing DataTable(List<StairCaseDesign> part)
    {
        string[] head = { "Shkalla", "Krahu", "n×r / g", "B", "t", "l (m)", "pEd", "MEd", "As nev.", "Poshtë", "Sipër", "l/d", "V/VRd", "" };
        double[] w = { 30, 10, 20, 9, 7, 10, 10, 10, 12, 14, 14, 13, 11, 5 };
        var rows = part.SelectMany(sc => sc.Flights.Select(fd => new[]
        {
            sc.Mark + (sc.Same > 1 ? $" ×{sc.Same}" : "") + " " + sc.Level, fd.Cut, $"{fd.F.N}×{Num.Step(fd.F.R)} / {Num.Step(fd.F.G)}",
            Num.Cm(fd.F.B), Num.Cm(fd.F.T), Num.F(fd.L / 1000, "0.00"), Num.F(fd.PFlight, "0.0"), Num.F(fd.MSpan, "0.0"), $"{fd.AsReq:0}",
            $"Ø{fd.DiaB:0}/{Num.Cm5(fd.SB)}", $"Ø{fd.DiaT:0}/{Num.Cm5(fd.ST)}", $"{fd.LdActual:0.0}/{fd.LdLimit:0.0}",
            Num.F(fd.VEd / Math.Max(fd.VRdc, 1e-6), "0.00"), fd.Fail ? "✗" : "✓",
        }));
        return Blocks.Table("TË DHËNAT E PROJEKTIMIT (pEd kN/m², MEd kNm/m, As mm²/m)", head, w, rows);
    }

    static List<string> Notes(VkProject p, Urim r, List<StairCaseDesign> part)
    {
        var f = part[0].Flights[0];
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Join(p.Info, part.Select(x => x.Concrete))}, çeliku {p.Info.Steel}, mbulesa {Num.Cm5(f.Cover)} cm. Gjatësitë në cm, kuotat në m.",
            $"Ngarkesat: krahu 25·(t/cosα + r/2), pushimi 25·t, veshja {Num.F(r.StairFinish, "0.0")} kN/m², e përkohshme {Num.F(r.StairLive, "0.0")} kN/m²; " +
            "pEd = 1.35·G + 1.5·Q në projeksion horizontal.",
            "Skema: krahu dhe pushimi një pllakë e thyer nga soleta deri te mbështetja e pushimit; kur të dy skajet janë monolitë Mhap = 0.8·M0, " +
            "Mmb = M0·8/12 (sipër te gjunjët).",
            "Gjunjët: shufrat e faqes konkave nuk ndjekin qoshen e brendshme – kryqëzohen dhe vazhdojnë drejt deri te mbulesa e faqes tjetër, " +
            "me ≥ lbd pas pikës ku priten faqet; faqja konvekse me shufër të përkulur (mandrina 4Ø); 2Ø8 shtesë te çdo gju.",
            "Shpërndarëset tërthore lidhen në çdo kryqëzim; distancues nën rrjetën e poshtme çdo 1 m. Pushimi: hekuri tërthor në të dy faqet.",
        };
        if (part.Any(sc => sc.Flights.Any(x => x.F.Lower.Ground)))
            n.Add("Krahu i parë mbi radier: kryesoret dhe hekuri sipër futen drejt në radier ≥ lbd pas faqes së tij (fitila me Ø dhe hap të njëjtë).");
        if (part.Any(sc => sc.Flights.Any(x => x.F.Lower.Landing && !x.F.Lower.SupportFound || x.F.Upper.Landing && !x.F.Upper.SupportFound)))
            n.Add("Pushimi pa mbështetje në model: supozohet tra pushimi 25×40 (ose mur) te skaji i largët, armimi i tij në fletët K-B; " +
                  "pa të, pushimi i lirë kërkon llogaritje me MEF.");
        return n;
    }
}

/// <summary>Ndihmës për pikat e prerjes (pa hapur gjeometrinë e brendshme të projektimit).</summary>
internal static class StairDesignAccess
{
    /// <summary>Vendi i dy shufrave shtesë te gjuri i sipërm: te thyerja e faqes së poshtme, brenda betonit kur ai mbaron para saj (trau i fasadës).</summary>
    public static P2 KneeHi(StairFlight f, double cover) { var q = SoffitHi(f); return f.Upper.Ends ? new P2(Math.Min(q.X, f.Lh + f.Upper.Room - cover - 50), q.Y) : q; }
    public static P2 SoffitHi(StairFlight f) => new((f.Z1 - f.Z0 - f.Upper.T + f.Tv) / f.Slope, f.Z1 - f.Z0 - f.Upper.T);
}
