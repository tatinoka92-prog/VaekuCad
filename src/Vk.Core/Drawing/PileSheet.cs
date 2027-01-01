using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët K-TH të pilotave (vertikale, si kolonat: A3V → A2 → A1V) dhe të kokave mbi pilota (horizontale si fletët e tjera të themelit: A2H → A1 → A0).
/// <para>
/// PILOTAT – ARMIMI: për çdo tip pilote pamja 1:50 në gjithë gjatësinë (me ndërprerje kur pilota është shumë e gjatë):
/// pjesa e kokës/radierit, gjatësoret e çdo cope kafazi me mbivendosjen, spiralja me hapin e dendur në zonën kritike, unazat
/// ngurtësuese, kuotat (koka, fugat, maja) dhe zinxhirët e kuotave; prerjet 1-1 (koka) dhe 2-2 (poshtë) 1:20; tabela e
/// pilotave, tabela e hekurit dhe përmbledhja.
/// </para>
/// <para>
/// KOKAT MBI PILOTA – ARMIMI: për çdo tip koke plani 1:25 me shufrat e poshtme (rrjeta dhe brezat mbi vijat e pilotave),
/// pilotat me vijë të ndërprerë dhe kolona; prerjet a-a dhe b-b 1:25 (pilotat me gjatësoret që futen në kokë, U poshtë e
/// sipër, kurorat, fitilat e kolonës); tabela e hekurit dhe kontrolli i kokave (θ, nyjet, prerja).
/// </para>
/// </summary>
public static class PileSheet
{
    internal const double Gap = 8, TH = 2.0;

