using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Drawing;

namespace Vk.Ui;

/// <summary>
/// Vizatimi i një flete të Vk.Core në WPF, në mm letre (Y lart → poshtë në ekran). Furçat dhe lapsat ruhen një herë,
/// grupet ngrihen (Freeze) që të vizatohen shpejt.
/// </summary>
static class SheetPainter
{
    static readonly object Lock = new();
    static readonly Dictionary<string, Color> Colors0 = new();
    static readonly Dictionary<(Color, double), Brush> Brushes0 = new();

    public static Color ColorOf(string layer)
    {
        lock (Lock)
        {
            if (Colors0.TryGetValue(layer, out var c)) return c;
            var def = Layers.All.FirstOrDefault(x => x.Name == layer);
            c = def is null ? Colors.Black : Color.FromRgb(def.R, def.G, def.B);
            if (layer == Layers.ConcreteFill) c = Color.FromRgb(232, 229, 224);
            // shtresat e bardha të AutoCAD-it lexohen në letër të bardhë si të zeza
            else if (c.R > 235 && c.G > 235 && c.B > 235) c = Colors.Black;
            Colors0[layer] = c;
            return c;
        }
    }

    public static Brush BrushOf(Color c, double alpha = 1)
    {
        lock (Lock)
        {
            if (Brushes0.TryGetValue((c, alpha), out var b)) return b;
            b = new SolidColorBrush(alpha < 1 ? Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B) : c);
            b.Freeze();
            Brushes0[(c, alpha)] = b;
            return b;
        }
    }

    static readonly Dictionary<string, (double Lw, string Lt)> Defs = Layers.All.GroupBy(x => x.Name).ToDictionary(g => g.Key, g => (g.First().Lw, g.First().Ltype ?? ""));
    static double Lw(string layer) => Defs.TryGetValue(layer, out var d) ? d.Lw : 0.18;
    static string Lt(string layer) => Defs.TryGetValue(layer, out var d) ? d.Lt : "";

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
            p = new Pen(BrushOf(ColorOf(layer)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            double[] mm = Lt(layer) switch { "CENTER" => new[] { 8, 1.5, 1.5, 1.5 }, "HIDDEN" => new[] { 2.0, 1.0 }, "DASHED" => new[] { 3, 1.5 }, _ => Array.Empty<double>() };
            if (mm.Length > 0) { p.DashStyle = new DashStyle(mm.Select(x => x / w), 0); p.StartLineCap = p.EndLineCap = PenLineCap.Flat; }
            p.Freeze();
            pens[(layer, w)] = p;
            return p;
        }
        Brush Fill(string layer, double alpha = 1) => BrushOf(layer == Layers.PlanMask ? Colors.White : ColorOf(layer), alpha);

        // mbushjet së pari, pastaj vijat dhe teksti
        foreach (var it in items)
        {
            if (it is not Hatch h || h.Boundary.Count < 3) continue;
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
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold ? ArialB : Arial, h / 0.716, BrushOf(col), 1.0);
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
            dc.DrawLine(thin, M(end), M(m + u * Math.Sign(d.Shift) * TextMetrics.Width(d.Value, d.TextH) / 2));
        }
        double ang = Math.Atan2(u.Y, u.X);
        if (ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
        var up = new P2(-Math.Sin(ang), Math.Cos(ang));
        DrawText(dc, d.Value, m + up * 0.6, d.TextH, HA.Center, VA.Bottom, ang, false, ColorOf(Layers.Dim));
    }
}

/// <summary>
/// Fleta e ndarë në blloqe (pamja, prerja1, tabela …) dhe pjesa fikse (korniza, titulli). Grupet WPF ndërtohen sipas
/// trashësisë minimale të vijës (një për çdo hap zmadhimi ×2) dhe ruhen.
/// </summary>
public sealed class SheetScene
{
    public Sheet Sheet { get; }
    public double W { get; }
    public double H { get; }
    readonly List<Prim> _fixed = new();
    readonly Dictionary<string, List<Prim>> _blocks = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Box> Boxes { get; } = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<double, DrawingGroup> _gFixed = new();
    readonly Dictionary<(string, double), DrawingGroup> _gBlocks = new();

