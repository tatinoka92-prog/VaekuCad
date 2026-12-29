using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Mjeti "Aks" (hapi 1 i modulit "Modeli"): dy pika = aks i ri, klik mbi aks = zgjidhet dhe tërhiqet, numri i shkruar = hapësira nga aksi
/// i mëparshëm (cm). Elementet që janë në aks e ndjekin kur <see cref="AxisFollow"/> është e ndezur.
/// </summary>
public sealed partial class PlanEditor
{
    (string Name, string Tower)? _grid;
    /// <summary>Aksi i zgjedhur; null = asnjë.</summary>
    public Grid? SelGrid => _grid is { } k ? S.Live.Grids.FirstOrDefault(g => g.Name == k.Name && g.Tower == k.Tower) : null;
    /// <summary>Kolonat, trarët, muret dhe soletat lëvizin bashkë me aksin.</summary>
    public bool AxisFollow { get; set; } = true;
    /// <summary>Akset pas atij që lëviz e mbajnë hapësirën e tyre: lëvizin të gjithë bashkë.</summary>
    public bool AxisRest { get; set; }
    /// <summary>Aksi që po vizatohet ose po lëviz, siç do të dalë.</summary>
    public List<P2> GhostAxis { get; } = new();
    public string GhostAxisName { get; private set; } = "";
    /// <summary>Kulla e katit të hapur, kur ajo ka akse të vetat.</summary>
    public string AxisTower => Level.Tower.Length > 0 && S.Live.Grids.Any(g => g.Tower == Level.Tower) ? Level.Tower : "";

    /// <summary>Vija e aksit (te harku pikat e tij).</summary>
    public static List<P2> AxisPts(Grid g) => g.C is null ? new() { g.A, g.B } : PlanSheet.ArcPts(g, 48).ToList();

    /// <summary>Aksi nën mausin.</summary>
    public Grid? GridAt(P2 q, double tol) => S.Live.Grids.Where(g => g.Tower.Length == 0 || g.Tower == Level.Tower).Select(g => { var l = AxisPts(g); double d = double.MaxValue; for (int i = 1; i < l.Count; i++) d = Math.Min(d, Geo.DistToSeg(q, l[i - 1], l[i])); return (G: g, D: d); })
        .Where(x => x.D <= tol).OrderBy(x => x.D).Select(x => x.G).FirstOrDefault();

    public void PickGrid(Grid? g) { _grid = g is null ? null : (g.Name, g.Tower); if (Base is not null) Base = null; Typed = ""; Update(); }

    GridFamily? FamilyOf(Grid g) => PlanGrids.Families(S.Live, g.Tower).FirstOrDefault(f => f.Axes.Any(x => x.Name == g.Name));

    /// <summary>Aksi para dhe ai pas, me hapësirat (mm).</summary>
    public (Grid? Prev, double Before, Grid? Next, double After) Gaps(Grid g)
    {
        if (FamilyOf(g) is not { } f) return (null, 0, null, 0); int i = f.Axes.FindIndex(x => x.Name == g.Name); double at = f.At(f.Axes[i]);
        var p = i > 0 ? f.Axes[i - 1] : null; var n = i + 1 < f.Axes.Count ? f.Axes[i + 1] : null; return (p, p is null ? 0 : at - f.At(p), n, n is null ? 0 : f.At(n) - at);
    }

    PlanOp? AxisOp(Grid g, double by)
    {
        if (AxisRest && FamilyOf(g) is { } f && f.Axes.FindIndex(x => x.Name == g.Name) is > 0 and var i)
        {
            var mm = f.Mm; mm[i - 1] = Math.Round(mm[i - 1] + by, 1); if (mm[i - 1] < 1) return null; var op = PlanGrids.SetSpans(S.Live, f, mm, AxisFollow);
            if (op is not null) op.Text = $"Aksi {g.Name} e pas tij {(by < 0 ? "−" : "+")}{Cm(Math.Abs(by))} cm"; return op;
        }
        return PlanGrids.Move(S.Live, g, by, AxisFollow);
    }

