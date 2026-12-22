using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fleta K-B e trarëve, si Objekti D (K.30–K.35) me shabllonin VAEKU: pamja e linjës në shkallë 1:50
/// me akset sipër e poshtë, kolonat e prera, stafat si viza dhe zinxhiri i zonave "StØ8/10 – StØ8/20"; copat e
/// sipërme dhe të poshtme të nxjerra jashtë trarit shkallë-shkallë (çdo copë mbulon dy akse, copa tjetër një rresht
/// më poshtë, deri sa mbulohet i gjithë trau) me mbivendosjet e kuotuara; prerjet 1:20 në kuti; tabela e hekurit,
/// përmbledhja dhe vendndodhja në fund. Fletë horizontale (Urimi): çdo tra në fletën e vet; trarët e shkurtër (fleta e
/// vet ≤ A2 horizontal) bashkë kur nxënë pa e zmadhuar fletën; trau shumë i gjatë (nuk nxë as në formatin më të madh)
/// vazhdon në fletën tjetër, i ndarë te një aks.
/// </summary>
public static class BeamSheet
{
    public const int SecScale = 20;
    const double Gap = 8, RowP = 7.5, TH = 2.0, Leg = 3.0;
    static readonly double StubUp = 400, StubDown = 500;

    sealed record Piece(int Nr, int N, double Dia, double A, double B, List<(double S, double Z)> Curve, string Part, double Len);
    sealed record CutAt(double S, BeamSpan Span, int No);

    /// <summary>Pjesa e linjës në një fletë: e gjithë (1/1), ose ndarë te akset kur trau nuk nxë as në formatin më të madh.</summary>
    sealed record Seg(double S0, double S1, int No, int Of)
    {
        public static Seg Whole(BeamLine ln) => new(ln.S0, ln.S1, 1, 1);
        public bool First => No == 1;
        public bool Last => No == Of;
        /// <summary>Kufijtë e prerjes së vizatimit (pjesa e parë/e fundit pa kufi në skajin e jashtëm).</summary>
        public double Lo => First ? double.NegativeInfinity : S0;
        public double Hi => Last ? double.PositiveInfinity : S1;
        public bool Has(double s) => s >= S0 - 0.5 && s <= S1 + 0.5;
        public bool HasSpan(BeamSpan sp) => sp.Mid > S0 && sp.Mid < S1;
        /// <summary>Copa ose stafa i përket pjesës ku bie mesi i saj.</summary>
        public bool Owns(double s) => (First || s >= S0) && (Last || s < S1);
    }

    // ================================================================== fletët

