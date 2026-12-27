using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Emrat e elementeve te prerja, të njëjtët si te planet K-SP.</summary>
public sealed class CutNames
{
    readonly Dictionary<string, (string Mark, string Size)> _n = new();
    public (string Mark, string Size) Of(Element e) => _n.TryGetValue(e.Id, out var x) ? x : (e.Mark, "");
    public static CutNames From(VkProject p, Urim r, List<PlanSheet.Floor>? floors = null)
    {
        var res = new CutNames();
        foreach (var fl in floors ?? PlanSheet.Floors(p, r))
        {
            foreach (var b in fl.Beams) foreach (var id in b.Also.Prepend(b.Id)) res._n.TryAdd(id, (b.Label, b.Size));
            foreach (var c in fl.Cuts) if (c.Id.Length > 0) res._n.TryAdd(c.Id, (c.Mark, c.Column ? c.Size : "t=" + c.Size));
            foreach (var s in fl.Slabs) if (s.Id.Length > 0) res._n.TryAdd(s.Id, (s.Ramp is { } rp ? $"RAMPË {s.Mark} i={rp.SlopeText}%" : s.Kind == SlabKind.Raft ? "PLLAKA" : s.Mark, $"h={Num.Cm(s.H)}"));
        }
        // elementet e njëjta në kate të tjera (katet tip vizatohen një herë): emri nga tipi dhe vendi
        foreach (var g in p.Elements.Where(e => e.Cat is Cat.Beam or Cat.Column or Cat.Wall or Cat.Slab).GroupBy(e => (e.Cat, e.Type, X: Math.Round((e.P1.X + e.P2.X) / 2 / 50), Y: Math.Round((e.P1.Y + e.P2.Y) / 2 / 50), Q: e.Outline.Count == 0 ? 0 : Math.Round(e.Outline.Average(q => q.X + 3 * q.Y) / 50))))
        {
            var known = g.FirstOrDefault(e => res._n.ContainsKey(e.Id)); if (known is null) continue; foreach (var e in g) res._n.TryAdd(e.Id, res._n[known.Id]);
        }
        return res;
    }
}

/// <summary>Vizatimi i një prerjeje (<see cref="CutModel"/>) në mm letre: betoni, çfarë duket pas, toka, akset, kuotat, etiketat dhe hekuri.</summary>
public sealed class CutView
{
    static P2 V(double x, double y) => new(x, y);
    readonly CutModel _m; readonly CutPage _pg; readonly CutNames _names; readonly double _sc; readonly Box _w; readonly bool _detail, _storey; readonly IReadOnlyList<CutDetail> _marks;
    readonly Drawing _d; readonly List<Box> _busy = new(); readonly List<Box> _soft = new(); readonly List<CutRun> _runs;
    /// <summary>Vija e betonit që ka mbetur nga dritarja (mm model).</summary>
    readonly List<List<P2>> _con; readonly Region2.Set _conSet;

    CutView(CutModel m, CutPage pg, double sc, Box w, CutNames names, List<CutRun>? runs, bool detail, string name, IReadOnlyList<CutDetail>? marks)
    {
        _marks = marks ?? Array.Empty<CutDetail>();
        _m = m; _pg = pg; _sc = sc; _w = w; _names = names; _detail = detail; _storey = !pg.Whole || detail; _d = new Drawing(name) { Name = name };
        _con = Clip(m.Concrete, w); _conSet = Region2.Of(_con);
        _runs = (runs ?? new()).Where(x => pg.On(x.Part)).ToList();
    }

    P2 T(P2 q) => q / _sc;
    static List<P2> Rect(Box b) => new() { b.Min, V(b.MaxX, b.MinY), b.Max, V(b.MinX, b.MaxY) };
    static List<List<P2>> Clip(List<List<P2>> l, Box w)
    {
        if (l.Count == 0) return l; var b = Geo.BoundsOf(l.SelectMany(q => q)); if (b.MinX >= w.MinX && b.MaxX <= w.MaxX && b.MinY >= w.MinY && b.MaxY <= w.MaxY) return l;
        return Region2.And(new[] { Region2.Of(l) }, new[] { Region2.Of(Rect(w)) });
    }
    static (P2 A, P2 B)? Clip(P2 a, P2 b, Box w)
    {
        double t0 = 0, t1 = 1; var d = b - a;
        foreach (var (v, k) in new[] { (a.X - w.MinX, d.X), (w.MaxX - a.X, -d.X), (a.Y - w.MinY, d.Y), (w.MaxY - a.Y, -d.Y) })
        {
            if (Math.Abs(k) < 1e-9) { if (v < 0) return null; continue; }
            double t = -v / k; if (k > 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t);
        }
        return t1 - t0 < 1e-9 ? null : (a + d * t0, a + d * t1);
    }

