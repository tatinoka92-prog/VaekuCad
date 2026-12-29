using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

public sealed partial class BeamBench
{
    // njësitë e pamjeve: shkrimi ka madhësi të njëjtë në çdo zmadhim, trau shkallëzohet sipas gjerësisë së dritares
    const double Th = 3.0, Ts = 2.5, RowH = 7.0;

    /// <summary>Si kthehen koordinatat e traut (s, zr) në njësitë e pamjes në lartësi.</summary>
    public sealed record BenchMap(double S0, double S1, double W, double K, double Ky, double Bottom)
    {
        public double X(double s) => (s - S0) * K;
        public double S(double x) => S0 + x / K;
        public double Y(BeamSpan sp, double zr) => (sp.Off + zr) * Ky;
    }
    /// <summary>Kapje në pamje: lloji (skaji0, skaji1, mesi, kufi, prerje), numri dhe vendi.</summary>
    public readonly record struct BenchGrip(string Kind, int I, P2 At);

    double _s0, _s1;
    /// <summary>Sa e traut duket: gjithë segmenti me pak nga fqinjët.</summary>
    public void FitSpan()
    {
        var sp = Sp; double stub = Math.Clamp(0.14 * sp.L, 500, 1100); _s0 = Math.Max(Ln.S0 - 150, sp.S0 - stub); _s1 = Math.Min(Ln.S1 + 150, sp.S1 + stub);
    }
    public void FitAll() { _s0 = Ln.S0 - 200; _s1 = Ln.S1 + 200; }
    public (double S0, double S1) Shown => (_s0, _s1);
    public void ZoomAt(double s, double f)
    {
        double w = Math.Clamp((_s1 - _s0) / f, 800, Ln.Length + 600), t = (s - _s0) / (_s1 - _s0); _s0 = s - t * w; _s1 = _s0 + w; Clip();
    }
    public void Pan(double ds) { _s0 += ds; _s1 += ds; Clip(); }
    void Clip() { double lo = Ln.S0 - 300, hi = Ln.S1 + 300, w = _s1 - _s0; if (w > hi - lo) (_s0, _s1) = ((lo + hi - w) / 2, (lo + hi + w) / 2); else if (_s0 < lo) (_s0, _s1) = (lo, lo + w); else if (_s1 > hi) (_s0, _s1) = (hi - w, hi); }

    // ================================================================== shiriti i gjithë traut

    /// <summary>Gjithë trau me segmentet e tij, që zgjidhen me klik (Note "hapesira|i").</summary>
    public Sheet Strip(double w)
    {
        var d = new Sheet("shiriti"); double k = w / Math.Max(1, Ln.S1 - Ln.S0 + 300); double X(double s) => (s - Ln.S0 + 150) * k; const double h = 7;
        foreach (var sp in Ln.Spans)
        {
            bool on = sp.I == _span; double a = X(sp.S0), b = X(sp.S1); var box = new[] { new P2(a, 0), new P2(b, 0), new P2(b, h), new P2(a, h) }; string note = $"hapesira|{sp.I}";
            d.Add(new Hatch(box, on ? Layers.Spot : Layers.Conc) { Note = note }); d.Add(new PLine(box, true, on ? Layers.Rebar : Layers.Soft) { Note = note });
            foreach (double y in new[] { 1.6, h - 1.6 }) d.Add(new Line(new P2(a + 0.6, y), new P2(b - 0.6, y), on ? Layers.Rebar : Layers.Hoops));
            var st = Check(sp.I).Status; string t = sp.Label(Mark), lay = on ? Layers.Rebar : Layers.Text; double tw = TextMetrics.Width(t, Ts, on), cx = (a + b) / 2; bool room = tw + 4 < b - a;
            if (room) d.Add(new Text(new P2(cx - 1.8, -4.6), Ts, t, lay, HA.Center, VA.Middle, 0, on) { Note = note });
            d.Add(new Circle(new P2(room ? cx + tw / 2 + 0.8 : cx, -4.6), 1.0, st == Status.Fail ? Layers.Bad : HandSpan(sp.I) ? Layers.Live : st == Status.Ok ? Layers.Good : Layers.Soft, true) { Note = note });
        }
        double last = -99;
        foreach (var z in Ln.Supports)
        {
            if (z.Kind == SupportKind.Knee) { d.Add(new Line(new P2(X(z.S), 0), new P2(X(z.S), h), Layers.ConcEdge)); continue; }
            double a = X(z.Lo), b = X(z.Hi), c = (a + b) / 2; if (b - a < 1.6) (a, b) = (c - 0.8, c + 0.8); var box = new[] { new P2(a, -1.6), new P2(b, -1.6), new P2(b, h + 1.6), new P2(a, h + 1.6) };
            d.Add(new Hatch(box, Layers.Cut)); d.Add(new PLine(box, true, Layers.ConcEdge)); if (z.Grid.Length == 0 || c - last < 6.4) continue; last = c;
            Bubble(d, new P2(c, h + 5.4), z.Grid, 3.0, Layers.ConcEdge, Layers.Text);
        }
        return d;
    }
    static void Bubble(Sheet d, P2 c, string t, double r, string ring, string text, string? note = null, bool bold = false)
    {
        d.Add(new Circle(c, r, Layers.White, true) { Note = note }); d.Add(new Circle(c, r, ring) { Note = note });
        double h = Math.Min(r * 0.95, r * 1.55 / Math.Max(1, TextMetrics.Width(t, 1, bold))); d.Add(new Text(c, h, t, text, HA.Center, VA.Middle, 0, bold) { Note = note });
    }

