using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Report;

/// <summary>
/// Grafikët e raportit, me të njëjtat vija si fletët (mm letre): spektri, driftet, bashkëveprimi N–M, mbështjellëset, qendrat, ngarkesat dhe pamja 3D.
/// X është gjithmonë e kuqe dhe Y blu; vlerat shkruhen pranë, që grafiku të lexohet edhe bardhë e zi.
/// </summary>
static class ReportCharts
{
    const double T = 2.5;
    static string F(double v, string f = "0.##") => Num.F(v, f);

    /// <summary>Boshti i zakonshëm: rrjeta horizontale, vlerat dhe emrat e boshteve.</summary>
    sealed class Plot
    {
        public readonly Vk.Core.Drawing.Drawing D = new("grafik"); readonly double _x0, _y0, _w, _h, _ax, _bx, _ay, _by;
        public Plot(double w, double h, (double A, double B) x, (double A, double B) y, string xName, string yName, IEnumerable<double> xt, IEnumerable<double> yt, string xf = "0.##", string yf = "0.##", double left = 14)
        {
            (_x0, _y0, _w, _h, _ax, _bx, _ay, _by) = (left, 11, w - left - 4, h - 11 - 7, x.A, x.B, y.A, y.B);
            foreach (var v in yt) { bool zero = Math.Abs(v) < 1e-12; D.Add(new Line(At(_ax, v), At(_bx, v), zero ? Layers.RepAxis : Layers.RepGrid)); D.Add(new Text(new P2(_x0 - 1.6, At(_ax, v).Y), T, F(v, yf), Layers.SoftText, HA.Right, VA.Middle)); }
            foreach (var v in xt) { var q = At(v, _ay); D.Add(new Line(new P2(q.X, _y0), new P2(q.X, _y0 - 1), Layers.RepAxis)); D.Add(new Text(new P2(q.X, _y0 - 2.2), T, F(v, xf), Layers.SoftText, HA.Center, VA.Top)); }
            if (_ay > 0 || _by < 0 || true) D.Add(new Line(new P2(_x0, _y0), new P2(_x0 + _w, _y0), Layers.RepAxis));
            D.Add(new Text(new P2(_x0, _y0 + _h + 3), T, yName, Layers.SoftText)); D.Add(new Text(new P2(_x0 + _w, _y0 - 6.2), T, xName, Layers.SoftText, HA.Right, VA.Top));
        }
        public P2 At(double x, double y) => new(_x0 + (x - _ax) / (_bx - _ax) * _w, _y0 + (y - _ay) / (_by - _ay) * _h);
        public Figure Fig(double w, double h, string caption) => new(D.Items, new Box(0, 0, w, h), w, caption);
    }

    /// <summary>Hapi "i bukur" i boshtit (1, 2, 2.5, 5 × 10ⁿ) për rreth <paramref name="n"/> vija.</summary>
    static double Step(double span, int n) { double s = Math.Max(span, 1e-9) / n, p = Math.Pow(10, Math.Floor(Math.Log10(s))); foreach (var k in new[] { 1, 2, 2.5, 5, 10 }) if (k * p >= s - 1e-12) return k * p; return 10 * p; }
    static List<double> Ticks(double a, double b, double s) { var l = new List<double>(); for (double v = Math.Ceiling(a / s - 1e-9) * s; v <= b + s * 1e-6; v += s) l.Add(Math.Abs(v) < s * 1e-9 ? 0 : v); return l; }

    // ================================================================= tërmeti

