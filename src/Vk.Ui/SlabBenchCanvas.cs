using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Drawing = Vk.Core.Drawing.Drawing;

namespace Vk.Ui;

/// <summary>
/// Vizatimi i skedës "Armimi" të soletave: plani i katit me shufrat e shtresave të ndezura dhe, kur është zgjedhur një grup, prerja e tij
/// poshtë. Llogaritja dhe vizatimi janë të gjitha te <see cref="SlabBench"/>.
/// </summary>
sealed class SlabBenchCanvas : FrameworkElement
{
    const double Pad = 6, Most = 3.6, Least = 2.5, Strip = 40, Gap = 4;
    SlabBench? _b, _for; SlabMap? _m; bool _built; string _sig = "";
    /// <summary>Piksela për një njësi të pamjes (një njësi ≈ 1 mm letre).</summary>
    double _u = Most; Size _size; DrawingGroup? _plan, _sec; Point _po, _so; Rect _pr, _sr;

    /// <summary>Rreshti i udhëzimit ndryshon me lëvizjen e mausit.</summary>
    public event Action? Hinted;
    /// <summary>U shtyp një shifër: vlera shkruhet te fusha poshtë.</summary>
    public event Action<string>? Digit;
    public event Action? SaveAsked;

    public SlabBenchCanvas() { Focusable = true; FocusVisualStyle = null; ClipToBounds = true; AutomationProperties.SetAutomationId(this, "benkSoleta"); }
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    public void Show(SlabBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; Redo();
    }

    /// <summary>Çfarë ndryshon pamjen e ndërtuar; lëvizja e mausit vizaton vetëm shtresën sipër.</summary>
    static string Sig(SlabBench b) => $"{b.Version}|{b.Tool}|{b.Under}";
    void Look() { if (_b is { } b && Sig(b) != _sig) Redo(); else InvalidateVisual(); }
    void Redo() { _built = false; InvalidateVisual(); }
    protected override Size ArrangeOverride(Size s) { if (s != _size) _built = false; return base.ArrangeOverride(s); }

