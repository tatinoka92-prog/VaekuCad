using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Edit.ColumnBench;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

/// <summary>Si kthehen koordinatat e planit (mm) në njësitë e pamjes (një njësi ≈ 1 mm letre).</summary>
public sealed record SlabMap(double K, double X0, double Y0)
{
    public P2 At(P2 q) => new((q.X - X0) * K, (q.Y - Y0) * K);
    public P2 From(P2 v) => new(X0 + v.X / K, Y0 + v.Y / K);
}

public sealed partial class SlabBench
{
    const double Ts = 2.5, Th = 3.0, Br = 1.9, Rim = 9;

    // ------------------------------------------------------------------ pamja: qendra dhe zmadhimi

    int _fit = 1; P2 _c; double _k = 0.01, _kFit = 0.01;
    public void FitFloor() { _fit = 0; Version++; Changed?.Invoke(); }
    public void FitSlab() { _fit = 1; Version++; Changed?.Invoke(); }
    public void ZoomAt(P2 q, double f) { double k = Math.Clamp(_k * f, Math.Min(_kFit * 0.7, _k), 0.2); _c = q + (_c - q) * (_k / k); _k = k; _fit = 2; Version++; Changed?.Invoke(); }
    /// <summary>Zhvendos pamjen me v (mm plani).</summary>
    public void Pan(P2 v) { _c += v; _fit = 2; Version++; Changed?.Invoke(); }
    public bool Fitted => _fit != 2;
    Box Bounds(bool floor) { var b = Box.Empty; if (floor) { foreach (var s in Fl.Slabs) b.Add(Geo.BoundsOf(s.Outer)); foreach (var s in _sup) b.Add(Geo.BoundsOf(s)); } else { b.Add(Geo.BoundsOf(S.Outer)); b = b.Inflate(400); } return b; }
    /// <summary>
    /// Harta e pamjes w × h. <paramref name="top"/> = sa nga lartësia mbetet e lirë kur poshtë del prerja e grupit: plani përshtatet gjithmonë
    /// me këtë pjesë, që zgjedhja e një grupi të mos e lëvizë nën maus.
    /// </summary>
    SlabMap Map(double w, double h, double top)
    {
        double K(Box b) => Math.Min((w - 2 * Rim) / Math.Max(500, b.W), (top - 2 * Rim) / Math.Max(500, b.H)); _kFit = K(Bounds(true)); if (_fit != 2) { var b = Bounds(_fit == 0); _k = Math.Min(K(b), 0.08); _c = b.Center; } return new SlabMap(_k, _c.X - w / 2 / _k, _c.Y + (top / 2 - h) / _k);
    }
    /// <summary>Grupi i zgjedhur mbeti nën prerjen poshtë: plani ngjitet sa ai të duket.</summary>
    public void Reveal(SlabMap m, double h) { if (One is not { } s || Form(IdOf(s)) is not { } f) return; double y = m.At(HandShape.Mid(f)).Y; if (y < 6) Pan(new P2(0, (y - Math.Min(20, h / 3)) / m.K)); }

    readonly Dictionary<string, int> _reps = new(); readonly List<(string Id, P2 C, P2 U, double W, double H)> _labels = new();

    // ================================================================== plani

