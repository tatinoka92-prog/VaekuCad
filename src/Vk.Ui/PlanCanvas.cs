using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Plani i strukturave në ekran: vizatimi K-SP (figurë e ruajtur, që mausi të jetë i shpejtë) dhe sipër tij gjendja e
/// <see cref="PlanEditor"/>: zgjedhja, 9 pikat e kapjes, hijet blu, ngjitjet, distanca pranë mausit, kontrolli me ngjyra. Rrota zmadhon,
/// butoni i mesit lëviz planin, e majta punon, e djathta hap menunë. Letra: mm = plani / 100.
/// </summary>
sealed partial class PlanCanvas : FrameworkElement
{
    const double Margin0 = 0.2;
    /// <summary>Shkalla e pamjes: 1:100 te plani, ajo e fletës kur punohet mbi fletë.</summary>
    double Sc = 100;
    public PlanEditor? Ed { get; private set; }
    IReadOnlyList<Prim> _items = Array.Empty<Prim>();
    PlanNotePick _pick = new(Array.Empty<Prim>());
    readonly Dictionary<double, DrawingGroup> _groups = new();
    /// <summary>Plani duket i tëri (pa zmadhim ose zhvendosje me dorë).</summary>
    public bool Whole => _whole;
    double _zoom = 1; Point _pan; bool _fitted, _whole;
    BitmapSource? _bmp; double _bmpZoom; Point _bmpPan;
    readonly DispatcherTimer _render = new() { Interval = TimeSpan.FromMilliseconds(130) };

    enum Drag { None, Pan, Window, Press, Note, NoteWindow, NoteTurn, AxisEnd, TextTip, Node, Part, Crop }
    Drag _mode; Point _down, _panAtDown, _mouse; bool _moved, _inside, _rightPan;
    string? _hover, _noteHover; (string Name, string Tower)? _axisHover; P2 _noteDrag; double _noteDeg; bool _keep;

    /// <summary>Kapen shënimet (etiketat, kuotat) në vend të elementeve.</summary>
    public bool NotesMode => NotesOn && _crop is null && (Ed is null || Ed.Tool == PlanTool.Select);
    /// <summary>Mënyra është ndezur; pushon ndërsa vendoset një kuotë ose shkrim, ose pritet pamja.</summary>
    public bool NotesOn { get; private set; }
    /// <summary>Elementet me ngjyrën e kontrollit; arsyeja e shkurtër te ato që nuk kalojnë.</summary>
    public IReadOnlyDictionary<string, (Status S, string Why)>? Check { get; private set; }
    /// <summary>Kutia pranë mausit (F12).</summary>
    public bool Dyn { get; set; } = true;
    readonly List<string> _notes = new();
    /// <summary>Shënimet e zgjedhura; i pari është referenca e rreshtimit.</summary>
    public IReadOnlyList<string> Notes => _notes;
    public string? Note => _notes.Count > 0 ? _notes[0] : null;
    /// <summary>Shënimi nën mausin, edhe kur kapen elementet.</summary>
    public string? NoteUnder => _pick.At(ToPaper(_mouse), 1.5 / _zoom);
    public PlanNotePick Pick => _pick;

    public event Action<PlanEl?>? MenuAsked;
    public event Action<PlanEl>? Opened;
    public event Action? NotePicked;
    /// <summary>Shënimet u zvarritën: çelësat dhe zhvendosja (mm letre).</summary>
    public event Action<IReadOnlyList<string>, P2>? NotesMoved;
    /// <summary>Shënimet u rrotulluan: çelësat dhe këndi i ri i shkrimit (gradë).</summary>
    public event Action<IReadOnlyList<string>, double>? NotesTurned;
    public event Action? Moved;