    void Build()
    {
        if (_b is not { } b) return; var s = new Size(ActualWidth, ActualHeight); if (_built && ReferenceEquals(_for, b) && s == _size) return; if (s.Width < 120 || s.Height < 120) return;
        _for = b; _built = true; _sig = Sig(b); _size = s; double u = _u = Math.Clamp(Math.Min(s.Width / 262, s.Height / 200), Least, Most), w = (s.Width - 2 * Pad) / u, h = (s.Height - 2 * Pad) / u; double top = h > 90 ? h - Strip - Gap : h; var sec = top < h ? b.Section(w, Strip) : null; double hp = sec is null ? h : top; bool rose = sec is not null && _sec is null;
        var d = b.Plan(w, hp, out _m, top); if (rose && b.Version is var v) { b.Changed -= Look; b.Reveal(_m, hp); b.Changed += Look; if (b.Version != v) { d = b.Plan(w, hp, out _m, top); _sig = Sig(b); } } _plan = SheetPainter.Build(d.Items, 1 / u); _po = new Point(Pad, Pad + hp * u); _pr = new Rect(Pad, Pad, w * u, hp * u); _sec = sec is null ? null : SheetPainter.Build(sec.Items, 1 / u); _so = new Point(Pad, Pad + h * u); _sr = sec is null ? Rect.Empty : new Rect(Pad, Pad + (hp + Gap) * u, w * u, Strip * u); Tell(b);
    }
    /// <summary>Për provën automatike: ku bie çdo pikë e planit (px = x0 + k·X, y0 − k·Y, me X dhe Y në cm), sa grupe ka dhe cili është zgjedhur.</summary>
    void Tell(SlabBench b)
    {
        string F(double v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); double k = _m!.K * _u; var o = b.One;
        AutomationProperties.SetItemStatus(this, $"plani {F(_po.X - _m.X0 * k)} {F(_po.Y + _m.Y0 * k)} {F(k * 10)} grupe {b.Fd.Sets.Count(b.Visible)} dore {b.Fd.Sets.Count(x => x.Hand.Length > 0)} zgjedhur {b.Picked.Count} nr {o?.Nr ?? 0} copa {o?.Count ?? 0} shtresat {string.Join(",", b.Shown)}" + (b.CutsHere is { Count: > 0 } cs ? $" zona {b.Zones.Count} kufi {F((cs[0].Pts[0].X + cs[0].Pts[1].X) / 20)} {F((cs[0].Pts[0].Y + cs[0].Pts[1].Y) / 20)}" : ""));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); Build(); if (_b is not { } b || _m is null || _plan is null) return;
        void Paint(Point o, Action a) { dc.PushTransform(new TranslateTransform(o.X, o.Y)); dc.PushTransform(new ScaleTransform(_u, _u)); a(); dc.Pop(); dc.Pop(); }
        dc.PushClip(new RectangleGeometry(_pr)); Paint(_po, () => dc.DrawDrawing(_plan)); var over = b.Overlay(_m); if (over.Items.Count > 0) Paint(_po, () => SheetPainter.Paint(dc, over.Items, 1 / _u)); dc.Pop();
        if (_sec is null) return; double y = Math.Round(_sr.Y - Gap * _u / 2) + 0.5; dc.DrawLine(new Pen(Ui.B(Ui.Line), 1), new Point(0, y), new Point(ActualWidth, y)); dc.PushClip(new RectangleGeometry(_sr)); Paint(_so, () => dc.DrawDrawing(_sec)); dc.Pop();
    }

    // ================================================================= mausi

    Point? _pan; bool _drag;
    double Tol => 7 / (_u * _m!.K);
    P2 At(Point p) => _m!.From(new P2((p.X - _po.X) / _u, (_po.Y - p.Y) / _u));
    static bool Free => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
    static bool Ctrl => Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus(); if (_b is not { } b || _m is null) return; var p = e.GetPosition(this); e.Handled = true;
        if (e.ChangedButton == MouseButton.Middle) { if (e.ClickCount == 2) b.FitFloor(); else { _pan = p; CaptureMouse(); } return; }
        if (e.ChangedButton == MouseButton.Right) { if (!b.Enter()) b.Escape(); return; }
        if (e.ChangedButton != MouseButton.Left) { e.Handled = false; return; } if (!_pr.Contains(p)) return; var q = At(p);
        if (e.ClickCount == 2 && b.Tool == SlabTool.Select && b.Picked.Count > 0) { b.PickSame(); return; }
        if (!Ctrl && b.StartDrag(q, Tol, SlabBench.Arm(_m))) { _drag = true; CaptureMouse(); } else b.Click(q, Tol, Free, Ctrl);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_b is not { } b || _m is null) return; var p = e.GetPosition(this);
        if (_pan is { } was) { b.Pan(new P2(-(p.X - was.X), p.Y - was.Y) * (1 / (_u * _m.K))); _pan = p; return; }
        if (!_drag && !_pr.Contains(p)) { b.Leave(); Cursor = Cursors.Arrow; return; }
        var q = At(p); if (_drag) b.Drag(q, Tol, Free); else b.Move(q, Tol, Free);
        if (!_drag) Cursor = b.Locked.Length > 0 ? Cursors.Arrow : b.Tool != SlabTool.Select ? Cursors.Cross : b.GripAt(q, Tol, SlabBench.Arm(_m)) is { } g ? Arrow(b, g) : b.NoteAt(q, Tol).Length > 0 ? Cursors.SizeAll : b.HitAt(q, Tol).Id is { Length: > 0 } id ? b.Picked.Contains(id) ? Cursors.SizeAll : Cursors.Hand : Cursors.Arrow;
        InvalidateVisual(); Hinted?.Invoke();
    }
    /// <summary>Shigjeta e kapësit sipas drejtimit të shufrës në ekran.</summary>
    static Cursor Arrow(SlabBench b, string kind)
    {
        if (kind == "rot") return Cursors.Hand; if (kind.Length > 1 || b.One is not { } s) return Cursors.SizeAll; var w = kind is "a" or "b" ? s.W : s.W.Perp; double a = (Math.Atan2(w.Y, w.X) * 180 / Math.PI + 360) % 180;
        return a is < 22.5 or > 157.5 ? Cursors.SizeWE : a < 67.5 ? Cursors.SizeNESW : a < 112.5 ? Cursors.SizeNS : Cursors.SizeNWSE;
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_b is not { } b) return; if (_pan is not null && e.ChangedButton == MouseButton.Middle) { _pan = null; ReleaseMouseCapture(); return; }
        if (e.ChangedButton != MouseButton.Left || !_drag) return; _drag = false; ReleaseMouseCapture(); b.EndDrag(Ctrl); InvalidateVisual(); Hinted?.Invoke();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _pan = null; if (!_drag) return; _drag = false; _b?.Cancel(); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { if (_b is null || IsMouseCaptured) return; _b.Leave(); InvalidateVisual(); Hinted?.Invoke(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_b is not { } b || _m is null || _drag) return; var p = e.GetPosition(this); if (!_pr.Contains(p)) return; b.ZoomAt(At(p), e.Delta > 0 ? 1.2 : 1 / 1.2); e.Handled = true;
    }
    public void Zoom(double f) { if (_b is { } b && _m is not null) b.ZoomAt(At(new Point(_pr.X + _pr.Width / 2, _pr.Y + _pr.Height / 2)), f); }

    // ================================================================= tastiera

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_b is not { } b) return; bool ctrl = Keyboard.Modifiers == ModifierKeys.Control; double d = Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 50; e.Handled = true; bool any = b.Picked.Count > 0;
        switch (e.Key)
        {
            case Key.Delete or Key.Back: b.DeletePicked(); return;
            case Key.Escape: if (_drag) { _drag = false; b.Cancel(); ReleaseMouseCapture(); InvalidateVisual(); } else b.Escape(); return;
            case Key.Enter: b.Enter(); return;
            case Key.Z when ctrl: b.Undo(); return;
            case Key.Y when ctrl: b.Redo(); return;
            case Key.S when ctrl: SaveAsked?.Invoke(); return;
            case Key.A when ctrl: b.PickShown(); return;
            case Key.Left when any: b.Shift(new P2(-d, 0)); return;
            case Key.Right when any: b.Shift(new P2(d, 0)); return;
            case Key.Up when any: b.Shift(new P2(0, d)); return;
            case Key.Down when any: b.Shift(new P2(0, -d)); return;
        }
        int n = e.Key is >= Key.D0 and <= Key.D9 ? e.Key - Key.D0 : e.Key is >= Key.NumPad0 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1;
        if (n >= 0 && !ctrl) { Digit?.Invoke(n.ToString()); return; } if (e.Key is Key.OemMinus or Key.Subtract && b.Degrees) { Digit?.Invoke("-"); return; }
        e.Handled = false;
    }
}