    public static List<Sheet> All(VkProject p, Urim r, List<PileDesign> piles, List<CapDesign> caps, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var res = new List<Sheet>();
        var pileSheets = Pack(piles, (part, pk) => PileContent(p, r, part, pk), next, x => (opt ?? SheetOptions.Auto).For("K-TH", x.Mark), vertical: true);
        var refOf = new Dictionary<string, string>();
        foreach (var (sh, part) in pileSheets) foreach (var pd in part) refOf[pd.Mark] = sh.Code;
        res.AddRange(pileSheets.Select(x => x.Sheet));
        var capSheets = Pack(caps, (part, pk) => CapContent(p, r, part, piles, refOf, pk), next, x => (opt ?? SheetOptions.Auto).For("K-TH", x.Mark));
        res.AddRange(capSheets.Select(x => x.Sheet));
        foreach (var sh in res)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    // ==================================================================================================================
    // vendosja në fletë
    // ==================================================================================================================

    internal sealed record Content(List<Drawing> Items, List<string> Notes, string Title, string Scales, List<string> Warnings)
    {
        /// <summary>Çelësi i fletës për zgjedhjet me dorë (zhvendosjet); bosh = titulli.</summary>
        public string Key { get; init; } = "";
        /// <summary>Markat e elementeve të fletës (Design / eksporti vetëm për disa elemente).</summary>
        public List<string> Owners { get; init; } = new();
        /// <summary>Rregullime të tjera të të njëjtave pjesë: provohen para se fleta të rritet.</summary>
        public List<List<Drawing>> Alt { get; init; } = new();
        internal Content With(List<List<Drawing>>? more) { if (more is not null) Alt.AddRange(more); return this; }
    }

    /// <summary>
    /// Sa më shumë tipe në një fletë: për k = të gjitha … 1 provohen A2H dhe A1 (një tip i vetëm edhe A0); pjesët vendosen
    /// në rreshta nga e majta në të djathtë, me hapësirën e lirë të ndarë njëtrajtësisht.
    /// </summary>
    internal static List<(Sheet Sheet, List<T> Part)> Pack<T>(List<T> items, Func<List<T>, SheetPick, Content> build, Func<string> next,
                                                               Func<T, SheetPick>? pick = null, bool vertical = false)
    {
        var res = new List<(Sheet, List<T>)>();
        int i = 0;
        Sheet Of(SheetFormat f, Drawing content, Content c)
        {
            var sh = new Sheet { Format = f, Content = content, Scales = c.Scales, Title = c.Title };
            if (c.Key.Length > 0) sh.Key = c.Key;
            sh.Owners.AddRange(c.Owners);
            sh.Notes.AddRange(c.Notes);
            foreach (var w in c.Warnings) sh.Warnings.Add(w);
            return sh;
        }
        while (i < items.Count)
        {
            Sheet? best = null; int took = 0;
            var pk = pick?.Invoke(items[i]) ?? SheetPick.Auto;
            // tipet e fletës kanë të njëjtën zgjedhje me dorë; të tjerat kalojnë në fletën e vet
            int same = 1;
            while (same < 8 && i + same < items.Count && (pick?.Invoke(items[i + same]) ?? SheetPick.Auto) == pk) same++;
            // fleta më e vogël që nxë të paktën një tip; në të sa më shumë tipe
            foreach (var f in pk.Format is { } ff ? new[] { ff } : vertical ? new[] { Formats.A2, Formats.A1V, Formats.A0V } : new[] { Formats.A2H, Formats.A1, Formats.A0 })
            {
                for (int k = same; k >= 1 && best is null; k--)
                {
                    var part = items.GetRange(i, k);
                    var c = build(part, pk);
                    var content = BestShelf(f, c);
                    if (content is null || !TitleBlock.NotesFit(f, c.Notes)) continue;
                    best = Of(f, content, c);
                    took = k;
                    // tipi i fundit (ose i vetëm) që nxë edhe në A3 merr fletën e vogël
                    var a3 = vertical ? Formats.A3V : Formats.A3;
                    if (f == (vertical ? Formats.A2 : Formats.A2H) && pk.Format is null && TitleBlock.NotesFit(a3, c.Notes)
                        && BestShelf(a3, c) is { } small)
                        best = Of(a3, small, c);
                }
                if (best is not null) break;
            }
            // as A0 nuk e nxë: pamjet në shkallë më të vogël, para se fleta të dalë jashtë kornizës
            if (best is null && !pk.Any)
                foreach (int v in new[] { 75, 100, 150 })
                {
                    var f = vertical ? Formats.A0V : Formats.A0; var c = build(items.GetRange(i, 1), pk with { View = v });
                    if (BestShelf(f, c) is { } small && TitleBlock.NotesFit(f, c.Notes)) { best = Of(f, small, c); best.Warnings.Add($"A0 nuk i nxë pamjet në shkallën e zakonshme: dalin 1:{v}."); took = 1; break; }
                }
            if (best is null)
            {
                var c = build(items.GetRange(i, 1), pk);
                var f = pk.Format ?? (vertical ? Formats.A0V : Formats.A0);
                best = Of(f, Shelf(f, c.Items, force: true)!, c);
                best.Warnings.Add(pk.Any ? $"Zgjedhja me dorë ({pk.Text}) nuk e nxë përmbajtjen – zgjidh një format më të madh, shkallë më të vogël ose Auto." : "A0: nuk nxë.");
                took = 1;
            }
            best.Code = next();
            res.Add((best, items.GetRange(i, took)));
            i += took;
        }
        return res;
    }

    /// <summary>Rregullimi i parë që nxë dhe i mban copat e tabelës së hekurit në një rresht; përndryshe i pari që nxë.</summary>
    static Drawing? BestShelf(SheetFormat f, Content c)
    {
        Drawing? any = null;
        foreach (var l in c.Alt.Prepend(c.Items))
        {
            var d = Shelf(f, l);
            if (d is null) continue;
            if (Rows(f, l).Count(rw => rw.Any(x => x.Name == "tabela")) <= 1) return d;
            any ??= d;
        }
        return any;
    }

    static List<List<Drawing>> Rows(SheetFormat f, List<Drawing> items)
    {
        var a = f.Area;
        var rows = new List<List<Drawing>>();
        var cur = new List<Drawing>(); double w = Gap;
        foreach (var d in items)
        {
            double dw = d.Extents.W + Gap;
            if (cur.Count > 0 && w + dw > a.W) { rows.Add(cur); cur = new(); w = Gap; }
            cur.Add(d); w += dw;
        }
        if (cur.Count > 0) rows.Add(cur);
        return rows;
    }

    internal static Drawing? Shelf(SheetFormat f, List<Drawing> items, bool force = false)
    {
        var a = f.Area;
        var rows = Rows(f, items);
        var hs = rows.Select(rw => rw.Max(x => x.Extents.H)).ToList();
        bool fits = hs.Sum() + Gap * (rows.Count + 1) <= a.H && rows.All(rw => rw.Sum(x => x.Extents.W) + Gap * (rw.Count + 1) <= a.W);
        if (!fits && !force) return null;
        var content = new Drawing { Blocks = true };
        double free = Math.Max(Gap, (a.H - hs.Sum()) / (rows.Count + 1));
        double y = a.MaxY - free;
        for (int i = 0; i < rows.Count; i++)
        {
            var rw = rows[i];
            double gapX = Math.Max(Gap, (a.W - rw.Sum(x => x.Extents.W)) / (rw.Count + 1));
            double x = a.MinX + gapX;
            foreach (var dr in rw)
            {
                var e = dr.Extents;
                content.AddNested(dr, new P2(x - e.MinX, y - e.MaxY));
                x += e.W + gapX;
            }
            y -= hs[i] + free;
        }
        return content;
    }

    /// <summary>Pjesët njëra nën tjetrën, të rreshtuara majtas.</summary>
    internal static Drawing Stack(double gap, params Drawing[] ds)
    {
        var st = new Drawing { Blocks = true };
        double y = 0;
        foreach (var d in ds)
        {
            var e = d.Extents;
            st.AddNested(d, new P2(-e.MinX, y - e.MaxY));
            y -= e.H + gap;
        }
        return st;
    }

    /// <summary>Pjesët krah njëra-tjetrës, të rreshtuara sipër.</summary>
    internal static Drawing Beside(double gap, params Drawing[] ds)
    {
        var st = new Drawing { Blocks = true };
        double x = 0;
        foreach (var d in ds)
        {
            var e = d.Extents;
            st.AddNested(d, new P2(x - e.MinX, -e.MaxY));
            x += e.W + gap;
        }
        return st;
    }

    internal static void Zig(Drawing d, P2 p0, P2 p1)
    {
        var mm = (p0 + p1) / 2; var u = (p1 - p0).Unit; var n = u.Perp;
        d.Add(new PLine(new List<P2> { p0, mm - u * 0.8, mm - u * 0.3 + n * 0.9, mm + u * 0.3 - n * 0.9, mm + u * 0.8, p1 }, false, Layers.Thin));
    }

    internal static void Tag(Drawing d, P2 at, int nr, string s, bool right, double h = TH)
    {
        d.Bubble(at + new P2(right ? 2.2 : -2.2, 0), nr, 1.8);
        d.Of(d.Part ?? d.PartOf(nr), () => d.T(at + new P2(right ? 4.6 : -4.6, 0), h, s, Layers.Bar, right ? HA.Left : HA.Right, VA.Middle));
    }

    internal static void Cut(Drawing d, P2 a, P2 b, P2 look, string name)
    {
        var u = (b - a).Unit;
        foreach (var (q, dir) in new[] { (a, u), (b, u * -1) })
        {
            d.Add(new Line(q, q + dir * 4, Layers.Title));
            var tip = q + look * 3.5;
            d.L(q, tip, Layers.Title);
            d.Add(new Hatch(new List<P2> { tip, tip - look * 1.4 + look.Perp * 0.6, tip - look * 1.4 - look.Perp * 0.6 }, Layers.Title));
            d.T(q - dir * 1.8, 2.8, name, Layers.Title, HA.Center, VA.Middle, 0, true);
        }
    }

    internal static BarSchedule Schedule(IEnumerable<(PitBar B, int Same)> bars)
    {
        var s = new BarSchedule();
        // i njëjti pozicion në disa vende (shkalla: krahët dhe pushimet) është një rresht me numrin e bashkuar
        foreach (var g in bars.OrderBy(x => x.B.Nr).GroupBy(x => (x.B.Nr, x.B.Dia, x.B.Shape, x.B.Role, x.B.Length, x.Same, One: x.B.Nr > 0 && x.B.Runs is null ? null : x.B)))
        {
            var b = g.First().B; string note = g.All(x => x.B.Note == b.Note) ? b.Note : "";
            s.Rows.Add(new BarRow(b.Nr, b.Dia, b.Shape, b.Role, b.Length, g.Sum(x => x.B.Count), g.Key.Same, b.Sketch) { Note = note, Lengths = b.Runs?.Select(x => x.Length).ToList() });
        }
        s.Summarize();
        return s;
    }

    // ==================================================================================================================
    // pilotat
    // ==================================================================================================================

    static Content PileContent(VkProject p, Urim r, List<PileDesign> part, SheetPick pk)
    {
        int se = pk.View ?? 50, sx = pk.Section ?? 20;
        var items = new List<Drawing>(); var elev = new List<Drawing>(); var cuts = new List<Drawing>();
        var sch = Schedule(part.SelectMany(pd => pd.Bars.Select(b => (b, pd.Same))));
        var table = Blocks.BarTable(sch, "TABELA E HEKURIT – PILOTAT " + string.Join(", ", part.Select(x => x.Mark)), "pil.");
        var sum = Blocks.SummaryTable(sch); var list = PileTable(part);
        // prerja 2-2 duhet kur poshtë ka më pak shufra ose spirale tjetër: e thotë pamja
        Drawing Cuts(PileDesign pd, bool two) { var s1 = Section(pd, true, sx, "1"); return two ? Stack(Gap, s1, Section(pd, false, sx, "2")) : s1; }
        var one = part.Select(pd => { Elevation(pd, r, se, 345, out bool two); return Cuts(pd, two); }).ToList();
        // tre e më shumë tipe në një fletë: pamja shkurtohet me ndërprerje në pjesën e njëtrajtshme sa të nxërë brezi i tabelave
        double band = Math.Max(table.Extents.H, list.Extents.H + Gap + sum.Extents.H), maxH = part.Count < 3 ? 345
            : Math.Clamp(Formats.A2.Area.H - 4 * Gap - one.Max(x => x.Extents.H) - band - 8, 240, 345);
        foreach (var (pd, secs) in part.Zip(one))
        {
            var el = Elevation(pd, r, se, maxH, out _);
            items.Add(Beside(4, el, secs)); elev.Add(el); cuts.Add(secs);
        }
        // një tip: tabelat nën prerje, krah pamjes; dy ose më shumë: prerja nën pamjen e vet dhe brezi i tabelave poshtë
        var alt = new List<List<Drawing>>
        {
            part.Count == 1 ? new() { Beside(Gap, elev[0], Stack(Gap, cuts[0], list, table, sum)) }
                            : new() { Stack(Gap, Beside(2 * Gap, elev.Select((e, i) => Stack(Gap, e, cuts[i])).ToArray()), Beside(Gap, table, Stack(Gap, list, sum))) },
        };
        items.Add(Stack(Gap, list, table, sum));
        var notes = PileNotes(p, r, part);
        var warns = part.SelectMany(x => x.Warnings.Select(w => $"{x.Mark}: {w}")).ToList();
        string title = part.Count == 1 ? $"PILOTA {part[0].Mark}" + (part[0].Same > 1 ? $" (×{part[0].Same})" : "") + " – ARMIMI"
                                       : $"PILOTAT {part[0].Mark}÷{part[^1].Mark} – ARMIMI";
        return new Content(items, notes, title, $"1:{se}, 1:{sx}", warns)
        {
            Key = string.Join(", ", part.Select(x => x.Mark)), Owners = part.Select(x => x.Mark).ToList(), Alt = alt,
        };
    }

    static Drawing PileTable(List<PileDesign> part)
    {
        // aftësia nga terreni (raporti gjeologjik) hyn kur dihet ngarkesa në shfrytëzim: pilotat nën radier
        bool soil = part.Any(x => x.Serve > 0 && x.Allow > 0);
        var head = new List<string> { "Marka", "n", "Ø", "L (m)", "Koka", "Maja", "Gjatësoret", "Spiralja", "NEd / NRd" }; var w = new List<double> { 11, 6, 7, 10, 12, 12, 19, 20, 20 };
        if (soil) { head.Add("N / N lejuar"); w.Add(20); } head.Add(""); w.Add(6);
        var rows = part.Select(pd => new List<string>
        {
            pd.Mark, pd.Same.ToString(), Num.Cm(pd.D), Num.F(pd.L / 1000, "0.00"), Num.Level(pd.ZHead), Num.Level(pd.ZTip),
            pd.NLow < pd.NHead ? $"{pd.NHead}/{pd.NLow}Ø{pd.Dia:0}" : $"{pd.NHead}Ø{pd.Dia:0}",
            $"Ø{pd.DSp:0}/{Num.Cm5(pd.SCr)}÷{Num.Cm5(pd.S)}",
            pd.NEd > 0 ? $"{pd.NEd:0}/{pd.NRd:0}" : $"–/{pd.NRd:0}",
        }.Concat(soil ? new[] { pd.Serve > 0 ? $"{pd.Serve:0}/{pd.Allow:0}" : "–" } : Array.Empty<string>()).Append(pd.Fail ? "✗" : "✓").ToArray());
        return Blocks.Table("TABELA E PILOTAVE", head.ToArray(), w.ToArray(), rows);
    }

    static List<string> PileNotes(VkProject p, Urim r, List<PileDesign> part)
    {
        var f = part[0];
        var n = new List<string>
        {
            $"Pilota të shpuara dhe të derdhura në vend ({string.Join(", ", part.Select(x => $"{x.Mark} Ø{Num.Cm(x.D)} ×{x.Same}"))}). " +
            $"Betoni {ConcreteClass.Join(p.Info, part.Select(x => x.Concrete))} S4–S5 me tub tremie (EN 1536), çeliku {p.Info.Steel}, mbulesa e kafazit {Num.Cm5(f.Cover)} cm.",
            $"Gjatësoret: As ≥ EC2 tab. 9.6N (≥ 0.5 %·Ac kur Ac ≤ 0.5 m²), ≥ {r.PileMinBars} shufra Ø ≥ 16, hapi i lirë {Num.Cm(r.PileClearMin)}…{Num.Cm(r.PileClearMax)} cm; " +
            (part.Any(x => x.NLow < x.NHead) ? $"poshtë zonës së kokës ({r.PileHeadZone:0}·D) vazhdon gjysma e shufrave." : "të gjitha shufrat vazhdojnë deri te maja."),
            $"Kafazi në copa ≤ {r.StockLength / 1000:0} m, mbivendosja l0 me të gjitha shufrat në një prerje (α6 = 1.5), e lidhur me tel dhe kapëse; " +
            "shufrat ankorohen në kokë me lbd (drejt) ose me këmbë kur koka nuk mjafton.",
            $"Spiralja: hapi i dendur {Num.Cm5(f.SCr)} cm në zonën kritike {r.PileCritZone:0}·D nën kokë (EC8-1 5.8.4), {Num.Cm5(f.S)} cm poshtë saj; " +
            $"një spirë e sheshtë në çdo skaj; unazat ngurtësuese Ø{f.DRing:0} çdo {r.PileRingSpacing / 1000:0.#} m, të salduara brenda gjatësoreve.",
            $"Distancues betoni (rrota) 4 copë në nivel çdo 3 m; {f.Tubes} tuba çeliku Ø50 për kontrollin sonik (CSL) të lidhur te kafazi në gjithë gjatësinë.",
            "Betoni derdhet ≥ 50 cm mbi kuotën e kokës dhe pritet deri te betoni i shëndoshë; shufrat pastrohen para betonimit të kokës.",
            $"NRd = Ac,red·fck/(γc·kf) + As·fyd me Ø e reduktuar (EC2 2.3.4.2) dhe kf = {Num.F(r.PileKf)}. " + (part.Any(x => x.Serve > 0 && x.Allow > 0)
                ? "N = ngarkesa në shfrytëzim; N e lejuar (maja + fërkimi) nga raporti gjeoteknik, vërtetohet me provën e ngarkimit."
                : "Aftësia nga terreni (maja + fërkimi) jepet nga raporti gjeoteknik dhe vërtetohet me provën e ngarkimit."),
            "Toleranca e qendrës së pilotës ≤ 0.1·D (≤ 10 cm), e pjerrësisë ≤ 1:50 (EN 1536).",
        };
        if (r.PileHeadRho > 0) n.Add($"Zona e kokës me ρ ≥ {r.PileHeadRho * 100:0.#} % (rregulli i zgjedhur në rregullat e Urimit).");
        n.Add("Gjatësitë në cm, kuotat në m.");
        return n;
    }

    /// <summary>
    /// Pamja e pilotës 1:50: koka/radieri, pilota, gjatësoret e çdo cope (copat tek–çift të zhvendosura pak, që mbivendosja
    /// të duket), spiralja, unazat, kuotat dhe zinxhirët e kuotave. Kur pilota nuk nxë në <paramref name="maxH"/> mm, pjesët e
    /// njëjta ndërpriten (koka, fugat e kafazit dhe maja mbeten).
    /// </summary>
    static Drawing Elevation(PileDesign pd, Urim r, int sc, double maxH, out bool twoSections)
    {
        var d = new Drawing($"pilota {pd.Mark}") { Tag = $"{PileDesign.Kind}:{pd.Ids[0]}@{sc}", Parts = BarFields.Mark(PileDesign.Kind, pd.Bars) };
        const double gapP = 9;
        double k = 1.0 / sc, D = pd.D, R = D / 2;
        double zTop = pd.CapH > 0 ? pd.CapTop : pd.ZHead + pd.Anchor + 300, zBot = pd.ZTip;
        double capW = R + 450;
        // pjesët e dukshme (nga lart poshtë)
        var iv = new List<(double Hi, double Lo)>();
        if ((zTop - zBot) * k <= maxH) iv.Add((zTop, zBot));
        else
        {
            var keep = new List<(double Hi, double Lo)> { (zTop, pd.ZHead - Math.Max(pd.LCr + 1200, 3000)) };
            foreach (var q in pd.Pieces.Skip(1)) keep.Add((q.Top + 700, q.Top - pd.Lap - 700));
            keep.Add((zBot + 1500, zBot));
            foreach (var q in keep.OrderByDescending(x => x.Hi))
            {
                if (iv.Count > 0 && q.Hi >= iv[^1].Lo - 1500) iv[^1] = (iv[^1].Hi, Math.Min(iv[^1].Lo, q.Lo));
                else iv.Add(q);
            }
            // ndërprerja vetëm sa duhet: vendi që mbetet i kthehet pilotës, i ndarë te ndërprerjet (së paku 1 m e prerë)
            double slack = maxH / k - iv.Sum(q => q.Hi - q.Lo) - gapP / k * (iv.Count - 1);
            for (int i = 0; i + 1 < iv.Count && slack > 0; i++)
            {
                double add = Math.Clamp(iv[i].Lo - iv[i + 1].Hi - 1000, 0, slack / (iv.Count - 1 - i)); slack -= add;
                iv[i] = (iv[i].Hi, iv[i].Lo - add);
            }
        }
        double Y(double z)
        {
            double y = 0;
            for (int i = 0; i < iv.Count; i++)
            {
                var (hi, lo) = iv[i];
                if (z >= lo - 1e-6 || i == iv.Count - 1) return y - (hi - Math.Min(z, hi)) * k;
                if (i + 1 < iv.Count && z > iv[i + 1].Hi) return y - (hi - lo) * k - gapP / 2;   // në ndërprerje
                y -= (hi - lo) * k + gapP;
            }
            return y;
        }
        P2 M(double x, double z) => new(x * k, Y(z));
        IEnumerable<(double Hi, double Lo)> Vis(double hi, double lo) =>
            iv.Where(v => v.Hi > lo && v.Lo < hi).Select(v => (Math.Min(v.Hi, hi), Math.Max(v.Lo, lo))).Where(v => v.Item1 - v.Item2 > 1e-6);
        void VLine(double x, double hi, double lo, string layer) { foreach (var (a, b) in Vis(hi, lo)) d.L(M(x, a), M(x, b), layer); }

        // ---- koka / radieri sipër (e prerë anash)
        if (pd.CapH > 0)
        {
            var cap = new List<P2> { M(-capW, pd.CapBottom), M(capW, pd.CapBottom), M(capW, pd.CapTop), M(-capW, pd.CapTop) };
            d.Add(new Hatch(cap, Layers.ConcreteFill));
            d.L(cap[2], cap[3], Layers.Concrete);
            d.L(cap[0], M(-R, pd.CapBottom), Layers.Concrete);
            d.L(M(R, pd.CapBottom), cap[1], Layers.Concrete);
            Zig(d, cap[0], cap[3]); Zig(d, cap[1], cap[2]);
            d.T(M(-capW, pd.CapTop) + new P2(1.2, -1.2), 1.8, pd.UnderRaft ? pd.CapMark : $"koka {pd.CapMark}", Layers.Text, HA.Left, VA.Top);
            // betoni i varfër nën kokë
            foreach (int sg in new[] { -1, 1 })
            {
                var lean = new List<P2> { M(sg * R, pd.CapBottom - 100), M(sg * capW, pd.CapBottom - 100), M(sg * capW, pd.CapBottom), M(sg * R, pd.CapBottom) };
                d.Add(new Hatch(lean, Layers.LeanFill));
                var a0 = M(sg * R, pd.CapBottom - 100); var a1 = M(sg * capW, pd.CapBottom - 100);
                d.Add(new Line(a0, a1, Layers.Soil));
                for (double t = 0.6; t < Math.Abs(a1.X - a0.X); t += 1.8) d.L(a0 + new P2(sg * t, 0), a0 + new P2(sg * t - 0.9, -0.9), Layers.Soil);
            }
        }
        // ---- pilota: mbushja, faqet, futja në kokë me vijë të ndërprerë
        foreach (var (a, b) in Vis(Math.Min(pd.ZHead, pd.CapH > 0 ? pd.CapBottom : pd.ZHead), pd.ZTip))
            d.Add(new Hatch(new List<P2> { M(-R, b), M(R, b), M(R, a), M(-R, a) }, Layers.ConcreteFill));
        double zFace = pd.CapH > 0 ? pd.CapBottom : pd.ZHead;
        VLine(-R, zFace, pd.ZTip, Layers.Concrete); VLine(R, zFace, pd.ZTip, Layers.Concrete);
        d.L(M(-R, pd.ZTip), M(R, pd.ZTip), Layers.Concrete);
        if (pd.CapH > 0 && pd.ZHead > pd.CapBottom + 1)
        {
            d.L(M(-R, pd.CapBottom), M(-R, pd.ZHead), Layers.Hidden); d.L(M(R, pd.CapBottom), M(R, pd.ZHead), Layers.Hidden);
            d.L(M(-R, pd.ZHead), M(R, pd.ZHead), Layers.Hidden);
        }
        else d.L(M(-R, pd.ZHead), M(R, pd.ZHead), Layers.Concrete);
        // dheu anash pilotës
        foreach (int sg in new[] { -1, 1 })
            foreach (var (a, b) in Vis(zFace - 100, pd.ZTip))
                for (double z = a - 400; z > b + 200; z -= 900)
                    d.L(M(sg * R, z), M(sg * R, z) + new P2(sg * 1.0, -1.0), Layers.Soil);
        // ndërprerjet
        for (int i = 0; i + 1 < iv.Count; i++)
        {
            double y0 = Y(iv[i].Lo), y1 = Y(iv[i + 1].Hi);
            foreach (var y in new[] { y0, y1 }) Zig(d, new P2(-R * k - 2, y), new P2(R * k + 2, y));
        }
        // aksi i pilotës
        foreach (var (a, b) in Vis(zTop + 300, pd.ZTip - 300)) d.L(M(0, a) + new P2(0, a >= zTop ? 3 : 0), M(0, b) - new P2(0, b <= pd.ZTip ? 3 : 0), Layers.Grid);

        // ---- gjatësoret: copat tek–çift të zhvendosura 0.8 mm brenda, me këmbën jashtë në majë kur ka
        double xb = pd.DBars / 2;
        var longs = pd.Bars.Where(b => b.Name == "gjatësore").ToList();
        for (int i = 0; i < pd.Pieces.Count; i++)
        {
            var q = pd.Pieces[i];
            double x = xb - (i % 2) * 0.8 * sc;
            d.Of(longs[0].Part, () =>
            {
                foreach (int sg in new[] { -1, 1 })
                {
                    VLine(sg * x, q.Top, q.Bot, Layers.Bar);
                    if (q.Foot > 0) d.L(M(sg * x, q.Top), M(sg * (x + q.Foot), q.Top), Layers.Bar);
                }
            });
        }
        // ---- spiralja (zigzag) dhe unazat
        double xs = pd.DSpiral / 2;
        var pts = new List<(double X, double Z)>();
        double zS = pd.ZHead - 50, zE = pd.ZTip + pd.Cover;
        int side = -1;
        for (double z = zS; z > zE; )
        {
            pts.Add((side * xs, z));
            side = -side;
            z -= (z > pd.ZHead - pd.LCr ? pd.SCr : pd.S) / 2;
        }
        for (int i = 1; i < pts.Count; i++)
        {
            var a = pts[i - 1]; var b = pts[i];
            if (Vis(a.Z, b.Z).Sum(v => v.Hi - v.Lo) >= a.Z - b.Z - 1) d.Of("spiralja", () => d.L(M(a.X, a.Z), M(b.X, b.Z), Layers.Stirrup));
        }
        double xr = xb - pd.Dia / 2 - pd.DRing / 2;
        var ringZ = new List<double>();
        foreach (var q in pd.Pieces)
        {
            int nr = Math.Max(2, (int)Math.Floor(q.Len / r.PileRingSpacing) + 1);
            double z0 = q.Top - 500, z1 = q.Bot + 500;
            for (int j = 0; j < nr; j++) ringZ.Add(z0 - (z0 - z1) * j / Math.Max(1, nr - 1));
        }
        foreach (var z in ringZ.Where(z => Vis(z + 1, z - 1).Any())) d.L(M(-xr, z), M(xr, z), Layers.BarThin);

        // ---- kuotat e niveleve majtas
        double xl = -capW * k - 3;
        if (pd.CapH > 0)
        {
            d.LevelMark(new P2(xl, Y(pd.CapTop)), Num.Level(pd.CapTop), pd.UnderRaft ? pd.CapMark : "sipër kokës");
            d.LevelMark(new P2(xl, Y(pd.CapBottom)), Num.Level(pd.CapBottom), "fundi");
        }
        else d.LevelMark(new P2(xl, Y(pd.ZHead)), Num.Level(pd.ZHead), "koka e pilotës");
        d.LevelMark(new P2(-R * k - 3, Y(pd.ZTip)), Num.Level(pd.ZTip), "maja");

        // ---- etiketat e gjatësoreve majtas (në mes të çdo cope)
        double xLab = -R * k - 4;
        var used = new List<double>();
        for (int i = 0; i < pd.Pieces.Count; i++)
        {
            var q = pd.Pieces[i];
            var b = pd.PieceBar.TryGetValue(i, out var pb) ? pb : longs.First();
            double zm = (Math.Min(q.Top, pd.ZHead) + q.Bot) / 2;
            var vis = Vis(q.Top, q.Bot).OrderByDescending(v => v.Hi - v.Lo).First();
            if (zm > vis.Hi || zm < vis.Lo) zm = (vis.Hi + vis.Lo) / 2;
            double y = Y(zm);
            while (used.Any(u => Math.Abs(u - y) < 6)) y -= 6;
            used.Add(y);
            double xBar = -(xb - (i % 2) * 0.8 * sc) * k;
            d.L(new P2(xBar, y), new P2(xLab, y), Layers.Thin);
            d.Add(new Circle(new P2(xBar, y), 0.35, Layers.Thin, true));
            Text t = null!; d.Of(b.Part, () => t = d.T(new P2(xLab - 0.6, y + 0.4), TH, $"{q.N}Ø{pd.Dia:0} L={Num.Cm(b.Length)}", Layers.Bar, HA.Right, VA.Bottom));
            d.Bubble(new P2(xLab - 0.6 - t.Width - 2.6, y + 1.4), b.Nr, 1.8);
            d.T(new P2(xLab - 0.6, y - 0.6), 1.6, pd.Pieces.Count > 1 ? $"copa {i + 1}" + (q.Foot > 0 ? $", këmbë {Num.Cm(q.Foot)}" : "") : q.Foot > 0 ? $"këmbë {Num.Cm(q.Foot)}" : "",
                Layers.Text, HA.Right, VA.Top);
        }

        // ---- zinxhirët e kuotave djathtas: spiralja, copat e kafazit, gjithsej
        double x1 = capW * k + 3;
        var spCrit = pd.Bars.First(b => b.Name == "spirale kritike");
        var spRest = pd.Bars.Where(b => b.Name == "spirale").ToList();
        void VDim(double x, double zLo, double zHi, string? txt = null)
            => d.Add(new Dim(new P2(x, Y(zLo)), new P2(x, Y(zHi)), 0, sc, Layers.Dim, txt ?? Num.Cm(zHi - zLo)));
        double zSp1 = pd.ZHead - pd.LCr;
        VDim(x1, zSp1, pd.ZHead);
        VDim(x1, pd.ZTip, zSp1);
        // emrat e zonave të spirales
        double yA = (Y(pd.ZHead) + Y(zSp1)) / 2, yB = (Y(zSp1) + Y(pd.ZTip)) / 2;
        Tag(d, new P2(x1 + 1.2, yA), spCrit.Nr, $"Ø{pd.DSp:0}/{Num.Cm5(pd.SCr)}", true, 1.9);
        if (spRest.Count > 0) Tag(d, new P2(x1 + 1.2, yB), spRest[0].Nr, $"Ø{pd.DSp:0}/{Num.Cm5(pd.S)}", true, 1.9);
        double x2 = x1 + 18, x3 = x2 + 7;
        // copat (tek–çift në dy kolona, që mbivendosjet të mos mbulohen)
        for (int i = 0; i < pd.Pieces.Count; i++)
        {
            var q = pd.Pieces[i];
            VDim(i % 2 == 0 ? x2 : x2 + 3.5, q.Bot, q.Top);
        }
        if (pd.Pieces.Count > 1)
        {
            var q1 = pd.Pieces[1];
            double ym = (Y(q1.Top) + Y(q1.Top - pd.Lap)) / 2;
            d.T(new P2(x2 + 6, ym), 1.6, $"l0={Num.Cm(pd.Lap)}", Layers.Text, HA.Left, VA.Middle);
        }
        x3 = x2 + (pd.Pieces.Count > 1 ? 16 : 7);
        VDim(x3, pd.ZTip, pd.ZHead, Num.Cm(pd.L));
        if (pd.CapH > 0) VDim((R + 300) * k, pd.CapBottom, pd.CapBottom + pd.Anchor, Num.Cm(pd.Anchor));
        // unaza: etiketa te unaza e dytë e dukshme
        var ring = pd.Bars.First(b => b.Name == "unazë");
        var rz = ringZ.Where(z => Vis(z + 1, z - 1).Any()).Skip(1).FirstOrDefault(ringZ[0]);
        var rp = M(xr * 0.4, rz);
        d.L(rp, new P2(x1 - 1.5, Y(rz) - 5), Layers.Thin);
        d.Add(new Circle(rp, 0.3, Layers.Thin, true));
        Tag(d, new P2(x1 - 1.5, Y(rz) - 5), ring.Nr, $"unazë Ø{ring.Dia:0}/{Num.F(r.PileRingSpacing / 1000, "0.0#")} m", true, 1.7);

        // ---- shenjat e prerjeve
        twoSections = pd.NLow < pd.NHead;
        void SecMark(double z, string nm)
        {
            double y = Y(z), a = -R * k - 1.2, b = R * k + 1.2;
            d.Add(new Line(new P2(a - 2.5, y), new P2(a, y), Layers.Title));
            d.Add(new Line(new P2(b, y), new P2(b + 2.5, y), Layers.Title));
            d.T(new P2(a - 3.2, y), 2.4, nm, Layers.Title, HA.Right, VA.Middle, 0, true);
            d.T(new P2(b + 3.2, y), 2.4, nm, Layers.Title, HA.Left, VA.Middle, 0, true);
        }
        double zs1 = Math.Max(pd.ZHead - pd.LCr - 600, pd.ZTip + 500);
        if (!Vis(zs1 + 1, zs1 - 1).Any()) zs1 = pd.ZHead - pd.LCr / 2;
        SecMark(zs1, "1");
        if (twoSections)
        {
            double zs2 = pd.ZHeadEnd - 1500;
            var vv = Vis(zs2 + 1, zs2 - 1).Any() ? zs2 : (iv[^1].Hi + iv[^1].Lo) / 2;
            SecMark(vv, "2");
        }

        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), $"PILOTA {pd.Mark}" + (pd.Same > 1 ? $" (×{pd.Same})" : ""), $"SH. 1:{sc}", 3.2);
        d.T(new P2(e.MinX, e.MaxY + 3.5), 2.0, $"Ø{Num.Cm(pd.D)}, L={Num.F(pd.L / 1000, "0.00")} m – {pd.CapMark}", Layers.Text, HA.Left, VA.Bottom);
        return d;
    }