    public static Figure Spectrum(Urim r, IReadOnlyList<(string Name, double T, bool X)> modes)
    {
        const double w = 160, h = 72; double top = Enumerable.Range(0, 80).Max(i => StructLoads.Sd(i * 0.05, r)), s = Step(top * 1.12, 5), end = Math.Clamp(Math.Ceiling(Math.Max(2.5, modes.Select(m => m.T * 1.15).DefaultIfEmpty(0).Max()) * 2) / 2, 2.5, 6); double max = Math.Ceiling(top * 1.12 / s) * s;
        var p = new Plot(w, h, (0, end), (0, max), "Perioda T (s)", "S_d(T) / g".Replace("_d", "d"), Ticks(0, end, 0.5), Ticks(0, max, s), yf: "0.###"); var c = new List<P2>(); for (double t = 0; t <= end + 1e-9; t += 0.01) c.Add(p.At(t, StructLoads.Sd(t, r))); p.D.Add(new PLine(c, false, Layers.RepAxis, 0.55));
        int row = 0; double high = modes.Count == 0 ? 0 : modes.Max(m => p.At(m.T, StructLoads.Sd(m.T, r)).Y); foreach (var (n, t, x) in modes.OrderBy(m => m.T))
        {
            double v = StructLoads.Sd(t, r); var q = p.At(t, v); string ly = x ? Layers.RepX : Layers.RepY; p.D.Add(new Line(p.At(t, 0), q, ly)); p.D.Add(new Circle(q, 1.1, ly, true));
            string s2 = $"{n} = {F(t, "0.00")} s · {F(v, "0.000")}"; double tw = TextMetrics.Width(s2, T, false); bool right = q.X + tw + 3 > w; p.D.Add(new Text(new P2(q.X + (right ? 1 : 0), high + 3.6 + 4.6 * row++), T, s2, Layers.Text, right ? HA.Right : HA.Left));
        }
        return p.Fig(w, h, "Spektri i projektimit S_{d}(T) (tipi 1)" + (modes.Count > 0 ? " dhe periodat kryesore të ndërtesës" : ""));
    }

