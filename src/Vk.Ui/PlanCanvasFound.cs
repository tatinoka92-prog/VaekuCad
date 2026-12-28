using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Themelet e propozuara mbi plan: të zbehta ato që mungojnë, të forta ato nën maus dhe të zgjedhurat; pilotat si rrathë.</summary>
sealed partial class PlanCanvas
{
    void DrawFound(DrawingContext dc, PlanEditor ed, List<Rect> used)
    {
        var hot = ed.FoundHot; var all = ed.FoundAll; double tie = ed.PadNew.TieB / 2;
        foreach (var (a, b) in ed.FoundTies) { var n = (b - a).Unit.Perp * tie; dc.DrawGeometry(Br(Blue, 0.05), Pn(Blue, 1, true), Shape(new[] { a - n, b - n, b + n, a + n })); }
        void Piles(FoundGhost g, Color c, double w) { double r = Math.Max(2, (ToPx(new P2(g.D / 2, 0)) - ToPx(new P2(0, 0))).Length); foreach (var q in g.Piles) { var p = ToPx(q); dc.DrawEllipse(Br(Colors.White, 0.8), Pn(c, w), p, r, r); if (r > 6) { dc.DrawLine(Pn(c, 0.8), p - new Vector(r * 0.45, 0), p + new Vector(r * 0.45, 0)); dc.DrawLine(Pn(c, 0.8), p - new Vector(0, r * 0.45), p + new Vector(0, r * 0.45)); } } }
        foreach (var g in all.Where(g => !hot.Contains(g)))
        {
            var c = g.Ok ? Blue : Ui.Red; if (g.Poly.Count > 2) dc.DrawGeometry(Br(c, 0.05), Pn(c, 1.2, true), Shape(g.Poly)); Piles(g, c, 1); if (g.Rim.Count > 2) dc.DrawGeometry(null, Pn(c, 1, true), Shape(g.Rim));
            // përmasa brenda konturës, kur nxë
            string s = g.Pad?.Size ?? g.Pit?.Size ?? (g.Piles.Count > 0 && g.H > 0 ? $"{g.Piles.Count} × Ø{g.D / 10:0}" : ""); if (s.Length == 0 || g.Poly.Count < 3) continue; var bb = Geo.BoundsOf(g.Poly); var p0 = ToPx(new P2(bb.MinX, bb.MinY)); var p1 = ToPx(new P2(bb.MaxX, bb.MaxY));
            var ft = Ft(s, 11, Br(c)); if (p1.X - p0.X > ft.Width + 6 && p0.Y - p1.Y > 34) dc.DrawText(ft, new Point((p0.X + p1.X - ft.Width) / 2, p0.Y - ft.Height - 2));
        }
        foreach (var g in hot) { var c = g.Ok ? Blue : Ui.Red; if (g.Poly.Count > 2) dc.DrawGeometry(Br(g.Ok ? Color.FromRgb(224, 140, 90) : Ui.Red, g.Raft is null ? 0.32 : 0.14), Pn(c, 2.4), Shape(g.Poly)); Piles(g, c, 1.8); if (g.Rim.Count > 2) dc.DrawGeometry(null, Pn(c, 1.4, true), Shape(g.Rim)); }
        // etiketat mbi të gjitha: "1200 kN · 260×260×60"
        if (hot.Count <= 12) foreach (var g in hot.Where(g => g.Text.Length > 0 && g.Poly.Count > 2)) { var bb = Geo.BoundsOf(g.Poly); Tag(dc, g.Text, g.Raft is null ? ToPx(new P2(bb.MinX, bb.MaxY)) - new Vector(0, 24) : ToPx(bb.Center), g.Ok ? Blue : Ui.Red, used); }
    }
}