    /// <summary>Pamjet e panelit: prerja e zonës së kokës e pilotës 1:20 dhe plani i kokës 1:25.</summary>
    public static Drawing SectionView(PileDesign pd) => Section(pd, true, 20, "1");
    public static Drawing PlanView(CapDesign cd, Urim r) => Plan(cd, r, 25);
    /// <summary>Skeda "Armimi" e pilotës: pamja (e prerë, që të hyjë) dhe prerjet te koka e poshtë zonës së kokës.</summary>
    public static List<(string Title, Drawing D)> BenchViews(PileDesign pd, Urim r, int sc) => new() { ("", Elevation(pd, r, 50, 130, out _)), ("TE KOKA", Section(pd, true, sc, "1")), ("POSHTË ZONËS SË KOKËS", Section(pd, false, sc, "2")) };
    /// <summary>Skeda "Armimi" e kokës: shufrat e poshtme në plan dhe të dy prerjet.</summary>
    public static List<(string Title, Drawing D)> BenchViews(CapDesign cd, Urim r, List<PileDesign> piles, int sc)
    {
        var none = new Dictionary<string, string>(); var (va, ub) = CutLines(cd);
        return new() { ("", Plan(cd, r, sc)), ("", Section(cd, r, true, va, sc, piles, none)), ("", Section(cd, r, false, ub, sc, piles, none)) };
    }

