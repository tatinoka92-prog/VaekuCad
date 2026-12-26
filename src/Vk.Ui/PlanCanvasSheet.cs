using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Fleta K-SP në të njëjtën pamje ku punohet plani: letra me kornizën, titullin dhe legjendën poshtë, plani i katit sipër, me etiketat dhe
/// kuotat që kapen. Doreza sipër majtas e lëviz planin në letër, legjenda dhe çelësi zvarriten vetë; "Prit pamjen" zgjedh pjesën që duket.
/// </summary>
public sealed partial class PlanCanvas
{
    PlanPaper? _paper; readonly Dictionary<double, DrawingGroup> _ground = new();
    /// <summary>Fleta që shihet; null = plani i zakonshëm.</summary>
    public PlanPaper? Paper => _paper;
    /// <summary>Shkalla e pamjes 1:n.</summary>
    public int Scale => (int)Sc;

    /// <summary>Fleta me planin e katit; <paramref name="fit"/> = e tëra në ekran.</summary>
    public void ShowPaper(PlanPaper? paper, IReadOnlyList<Prim> items, PlanNotePick pick, int sc, DrawingGroup? warm, DrawingGroup? ground, double warmW, bool fit, AxisPick? axes = null)
    {
        bool whole = _whole, first = _paper is null != paper is null; _ground.Clear(); if (ground is not null) _ground[warmW] = ground; _paper = paper; _partHover = null;
        SetScale(sc); if (paper is not null) _crop = null; Show(items, pick, warm, warmW, fit || first || whole, axes);
    }

    /// <summary>Vendi dhe zmadhimi i pamjes, që plani të kthehet aty ku ishte pas fletës; null = ende pa u vizatuar.</summary>
    public (double Zoom, Point Pan, bool Whole)? Eye
    {
        get => _fitted ? (_zoom, _pan, _whole) : null;
        set { if (value is not { } e) return; if (e.Whole) { Fit(); return; } (_zoom, _pan, _whole) = (e.Zoom, e.Pan, false); _fitted = true; RenderNow(); }
    }

    void SetScale(int sc)
    {
        if (Math.Abs(sc - Sc) < 0.5) return; double k = Sc / sc; Sc = sc; if (Ed is not null) Ed.Scale = sc;
        // i njëjti vend i ndërtesës mbetet në mes, me të njëjtën madhësi në ekran
        if (_fitted) { _zoom = Math.Clamp(_zoom / k, 0.05, 60); _bmp = null; }
    }

    /// <summary>Gropat e gërmimit vizatohen vetëm te plani 1:100.</summary>
    bool Digs => _paper is null && _crop is null && Scale == 100;

    static readonly Color Desk = Color.FromRgb(226, 228, 231);
    Rect PxBox(Box b) => new(new Point(_pan.X + b.MinX * _zoom, _pan.Y - b.MaxY * _zoom), new Point(_pan.X + b.MaxX * _zoom, _pan.Y - b.MinY * _zoom));

    void DrawPage(DrawingContext dc)
    {
        if (_paper is not { } pp) return; var r = PxBox(pp.Page); dc.DrawRectangle(Br(Desk), null, new Rect(0, 0, ActualWidth, ActualHeight));
        dc.DrawRectangle(Br(Color.FromRgb(120, 124, 130), 0.35), null, new Rect(r.X + 3, r.Y + 3, r.Width, r.Height)); dc.DrawRectangle(Brushes.White, null, r);
    }

    // ================================================================= plani, legjenda dhe çelësi në letër

    public const string PlanPart = "plani";
    /// <summary>Një pjesë e fletës u zvarrit: "plani", "legjenda" ose "çelësi" dhe zhvendosja (mm letre).</summary>
    public event Action<string, P2>? PartMoved;
    /// <summary>Klik mbi planin tjetër të së njëjtës fletë.</summary>
    public event Action<PlanSheet.Floor>? OtherPicked;
    string? _partHover, _part; P2 _partBy;

    /// <summary>Doreza që lëviz planin në letër: te cepi sipër majtas i tij.</summary>
    Point? PlanGrip() { if (_paper is not { } pp || !NotesMode || _notes.Count > 0) return null; var r = PxBox(pp.View); return new Point(Math.Clamp(r.X, 16, Math.Max(16, ActualWidth - 16)), Math.Clamp(r.Y, 16, Math.Max(16, ActualHeight - 16))); }

    string? PartUnder(Point p) => _paper is not { } pp || !NotesMode ? null : PlanGrip() is { } g && (g - p).Length <= 13 ? PlanPart : pp.PartAt(ToPaper(p));

    /// <summary>Nis zvarritjen e një pjese të fletës; false = aty nuk ka pjesë.</summary>
    bool PartDown(Point p) { if (PartUnder(p) is not { } k) return false; _part = k; _partBy = default; _mode = Drag.Part; return true; }

    void PartDrag(Point p) { var d = (p - _down) / _zoom; var v = new P2(Math.Round(d.X), Math.Round(-d.Y)); if (Shift) v = Math.Abs(v.X) > Math.Abs(v.Y) ? new P2(v.X, 0) : new P2(0, v.Y); _partBy = v; }