    public PlanCanvas()
    {
        Focusable = true; ClipToBounds = true;
        FocusVisualStyle = null;
        _render.Tick += (_, _) => { _render.Stop(); RenderNow(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => { if (!_fitted) Fit(); else RenderNow(); })); };     // kati u ndërrua ndërsa shihej 3D ose fleta
        SizeChanged += (_, _) => { if (!_fitted || _whole) Fit(); else RequestRender(); };     // plani i tërë mbetet i tërë edhe kur ndryshon dritarja
        System.Windows.Automation.AutomationProperties.SetAutomationId(this, "plani");
        Loaded += (_, _) => { SheetPainter.ThinChanged -= RenderNow; SheetPainter.ThinChanged += RenderNow; RequestRender(); };
        Unloaded += (_, _) => SheetPainter.ThinChanged -= RenderNow;
    }

    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);

    // ================================================================= përmbajtja

    public void Attach(PlanEditor ed)
    {
        if (Ed is not null) { Ed.Changed -= InvalidateVisual; Ed.Changed -= AxesFollow; Ed.Changed -= TextFollow; Ed.Changed -= UnderFollow; }
        Ed = ed; ed.Scale = Scale; ed.Changed += InvalidateVisual; ed.Changed += AxesFollow; ed.Changed += TextFollow; ed.Changed += UnderFollow; _underSeen = UnderKey();
        _notes.Clear(); _noteHover = _hover = null; _axSel.Clear(); _axHover = null;
    }

    /// <summary>Vizatimi i ri i planit (i ndërtuar në sfond). <paramref name="fit"/> = kat tjetër: gjithë plani.</summary>
    public void Show(IReadOnlyList<Prim> items, PlanNotePick pick, DrawingGroup? warm, double warmW, bool fit, AxisPick? axes = null)
    {
        _items = items; _pick = pick; _axes = axes ?? new(Array.Empty<AxisMark>()); if (_axSel.RemoveAll(k => _axes.Get(k) is null) > 0) AxisPicked?.Invoke(); _groups.Clear(); _digGroups.Clear(); _axisEnds = null; _hold = null;
        if (warm is not null) _groups[warmW] = warm;
        if (_notes.RemoveAll(n => !pick.Has(n)) > 0) NotePicked?.Invoke();
        if (fit || !_fitted) Fit(); else RenderNow();
    }

    // gropat e gërmimit: nën planin, që elementet dhe akset të duken sipër shpatit dhe pilotave
    IReadOnlyList<Prim>? _digItems; readonly Dictionary<double, DrawingGroup> _digGroups = new();
    public void ShowDigs(IReadOnlyList<Prim>? items, DrawingGroup? warm)
    {
        if (items is null && _digItems is null) return; bool first = _digItems is null && items is not null;
        _digItems = items; _digGroups.Clear(); if (warm is not null) _digGroups[MinW] = warm; if (first && _whole) Fit(); else RenderNow();
    }

    public void SetNotes(bool on) { NotesOn = on; _notes.Clear(); _noteHover = _hover = null; Cursor = null; InvalidateVisual(); NotePicked?.Invoke(); }
    public void SetCheck(IReadOnlyDictionary<string, (Status, string)>? c) { Check = c; InvalidateVisual(); }
    /// <summary>Rezultatet e analizës mbi plan (hapi 6): ngjyra e çdo elementi, etiketat dhe diagramat; null = kontrolli i zakonshëm.</summary>
    public sealed record ResultView(Func<string, Color?> Tint, Func<string, string> Tag, IReadOnlyList<(IReadOnlyList<P2> Pts, Color Color)> Areas)
    {
        /// <summary>Vlerat e trarëve shkruhen përgjatë tyre; disa mënyra nga më e gjata te më e shkurtra, zgjidhet ajo që nxë.</summary>
        public Func<string, string[]?>? Along { get; init; }
    }
    public ResultView? Result { get => _result; set { _result = value; InvalidateVisual(); } }
    ResultView? _result;
    public void PickNote(string? n) => PickNotes(n is null ? Array.Empty<string>() : new[] { n });
    /// <summary>Grupet e etiketave (Ctrl+G): klikimi merr gjithë grupin, Alt+klik vetëm etiketën.</summary>
    public Func<IReadOnlyList<IReadOnlyList<string>>?>? NoteGroups { get; set; }
    List<string> Bundled(IEnumerable<string> l) => (Keyboard.Modifiers & ModifierKeys.Alt) != 0 ? l.ToList() : Bundles.Whole(NoteGroups?.Invoke(), l);
    public void PickNotes(IEnumerable<string> l) { _notes.Clear(); _notes.AddRange(l.Where(_pick.Has).Distinct()); InvalidateVisual(); NotePicked?.Invoke(); }

    public double MinW => SheetScene.MinW(_zoom);
    public double Tol => 9 / _zoom * Sc;
    /// <summary>Kursori në plan (mm).</summary>
    public P2 At => ToModel(_mouse);

    public Point ToPx(P2 m) => new(_pan.X + m.X / Sc * _zoom, _pan.Y - m.Y / Sc * _zoom);
    P2 ToModel(Point p) => new((p.X - _pan.X) / _zoom * Sc, -(p.Y - _pan.Y) / _zoom * Sc);
    P2 ToPaper(Point p) => new((p.X - _pan.X) / _zoom, -(p.Y - _pan.Y) / _zoom);

    // ================================================================= pamja

    public void Fit()
    {
        if (_paper is { } pp) { FitPaper(pp.Page, 16); return; }
        var b = Box.Empty; foreach (var p in _items) p.Extend(ref b); if (_items.Count > 0 && _digItems is not null && Digs) foreach (var p in _digItems) p.Extend(ref b);
        if (Ed is { CutsMode: true } cm) foreach (var c in cm.AllCuts) foreach (var q in c.P) b.Add(q * (1.0 / Sc));
        if (Ed is { Tool: PlanTool.Axis } ax) foreach (var g in ax.PreviewAxes) foreach (var q in PlanEditor.AxisPts(g)) b.Add(q * (1.0 / Sc));     // rrjeta që po plotësohet te paneli
        if (_items.Count == 0 || b.W <= 0) { InvalidateVisual(); return; }
        FitPaper(b, Ed?.Tool == PlanTool.Axis ? 40 : 14);
    }

    /// <summary>Përshtat një kuti plani (mm), p.sh. elementin e gjetur te kërkimi.</summary>
    public void FitModel(Box m, double around = 4000) => FitPaper(new Box((m.MinX - around) / Sc, (m.MinY - around) / Sc, (m.MaxX + around) / Sc, (m.MaxY + around) / Sc), 0);

    void FitPaper(Box b, double pad)
    {
        if (ActualWidth < 20 || ActualHeight < 20) { _fitted = false; return; }
        _zoom = Math.Clamp(Math.Min((ActualWidth - 2 * pad) / b.W, (ActualHeight - 2 * pad) / b.H), 0.05, 60);
        _pan = new Point(ActualWidth / 2 - b.Center.X * _zoom, ActualHeight / 2 + b.Center.Y * _zoom);
        _fitted = _whole = true;
        RenderNow();
    }

    public void ZoomBy(double f) => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), f);
    void ZoomAt(Point p, double f)
    {
        double nz = Math.Clamp(_zoom * f, 0.05, 60); f = nz / _zoom;
        _pan = new Point(p.X - (p.X - _pan.X) * f, p.Y - (p.Y - _pan.Y) * f); _zoom = nz; _whole = false;
        RequestRender(); InvalidateVisual();
    }

    void RequestRender() { _render.Stop(); _render.Start(); }

    void RenderNow()
    {
        _render.Stop();
        if (ActualWidth < 10 || ActualHeight < 10) return;
        double mx = ActualWidth * Margin0, my = ActualHeight * Margin0, dpi = VisualTreeHelper.GetDpi(this).DpiScaleX, w = MinW;
        if (!_groups.TryGetValue(w, out var g)) _groups[w] = g = SheetPainter.Build(_items, w);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X + mx, _pan.Y + my));
            if (_paper is not null) { if (!_ground.TryGetValue(w, out var gg)) _ground[w] = gg = SheetPainter.Build(_paper.Ground, w); dc.DrawDrawing(gg); }
            if (_digItems is not null && Digs) { if (!_digGroups.TryGetValue(w, out var dg)) _digGroups[w] = dg = SheetPainter.Build(_digItems, w); dc.DrawDrawing(dg); }
            PaintUnder(dc, ActualWidth, ActualHeight, mx, my);
            dc.DrawDrawing(g);
            dc.Pop();
        }
        var rtb = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling((ActualWidth + 2 * mx) * dpi)), Math.Max(1, (int)Math.Ceiling((ActualHeight + 2 * my) * dpi)), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        rtb.Render(dv); rtb.Freeze();
        _bmp = rtb; _bmpZoom = _zoom; _bmpPan = new Point(_pan.X + mx, _pan.Y + my);
        InvalidateVisual();
    }

    // ================================================================= vizatimi i shtresës sipër

    static readonly Color Blue = Color.FromRgb(21, 101, 192), Snap = Color.FromRgb(0, 135, 60), Amber = Color.FromRgb(216, 132, 12);
    static Brush Br(Color c, double a = 1) => SheetPainter.BrushOf(c, a);
    static Pen Pn(Color c, double w, bool dash = false) { var p = new Pen(Br(c), w); if (dash) p.DashStyle = new DashStyle(new[] { 5.0, 3.0 }, 0); p.Freeze(); return p; }
    static readonly Typeface Ui0 = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    FormattedText Ft(string s, double size, Brush b, bool bold = false)
    {
        var t = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Ui0, size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip); if (bold) t.SetFontWeight(FontWeights.Bold); return t;
    }

    Geometry Shape(IReadOnlyList<P2> pts, IEnumerable<IReadOnlyList<P2>>? holes = null, bool open = false)
    {
        var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
        using (var c = g.Open())
        {
            void F(IReadOnlyList<P2> l) { c.BeginFigure(ToPx(l[0]), true, !open); c.PolyLineTo(l.Skip(1).Select(ToPx).ToList(), true, true); }
            if (pts.Count > 1) F(pts);
            if (holes is not null) foreach (var h in holes) if (h.Count > 2) F(h);
        }
        g.Freeze();
        return g;
    }

    /// <summary>Pse klikimi nuk vendosi gjë: pranë vendit të klikuar, derisa mausi largohet ose mjeti thotë diçka tjetër.</summary>
    string _why = ""; Point _whyAt;
    void DrawWhy(DrawingContext dc, PlanEditor ed)
    {
        if (_why.Length == 0) return; if (ed.Message != _why || (_mouse - _whyAt).Length > 90) { _why = ""; return; }
        var ft = Ft(_why, 12.5, Br(Ui.Ink)); ft.MaxTextWidth = Math.Clamp(ActualWidth - 40, 80, 380); double w = ft.Width + 20, h = ft.Height + 12;
        var r = new Rect(Math.Clamp(_whyAt.X + 16, 4, Math.Max(4, ActualWidth - w - 4)), _whyAt.Y + 22 + h > ActualHeight ? Math.Max(4, _whyAt.Y - h - 46) : _whyAt.Y + 22, w, h);
        dc.DrawRoundedRectangle(Br(Color.FromRgb(255, 248, 232)), Pn(Amber, 1.2), r, 4, 4); dc.DrawText(ft, new Point(r.X + 10, r.Y + 5));
    }

    /// <summary>Etiketë e vogël me sfond (pasojat, kontrolli), brenda dritares.</summary>
    void Tag(DrawingContext dc, string s, Point at, Color c, List<Rect> used)
    {
        var ft = Ft(s, 11.5, Brushes.White);
        var r = new Rect(at.X, at.Y, ft.Width + 12, ft.Height + 4);
        for (int i = 0; i < 8 && used.Any(u => u.IntersectsWith(r)); i++) r.Y += r.Height + 2;
        r.X = Math.Clamp(r.X, 2, Math.Max(2, ActualWidth - r.Width - 2)); r.Y = Math.Clamp(r.Y, 2, Math.Max(2, ActualHeight - r.Height - 2));
        used.Add(r);
        dc.DrawRoundedRectangle(Br(c), null, r, 3, 3);
        dc.DrawText(ft, new Point(r.X + 6, r.Y + 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        DrawPage(dc);
        if (!NotesMode && Ed is { Tool: PlanTool.Load } under) DrawFields(dc, under);     // nën vijat e planit
        if (_bmp is not null)
        {
            double k = _zoom / _bmpZoom;
            dc.DrawImage(_bmp, new Rect(_pan.X - k * _bmpPan.X, _pan.Y - k * _bmpPan.Y, _bmp.Width * k, _bmp.Height * k));
        }
        if (Ed is not { } ed) return;
        if (_crop is not null) { DrawCrop(dc); return; }
        if (_paper is not null) { DrawParts(dc); if (NotesMode) { if (_hold is not null) Ghost(dc, _hold); DrawNotes(dc); DrawDimHit(dc); } else { DrawDimTool(dc, ed); DrawTexts(dc, ed); } return; }
        var used = new List<Rect>();
        if (ed.CutsMode) { DrawCuts(dc, ed, used); if (ed.Hit is { } ch && _inside) DrawSnap(dc, ch); if (_inside && Dyn && ed.Readout() is { } cr) DrawInput(dc, ed, cr, ToPx(ed.Cursor)); return; }
        if (Result is { } rv) DrawResult(dc, ed, rv, used); else if (Check is { } ck) DrawCheck(dc, ed, ck, used);
        if (NotesMode) { DrawNotes(dc); DrawDimHit(dc); return; }

        // vijat ndihmëse: mbi planin, nën zgjedhjen; e zgjedhura me vijë të trashë
        if (ShowLines) foreach (var l in ed.Lines) DrawLine(dc, l, ed.SelLines.Contains(l.Id) ? 2 : l.Id == _lineHover ? 1 : 0);
        if (ed.CutsOn && !ed.LinksOn && ed.Tool is not (PlanTool.Axis or PlanTool.Load)) DrawCutLines(dc, ed);
        foreach (var l in ed.GhostLines) dc.DrawGeometry(l.Ring ? Br(Blue, 0.08) : null, Pn(Blue, 2, true), Shape(l.Pts(), null, !l.Ring));

        if (ed.LinksOn) DrawLinks(dc, ed);
        DrawCenters(dc);

        // gropa e zgjedhur: gjithë kontura, anët e zgjedhura më të trasha
        if (ed.OneDig is { } dig)
        {
            dc.DrawGeometry(null, Pn(Blue, 2), Shape(dig.P)); foreach (int i in ed.SelSides) if (i < dig.P.Count) dc.DrawLine(new Pen(Br(Blue, 0.45), 9), ToPx(dig.Edge(i).A), ToPx(dig.Edge(i).B));
        }
        if (_digHover is { } dh && ed.Digs.FirstOrDefault(g => g.Id == dh.Id) is { } hd && dh.Side < hd.P.Count && !(ed.OneDig?.Id == dh.Id && ed.SelSides.Contains(dh.Side))) dc.DrawLine(new Pen(Br(Blue, 0.3), 7), ToPx(hd.Edge(dh.Side).A), ToPx(hd.Edge(dh.Side).B));

        // elementi nën maus, zgjedhja
        if (_hover is not null && ed.Lv.Get(_hover) is { } hv && !ed.Sel.Contains(_hover)) dc.DrawGeometry(null, Pn(Blue, 1.2, true), Shape(hv.Poly));
        DrawGroups(dc, ed, used);
        foreach (var e in ed.Selected) dc.DrawGeometry(Br(Blue, e.Plate ? 0.07 : 0.16), Pn(Blue, 2), Shape(e.Poly, e.Holes));
        // travetat: drejtimi i brinjëve te paneli që ndryshon komanda "Këndi i travetave"
        foreach (var (p0, p1) in ed.JoistArrows())
        {
            var a = ToPx(p0); var b = ToPx(p1); var u = b - a; if (u.Length < 14) continue; u.Normalize(); var n = new Vector(-u.Y, u.X); var pen = Pn(Blue, 2);
            dc.DrawLine(pen, a, b);
            foreach (var (t, s) in new[] { (a, 1.0), (b, -1.0) }) { dc.DrawLine(pen, t, t + u * (9 * s) + n * 5); dc.DrawLine(pen, t, t + u * (9 * s) - n * 5); }
        }
        // hapja e murit nën maus dhe e zgjedhura
        if (_opening is { } oh && ed.SelOpening is null && !ed.Busy) dc.DrawGeometry(null, Pn(Blue, 1.2, true), Shape(oh));
        if (ed.SelOpening is { } so && ed.Lv.OpeningAt(so.At) is { } ow)
        {
            var op = ow.El.E.Openings[ow.Index]; dc.DrawGeometry(Br(Blue, 0.16), Pn(Blue, 2), Shape(PlanOpenings.Band(ow.El.E, op.Offset, op.Offset + op.Width)));
            if (!ed.Busy) dc.DrawRectangle(Br(Ui.Red), Pn(Colors.White, 1), Sq(ToPx(so.At), 4.5));
        }
        if (ed.SelHole is { } sh && ed.Lv.HoleAt(sh.At) is { } hh) dc.DrawGeometry(Br(Blue, 0.10), Pn(Blue, 2), Shape(hh.El.Holes[hh.Hole]));

        // hijet: çdo element që ndryshon, në vendin e ri
        foreach (var g in ed.Ghost)
        {
            bool main = ed.Sel.Contains(g.Id) || ed.Lv.Get(g.Id) is null;
            dc.DrawGeometry(Br(main ? Color.FromRgb(224, 140, 90) : Blue, main ? 0.35 : 0.06), Pn(Blue, main ? 1.8 : 1.2, !main), Shape(g.Poly, g.Holes));
        }
        if (ed.GhostPoly.Count > 1 && ed.Tool is not (PlanTool.Measure or PlanTool.Area)) dc.DrawGeometry(Br(Blue, 0.12), Pn(Blue, 1.8), Shape(ed.GhostPoly, null, ed.GhostOpen));
        // soleta me një klikim: fusha nën maus, ose gjithë kati, me hapjet e saj
        foreach (var b in ed.BayAt) dc.DrawGeometry(Br(Blue, 0.16), Pn(Blue, 1.8), Shape(b.Poly, b.Holes));
        // trau dhe muri me një vijë: çdo pjesë më vete, dhe vija e klikuar kur është një faqe
        foreach (var g in ed.GhostParts) dc.DrawGeometry(Br(Color.FromRgb(224, 140, 90), 0.35), Pn(Blue, 1.8), Shape(g, null));
        // gjatësia e çdo pjese, mbi vijën e saj (kur nxë)
        if (ed.GhostParts.Count > 0)
            foreach (var g in ed.GhostParts)
            {
                var a = ToPx((g[0] + g[3]) / 2); var b = ToPx((g[1] + g[2]) / 2); var ft = Ft($"{(g[1] - g[0]).Len / 10:0.#}", 11.5, Br(Blue));
                double len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)); if (len < ft.Width + 10) continue;
                double ang = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI; if (ang > 90.01) ang -= 180; if (ang <= -90.01) ang += 180;
                double w = Math.Abs((ToPx(g[0]) - ToPx(g[3])).Length) / 2;
                dc.PushTransform(new TranslateTransform((a.X + b.X) / 2, (a.Y + b.Y) / 2)); dc.PushTransform(new RotateTransform(ang));
                dc.DrawRectangle(Br(Colors.White, 0.85), null, new Rect(-ft.Width / 2 - 3, -w - ft.Height - 3, ft.Width + 6, ft.Height)); dc.DrawText(ft, new Point(-ft.Width / 2, -w - ft.Height - 3));
                dc.Pop(); dc.Pop();
            }
        foreach (var s in ed.GhostStairs) DrawStair(dc, s);
        foreach (var l in ed.GhostLinks) DrawLink(dc, l, true);
        if (ed.Tool == PlanTool.Axis) DrawAxes(dc, ed, used);
        DrawAxisEnds(dc, ed); DrawUnderGhost(dc, ed);
        DrawDimTool(dc, ed); DrawTexts(dc, ed); DrawDimHit(dc);
        if (ed.Tool == PlanTool.Load) DrawLoads(dc, ed, used);
        if (ed.Tool == PlanTool.Found) DrawFound(dc, ed, used);
        if (ed.Tool == PlanTool.Ramp) DrawRamp(dc, ed, used);
        if (ed.Tool == PlanTool.Pool) DrawPool(dc, ed);
        foreach (var (a, b, s) in ed.GhostDims) DimLine(dc, ToPx(a), ToPx(b), s, Blue);
        if (ed.Measured is { } ms) DrawMeasure(dc, ms.Pts, ms.Closed, ms.Text, false);
        if (ed.Tool is PlanTool.Measure or PlanTool.Area && ed.Points.Count > 0) { var l = ed.Points.ToList(); if ((ed.Cursor - l[^1]).Len >= 1) l.Add(ed.Cursor); if (l.Count > 1) DrawMeasure(dc, l, ed.Tool == PlanTool.Area, PlanEditor.MeasureOf(l, ed.Tool == PlanTool.Area), true); }
        if (ed.GhostLine is { } gl) dc.DrawLine(new Pen(Br(Blue), 3), ToPx(gl.A), ToPx(gl.B));
        foreach (var q in ed.Points) dc.DrawRectangle(Br(Blue), null, Sq(ToPx(q), 3));

        // vija nga pika bazë, gjurma e ngjitjes
        var from = ed.Points.Count > 0 ? ed.Points[^1] : ed.Base;
        var cur = ToPx(ed.Cursor);
        if (from is { } f && _inside)
        {
            var a = ToPx(f);
            if (ed.Tool is not (PlanTool.Hole or PlanTool.Text or PlanTool.Dim) && !(ed.Tool == PlanTool.Slab && ed.SlabForm == SlabForm.Rect || ed.Tool == PlanTool.Line && ed.LineForm is LineForm.Rect or LineForm.Spline || ed.StairBoxNow || ed.StairHot is not null || ed.ArcOpen)) dc.DrawLine(Pn(Blue, 1, true), a, cur);
            if (ed.Tool == PlanTool.Rotate) dc.DrawEllipse(null, Pn(Blue, 1, true), a, 42, 42);
            // boshti i pasqyrimit nëpër gjithë planin
            if (ed.Tool == PlanTool.Mirror && ed.MirrorLine is { } ml) { var u = ml.Unit * 1e5; dc.DrawLine(Pn(Ui.Red, 1.2, true), ToPx(f - u), ToPx(f + u)); }
        }
        if (ed.TrackLine is { } tl) { dc.DrawLine(Pn(Snap, 1, true), ToPx(tl.From), ToPx(tl.To)); Cross(dc, ToPx(tl.From), 5, Pn(Snap, 1.4)); }

        // pikat e kapjes
        if (ed.One is { } one && !(ed.NodesOn && ed.Tool == PlanTool.Select) && ed.Tool is PlanTool.Select or PlanTool.Move or PlanTool.Copy or PlanTool.Stretch or PlanTool.Rotate or PlanTool.Array && ed.One is { } o1)
            foreach (var (at, kind, i) in ed.GripsOf(o1))
            {
                var p = ToPx(at); bool hot = ed.Base is { } bb && (bb - at).Len < 1 || ed.Base is null && kind == "lëviz" && !o1.Plate && i == ed.Grip;
                if (kind == "harku") { dc.DrawEllipse(hot ? Br(Ui.Red) : Br(Color.FromRgb(224, 140, 60)), Pn(Colors.White, 1), p, 5.5, 5.5); continue; }     // rrezja e harkut
                dc.DrawRectangle(hot ? Br(Ui.Red) : kind is "skaji" or "brinja" ? Br(Color.FromRgb(120, 180, 240)) : Br(Blue), Pn(Colors.White, 1), Sq(p, 4.5));
            }

        if (ed.OneDig is { } od && ed.Tool is PlanTool.Select or PlanTool.Move or PlanTool.Stretch && ed.OneDig is { } o4)
            foreach (var (at, kind, _) in PlanEditor.GripsOf(o4))
            {
                var p = ToPx(at); bool hot = ed.Base is { } bb && (bb - at).Len < 1;
                dc.DrawRectangle(hot ? Br(Ui.Red) : kind == "^kulmi" ? Br(Blue) : Br(Color.FromRgb(120, 180, 240)), Pn(Colors.White, 1), Sq(p, 4.5));
            }

        if (ed.OneLine is { } ol && ed.Tool is PlanTool.Select or PlanTool.Move or PlanTool.Copy or PlanTool.Stretch or PlanTool.Rotate or PlanTool.Array && ed.OneLine is { } o2)
            foreach (var (at, kind, _) in o2.Grips())
            {
                var p = ToPx(at); bool hot = ed.Base is { } bb && (bb - at).Len < 1;
                if (kind is "~harku" or "~rrezja") { dc.DrawEllipse(hot ? Br(Ui.Red) : Br(Color.FromRgb(224, 140, 60)), Pn(Colors.White, 1), p, 5.5, 5.5); continue; }
                dc.DrawRectangle(hot ? Br(Ui.Red) : kind == "~lëviz" ? Br(Color.FromRgb(120, 180, 240)) : Br(Blue), Pn(Colors.White, 1), Sq(p, 4.5));
            }

        // shkalla: cepat e nisjes (katrorë), skajet e krahëve (rrethi portokalli: këndi), skaji i sheshpushimit (thellësia)
        if (ed.Stair is { Spec: { } sp } && ed.Tool is PlanTool.Select or PlanTool.Move or PlanTool.Copy or PlanTool.Stretch or PlanTool.Rotate or PlanTool.Array && ed.Stair is { Spec: { } sq })
            foreach (var (at, kind, _) in ed.StairGrips(sq))
            {
                var p = ToPx(at); bool hot = (ed.StairHot ?? ed.Base) is { } bb && (bb - at).Len < 1;
                if (kind == "§krahu") { dc.DrawEllipse(hot ? Br(Ui.Red) : Br(Color.FromRgb(224, 140, 60)), Pn(Colors.White, 1), p, 6, 6); continue; }
                dc.DrawRectangle(hot ? Br(Ui.Red) : kind == "§pushimi" ? Br(Color.FromRgb(120, 180, 240)) : Br(Blue), Pn(Colors.White, 1), Sq(p, 4.5));
            }

        // pasojat pranë elementeve
        if (ed.Preview is { } pv)
            foreach (var x in PlanEffect.OnPlan(pv.Effects))
                if ((ed.Ghost.FirstOrDefault(g => g.Id == x.Id) ?? ed.Lv.Get(x.Id)) is { } el && !ed.Sel.Contains(x.Id))
                { var p = ToPx(el.C); Tag(dc, $"{x.Name} · {x.What} {x.Value}".TrimEnd(), new Point(p.X + 10, p.Y + 8), x.Impact switch { Impact.Bad => Ui.Red, Impact.Warn => Amber, _ => Blue }, used); }

        if (ed.Hit is { } hit && _inside) DrawSnap(dc, hit);
        if (_mode == Drag.Window)
        {
            bool cross = _mouse.X < _down.X;
            dc.DrawRectangle(Br(cross ? Snap : Blue, 0.10), Pn(cross ? Snap : Blue, 1, cross), new Rect(_down, _mouse));
        }
        if (_inside && Dyn && ed.Readout() is { } rd) DrawInput(dc, ed, rd, cur);
        DrawWhy(dc, ed);
    }

    /// <summary>Shkalla që po vizatohet: krahët me ngritjet, sheshpushimet, vija e ngjitjes me shigjetë dhe numri i ngritjeve.</summary>
    void DrawStair(DrawingContext dc, StairPlan.Layout s)
    {
        var fill = Br(Color.FromRgb(224, 140, 90), 0.28); var thin = Pn(Blue, 1); var way = new List<Point>();
        foreach (var l in s.Lands) dc.DrawGeometry(fill, Pn(Blue, 1.8), Shape(l.Poly, null));
        foreach (var (g, i) in s.Legs.Select((x, i) => (x, i)))
        {
            dc.DrawGeometry(fill, Pn(Blue, 1.8), Shape(g.Poly, null)); var n = g.Dir.Perp * (g.W / 2);
            for (int k = 0; k < g.N; k++) { var q = g.From + g.Dir * (g.G * k); dc.DrawLine(thin, ToPx(q - n), ToPx(q + n)); }
            if (i > 0 && i - 1 < s.Lands.Count) way.Add(ToPx(s.Lands[i - 1].Pivot)); way.Add(ToPx(g.From)); way.Add(ToPx(g.To));
            var ft = Ft($"{g.N}", 12, Br(Blue)); var m = ToPx(g.From + (g.To - g.From) * 0.5 + n * 0.5); dc.DrawRectangle(Br(Colors.White, 0.85), null, new Rect(m.X - ft.Width / 2 - 3, m.Y - ft.Height / 2, ft.Width + 6, ft.Height)); dc.DrawText(ft, new Point(m.X - ft.Width / 2, m.Y - ft.Height / 2));
        }
        var red = Pn(Ui.Red, 1.6); for (int i = 1; i < way.Count; i++) dc.DrawLine(red, way[i - 1], way[i]);
        if (way.Count > 1) { var u = way[^1] - way[^2]; if (u.Length > 1) { u.Normalize(); var w = new Vector(-u.Y, u.X); dc.DrawLine(red, way[^1], way[^1] - u * 9 + w * 4.5); dc.DrawLine(red, way[^1], way[^1] - u * 9 - w * 4.5); } dc.DrawEllipse(Br(Ui.Red), null, way[0], 3, 3); }
    }

    /// <summary>Modeli analitik mbi planin e zbehur: aksi (blu), lidhja e ngurtë (jeshile), nyja (e kuqe).</summary>
    void DrawLinks(DrawingContext dc, PlanEditor ed)
    {
        dc.DrawRectangle(Br(Colors.White, Veil), null, new Rect(0, 0, ActualWidth, ActualHeight)); var f = ed.Pull?.Floor ?? ed.Links();
        if (Net is { } net)
        {
            double k = _zoom / Sc; dc.PushTransform(new MatrixTransform(k, 0, 0, -k, _pan.X, _pan.Y)); dc.DrawGeometry(null, new Pen(Br(Color.FromRgb(95, 105, 118), 0.55), 0.8 / k), net.Mesh); dc.Pop();
        }
        foreach (var e in ed.Lv.Els.Where(e => !e.Below && e.Cat is Cat.Column or Cat.Wall)) dc.DrawGeometry(Br(Color.FromRgb(90, 90, 90), 0.10), Pn(Color.FromRgb(130, 130, 130), 1), Shape(e.Poly));
        foreach (var b in f.Bars) dc.DrawGeometry(null, Pn(Blue, b.Cat == Cat.Wall ? 3 : 2), Shape(b.Pts, null, true));
        foreach (var l in f.Links) if (l.Kind == Vk.Core.Analysis.LinkKind.Rigid) DrawLink(dc, l, false);
        if (!ed.NodesOn) foreach (var n in ed.Nodes().Where(n => n.Cat == Cat.Column)) dc.DrawEllipse(Br(Ui.Red), Pn(Colors.White, 1), ToPx(n.At), 4, 4);
        foreach (var l in f.Links) if (l.Kind != Vk.Core.Analysis.LinkKind.Rigid) DrawLink(dc, l, false);
        if (ed.NodesOn) DrawNodes(dc, ed);
        if (Net is not { Numbers.Count: > 0 } no) return; var all = no.Numbers.Select(x => (P: ToPx(x.At), x.Text, x.Color)).Where(x => x.P.X > 0 && x.P.Y > 0 && x.P.X < ActualWidth && x.P.Y < ActualHeight).ToList(); var used = new List<Rect>();
        foreach (var (p, text, c) in all.Take(900)) { var ft = Ft(text, 11, Br(c), true); var r = new Rect(p.X - ft.Width / 2 - 2, p.Y - ft.Height / 2, ft.Width + 4, ft.Height); if (used.Any(u => u.IntersectsWith(r))) continue; used.Add(r); dc.DrawRectangle(Br(Colors.White, 0.85), null, r); dc.DrawText(ft, new Point(r.X + 2, r.Y)); }
    }

    /// <summary>Rrjeta e modelit analitik te kati i hapur (koordinata të modelit) dhe numrat e elementeve si te MIDAS.</summary>
    public sealed record ModelNet(Geometry Mesh, IReadOnlyList<(P2 At, string Text, Color Color)> Numbers);
    ModelNet? _net;
    /// <summary>Sa zbehet plani fizik nën modelin analitik (0–1).</summary>
    public double Veil { get; set; } = 0.5;
    public ModelNet? Net { get => _net; set { _net = value; InvalidateVisual(); } }

    void DrawLink(DrawingContext dc, Vk.Core.Analysis.ALink l, bool live)
    {
        var n = ToPx(l.Node); var a = ToPx(l.Axis); var red = Br(Ui.Red); var kind = l.Kind;
        if (kind is Vk.Core.Analysis.LinkKind.Free or Vk.Core.Analysis.LinkKind.Open)
        {
            bool open = kind == Vk.Core.Analysis.LinkKind.Open; dc.DrawEllipse(Brushes.White, Pn(open ? Ui.Red : Blue, open ? 2.4 : 1.6), a, open ? 6 : 4, open ? 6 : 4);
            if (open && (live || _zoom > 2)) dc.DrawText(Ft("nuk lidhet", 11.5, red), new Point(a.X + 9, a.Y - 8)); return;
        }
        if (kind == Vk.Core.Analysis.LinkKind.Rigid)
        {
            var col = l.Ok ? Ui.Green : Ui.Red; dc.DrawLine(new Pen(Br(col), 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, n, a); dc.DrawEllipse(Br(Blue), Pn(Colors.White, 1), a, 3, 3);
            // zhvendosja në cm, kur ka vend; mbi bc/4 rreth i kuq rreth nyjës, që duket edhe në planin e plotë
            if (!l.Ok) dc.DrawEllipse(null, Pn(Ui.Red, 1.8), n, 10, 10);
            if ((a - n).Length > 16 || live || !l.Ok && _zoom > 2) { var ft = Ft($"e {Num.F(l.E.Len / 10, "0.#")}{(l.Ok ? "" : $" > {Num.F(l.Limit / 10, "0.#")}")}", 11.5, Br(col)); var m = new Point((a.X + n.X) / 2 + 7, (a.Y + n.Y) / 2 - ft.Height / 2); dc.DrawRectangle(Br(Colors.White, 0.85), null, new Rect(m.X - 2, m.Y, ft.Width + 4, ft.Height)); dc.DrawText(ft, m); }
        }
        else if (!l.Ok)
        {
            // pika analitike është te nyja, por trupat janë mbi bc/4 larg: rrethi dhe vlera e vërtetë mbeten
            dc.DrawEllipse(null, Pn(Ui.Red, 1.8), n, 10, 10); if (live || _zoom > 2) { var ft = Ft($"e {Num.F((l.Real ?? l.E.Len) / 10, "0.#")} > {Num.F(l.Limit / 10, "0.#")}", 11.5, red); dc.DrawRectangle(Br(Colors.White, 0.85), null, new Rect(n.X + 11, n.Y - ft.Height - 4, ft.Width + 4, ft.Height)); dc.DrawText(ft, new Point(n.X + 13, n.Y - ft.Height - 4)); }
        }
        dc.DrawEllipse(red, Pn(Colors.White, 1), n, 4, 4);
    }

    /// <summary>Vijat e vizatuara me dorë duken (shtresa "Vijat").</summary>
    public bool ShowLines { get; set; } = true;
    string? _lineHover; (string Id, int Side)? _digHover;
    static readonly Color LineInk = Color.FromRgb(140, 60, 160);
    void DrawLine(DrawingContext dc, PlanLine l, int mark)
    {
        var p = l.Pts(); if (p.Count < 2) return; var g = Shape(p, null, !l.Ring); var c = mark == 2 ? Blue : LineInk;
        if (mark == 2) dc.DrawGeometry(null, new Pen(Br(Blue, 0.22), 7), g);
        dc.DrawGeometry(null, Pn(c, mark == 0 ? 1.5 : 2.2, l.Dash), g);
    }

    /// <summary>Kuotë e vogël mbi ekran: vija me dy presje dhe teksti mbi të.</summary>
    void DimLine(DrawingContext dc, Point a, Point b, string s, Color c, double size = 11.5)
    {
        double len = (b - a).Length; if (len < 2) return; dc.DrawLine(Pn(c, 1), a, b);
        foreach (var q in new[] { a, b }) dc.DrawLine(Pn(c, 1.6), new Point(q.X - 3.5, q.Y + 3.5), new Point(q.X + 3.5, q.Y - 3.5));
        if (s.Length == 0) return; var ft = Ft(s, size, Br(c), size > 12); double ang = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI; if (ang >= 89.99) ang -= 180; if (ang < -90.01) ang += 180;
        dc.PushTransform(new TranslateTransform((a.X + b.X) / 2, (a.Y + b.Y) / 2)); dc.PushTransform(new RotateTransform(ang));
        dc.DrawRectangle(Br(Colors.White, 0.85), null, new Rect(-ft.Width / 2 - 2, -ft.Height - 2, ft.Width + 4, ft.Height)); dc.DrawText(ft, new Point(-ft.Width / 2, -ft.Height - 2)); dc.Pop(); dc.Pop();
    }

    /// <summary>Mjeti "Aks": aksi nën maus, i zgjedhuri, ai që po lëviz ose vizatohet dhe rrjeta që po plotësohet te paneli.</summary>
    void DrawAxes(DrawingContext dc, PlanEditor ed, List<Rect> used)
    {
        Geometry Way(IReadOnlyList<P2> l) => Shape(l, null, true);
        void Bubble(P2 at, P2 from, string name, Color c, bool fill)
        {
            var p = ToPx(at); var q = ToPx(from); var u = p - q; if (u.Length < 1) return; u.Normalize(); double r = Math.Max(12, 5 + name.Length * 4.2); var m = p + u * r; dc.DrawEllipse(Brushes.White, Pn(c, fill ? 2.6 : 1.5), m, r, r);
            var ft = Ft(name, 12.5, Br(c), true); dc.DrawText(ft, new Point(m.X - ft.Width / 2, m.Y - ft.Height / 2));
        }
        // rrathët te koka e çdo aksi dhe hapësirat në anën tjetër, me madhësi ekrani: lexohen edhe kur plani duket i tëri
        var ends = AxisEnds(ed); var sel = ed.SelGrid; bool moving = ed.GhostAxis.Count > 1 && ed.Points.Count == 0;
        foreach (var (g, hf) in ends) if (!(moving && g == sel)) Bubble(hf.Head, hf.Foot, g.Name, g == sel ? Blue : Ui.Ink, g == sel);
        foreach (var f in PlanGrids.Families(ed.S.Live, ed.AxisTower))
        {
            var ax = f.Axes.Where(ends.ContainsKey).ToList(); if (ax.Count < 2) continue; var head = (ends[ax[0]].Head - ends[ax[0]].Foot).Unit;
            // hapësirat dalin përballë rrathëve; kur aty është rrjeta tjetër (krahu i kthyer), te rrathët
            double foot = ax.Count(g => AxisInside(ed, g, ends[g].Foot)) * 2 > ax.Count ? ax.Min(g => ends[g].Head.Dot(head)) - 9 / _zoom * Sc : ax.Max(g => ends[g].Foot.Dot(head)) + 9 / _zoom * Sc;
            for (int i = 1; i < ax.Count; i++)
            {
                double at0 = f.At(ax[i - 1]), at1 = f.At(ax[i]); var a = f.N * at0 + head * foot; var b = f.N * at1 + head * foot; var pa = ToPx(a); var pb = ToPx(b);
                DimLine(dc, pa, pb, (pb - pa).Length > 34 ? Num.F(Math.Abs(at1 - at0) / 1000, "0.00") : "", Blue, 12.5);
            }
        }
        foreach (var g in ed.PreviewAxes) { var l = PlanEditor.AxisPts(g); dc.DrawGeometry(null, Pn(Blue, 1.2, true), Way(l)); Bubble(l[^1], l[^2], g.Name, Blue, false); }
        if (_axisHover is { } h && !ed.Busy && ed.S.Live.Grids.FirstOrDefault(g => g.Name == h.Name && g.Tower == h.Tower) is { } hg && hg != ed.SelGrid) dc.DrawGeometry(null, new Pen(Br(Blue, 0.35), 5), Way(PlanEditor.AxisPts(hg)));
        if (sel is not null && ed.GhostAxis.Count < 2) dc.DrawGeometry(null, Pn(Blue, 2), Way(ends.TryGetValue(sel, out var se) ? new[] { se.Foot, se.Head } : PlanEditor.AxisPts(sel)));
        if (ed.GhostAxis.Count < 2) return;
        IReadOnlyList<P2> k = ed.GhostAxis; if (moving && sel is not null && ends.TryGetValue(sel, out var was)) { var n = (was.Head - was.Foot).Unit.Perp; var by = n * ((k[0] + k[^1]) / 2 - (sel.A + sel.B) / 2).Dot(n); k = new[] { was.Foot + by, was.Head + by }; }
        dc.DrawGeometry(null, Pn(Blue, 2), Way(k)); if (ed.GhostAxisName.Length == 0) return;
        Bubble(k[^1], k[^2], ed.GhostAxisName, Blue, true); var e = ToPx(k[^1]); var w = e - ToPx(k[^2]); if (w.Length > 1) w.Normalize();
        Tag(dc, ed.Points.Count > 0 ? $"Aks i ri: {ed.GhostAxisName}" : $"Aksi {ed.GhostAxisName} · po lëvizet", new Point(e.X + w.X * 30 - 40 * Math.Abs(w.Y) + 4, Math.Max(4, e.Y + w.Y * 30 - 20)), Blue, used);
    }

    /// <summary>Skajet e çdo aksi të drejtë siç dalin në plan (mm reale): koka lart ose majtas, ku rri rrethi; te harqet fundi i harkut.</summary>
    Dictionary<Vk.Core.Grid, (P2 Head, P2 Foot)> AxisEnds(PlanEditor ed)
    {
        if (_axisEnds is { } was && was.Of == ed.S.Live) return was.Ends;
        var res = new Dictionary<Vk.Core.Grid, (P2, P2)>(); var lines = _items.OfType<Line>().Where(l => l.Layer == Layers.PlanGrid).Select(l => (A: l.A * Sc, B: l.B * Sc)).ToList();
        foreach (var g in ed.S.Live.Grids.Where(g => g.Tower == ed.AxisTower))
        {
            if (g.C is not null) { var l = PlanEditor.AxisPts(g); res[g] = (l[^1], l[^2]); continue; }
            var u = (g.B - g.A).Unit; var on = lines.Where(l => Math.Abs((l.A - g.A).Cross(u)) < 5 && Math.Abs((l.B - g.A).Cross(u)) < 5).ToList(); if (on.Count == 0) continue;
            if (Math.Abs(u.Y) >= Math.Abs(u.X) ? u.Y < 0 : u.X > 0) u = u * -1;
            var q = on.SelectMany(l => new[] { l.A, l.B }).ToList(); res[g] = (q.MaxBy(x => x.Dot(u)), q.MinBy(x => x.Dot(u)));
        }
        // rrethi rri në anën e lirë: kur koka bie brenda rrjetës tjetër, gjithë grupi kthehet
        foreach (var f in PlanGrids.Families(ed.S.Live, ed.AxisTower))
        {
            var ax = f.Axes.Where(res.ContainsKey).ToList();
            if (ax.Count(g => AxisInside(ed, g, res[g].Item1)) > ax.Count(g => AxisInside(ed, g, res[g].Item2))) foreach (var g in ax) res[g] = (res[g].Item2, res[g].Item1);
        }
        _axisEnds = (ed.S.Live, res); return res;
    }

    /// <summary>A bie pika brenda një rrjete tjetër (jo asaj të aksit).</summary>
    static bool AxisInside(PlanEditor ed, Vk.Core.Grid g, P2 q) => PlanAxes.Families(ed.S.Live.Grids.Where(x => x.Tower == ed.AxisTower)).Any(f => !f.Has(g) && f.Across.Count > 1 && f.Along.Count > 1
        && q.Dot(f.U) > f.Across.Min(a => a.At) && q.Dot(f.U) < f.Across.Max(a => a.At) && q.Dot(f.V) > f.Along.Min(a => a.At) && q.Dot(f.V) < f.Along.Max(a => a.At));
    (VkProject Of, Dictionary<Vk.Core.Grid, (P2, P2)> Ends)? _axisEnds;

    /// <summary>Matja: vijat me gjatësinë e secilës, sipërfaqja e ngjyrosur dhe shuma.</summary>
    void DrawMeasure(DrawingContext dc, IReadOnlyList<P2> pts, bool area, string text, bool live)
    {
        var c = Color.FromRgb(140, 60, 160); bool closed = area && pts.Count > 2;
        if (closed) dc.DrawGeometry(Br(c, 0.14), Pn(c, 1.6), Shape(pts));
        var used = new List<Rect>(); int n = pts.Count;
        for (int i = 1; i < n + (closed ? 1 : 0); i++) DimLine(dc, ToPx(pts[i - 1]), ToPx(pts[i % n]), Num.F((pts[i % n] - pts[i - 1]).Len / 1000, "0.00"), c);
        foreach (var q in pts) dc.DrawEllipse(Br(c), null, ToPx(q), 2.8, 2.8);
        if (live && !closed && n < 3) return;
        var at = closed ? ToPx(Geo.Inside(pts.ToList(), Geo.Centroid(pts.ToList())) ? Geo.Centroid(pts.ToList()) : pts[0]) : ToPx(pts[n - 1]);
        Tag(dc, text, new Point(at.X + (closed ? -40 : 14), at.Y + (closed ? -8 : 14)), c, used);
    }

    List<P2>? _opening;

    static Rect Sq(Point p, double r) => new(p.X - r, p.Y - r, 2 * r, 2 * r);
    static void Cross(DrawingContext dc, Point p, double r, Pen pen) { dc.DrawLine(pen, new Point(p.X - r, p.Y), new Point(p.X + r, p.Y)); dc.DrawLine(pen, new Point(p.X, p.Y - r), new Point(p.X, p.Y + r)); }

    void DrawResult(DrawingContext dc, PlanEditor ed, ResultView rv, List<Rect> used)
    {
        dc.DrawRectangle(Br(Colors.White, 0.6), null, new Rect(0, 0, ActualWidth, ActualHeight)); var els = ed.Lv.Els.Where(e => !e.Below).OrderBy(e => e.Plate ? 0 : e.Cat == Cat.Beam ? 1 : 2).ToList();
        foreach (var e in els) { if (rv.Tint(e.Id) is not { } c) continue; dc.DrawGeometry(Br(c, c.A / 255.0), Pn(Color.FromRgb((byte)(c.R * 0.72), (byte)(c.G * 0.72), (byte)(c.B * 0.72)), 1), Shape(e.Poly, e.Holes)); }
        foreach (var (pts, c) in rv.Areas) dc.DrawGeometry(Br(c, 0.28), Pn(c, 1.2), Shape(pts));
        foreach (var e in els) if (rv.Along?.Invoke(e.Id) is { Length: > 0 } ways) Along(dc, e, ways, ed.Sel.Contains(e.Id), used);
        foreach (var e in els) if (rv.Tag(e.Id) is { Length: > 0 } t) { var p = ToPx(e.C); Tag(dc, t, new Point(p.X + 8, p.Y - 24), rv.Tint(e.Id) is { A: 255 } c && c != Colors.White ? Color.FromRgb((byte)(c.R * 0.8), (byte)(c.G * 0.8), (byte)(c.B * 0.8)) : Ui.Sub, used); }
    }

    /// <summary>Vlerë paralele me traun, në mes të tij; kur nuk nxë asnjë mënyrë nuk shkruhet, përveç te elementi i zgjedhur.</summary>
    void Along(DrawingContext dc, PlanEl e, string[] ways, bool on, List<Rect> used)
    {
        Point a = ToPx(e.A), b = ToPx(e.B); var v = b - a; double len = v.Length, ang = Math.Atan2(v.Y, v.X) * 180 / Math.PI; if (ang > 90.5) ang -= 180; else if (ang <= -89.5) ang += 180;
        double size = on ? 13 : 11.5; FormattedText? ft = null; foreach (var w in ways) { var x = Ft(w, size, Br(Ui.Ink), true); if (x.Width + 10 <= len * 0.8 || on) { ft = x; break; } } if (ft is null) return;
        var m = a + v / 2; var r = new Rect(-ft.Width / 2 - 4, -ft.Height / 2 - 1, ft.Width + 8, ft.Height + 2); var box = Rect.Transform(r, Turn(Matrix.Identity, ang, m)); if (!on && used.Any(u => u.IntersectsWith(box))) return; used.Add(box);
        dc.PushTransform(new TranslateTransform(m.X, m.Y)); dc.PushTransform(new RotateTransform(ang)); dc.DrawRoundedRectangle(Br(Colors.White, 0.92), on ? Pn(Blue, 1.2) : null, r, 3, 3); dc.DrawText(ft, new Point(-ft.Width / 2, -ft.Height / 2)); dc.Pop(); dc.Pop();
    }
    static Matrix Turn(Matrix k, double deg, Point at) { k.Rotate(deg); k.Translate(at.X, at.Y); return k; }

    void DrawCheck(DrawingContext dc, PlanEditor ed, IReadOnlyDictionary<string, (Status S, string Why)> ck, List<Rect> used)
    {
        foreach (var e in ed.Lv.Els.Where(e => !e.Below).OrderBy(e => e.Plate ? 0 : e.Cat == Cat.Beam ? 1 : 2))
        {
            if (!ck.TryGetValue(e.Id, out var c)) continue;
            var col = Ui.Of(c.S);
            if (e.Plate && c.S == Status.Ok) continue;   // soletat që kalojnë mbeten si në plan
            dc.DrawGeometry(Br(col, e.Plate ? 0.18 : e.Cat == Cat.Column ? 0.85 : 0.45), Pn(col, 1), Shape(e.Poly, e.Holes));
        }
        foreach (var e in ed.Lv.Els.Where(e => !e.Below && ck.TryGetValue(e.Id, out var c) && c.S == Status.Fail))
        { var p = ToPx(e.C); Tag(dc, ed.S.Name(e.E) + " ✗", new Point(p.X + 8, p.Y - 24), Ui.Red, used); }
    }

    void DrawNotes(DrawingContext dc)
    {
        Geometry R(string n)
        {
            var q = _pick.Outline(n, 3 / _zoom).Select(p => new Point(_pan.X + p.X * _zoom, _pan.Y - p.Y * _zoom)).ToList(); var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(q[0], true, true); c.PolyLineTo(q.Skip(1).ToList(), true, false); }
            g.Freeze(); return g;
        }
        if (_noteHover is not null && !_notes.Contains(_noteHover) && _pick.Has(_noteHover)) dc.DrawGeometry(null, Pn(Blue, 1, true), R(_noteHover));
        // e para (referenca e rreshtimit) me vijë më të trashë
        foreach (var n in _notes.Where(_pick.Has)) dc.DrawGeometry(Br(Blue, 0.08), Pn(Blue, n == Note && _notes.Count > 1 ? 2.6 : 1.4), R(n));
        if (_mode == Drag.NoteWindow && _moved)
        {
            bool cross = _mouse.X < _down.X; var c = cross ? Color.FromRgb(46, 140, 74) : Blue;
            dc.DrawRectangle(Br(c, 0.10), Pn(c, 1, cross), new Rect(_down, _mouse)); return;
        }
        if (_mode == Drag.NoteTurn && _moved)
        {
            Ghost(dc, _notes.Where(_pick.CanTurn).SelectMany(n => _pick.Turned(n, _noteDeg)));
            Hint(dc, $"{Num.F(_noteDeg, "0.#")}°"); return;
        }
        if (Handle() is { } h && _mode != Drag.Note)
        {
            var u = h.At - h.C; u.Normalize(); dc.DrawLine(Pn(Blue, 1), h.At - u * 21, h.At); dc.DrawEllipse(Brushes.White, Pn(Blue, 1.8), h.At, 6, 6);
            dc.DrawEllipse(Br(Blue), null, h.At, 2, 2);
        }
        if (_mode != Drag.Note || !_moved) return;
        Ghost(dc, _notes.SelectMany(n => _pick.Moved(n, _noteDrag)));
        Hint(dc, $"{Num.F(_noteDrag.X, "0.#")}; {Num.F(_noteDrag.Y, "0.#")} mm");
    }

    void Ghost(DrawingContext dc, IEnumerable<Prim> items)
    {
        dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X, _pan.Y)); dc.PushOpacity(0.75);
        SheetPainter.Paint(dc, items.ToList(), MinW);
        dc.Pop(); dc.Pop();
    }

    void Hint(DrawingContext dc, string s) => dc.DrawText(Ft(s, 11.5, Br(Blue)), new Point(_mouse.X + 14, _mouse.Y + 12));

    /// <summary>Doreza e rrotullimit e etiketës së zgjedhur: mbi shkrimin, në drejtimin e tij.</summary>
    (Point C, Point At)? Handle()
    {
        if (Note is not { } n || !_pick.CanTurn(n)) return null;
        var (c, rot) = _pick.Pose(n); var up = new P2(0, 1).Rot(rot * Math.PI / 180);
        double r = _pick.Outline(n).Max(p => (p - c).Dot(up)) + 24 / _zoom; var q = c + up * r;
        return (new Point(_pan.X + c.X * _zoom, _pan.Y - c.Y * _zoom), new Point(_pan.X + q.X * _zoom, _pan.Y - q.Y * _zoom));
    }

    /// <summary>Këndi i shkrimit kur doreza është te mausi: ngjitet te 0°, 45°, 90° dhe drejtimi i elementit; Shift = i lirë.</summary>
    double DegAt(Point p)
    {
        var (c, _) = _pick.Pose(Note!); var q = ToPaper(p) - c;
        double a = PlanNotePick.Upright(Math.Atan2(q.Y, q.X) * 180 / Math.PI - 90);
        if (Shift) return Math.Round(a, 1);
        var at = new List<double> { 0, 45, -45, 90, -90 };
        if (_pick.Info.TryGetValue(Note!, out var i) && i.Dir is { } d) { double e = PlanNotePick.Upright(Math.Atan2(d.Y, d.X) * 180 / Math.PI); at.Add(e); at.Add(PlanNotePick.Upright(e + 90)); }
        double near = at.MinBy(x => Math.Abs(x - a)); return Math.Abs(near - a) <= 4 ? PlanNotePick.Upright(Math.Round(near, 2)) : Math.Round(a);
    }

    void DrawSnap(DrawingContext dc, SnapHit h)
    {
        var p = ToPx(h.At); var pen = Pn(Snap, 2);
        if (h.A is { } a && h.B is { } b) dc.DrawLine(Pn(Snap, 1, true), ToPx(a), ToPx(b));
        switch (h.Mode)
        {
            case SnapMode.End: dc.DrawRectangle(null, pen, Sq(p, 6)); break;
            case SnapMode.Center: dc.DrawEllipse(null, pen, p, 7, 7); break;
            case SnapMode.Mid: dc.DrawGeometry(null, pen, Tri(p, 7)); break;
            case SnapMode.Cross: dc.DrawLine(pen, new Point(p.X - 6, p.Y - 6), new Point(p.X + 6, p.Y + 6)); dc.DrawLine(pen, new Point(p.X - 6, p.Y + 6), new Point(p.X + 6, p.Y - 6)); break;
            case SnapMode.Perp: dc.DrawLine(pen, new Point(p.X - 6, p.Y - 6), new Point(p.X - 6, p.Y + 6)); dc.DrawLine(pen, new Point(p.X - 6, p.Y + 6), new Point(p.X + 6, p.Y + 6)); break;
            default: dc.DrawEllipse(Br(Snap), null, p, 3.5, 3.5); break;
        }
        dc.DrawText(Ft(h.Label.Length > 0 ? h.Label : PlanSnap.Name(h.Mode), 11, Br(Snap)), new Point(p.X + 11, p.Y + 6));
    }
    static Geometry Tri(Point p, double r)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(new Point(p.X, p.Y - r), false, true); c.PolyLineTo(new[] { new Point(p.X + r, p.Y + r * 0.8), new Point(p.X - r, p.Y + r * 0.8) }, true, true); }
        g.Freeze(); return g;
    }

    /// <summary>Kutia pranë mausit: distanca në cm (ajo që shkruhet) dhe këndi, si Dynamic Input i AutoCAD-it.</summary>
    void DrawInput(DrawingContext dc, PlanEditor ed, (string A, string B) rd, Point at)
    {
        string t = ed.Typed; int cut = t.IndexOfAny(new[] { '<', ';' });
        bool second = cut >= 0;
        string a = t.Length == 0 ? rd.A : second ? t[..cut] : t, b = second ? t[(cut + 1)..] : rd.B;
        double x = at.X + 18, y = at.Y - 40;
        double w = (rd.B.Length > 0 ? 160 : 90); if (x + w > ActualWidth) x = at.X - w - 12; if (y < 4) y = at.Y + 26;
        void Field(string s, string unit, bool on, bool typed)
        {
            var ft = Ft(s + (on && typed ? "|" : ""), 14, on ? Br(Blue) : Br(Ui.Ink));
            double fw = Math.Max(52, ft.Width + 14);
            dc.DrawRoundedRectangle(Brushes.White, Pn(on ? Blue : Color.FromRgb(150, 150, 150), on ? 2 : 1), new Rect(x, y, fw, 24), 3, 3);
            dc.DrawText(ft, new Point(x + 6, y + 2));
            x += fw + 4;
            if (unit.Length > 0) { var u = Ft(unit, 12, Br(Blue)); dc.DrawText(u, new Point(x, y + 4)); x += u.Width + 8; }
        }
        bool rot = ed.TypesDegrees;
        Field(a, rot ? (t.Length > 0 ? "°" : "") : "cm", !second, t.Length > 0);
        if (rd.B.Length > 0) Field(b, ed.Tool == PlanTool.Hole || ed.StairBoxNow ? "cm" : "", second, true);
    }

    // ================================================================= mausi

    bool Shift => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
    bool Ctrl => (Keyboard.Modifiers & ModifierKeys.Control) != 0;

    protected override void OnMouseWheel(MouseWheelEventArgs e) { ZoomAt(e.GetPosition(this), Math.Pow(1.18, e.Delta / 120.0)); Track(); e.Handled = true; }
    protected override void OnMouseEnter(MouseEventArgs e) { _inside = true; InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { _inside = false; _hover = _noteHover = null; InvalidateVisual(); }

    void Track() { if (Ed is not null && !NotesMode && (Ed.Busy || Ed.Tool != PlanTool.Select)) Ed.Move(ToModel(_mouse), Tol, Shift, Ctrl); }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var p = _mouse = e.GetPosition(this);
        _down = p; _panAtDown = _pan; _moved = false; _rightPan = e.ChangedButton == MouseButton.Right;
        e.Handled = true;
        if (e.ChangedButton == MouseButton.Middle && e.ClickCount == 2) { Fit(); return; }
        if (e.ChangedButton is MouseButton.Middle or MouseButton.Right) { _mode = Drag.Pan; CaptureMouse(); return; }
        if (e.ChangedButton != MouseButton.Left || Ed is not { } ed) return;
        if (CropDown(p)) return;
        var q = ToModel(p);
        if (NotesMode)
        {
            _noteDrag = default; CaptureMouse(); if (PartUnder(p) == PlanPart && PartDown(p)) return;
            if (Handle() is { } g && (g.At - p).Length <= 10) { _mode = Drag.NoteTurn; _noteDeg = _pick.Pose(Note!).Rot; return; }
            var hit = _pick.At(ToPaper(p), 4 / _zoom); _keep = false;
            if (hit is null) { if (!PartDown(p)) _mode = Drag.NoteWindow; return; }          // klik ose dritare: vendoset te lëshimi
            _mode = Drag.Note;
            if (Shift || Ctrl) { var own = Bundled(new[] { hit }); if (_notes.Contains(hit)) { _notes.RemoveAll(own.Contains); _mode = Drag.None; } else _notes.AddRange(own.Except(_notes).ToList()); }
            else if (_notes.Contains(hit)) { _keep = _notes.Count > 1; var hd = _dimHit; HitDim(p); InvalidateVisual(); if (_dimHit != hd) NotePicked?.Invoke(); return; }     // zvarritet gjithë grupi; klik pa lëvizje = vetëm kjo
            else { _notes.Clear(); _notes.AddRange(Bundled(new[] { hit })); }
            HitDim(p);
            NotePicked?.Invoke(); InvalidateVisual(); return;
        }
        if (ed.CutsMode)
        {
            // vija kapet edhe me zvarritje; në vend bosh plani zhvendoset
            if (!ed.Busy && ed.Tool == PlanTool.Select && !ed.CutGrabs(q, Tol)) { _mode = Drag.Pan; CaptureMouse(); return; }
            bool pick = !ed.Busy && ed.Tool == PlanTool.Select; ed.Click(q, Tol, Shift, Ctrl); _cutLine = false; if (pick && !ed.Busy) { ed.GrabCut(q, Tol); _cutLine = true; } _mode = ed.Busy ? Drag.Press : Drag.None; if (_mode == Drag.Press) CaptureMouse(); return;
        }
        if (!(ed.Tool == PlanTool.Select && !ed.Busy && ed.Sel.Count > 0 && ed.OnGrip(q, Tol)) && TextDown(ed, p, Shift || Ctrl, e.ClickCount)) return;
        if (e.ClickCount == 2 && ed.Tool == PlanTool.Select && !ed.Busy && ed.One is { } o && ed.Under(q, Tol * 0.4).Any(x => x.Id == o.Id)) { _mode = Drag.None; Opened?.Invoke(o); return; }
        if (e.ClickCount == 2 && ed.Tool == PlanTool.Select && !ed.Busy && ed.Lv.OpeningAt(q) is { } od && (ed.SelOpening is { } was && (was.At - od.At).Len < 1 || ed.One?.Id == od.El.Id)) { _mode = Drag.None; if (ed.SelectOpening(q)) ed.AskOpening(); return; }
        if (AxisDown(ed, p, Shift || Ctrl)) return;
        if (!Shift && !Ctrl && ed.NodeAt(q, Tol) is { } nd) { _node = nd; _mode = Drag.Node; CaptureMouse(); return; }
        bool grip = ed.Tool == PlanTool.Select && !ed.Busy && !Shift && ed.OnGrip(q, Tol);
        if ((ed.Tool == PlanTool.Select || ed.Tool == PlanTool.Load && ed.LoadMode == LoadMode.Field || ed.Tool == PlanTool.Found && ed.FoundMode is not (FoundMode.Raft or FoundMode.Ties or FoundMode.PileGrid or FoundMode.Pit)) && !ed.Busy && !grip) { _mode = Drag.Window; CaptureMouse(); return; }   // klik ose dritare: vendoset te lëshimi
        int before = ed.S.Version; ed.Click(q, Tol, Shift, Ctrl); if (ed.S.Version == before && ed.Message.Length > 0) { _why = ed.Message; _whyAt = p; InvalidateVisual(); }
        _mode = ed.Busy ? Drag.Press : Drag.None;   // edhe zvarritja punon: lëshimi është pika e dytë
        if (_mode == Drag.Press) CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = _mouse = e.GetPosition(this); _inside = true;
        if (!_moved && (p - _down).Length > 5) _moved = _mode != Drag.None;
        switch (_mode)
        {
            case Drag.Pan: if (_moved) { _whole = false; _pan = _panAtDown + (p - _down); RequestRender(); InvalidateVisual(); } return;
            case Drag.Window: InvalidateVisual(); return;
            case Drag.Note:
            {
                var d = (p - _down) / _zoom; var v = new P2(Math.Round(d.X * 2) / 2, Math.Round(-d.Y * 2) / 2);
                if (Shift) v = Math.Abs(v.X) > Math.Abs(v.Y) ? new P2(v.X, 0) : new P2(0, v.Y);
                _noteDrag = _notes.Count == 1 ? _pick.Allowed(_notes[0], v) : v;
                InvalidateVisual(); return;
            }
            case Drag.NoteWindow or Drag.TextTip: InvalidateVisual(); return;
            case Drag.AxisEnd: if (_moved) AxisDrag(p); return;
            case Drag.Part: if (_moved) PartDrag(p); InvalidateVisual(); return;
            case Drag.Crop: if (_moved) CropDrag(p); return;
            case Drag.Node: if (_moved) NodeDrag(p); return;
            case Drag.NoteTurn: if (_moved && Note is not null) _noteDeg = DegAt(p); InvalidateVisual(); return;
        }
        if (Ed is not { } ed) return;
        if (_crop is not null) { Cursor = CropCursor(p); Moved?.Invoke(); return; }
        if (ed.CutsMode)
        {
            bool grab = ed.CutGrabs(ToModel(p), Tol); Cursor = ed.Busy || ed.Tool == PlanTool.Cut ? Cursors.Cross : grab ? Cursors.SizeAll : null; _hover = null; if (ed.Busy || ed.Tool == PlanTool.Cut) ed.Move(ToModel(p), Tol, Shift, Ctrl); else SetCutHover(ed, p); Moved?.Invoke(); return;
        }
        if (NotesMode)
        {
            var n = _pick.At(ToPaper(p), 4 / _zoom); var part = PartUnder(p); if (part == PlanPart) n = null; else if (n is not null) part = null;
            bool turn = Handle() is { } g && (g.At - p).Length <= 10; Cursor = turn ? Cursors.Hand : n is null && part is null ? null : Cursors.SizeAll;
            if (n != _noteHover || part != _partHover) { _noteHover = n; _partHover = part; InvalidateVisual(); }
        }
        else
        {
            Cursor = (ed.Tool == PlanTool.Select || ed.Tool == PlanTool.Load && ed.LoadMode == LoadMode.Field) && !ed.Busy ? null : ed.Tool == PlanTool.Axis && _axisHover is not null && !ed.Busy ? Cursors.SizeAll : Cursors.Cross;
            if (ed.Busy || ed.Tool != PlanTool.Select) { ed.Move(ToModel(p), Tol, Shift, Ctrl); if (!ed.Busy) SetHover(ed, p); else _hover = null; }
            else SetHover(ed, p);
            if (AxisCursor(ed, p) is { } ac) Cursor = ac; if (TextCursor(ed, p) is { } tc) Cursor = tc; if (NodeCursor(ed, p) is { } nc) Cursor = nc;
        }
        Moved?.Invoke();
    }

    void SetHover(PlanEditor ed, Point p)
    {
        var dm = ed.Tool == PlanTool.Dim ? ed.DimUnder(ToModel(p), Tol) : null; if (dm is not null && ed.DimEls.Count > 0 && ed.Lv.Get(dm) is { Plate: true }) dm = null; if (dm != _dimHover) { _dimHover = dm; InvalidateVisual(); }
        (string, string)? ax = ed.Tool == PlanTool.Axis && ed.GridAt(ToModel(p), Tol) is { } gr ? (gr.Name, gr.Tower) : null; if (ax != _axisHover) { _axisHover = ax; InvalidateVisual(); }
        var h = PlanEditor.Edits(ed.Tool) ? ed.Under(ToModel(p), Tol * 0.4).FirstOrDefault()?.Id : null;
        List<P2>? op = ed.Tool is PlanTool.Select or PlanTool.Move && (h is null || ed.Lv.Get(h)?.Cat == Cat.Wall) && ed.Lv.OpeningAt(ToModel(p)) is { } x ? PlanOpenings.Band(x.El.E, x.El.E.Openings[x.Index].Offset, x.El.E.Openings[x.Index].Offset + x.El.E.Openings[x.Index].Width) : null;
        if (op is not null) h = null;
        string? ln = ShowLines && PlanEditor.Edits(ed.Tool) ? ed.Lines.Select(l => (l.Id, D: l.Dist(ToModel(p)))).Where(x => x.D <= Tol * 0.4).OrderBy(x => x.D).Select(x => x.Id).FirstOrDefault() : null;
        if (ln is not null) { h = null; op = null; }
        if (ln != _lineHover) { _lineHover = ln; InvalidateVisual(); }
        var dg = ln is null && op is null && ed.Tool == PlanTool.Select && !ed.Busy && (h is null || ed.Lv.Get(h) is { Plate: true }) ? ed.DigAt(ToModel(p), Tol * 0.8) : null;
        if (dg is not null) h = null; if (dg != _digHover) { _digHover = dg; InvalidateVisual(); }
        if (h != _hover || op is null != _opening is null || op is not null && (op[0] - _opening![0]).Len > 1) { _hover = h; _opening = op; InvalidateVisual(); }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        var p = _mouse = e.GetPosition(this); var mode = _mode; _mode = Drag.None;
        if (IsMouseCaptured) ReleaseMouseCapture();
        e.Handled = true;
        if (Ed is not { } ed) return;
        switch (mode)
        {
            case Drag.Pan:
                if (_moved || !_rightPan || e.ChangedButton != MouseButton.Right) break;
                if (_crop is not null) break;
                if (ed.CutsMode) { if (ed.Busy && ed.Tool == PlanTool.Cut && ed.Points.Count > 1) ed.Key("Enter"); else if (ed.Busy) ed.Key("Escape"); else if (ed.Tool != PlanTool.Select) ed.SetTool(PlanTool.Select); break; }
                if (NotesMode) { var at = _pick.At(ToPaper(p), 4 / _zoom); if (at is null || !_notes.Contains(at)) PickNote(at); MenuAsked?.Invoke(null); break; }
                // e djathta gjatë një veprimi: soleta mbyllet, të tjerat anulohen
                if (ed.Busy) { if (!((ed.Tool == PlanTool.Slab && ed.Points.Count > 2 || ed.Tool is PlanTool.Measure or PlanTool.Area || ed.Tool == PlanTool.Line && ed.LineForm is LineForm.Line or LineForm.Poly or LineForm.Spline && ed.Points.Count > 1) && ed.Key("Enter"))) ed.Key("Escape"); break; }
                if (ed.Tool != PlanTool.Select) { ed.SetTool(PlanTool.Select); break; }
                if (ShowLines && _lineHover is { } lh) { if (!ed.SelLines.Contains(lh)) ed.SelectLines(new[] { lh }); MenuAsked?.Invoke(null); break; }
                if (TextUnder(ed, p) is { } tx) { if (!_notes.Contains(tx)) { if (ed.Sel.Count > 0) ed.Select(Array.Empty<string>()); PickNote(tx); } MenuAsked?.Invoke(null); break; }
                var under = ed.Under(ToModel(p), Tol * 0.4).FirstOrDefault();
                if (under is not null && !ed.Sel.Contains(under.Id) && !ed.SelectStair(under.Id)) ed.Select(new[] { under.Id });
                MenuAsked?.Invoke(under);
                break;
            case Drag.Window:
                if (_moved) { ed.Window(ToModel(_down), ToModel(p), Shift || Ctrl); if (_axSel.Count > 0) PickAxes(Array.Empty<string>()); break; }
                var line = AxisLine(ed, p); bool more = Shift || Ctrl; var had = _axSel.ToList(); ed.Click(ToModel(p), Tol, Shift, Ctrl);
                if (line is { } ln) PickAxes(!more ? new[] { ln.Key } : had.Contains(ln.Key) ? had.Where(k => k != ln.Key).ToList() : had.Append(ln.Key).ToList()); else if (had.Count > 0 && !more) PickAxes(Array.Empty<string>());
                break;
            case Drag.Press when _cutLine && !_moved: ed.Key("Escape"); break;     // klik mbi vijë: vetëm zgjidhet
            case Drag.Press:
                if (_moved && ed.Busy && ed.Tool is not (PlanTool.Slab or PlanTool.Measure or PlanTool.Area or PlanTool.Line)) ed.Click(ToModel(p), Tol, Shift, Ctrl);
                break;
            case Drag.Note:
                if (_moved && _notes.Count > 0 && _noteDrag.Len >= 0.5) NotesMoved?.Invoke(_notes.ToList(), _noteDrag);
                else if (!_moved && _keep) PickNotes(_pick.At(ToPaper(p), 4 / _zoom) is { } only ? Bundled(new[] { only }) : new List<string>());
                break;
            case Drag.AxisEnd: AxisUp(); break;
            case Drag.Part: if (!_moved && _notes.Count > 0) PickNotes(Array.Empty<string>()); PartUp(); break;
            case Drag.Node: NodeUp(ed); break;
            case Drag.TextTip: TextUp(p); break;
            case Drag.NoteTurn:
                if (_moved && Note is not null) NotesTurned?.Invoke(_notes.Where(_pick.CanTurn).ToList(), _noteDeg);
                break;
            case Drag.NoteWindow:
            {
                if (!_moved && _paper is { } pp && pp.Others.FirstOrDefault(x => x.Box.Contains(ToPaper(p))) is { Floor: { } other }) { OtherPicked?.Invoke(other); break; }
                var (q0, q1) = (ToPaper(_down), ToPaper(p)); var w = Box.Empty; w.Add(q0); w.Add(q1);
                var got = _moved ? _pick.InWindow(w, p.X < _down.X) : new List<string>();
                PickNotes(Bundled(Shift || Ctrl ? _notes.Concat(got) : got));
                break;
            }
        }
        InvalidateVisual();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e) { if (_mode != Drag.None && Mouse.LeftButton == MouseButtonState.Released && Mouse.RightButton == MouseButtonState.Released && Mouse.MiddleButton == MouseButtonState.Released) { _mode = Drag.None; InvalidateVisual(); } }
}