    /// <summary>Prerja tërthore e pilotës 1:20: gjatësoret, spiralja, unaza (me vijë të ndërprerë), mbulesa.</summary>
    static Drawing Section(PileDesign pd, bool head, int sc, string name)
    {
        // prerja poshtë zonës së kokës tregon sa shufra vazhdojnë: aty shufrat janë të fushës "poshtë"
        var parts = BarFields.Mark(PileDesign.Kind, pd.Bars); string main = head ? "gjatësoret" : "poshtë"; if (!head) parts[pd.Bars.First(b => b.Name == "gjatësore").Nr] = main;
        var d = new Drawing($"prerja {pd.Mark} {name}") { Tag = $"{PileDesign.Kind}:{pd.Ids[0]}@{sc}", Parts = parts };
        double k = 1.0 / sc, R = pd.D / 2 * k;
        var c = new P2(0, 0);
        d.Add(new Hatch(Geo.CirclePts(c, R, 48), Layers.ConcreteFill));
        d.Add(new Circle(c, R, Layers.Concrete));
        double rs = pd.DSpiral / 2 * k, rb = pd.DBars / 2 * k, rr = (pd.DBars - pd.Dia - pd.DRing) / 2 * k;
        d.Of("spiralja", () => d.Add(new Circle(c, rs, Layers.Stirrup)));
        d.Add(new Circle(c, rr, Layers.Hidden));
        int n = head ? pd.NHead : pd.NLow;
        P2 first = default;
        for (int i = 0; i < n; i++)
        {
            double a = Math.PI / 2 + 2 * Math.PI * i / n;
            var q = new P2(Math.Cos(a), Math.Sin(a)) * rb;
            d.Of(main, () => d.Add(new Circle(q, Math.Max(0.35, pd.Dia / 2 * k), Layers.Bar, true)));
            if (i == 0) first = q;
        }
        // etiketat: gjatësoret sipër djathtas, spiralja poshtë djathtas, unaza majtas
        var longNr = pd.Bars.First(b => b.Name == "gjatësore").Nr;
        var lt = new P2(R + 4, R + 2);
        d.L(first, lt, Layers.Thin);
        Tag(d, lt, longNr, $"{n}Ø{pd.Dia:0}", true);
        var sp = pd.Bars.First(b => b.Name == "spirale kritike");
        var spq = new P2(Math.Cos(-Math.PI / 4), Math.Sin(-Math.PI / 4)) * rs;
        var st = new P2(R + 4, -R - 2);
        d.L(spq, st, Layers.Thin);
        Tag(d, st, sp.Nr, $"spirale Ø{pd.DSp:0}/" + (head ? Num.Cm5(pd.SCr) + "÷" + Num.Cm5(pd.S) : Num.Cm5(pd.S)), true, 1.8);
        var ring = pd.Bars.First(b => b.Name == "unazë");
        var rq = new P2(-rr * 0.71, rr * 0.71);
        var rt = new P2(-R - 4, R + 2);
        d.L(rq, rt, Layers.Thin);
        Tag(d, rt, ring.Nr, $"unazë Ø{ring.Dia:0}", false, 1.8);
        d.Add(new Dim(new P2(-R, -R - 4), new P2(R, -R - 4), 0, sc, Layers.Dim, "Ø" + Num.Cm(pd.D)));
        d.T(new P2(0, -R - 9.5), 1.7, $"mbulesa {Num.Cm5(pd.Cover)} cm", Layers.Text, HA.Center, VA.Top);
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PRERJA {name}-{name}", $"SH. 1:{sc}", 3.0);
        return d;
    }