    /// <summary>Dritarja e fletës: gjithë prerja, ose katet e zgjedhura me 90 cm nga elementet poshtë dhe lart.</summary>
    public static Box Window(CutModel m, CutPage pg)
    {
        double side = m.Soil.Count > 0 ? 1500 : 300, low = m.Soil.Count > 0 ? m.Soil.SelectMany(l => l).Min(q => q.Y) : m.Box.MinY - 200;
        var all = new Box(m.Box.MinX - side, low, m.Box.MaxX + side, m.Box.MaxY + 10);
        if (pg.Levels is null) return all; var at = m.Levels.Select((l, i) => (l, i)).Where(x => x.l.Ids.Any(pg.Levels.Contains)).Select(x => x.i).ToList(); if (at.Count == 0) return all;
        int i0 = at.Min(), i1 = at.Max(); double z0 = i0 == 0 ? all.MinY : m.Levels[i0 - 1].Z - 900, z1 = m.Levels[i1].Z + 900;
        // themeli duket i plotë, me tokën poshtë tij
        if (z0 < m.Box.MinY + 600 || i0 == 1 && m.Pieces.Any(x => x.E.Cat != Cat.Wall && x.E.Cat != Cat.Column && x.Box.MinY < z0 && x.Box.MaxY > z0 + 300)) z0 = all.MinY;
        // vetëm gjerësia e këtyre kateve: nëntoka mund të jetë shumë më e gjerë se katet lart
        z1 = Math.Min(z1, all.MaxY); var w = new Box(all.MinX, z0, all.MaxX, z1); var x = Box.Empty; foreach (var b in m.Pieces.Select(p => p.Box).Concat(m.Behind.Where(b => b.Dist < 3000).Select(b => b.Box)).Where(b => b.Overlaps(w, -5))) x.Add(b); if (x.IsEmpty) return w;
        double s = m.Soil.Any(l => Geo.BoundsOf(l).Overlaps(w, -5)) ? 1500 : 300; return new Box(Math.Max(all.MinX, x.MinX - s), z0, Math.Min(all.MaxX, x.MaxX + s), z1);
    }

    /// <param name="runs">Hekuri (<see cref="CutBars.Of"/>); null = pa armim.</param>
    public static Drawing Draw(CutModel m, CutPage pg, double sc, CutNames names, List<CutRun>? runs, string title, Box? window = null, IReadOnlyList<CutDetail>? marks = null)
    {
        var v = new CutView(m, pg, sc, window ?? Window(m, pg), names, runs, window is not null, window is not null ? "detaji" : "prerja", marks); if (m.Box.IsEmpty) return v._d;
        v.Ground(); v.Body(); v.Bars();
        if (window is null) { v.Axes(); v.Heights(); }
        v.Marks(); v.Spans(); if (v._detail) v.Sizes(); if (pg.On(CutPage.Labels)) v.Labels(); v.Numbers();
        v._d.LineGaps(new[] { Layers.Grid, Layers.Thin }); var e = v._d.Extents;
        v._d.ViewTitle(V(e.MinX, e.MaxY + 5), title, $"SH. 1:{Num.F(sc, "0")}"); return v._d;
    }

    // ================================================================= betoni, toka

    void Fill(List<List<P2>> loops, string layer)
    {
        foreach (var l in loops.Where(l => Geo.Area(l) > 0))
            _d.Add(new Hatch(l.Select(T).ToList(), layer) { Holes = loops.Where(h => Geo.Area(h) < 0 && Geo.Inside(l, h[0]) && !loops.Any(k => k != l && Geo.Area(k) > 0 && Geo.Area(k) < Geo.Area(l) && Geo.Inside(k, h[0]) && Geo.Inside(l, k[0]))).Select(h => (IReadOnlyList<P2>)h.Select(T).ToList()).ToList() });
    }

