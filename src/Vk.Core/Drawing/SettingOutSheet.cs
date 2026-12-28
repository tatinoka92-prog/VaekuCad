using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// K-KP: plani i piketimit (modeli i Urimit): plani i themelit në 1:100 me akset, zinxhirët dhe kuotat aks–faqe, dhe tabelat e
/// kolonave, mureve, themeleve ose kokave dhe pilotave me largësitë nga akset; koordinatat e pikave P (X/Y bosh për topografin)
/// dhe detaji tipik si lexohen largësitë. Letra më e vogël që i mban të gjitha; ajo që nuk nxë vazhdon te K-KP-02.
/// </summary>
public static class SettingOutSheet
{
    internal const double TW = 124;
    const double Gap = 9, Th = 1.9, Rh = 5.2, Hh = 9;

    /// <summary>Largësitë e një forme nga aksi më i afërt: T0, T1 = faqet sipas +X ose +Y (mm; aksi = 0).</summary>
    public sealed record Offset(string Axis, double T0, double T1)
    {
        /// <summary>Drejtimi pingul me aksin (nga matet).</summary>
        public P2 N { get; init; }
        /// <summary>"20 | 20" (aksi brenda formës), "+130 ÷ +170" ose "−170 ÷ −130" (jashtë saj), në cm.</summary>
        public string Text => T0 <= 5 && T1 >= -5 ? $"{Num.Cm5(Math.Max(0, -T0))} | {Num.Cm5(Math.Max(0, T1))}" : $"{Signed(T0)} ÷ {Signed(T1)}";
        public string Center => Signed((T0 + T1) / 2);
    }

    static string Signed(double mm) => Math.Abs(mm) < 2.5 ? "0" : (mm > 0 ? "+" : "−") + Num.Cm5(Math.Abs(mm));

    /// <summary>
    /// Aksi më i afërt i familjes (vertikale: matet sipas +X; horizontale: sipas +Y) dhe largësitë e formës prej tij. Akset e pjerrëta
    /// dhe harkore maten pingul me aksin te qendra e formës. Null = asnjë aks në këtë drejtim.
    /// </summary>
    public static Offset? Nearest(VkProject p, IReadOnlyList<P2> poly, bool vertical)
    {
        var c = Geo.Centroid(poly);
        (Offset O, double D, bool Covers)? best = null;
        foreach (var g in p.Grids.Where(g => g.Name.Length > 0))
        {
            P2 o, n; bool covers = true;
            if (g.C is { } gc)
            {
                if ((c - gc).Len < 1) continue;
                n = (c - gc).Unit; o = gc + n * (g.A - gc).Len;
            }
            else
            {
                var v = g.B - g.A;
                if (v.Len < 1) continue;
                var t = v.Unit; double s = (c - g.A).Dot(t);
                o = g.A + t * s; n = t.Perp; covers = s > -3000 && s < v.Len + 3000;
            }
            n = n.Canon;
            if (Math.Abs(n.X) >= Math.Abs(n.Y) != vertical) continue;
            double d = Math.Abs((c - o).Dot(n));
            if (best is { } b && (b.Covers && !covers || b.Covers == covers && b.D <= d)) continue;
            var ts = poly.Select(q => (q - o).Dot(n)).ToList();
            best = (new Offset(g.Name, ts.Min(), ts.Max()) { N = n }, d, covers);
        }
        return best?.O;
    }

    // ------------------------------------------------------------------ tabelat

    internal sealed class Table
    {
        public string Title = "", Name = "tabela";
        public string[] Head = Array.Empty<string>();
        public double[] W = Array.Empty<double>();
        public readonly List<List<string>[]> Rows = new();
        public bool LeftLast;
        public void Add(params string[] c)
        {
            var cells = c.Select((t, i) => TitleBlock.Wrap(t.Length == 0 ? "—" : t, W[i] - 2, Th)).ToArray();
            // lista shumë e gjatë e kryqëzimeve vazhdon në rreshta të rinj, që tabela të ndahet në fletë
            for (int k = 0; k == 0 || k < cells[^1].Count; k += 6)
                Rows.Add(cells.Select((l, i) => i == cells.Length - 1 ? l.Skip(k).Take(6).ToList() : k == 0 ? l : new List<string>()).ToArray());
        }
        double H(List<string>[] r) => Math.Max(Rh, r.Max(l => l.Count) * Th * 1.45 + 2.4);