    // ==================================================================================================================
    // kokat
    // ==================================================================================================================

    static Content CapContent(VkProject p, Urim r, List<CapDesign> part, List<PileDesign> piles, Dictionary<string, string> refOf, SheetPick pk)
    {
        var items = new List<Drawing>(); var scales = new SortedSet<int>();
        foreach (var cd in part)
        {
            // koka e gjatë nën mur (mbi 16 m) nuk nxë 1:25 në gjerësinë e fletës: plani dhe prerja gjatësore 1:50, prerja tërthore mbetet 1:25
            var ob = Geo.BoundsOf(cd.Outline); int sa0 = pk.Section ?? (ob.W > 16000 ? 50 : 25), sb0 = pk.Section ?? (ob.H > 16000 ? 50 : 25); scales.Add(Math.Max(sa0, sb0)); scales.Add(sa0); scales.Add(sb0);
            var pl = Plan(cd, r, Math.Max(sa0, sb0));
            var (va, vb) = CutLines(cd);
            var sa = Section(cd, r, true, va, sa0, piles, refOf);
            var sb = Section(cd, r, false, vb, sb0, piles, refOf);
            var bp = pl.Extents; var ba = sa.Extents; var bbx = sb.Extents;
            // plani dhe prerjet: krah njëra-tjetrës kur nxënë në gjerësinë e A2H, përndryshe plani sipër
            items.Add(bp.W + ba.W + bbx.W + 2 * Gap <= Formats.A2H.Area.W - 2 * Gap ? Beside(Gap, pl, sa, sb)
                      : bp.W + Math.Max(ba.W, bbx.W) + Gap <= Formats.A2H.Area.W - 2 * Gap ? Beside(Gap, pl, Stack(Gap, sa, sb))
                      : Stack(Gap, pl, Beside(Gap, sa, sb)));
        }
        var sch = Schedule(part.SelectMany(cd => cd.Bars.Select(b => (b, cd.Same))));
        var table = Blocks.BarTable(sch, "TABELA E HEKURIT – KOKAT " + string.Join(", ", part.Select(x => x.Mark)), "kokë");
        var sum = Blocks.SummaryTable(sch);
        var check = CheckTable(part);
        // dy koka njëra nën tjetrën: tabelat krah njëra-tjetrës në fund, që të dyja të hyjnë në të njëjtën fletë
        var low = items.Concat(new[] { Beside(Gap, table, sum, check) }).ToList();
        items.Add(Stack(Gap, table, sum));
        items.Add(check);
        var notes = CapNotes(p, r, part, refOf);
        var warns = part.SelectMany(x => x.Warnings.Select(w => $"{x.Mark}: {w}")).ToList();
        string title = part.Count == 1 ? $"KOKA MBI PILOTA {part[0].Mark}" + (part[0].Same > 1 ? $" (×{part[0].Same})" : "") + " – ARMIMI"
                                       : $"KOKAT MBI PILOTA {part[0].Mark}÷{part[^1].Mark} – ARMIMI";
        return new Content(items, notes, title, string.Join(", ", scales.Select(s => $"1:{s}")), warns)
        {
            Key = string.Join(", ", part.Select(x => x.Mark)), Owners = part.Select(x => x.Mark).ToList(), Alt = new() { low },
        };
    }

    static Drawing CheckTable(List<CapDesign> part)
    {
        string[] head = { "Marka", "n", "Pilota", "h", "θmin", "R max", "N / N lejuar", "Nyja", "V/VRd", "" };
        double[] w = { 12, 7, 26, 9, 11, 13, 20, 11, 12, 7 };
        var rows = part.Select(cd => new[]
        {
            cd.Mark, cd.Same.ToString(), $"{cd.Piles.Count}×{cd.PileMark} Ø{Num.Cm(cd.PileD)}", Num.Cm(cd.H),
            cd.Piles.Count > 1 ? $"{cd.ThetaMin:0}°" : "–", $"{cd.R.DefaultIfEmpty(0).Max():0}", cd.PileN > 0 && cd.PileCapacity > 0 ? $"{cd.PileN:0}/{cd.PileCapacity:0}" : "–", Num.F(cd.NodeRatio, "0.00"),
            cd.Piles.Count > 1 && cd.Columns.Count > 0 ? Num.F(cd.VRatio, "0.00") : "–", cd.Fail ? "✗" : "✓",
        });
        return Blocks.Table("KONTROLLI I KOKAVE", head, w, rows);
    }