    void Ground()
    {
        if (!_pg.On(CutPage.Earth)) return; var soil = Clip(_m.Soil, _w); if (soil.Count == 0 && _m.Lean.Count == 0) return; Fill(soil, Layers.DigFill); var lean = Clip(_m.Lean, _w); Fill(lean, Layers.LeanFill);
        foreach (var l in lean) _d.Add(new PLine(l.Select(T).ToList(), true, Layers.Thin));
        foreach (var l in soil)
            for (int i = 0; i < l.Count; i++)
            {
                var (a, b) = (l[i], l[(i + 1) % l.Count]); if (Math.Abs(a.Y - _m.Ground) > 2 || Math.Abs(b.Y - _m.Ground) > 2) continue; if (a.X > b.X) (a, b) = (b, a); double x0 = a.X / _sc, x1 = b.X / _sc, y = a.Y / _sc; if (x1 - x0 < 1) continue;
                _d.L(V(x0, y), V(x1, y), Layers.Soil); for (double x = x0 + 1.4; x <= x1; x += 2.4) _d.L(V(x, y), V(x - 1.1, y - 1.1), Layers.Soil);
            }
    }

    void Body()
    {
        if (_pg.On(CutPage.Behind)) foreach (var (a, b) in _m.Back) if (Clip(a, b, _w) is { } s) _d.L(T(s.A), T(s.B), Layers.Thin);
        Fill(_con, Layers.ConcreteFill);
        bool Edge(P2 a, P2 b) => Math.Abs(a.Y - b.Y) < 0.5 && (Math.Abs(a.Y - _w.MinY) < 0.5 || Math.Abs(a.Y - _w.MaxY) < 0.5) || Math.Abs(a.X - b.X) < 0.5 && (Math.Abs(a.X - _w.MinX) < 0.5 || Math.Abs(a.X - _w.MaxX) < 0.5);
        foreach (var l in _con)
        {
            var cut = Enumerable.Range(0, l.Count).Where(i => Edge(l[i], l[(i + 1) % l.Count])).ToList(); if (cut.Count == 0) { _d.Add(new PLine(l.Select(T).ToList(), true, Layers.Concrete)); continue; }
            for (int k = 0; k < cut.Count; k++)
            {
                int from = cut[k] + 1, to = cut[(k + 1) % cut.Count]; if (to < from) to += l.Count; if (to - from < 1) { if (to < from) continue; }
                var pts = Enumerable.Range(from, to - from + 1).Select(i => T(l[i % l.Count])).ToList(); if (pts.Count > 1) _d.Add(new PLine(pts, false, Layers.Concrete));
                Break(T(l[cut[k]]), T(l[(cut[k] + 1) % l.Count]));
            }
        }
    }

    /// <summary>Vija e thyer ku vizatimi ndërpritet.</summary>
    void Break(P2 a, P2 b)
    {
        var u = (b - a).Unit; double len = (b - a).Len; var n = u.Perp; a = a - u * 1.2; b = b + u * 1.2; var m = (a + b) / 2; double z = Math.Min(0.8, len / 4);
        _d.Add(new PLine(new[] { a, m - u * z, m - u * (z / 2) + n * 1.1, m + u * (z / 2) - n * 1.1, m + u * z, b }, false, Layers.Thin));
    }

    void Bars()
    {
        foreach (var x in _runs)
        {
            foreach (var (a, b, dia) in x.Lines) if (Clip(a, b, _w) is { } s) _d.Add(new PLine(new[] { T(s.A), T(s.B) }, false, x.Stirrup ? Layers.Stirrup : Layers.Bar, Math.Max(x.Stirrup ? 0.18 : 0.25, dia / _sc)));
            foreach (var (c, dia) in x.Dots) if (_w.Contains(c)) _d.Add(new Circle(T(c), Math.Max(0.3, dia / 2 / _sc), Layers.BarDot, true));
        }
    }

    // ================================================================= akset, kuotat

    double Left => _w.MinX / _sc; double Right => _w.MaxX / _sc; double Top => _w.MaxY / _sc; double Bot => _w.MinY / _sc;
    static Box Of(Prim t) { var b = Box.Empty; t.Extend(ref b); return b; }

    /// <summary>Akset që bien brenda dritares.</summary>
    IEnumerable<(double S, string Name)> Seen => _m.Axes.Where(a => a.S >= _w.MinX - 1 && a.S <= _w.MaxX + 1);

