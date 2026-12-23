using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Drawing;
using VDrawing = Vk.Core.Drawing.Drawing;

namespace Vk.Cad;

/// <summary>
/// Vizatimi i një flete të Vk.Core në WPF, në mm letre (Y lart → poshtë në ekran). Çdo bllok (pamja, prerja1, tabela …)
/// ndërtohet si grup më vete, që të lëvizë me dorë pa rindërtuar fletën.
/// </summary>
static class SheetPainter
{
    static readonly Dictionary<string, Color> Colors0 = new();

    public static Color ColorOf(string layer)
    {
        if (Colors0.TryGetValue(layer, out var c)) return c;
        var def = Layers.All.FirstOrDefault(x => x.Name == layer);
        c = def is null ? System.Windows.Media.Colors.Black : Color.FromRgb(def.R, def.G, def.B);
        if (layer == Layers.ConcreteFill) c = Color.FromRgb(232, 229, 224);
        // shtresat e bardha/të verdha të AutoCAD-it lexohen në letër të bardhë si të zeza
        if (c.R > 235 && c.G > 235 && c.B > 235 && layer != Layers.ConcreteFill) c = System.Windows.Media.Colors.Black;
        Colors0[layer] = c;
        return c;
    }

    static double Lw(string layer) => Layers.All.FirstOrDefault(x => x.Name == layer)?.Lw ?? 0.18;
    static string Lt(string layer) => Layers.All.FirstOrDefault(x => x.Name == layer)?.Ltype ?? "";

    static Point M(P2 p) => new(p.X, -p.Y);

    /// <summary>Grupi i ngrirë i vizatimit; <paramref name="minW"/> = trashësia minimale e vijës (mm, sipas zmadhimit).</summary>
    public static DrawingGroup Build(IReadOnlyList<Prim> items, double minW)
    {
        var g = new DrawingGroup();
        using (var dc = g.Open()) Paint(dc, items, minW);
        g.Freeze();
        return g;
    }

    public static void Paint(DrawingContext dc, IReadOnlyList<Prim> items, double minW)
    {
        var pens = new Dictionary<(string, double), Pen>();
        Pen PenOf(string layer, double w)
        {
            w = Math.Max(w, minW);
            if (pens.TryGetValue((layer, w), out var p)) return p;
            p = new Pen(new SolidColorBrush(ColorOf(layer)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            var lt = Lt(layer);
            if (lt.Length > 0)
            {
                double[] mm = lt switch { "CENTER" => new[] { 8, 1.5, 1.5, 1.5 }, "HIDDEN" => new[] { 2.0, 1.0 }, "DASHED" => new[] { 3, 1.5 }, _ => Array.Empty<double>() };
                if (mm.Length > 0) { p.DashStyle = new DashStyle(mm.Select(x => x / w), 0); p.StartLineCap = p.EndLineCap = PenLineCap.Flat; }
            }
            p.Freeze();
            pens[(layer, w)] = p;
            return p;
        }
        Brush Fill(string layer, double alpha = 1)
        {
            var c = layer == Layers.PlanMask ? System.Windows.Media.Colors.White : ColorOf(layer);
            var b = new SolidColorBrush(alpha < 1 ? Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B) : c);
            b.Freeze();
            return b;
        }

        // mbushjet së pari, pastaj vijat dhe teksti
        foreach (var h in items.OfType<Hatch>())
        {
            if (h.Boundary.Count < 3) continue;
            var geo = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var c = geo.Open())
            {
                Figure(c, h.Boundary, true);
                foreach (var hole in h.Holes) if (hole.Count >= 3) Figure(c, hole, true);
            }
            geo.Freeze();
            dc.DrawGeometry(Fill(h.Layer, h.Pattern == "SOLID" ? 1 : 0.35), null, geo);
        }
        foreach (var it in items)
        {
            switch (it)
            {
                case Vk.Core.Drawing.Line l:
                    dc.DrawLine(PenOf(l.Layer, Lw(l.Layer)), M(l.A), M(l.B));
                    break;
                case PLine pl when pl.Pts.Count >= 2:
                {
                    var geo = new StreamGeometry();
                    using (var c = geo.Open()) Figure(c, pl.Pts, pl.Closed, false);
                    geo.Freeze();
                    dc.DrawGeometry(null, PenOf(pl.Layer, pl.Width > 0 ? pl.Width : Lw(pl.Layer)), geo);
                    break;
                }
                case Vk.Core.Drawing.Circle ci:
                    if (ci.Fill) dc.DrawEllipse(Fill(ci.Layer), null, M(ci.C), ci.R, ci.R);
                    else dc.DrawEllipse(null, PenOf(ci.Layer, Lw(ci.Layer)), M(ci.C), ci.R, ci.R);
                    break;
                case Text t:
                    DrawText(dc, t.S, t.At, t.H, t.Ha, t.Va, t.Rot, t.Bold, ColorOf(t.Layer));
                    break;
                case Dim d:
                    DrawDim(dc, d, PenOf(Layers.Dim, 0.13), PenOf(Layers.Dim, 0.35));
                    break;
            }
        }
    }

