using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fleta K-TH e gropës së ashensorit, si Objekti D K.06 (A2 horizontale si fletët e tjera K-TH; A1/A0 kur nuk nxë):
/// sipër: plani 1:50 (radieri me hapjen, fundi me kuotën, blloku me vijë të ndërprerë, akset afër me kutitë në të dy
///   skajet, kuotat aks–faqe, shenjat e prerjeve) | prerjet e betonit a-a dhe b-b 1:50 njëra mbi tjetrën | skicat e sytheve
///   dhe kalorësve | tabela e hekurit me tabelën përmbledhëse poshtë;
/// poshtë: prerjet e armimit a-a dhe b-b 1:25, secila me U-në dhe gjatësoren e shpalosura në shkallë poshtë saj;
/// shënimet e shkurtra në shiritin e titullit.
/// Etiketat si te Urimi: sythet me etiketë jashtë sipër, U përgjatë prerjes nga brenda gropës, U tërthore nga poshtë,
/// gjatësoret me krehër dhe "nØd" vertikal; shufrat e pllakës (radieri) të holla me referencën te fletët e radierit.
/// </summary>
public static class PitSheet
{
    const double Gap = 8, TH = 2.0, Lean = 100;

    public static List<Sheet> All(VkProject p, Urim r, List<PitDesign> pits, Func<string> nextCode, string raftRef, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var res = new List<Sheet>();
        foreach (var pd in pits)
        {
            var sh = Make(p, pd, r, nextCode(), raftRef, opt);
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
            res.Add(sh);
        }
        return res;
    }

    public static Sheet Make(VkProject p, PitDesign pd, Urim r, string code, string raftRef, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var pk = (opt ?? SheetOptions.Auto).For("K-TH", pd.Mark);
        int sp = pk.View ?? 50, sr = pk.Section ?? 25;
        var plan = Plan(p, pd, r, sp);
        var ca = Concrete(pd, true, sp);
        var cb = Concrete(pd, false, sp);
        // prerjet e armimit 1:25 me U-në dhe gjatësoret e shpalosura në shkallë poshtë tyre (si K.06)
        var ra = Rebar(pd, true, sr, raftRef);
        var rb = Rebar(pd, false, sr, raftRef);
        // skicat e tjera (sythet, kalorësit, muri ndarës) në një kolonë
        var sideIdx = pd.Bars.Select((b, i) => (b, i)).Where(x => x.b.Name is "sythe" or "sythe ndarëse" or "gjatësore ndarëse" or "kalorës")
                             .Select(x => x.i).ToArray();
        var side = Sketches(pd, sideIdx, "SKICAT E SHUFRAVE");
        var sch = Schedule(pd);
        var table = Blocks.BarTable(sch, $"ELEMENTI – GROPA E ASHENSORIT {pd.Mark}", "gropë");
        var sum = Blocks.SummaryTable(sch);
        var notes = Notes(p, pd, r, raftRef);

        // fleta e gropës është A2 vertikale (modeli i Urimit, RUBINI K-TH-05): plani me prerjet e betonit sipër, çdo prerje e
        // armimit në rreshtin e vet me skicat dhe tabelat djathtas; horizontale (si K.06) vetëm kur vertikalja nuk e nxë
        var stack = Stack(Gap, ca, cb);
        var tbl = Stack(Gap, table, sum);
        var tall = new List<List<List<Drawing>>>
        {
            new() { new() { plan, stack }, new() { ra, side }, new() { rb, tbl } },
            new() { new() { plan, stack }, new() { ra, tbl }, new() { rb, side } },
            new() { new() { plan, tbl }, new() { ca, cb }, new() { ra }, new() { rb, side } },
            new() { new() { plan, side }, new() { ca, cb }, new() { ra }, new() { rb, tbl } },
            new() { new() { plan, stack }, new() { ra, side }, new() { rb }, new() { table, sum } },
        };
        var wide = new List<List<List<Drawing>>>
        {
            new() { new() { plan, stack, side, tbl }, new() { ra, rb } },
            new() { new() { plan, stack, tbl }, new() { ra, rb, side } },
            new() { new() { plan, stack, side }, new() { ra, rb }, new() { table, sum } },
        };

        Sheet? sheet = null;
        foreach (var f in pk.Format is { } ff ? new[] { ff } : new[] { Formats.A2, Formats.A2H, Formats.A1V, Formats.A1, Formats.A0V, Formats.A0 })
        foreach (var rows in f.H > f.W ? tall : wide)
        {
            var a = f.Area;
            var hs = rows.Select(rw => rw.Max(x => x.Extents.H)).ToList();
            // të paktën Gap në skaje dhe ndërmjet pjesëve
            var ws = rows.Select(rw => rw.Sum(x => x.Extents.W) + Gap * (rw.Count + 1)).ToList();
            double total = hs.Sum();
            string? why = total + Gap * (rows.Count + 1) > a.H ? "lartësia" : ws.Max() > a.W ? "gjerësia" : !TitleBlock.NotesFit(f, notes) ? "shënimet" : null;
            var content = new Drawing { Blocks = true };
            // hapësira e lirë ndahet njëtrajtësisht: ndërmjet rreshtave dhe ndërmjet pjesëve të rreshtit
            double free = Math.Max(Gap, (a.H - total) / (rows.Count + 1));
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
            sheet = new Sheet
            {
                Code = code, Format = f, Content = content, Scales = $"1:{sp}, 1:{sr}", Key = pd.Mark, Owners = { pd.Mark },
                Title = $"GROPA E ASHENSORIT {pd.Mark}" + (pd.Same > 1 ? $" (×{pd.Same})" : "") + " – ARMIMI",
            };
            sheet.Notes.AddRange(notes);
            foreach (var w in pd.Warnings) sheet.Warnings.Add(w);
            if (why is null) return sheet;
        }
        sheet!.Warnings.Add(pk.Any ? $"Zgjedhja me dorë ({pk.Text}) nuk e nxë përmbajtjen – zgjidh një format më të madh, shkallë më të vogël ose Auto." : $"{sheet.Format.Name}: nuk nxë.");
        return sheet;
    }

    /// <summary>Pjesët njëra nën tjetrën, të rreshtuara majtas.</summary>
    static Drawing Stack(double gap, params Drawing[] ds)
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

    // ==================================================================================================================
    // tabela dhe shënimet
    // ==================================================================================================================

    static BarSchedule Schedule(PitDesign pd)
    {
        var s = new BarSchedule();
        foreach (var b in pd.Bars)
            s.Rows.Add(new BarRow(b.Nr, b.Dia, b.Shape, b.Role, b.Length, b.Count, pd.Same, b.Sketch)
            {
                Note = b.Name switch { "U-X" or "U-Y" => "sipër e poshtë", "kalorës" => "kalorës", "sythe ndarëse" or "gjatësore ndarëse" => "muri ndarës", _ => "" },
            });
        s.Summarize();
        return s;
    }

