using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët K-TH të themeleve të veçuara (THn) dhe të shiritave nën mure (TSn), horizontale si fletët e tjera të themelit
/// (A2H → A1 → A0, sa më shumë tipe në një fletë).
/// <para>
/// Për çdo tip themeli: plani 1:25 me rrjetën e poshtme (U me krahët lart), kolonën e prerë, akset, trarët lidhës që
/// dalin nga themeli, kuotat dhe shenjat e prerjeve; prerjet a-a dhe b-b 1:25 (betoni, betoni i varfër 10 cm, toka,
/// kolona me fitilat dhe stafat në themel, U poshtë e sipër, shufrat tërthore, trarët lidhës). Shiritat: prerja tip 1:20
/// me murin dhe fitilat e tij. Tabela e themeleve me kontrollet (σ, prerja, shpimi), tabela e hekurit dhe përmbledhja.
/// </para>
/// </summary>
public static class FootingSheet
{
    const double Gap = PileSheet.Gap, LabelH = 1.9;

    public static List<Sheet> All(VkProject p, Urim r, List<FootingDesign> pads, List<FootingDesign> strips, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var tieMark = new Dictionary<string, string>();
        var lines = Beams.Lines(p);
        Beams.Group(lines);
        foreach (var ln in lines) foreach (var e in ln.Elements) if (ln.Mark.Length > 0) tieMark[e.Id] = ln.Mark;
        // krahët e trarëve të themelit: marka e trarëve mbi ta në vend të mureve
        foreach (var fd in strips.Where(x => x.RibH > 0))
        {
            fd.WallMarks.Clear();
            fd.WallMarks.AddRange(p.Elements.Where(e => e.Ground is { } g && fd.Ids.Contains(g.Flange)).Select(e => tieMark.GetValueOrDefault(e.Id, "")).Where(m => m.Length > 0)
                                   .Distinct().OrderBy(m => m, NaturalComparer.Instance));
        }
        var all = pads.Concat(strips).ToList();
        var res = PileSheet.Pack(all, (part, pk) => Content(p, r, part, tieMark, pk), next, x => (opt ?? SheetOptions.Auto).For("K-TH", x.Mark)).Select(x => x.Sheet).ToList();
        foreach (var sh in res)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    static PileSheet.Content Content(VkProject p, Urim r, List<FootingDesign> part, Dictionary<string, string> tieMark, SheetPick pk)
    {
        int sf = pk.Section ?? 25, st = pk.Section ?? 20;
        var blocks = new List<Drawing>();
        double aw = Formats.A2H.Area.W - 2 * Gap;
        foreach (var fd in part)
        {
            if (fd.IsStrip) { blocks.Add(StripSection(fd, r, st)); continue; }
            bool sym = Symmetric(fd);
            var pl = Plan(p, fd, r, sf, tieMark, sym);
            var (va, ub) = CutLines(fd);
            var sa = Section(fd, r, true, va, sf, tieMark, sym);
            if (sym) { blocks.Add(PileSheet.Beside(Gap, pl, sa)); continue; }
            var sb = Section(fd, r, false, ub, sf, tieMark, false);
            var bp = pl.Extents; var ba = sa.Extents; var bbx = sb.Extents;
            // rregullimi më kompakt (sipërfaqja më e vogël) që nxë në gjerësinë e A2H
            var opts = new[] { PileSheet.Beside(Gap, pl, sa, sb), PileSheet.Beside(Gap, pl, PileSheet.Stack(Gap, sa, sb)), PileSheet.Stack(Gap, pl, PileSheet.Beside(Gap, sa, sb)) };
            var fit = opts.Where(x => x.Extents.W <= aw).ToList();
            blocks.Add((fit.Count > 0 ? fit : opts.ToList()).MinBy(x => x.Extents.W * x.Extents.H)!);
        }
        var sch = PileSheet.Schedule(part.SelectMany(fd => fd.Bars.Select(b => (b, fd.Same))));
        var table = Blocks.BarTable(sch, "TABELA E HEKURIT – " + string.Join(", ", part.Select(x => x.Mark)), "them.");
        var sum = Blocks.SummaryTable(sch);
        var tabs = new List<Drawing>();
        if (part.Any(x => !x.IsStrip)) tabs.Add(PadTable(part.Where(x => !x.IsStrip).ToList()));
        if (part.Any(x => x.IsStrip)) tabs.Add(StripTable(part.Where(x => x.IsStrip).ToList()));
        tabs.Add(table); tabs.Add(sum);
        var tables = PileSheet.Stack(Gap, tabs.ToArray());
        // rreshtat: më të lartat së pari, secila në rreshtin e parë ku nxë (A2H); brenda rreshtit tipet sipas markës, tabelat në fund
        var all = blocks.Append(tables).ToList();
        var rows = new List<List<int>>();
        double aW = Formats.A2H.Area.W;
        foreach (int i in Enumerable.Range(0, all.Count).OrderByDescending(i => all[i].Extents.H))
        {
            var row = rows.FirstOrDefault(rw => Gap + rw.Sum(j => all[j].Extents.W + Gap) + all[i].Extents.W + Gap <= aW);
            if (row is null) rows.Add(new List<int> { i }); else row.Add(i);
        }
        var items = rows.OrderBy(rw => rw.Min()).SelectMany(rw => rw.OrderBy(j => j)).Select(j => all[j]).ToList();
        var notes = Notes(p, r, part);
        var warns = part.SelectMany(x => x.Warnings.Select(w => $"{x.Mark}: {w}")).ToList();
        var pads = part.Where(x => !x.IsStrip).ToList(); var strips = part.Where(x => x.IsStrip).ToList();
        string Range(List<FootingDesign> l) => l.Count == 1 ? l[0].Mark : $"{l[0].Mark}÷{l[^1].Mark}";
        string title = pads.Count == 1 && strips.Count == 0 ? $"THEMELI {pads[0].Mark}" + (pads[0].Same > 1 ? $" (×{pads[0].Same})" : "") + " – ARMIMI"
                     : strips.Count == 0 ? $"THEMELET E VEÇUARA {Range(pads)} – ARMIMI"
                     : pads.Count == 0 && strips.All(x => x.RibH > 0) ? $"KRAHËT E TRARËVE TË THEMELIT {Range(strips)} – ARMIMI"
                     : pads.Count == 0 ? $"THEMELET SHIRIT {Range(strips)} – ARMIMI"
                     : $"THEMELET {Range(pads)}, {Range(strips)} – ARMIMI";
        return new PileSheet.Content(items, notes, title, strips.Count == 0 ? $"1:{sf}" : pads.Count == 0 ? $"1:{st}" : sf == st ? $"1:{sf}" : $"1:{sf}, 1:{st}", warns)
        {
            Key = string.Join(", ", part.Select(x => x.Mark)), Owners = part.Select(x => x.Mark).ToList(),
        };
    }

    static string ColText(FootingDesign fd)
    {
        if (fd.Columns.Count == 0) return "–";
        var cb = Geo.BoundsOf(fd.Columns[0]);
        string s = fd.Columns[0].Count > 8 ? $"Ø{Num.Cm(cb.W)}" : $"{Num.Cm(cb.W)}x{Num.Cm(cb.H)}";
        return fd.Columns.Count > 1 ? $"{fd.Columns.Count}×{s}" : s;
    }

    static Drawing PadTable(List<FootingDesign> part)
    {
        bool mom = part.Any(x => x.Moments);
        var head = new List<string> { "Marka", "n", "B×L×h", "Kolona", "N (kN)", "σ / σlej", "Poshtë u", "Poshtë v", "Sipër", "V/VRd", "Shpimi", "" }; var w = new List<double> { 11, 6, 20, 14, 11, 13, 14, 14, 14, 10, 11, 6 };
        if (mom) { head.Insert(5, "Mu / Mv"); w.Insert(5, 16); }
        var rows = part.Select(fd => new List<string>
        {
            fd.Mark, fd.Same.ToString(), $"{Num.Cm(fd.Lu)}x{Num.Cm(fd.Lv)}x{Num.Cm(fd.H)}", ColText(fd),
            fd.NKnown ? $"{fd.NEd:0}" : "–", $"{fd.SigmaSls:0}/{fd.SigmaAllow:0}",
            $"Ø{fd.DiaU:0}/{Num.Cm5(fd.SU)}", $"Ø{fd.DiaV:0}/{Num.Cm5(fd.SV)}", fd.TopDia > 0 ? $"Ø{fd.TopDia:0}/{Num.Cm5(fd.TopSU)}" : "–",
            Num.F(fd.VRatio, "0.00"), Num.F(fd.PunchRatio, "0.00"), fd.Fail ? "✗" : "✓",
        }).ToList();
        if (mom) for (int i = 0; i < part.Count; i++) rows[i].Insert(5, part[i].Moments ? $"{part[i].MEdU:0} / {part[i].MEdV:0}" : "–");
        return Blocks.Table("TABELA E THEMELEVE TË VEÇUARA", head.ToArray(), w.ToArray(), rows.Select(x => x.ToArray()).ToList());
    }

    static Drawing StripTable(List<FootingDesign> part)
    {
        string[] head = { "Marka", "n", "B×h", "L (m)", part.Any(x => x.RibH > 0) ? "Trau / muri" : "Muri", "n (kN/m)", "σ / σlej", "Tërthore", "Gjatësore", "V/VRd", "" };
        double[] w = { 11, 6, 16, 12, 20, 14, 14, 16, 16, 11, 6 };
        var rows = part.Select(fd => new[]
        {
            fd.Mark, fd.Ids.Count.ToString(), $"{Num.Cm(fd.Lv)}x{Num.Cm(fd.H)}", Num.F(fd.Length / 1000, "0.00"),
            fd.WallMarks.Count > 0 ? string.Join(", ", fd.WallMarks.Take(3)) : $"t = {Num.Cm(fd.WallT)}",
            fd.NKnown ? $"{fd.NEd:0}" : "–", $"{fd.SigmaSls:0}/{fd.SigmaAllow:0}",
            $"Ø{fd.DiaV:0}/{Num.Cm5(fd.SV)}", $"{fd.LongN}Ø{fd.LongDia:0}", Num.F(fd.VRatio, "0.00"), fd.Fail ? "✗" : "✓",
        });
        return Blocks.Table(part.All(x => x.RibH > 0) ? "TABELA E KRAHËVE TË TRARËVE" : "TABELA E THEMELEVE SHIRIT", head, w, rows);
    }

    static List<string> Notes(VkProject p, Urim r, List<FootingDesign> part)
    {
        var f = part[0];
        bool pads = part.Any(x => !x.IsStrip), strips = part.Any(x => x.IsStrip && x.RibH <= 0), ribs = part.Any(x => x.RibH > 0);
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Join(p.Info, part.Select(x => x.Concrete))}, çeliku {p.Info.Steel}, mbulesa {Num.Cm5(f.Cover)} cm; beton i varfër C12/15 10 cm nën themele. " +
            $"Toka σlej = {r.SoilAllow:0} kN/m²: gërmimi kontrollohet nga gjeologu para betonimit.",
            $"Presioni: (NEd/{Num.F(r.SlsFactor, "0.00")} + pesha e themelit dhe e dheut deri në {Num.Level(r.GroundLevel)})/A', A' = B'·L' me B' = B − 2e (EC7 Aneksi D).",
        };
        if (pads)
        {
            n.Add("Momenti në prerjen 0.15·c brenda faqes së kolonës (EC2 9.8.2.1); prerja në d nga faqja (6.2.2); shpimi me perimetrat a ≤ 2d " +
                  "dhe reaksionin e tokës brenda tyre (6.4.4(2)).");
            if (part.Where(x => x.Moments).ToList() is { Count: > 0 } mm)
                n.Add($"Mu / Mv (kNm): momentet më të mëdha të kolonës te fundi i themelit (nga MIDAS, me prerjen × h)" + (mm.Max(x => x.Over) > 1.001 ? $", pjesa e tërmetit × γRd·Ω deri {Num.F(mm.Max(x => x.Over), "0.00")} (EC8 4.4.2.6)" : "") + "; presioni, armimi dhe shpimi i kanë brenda.");
            n.Add("Rrjeta e poshtme U me krahët lart" + (part.Any(x => x.TopDia > 0) ? ", e sipërmja U me krahët poshtë" : "") +
                  "; shtresa me momentin më të madh poshtë. Shufrat e para në ≤ s/2 nga skaji.");
            n.Add("Fitilat e kolonave me këmbë mbi rrjetën e poshtme, pjesa e drejtë ≥ lbd në shtypje (EC2 8.4.4); 2 stafa të mbyllura brenda " +
                  "themelit mbajnë fitilat (fletët e kolonave K-K).");
        }
        if (part.Any(x => x.Strap.Length > 0))
            n.Add("Themelet ekscentrikë në kufirin e pronës lidhen me tra balancues drejt kolonës së brendshme: R = N·l/(l − e), trau merr M = N·e " +
                  "(sipër) dhe V = N·e/(l − e) – fletët e trarëve K-B.");
        if (p.Elements.Any(Footings.IsTie))
            n.Add($"Trarët lidhës në dy drejtime (EC8-1 5.8.2, EC8-5 5.4.1.2): bw ≥ {Num.Cm(r.TieMinB)} cm, h ≥ 40/50 cm, ρ ≥ {Num.F(r.TieRhoMin * 100, "0.0")} % " +
              $"sipër e poshtë, forca ±{Num.F(r.TieCoef, "0.0")}·α·S·NEd (toka {r.GroundType}); armimi në fletët K-B.");
        if (strips)
            n.Add($"Shiritat nën mure: U tërthore me krahët lart, gjatësoret ≥ {r.StripLongRatio * 100:0} % e tërthoreve në copa ≤ {r.StockLength / 1000:0} m " +
                  "me mbivendosje l0; fitilat e murit me këmbë mbi rrjetë (K-M).");
        if (ribs)
        {
            n.Add($"Trarët e themelit (T i përmbysur) llogariten si skarë mbi tokë elastike, ks = {r.SoilKs / 1000:0.#} MN/m³ me mbështjellësen 0.5–2·ks; ks konfirmohet nga raporti gjeoteknik.");
            n.Add($"Krahu punon si konsol nga faqja e brinjës: U tërthore poshtë me këmbët lart, gjatësoret ≥ {r.StripLongRatio * 100:0} % e tërthoreve. Te kryqëzimet U-të e drejtimit më të ngarkuar " +
                  "vazhdojnë, të tjerat ndalen 1/3 e gjerësisë brenda.");
            n.Add("Brinja armohet te fletët K-B: poshtë te kolonat dhe sipër në hapësira; stafat e mbyllura zbresin deri te hekuri i krahut. Betonohet krahu, pastaj brinja, me sipërfaqe të ashpërsuar.");
        }
        n.Add("Gjatësitë në cm, kuotat në m.");
        return n;
    }

    /// <summary>Themel katror me kolonë katrore në qendër dhe të njëjtat shufra në të dy drejtimet: mjafton prerja a-a.</summary>
    static bool Symmetric(FootingDesign fd)
    {
        if (fd.IsStrip || fd.Columns.Count != 1 || fd.Strap.Length > 0) return false;
        if (Math.Abs(fd.Lu - fd.Lv) > 10 || Math.Abs(fd.DiaU - fd.DiaV) > 0.1 || Math.Abs(fd.SU - fd.SV) > 1 || Math.Abs(fd.TopSU - fd.TopSV) > 1) return false;
        var cb = Geo.BoundsOf(fd.Columns[0]); var bb = fd.Bounds;
        return Math.Abs(cb.W - cb.H) < 10 && Math.Abs((cb.MinX + cb.MaxX) / 2 - (bb.MinX + bb.MaxX) / 2) < 10
               && Math.Abs((cb.MinY + cb.MaxY) / 2 - (bb.MinY + bb.MaxY) / 2) < 10;
    }

    /// <summary>Vijat e prerjeve: a-a përgjatë u, b-b përgjatë v, nëpër kolonë (pak larg aksit që shenja të mos bjerë mbi të).</summary>
    internal static (double A, double B) CutLines(FootingDesign fd)
    {
        if (fd.Columns.Count == 0) return (0, 0);
        var cb = Geo.BoundsOf(fd.Columns[0]);
        double va = fd.Columns.Average(c => Geo.Centroid(c).Y) + cb.H / 4;
        double ub = (cb.MinX + cb.MaxX) / 2 + cb.W / 4;
        return (va, ub);
    }

    /// <summary>Akset që kalojnë nga qendrat e kolonave: (emri, true = përgjatë u në v = Off, false = përgjatë v në u = Off).</summary>
    static List<(string Name, bool AlongU, double Off)> Axes(VkProject p, FootingDesign fd)
    {
        var res = new List<(string, bool, double)>();
        foreach (var c in fd.Columns)
        {
            var cl = Geo.Centroid(c); var cg = fd.Global(cl);
            foreach (var g in p.Grids)
            {
                var gd = g.B - g.A;
                if (gd.Len < 1) continue;
                var gu = gd.Unit;
                if (Math.Abs((cg - g.A).Cross(gu)) > 30) continue;
                double du = gu.Dot(fd.U), dv = gu.Dot(fd.V);
                if (Math.Abs(du) > 0.999) res.Add((g.Name, true, Math.Round(cl.Y)));
                else if (Math.Abs(dv) > 0.999) res.Add((g.Name, false, Math.Round(cl.X)));
            }
        }
        return res.Distinct().ToList();
    }

    /// <summary>Plani i themelit 1:25: konturi, kolona, rrjeta e poshtme, akset, trarët lidhës, kuotat dhe prerjet.</summary>
    internal static Drawing Plan(VkProject p, FootingDesign fd, Urim r, int sc, Dictionary<string, string> tieMark, bool sym)
    {
        var d = new Drawing($"plani {fd.Mark}") { Tag = $"themel:{fd.Ids[0]}@{sc}", Parts = BarFields.Mark(Footings.Kind, fd.Bars) };
        double k = 1.0 / sc;
        P2 M(P2 q) => q * k;
        var o = fd.Outline.Select(M).ToList();
        var bb = Geo.BoundsOf(o);
        d.Add(new Hatch(o, Layers.PlanSlab));
        d.Add(new PLine(o, true, Layers.Concrete));
        // trarët lidhës: copa 30 cm jashtë themelit me ndërprerje; anët ku dalin largojnë etiketat dhe kuotat
        const double Stub = 300;
        double extL = 0, extR = 0, extB = 0, extT = 0;
        var tieOffs = new List<(bool AlongU, double Off)>();
        foreach (var t in fd.Ties)
        {
            var (_, t1) = CapDesign.Clip(fd.Outline, t.At, t.Dir);
            if (t1 <= 0) continue;
            var nrm = t.Dir.Perp * (t.B / 2);
            var a0 = t.At + t.Dir * t1; var a1 = t.At + t.Dir * (t1 + Stub);
            double ex = Stub * k + 1.5;
            if (Math.Abs(t.Dir.X) > 0.7) { if (t.Dir.X < 0) extL = ex; else extR = ex; }
            else if (t.Dir.Y < 0) extB = ex; else extT = ex;
            d.Add(new Hatch(new List<P2> { M(a0 - nrm), M(a1 - nrm), M(a1 + nrm), M(a0 + nrm) }, Layers.PlanSlab));
            d.L(M(a0 - nrm), M(a1 - nrm), Layers.Concrete); d.L(M(a0 + nrm), M(a1 + nrm), Layers.Concrete);
            PileSheet.Zig(d, M(a1 - nrm), M(a1 + nrm));
            bool alongU = Math.Abs(t.Dir.X) > 0.7;
            tieOffs.Add((alongU, alongU ? t.At.Y : t.At.X));
        }
        foreach (var c in fd.Columns)
        {
            var cp = c.Select(M).ToList();
            d.Add(new Hatch(cp, Layers.PlanCut));
            d.Add(new PLine(cp, true, Layers.Concrete));
        }
        var (va, ub) = CutLines(fd);
        // ---- shufrat e poshtme (të dy drejtimet), etiketat larg prerjeve dhe trarëve
        var labelsR = new List<(double Y, P2 At, int Nr, string S)>();
        var labelsB = new List<(double X, P2 At, int Nr, string S)>();
        foreach (var (kind, alongU) in new[] { ("u", true), ("v", false) })
        {
            var pos = fd.Bars.FirstOrDefault(b => b.Name == $"poshtë {kind}");
            if (pos is null) continue;
            var rows = Footings.Rows(fd, alongU, pos.Spacing, fd.Cover);
            var dir = alongU ? new P2(1, 0) : new P2(0, 1); var perp = alongU ? new P2(0, 1) : new P2(1, 0);
            d.Of(pos.Part, () => { foreach (var m in rows) d.L(M(perp * m.Off + dir * m.T0), M(perp * m.Off + dir * m.T1), Layers.Bar); });
            if (rows.Count == 0) continue;
            double cut = alongU ? va : ub;
            var avoid = tieOffs.Where(x => x.AlongU == alongU).Select(x => x.Off).Append(cut).ToList();
            var order = rows.Select((m, i) => (m, i)).OrderBy(x => Math.Abs(x.i - rows.Count / 4.0)).Select(x => x.m).ToList();
            int li = order.FindIndex(m => avoid.All(a => Math.Abs(m.Off - a) > 350));
            var lab = order[Math.Max(0, li)];
            var at = M(perp * lab.Off + dir * (lab.T0 + (lab.T1 - lab.T0) * 0.85));
            string s = $"{rows.Count}Ø{pos.Dia:0}/{Num.Cm5(pos.Spacing)}";
            if (alongU) labelsR.Add((at.Y, at, pos.Nr, s)); else labelsB.Add((at.X, at, pos.Nr, s));
        }
        double xR = bb.MaxX + extR + 5, yPrev = double.MaxValue;
        foreach (var l in labelsR.OrderByDescending(x => x.Y))
        {
            double y = Math.Min(l.Y, yPrev - 5);
            d.L(l.At, new P2(xR, y), Layers.Thin);
            d.Add(new Circle(l.At, 0.3, Layers.Thin, true));
            PileSheet.Tag(d, new P2(xR, y), l.Nr, l.S, true, LabelH);
            yPrev = y;
        }
        double yB = bb.MinY - extB - 5, xPrev = double.MinValue;
        foreach (var l in labelsB.OrderBy(x => x.X))
        {
            double x = Math.Max(l.X, xPrev + 5);
            d.L(l.At, new P2(x, yB), Layers.Thin);
            d.Add(new Circle(l.At, 0.3, Layers.Thin, true));
            d.Bubble(new P2(x, yB - 2.2), l.Nr, 1.8);
            d.Of(d.PartOf(l.Nr), () => d.T(new P2(x, yB - 4.6), LabelH, l.S, Layers.Bar, HA.Right, VA.Middle, Math.PI / 2));
            xPrev = x;
        }
        // ---- trarët lidhës: emri pranë copës
        foreach (var t in fd.Ties)
        {
            var (_, t1) = CapDesign.Clip(fd.Outline, t.At, t.Dir);
            if (t1 <= 0) continue;
            string nm = (tieMark.TryGetValue(t.Id, out var mk) ? mk + " " : "") + $"{Num.Cm(t.B)}x{Num.Cm(t.H)}";
            var at = M(t.At + t.Dir * (t1 + Stub / 2) + t.Dir.Perp * (t.B / 2 + 100));
            double rot = Math.Atan2(t.Dir.Y, t.Dir.X);
            if (rot > Math.PI / 2 + 1e-6) rot -= Math.PI; else if (rot < -Math.PI / 2 - 1e-6) rot += Math.PI;
            d.T(at, 1.6, nm, Layers.Text, HA.Center, VA.Bottom, rot);
        }
        // ---- kuotat: skajet + faqet e kolonave (u poshtë, v majtas), skajet + akset
        var axes = Axes(p, fd);
        double yD = bb.MinY - extB - 5 - (labelsB.Count > 0 ? 4.6 + labelsB.Max(l => TextMetrics.Width(l.S, LabelH)) + 3 : 0) - 2;
        var bxs = fd.Bounds;
        List<double> Chain(IEnumerable<double> extra, double a, double b) =>
            extra.Append(a).Append(b).Select(v => Math.Round(v)).Distinct().OrderBy(v => v).ToList();
        var us = Chain(fd.Columns.SelectMany(c => new[] { c.Min(q => q.X), c.Max(q => q.X) }), bxs.MinX, bxs.MaxX);
        var ua = Chain(axes.Where(x => !x.AlongU).Select(x => x.Off), bxs.MinX, bxs.MaxX);
        for (int i = 1; i < us.Count; i++) d.Add(new Dim(new P2(us[i - 1] * k, yD), new P2(us[i] * k, yD), 0, sc, Layers.Dim));
        double yD2 = yD - 5;
        if (ua.Count > 2) for (int i = 1; i < ua.Count; i++) d.Add(new Dim(new P2(ua[i - 1] * k, yD2), new P2(ua[i] * k, yD2), 0, sc, Layers.Dim));
        else yD2 = yD;
        d.Add(new Dim(new P2(us[0] * k, yD2 - 5), new P2(us[^1] * k, yD2 - 5), 0, sc, Layers.Dim));
        double xD = bb.MinX - extL - 5;
        var vs = Chain(fd.Columns.SelectMany(c => new[] { c.Min(q => q.Y), c.Max(q => q.Y) }), bxs.MinY, bxs.MaxY);
        var vaa = Chain(axes.Where(x => x.AlongU).Select(x => x.Off), bxs.MinY, bxs.MaxY);
        for (int i = 1; i < vs.Count; i++) d.Add(new Dim(new P2(xD, vs[i] * k), new P2(xD, vs[i - 1] * k), 0, sc, Layers.Dim));
        double xD2 = xD - 5;
        if (vaa.Count > 2) for (int i = 1; i < vaa.Count; i++) d.Add(new Dim(new P2(xD2, vaa[i] * k), new P2(xD2, vaa[i - 1] * k), 0, sc, Layers.Dim));
        else xD2 = xD;
        d.Add(new Dim(new P2(xD2 - 5, vs[^1] * k), new P2(xD2 - 5, vs[0] * k), 0, sc, Layers.Dim));
        // ---- akset: vija pikë–vijë nëpër kolonë, rrethi sipër (u) / majtas (v)
        foreach (var (name, alongU, off) in axes)
        {
            if (alongU)
            {
                double y = off * k, x0 = xD2 - 5 - 10;
                d.L(new P2(x0 + 3, y), new P2(bb.MaxX + extR + 3, y), Layers.Grid);
                d.GridBubble(new P2(x0, y), name, 3.0);
            }
            else
            {
                double x = off * k, y1 = bb.MaxY + extT + 10;
                d.L(new P2(x, bb.MinY - extB - 3), new P2(x, y1 - 3), Layers.Grid);
                d.GridBubble(new P2(x, y1), name, 3.0);
            }
        }
        // ---- shenjat e prerjeve
        PileSheet.Cut(d, new P2(bb.MinX - extL - 1.5, va * k), new P2(bb.MaxX + extR + 1.5, va * k), new P2(0, 1), "a");
        if (!sym) PileSheet.Cut(d, new P2(ub * k, bb.MaxY + extT + 1.5), new P2(ub * k, bb.MinY - extB - 1.5), new P2(-1, 0), "b");
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), $"THEMELI {fd.Mark}" + (fd.Same > 1 ? $" (×{fd.Same})" : "") + " – ARMIMI POSHTË", $"SH. 1:{sc}", 3.2);
        d.T(new P2(e.MinX, e.MaxY + 3.5), 2.0, $"{fd.Kind}, {Num.Cm(fd.Lu)}x{Num.Cm(fd.Lv)}, h={Num.Cm(fd.H)} cm, kolona {ColText(fd)}" +
            (fd.Strap.Length > 0 ? ", me tra balancues" : ""), Layers.Text, HA.Left, VA.Bottom);
        return d;
    }

    /// <summary>Betoni i varfër 10 cm dhe toka nën të, nga <paramref name="x0"/> te <paramref name="x1"/> (njësi vizatimi).</summary>
    static void Lean(Drawing d, double x0, double x1, double y, double k)
    {
        double hl = 100 * k;
        d.Add(new Hatch(new List<P2> { new(x0, y - hl), new(x1, y - hl), new(x1, y), new(x0, y) }, Layers.LeanFill));
        d.Add(new PLine(new List<P2> { new(x0, y - hl), new(x1, y - hl), new(x1, y), new(x0, y) }, true, Layers.Thin));
        var s0 = new P2(x0 - 3, y - hl); var s1 = new P2(x1 + 3, y - hl);
        d.Add(new Line(s0, s1, Layers.Soil));
        for (double t = 0.8; t < s1.X - s0.X; t += 2.2) d.L(s0 + new P2(t, 0), s0 + new P2(t - 1.0, -1.0), Layers.Soil);
    }

    /// <summary>
    /// Prerja e themelit 1:25 përgjatë u (a-a) ose v (b-b) në largësinë <paramref name="at"/>: betoni, betoni i varfër, toka,
    /// kolona me fitilat dhe stafat, trarët lidhës që dalin në këtë drejtim, U poshtë/sipër, shufrat tërthore (pika).
    /// </summary>
    internal static Drawing Section(FootingDesign fd, Urim r, bool alongU, double at, int sc, Dictionary<string, string> tieMark, bool sym)
    {
        var d = new Drawing($"prerja {fd.Mark} {(alongU ? "a" : "b")}") { Tag = $"themel:{fd.Ids[0]}@{sc}", Parts = BarFields.Mark(Footings.Kind, fd.Bars) };
        double k = 1.0 / sc;
        var dir = alongU ? new P2(1, 0) : new P2(0, 1);
        var other = alongU ? new P2(0, 1) : new P2(1, 0);
        var (t0, t1) = CapDesign.Clip(fd.Outline, other * at, dir);
        double zT = fd.ZTop, zB = zT - fd.H, c = fd.Cover;
        P2 M(double t, double z) => new((t - t0) * k, (z - zT) * k);
        double W = (t1 - t0) * k;
        // ---- trarët lidhës në këtë drejtim (copë 40 cm me ndërprerje)
        const double Stub = 400;
        var ties = fd.Ties.Where(t => Math.Abs(t.Dir.Dot(dir)) > 0.99 && Math.Abs(t.At.Dot(other) - at) < t.B / 2 + 1).ToList();
        foreach (var t in ties)
        {
            int sg = t.Dir.Dot(dir) > 0 ? 1 : -1;
            double te = sg > 0 ? t1 : t0, tf = te + sg * Stub;
            var pr = new List<P2> { M(te, t.ZTop - t.H), M(tf, t.ZTop - t.H), M(tf, t.ZTop), M(te, t.ZTop) };
            d.Add(new Hatch(pr, Layers.ConcreteFill));
            d.L(pr[0], pr[1], Layers.Concrete); d.L(pr[3], pr[2], Layers.Concrete);
            PileSheet.Zig(d, pr[1], pr[2]);
            string nm = (tieMark.TryGetValue(t.Id, out var mk) ? mk + " " : "") + $"{Num.Cm(t.B)}x{Num.Cm(t.H)} (K-B)";
            d.T(M((te + tf) / 2, t.ZTop) + new P2(0, 1.2), 1.6, nm, Layers.Text, HA.Center, VA.Bottom);
        }
        // ---- betoni, betoni i varfër, toka
        var conc = new List<P2> { M(t0, zB), M(t1, zB), M(t1, zT), M(t0, zT) };
        d.Add(new Hatch(conc, Layers.ConcreteFill));
        d.Add(new PLine(conc, true, Layers.Concrete));
        Lean(d, -100 * k, W + 100 * k, (zB - zT) * k, k);
        // ---- shufrat
        string kind = alongU ? "u" : "v", okind = alongU ? "v" : "u";
        var bot = fd.Bars.FirstOrDefault(b => b.Name == $"poshtë {kind}");
        var botX = fd.Bars.FirstOrDefault(b => b.Name == $"poshtë {okind}");
        var top = fd.Bars.FirstOrDefault(b => b.Name == $"sipër {kind}");
        var topX = fd.Bars.FirstOrDefault(b => b.Name == $"sipër {okind}");
        bool low = alongU == fd.ULow;
        double dThis = bot?.Dia ?? fd.DiaU, dX = botX?.Dia ?? fd.DiaV;
        double zb1 = zB + c + (low ? dThis / 2 : dX + dThis / 2);
        double zbX = zB + c + (low ? dThis + dX / 2 : dX / 2);
        double tdia = fd.TopDia;
        double zt1 = zT - c - (low ? tdia / 2 : tdia + tdia / 2);
        double ztX = zT - c - (low ? tdia + tdia / 2 : tdia / 2);
        double i0 = t0 + c + dThis / 2, i1 = t1 - c - dThis / 2;
        if (bot is not null)
            d.Of(bot.Part, () => d.Add(new PLine(new List<P2> { M(i0, zb1 + fd.Leg), M(i0, zb1), M(i1, zb1), M(i1, zb1 + fd.Leg) }, false, Layers.Bar)));
        if (top is not null)
            d.Of(top.Part, () => d.Add(new PLine(new List<P2> { M(i0 + 25, zt1 - fd.Leg), M(i0 + 25, zt1), M(i1 - 25, zt1), M(i1 - 25, zt1 - fd.Leg) }, false, Layers.Bar)));
        var dotsB = botX is null ? new List<double>() : Footings.Rows(fd, !alongU, botX.Spacing, c).Where(m => at >= m.T0 - 1 && at <= m.T1 + 1).Select(m => m.Off).ToList();
        var dotsT = topX is null ? new List<double>() : Footings.Rows(fd, !alongU, topX.Spacing, c).Where(m => at >= m.T0 - 1 && at <= m.T1 + 1).Select(m => m.Off).ToList();
        double rd = Math.Max(0.35, dX / 2 * k);
        foreach (var t in dotsB) d.Of(botX!.Part, () => d.Add(new Circle(M(t, zbX), rd, Layers.Bar, true)));
        foreach (var t in dotsT) d.Of(topX!.Part, () => d.Add(new Circle(M(t, ztX), Math.Max(0.35, tdia / 2 * k), Layers.Bar, true)));
        // ---- kolona e prerë me fitilat dhe stafat në themel
        double hc = 500;
        foreach (var col in fd.Columns)
        {
            var os = col.Select(q => q.Dot(other)).ToList();
            if (at < os.Min() - 1 || at > os.Max() + 1) continue;
            var ts = col.Select(q => q.Dot(dir)).ToList();
            double c0 = ts.Min(), c1 = ts.Max();
            var cp = new List<P2> { M(c0, zT), M(c1, zT), M(c1, zT + hc), M(c0, zT + hc) };
            d.Add(new Hatch(cp, Layers.ConcreteFill));
            d.L(cp[0], cp[3], Layers.Concrete); d.L(cp[1], cp[2], Layers.Concrete);
            PileSheet.Zig(d, cp[3], cp[2]);
            double zs = zB + c + fd.DiaU + fd.DiaV + fd.StarterDia / 2, foot = Math.Max(400, Num.Up(12 * fd.StarterDia, 50));
            foreach (int sg in new[] { -1, 1 })
            {
                double tx = sg < 0 ? c0 + 50 : c1 - 50;
                d.Add(new PLine(new List<P2> { M(tx - sg * foot, zs), M(tx, zs), M(tx, zT + hc - 60) }, false, Layers.BarThin));
            }
            // 2 stafa brenda themelit
            foreach (double z in new[] { zT - 100, zs + Math.Min(250, (zT - 100 - zs) / 2) })
                d.L(M(c0 + 40, z), M(c1 - 40, z), Layers.Stirrup);
            var lp = M(c1 - 50, zT + hc * 0.6);
            var lt = lp + new P2(5, 2);
            d.L(lp, lt, Layers.Thin);
            d.T(lt + new P2(0.6, 0.9), 1.8, $"fitilat Ø{fd.StarterDia:0} e kolonës (K-K), këmba {Num.Cm(foot)}", Layers.Text, HA.Left, VA.Middle);
            d.T(lt + new P2(0.6, -1.5), 1.8, "+ 2 stafa të mbyllura në themel", Layers.Text, HA.Left, VA.Middle);
        }
        // ---- etiketat (djathtas përtej copës së traut kur ka)
        double xLab = W + 4 + (ties.Any(t => t.Dir.Dot(dir) > 0) ? Stub * k : 0);
        if (bot is not null)
        {
            var a0 = M(i0 + (i1 - i0) * 0.2, zb1);
            var lt = new P2(a0.X + 2, (zB - zT) * k + fd.H * k * 0.32);
            d.L(a0, lt - new P2(0, 0.5), Layers.Thin);
            d.Add(new Circle(a0, 0.3, Layers.Thin, true));
            PileSheet.Tag(d, lt, bot.Nr, $"Ø{bot.Dia:0}/{Num.Cm5(bot.Spacing)}", true, LabelH);
        }
        if (top is not null)
        {
            var a0 = M(i0 + (i1 - i0) * 0.75, zt1);
            var lt = new P2(a0.X - 2, -fd.H * k * 0.3);
            d.L(a0, lt + new P2(0, 0.5), Layers.Thin);
            d.Add(new Circle(a0, 0.3, Layers.Thin, true));
            PileSheet.Tag(d, lt, top.Nr, $"Ø{top.Dia:0}/{Num.Cm5(top.Spacing)} sipër", false, LabelH);
        }
        if (botX is not null && dotsB.Count > 0)
        {
            var q = M(dotsB[^1], zbX);
            var lt = new P2(xLab, q.Y - 2);
            d.L(q, lt, Layers.Thin);
            PileSheet.Tag(d, lt, botX.Nr, $"Ø{botX.Dia:0}/{Num.Cm5(botX.Spacing)}", true, LabelH);
        }
        if (topX is not null && dotsT.Count > 0)
        {
            var q = M(dotsT[^1], ztX);
            var lt = new P2(xLab, q.Y + 2);
            d.L(q, lt, Layers.Thin);
            PileSheet.Tag(d, lt, topX.Nr, $"Ø{topX.Dia:0}/{Num.Cm5(topX.Spacing)}", true, LabelH);
        }
        // ---- kuotat dhe nivelet
        double xl = -11 - (ties.Any(t => t.Dir.Dot(dir) < 0) ? Stub * k : 0);
        d.LevelMark(new P2(xl, 0), Num.Level(zT), "");
        d.LevelMark(new P2(xl, (zB - zT) * k), Num.Level(zB), "");
        // h majtas, ndërmjet niveleve dhe betonit (djathtas janë etiketat)
        double xh = xl + 5.5;
        d.Add(new Dim(new P2(xh, (zB - zT) * k), new P2(xh, 0), 0, sc, Layers.Dim));
        double yb = (zB - zT - 100) * k - 6;
        var ts2 = new List<double> { t0, t1 };
        foreach (var col in fd.Columns)
        {
            var os = col.Select(q => q.Dot(other)).ToList();
            if (at < os.Min() - 1 || at > os.Max() + 1) continue;
            ts2.Add(col.Min(q => q.Dot(dir))); ts2.Add(col.Max(q => q.Dot(dir)));
        }
        ts2 = ts2.Select(v => Math.Round(v)).Distinct().OrderBy(v => v).ToList();
        for (int i = 1; i < ts2.Count; i++) d.Add(new Dim(M(ts2[i - 1], 0) with { Y = yb }, M(ts2[i], 0) with { Y = yb }, 0, sc, Layers.Dim));
        if (ts2.Count > 2) d.Add(new Dim(new P2(0, yb - 5), new P2(W, yb - 5), 0, sc, Layers.Dim));
        var e = d.Extents;
        string nmS = alongU ? "a" : "b";
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PRERJA {nmS}-{nmS} ({fd.Mark})" + (sym ? " = b-b" : ""), $"SH. 1:{sc}", 3.0);
        return d;
    }

    /// <summary>Prerja tip e shiritit 1:20: betoni, betoni i varfër, muri me fitilat, U tërthore, gjatësoret, kuotat.</summary>
    /// <summary>Skeda "Armimi": plani dhe të dy prerjet (shiriti: vetëm prerja).</summary>
    internal static List<(string Title, Drawing D)> BenchViews(VkProject p, FootingDesign fd, Urim r, int sc)
    {
        if (fd.IsStrip) return new() { ("", StripSection(fd, r, sc)) }; var tie = new Dictionary<string, string>(); var (va, ub) = CutLines(fd);
        return new() { ("", Plan(p, fd, r, sc, tie, false)), ("", Section(fd, r, true, va, sc, tie, false)), ("", Section(fd, r, false, ub, sc, tie, false)) };
    }

    internal static Drawing StripSection(FootingDesign fd, Urim r, int sc)
    {
        var d = new Drawing($"prerja {fd.Mark}") { Tag = $"themel:{fd.Ids[0]}@{sc}", Parts = BarFields.Mark(Footings.Kind, fd.Bars) };
        double k = 1.0 / sc;
        var bb = fd.Bounds;
        double v0 = bb.MinY, v1 = bb.MaxY, zT = fd.ZTop, zB = zT - fd.H, c = fd.Cover;
        P2 M(double v, double z) => new((v - v0) * k, (z - zT) * k);
        double W = (v1 - v0) * k;
        var conc = new List<P2> { M(v0, zB), M(v1, zB), M(v1, zT), M(v0, zT) };
        d.Add(new Hatch(conc, Layers.ConcreteFill));
        d.Add(new PLine(conc, true, Layers.Concrete));
        Lean(d, -100 * k, W + 100 * k, (zB - zT) * k, k);
        // muri, ose brinja e traut të themelit (T i përmbysur)
        bool rib = fd.RibH > 0;
        double w0 = fd.WallV - fd.WallT / 2, w1 = fd.WallV + fd.WallT / 2, hw = rib ? fd.RibH : 800;
        var wp = new List<P2> { M(w0, zT), M(w1, zT), M(w1, zT + hw), M(w0, zT + hw) };
        d.Add(new Hatch(wp, Layers.ConcreteFill));
        d.L(wp[0], wp[3], Layers.Concrete); d.L(wp[1], wp[2], Layers.Concrete);
        if (rib) d.L(wp[3], wp[2], Layers.Concrete); else PileSheet.Zig(d, wp[3], wp[2]);
        // U tërthore, gjatësoret mbi to
        var tr = fd.Bars.FirstOrDefault(b => b.Name == "tërthore");
        var lg = fd.Bars.FirstOrDefault(b => b.Name == "gjatësore");
        double zb1 = zB + c + fd.DiaV / 2, zl = zB + c + fd.DiaV + fd.LongDia / 2;
        double i0 = v0 + c + fd.DiaV / 2, i1 = v1 - c - fd.DiaV / 2;
        if (tr is not null) d.Of(tr.Part, () => d.Add(new PLine(new List<P2> { M(i0, zb1 + fd.Leg), M(i0, zb1), M(i1, zb1), M(i1, zb1 + fd.Leg) }, false, Layers.Bar)));
        var dots = new List<double>();
        if (fd.LongN > 1)
            for (int j = 0; j < fd.LongN; j++) dots.Add(i0 + fd.DiaV / 2 + fd.LongDia / 2 + (i1 - i0 - fd.DiaV - fd.LongDia) * j / (fd.LongN - 1));
        foreach (var v in dots) d.Of(lg?.Part, () => d.Add(new Circle(M(v, zl), Math.Max(0.4, fd.LongDia / 2 * k), Layers.Bar, true)));
        // fitilat e murit me këmbë mbi rrjetë
        double zs = zl + fd.LongDia / 2 + 6, foot = 300;
        if (rib)
        {
            // stafa e traut deri te hekuri poshtë dhe shufrat e tij (armimi i plotë te fletët K-B)
            double a0 = w0 + c + 4, a1 = w1 - c - 4, b0 = zB + c + 4, b1 = zT + hw - c - 4;
            var loop = new List<P2> { M(a0, b0), M(a1, b0), M(a1, b1), M(a0, b1) };
            d.Add(new PLine(loop, true, Layers.Stirrup));
            ColumnSheet.Hooks(d, loop, false, Math.Clamp(r.StirrupHook(r.StirrupDia) * k, 1.2, 3.0));
            int nb = Math.Max(3, (int)Math.Round((a1 - a0) / 130) + 1);
            for (int j = 0; j < nb; j++)
                foreach (double z in new[] { b0 + 14, b1 - 14 })
                    d.Add(new Circle(M(a0 + 14 + (a1 - a0 - 28) * j / (nb - 1), z), Math.Max(0.4, 10 * k), Layers.BarThin, true));
        }
        else foreach (int sg in new[] { -1, 1 })
        {
            double tx = sg < 0 ? w0 + 40 : w1 - 40;
            d.Add(new PLine(new List<P2> { M(tx - sg * foot, zs), M(tx, zs), M(tx, zT + hw - 60) }, false, Layers.BarThin));
        }
        // etiketat
        if (tr is not null)
        {
            var a0 = M(i0 + (i1 - i0) * 0.18, zb1);
            var lt = new P2(a0.X + 2, (zB - zT) * k + fd.H * k * 0.35);
            d.L(a0, lt - new P2(0, 0.5), Layers.Thin);
            d.Add(new Circle(a0, 0.3, Layers.Thin, true));
            PileSheet.Tag(d, lt, tr.Nr, $"Ø{tr.Dia:0}/{Num.Cm5(tr.Spacing)}", true, LabelH);
        }
        if (lg is not null && dots.Count > 0)
        {
            var q = M(dots[^1], zl);
            var lt = new P2(W + 4, q.Y + 1);
            d.L(q, lt, Layers.Thin);
            PileSheet.Tag(d, lt, lg.Nr, $"{fd.LongN}Ø{fd.LongDia:0}", true, LabelH);
        }
        var lp = M(w1 - 40, zT + hw * 0.6);
        var lt2 = lp + new P2(5, 2);
        d.L(lp, lt2, Layers.Thin);
        d.T(lt2 + new P2(0.6, 0), 1.8, (rib ? "armimi i traut (K-B)" : "fitilat e murit (K-M)") + (fd.WallMarks.Count > 0 ? $" {string.Join(", ", fd.WallMarks.Take(3))}" : ""), Layers.Text, HA.Left, VA.Middle);
        // kuotat
        d.LevelMark(new P2(-8, 0), Num.Level(zT), "");
        d.LevelMark(new P2(-8, (zB - zT) * k), Num.Level(zB), "");
        if (rib)
        {
            d.LevelMark(new P2(-8, hw * k), Num.Level(zT + hw), "");
            d.Add(new Dim(new P2(W + 3, 0), new P2(W + 3, hw * k), 0, sc, Layers.Dim));
        }
        d.Add(new Dim(new P2(W + 3, (zB - zT) * k), new P2(W + 3, 0), 0, sc, Layers.Dim));
        double yb = (zB - zT - 100) * k - 6;
        var vs = new List<double> { v0, w0, w1, v1 }.Select(v => Math.Round(v)).Distinct().OrderBy(v => v).ToList();
        for (int i = 1; i < vs.Count; i++) d.Add(new Dim(M(vs[i - 1], 0) with { Y = yb }, M(vs[i], 0) with { Y = yb }, 0, sc, Layers.Dim));
        if (vs.Count > 2) d.Add(new Dim(new P2(0, yb - 5), new P2(W, yb - 5), 0, sc, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), $"PRERJA TIP {fd.Mark}" + (fd.Ids.Count > 1 ? $" (×{fd.Ids.Count})" : ""), $"SH. 1:{sc}", 3.0);
        d.T(new P2(e.MinX, e.MaxY + 3.5), 2.0, (rib ? $"krahu i traut të themelit {Num.Cm(fd.Lv)}x{Num.Cm(fd.H)} cm, L = {Num.F(fd.Length / 1000, "0.00")} m, trau {Num.Cm(fd.WallT)}x{Num.Cm(fd.RibH + fd.H)} cm"
                : $"shirit {Num.Cm(fd.Lv)}x{Num.Cm(fd.H)} cm, L = {Num.F(fd.Length / 1000, "0.00")} m, muri t = {Num.Cm(fd.WallT)} cm"),
            Layers.Text, HA.Left, VA.Bottom);
        return d;
    }
}
