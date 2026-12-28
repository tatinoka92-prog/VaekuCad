using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Plani i arkitektit nën planin e strukturave: vija gri të holla, vetëm ato që duken në ekran dhe që janë më të mëdha se një piksel.</summary>
sealed partial class PlanCanvas
{
    static readonly Color UnderInk = Color.FromRgb(150, 156, 166), UnderHot = Color.FromRgb(96, 118, 150);
    readonly Dictionary<string, (UnderDrawing D, Box[] B)> _underBox = new();

    int _underSeen;
    /// <summary>Çfarë duket nga sfondet: kur ndryshon, vizatimi poshtë bëhet përsëri.</summary>
    int UnderKey()
    {
        var h = new HashCode(); if (Ed is not { } ed) return 0;
        foreach (var u in ed.Unders) { h.Add(u.Id); h.Add(u.Drawing); h.Add(u.At); h.Add(u.Rot); h.Add(u.Scale); h.Add(u.Hide); foreach (var o in u.Off ?? new()) h.Add(o); h.Add(ed.Tool == PlanTool.Back && ed.OneUnder?.Id == u.Id); }
        return h.ToHashCode();
    }
    void UnderFollow() { int k = UnderKey(); if (k == _underSeen) return; _underSeen = k; RenderNow(); }

    Box[] BoxesOf(UnderDrawing d)
    {
        if (_underBox.TryGetValue(d.Id, out var x) && ReferenceEquals(x.D, d)) return x.B;
        var b = d.Paths.Select(p => { var k = Box.Empty; for (int i = 0; i < p.Count; i++) k.Add(p.At(i)); return k; }).ToArray(); _underBox[d.Id] = (d, b); return b;
    }

    /// <summary>Pjesa e vizatimit që duket te kutia e planit <paramref name="view"/> (mm), si gjeometri në mm letre (y poshtë).</summary>
    StreamGeometry UnderShape(PlanUnder u, UnderDrawing d, Box view, int max = int.MaxValue)
    {
        double a = u.Rot * Math.PI / 180, c = Math.Cos(a) * u.Scale / Sc, s = Math.Sin(a) * u.Scale / Sc, ox = u.At.X / Sc, oy = u.At.Y / Sc; Point At(P2 p) => new(ox + p.X * c - p.Y * s, -(oy + p.X * s + p.Y * c));
        // kutia e dukshme në koordinatat e vizatimit
        var see = Box.Empty; foreach (var q in new[] { view.Min, view.Max, new P2(view.MinX, view.MaxY), new P2(view.MaxX, view.MinY) }) see.Add(u.Back(q));
        var box = BoxesOf(d); double small = 1.2 / _zoom * Sc / u.Scale; var off = u.Off is { Count: > 0 } o ? d.Layers.Select(o.Contains).ToArray() : null;
        IEnumerable<int> ix = Enumerable.Range(0, d.Paths.Count).Where(i => (off is null || !off[d.Paths[i].L]) && box[i].Overlaps(see) && Math.Max(box[i].W, box[i].H) >= small);
        if (max < d.Paths.Count) ix = ix.OrderByDescending(i => box[i].W + box[i].H).Take(max);
        var g = new StreamGeometry();
        using (var k = g.Open())
            foreach (int i in ix)
            {
                var p = d.Paths[i]; k.BeginFigure(At(p.At(0)), false, p.C); for (int j = 1; j < p.Count; j++) k.LineTo(At(p.At(j)), true, false);
            }
        g.Freeze(); return g;
    }

    /// <summary>Sfondet e katit, nën vizatimin K-SP; thirret brenda transformimit të letrës.</summary>
    void PaintUnder(DrawingContext dc, double w, double h, double mx, double my)
    {
        if (Ed is not { } ed || _paper is not null || ed.CutsMode) return;
        P2 a = ToModel(new Point(-mx, -my)), b = ToModel(new Point(w + mx, h + my)); var view = Box.Empty; view.Add(a); view.Add(b); bool hot = ed.Tool == PlanTool.Back;
        foreach (var u in ed.Unders)
        {
            if (u.Hide || ed.DrawingOf(u) is not { } d) continue; var col = hot && ed.OneUnder?.Id == u.Id ? UnderHot : UnderInk; var pen = new Pen(Br(col), 0.8 / _zoom); pen.Freeze(); dc.DrawGeometry(null, pen, UnderShape(u, d, view));
            var off = u.Off; int n = 0; double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            foreach (var t in d.Texts)
            {
                double px = t.H * u.Scale / Sc * _zoom; if (px < 5 || off is not null && off.Contains(d.Layers[t.L])) continue; var q = u.Map(new P2(t.X, t.Y)); if (!view.Contains(q)) continue; if (++n > 1500) break;
                var f = new FormattedText(t.S, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ui0, px / _zoom * 1.35, Br(col), dpi);
                dc.PushTransform(new TranslateTransform(q.X / Sc, -q.Y / Sc)); dc.PushTransform(new RotateTransform(-(t.A + u.Rot))); dc.DrawText(f, new Point(0, -f.Baseline)); dc.Pop(); dc.Pop();
            }
        }
    }

    /// <summary>Ku do bjerë sfondi me klikimin e radhës: vijat më të gjata, blu.</summary>
    void DrawUnderGhost(DrawingContext dc, PlanEditor ed)
    {
        if (ed.Tool != PlanTool.Back) return;
        if (ed.GhostUnder is { } g && ed.DrawingOf(g) is { } d)
        {
            P2 a = ToModel(new Point(0, 0)), b = ToModel(new Point(ActualWidth, ActualHeight)); var view = Box.Empty; view.Add(a); view.Add(b);
            dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X, _pan.Y)); var pen = new Pen(Br(Blue, 0.75), 1.1 / _zoom); pen.Freeze(); dc.DrawGeometry(null, pen, UnderShape(g, d, view, 1500)); dc.Pop();
        }
        for (int i = 0; i < ed.Points.Count; i++) { var p = ToPx(ed.Points[i]); dc.DrawEllipse(i % 2 == 0 ? Br(UnderHot) : Br(Snap), Pn(Colors.White, 1.2), p, 5, 5); if (i % 2 == 1) dc.DrawLine(Pn(Snap, 1.2, true), ToPx(ed.Points[i - 1]), p); }
    }

    /// <summary>Pamja mbi sfondin (dhe strukturën, kur ka).</summary>
    public void FitUnder()
    {
        if (Ed?.OneUnder is not { } u || Ed.DrawingOf(u) is not { } d) return; var b = Box.Empty; var k = d.Bounds; foreach (var q in new[] { k.Min, k.Max, new P2(k.MinX, k.MaxY), new P2(k.MaxX, k.MinY) }) b.Add(u.Map(q)); double m = 1500;
        foreach (var g in Ed.S.Live.Grids) { b.Add(g.A); b.Add(g.B); m = 2600; } FitModel(b, m);
    }
}
