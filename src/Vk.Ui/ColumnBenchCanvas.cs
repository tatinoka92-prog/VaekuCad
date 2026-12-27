using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Drawing = Vk.Core.Drawing.Drawing;

namespace Vk.Ui;

/// <summary>
/// Vizatimi i skedës "Armimi" të kolonës: majtas gjithë kolona me katet, pastaj kati në lartësi, djathtas prerja e madhe me kartelat
/// e stafave. Shufrat vihen dhe tërhiqen, stafat vizatohen duke klikuar shufrat; llogaritja është e gjitha te <see cref="ColumnBench"/>.
/// </summary>
sealed class ColumnBenchCanvas : FrameworkElement
{
    const double Pad = 14, Most = 3.75, Least = 2.6, StripW = 38, LowH = 118;
    /// <summary>Gjerësia më e vogël ku hyjnë të tria pjesët; dritarja më e ngushtë (edhe për një çast, gjatë hapjes) e pret pamjen djathtas.</summary>
    const double Narrow = 2 * Pad + (StripW + 78 + 10 + 62) * Least;
    ColumnBench? _b;
    /// <summary>Piksela për një njësi të pamjes (një njësi ≈ 1 mm letre).</summary>
    double _u = Most, _room = 500, _forW, _forRoom, _needed; int _ver = -1; ColumnBench? _for;
    readonly Part _strip = new(), _elev = new(), _sec = new(), _cards = new(); ColMap? _em; SecMap? _sm;

    sealed class Part
    {
        public Drawing? D; public DrawingGroup? G; public Point O; public Rect R;
        public void Put(Drawing d, double x, double y, double w, double h, double u) { D = d; O = new Point(x, y + h * u); R = new Rect(x, y, w * u, h * u); G = SheetPainter.Build(d.Items, 1 / u); }
    }

    /// <summary>Rreshti i udhëzimit ndryshon me lëvizjen e mausit.</summary>
    public event Action? Hinted;
    /// <summary>U shtyp një shifër me një shufër ose zonë të zgjedhur: vlera shkruhet te fusha poshtë.</summary>
    public event Action<string>? Digit;
    public event Action? SaveAsked;
    /// <summary>Klik te një kat i kolonës.</summary>
    public event Action<int>? StoreyAsked;

