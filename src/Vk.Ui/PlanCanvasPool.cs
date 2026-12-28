using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Pishina nën maus: uji, muret, dalja e fundit, hapja në soletë, dhe prerja e saj në shkallë poshtë djathtas.</summary>
public sealed partial class PlanCanvas
{
    static readonly Color Water = Color.FromRgb(72, 160, 214);

    void DrawPool(DrawingContext dc, PlanEditor ed)
    {
        if (ed.PoolDraft is not { } d) return; var q = d.Plan; var grey = Color.FromRgb(120, 120, 120);
        if (q.Spec.Out > 1) dc.DrawGeometry(Br(grey, 0.1), Pn(grey, 1, true), Shape(q.Slab));
        dc.DrawGeometry(Br(Water, 0.3), Pn(Blue, 1.6), Shape(q.Water)); foreach (var w in d.Els.Where(e => e.Cat == Cat.Wall)) dc.DrawGeometry(Br(grey, 0.4), Pn(Blue, 1), Shape(PlanEl.Outline(w)));
        foreach (var h in d.Holes) dc.DrawGeometry(null, Pn(Ui.Red, 1.4, true), Shape(h)); foreach (var e in d.Clash) dc.DrawGeometry(Br(Ui.Red, 0.35), Pn(Ui.Red, 2), Shape(PlanEl.Outline(e)));
        PoolProfile(dc, d, ed.S.Rules.PoolFreeboard);
    }

    /// <summary>Prerja nga ana e shkurtër: soleta e katit, muret, fundi, uji dhe kuotat e tyre.</summary>
    void PoolProfile(DrawingContext dc, PoolDraft d, double free)
    {
        if (ActualHeight < 420) return; const double W = 300, H = 160; var q = d.Plan; var s = q.Spec; double x0 = ActualWidth - W - 14, y0 = ActualHeight - H - 14, t = s.WallT; var b = Geo.BoundsOf(q.Water); double w = q.Size is { } z ? Math.Min(z.Lx, z.Ly) : q.Radius is { } r ? 2 * r : Math.Min(b.W, b.H);
        dc.DrawRoundedRectangle(Br(Colors.White, 0.94), Pn(Color.FromRgb(207, 207, 207), 1), new Rect(x0, y0, W, H), 4, 4); dc.DrawText(Ft($"Prerja · uji {Num.F(w / 1000, "0.00")} m", 11.5, Br(Ui.Ink)), new Point(x0 + 10, y0 + 6));
        double up = Math.Max(0, s.Drop), all = w + 2 * (t + s.Out) + 1600, k = Math.Min((W - 90) / all, (H - 58) / (s.Deep + s.T + up + 200)), cx = x0 + (W - 50) / 2, top = y0 + 36 + (up + 100) * k; Rect R(double x, double z1, double bw, double h) => new(cx + x * k, top - z1 * k, bw * k, h * k);
        var con = Br(Color.FromRgb(170, 170, 170)); var pen = Pn(Color.FromRgb(40, 40, 40), 1); double half = w / 2;
        dc.DrawRectangle(Br(Water, 0.35), null, R(-half, -free, w, s.Deep - free)); dc.DrawLine(Pn(Water, 1.6), R(-half, -free, 0, 0).TopLeft, R(half, -free, 0, 0).TopLeft);
        dc.DrawRectangle(con, pen, R(-half - t - s.Out, -s.Deep, w + 2 * (t + s.Out), s.T)); foreach (double x in new[] { -half - t, half }) dc.DrawRectangle(con, pen, R(x, 0, t, s.Deep));
        if (d.Holes.Count > 0) foreach (double x in new[] { -half - t - 800, half + t }) dc.DrawRectangle(Br(Color.FromRgb(205, 205, 205)), pen, R(x, s.Drop, 800, 200));
        else foreach (double x in new[] { -half - t - 800, half + t }) dc.DrawLine(Pn(Color.FromRgb(40, 40, 40), 1), R(x, s.Drop, 0, 0).TopLeft, R(x + 800, s.Drop, 0, 0).TopLeft);
        void Level(double z1, double abs) { var ft = Ft(Num.Level(abs), 10.5, Br(Ui.Ink)); double y = top - z1 * k; dc.DrawLine(Pn(Color.FromRgb(160, 160, 160), 1), new Point(x0 + W - 56, y), new Point(x0 + W - 48, y)); dc.DrawText(ft, new Point(x0 + W - 45, y - ft.Height / 2)); }
        Level(0, q.Top); Level(-s.Deep, q.Bottom); var dim = Ft($"{Num.F(t / 10, "0.#")} + {Num.F(w / 10, "0.#")} + {Num.F(t / 10, "0.#")}", 10.5, Br(Ui.Sub)); dc.DrawText(dim, new Point(cx - dim.Width / 2, y0 + H - 17));
    }
}
