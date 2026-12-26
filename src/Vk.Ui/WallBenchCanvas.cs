using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Drawing = Vk.Core.Drawing.Drawing;

namespace Vk.Ui;

/// <summary>
/// Vizatimi i skedës "Armimi" të murit: majtas gjithë muri me katet, sipër kati në lartësi, nën të prerja në plan me të njëjtat vende,
/// poshtë koloncina e zgjedhur e zmadhuar me kartelat e stafave. Llogaritja është e gjitha te <see cref="WallBench"/>.
/// </summary>
sealed class WallBenchCanvas : FrameworkElement
{
    const double Pad = 14, Most = 3.75, Least = 2.6, StripW = 46, Gap = 6;
    /// <summary>Gjerësia më e vogël ku hyjnë të gjitha pjesët; dritarja më e ngushtë (edhe për një çast, gjatë hapjes) e pret pamjen djathtas.</summary>
    const double Narrow = 2 * Pad + (StripW + Gap + 170) * Least;
    WallBench? _b;
    /// <summary>Piksela për një njësi të pamjes (një njësi ≈ 1 mm letre).</summary>
    double _u = Most, _room = 500, _forW, _forRoom, _needed; bool _built; WallBench? _for;
    readonly Part _strip = new(), _elev = new(), _plan = new(), _zone = new(), _cards = new(); WallMap? _em; SecMap? _sm;

    sealed class Part
    {
        public Drawing? D; public DrawingGroup? G; public Point O; public Rect R;
        public void Put(Drawing d, double x, double y, double w, double h, double u) { D = d; O = new Point(x, y + h * u); R = new Rect(x, y, w * u, h * u); G = SheetPainter.Build(d.Items, 1 / u); }
    }

    /// <summary>Rreshti i udhëzimit ndryshon me lëvizjen e mausit.</summary>
    public event Action? Hinted;
    /// <summary>U shtyp një shifër: vlera shkruhet te fusha poshtë.</summary>
    public event Action<string>? Digit;
    public event Action? SaveAsked;