    static void Figure(StreamGeometryContext c, IReadOnlyList<P2> pts, bool closed, bool filled = true)
    {
        c.BeginFigure(M(pts[0]), filled, closed);
        c.PolyLineTo(pts.Skip(1).Select(M).ToList(), true, true);
    }

    static readonly Typeface Arial = new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    static readonly Typeface ArialB = new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    static void DrawText(DrawingContext dc, string s, P2 at0, double h, HA ha, VA va, double rot, bool bold, Color col)
    {
        if (string.IsNullOrEmpty(s) || h <= 0) return;
        var br = new SolidColorBrush(col);
        br.Freeze();
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold ? ArialB : Arial, h / 0.716, br, 1.0);
        var at = M(at0);
        double dx = ha switch { HA.Left => 0, HA.Center => -ft.Width / 2, _ => -ft.Width };
        // lartësia e shkronjës së madhe = h: bazamenti i rreshtit te kuota (Bottom), mesi i shkronjës (Middle), maja (Top)
        double dy = va switch { VA.Bottom => -ft.Baseline, VA.Middle => -ft.Baseline + h / 2, _ => -ft.Baseline + h };
        bool rotated = Math.Abs(rot) > 1e-9;
        if (rotated) dc.PushTransform(new RotateTransform(-rot * 180 / Math.PI, at.X, at.Y));
        dc.DrawText(ft, new Point(at.X + dx, at.Y + dy));
        if (rotated) dc.Pop();
    }

    /// <summary>Kuota si në pamjen paraprake SVG: vijat ndihmëse, vija e kuotës, shenjat 45° dhe vlera mbi vijë.</summary>
    static void DrawDim(DrawingContext dc, Dim d, Pen thin, Pen tickPen)
    {
        var u = (d.B - d.A);
        if (u.Len < 1e-6) return;
        u = u.Unit;
        var n = d.N;
        double ext = d.Off >= 0 ? 1.5 : -1.5;
        dc.DrawLine(thin, M(d.A + n * Math.Sign(d.Off) * 0.8), M(d.DA + n * ext));
        dc.DrawLine(thin, M(d.B + n * Math.Sign(d.Off) * 0.8), M(d.DB + n * ext));
        dc.DrawLine(thin, M(d.DA - u * 1.2), M(d.DB + u * 1.2));
        var tick = (u + n).Unit * 1.0;
        dc.DrawLine(tickPen, M(d.DA - tick), M(d.DA + tick));
        dc.DrawLine(tickPen, M(d.DB - tick), M(d.DB + tick));
        var m = (d.DA + d.DB) / 2;
        if (d.Shift != 0)
        {
            m += u * d.Shift;
            var end = d.Shift > 0 ? d.DB : d.DA;
            dc.DrawLine(thin, M(end), M(m + u * Math.Sign(d.Shift) * TextMetrics.Width(d.Value, 1.8) / 2));
        }
        double ang = Math.Atan2(u.Y, u.X);
        if (ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
        var up = new P2(-Math.Sin(ang), Math.Cos(ang));
        DrawText(dc, d.Value, m + up * 0.6, 1.8, HA.Center, VA.Bottom, ang, false, ColorOf(Layers.Dim));
    }
}

/// <summary>
/// Fleta në mes të dritares: rrota e miut zmadhon, butoni i mesit / i djathtë (ose e majta në bosh) e lëviz fletën,
/// klikimi dyfish e përshtat. E majta mbi një bllok (pamja, prerja, tabela, detaji …) e zgjedh dhe e tërheq; shigjetat e
/// lëvizin 1 mm (Shift: 5 mm). Zhvendosja njoftohet me <see cref="BlockMoved"/>.
/// </summary>
public sealed class SheetView : FrameworkElement
{
    Sheet? _sheet;
    double _w = 420, _h = 594;
    IReadOnlyList<Prim> _fixed = Array.Empty<Prim>();
    readonly Dictionary<string, List<Prim>> _blockItems = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Box> _boxes = new(StringComparer.OrdinalIgnoreCase);
    DrawingGroup? _gFixed;
    readonly Dictionary<string, DrawingGroup> _gBlocks = new(StringComparer.OrdinalIgnoreCase);
    double _builtFor = -1;

    double _zoom = 1;          // px për mm
    Point _pan;                // pika (0,0) e fletës në ekran
    bool _fitted;
    string? _selected, _hover;
    // tërheqja
    enum DragMode { None, Pan, Block }
    DragMode _mode;
    Point _down, _panAtDown;
    Vector _drag;              // zhvendosja e bllokut gjatë tërheqjes (mm letre, Y lart)
    readonly DispatcherTimer _rebuild = new() { Interval = TimeSpan.FromMilliseconds(220) };