    /// <summary>
    /// Fletët e të gjitha grupeve të trarëve (Urimi): çdo tra në fletën e vet, në formatin më të vogël horizontal ku nxë
    /// pamja 1:50; trarët e shkurtër (fleta e vet ≤ A2 horizontal) bashkohen në një fletë kur nxënë pa e zmadhuar atë;
    /// trau që nuk nxë as në formatin më të madh (<see cref="Urim.BeamSheetMax"/>) vazhdon në fletët pasuese.
    /// </summary>
    public static List<Sheet> All(VkProject p, Urim r, Func<string> nextCode, List<string> log)
    {
        r = r.For(p.Info);
        var lines = Beams.Lines(p);
        var groups = Beams.Group(lines).Where(g => g.Rep.Rebar.Any(x => !BeamPart.IsStirrup(x.Part))).ToList();
        var notes = Notes(p, r);
        var fmts = Formats.HOR.Where(f => f.W <= MaxFormat(r).W + 1).ToArray();
        var sheets = new List<Sheet>();
        void Add(Sheet sh, bool split = false)
        {
            sh.Code = nextCode();
            sh.Notes.AddRange(notes);
            if (split) sh.Notes.Add("Trau vazhdon në fletën tjetër; copat që kalojnë ndarjen numërohen në tabelën e pjesës ku bie mesi i tyre.");
            sheets.Add(sh);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        var alone = groups.Select(g => Make(p, lines, new() { (g, Seg.Whole(g.Rep)) }, r, fmts)).ToList();
        int i = 0;
        while (i < groups.Count)
        {
            var sh = alone[i];
            if (sh.Warnings.Count > 0)
            {
                // shumë i gjatë: pjesë te akset, secila në fletën e vet
                foreach (var seg in Parts(p, lines, groups[i], r, fmts)) Add(Make(p, lines, new() { (groups[i], seg) }, r, fmts), true);
                i++;
                continue;
            }
            var take = new List<(BeamGroup G, Seg S)> { (groups[i], Seg.Whole(groups[i].Rep)) };
            while (Short(sh) && i + take.Count < groups.Count && Short(alone[i + take.Count]) && alone[i + take.Count].Warnings.Count == 0)
            {
                var gn = groups[i + take.Count];
                var more = take.Append((gn, Seg.Whole(gn.Rep))).ToList();
                var sh2 = Make(p, lines, more, r, new[] { sh.Format });
                if (sh2.Warnings.Count > 0) break;
                take = more; sh = sh2;
            }
            Add(sh);
            i += take.Count;
        }
        return sheets;
    }

    /// <summary>Trau i shkurtër: fleta e tij nuk është më e madhe se A2 horizontal.</summary>
    static bool Short(Sheet sh) => sh.Format.W * sh.Format.H <= Formats.A2H.W * Formats.A2H.H + 1;

    /// <summary>Formati më i madh i fletëve të trarëve nga rregullat ("A1", "A2H", "A2 horizontal" …).</summary>
    static SheetFormat MaxFormat(Urim r)
    {
        string n = (r.BeamSheetMax ?? "A0").Trim().ToUpperInvariant().Replace(" HORIZONTAL", "H");
        if (n == "A2") n = "A2H";
        return Formats.HOR.FirstOrDefault(f => f.Name.ToUpperInvariant().Replace(" HORIZONTAL", "H") == n) ?? Formats.A0;
    }

    /// <summary>
    /// Trau që nuk nxë as në formatin më të madh: ndahet te akset (kolonat/muret) në pjesë sa më të barabarta që nxënë
    /// secila në 1:50; kur ndarja e barabartë nuk nxë, merret pjesa sa më e gjatë nga e majta.
    /// </summary>
    static List<Seg> Parts(VkProject p, List<BeamLine> all, BeamGroup g, Urim r, SheetFormat[] fmts)
    {
        var ln = g.Rep;
        var big = new[] { fmts[^1] };
        var cand = ln.Supports.Where(x => x.Kind != SupportKind.None && x.S > ln.S0 + 100 && x.S < ln.S1 - 100).Select(x => x.S).ToList();
        bool Fits(double a, double b)
        {
            int no = a <= ln.S0 + 1 ? 1 : 2;
            return Make(p, all, new() { (g, new Seg(a, b, no, b >= ln.S1 - 1 ? no : no + 1)) }, r, big).Warnings.Count == 0;
        }
        // nga e majta: pjesa sa më e gjatë që nxë
        var greedy = new List<double>();
        double lo = ln.S0;
        while (!Fits(lo, ln.S1))
        {
            var next = cand.Where(x => x > lo + 1).ToList();
            if (next.Count == 0) break;
            double pick = next[0];
            foreach (var x in next.Skip(1)) { if (Fits(lo, x)) pick = x; else break; }
            greedy.Add(pick);
            lo = pick;
        }
        // e njëjta numër pjesësh, sa më të barabarta
        int n = greedy.Count + 1;
        var even = new List<double>();
        for (int k = 1; k < n; k++)
        {
            double t = ln.S0 + (ln.S1 - ln.S0) * k / n;
            var c = cand.Where(x => x > (even.Count > 0 ? even[^1] : ln.S0) + 1).OrderBy(x => Math.Abs(x - t)).FirstOrDefault();
            if (c > 0 || cand.Contains(c)) even.Add(c);
        }
        var cuts = even.Count == greedy.Count && even.Prepend(ln.S0).Zip(even.Append(ln.S1)).All(q => Fits(q.First, q.Second)) ? even : greedy;
        var bounds = cuts.Prepend(ln.S0).Append(ln.S1).ToList();
        return Enumerable.Range(0, bounds.Count - 1).Select(k => new Seg(bounds[k], bounds[k + 1], k + 1, bounds.Count - 1)).ToList();
    }

    /// <summary>Fleta për një ose disa trarë (ose pjesë): formati më i vogël horizontal nga <paramref name="fmts"/> ku nxë pamja 1:50.</summary>
    static Sheet Make(VkProject p, List<BeamLine> all, List<(BeamGroup G, Seg S)> items, Urim r, SheetFormat[] fmts)
    {
        const int es = 50;
        Sheet? best = null;
        var elevs = items.Select(t => Elevation(p, t.G, t.S, es, r)).ToList();
        var secs = items.Select(t => Sections(p, t.G, t.S, r)).ToList();
        foreach (var f in fmts)
        {
            var side = new List<Drawing>();
            foreach (var t in items) side.AddRange(Tables(t.G, t.S, f));
            double sideW = side.Max(b => b.Extents.W);
            double avail = f.Area.W - sideW - Gap;
            var main = new List<Drawing>();
            for (int k = 0; k < items.Count; k++) { main.Add(elevs[k]); main.AddRange(SecRows(secs[k], elevs[k].Extents.W, avail)); }
            var key = KeyPlan(p, all, items.Select(t => (t.G, t.S.S0, t.S.S1)).ToList(), 150, 95);
            // rreshtat afër njëri-tjetrit (prerjet nën pamjen e tyre); hapësira që mbetet shkon poshtë, mbi vendndodhjen
            var content = WallSheet.Pack(f, main, side, out var why, key, maxGap: 18);
            string marks = string.Join(", ", items.Select(t => t.G.Mark).Distinct());
            var s0 = items[0].S;
            var sh = new Sheet
            {
                Format = f, Content = content,
                Title = items.Count == 1 ? $"ARMIMI I TRAUT {marks}" + (s0.Of > 1 ? $" – PJESA {s0.No}/{s0.Of}" : "") : $"ARMIMI I TRARËVE {marks}",
                Scales = $"1:{es}, 1:{SecScale}",
            };
            if (why is not null) sh.Warnings.Add($"{f.Name} 1:{es}: {why}");
            best = sh;
            if (why is null) return sh;
        }
        return best!;
    }

    /// <summary>
    /// Prerjet e një trau në rreshta nën pamjen e tij: sa më shumë në rresht (≤ gjerësia e lirë), të shpërndara njëtrajtësisht
    /// në gjerësinë e pamjes, me majat në një vijë.
    /// </summary>
    static List<Drawing> SecRows(List<Drawing> secs, double elevW, double avail)
    {
        var rows = new List<List<Drawing>> { new() };
        double w = 0;
        foreach (var b in secs)
        {
            double bw = b.Extents.W;
            if (rows[^1].Count > 0 && w + Gap + bw > avail) { rows.Add(new()); w = 0; }
            w += (rows[^1].Count > 0 ? Gap : 0) + bw;
            rows[^1].Add(b);
        }
        var res = new List<Drawing>();
        foreach (var rw in rows.Where(r => r.Count > 0))
        {
            double used = rw.Sum(b => b.Extents.W);
            double target = Math.Min(avail, Math.Max(elevW, used + Gap * (rw.Count - 1)));
            double gap = rw.Count > 1 ? Math.Max(Gap, (target - used) / (rw.Count - 1)) : 0;
            // rreshti i fundit me pak prerje: hapësira si te rreshti i plotë, jo e tërë gjerësia
            if (rw != rows[0] && rows[0].Count > rw.Count && rows[0].Count > 1)
                gap = Math.Max(Gap, (target - rows[0].Sum(b => b.Extents.W)) / (rows[0].Count - 1));
            var d = new Drawing("prerjet");
            double x = 0;
            foreach (var b in rw)
            {
                var e = b.Extents;
                d.Add(b, new P2(x - e.MinX, -e.MaxY));
                x += e.W + gap;
            }
            res.Add(d);
        }
        return res;
    }

    // ================================================================== pamja

    /// <summary>Copat e linjës: bashkësitë me të njëjtin pozicion dhe shtrirje bashkohen (n = shuma e shufrave).</summary>
    static List<Piece> PiecesOf(BeamLine ln)
    {
        var res = new List<Piece>();
        foreach (var grp in ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part))
                                     .GroupBy(x => (x.Mark, x.Part, A: Math.Round(x.Curve.Min(q => ln.SOf(q)) / 10), B: Math.Round(x.Curve.Max(q => ln.SOf(q)) / 10))))
        {
            var x = grp.First();
            var cur = x.Curve.Select(q => (ln.SOf(q), q.Z - ln.Z)).ToList();
            int nr = int.TryParse(x.Mark, out var v) ? v : 0;
            res.Add(new Piece(nr, grp.Sum(q => q.Count), x.Dia, cur.Min(q => q.Item1), cur.Max(q => q.Item1), cur, x.Part, x.BarLength));
        }
        return res;
    }

    /// <summary>
    /// Pamja e trarit: akset, kolonat e prera, trau me stafat si viza dhe shufrat në vendin e tyre, emërtimet e hapësirave,
    /// shenjat e prerjeve, zinxhiri i zonave të stafave me krehrin, copat sipër dhe poshtë shkallë-shkallë, zinxhiri i akseve.
    /// </summary>
    static Drawing Elevation(VkProject p, BeamGroup g, Seg seg, int es, Urim r)
    {
        var ln = g.Rep;
        double k = 1.0 / es;
        double X(double s) => (s - seg.S0) * k;
        double cLo = seg.Lo, cHi = seg.Hi;
        bool Vis(Piece x) => x.B > cLo + 1 && x.A < cHi - 1;
        double Y(double z) => z * k;              // z relativ ndaj majës së trarit
        var d = new Drawing($"tra-{g.Mark}");
        double hMax = ln.Hmax, yBot = -hMax * k;
        double xEnd = X(seg.S1);

        // ---- kolonat / muret / trarët mbështetës
        double yUp = StubUp * k, yDn = yBot - StubDown * k;
        foreach (var s in ln.Supports.Where(s => seg.Has(s.S)))
        {
            double x0 = X(s.Lo), x1 = X(s.Hi);
            if (s.Kind is SupportKind.Column or SupportKind.Wall)
            {
                var rc = new List<P2> { new(x0, yDn), new(x1, yDn), new(x1, yUp), new(x0, yUp) };
                d.Add(new Hatch(rc, Layers.ConcreteFill));
                d.L(new P2(x0, yDn), new P2(x0, yUp), Layers.Concrete);
                d.L(new P2(x1, yDn), new P2(x1, yUp), Layers.Concrete);
                HBreak(d, new P2(x0, yUp), new P2(x1, yUp));
                HBreak(d, new P2(x0, yDn), new P2(x1, yDn));
            }
            else if (s.Kind == SupportKind.Beam)
            {
                double hb = (s.Hi - s.Lo) > 0 ? hMax : 0;
                var cross = ln.Supports.Count > 0 ? s : null;
                var rc = new List<P2> { new(x0, Y(-hb)), new(x1, Y(-hb)), new(x1, 0), new(x0, 0) };
                d.Add(new Hatch(rc, Layers.ConcreteFill));
                d.Add(new PLine(rc, true, Layers.Concrete));
                d.L(rc[0], rc[2], Layers.Thin); d.L(rc[1], rc[3], Layers.Thin);
            }
        }
        // ---- trau: maja dhe fundi për çdo hapësirë (ndërpritet te kolonat), skajet e lira të mbyllura
        foreach (var sp in ln.Spans.Where(seg.HasSpan))
        {
            double a = sp.Left is { Kind: SupportKind.Column or SupportKind.Wall } ? X(sp.Face0) : X(sp.S0);
            double b = sp.Right is { Kind: SupportKind.Column or SupportKind.Wall } ? X(sp.Face1) : X(sp.S1);
            double yb = Y(-sp.H);
            d.L(new P2(a, 0), new P2(b, 0), Layers.Concrete);
            d.L(new P2(a, yb), new P2(b, yb), Layers.Concrete);
            if (sp.Left is null) d.L(new P2(a, 0), new P2(a, yb), Layers.Concrete);
            if (sp.Right is null) d.L(new P2(b, 0), new P2(b, yb), Layers.Concrete);
        }
        // ndryshimi i lartësisë te mbështetja: faqja e trarit më të thellë
        for (int i = 1; i < ln.Spans.Count; i++)
        {
            var a = ln.Spans[i - 1]; var b = ln.Spans[i];
            if (Math.Abs(a.H - b.H) < 20 || a.Right is { Kind: SupportKind.Column or SupportKind.Wall } || !seg.HasSpan(a) || !seg.HasSpan(b)) continue;
            d.L(new P2(X(a.S1), Y(-a.H)), new P2(X(a.S1), Y(-b.H)), Layers.Concrete);
        }

        // ---- stafat si viza (vetëm stafa e jashtme), varëset më të trasha
        var stirr = ln.Rebar.Where(x => BeamPart.IsStirrup(x.Part)).ToList();
        var ticks = new HashSet<long>();
        foreach (var x in stirr)
            for (int i = 0; i < Math.Max(1, x.Count); i++)
            {
                var q = x.Curve.Select(c => c + x.Offset(i)).ToList();
                double s = q.Average(c => ln.SOf(c));
                if (!seg.Has(s) || !ticks.Add((long)Math.Round(s / 5))) continue;
                double z0 = q.Max(c => c.Z) - ln.Z, z1 = q.Min(c => c.Z) - ln.Z;
                d.L(new P2(X(s), Y(z0)), new P2(X(s), Y(z1)), x.Part == BeamPart.Hanger ? Layers.Bar : Layers.Stirrup);
            }
        // ---- shufrat gjatësore në vendin e tyre (copat mbivendosen dhe duken)
        var pcs = PiecesOf(ln);
        foreach (var pc in pcs)
            foreach (var cl in Clip(pc.Curve, cLo, cHi))
                d.Add(new PLine(cl.Select(c => new P2(X(c.S), Y(c.Z))).ToList(), false, pc.Part == BeamPart.Side ? Layers.BarThin : Layers.Bar));

        // ---- emërtimet e hapësirave "T1-1 30x50" mbi tra
        foreach (var sp in ln.Spans.Where(seg.HasSpan))
        {
            double xm = X(sp.Mid);
            d.T(new P2(xm, 1.2), TH, $"{sp.Label(g.Mark)}  {sp.B / 10:0}x{sp.H / 10:0}", Layers.Text, HA.Center, VA.Bottom);
        }
        // ---- prerjet: shenjat poshtë trarit
        foreach (var c in Cuts(p, g, r).Where(c => seg.HasSpan(c.Span)))
        {
            double yb = Y(-c.Span.H);
            d.L(new P2(X(c.S), yb - 0.8), new P2(X(c.S), yb - 3.6), Layers.Bar);
            d.T(new P2(X(c.S) + 0.7, yb - 3.6), 2.2, c.No.ToString(), Layers.Bar, HA.Left, VA.Bottom, 0, true);
        }

        // ---- poshtë: zinxhiri i zonave të stafave dhe krehri
        double yC = yDn - 2.0;
        var marks = new List<double>();
        var zoneLabels = new List<(double X, string T)>();
        double prev = seg.S0;
        marks.Add(seg.S0);
        foreach (var sp in ln.Spans.Where(seg.HasSpan))
        {
            var runs = stirr.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:"))
                            .Select(x => (Set: x, S0: Enumerable.Range(0, Math.Max(1, x.Count)).Min(i => x.Curve.Select(c => c + x.Offset(i)).Average(c => ln.SOf(c))),
                                                  S1: Enumerable.Range(0, Math.Max(1, x.Count)).Max(i => x.Curve.Select(c => c + x.Offset(i)).Average(c => ln.SOf(c)))))
                            .GroupBy(x => Math.Round(x.S0 / 5)).Select(q => (q.First().S0, q.Max(z => z.S1), Sets: q.Select(z => z.Set).ToList()))
                            .OrderBy(x => x.Item1).ToList();
            double f0 = sp.Left is null ? sp.S0 : sp.Face0, f1 = sp.Right is null ? sp.S1 : sp.Face1;
            if (f0 > prev + 1) marks.Add(f0);
            for (int i = 0; i < runs.Count; i++)
            {
                double a = i == 0 ? f0 : Num.Round((runs[i - 1].Item2 + runs[i].S0) / 2, 10);
                double b = i == runs.Count - 1 ? f1 : Num.Round((runs[i].Item2 + runs[i + 1].S0) / 2, 10);
                if (i > 0) marks.Add(a);
                var set = runs[i].Sets[0];
                string nom = set.Comment.Split(':') is { Length: 3 } cc ? cc[2] : Num.F(set.Spacing);
                double sv = double.TryParse(nom, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var vv) ? vv : set.Spacing;
                string nrs = string.Join("+", runs[i].Sets.Select(z => z.Mark).Distinct());
                // pozicioni i stafës shkruhet një herë për hapësirë (te zona e parë)
                zoneLabels.Add(((X(a) + X(b)) / 2, (i == 0 ? $"({nrs}) " : "") + $"Ø{Num.F(set.Dia)}/{Num.F(sv / 10, "0.#")}"));
            }
            marks.Add(f1);
            prev = f1;
        }
        if (marks[^1] < seg.S1 - 1) marks.Add(seg.S1);
        marks = marks.Distinct().OrderBy(v => v).ToList();
        for (int i = 0; i + 1 < marks.Count; i++)
            if (marks[i + 1] - marks[i] > 5) d.Add(new Dim(new P2(X(marks[i]), yC), new P2(X(marks[i + 1]), yC), -2.0, es, Layers.Dim));
        // varëset
        var hang = stirr.Where(x => x.Part == BeamPart.Hanger && seg.Has(ln.SOf(x.Curve[0]))).OrderBy(x => ln.SOf(x.Curve[0])).ToList();
        var clusters = new List<List<RebarSet>>();
        foreach (var x in hang)
            if (clusters.Count > 0 && ln.SOf(x.Curve[0]) - ln.SOf(clusters[^1][^1].Curve[0]) < 800) clusters[^1].Add(x); else clusters.Add(new() { x });
        foreach (var grp in clusters)
        {
            int n = grp.Sum(x => x.Count);
            double xs = X(grp.Average(x => ln.SOf(x.Curve[0]) + (x.Count > 1 ? ln.U.Dot(x.Dist.XY) / 2 : 0)));
            zoneLabels.Add((xs, $"({grp.First().Mark}) {n}StØ{Num.F(grp.First().Dia)} varëse"));
        }
        // krehri: etiketat në rreshta, pa mbivendosje; e zhvendosura merr vijë udhëzuese
        double yL0 = yC - 5.2;
        var rowEnds = new List<double>();
        foreach (var (x, t) in zoneLabels.OrderBy(z => z.X))
        {
            double w = TextMetrics.Width(t, 1.8) + 1.5;
            int row = 0;
            while (row < rowEnds.Count && rowEnds[row] > x - w / 2) row++;
            if (row == rowEnds.Count) rowEnds.Add(double.MinValue);
            rowEnds[row] = x + w / 2;
            double y = yL0 - row * 3.0;
            d.T(new P2(x, y), 1.8, t, Layers.Text, HA.Center, VA.Top);
            if (row > 0) d.L(new P2(x, y + 0.4), new P2(x, yC - 3.4), Layers.Thin);
        }
        double yBelow = yL0 - Math.Max(1, rowEnds.Count) * 3.0 - 1.0;

        // ---- copat poshtë: shkallë-shkallë (copa e parë më afër trarit), pastaj shtesat dhe anësoret
        var bot = pcs.Where(x => x.Part == BeamPart.BotCont && Vis(x)).OrderBy(x => x.A).ToList();
        var botX = pcs.Where(x => x.Part == BeamPart.BotExtra && Vis(x)).OrderBy(x => x.A).ToList();
        var side = pcs.Where(x => x.Part == BeamPart.Side && Vis(x)).OrderBy(x => x.A).ToList();
        double yb0 = yBelow - 3.6;
        var botRows = new List<List<Piece>>();
        foreach (var pc in bot) botRows.Add(new() { pc });
        Pack(botRows, botX, X, false, cLo, cHi); Pack(botRows, side, X, true, cLo, cHi);
        for (int i = 0; i < botRows.Count; i++)
            foreach (var pc in botRows[i]) PieceRow(d, pc, yb0 - i * RowP, X, k, +1, ln, seg);
        LapDims(d, bot, i => yb0 - i * RowP, X, es, +1, cLo, cHi);
        double yAx = yb0 - Math.Max(1, botRows.Count) * RowP - 1.5;

        // ---- copat sipër: shkallë-shkallë (copa e fundit më afër trarit), shtesat sipër tyre
        var top = pcs.Where(x => x.Part == BeamPart.TopCont && Vis(x)).OrderBy(x => x.A).ToList();
        var topX = pcs.Where(x => x.Part == BeamPart.TopExtra && Vis(x)).OrderBy(x => x.A).ToList();
        double yt0 = yUp + Leg + 2.0;
        var topRows = new List<List<Piece>>();
        for (int i = top.Count - 1; i >= 0; i--) topRows.Add(new() { top[i] });
        Pack(topRows, topX, X, true, cLo, cHi);
        for (int i = 0; i < topRows.Count; i++)
            foreach (var pc in topRows[i]) PieceRow(d, pc, yt0 + i * RowP, X, k, -1, ln, seg);
        LapDims(d, top, i => yt0 + (top.Count - 1 - i) * RowP, X, es, -1, cLo, cHi);
        // shtesat: kuota nga aksi deri te skajet e shufrës
        for (int i = top.Count > 0 ? 0 : 0; i < topRows.Count; i++)
            foreach (var pc in topRows[i].Where(q => q.Part == BeamPart.TopExtra))
                ExtraDims(d, pc, yt0 + i * RowP, ln, X, es, cLo, cHi);
        for (int i = 0; i < botRows.Count; i++)
            foreach (var pc in botRows[i].Where(q => q.Part == BeamPart.BotExtra))
                ExtraDims(d, pc, yb0 - i * RowP, ln, X, es, cLo, cHi);
        double yTop = yt0 + Math.Max(1, topRows.Count) * RowP;

        // ---- akset: rrathët sipër dhe poshtë, vija pikë-vijë nëpër gjithë pamjen, zinxhiri i akseve
        double yBubT = yTop + 3.5, yBubB = yAx - 9.0;
        var axes = ln.Supports.Where(s => (s.Grid.Length > 0 || s.Kind != SupportKind.None) && seg.Has(s.S)).ToList();
        foreach (var s in axes)
        {
            double x = X(s.S);
            d.L(new P2(x, yBubB + 3.0), new P2(x, yBubT - 3.0), Layers.Grid);
            string name = s.Grid.Length > 0 ? s.Grid : "";
            if (name.Length > 0)
            {
                d.GridBubble(new P2(x, yBubT), name, 3.0);
                d.GridBubble(new P2(x, yBubB), name, 3.0);
            }
        }
        var ax = new List<double> { seg.S0 };
        ax.AddRange(axes.Select(s => s.S));
        ax.Add(seg.S1);
        ax = ax.Distinct().OrderBy(v => v).ToList();
        for (int i = 0; i + 1 < ax.Count; i++)
            if (ax[i + 1] - ax[i] > 5) d.Add(new Dim(new P2(X(ax[i]), yAx), new P2(X(ax[i + 1]), yAx), -2.0, es, Layers.Dim));

        // ---- kuotat e niveleve në skajin djathtas (të gjitha katet e grupit)
        double xl = xEnd + 7;
        d.Add(new PLine(new[] { new P2(xl, 0), new P2(xl - 1.1, 2.2), new P2(xl + 1.1, 2.2) }, true, Layers.Text));
        d.Add(new Hatch(new[] { new P2(xl, 0), new P2(xl - 1.1, 2.2), new P2(xl, 2.2) }, Layers.Text));
        double yy = 3.0;
        foreach (var l in g.Lines.OrderBy(l => l.Z))
        {
            d.T(new P2(xl + 1.8, yy), 2.0, $"{Num.Level(l.Z)}  {l.Level}", Layers.Text, HA.Left, VA.Bottom);
            yy += 2.9;
        }

        // ---- titulli
        var e = d.Extents;
        string where = ln.Where;
        string part = "";
        if (seg.Of > 1)
        {
            string g0 = axes.FirstOrDefault()?.Grid ?? "", g1 = axes.LastOrDefault()?.Grid ?? "";
            part = $" – PJESA {seg.No}/{seg.Of}" + (g0.Length > 0 && g1.Length > 0 ? $" (akset {g0}–{g1})" : "");
        }
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9.5), $"ARMIMI I TRAUT {g.Mark} ({where}){part}", $"SH. 1:{es}", 3.5);
        string levels = string.Join(", ", g.Lines.OrderBy(l => l.Z).Select(l => l.Level));
        d.T(new P2(e.MinX, e.MaxY + 2.5), 2.2, g.Count > 1 ? $"{levels} – {g.Count} copë" : levels, Layers.Text, HA.Left, VA.Bottom);
        return d;
    }

    /// <summary>Copat shtesë në rreshtat ekzistues ku ka vend (me hapësirë për etiketën), përndryshe rresht i ri.</summary>
    static void Pack(List<List<Piece>> rows, List<Piece> pcs, Func<double, double> X, bool after = false,
                     double cLo = double.NegativeInfinity, double cHi = double.PositiveInfinity)
    {
        int start = after ? rows.Count : 0;
        // shtrirja e copës bashkë me etiketën (si te PieceRow), me 3 mm hapësirë
        (double L, double R) Ext(Piece q)
        {
            double x0 = X(Math.Max(q.A, cLo)), x1 = X(Math.Min(q.B, cHi));
            double lx = LabelLeft(q, x0, x1, q.A < cLo - 0.5, q.B > cHi + 0.5);
            return (Math.Min(x0, lx - 5) - 3, Math.Max(x1, lx + TextMetrics.Width(LabelOf(q), TH)) + 3);
        }
        foreach (var pc in pcs)
        {
            var me = Ext(pc);
            bool Free(List<Piece> rw) => rw.All(o => { var oe = Ext(o); return me.R < oe.L || me.L > oe.R; });
            int i = start;
            while (i < rows.Count && !Free(rows[i])) i++;
            if (i == rows.Count) rows.Add(new());
            rows[i].Add(pc);
        }
    }

    /// <summary>
    /// Skaji i majtë i tekstit të etiketës: në mes të pjesës së dukshme; te copa e prerë nga ndarja, brenda pjesës
    /// (pranë aksit të ndarjes), që të mos bjerë mbi shënimin "pjesa n".
    /// </summary>
    static double LabelLeft(Piece pc, double x0, double x1, bool cut0, bool cut1)
    {
        double tw = TextMetrics.Width(LabelOf(pc), TH), lx = (x0 + x1) / 2 - tw / 2;
        if (cut0) lx = Math.Max(lx, x0 + 4.5);
        if (cut1) lx = Math.Min(lx, x1 - tw - 1.0);
        return lx;
    }

    static string LabelOf(Piece pc) => $"{pc.N}Ø{Num.F(pc.Dia)} L={Num.Cm(pc.Len)}" + (pc.Part == BeamPart.Side ? " anësore" : "");
    static double LabelW(Piece pc) => TextMetrics.Width(LabelOf(pc), TH) + 5;

    /// <summary>
    /// Një copë në rreshtin e saj: vija e kuqe me kthimet (skematike, me gjatësinë e shkruar), sipër "(nr) nØd L=…",
    /// poshtë gjatësia e pjesës së drejtë. dir = −1 kthimet poshtë (sipër trarit), +1 lart (poshtë trarit).
    /// </summary>
    static void PieceRow(Drawing d, Piece pc, double y, Func<double, double> X, double k, int dir, BeamLine ln, Seg seg)
    {
        // pjesa horizontale: kuota më e shpeshtë e kurbës
        var cur = pc.Curve;
        double zh = cur.Zip(cur.Skip(1)).Where(q => Math.Abs(q.First.Z - q.Second.Z) < 1).Select(q => q.First.Z).DefaultIfEmpty(cur[0].Z).First();
        P2 Pt((double S, double Z) c)
        {
            double dz = c.Z - zh;
            double yy = Math.Abs(dz) < 1 ? y : y + Math.Sign(dz) * Math.Clamp(Math.Abs(dz) * k, 1.5, Leg);
            return new P2(X(c.S), yy);
        }
        foreach (var cl in Clip(cur, seg.Lo, seg.Hi))
            d.Add(new PLine(cl.Select(Pt).ToList(), false, pc.Part == BeamPart.Side ? Layers.BarThin : Layers.Bar));
        // kthimet: gjatësia në cm pranë këmbës (vetëm ato brenda pjesës)
        for (int i = 0; i + 1 < cur.Count; i++)
        {
            double dz = cur[i + 1].Z - cur[i].Z;
            if (Math.Abs(dz) < 1 || cur[i].S < seg.Lo - 0.5 || cur[i].S > seg.Hi + 0.5) continue;
            var a = Pt(cur[i]); var b = Pt(cur[i + 1]);
            bool atStart = i == 0;
            var m = (a + b) / 2;
            d.T(new P2(m.X + (atStart ? -0.6 : 0.6), m.Y), 1.6, Num.Cm(Math.Abs(dz)), Layers.Text, HA.Center, atStart ? VA.Bottom : VA.Top, Math.PI / 2);
        }
        // copa që kalon ndarjen: e prerë te aksi, me shënimin e pjesës tjetër
        bool cut0 = pc.A < seg.Lo - 0.5, cut1 = pc.B > seg.Hi + 0.5;
        double x0 = X(Math.Max(pc.A, seg.Lo)), x1 = X(Math.Min(pc.B, seg.Hi)), xm = (x0 + x1) / 2;
        if (cut0) ContMark(d, new P2(x0, y), -1, $"pjesa {seg.No - 1}");
        if (cut1) ContMark(d, new P2(x1, y), +1, $"pjesa {seg.No + 1}");
        // etiketa sipër vijës
        var lab = LabelOf(pc);
        double lx = LabelLeft(pc, x0, x1, cut0, cut1);
        d.Bubble(new P2(lx - 2.6, y + 1.0 + TH / 2), pc.Nr, 1.9);
        d.T(new P2(lx, y + 1.0), TH, lab, Layers.Text, HA.Left, VA.Bottom);
        // gjatësia e pjesës së drejtë poshtë vijës (shtesat kanë kuotat nga aksi)
        if (pc.Part is not (BeamPart.TopExtra or BeamPart.BotExtra))
            d.T(new P2(xm, y - 0.8), 1.8, Num.Cm(pc.B - pc.A), Layers.Text, HA.Center, VA.Top);
    }

    /// <summary>Mbivendosjet e copave njëpasnjëshme (rreshti i copës së dytë), me vijë të hollë nga skaji i copës së parë.</summary>
    static void LapDims(Drawing d, List<Piece> seq, Func<int, double> yOf, Func<double, double> X, int es, int dir,
                        double cLo = double.NegativeInfinity, double cHi = double.PositiveInfinity)
    {
        for (int i = 1; i < seq.Count; i++)
        {
            double a = seq[i].A, b = seq[i - 1].B;
            if (b - a < 5 || a < cLo - 0.5 || b > cHi + 0.5) continue;
            // copat në kuota të ndryshme (ndryshimi i lartësisë së trarit) ankorohen në mbështetje: nuk është mbivendosje
            if (Math.Abs(Flat(seq[i]) - Flat(seq[i - 1])) > 2 * seq[i].Dia + 10) continue;
            double y1 = yOf(i), y0 = yOf(i - 1);
            // vija e skajit të copës së parë deri te rreshti i copës së dytë
            d.L(new P2(X(b), y0), new P2(X(b), y1), Layers.Thin);
            d.L(new P2(X(a), yOf(i - 1)), new P2(X(a), y1), Layers.Thin);
            d.Add(new Dim(new P2(X(a), y1), new P2(X(b), y1), -3.4, es, Layers.Dim));
        }
    }

    /// <summary>Kuota (z) e pjesës horizontale të copës.</summary>
    static double Flat(Piece pc) =>
        pc.Curve.Zip(pc.Curve.Skip(1)).Where(q => Math.Abs(q.First.Z - q.Second.Z) < 1).Select(q => q.First.Z).DefaultIfEmpty(pc.Curve[0].Z).First();

    /// <summary>Shtesat: kuota nga skaji i shufrës te aksi më i afërt brenda saj (si Objekti D "140 | 140").</summary>
    static void ExtraDims(Drawing d, Piece pc, double y, BeamLine ln, Func<double, double> X, int es,
                          double cLo = double.NegativeInfinity, double cHi = double.PositiveInfinity)
    {
        var inside = ln.Supports.Where(s => s.S > pc.A + 50 && s.S < pc.B - 50 && s.S >= cLo - 0.5 && s.S <= cHi + 0.5).Select(s => s.S).ToList();
        var pts = new List<double>();
        if (pc.A >= cLo - 0.5) pts.Add(pc.A);
        pts.AddRange(inside);
        if (pc.B <= cHi + 0.5) pts.Add(pc.B);
        for (int i = 0; i + 1 < pts.Count; i++)
            d.Add(new Dim(new P2(X(pts[i]), y), new P2(X(pts[i + 1]), y), -3.4, es, Layers.Dim));
    }

    /// <summary>
    /// Kurba (s, z) e prerë te [lo, hi]: segmentet horizontale shkurtohen, kthimet jashtë pjesës hiqen.
    /// Pa kufij (pjesa e vetme) kthehet e plotë.
    /// </summary>
    static List<List<(double S, double Z)>> Clip(List<(double S, double Z)> cur, double lo, double hi)
    {
        var res = new List<List<(double S, double Z)>>();
        if (double.IsNegativeInfinity(lo) && double.IsPositiveInfinity(hi)) { res.Add(cur); return res; }
        List<(double S, double Z)>? run = null;
        for (int i = 0; i + 1 < cur.Count; i++)
        {
            var a = cur[i]; var b = cur[i + 1];
            if (Math.Max(a.S, b.S) < lo - 0.5 || Math.Min(a.S, b.S) > hi + 0.5) { run = null; continue; }
            (double S, double Z) A = a, B = b;
            if (Math.Abs(b.S - a.S) > 0.5)
            {
                double sa = Math.Clamp(a.S, lo, hi), sb = Math.Clamp(b.S, lo, hi);
                A = (sa, a.Z + (b.Z - a.Z) * (sa - a.S) / (b.S - a.S));
                B = (sb, a.Z + (b.Z - a.Z) * (sb - a.S) / (b.S - a.S));
                if (Math.Abs(sb - sa) < 0.5) { run = null; continue; }
            }
            if (run is null || Math.Abs(run[^1].S - A.S) > 0.5 || Math.Abs(run[^1].Z - A.Z) > 0.5) { run = new() { A }; res.Add(run); }
            run.Add(B);
        }
        return res.Where(q => q.Count > 1).ToList();
    }

    /// <summary>Skaji i copës te ndarja e fletëve: vija e ndërprerjes dhe "→ pjesa n".</summary>
    static void ContMark(Drawing d, P2 at, int side, string text)
    {
        d.L(new P2(at.X - 0.6, at.Y - 1.0), new P2(at.X + 0.6, at.Y + 1.0), Layers.Thin);
        d.T(new P2(at.X + side * 1.4, at.Y), 1.6, side > 0 ? $"→ {text}" : $"{text} ←", Layers.Text, side > 0 ? HA.Left : HA.Right, VA.Middle);
    }

    /// <summary>Vija e ndërprerjes horizontale (zigzag) në skajin e kolonës së prerë.</summary>
    static void HBreak(Drawing d, P2 a, P2 b)
    {
        var m = (a + b) / 2;
        d.Add(new PLine(new[] { new P2(a.X - 0.8, a.Y), new P2(m.X - 0.6, a.Y), new P2(m.X - 0.2, a.Y + 0.8), new P2(m.X + 0.2, a.Y - 0.8), new P2(m.X + 0.6, a.Y), new P2(b.X + 0.8, b.Y) }, false, Layers.Thin));
    }

    // ================================================================== prerjet

    /// <summary>Prerjet e linjës: te zona e mbështetjes majtas (0.15·ln nga faqja, ≤ 60 cm), në mes dhe te e djathta; të njëjtat marrin një numër.</summary>
    static List<CutAt> Cuts(VkProject p, BeamGroup g, Urim r)
    {
        var ln = g.Rep;
        var res = new List<CutAt>();
        var sig = new List<string>();
        foreach (var sp in ln.Spans)
        {
            // një prerje te çdo mbështetje (ana majtas e saj, përveç së parës) dhe një në mes të çdo hapësire
            double off = Math.Min(0.15 * sp.Ln, 600);
            var at = new List<double>();
            if (sp.Left is not null && sp == ln.Spans[0]) at.Add(sp.Face0 + off);
            at.Add(sp.Mid);
            if (sp.Right is not null) at.Add(sp.Face1 - off);
            if (sp.Cantilever) at = new() { sp.Left is not null ? sp.Face0 + off : sp.Face1 - off };
            foreach (var s in at)
            {
                string key = Signature(ln, sp, s);
                int no = sig.IndexOf(key);
                if (no < 0) { sig.Add(key); no = sig.Count - 1; }
                res.Add(new CutAt(s, sp, no + 1));
            }
        }
        return res;
    }

    /// <summary>Shufrat në prerjen s: (pozicioni, Ø, v, z) për çdo shufër që e kalon.</summary>
    static List<(int Nr, string Part, double Dia, double V, double Z)> BarsAt(BeamLine ln, double s)
    {
        var res = new List<(int, string, double, double, double)>();
        foreach (var x in ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)))
        {
            int nr = int.TryParse(x.Mark, out var v) ? v : 0;
            for (int i = 0; i < Math.Max(1, x.Count); i++)
            {
                var c = x.Curve.Select(q => q + x.Offset(i)).ToList();
                for (int j = 0; j + 1 < c.Count; j++)
                {
                    double sa = ln.SOf(c[j]), sb = ln.SOf(c[j + 1]);
                    if (Math.Abs(sb - sa) < 1 || s < Math.Min(sa, sb) - 0.5 || s > Math.Max(sa, sb) + 0.5) continue;
                    double t = (s - sa) / (sb - sa);
                    var q = c[j] + (c[j + 1] - c[j]) * t;
                    res.Add((nr, x.Part, x.Dia, ln.VOf(q), q.Z - ln.Z));
                    break;
                }
            }
        }
        return res;
    }

    /// <summary>Stafat që veprojnë në prerjen s: bashkësitë e vargut më të afërt në hapësirë (një për lak).</summary>
    static List<RebarSet> StirrupsAt(BeamLine ln, BeamSpan sp, double s)
    {
        var sets = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:")).ToList();
        if (sets.Count == 0) return sets;
        double Dist(RebarSet x)
        {
            double a = ln.SOf(x.Curve[0]), b = a + ln.U.Dot(x.Dist.XY);
            double lo = Math.Min(a, b), hi = Math.Max(a, b);
            return s < lo ? lo - s : s > hi ? s - hi : 0;
        }
        double best = sets.Min(Dist);
        return sets.Where(x => Math.Abs(Dist(x) - best) < 1).ToList();
    }

    static string Signature(BeamLine ln, BeamSpan sp, double s)
    {
        // pa numrat e pozicioneve: prerjet me të njëjtën vendosje bashkohen (etiketat marrin të gjithë numrat)
        var bars = BarsAt(ln, s).OrderBy(b => Math.Round(b.Z / 5)).ThenBy(b => Math.Round(b.V / 5))
                                .Select(b => $"{b.Dia}:{Math.Round(b.V / 5)}:{Math.Round(b.Z / 5)}");
        var st = StirrupsAt(ln, sp, s).Select(x => $"{x.Dia}:{Math.Round(x.Curve.Max(q => ln.VOf(q)) / 5)}");
        return $"{sp.B}x{sp.H}|{string.Join(";", bars)}|{string.Join(";", st.Distinct().OrderBy(z => z))}|{StirrupText(ln, sp)}";
    }

    /// <summary>Prerjet e grupit (1:20), secila në kutinë e saj me titullin "PRERJA n-n".</summary>
    static List<Drawing> Sections(VkProject p, BeamGroup g, Seg seg, Urim r)
    {
        var ln = g.Rep;
        var res = new List<Drawing>();
        foreach (var q in Cuts(p, g, r).Where(c => seg.HasSpan(c.Span)).GroupBy(c => c.No).OrderBy(q => q.Key))
            res.Add(Section(ln, q.First(), q.ToList(), r));
        return res;
    }

    /// <summary>Teksti i stafave të hapësirës: "StØ8/10-20" (të gjithë hapat nominalë).</summary>
    static string StirrupText(BeamLine ln, BeamSpan sp)
    {
        var sets = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:")).ToList();
        if (sets.Count == 0) return "";
        var all = sets.Select(x => double.TryParse(x.Comment.Split(':').Last(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : x.Spacing)
                      .Distinct().OrderBy(v => v).Select(v => Num.F(v / 10, "0.#"));
        return $"StØ{Num.F(sets[0].Dia)}/{string.Join("-", all)}";
    }

    static Drawing Section(BeamLine ln, CutAt c, List<CutAt> same, Urim r)
    {
        double k = 1.0 / SecScale;
        var sp = c.Span;
        var d = new Drawing($"prerja{c.No}");
        double hb = sp.B / 2 * k, H = sp.H * k;
        var rc = new List<P2> { new(-hb, -H), new(hb, -H), new(hb, 0), new(-hb, 0) };
        d.Add(new Hatch(rc, Layers.ConcreteFill));
        d.Add(new PLine(rc, true, Layers.Concrete));
        // stafat
        var sts = StirrupsAt(ln, sp, c.S);
        foreach (var x in sts.GroupBy(x => x.Mark).Select(q => q.First()))
        {
            var loop = x.Curve.Select(q => new P2(ln.VOf(q) * k, (q.Z - ln.Z) * k)).ToList();
            if (loop.Count > 1 && (loop[0] - loop[^1]).Len < 1e-6) loop.RemoveAt(loop.Count - 1);
            d.Add(new PLine(loop, true, Layers.Stirrup));
            ColumnSheet.Hooks(d, loop, false, Math.Clamp(r.StirrupHook((int)x.Dia) * k, 1.2, 3.0));
        }
        // shufrat
        var bars = BarsAt(ln, c.S);
        foreach (var b in bars)
            d.Add(new Circle(new P2(b.V * k, b.Z * k), Math.Max(0.5, b.Dia / 2 * k), Layers.BarDot, true));
        // etiketat djathtas, në lartësinë e shufrave: sipër nga maja poshtë, poshtë nga fundi lart, anësoret në mes
        double lx = hb + 3.5;
        // grupet sipas shtresës (z) dhe pjesës; numrat e pozicioneve nga të gjitha prerjet me këtë numër
        string LayerKey(string part, double z) => (BeamPart.IsTop(part) ? "S" : BeamPart.IsBottom(part) ? "P" : part) + Math.Round(z / 15);
        var nrsOf = new Dictionary<string, SortedSet<int>>();
        foreach (var cc in same)
            foreach (var b in BarsAt(ln, cc.S))
            {
                var key = LayerKey(b.Part, b.Z) + (BeamPart.IsTop(b.Part) || BeamPart.IsBottom(b.Part) ? "" : "") + "|" + (b.Part is BeamPart.TopExtra or BeamPart.BotExtra ? "x" : "c");
                if (!nrsOf.TryGetValue(key, out var set)) nrsOf[key] = set = new SortedSet<int>();
                set.Add(b.Nr);
            }
        var groups = bars.GroupBy(b => LayerKey(b.Part, b.Z) + "|" + (b.Part is BeamPart.TopExtra or BeamPart.BotExtra ? "x" : "c"))
                         .Select(q => (Nrs: nrsOf.TryGetValue(q.Key, out var ns) ? ns.ToList() : new List<int> { q.First().Nr }, Part: q.First().Part, N: q.Count(), Dia: q.First().Dia, Z: q.Average(b => b.Z))).ToList();
        var topL = groups.Where(q => q.Z > -sp.H / 2 && q.Part != BeamPart.Side).OrderByDescending(q => q.Z).ToList();
        var botL = groups.Where(q => q.Z <= -sp.H / 2 && q.Part != BeamPart.Side).OrderBy(q => q.Z).ToList();
        var sideL = groups.Where(q => q.Part == BeamPart.Side).OrderByDescending(q => q.Z).ToList();
        double pitch = 3.4;
        void Label(double y, double yBar, List<int> nrs, string text)
        {
            d.L(new P2(hb + 0.4, yBar), new P2(lx - 0.6, y), Layers.Thin);
            double x = lx + 1.9;
            foreach (var nr in nrs.Take(4)) { d.Bubble(new P2(x, y), nr, 1.9); x += 4.0; }
            d.T(new P2(x + 0.5 - 1.9, y), TH, text, Layers.Text, HA.Left, VA.Middle);
        }
        double yt = 0;
        foreach (var q in topL) { Label(yt, q.Z * k, q.Nrs, $"{q.N}Ø{Num.F(q.Dia)}"); yt -= pitch; }
        double yb = -H;
        foreach (var q in botL) { Label(yb, q.Z * k, q.Nrs, $"{q.N}Ø{Num.F(q.Dia)}"); yb += pitch; }
        double ym = (yt + yb) / 2 + (sideL.Count + 1) * pitch / 2;
        foreach (var q in sideL) { Label(ym, q.Z * k, q.Nrs, $"{q.N}Ø{Num.F(q.Dia)} anësore"); ym -= pitch; }
        if (sts.Count > 0)
        {
            var nrs = same.SelectMany(cc => StirrupsAt(ln, cc.Span, cc.S)).Select(x => int.TryParse(x.Mark, out var v) ? v : 0).Distinct().OrderBy(v => v).ToList();
            double y = Math.Min(ym, (yt + yb) / 2);
            d.L(new P2(hb - 0.3, y), new P2(lx - 0.6, y), Layers.Thin);
            double x = lx + 1.9;
            foreach (var nr in nrs.Take(4)) { d.Bubble(new P2(x, y), nr, 1.9); x += 4.0; }
            d.T(new P2(x - 1.4, y), TH, StirrupText(ln, sp), Layers.Text, HA.Left, VA.Middle);
        }
        // kuotat
        d.Add(new Dim(new P2(-hb, -H), new P2(hb, -H), -4, SecScale, Layers.Dim));
        d.Add(new Dim(new P2(-hb, 0), new P2(-hb, -H), -4, SecScale, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4.5), $"PRERJA {c.No}-{c.No}", $"1:{SecScale}", 3.0);
        // kutia
        var e2 = d.Extents;
        d.Rect(new P2(e2.MinX - 2.5, e2.MinY - 2.5), new P2(e2.MaxX + 2.5, e2.MaxY + 2.5), Layers.Thin);
        return d;
    }

    // ================================================================== tabelat, vendndodhja, shënimet

    static List<Drawing> Tables(BeamGroup g, Seg seg, SheetFormat f)
    {
        var sch = new BarSchedule();
        var ln = g.Rep;
        foreach (var ps in g.Positions)
        {
            // trau i ndarë: çdo bashkësi numërohet te pjesa ku bie mesi i saj
            int per = seg.Of == 1 ? ps.PerElement
                : ln.Rebar.Where(x => x.Mark == ps.Nr.ToString() && seg.Owns(MidS(ln, x))).Sum(x => x.Count);
            if (per <= 0) continue;
            sch.Rows.Add(new BarRow(ps.Nr, ps.Dia, ps.Shape, ps.Role, ps.Length, per, g.Count, ps.Sketch) { Code = ps.Code });
        }
        sch.Summarize();
        string title = $"ELEMENTI – {g.Mark}" + (seg.Of > 1 ? $", pjesa {seg.No}/{seg.Of}" : "") + (g.Count > 1 ? $" ({g.Count} copë)" : "");
        var res = new List<Drawing>();
        int max = (int)Math.Max(8, (f.Area.H * 0.8 - 20) / 9.5);
        if (sch.Rows.Count <= max) res.Add(Blocks.BarTable(sch, title, "tra"));
        else
        {
            int half = (sch.Rows.Count + 1) / 2;
            var t1 = Blocks.BarTable(sch, title, "tra", 0, half);
            var t2 = Blocks.BarTable(sch, "(vazhdim)", "tra", half);
            var both = new Drawing("tabela");
            both.Add(t1, new P2(0, 0));
            both.Add(t2, new P2(t1.Extents.MaxX + Gap - t2.Extents.MinX, 0));
            res.Add(both);
        }
        res.Add(Blocks.SummaryTable(sch));
        return res;
    }

    /// <summary>Mesi i bashkësisë përgjatë linjës (copat: mesi i shtrirjes; stafat: mesi i vargut).</summary>
    static double MidS(BeamLine ln, RebarSet x)
    {
        double a = x.Curve.Min(c => ln.SOf(c)), b = x.Curve.Max(c => ln.SOf(c));
        return (a + b) / 2 + (x.Count > 1 ? ln.U.Dot(x.Dist.XY) / 2 : 0);
    }

    /// <summary>Plani i vendndodhjes: akset, kolonat dhe trarët e katit; linjat (ose pjesët) e fletës të theksuara.</summary>
    static Drawing KeyPlan(VkProject p, List<BeamLine> all, List<(BeamGroup G, double S0, double S1)> gs, double maxW, double maxH)
    {
        var rep = gs[0].G.Rep;
        var ext = Box.Empty;
        foreach (var g in p.Grids) { ext.Add(g.A); ext.Add(g.B); }
        var lvl = all.Where(l => Math.Abs(l.Z - rep.Z) < 100).ToList();
        foreach (var l in lvl) { ext.Add(l.A + l.U * l.S0); ext.Add(l.A + l.U * l.S1); }
        if (ext.IsEmpty) ext = new Box(0, 0, 1000, 1000);
        double bub = 8;
        int scale = Blocks.KeyScales.FirstOrDefault(sc => ext.W / sc + 2 * bub <= maxW && ext.H / sc + 2 * bub + 10 <= maxH);
        if (scale == 0) scale = Blocks.KeyScales[^1];
        double k = 1.0 / scale;
        var o = ext.Min;
        P2 M(P2 q) => (q - o) * k;
        var d = new Drawing("vendndodhja");
        foreach (var g in p.Grids)
        {
            var a = M(g.A); var b = M(g.B); var u = (b - a).Unit;
            d.L(a - u * 2, b + u * 2, Layers.Grid);
            d.GridBubble(a - u * (2 + 2.6), g.Name, 2.6);
            d.GridBubble(b + u * (2 + 2.6), g.Name, 2.6);
        }
        foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z < rep.Z - 100 && c.P2.Z > rep.Z - 300))
        {
            double hw = Math.Max(c.B * k / 2, 0.6), hh = Math.Max(c.H * k / 2, 0.6);
            var cc = M(c.P2.XY);
            var pts = new List<P2> { cc + new P2(-hw, -hh), cc + new P2(hw, -hh), cc + new P2(hw, hh), cc + new P2(-hw, hh) };
            d.Add(new Hatch(pts, Layers.Concrete));
        }
        foreach (var l in lvl)
        {
            var a = M(l.A + l.U * l.S0); var b = M(l.A + l.U * l.S1);
            var n = (b - a).Unit.Perp * Math.Max(l.Spans.Max(s => s.B) * k / 2, 0.3);
            d.Add(new PLine(new List<P2> { a + n, b + n, b - n, a - n }, true, Layers.Concrete));
        }
        // trarët e fletës (në planin e katit të parë të fletës; ato në të njëjtin vend bashkojnë emrat "T7 / T8")
        var marks = new List<(P2 A, P2 B, List<string> Marks)>();
        foreach (var (g, s0, s1) in gs)
        {
            var l = g.Rep;
            var a = M(l.A + l.U * s0); var b = M(l.A + l.U * s1);
            var same = marks.FindIndex(m => (m.A - a).Len < 1 && (m.B - b).Len < 1);
            if (same >= 0) { if (!marks[same].Marks.Contains(g.Mark)) marks[same].Marks.Add(g.Mark); continue; }
            marks.Add((a, b, new List<string> { g.Mark }));
            var n = (b - a).Unit.Perp * Math.Max(l.Spans.Max(s => s.B) * k / 2, 0.6);
            var pts = new List<P2> { a + n, b + n, b - n, a - n };
            d.Add(new PLine(pts, true, Layers.Highlight));
            d.Add(new Hatch(pts, Layers.Highlight));
        }
        foreach (var (a, b, mk) in marks)
        {
            var u = (b - a).Unit;
            bool vertical = Math.Abs(u.Y) > Math.Abs(u.X);
            // emri pranë mesit të linjës, jashtë akseve (djathtas për vertikalet, sipër për horizontalet)
            var mid = (a + b) / 2 + (vertical ? new P2(2.2, 0) : new P2(0, 2.4));
            d.T(mid, 2.2, string.Join(" / ", mk), Layers.Highlight, vertical ? HA.Left : HA.Center, vertical ? VA.Middle : VA.Bottom, 0, true);
        }
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"VENDNDODHJA – {rep.Level}", $"SH. 1:{scale}", 3.0);
        return d;
    }

    static List<string> Notes(VkProject p, Urim r)
    {
        var i = p.Info;
        int d0 = r.BeamDia.Min();
        return new List<string>
        {
            $"Betoni {i.Concrete ?? "C30/37"}, çeliku {i.Steel}; shtresa mbrojtëse e trarëve {Num.Cm(i.CoverBeam)} cm.",
            $"Copat vazhduese mbulojnë dy akse; poshtë mbivendosen mbi mbështetje, sipër në mes të hapësirës (EC2 8.7.3, α6 = 1.5; sipër lidhje e dobët).",
            "Shtesat sipër shtrihen 0.3·L nga aksi (≥ ankorimi); në skajet kthehen poshtë në kolonë.",
            $"Stafa e parë 5 cm nga faqja e kolonës; zona e dendur ≥ hw (DCM) / 1.5hw (DCH) dhe ≥ ln/4; te mbivendosjet hapi ≤ min(b/4; 10 cm) (EC8 5.6.3).",
            "Stafat të mbyllura me grepa 135° (10Ø), grepat alternojnë.",
            "Hekuri anësor Ø12 kur h ≥ 60 cm; stafat varëse te trarët sekondarë (EC2 9.2.5).",
            $"Gjatësitë në cm; shufrat nga 12 m, Ø{d0}–Ø{r.BeamDia.Max()} për trarët.",
        };
    }
}