        /// <summary>Sa rreshta nxënë në <paramref name="h"/> nga <paramref name="at"/>; null = asnjë copë e arsyeshme.</summary>
        public (Drawing D, double H, int Next)? Take(int at, double h)
        {
            double y = -6 - Hh; int i = at;
            while (i < Rows.Count && -(y - H(Rows[i])) <= h) y -= H(Rows[i++]);
            if (i == at || i < Rows.Count && i - at < 3) return null;
            var d = new Drawing { Name = Name };
            d.T(new P2(0, 0), 2.8, Title + (at > 0 ? " (vazhdim)" : ""), Layers.Title, HA.Left, VA.Top, 0, true);
            double yy = -6, x = 0;
            for (int q = 0; q < W.Length; q++)
            {
                var hd = Head[q].Split('\n');
                for (int l = 0; l < hd.Length; l++) d.T(new P2(x + W[q] / 2, yy - Hh / 2 + (hd.Length - 1) * 1.4 - l * 2.8), 1.8, hd[l], Layers.Text, HA.Center, VA.Middle, 0, true);
                x += W[q];
            }
            yy -= Hh;
            d.L(new P2(0, yy), new P2(TW, yy), Layers.Table);
            for (int k = at; k < i; k++)
            {
                double rh = H(Rows[k]); x = 0;
                for (int q = 0; q < W.Length; q++)
                {
                    var l = Rows[k][q]; bool left = LeftLast && q == W.Length - 1;
                    for (int n = 0; n < l.Count; n++)
                        d.T(new P2(left ? x + 1 : x + W[q] / 2, yy - rh / 2 + ((l.Count - 1) / 2.0 - n) * Th * 1.45), Th, l[n], Layers.Text, left ? HA.Left : HA.Center, VA.Middle, 0, q == 0);
                    x += W[q];
                }
                yy -= rh;
                d.L(new P2(0, yy), new P2(TW, yy), Layers.Thin);
            }
            d.Rect(new P2(0, yy), new P2(TW, -6), Layers.Table);
            x = 0;
            for (int q = 0; q < W.Length - 1; q++) { x += W[q]; d.L(new P2(x, yy), new P2(x, -6), Layers.Table); }
            return (d, -yy, i);
        }
    }

    internal static double[] Widths(params double[] w) { double rest = TW - w.Sum(); return w.Append(rest).ToArray(); }

