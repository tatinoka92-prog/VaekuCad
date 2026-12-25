using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Pikat analitike te plani (hapi 4): nyja e kolonës është rreth i kuq, skajet e vijës katrorë blu, mesi i vijës së zgjedhur e lëviz gjithë vijën
/// anash. Zvarritja tregon trupin ku lejohet, ku ngjitet pika dhe lidhjet e reja; struktura nuk preket.
/// </summary>
public sealed partial class PlanCanvas
{
    ANode? _node, _nodeHover;

    void NodeDrag(Point p)
    {
        if (Ed is not { } ed || _node is not { } n) return; if (ed.Pull is null) { if (_nodeLost) return; ed.StartPull(n); _nodeLost = true; }
        ed.PullTo(ToModel(p), Ctrl ? 0 : Tol); Moved?.Invoke(); InvalidateVisual();
    }
    /// <summary>Esc gjatë zvarritjes: pika nuk kapet përsëri pa u lëshuar mausi.</summary>
    bool _nodeLost;

    void NodeUp(PlanEditor ed)
    {
        if (_node is { } n) { if (!_moved) ed.PickNode(n); else if (ed.Pull is not null) ed.DropPull(); } _node = _nodeHover = null; _nodeLost = false;
    }

    /// <summary>Kursori mbi një pikë që kapet; null = asnjë.</summary>
    Cursor? NodeCursor(PlanEditor ed, Point p)
    {
        var n = ed.NodeAt(ToModel(p), Tol); if (n != _nodeHover) { _nodeHover = n; InvalidateVisual(); } return n is null ? null : n.End == 2 ? Cursors.SizeNS : Cursors.SizeAll;
    }

    void DrawNodes(DrawingContext dc, PlanEditor ed)
    {
        var pull = ed.Pull; bool Same(ANode? a, ANode b) => a is not null && a.Elem == b.Elem && a.End == b.End; var pick = ed.NodePick;
        if (pull is not null) DrawPull(dc, ed, pull);
        foreach (var n in ed.Nodes().OrderBy(n => n.Cat == Cat.Column))
        {
            bool now = Same(pull?.Node, n), hot = now || pull is null && Same(_nodeHover, n), on = pick is { } k && k.Elem == n.Elem && k.End == n.End, mine = ed.Sel.Contains(n.Elem); var p = ToPx(now ? pull!.To : n.At);
            if (p.X < -20 || p.Y < -20 || p.X > ActualWidth + 20 || p.Y > ActualHeight + 20) continue;
            if (n.Cat == Cat.Column)
            {
                double r = hot || on || mine ? 6.5 : 5; if (hot || on) dc.DrawEllipse(Br(Ui.Red, 0.18), null, p, r + 6, r + 6);
                dc.DrawEllipse(Br(Ui.Red), Pn(Colors.White, 1.2), p, r, r); if (n.Set || now) dc.DrawEllipse(Brushes.White, null, p, r * 0.4, r * 0.4);
            }
            else if (mine || hot || n.Set)
            {
                double r = hot || on ? 5.5 : mine ? 4.5 : 3.5; if (hot || on) dc.DrawRectangle(Br(Blue, 0.18), null, Sq(p, r + 5));
                dc.DrawRectangle(n.End == 2 ? Brushes.White : Br(Blue), n.End == 2 ? Pn(Blue, 1.6) : Pn(Colors.White, 1.2), Sq(p, r)); if (n.Set) dc.DrawRectangle(Brushes.White, null, Sq(p, r * 0.36));
            }
        }
        if (pull is null && _nodeHover is { } h && _mode == Drag.None && _inside && ed.NodePick is null) Hint(dc, h.Cat == Cat.Column ? "nyja e kolonës" : h.End == 2 ? "gjithë vija, anash" : "skaji i vijës");
    }

    void DrawPull(DrawingContext dc, PlanEditor ed, NodePull pull)
    {
        // trupi ku lejohet pika, vendi i vjetër dhe rruga
        var n = pull.Node; if (ed.Lv.Get(n.Elem) is { } e) dc.DrawGeometry(Br(Blue, 0.07), Pn(Blue, 1.2, true), Shape(e.Poly));
        var a = ToPx(n.At); var b = ToPx(pull.To); dc.DrawLine(Pn(Blue, 1, true), a, b); dc.DrawEllipse(Brushes.White, Pn(Ui.Sub, 1.2), a, 3.5, 3.5);
        var (x, y) = ed.NodeXY(n with { At = pull.To }); string Cm(double mm) => Num.F(Math.Round(mm / 5) * 0.5, "0.#");
        string at = n.Cat == Cat.Column ? $"ex {Cm(x)} · ey {Cm(y)} cm" : n.End == 2 ? $"{Cm(Math.Abs(y))} cm anash" : (Math.Abs(x) < 1 ? "" : $"{(x > 0 ? "zgjatur" : "shkurtuar")} {Cm(Math.Abs(x))} · ") + $"{Cm(Math.Abs(y))} cm anash";
        int rigid = pull.Floor.Count(Vk.Core.Analysis.LinkKind.Rigid), was = ed.Links().Count(Vk.Core.Analysis.LinkKind.Rigid); var used = new List<Rect>(); var o = new Point(_mouse.X + 16, _mouse.Y + 14);
        if (pull.Snap.Length > 0) { Tag(dc, pull.Snap, o, Snap, used); foreach (int k in new[] { -1, 1 }) dc.DrawLine(Pn(Snap, 1.4), new Point(b.X - 11, b.Y - 11 * k), new Point(b.X + 11, b.Y + 11 * k)); }
        Tag(dc, at, new Point(o.X, o.Y + (used.Count > 0 ? used[0].Height + 2 : 0)), Blue, used); if (rigid != was) Tag(dc, $"lidhje të ngurta {was} → {rigid}", new Point(o.X, used[^1].Bottom + 2), rigid < was ? Ui.Green : Ui.Orange, used);
    }
}