    static string r2(PitDesign pd) => pd.ChairArea.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    static string Desc(PitDesign pd, PitBar b) => b.Name switch
    {
        "U-X" or "U-Y" => $"Poz. {b.Nr} – {b.Name}: {b.Count}Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} ({b.Text}), U e poshtme me krahët lart dhe e sipërme me krahët poshtë, " +
                          "e njëjta formë e zhvendosur një Ø; nga faqja e jashtme e murit te tjetra.",
        "sythe" => $"Poz. {b.Nr} – sythe të mbyllura Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} ({b.Text} cm) në muret e gropës, nga fundi i bllokut te faqja " +
                   "e sipërme e radierit.",
        "gjatësore X" or "gjatësore Y" => $"Poz. {b.Nr} – {b.Name}: Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} në të dy faqet e mureve ({pd.ZOut.Count} jashtë + {pd.ZIn.Count} brenda për mur), brenda sytheve.",
        "sythe ndarëse" => $"Poz. {b.Nr} – sythe të mbyllura Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} ({b.Text} cm) në murin ndarës të gropës (nën murin ndarës " +
                           "të kafazit), nga fundi i bllokut te faqja e sipërme e radierit.",
        "gjatësore ndarëse" => $"Poz. {b.Nr} – gjatësoret e murit ndarës Ø{b.Dia:0}/{Num.Cm5(b.Spacing)} në të dy faqet ({pd.ZIn.Count} për faqe), " +
                               "të ankoruara deri te faqet e jashtme të mureve të gropës.",
        "kalorës" => $"Poz. {b.Nr} – kalorës Ø{b.Dia:0} ({b.Text}) ndërmjet rrjetave të fundit, 1 copë / {r2(pd)} m², të lidhur te rrjeta e poshtme.",
        _ => $"Poz. {b.Nr} – {b.Name}.",
    };

    static List<string> Notes(VkProject p, PitDesign pd, Urim r, string raftRef)
    {
        var n = new List<string>
        {
            $"Gropa {pd.Mark}{(pd.Same > 1 ? $" (×{pd.Same})" : "")}: drita {Num.Cm(pd.Bx)}x{Num.Cm(pd.By)} cm, thellësia {Num.Cm(pd.Depth)} cm nga faqja e radierit, " +
            $"fundi {Num.Cm(pd.Tf)} cm, anësoret {Num.Cm(pd.Tw)} cm" +
            (pd.Dividers.Count > 0 ? $", {pd.Dividers.Count} mur ndarës {Num.Cm(pd.Dividers[0].T)} cm nën murin ndarës të kafazit ({pd.Dividers.Count + 1} ashensorë ngjitur)" : "") +
            $". Betoni {ConcreteClass.Join(p.Info, new[] { pd.Concrete })}, çeliku {p.Info.Steel}, mbulesa {pd.Cover:0} mm.",
        };
        if (p.Elements.Any(e => pd.Ids.Contains(e.Id) && Analysis.CorePits.Supposed(e)))
            n.Insert(0, $"KUJDES: gropa nuk është në model – u supozua nga muret e kafazit (fundi {Num.Level(pd.Zf)}, pllaka {Num.Cm(pd.Tf)} cm). Konfirmo thellësinë dhe trashësinë.");
        if (pd.Ang != 0)
            n.Add($"Kafazi është me kënd {Num.F(pd.Ang * 180 / Math.PI, "0.0")}° në planin e objektit: plani këtu është kthyer paralel me muret e gropës; vendi sipas akseve.");
        // shënimet e shkurtra (si K.06): skicat dhe tabela japin format dhe gjatësitë
        string Nr(params string[] names) => string.Join(", ", pd.Bars.Where(b => names.Contains(b.Name)).Select(b => b.Nr));
        n.Add($"Poz. {Nr("U-X", "U-Y")} (U-X, U-Y): U e poshtme me krahët lart dhe e sipërme me krahët poshtë – e njëjta formë, e zhvendosur një Ø; " +
              "nga faqja e jashtme e anësores te tjetra.");
        n.Add($"Poz. {Nr("sythe", "sythe ndarëse")}: sythe të mbyllura në anësoret{(pd.Dividers.Count > 0 ? " dhe në murin ndarës" : "")}, nga fundi i bllokut " +
              $"te faqja e radierit; gjatësoret (Poz. {Nr("gjatësore X", "gjatësore Y", "gjatësore ndarëse")}) në të dy faqet, brenda sytheve.");
        if (pd.Bars.FirstOrDefault(b => b.Name == "kalorës") is { } ch)
            n.Add($"Poz. {ch.Nr}: kalorës Ø{ch.Dia:0}, 1 copë / {r2(pd)} m², të lidhur te rrjeta e poshtme.");
        n.AddRange(pd.Checks);
        n.Add($"Shufrat e pllakës (radieri) në {raftRef}: rrjeta mbyllet me këmbë te hapja e gropës.");
        n.Add("Fitilat e mureve të kafazit nisin nga fundi i gropës me këmbë mbi rrjetën e poshtme (fletët e mureve K-M).");
        n.Add("Beton i varfër C12/15 10 cm nën radier dhe nën bllokun, i pjerrët 45° rreth tij; shirit ndalues uji te fuga radier–gropë.");
        n.Add("Gjatësitë në cm, kuotat në m.");
        return n;
    }

    // ==================================================================================================================
    // plani 1:50
    // ==================================================================================================================