    /// <summary>Sa lëviz aksi me mausin (mm): hapësira nga aksi para rrumbullakoset me 5 cm (Ctrl 1 cm), ose kapet te një element.</summary>
    double AxisPull(Grid g)
    {
        if (Base is not { } b) return 0; var (prev, before, _, after) = Gaps(g);
        if (Typed.Length > 0 && TypedCm() is { } cm) return g.C is { } c0 ? cm * 10 - (g.A - c0).Len : prev is not null ? cm * 10 - before : after - cm * 10;
        double by; if (g.C is { } c) by = (_raw - c).Len - (b - c).Len; else { var n = FamilyOf(g)?.N ?? (g.B - g.A).Unit.Perp; if (Hit is { Mode: SnapMode.End or SnapMode.Mid or SnapMode.Center } h && (h.At - g.A).Dot(n) is var d && Math.Abs(d) > 300) return Math.Round(d, 1); by = (_raw - b).Dot(n); }
        double step = _ctrl ? 10 : StepOn ? StepMm : 50, from = g.C is { } c1 ? (g.A - c1).Len : prev is not null ? before : -after; return Math.Round((from + by) / step) * step - from;
    }
    double? TypedCm() => double.TryParse(Typed.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;

    void AxisClick(double tol)
    {
        if (Points.Count > 0 || Base is not null) { AxisGo(); return; }
        if (!_shift && GridAt(_raw, tol) is { } g) { _grid = (g.Name, g.Tower); Base = _raw; Message = ""; return; }
        _grid = null; Points.Add(Cursor);
    }

    /// <summary>Pika e dytë e aksit të ri, ose vendi ku lihet aksi që lëviz.</summary>
    void AxisGo()
    {
        if (Points.Count > 0)
        {
            if (PlanGrids.Line(S.Live, Points[0], Cursor, null, AxisTower) is not { } op) { Message = "Aksi: pikat janë shumë afër"; return; }
            Points.Clear(); Typed = ""; if (Do(new[] { op })) _grid = (op.Grids![0].Name, op.Grids[0].Tower ?? ""); return;
        }
        if (SelGrid is not { } g || Base is null) return;
        if (Typed.Length > 0 && TypedCm() is null) { Message = $"'{Typed}' nuk lexohet: shkruaj hapësirën në cm"; return; }
        double by = AxisPull(g); Base = null; Typed = ""; if (Math.Abs(by) < 0.5) return; if (AxisOp(g, by) is { } m) Do(new[] { m }); else Message = "Aksi nuk lëviz aty";
    }

    /// <summary>Hapësira e re nga aksi para (ose deri te aksi pas) e aksit të zgjedhur, mm.</summary>
    public bool SetGap(double mm, bool next = false)
    {
        if (SelGrid is not { } g) return false; var (p, before, n, after) = Gaps(g); if ((next ? n : p) is null) return false;
        double by = next ? after - mm : mm - before; return AxisOp(g, by) is { } op && Do(new[] { op });
    }

    /// <summary>Hapësirat e një drejtimi siç shkruhen ("6.00 3×5.50"); false dhe <see cref="Message"/> kur nuk lexohen.</summary>
    public bool SetSpans(GridFamily f, string text)
    {
        Base = null; Points.Clear(); Typed = ""; var (mm, why) = Spans.Parse(text); if (why is not null) { Message = why; Changed?.Invoke(); return false; }
        if (PlanGrids.SetSpans(S.Live, f, mm, AxisFollow) is not { } op) { Message = "Hapësirat janë të njëjta"; return false; } return Do(new[] { op });
    }

    /// <summary>Aks paralel pas atij të zgjedhur.</summary>
    public bool AddBeside(double mm) { if (SelGrid is not { } g || PlanGrids.Beside(S.Live, g, mm) is not { } op) return false; if (!Do(new[] { op })) return false; _grid = (op.Grids![0].Name, op.Grids[0].Tower ?? ""); Changed?.Invoke(); return true; }
    /// <summary>Lëviz aksin e zgjedhur (te harku ndryshon rrezen), mm.</summary>
    public bool MoveGrid(double by) => SelGrid is { } g && AxisOp(g, by) is { } op && Do(new[] { op });
    /// <summary>Rrjeta që po plotësohet te paneli: del me vija të hapura në plan para se të shtohet.</summary>
    public GridSet? GridPreview { get => _preview; set { _preview = value; PreviewAxes = value is null ? new() : PlanGrids.Make(value, S.Live.Grids.Where(g => g.Tower.Length == 0 || g.Tower == AxisTower).Select(g => g.Name).ToHashSet()); } }
    GridSet? _preview; public List<Grid> PreviewAxes { get; private set; } = new();
    public bool AddGrids(GridSet s) => Do(new[] { PlanGrids.Add(S.Live, s, AxisTower) });
    public bool RenameGrid(string to) { if (SelGrid is not { } g || PlanGrids.Rename(g, to) is not { } op || !Do(new[] { op })) return false; _grid = (op.Grids![0].To!, g.Tower); Changed?.Invoke(); return true; }
    public bool DeleteGrid() { if (SelGrid is not { } g) return false; Base = null; Typed = ""; if (!Do(new[] { PlanGrids.Delete(S.Live, g) })) return false; _grid = null; Changed?.Invoke(); return true; }

    // ================================================================= kati tip dhe materialet

    /// <summary>
    /// Kati <paramref name="key"/> përsërit katin <paramref name="tip"/> (null = më vete). Kur njëri prej tyre është bosh, merr menjëherë trarët dhe soletat e tjetrit.
    /// </summary>
    public bool SetTip(string key, string? tip)
    {
        var t = S.Levels(); var r = t.Rows.FirstOrDefault(x => x.Key == key); var to = t.Rows.FirstOrDefault(x => x.Key == tip); if (r is null) return false; t.SetTip(r, to);
        if (t.ToOp() is not { } op) return false; op.Level = Level.Name; var ops = new List<PlanOp> { op };
        if (to is not null && S.Live.Levels.FirstOrDefault(l => l.Id == r.Key) is { } a && S.Live.Levels.FirstOrDefault(l => l.Id == r.Tip) is { } b)
        {
            List<string> Own(Level l) => PlanLevel.Of(S.Live, l).Els.Where(e => !e.Below && (e.Cat == Cat.Beam || e.Cat == Cat.Slab && PlanSheet.KindOf(e.E) is not (SlabKind.Raft or SlabKind.Pit or SlabKind.Ramp or SlabKind.Pool))).Select(e => e.Id).ToList();
            var (x, y) = (Own(a), Own(b)); var (els, dst) = x.Count == 0 ? (y, a) : y.Count == 0 ? (x, b) : (new List<string>(), a);
            if (els.Count > 0) ops.Add(new PlanOp { Kind = PlanKinds.CopyTo, Ids = els, To = new() { dst.Id }, New = S.NewIds(els.Count), Level = Level.Name, Text = $"{dst.Name}: {els.Count} trarë dhe soleta nga {(dst == a ? b : a).Name}" });
        }
        Base = null; Points.Clear(); return Do(ops);
    }

    /// <summary>Betoni dhe hekuri i projektit; null = mbetet si është.</summary>
    public bool SetMaterials(string? concrete, string? steel)
    {
        var i = S.Live.Info; if (concrete == i.Concrete) concrete = null; if (steel == i.Steel) steel = null; if (concrete is null && steel is null) return false;
        return Do(new[] { new PlanOp { Kind = PlanKinds.Materials, Concrete = concrete, Steel = steel, Level = Level.Name, Text = "Materialet: " + string.Join(", ", new[] { concrete, steel }.Where(x => x is not null)) } });
    }

    /// <summary>Klasa e betonit e elementeve të zgjedhura (te kolona dhe muri sipas "Vlen për": çdo kat ose vetëm ky).</summary>
    public bool SetConcrete(string cls)
    {
        var els = Selected.ToList(); if (els.Count == 0 || els.All(e => Rules.ConcreteClass.Of(S.Live.Info, e.E) == cls)) return false;
        return Do(new[] { new PlanOp { Kind = PlanKinds.Materials, Ids = Ids(els), Concrete = cls, Level = Level.Name, Text = $"{NameOf(els)} → {cls}" } });
    }

    PlanOp? AxisGhost()
    {
        GridEdit? e; PlanOp? op;
        if (Points.Count > 0) { op = PlanGrids.Line(S.Live, Points[0], Cursor, null, AxisTower); e = op?.Grids![0]; if (e is null) { GhostAxis.Add(Points[0]); GhostAxis.Add(Cursor); return null; } }
        else
        {
            if (Base is null || SelGrid is not { } g) return null; double by = AxisPull(g); op = Math.Abs(by) < 0.5 ? null : AxisOp(g, by); e = op?.Grids!.FirstOrDefault(x => x.Name == g.Name) ?? new GridEdit { Name = g.Name, A = g.A, B = g.B, C = g.C };
            if (e.C is null && g.C is not null) e.C = g.C;
        }
        if (e.A is not { } a || e.B is not { } b) return null; var now = new Grid { Name = e.Name, A = a, B = b, C = e.C }; GhostAxis.AddRange(AxisPts(now)); GhostAxisName = e.Name; if (e.C is not null) return e.New ? null : op;
        // kuotat te dy akset fqinje, te vendi i mausit
        var l = PlanGrids.Families(S.Live, AxisTower).FirstOrDefault(f => Math.Abs((b - a).Unit.Cross(f.U)) < 0.0035); if (l is null) return e.New ? null : op;
        double at = a.Dot(l.N); var at0 = a + l.U * (_raw - a).Dot(l.U); double Where(Grid x) => op?.Grids!.FirstOrDefault(y => y.Name == x.Name && y is { New: false, Gone: false }) is { A: { } p } ? p.Dot(l.N) : l.At(x);
        var others = l.Axes.Where(x => x.Name != e.Name).Select(Where).ToList();
        if (others.Where(x => x < at - 0.5).DefaultIfEmpty(double.NaN).Max() is var lo && !double.IsNaN(lo)) GhostDims.Add((at0 + l.N * (lo - at), at0, Cm(at - lo)));
        if (others.Where(x => x > at + 0.5).DefaultIfEmpty(double.NaN).Min() is var hi && !double.IsNaN(hi)) GhostDims.Add((at0, at0 + l.N * (hi - at), Cm(hi - at)));
        return e.New ? null : op;
    }

    (string A, string B)? AxisReadout() => Points.Count > 0 ? ((Cursor - Points[0]).Len is var d && d < 0.5 ? null : (Cm(d), "gjatësia")) : Base is null || SelGrid is not { } g ? null
        : g.C is { } c ? (Cm((g.A - c).Len + AxisPull(g)), "R") : Gaps(g) is var (p, b, n, a) && p is not null ? (Cm(b + AxisPull(g)), $"nga {p.Name}") : n is not null ? (Cm(a - AxisPull(g)), $"te {n.Name}") : null;

    string AxisPrompt() => Points.Count > 0 ? "Aks i ri: pika e dytë" : Base is not null && SelGrid is { } g ? $"Aksi {g.Name}: tërhiqe ose shkruaj hapësirën në cm → Enter"
        : _grid is not null ? "Kliko aksin që ta lëvizësh · shigjetat 1 cm (Shift 10 cm) · Del: fshi" : "Kliko dy pika për aks të ri, ose shkruaj hapësirat te paneli · klik mbi aks: lëvize";
}
