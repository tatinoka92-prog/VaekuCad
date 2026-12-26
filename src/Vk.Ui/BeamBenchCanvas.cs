using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Drawing = Vk.Core.Drawing.Drawing;

namespace Vk.Ui;

/// <summary>
/// Vizatimi i skedës "Armimi" të traut: shiriti me gjithë segmentet, segmenti në lartësi, diagrama As dhe tri prerjet. Shufrat
/// dhe stafat vizatohen, zgjidhen dhe tërhiqen këtu me maus; llogaritja është e gjitha te <see cref="BeamBench"/>.
/// </summary>
sealed class BeamBenchCanvas : FrameworkElement
{
    const double Pad = 14, Most = 3.75, Least = 2.75;
    BeamBench? _b;
    /// <summary>Piksela për një njësi të pamjes (një njësi ≈ 1 mm letre).</summary>
    double _u = Most;
    double _room = 500;
    Drawing? _strip, _elev; BeamBench.BenchMap? _map; readonly List<Drawing> _secs = new();
    DrawingGroup? _gStrip, _gElev; readonly List<DrawingGroup> _gSecs = new();
    Point _oStrip, _oElev; readonly List<Point> _oSecs = new(); Rect _rStrip, _rElev; readonly List<Rect> _rSecs = new();
    double _needed, _forW, _forRoom; int _ver = -1;

    /// <summary>Rreshti i udhëzimit ndryshon me lëvizjen e mausit.</summary>
    public event Action? Hinted;
    /// <summary>U shtyp një shifër gjatë vizatimit: gjatësia shkruhet te fusha poshtë.</summary>
    public event Action<string>? Digit;
    public event Action? SaveAsked;

