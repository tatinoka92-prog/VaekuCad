using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>Pamja e hapit 3: fushat me ngjyrën e përdorimit nën vijat e planit, muret ndarëse, vijat dhe pikat me vlerat e tyre sipër.</summary>
sealed partial class PlanCanvas
{
    static readonly Color Brick = Color.FromRgb(217, 137, 107), BrickInk = Color.FromRgb(138, 74, 51);

    /// <summary>Ngjyra e përdorimit, e njëjta te plani dhe te paneli.</summary>
    public static Color UseColor(string use) => use switch
    {
        "banim" => Color.FromRgb(213, 230, 211), "ballkon" => Color.FromRgb(246, 226, 179), "shkallë" => Color.FromRgb(243, 207, 196), "zyrë" => Color.FromRgb(207, 224, 243),
        "garazh" or "kamion" => Color.FromRgb(227, 223, 240), "dyqan" or "qendër" => Color.FromRgb(250, 215, 180), "magazinë" => Color.FromRgb(217, 208, 190), "pishinë" => Color.FromRgb(190, 226, 240), "çati" => Color.FromRgb(224, 224, 224),
        _ => Color.FromRgb(236, 212, 230),
    };

    /// <summary>Harta: nga e lehta (verdhë e çelët) te e rënda (e kuqe), sipas kN/m² gjithsej.</summary>
    static Color Heat(double t)
    {
        t = Math.Clamp(t, 0, 1); (double R, double G, double B)[] c = { (255, 247, 214), (253, 204, 128), (240, 128, 92), (196, 52, 52) }; double x = t * (c.Length - 1); int i = Math.Min((int)x, c.Length - 2); x -= i;
        byte M(double a, double b) => (byte)Math.Round(a + (b - a) * x); return Color.FromRgb(M(c[i].R, c[i + 1].R), M(c[i].G, c[i + 1].G), M(c[i].B, c[i + 1].B));
    }
    static double Total(LoadField f) => f.G1 + f.Design.G + f.Design.Q;
    static string Kn(double v) => Num.F(v, "0.0#");

    void DrawFields(DrawingContext dc, PlanEditor ed)
    {
        if (ed.LoadsNow is not { } p || p.Fields.Count == 0) return; double lo = p.Fields.Min(Total), hi = Math.Max(lo + 0.5, p.Fields.Max(Total));
        foreach (var f in p.Fields.Where(f => f.Rings.Count > 0)) dc.DrawGeometry(Br(ed.LoadMap ? Heat((Total(f) - lo) / (hi - lo)) : UseColor(f.Use.Key)), null, Shape(f.Rings[0], f.Rings.Skip(1)));
        foreach (var z in p.Items.Count == 0 && ed.S.Live.Loads is null ? Array.Empty<LoadItem>() : Loads.On(ed.S.Live, ed.Level.Id).Where(l => l.Kind == LoadKinds.Zone && l.Pts.Count > 2)) if (!ed.LoadMap) dc.DrawGeometry(Br(UseColor(z.Use)), null, Shape(z.Pts));
    }

    /// <summary>Etiketa e bardhë me kornizë (vlera) ose blu (e zgjedhura).</summary>
    /// <param name="places">Vendet e mundshme sipas radhës (qendra e etiketës, me gjysmat e saj); merret i pari pa përplasje.</param>
    void Note2(DrawingContext dc, string s, bool blue, List<Rect> used, double size, Func<double, double, IEnumerable<Point>> places)
    {
        var ft = Ft(s, size, blue ? Brushes.White : Br(Ui.Ink)); double w = ft.Width / 2 + 7, h = ft.Height / 2 + 3; Rect At(Point p) => new(p.X - w, p.Y - h, 2 * w, 2 * h); double Hits(Rect a) => used.Sum(u => { var x = Rect.Intersect(u, a); return x.IsEmpty ? 0 : x.Width * x.Height; });
        var all = places(w, h).Select(At).ToList(); var r = all.FirstOrDefault(x => Hits(x) <= 0); if (r.Width == 0) r = all.MinBy(Hits);
        used.Add(r); dc.DrawRoundedRectangle(blue ? Br(Blue) : Br(Colors.White, 0.95), blue ? null : Pn(Color.FromRgb(170, 170, 170), 1), r, 4, 4); dc.DrawText(ft, new Point(r.X + 7, r.Y + 3));
    }

