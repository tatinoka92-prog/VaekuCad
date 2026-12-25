using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;

namespace Vk.Ui;

/// <summary>
/// Qendra e masës (rreth blu i ndarë në katër) dhe qendra e ngurtësisë (romb i kuq) mbi plan, me vijën mes tyre. Fusha e zbehtë rreth qendrës së
/// ngurtësisë tregon ku lejohet masa (±0.30·r). Kur diçka lëviz, vendi i vjetër mbetet i zbehtë.
/// </summary>
sealed partial class PlanCanvas
{
    static readonly Color CenterBad = Color.FromRgb(179, 38, 30);
    IReadOnlyList<FloorCenter> _cenNow = Array.Empty<FloorCenter>(), _cenWas = Array.Empty<FloorCenter>();

    /// <summary>Qendrat që duken; <paramref name="was"/> = para ndryshimit që po bëhet (bosh kur nuk ka).</summary>
    public void SetCenters(IReadOnlyList<FloorCenter> now, IReadOnlyList<FloorCenter> was) { _cenNow = now; _cenWas = was; InvalidateVisual(); }

    void DrawCenters(DrawingContext dc)
    {
        foreach (var f in _cenNow) if (f.Cr is { } c && f.Rx > 0 && f.Ry > 0)
        {
            double a = FloorCenter.Limit * f.Rx, b = FloorCenter.Limit * f.Ry; var col = f.OkX && f.OkY ? Blue : CenterBad; var p = ToPx(new P2(c.X - a, c.Y + b)); var q = ToPx(new P2(c.X + a, c.Y - b));
            var pen = new Pen(Br(col, 0.55), 1) { DashStyle = new DashStyle(new[] { 4.0, 4.0 }, 0) }; pen.Freeze(); dc.DrawRectangle(Br(col, 0.05), pen, new Rect(p, q));
        }
        foreach (var f in _cenWas) Center(dc, f, 0.32);
        foreach (var f in _cenWas) if (_cenNow.OrderBy(n => (n.Cm - f.Cm).Len).FirstOrDefault(n => n.Level.Id == f.Level.Id) is { } n) { Trail(dc, f.Cm, n.Cm, Blue); if (f.Cr is { } x && n.Cr is { } y) Trail(dc, x, y, CenterBad); }
        foreach (var f in _cenNow) Center(dc, f, 1);
    }

    void Trail(DrawingContext dc, P2 a, P2 b, Color c)
    {
        var p = ToPx(a); var q = ToPx(b); var u = q - p; if (u.Length < 18) return; u.Normalize(); var n = new Vector(-u.Y, u.X); q -= u * 10; var pen = new Pen(Br(c, 0.6), 1.5); pen.Freeze();
        dc.DrawLine(pen, p + u * 9, q); dc.DrawLine(pen, q, q - u * 6 + n * 4); dc.DrawLine(pen, q, q - u * 6 - n * 4);
    }

    void Center(DrawingContext dc, FloorCenter f, double a)
    {
        var m = ToPx(f.Cm); const double r = 8, s = 8.5;
        if (f.Cr is { } c)
        {
            var k = ToPx(c); var pen = new Pen(Br(f.Ok ? Colors.Black : CenterBad, 0.75 * a), 1.5); pen.Freeze(); dc.DrawLine(pen, m, k);
            Geometry D(double z) { var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(new Point(k.X, k.Y - z), true, true); o.PolyLineTo(new[] { new Point(k.X + z, k.Y), new Point(k.X, k.Y + z), new Point(k.X - z, k.Y) }, true, false); } g.Freeze(); return g; }
            dc.DrawGeometry(Br(Colors.White, a), null, D(s + 3)); dc.DrawGeometry(Br(Colors.White, a), new Pen(Br(CenterBad, a), 2), D(s)); dc.DrawGeometry(Br(CenterBad, a), null, D(3.6));
        }
        dc.DrawEllipse(Br(Colors.White, a), null, m, r + 2, r + 2);
        for (int i = 0; i < 2; i++)
        {
            double x = i == 0 ? 1 : -1; var g = new StreamGeometry();
            using (var o = g.Open()) { o.BeginFigure(m, true, true); o.LineTo(new Point(m.X + r * x, m.Y), false, false); o.ArcTo(new Point(m.X, m.Y - r * x), new Size(r, r), 0, false, SweepDirection.Counterclockwise, false, false); }
            g.Freeze(); dc.DrawGeometry(Br(Blue, a), null, g);
        }
        dc.DrawEllipse(null, new Pen(Br(Blue, a), 2), m, r, r);
        if (a < 1) return;
        void Name(string t, Point p, Color col, double dy) { var ft = Ft(t, 11.5, Br(col), true); var o = new Point(p.X - ft.Width / 2, p.Y + dy); dc.DrawRoundedRectangle(Br(Colors.White, 0.85), null, new Rect(o.X - 3, o.Y, ft.Width + 6, ft.Height), 2, 2); dc.DrawText(ft, o); }
        // emri i secilës nga ana e kundërt e tjetrës, që të mos mbulohen kur janë pranë
        bool above = f.Cr is { } cr && ToPx(cr).Y < m.Y; Name("CM", m, Blue, above ? 11 : -26); if (f.Cr is { } w) Name("CR", ToPx(w), CenterBad, above ? -26 : 11);
    }
}