    public SheetScene(Sheet s, ProjectInfo info)
    {
        Sheet = s; W = s.Format.W; H = s.Format.H;
        foreach (var p in s.Build(info).Items)
        {
            if (p.Blk is null) { _fixed.Add(p); continue; }
            if (!_blocks.TryGetValue(p.Blk, out var l)) _blocks[p.Blk] = l = new List<Prim>();
            l.Add(p);
        }
        foreach (var kv in _blocks) Boxes[kv.Key] = BoxOf(kv.Value);
    }

    static Box BoxOf(List<Prim> l)
    {
        var b = Box.Empty;
        foreach (var p in l) p.Extend(ref b);
        return b;
    }

    public IEnumerable<string> BlockKeys => _blocks.Keys;
    public IReadOnlyList<Prim> Block(string key) => _blocks.TryGetValue(key, out var l) ? l : Array.Empty<Prim>();

    public DrawingGroup Fixed(double minW)
    {
        lock (_gFixed)
        {
            if (!_gFixed.TryGetValue(minW, out var g)) _gFixed[minW] = g = SheetPainter.Build(_fixed, minW);
            return g;
        }
    }

    public DrawingGroup BlockGroup(string key, double minW)
    {
        lock (_gBlocks)
        {
            if (!_gBlocks.TryGetValue((key, minW), out var g)) _gBlocks[(key, minW)] = g = SheetPainter.Build(Block(key), minW);
            return g;
        }
    }

    /// <summary>Ndërton grupet për një trashësi (p.sh. jashtë fillit të ekranit, që hapja e fletës të mos presë).</summary>
    public void Warm(double minW)
    {
        Fixed(minW);
        foreach (var k in _blocks.Keys.ToList()) BlockGroup(k, minW);
    }

    /// <summary>Zhvendos bllokun në vizatimin e tanishëm (pa rindërtuar fletën).</summary>
    public void Shift(string key, Vector d)
    {
        if (!_blocks.TryGetValue(key, out var items)) return;
        var off = new P2(d.X, d.Y);
        for (int i = 0; i < items.Count; i++) items[i] = items[i].Move(off);
        Boxes[key] = BoxOf(items);
        lock (_gBlocks) foreach (var k in _gBlocks.Keys.Where(k => k.Item1 == key).ToList()) _gBlocks.Remove(k);
    }

    /// <summary>Heq bllokun nga vizatimi i tanishëm (Delete), pa rindërtuar fletën.</summary>
    public void Remove(string key)
    {
        _blocks.Remove(key);
        Boxes.Remove(key);
        lock (_gBlocks) foreach (var k in _gBlocks.Keys.Where(k => k.Item1.Equals(key, StringComparison.OrdinalIgnoreCase)).ToList()) _gBlocks.Remove(k);
    }

    /// <summary>Trashësia minimale e vijës për zmadhimin (px/mm): rreth 1 piksel (0.84–1.19), në hapa ×√2 që grupet të ripërdoren.</summary>
    public static double MinW(double zoom) => Math.Clamp(Math.Pow(2, Math.Round(2 * Math.Log2(1.0 / Math.Max(zoom, 1e-3))) / 2), 1.0 / 64, 8);
}

/// <summary>
/// Fleta në mes të dritares. Rrota e miut zmadhon, butoni i mesit / i djathtë (ose e majta në bosh) e lëviz fletën,
/// klikimi dyfish e përshtat. E majta mbi një bllok e zgjedh dhe e tërheq; shigjetat e lëvizin 1 mm (Shift: 5 mm); Delete e fshin nga fleta.
/// <para>
/// Shpejtësia: fleta vizatohet një herë në një figurë (bitmap) të madhësisë së ekranit; gjatë lëvizjes dhe zmadhimit
/// zhvendoset vetëm figura, dhe rivizatohet e mprehtë kur miu ndalon. Blloku i zgjedhur vizatohet më vete, sipër.
/// </para>
/// </summary>
public sealed class SheetView : FrameworkElement
{
    SheetScene? _scene;
    double _zoom = 1;          // px për mm
    Point _pan;                // pika (0,0) e fletës në ekran
    bool _fitted;
    string? _selected, _hover;
    enum DragMode { None, Pan, Block }
    DragMode _mode;
    Point _down, _panAtDown;
    Vector _drag;              // zhvendosja e bllokut gjatë tërheqjes (mm letre, Y lart)
    bool _moved;

