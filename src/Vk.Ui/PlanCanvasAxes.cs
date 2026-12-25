using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Akset te plani: kliko aksin (ose kutinë e emrit) dhe dalin dy dorezat; doreza zvarritet vetëm përgjatë aksit dhe ngjitet te akset fqinje,
/// katrori pranë emrit ndez ose fik treguesin e atij skaji.
/// </summary>
public sealed partial class PlanCanvas
{
    AxisPick _axes = new(Array.Empty<AxisMark>()); readonly List<string> _axSel = new(); string? _axHover;
    (AxisMark M, bool B)? _axEnd; double _axBy; AxisMark? _axTo;

    /// <summary>Akset kapen vetëm kur vizatohet (jo te modeli analitik dhe rezultatet).</summary>
    public bool AxesOn { get; set; } = true;
    public AxisPick AxesNow => _axes;
    /// <summary>Akset e zgjedhura (çelësat); te mjeti "Aks" ai i zgjedhur atje.</summary>
    public IReadOnlyList<string> AxisSel => Ed is { Tool: PlanTool.Axis } ed ? ed.SelGrid is { } g ? new[] { PlanNotes.AxisKey(g) } : Array.Empty<string>() : _axSel;
    public event Action? AxisPicked;
    /// <summary>Skajet e tërhequra dhe sa (mm letre, + = jashtë).</summary>
    public event Action<IReadOnlyList<(AxisMark M, bool B)>, double>? AxisPulled;
    /// <summary>Treguesi i një skaji u ndez ose u fik.</summary>
    public event Action<AxisMark, bool, bool>? AxisHead;

    public void PickAxes(IEnumerable<string> l) { _axSel.Clear(); _axSel.AddRange(l.Where(k => _axes.Get(k) is not null).Distinct()); InvalidateVisual(); AxisPicked?.Invoke(); }
    bool AxisTool(PlanEditor ed) => !NotesMode && !ed.Busy && (ed.Tool == PlanTool.Select && AxesOn && ed.Sel.Count == 0 || ed.Tool == PlanTool.Axis);
    Point AxPx(P2 q) => new(_pan.X + q.X * _zoom, _pan.Y - q.Y * _zoom);
    /// <summary>Katrori i treguesit: anash skajit, që të duket edhe kur plani është i tëri në ekran.</summary>
    Point CheckAt(AxisMark m, bool b) { var u = m.Out(b); var n = Math.Abs(u.Y) >= Math.Abs(u.X) ? new P2(Math.Abs(u.Y), -u.X * Math.Sign(u.Y)) : new P2(-u.Y * Math.Sign(u.X), Math.Abs(u.X)); var e = AxPx(m.End(b)); return new Point(e.X + n.X * 19, e.Y - n.Y * 19); }

    /// <summary>Zgjedhja e akseve hiqet kur zgjidhet element ose merret mjet tjetër.</summary>
    void AxesFollow() { if (_axSel.Count > 0 && Ed is { } ed && (ed.Tool != PlanTool.Select || ed.Sel.Count > 0 || ed.SelLines.Count > 0)) { _axSel.Clear(); AxisPicked?.Invoke(); } }

    /// <summary>Klik mbi dorezën, katrorin ose kutinë e emrit: true = e mori aksi.</summary>
    bool AxisDown(PlanEditor ed, Point p, bool more)
    {
        if (!AxisTool(ed)) return false; var q = ToPaper(p);
        foreach (var m in AxisSel.Select(_axes.Get).OfType<AxisMark>()) foreach (bool b in new[] { false, true }) if ((CheckAt(m, b) - p).Length <= 9) { AxisHead?.Invoke(m, b, !m.Head(b)); return true; }
        _axEnd = _axes.EndAt(q, 9 / _zoom, AxisSel);
        if (_axEnd is null && ed.Tool == PlanTool.Select)
            foreach (var m in _axes.All) foreach (bool b in new[] { true, false })
                if (_axEnd is null && m.Head(b) && m.BoxOf(b).Contains(q))
                {
                    _axEnd = (m, b); if (more && _axSel.Contains(m.Key)) { _axEnd = null; PickAxes(_axSel.Where(k => k != m.Key).ToList()); return true; }
                    if (!_axSel.Contains(m.Key)) PickAxes(more ? _axSel.Append(m.Key).ToList() : new[] { m.Key });
                }
        if (_axEnd is null) return false;
        _axBy = 0; _axTo = null; _mode = Drag.AxisEnd; CaptureMouse(); return true;
    }

    /// <summary>Aksi i zgjedhur me klik te vija e tij, aty ku s'ka element.</summary>
    AxisMark? AxisLine(PlanEditor ed, Point p) => ed.Tool == PlanTool.Select && AxisToolFree(ed) && _hover is null && _lineHover is null && _digHover is null && _opening is null && !ed.Lv.At(ToModel(p), Tol * 0.4).Any() ? _axes.At(ToPaper(p), 5 / _zoom) : null;
    bool AxisToolFree(PlanEditor ed) => !NotesMode && !ed.Busy && AxesOn;