    public ColumnBenchCanvas() { Focusable = true; FocusVisualStyle = null; ClipToBounds = true; System.Windows.Automation.AutomationProperties.SetAutomationId(this, "benkKolona"); }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);
    /// <summary>Për provën automatike: skajet e betonit te prerja (piksela), kufiri i poshtëm dhe i sipërm i katit, sa shufra dhe stafa.</summary>
    void Tell(ColumnBench b)
    {
        var x = b.Sec.Bounds; var p = _sm!.At(x.Min); var q = _sm.At(x.Max); string mid = b.Middle is { } m ? $"{_elev.O.Y - _em!.Y(m.Bot) * _u:0} {_elev.O.Y - _em.Y(m.Top) * _u:0}" : "0 0";
        System.Windows.Automation.AutomationProperties.SetItemStatus(this, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"prerja {_sec.O.X + p.X * _u:0} {_sec.O.X + q.X * _u:0} {_sec.O.Y - q.Y * _u:0} {_sec.O.Y - p.Y * _u:0} lartesia {_elev.O.X + _em!.X(b.AlongV ? x.Center.Y : x.Center.X) * _u:0} ") + mid + $" shufra {b.Sb.Count} stafa {b.Sb.Hoops.Count}");
    }

    public void Show(ColumnBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; Redo();
    }
    /// <summary>Lartësia e dukshme: pamja zgjidhet që të hyjë e gjitha, përndryshe del rrota anash.</summary>
    public double Room { get => _room; set { if (Math.Abs(value - _room) < 1) return; _room = value; Redo(); } }

    string _sig = "";
    /// <summary>Çfarë ndryshon pamjen e ndërtuar (zgjedhja, zona, versioni); lëvizja e mausit vizaton vetëm shtresën sipër.</summary>
    static string Sig(ColumnBench b) => $"{b.Version}|{string.Join(",", b.Picked)}|{b.Loop}|{b.Zone}|{b.Tool}|{b.Scope}";
    void Look() { if (_b is { } b && Sig(b) != _sig) Redo(); else InvalidateVisual(); }
    void Redo() { _ver = -1; InvalidateMeasure(); InvalidateVisual(); }

    protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? 900 : s.Width; Build(Math.Max(w, Narrow)); return new Size(w, Math.Max(_needed, _room - 1)); }

    void Build(double w)
    {
        if (_b is not { } b) return; if (_ver >= 0 && ReferenceEquals(_for, b) && Math.Abs(w - _forW) < 0.5 && Math.Abs(_room - _forRoom) < 0.5) return;
        _for = b; _ver = b.Version; _sig = Sig(b); _forW = w; _forRoom = _room; double full = w - 2 * Pad, high = _room - 20;
        // njësia: gjerësia mban të tria pjesët dhe lartësia prerjen me kartelat
        double u = _u = Math.Clamp(Math.Min(full / 218, high / 150), Least, Most); double W = full / u, H = Math.Max(LowH, high / u), ew = Math.Clamp(W * 0.36, 78, 112), sw = W - StripW - ew - 10, sx = Pad + (StripW + ew + 10) * u, y = 12;
        _strip.Put(b.Strip(StripW, H), Pad, y, StripW, H, u); _elev.Put(b.Elevation(ew, H, out _em), Pad + (StripW + 4) * u, y, ew, H, u);
        var cards = b.Cards(sw, out double hc); double sh = H - hc - 4; if (sh < 62) { sh = 62; H = sh + hc + 4; }
        _sec.Put(b.SectionView(sw, sh, out _sm), sx, y, sw, sh, u); _cards.Put(cards, sx, y + (sh + 4) * u, sw, hc, u); _cards.O = new Point(sx, y + (sh + 4) * u); _needed = y + H * u + 8; Tell(b);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (_b is not { } b || _em is null || _sm is null) return;
        void Paint(Point o, Action a) { dc.PushTransform(new TranslateTransform(o.X, o.Y)); dc.PushTransform(new ScaleTransform(_u, _u)); a(); dc.Pop(); dc.Pop(); }
        void Live(Drawing d, Point o) { if (d.Items.Count > 0) Paint(o, () => SheetPainter.Paint(dc, d.Items, 1 / _u)); }
        foreach (var p in new[] { _strip, _elev, _sec, _cards }) if (p.G is { } g) { dc.PushClip(new RectangleGeometry(new Rect(p.R.X - 8, p.R.Y - 6, p.R.Width + 12, p.R.Height + 14))); Paint(p.O, () => dc.DrawDrawing(g)); dc.Pop(); }
        Live(b.ElevationOverlay(_em), _elev.O); Live(b.SectionOverlay(_sm), _sec.O);
        var line = new Pen(Ui.B(Ui.Line), 1); foreach (double x in new[] { _elev.R.X - 2 * _u, _sec.R.X - 3 * _u }) { double at = Math.Round(x) + 0.5; dc.DrawLine(line, new Point(at, 8), new Point(at, Math.Max(ActualHeight - 8, 10))); }
    }

    // ================================================================= mausi

    double Tol => 7 / _u; Point _down;
    P2 In(Point p, Part a) => new((p.X - a.O.X) / _u, (a.O.Y - p.Y) / _u);
    static bool On(Point p, Part a) => a.R.Contains(p);

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus(); if (_b is not { } b || _em is null || _sm is null) return; var p = e.GetPosition(this); bool shift = (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) != 0; e.Handled = true;
        if (e.ChangedButton == MouseButton.Right) { if (!b.Enter()) b.Escape(); return; }
        if (e.ChangedButton != MouseButton.Left) { e.Handled = false; return; } _down = p;
        if (On(p, _strip)) { if (BeamBench.HitAt(_strip.D!, In(p, _strip), Tol) is { Kind: "kati" } h) StoreyAsked?.Invoke(h.Index); return; }
        if (On(p, _elev))
        {
            var q = In(p, _elev); if (b.GripAt(q, _em, Tol * 1.3) is { } g && b.StartDrag(g, q, _em)) { CaptureMouse(); return; }
            if (b.Tool == ColTool.Select && BeamBench.HitAt(_elev.D!, q, Tol) is { Kind: "kati" } k && k.Index != b.I) { StoreyAsked?.Invoke(k.Index); return; }
            b.ClickElevation(q, _em, _elev.D!, Tol); return;
        }
        if (On(p, _cards)) { if (b.Tool != ColTool.Select) b.Tool = ColTool.Select; b.ClickSection(In(p, _cards), _sm, _cards.D!, Tol, shift); return; }
        if (!On(p, _sec)) return; var s = In(p, _sec); if (!shift && b.StartBar(s, _sm, Tol)) { _bar = true; CaptureMouse(); return; }
        b.ClickSection(s, _sm, _sec.D!, Tol, shift);
    }
    bool _bar;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_b is not { } b || _em is null || _sm is null) return; var p = e.GetPosition(this);
        if (IsMouseCaptured) { if (_bar) { if ((p - _down).Length > 4) b.MoveSection(In(p, _sec), _sm); } else b.MoveElevation(In(p, _elev), _em); Hinted?.Invoke(); return; }
        if (On(p, _sec))
        {
            var s = In(p, _sec); b.Reach = Tol / _sm.K; b.MoveSection(s, _sm); Cursor = b.Tool is ColTool.Bar or ColTool.Loop or ColTool.Poly or ColTool.Tie ? Cursors.Cross : BeamBench.HitAt(_sec.D!, s, Tol) switch { { Kind: "pika" } h => h.Index < b.Sb.Count && b.IsCorner(h.Index) || b.Locked.Length > 0 ? Cursors.Hand : Cursors.SizeAll, { Kind: "stafa" or "propozim" } => Cursors.Hand, _ => Cursors.Arrow };
        }
        else if (On(p, _elev))
        {
            var q = In(p, _elev); if (b.Tool == ColTool.Zone) b.MoveElevation(q, _em); else b.Leave();
            Cursor = b.Tool == ColTool.Zone ? Cursors.Cross : b.GripAt(q, _em, Tol * 1.3) is not null ? Cursors.SizeNS : BeamBench.HitAt(_elev.D!, q, Tol).Kind is "shufra" or "zona" or "kati" ? Cursors.Hand : Cursors.Arrow;
        }
        else { b.Leave(); Cursor = On(p, _strip) || On(p, _cards) && BeamBench.HitAt(_cards.D!, In(p, _cards), Tol).Kind is { Length: > 0 } ? Cursors.Hand : Cursors.Arrow; }
        Hinted?.Invoke();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_b is not { } b || e.ChangedButton != MouseButton.Left || !IsMouseCaptured) return; bool bar = _bar; _bar = false; ReleaseMouseCapture();
        // pa lëvizur: ishte vetëm klik mbi shufrën
        if (!b.EndDrag() && bar && (e.GetPosition(this) - _down).Length <= 4) b.ClickSection(In(_down, _sec), _sm!, _sec.D!, Tol); Released?.Invoke();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); if (_bar) { _bar = false; _b?.Cancel(); InvalidateVisual(); } }
    protected override void OnMouseLeave(MouseEventArgs e) { if (_b is null || IsMouseCaptured) return; _b.Leave(); InvalidateVisual(); Hinted?.Invoke(); }
    /// <summary>Një tërheqje është në punë: rillogaritja që vjen nga sfondi pret lëshimin e mausit.</summary>
    public bool Dragging => IsMouseCaptured;
    public event Action? Released;
    /// <summary>Po hapet një kat tjetër: tastet presin.</summary>
    public bool Held { get; set; }

    // ================================================================= tastiera

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_b is not { } b) return; if (Held) { e.Handled = true; return; } bool ctrl = Keyboard.Modifiers == ModifierKeys.Control; e.Handled = true;
        switch (e.Key)
        {
            case Key.Delete or Key.Back: b.DeletePicked(); return;
            case Key.Escape: if (IsMouseCaptured) { b.Cancel(); _bar = false; ReleaseMouseCapture(); InvalidateVisual(); } else b.Escape(); return;
            case Key.Enter: b.Enter(); return;
            case Key.Z when ctrl: b.Undo(); return;
            case Key.Y when ctrl: b.Redo(); return;
            case Key.S when ctrl: SaveAsked?.Invoke(); return;
            case Key.PageUp when b.I + 1 < b.S.Storeys.Count: StoreyAsked?.Invoke(b.I + 1); return;
            case Key.PageDown when b.I > 0: StoreyAsked?.Invoke(b.I - 1); return;
        }
        int n = e.Key is >= Key.D0 and <= Key.D9 ? e.Key - Key.D0 : e.Key is >= Key.NumPad0 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1;
        if (n >= 0 && !ctrl && (b.FromCorner is not null || b.Zone is not null)) { Digit?.Invoke(n.ToString()); return; }
        e.Handled = false;
    }
}