    /// <summary>Blloku u zhvendos me dorë (mm letre, Y lart).</summary>
    public event Action<string, double, double>? BlockMoved;
    /// <summary>Klikim (pa tërheqje) mbi një bllok: emri dhe shenja e elementit të tij (p.sh. "kolonë:C12@20").</summary>
    public event Action<string, string?>? BlockClicked;
    /// <summary>Blloku nën mi ose i zgjedhur (për shiritin poshtë).</summary>
    public event Action<string?>? HoverChanged;
    public bool AllowMove { get; set; } = true;
    public string? Selected => _selected;

    public SheetView()
    {
        Focusable = true;
        ClipToBounds = true;
        _rebuild.Tick += (_, _) => { _rebuild.Stop(); Rebuild(); InvalidateVisual(); };
        SizeChanged += (_, _) => { if (!_fitted && _sheet is not null) Fit(); };
    }

    /// <summary>Shfaq fletën; <paramref name="keepView"/> mban zmadhimin kur formati nuk ndryshon.</summary>
    public void Show(Sheet? s, ProjectInfo info, bool keepView)
    {
        bool sameFormat = _sheet is not null && s is not null && _sheet.Format.Name == s.Format.Name;
        _sheet = s;
        _blockItems.Clear(); _boxes.Clear(); _gBlocks.Clear(); _gFixed = null; _builtFor = -1;
        _drag = new Vector();
        if (s is null) { _fixed = Array.Empty<Prim>(); InvalidateVisual(); return; }
        _w = s.Format.W; _h = s.Format.H;
        var full = s.Build(info);
        var fixedItems = new List<Prim>();
        foreach (var p in full.Items)
        {
            if (p.Blk is null) { fixedItems.Add(p); continue; }
            if (!_blockItems.TryGetValue(p.Blk, out var l)) _blockItems[p.Blk] = l = new List<Prim>();
            l.Add(p);
        }
        _fixed = fixedItems;
        foreach (var kv in _blockItems)
        {
            var b = Box.Empty;
            foreach (var p in kv.Value) p.Extend(ref b);
            _boxes[kv.Key] = b;
        }
        if (_selected is not null && !_blockItems.ContainsKey(_selected)) _selected = null;
        if (!(keepView && sameFormat) || !_fitted) Fit();
        Rebuild();
        InvalidateVisual();
    }

    public void Fit()
    {
        if (ActualWidth < 10 || ActualHeight < 10) { _fitted = false; return; }
        _zoom = Math.Max(0.05, Math.Min((ActualWidth - 24) / _w, (ActualHeight - 24) / _h));
        _pan = new Point(ActualWidth / 2 - _w * _zoom / 2, ActualHeight / 2 + _h * _zoom / 2);
        _fitted = true;
        Rebuild();
        InvalidateVisual();
    }

    void Rebuild()
    {
        if (_sheet is null) return;
        double minW = 0.9 / _zoom;   // ≈ 1 piksel
        if (Math.Abs(minW - _builtFor) < 1e-9 && _gFixed is not null) return;
        _builtFor = minW;
        _gFixed = SheetPainter.Build(_fixed, minW);
        _gBlocks.Clear();
        foreach (var kv in _blockItems) _gBlocks[kv.Key] = SheetPainter.Build(kv.Value, minW);
    }

    P2 ToSheet(Point p) => new((p.X - _pan.X) / _zoom, -(p.Y - _pan.Y) / _zoom);