    /// <summary>
    /// Plani i katit me shtresat e zgjedhura: çdo grup me shufrën përfaqësuese, vijën e shpërndarjes dhe etiketën; të tjerat e holla kur ka
    /// vend. Madhësia e shkrimit nuk ndryshon me zmadhimin.
    /// </summary>
    public Sheet Plan(double w, double h, out SlabMap map, double? top = null)
    {
        var d = new Sheet("plani"); var m = map = Map(w, h, Math.Min(h, top ?? h)); double k = m.K; var a = m.From(new P2(0, 0)); var z = m.From(new P2(w, h)); var view = new Box(a.X, a.Y, z.X, z.Y); _reps.Clear(); _labels.Clear(); _tags.Clear();
        List<P2> Poly(IReadOnlyList<P2> q) => WallBench.ClipPoly(q.Select(m.At).ToList(), -2, -2, w + 2, h + 2); bool In(IReadOnlyList<P2> q) => Geo.BoundsOf(q).Overlaps(view); void Fill(IReadOnlyList<P2> q, string layer) { var c = Poly(q); if (c.Count > 2) d.Add(new Hatch(c, layer)); }
        void Edge(IReadOnlyList<P2> q, string layer, double wide = 0) { for (int i = 0; i < q.Count; i++) if (WallBench.Clip(m.At(q[i]), m.At(q[(i + 1) % q.Count]), 0, 0, w, h) is { } s) d.Add(new PLine(new[] { s.A, s.B }, false, layer, wide)); }
        // ---- betoni: soletat, hapjet, trarët, muret dhe kolonat
        var slabs = Fl.Slabs.Where(s => In(s.Outer)).OrderByDescending(s => Math.Abs(Geo.Area(s.Outer))).ToList(); foreach (var s in slabs) { Fill(s.Outer, Layers.Conc); foreach (var o in s.Holes) Fill(o, Layers.White); }
        if (Pd is { } pd) foreach (var g in Runs(pd.A)) Fill(g, Layers.LiveFill);
        foreach (var s in slabs) foreach (var o in s.Holes) { if (slabs.Any(q => !ReferenceEquals(q, s) && Geo.Inside(q.Outer, Geo.Centroid(o)) && !q.Holes.Any(h => Geo.Inside(h, Geo.Centroid(o))))) continue; Edge(o, Layers.ConcEdge); if (o.Count == 4) foreach (int i in new[] { 0, 1 }) if (WallBench.Clip(m.At(o[i]), m.At(o[i + 2]), 0, 0, w, h) is { } x) d.Add(new Line(x.A, x.B, Layers.Soft)); }
        foreach (var b in Fl.Beams.Where(b => In(b.Poly))) { Fill(b.Poly, Layers.Beam); Edge(b.Poly, Layers.ConcEdge); }
        foreach (var s in Fl.Slabs.Where(s => In(s.Outer))) Edge(s.Outer, Layers.ConcEdge); foreach (var c in Fl.Cuts.Where(c => In(c.Poly))) { Fill(c.Poly, Layers.Cut); Edge(c.Poly, Layers.ConcEdge); }
        // pilotat nën pllakën e themelit: mbështetjet e saj
        foreach (var q in Fl.Piles) { var c = m.At(q.C); double rr = q.D / 2 * k; if (c.X + rr < 0 || c.Y + rr < 0 || c.X - rr > w || c.Y - rr > h) continue; d.Add(new Circle(c, rr, Layers.Hidden)); d.L(c - new P2(rr * 0.5, 0), c + new P2(rr * 0.5, 0), Layers.Hidden); d.L(c - new P2(0, rr * 0.5), c + new P2(0, rr * 0.5), Layers.Hidden); }
        // soleta e hapur: kufiri me vijë të ndërprerë blu, kur kati ka edhe të tjera
        if (Fl.Slabs.Count > 1) Edge(S.Outer, Layers.LiveDash, 0.4);
        // ---- akset, me emrat te buza e pamjes
        var busy = new List<Box>(); foreach (var g in P.Grids.Where(g => g.Tower.Length == 0 || Fl.Tower.Length == 0 || g.Tower == Fl.Tower))
        {
            var line = g.C is { } c ? Arc(g.A, g.B, c) : new List<P2> { g.A, g.B }; if (g.C is null) { var u = (g.B - g.A).Unit; line = new() { g.A - u * 1500, g.B + u * 1500 }; } var seg = new List<(P2 A, P2 B)>(); for (int i = 1; i < line.Count; i++) if (WallBench.Clip(m.At(line[i - 1]), m.At(line[i]), 3, 3, w - 3, h - 3) is { } s) seg.Add(s); if (seg.Count == 0) continue;
            foreach (var s in seg) d.Add(new Line(s.A, s.B, Layers.Soft)); foreach (var q in new[] { seg[0].A, seg[^1].B }) { var box = new Box(q.X, q.Y, q.X, q.Y).Inflate(2.4); if (busy.Any(o => o.Overlaps(box))) continue; busy.Add(box); d.Add(new Circle(q, 2.4, Layers.White, true)); d.Add(new Circle(q, 2.4, Layers.Soft)); d.Add(Txt(q, g.Name, Layers.SoftText, HA.Center, true)); }
        }
        foreach (var c in Fl.Cuts.Where(c => c.Column && k > 0.012 && view.Contains(c.C))) { var p = m.At(c.C); var b = Geo.BoundsOf(c.Poly); double tw = TextMetrics.Width(c.Mark, 2.2); var at = new P2(p.X + b.W * k / 2 + 0.8, p.Y - b.H * k / 2 - 1.6); d.Add(Txt(at, c.Mark, Layers.SoftText, h: 2.2)); busy.Add(new Box(at.X, at.Y - 1.3, at.X + tw, at.Y + 1.3)); }
        // hapi më i dendur i çdo shtrese: rrjeta del e gjitha, ose (kur vijat do të ngjisheshin) vetëm me shufrat përfaqësuese
        var tight = Fd.Sets.Where(s => s.Role == SlabSet.Mesh && s.Count > 1).GroupBy(s => (s.Layer, s.DirX)).ToDictionary(g => g.Key, g => g.Min(s => s.S)); double Pitch(SlabSet s) => k * (s.Role == SlabSet.Mesh && tight.TryGetValue((s.Layer, s.DirX), out double t) ? t : s.S);
        // ---- rrjeta e zbehtë nën shtesat
        if (_under) foreach (var s in Fd.Sets.Where(s => s.Role == SlabSet.Mesh && !Visible(s) && _shown.Contains((SlabRow)((s.Layer == SlabLayer.Top ? 4 : 6) + (s.DirX ? 0 : 1))) && Pitch(s) >= 1.2)) foreach (var b in s.Bars) if (WallBench.Clip(m.At(b.S), m.At(b.E), 0, 0, w, h) is { } x) d.Add(new Line(x.A, x.B, Layers.Soft));
        // ---- shufrat
        var seen = Fd.Sets.Where(Visible).Where(s => { var b = Box.Empty; foreach (var x in s.Bars) foreach (var q in x.Pts) b.Add(q); return b.Overlaps(view, 50); }).ToList(); Reps(seen); foreach (var c in Fl.Cuts.Where(c => view.Contains(c.C))) { var cb = Geo.BoundsOf(c.Poly.Select(m.At).ToList()); if (cb.W * cb.H < 1.6 * Math.Abs(Geo.Area(c.Poly)) * k * k) busy.Add(cb); }
        foreach (var s in seen)
        {
            string id = IdOf(s); bool on = _sel.Contains(id); string ink = on ? Layers.Live : Layers.Rebar; if (Pitch(s) >= 0.8 && s.Count > 1 || on) foreach (var b in s.Bars) { var p = b.Pts; for (int i = 1; i < p.Count; i++) if (WallBench.Clip(m.At(p[i - 1]), m.At(p[i]), 0, 0, w, h) is { } x) d.Add(new Line(x.A, x.B, on ? Layers.Live : Layers.BarThin)); }
            var r = s.Bars[_reps[id]]; Draw(d, s, r, m, ink, on ? 0.7 : 0.5, w, h);
        }
        // ---- etiketat: të zgjedhurat dhe ato me më shumë hekur të parat; kur nuk ka vend del vetëm numri
        DrawDims(d, m, busy); var placed = seen.Select(s => (S: s, L: LabelFor(s))).Where(x => x.L is not null).ToDictionary(x => x.S, x => x.L!.Value);
        foreach (var s in seen.OrderBy(s => placed.ContainsKey(s) ? 0 : _sel.Contains(IdOf(s)) ? 1 : 2).ThenByDescending(s => s.Weight)) Label(d, s, m, busy, view, w, h, placed.TryGetValue(s, out var at) ? at : null);
        // ---- kufijtë e zonave me kënd të vetin
        foreach (var c in Fd.Cuts) for (int i = 1; i < c.Pts.Count; i++) if (WallBench.Clip(m.At(c.Pts[i - 1]), m.At(c.Pts[i]), 0, 0, w, h) is { } x) d.Add(new PLine(new[] { x.A, x.B }, false, Layers.LiveDash, 0.7) { Note = "kufiri" });
        // ---- ku hekuri nuk mjafton
        foreach (var n in Fd.Needs.Where(n => !n.Ok && view.Contains(n.Worst)))
        {
            var row = RowOf(n.Kind == "hapësira" ? SlabSet.Mesh : SlabSet.Extra, n.Layer == SlabLayer.Top, Math.Abs(n.W.X) >= Math.Abs(n.W.Y)); var q = m.At(n.Worst); bool main = _shown.Contains(row); d.Add(new Circle(q, main ? 2.6 : 1.6, Layers.Bad) { Note = "mungon" }); if (!main) continue;
            string t = $"{RowName(row)[..RowName(row).IndexOf(' ')].Replace("Rrjeta", "rrjeta").Replace("Shtesat", "shtesat")}: duhen {n.Need:0}, janë {n.Now:0} mm²/m"; double tw = TextMetrics.Width(t, Ts, true) + 2; var c = new P2(Math.Clamp(q.X, tw / 2 + 1, w - tw / 2 - 1), q.Y + 5 < h - 3 ? q.Y + 5 : q.Y - 5); d.Add(new Hatch(WallBench.Rect(c.X - tw / 2, c.Y - 1.9, c.X + tw / 2, c.Y + 1.9), Layers.PlanMask)); d.Add(Txt(c, t, Layers.Bad, HA.Center, true));
        }
        return d;
    }