    void Axes()
    {
        if (!_pg.On(CutPage.Axes)) return; var rows = new List<double>();
        foreach (var (s, name) in Seen)
        {
            double x = s / _sc; int k = 0; while (k < rows.Count && x - rows[k] < 6.8) k++; if (k == rows.Count) rows.Add(x); else rows[k] = x;
            double y = Top + 7 + k * 7; _d.L(V(x, Bot - 2), V(x, y), Layers.Grid); _d.GridBubble(V(x, y + 3), name); _busy.Add(new Box(x - 3, y, x + 3, y + 6)); _soft.Add(new Box(x - 0.3, Bot, x + 0.3, Top));
        }
    }

    /// <summary>Kutitë e detajeve me shkronjën e tyre.</summary>
    void Marks()
    {
        int i = 0;
        foreach (var t in _marks)
        {
            var b = t.Box; _d.Add(new PLine(Rect(b).Select(T).ToList(), true, Layers.Hidden)); string s = ((char)('A' + i++ % 26)).ToString(); Box at = Box.Empty; Text? best = null;
            foreach (var (q, ha, va) in new[] { (V(b.MaxX, b.MaxY), HA.Left, VA.Top), (V(b.MinX, b.MaxY), HA.Right, VA.Top), (V(b.MaxX, b.MinY), HA.Left, VA.Bottom), (V(b.MinX, b.MinY), HA.Right, VA.Bottom) }) { var x = new Text(T(q) + V(ha == HA.Left ? 0.8 : -0.8, 0), 3, s, Layers.Title, ha, va, 0, true); var o = Of(x); if (best is not null && (_busy.Any(k => k.Overlaps(o, 0.5)) || Hits(o))) continue; if (best is null || !_busy.Any(k => k.Overlaps(o, 0.5)) && !Hits(o)) { bool ok = !_busy.Any(k => k.Overlaps(o, 0.5)) && !Hits(o); best = x; at = o; if (ok) break; } }
            _d.Add(best!); _busy.Add(at);
        }
    }

    /// <summary>Copat e betonit në një kuotë: (nga, deri).</summary>
    List<(double A, double B)> Scan(double z)
    {
        var x = new List<double>(); foreach (var (a, b) in _conSet.Segs) if (a.Y > z != b.Y > z) x.Add(a.X + (b.X - a.X) * (z - a.Y) / (b.Y - a.Y)); x.Sort();
        var r = new List<(double, double)>(); for (int i = 0; i + 1 < x.Count; i += 2) if (x[i + 1] - x[i] > 1) r.Add((x[i], x[i + 1])); return r;
    }

    bool Chain(List<double> at, double y, bool vertical)
    {
        var l = at.Select(v => Math.Round(v, 1)).Distinct().OrderBy(v => v).ToList(); for (int i = l.Count - 1; i > 0; i--) if (l[i] - l[i - 1] < 10) l.RemoveAt(i); if (l.Count < 2) return false; var dims = new List<Dim>();
        for (int i = 1; i < l.Count; i++) dims.Add(vertical ? new Dim(V(y, l[i - 1] / _sc), V(y, l[i] / _sc), 0, _sc, Layers.Dim) : new Dim(V(l[i - 1] / _sc, y), V(l[i] / _sc, y), 0, _sc, Layers.Dim));
        int n0 = _d.Items.Count; _d.DimRow(dims); foreach (var t in _d.Items.Skip(n0)) _busy.Add(Of(t)); return true;
    }