    string? HitBlock(Point p)
    {
        if (!AllowMove) return null;
        var q = ToSheet(p);
        string? best = null; double area = double.MaxValue;
        foreach (var kv in _boxes)
        {
            var b = kv.Value;
            if (kv.Key == _selected && _mode == DragMode.Block) b = new Box(b.MinX + _drag.X, b.MinY + _drag.Y, b.MaxX + _drag.X, b.MaxY + _drag.Y);
            if (!b.Inflate(1.0).Contains(q)) continue;
            double a = b.W * b.H;
            if (a < area) { area = a; best = kv.Key; }
        }
        return best;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(214, 216, 220)), null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_sheet is null || _gFixed is null)
        {
            var ft = new FormattedText("Zgjidh një element majtas.", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 14, Brushes.DimGray, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(ft, new Point(20, 20));
            return;
        }
        dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X, _pan.Y));
        // hija dhe letra
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), null, new Rect(2.5, -_h + 2.5, _w, _h));
        dc.DrawRectangle(Brushes.White, null, new Rect(0, -_h, _w, _h));
        dc.DrawDrawing(_gFixed);
        foreach (var kv in _gBlocks)
        {
            bool moving = kv.Key == _selected && _mode == DragMode.Block;
            if (moving) dc.PushTransform(new TranslateTransform(_drag.X, -_drag.Y));
            dc.DrawDrawing(kv.Value);
            if (moving) dc.Pop();
        }
        // zgjedhja dhe bllokut nën mi
        void Frame(string key, Color c, double w, bool dash)
        {
            if (!_boxes.TryGetValue(key, out var b)) return;
            var off = key == _selected && _mode == DragMode.Block ? _drag : new Vector();
            var pen = new Pen(new SolidColorBrush(c), w / _zoom);
            if (dash) pen.DashStyle = DashStyles.Dash;
            var r = new Rect(b.MinX + off.X - 1, -(b.MaxY + off.Y) - 1, b.W + 2, b.H + 2);
            dc.DrawRectangle(null, pen, r);
        }
        if (_hover is not null && _hover != _selected) Frame(_hover, Color.FromArgb(140, 30, 110, 200), 1, true);
        if (_selected is not null) Frame(_selected, Color.FromRgb(20, 100, 200), 2, false);
        dc.Pop();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var p = e.GetPosition(this);
        double f = Math.Pow(1.15, e.Delta / 120.0);
        double nz = Math.Clamp(_zoom * f, 0.05, 80);
        f = nz / _zoom;
        _pan = new Point(p.X - (p.X - _pan.X) * f, p.Y - (p.Y - _pan.Y) * f);
        _zoom = nz;
        _rebuild.Stop(); _rebuild.Start();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2) { Fit(); e.Handled = true; return; }
        _down = p; _panAtDown = _pan; _drag = new Vector();
        string? hit = e.ChangedButton == MouseButton.Left ? HitBlock(p) : null;
        if (hit is not null)
        {
            _selected = hit; _mode = DragMode.Block;
            HoverChanged?.Invoke(hit);
        }
        else
        {
            if (e.ChangedButton == MouseButton.Left) { _selected = null; HoverChanged?.Invoke(null); }
            _mode = DragMode.Pan;
        }
        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_mode == DragMode.Pan)
        {
            _pan = _panAtDown + (p - _down);
            InvalidateVisual();
            return;
        }
        if (_mode == DragMode.Block)
        {
            var d = (p - _down) / _zoom;
            // hap 0.5 mm, që blloqet të rreshtohen lehtë
            _drag = new Vector(Math.Round(d.X * 2) / 2, Math.Round(-d.Y * 2) / 2);
            InvalidateVisual();
            return;
        }
        var h = HitBlock(p);
        if (h != _hover)
        {
            _hover = h;
            Cursor = h is null ? Cursors.Arrow : Cursors.SizeAll;
            HoverChanged?.Invoke(h ?? _selected);
            InvalidateVisual();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (_mode == DragMode.Block && _selected is not null && _drag.Length >= 0.5)
        {
            var key = _selected; var d = _drag;
            _mode = DragMode.None;
            // vizatimi mbetet te vendi i ri derisa dritarja ta rindërtojë fletën me zhvendosjen e ruajtur
            Shift(key, d);
            BlockMoved?.Invoke(key, d.X, d.Y);
        }
        else if (_mode == DragMode.Block && _selected is not null && _blockItems.TryGetValue(_selected, out var its))
        {
            // shenja e elementit: ajo që përsëritet më shumë në bllok (prerja e një kati, pamja e kolonës / murit)
            var rf = its.Where(p => p.Ref is not null).GroupBy(p => p.Ref!).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            BlockClicked?.Invoke(_selected, rf);
        }
        _mode = DragMode.None;
        _drag = new Vector();
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_selected is null || !AllowMove) return;
        double s = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 5 : 1;
        Vector? d = e.Key switch
        {
            Key.Left => new Vector(-s, 0), Key.Right => new Vector(s, 0), Key.Up => new Vector(0, s), Key.Down => new Vector(0, -s),
            _ => null,
        };
        if (d is not { } v) return;
        Shift(_selected, v);
        BlockMoved?.Invoke(_selected, v.X, v.Y);
        InvalidateVisual();
        e.Handled = true;
    }

    /// <summary>Zhvendos bllokun në vizatimin e tanishëm (pa pritur rindërtimin e fletës).</summary>
    void Shift(string key, Vector d)
    {
        if (!_blockItems.TryGetValue(key, out var items)) return;
        var off = new P2(d.X, d.Y);
        for (int i = 0; i < items.Count; i++) items[i] = items[i].Move(off);
        if (_boxes.TryGetValue(key, out var b)) _boxes[key] = new Box(b.MinX + d.X, b.MinY + d.Y, b.MaxX + d.X, b.MaxY + d.Y);
        _gBlocks[key] = SheetPainter.Build(items, _builtFor > 0 ? _builtFor : 0.9 / _zoom);
    }
}
