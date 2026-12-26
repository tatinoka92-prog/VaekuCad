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

    static volatile bool _thin = !VkSettings.Load().LineWeights;
    /// <summary>
    /// Vijat e holla gjatë punës (si "Thin Lines" te Revit): çdo vijë 1 piksel në çdo zmadhim. Vlen vetëm për ekranin; PDF-ja, DWG-ja
    /// dhe printimi mbajnë trashësitë e vërteta të shtresave.
    /// </summary>
    public static bool Thin { get => _thin; set { if (_thin == value) return; _thin = value; ThinChanged?.Invoke(); } }
    public static event Action? ThinChanged;
    static readonly Dictionary<string, Color> Colors0 = new();
    static readonly Dictionary<(Color, double), Brush> Brushes0 = new();

    public static Color ColorOf(string layer)
    {
        lock (Lock)
        {
            if (Colors0.TryGetValue(layer, out var c)) return c;
            var def = Layers.All.FirstOrDefault(x => x.Name == layer); var screen = def is null ? Layers.Screen.FirstOrDefault(x => x.Name == layer) : null; def ??= screen;
            c = def is null ? Colors.Black : Color.FromRgb(def.R, def.G, def.B);
            if (screen is not null) { }   // ngjyrat e tavolinës së armimit, vetëm për ekranin
            else if (layer == Layers.ConcreteFill) c = Color.FromRgb(232, 229, 224);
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

    static readonly Dictionary<string, (double Lw, string Lt)> Defs = Layers.All.Concat(Layers.Screen).GroupBy(x => x.Name).ToDictionary(g => g.Key, g => (g.First().Lw, g.First().Ltype ?? ""));
    static double Lw(string layer) => Defs.TryGetValue(layer, out var d) ? d.Lw : 0.18;
    static string Lt(string layer) => Defs.TryGetValue(layer, out var d) ? d.Lt : "";

    static Point M(P2 p) => new(p.X, -p.Y);

    /// <summary>
    /// Grupi i ngrirë i vizatimit; <paramref name="minW"/> = trashësia minimale e vijës (mm, sipas zmadhimit); negative = vija të holla:
    /// të gjitha me këtë trashësi (<see cref="SheetScene.MinW"/>).
    /// </summary>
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
        bool thin = minW < 0; minW = Math.Abs(minW);
        Pen PenOf(string layer, double w)
        {
            w = thin ? minW : Math.Max(w, minW);
            if (pens.TryGetValue((layer, w), out var p)) return p;
            p = new Pen(BrushOf(ColorOf(layer)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            double[] mm = Lt(layer) switch { "CENTER" => new[] { 8, 1.5, 1.5, 1.5 }, "HIDDEN" => new[] { 2.0, 1.0 }, "DASHED" => new[] { 3, 1.5 }, _ => Array.Empty<double>() };
            if (mm.Length > 0) { p.DashStyle = new DashStyle(mm.Select(x => x / w), 0); p.StartLineCap = p.EndLineCap = PenLineCap.Flat; }
            p.Freeze();
            pens[(layer, w)] = p;
            return p;
        }
        Brush Fill(string layer, double alpha = 1) => BrushOf(layer == Layers.PlanMask ? Colors.White : ColorOf(layer), alpha);

        // mbushjet së pari, pastaj vijat dhe teksti; sfondet e bardha të etiketave me radhën e tyre, si te PDF-ja
        foreach (var it in items) if (it is Hatch h && h.Layer != Layers.PlanMask) Solid(h);
        void Solid(Hatch h)
        {
            if (h.Boundary.Count < 3) return;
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
                case Hatch { Layer: Layers.PlanMask } mask: Solid(mask); break;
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
        if (d.Leader is { } ld) dc.DrawLine(thin, M(ld.A), M(ld.B));
        double ang = Math.Atan2(u.Y, u.X);
        if (ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
        DrawText(dc, d.Value, d.TextBase, d.TextH, HA.Center, VA.Bottom, ang, false, ColorOf(Layers.Dim));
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

    /// <summary>
    /// Trashësia minimale e vijës për zmadhimin (px/mm): rreth 1 piksel (0.84–1.19), në hapa ×√2 që grupet të ripërdoren. Me vijat e
    /// holla kthehet negative: të gjitha vijat marrin këtë trashësi, dhe grupet e dy mënyrave ruhen veç e veç.
    /// </summary>
    public static double MinW(double zoom) => (SheetPainter.Thin ? -1 : 1) * Math.Clamp(Math.Pow(2, Math.Round(2 * Math.Log2(1.0 / Math.Max(zoom, 1e-3))) / 2), 1.0 / 64, 8);
}

/// <summary>
/// Fleta në mes të dritares. Rrota e miut zmadhon, butoni i mesit ose i djathtë e lëviz fletën, klikimi dyfish në bosh e përshtat.
/// <para>
/// E majta mbi një bllok e zgjedh; Ctrl (ose Shift) e shton ose e heq nga grupi; e majta në bosh hap dritaren e zgjedhjes si në AutoCAD
/// (majtas → djathtas: blloqet brenda; djathtas → majtas: edhe ato që prek). Grupi tërhiqet bashkë; shigjetat e lëvizin 1 mm
/// (Shift: 5 mm); Delete e fshin nga fleta; <see cref="Align"/> e rreshton; Ctrl+Z kthen mbrapsht.
/// </para>
/// <para>
/// Shpejtësia: fleta vizatohet një herë në një figurë (bitmap) të madhësisë së ekranit; gjatë lëvizjes dhe zmadhimit
/// zhvendoset vetëm figura, dhe rivizatohet e mprehtë kur miu ndalon. Blloqet e zgjedhura vizatohen më vete, sipër.
/// </para>
/// </summary>
public sealed class SheetView : FrameworkElement
{
    /// <summary>Një vend ku pamja mund të pritet: x e vijës dhe kufijtë e rreshtit (mm letre).</summary>
    public sealed record CutLine(string Block, string Mark, double S, double X, double X0, double X1, double Y0, double Y1);

    SheetScene? _scene;
    double _zoom = 1;          // px për mm
    Point _pan;                // pika (0,0) e fletës në ekran
    bool _fitted, _whole;     // _whole: duket gjithë fleta – mbetet e tillë edhe kur dritarja ndryshon madhësi
    readonly List<string> _sel = new();   // sipas radhës së zgjedhjes: i pari është baza e rreshtimit
    string? _hover;
    enum DragMode { None, Pan, Block, Window }
    DragMode _mode;
    Point _down, _panAtDown, _mouse;
    Vector _drag;              // zhvendosja e blloqeve gjatë tërheqjes (mm letre, Y lart)
    bool _moved, _add, _emptyClick;

    // figura e fletës
    BitmapSource? _bmp;
    double _bmpZoom;
    Point _bmpPan;             // ku ishte (0,0) e fletës brenda figurës (në DIP)
    HashSet<string> _bmpWithout = new();   // blloqet që nuk janë në figurë (vizatohen më vete)
    const double Margin0 = 0.15;
    readonly DispatcherTimer _render = new() { Interval = TimeSpan.FromMilliseconds(140) };

    /// <summary>Blloqet u zhvendosën (mm letre, Y lart) me tërheqje, me shigjeta ose me rreshtim; skena është zhvendosur tashmë.</summary>
    public event Action<IReadOnlyDictionary<string, P2>>? BlocksMoved;
    /// <summary>Blloqet e zgjedhura u fshinë me Delete; skena i ka hequr tashmë.</summary>
    public event Action<IReadOnlyList<string>>? BlocksDeleted;
    /// <summary>Klikim (pa tërheqje, pa Ctrl) mbi një bllok: emri dhe shenja e elementit të tij (p.sh. "kolonë:C12@20").</summary>
    public event Action<string, string?>? BlockClicked;
    /// <summary>Blloku nën mi (për shiritin poshtë).</summary>
    public event Action<string?>? HoverChanged;
    /// <summary>Zgjedhja ndryshoi.</summary>
    public event Action? SelectionChanged;
    /// <summary>Ctrl+Z mbi fletën.</summary>
    public event Action? UndoAsked;
    /// <summary>U klikua një vijë prerjeje (mënyra "Prit").</summary>
    public event Action<CutLine>? CutPicked;
    /// <summary>Mënyra "Prit" mbaroi pa prerje (Esc ose butoni i djathtë).</summary>
    public event Action? CutEnded;
    public bool AllowMove { get; set; } = true;
    /// <summary>Klik i dyfishtë mbi një bllok, me pikën e fletës (mm).</summary>
    public event Action<string, P2>? BlockOpened;
    /// <summary>U vizatua një kuti (mm letre) sa ishte ndezur <see cref="Boxing"/>.</summary>
    public event Action<Box>? BoxDrawn;
    /// <summary>Miu vizaton një kuti mbi fletë (p.sh. detajin e një prerjeje) në vend që të zgjedhë blloqe; Esc ose klik djathtas del.</summary>
    public bool Boxing { get => _boxing; set { if (_boxing == value) return; _boxing = value; _hover = null; Cursor = value ? Cursors.Cross : Cursors.Arrow; BoxingChanged?.Invoke(); InvalidateVisual(); } }
    bool _boxing;
    public event Action? BoxingChanged;

    /// <summary>
    /// Vijat ku mund të pritet pamja (mm letre). Kur ka, miu tregon vijën më të afërt të rreshtit dhe klikimi e pret; Esc del.
    /// </summary>
    public IReadOnlyList<CutLine>? CutLines { get => _cuts; set { _cuts = value; _cutAt = null; _hover = null; Cursor = value is null ? Cursors.Arrow : Cursors.Cross; InvalidateVisual(); } }
    IReadOnlyList<CutLine>? _cuts;
    CutLine? _cutAt;
    CutLine? CutNear(Point p)
    {
        if (_cuts is null || _cuts.Count == 0) return null;
        var q = ToSheet(p);
        var row = _cuts.Where(c => q.Y >= c.Y0 - 3 && q.Y <= c.Y1 + 3 && q.X >= c.X0 - 5 && q.X <= c.X1 + 5).ToList();
        return row.Count == 0 ? null : row.MinBy(c => Math.Abs(c.X - q.X));
    }
    /// <summary>Blloqet e zgjedhura, sipas radhës.</summary>
    public IReadOnlyList<string> Selected => _sel;
    public SheetScene? Scene => _scene;
    /// <summary>Blloqet e elementit që po sillet nga një fletë tjetër: kornizë blu me vija.</summary>
    public IReadOnlyCollection<string> Marks { get => _marks; set { _marks = value; InvalidateVisual(); } }
    IReadOnlyCollection<string> _marks = Array.Empty<string>();
    /// <summary>Një vizatim që po sillet me maus mbi fletë: figura (mm letre, cepi poshtë-majtas te zeroja), vendi i cepit lart-majtas, vijat e rreshtimit dhe teksti pranë tij.</summary>
    public sealed record GhostView(DrawingGroup Figure, double W, double H, P2 Top, IReadOnlyList<(P2 A, P2 B)> Lines, string Text, bool Ok);
    /// <summary>Hija mbi fletë; null = asnjë.</summary>
    public GhostView? Ghost { get => _ghost; set { if (_ghost is null && value is null) return; _ghost = value; InvalidateVisual(); } }
    GhostView? _ghost;
    /// <summary>
    /// Ngjitja gjatë lëvizjes së një blloku të vetëm: merr bllokun, kutinë e tij dhe zhvendosjen (mm), kthen zhvendosjen e ngjitur, vijat e rreshtimit
    /// dhe tekstin; null = lëvizje e lirë.
    /// </summary>
    public Func<string, Box, P2, (P2 D, IReadOnlyList<(P2 A, P2 B)> Lines, string Text)?>? Snap { get; set; }
    IReadOnlyList<(P2 A, P2 B)> _guides = Array.Empty<(P2, P2)>(); string _guideText = "";
    /// <summary>Pika e ekranit (px të dritares) në mm të fletës; null kur nuk është mbi fletë.</summary>
    public P2? OnSheet(Point screen) { if (_scene is null || !IsVisible) return null; var q = PointFromScreen(screen); if (q.X < 0 || q.Y < 0 || q.X > ActualWidth || q.Y > ActualHeight) return null; return ToSheet(q); }
    /// <summary>Zmadhimi aktual (px për mm).</summary>
    public double Zoom => _zoom;
    /// <summary>Pika (0,0) e fletës në ekran (px).</summary>
    public Point Pan => _pan;
    public string Placeholder { get; set; } = "Zgjidh një element majtas.";

    public SheetView()
    {
        Focusable = true;
        ClipToBounds = true;
        _render.Tick += (_, _) => { _render.Stop(); RenderNow(); };
        SizeChanged += (_, _) => { if (_scene is null) return; if (!_fitted || _whole) Fit(); else RequestRender(); };
        FocusVisualStyle = null;
        Loaded += (_, _) => { SheetPainter.ThinChanged -= Repaint; SheetPainter.ThinChanged += Repaint; if (_fitted) RequestRender(); };
        Unloaded += (_, _) => SheetPainter.ThinChanged -= Repaint;
        System.Windows.Automation.AutomationProperties.SetAutomationId(this, "fleta");
    }

    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);

    void Repaint() => RenderNow();

    bool IsSel(string k) => _sel.Contains(k, StringComparer.OrdinalIgnoreCase);

    /// <summary>Shfaq fletën; <paramref name="keepView"/> mban zmadhimin dhe vendin kur formati nuk ndryshon.</summary>
    public void Show(SheetScene? scene, bool keepView)
    {
        bool same = _scene is not null && scene is not null && Math.Abs(_scene.W - scene.W) < 0.1 && Math.Abs(_scene.H - scene.H) < 0.1;
        _scene = scene;
        if (_cuts is not null) { CutLines = null; CutEnded?.Invoke(); }
        _drag = new Vector(); _guides = Array.Empty<(P2, P2)>();
        _bmp = null;
        _hover = null;
        if (scene is null) { _sel.Clear(); SelectionChanged?.Invoke(); InvalidateVisual(); return; }
        if (_sel.RemoveAll(k => !scene.Boxes.ContainsKey(k)) > 0) SelectionChanged?.Invoke();
        if (!(keepView && same) || !_fitted) Fit();
        else RenderNow();
    }

    public void Fit()
    {
        if (_scene is null) return;
        if (ActualWidth < 10 || ActualHeight < 10) { _fitted = false; return; }
        _zoom = Math.Max(0.05, Math.Min((ActualWidth - 24) / _scene.W, (ActualHeight - 24) / _scene.H));
        _pan = new Point(ActualWidth / 2 - _scene.W * _zoom / 2, ActualHeight / 2 + _scene.H * _zoom / 2);
        _fitted = _whole = true;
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
        _fitted = true; _whole = false;
        RenderNow();
    }

    void ZoomAt(Point p, double f)
    {
        double nz = Math.Clamp(_zoom * f, 0.05, 80);
        f = nz / _zoom;
        _pan = new Point(p.X - (p.X - _pan.X) * f, p.Y - (p.Y - _pan.Y) * f);
        _zoom = nz; _whole = false;
        RequestRender();
        InvalidateVisual();
    }

    void RequestRender() { _render.Stop(); _render.Start(); }

    /// <summary>Vizaton fletën (pa blloqet e zgjedhura) në figurën e ekranit, me pak tepricë rreth e rrotull.</summary>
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
                if (!IsSel(k)) dc.DrawDrawing(_scene.BlockGroup(k, minW));
            dc.Pop();
        }
        var rtb = new RenderTargetBitmap(Math.Max(1, pw), Math.Max(1, ph), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        _bmp = rtb;
        _bmpZoom = _zoom;
        _bmpPan = new Point(_pan.X + mx, _pan.Y + my);
        _bmpWithout = new HashSet<string>(_sel, StringComparer.OrdinalIgnoreCase);
        // gjendja e pamjes për lexuesit e ekranit dhe provat automatike
        System.Windows.Automation.AutomationProperties.SetItemStatus(this, string.Create(CultureInfo.InvariantCulture, $"zmadhimi {_zoom:0.###} vendi {_pan.X:0};{_pan.Y:0} zgjedhur {_sel.Count}"));
        InvalidateVisual();
    }

    P2 ToSheet(Point p) => new((p.X - _pan.X) / _zoom, -(p.Y - _pan.Y) / _zoom);
    /// <summary>Pika e fletës (mm) në ekran (px), p.sh. për provat.</summary>
    public Point ToScreen(P2 q) => new(_pan.X + q.X * _zoom, _pan.Y - q.Y * _zoom);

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

    // ================================================================= zgjedhja

    /// <summary>Zgjedh blloqet (ato që nuk janë në fletë lihen jashtë).</summary>
    public void Select(IEnumerable<string> keys)
    {
        var n = keys.Where(k => _scene?.Boxes.ContainsKey(k) == true).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (n.SequenceEqual(_sel, StringComparer.OrdinalIgnoreCase)) return;
        _sel.Clear(); _sel.AddRange(n);
        RenderNow();   // figura pa blloqet e zgjedhura, që tërheqja të jetë e lehtë
        SelectionChanged?.Invoke();
    }

    /// <summary>Blloqet në dritaren e zgjedhjes (px të ekranit): brenda saj, ose me <paramref name="crossing"/> edhe ato që prek.</summary>
    List<string> InWindow(Point a, Point b, bool crossing)
    {
        if (_scene is null) return new();
        var w = Box.Empty; w.Add(ToSheet(a)); w.Add(ToSheet(b));
        return _scene.Boxes.Where(kv => crossing ? w.Overlaps(kv.Value) : w.Contains(kv.Value.Min) && w.Contains(kv.Value.Max))
                           .OrderByDescending(kv => Math.Round(kv.Value.MaxY / 10)).ThenBy(kv => kv.Value.MinX).Select(kv => kv.Key).ToList();
    }

    /// <summary>Grupet e fletës (Ctrl+G): klikimi mbi një bllok zgjedh gjithë grupin e tij, Alt+klik vetëm atë.</summary>
    public Func<IReadOnlyList<IReadOnlyList<string>>>? Groups { get; set; }
    /// <summary>Ctrl+G (true) ose Ctrl+Shift+G (false).</summary>
    public event Action<bool>? GroupAsked;
    static bool Alone => (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
    IReadOnlyList<string> Whole(IEnumerable<string> keys) => Alone || Groups is null ? keys.ToList() : Bundles.Whole(Groups(), keys);

    /// <summary>Njësitë e rreshtimit për zgjedhjen e tanishme (<see cref="AlignTools"/>).</summary>
    public List<AlignUnit> Units(bool inside, double rad) => _scene is null ? new() : AlignTools.Units(_sel, Groups?.Invoke(), inside, k => _scene.Block(k), rad);
    /// <summary>Zhvendos blloqet, secilin me sa i takon.</summary>
    public void MoveBlocks(IReadOnlyDictionary<string, P2> by) { if (_scene is not null && by.Count > 0) Shift(by); }

    void Shift(IReadOnlyDictionary<string, P2> mv)
    {
        foreach (var kv in mv) _scene!.Shift(kv.Key, new Vector(kv.Value.X, kv.Value.Y));
        InvalidateVisual();
        BlocksMoved?.Invoke(mv);
    }

    void Shift(P2 d) => Shift(_sel.ToDictionary(k => k, _ => d, StringComparer.OrdinalIgnoreCase));

    // ================================================================= vizatimi

    static readonly Brush Back = Frozen(new SolidColorBrush(Color.FromRgb(214, 216, 220)));
    static readonly Brush Shadow = Frozen(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)));
    static readonly Color SelBlue = Color.FromRgb(20, 100, 200), BaseOrange = Color.FromRgb(214, 110, 0), CrossGreen = Color.FromRgb(46, 125, 50);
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
        // blloqet e zgjedhura (që nuk janë në figurë) vizatohen më vete, me zhvendosjen e tërheqjes
        foreach (var wk in _bmpWithout)
        {
            if (!s.Boxes.ContainsKey(wk)) continue;
            bool moving = _mode == DragMode.Block && IsSel(wk);
            if (moving) dc.PushTransform(new TranslateTransform(_drag.X, -_drag.Y));
            dc.DrawDrawing(s.BlockGroup(wk, minW));
            if (moving) dc.Pop();
        }
        void Frame(string key, Color c, double w, bool dash)
        {
            if (!s.Boxes.TryGetValue(key, out var b)) return;
            var off = _mode == DragMode.Block && IsSel(key) ? _drag : new Vector();
            var pen = new Pen(new SolidColorBrush(c), w / _zoom);
            if (dash) pen.DashStyle = DashStyles.Dash;
            dc.DrawRectangle(null, pen, new Rect(b.MinX + off.X - 1, -(b.MaxY + off.Y) - 1, b.W + 2, b.H + 2));
        }
        foreach (var k in _marks) Frame(k, Color.FromRgb(21, 101, 192), 1.8, true);
        if (_hover is not null && !IsSel(_hover)) Frame(_hover, Color.FromArgb(140, 30, 110, 200), 1, true);
        if (Groups is not null && _sel.Count > 1) foreach (var g in Groups())
            {
                // grupi: një kornizë e vetme rreth pjesëve të zgjedhura të tij
                var u = Box.Empty; int n = 0; foreach (var k in g) if (IsSel(k) && s.Boxes.TryGetValue(k, out var gb)) { u.Add(gb); n++; } if (n < 2) continue;
                var off = _mode == DragMode.Block ? _drag : new Vector(); dc.DrawRectangle(null, new Pen(new SolidColorBrush(SelBlue), 1.2 / _zoom) { DashStyle = new DashStyle(new[] { 7.0, 4.0 }, 0) }, new Rect(u.MinX + off.X - 3, -(u.MaxY + off.Y) - 3, u.W + 6, u.H + 6));
            }
        // te grupi, i pari (baza e rreshtimit) del portokalli
        for (int i = _sel.Count - 1; i >= 0; i--) Frame(_sel[i], i == 0 && _sel.Count > 1 ? BaseOrange : SelBlue, 2, false);
        if (_cuts is not null)
            foreach (var c in _cuts)
            {
                bool on = ReferenceEquals(c, _cutAt);
                var pen = new Pen(new SolidColorBrush(on ? Color.FromRgb(200, 20, 20) : Color.FromArgb(110, 200, 20, 20)), (on ? 2.5 : 1.2) / _zoom) { DashStyle = DashStyles.Dash };
                dc.DrawLine(pen, new Point(c.X, -c.Y1 - 2), new Point(c.X, -c.Y0 + 2));
            }
        if (_mode == DragMode.Block && _moved) Guides(_guides);
        if (_ghost is { } gh)
        {
            var at = new Rect(gh.Top.X, -gh.Top.Y, gh.W, gh.H); dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)), new Pen(new SolidColorBrush(gh.Ok ? GuideBlue : BaseOrange), 1.4 / _zoom) { DashStyle = DashStyles.Dash }, new Rect(at.X - 1, at.Y - 1, at.Width + 2, at.Height + 2));
            dc.PushOpacity(gh.Ok ? 0.9 : 0.55); dc.PushTransform(new TranslateTransform(gh.Top.X, -(gh.Top.Y - gh.H))); dc.DrawDrawing(gh.Figure); dc.Pop(); dc.Pop(); Guides(gh.Lines);
        }
        void Guides(IReadOnlyList<(P2 A, P2 B)> l) { var pen = new Pen(new SolidColorBrush(GuideBlue), 1.4 / _zoom) { DashStyle = new DashStyle(new[] { 5.0, 3.0 }, 0) }; foreach (var (a, b) in l) dc.DrawLine(pen, new Point(a.X, -a.Y), new Point(b.X, -b.Y)); }
        var live = _mode == DragMode.Window && _moved ? _boxing ? new() : InWindow(_down, _mouse, _mouse.X < _down.X) : null;
        if (live is not null) foreach (var k in live) if (!IsSel(k)) Frame(k, SelBlue, 1.2, true);
        dc.Pop();
        if (_ghost is { Text.Length: > 0 } g0) Chip(dc, g0.Text, ToScreen(g0.Top) + new Vector(0, g0.H * _zoom + 7), g0.Ok);
        else if (_mode == DragMode.Block && _moved && _guideText.Length > 0) Chip(dc, _guideText, _mouse + new Vector(16, 14), true);
        if (live is null) return;
        bool cross = !_boxing && _mouse.X < _down.X;
        var col = cross ? CrossGreen : SelBlue;
        var wp = new Pen(new SolidColorBrush(col), 1); if (cross) wp.DashStyle = DashStyles.Dash;
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(26, col.R, col.G, col.B)), wp, new Rect(_down, _mouse));
    }

    static readonly Color GuideBlue = Color.FromRgb(21, 101, 192);
    /// <summary>Teksti i kaltër pranë miut ("rreshtuar me 4 dhe 5"), gjithmonë brenda pamjes.</summary>
    void Chip(DrawingContext dc, string text, Point at, bool ok)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        double w = ft.Width + 16, h = ft.Height + 7, x = Math.Clamp(at.X, 4, Math.Max(4, ActualWidth - w - 4)), y = Math.Clamp(at.Y, 4, Math.Max(4, ActualHeight - h - 4)); dc.DrawRoundedRectangle(new SolidColorBrush(ok ? GuideBlue : BaseOrange), null, new Rect(x, y, w, h), 3, 3); dc.DrawText(ft, new Point(x + 8, y + 3));
    }

    // ================================================================= miu dhe tastiera

    static bool Adding => (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ZoomAt(e.GetPosition(this), Math.Pow(1.15, e.Delta / 120.0));
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        e.Handled = true;
        if (_mode != DragMode.None) return;   // një buton tjetër gjatë tërheqjes
        var p = _mouse = e.GetPosition(this);
        bool left = e.ChangedButton == MouseButton.Left;
        if (_cuts is not null && e.ChangedButton != MouseButton.Middle)
        {
            if (!left) { CutLines = null; CutEnded?.Invoke(); return; }
            if (CutNear(p) is { } cut) { CutLines = null; CutPicked?.Invoke(cut); }
            return;
        }
        if (_boxing && e.ChangedButton != MouseButton.Middle)
        {
            if (!left) { Boxing = false; return; }
            _down = p; _moved = false; _mode = DragMode.Window; CaptureMouse(); return;
        }
        string? hit = left ? HitBlock(p) : null;
        if (left && e.ClickCount == 2 && hit is not null && BlockOpened is { } open) { open(hit, ToSheet(p)); return; }
        // klikimi dyfish përshtat fletën vetëm në bosh: mbi një bllok pamja nuk lëviz
        if (left && e.ClickCount == 2 && hit is null && (_emptyClick || !AllowMove)) { Fit(); return; }
        _down = p; _panAtDown = _pan; _drag = new Vector(); _moved = false; _add = Adding;
        if (left) _emptyClick = hit is null;
        if (hit is not null)
        {
            if (_add)
            {
                var own = Whole(new[] { hit }); Select(IsSel(hit) ? _sel.Where(k => !own.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList() : _sel.Concat(own).ToList());
                InvalidateVisual();
                return;
            }
            if (!IsSel(hit) || Alone && _sel.Count > 1) Select(Whole(new[] { hit }));
            _mode = DragMode.Block;
        }
        else _mode = left && AllowMove && _scene is not null ? DragMode.Window : DragMode.Pan;
        CaptureMouse();
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = _mouse = e.GetPosition(this);
        if (_mode == DragMode.Pan)
        {
            _pan = _panAtDown + (p - _down); _whole = false;
            RequestRender();
            InvalidateVisual();
            return;
        }
        if (_mode != DragMode.None && (p - _down).Length > 3) _moved = true;
        if (_mode == DragMode.Window) { InvalidateVisual(); return; }
        if (_mode == DragMode.Block)
        {
            if (!_moved) return;
            var d = (p - _down) / _zoom;
            // hap 0.5 mm, që blloqet të rreshtohen lehtë
            _drag = new Vector(Math.Round(d.X * 2) / 2, Math.Round(-d.Y * 2) / 2); _guides = Array.Empty<(P2, P2)>(); _guideText = "";
            if (Snap is { } snap && _sel.Count == 1 && (Keyboard.Modifiers & ModifierKeys.Shift) == 0 && _scene!.Boxes.TryGetValue(_sel[0], out var mine) && snap(_sel[0], mine, new P2(_drag.X, _drag.Y)) is { } sn) { _drag = new Vector(sn.D.X, sn.D.Y); _guides = sn.Lines; _guideText = sn.Text; }
            InvalidateVisual();
            return;
        }
        if (_boxing) return;
        if (_cuts is not null) { var c = CutNear(p); if (!ReferenceEquals(c, _cutAt)) { _cutAt = c; InvalidateVisual(); } return; }
        var h = HitBlock(p);
        if (h != _hover)
        {
            _hover = h;
            Cursor = h is null ? Cursors.Arrow : Cursors.SizeAll;
            HoverChanged?.Invoke(h);
            InvalidateVisual();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        var mode = _mode;
        _mode = DragMode.None;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (mode == DragMode.Block && _sel.Count > 0 && _scene is not null)
        {
            var d = _drag; _drag = new Vector();
            if (_moved && d.Length >= 0.5) Shift(new P2(d.X, d.Y));
            else if (!_moved && HitBlock(_down) is { } hit)
            {
                Select(Whole(new[] { hit }));   // klik mbi një bllok të zgjedhjes: mbetet vetëm ai, me grupin e vet
                // shenja e elementit: ajo që përsëritet më shumë në bllok (prerja e një kati, pamja e kolonës / murit)
                var rf = _scene.Block(hit).Where(x => x.Ref is not null).GroupBy(x => x.Ref!).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                BlockClicked?.Invoke(hit, rf);
            }
        }
        else if (mode == DragMode.Window && _boxing)
        {
            var w = Box.Empty; w.Add(ToSheet(_down)); w.Add(ToSheet(e.GetPosition(this))); if (_moved) { Boxing = false; BoxDrawn?.Invoke(w); }
        }
        else if (mode == DragMode.Window)
        {
            var p = e.GetPosition(this);
            var got = _moved ? InWindow(_down, p, p.X < _down.X) : new List<string>();
            Select(Whole(_add ? _sel.Concat(got) : got));
        }
        _drag = new Vector();
        InvalidateVisual();
    }

    /// <summary>Kapja e miut u humb (p.sh. u hap një dritare tjetër): tërheqja anulohet.</summary>
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (_mode == DragMode.None) return;
        _mode = DragMode.None; _drag = new Vector();
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!AllowMove || _scene is null) return;
        if (_boxing && e.Key == Key.Escape) { _mode = DragMode.None; if (IsMouseCaptured) ReleaseMouseCapture(); Boxing = false; e.Handled = true; return; }
        if (_cuts is not null && e.Key == Key.Escape) { CutLines = null; CutEnded?.Invoke(); e.Handled = true; return; }
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (ctrl && e.Key == Key.Z) { UndoAsked?.Invoke(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.G && GroupAsked is { } ga) { ga((Keyboard.Modifiers & ModifierKeys.Shift) == 0); e.Handled = true; return; }
        if (ctrl && e.Key == Key.A) { Select(_scene.Boxes.Keys.ToList()); e.Handled = true; return; }
        if (e.Key == Key.Escape && _mode is DragMode.Block or DragMode.Window) { _mode = DragMode.None; _drag = new Vector(); if (IsMouseCaptured) ReleaseMouseCapture(); InvalidateVisual(); e.Handled = true; return; }
        if (_sel.Count == 0) return;
        if (e.Key is Key.Delete or Key.Back)
        {
            var keys = _sel.ToList();
            foreach (var k in keys) _scene.Remove(k);
            _hover = null;
            Select(Array.Empty<string>());
            HoverChanged?.Invoke(null);
            BlocksDeleted?.Invoke(keys);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape) { Select(Array.Empty<string>()); e.Handled = true; return; }
        double s = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 5 : 1;
        P2? d = e.Key switch { Key.Left => new P2(-s, 0), Key.Right => new P2(s, 0), Key.Up => new P2(0, s), Key.Down => new P2(0, -s), _ => null };
        if (d is not { } v) return;
        Shift(v);
        e.Handled = true;
    }
}