    static List<Table> Tables(VkProject p, Urim r, PlanSheet.Floor fl)
    {
        var res = new List<Table>();
        string V(Offset? o) => o?.Text ?? "—";
        string At(P2 c) => GridRef.Label(p, c);
        const string hv = "Nga aksi vertikal\nmajtas | djathtas", hh = "Nga aksi horizontal\nposhtë | lart";

        var cols = new Table { Name = "tabela e kolonave", Title = "PIKETIMI I KOLONAVE (cm)", Head = new[] { "Marka", "b x h", hv, hh, "Copë", "Kryqëzimet" }, W = Widths(13, 21, 26, 28, 9), LeftLast = true };
        foreach (var g in fl.Cuts.Where(c => c.Column && !c.Below).Select(c => (C: c, Size: c.Size + Turn(p, c), X: V(Nearest(p, c.Poly, true)), Y: V(Nearest(p, c.Poly, false))))
                                 .GroupBy(q => (q.C.Mark, q.Size, q.X, q.Y)).OrderBy(g => g.Key.Mark, NaturalComparer.Instance).ThenByDescending(g => g.Count()))
            cols.Add(g.Key.Mark, g.Key.Size, g.Key.X, g.Key.Y, g.Count().ToString(), GridRef.List(g.Select(q => At(q.C.C))));

        var walls = new Table { Name = "tabela e mureve", Title = "PIKETIMI I MUREVE (cm)", Head = new[] { "Muri", "t", "Aksi", "Faqet nga aksi", "Gjatësia", "Nga – deri" }, W = Widths(28, 9, 11, 26, 15) };
        double z = fl.Z;
        foreach (var s in Walls.Build(p, r, pools: false).Stacks.Where(s => s.Base.Z0 <= z + 700).OrderBy(s => s.Mark, NaturalComparer.Instance))
        {
            var st = s.Base; var poly = s.Outline(st);
            bool vert = Math.Abs(s.U.Y) > Math.Abs(s.U.X);
            var side = Nearest(p, poly, vert);
            P2 a = s.At(st.U0, st.Off), b = s.At(st.U1, st.Off);
            if (vert ? a.Y > b.Y : a.X > b.X) (a, b) = (b, a);
            string End(P2 q) => Nearest(p, new[] { q, q + new P2(0.01, 0), q + new P2(0, 0.01) }, !vert) is { } o ? o.Axis + (Math.Abs(o.T0) < 2.5 ? "" : Signed(o.T0)) : "—";
            walls.Add(s.Mark, Num.Cm5(st.T), side?.Axis ?? "—", V(side), Num.Cm5(st.Length), $"{End(a)} ÷ {End(b)}");
        }

        var found = new Table { Name = "tabela e themeleve", Title = "PIKETIMI I THEMELEVE DHE I KOKAVE (cm)", Head = new[] { "Marka", "Përmasat", hv, hh, "Copë", "Kryqëzimet" }, W = Widths(12, 27, 26, 28, 9), LeftLast = true };
        var strips = p.Elements.Where(Footings.IsStrip).Select(e => e.Id).ToHashSet();
        foreach (var g in fl.Slabs.Where(s => s.Kind is SlabKind.Footing or SlabKind.Cap && !strips.Contains(s.Id))
                     .Select(s => (S: s, B: Geo.BoundsOf(s.Outer), X: V(Nearest(p, s.Outer, true)), Y: V(Nearest(p, s.Outer, false))))
                     .GroupBy(q => (q.S.Mark, Size: $"{Num.Cm5(q.B.W)}x{Num.Cm5(q.B.H)}, h={Num.Cm(q.S.H)}", q.X, q.Y)).OrderBy(g => g.Key.Mark, NaturalComparer.Instance).ThenByDescending(g => g.Count()))
            found.Add(g.Key.Mark, g.Key.Size, g.Key.X, g.Key.Y, g.Count().ToString(), GridRef.List(g.Select(q => At(Geo.Centroid(q.S.Outer)))));

        var piles = new Table { Name = "tabela e pilotave", Title = "PIKETIMI I PILOTAVE (qendra, cm)", Head = new[] { "Nr.", "Marka", "Ø", "Aksi\nvertikal", "X nga\naksi", "Aksi\nhorizontal", "Y nga\naksi", "Kreu (m)", "Maja (m)" }, W = Widths(10, 13, 10, 14, 16, 18, 16, 13.5) };
        foreach (var (nr, mark, e) in Numbered(p, fl))
        {
            var c = e.P2.XY; var dot = new[] { c, c + new P2(0.01, 0), c + new P2(0, 0.01) };
            var x = Nearest(p, dot, true); var y = Nearest(p, dot, false);
            piles.Add(nr.ToString(), mark, Num.Cm(e.B), x?.Axis ?? "—", x?.Center ?? "—", y?.Axis ?? "—", y?.Center ?? "—", Num.Level(e.P2.Z), Num.Level(e.P1.Z));
        }
        foreach (var t in new[] { cols, walls, found, piles }) if (t.Rows.Count > 0) res.Add(t);

        var pts = Points(p);
        if (pts.Count > 0)
        {
            var co = new Table { Name = "koordinatat", Title = "KOORDINATAT E PIKAVE (m)", Head = new[] { "Pika", "Akset", "x lokale", "y lokale", "X KRGJSH-2010", "Y KRGJSH-2010" }, W = Widths(11, 20, 21, 21, 25.5) };
            var o = pts[0].At;
            foreach (var q in pts) co.Add(q.Name, q.Axes, Metre(q.At.X - o.X), Metre(q.At.Y - o.Y), " ", " ");
            foreach (var row in co.Rows) { row[4].Clear(); row[5].Clear(); }
            res.Add(co);
        }
        return res;
    }

    /// <summary>Pilotat me numër rendor (në plan dhe në tabelë): rresht pas rreshti nga lart, majtas djathtas.</summary>
    static List<(int Nr, string Mark, Element E)> Numbered(VkProject p, PlanSheet.Floor fl) =>
        p.Elements.Where(PileDesign.IsPile).OrderByDescending(e => Math.Round(e.P2.Y / 500)).ThenBy(e => e.P2.X)
            .Select((e, i) => (i + 1, fl.Piles.Where(q => (q.C - e.P2.XY).Len < 50).Select(q => q.Mark).FirstOrDefault() ?? e.Mark, e)).ToList();

