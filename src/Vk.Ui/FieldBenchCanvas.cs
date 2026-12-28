using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Prerja e madhe e skedës "Armimi" për shkallët (dhe elementet e tjera me pak fusha): shufra klikohet, pikat blu tërhiqen për gjatësinë, rrota
/// zmadhon te miu. Vizatimi dhe vlerat janë të <see cref="FieldBench"/>.
/// </summary>
sealed class FieldBenchCanvas : FrameworkElement
{
    const double Pad = 22, Grip = 6; static readonly Color Blue = Color.FromRgb(21, 101, 192);
    FieldBench? _b; DrawingGroup? _pic; object? _picOf; double _picZ; string _ref = "";
    /// <summary>Piksela për një mm letre dhe vendi i pikës (0, 0) të vizatimit.</summary>
    double _z = 1; Point _o; bool _fit = true, _keep;

    public event Action? SaveAsked;
    /// <summary>U shtyp një shifër: vlera shkruhet te fusha poshtë.</summary>
    public event Action<string>? Digit;

    public FieldBenchCanvas() { Focusable = true; FocusVisualStyle = null; ClipToBounds = true; AutomationProperties.SetAutomationId(this, "benkFusha"); }
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    public void Show(FieldBench? b)
    {
        var was = _b; if (was is not null) was.Changed -= InvalidateVisual; _b = b; if (b is null) { InvalidateVisual(); return; }
        b.Changed += InvalidateVisual; if (b.Ref != _ref) { _ref = b.Ref; _fit = true; }
        // pas një ndryshimi betoni mbetet ku ishte; pamja e plotë rirregullohet vetëm kur vizatimi del nga dritarja
        else if (was is not null) { var d = was.Anchor - b.Anchor; _o = new Point(_o.X + d.X * _z, _o.Y - d.Y * _z); _keep = true; } InvalidateVisual();
    }
    public void Fit() { _fit = true; _keep = false; InvalidateVisual(); }
    protected override Size ArrangeOverride(Size s) { _keep = false; InvalidateVisual(); return base.ArrangeOverride(s); }

    Point Px(P2 q) => new(_o.X + q.X * _z, _o.Y - q.Y * _z);
    P2 At(Point p) => new((p.X - _o.X) / _z, (_o.Y - p.Y) / _z);
    double Tol => 8 / _z;