    void Heights()
    {
        var lv = _m.Levels.Where(l => l.Z >= _w.MinY - 1 && l.Z <= _w.MaxY + 1).ToList(); double body = _m.Box.MinX / _sc, x = Left - 5;
        double? bot = _m.Pieces.Where(p => p.Found && p.Box.MinY >= _w.MinY && lv.Count > 0 && p.Box.MinY < lv[0].Z - 50).Select(p => (double?)p.Box.MinY).Min();
        if (_pg.On(CutPage.Heights) && lv.Count > 0)
        {
            var zs = lv.Select(l => l.Z).ToList(); if (bot is { } z0) zs.Add(z0);
            if (_storey && lv.Count > 1)
            {
                // lartësia e lirë dhe trashësitë te fusha më e gjerë
                var c = new List<double>(zs); foreach (var s in _m.Pieces.Where(p => p.E.Cat == Cat.Slab && lv.Any(l => Math.Abs(l.Z - p.Box.MaxY) < 30)).GroupBy(p => Math.Round(p.Box.MaxY)).Select(g => g.MaxBy(p => p.Box.W)!)) if (s.Box.MinY > _w.MinY) c.Add(s.Box.MinY);
                if (c.Count > zs.Count && Chain(c, x, true)) x -= 7;
            }
            if (Chain(zs, x, true)) x -= 7; if (zs.Distinct().Count() > 2) Chain(new() { zs.Min(), zs.Max() }, x, true);
        }
        if (!_pg.On(CutPage.Levels0)) return; var marks = lv.Select(l => (l.Z, l.Name)).ToList(); if (bot is { } zb) marks.Add((zb, "fundi i themelit")); double last = double.MinValue; int col = 0;
        foreach (var (z, name) in marks.OrderBy(q => q.Z))
        {
            double y = z / _sc; col = y - last < 8.5 ? col + 1 : 0; last = y; double x0 = Right - 2, x1 = Right + 4 + col * 34; _d.L(V(x0, y), V(x1 + 12, y), Layers.Level); _d.LevelMark(V(x1 + 3, y), Num.Level(z), name, false);
        }
        if (_pg.On(CutPage.Earth) && _m.Soil.Count > 0 && _m.Ground > _w.MinY && _m.Ground < _w.MaxY) { var t = new Text(V(Left + 1, _m.Ground / _sc + 0.8), 1.8, $"toka {Num.Level(_m.Ground)}", Layers.Text); _d.Add(t); _busy.Add(Of(t)); }
    }

    /// <summary>Hapësirat: faqet e trarëve, mureve dhe kolonave (një kat), akset dhe gjithsej.</summary>
    void Spans()
    {
        if (!_pg.On(CutPage.Spans)) return; double y = Bot - 7;
        if (_storey)
        {
            // pak nën soletën më të trashë të katit të sipërm
            var slab = _m.Pieces.Where(p => p.E.Cat == Cat.Slab && p.Box.MaxY <= _w.MaxY && p.Box.MinY > _w.MinY).ToList(); var top = slab.Count == 0 ? new() : slab.Where(p => p.Box.MaxY > slab.Max(q => q.Box.MaxY) - 60).ToList();
            if (top.Count > 0) { var s = Scan(top.Min(p => p.Box.MinY) - 40); if (s.Count is > 1 and < 60 && Chain(s.SelectMany(q => new[] { q.A, q.B }).ToList(), y, false)) y -= 6; }
        }
        if (_detail) return; var ax = _pg.On(CutPage.Axes) ? Seen.Select(a => a.S).ToList() : new(); if (_con.Count == 0) return; var cb = Geo.BoundsOf(_con.SelectMany(l => l)); double b0 = cb.MinX, b1 = cb.MaxX;
        if (ax.Count > 1) { if (Chain(ax, y, false)) y -= 6; }
        Chain(new() { b0, b1 }, y, false);
    }