    /// <summary>Shumëkëndëshi i konveksë brenda dritares së planit (Sutherland–Hodgman).</summary>
    static List<P2> InWindow(List<P2> poly, double x0, double y0, double x1, double y1)
    {
        foreach (var (n, c) in new[] { (new P2(1, 0), x0), (new P2(-1, 0), -x1), (new P2(0, 1), y0), (new P2(0, -1), -y1) })
        {
            var res = new List<P2>();
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                double da = a.X * n.X + a.Y * n.Y - c, db = b.X * n.X + b.Y * n.Y - c;
                if (da >= 0) res.Add(a);
                if (da > 0 && db < 0 || da < 0 && db > 0) res.Add(a + (b - a) * (da / (da - db)));
            }
            poly = res;
        }
        return poly;
    }

    static Drawing Plan(VkProject p, PitDesign pd, Urim r, int sc)
    {
        var d = new Drawing("plani") { Tag = $"{PitDesign.Kind}:{pd.Id}@{sc}" };
        double k = 1.0 / sc;
        P2 M(double x, double y) => new(x * k, y * k);
        double xo0 = pd.X0 - pd.Tw, xo1 = pd.X1 + pd.Tw, yo0 = pd.Y0 - pd.Tw, yo1 = pd.Y1 + pd.Tw;
        // akset afër gropës (≤ 1.2 m nga blloku); kur nuk ka, më i afërti në çdo drejtim (deri 4 m) për kuotat aks–faqe
        var near = new List<(Grid G, bool V, double At)>();
        foreach (bool vert in new[] { true, false })
        {
            var cand = p.Grids.Select(g =>
            {
                var ga = pd.Local(g.A); var dv = pd.Local(g.B) - ga; bool v = Math.Abs(dv.X) < 1e-6 * Math.Max(1, dv.Len) + 1;
                bool h = Math.Abs(dv.Y) < 1e-6 * Math.Max(1, dv.Len) + 1;
                return (G: g, V: v, H: h, At: v ? ga.X : ga.Y);
            }).Where(x => vert ? x.V : x.H).Select(x =>
            {
                double lo = vert ? xo0 : yo0, hi = vert ? xo1 : yo1;
                double dist = x.At < lo ? lo - x.At : x.At > hi ? x.At - hi : 0;
                return (x.G, x.At, Dist: dist);
            }).OrderBy(x => x.Dist).ToList();
            var take = cand.Where(x => x.Dist <= 1200).ToList();
            if (take.Count == 0 && cand.Count > 0 && cand[0].Dist <= 4000) take.Add(cand[0]);
            foreach (var x in take) near.Add((x.G, vert, x.At));
        }
        double m = 900;
        double wx0 = Math.Min(xo0 - m, near.Where(n => n.V).Select(n => n.At - 600).DefaultIfEmpty(double.MaxValue).Min());
        double wx1 = Math.Max(xo1 + m, near.Where(n => n.V).Select(n => n.At + 600).DefaultIfEmpty(double.MinValue).Max());
        double wy0 = Math.Min(yo0 - m, near.Where(n => !n.V).Select(n => n.At - 600).DefaultIfEmpty(double.MaxValue).Min());
        double wy1 = Math.Max(yo1 + m, near.Where(n => !n.V).Select(n => n.At + 600).DefaultIfEmpty(double.MinValue).Max());
        var win = new List<P2> { M(wx0, wy0), M(wx1, wy0), M(wx1, wy1), M(wx0, wy1) };
        var hole = new List<P2> { M(pd.X0, pd.Y0), M(pd.X1, pd.Y0), M(pd.X1, pd.Y1), M(pd.X0, pd.Y1) };
        d.Add(new Hatch(win, Layers.PlanSlab) { Holes = new[] { (IReadOnlyList<P2>)hole } });
        d.Add(new Hatch(hole, Layers.PlanSlabOther));
        for (int i = 0; i < 4; i++) Zig(d, win[i], win[(i + 1) % 4]);
        d.Add(new PLine(hole, true, Layers.PlanEdge));
        d.Add(new PLine(new List<P2> { M(xo0, yo0), M(xo1, yo0), M(xo1, yo1), M(xo0, yo1) }, true, Layers.PlanBeamEdge));
        // muret e kafazit mbi radier (të prera): mbushja dhe konturi i bashkuar (pa vijat te qoshet)
        var wallRects = new List<IReadOnlyList<P2>>();
        // prerja nga dritarja (jo faqe muri): vija nuk vizatohet, muri vazhdon
        bool OnWindow(P2 u, P2 v) => Math.Abs(u.X - v.X) < 0.01 && (Math.Abs(u.X - wx0 * k) < 0.01 || Math.Abs(u.X - wx1 * k) < 0.01)
                                     || Math.Abs(u.Y - v.Y) < 0.01 && (Math.Abs(u.Y - wy0 * k) < 0.01 || Math.Abs(u.Y - wy1 * k) < 0.01);
        var walls = p.Of(Cat.Wall).Where(w => Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - pd.Z0) <= 150).ToList();
        // skaji i lidhur me një mur tjetër (L, T) zgjatet B/2, që qoshja të dalë e plotë
        bool Joined(Element w, P2 q) => walls.Any(o => o != w && Geo.DistToSeg(q, pd.Local(o.P1.XY), pd.Local(o.P2.XY)) <= o.B / 2 + 1);
        foreach (var w in walls)
        {
            var a0 = pd.Local(w.P1.XY); var b0 = pd.Local(w.P2.XY); var u = (b0 - a0).Unit; var nn = u.Perp * (w.B / 2);
            double len = (b0 - a0).Len;
            // copat ndërmjet dyerve (prerja 1 m mbi radier)
            var spans = new List<(double S, double E)>();
            double at = 0;
            foreach (var o in w.Openings.Where(o => o.Sill <= 1000 && o.Head >= 1000).OrderBy(o => o.Offset))
            {
                if (o.Offset > at + 1) spans.Add((at, Math.Min(o.Offset, len)));
                at = Math.Max(at, o.Offset + o.Width);
            }
            if (len > at + 1) spans.Add((at, len));
            foreach (var (s0, s1) in spans)
            {
            var a = a0 + u * s0; var b = a0 + u * s1;
            if (s0 < 1 && Joined(w, a0)) a -= u * (w.B / 2);
            if (s1 > len - 1 && Joined(w, b0)) b += u * (w.B / 2);
            var poly = new List<P2> { a - nn, b - nn, b + nn, a + nn };
            var cl = InWindow(poly, wx0, wy0, wx1, wy1);
            if (cl.Count >= 3) wallRects.Add(cl.Select(q => M(q.X, q.Y)).ToList());
            }
        }
        foreach (var rc in wallRects) d.Add(new Hatch(rc, Layers.PlanCut));
        for (int i = 0; i < wallRects.Count; i++)
        {
            var others = wallRects.Where((_, j) => j != i).ToList();
            var rc = wallRects[i];
            for (int ei = 0; ei < rc.Count; ei++)
                foreach (var (u, v) in PlanSheet.ClipOutside(rc[ei], rc[(ei + 1) % rc.Count], others, 0.02))
                    if (!OnWindow(u, v)) d.L(u, v, Layers.Concrete);
        }
        // akset me kutitë në të dy skajet
        foreach (var (g, vert, at) in near)
        {
            string nm = g.Name;
            if (vert)
            {
                d.L(M(at, wy0) - new P2(0, 6), M(at, wy1) + new P2(0, 6), Layers.PlanGrid);
                Stadium.Draw(d, M(at, wy0) - new P2(0, 6 + Stadium.Height(2.2) / 2), nm, 2.2, Layers.PlanGrid);
                Stadium.Draw(d, M(at, wy1) + new P2(0, 6 + Stadium.Height(2.2) / 2), nm, 2.2, Layers.PlanGrid);
            }
            else
            {
                d.L(M(wx0, at) - new P2(6, 0), M(wx1, at) + new P2(6, 0), Layers.PlanGrid);
                Stadium.Draw(d, M(wx0, at) - new P2(6 + Stadium.Width(nm, 2.2) / 2, 0), nm, 2.2, Layers.PlanGrid);
                Stadium.Draw(d, M(wx1, at) + new P2(6 + Stadium.Width(nm, 2.2) / 2, 0), nm, 2.2, Layers.PlanGrid);
            }
        }
        // kuotat: muret dhe drita pranë gropës, pastaj aks–faqe (jashtë dritares, që akset të mos i presin)
        double yD = wy0 * k - 3.5, xD = wx1 * k + 3.5;
        var xs = new List<double> { xo0, pd.X0, pd.X1, xo1 }; xs.AddRange(near.Where(n => n.V).Select(n => n.At));
        var ys = new List<double> { yo0, pd.Y0, pd.Y1, yo1 }; ys.AddRange(near.Where(n => !n.V).Select(n => n.At));
        foreach (var dv in pd.Dividers) (dv.AlongY ? xs : ys).AddRange(new[] { dv.Lo, dv.Hi });
        xs = xs.Distinct().OrderBy(v => v).ToList(); ys = ys.Distinct().OrderBy(v => v).ToList();
        for (int i = 1; i < xs.Count; i++) d.Add(new Dim(new P2(xs[i - 1] * k, yD), new P2(xs[i] * k, yD), 0, sc, Layers.Dim));
        for (int i = 1; i < ys.Count; i++) d.Add(new Dim(new P2(xD, ys[i] * k), new P2(xD, ys[i - 1] * k), 0, sc, Layers.Dim));
        // shenjat e prerjeve a-a (përgjatë X) dhe b-b (përgjatë Y), jashtë dritares
        // prerjet në mes të qelizës më të madhe (jo mbi murin ndarës)
        double xm = pd.CellMidX, ym = pd.CellMidY;
        Cut(d, M(wx0, ym) - new P2(4, 0), M(wx1, ym) + new P2(14, 0), new P2(0, 1), "a");
        Cut(d, M(xm, wy1) + new P2(0, 4), M(xm, wy0) - new P2(0, 14), new P2(-1, 0), "b");
        // gropa: marka dhe kuota e fundit
        var c = M(xm, ym);
        d.T(c + new P2(0, 1.2), 3.0, pd.Mark, Layers.Text, HA.Center, VA.Bottom, 0, true);
        d.T(c - new P2(0, 1.2), 2.2, $"fundi {Num.Level(pd.Zf)}", Layers.Text, HA.Center, VA.Top);
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 5), $"PLANI I GROPËS {pd.Mark}", $"SH. 1:{sc}");
        return d;
    }

    static void Cut(Drawing d, P2 a, P2 b, P2 look, string name)
    {
        // dy copa të trasha në skaje, shigjetat nga ana e pamjes dhe shkronja
        var u = (b - a).Unit;
        foreach (var (q, dir) in new[] { (a, u), (b, u * -1) })
        {
            d.Add(new Line(q, q + dir * 5, Layers.Title));
            var tip = q + look * 4;
            d.L(q, tip, Layers.Title);
            d.Add(new Hatch(new List<P2> { tip, tip - look * 1.6 + look.Perp * 0.7, tip - look * 1.6 - look.Perp * 0.7 }, Layers.Title));
            d.T(q - dir * 2.0, 3.0, name, Layers.Title, HA.Center, VA.Middle, 0, true);
        }
    }

    static void Zig(Drawing d, P2 p0, P2 p1)
    {
        var mm = (p0 + p1) / 2; var u = (p1 - p0).Unit; var n = u.Perp;
        d.Add(new PLine(new List<P2> { p0, mm - u * 0.8, mm - u * 0.3 + n * 0.9, mm + u * 0.3 - n * 0.9, mm + u * 0.8, p1 }, false, Layers.Thin));
    }

    // ==================================================================================================================
    // prerjet
    // ==================================================================================================================

    /// <summary>Gjeometria e prerjes në rrafshin (u, z): a-a përgjatë X (u = x), b-b përgjatë Y (u = y).</summary>
    sealed record Sec(PitDesign P, bool AlongX, double Margin)
    {
        public double A0 => AlongX ? P.X0 : P.Y0;
        public double A1 => AlongX ? P.X1 : P.Y1;
        public double O0 => A0 - P.Tw;
        public double O1 => A1 + P.Tw;
        public double UL => O0 - Margin;
        public double UR => O1 + Margin;
        public double ZR => P.Z0 - P.Hr;
        /// <summary>Muret ndarëse që i pret kjo prerje (a-a pret ato paralel me Y), si intervale në u.</summary>
        public List<PitDivider> Parts => P.Dividers.Where(d => d.AlongY == AlongX).OrderBy(d => d.At).ToList();
        /// <summary>Qelizat e dritës përgjatë prerjes.</summary>
        public List<(double A, double B)> Cells => AlongX ? P.CellsX : P.CellsY;
        public double CellMid { get { var c = Cells.OrderByDescending(q => q.B - q.A).First(); return (c.A + c.B) / 2; } }
        /// <summary>Konturi i betonit (radieri me hapjen, muret, fundi, blloku nën radier).</summary>
        public List<(double U, double Z)> Outline()
        {
            var o = new List<(double, double)> { (UL, P.Z0), (A0, P.Z0), (A0, P.Zf), (A1, P.Zf), (A1, P.Z0), (UR, P.Z0), (UR, ZR) };
            if (P.Below) o.AddRange(new[] { (O1, ZR), (O1, P.Zb), (O0, P.Zb), (O0, ZR) });
            o.Add((UL, ZR));
            return o;
        }
        /// <summary>Vija e gërmimit (fundi i betonit të varfër): horizontale nën radier, 45° rreth bllokut, poshtë tij.</summary>
        public double Excav(double u)
        {
            if (!P.Below) return ZR - Lean;
            double bot = P.Zb - Lean, cap = ZR - Lean;
            double dx = u < (O0 + O1) / 2 ? (O0 - Lean) - u : u - (O1 + Lean);
            return Math.Min(cap, bot + Math.Max(0, dx));
        }
    }

    /// <summary>Pamja e panelit: prerja a-a me armimin, 1:25.</summary>
    public static Drawing RebarView(PitDesign pd, Urim r) => Rebar(pd, true, 25, "fletët e radierit");
    /// <summary>Skeda "Armimi": të dy prerjet e armimit.</summary>
    public static List<(string Title, Drawing D)> BenchViews(PitDesign pd, int sc) => new() { ("", Rebar(pd, true, sc, "fletët e radierit")), ("", Rebar(pd, false, sc, "fletët e radierit")) };

    /// <summary>Betoni, betoni i varfër, dheu, kuotat. <paramref name="fill"/> = prerja e betonit (me emrat e niveleve).</summary>
    static (Drawing D, Func<double, double, P2> M) Base(PitDesign pd, bool alongX, int sc, bool fill)
    {
        var s = new Sec(pd, alongX, 500);
        double k = 1.0 / sc;
        var d = new Drawing((fill ? "prerja " : "armimi ") + (alongX ? "a-a" : "b-b")) { Tag = $"{PitDesign.Kind}:{pd.Id}@{sc}" };
        P2 M(double u, double z) => new((u - s.UL) * k, (z - pd.Z0) * k);
        // betoni i varfër: nga vija e gërmimit deri te betoni
        var lean = new List<P2>();
        var under = new List<(double U, double Z)> { (s.UL, s.ZR) };
        if (pd.Below) under.AddRange(new[] { (s.O0, s.ZR), (s.O0, pd.Zb), (s.O1, pd.Zb), (s.O1, s.ZR) });
        under.Add((s.UR, s.ZR));
        lean.AddRange(under.Select(q => M(q.U, q.Z)));
        var ex = ExcavPts(s);
        lean.AddRange(ex.AsEnumerable().Reverse().Select(q => M(q.U, q.Z)));
        d.Add(new Hatch(Geo.Clean(lean), Layers.LeanFill));
        // dheu: viza të shkurtra 45° nën vijën e gërmimit
        var exP = ex.Select(q => M(q.U, q.Z)).ToList();
        d.Add(new PLine(exP, false, Layers.Soil));
        for (int i = 1; i < exP.Count; i++)
        {
            var a = exP[i - 1]; var b = exP[i]; double len = (b - a).Len;
            for (double t = 1.2; t < len; t += 2.4) { var q = a + (b - a).Unit * t; d.L(q, q + new P2(-1.1, -1.1), Layers.Soil); }
        }
        // betoni
        var o = s.Outline().Select(q => M(q.U, q.Z)).ToList();
        d.Add(new Hatch(o, Layers.ConcreteFill));
        for (int i = 0; i < o.Count; i++)
        {
            var a = o[i]; var b = o[(i + 1) % o.Count];
            bool cutEdge = Math.Abs(a.X - b.X) < 1e-6 && (Math.Abs(a.X) < 1e-6 || Math.Abs(a.X - (s.UR - s.UL) * k) < 1e-6);
            if (cutEdge) { Zig(d, a, b); continue; }
            // fundi i gropës ndërpritet nën muret ndarëse
            double yf = (pd.Zf - pd.Z0) * k;
            if (Math.Abs(a.Y - yf) < 1e-6 && Math.Abs(b.Y - yf) < 1e-6 && s.Parts.Count > 0)
            {
                double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X);
                foreach (var dv in s.Parts)
                {
                    double l = M(dv.Lo, 0).X, h = M(dv.Hi, 0).X;
                    if (l > x0) d.L(new P2(x0, yf), new P2(l, yf), Layers.Concrete);
                    x0 = Math.Max(x0, h);
                }
                if (x1 > x0) d.L(new P2(x0, yf), new P2(x1, yf), Layers.Concrete);
                continue;
            }
            d.L(a, b, Layers.Concrete);
        }
        // muret ndarëse: nga fundi i gropës te faqja e radierit (vazhdojnë lart me murin ndarës të kafazit)
        foreach (var dv in s.Parts)
        {
            var pr = new List<P2> { M(dv.Lo, pd.Zf), M(dv.Hi, pd.Zf), M(dv.Hi, pd.Z0), M(dv.Lo, pd.Z0) };
            d.Add(new Hatch(pr, Layers.ConcreteFill));
            d.L(pr[1], pr[2], Layers.Concrete); d.L(pr[2], pr[3], Layers.Concrete); d.L(pr[3], pr[0], Layers.Concrete);
            // vija e fundit të gropës nuk vazhdon nën murin ndarës
        }
        // kuotat e niveleve majtas
        double xl = -4;
        d.LevelMark(new P2(xl, 0), Num.Level(pd.Z0), "radieri");
        var lc = s.Cells.OrderByDescending(q => q.B - q.A).First();
        d.LevelMark(M(lc.A + (lc.B - lc.A) * (fill ? 0.5 : 0.8), pd.Zf), Num.Level(pd.Zf), fill ? "fundi i gropës" : "", false);
        if (pd.Below) d.LevelMark(new P2(xl, (pd.Zb - pd.Z0) * k), Num.Level(pd.Zb), "");
        // kuotat djathtas: radieri, thellësia, fundi; poshtë: muret dhe drita
        double xr = (s.UR - s.UL) * k + 4;
        var zs = new List<double> { pd.Z0, pd.Zf, pd.Zb };
        for (int i = 1; i < zs.Count; i++) d.Add(new Dim(new P2(xr, (zs[i] - pd.Z0) * k), new P2(xr, (zs[i - 1] - pd.Z0) * k), 0, sc, Layers.Dim));
        d.Add(new Dim(new P2(xr + 6, (s.ZR - pd.Z0) * k), new P2(xr + 6, 0), 0, sc, Layers.Dim));
        double yb = (ex.Min(q => q.Z) - pd.Z0) * k - 4;
        var us = new List<double> { s.O0, s.A0, s.A1, s.O1 };
        foreach (var dv in s.Parts) us.AddRange(new[] { dv.Lo, dv.Hi });
        us = us.OrderBy(v => v).ToList();
        for (int i = 1; i < us.Count; i++) d.Add(new Dim(new P2((us[i - 1] - s.UL) * k, yb), new P2((us[i] - s.UL) * k, yb), 0, sc, Layers.Dim));
        return (d, M);
    }

    static List<(double U, double Z)> ExcavPts(Sec s)
    {
        var pts = new List<(double, double)>();
        var p = s.P;
        if (!p.Below) return new() { (s.UL, s.Excav(s.UL)), (s.UR, s.Excav(s.UR)) };
        double h = s.ZR - p.Zb;
        double l1 = s.O0 - Lean - h, r1 = s.O1 + Lean + h;
        pts.Add((s.UL, s.Excav(s.UL)));
        if (l1 > s.UL) pts.Add((l1, s.Excav(l1)));
        pts.Add((s.O0 - Lean, p.Zb - Lean));
        pts.Add((s.O1 + Lean, p.Zb - Lean));
        if (r1 < s.UR) pts.Add((r1, s.Excav(r1)));
        pts.Add((s.UR, s.Excav(s.UR)));
        return pts;
    }

    static Drawing Concrete(PitDesign pd, bool alongX, int sc)
    {
        var (d, _) = Base(pd, alongX, sc, true);
        var e = d.Extents;
        string nm = alongX ? "a" : "b";
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PRERJA {nm}-{nm}", $"SH. 1:{sc}", 3.0);
        return d;
    }

    static Drawing Rebar(PitDesign pd, bool alongX, int sc, string raftRef)
    {
        var (d, M) = Base(pd, alongX, sc, false); d.Parts = BarFields.Mark(PitDesign.Kind, pd.Bars);
        var s = new Sec(pd, alongX, 500);
        double k = 1.0 / sc, c = pd.Cover, dl = pd.DL, du = pd.DU, dh = pd.DH;
        var inPl = pd.Bars.First(b => b.Name == (alongX ? "U-X" : "U-Y"));
        var cross = pd.Bars.First(b => b.Name == (alongX ? "U-Y" : "U-X"));
        var loop = pd.Bars.First(b => b.Name == "sythe");
        var lng = pd.Bars.First(b => b.Name == (alongX ? "gjatësore Y" : "gjatësore X"));
        double sh = alongX ? 0 : du;                              // U-Y: shtresa e dytë
        double zB = pd.ZUBot + sh, zT = pd.ZUTop - sh, zBc = pd.ZUBot + (alongX ? du : 0), zTc = pd.ZUTop - (alongX ? du : 0);
        double ua = s.O0 + c + dl + du / 2, ub = s.O1 - c - dl - du / 2;
        double rDot(double dia) => Math.Max(0.35, dia / 2 * k);

        // ---- shufrat e pllakës (radieri): të holla, sipër me këmbë poshtë te hapja, poshtë me këmbë lart brenda murit
        double rd = pd.RaftDia, zrt = pd.Z0 - c - rd / 2 - (alongX ? 0 : rd), zrb = s.ZR + c + rd / 2 + (alongX ? 0 : rd);
        double leg = Math.Max(15 * rd, 300);
        foreach (int side in new[] { -1, 1 })
        {
            double uEdge = side < 0 ? s.A0 - c - dl - rd / 2 : s.A1 + c + dl + rd / 2, uFar = side < 0 ? s.UL : s.UR;
            double uIn = side < 0 ? s.A0 - c - dl - dh - rd / 2 : s.A1 + c + dl + dh + rd / 2;
            d.Add(new PLine(new List<P2> { M(uFar, zrt), M(uEdge, zrt), M(uEdge, zrt - leg) }, false, Layers.BarThin));
            if (pd.Below) d.Add(new PLine(new List<P2> { M(uFar, zrb), M(uIn, zrb), M(uIn, zrb + leg) }, false, Layers.BarThin));
            else d.L(M(uFar, zrb), M(side < 0 ? s.A0 : s.A1, zrb), Layers.BarThin);
        }
        // ---- sythet e mureve tërthore (në rrafsh)
        foreach (int side in new[] { -1, 1 })
        {
            double u0 = side < 0 ? s.O0 + c + dl / 2 : s.A1 + c + dl / 2, u1 = side < 0 ? s.A0 - c - dl / 2 : s.O1 - c - dl / 2;
            double z0 = pd.Zb + c + dl / 2, z1 = pd.Z0 - c - dl / 2;
            d.Of(loop.Part, () => d.Add(new PLine(new List<P2> { M(u0, z0), M(u1, z0), M(u1, z1), M(u0, z1) }, true, Layers.Bar)));
            // etiketa jashtë sipër
            var top = M((u0 + u1) / 2, z1);
            // drejt qendrës së gropës sipër, që të mos bjerë mbi etiketën e shufrave të pllakës
            var tag = top + new P2(-side * 5, 8);
            d.L(top, tag, Layers.Thin);
            Tag(d, tag, loop.Nr, $"{loop.Count}Ø{loop.Dia:0}/{Num.Cm5(loop.Spacing)}", side < 0);
        }
        // ---- U përgjatë prerjes: e poshtme (krahët lart) dhe e sipërme (krahët poshtë, e zhvendosur një Ø)
        d.Part = inPl.Part;
        d.Add(new PLine(new List<P2> { M(ua, zT), M(ua, zB), M(ub, zB), M(ub, zT) }, false, Layers.Bar));
        d.Add(new PLine(new List<P2> { M(ua + du, zB), M(ua + du, zT), M(ub - du, zT), M(ub - du, zB) }, false, Layers.Bar));
        var cl = s.Cells.OrderByDescending(q => q.B - q.A).First();
        var lbl = M((cl.A + cl.B) / 2, pd.Zf) + new P2(0, (pd.Z0 - pd.Zf) * k * 0.30);
        var tt = d.T(lbl, TH, $"{inPl.Count}Ø{inPl.Dia:0}/{Num.Cm5(inPl.Spacing)} L={Num.Cm(inPl.Length)}", Layers.Bar, HA.Center, VA.Bottom);
        d.Bubble(lbl + new P2(-tt.Width / 2 - 2.6, 1.0), inPl.Nr, 1.8);
        d.Part = null;
        var p1 = M(cl.A + (cl.B - cl.A) * 0.30, zT); var p2 = M(cl.A + (cl.B - cl.A) * 0.70, zB);
        d.L(lbl - new P2(tt.Width * 0.25, 0.3), p1, Layers.Thin);
        d.L(lbl + new P2(tt.Width * 0.25, -0.3), p2, Layers.Thin);
        d.Add(new Circle(p1, 0.35, Layers.Thin, true)); d.Add(new Circle(p2, 0.35, Layers.Thin, true));
        // ---- U tërthore (pikat): shtresa e dytë poshtë dhe sipër, etiketa nga poshtë
        int nC = Math.Max(2, (int)Math.Floor((ub - ua) / cross.Spacing + 1e-9) + 1);
        P2 firstB = default, firstT = default;
        for (int i = 0; i < nC; i++)
        {
            double u = ua + (ub - ua) * i / (nC - 1);
            var pb = M(u, zBc); var pt = M(u, zTc);
            d.Of(cross.Part, () => { d.Add(new Circle(pb, rDot(du), Layers.Bar, true)); d.Add(new Circle(pt, rDot(du), Layers.Bar, true)); });
            if (i == nC / 2) { firstB = pb; firstT = pt; }
        }
        double yLow = (s.Excav((s.O0 + s.O1) / 2) - pd.Z0) * k - 12;
        var lt = new P2(firstB.X + 6, yLow);
        d.L(firstB, lt + new P2(0, 1.2), Layers.Thin);
        d.L(firstT + new P2(0.4, 0), new P2(firstT.X + 0.4, firstB.Y - 0.6), Layers.Thin);
        d.Bubble(lt + new P2(2.2, 0), cross.Nr, 1.8);
        d.Of(cross.Part, () => d.T(lt + new P2(4.6, 0), TH, $"{cross.Count}Ø{cross.Dia:0}/{Num.Cm5(cross.Spacing)}", Layers.Bar, HA.Left, VA.Middle));
        // ---- të shpalosura në shkallë poshtë prerjes (si K.06): U e kësaj prerjeje dhe gjatësoret që këtu dalin pika
        {
            double legK = inPl.Sketch[0].X * k, hzK = inPl.Sketch[2].Y * k, xc = M((ua + ub) / 2, 0).X;
            double yTop = yLow - 6, yBot = yTop - legK;
            d.Part = inPl.Part;
            d.Add(new PLine(new List<P2> { new(xc - hzK / 2, yTop), new(xc - hzK / 2, yBot), new(xc + hzK / 2, yBot), new(xc + hzK / 2, yTop) }, false, Layers.Bar));
            d.T(new P2(xc - hzK / 2 - 0.8, (yTop + yBot) / 2), 1.8, Num.Cm(inPl.Sketch[0].X), Layers.Text, HA.Right, VA.Middle);
            d.T(new P2(xc + hzK / 2 + 0.8, (yTop + yBot) / 2), 1.8, Num.Cm(inPl.Sketch[3].X), Layers.Text, HA.Left, VA.Middle);
            d.T(new P2(xc, yBot - 0.8), 1.8, Num.Cm(inPl.Sketch[2].Y), Layers.Text, HA.Center, VA.Top);
            // këmbët e shkurtra (pllaka e hollë): të dy rreshtat ngjiten aq sa shënimi të mos bjerë mbi shufrën
            double yText = Math.Max(yTop - 1.2, yBot + 0.8 + 1.7 + 1.2 + TH);
            var ut = d.T(new P2(xc + 1.4, yText), TH, $"{inPl.Count}Ø{inPl.Dia:0}/{Num.Cm5(inPl.Spacing)}  L={Num.Cm(inPl.Length)}", Layers.Bar, HA.Center, VA.Top);
            d.Bubble(new P2(xc + 1.4 - ut.Width / 2 - 2.4, yText - TH / 2), inPl.Nr, 1.8);
            d.T(new P2(xc, yText - TH - 1.2), 1.7, "sipër e poshtë: e njëjta formë, e sipërmja e përmbysur", Layers.Text, HA.Center, VA.Top);
            // gjatësoret (pikat e kësaj prerjeje)
            double lk = lng.Length * k, yL = yBot - 9; d.Part = lng.Part;
            d.L(new P2(xc - lk / 2, yL), new P2(xc + lk / 2, yL), Layers.Bar);
            var lt2 = d.T(new P2(xc + 1.4, yL + 1.0), TH, $"{lng.Count}Ø{lng.Dia:0}/{Num.Cm5(lng.Spacing)}  L={Num.Cm(lng.Length)}", Layers.Bar, HA.Center, VA.Bottom);
            d.Bubble(new P2(xc + 1.4 - lt2.Width / 2 - 2.4, yL + 1.0 + TH / 2), lng.Nr, 1.8);
            d.T(new P2(xc, yL - 0.8), 1.8, Num.Cm(lng.Length), Layers.Text, HA.Center, VA.Top); d.Part = null;
        }
        // ---- gjatësoret (pikat) me krehër: faqja e jashtme jashtë bllokut, e brendshmja brenda gropës
        foreach (int side in new[] { -1, 1 })
        {
            double uo = side < 0 ? s.O0 + c + dl + du + dh / 2 : s.O1 - c - dl - du - dh / 2;
            double ui = side < 0 ? s.A0 - c - dl - dh / 2 : s.A1 + c + dl + dh / 2;
            d.Of(lng.Part, () => { foreach (var z in pd.ZOut) d.Add(new Circle(M(uo, z), rDot(dh), Layers.Bar, true)); foreach (var z in pd.ZIn) d.Add(new Circle(M(ui, z), rDot(dh), Layers.Bar, true)); });
            Comb(d, pd.ZOut.Select(z => M(uo, z)).ToList(), M(side < 0 ? s.O0 - 350 : s.O1 + 350, 0).X, lng.Nr, $"{pd.ZOut.Count}Ø{dh:0}");
            Comb(d, pd.ZIn.Select(z => M(ui, z)).ToList(), M(side < 0 ? s.A0 + 230 : s.A1 - 230, 0).X, lng.Nr, $"{pd.ZIn.Count}Ø{dh:0}");
        }
        // ---- muret ndarëse: sythe në rrafsh (etiketa sipër) dhe gjatësoret në të dy faqet me krehër brenda qelizave
        var dLoop = pd.Bars.FirstOrDefault(b => b.Name == "sythe ndarëse");
        var dLng = pd.Bars.FirstOrDefault(b => b.Name == "gjatësore ndarëse");
        foreach (var dv in s.Parts)
        {
            if (dLoop is not null)
            {
                double u0 = dv.Lo + c + dl / 2, u1 = dv.Hi - c - dl / 2, z0 = pd.Zb + c + dl / 2, z1 = pd.Z0 - c - dl / 2;
                d.Of(dLoop.Part, () => d.Add(new PLine(new List<P2> { M(u0, z0), M(u1, z0), M(u1, z1), M(u0, z1) }, true, Layers.Bar)));
                var top = M(dv.At, z1);
                string ds = $"{dLoop.Count}Ø{dLoop.Dia:0}/{Num.Cm5(dLoop.Spacing)}"; var words = d.Items.OfType<Text>().Select(t => { var b = Box.Empty; t.Extend(ref b); return b; }).ToList();
                // qeliza e ngushtë: etiketa e murit anësor vjen përballë, prandaj kjo ngrihet një rresht më lart
                var tag = new[] { 8.0, 12, 16 }.Select(y => top + new P2(4, y)).FirstOrDefault(q => !words.Any(w => w.Overlaps(new Box(q.X + 0.2, q.Y - 2, q.X + 4.6 + TextMetrics.Width(ds, TH), q.Y + 2), 0.2)), top + new P2(4, 8));
                d.L(top, tag, Layers.Thin);
                Tag(d, tag, dLoop.Nr, ds, true);
            }
            if (dLng is not null)
                foreach (int side in new[] { -1, 1 })
                {
                    double ui = side < 0 ? dv.Lo + c + dl + dh / 2 : dv.Hi - c - dl - dh / 2;
                    d.Of(dLng.Part, () => { foreach (var z in pd.ZIn) d.Add(new Circle(M(ui, z), rDot(dh), Layers.Bar, true)); });
                    Comb(d, pd.ZIn.Select(z => M(ui, z)).ToList(), M(side < 0 ? dv.Lo - 230 : dv.Hi + 230, 0).X, dLng.Nr, $"{pd.ZIn.Count}Ø{dh:0}");
                }
        }
        // ---- shufrat e pllakës: etiketa
        var rp = M(s.UL + 200, zrt);
        var rt = new P2(rp.X + 1.5, 5.0);
        d.L(rp, rt, Layers.Thin);
        d.T(rt + new P2(0.6, 0.3), 1.8, "shufrat e pllakës", Layers.Text, HA.Left, VA.Bottom);
        d.T(rt + new P2(0.6, -0.3), 1.8, $"({raftRef})", Layers.Text, HA.Left, VA.Top);

        var e = d.Extents;
        string nm = alongX ? "a" : "b";
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PRERJA {nm}-{nm} – ARMIMI", $"SH. 1:{sc}");
        return d;
    }

    static void Tag(Drawing d, P2 at, int nr, string s, bool right)
    {
        d.Bubble(at + new P2(right ? 2.2 : -2.2, 0), nr, 1.8);
        d.Of(d.PartOf(nr), () => d.T(at + new P2(right ? 4.6 : -4.6, 0), TH, s, Layers.Bar, right ? HA.Left : HA.Right, VA.Middle));
    }

    /// <summary>Krehri: vija vertikale te x, viza te çdo shufër dhe teksti vertikal "nØd" me numrin e pozicionit.</summary>
    static void Comb(Drawing d, List<P2> dots, double x, int nr, string s)
    {
        if (dots.Count == 0) return;
        double y0 = dots.Min(q => q.Y), y1 = dots.Max(q => q.Y);
        d.L(new P2(x, y0), new P2(x, y1), Layers.Thin);
        foreach (var q in dots) d.L(new P2(x, q.Y), q, Layers.Thin);
        double sg = x < dots[0].X ? -1 : 1;
        var tx = new P2(x + sg * 1.2, (y0 + y1) / 2 + 1.6);
        Text t = null!; d.Of(d.PartOf(nr), () => t = d.T(tx, 1.9, s, Layers.Bar, HA.Center, sg < 0 ? VA.Bottom : VA.Top, Math.PI / 2));
        d.Bubble(new P2(x + sg * 2.4, tx.Y - t.Width / 2 - 2.4), nr, 1.6);
    }

    // ==================================================================================================================
    // skicat (pa shkallë)
    // ==================================================================================================================

    static Drawing Sketches(PitDesign pd, int[] idx, string title)
    {
        var d = new Drawing("skicat");
        d.T(new P2(0, 4), 2.8, title, Layers.Title, HA.Left, VA.Bottom, 0, true);
        double y = -4, x0 = 0, yLoop = 0, hLoop = 0;
        foreach (int i in idx.Where(i => i < pd.Bars.Count))
        {
            var b = pd.Bars[i];
            // sythet e murit ndarës krah sytheve të anësoreve (në të njëjtin rresht), që kolona të mos zgjatet
            bool beside = b.Name == "sythe ndarëse" && hLoop > 0;
            double yy = beside ? yLoop : y, xx = beside ? x0 + 48 : 0;
            d.Bubble(new P2(xx + 2, yy), b.Nr, 1.8);
            string what = b.Name switch { "sythe" => "sythe të mbyllura", "sythe ndarëse" => "sythe të murit ndarës", "gjatësore ndarëse" => "gjatësore të murit ndarës", _ => b.Name };
            d.T(new P2(xx + 5, yy), TH, what, Layers.Text, HA.Left, VA.Middle, 0, true);
            d.T(new P2(xx + 5, yy - 3.4), TH, $"{b.Count}Ø{b.Dia:0}" + (b.Spacing > 0 ? $"/{Num.Cm5(b.Spacing)}" : "") + $"  L={Num.Cm(b.Length)}",
                Layers.Bar, HA.Left, VA.Middle);
            double h = Shape(d, b, new P2(xx + 6, yy - 8.5));
            if (beside) { y = Math.Min(y, yLoop - 8.5 - Math.Max(h, hLoop) - 6); continue; }
            if (b.Name == "sythe") { yLoop = y; hLoop = h; }
            y -= 8.5 + h + 6;
        }
        return d;
    }

    /// <summary>Forma e shufrës me gjatësitë e brinjëve (cm); kthen lartësinë e zënë.</summary>
    static double Shape(Drawing d, PitBar b, P2 o)
    {
        double W = 44;
        switch (b.Name)
        {
            case "U-X" or "U-Y":
            {
                double leg = b.Sketch[0].X, hz = b.Sketch[2].Y, h = 10;
                var pts = new List<P2> { o + new P2(0, 0), o + new P2(0, -h), o + new P2(W, -h), o + new P2(W, 0) };
                d.Add(new PLine(pts, false, Layers.Bar));
                d.T(o + new P2(W / 2, -h - 0.8), 1.8, Num.Cm(hz), Layers.Text, HA.Center, VA.Top);
                d.T(o + new P2(-0.8, -h / 2), 1.8, Num.Cm(leg), Layers.Text, HA.Right, VA.Middle);
                d.T(o + new P2(W + 0.8, -h / 2), 1.8, Num.Cm(leg), Layers.Text, HA.Left, VA.Middle);
                // e sipërmja: e njëjta formë e përmbysur
                var q = o + new P2(W + 9, -h);
                d.Add(new PLine(new List<P2> { q, q + new P2(0, h), q + new P2(W * 0.4, h), q + new P2(W * 0.4, 0) }, false, Layers.Bar));
                d.T(q + new P2(W * 0.2, h + 0.8), 1.6, "sipër (e përmbysur)", Layers.Text, HA.Center, VA.Bottom);
                return h + 3;
            }
            case "sythe" or "sythe ndarëse":
            {
                double w = b.Sketch[1].X, hh = b.Sketch[2].Y;
                // në shkallën e prerjeve (1:25), jo më e lartë se 70 mm
                double ks = Math.Min(1.0 / 25, 70 / Math.Max(hh, 1));
                double sw = Math.Max(3, w * ks), sh = hh * ks;
                var pts = new List<P2> { o + new P2(0, -sh), o + new P2(sw, -sh), o + new P2(sw, 0), o + new P2(0, 0) };
                d.Add(new PLine(pts, true, Layers.Bar));
                d.L(o, o + new P2(1.6, -1.6), Layers.Bar);
                d.L(o + new P2(0.6, 0), o + new P2(2.2, -1.6), Layers.Bar);
                d.T(o + new P2(sw / 2, 0.8), 1.8, Num.Cm(w + b.Dia), Layers.Text, HA.Center, VA.Bottom);
                d.T(o + new P2(sw + 0.8, -sh / 2), 1.8, Num.Cm(hh + b.Dia), Layers.Text, HA.Left, VA.Middle);
                d.T(o + new P2(sw + 7, -sh / 2 + 1.2), 1.6, "e mbyllur,", Layers.Text, HA.Left, VA.Middle);
                d.T(o + new P2(sw + 7, -sh / 2 - 1.2), 1.6, "grepa 135°", Layers.Text, HA.Left, VA.Middle);
                return sh + 2;
            }
            case "kalorës":
            {
                // kapela: këmbët mbi rrjetën e poshtme, sipër mban rrjetën e sipërme
                double f = b.Sketch[1].Y, rise = b.Sketch[2].X, top = b.Sketch[3].Y - f, k = 22 / (2 * f + top);
                double fw = f * k, tw = top * k, rh = Math.Max(5, rise * k);
                var q = o + new P2(0, -rh - 1);
                var pts = new List<P2> { q, q + new P2(fw, 0), q + new P2(fw, rh), q + new P2(fw + tw, rh), q + new P2(fw + tw, 0), q + new P2(2 * fw + tw, 0) };
                d.Add(new PLine(pts, false, Layers.Bar));
                d.T(q + new P2(fw / 2, -0.8), 1.8, Num.Cm(f), Layers.Text, HA.Center, VA.Top);
                d.T(q + new P2(fw + tw / 2, rh + 0.8), 1.8, Num.Cm(top), Layers.Text, HA.Center, VA.Bottom);
                d.T(q + new P2(fw - 0.8, rh / 2), 1.8, Num.Cm(rise), Layers.Text, HA.Right, VA.Middle);
                d.T(q + new P2(2 * fw + tw + 4, rh / 2), 1.6, b.Note, Layers.Text, HA.Left, VA.Middle);
                return rh + 5;
            }
            default:
            {
                d.L(o + new P2(0, -2), o + new P2(W, -2), Layers.Bar);
                d.T(o + new P2(W / 2, -1.2), 1.8, Num.Cm(b.Length), Layers.Text, HA.Center, VA.Bottom);
                return 4;
            }
        }
    }
}
