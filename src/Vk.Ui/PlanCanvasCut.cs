using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Vijat e prerjes 1-1 mbi plan: vija blu me pikë, numrat në skaje, shigjetat ku shikohet, brezi që duket pas saj dhe pikat e kapjes.</summary>
public sealed partial class PlanCanvas
{
    static readonly Color CutInk = Color.FromRgb(21, 101, 192), CutDim = Color.FromRgb(96, 125, 160);
    string? _cutHover; bool _cutLine;

    void SetCutHover(PlanEditor ed, Point p) { var h = ed.CutAt(ToModel(p), Tol * 0.6); if (h == _cutHover) return; _cutHover = h; InvalidateVisual(); }

    static Pen Dash(Color c, double w) { var p = new Pen(Br(c), w) { DashStyle = new DashStyle(new[] { 9.0, 3.0, 1.6, 3.0 }, 0), DashCap = PenLineCap.Flat }; p.Freeze(); return p; }

    void DrawCuts(DrawingContext dc, PlanEditor ed, List<Rect> used)
    {
        var ghost = ed.GhostCut; var one = ed.OneCut; bool draw = ed.Tool == PlanTool.Cut;
        foreach (var c in ed.AllCuts) if (c.Id != one?.Id || ghost is not null && !draw) DrawCut(dc, c, c.Id == _cutHover ? CutInk : CutDim, c.Id == _cutHover ? 2.2 : 1.5, false, c.Id == one?.Id ? 0.4 : 1);
        if (one is not null && (ghost is null || draw)) DrawCut(dc, one, draw ? CutDim : CutInk, draw ? 1.5 : 2.4, !draw, 1);
        if (ghost is not null) DrawCut(dc, ghost, CutInk, 2.4, true, 1);
        if (draw) { foreach (var q in ed.Points) dc.DrawRectangle(Br(CutInk), Pn(Colors.White, 1), Sq(ToPx(q), 4)); }
        else if ((ghost ?? one) is { } g)
        {
            foreach (var (at, kind, _) in PlanEditor.GripsOf(g))
            {
                var p = ToPx(at); if (kind == "¤kulmi") dc.DrawRectangle(Br(CutInk), Pn(Colors.White, 1.2), Sq(p, 5)); else if (kind == "¤thellesia") dc.DrawEllipse(Br(Color.FromRgb(224, 140, 60)), Pn(Colors.White, 1.2), p, 5.5, 5.5); else dc.DrawRectangle(Br(Color.FromRgb(120, 180, 240)), Pn(Colors.White, 1.2), Sq(p, 4.5));
            }
            AxisDim(dc, ed, g);
        }
        else if ((draw ? ghost : null) is { } gd) AxisDim(dc, ed, gd);
    }

    /// <summary>Largësia nga aksi paralel më i afërt, te skaji i vijës.</summary>
    void AxisDim(DrawingContext dc, PlanEditor ed, ObjectCut c)
    {
        if (ed.CutAxis(c) is not { } a || Math.Abs(a.D) < 1 || c.Legs() is not { Count: > 0 } l) return; var u = l[0].U; var q = l[0].A + u * Math.Min(l[0].L * 0.12, 60 / _zoom * Sc); var foot = a.G.A + u * (q - a.G.A).Dot(u); if ((foot - q).Len > 15000) return;
        dc.DrawLine(Pn(CutInk, 0.8, true), ToPx(foot - u * (18 / _zoom * Sc)), ToPx(foot + u * (18 / _zoom * Sc))); DimLine(dc, ToPx(q), ToPx(foot), Num.F(Math.Abs(a.D) / 10, "0.#"), CutInk, 12);
    }

    void DrawCut(DrawingContext dc, ObjectCut c, Color ink, double w, bool zone, double alpha)
    {
        var legs = c.Legs(); if (c.P.Count < 2) return; if (alpha < 1) dc.PushOpacity(alpha);
        if (zone && legs.Count > 0)
        {
            var fill = Br(ink, 0.09);
            foreach (var g in legs) { double d = c.Depth > 0 ? c.Depth : 1e6; dc.DrawGeometry(fill, null, Shape(new[] { g.Global(g.S0, 0), g.Global(g.S0 + g.L, 0), g.Global(g.S0 + g.L, d), g.Global(g.S0, d) })); if (c.Depth > 0) dc.DrawLine(Pn(ink, 0.8, true), ToPx(g.Global(g.S0, d)), ToPx(g.Global(g.S0 + g.L, d))); }
        }
        dc.DrawGeometry(null, new Pen(Br(Colors.White, 0.8), w + 3), Shape(c.P, null, true)); dc.DrawGeometry(null, Dash(ink, w), Shape(c.P, null, true)); Heads(dc, c, legs, ink, w, 11); if (alpha < 1) dc.Pop();
    }

    /// <summary>Rrathët me numrin dhe shigjetat e shikimit në dy skajet.</summary>
    void Heads(DrawingContext dc, ObjectCut c, List<CutLeg> legs, Color ink, double w, double r)
    {
        if (legs.Count == 0) return;
        foreach (var (q, g, sg) in new[] { (c.Flip ? c.P[^1] : c.P[0], legs[0], -1), (c.Flip ? c.P[0] : c.P[^1], legs[^1], 1) })
        {
            var p = ToPx(q); var u = new Vector(g.U.X, -g.U.Y) * sg; var n = new Vector(g.N.X, -g.N.Y); var m = p + u * (r + 2);
            dc.DrawEllipse(Brushes.White, Pn(ink, Math.Max(1.4, w * 0.75)), m, r, r); var ft = Ft(c.Name, r * 1.18, Br(ink), true); dc.DrawText(ft, new Point(m.X - ft.Width / 2, m.Y - ft.Height / 2));
            var a = m + n * (r + 1); var t = m + n * (r + 13); var s = new Vector(-n.Y, n.X); dc.DrawLine(Pn(ink, w), a, t - n * 5); var tri = new StreamGeometry(); using (var x = tri.Open()) { x.BeginFigure(t, true, true); x.PolyLineTo(new[] { t - n * 9 + s * 5, t - n * 9 - s * 5 }, true, false); } tri.Freeze(); dc.DrawGeometry(Br(ink), null, tri);
        }
    }

    /// <summary>Te plani i zakonshëm: vetëm vijat e holla me numrat, që të dihet ku kalojnë prerjet.</summary>
    void DrawCutLines(DrawingContext dc, PlanEditor ed)
    {
        foreach (var c in ed.AllCuts) { dc.PushOpacity(0.55); dc.DrawGeometry(null, Dash(CutDim, 1.3), Shape(c.P, null, true)); Heads(dc, c, c.Legs(), CutDim, 1.3, 8.5); dc.Pop(); }
    }
}