    /// <summary>Driftet e kateve ν·dr/h në %, X dhe Y, me kufirin.</summary>
    public static Figure Drifts(IReadOnlyList<(string Level, double X, double Y)> l, double limit)
    {
        double w = 160, row = 7.4, h = 18 + l.Count * row, max = Math.Max(limit * 1.12, l.Max(d => Math.Max(d.X, d.Y)) * 1.12) * 100, s = Step(max, 5); max = Math.Ceiling(max / s) * s;
        double left = Math.Min(46, 6 + l.Max(d => TextMetrics.Width(d.Level, T, false))); var p = new Plot(w, h, (0, max), (0, l.Count), "ν · dr / h (%)", "", Ticks(0, max, s), Array.Empty<double>(), left: left);
        foreach (var v in Ticks(0, max, s)) p.D.Items.Insert(0, new Line(p.At(v, 0), p.At(v, l.Count), Layers.RepGrid));
        for (int i = 0; i < l.Count; i++)
        {
            double y = i + 0.5; p.D.Add(new Text(p.At(0, y) - new P2(2, 0), T, l[i].Level, Layers.Text, HA.Right, VA.Middle)); void Bar(double v, double a, double b, string ly)
            { var q = p.At(v * 100, 0); var (o, e) = (p.At(0, y + a), p.At(v * 100, y + b)); if (e.X - o.X > 0.2) p.D.Add(new Hatch(new[] { o, new P2(e.X, o.Y), e, new P2(o.X, e.Y) }, ly)); p.D.Add(new Text(new P2(e.X + 1.2, (o.Y + e.Y) / 2), 2.1, F(v * 100, "0.00"), Layers.SoftText, HA.Left, VA.Middle)); }
            Bar(l[i].X, 0.04, 0.4, Layers.RepX); Bar(l[i].Y, -0.4, -0.04, Layers.RepY);
        }
        p.D.Add(new Line(p.At(limit * 100, 0), p.At(limit * 100, l.Count), Layers.RepLimit)); var t = p.At(limit * 100, l.Count); p.D.Add(new Text(t + new P2(0, 1.2), T, $"kufiri {F(limit * 100, "0.0#")} %", Layers.Text, HA.Center)); Legend(p.D, p.At(0, l.Count) + new P2(0, 2.4)); return p.Fig(w, h, "Zhvendosja relative e kateve nga tërmeti në çdo drejtim");
    }
    static void Legend(Vk.Core.Drawing.Drawing d, P2 at)
    {
        foreach (var (n, ly) in new[] { ("X", Layers.RepX), ("Y", Layers.RepY) }) { d.Add(new Hatch(new[] { at, at + new P2(2.6, 0), at + new P2(2.6, 2.2), at + new P2(0, 2.2) }, ly)); d.Add(new Text(at + new P2(3.6, 0), T, n, Layers.Text)); at += new P2(10, 0); }
    }

    /// <summary>Qendra e masës (e kuqe) dhe e ngurtësisë (blu) mbi konturin e soletës së katit.</summary>
    public static Figure? CenterPlan(PlanSheet.Floor fl, FloorCenter c)
    {
        var rings = fl.Slabs.Where(s => s.Outer.Count > 2).Select(s => (IReadOnlyList<P2>)s.Outer).ToList(); if (rings.Count == 0 || c.Cr is not { } cr) return null; var bb = Geo.BoundsOf(rings.SelectMany(x => x).ToList()); double k = Math.Min(150 / bb.W, 105 / bb.H); P2 M(P2 q) => new(5 + (q.X - bb.MinX) * k, 5 + (q.Y - bb.MinY) * k);
        var d = new Vk.Core.Drawing.Drawing("qendrat"); foreach (var x in rings) d.Add(new Hatch(x.Select(M).ToList(), Layers.RepTop)); foreach (var x in rings) d.Add(new PLine(x.Select(M).ToList(), true, Layers.RepEdge)); foreach (var x in fl.Cuts) d.Add(new Hatch(x.Poly.Select(M).ToList(), Layers.RepDark));
        P2 a = M(c.Cm), b = M(cr); if ((a - b).Len > 2) d.Add(new Line(a, b, Layers.RepLimit)); void Pt(P2 q, string n, string ly, bool up) { d.Add(new Circle(q, 1.5, ly, true)); var tx = new Text(q + new P2(2.6, up ? 1.4 : -1.4), 3, n, Layers.Text, HA.Left, up ? VA.Bottom : VA.Top, 0, true); var e = Box.Empty; tx.Extend(ref e); d.Add(new Hatch(new[] { e.Min - new P2(0.6, 0.6), new P2(e.MaxX + 0.6, e.MinY - 0.6), e.Max + new P2(0.6, 0.6), new P2(e.MinX - 0.6, e.MaxY + 0.6) }, Layers.PlanMask)); d.Add(tx); }
        bool cm = a.Y >= b.Y; Pt(a, "CM", Layers.RepX, cm); Pt(b, "CR", Layers.RepY, !cm); return new Figure(d.Items, new Box(0, 0, bb.W * k + 10, bb.H * k + 10), bb.W * k + 10, $"Qendra e masës (CM) dhe qendra e ngurtësisë (CR), {fl.Label}: e_{{x}} = {F(c.E.X / 1000, "0.00")} m, e_{{y}} = {F(c.E.Y / 1000, "0.00")} m");
    }

    // ================================================================= ngarkesat

    public static Figure? Loads(PlanSheet.Floor fl, LoadPlan lp)
    {
        var fs = lp.Fields.Where(f => f.Rings.Count > 0).ToList(); if (fs.Count == 0) return null; var bb = Geo.BoundsOf(fs.SelectMany(f => f.Rings[0]).ToList()); double k = Math.Min(158 / bb.W, 120 / bb.H); P2 M(P2 q) => new(3 + (q.X - bb.MinX) * k, 9 + (q.Y - bb.MinY) * k); var d = new Vk.Core.Drawing.Drawing("ngarkesat");
        var uses = fs.GroupBy(f => f.Use.Key).OrderByDescending(g => g.Sum(f => f.Gross)).Select(g => g.Key).Take(6).ToList(); string Ly(LoadField f) => Layers.RepUse + (Math.Max(0, uses.IndexOf(f.Use.Key)) + 1);
        foreach (var f in fs) d.Add(new Hatch(f.Rings[0].Select(M).ToList(), Ly(f)) { Holes = f.Rings.Skip(1).Select(h => (IReadOnlyList<P2>)h.Select(M).ToList()).ToList() }); foreach (var f in fs) foreach (var x in f.Rings) d.Add(new PLine(x.Select(M).ToList(), true, Layers.RepEdge)); foreach (var x in fl.Cuts) d.Add(new Hatch(x.Poly.Select(M).ToList(), Layers.RepDark));
        foreach (var f in fs)
        {
            string s = $"{F(f.Q, "0.0#")}"; double r = f.R * k; var at = M(f.At); if (r < 3.2) continue; d.Add(new Text(at + new P2(0, 0.4), Math.Min(2.6, r * 0.42), "q " + s, Layers.Text, HA.Center, VA.Bottom, 0, true)); if (r > 5) d.Add(new Text(at - new P2(0, 0.8), 2.1, "g " + F(f.G1 + f.G2, "0.0#"), Layers.SoftText, HA.Center, VA.Top));
        }
        double x0 = 3; foreach (var u in uses) { var n = Analysis.Loads.Use(u); string s = $"{n.Short} ({n.Cat})"; d.Add(new Hatch(new[] { new P2(x0, 2), new P2(x0 + 4, 2), new P2(x0 + 4, 5), new P2(x0, 5) }, Layers.RepUse + (uses.IndexOf(u) + 1))); d.Add(new Text(new P2(x0 + 5.2, 2.2), T, s, Layers.Text)); x0 += 10 + TextMetrics.Width(s, T, false); }
        double w = Math.Max(bb.W * k + 6, x0); return new Figure(d.Items, new Box(0, 0, w, bb.H * k + 13), Math.Min(w, 165), $"Ngarkesat mbi soletën, {fl.Label}: q = e përkohshmja, g = e përhershmja mbi peshën vetjake (kN/m²)");
    }

    // ================================================================= seksionet

    /// <summary>Prerja e kolonës me shufrat e saj, me përmasat në cm.</summary>
    public static Figure Column(Section s, IReadOnlyList<(P2 At, double Dia)> bars, double cover, string caption)
    {
        var b = s.Bounds; double k = 44 / Math.Max(b.W, b.H); P2 M(P2 q) => new(8 + (q.X - b.MinX) * k, 8 + (q.Y - b.MinY) * k); var d = new Vk.Core.Drawing.Drawing("prerja"); d.Add(new Hatch(s.Outline.Select(M).ToList(), Layers.ConcreteFill) { Holes = s.Holes.Select(h => (IReadOnlyList<P2>)h.Select(M).ToList()).ToList() }); d.Add(new PLine(s.Outline.Select(M).ToList(), true, Layers.Concrete)); foreach (var h in s.Holes) d.Add(new PLine(h.Select(M).ToList(), true, Layers.Concrete));
        var tie = Geo.Offset(s.Outline, cover); if (tie.Count > 2) d.Add(new PLine(tie.Select(M).ToList(), true, Layers.Stirrup)); foreach (var (at, dia) in bars) d.Add(new Circle(M(at), Math.Max(0.7, dia * k / 2), Layers.BarDot, true));
        d.Add(new Text(new P2(8 + b.W * k / 2, 3), T, F(b.W / 10, "0.#"), Layers.Text, HA.Center)); d.Add(new Text(new P2(5, 8 + b.H * k / 2), T, F(b.H / 10, "0.#"), Layers.Text, HA.Center, VA.Bottom, 90)); return new Figure(d.Items, new Box(0, 0, b.W * k + 12, b.H * k + 12), b.W * k + 12, caption);
    }

    /// <summary>Kurba e bashkëveprimit N–M rreth boshtit më të ngarkuar dhe të gjitha pikat e kombinimeve.</summary>
    public static Figure? Interaction(Section s, IReadOnlyList<(P2 At, double Dia)> bars, IReadOnlyList<ColumnForce> forces, DesignPoint? gov, Urim r)
    {
        double As = bars.Sum(b => Urim.Area(b.Dia)), nMin = -As * r.Fyk / Eurocode.GammaS / 1000, nMax = (s.Area * r.Fcd + As * r.Fyk / Eurocode.GammaS) / 1000; bool h = forces.Max(f => Math.Abs(f.Mh)) >= forces.Max(f => Math.Abs(f.Mb)); double M(double n) { double u = ColumnAnalysis.SectionUtil(s, bars, n, h ? 0 : 100, h ? 100 : 0, r); return u >= 98 || u <= 0 ? 0 : 100 / u; }
        var c = new List<(double N, double M)>(); for (int i = 0; i <= 60; i++) { double n = nMin + (nMax - nMin) * i / 60; c.Add((n, M(n))); } if (c.Max(q => q.M) <= 0) return null; double Of(ColumnForce f) => Math.Abs(h ? f.Mh : f.Mb);
        double mm = Math.Max(c.Max(q => q.M), forces.Max(Of)) * 1.08, sx = Step(mm, 6), lo = Math.Min(nMin, forces.Min(f => f.N)) * 1.05, hi = Math.Max(nMax, forces.Max(f => f.N)) * 1.05, sy = Step(hi - lo, 6); mm = Math.Ceiling(mm / sx) * sx; lo = Math.Floor(lo / sy) * sy; hi = Math.Ceiling(hi / sy) * sy;
        const double w = 108, ht = 84; var p = new Plot(w, ht, (0, mm), (lo, hi), "M (kNm)", "N (kN), shtypja +", Ticks(0, mm, sx), Ticks(lo, hi, sy), "0", "0", 16); p.D.Add(new PLine(c.Where(q => q.M > 0 || q.N <= nMin + 1 || q.N >= nMax - 1).Select(q => p.At(q.M, q.N)).ToList(), false, Layers.RepAxis, 0.55));
        foreach (var f in forces.GroupBy(f => (Math.Round(Of(f)), Math.Round(f.N))).Select(g => g.First())) p.D.Add(new Circle(p.At(Of(f), f.N), 0.75, f.Seismic ? Layers.RepX : Layers.RepY, true)); if (gov is not null) p.D.Add(new Circle(p.At(Math.Abs(h ? gov.Mh : gov.Mb), gov.N), 1.7, Layers.Concrete));
        var q0 = p.At(0, hi) + new P2(34, 3); foreach (var (n, ly) in new[] { ("me tërmet", Layers.RepX), ("pa tërmet", Layers.RepY) }) { p.D.Add(new Circle(q0 + new P2(0, 1.2), 0.9, ly, true)); p.D.Add(new Text(q0 + new P2(2, 0), T, n, Layers.Text)); q0 += new P2(24, 0); }
        return p.Fig(w, ht, $"Bashkëveprimi N–M rreth boshtit {(h ? "h" : "b")}: kurba e seksionit dhe pikat e të gjitha kombinimeve{(gov is null ? "" : " (rrethi = pika qeverisëse)")}");
    }

    // ================================================================= diagramat

    /// <summary>Mbështjellësja e një elementi përgjatë gjatësisë (kN ose kNm): më e madhja dhe më e vogla.</summary>
    public static Figure Envelope(double[] at, double[] max, double[] min, string name, string unit, string caption, bool down)
    {
        const double w = 160, h = 52; double a = Math.Min(0, min.Min()), b = Math.Max(0, max.Max()); if (b - a < 1) b = a + 1; double pad = (b - a) * 0.14, s = Step((b - a) * 1.2, 4); a = a < 0 ? Math.Floor((a - pad) / s) * s : 0; b = b > 0 ? Math.Ceiling((b + pad) / s) * s : a < 0 ? pad : 1; double L = at[^1] / 1000, sx = Step(L, 8); double Y(double v) => down ? a + b - v : v;      // momenti vizatohet nga ana e tërhequr
        var p = new Plot(w, h, (0, Math.Max(L, 0.1)), (a, b), "gjatësia (m)", $"{name} ({unit})", Ticks(0, L, sx), Array.Empty<double>()); foreach (var v in Ticks(a, b, s)) { p.D.Add(new Line(p.At(0, Y(v)), p.At(L, Y(v)), Math.Abs(v) < 1e-9 ? Layers.RepAxis : Layers.RepGrid)); p.D.Add(new Text(p.At(0, Y(v)) - new P2(1.6, 0), T, F(v, "0.#"), Layers.SoftText, HA.Right, VA.Middle)); }
        var up = at.Select((x, i) => p.At(x / 1000, Y(max[i]))).ToList(); var lo = at.Select((x, i) => p.At(x / 1000, Y(min[i]))).ToList(); p.D.Items.Insert(0, new Hatch(up.Concat(Enumerable.Reverse(lo)).ToList(), Layers.RepTop)); p.D.Add(new PLine(up, false, Layers.RepX, 0.5)); p.D.Add(new PLine(lo, false, Layers.RepY, 0.5));
        void Tag(double[] v, List<P2> q, bool top) { int i = top ? Array.IndexOf(v, v.Max()) : Array.IndexOf(v, v.Min()); if (Math.Abs(v[i]) < 0.05) return; bool over = top != down; bool right = q[i].X > w - 30; p.D.Add(new Circle(q[i], 0.8, top ? Layers.RepX : Layers.RepY, true)); p.D.Add(new Text(q[i] + new P2(right ? -1.4 : 1.4, over ? 1 : -1), T, F(v[i], "0.#"), Layers.Text, right ? HA.Right : HA.Left, over ? VA.Bottom : VA.Top, 0, true)); }
        Tag(max, up, true); Tag(min, lo, false); return p.Fig(w, h, caption);
    }

    // ================================================================= pamja 3D

    /// <summary>Struktura në aksonometri nga trupat e modelit 3D: faqet renditen nga larg afër (piktori), prandaj ajo pas nuk duket përmes asaj para.</summary>
    public static Figure? Structure(VkProject p, Urim r, double w = 160, double hMax = 175)
    {
        var parts = Solids.Of(p, r).SelectMany(e => e.Solid3D.Count > 0 ? e.Solid3D : e.Parts).ToList(); if (parts.Count == 0) return null; double a = 35 * Math.PI / 180, t = 28 * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a), ct = Math.Cos(t), st = Math.Sin(t);
        // shikimi nga jugperëndimi, pak nga lart
        P2 V(P3 q) { double x = q.X * ca + q.Y * -sa, y = q.X * sa + q.Y * ca; return new(x, y * st + q.Z * ct); } double Far(P3 q) => (q.X * sa + q.Y * ca) * ct - q.Z * st; var eye = new P3(-sa * ct, -ca * ct, st);
        var faces = new List<(List<P2> Q, double D, string Ly)>(); void Face(List<P3> q)
        {
            if (q.Count < 3) return; var n = default(P3); for (int i = 0; i < q.Count; i++) { var (u, v) = (q[i], q[(i + 1) % q.Count]); n += Solid.Cross(u - q[0], v - q[0]); } double len = Math.Sqrt(Solid.Dot(n, n)); if (len < 1) return; n = n * (1 / len); if (Solid.Dot(n, eye) <= 1e-6) return;
            faces.Add((q.Select(V).ToList(), q.Average(Far), n.Z > 0.7 ? Layers.RepTop : Math.Abs(n.X) > Math.Abs(n.Y) ? Layers.RepDark : Layers.RepSide));
        }
        foreach (var s in parts)
        {
            var o = Geo.Area(s.Outer) < 0 ? Enumerable.Reverse(s.Outer).ToList() : s.Outer; var e = s.D * s.Depth; bool flip = Solid.Dot(s.N, s.D) * s.Depth < 0; var lo = o.Select(s.At).ToList(); var hi = lo.Select(q => q + e).ToList(); if (flip) (lo, hi) = (hi, lo);
            // soletat e mëdha ndahen në katrorë, që renditja sipas largësisë të dalë e saktë; muret dhe trarët sipas gjatësisë
            var bb = Geo.BoundsOf(o); if (bb.W > 6000 && bb.H > 6000 && Math.Abs(s.N.Z) > 0.9) { foreach (var (x, y, z) in s.Mesh().Tris.Select(q => (q.A, q.B, q.C))) if (Solid.Cross(y - x, z - x).Z > 0) Cut(new() { x, y, z }); } else Face(hi);
            for (int i = 0; i < o.Count; i++) { var (x, y) = (lo[i], lo[(i + 1) % o.Count]); var (x2, y2) = (hi[i], hi[(i + 1) % o.Count]); int n = Math.Clamp((int)((y - x).Len / 3000), 1, 40); for (int j = 0; j < n; j++) { P3 G(P3 u, P3 v, int m) => u + (v - u) * ((double)m / n); Face(new() { G(x, y, j), G(x, y, j + 1), G(x2, y2, j + 1), G(x2, y2, j) }); } }
        }
        void Cut(List<P3> q) { double a1 = 0; int k = 0; for (int i = 0; i < 3; i++) { double l = (q[(i + 1) % 3] - q[i]).Len; if (l > a1) (a1, k) = (l, i); } if (a1 < 3500 || faces.Count > 60000) { Face(q); return; } var (x, y, z) = (q[k], q[(k + 1) % 3], q[(k + 2) % 3]); var m = (x + y) * 0.5; Cut(new() { x, m, z }); Cut(new() { m, y, z }); }
        if (faces.Count == 0) return null; var b = Geo.BoundsOf(faces.SelectMany(f => f.Q).ToList()); double sc = Math.Min(w / b.W, hMax / b.H); P2 S(P2 q) => new((q.X - b.MinX) * sc, (q.Y - b.MinY) * sc); var d = new List<Prim>();
        foreach (var f in faces.OrderByDescending(f => f.D)) d.Add(new Hatch(f.Q.Select(S).ToList(), f.Ly)); return new Figure(d, new Box(0, 0, b.W * sc, b.H * sc), b.W * sc, "Struktura në tre përmasa, nga modeli i projektit");
    }
}