    void DrawLoads(DrawingContext dc, PlanEditor ed, List<Rect> used)
    {
        if (ed.LoadsNow is not { } p || p.Fields.Count == 0) return; double px = _zoom / Sc, lo = p.Fields.Min(Total), hi = Math.Max(lo + 0.5, p.Fields.Max(Total)); var sel = ed.SelFields; var item = ed.SelLoad;
        var items = Loads.On(ed.S.Live, ed.Level.Id).Where(l => l.Kind != LoadKinds.Field && l.Pts.Count > 0).ToList(); int before = used.Count; foreach (var l in items) used.AddRange(Taken(l, l.Id == item?.Id)); var lines = used.Skip(before).ToList();
        // fushat: emri dhe Q në mes, aq sa ka vend
        if (ed.HoverField is { } h && _mode == Drag.None && _inside && !sel.Contains(h) && h.Rings.Count > 0) dc.DrawGeometry(null, Pn(Blue, 1.6, true), Shape(h.Rings[0], h.Rings.Skip(1)));
        foreach (var f in sel.Where(f => f.Rings.Count > 0)) dc.DrawGeometry(Br(Blue, 0.08), Pn(Blue, 3), Shape(f.Rings[0], f.Rings.Skip(1)));
        foreach (var f in p.Fields)
        {
            double w = f.R * 2 * px; if (w < 18) continue; var c = ToPx(f.At); if (c.X < -80 || c.Y < -40 || c.X > ActualWidth + 80 || c.Y > ActualHeight + 40) continue;
            // rripat (ballkoni, korridori): emri dhe vlera në një rresht, i kthyer kur rripi është vertikal
            double lx = Reach(f, new P2(1, 0)) * px, ly = Reach(f, new P2(0, 1)) * px; var back = Br(ed.LoadMap ? Heat((Total(f) - lo) / (hi - lo)) : UseColor(f.Use.Key), 0.9);
            if (!ed.LoadMap && w < 58 && Math.Max(lx, ly) > 90)
            {
                var one = Ft($"{f.Name}  Q {Kn(f.Q)}", 12, Br(Ui.Ink), true); bool up = ly > lx; if (one.Width + 8 < Math.Max(lx, ly))
                {
                    if (lines.Count > 0) c = Free(f, up ? one.Height : one.Width + 6, up ? one.Width + 6 : one.Height); if (up) dc.PushTransform(new RotateTransform(-90, c.X, c.Y)); var r1 = new Rect(c.X - one.Width / 2 - 3, c.Y - one.Height / 2, one.Width + 6, one.Height); dc.DrawRectangle(back, null, r1); dc.DrawText(one, new Point(r1.X + 3, r1.Y)); if (up) { dc.Pop(); r1 = new Rect(c.X - r1.Height / 2, c.Y - r1.Width / 2, r1.Height, r1.Width); }
                    used.Add(r1); Tag(f, c, r1); continue;
                }
            }
            if (w < 26) continue;
            string v = ed.LoadMap ? Kn(Total(f)) : "Q " + Kn(f.Q); var ft = Ft(v, w > 90 ? 14 : 12, Br(ed.LoadMap && f.Rings.Count > 0 && Total(f) > 0.75 * p.Fields.Max(Total) ? Colors.White : Ui.Ink), true); if (ft.Width > w + 24) { ft = Ft(Kn(f.Q), 11, Br(Ui.Ink), true); if (ft.Width > w) continue; }
            string nm = ed.LoadMap ? "" : f.Name; var nt = nm.Length > 0 && w > 58 ? Ft(nm, 12, Br(Color.FromRgb(68, 68, 68))) : null; if (nt is not null && nt.Width > w + 30) nt = null; if (lines.Count > 0) c = Free(f, Math.Max(ft.Width, nt?.Width ?? 0) + 4, ft.Height + (nt?.Height ?? 0)); double top = c.Y - (nt is null ? ft.Height / 2 : (ft.Height + nt.Height) / 2);
            var box = new Rect(c.X - Math.Max(ft.Width, nt?.Width ?? 0) / 2, top, Math.Max(ft.Width, nt?.Width ?? 0), ft.Height + (nt?.Height ?? 0)); used.Add(box); dc.DrawRectangle(back, null, new Rect(box.X - 2, box.Y, box.Width + 4, box.Height));
            if (nt is not null) { dc.DrawText(nt, new Point(c.X - nt.Width / 2, top)); top += nt.Height; } dc.DrawText(ft, new Point(c.X - ft.Width / 2, top));
            Tag(f, c, box);
        }
        void Tag(LoadField f, Point c, Rect box) { if (sel.Contains(f) && sel.Count < 4) Note2(dc, $"G2 {Kn(f.G2)} · Q {Kn(f.Q)} kN/m²", false, used, 12, (w, h) => new[] { new Point(c.X, box.Bottom + h + 4), new Point(c.X, box.Top - h - 4), new Point(c.X, box.Bottom + 3 * h + 6) }); }

        // zonat, muret, vijat, pikat
        foreach (var l in items) Item(dc, ed, l.Kind, l.Pts, l.T, item?.Id == l.Id, ed.HoverLoad?.Id == l.Id);
        foreach (var l in items.OrderByDescending(l => l.Id == item?.Id))
        {
            bool on = item?.Id == l.Id, hot = ed.HoverLoad?.Id == l.Id; bool air = p.Items.FirstOrDefault(i => i.Item.Id == l.Id) is { } it && it.Air > 0.1;
            double len = l.Linear ? l.Len * px : 200; if (len < 46 && !on && !hot) continue;
            Note2(dc, (air ? "⚠ " : "") + PlanLoads.Text(ed.S.Live, l, ed.S.Rules, ed.Level), on, used, on ? 12 : 11.5, (w, h) => Around(l, w, h));
        }
        // ç'vizatohet tani
        if (ed.GhostLoad.Length > 0 && _inside)
        {
            if (ed.GhostLine is { } g) Item(dc, ed, ed.LoadMode == LoadMode.Wall ? LoadKinds.Wall : LoadKinds.Line, new[] { g.A, g.B }, Loads.Wall(ed.NewWall).T, true, false); else if (ed.LoadMode == LoadMode.Point) Item(dc, ed, LoadKinds.Point, new[] { ed.Cursor }, 0, true, false);
            var c = ToPx(ed.GhostLine is { } q ? (q.A + q.B) / 2 : ed.Cursor); Note2(dc, ed.GhostLoad, true, new List<Rect>(), 12, (_, _) => new[] { new Point(c.X, c.Y - (ed.LoadMode == LoadMode.Zone ? 26 : 52)) });
        }

        // ku vihet etiketa: në mes të vijës nga të dyja anët, pastaj te çerekët
        IEnumerable<Point> Around(LoadItem l, double w, double h)
        {
            if (l.Kind == LoadKinds.Zone) { var z = ToPx(Geo.Centroid(l.Pts)); var b = Geo.BoundsOf(l.Pts); double half = (b.MaxY - b.MinY) / 2 * px; return new[] { z, new Point(z.X, z.Y - half - h - 3), new Point(z.X, z.Y + half + h + 3), new Point(z.X, z.Y - 2 * h), new Point(z.X, z.Y + 2 * h) }; }
            if (l.Kind == LoadKinds.Point) { var a = ToPx(l.Pts[0]); return new[] { new Point(a.X, a.Y - 36 - h), new Point(a.X + 9 + w, a.Y - 18), new Point(a.X - 9 - w, a.Y - 18), new Point(a.X, a.Y + 5 + h) }; }
            bool arrows = l.Kind == LoadKinds.Line || item?.Id == l.Id; double hw = l.Kind == LoadKinds.Wall ? Math.Max(l.T / 2 * px, 2) : 2, up = hw + (arrows ? 28 : 3), down = hw + 3; var (p0, p1) = Longest(l); var u = ToPx(p1) - ToPx(p0); double n = Math.Max(1, u.Length); var o = new Vector(u.Y / n, -u.X / n); if (o.Y > 0.01 || Math.Abs(o.Y) <= 0.01 && o.X < 0) o = -o;
            double box = Math.Abs(o.X) * w + Math.Abs(o.Y) * h; return new[] { 0.5, 0.25, 0.75, 0.1, 0.9 }.SelectMany(t => { var m = ToPx(p0 + (p1 - p0) * t); return new[] { m + o * (up + box), m - o * (down + box) }; });
        }
        // vendi i shkrimit të fushës kur mesi është i zënë nga një mur ose vijë
        Point Free(LoadField f, double w, double h)
        {
            var c = ToPx(f.At); bool Clash(Point q) { var r = new Rect(q.X - w / 2, q.Y - h / 2, w, h); return lines.Any(x => x.IntersectsWith(r)); } if (!Clash(c)) return c;
            double hw = w / 2 / px, hh = h / 2 / px; bool In(P2 q) => new[] { (-1, -1), (1, -1), (1, 1), (-1, 1), (0, 0) }.All(k => f.Area.Contains(q + new P2(k.Item1 * hw, k.Item2 * hh)));
            int step = Math.Max(1, f.Area.Cells.Count / 400); foreach (var q in f.Area.Cells.Where((_, i) => i % step == 0).OrderBy(q => (q - f.At).Len)) { var s = ToPx(q); if (!Clash(s) && In(q)) return s; } return c;
        }
        // vendi që zë vetë vizatimi
        IEnumerable<Rect> Taken(LoadItem l, bool on)
        {
            if (l.Kind == LoadKinds.Zone) yield break; if (l.Kind == LoadKinds.Point) { var a = ToPx(l.Pts[0]); yield return new Rect(a.X - 7, a.Y - 35, 14, 38); yield break; }
            for (int i = 1; i < l.Pts.Count; i++)
            {
                var a = ToPx(l.Pts[i - 1]); var u = ToPx(l.Pts[i]) - a; double n = u.Length; if (n < 1) continue; var o = new Vector(u.Y / n, -u.X / n); if (o.Y > 0.01 || Math.Abs(o.Y) <= 0.01 && o.X < 0) o = -o; double hw = l.Kind == LoadKinds.Wall ? Math.Max(l.T / 2 * px, 2) : 2, top = l.Kind == LoadKinds.Line || on ? 26 : 1;
                int k = Math.Abs(u.X) < 1 || Math.Abs(u.Y) < 1 ? 1 : (int)Math.Ceiling(n / 14); for (int j = 0; j < k; j++) { var q0 = a + u * ((double)j / k); var q1 = a + u * ((j + 1.0) / k); var r = new Rect(q0 - o * hw, q1 + o * (hw + top)); r.Union(q1 - o * hw); r.Union(q0 + o * (hw + top)); yield return r; }
            }
        }
        static (P2, P2) Longest(LoadItem l) { var b = (l.Pts[0], l.Pts[^1]); double d = -1; for (int i = 1; i < l.Pts.Count; i++) { double n = (l.Pts[i] - l.Pts[i - 1]).Len; if (n > d) (b, d) = ((l.Pts[i - 1], l.Pts[i]), n); } return b; }
    }