    static List<string> CapNotes(VkProject p, Urim r, List<CapDesign> part, Dictionary<string, string> refOf)
    {
        var refs = part.SelectMany(c => c.PileMark.Split('/')).Distinct().Where(refOf.ContainsKey).Select(m => refOf[m]).Distinct().ToList();
        var n = new List<string>
        {
            $"Kokat mbi pilota: betoni {ConcreteClass.Join(p.Info, part.Select(x => x.Concrete))}, çeliku {p.Info.Steel}, mbulesa {Num.Cm5(part[0].Cover)} cm anash e sipër, poshtë nga koka e pilotës " +
            $"(pilotat futen {Num.Cm(part[0].Embed)} cm në kokë); beton i varfër C12/15 10 cm nën kokë.",
            "Modeli shtyllë–tërheqëse (EC2 6.5, 9.8.1): tërheqëset e përqendruara në breza 1.5·D mbi vijat e pilotave, U me krahët lart deri te " +
            "shtresa e sipërme; rrjeta e poshtme jashtë brezave, rrjeta e sipërme U me krahët poshtë (e njëjta formë, e zhvendosur një Ø).",
            $"Kurorat anësore {string.Join(", ", part.Select(c => $"Ø{c.SideDia:0}/{Num.Cm5(c.SideS)}").Distinct())}: stafa horizontale të mbyllura rreth kokës, brenda U-ve.",
            "Kontrollet: këndi i shtyllës kolonë–pilotë θ ≥ " + $"{r.CapThetaMin:0}° (z = 0.9d), nyjet σ ≤ ν'fcd te kolona dhe ≤ 0.85ν'fcd te pilota, " +
            "prerja te faqja e kolonës me β = av/2d (EC2 6.2.2(6)), dalja ≥ D/2 + 15 cm nga qendra e pilotës. N = pilota më e ngarkuar në shfrytëzim (kN), N e lejuar nga raporti gjeoteknik.",
            "Gjatësoret e pilotave futen në kokë deri mbi rrjetën e poshtme" + (refs.Count > 0 ? $" ({string.Join(", ", refs)})" : "") +
            "; fitilat e kolonave mbi rrjetën e poshtme me këmbë (fletët e kolonave K-K).",
            "Kokat lidhen me trarë themeli në dy drejtime (EC8-5 5.4.1.2), sidomos kokat me 1 dhe 2 pilota.",
            "Gjatësitë në cm, kuotat në m.",
        };
        return n;
    }

    /// <summary>Vijat e prerjeve: a-a përgjatë u nëpër rreshtin e pilotave më afër kolonës, b-b përgjatë v.</summary>
    static (double A, double B) CutLines(CapDesign cd)
    {
        double va = cd.Piles.Select(q => q.Y).OrderBy(y => Math.Abs(y - cd.C.Y)).First();
        double ub = cd.Piles.Select(q => q.X).OrderBy(x => Math.Abs(x - cd.C.X)).First();
        // kur kolona është mes dy rreshtave, prerja kalon nga rreshti (pilotat dalin të prera)
        return (va, ub);
    }