    // figura e fletës
    BitmapSource? _bmp;
    double _bmpZoom;
    Point _bmpPan;             // ku ishte (0,0) e fletës brenda figurës (në DIP)
    string? _bmpWithout;       // blloku që nuk është në figurë (vizatohet më vete)
    const double Margin0 = 0.15;
    readonly DispatcherTimer _render = new() { Interval = TimeSpan.FromMilliseconds(140) };

    /// <summary>Blloku u zhvendos me dorë (mm letre, Y lart); skena është zhvendosur tashmë.</summary>
    public event Action<string, double, double>? BlockMoved;
    /// <summary>Blloku i zgjedhur u fshi me Delete; skena e ka hequr tashmë.</summary>
    public event Action<string>? BlockDeleted;
    /// <summary>Klikim (pa tërheqje) mbi një bllok: emri dhe shenja e elementit të tij (p.sh. "kolonë:C12@20").</summary>
    public event Action<string, string?>? BlockClicked;
    /// <summary>Blloku nën mi ose i zgjedhur (për shiritin poshtë).</summary>
    public event Action<string?>? HoverChanged;
    public bool AllowMove { get; set; } = true;
    public string? Selected => _selected;
    public SheetScene? Scene => _scene;
    /// <summary>Zmadhimi aktual (px për mm).</summary>
    public double Zoom => _zoom;
    public string Placeholder { get; set; } = "Zgjidh një element majtas.";

    public SheetView()
    {
        Focusable = true;
        ClipToBounds = true;
        _render.Tick += (_, _) => { _render.Stop(); RenderNow(); };
        SizeChanged += (_, _) => { if (_scene is null) return; if (!_fitted) Fit(); else RequestRender(); };
    }

    /// <summary>Shfaq fletën; <paramref name="keepView"/> mban zmadhimin kur formati nuk ndryshon.</summary>
    public void Show(SheetScene? scene, bool keepView)
    {
        bool same = _scene is not null && scene is not null && Math.Abs(_scene.W - scene.W) < 0.1 && Math.Abs(_scene.H - scene.H) < 0.1;
        _scene = scene;
        _drag = new Vector();
        _bmp = null;
        _hover = null;
        if (scene is null) { InvalidateVisual(); return; }
        if (_selected is not null && !scene.Boxes.ContainsKey(_selected)) _selected = null;
        if (!(keepView && same) || !_fitted) Fit();
        else RenderNow();
    }

    public void Fit()
    {
        if (_scene is null) return;
        if (ActualWidth < 10 || ActualHeight < 10) { _fitted = false; return; }
        _zoom = Math.Max(0.05, Math.Min((ActualWidth - 24) / _scene.W, (ActualHeight - 24) / _scene.H));
        _pan = new Point(ActualWidth / 2 - _scene.W * _zoom / 2, ActualHeight / 2 + _scene.H * _zoom / 2);
        _fitted = true;
        RenderNow();
    }