    void AxisDrag(Point p)
    {
        if (_axEnd is not { } e) return; var d = (p - _down) / _zoom; (_axBy, _axTo) = _axes.Drag(e.M, e.B, new P2(d.X, -d.Y), 8 / _zoom, _axes.With(e.M, e.B, AxisSel).Select(x => x.M.Key)); InvalidateVisual();
    }

    void AxisUp()
    {
        if (_axEnd is { } e && _moved && Math.Abs(_axBy) > 0.004) AxisPulled?.Invoke(_axes.With(e.M, e.B, AxisSel), _axBy); _axEnd = null; _axTo = null;
    }

    /// <summary>Kursori mbi dorezë ose kuti emri; null = nuk është aksi nën maus.</summary>
    Cursor? AxisCursor(PlanEditor ed, Point p)
    {
        string? was = _axHover; _axHover = null; Cursor? c = null;
        if (AxisTool(ed))
        {
            var q = ToPaper(p); if (AxisSel.Select(_axes.Get).OfType<AxisMark>().Any(m => (CheckAt(m, false) - p).Length <= 9 || (CheckAt(m, true) - p).Length <= 9)) c = Cursors.Hand;
            else if ((_axes.EndAt(q, 9 / _zoom, AxisSel) ?? (ed.Tool == PlanTool.Select ? _axes.All.SelectMany(m => new[] { (M: m, B: false), (M: m, B: true) }).Where(x => x.M.Head(x.B) && x.M.BoxOf(x.B).Contains(q)).Select(x => ((AxisMark, bool)?)x).FirstOrDefault() : null)) is { } e)
            {
                var u = e.Item1.Out(e.Item2); c = Math.Abs(u.Y) > 0.92 ? Cursors.SizeNS : Math.Abs(u.X) > 0.92 ? Cursors.SizeWE : Cursors.SizeAll; _axHover = e.Item1.Key;
            }
            else if (AxisLine(ed, p) is { } l) _axHover = l.Key;
        }
        if (was != _axHover) InvalidateVisual(); return c;
    }

    void DrawAxisEnds(DrawingContext dc, PlanEditor ed)
    {
        if (!AxisTool(ed)) return; Geometry Way(AxisMark m) { var g = new StreamGeometry(); using (var c = g.Open()) { var l = m.Pts(); c.BeginFigure(AxPx(l[0]), false, false); c.PolyLineTo(l.Skip(1).Select(AxPx).ToList(), true, true); } g.Freeze(); return g; }
        if (_axHover is { } h && ed.Tool == PlanTool.Select && !AxisSel.Contains(h) && _axes.Get(h) is { } hm) dc.DrawGeometry(null, new Pen(Br(Blue, 0.3), 5), Way(hm));
        if (_mode == Drag.AxisEnd && _moved && _axEnd is { } e)
        {
            var l = _axes.With(e.M, e.B, AxisSel); Ghost(dc, l.SelectMany(x => x.M.Pull(x.B, _axBy).Prims())); foreach (var (m, b) in l) dc.DrawEllipse(Brushes.White, Pn(Blue, 1.8), AxPx(m.Pull(b, _axBy).End(b)), 5, 5);
            // skaji i aksit fqinj ku u ngjit
            if (_axTo is { } to) { var u = e.M.Out(e.B); var a = AxPx(e.M.Pull(e.B, _axBy).End(e.B)); var z = AxPx(to.End(to.Out(e.B).Dot(u) > 0 ? e.B : !e.B)); dc.DrawLine(Pn(Snap, 1.2, true), a, z); dc.DrawEllipse(null, Pn(Snap, 1.8), z, 5, 5); }
            double cm = _axBy * Sc / 10; Hint(dc, (cm >= 0 ? "zgjatet +" : "shkurtohet −") + $"{Num.F(Math.Abs(cm), "0")} cm" + (_axTo is { } t ? $" · si aksi {t.Name}" : "")); return;
        }
        foreach (var m in AxisSel.Select(_axes.Get).OfType<AxisMark>())
        {
            if (ed.Tool == PlanTool.Select) { dc.DrawGeometry(null, Pn(Blue, 2), Way(m)); foreach (bool b in new[] { false, true }) if (m.Head(b)) { var x = m.BoxOf(b); dc.DrawRoundedRectangle(null, Pn(Blue, 1.6), new Rect(AxPx(new P2(x.MinX, x.MaxY)), AxPx(new P2(x.MaxX, x.MinY))), m.H / 2 * _zoom, m.H / 2 * _zoom); } }
            foreach (bool b in new[] { false, true })
            {
                dc.DrawEllipse(Brushes.White, Pn(Blue, 1.8), AxPx(m.End(b)), 5, 5); var c = CheckAt(m, b); dc.DrawRectangle(Brushes.White, Pn(Blue, 1.4), Sq(c, 6));
                if (m.Head(b)) { dc.DrawLine(Pn(Blue, 2), new Point(c.X - 3.5, c.Y), new Point(c.X - 1, c.Y + 3)); dc.DrawLine(Pn(Blue, 2), new Point(c.X - 1, c.Y + 3), new Point(c.X + 4, c.Y - 3.5)); }
            }
        }
    }
}