    public WallBenchCanvas() { Focusable = true; FocusVisualStyle = null; ClipToBounds = true; System.Windows.Automation.AutomationProperties.SetAutomationId(this, "benkMuri"); }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);
    /// <summary>Për provën automatike: muri te pamja (piksela: majtas, djathtas, sipër, poshtë), mesi i prerjes, rreshtat e koloncinës dhe sa shufra janë vizatuar.</summary>
    void Tell(WallBench b)
    {
        double X(double u) => _elev.O.X + _em!.X(u) * _u; double Y(double z) => _elev.O.Y - _em!.Y(z) * _u; var rows = b.Rows().Select(u => _zone.O.X + _sm!.At(new P2(u, 0)).X * _u); double zy = _zone.O.Y - (_sm?.At(new P2(0, b.St.Off)).Y ?? 0) * _u;
        System.Windows.Automation.AutomationProperties.SetItemStatus(this, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"muri {X(b.L.Ue0):0} {X(b.L.Ue1):0} {Y(b.St.Z1):0} {Y(b.St.Z0):0} prerja {_plan.O.Y - _em!.PlanY * _u:0} shufra {b.Bars.Count} stafa {b.Links().Count} koloncina {zy:0} ") + string.Join(" ", rows.Select(x => x.ToString("0", System.Globalization.CultureInfo.InvariantCulture))));
    }

    public void Show(WallBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; Redo();
    }
    /// <summary>Lartësia e dukshme: pamja zgjidhet që të hyjë e gjitha, përndryshe del rrota anash.</summary>
    public double Room { get => _room; set { if (Math.Abs(value - _room) < 1) return; _room = value; Redo(); } }

    string _sig = "";
    /// <summary>Çfarë ndryshon pamjen e ndërtuar (versioni, zgjedhja, mjeti); lëvizja e mausit vizaton vetëm shtresën sipër.</summary>
    static string Sig(WallBench b) => $"{b.Version}|{b.Z}|{b.Row}|{b.Link}|{b.Hole}|{b.Comb}|{b.Mesh}|{b.Bar}|{b.Tool}|{b.WholeWall}";
    void Look() { if (_b is { } b && Sig(b) != _sig) Redo(); else InvalidateVisual(); }
    void Redo() { _built = false; InvalidateMeasure(); InvalidateVisual(); }

    protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? 900 : s.Width; Build(Math.Max(w, Narrow)); return new Size(w, Math.Max(_needed, _room - 1)); }

    void Build(double w)
    {
        if (_b is not { } b) return; if (_built && ReferenceEquals(_for, b) && Math.Abs(w - _forW) < 0.5 && Math.Abs(_room - _forRoom) < 0.5) return;
        _for = b; _built = true; _sig = Sig(b); _forW = w; _forRoom = _room; double full = w - 2 * Pad, high = _room - 20;
        double u = _u = Math.Clamp(Math.Min(full / 250, high / 196), Least, Most), W = full / u, H = high / u, mw = W - StripW - Gap, x = Pad + (StripW + Gap) * u, y = 12;
        // poshtë: koloncina me kartelat; prerja merr aq sa do, pamjes i mbetet pjesa tjetër
        double wz = Math.Clamp(mw * 0.53, 90, 150), wc = mw - wz - Gap; var cards = b.Cards(wc, out double hc); bool none = b.L.Zones.Count == 0; double hz = none ? 14 : Math.Max(hc, Math.Clamp(H * 0.37, 62, 84)); b.Elevation(mw, 90, out var m0); b.Plan(mw, m0, out double hp);
        double he = Math.Max(66, H - hz - hp - 2 * Gap); H = he + hp + hz + 2 * Gap;
        _strip.Put(b.Strip(StripW, H), Pad, y, StripW, H, u); _elev.Put(b.Elevation(mw, he, out _em), x, y, mw, he, u); y += (he + Gap) * u; _plan.Put(b.Plan(mw, _em, out hp), x, y, mw, hp, u); y += (hp + Gap) * u;
        if (none) wz = mw; _zone.Put(b.ZoneView(wz, hz, out _sm), x, y, wz, hz, u); if (none) { _cards.Put(new Drawing("bosh"), x, y, 0, 0, u); }  else _cards.Put(cards, x + (wz + Gap) * u, y, wc, hc, u); _cards.O = new Point(x + (wz + Gap) * u, y); _needed = y + hz * u + 8; Tell(b);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (_b is not { } b || _em is null || _sm is null) return;
        void Paint(Point o, Action a) { dc.PushTransform(new TranslateTransform(o.X, o.Y)); dc.PushTransform(new ScaleTransform(_u, _u)); a(); dc.Pop(); dc.Pop(); }
        void Live(Drawing d, Point o) { if (d.Items.Count > 0) Paint(o, () => SheetPainter.Paint(dc, d.Items, 1 / _u)); }
        foreach (var p in new[] { _strip, _elev, _plan, _zone, _cards }) if (p.G is { } g) { dc.PushClip(new RectangleGeometry(new Rect(p.R.X - 6, p.R.Y - 5, p.R.Width + 12, p.R.Height + 10))); Paint(p.O, () => dc.DrawDrawing(g)); dc.Pop(); }
        Live(b.ElevationOverlay(_em), _elev.O); Live(b.PlanOverlay(_em), _plan.O); Live(b.ZoneOverlay(_sm), _zone.O);
        var line = new Pen(Ui.B(Ui.Line), 1); double at = Math.Round(_elev.R.X - Gap * _u / 2) + 0.5, ay = Math.Round(_zone.R.Y - Gap * _u / 2) + 0.5; dc.DrawLine(line, new Point(at, 8), new Point(at, Math.Max(ActualHeight - 8, 10))); dc.DrawLine(line, new Point(at, ay), new Point(Math.Max(ActualWidth, at), ay));
    }

    // ================================================================= mausi

    double Tol => 7 / _u; Part? _drag; Point? _pan;
    P2 In(Point p, Part a) => new((p.X - a.O.X) / _u, (a.O.Y - p.Y) / _u);
    static bool On(Point p, Part a) => a.R.Contains(p);
    void Take(Part? p) { _drag = p; CaptureMouse(); }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus(); if (_b is not { } b || _em is null || _sm is null) return; var p = e.GetPosition(this); bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift); e.Handled = true;
        if (e.ChangedButton == MouseButton.Middle) { if (e.ClickCount == 2) b.FitAll(); else if (!b.Whole) { _pan = p; CaptureMouse(); } return; }
        if (e.ChangedButton == MouseButton.Right) { if (!b.Enter()) b.Escape(); return; }
        if (e.ChangedButton != MouseButton.Left) { e.Handled = false; return; }
        if (On(p, _strip)) { if (BeamBench.HitAt(_strip.D!, In(p, _strip), Tol) is { Kind: "kati" } h) b.GoTo(h.Index); return; }
        if (On(p, _elev)) { var q = In(p, _elev); if (b.StartDrag(q, _em, _elev.D!, Tol)) Take(_elev); else b.ClickElevation(q, _em, _elev.D!, Tol, shift); return; }
        if (On(p, _plan)) { var q = In(p, _plan); if (b.StartLength(q, _em, Tol * 1.3)) Take(_plan); else b.ClickPlan(q, _em, _plan.D!, Tol); return; }
        if (On(p, _zone)) { var q = In(p, _zone); if (b.StartRow(q, _sm, Tol)) Take(_zone); else b.ClickZone(q, _sm, _zone.D!, Tol); return; }
        if (On(p, _cards)) { if (b.Tool != WallTool.Select) b.Tool = WallTool.Select; b.ClickZone(In(p, _cards), _sm, _cards.D!, Tol); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_b is not { } b || _em is null || _sm is null) return; var p = e.GetPosition(this); bool free = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (_pan is { } was) { b.Pan(-(p.X - was.X) / _u / _em.K); _pan = p; return; }
        if (_drag is not null) { if (_drag == _elev) b.MoveElevation(In(p, _elev), _em, Tol, free); else if (_drag == _plan) b.MovePlan(In(p, _plan), _em); else b.MoveZone(In(p, _zone), _sm, Tol); InvalidateVisual(); Hinted?.Invoke(); return; }
        bool sel = b.Tool == WallTool.Select; static bool Any(BeamBench.BenchHit h) => h.Kind is { Length: > 0 };
        if (On(p, _elev))
        {
            var q = In(p, _elev); b.MoveElevation(q, _em, Tol, free); Cursor = !sel ? WallBench.OnZone(b.Tool) ? Cursors.No : Cursors.Cross : b.GripAt(q, _em, Tol) is { } g ? g.Kind is "poshte" or "lart" ? Cursors.SizeNS : Cursors.SizeAll : Any(BeamBench.HitAt(_elev.D!, q, Tol)) ? Cursors.Hand : Cursors.Arrow;
        }
        else if (On(p, _plan))
        {
            var q = In(p, _plan); b.Leave(); b.MovePlan(q, _em); Cursor = b.Tool is WallTool.Vert or WallTool.Bound or WallTool.Opening ? Cursors.Cross : !sel ? Cursors.No : b.LengthGrip(_em) is { } g && (g.At - q).Len <= Tol * 1.3 ? Cursors.SizeWE : Any(BeamBench.HitAt(_plan.D!, q, Tol)) ? Cursors.Hand : Cursors.Arrow;
        }
        else if (On(p, _zone))
        {
            var q = In(p, _zone); b.MoveZone(q, _sm, Tol); Cursor = b.Tool == WallTool.Vert || WallBench.OnZone(b.Tool) ? Cursors.Cross : !sel ? Cursors.No : BeamBench.HitAt(_zone.D!, q, Tol) is var h && h.Kind == "rresht" ? b.Locked.Length > 0 || b.Fixed(h.Index) ? Cursors.Hand : Cursors.SizeWE : Any(h) ? Cursors.Hand : Cursors.Arrow;
        }
        else { b.Leave(); Cursor = On(p, _strip) || On(p, _cards) && Any(BeamBench.HitAt(_cards.D!, In(p, _cards), Tol)) ? Cursors.Hand : Cursors.Arrow; }
        InvalidateVisual(); Hinted?.Invoke();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_b is not { } b) return; if (_pan is not null && e.ChangedButton == MouseButton.Middle) { _pan = null; ReleaseMouseCapture(); return; }
        if (e.ChangedButton != MouseButton.Left || _drag is null) return; _drag = null; ReleaseMouseCapture(); b.EndDrag(); InvalidateVisual();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _pan = null; if (_drag is null) return; _drag = null; _b?.Cancel(); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { if (_b is null || IsMouseCaptured) return; _b.Leave(); InvalidateVisual(); Hinted?.Invoke(); }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_b is not { } b || _em is null || _drag is not null) return; var p = e.GetPosition(this); if (!On(p, _elev) && !On(p, _plan)) return;   // jashtë pamjes rrota lëviz faqen
        b.ZoomAt(_em.U(In(p, _elev).X), e.Delta > 0 ? 1.2 : 1 / 1.2); e.Handled = true;
    }
    public void Zoom(double f) { if (_b is { } b && _em is { } m) b.ZoomAt((m.U0 + m.U1) / 2, f); }

    // ================================================================= tastiera

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_b is not { } b) return; bool ctrl = Keyboard.Modifiers == ModifierKeys.Control; double d = Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 50; e.Handled = true;
        switch (e.Key)
        {
            case Key.Delete or Key.Back: b.DeletePicked(); return;
            case Key.Escape: if (_drag is not null) { _drag = null; b.Cancel(); ReleaseMouseCapture(); InvalidateVisual(); } else b.Escape(); return;
            case Key.Enter: b.Enter(); return;
            case Key.Z when ctrl: b.Undo(); return;
            case Key.Y when ctrl: b.Redo(); return;
            case Key.S when ctrl: SaveAsked?.Invoke(); return;
            case Key.Left or Key.Right when b.Selected is not null: b.Shift(e.Key == Key.Left ? -d : d, 0); return;
            case Key.Up or Key.Down when b.Selected is not null: b.Shift(0, e.Key == Key.Up ? d : -d); return;
            case Key.PageUp: b.GoTo(b.I + 1); return;
            case Key.PageDown: b.GoTo(b.I - 1); return;
        }
        int n = e.Key is >= Key.D0 and <= Key.D9 ? e.Key - Key.D0 : e.Key is >= Key.NumPad0 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1;
        if (n >= 0 && !ctrl) { Digit?.Invoke(n.ToString()); return; }
        e.Handled = false;
    }
}