    /// <summary>Sa e gjatë është fusha sipas drejtimit, duke kaluar nga pika e shkrimit (simetrike rreth saj, mm).</summary>
    static double Reach(LoadField f, P2 d)
    {
        double Go(double s) { double t = 0; while (t < 20000 && f.Area.Contains(f.At + d * (s * (t + 100)))) t += 100; return t; }
        return 2 * Math.Min(Go(1), Go(-1));
    }

    void Item(DrawingContext dc, PlanEditor ed, string kind, IReadOnlyList<P2> pts, double t, bool on, bool hot)
    {
        if (pts.Count == 0) return; var pen = Pn(Blue, on ? 2 : 1.6);
        if (kind == LoadKinds.Point)
        {
            var c = ToPx(pts[0]); dc.DrawLine(Pn(Blue, on || hot ? 3 : 2.4), new Point(c.X, c.Y - 34), new Point(c.X, c.Y - 3)); Tip(c, new Vector(0, 1), 5.5); if (on) dc.DrawEllipse(null, Pn(Blue, 1.5), c, 7, 7); return;
        }
        if (kind == LoadKinds.Zone) { if (pts.Count > 2) dc.DrawGeometry(on ? Br(Blue, 0.10) : null, Pn(on || hot ? Blue : Color.FromRgb(110, 110, 110), on ? 2.4 : 1.4, true), Shape(pts)); return; }
        for (int i = 1; i < pts.Count; i++)
        {
            var (a, b) = (pts[i - 1], pts[i]); if ((b - a).Len < 1) continue; var n = (b - a).Unit.Perp;
            if (kind == LoadKinds.Wall)
            {
                double w = Math.Max(t, 4 / _zoom * Sc) / 2; dc.DrawGeometry(Br(Brick), Pn(on || hot ? Blue : BrickInk, on ? 2 : 1), Shape(new[] { a + n * w, b + n * w, b - n * w, a - n * w })); if (!on) continue;
            }
            else dc.DrawLine(Pn(Blue, on || hot ? 3 : 2), ToPx(a), ToPx(b));
            // shigjetat mbi vijë, nga ana e sipërme ose e djathtë
            var pa = ToPx(a); var pb = ToPx(b); var u = pb - pa; double len = u.Length; if (len < 24) continue; u.Normalize(); var o = new Vector(u.Y, -u.X); if (o.Y > 0.01 || Math.Abs(o.Y) <= 0.01 && o.X < 0) o = -o; int k = Math.Max(1, (int)(len / 24)); double off = kind == LoadKinds.Wall ? t / 2 * _zoom / Sc + 3 : 2;
            for (int j = 0; j <= k; j++) { var q = pa + u * (len * j / k) + o * off; dc.DrawLine(pen, q + o * 22, q + o * 2); Tip(q, -o, 3.6); }
            dc.DrawLine(pen, pa + o * (off + 22), pb + o * (off + 22));
        }
        void Tip(Point at, Vector d, double r)
        {
            var s = new Vector(-d.Y, d.X); var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(at, true, true); c.LineTo(at - d * (r * 1.9) + s * r, true, false); c.LineTo(at - d * (r * 1.9) - s * r, true, false); } g.Freeze(); dc.DrawGeometry(Br(Blue), null, g);
        }
    }
}