    /// <summary>Zona e panelit si shirita drejtkëndëshe (rreshtat e rasterit).</summary>
    static IEnumerable<P2[]> Runs(PlanSheet.PanelArea a)
    {
        int n = a.Mask.GetLength(0), c = a.Mask.GetLength(1); for (int j = 0; j < c; j++) for (int i = 0; i < n; i++) { if (!a.Mask[i, j]) continue; int e = i; while (e < n && a.Mask[e, j]) e++; yield return WallBench.Rect(a.Origin.X + i * a.G, a.Origin.Y + j * a.G, a.Origin.X + e * a.G, a.Origin.Y + (j + 1) * a.G); i = e; }
    }
    static List<P2> Arc(P2 a, P2 b, P2 c) { double r = (a - c).Len, t0 = Math.Atan2(a.Y - c.Y, a.X - c.X), t1 = Math.Atan2(b.Y - c.Y, b.X - c.X); if (t1 <= t0) t1 += 2 * Math.PI; int n = Math.Max(4, (int)((t1 - t0) / 0.05)); return Enumerable.Range(0, n + 1).Select(i => c + new P2(1, 0).Rot(t0 + (t1 - t0) * i / n) * r).ToList(); }

    /// <summary>Shufra përfaqësuese e çdo grupi: afër mesit, por jo në një vijë me fqinjin (mbivendosja duket).</summary>
    void Reps(List<SlabSet> seen)
    {
        var done = new List<(SlabSet S, double T, double A, double B)>(); foreach (var s in seen.OrderBy(s => s.Bars.Average(b => b.T)))
        {
            int mid = s.Count / 2, pick = mid; foreach (int c in new[] { mid, mid + 1, mid - 1, mid + 2, mid - 2, mid + 3, mid - 3 })
            {
                if (c < 0 || c >= s.Count) continue; double t = s.Bars[c].S.Dot(s.N), a = Math.Min(s.Bars[c].S.Dot(s.W), s.Bars[c].E.Dot(s.W)), b = Math.Max(s.Bars[c].S.Dot(s.W), s.Bars[c].E.Dot(s.W)); if (done.Any(o => Math.Abs(o.S.W.Dot(s.W)) > 0.99 && Math.Abs(o.T - t) < 0.6 * Math.Min(o.S.S, s.S) && o.A < b + 800 && a < o.B + 800)) continue; pick = c; break;
            }
            var p = s.Bars[pick]; done.Add((s, p.S.Dot(s.N), Math.Min(p.S.Dot(s.W), p.E.Dot(s.W)), Math.Max(p.S.Dot(s.W), p.E.Dot(s.W)))); _reps[IdOf(s)] = pick;
        }
    }
    /// <summary>Një shufër me këmbët e palosura në plan (lart → majtas shufrës, poshtë → djathtas), si te fletët.</summary>
    static void Draw(Sheet d, SlabSet s, SlabBar b, SlabMap m, string ink, double wide, double w, double h)
    {
        double leg = Math.Clamp(150 * m.K, 1.4, 4); var pts = new List<P2>(); if (b.LegS != 0) pts.Add(m.At(b.S) + s.N * (Math.Sign(b.LegS) * leg)); pts.AddRange(b.Pts.Select(m.At)); if (b.LegE != 0) pts.Add(m.At(b.E) + s.N * (Math.Sign(b.LegE) * leg));
        for (int i = 1; i < pts.Count; i++) if (WallBench.Clip(pts[i - 1], pts[i], 0, 0, w, h) is { } c) d.Add(new PLine(new[] { c.A, c.B }, false, ink, wide));
    }