    void Place(FieldBench b)
    {
        if (!_fit) return; var e = b.D.Extents; if (e.IsEmpty || ActualWidth < 80 || ActualHeight < 80) return;
        if (_keep && _o.X + e.MinX * _z > 4 && _o.X + e.MaxX * _z < ActualWidth - 4 && _o.Y - e.MaxY * _z > 4 && _o.Y - e.MinY * _z < ActualHeight - 4) return; _keep = false;
        _z = Math.Clamp(Math.Min((ActualWidth - 2 * Pad) / Math.Max(e.W, 1), (ActualHeight - 2 * Pad) / Math.Max(e.H, 1)), 0.2, 12); _o = new Point(Math.Round((ActualWidth - e.W * _z) / 2 - e.MinX * _z), Math.Round((ActualHeight + e.H * _z) / 2 + e.MinY * _z));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (_b is not { } b || ActualWidth < 80) return; Place(b);
        if (!ReferenceEquals(_picOf, b.D) || Math.Abs(_picZ - _z) > 1e-9) { _picOf = b.D; _picZ = _z; _pic = SheetPainter.Build(b.D.Items, 1 / _z); }
        void In(Action a) { dc.PushTransform(new MatrixTransform(_z, 0, 0, _z, _o.X, _o.Y)); a(); dc.Pop(); }
        In(() => dc.DrawDrawing(_pic));
        // shufrat e fushës së zgjedhur (dhe ajo nën miun): blu dhe më të trasha
        void Light(string? key, double px, double alpha)
        {
            if (key is null) return; var l = b.D.Items.Where(p => p.Part == key).ToList(); if (l.Count == 0) return; var pen = new Pen(SheetPainter.BrushOf(Blue, alpha), px / _z) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; pen.Freeze();
            In(() =>
            {
                foreach (var p in l)
                    if (p is PLine { Pts.Count: > 1 } w) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(w.Pts[0].X, -w.Pts[0].Y), false, w.Closed); c.PolyLineTo(w.Pts.Skip(1).Select(q => new Point(q.X, -q.Y)).ToList(), true, true); } g.Freeze(); dc.DrawGeometry(null, pen, g); }
                    else if (p is Line { Layer: Layers.Bar or Layers.Stirrup } n) dc.DrawLine(pen, new Point(n.A.X, -n.A.Y), new Point(n.B.X, -n.B.Y));
                    else if (p is Circle ring && FieldBench.Ring(ring)) dc.DrawEllipse(null, pen, new Point(ring.C.X, -ring.C.Y), ring.R, ring.R);
                    else if (p is Circle { Fill: true } c) dc.DrawEllipse(SheetPainter.BrushOf(Blue, alpha), null, new Point(c.C.X, -c.C.Y), Math.Max(c.R, px * 0.8 / _z), Math.Max(c.R, px * 0.8 / _z));
            });
        }
        if (b.Hover != b.Sel) Light(b.Hover, 4, 0.35); Light(b.Sel, 3.2, 1);
        for (int i = 0; i < b.View.Handles.Count; i++)
        {
            var h = b.View.Handles[i]; bool on = b.Drag?.I == i, sel = on || b.Sel == h.Key; var c = Px(b.AtNow(i)); double r = sel || b.Hover == h.Key ? Grip + 1.5 : Grip;
            if (on)
            {
                var pen = new Pen(SheetPainter.BrushOf(Blue), 2.5) { DashStyle = new DashStyle(new[] { 3.0, 2 }, 0) }; dc.DrawLine(pen, Px(h.At), c);
            }
            dc.DrawEllipse(sel ? SheetPainter.BrushOf(Blue) : Brushes.White, new Pen(SheetPainter.BrushOf(Blue), 2), c, r, r);
            if (on || sel) Tip(dc, $"{Num.F(on ? b.Drag!.Value.Cm : h.Value, "0.#")} cm", new Point(c.X + 12, c.Y - 30));
        }
        Tell(b);
    }
    void Tip(DrawingContext dc, string s, Point at)
    {
        var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 13, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip); double w = t.Width + 14, h = t.Height + 6, x = Math.Clamp(at.X, 4, Math.Max(4, ActualWidth - w - 4)), y = Math.Clamp(at.Y, 4, Math.Max(4, ActualHeight - h - 4));
        dc.DrawRoundedRectangle(SheetPainter.BrushOf(Blue), null, new Rect(x, y, w, h), 3, 3); dc.DrawText(t, new Point(x + 7, y + 3));
    }

    /// <summary>Për provën automatike: ku klikohet çdo fushë dhe ku janë pikat që tërhiqen (px brenda vizatimit).</summary>
    void Tell(FieldBench b)
    {
        static string F(double v) => v.ToString("0", CultureInfo.InvariantCulture); var s = new StringBuilder($"zgjedhur={b.Sel} gati={(b.Waiting ? 0 : 1)}");
        foreach (var f in b.Fields) if (b.Spot(f.Key) is { } at) { var q = Px(at); s.Append($"; {f.Key}={F(q.X)},{F(q.Y)}"); }
        foreach (var h in b.View.Handles) { var q = Px(h.At); s.Append($"; pika {h.Key}={F(q.X)},{F(q.Y)}"); } AutomationProperties.SetItemStatus(this, s.ToString());
    }

    // ================================================================= mausi

    Point? _pan; bool _drag; static bool Free => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus(); if (_b is not { } b) return; var p = e.GetPosition(this); e.Handled = true;
        if (e.ChangedButton == MouseButton.Middle) { if (e.ClickCount == 2) Fit(); else { _pan = p; CaptureMouse(); } return; }
        if (e.ChangedButton == MouseButton.Right) { b.Pick(null); return; }
        if (e.ChangedButton != MouseButton.Left) { e.Handled = false; return; } var q = At(p);
        if (b.StartDrag(q, 11 / _z)) { _drag = true; CaptureMouse(); return; }
        if (b.HitAt(q, Tol) is { } hit) b.Pick(hit); else { b.Pick(null); _pan = p; CaptureMouse(); }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_b is not { } b) return; var p = e.GetPosition(this);
        if (_pan is { } was) { _fit = false; _o = new Point(_o.X + p.X - was.X, _o.Y + p.Y - was.Y); _pan = p; InvalidateVisual(); return; }
        if (_drag) { b.DragTo(At(p), Free); return; }
        b.Move(At(p), Tol); Cursor = b.GripAt(At(p), 11 / _z) is not null ? Cursors.SizeAll : b.Hover is not null ? Cursors.Hand : Cursors.Arrow;
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_pan is not null) { _pan = null; ReleaseMouseCapture(); return; }
        if (!_drag || e.ChangedButton != MouseButton.Left) return; _drag = false; ReleaseMouseCapture(); _b?.EndDrag();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _pan = null; if (!_drag) return; _drag = false; _b?.Cancel(); }
    protected override void OnMouseLeave(MouseEventArgs e) { if (!IsMouseCaptured) _b?.Leave(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { if (_b is null || _drag) return; ZoomAt(e.GetPosition(this), e.Delta > 0 ? 1.2 : 1 / 1.2); e.Handled = true; }
    void ZoomAt(Point p, double f) { var q = At(p); _fit = false; _z = Math.Clamp(_z * f, 0.2, 40); _o = new Point(p.X - q.X * _z, p.Y + q.Y * _z); InvalidateVisual(); }
    public void Zoom(double f) => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), f);

    // ================================================================= tastiera

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_b is not { } b) return; bool ctrl = Keyboard.Modifiers == ModifierKeys.Control; e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape: if (_drag) { _drag = false; b.Cancel(); ReleaseMouseCapture(); } else b.Pick(null); return;
            case Key.Delete or Key.Back when b.One is { } f: b.Reset(f); return;
            case Key.Z when ctrl: b.Undo(); return;
            case Key.Y when ctrl: b.Redo(); return;
            case Key.S when ctrl: SaveAsked?.Invoke(); return;
            case Key.Up when b.One is not null: b.NextDia(1); return;
            case Key.Down when b.One is not null: b.NextDia(-1); return;
            case Key.Right when b.One is not null: b.NextStep(1); return;
            case Key.Left when b.One is not null: b.NextStep(-1); return;
            case Key.Tab: { var l = b.Fields.Select(x => x.Key).ToList(); if (l.Count > 0) b.Pick(l[(l.IndexOf(b.Sel ?? "") + (Keyboard.Modifiers == ModifierKeys.Shift ? l.Count - 1 : 1) + l.Count) % l.Count]); return; }
        }
        int n = e.Key is >= Key.D0 and <= Key.D9 ? e.Key - Key.D0 : e.Key is >= Key.NumPad0 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1; if (n >= 0 && !ctrl && b.One is not null) { Digit?.Invoke(n.ToString()); return; }
        e.Handled = false;
    }
}