    /// <summary>Zmadhon rreth mesit të pamjes (butonat − / +).</summary>
    public void ZoomBy(double f) => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), f);

    /// <summary>Përshtat një pjesë të fletës (p.sh. vetëm pamjen ose prerjet).</summary>
    public void FitBox(Box b)
    {
        if (_scene is null || b.W <= 0 || b.H <= 0 || ActualWidth < 10) { Fit(); return; }
        _zoom = Math.Max(0.05, Math.Min((ActualWidth - 30) / b.W, (ActualHeight - 30) / b.H));
        var c = new P2((b.MinX + b.MaxX) / 2, (b.MinY + b.MaxY) / 2);
        _pan = new Point(ActualWidth / 2 - c.X * _zoom, ActualHeight / 2 + c.Y * _zoom);
        _fitted = true;
        RenderNow();
    }

    void ZoomAt(Point p, double f)
    {
        double nz = Math.Clamp(_zoom * f, 0.05, 80);
        f = nz / _zoom;
        _pan = new Point(p.X - (p.X - _pan.X) * f, p.Y - (p.Y - _pan.Y) * f);
        _zoom = nz;
        RequestRender();
        InvalidateVisual();
    }

    void RequestRender() { _render.Stop(); _render.Start(); }

    /// <summary>Vizaton fletën (pa bllokun e zgjedhur) në figurën e ekranit, me pak tepricë rreth e rrotull.</summary>
    void RenderNow()
    {
        _render.Stop();
        if (_scene is null || ActualWidth < 10 || ActualHeight < 10) { InvalidateVisual(); return; }
        double mx = ActualWidth * Margin0, my = ActualHeight * Margin0;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int pw = (int)Math.Ceiling((ActualWidth + 2 * mx) * dpi), ph = (int)Math.Ceiling((ActualHeight + 2 * my) * dpi);
        double minW = SheetScene.MinW(_zoom);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X + mx, _pan.Y + my));
            dc.DrawRectangle(Brushes.White, null, new Rect(0, -_scene.H, _scene.W, _scene.H));
            dc.DrawDrawing(_scene.Fixed(minW));
            foreach (var k in _scene.BlockKeys)
                if (!k.Equals(_selected, StringComparison.OrdinalIgnoreCase)) dc.DrawDrawing(_scene.BlockGroup(k, minW));
            dc.Pop();
        }
        var rtb = new RenderTargetBitmap(Math.Max(1, pw), Math.Max(1, ph), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        _bmp = rtb;
        _bmpZoom = _zoom;
        _bmpPan = new Point(_pan.X + mx, _pan.Y + my);
        _bmpWithout = _selected;
        InvalidateVisual();
    }

    P2 ToSheet(Point p) => new((p.X - _pan.X) / _zoom, -(p.Y - _pan.Y) / _zoom);

    string? HitBlock(Point p)
    {
        if (!AllowMove || _scene is null) return null;
        var q = ToSheet(p);
        string? best = null; double area = double.MaxValue;
        foreach (var kv in _scene.Boxes)
        {
            if (!kv.Value.Inflate(1.0).Contains(q)) continue;
            double a = kv.Value.W * kv.Value.H;
            if (a < area) { area = a; best = kv.Key; }
        }
        return best;
    }

    static readonly Brush Back = Frozen(new SolidColorBrush(Color.FromRgb(214, 216, 220)));
    static readonly Brush Shadow = Frozen(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)));
    static Brush Frozen(Brush b) { b.Freeze(); return b; }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Back, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_scene is null)
        {
            var ft = new FormattedText(Placeholder, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 14, Brushes.DimGray, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(ft, new Point(20, 20));
            return;
        }
        var s = _scene;
        // letra (që kur fleta lëviz, pjesa e re të jetë e bardhë derisa të rivizatohet)
        var paper = new Rect(_pan.X, _pan.Y - s.H * _zoom, s.W * _zoom, s.H * _zoom);
        dc.DrawRectangle(Shadow, null, new Rect(paper.X + 3, paper.Y + 3, paper.Width, paper.Height));
        dc.DrawRectangle(Brushes.White, null, paper);
        if (_bmp is not null)
        {
            // pika e figurës xb (DIP) shkon në ekran te pan + k·(xb − panB)
            double k = _zoom / _bmpZoom;
            dc.DrawImage(_bmp, new Rect(_pan.X - k * _bmpPan.X, _pan.Y - k * _bmpPan.Y, _bmp.Width * k, _bmp.Height * k));
        }
        dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X, _pan.Y));
        double minW = SheetScene.MinW(_zoom);
        // blloku i zgjedhur (që nuk është në figurë) vizatohet më vete, me zhvendosjen e tërheqjes
        if (_bmpWithout is { } wk && s.Boxes.ContainsKey(wk))
        {
            bool moving = wk == _selected && _mode == DragMode.Block;
            if (moving) dc.PushTransform(new TranslateTransform(_drag.X, -_drag.Y));
            dc.DrawDrawing(s.BlockGroup(wk, minW));
            if (moving) dc.Pop();
        }
        void Frame(string key, Color c, double w, bool dash)
        {
            if (!s.Boxes.TryGetValue(key, out var b)) return;
            var off = key == _selected && _mode == DragMode.Block ? _drag : new Vector();
            var pen = new Pen(new SolidColorBrush(c), w / _zoom);
            if (dash) pen.DashStyle = DashStyles.Dash;
            dc.DrawRectangle(null, pen, new Rect(b.MinX + off.X - 1, -(b.MaxY + off.Y) - 1, b.W + 2, b.H + 2));
        }
        if (_hover is not null && _hover != _selected) Frame(_hover, Color.FromArgb(140, 30, 110, 200), 1, true);
        if (_selected is not null) Frame(_selected, Color.FromRgb(20, 100, 200), 2, false);
        dc.Pop();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ZoomAt(e.GetPosition(this), Math.Pow(1.15, e.Delta / 120.0));
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2) { Fit(); e.Handled = true; return; }
        _down = p; _panAtDown = _pan; _drag = new Vector(); _moved = false;
        string? hit = e.ChangedButton == MouseButton.Left ? HitBlock(p) : null;
        if (hit is not null)
        {
            _mode = DragMode.Block;
            if (_selected != hit) { _selected = hit; RenderNow(); }   // figura pa bllokun, që tërheqja të jetë e lehtë
            HoverChanged?.Invoke(hit);
        }
        else
        {
            if (e.ChangedButton == MouseButton.Left && _selected is not null) { _selected = null; HoverChanged?.Invoke(null); RequestRender(); }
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
            RequestRender();
            InvalidateVisual();
            return;
        }
        if (_mode == DragMode.Block)
        {
            if ((p - _down).Length > 3) _moved = true;
            if (!_moved) return;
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
        var mode = _mode;
        _mode = DragMode.None;
        if (mode == DragMode.Block && _selected is not null && _scene is not null)
        {
            if (_moved && _drag.Length >= 0.5)
            {
                var key = _selected; var d = _drag;
                _scene.Shift(key, d);
                _drag = new Vector();
                BlockMoved?.Invoke(key, d.X, d.Y);
            }
            else if (!_moved)
            {
                // shenja e elementit: ajo që përsëritet më shumë në bllok (prerja e një kati, pamja e kolonës / murit)
                var rf = _scene.Block(_selected).Where(x => x.Ref is not null).GroupBy(x => x.Ref!).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                BlockClicked?.Invoke(_selected, rf);
            }
        }
        _drag = new Vector();
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_selected is null || !AllowMove || _scene is null) return;
        if (e.Key is Key.Delete or Key.Back)
        {
            var key = _selected;
            _scene.Remove(key);
            _selected = null; _hover = null;
            HoverChanged?.Invoke(null);
            BlockDeleted?.Invoke(key);
            RenderNow();
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape) { _selected = null; HoverChanged?.Invoke(null); RequestRender(); InvalidateVisual(); e.Handled = true; return; }
        double s = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 5 : 1;
        Vector? d = e.Key switch
        {
            Key.Left => new Vector(-s, 0), Key.Right => new Vector(s, 0), Key.Up => new Vector(0, s), Key.Down => new Vector(0, -s),
            _ => null,
        };
        if (d is not { } v) return;
        _scene.Shift(_selected, v);
        BlockMoved?.Invoke(_selected, v.X, v.Y);
        InvalidateVisual();
        e.Handled = true;
    }
}