    void Label(Sheet d, SlabSet s, SlabMap m, List<Box> busy, Box view, double w, double h, (SlabNote N, P2 At)? own = null)
    {
        string id = IdOf(s), ink = _sel.Contains(id) ? Layers.Live : Layers.Rebar, txt = s.Label(); bool on = ink == Layers.Live; var r = s.Bars[_reps[id]]; var u = s.W; var n = u.Perp; var (ra, re) = r.Long; if (WallBench.Clip(m.At(ra), m.At(re), 2, 2, w - 2, h - 2) is not { } vis) return; double len = (vis.B - vis.A).Len, rot = Math.Atan2(u.Y, u.X); if ((vis.B - vis.A).Dot(u) < 0) vis = (vis.B, vis.A);
        double tw = TextMetrics.Width(txt, Ts, on), full = 2 * Br + 0.8 + tw; double along = vis.A.Dot(u) + len / 2;
        if (own is { } o)
        {
            var c = m.At(o.At); var g = DrawLabel(d, s, r, c, m, on || o.N.Id == _note ? Layers.Live : Layers.Rebar, true); busy.AddRange(PlanSheet.SegBoxes(g.C - g.U * (g.W / 2), g.C + g.U * (g.W / 2), Br * 2)); _tags.Add((o.N.Id, m.From(g.C), g.U, g.W / m.K, 2 * Br / m.K)); goto placed;
        }
        foreach (int pass in on ? new[] { 0, 1, 2 } : new[] { 0, 1 })
        {
            bool whole = pass != 1; double lw = whole ? full : 2 * Br; if (!whole && len < 3) continue; foreach (double off in new[] { 0.5, 3.6 }) foreach (double f in new[] { 0.5, 0.35, 0.65, 0.2, 0.8 }) foreach (int side in new[] { 1, -1 })
            {
                if (whole && lw > len + 14 && !on) continue; var c = vis.A + (vis.B - vis.A) * f + n * (side * (off + Br)); P2 L(double x) => c + u * (x - lw / 2); var corners = new[] { L(0) + n * Br, L(lw) + n * Br, L(lw) - n * Br, L(0) - n * Br }; if (corners.Any(q => q.X < 1 || q.Y < 1 || q.X > w - 1 || q.Y > h - 1)) continue;
                var boxes = Math.Abs(u.X) > 0.97 || Math.Abs(u.Y) > 0.97 ? new List<Box> { Geo.BoundsOf(corners) } : PlanSheet.SegBoxes(L(0), L(lw), Br * 2).ToList(); if (pass < 2 && boxes.Any(b => busy.Any(o => o.Overlaps(b, 0.1)))) continue; busy.AddRange(boxes);
                if (whole || on) d.Add(new Hatch(new[] { L(-0.3) + n * Br * 0.95, L(lw + 0.3) + n * Br * 0.95, L(lw + 0.3) - n * Br * 0.95, L(-0.3) - n * Br * 0.95 }, Layers.PlanMask)); d.Add(new Circle(L(Br), Br, on ? Layers.LiveFill : Layers.White, true)); d.Add(new Circle(L(Br), Br, ink)); d.Add(Txt(L(Br), s.Nr.ToString(), ink, HA.Center, true, rot, h: 2.1)); if (whole) d.Add(Txt(L(2 * Br + 0.8), txt, on ? Layers.Live : Layers.Text, HA.Left, on, rot));
                _labels.Add((id, m.From(c), u, lw / m.K, 2 * Br / m.K)); along = c.Dot(u) - lw / 2 - 1.2; goto placed;
            }
        }
        placed: if (s.Count < 2) return;
        if (s.Bent) { var (a0, e0) = s.Bars[0].Long; var (a1, e1) = s.Bars[^1].Long; if (WallBench.Clip(m.At((a0 + e0) / 2), m.At((a1 + e1) / 2), 0, 0, w, h) is { } sl) { string th = on ? Layers.Live : Layers.BarThin; d.Add(new Line(sl.A, sl.B, th)); var tk = (sl.B - sl.A).Unit.Rot(Math.PI / 4) * 0.9; foreach (var q in new[] { sl.A, sl.B }) d.Add(new Line(q - tk, q + tk, th)); } return; }
        double lo = s.Bars.Max(x => Math.Min(m.At(x.S).Dot(u), m.At(x.E).Dot(u))), hi = s.Bars.Min(x => Math.Max(m.At(x.S).Dot(u), m.At(x.E).Dot(u))); along = lo < hi ? Math.Clamp(along, lo + Math.Min(1, (hi - lo) / 2), hi - Math.Min(1, (hi - lo) / 2)) : (lo + hi) / 2;
        var p0 = n * m.At(s.Bars[0].S).Dot(n) + u * along; var p1 = n * m.At(s.Bars[^1].S).Dot(n) + u * along; if (WallBench.Clip(p0, p1, 0, 0, w, h) is not { } dl) return; string thin = on ? Layers.Live : Layers.BarThin; d.Add(new Line(dl.A, dl.B, thin)); var tick = (u + n).Unit * 0.9; foreach (var q in new[] { p0, p1 }) if (q.X > 0 && q.Y > 0 && q.X < w && q.Y < h) d.Add(new Line(q - tick, q + tick, thin));
    }