    public BeamBenchCanvas() { Focusable = true; FocusVisualStyle = null; ClipToBounds = true; System.Windows.Automation.AutomationProperties.SetAutomationId(this, "benkPamja"); }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);
    /// <summary>Për provën automatike: ku bie segmenti në pamje (piksela: majtas, djathtas, sipër, poshtë) dhe sa shufra ka.</summary>
    void Tell(BeamBench b)
    {
        double X(double s) => _oElev.X + _map!.X(s) * _u; double Y(double z) => _oElev.Y - z * _map!.Ky * _u;
        System.Windows.Automation.AutomationProperties.SetItemStatus(this, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"trau {X(b.Sp.Face0):0} {X(b.Sp.Face1):0} {Y(b.Sp.Off):0} {Y(b.Sp.Off - b.Sp.H):0} shufra {b.InSpan(b.Span).Count()}"));
    }

    public void Show(BeamBench? b)
    {
        if (_b is not null) _b.Changed -= Redo; _b = b; if (b is not null) b.Changed += Redo; Redo();
    }
    /// <summary>Lartësia e dukshme: pamja zgjidhet që të hyjë e gjitha, përndryshe del rrota anash.</summary>
    public double Room { get => _room; set { if (Math.Abs(value - _room) < 1) return; _room = value; Redo(); } }

    void Redo() { _ver = -1; InvalidateMeasure(); InvalidateVisual(); }

    protected override Size MeasureOverride(Size s)
    {
        double w = double.IsInfinity(s.Width) ? 900 : s.Width; Build(Math.Max(w, 360)); return new Size(w, Math.Max(_needed, _room - 1));
    }

    void Build(double w)
    {
        if (_b is not { } b) return; if (_ver == b.Version && Math.Abs(w - _forW) < 0.5 && Math.Abs(_room - _forRoom) < 0.5) return;
        double u = Most; double total = Make(b, w, u); for (int k = 0; k < 2 && total > _room - 2 && u > Least; k++) { u = Math.Max(Least, u * Math.Max(0.8, (_room - 2) / total) - 0.02); total = Make(b, w, u); }
        _ver = b.Version; _forW = w; _forRoom = _room; _u = u; double free = Math.Max(0, _room - total);
        // vendi i lirë ndahet mes pjesëve
        double gap = Math.Min(26, free / 4), y = 8 + gap * 0.4;
        Rect At(Drawing d, double x, ref Point o, double top) { var e = d.Extents; o = new Point(x, top + e.MaxY * u); return new Rect(x + e.MinX * u, top, e.W * u, e.H * u); }
        _rStrip = At(_strip!, Pad, ref _oStrip, y); y = _rStrip.Bottom + 10 + gap; _rElev = At(_elev!, Pad, ref _oElev, y); y = _rElev.Bottom + 12 + gap;
        _oSecs.Clear(); _rSecs.Clear(); double cw = (w - 2 * Pad) / Math.Max(1, _secs.Count), h = _secs.Count == 0 ? 0 : _secs.Max(d => d.Extents.H) * u + SecHead + 16;
        for (int i = 0; i < _secs.Count; i++) { var r = new Rect(Pad + i * cw + 3, y, cw - 6, h); var e = _secs[i].Extents; double full = e.W * u, x = r.X + Math.Max(8, Math.Min(cw * 0.12, (r.Width - full) / 2)) - e.MinX * u; _rSecs.Add(r); _oSecs.Add(new Point(x, y + SecHead + e.MaxY * u)); }
        _needed = y + h + 8;
        Tell(b); _gStrip = SheetPainter.Build(_strip!.Items, 1 / u); _gElev = SheetPainter.Build(_elev!.Items, 1 / u); _gSecs.Clear(); foreach (var d in _secs) _gSecs.Add(SheetPainter.Build(d.Items, 1 / u));
    }
    const double SecHead = 30;
    double Make(BeamBench b, double w, double u)
    {
        double wu = (w - 2 * Pad) / u; _strip = b.Strip(wu); _elev = b.Elevation(wu, out var m); _map = m; _secs.Clear(); for (int i = 0; i < b.Cuts.Count; i++) _secs.Add(b.Section(i));
        return 8 + _strip.Extents.H * u + 10 + _elev.Extents.H * u + 12 + (_secs.Count == 0 ? 0 : _secs.Max(d => d.Extents.H) * u + SecHead + 16) + 8;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (_b is not { } b || _strip is null || _elev is null || _map is null) return;
        void Put(DrawingGroup? g, Point o) { if (g is null) return; dc.PushTransform(new TranslateTransform(o.X, o.Y)); dc.PushTransform(new ScaleTransform(_u, _u)); dc.DrawDrawing(g); dc.Pop(); dc.Pop(); }
        void Live(Drawing d, Point o) { if (d.Items.Count == 0) return; dc.PushTransform(new TranslateTransform(o.X, o.Y)); dc.PushTransform(new ScaleTransform(_u, _u)); SheetPainter.Paint(dc, d.Items, 1 / _u); dc.Pop(); dc.Pop(); }
        Put(_gStrip, _oStrip); var line = new Pen(Ui.B(Ui.Line), 1); double y0 = Math.Round(_rStrip.Bottom + 6) + 0.5; dc.DrawLine(line, new Point(0, y0), new Point(ActualWidth, y0));
        dc.PushClip(new RectangleGeometry(new Rect(Pad - 8, _rElev.Y - 4, ActualWidth - 2 * Pad + 16, _rElev.Height + 10))); Put(_gElev, _oElev); Live(b.Overlay(_map), _oElev); dc.Pop();
        for (int i = 0; i < _gSecs.Count; i++)
        {
            bool at = i == _card || b.DotCard == i; var r = _rSecs[i]; dc.DrawRoundedRectangle(at ? Ui.B(Color.FromRgb(255, 249, 249)) : Brushes.White, new Pen(Ui.B(at ? Ui.Red : Ui.Line), 1), r, 5, 5);
            var t = Text($"PRERJA {i + 1}-{i + 1}", 12.5, true, Ui.Ink); dc.DrawText(t, new Point(r.X + 10, r.Y + 8)); if (t.Width + 150 < r.Width) dc.DrawText(Text(b.CutTitle(i), 11.5, false, Ui.Sub), new Point(r.X + 18 + t.Width, r.Y + 9));
            dc.PushClip(new RectangleGeometry(r)); Put(_gSecs[i], _oSecs[i]); if (_dot is { } dd && dd.Card == i) dc.DrawEllipse(null, new Pen(SheetPainter.BrushOf(Blue), 1.6), new Point(_oSecs[i].X + _at.X * _u, _oSecs[i].Y - _at.Y * _u), 6, 6); Live(b.SectionOverlay(i), _oSecs[i]); dc.Pop();
        }
    }
    static readonly Color Blue = Color.FromRgb(21, 101, 192);
    FormattedText Text(string s, double size, bool bold, Color c) => new(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Ui.B(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    // ================================================================= mausi

    int _card = -1; Point? _pan; (string Id, int Index, int Card, Point From, bool Moved)? _dot; P2 _at;
    double Tol => 7 / _u;
    P2 From(Point p, Point o) => new((p.X - o.X) / _u, (o.Y - p.Y) / _u);
    int CardAt(Point p) => _rSecs.FindIndex(r => r.Contains(p));
    bool OnElev(Point p) => p.Y > _rStrip.Bottom + 6 && p.Y < _rElev.Bottom + 8;

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus(); if (_b is not { } b || _map is null) return; var p = e.GetPosition(this); bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (e.ChangedButton == MouseButton.Middle) { if (e.ClickCount == 2) { b.FitSpan(); Redo(); } else { _pan = p; CaptureMouse(); } e.Handled = true; return; }
        if (e.ChangedButton == MouseButton.Right) { if (!b.Enter()) b.Escape(); e.Handled = true; return; }
        if (e.ChangedButton != MouseButton.Left) return; e.Handled = true;
        if (p.Y <= _rStrip.Bottom + 6) { if (BeamBench.HitAt(_strip!, From(p, _oStrip), Tol) is { Kind: "hapesira" } h) b.GoTo(h.Index); return; }
        if (OnElev(p)) { var q = From(p, _oElev); if (b.StartDrag(q, _map, _elev!, Tol)) { CaptureMouse(); return; } b.Click(q, _map, _elev!, Tol, shift); return; }
        int c = CardAt(p); if (c < 0) return; var s = From(p, _oSecs[c]);
        if (b.Tool == BenchTool.Select && b.Locked.Length == 0 && b.DotNear(c, s, Tol * 1.3) is { } d) { _dot = (d.Id, d.Index, c, p, false); _at = b.SecAt(d.V, d.Zr); CaptureMouse(); b.Pick(d.Id); return; }
        b.ClickSection(c, s, _secs[c], Tol);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_b is not { } b || _map is null) return; var p = e.GetPosition(this); bool free = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (_pan is { } was) { b.Pan(-(p.X - was.X) / _u / _map.K); _pan = p; Redo(); return; }
        if (_dot is { } d) { if (d.Moved || (p - d.From).Length > 4) { _dot = d with { Moved = true }; _at = new P2(From(p, _oSecs[d.Card]).X, _at.Y); InvalidateVisual(); } return; }
        if (b.Dragging) { b.DragTo(From(p, _oElev), _map, Tol, free); InvalidateVisual(); Hinted?.Invoke(); return; }
        int c = CardAt(p); if (c != _card) _card = c;
        if (c >= 0) { b.Leave(); b.MoveSection(c, From(p, _oSecs[c])); Cursor = b.Tool != BenchTool.Select ? Cursors.Cross : b.DotNear(c, From(p, _oSecs[c]), Tol * 1.3) is not null ? Cursors.SizeWE : Cursors.Arrow; }
        else if (OnElev(p))
        {
            var q = From(p, _oElev); b.Move(q, _map, Tol, free);
            Cursor = b.Tool != BenchTool.Select ? Cursors.Cross : b.GripAt(q, _map, Tol) is not null ? Cursors.SizeWE : BeamBench.HitAt(_elev!, q, Tol) switch { { Kind: "shufra" or "zona" } => Cursors.Hand, { Kind: "prerja" } => Cursors.SizeWE, _ => Cursors.Arrow };
        }
        else { b.Leave(); Cursor = p.Y <= _rStrip.Bottom + 6 ? Cursors.Hand : Cursors.Arrow; }
        InvalidateVisual(); Hinted?.Invoke();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_b is not { } b) return;
        if (_pan is not null && e.ChangedButton == MouseButton.Middle) { _pan = null; ReleaseMouseCapture(); return; }
        if (e.ChangedButton != MouseButton.Left) return;
        if (_dot is { } d) { _dot = null; ReleaseMouseCapture(); if (d.Moved) b.MoveDot(d.Id, d.Index, b.SecFrom(_at).V); InvalidateVisual(); return; }
        if (b.Dragging) { b.EndDrag(); ReleaseMouseCapture(); }
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _pan = null; _dot = null; if (_b?.Dragging == true) _b.EndDrag(); }
    protected override void OnMouseLeave(MouseEventArgs e) { if (_b is null || _b.Dragging || _dot is not null) return; _b.Leave(); _card = -1; InvalidateVisual(); Hinted?.Invoke(); }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_b is not { } b || _map is null) return; var p = e.GetPosition(this); if (!OnElev(p)) return;   // jashtë pamjes rrota lëviz faqen
        b.ZoomAt(_map.S(From(p, _oElev).X), e.Delta > 0 ? 1.2 : 1 / 1.2); Redo(); e.Handled = true;
    }
    public void Zoom(double f) { if (_b is not { } b) return; var (a, c) = b.Shown; b.ZoomAt((a + c) / 2, f); Redo(); }
    public void Fit(bool all) { if (_b is not { } b) return; if (all) b.FitAll(); else b.FitSpan(); Redo(); }

    // ================================================================= tastiera

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_b is not { } b) return; bool ctrl = Keyboard.Modifiers == ModifierKeys.Control, shift = Keyboard.Modifiers == ModifierKeys.Shift; e.Handled = true;
        switch (e.Key)
        {
            case Key.Delete or Key.Back: b.DeletePicked(); return;
            case Key.Escape: if (b.Dragging) b.CancelDrag(); else b.Escape(); return;
            case Key.Enter: b.Enter(); return;
            case Key.Z when ctrl: b.Undo(); return;
            case Key.Y when ctrl: b.Redo(); return;
            case Key.S when ctrl: SaveAsked?.Invoke(); return;
            case Key.Left or Key.Right when b.Selected is not null && b.Tool == BenchTool.Select: b.Shift((e.Key == Key.Left ? -1 : 1) * (shift ? 10 : 50)); return;
            case Key.PageUp: b.GoTo(b.Span - 1); return;
            case Key.PageDown: b.GoTo(b.Span + 1); return;
        }
        int n = e.Key is >= Key.D0 and <= Key.D9 ? e.Key - Key.D0 : e.Key is >= Key.NumPad0 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1;
        if (n >= 0 && !ctrl && b.Typing) { Digit?.Invoke(n.ToString()); return; }
        e.Handled = false;
    }
}