    /// <summary>Përmasat e detajit: gjerësia dhe lartësia e trarëve, trashësia e soletës, kolona.</summary>
    void Sizes()
    {
        if (!_pg.On(CutPage.Sizes)) return;
        foreach (var b in _m.Pieces.Where(p => p.Across && p.E.Cat == Cat.Beam && _w.Contains(p.Box.Min) && _w.Contains(p.Box.Max))) { var x = new Dim(V(b.Box.MaxX / _sc, b.Box.MinY / _sc), V(b.Box.MaxX / _sc, b.Box.MaxY / _sc), -9, _sc, Layers.Dim); _d.Add(x); _busy.Add(Of(x)); var y = new Dim(V(b.Box.MinX / _sc, b.Box.MinY / _sc), V(b.Box.MaxX / _sc, b.Box.MinY / _sc), -9, _sc, Layers.Dim); _d.Add(y); _busy.Add(Of(y)); }
        // trashësitë te skaji ku prerja e detajit kalon nëpër soletë: majtas, përndryshe djathtas
        foreach (var (x, at) in new[] { (_w.MinX + 2, Left - 5), (_w.MaxX - 2, Right + 5) })
        {
            var y = new List<double>(); foreach (var (a, b) in _conSet.Segs) if (a.X > x != b.X > x) y.Add(a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X)); y.Sort(); bool any = false;
            for (int i = 0; i + 1 < y.Count; i += 2) if (y[i] > _w.MinY + 5 && y[i + 1] < _w.MaxY - 5) any |= Chain(new() { y[i], y[i + 1] }, at, true); if (any) break;
        }
    }

    // ================================================================= etiketat

    bool Put(string s, double h, IEnumerable<(P2 At, HA Ha, VA Va, double Rot)> at, bool bold = false, bool avoid = true)
    {
        // së pari larg akseve dhe vijave pas prerjes, pastaj larg akseve, në fund ku ka vend
        for (int pass = 0; pass < 3; pass++)
            foreach (var c in at)
            {
                var t = new Text(c.At, h, s, Layers.Text, c.Ha, c.Va, c.Rot, bold); var b = Of(t); if (b.MinX < Left - 1 || b.MaxX > Right + 1 || b.MinY < Bot - 1 || b.MaxY > Top + 6) continue;
                if (_busy.Any(q => q.Overlaps(b, 0.4)) || pass < 2 && _soft.Any(q => q.Overlaps(b, 0.2)) || avoid && Hits(b) || pass == 0 && avoid && Cuts(_m.Back, b, 0.2)) continue; _d.Add(t); _busy.Add(b); return true;
            }
        return false;
    }
    /// <summary>Kutia (mm letre) prek betonin e prerë.</summary>
    bool Hits(Box b)
    {
        return Cuts(_conSet.Segs, b, 0.3) || _conSet.Has(b.Center * _sc);
    }
    /// <summary>Një nga vijat (mm model) kalon nëpër kutinë (mm letre) ose më afër se <paramref name="air"/> mm.</summary>
    bool Cuts(IEnumerable<(P2 A, P2 B)> lines, Box b, double air)
    {
        var w = new Box((b.MinX - air) * _sc, (b.MinY - air) * _sc, (b.MaxX + air) * _sc, (b.MaxY + air) * _sc);
        return lines.Any(s => Math.Max(s.A.X, s.B.X) > w.MinX && Math.Min(s.A.X, s.B.X) < w.MaxX && Math.Max(s.A.Y, s.B.Y) > w.MinY && Math.Min(s.A.Y, s.B.Y) < w.MaxY && Clip(s.A, s.B, w) is not null);
    }

    void Labels()
    {
        string Txt(Element e) { var (m, s) = _names.Of(e); return (m + " " + s).Trim(); } var once = new HashSet<string>(); bool bars = _runs.Count > 0; double h = 1.8; var vis = _m.Pieces.Where(p => p.Box.Overlaps(_w, 0)).ToList();
        double Cx(double a, double b) => (Math.Max(a, _w.MinX) + Math.Min(b, _w.MaxX)) / 2 / _sc;
        // trarët: poshtë seksionit, ose poshtë mesit të hapësirës kur vija shkon përgjatë tyre
        foreach (var p in vis.Where(p => p.E.Cat == Cat.Beam).OrderBy(p => p.Box.MinX))
        {
            string s = Txt(p.E); if (s.Length == 0 || p.Box.MinY < _w.MinY || !once.Add($"{s}|{Math.Round(p.Box.MinY / 100)}|{(p.Across ? Math.Round(p.Box.MinX / 300) : 0)}")) continue; double y = p.Box.MinY / _sc - 0.9, a = p.Box.MinX / _sc, b = p.Box.MaxX / _sc, c = Cx(p.Box.MinX, p.Box.MaxX);
            Put(s, h, p.Across ? new[] { (V(c, y), HA.Center, VA.Top, 0.0), (V(a, y), HA.Left, VA.Top, 0.0), (V(b, y), HA.Right, VA.Top, 0.0), (V(b + 0.8, y + 1.5), HA.Left, VA.Top, 0.0), (V(a - 0.8, y + 1.5), HA.Right, VA.Top, 0.0), (V(b + 0.8, y), HA.Left, VA.Top, 0.0), (V(a - 0.8, y), HA.Right, VA.Top, 0.0), (V(c, y - 2.6), HA.Center, VA.Top, 0.0) }
                                   : new[] { 0, -0.12, 0.12, -0.25, 0.25, -0.35, 0.35 }.Select(k => (V(c + k * (b - a), y), HA.Center, VA.Top, 0.0)));
        }
        // soletat: mbi fushën më të gjerë, një herë për çdo lloj në kat; themelet: nën ta
        foreach (var g in vis.Where(p => p.E.Cat is Cat.Slab or Cat.Foundation).GroupBy(p => (S: Txt(p.E), Z: Math.Round(p.Box.MaxY / 100))))
        {
            if (g.Key.S.Length == 0) continue; var top = g.MaxBy(p => p.Box.W)!; bool found = top.Found;
            var slots = new List<(double A, double B)>();
            foreach (var p in g.SelectMany(p => p.Loops.Where(l => l.Count > 2).Select(Geo.BoundsOf))) { double a = Math.Max(p.MinX, _w.MinX), e = Math.Min(p.MaxX, _w.MaxX); if (e <= a) continue; foreach (var (x0, x1) in Scan(top.Box.MaxY + 60).Where(q => q.B > a && q.A < e)) { if (x0 > a) slots.Add((a, x0)); a = Math.Max(a, x1); } if (e > a) slots.Add((a, e)); }
            foreach (var (a, b) in slots.OrderByDescending(q => q.B - q.A).Take(6))
            {
                double c = (a + b) / 2 / _sc, w = (b - a) / _sc, y0 = top.Box.MinY / _sc, y1 = top.Box.MaxY / _sc; bool ramp = g.Key.S.StartsWith("RAMP", StringComparison.Ordinal);
                var up = new[] { 0, -0.15, 0.15, -0.28, 0.28, -0.38, 0.38 }.Select(k => (V(c + k * w, y1 + 0.9), HA.Center, VA.Bottom, 0.0)); double Mid(double x) { var y = top.Loops.SelectMany(l => l.Select((q, i) => (A: q, B: l[(i + 1) % l.Count]))).Where(q => q.A.X > x * _sc != q.B.X > x * _sc).Select(q => q.A.Y + (q.B.Y - q.A.Y) * (x * _sc - q.A.X) / (q.B.X - q.A.X)).OrderBy(q => q).ToList(); return y.Count > 1 ? (y[0] + y[1]) / 2 / _sc : (y0 + y1) / 2; } var mid = new[] { 0, -0.2, 0.2 }.Select(k => (V(c + k * w, Mid(c + k * w)), HA.Center, VA.Middle, 0.0)); var under = new[] { 0, -0.2, 0.2 }.Select(k => (V(c + k * w, y0 - 1.6), HA.Center, VA.Top, 0.0));
                if (found && !bars && y1 - y0 > 3.4 ? Put(g.Key.S, 2.2, mid, true, false) : found && Put(g.Key.S, 2.0, up, true) || Put(g.Key.S, h, ramp || !found ? up : under)) break;
            }
        }
        // kolonat dhe muret: te kati më i ulët dhe ku ndryshon seksioni, shkrim i rrotulluar
        var seen = new Dictionary<(double, bool), string>();
        foreach (var p in vis.Where(p => p.E.Cat is Cat.Column or Cat.Wall && (p.Across || p.E.Cat == Cat.Column)).OrderBy(p => p.Box.MinY))
        {
            string s = Txt(p.E); var key = (Math.Round(p.Box.Center.X / 400), p.E.Cat == Cat.Wall); if (s.Length == 0 || seen.GetValueOrDefault(key) == s) continue; double z0 = Math.Max(p.Box.MinY, _w.MinY) / _sc, z1 = Math.Min(p.Box.MaxY, _w.MaxY) / _sc, len = z1 - z0, a = p.Box.MinX / _sc, b = p.Box.MaxX / _sc; if (len < 8) continue;
            var inside = bars || b - a < 2.8 ? Array.Empty<(P2, HA, VA, double)>() : new[] { 0.45, 0.6, 0.3 }.Select(k => (V((a + b) / 2, z0 + k * len), HA.Center, VA.Middle, Math.PI / 2)).ToArray(); if (inside.Length > 0 && Put(s, h, inside, false, false)) { seen[key] = s; continue; }
            if (Put(s, h, new[] { 0.45, 0.6, 0.3 }.SelectMany(k => new[] { (V(a - 0.8, z0 + k * len), HA.Center, VA.Bottom, Math.PI / 2), (V(b + 0.8, z0 + k * len), HA.Center, VA.Top, Math.PI / 2) }))) seen[key] = s;
        }
        // muret përgjatë vijës dhe shkallët
        foreach (var g in vis.Where(p => p.E.Cat == Cat.Wall && !p.Across).GroupBy(p => Txt(p.E))) { if (g.Key.Length == 0) continue; var p = g.OrderBy(q => q.Box.MinY).First(); double z0 = Math.Max(p.Box.MinY, _w.MinY) / _sc, z1 = Math.Min(p.Box.MaxY, _w.MaxY) / _sc, a = Math.Max(p.Box.MinX, _w.MinX) / _sc, b = Math.Min(p.Box.MaxX, _w.MaxX) / _sc; if (!bars && b - a > TextMetrics.Width(g.Key, h) + 1) Put(g.Key, h, new[] { 0.5, 0.35, 0.65 }.Select(k => (V((a + b) / 2, z0 + k * (z1 - z0)), HA.Center, VA.Middle, 0.0)), false, false); else Put(g.Key, h, new[] { 0.45, 0.6, 0.3, 0.75 }.SelectMany(k => new[] { (V(a - 0.8, z0 + k * (z1 - z0)), HA.Center, VA.Bottom, Math.PI / 2), (V(b + 0.8, z0 + k * (z1 - z0)), HA.Center, VA.Top, Math.PI / 2) })); }
    }

    // ================================================================= numrat e hekurave

    /// <summary>Numri i pozicionit me vijë treguese, jashtë betonit dhe jo mbi tekste; çdo lloj një herë.</summary>
    void Numbers()
    {
        if (_runs.Count == 0) return; var leads = new List<(P2 A, P2 B)>(); double r = 2.0;
        foreach (var x in _runs)
        {
            var pts = x.Lines.Select(s => Clip(s.A, s.B, _w)).Where(s => s is not null).Select(s => s!.Value).OrderByDescending(s => (s.B - s.A).Len).Take(6).SelectMany(s => new[] { 0.5, 0.3, 0.7, 0.15, 0.85 }.Select(k => s.A + (s.B - s.A) * k)).ToList();
            var dots = x.Dots.Where(q => _w.Contains(q.C)).Select(q => q.C).ToList(); int step = Math.Max(1, dots.Count / 14); for (int i = 0; i < dots.Count; i += step) pts.Add(dots[i]); if (pts.Count == 0) continue;
            double tw = TextMetrics.Width(x.Spec, 1.8); (double Cost, P2 A, P2 C, bool L)? best = null;
            foreach (var q in pts.Take(44))
            {
                var a = T(q);
                foreach (double dist in new[] { 5.0, 8, 11, 15, 20, 26 })
                    foreach (int ang in new[] { 60, 120, -60, -120, 30, 150, -30, -150, 90, -90 })
                    {
                        double cost = dist + (Math.Abs(ang) == 90 ? 1.5 : 0); if (best is { } b0 && cost >= b0.Cost) continue; var c = a + V(dist * Math.Cos(ang * Math.PI / 180), dist * Math.Sin(ang * Math.PI / 180)); bool left = Math.Abs(ang) > 90;
                        var box = left ? new Box(c.X - r - 0.8 - tw, c.Y - r, c.X + r, c.Y + r) : new Box(c.X - r, c.Y - r, c.X + r + 0.8 + tw, c.Y + r); if (box.MinX < Left - 2 || box.MaxX > Right + 2 || box.MinY < Bot - 1 || box.MaxY > Top + 5) continue;
                        if (_busy.Any(o => o.Overlaps(box, 0.5)) || Hits(box)) continue; if (_soft.Any(o => o.Overlaps(box, 0.1))) { cost += 3; if (best is { } b1 && cost >= b1.Cost) continue; }
                        if (_busy.Any(o => Clip(a, c, o) is not null) || leads.Any(l => Geo.Intersect(a, c, l.A, l.B, out _)) || leads.Any(l => Clip(l.A, l.B, box) is not null)) continue; best = (cost, a, c, left);
                    }
            }
            if (best is not { } w) continue; var u = (w.C - w.A).Unit; _d.L(w.A, w.C - u * r, Layers.BarThin); _d.Bubble(w.C, x.Nr, r); leads.Add((w.A, w.C));
            _d.T(w.C + V(w.L ? -r - 0.8 : r + 0.8, 0), 1.8, x.Spec, Layers.Text, w.L ? HA.Right : HA.Left, VA.Middle); _busy.Add(w.L ? new Box(w.C.X - r - 0.8 - tw, w.C.Y - r, w.C.X + r, w.C.Y + r) : new Box(w.C.X - r, w.C.Y - r, w.C.X + r + 0.8 + tw, w.C.Y + r));
        }
    }
}