    // ================================================================== shtresa sipër: kapëset, vizatimi, kapja

    /// <summary>Çfarë ndjek miun: grupi në lëvizje, shufra e re, kapëset dhe pika e kapur. Vizatohet mbi planin pa e rindërtuar.</summary>
    public Sheet Overlay(SlabMap m)
    {
        var d = new Sheet("mbi planin"); void Path(IEnumerable<P2> q, string layer, bool closed = false, double wide = 0) => d.Add(new PLine(q.Select(m.At).ToList(), closed, layer, wide)); void Dot(P2 q, double r = 0.9) { d.Add(new Circle(m.At(q), r, Layers.White, true)); d.Add(new Circle(m.At(q), r, Layers.Live)); }
        if (_over is { } o && !_sel.Contains(o) && Get(o) is { } hv) foreach (var b in hv.Count > 60 ? new[] { hv.Bars[_reps.GetValueOrDefault(o)] } : hv.Bars.ToArray()) Path(b.Pts, Layers.Live, false, _reps.TryGetValue(o, out int rp) && ReferenceEquals(b, hv.Bars[Math.Min(rp, hv.Count - 1)]) ? 0.8 : 0.2);
        // kufiri i zonave: i zgjedhuri, ku po shkon dhe ai që vizatohet
        if (Cut >= 0 && _line is null) Path(Fd.Cuts[_cut].Pts, Layers.Live, false, 1.1); if (_line is { } ln) Path(ln, Layers.LiveDash, false, 1.1); if (_tool == SlabTool.Zone && _pts.Count > 0) Path(_at is { } zt ? _pts.Append(zt) : _pts, Layers.LiveDash, false, 1.1);
        foreach (var (_, q) in _ghost)
        {
            var rows = q.Lines().ToList(); int step = Math.Max(1, rows.Count / 60); for (int i = 0; i < rows.Count; i += step) Path(q.Bent ? q.Verts(rows[i].T) : new[] { HandShape.Point(q, rows[i].T, rows[i].A), HandShape.Point(q, rows[i].T, rows[i].B) }, Layers.Live, false, i == rows.Count / 2 / step * step ? 0.7 : 0); Path(HandShape.Frame(q), Layers.LiveDash, true);
        }
        if (_drag is null && _ghost.Count == 0 && _tool == SlabTool.Select) foreach (var id in _sel.Take(40)) if (Form(id) is { } f) Path(HandShape.Frame(f), Layers.LiveDash, true);
        DrawNew(d, m); double arm = Arm(m); var grips = Grips(arm); if (_drag is null or "a" or "b" or "0" or "1" && _ghost.Count == 0) foreach (var (kind, at) in grips) { var q = m.At(at); if (kind == "rot") { var f = Form(_sel[0])!; var e = m.At(HandShape.Point(f, (HandShape.T0(f) + HandShape.T1(f)) / 2, HandShape.B(f))); d.Add(new Line(e, q, Layers.LiveDash)); d.Add(new Circle(q, 1.4, Layers.White, true)); d.Add(new Circle(q, 1.4, Layers.Live)); d.Add(new Circle(q, 0.4, Layers.Live, true)); } else { var b = WallBench.Rect(q.X - 1, q.Y - 1, q.X + 1, q.Y + 1); d.Add(new Hatch(b, Layers.PlanMask)); d.Add(new PLine(b, true, Layers.Live, 0.3)); } }
        if (_drag == "dritare" && _moved && _at is { } wq) { var b = new[] { _from, new P2(wq.X, _from.Y), wq, new P2(_from.X, wq.Y) }; Path(b, wq.X >= _from.X ? Layers.Live : Layers.LiveDash, true); }
        if (Single(_tool)) { if (_pts.Count == 1 && _at is { } e) Path(new[] { _pts[0], e }, Layers.Live, false, 0.7); else if (_pts.Count == 2) Path(_pts, Layers.Live, false, 0.7); }
        else if (_tool == SlabTool.Poly && _pts.Count > 0) Path(!_bent && _at is { } pe ? _pts.Append(pe) : _pts, Layers.Live, false, 0.7);
        else if (_tool == SlabTool.Grid && _pts.Count == 1 && _at is { } g) { var w = Dirs((_pts[0] + g) / 2); var v = g - _pts[0]; Path(new[] { _pts[0], _pts[0] + w[0] * v.Dot(w[0]), g, _pts[0] + w[1] * v.Dot(w[1]) }, Layers.Live, true); }
        else if (_tool is SlabTool.Move or SlabTool.Copy or SlabTool.Mirror && _pts.Count == 1 && _at is { } t) Path(new[] { _pts[0], t }, Layers.LiveDash);
        foreach (var q in _pts) Dot(q); if (_at is { } at0 && _tool != SlabTool.Select && _tool is not (SlabTool.Extra or SlabTool.Hole or SlabTool.Cut or SlabTool.Rotate or SlabTool.Label) && !(_tool == SlabTool.Dim && _pb is not null)) { Dot(at0); if (_snap.Length > 0) Tag(at0, _snap); } else if (_drag is not null && _drag != "dritare" && _at is { } q0 && _snap.Length > 0) Tag(q0, _snap); else if (_tool == SlabTool.Rotate && _at is { } q1 && _snap.Length > 0) Tag(q1, _snap); return d;
        void Tag(P2 q, string t) { var c = m.At(q) + new P2(3, 4); double tw = TextMetrics.Width(t, Ts, true) + 1.6; d.Add(new Hatch(WallBench.Rect(c.X - 0.8, c.Y - 1.8, c.X + tw, c.Y + 1.8), Layers.PlanMask)); d.Add(Txt(c, t, Layers.Live, bold: true)); }
    }
    /// <summary>Largësia e rrethit të këndit nga skaji i grupit (mm plani).</summary>
    public static double Arm(SlabMap m) => 7 / m.K;

