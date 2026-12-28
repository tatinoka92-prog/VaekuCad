using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Rampa nën maus: pjesët sipas pjerrësisë (kalimet me portokalli), muret, hapja, makinat, dhe prerja gjatësore poshtë djathtas.</summary>
public sealed partial class PlanCanvas
{
    void DrawRamp(DrawingContext dc, PlanEditor ed, List<Rect> used)
    {
        if (ed.RampDraft is not { } d) return; var warm = Color.FromRgb(224, 140, 90); var grey = Color.FromRgb(120, 120, 120);
        foreach (var h in d.Holes) dc.DrawGeometry(null, Pn(Ui.Red, 1.1, true), Shape(h));
        foreach (var w in d.Els.Where(e => e.Cat == Cat.Wall)) dc.DrawGeometry(Br(grey, 0.35), Pn(Blue, 1), Shape(PlanEl.Outline(w)));
        var zones = d.Zones().ToList(); if (zones.Count == 0) foreach (var o in d.Plan.Outlines()) dc.DrawGeometry(Br(Blue, 0.1), Pn(Blue, 1.6), Shape(o.Select(q => q.XY).ToList()));
        foreach (var (poly, _, soft) in zones) dc.DrawGeometry(Br(soft ? warm : Blue, soft ? 0.38 : 0.12), Pn(Blue, 1.5), Shape(poly));
        foreach (var e in d.Clash) dc.DrawGeometry(Br(Ui.Red, 0.35), Pn(Ui.Red, 2), Shape(PlanEl.Outline(e)));
        // vija e mesit me shigjetë në drejtimin e vizatimit
        double len = d.Plan.Length; int n = Math.Max(2, (int)(len / 500)); var mid = Enumerable.Range(0, n + 1).Select(k => ToPx(d.Along(len * k / n).At)).ToList(); for (int k = 1; k <= n; k++) if (k % 3 != 0) dc.DrawLine(Pn(Blue, 1), mid[k - 1], mid[k]);
        var (e1, dir) = d.Along(len); var tip = ToPx(e1); foreach (int s in new[] { 1, -1 }) dc.DrawLine(Pn(Blue, 2), tip, ToPx(e1 - dir.Rot(s * 0.4) * 900));
        // makina 4.90 × 1.90 m në vendet ku kontrollohet kthesa
        foreach (double t in new[] { 0.2, 0.55, 0.85 }) { if (len < 9000) break; var (c, u) = d.Along(len * t); var p = u.Perp; dc.DrawGeometry(Br(Colors.White, 0.55), Pn(grey, 1), Shape(new[] { (-2450.0, -850.0), (-2300, -950), (2100, -950), (2450, -700), (2450, 700), (2100, 950), (-2300, 950), (-2450, 850) }.Select(x => c + u * x.Item1 + p * x.Item2).ToList())); dc.DrawGeometry(null, Pn(grey, 0.8), Shape(new[] { (-1500.0, -780.0), (900, -780), (900, 780), (-1500, 780) }.Select(x => c + u * x.Item1 + p * x.Item2).ToList())); }
        foreach (var (poly, i, _) in zones)
        {
            var at = ToPx((poly[poly.Count / 4] + poly[poly.Count * 3 / 4]) / 2); var ft = Ft($"{Num.F(i * 100, "0.#")} %", 11.5, Br(Blue)); var r = new Rect(at.X - ft.Width / 2 - 3, at.Y - ft.Height / 2, ft.Width + 6, ft.Height);
            if (used.Any(u => u.IntersectsWith(r))) continue; used.Add(r); dc.DrawRectangle(Br(Colors.White, 0.9), null, r); dc.DrawText(ft, new Point(r.X + 3, r.Y));
        }
        RampProfile(dc, d);
    }

    /// <summary>Prerja gjatësore: lartësia ×3 ndaj gjatësisë, pjerrësia e çdo pjese dhe kuotat e skajeve.</summary>
    void RampProfile(DrawingContext dc, RampDraft d)
    {
        var (l, sl) = d.Profile(); if (l.Count < 2 || ActualHeight < 420) return; const double W = 330, H = 118; double x0 = ActualWidth - W - 14, y0 = ActualHeight - H - 14; dc.DrawRoundedRectangle(Br(Colors.White, 0.94), Pn(Color.FromRgb(207, 207, 207), 1), new Rect(x0, y0, W, H), 4, 4);
        dc.DrawText(Ft($"Prerja gjatësore · {Num.F(l[^1].X / 1000, "0.00")} m", 11.5, Br(Ui.Ink)), new Point(x0 + 10, y0 + 6)); double kx = (W - 40) / l[^1].X, dz = Math.Max(1, l[^1].Y - l[0].Y), ky = Math.Min(kx * 3, 44 / dz); Point P(P2 q) => new(x0 + 20 + q.X * kx, y0 + H - 26 - (q.Y - l[0].Y) * ky);
        double most = sl.Count > 0 ? sl.Max() : 0; dc.DrawLine(Pn(Color.FromRgb(200, 200, 200), 1), new Point(x0 + 12, y0 + H - 26), new Point(x0 + W - 12, y0 + H - 26));
        for (int i = 1; i < l.Count; i++)
        {
            bool soft = i - 1 < sl.Count && sl[i - 1] < 0.8 * most; Point a = P(l[i - 1]), b = P(l[i]); dc.DrawLine(Pn(soft ? Color.FromRgb(224, 140, 90) : Blue, 3), a, b); if (i - 1 >= sl.Count) continue;
            var ft = Ft($"{Num.F(sl[i - 1] * 100, "0.#")}%", 10.5, Br(Ui.Sub)); if (b.X - a.X > ft.Width - 2) dc.DrawText(ft, new Point((a.X + b.X - ft.Width) / 2, Math.Min(a.Y, b.Y) + (a.Y - b.Y) / 2 - ft.Height - 5));
        }
        var z0 = Ft(Num.Level(l[0].Y), 10.5, Br(Ui.Ink)); var z1 = Ft(Num.Level(l[^1].Y), 10.5, Br(Ui.Ink)); dc.DrawText(z0, new Point(x0 + 12, y0 + H - 20)); dc.DrawText(z1, new Point(x0 + W - 12 - z1.Width, y0 + H - 20));
    }
}