    void PartUp() { var (k, v) = (_part, _partBy); _part = null; _partBy = default; if (k is not null && _moved && v.Len >= 0.5) PartMoved?.Invoke(k, v); }

    void DrawParts(DrawingContext dc)
    {
        if (_paper is not { } pp || !NotesMode) return; Box Of(string k) => k == PlanPart ? pp.View : pp.Parts.FirstOrDefault(x => x.Name == k).Box;
        if (_mode == Drag.Part && _part is { } on && _moved)
        {
            var b = Of(on); var to = new Box(b.MinX + _partBy.X, b.MinY + _partBy.Y, b.MaxX + _partBy.X, b.MaxY + _partBy.Y); dc.DrawRectangle(Br(Colors.White, 0.7), null, PxBox(b));
            Ghost(dc, (on == PlanPart ? _items : pp.Parts.First(x => x.Name == on).Items).Select(x => x.Move(_partBy))); dc.DrawRectangle(null, Pn(Blue, 1.4, true), PxBox(to)); Hint(dc, $"{Num.F(_partBy.X, "0")}; {Num.F(_partBy.Y, "0")} mm"); return;
        }
        if (_partHover is { } h) dc.DrawRectangle(null, Pn(Blue, 1, true), PxBox(Of(h)));
        if (PlanGrip() is not { } g) return; dc.DrawEllipse(Brushes.White, Pn(Blue, 1.8), g, 11, 11); var pen = Pn(Blue, 1.6);
        foreach (var u in new[] { new Vector(1, 0), new Vector(-1, 0), new Vector(0, 1), new Vector(0, -1) }) { var n = new Vector(-u.Y, u.X); var e = g + u * 7.5; dc.DrawLine(pen, g, e); dc.DrawLine(pen, e, e - u * 3 + n * 2.6); dc.DrawLine(pen, e, e - u * 3 - n * 2.6); }
    }

    // ================================================================= prerja e pamjes

    Box? _crop, _cropWas; int _cropHot = -1;
    /// <summary>Pjesa që do duket (mm reale) ndërsa zgjidhet; null = nuk po pritet.</summary>
    public Box? Crop => _crop;
    /// <summary>Kutia ndryshoi me maus.</summary>
    public event Action? CropChanged;
    public void SetCrop(Box? b) { _crop = b; _cropHot = -1; Cursor = null; InvalidateVisual(); }