    // ================================================================== prerja e grupit

    /// <summary>
    /// Prerja përgjatë grupit të zgjedhur: soleta me trarët që kalon, shufra me këmbët dhe sa del nga secila mbështetje. Pa grup të vetëm
    /// kthen null dhe plani merr gjithë vendin.
    /// </summary>
    public Sheet? Section(double w, double h)
    {
        if (One is not { } s) return null; int rep = _reps.GetValueOrDefault(IdOf(s), s.Count / 2); var whole = s; if (s.Bent) s = s.Pieces().MaxBy(x => x.Bars[0].Length)!; var d = new Sheet("prerja"); var b = s.Bars[Math.Min(rep, s.Count - 1)]; double a0 = Math.Min(b.S.Dot(s.W), b.E.Dot(s.W)), a1 = Math.Max(b.S.Dot(s.W), b.E.Dot(s.W)), t = b.S.Dot(s.N), len = a1 - a0; var o = s.N * t; var e = OwnerOf(SlabHand.Mid(s)) ?? S; double c0 = Cover(e);
        double side = Math.Clamp(len * 0.12, 300, 900), x0 = a0 - side, x1 = a1 + side, k = Math.Min((w - 26) / (x1 - x0), (h - 17) / (e.H + 350)), kz = Math.Min(Math.Max(k, 9 / e.H), (h - 17) / (e.H + 350)), left = (w - (x1 - x0) * k) / 2; double X(double x) => left + (x - x0) * k; double top = h - 7; double Y(double z) => top + z * kz;
        d.Add(Txt(new P2(0, h), $"PRERJA E GRUPIT {s.Nr}", bold: true, va: VA.Top, h: Th)); d.Add(Txt(new P2(TextMetrics.Width($"PRERJA E GRUPIT {s.Nr}", Th, true) + 2, h - 0.3), $"{whole.Label()}{(whole.Bent ? " · brinja më e gjatë" : "")} · {(s.Layer == SlabLayer.Top ? "sipër" : "poshtë")}", Layers.SoftText, va: VA.Top));
        // soleta me hapjet dhe skajet, trarët dhe muret që pret vija
        var solid = Runs(o, s.W, x0, x1).Select(r => (A: r.A, B: r.B)).ToList(); foreach (var (p, q) in solid) { double u0 = p <= x0 + 1 ? x0 : p - c0, u1 = q >= x1 - 1 ? x1 : q + c0; d.Add(new Hatch(WallBench.Rect(X(u0), Y(-e.H), X(u1), Y(0)), Layers.Conc)); foreach (double z in new[] { -e.H, 0 }) d.Add(new Line(new P2(X(u0), Y(z)), new P2(X(u1), Y(z)), Layers.ConcEdge)); if (u0 > x0 + 1) d.Add(new Line(new P2(X(u0), Y(-e.H)), new P2(X(u0), Y(0)), Layers.ConcEdge)); if (u1 < x1 - 1) d.Add(new Line(new P2(X(u1), Y(-e.H)), new P2(X(u1), Y(0)), Layers.ConcEdge)); }
        var sup = new List<(double A, double B)>(); foreach (var p in _sup) { var hit = Hits(p, o, s.W); for (int i = 1; i < hit.Count; i += 2) if (hit[i] > x0 && hit[i - 1] < x1) sup.Add((Math.Max(x0, hit[i - 1]), Math.Min(x1, hit[i]))); }
        var walls = Merge(sup); foreach (var (p, q) in walls) { d.Add(new Hatch(WallBench.Rect(X(p), Y(-e.H - 260), X(q), Y(0)), Layers.Beam)); foreach (double x in new[] { p, q }) if (x > x0 && x < x1) d.Add(new Line(new P2(X(x), Y(-e.H - 260)), new P2(X(x), Y(-e.H)), Layers.ConcEdge)); }
        // shufra: këmbët në lartësinë e tyre
        bool up = s.Layer == SlabLayer.Top; double zb = up ? -c0 - s.Dia / 2 : -e.H + c0 + s.Dia / 2; var ps = whole.Bent ? (0.0, 0.0) : (b.E - b.S).Dot(s.W) >= 0 ? (b.LegS, b.LegE) : (b.LegE, b.LegS); var pts = new List<P2>(); if (ps.Item1 != 0) pts.Add(new P2(X(a0), Y(zb + ps.Item1))); pts.Add(new P2(X(a0), Y(zb))); pts.Add(new P2(X(a1), Y(zb))); if (ps.Item2 != 0) pts.Add(new P2(X(a1), Y(zb + ps.Item2))); d.Add(new PLine(pts, false, Layers.Live, 0.8));
        // kuotat: nga skajet te mesi i mbështetjes (ose gjatësia), këmbët
        double y = Y(-e.H - 260) - 4; var mid = walls.Where(q => (q.A + q.B) / 2 > a0 + 50 && (q.A + q.B) / 2 < a1 - 50).ToList(); if (s.Role != SlabSet.Mesh && mid.Count == 1) { var (p, q) = mid[0]; WallBench.HDim(d, X(a0), X(p), y, Num.Cm(p - a0)); WallBench.HDim(d, X(p), X(q), y, Num.Cm(q - p)); WallBench.HDim(d, X(q), X(a1), y, Num.Cm(a1 - q)); } else WallBench.HDim(d, X(a0), X(a1), y, Num.Cm(len));
        d.Add(Txt(new P2(X(x1) + 1.5, Y(-e.H / 2)), $"h={Num.Cm(e.H)}", Layers.SoftText)); if (ps.Item1 != 0) d.Add(Txt(new P2(X(a0) - 1.5, Y(zb + ps.Item1 / 2)), Num.Cm(Math.Abs(ps.Item1)), Layers.Text, HA.Right)); if (ps.Item2 != 0) d.Add(Txt(new P2(X(a1) + 1.5, Y(zb + ps.Item2 / 2)), Num.Cm(Math.Abs(ps.Item2)))); return d;
    }
    static List<(double A, double B)> Merge(List<(double A, double B)> q) { var r = new List<(double A, double B)>(); foreach (var x in q.OrderBy(x => x.A)) if (r.Count > 0 && x.A <= r[^1].B + 5) r[^1] = (r[^1].A, Math.Max(r[^1].B, x.B)); else r.Add(x); return r; }
}