    // ================================================================== pamja në lartësi

    /// <summary>Diagrama As poshtë pamjes.</summary>
    public bool ShowDiagram { get; set; } = true;

    /// <summary>
    /// Segmenti në lartësi: trau me shufrat dhe stafat brenda, shufrat e nxjerra sipër dhe poshtë me numër, zonat e stafave, prerjet dhe
    /// diagrama e As. Çdo pjesë mban <see cref="Prim.Note"/> që klikimi ta njohë.
    /// </summary>
    public Sheet Elevation(double w, out BenchMap map)
    {
        var d = new Sheet("pamja"); var sp0 = Sp; double k = w / (_s1 - _s0); double hMax = Ln.Hmax, ky = Math.Clamp(17 / hMax, k, 1.7 * k); var m = map = new BenchMap(_s0, _s1, w, k, ky, 0);
        double X(double s) => m.X(s); double Cx(double x) => Math.Clamp(x, 0, w); var vis = Ln.Spans.Where(q => q.S1 > _s0 && q.S0 < _s1).ToList();
        double yb = vis.Min(q => (q.Off - q.H) * ky), yt = 0;
        const double stub = 6.5;
        // ---- betoni: segmenti i zgjedhur i çelët, fqinjët gri
        foreach (var sp in vis)
        {
            double a = Cx(X(sp.Left is { Kind: SupportKind.Column or SupportKind.Wall } ? sp.Face0 : sp.S0)), b = Cx(X(sp.Right is { Kind: SupportKind.Column or SupportKind.Wall } ? sp.Face1 : sp.S1)), t = sp.Off * ky, u = (sp.Off - sp.H) * ky;
            var box = new[] { new P2(a, u), new P2(b, u), new P2(b, t), new P2(a, t) }; d.Add(new Hatch(box, sp.I == _span ? Layers.Conc : Layers.ConcreteFill) { Note = $"hapesira|{sp.I}" });
            d.Add(new Line(box[0], box[1], Layers.ConcEdge)); d.Add(new Line(box[3], box[2], Layers.ConcEdge));
            if (sp.Left is null && X(sp.S0) >= 0) d.Add(new Line(box[0], box[3], Layers.ConcEdge)); if (sp.Right is null && X(sp.S1) <= w) d.Add(new Line(box[1], box[2], Layers.ConcEdge));
        }
        foreach (double x in new[] { 0.0, w })
        {
            double s = m.S(x); if (s < Ln.S0 || s > Ln.S1) continue; var sp = Ln.SpanAt(s); double t = sp.Off * ky, u = (sp.Off - sp.H) * ky, c = (t + u) / 2;
            d.Add(new PLine(new[] { new P2(x, u - 2), new P2(x, c - 1.6), new P2(x - 1.4, c - 0.7), new P2(x + 1.4, c + 0.7), new P2(x, c + 1.6), new P2(x, t + 2) }, false, Layers.ConcEdge));
        }
        foreach (var z in Ln.Supports.Where(z => z.Hi > _s0 && z.Lo < _s1 && z.Kind != SupportKind.Knee))
        {
            double a = Cx(X(z.Lo)), b = Cx(X(z.Hi)); var near = Ln.Spans.Where(q => q.Left == z || q.Right == z).ToList(); double t = near.Select(q => q.Off).DefaultIfEmpty(0).Max() * ky, u = near.Select(q => (q.Off - q.H) * ky).DefaultIfEmpty(yb).Min(); bool beam = z.Kind == SupportKind.Beam;
            var box = beam ? new[] { new P2(a, u), new P2(b, u), new P2(b, t), new P2(a, t) } : new[] { new P2(a, u - stub), new P2(b, u - stub), new P2(b, t + stub), new P2(a, t + stub) };
            d.Add(new Hatch(box, Layers.Cut)); d.Add(new PLine(box, true, Layers.ConcEdge)); if (beam) { d.Add(new Line(box[0], box[2], Layers.Soft)); d.Add(new Line(box[1], box[3], Layers.Soft)); }
        }
        foreach (var z in Ln.Planted.Where(z => z.S1 > _s0 && z.S0 < _s1))
        {
            double a = Cx(X(z.S0)), b = Cx(X(z.S1)), t = Ln.SpanAt(z.S).Off * ky; var box = new[] { new P2(a, t), new P2(b, t), new P2(b, t + stub), new P2(a, t + stub) };
            d.Add(new Hatch(box, Layers.Cut)); d.Add(new PLine(box, true, Layers.ConcEdge)); bool fit = TextMetrics.Width(z.Label, Ts) + 1 < b - a; d.Add(new Text(new P2(fit ? (a + b) / 2 : b + 1, t + stub / 2), Ts, z.Label, Layers.Text, fit ? HA.Center : HA.Left, VA.Middle));
        }
        // ---- stafat brenda traut
        foreach (var sp in vis)
        {
            var at = Ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && BeamHand.Of(x) == sp.I).SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(i => Ln.SOf(x.Curve[0] + x.Offset(i)))).Select(s => Math.Round(s)).Distinct();
            foreach (double s in at.Where(s => s > _s0 && s < _s1))
            {
                bool on = sp.I == _span && Zone is { } zz && ZoneAt(s) == zz; double x = X(s);
                d.Add(new Line(new P2(x, (sp.Off - sp.H + Cover) * ky), new P2(x, (sp.Off - Cover) * ky), on ? Layers.Live : Layers.Hoops) { Note = sp.I == _span ? $"zona|{ZoneAt(s)}" : $"hapesira|{sp.I}" });
            }
        }
        // ---- shufrat në vendin e tyre
        foreach (var b in Bars)
        {
            var q = Trim(b.Data, _s0, _s1); if (q.Count < 2) continue; bool on = b.Id == Bar;
            d.Add(new PLine(q.Select(p => new P2(X(p.S), p.Y * ky)).ToList(), false, on ? Layers.Live : b.Face == BarFace.Side ? Layers.Hoops : Layers.Rebar, on ? 0.9 : 0) { Note = $"shufra|{b.Id}" });
        }
        // ---- shufrat e nxjerra: rreshta sipër dhe poshtë
        double up = Rows(d, m, Bars.Where(b => b.Face == BarFace.Top), yt + stub + 3.5, +1, w), chain = yb - stub - 1.5;
        Zones(d, m, chain); double down = Rows(d, m, Bars.Where(b => b.Face != BarFace.Top), chain - (_zoneRows > 1 ? 16.2 : 13.2), -1, w);
        // ---- prerjet
        for (int i = 0; i < _cuts.Length; i++)
        {
            double x = X(_cuts[i]); if (x < 1 || x > w - 1) continue; double t = Sp.Off * ky, u = (Sp.Off - Sp.H) * ky; string note = $"prerja|{i}";
            d.Add(new PLine(new[] { new P2(x, t + 1.2), new P2(x, t + 4.2) }, false, Layers.Rebar, 0.7) { Note = note }); d.Add(new PLine(new[] { new P2(x, u - 1.2), new P2(x, u - 4.2) }, false, Layers.Rebar, 0.7) { Note = note });
            d.Add(new Text(new P2(x + 1.1, t + 3.0), Ts, $"{i + 1}", Layers.Rebar, HA.Left, VA.Middle, 0, true) { Note = note });
        }
        // ---- akset dhe kuota aks–aks
        up += DrawDims(d, m, up + 0.8, +1, w); down -= DrawDims(d, m, down - 5.0, -1, w); double yd = down - 5.8, ya = up + 6.5;
        foreach (var z in Ln.Supports.Where(z => z.S > _s0 && z.S < _s1 && z.Kind != SupportKind.Knee))
        {
            double x = X(z.S); d.Add(new Line(new P2(x, yd - 1), new P2(x, ya - 3.2), Layers.Grid)); if (z.Grid.Length > 0) Bubble(d, new P2(x, ya), z.Grid, 3.2, Layers.ConcEdge, Layers.Text);
        }
        foreach (var sp in vis) Chain(d, new[] { sp.S0, sp.S1 }, m, yd, sp.I == _span, w);
        double end = yd - 3;
        if (ShowDiagram) end = Diagram(d, m, end - 2, w);
        map = m with { Bottom = end }; return d;
    }

    /// <summary>Vija e shufrës (s, Y) e prerë te kufijtë e pamjes.</summary>
    List<(double S, double Y)> Trim(HandBar b, double lo, double hi)
    {
        var q = BeamHand.Path(Ln, b); var res = new List<(double, double)>();
        for (int i = 1; i < q.Count; i++)
        {
            var (a, c) = (q[i - 1], q[i]); double ds = c.S - a.S; double t0 = 0, t1 = 1;
            if (Math.Abs(ds) < 1e-6) { if (a.S < lo || a.S > hi) continue; }
            else { double u = (lo - a.S) / ds, v = (hi - a.S) / ds; if (u > v) (u, v) = (v, u); t0 = Math.Max(0, u); t1 = Math.Min(1, v); if (t1 - t0 < 1e-6) continue; }
            (double, double) At(double t) => (a.S + ds * t, a.Y + (c.Y - a.Y) * t); if (res.Count == 0) res.Add(At(t0)); res.Add(At(t1));
        }
        return res;
    }

    /// <summary>Pjesa më e gjatë e shufrës (aty rri shkrimi).</summary>
    (double, double) LongPart(HandBar b)
    {
        var q = b.Pts.Select(x => BeamHand.Place(Ln, x)).ToList(); int li = MainAt(q); return (Math.Min(q[li - 1].S, q[li].S), Math.Max(q[li - 1].S, q[li].S));
    }

    static double YAt(List<(double S, double Y)> q, double s)
    {
        for (int i = 1; i < q.Count; i++) { double a = Math.Min(q[i - 1].S, q[i].S), c = Math.Max(q[i - 1].S, q[i].S); if (c - a < 1 || s < a || s > c) continue; return q[i - 1].Y + (q[i].Y - q[i - 1].Y) * (s - q[i - 1].S) / (q[i].S - q[i - 1].S); } return q[0].Y;
    }

    readonly Dictionary<string, double> _rowY = new();
    /// <summary>Shufrat e nxjerra jashtë traut, secila në rresht të lirë; kthen fundin e rreshtave.</summary>
    double Rows(Sheet d, BenchMap m, IEnumerable<BenchBar> bars, double y0, int dir, double w)
    {
        var rows = new List<List<(double A, double B)>>(); var sp = Sp; var extra = new List<double>(); var items = new List<(BenchBar B, int R, List<P2> Line, double Tx, double Over, string T, string Lay, bool Mine, bool On)>();
        foreach (var b in bars.Where(b => b.S1 > _s0 + 30 && b.S0 < _s1 - 30).OrderBy(b => b.Face == BarFace.Side ? 1 : 0).ThenBy(b => b.Data.Part is BeamPart.TopExtra or BeamPart.BotExtra ? 1 : 0).ThenBy(b => b.Layer).ThenBy(b => b.S0).ThenByDescending(b => b.Length))
        {
            bool mine = b.S1 > sp.Face0 + 1 && b.S0 < sp.Face1 - 1, on = b.Id == Bar; double x0 = Math.Max(0, m.X(b.S0)), x1 = Math.Min(w, m.X(b.S1));
            string t = $"{b.Text} · L={Num.Cm(b.Length)}" + (b.Face == BarFace.Side ? " · anash" : BeamPart.IsFit(b.Data.Part) ? " · montim te stafat" : b.S0 < sp.Face0 && b.S1 > sp.Face1 && b.Data.Part is not (BeamPart.TopExtra or BeamPart.BotExtra) ? " · e vazhdueshme" : "") + (b.Layer > 1 ? $" · shtresa {b.Layer}" : ""); if (!mine) t = b.Text;
            var (l0, l1) = LongPart(b.Data); double u0 = Math.Clamp(m.X(l0), x0, x1), u1 = Math.Clamp(m.X(l1), x0, x1); if (u1 - u0 < 12) (u0, u1) = (x0, x1);
            double tw = TextMetrics.Width(t, Ts, on) + 7.4, c = Math.Clamp((u0 + u1) / 2, Math.Min(tw / 2, w / 2), Math.Max(w - tw / 2, w / 2)), a = Math.Min(x0, c - tw / 2) - 1.5, e = Math.Max(x1, c + tw / 2) + 1.5;
            int r = 0; while (r < rows.Count && rows[r].Any(q => q.A < e && q.B > a)) r++; if (r == rows.Count) rows.Add(new()); rows[r].Add((a, e));
            string lay = on ? Layers.Live : mine ? Layers.Rebar : Layers.Soft; var path = BeamHand.Path(Ln, b.Data); double ref0 = YAt(path, (l0 + l1) / 2);
            var line = Trim(b.Data, _s0, _s1).Select(q => new P2(m.X(q.S), Math.Clamp((q.Y - ref0) * m.Ky, -2.6, 2.6))).ToList(); if (line.Count < 2) continue;
            // shkrimi del mbi vijën edhe kur shufra kthehet lart aty ku rri ai (U, e përthyer)
            double tx = c - tw / 2, over = 0; for (int i = 1; i < line.Count; i++) if (Math.Max(line[i - 1].X, line[i].X) > tx + 0.5 && Math.Min(line[i - 1].X, line[i].X) < tx + tw - 0.5) over = Math.Max(over, Math.Max(line[i - 1].Y, line[i].Y));
            items.Add((b, r, line, tx, over, t, lay, mine, on)); while (extra.Count <= r) extra.Add(0); extra[r] = Math.Max(extra[r], over);
        }
        // rreshtat sipër numërohen nga trau lart, poshtë nga trau poshtë; rreshti me shkrim të ngritur zë më shumë vend
        double At(int r) => y0 + dir * r * RowH + dir * extra.Take(dir > 0 ? r : r + 1).Sum();
        foreach (var (b, r, line, tx, over, t, lay, mine, on) in items)
        {
            double y = _rowY[b.Id] = At(r); string note = $"shufra|{b.Id}"; d.Add(new PLine(line.Select(p => new P2(p.X, p.Y + y)).ToList(), false, lay, on ? 1.1 : 0) { Note = note });
            Bubble(d, new P2(tx + 2.4, y + over + 3.0), b.Nr, 2.2, lay, lay, note, true);
            d.Add(new Text(new P2(tx + 5.6, y + over + 1.6), Ts, t, on ? Layers.Live : mine ? Layers.Text : Layers.SoftText, HA.Left, VA.Bottom, 0, on) { Note = note });
        }
        return At(Math.Max(0, rows.Count - 1)) + (dir > 0 ? 5.4 + extra.LastOrDefault() : 0);
    }

    int _zoneRows = 1;
    /// <summary>Zonat e stafave të segmentit: kufijtë me kapje, gjatësitë dhe "Ø8/10 · 4 këmbë".</summary>
    void Zones(Sheet d, BenchMap m, double y)
    {
        var st = Stirrups(); var b = Borders(); var at = new List<double> { Sp.Face0 }; for (int i = 1; i + 1 < b.Count; i++) at.Add(b[i]); at.Add(Sp.Face1);
        for (int i = 1; i + 1 < at.Count; i++) { double x = m.X(at[i]); if (x < 0 || x > m.W) continue; d.Add(new Line(new P2(x, y), new P2(x, Sp.Off * m.Ky + 2.5), Layers.LiveDash) { Note = $"kufi|{i - 1}" }); }
        Chain(d, at.ToArray(), m, y - 2.5, true, m.W); double last = double.NegativeInfinity; bool second = false; _zoneRows = 1;
        for (int i = 0; i < st.Zones.Count; i++)
        {
            double x0 = Math.Max(0, m.X(at[i])), x1 = Math.Min(m.W, m.X(at[i + 1])); if (x1 - x0 < 0.5) continue; var z = st.Zones[i]; int legs = Legs(z); string full = $"Ø{z.Dia}/{Num.Cm(z.S)} · {legs} këmbë", t = TextMetrics.Width(full, Ts, Zone == i) + 1 < x1 - x0 ? full : $"Ø{z.Dia}/{Num.Cm(z.S)}";
            double c = (x0 + x1) / 2, tw = TextMetrics.Width(t, Ts, Zone == i); second = c - tw / 2 < last + 1 && !second; last = c + tw / 2; if (second) _zoneRows = 2;
            d.Add(new Text(new P2(c, y - 4.2 - (second ? 3.0 : 0)), Ts, t, Zone == i ? Layers.Live : Layers.Text, HA.Center, VA.Top, 0, Zone == i) { Note = $"zona|{i}" });
        }
    }

    static void Chain(Sheet d, double[] at, BenchMap m, double y, bool on, double w)
    {
        string lay = on ? Layers.Text : Layers.SoftText, ln = on ? Layers.Dim : Layers.Soft;
        for (int i = 1; i < at.Length; i++)
        {
            double a = m.X(at[i - 1]), b = m.X(at[i]); double x0 = Math.Max(0, a), x1 = Math.Min(w, b); if (x1 - x0 < 0.3) continue; d.Add(new Line(new P2(x0, y), new P2(x1, y), ln));
            foreach (double x in new[] { a, b }) if (x >= 0 && x <= w) { d.Add(new Line(new P2(x, y - 1), new P2(x, y + 1), ln)); d.Add(new Line(new P2(x - 0.7, y - 0.7), new P2(x + 0.7, y + 0.7), ln)); }
            string t = Num.Cm(at[i] - at[i - 1]); if (TextMetrics.Width(t, Ts) < x1 - x0 + 2 && (a >= 0 && b <= w || x1 - x0 > 25)) d.Add(new Text(new P2((x0 + x1) / 2, y + 0.9), Ts, t, lay, HA.Center, VA.Bottom));
        }
    }

    /// <summary>As e kërkuar (blu) dhe e vendosur (kuqe) përgjatë segmentit; kthen fundin.</summary>
    double Diagram(Sheet d, BenchMap m, double top, double w)
    {
        var c = Curve(_span); if (c.Count < 2) return top; bool known = Sp.Req.Known; const double h = 11; double max = Math.Max(1, c.Max(q => Math.Max(Math.Max(q.ReqTop, q.ReqBot), Math.Max(q.Top, q.Bot)))), y0 = top - h - 7, k = h / max;
        P2 Up(double s, double a) => new(Math.Clamp(m.X(s), 0, w), y0 + a * k); P2 Dn(double s, double a) => new(Math.Clamp(m.X(s), 0, w), y0 - a * k);
        if (known)
            foreach (bool t in new[] { true, false })
            {
                var q = c.Select(p => t ? Up(p.S, p.ReqTop) : Dn(p.S, p.ReqBot)).ToList(); var poly = new List<P2>(q); poly.Add(Up(c[^1].S, 0)); poly.Add(Up(c[0].S, 0)); d.Add(new Hatch(poly, Layers.LiveFill)); d.Add(new PLine(q, false, Layers.Live));
            }
        d.Add(new PLine(c.Select(p => Up(p.S, p.Top)).ToList(), false, Layers.Rebar, 0.5)); d.Add(new PLine(c.Select(p => Dn(p.S, p.Bot)).ToList(), false, Layers.Rebar, 0.5));
        d.Add(new Line(Up(Sp.Face0, 0), Up(Sp.Face1, 0), Layers.ConcEdge));
        // vlerat te vendi më i ngarkuar i çdo pjese: majtas, mesi, djathtas
        if (known)
        {
            void Mark(IEnumerable<BeamCurvePoint> part, bool t, HA ha, double x)
            {
                var l = part.ToList(); if (l.Count == 0) return; var p = l.OrderByDescending(q => (t ? q.ReqTop : q.ReqBot) / Math.Max(1, t ? q.Top : q.Bot)).First(); double req = t ? p.ReqTop : p.ReqBot, prov = t ? p.Top : p.Bot; if (req < 1) return; bool ok = req <= prov * 1.02 + 1;
                d.Add(new Text(new P2(x, t ? y0 + h + 1.6 : y0 - h - 1.2), Ts, $"{prov:0} {(ok ? "≥" : "<")} {req:0}", ok ? Layers.Good : Layers.Bad, ha, t ? VA.Bottom : VA.Top, 0, true));
            }
            double a = Math.Clamp(m.X(Sp.Face0), 0, w), b = Math.Clamp(m.X(Sp.Face1), 0, w); int n = c.Count / 3;
            Mark(c.Take(n), true, HA.Left, a); Mark(c.Skip(c.Count - n), true, HA.Right, b); Mark(c.Skip(n).Take(c.Count - 2 * n), false, HA.Center, (a + b) / 2);
        }
        d.Add(new Text(new P2(0, y0 + h + 5.4), Ts, known ? Sp.Req.Est ? "As e kërkuar: vlerësim nga 1.35·G + 1.5·Q, pa tërmet (deri sa të vijnë forcat e MIDAS-it)" : "As e kërkuar, e zhvendosur (EC2 9.2.1.3)" : "Pa forca: dërgoje te MIDAS që të dalë As e kërkuar", known ? Layers.Live : Layers.SoftText, HA.Left, VA.Bottom));
        return y0 - h - 5;
    }

    /// <summary>Kapjet e shufrës së zgjedhur, kufijve të zonave dhe prerjeve.</summary>
    public List<BenchGrip> Grips(BenchMap m)
    {
        var res = new List<BenchGrip>(); if (Tool != BenchTool.Select) return res; double w = m.W;
        if (Selected is { } b && _rowY.TryGetValue(b.Id, out double y) && Locked.Length == 0)
        {
            double a = m.X(b.S0), c = m.X(b.S1); if (a >= -1 && a <= w) res.Add(new("skaji", 0, new P2(a, y))); if (c >= 0 && c <= w + 1) res.Add(new("skaji", 1, new P2(c, y))); res.Add(new("mesi", 0, new P2((Math.Max(0, a) + Math.Min(w, c)) / 2, y)));
        }
        if (Locked.Length == 0) { var z = Borders(); for (int i = 1; i + 1 < z.Count; i++) if (m.X(z[i]) is var x && x > 0 && x < w) res.Add(new("kufi", i - 1, new P2(x, (Sp.Off - Sp.H / 2) * m.Ky))); }
        return res;
    }

    // ================================================================== prerja

    /// <summary>Përmasa e betonit te kartela e prerjes (njësi).</summary>
    public const double SecW = 74, SecH = 52;
    double SecScale(BeamSpan sp) => Math.Min(30 / sp.B, 32 / sp.H);
    public P2 SecAt(double v, double zr) { double k = SecScale(Sp); return new(v * k, zr * k); }
    public (double V, double Zr) SecFrom(P2 q) { double k = SecScale(Sp); return (q.X / k, q.Y / k); }

    /// <summary>Prerja i (0-…): betoni, stafat, shufrat si pika dhe etiketat. Origjina në majë të traut, në aks.</summary>
    public Sheet Section(int i)
    {
        var d = new Sheet($"prerja{i + 1}"); var sp = Sp; double s = _cuts[Math.Clamp(i, 0, _cuts.Length - 1)], k = SecScale(sp), hb = sp.B / 2 * k, h = sp.H * k; var rc = new[] { new P2(-hb, -h), new P2(hb, -h), new P2(hb, 0), new P2(-hb, 0) };
        d.Add(new Hatch(rc, Layers.Conc)); d.Add(new PLine(rc, true, Layers.ConcEdge)); int zi = ZoneAt(s); var st = Stirrups(); if (zi >= st.Zones.Count) return d; var z = st.Zones[zi]; double hook = Math.Clamp(_r.StirrupHook(z.Dia) * k, 1.6, 4.0);
        for (int j = 0; j < z.Loops.Count; j++)
        {
            var q = z.Loops[j].Pts.Select(p => new P2(p.X * k, p.Y * k)).ToList(); bool on = Zone == zi && Loop == j; string lay = on ? Layers.Live : j == 0 ? Layers.Rebar : Layers.Hoops, note = $"stafa|{zi}|{j}"; var one = new Sheet("s");
            if (q.Count == 2) one.Add(new PLine(Hoop.TiePath(q[0], q[1], (10 + z.Dia / 2.0) * k, hook), false, lay)); else { one.Add(new PLine(q, true, lay, on ? 0.7 : 0)); ColumnSheet.Hooks(one, q, false, hook); }
            foreach (var p in one.Items) d.Add(p switch { PLine l => l with { Layer = lay, Note = note }, Line l => l with { Layer = lay, Note = note }, _ => p });
        }
        var dots = DotsAt(s);
        foreach (var o in dots) { bool on = o.Id == Bar; d.Add(new Circle(new P2(o.V * k, o.Zr * k), Math.Max(0.055 * o.Dia, o.Dia / 2.0 * k), on ? Layers.Live : Layers.Rebar, true) { Note = $"pika|{o.Id}|{o.Index}" }); }
        // etiketat djathtas: një për çdo shufër, në lartësinë e saj, të shtyra që të mos prekin
        var tags = dots.GroupBy(o => (o.Id, o.Top)).Select(g => (Key: g.Key.Id, Y: g.Average(o => o.Zr) * k, X: g.Max(o => o.V) * k, g.First().Nr, T: $"{g.Count()}Ø{g.First().Dia}", Hoop: false)).ToList();
        int legs = Legs(z); tags.Add(("", -h / 2, z.Loops.SelectMany(l => l.Pts).Max(p => p.X) * k, HoopNr(s), $"Ø{z.Dia}/{Num.Cm(z.S)} · {legs} këmbë", true));
        tags = tags.OrderByDescending(t => Math.Round(t.Y / 1.5)).ThenBy(t => t.Y > -h / 2 ? -t.X : t.X).ToList(); double pitch = Math.Min(6.2, (h + 8) / Math.Max(1, tags.Count)), y = 1e9; var ys = new double[tags.Count];
        for (int j = 0; j < tags.Count; j++) y = ys[j] = Math.Min(tags[j].Y, y - pitch); double low = ys.Length > 0 ? ys[^1] : 0; if (low < -h - 2) { double lift = -h - 2 - low; for (int j = tags.Count - 1; j >= 0; j--) { ys[j] += lift; if (j > 0 && ys[j - 1] >= ys[j] + pitch) break; if (j > 0) lift = Math.Max(0, ys[j] + pitch - ys[j - 1]); } }
        double r = Math.Min(2.4, pitch * 0.45);
        for (int j = 0; j < tags.Count; j++)
        {
            var t = tags[j]; bool on = t.Hoop ? Zone == zi && Loop is not null : t.Key == Bar; string lay = on ? Layers.Live : Layers.Rebar, note = t.Hoop ? $"zona|{zi}" : $"shufra|{t.Key}"; double bx = hb + 7.5; d.Add(new Line(new P2(t.X + 1.2, t.Y), new P2(bx - r, ys[j]), Layers.Soft));
            Bubble(d, new P2(bx, ys[j]), t.Nr, r, lay, lay, note, true); d.Add(new Text(new P2(bx + r + 1.2, ys[j]), Ts, t.T, on ? Layers.Live : Layers.Text, HA.Left, VA.Middle, 0, on) { Note = note });
        }
        d.Add(new Line(new P2(-hb, -h - 3.4), new P2(hb, -h - 3.4), Layers.Dim)); foreach (double x in new[] { -hb, hb }) { d.Add(new Line(new P2(x, -h - 4.4), new P2(x, -h - 1.4), Layers.Dim)); d.Add(new Line(new P2(x - 0.7, -h - 4.1), new P2(x + 0.7, -h - 2.7), Layers.Dim)); }
        d.Add(new Text(new P2(0, -h - 4.6), Ts, Num.Cm(sp.B), Layers.Text, HA.Center, VA.Top));
        d.Add(new Line(new P2(-hb - 3.4, -h), new P2(-hb - 3.4, 0), Layers.Dim)); foreach (double v in new[] { -h, 0.0 }) { d.Add(new Line(new P2(-hb - 4.4, v), new P2(-hb - 1.4, v), Layers.Dim)); d.Add(new Line(new P2(-hb - 4.1, v - 0.7), new P2(-hb - 2.7, v + 0.7), Layers.Dim)); }
        d.Add(new Text(new P2(-hb - 4.4, -h / 2), Ts, Num.Cm(sp.H), Layers.Text, HA.Center, VA.Bottom, Math.PI / 2));
        return d;
    }
    string HoopNr(double s) => Ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && BeamHand.Of(x) == _span).OrderBy(x => { double a = Ln.SOf(x.Curve[0]), b = a + Ln.Run(x); return s < a ? a - s : s > b ? s - b : 0; }).ThenBy(x => int.TryParse(x.Mark, out int v) ? v : 0).FirstOrDefault()?.Mark ?? "";

    /// <summary>Titulli i prerjes: "te aksi 3", "në mes" ose largësia nga faqja.</summary>
    public string CutTitle(int i)
    {
        double s = _cuts[i]; double off = Math.Min(0.1 * Sp.Ln, 500); if (Math.Abs(s - Sp.Mid) < 30) return "në mes"; if (Math.Abs(s - Sp.Face0 - off) < 30) return "te " + SupName(Sp.Left); if (Math.Abs(Sp.Face1 - off - s) < 30) return "te " + SupName(Sp.Right);
        return s < Sp.Mid ? $"{Num.Cm(s - Sp.Face0)} cm nga {SupName(Sp.Left)}" : $"{Num.Cm(Sp.Face1 - s)} cm nga {SupName(Sp.Right)}";
    }
}