    /// <summary>" ∠30°": kolona e rrotulluar ndaj aksit të saj; bosh kur brinjët janë paralele me aksin (dhe te rrethi).</summary>
    static string Turn(VkProject p, PlanSheet.CutEl c)
    {
        if (c.Poly.Count > 12 || (Nearest(p, c.Poly, true) ?? Nearest(p, c.Poly, false)) is not { } o) return "";
        var e = c.Poly.Select((q, i) => c.Poly[(i + 1) % c.Poly.Count] - q).MaxBy(v => v.Len).Unit;
        double a = Math.Atan2(o.N.Cross(e), o.N.Dot(e)) * 180 / Math.PI;
        a = ((a % 90) + 90) % 90; if (a > 45) a -= 90;
        return Math.Abs(a) < 0.5 ? "" : $" ∠{a:0.#}°";
    }

    static string Metre(double mm) => (mm / 1000).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Pikat e topografit: qoshet e rrjetit ortogonal të akseve dhe qendrat e tufave radiale; P1 = origjina lokale.</summary>
    static List<(string Name, string Axes, P2 At)> Points(VkProject p)
    {
        var res = new List<(string, string, P2)>();
        var (gx, gy) = PlanSheet.OrthoGrids(p);
        void Add(string axes, P2 q) { if (!res.Any(o => (o.Item3 - q).Len < 10)) res.Add(($"P{res.Count + 1}", axes, q)); }
        if (gx.Count > 1 && gy.Count > 1)
        {
            var (x0, x1) = (gx.MinBy(g => g.X), gx.MaxBy(g => g.X)); var (y0, y1) = (gy.MinBy(g => g.Y), gy.MaxBy(g => g.Y));
            foreach (var (x, y) in new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) }) Add($"{y.N}/{x.N}", new P2(x.X, y.Y));
        }
        foreach (var f in PlanSheet.Fans(p)) Add("qendra e harqeve", f.O);
        return res;
    }

    // ------------------------------------------------------------------ detaji

    /// <summary>Detaji tipik 1:20: kolona me kuotat a1 | a2 dhe b1 | b2 nga akset, si lexohen tabelat.</summary>
    static Drawing Detail(VkProject p, PlanSheet.Floor fl)
    {
        var d = new Drawing { Name = "detaji" };
        const double k = 1.0 / 20;
        var c = fl.Cuts.Where(q => q.Column && q.Poly.Count == 4).GroupBy(q => q.Size).OrderByDescending(g => g.Count()).FirstOrDefault()?.First();
        var b = c is null ? new Box(0, 0, 400, 400) : Geo.BoundsOf(c.Poly);
        double w = Math.Min(b.W, 900) * k, h = Math.Min(b.H, 900) * k, ax = w * 0.4, ay = h * 0.4;
        d.T(new P2(0, 0), 2.8, "SI LEXOHEN LARGËSITË (SH. 1:20)", Layers.Title, HA.Left, VA.Top, 0, true);
        var o = new P2(30, -20 - h);
        var poly = new[] { o, o + new P2(w, 0), o + new P2(w, h), o + new P2(0, h) };
        d.Add(new Hatch(poly, Layers.PlanCut)); d.Add(new PLine(poly, true, Layers.Concrete));
        d.L(o + new P2(ax, -10), o + new P2(ax, h + 6), Layers.PlanGrid); d.L(o + new P2(-10, ay), o + new P2(w + 6, ay), Layers.PlanGrid);
        Stadium.Draw(d, o + new P2(ax, h + 8.6), "1", 2.2, Layers.Text, 0, true, 7); Stadium.Draw(d, o + new P2(w + 9.6, ay), "A", 2.2, Layers.Text, 0, true, 7);
        void Dm(P2 q0, P2 q1, double off, string t) => d.Add(new Dim(q0, q1, off, 20, Layers.Dim, t));
        Dm(o, o + new P2(ax, 0), -6, "a1"); Dm(o + new P2(ax, 0), o + new P2(w, 0), -6, "a2");
        Dm(o, o + new P2(0, ay), 6, "b1"); Dm(o + new P2(0, ay), o + new P2(0, h), 6, "b2");
        double tx = o.X + w + 20, y = -9;
        foreach (var t in new[]
        {
            "a1 | a2 = nga aksi vertikal: faqja majtas | faqja djathtas.", "b1 | b2 = nga aksi horizontal: faqja poshtë | faqja lart.",
            "+130 ÷ +170 = të dyja faqet në të njëjtën anë të aksit; + djathtas ose lart, − majtas ose poshtë.",
            "Nga – deri te muret: 1+15 = 15 cm pas aksit 1.",
        })
        {
            foreach (var ln in TitleBlock.Wrap(t, TW - tx, Th)) { d.T(new P2(tx, y), Th, ln, Layers.Text, HA.Left, VA.Top); y -= Th * 1.45; }
            y -= 1;
        }
        return d;
    }

    // ------------------------------------------------------------------ fletët

    /// <summary>Një kolonë e lirë e fletës.</summary>
    sealed record Slot(double X, double Top, double Bottom);

    /// <summary>I vendos tabelat një nga një te kolonat; kthen sa u vendosën (tabela, rreshti).</summary>
    static (int T, int Row) Flow(List<Table> tb, Drawing? last, (int T, int Row) at, List<Slot> slots, Drawing into, out bool lastDone)
    {
        lastDone = last is null;
        var (t, row) = at;
        foreach (var s in slots)
        {
            double y = s.Top;
            while (t < tb.Count)
            {
                if (tb[t].Take(row, y - s.Bottom) is not { } q) break;
                into.Add(q.D, new P2(s.X, y));
                y -= q.H + Gap; row = q.Next;
                if (row >= tb[t].Rows.Count) { t++; row = 0; }
            }
            if (t >= tb.Count && last is not null && !lastDone && y - s.Bottom >= last.Extents.H) { into.Add(last, new P2(s.X, y)); lastDone = true; }
            if (t >= tb.Count && lastDone) break;
        }
        return (t, row);
    }

    public static List<Sheet> All(VkProject p, Urim r, Func<string> nextCode, SheetOptions? opt = null)
    {
        var floors = PlanSheet.Floors(p, r);
        var fl = floors.FirstOrDefault(f => f.Lowest) ?? floors.FirstOrDefault();
        if (fl is null || !fl.Cuts.Any(c => !c.Below) && fl.Piles.Count == 0) return new();
        // baza e K-SP: vetëm ç'i duhet topografit (aks–faqe, kolonat, muret, pilotat, zinxhirët, akset)
        var notes = new PlanNotes { Off = { PlanNotes.Beam, PlanNotes.Slab, PlanNotes.Opening, PlanNotes.Stair, PlanNotes.Ramp, PlanNotes.Head, PlanNotes.Pile, PlanNotes.Span, PlanNotes.Joist } };
        string title = $"PLANI I PIKETIMIT NË KUOTËN {Num.Level(fl.Z)} m ({(fl.Levels.Count > 0 ? fl.Levels[0].Name : "THEMELI")})";
        var tables = Tables(p, r, fl); var detail = Detail(p, fl);
        var text = Notes(p, fl);
        List<Sheet>? best = null; string? warn = null;
        var own = opt?.For("K-KP").Format;
        var scales = PlanSheet.Scales.Where(s => s >= r.PlanScale).DefaultIfEmpty(r.PlanScale).ToList();
        foreach (int sc in scales)
        {
            var plan = PlanSheet.View(p, fl, sc, r, null, out _, title: title, notes: notes);
            var busy = Busy(plan);
            var piles = Numbered(p, fl).Select(q => (At: q.E.P2.XY * (1.0 / sc), R: q.E.B / 2 / sc, Nr: q.Nr.ToString())).ToList();
            foreach (var q in piles) Number(plan, q.At, q.R, q.Nr, busy);
            // emri i pikës del edhe jashtë rrethit të pilotave
            busy.AddRange(piles.Select(q => new Box(q.At.X - q.R, q.At.Y - q.R, q.At.X + q.R, q.At.Y + q.R)));
            foreach (var q in Points(p)) Mark(plan, q.At * (1.0 / sc), q.Name, busy);
            var pe = plan.Extents;
            bool Fits(SheetFormat f) => pe.W <= f.Area.W && pe.H <= f.Area.H && TitleBlock.NotesFit(f, text);
            // formati i zgjedhur me dorë vlen kur plani 1:100 nxë në të; përndryshe zgjidhet vetë dhe thuhet
            if (own is not null && !Fits(own) && opt is { MustFit: true } && sc != scales[^1]) continue;
            if (own is not null && !Fits(own)) { warn = $"plani i piketimit 1:{sc} nuk nxë në {own.Name}: formati u zgjodh vetë."; own = null; }
            foreach (var f in own is not null ? new[] { own } : Formats.HOR.Where(Fits))
            {
                var sheets = Layout(f, plan, sc, tables, detail);
                if (best is null || Paper(sheets) < Paper(best) - 1) best = sheets;
            }
            if (best is not null) break;
        }
        if (best is null) return new();
        for (int i = 0; i < best.Count; i++)
        {
            var s = best[i];
            s.Code = nextCode(); s.Key = $"PIKETIMI {i + 1}";
            s.Title = i == 0 ? title : "PIKETIMI: TABELAT" + (best.Count > 2 ? $" ({i}/{best.Count - 1})" : "");
            if (i == 0) s.Notes.AddRange(text);
            if (i == 0 && warn is not null) s.Warnings.Add(warn);
            opt?.Apply(s, p, r);
        }
        return best;
    }

    /// <summary>Letra gjithsej; me letër pothuaj të njëjtë, një fletë e mbushur para dy fletëve gjysmë bosh.</summary>
    static double Paper(List<Sheet> s) => s.Sum(x => x.Format.W * x.Format.H) * (1 + 0.15 * (s.Count - 1));

    internal static List<Sheet> Layout(SheetFormat f, Drawing plan, int sc, List<Table> tb, Drawing? detail)
    {
        var a = f.Area; var pe = plan.Extents;
        // djathtas planit: kolona sa lartësia e fletës; poshtë planit: kolona në hapësirën e mbetur
        int nr = (int)Math.Floor((a.W - pe.W) / (TW + Gap) + 1e-6);
        double hb = a.H - pe.H - Gap;
        int nb = hb >= 30 ? (int)Math.Floor((a.W - nr * (TW + Gap) + Gap) / (TW + Gap) + 1e-6) : 0;
        var slots = new List<Slot>();
        double wl = a.W - nr * (TW + Gap);          // pjesa e planit
        for (int i = 0; i < nr; i++) slots.Add(new Slot(a.MaxX - (nr - i) * (TW + Gap) + Gap, a.MaxY, a.MinY));
        double bg = nb > 1 ? Math.Min(24, (wl - nb * TW) / (nb - 1)) : 0;
        for (int i = 0; i < nb; i++) slots.Add(new Slot(a.MinX + i * (TW + bg), a.MinY + hb, a.MinY));
        var first = new Sheet { Format = f, Content = new Drawing { Blocks = true } };
        var at = Flow(tb, detail, (0, 0), slots, first.Content, out bool done);
        first.Scales = done && detail is not null ? $"1:{sc}, 1:20" : $"1:{sc}";
        // plani: në mes të pjesës së vet; lart kur ka tabela poshtë
        bool under = first.Content.Items.Count > 0 && first.Content.Extents.MinX < a.MinX + wl - 1 && nb > 0 && slots.Skip(nr).Any(s => first.Content.Items.OfType<Text>().Any(t => Math.Abs(t.At.X - s.X) < 0.1));
        plan.Name = "plani";
        first.Content.Add(plan, new P2(a.MinX + Math.Max(0, (wl - pe.W) / 2) - pe.MinX, (under ? a.MaxY : (a.MaxY + a.MinY + pe.H) / 2) - pe.MaxY));
        var res = new List<Sheet> { first };
        // detaji është ndihmë: nuk hap fletë të re vetëm për të
        while (at.T < tb.Count)
        {
            Sheet? nxt = null; (int, int) after = at; bool d1 = false;
            foreach (var g in new[] { Formats.A3, Formats.A2H, Formats.A1 })
            {
                var ga = g.Area;
                int n = Math.Max(1, (int)Math.Floor((ga.W + Gap) / (TW + Gap) + 1e-6));
                double gx = n > 1 ? (ga.W - n * TW) / (n - 1) : 0;
                var s = new Sheet { Format = g, Scales = "—", Content = new Drawing { Blocks = true } };
                after = Flow(tb, done ? null : detail, at, Enumerable.Range(0, n).Select(i => new Slot(ga.MinX + i * (TW + gx), ga.MaxY, ga.MinY)).ToList(), s.Content, out d1);
                nxt = s;
                if (after.Item1 >= tb.Count && d1) break;
            }
            if (after == at) break;
            if (d1 && !done) nxt!.Scales = "1:20";
            res.Add(nxt!); at = after; done = d1;
        }
        return res;
    }

    /// <summary>Kutitë e zëna të planit: tekstet, kuotat dhe elementet e prera.</summary>
    static List<Box> Busy(Drawing d)
    {
        var res = new List<Box>();
        foreach (var it in d.Items)
            if (it is Text or Hatch { Layer: Layers.PlanCut or Layers.PlanMask }) { var b = Box.Empty; it.Extend(ref b); res.Add(b); }
            else if (it is Dim m)
            {
                var b = m.TextBox; b.Add(b.Min - m.Up * 0.6); b.Add(b.Max - m.Up * 0.6);
                res.Add(b);
            }
        return res;
    }

    static void Put(Drawing d, IEnumerable<P2> cands, double h, string s, string layer, List<Box> busy)
    {
        double w = TextMetrics.Width(s, h, true);
        Box At(P2 c) => new(c.X - w / 2, c.Y - h / 2, c.X + w / 2, c.Y + h / 2);
        var list = cands.ToList();
        var pick = list.FirstOrDefault(c => !busy.Any(b => b.Overlaps(At(c), 0.3)), list[0]);
        d.T(pick, h, s, layer, HA.Center, VA.Middle, 0, true);
        busy.Add(At(pick));
    }

    /// <summary>Pika e topografit: rrethi me kryq dhe emri në një vend të lirë rreth tij.</summary>
    static void Mark(Drawing d, P2 at, string name, List<Box> busy)
    {
        d.Add(new Circle(at, 1.6, Layers.Title));
        d.L(at - new P2(2.4, 0), at + new P2(2.4, 0), Layers.Title); d.L(at - new P2(0, 2.4), at + new P2(0, 2.4), Layers.Title);
        Put(d, from q in new[] { 5.0, 7, 9, 12, 15 } from a in new[] { 225, 135, 315, 45, 200, 340, 160, 20, 250, 290 }
               select at + new P2(Math.Cos(a * Math.PI / 180), Math.Sin(a * Math.PI / 180)) * q, 2.4, name, Layers.Title, busy);
    }

    /// <summary>Numri rendor i pilotës: brenda rrethit, ose menjëherë jashtë tij kur sipër është kolona.</summary>
    static void Number(Drawing d, P2 at, double rr, string nr, List<Box> busy) =>
        Put(d, from q in new[] { Math.Min(rr * 0.5, 1.7), rr + 1.8, rr + 3.2 } from a in new[] { 45, 135, 225, 315, 90, 270, 0, 180 }
               select at + new P2(Math.Cos(a * Math.PI / 180), Math.Sin(a * Math.PI / 180)) * q, 1.8, nr, Layers.Text, busy);

    static List<string> Notes(VkProject p, PlanSheet.Floor fl)
    {
        var res = new List<string>
        {
            "Piketimi bëhet nga akset. Përmasat dhe largësitë janë në cm, kuotat dhe koordinatat në m.",
            "\"20 | 30\" = faqja 20 cm majtas (poshtë) dhe 30 cm djathtas (lart) aksit; \"+130 ÷ +170\" = të dyja faqet djathtas (lart) aksit; \"1+15\" = 15 cm pas aksit 1.",
            "Topografi vendos pikat P në sistemin KRGJSH-2010, shkruan X dhe Y në tabelë dhe kontrollon diagonalet ndërmjet tyre.",
            "Tolerancat: akset dhe faqet e elementeve ±1 cm; kuotat ±1 cm.",
            "Para betonimit të themelit kontrollohen fitilat e kolonave dhe të mureve sipas kësaj flete dhe fletëve të tyre të armimit.",
            "Çdo mospërputhje me projektin arkitektonik ose me kufirin e pronës i tregohet projektuesit para gërmimit.",
        };
        if (fl.Piles.Count > 0) res.Insert(4, "Pilotat: piketohet qendra (numri në plan = Nr. në tabelë); pas shpimit dhe pas prerjes së kokës matet zhvendosja e vërtetë dhe i dërgohet projektuesit.");
        if (p.Elements.Any(Footings.IsStrip)) res.Add("Themelet shirit ndjekin muret e tyre (përmasat te fletët K-TH).");
        return res;
    }
}