    // 0–3 cepat, 4–7 mesi i anëve, 8 brenda (lëviz), 9 jashtë (kuti e re)
    static readonly (int X, int Y)[] CropAt = { (-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (1, 0), (0, 1), (-1, 0) };
    static P2 CropPt(Box b, int i) => new(CropAt[i].X < 0 ? b.MinX : CropAt[i].X > 0 ? b.MaxX : b.Center.X, CropAt[i].Y < 0 ? b.MinY : CropAt[i].Y > 0 ? b.MaxY : b.Center.Y);

    int CropUnder(Point p)
    {
        if (_crop is not { } b) return -1; for (int i = 0; i < 8; i++) if ((ToPx(CropPt(b, i)) - p).Length <= 9) return i;
        var q = ToModel(p); double t = 7 / _zoom * Sc; bool ix = q.X > b.MinX - t && q.X < b.MaxX + t, iy = q.Y > b.MinY - t && q.Y < b.MaxY + t;
        if (ix && Math.Abs(q.Y - b.MinY) < t) return 4; if (iy && Math.Abs(q.X - b.MaxX) < t) return 5; if (ix && Math.Abs(q.Y - b.MaxY) < t) return 6; if (iy && Math.Abs(q.X - b.MinX) < t) return 7;
        return b.Contains(q) ? 8 : 9;
    }

    bool CropDown(Point p) { if (_crop is null) return false; _cropHot = CropUnder(p); _cropWas = _crop; _mode = Drag.Crop; CaptureMouse(); return true; }

    void CropDrag(Point p)
    {
        if (_cropWas is not { } b) return; var (q0, q) = (ToModel(_down), ToModel(p)); static double R(double v) => Math.Round(v / 100) * 100; double x0 = b.MinX, y0 = b.MinY, x1 = b.MaxX, y1 = b.MaxY;
        if (_cropHot == 9) (x0, y0, x1, y1) = (R(q0.X), R(q0.Y), R(q.X), R(q.Y));
        else if (_cropHot == 8) { var d = q - q0; if (Shift) d = Math.Abs(d.X) > Math.Abs(d.Y) ? new P2(d.X, 0) : new P2(0, d.Y); (x0, y0, x1, y1) = (x0 + R(d.X), y0 + R(d.Y), x1 + R(d.X), y1 + R(d.Y)); }
        else { var (sx, sy) = CropAt[_cropHot]; if (sx < 0) x0 = R(q.X); if (sx > 0) x1 = R(q.X); if (sy < 0) y0 = R(q.Y); if (sy > 0) y1 = R(q.Y); }
        var n = new Box(Math.Min(x0, x1), Math.Min(y0, y1), Math.Max(x0, x1), Math.Max(y0, y1)); if (n.W < 1000 || n.H < 1000) return; _crop = n; CropChanged?.Invoke(); InvalidateVisual();
    }

    Cursor CropCursor(Point p) => CropUnder(p) switch { 0 or 2 => Cursors.SizeNESW, 1 or 3 => Cursors.SizeNWSE, 4 or 6 => Cursors.SizeNS, 5 or 7 => Cursors.SizeWE, 8 => Cursors.SizeAll, _ => Cursors.Cross };

    void DrawCrop(DrawingContext dc)
    {
        if (_crop is not { } b) return; var r = new Rect(ToPx(new P2(b.MinX, b.MaxY)), ToPx(new P2(b.MaxX, b.MinY)));
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight))); var veil = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)), new RectangleGeometry(r)); dc.DrawGeometry(Br(Colors.White, 0.72), null, veil);
        dc.DrawRectangle(null, Pn(Blue, 2), r); for (int i = 0; i < 8; i++) dc.DrawRectangle(Br(Blue), Pn(Colors.White, 1), Sq(ToPx(CropPt(b, i)), 5));
        Tag(dc, $"{Num.F(b.W / 1000, "0.00")} × {Num.F(b.H / 1000, "0.00")} m · në letër {Num.F(b.W / Sc / 10, "0.0")} × {Num.F(b.H / Sc / 10, "0.0")} cm (1:{Scale})", new Point(r.X + 4, Math.Max(4, r.Y - 24)), Blue, new List<Rect>());
        dc.Pop();
    }

    // ================================================================= mjeti "Kuotë" dhe kuota e klikuar

    (string Note, int I, int N)? _dimHit;
    /// <summary>Kuotat e rreshtit të zgjedhur, me radhë.</summary>
    List<Dim> RowDims() => _notes.Count == 1 ? _pick.Items(_notes[0]).OfType<Dim>().ToList() : new();
    /// <summary>Kuota e rreshtit që u klikua (mm letre): ajo që fshihet më vete. Mbetet e zgjedhur edhe pasi rreshti zhvendoset.</summary>
    public Dim? DimHit => _dimHit is { } h && _notes.Count == 1 && _notes[0] == h.Note && RowDims() is var l && l.Count == h.N && h.I < l.Count ? l[h.I] : null;
    /// <summary>Sa kuota ka rreshti i zgjedhur.</summary>
    public int DimRow => RowDims().Count;
    void HitDim(Point p) { _dimHit = null; if (_notes.Count != 1 || _pick.DimAt(_notes[0], ToPaper(p)) is not { } d) return; var l = RowDims(); int i = l.FindIndex(x => ReferenceEquals(x, d)); if (i >= 0) _dimHit = (_notes[0], i, l.Count); }
    void DrawDimHit(DrawingContext dc)
    {
        if (DimHit is not { } d || _mode == Drag.Note && _moved) return; Point P(P2 q) => new(_pan.X + q.X * _zoom, _pan.Y - q.Y * _zoom);
        dc.DrawLine(new Pen(Br(Blue, 0.45), 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, P(d.DA), P(d.DB));
    }

    void DrawDimTool(DrawingContext dc, PlanEditor ed)
    {
        if (ed.Tool != PlanTool.Dim) return; var on = ed.DimEls.ToHashSet(); if (_dimHover is { } h && !on.Contains(h)) Mark(h, false); foreach (var id in ed.DimEls) Mark(id, true);
        if (ed.DimDraft is not { } d || !_inside || PlanSheet.Measure(ed.S.Live, ed.Floor, d) is not { } l) return; var pen = Pn(Blue, 1); double far = Math.Sign(l.Row - l.Base) * 3 / _zoom * Sc;
        var at = l.At.Select(v => (A: l.U * v + l.N * l.Base, B: l.U * v + l.N * l.Row)).ToList(); foreach (var (a, b) in at) if ((ToPx(a) - ToPx(b)).Length > 3) dc.DrawLine(pen, ToPx(a), ToPx(b + l.N * far));
        for (int i = 1; i < at.Count; i++) DimLine(dc, ToPx(at[i - 1].B), ToPx(at[i].B), Num.Cm(l.At[i] - l.At[i - 1]), Blue, 12.5);
        void Mark(string id, bool sel)
        {
            if (id.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal)) { if (ed.S.Live.Grids.FirstOrDefault(g => PlanNotes.AxisKey(g) == id[PlanDim.AxisPrefix.Length..]) is { } g) dc.DrawGeometry(null, new Pen(Br(Blue, sel ? 0.8 : 0.35), sel ? 2.5 : 5), Shape(PlanEditor.AxisPts(g), null, true)); return; }
            if (PlanSheet.Shown(ed.S.Live, ed.Floor, id) is { Count: > 2 } o) dc.DrawGeometry(ed.Lv.Get(id) is { Plate: true } ? null : Br(Blue, sel ? 0.16 : 0.08), Pn(Blue, sel ? 2 : 1.2, !sel), Shape(o));
        }
    }
    string? _dimHover;
}