    /// <summary>Plani i kokës 1:25 me shufrat e poshtme: rrjeta jashtë brezave, brezat, pilotat (të fshehura), kolona.</summary>
    static Drawing Plan(CapDesign cd, Urim r, int sc)
    {
        var d = new Drawing($"plani {cd.Mark}") { Tag = $"{CapDesign.Kind}:{cd.Ids[0]}@{sc}", Parts = BarFields.Mark(CapDesign.Kind, cd.Bars) };
        double k = 1.0 / sc;
        P2 M(P2 q) => q * k;
        var o = cd.Outline.Select(M).ToList();
        d.Add(new Hatch(o, Layers.PlanSlab));
        d.Add(new PLine(o, true, Layers.Concrete));
        foreach (var c in cd.Columns)
        {
            var cp = c.Select(M).ToList();
            d.Add(new Hatch(cp, Layers.PlanCut));
            d.Add(new PLine(cp, true, Layers.Concrete));
        }
        foreach (var q in cd.Piles)
        {
            var c = M(q); double rr = cd.PileD / 2 * k;
            d.Add(new Circle(c, rr, Layers.Hidden));
            d.L(c - new P2(rr * 0.5, 0), c + new P2(rr * 0.5, 0), Layers.Thin);
            d.L(c - new P2(0, rr * 0.5), c + new P2(0, rr * 0.5), Layers.Thin);
        }
        var inner = CapDesign.Inset(cd.Outline, cd.Cover + cd.SideDia);
        var bb = Geo.BoundsOf(o);
        // ---- shufrat e poshtme
        var labelsR = new List<(double Y, P2 At, int Nr, string S)>();   // drejtimi u: etiketat djathtas
        var labelsB = new List<(double X, P2 At, int Nr, string S)>();   // drejtimi v: etiketat poshtë
        foreach (var (kind, dir) in new[] { ("u", new P2(1, 0)), ("v", new P2(0, 1)) })
        {
            var perp = dir.Perp;
            var rows = CapDesign.MeshRows(cd, dir, r).Where(m => m.Bottom).ToList();
            d.Of("rrjeta", () => { foreach (var m in rows) d.L(M(perp * m.Offset + dir * m.T0), M(perp * m.Offset + dir * m.T1), Layers.Bar); });
            var mesh = cd.Bars.FirstOrDefault(b => b.Name == $"rrjetë {kind}");
            if (mesh is not null && rows.Count > 0)
            {
                var m = rows[rows.Count / 2 == 0 ? 0 : Math.Min(rows.Count - 1, 1)];
                var at = M(perp * m.Offset + dir * (m.T0 + (m.T1 - m.T0) * 0.82));
                string s = $"{rows.Count}Ø{mesh.Dia:0}/{Num.Cm5(mesh.Spacing)}";
                if (kind == "u") labelsR.Add((at.Y, at, mesh.Nr, s)); else labelsB.Add((at.X, at, mesh.Nr, s));
            }
        }
        foreach (var b in cd.Bands)
        {
            var perp = b.Dir.Perp;
            double c0 = b.Through.Dot(perp);
            var pos = cd.Bars.FirstOrDefault(x => x.Name == $"brez {b.Kind}");
            P2 mid = default;
            for (int j = 0; j < b.N; j++)
            {
                double off = c0 + (j - (b.N - 1) / 2.0) * b.S;
                var (t0, t1) = CapDesign.Clip(inner, perp * off, b.Dir);
                if (t1 - t0 < 100) continue;
                d.Of("brezi " + b.Kind, () => d.L(M(perp * off + b.Dir * t0), M(perp * off + b.Dir * t1), Layers.Bar));
                if (j == b.N / 2) mid = M(perp * off + b.Dir * (t0 + (t1 - t0) * 0.7));
            }
            if (pos is null) continue;
            string s = $"{b.N}Ø{b.Dia:0}/{Num.Cm5(b.S)} brez";
            if (b.Kind == "u") labelsR.Add((mid.Y, mid, pos.Nr, s));
            else if (b.Kind == "v") labelsB.Add((mid.X, mid, pos.Nr, s));
            else
            {
                // brinjët e kokës me 3 pilota: etiketa jashtë brinjës
                var cc = Geo.Centroid(o);
                var nrm = (mid - cc).Unit;
                var tag = mid + nrm * (Math.Max(bb.W, bb.H) * 0.45);
                d.L(mid, tag, Layers.Thin);
                d.Add(new Circle(mid, 0.3, Layers.Thin, true));
                Tag(d, tag, pos.Nr, s, nrm.X >= 0, 1.9);
            }
        }
        // etiketat: u djathtas (të renditura vertikalisht), v poshtë (të renditura horizontalisht, tekst vertikal)
        double xR = bb.MaxX + 5, yPrev = double.MaxValue;
        foreach (var l in labelsR.OrderByDescending(x => x.Y))
        {
            double y = Math.Min(l.Y, yPrev - 5);
            d.L(l.At, new P2(xR, y), Layers.Thin);
            d.Add(new Circle(l.At, 0.3, Layers.Thin, true));
            Tag(d, new P2(xR, y), l.Nr, l.S, true, 1.9);
            yPrev = y;
        }
        double yB = bb.MinY - 5, xPrev = double.MinValue;
        foreach (var l in labelsB.OrderBy(x => x.X))
        {
            double x = Math.Max(l.X, xPrev + 5);
            d.L(l.At, new P2(x, yB), Layers.Thin);
            d.Add(new Circle(l.At, 0.3, Layers.Thin, true));
            d.Bubble(new P2(x, yB - 2.2), l.Nr, 1.8);
            d.Of(d.PartOf(l.Nr), () => d.T(new P2(x, yB - 4.6), 1.9, l.S, Layers.Bar, HA.Right, VA.Middle, Math.PI / 2));
            xPrev = x;
        }
        // ---- kuotat: konturi dhe pilotat (u poshtë, v majtas)
        double yD = bb.MinY - 5 - (labelsB.Count > 0 ? 4.6 + labelsB.Max(l => TextMetrics.Width(l.S, 1.9)) + 3 : 0) - 2;
        var us = new List<double> { cd.Bounds.MinX, cd.Bounds.MaxX }; us.AddRange(cd.Piles.Select(q => q.X));
        us = us.Select(v => Math.Round(v)).Distinct().OrderBy(v => v).ToList();
        for (int i = 1; i < us.Count; i++) d.Add(new Dim(new P2(us[i - 1] * k, yD), new P2(us[i] * k, yD), 0, sc, Layers.Dim));
        if (us.Count > 2) d.Add(new Dim(new P2(us[0] * k, yD - 5), new P2(us[^1] * k, yD - 5), 0, sc, Layers.Dim));
        double xD = bb.MinX - 5;
        var vs = new List<double> { cd.Bounds.MinY, cd.Bounds.MaxY }; vs.AddRange(cd.Piles.Select(q => q.Y));
        vs = vs.Select(v => Math.Round(v)).Distinct().OrderBy(v => v).ToList();
        for (int i = 1; i < vs.Count; i++) d.Add(new Dim(new P2(xD, vs[i] * k), new P2(xD, vs[i - 1] * k), 0, sc, Layers.Dim));
        if (vs.Count > 2) d.Add(new Dim(new P2(xD - 5, vs[^1] * k), new P2(xD - 5, vs[0] * k), 0, sc, Layers.Dim));
        // ---- shenjat e prerjeve
        var (va, ub) = CutLines(cd);
        Cut(d, new P2(bb.MinX - 13, va * k), new P2(bb.MaxX + 2, va * k), new P2(0, 1), "a");
        Cut(d, new P2(ub * k, bb.MaxY + 2), new P2(ub * k, bb.MinY - 2), new P2(-1, 0), "b");
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), $"KOKA {cd.Mark}" + (cd.Same > 1 ? $" (×{cd.Same})" : "") + " – ARMIMI POSHTË", $"SH. 1:{sc}", 3.2);
        d.T(new P2(e.MinX, e.MaxY + 3.5), 2.0, $"{cd.Layout} {cd.PileMark} Ø{Num.Cm(cd.PileD)}, h={Num.Cm(cd.H)} cm" +
            (cd.ColumnMarks.Count > 0 ? $", kolona {string.Join(", ", cd.ColumnMarks.Distinct())}" : ""), Layers.Text, HA.Left, VA.Bottom);
        return d;
    }

    /// <summary>
    /// Prerja e kokës 1:25 përgjatë u (a-a) ose v (b-b) në largësinë <paramref name="at"/>: betoni, pilotat e prera me
    /// gjatësoret që futen në kokë, kolona me fitilat, U poshtë (brezi ose rrjeta) e sipër, shufrat tërthore (pika), kurorat.
    /// </summary>
    static Drawing Section(CapDesign cd, Urim r, bool alongU, double at, int sc, List<PileDesign> piles, Dictionary<string, string> refOf)
    {
        var d = new Drawing($"prerja {cd.Mark} {(alongU ? "a" : "b")}") { Tag = $"{CapDesign.Kind}:{cd.Ids[0]}@{sc}", Parts = BarFields.Mark(CapDesign.Kind, cd.Bars) };
        double k = 1.0 / sc;
        var dir = alongU ? new P2(1, 0) : new P2(0, 1);
        var perp = dir.Perp;
        var other = alongU ? new P2(0, 1) : new P2(1, 0);
        var opp = other.Perp;
        var linePt = alongU ? new P2(0, at) : new P2(at, 0);
        double o = linePt.Dot(perp);
        var (t0, t1) = CapDesign.Clip(cd.Outline, perp * o, dir);
        double zT = cd.ZTop, zB = cd.ZTop - cd.H;
        P2 M(double t, double z) => new((t - t0) * k, (z - zT) * k);
        // ---- betoni, betoni i varfër
        var conc = new List<P2> { M(t0, zB), M(t1, zB), M(t1, zT), M(t0, zT) };
        d.Add(new Hatch(conc, Layers.ConcreteFill));
        d.Add(new PLine(conc, true, Layers.Concrete));
        var cut = cd.Piles.Select((q, i) => (Q: q, I: i)).Where(x => Math.Abs(x.Q.Dot(perp) - o) < cd.PileD / 2 - 1).ToList();
        double R = cd.PileD / 2;
        var gaps = new List<(double A, double B)>();
        double a0 = t0 - 150;
        foreach (var x in cut.OrderBy(x => x.Q.Dot(dir)))
        {
            double tq = x.Q.Dot(dir);
            double half = Math.Sqrt(Math.Max(0, R * R - Math.Pow(x.Q.Dot(perp) - o, 2)));
            gaps.Add((a0, tq - half)); a0 = tq + half;
        }
        gaps.Add((a0, t1 + 150));
        foreach (var (ga, gb) in gaps.Where(g => g.B - g.A > 1))
        {
            d.Add(new Hatch(new List<P2> { M(ga, zB - 100), M(gb, zB - 100), M(gb, zB), M(ga, zB) }, Layers.LeanFill));
            var s0 = M(ga, zB - 100); var s1 = M(gb, zB - 100);
            d.Add(new Line(s0, s1, Layers.Soil));
            for (double t = 0.8; t < s1.X - s0.X; t += 2.2) d.L(s0 + new P2(t, 0), s0 + new P2(t - 1.0, -1.0), Layers.Soil);
        }
        // ---- pilotat e prera me gjatësoret që futen në kokë
        double stub = 900;
        PileDesign? pdOf(int i) => i < cd.PileIds.Count ? piles.FirstOrDefault(x => x.Ids.Contains(cd.PileIds[i])) : null;
        bool pileLabel = false;
        foreach (var x in cut)
        {
            double tq = x.Q.Dot(dir), half = Math.Sqrt(Math.Max(0, R * R - Math.Pow(x.Q.Dot(perp) - o, 2)));
            double zh = zB + cd.Embed;
            var pr = new List<P2> { M(tq - half, zB - stub), M(tq + half, zB - stub), M(tq + half, zh), M(tq - half, zh) };
            d.Add(new Hatch(pr, Layers.ConcreteFill));
            d.L(pr[0], M(tq - half, zB), Layers.Concrete); d.L(pr[1], M(tq + half, zB), Layers.Concrete);
            d.L(M(tq - half, zB), pr[3], Layers.Hidden); d.L(M(tq + half, zB), pr[2], Layers.Hidden); d.L(pr[2], pr[3], Layers.Hidden);
            Zig(d, pr[0], pr[1]);
            var pd = pdOf(x.I);
            if (pd is null) continue;
            double xb = pd.DBars / 2;
            double top = pd.CapBottom + pd.Anchor;
            foreach (int sg in new[] { -1, 1 })
            {
                d.L(M(tq + sg * xb, zB - stub + 50), M(tq + sg * xb, top), Layers.Bar);
                if (pd.Foot > 0) d.L(M(tq + sg * xb, top), M(tq + sg * (xb + pd.Foot), top), Layers.Bar);
            }
            if (!pileLabel)
            {
                pileLabel = true;
                var lp = M(tq + xb, zB - stub * 0.55);
                var lt = lp + new P2(4, -3);
                d.L(lp, lt, Layers.Thin);
                d.T(lt + new P2(0.6, 0), 1.8, $"gjatësoret e {pd.Mark} ({pd.NHead}Ø{pd.Dia:0})" + (refOf.TryGetValue(pd.Mark, out var rf) ? $" – {rf}" : ""),
                    Layers.Text, HA.Left, VA.Middle);
            }
        }
        // ---- kolona e prerë me fitilat
        // dy kolona afër njëra-tjetrës marrin një shkrim të vetëm, te e fundit, që të mos bien mbi njëra-tjetrën
        var near = new List<string>();
        var shown = cd.Columns.Select((c, i) => (C: c, I: i)).Where(x => x.C.Min(q => q.Dot(perp)) - 1 <= o && o <= x.C.Max(q => q.Dot(perp)) + 1).OrderBy(x => x.C.Max(q => q.Dot(dir))).ToList();
        foreach (var ((c, ci), sh) in shown.Select((x, i) => (x, i)))
        {
            var ts = c.Select(q => q.Dot(dir)).ToList();
            double c0 = ts.Min(), c1 = ts.Max(), hc = 700;
            var cp = new List<P2> { M(c0, zT), M(c1, zT), M(c1, zT + hc), M(c0, zT + hc) };
            d.Add(new Hatch(cp, Layers.ConcreteFill));
            d.L(cp[0], cp[3], Layers.Concrete); d.L(cp[1], cp[2], Layers.Concrete);
            Zig(d, cp[3], cp[2]);
            double zs = zB + cd.CoverBot + 2 * cd.MeshDia + 25, foot = 400;
            foreach (int sg in new[] { -1, 1 })
            {
                double tx = sg < 0 ? c0 + 50 + 10 : c1 - 50 - 10;
                d.Add(new PLine(new List<P2> { M(tx - sg * foot, zs), M(tx, zs), M(tx, zT + hc - 60) }, false, Layers.BarThin));
            }
            if (ci < cd.ColumnMarks.Count && cd.ColumnMarks[ci].Length > 0) near.Add(cd.ColumnMarks[ci]);
            double nh = 1.8; string note = $"fitilat e {(near.Distinct().Count() > 1 ? "kolonave" : "kolonës")} {string.Join(", ", near.Distinct())} (K-K)".Replace("  ", " ");
            if (sh + 1 < shown.Count && (shown[sh + 1].C.Min(q => q.Dot(dir)) - c1) * k < 7 + TextMetrics.Width(note, nh)) continue;
            var lp = M(c1 - 60, zT + hc * 0.6);
            var lt = lp + new P2(5, 2);
            d.L(lp, lt, Layers.Thin);
            d.T(lt + new P2(0.6, 0), nh, note, Layers.Text, HA.Left, VA.Middle); near.Clear();
        }
        // ---- shufrat: U në rrafsh (poshtë: brezi kur prerja kalon në brez, ndryshe rrjeta; sipër: rrjeta)
        var inner = CapDesign.Inset(cd.Outline, cd.Cover + cd.SideDia);
        var (i0, i1) = CapDesign.Clip(inner, perp * o, dir);
        string kind = alongU ? "u" : "v", okind = alongU ? "v" : "u";
        var band = cd.Bands.FirstOrDefault(b => b.Kind == kind && Math.Abs(o - b.Through.Dot(perp)) <= b.Width / 2 + 1);
        var meshIn = cd.Bars.FirstOrDefault(b => b.Name == $"rrjetë {kind}");
        var bandPos = band is null ? null : cd.Bars.FirstOrDefault(b => b.Name == $"brez {kind}");
        var botPos = bandPos ?? meshIn;
        var meshX = cd.Bars.FirstOrDefault(b => b.Name == $"rrjetë {okind}");
        double du = cd.Bands.Where(b => b.Kind == "u").Select(b => b.Dia).DefaultIfEmpty(cd.MeshDia).Max();
        double dIn = botPos?.Dia ?? cd.MeshDia, dX = cd.MeshDia;
        // shtresat: u më poshtë (dhe më sipër), v e dyta
        double zb1 = zB + cd.CoverBot + (alongU ? dIn / 2 : du + dIn / 2);
        double zt1 = zT - cd.Cover - (alongU ? cd.MeshDia / 2 : cd.MeshDia + cd.MeshDia / 2);
        double zbX = zB + cd.CoverBot + (alongU ? du + dX / 2 : dX / 2);
        double ztX = zT - cd.Cover - (alongU ? cd.MeshDia + dX / 2 : dX / 2);
        if (botPos is not null)
            d.Of(botPos.Part, () => d.Add(new PLine(new List<P2> { M(i0, zt1), M(i0, zb1), M(i1, zb1), M(i1, zt1) }, false, Layers.Bar)));
        d.Part = meshIn?.Part;
        if (meshIn is not null)
            d.Add(new PLine(new List<P2> { M(i0 + 25, zb1 + 30), M(i0 + 25, zt1), M(i1 - 25, zt1), M(i1 - 25, zb1 + 30) }, false, Layers.Bar));
        // pikat: shufrat tërthore poshtë (rrjeta jashtë brezave + brezat) dhe sipër (rrjeta)
        double rd = Math.Max(0.35, dX / 2 * k);
        var rowsX = CapDesign.MeshRows(cd, other, r);
        var botDots = rowsX.Where(m => m.Bottom && OnLine(m, opp, other, perp, o)).Select(m => (opp * m.Offset).Dot(dir)).ToList();
        var topDots = rowsX.Where(m => OnLine(m, opp, other, perp, o)).Select(m => (opp * m.Offset).Dot(dir)).ToList();
        var bandDots = new List<double>();
        foreach (var b in cd.Bands.Where(b => Math.Abs(b.Dir.Cross(other)) < 0.05))
        {
            var bp = b.Dir.Perp; double c0 = b.Through.Dot(bp);
            for (int j = 0; j < b.N; j++) bandDots.Add((bp * (c0 + (j - (b.N - 1) / 2.0) * b.S)).Dot(dir));
        }
        d.Part = "rrjeta";
        foreach (var t in botDots) d.Add(new Circle(M(t, zbX), rd, Layers.Bar, true));
        d.Part = "brezi " + okind;
        foreach (var t in bandDots.Where(t => t > i0 && t < i1)) d.Add(new Circle(M(t, zbX), Math.Max(0.4, cd.Bands.First(b => Math.Abs(b.Dir.Cross(other)) < 0.05).Dia / 2 * k), Layers.Bar, true));
        d.Part = "rrjeta";
        foreach (var t in topDots) d.Add(new Circle(M(t, ztX), rd, Layers.Bar, true));
        d.Part = null;
        // kurorat: pikat në të dy faqet
        double zs0 = zb1 + 80, zs1 = zt1 - 80;
        var side = cd.Bars.FirstOrDefault(b => b.Name == "kurorë");
        if (side is not null && cd.SideN > 0)
            foreach (int sg in new[] { -1, 1 })
            {
                double ts = sg < 0 ? t0 + cd.Cover + cd.SideDia / 2 : t1 - cd.Cover - cd.SideDia / 2;
                for (int j = 0; j < cd.SideN; j++)
                {
                    double z = cd.SideN == 1 ? (zs0 + zs1) / 2 : zs0 + (zs1 - zs0) * j / (cd.SideN - 1);
                    d.Of(side.Part, () => d.Add(new Circle(M(ts, z), Math.Max(0.3, cd.SideDia / 2 * k), Layers.Stirrup, true)));
                }
            }
        // ---- etiketat
        double W = (t1 - t0) * k;
        if (botPos is not null)
        {
            var at0 = M(i0 + (i1 - i0) * 0.22, zb1);
            var lt = new P2(at0.X + 2, (zB - zT) * k + cd.H * k * 0.28);
            d.L(at0, lt - new P2(0, 0.5), Layers.Thin);
            d.Add(new Circle(at0, 0.3, Layers.Thin, true));
            Tag(d, lt, botPos.Nr, bandPos is not null ? $"{band!.N}Ø{band.Dia:0} brez" : $"Ø{botPos.Dia:0}/{Num.Cm5(botPos.Spacing)}", true, 1.9);
        }
        if (meshIn is not null)
        {
            var at0 = M(i0 + (i1 - i0) * 0.72, zt1);
            var lt = new P2(at0.X - 2, -cd.H * k * 0.28);
            d.L(at0, lt + new P2(0, 0.5), Layers.Thin);
            d.Add(new Circle(at0, 0.3, Layers.Thin, true));
            Tag(d, lt, meshIn.Nr, $"Ø{meshIn.Dia:0}/{Num.Cm5(meshIn.Spacing)} sipër", false, 1.9);
        }
        if (meshX is not null && topDots.Count > 0)
        {
            var q = M(topDots[topDots.Count / 2], ztX);
            var lt = new P2(W + 4, q.Y + 2);
            d.L(q, lt, Layers.Thin);
            Tag(d, lt, meshX.Nr, $"Ø{meshX.Dia:0}/{Num.Cm5(meshX.Spacing)}", true, 1.9);
        }
        var bX = cd.Bars.FirstOrDefault(b => b.Name == $"brez {okind}");
        if (bX is not null && bandDots.Count > 0)
        {
            var q = M(bandDots.Where(t => t > i0 && t < i1).DefaultIfEmpty((i0 + i1) / 2).Last(), zbX);
            var lt = new P2(W + 4, q.Y - 2);
            d.L(q, lt, Layers.Thin);
            Tag(d, lt, bX.Nr, $"brez Ø{bX.Dia:0}/{Num.Cm5(bX.Spacing)}", true, 1.9);
        }
        else if (meshX is not null && botDots.Count > 0)
        {
            var q = M(botDots[botDots.Count / 2], zbX);
            var lt = new P2(W + 4, q.Y - 2);
            d.L(q, lt, Layers.Thin);
            Tag(d, lt, meshX.Nr, $"Ø{meshX.Dia:0}/{Num.Cm5(meshX.Spacing)}", true, 1.9);
        }
        if (side is not null && cd.SideN > 0)
        {
            var q = M(t0 + cd.Cover + cd.SideDia / 2, (zs0 + zs1) / 2);
            var lt = new P2(-4, q.Y);
            d.L(q, lt, Layers.Thin);
            Tag(d, lt, side.Nr, $"{cd.SideN}Ø{side.Dia:0}/{Num.Cm5(side.Spacing)}", false, 1.9);
        }
        // ---- kuotat
        double xl = -4 - 26;
        d.LevelMark(new P2(xl, 0), Num.Level(zT), "");
        d.LevelMark(new P2(xl, (zB - zT) * k), Num.Level(zB), "");
        double xr = W + 3;
        d.Add(new Dim(new P2(xr, (zB - zT) * k), new P2(xr, 0), 0, sc, Layers.Dim));
        double yb = (zB - zT - stub) * k - 3;
        var ts2 = new List<double> { t0, t1 }; ts2.AddRange(cut.Select(x => x.Q.Dot(dir)));
        ts2 = ts2.Select(v => Math.Round(v)).Distinct().OrderBy(v => v).ToList();
        for (int i = 1; i < ts2.Count; i++) d.Add(new Dim(M(ts2[i - 1], 0) with { Y = yb }, M(ts2[i], 0) with { Y = yb }, 0, sc, Layers.Dim));
        var e = d.Extents;
        string nm = alongU ? "a" : "b";
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PRERJA {nm}-{nm}", $"SH. 1:{sc}", 3.0);
        return d;
    }

    /// <summary>Shufra tërthore e rrjetës kalon nëpër vijën e prerjes (vija e prerjes brenda skajeve të saj).</summary>
    static bool OnLine(CapDesign.MeshRow m, P2 opp, P2 other, P2 perp, double o)
    {
        // pika e shufrës në vijën e prerjes: parametri përgjatë "other" = largësia e vijës (perp·o) e projektuar
        var p0 = opp * m.Offset;
        // shufra: p0 + other*t; vija e prerjes: perp·x = o → t = (o - p0·perp) / (other·perp)
        double den = other.Dot(perp);
        if (Math.Abs(den) < 1e-9) return false;
        double t = (o - p0.Dot(perp)) / den;
        return t >= m.T0 - 1 && t <= m.T1 + 1;
    }
}
