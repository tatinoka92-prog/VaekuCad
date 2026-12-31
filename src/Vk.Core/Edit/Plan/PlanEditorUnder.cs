using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Çfarë bën klikimi te mjeti "Sfondi".</summary>
public enum UnderMode { None, Point, Two, Take, Columns, Walls }
/// <summary>Sa mure merr një klikim: muri nën maus, ata që lidhen me të, ose gjithë shtresa.</summary>
public enum UnderScope { One, Joined, Layer }

/// <summary>
/// Plani i arkitektit në sfond (DWG ose DXF): vihet nën planin e katit, vendoset me një pikë (ose me dy, kur duhet kthyer), mausi ngjitet te vijat
/// e tij dhe çdo vijë merret si vijë e planit, që të bëhet mur, tra, kolonë ose soletë. Nuk del kurrë te fletët.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Sfondet e katit të hapur, me radhën si u vunë.</summary>
    public IEnumerable<PlanUnder> Unders => S.Notes.Unders.Where(u => u.On(Level) && S.Under.Drawings.Any(d => d.Id == u.Drawing));
    public UnderDrawing? DrawingOf(PlanUnder u) => S.Under.Drawings.FirstOrDefault(d => d.Id == u.Drawing);
    string? _underId;
    /// <summary>Sfondi që ndryshon paneli: i zgjedhuri, përndryshe i fundit i këtij kati.</summary>
    public PlanUnder? OneUnder { get => Unders.FirstOrDefault(u => u.Id == _underId) ?? Unders.LastOrDefault(); set { _underId = value?.Id; Points.Clear(); Track(); Update(); } }

    public UnderMode UnderMode { get => _underMode; set { _underMode = value; Points.Clear(); Track(); Update(); } }
    UnderMode _underMode;
    /// <summary>Me dy pika ndryshon edhe madhësia, që të dyja të bien fiks.</summary>
    public bool UnderScale { get; set; }
    /// <summary>Vendosja si do dalë me klikimin e radhës.</summary>
    public PlanUnder? GhostUnder { get; private set; }

    readonly Dictionary<string, (UnderDrawing D, UnderIndex I)> _underIx = new();
    UnderIndex IndexOf(UnderDrawing d) { if (!_underIx.TryGetValue(d.Id, out var x) || !ReferenceEquals(x.D, d)) _underIx[d.Id] = x = (d, new UnderIndex(d)); return x.I; }

    /// <summary>Ngjitja te vijat e sfondeve (vetëm te <paramref name="only"/> kur jepet), dhe vija që u gjet.</summary>
    (SnapHit Hit, PlanUnder U, int Path)? UnderFind(P2 q, double tol, SnapMode modes, PlanUnder? only = null)
    {
        (SnapHit, PlanUnder, int)? best = null; double bd = double.MaxValue;
        foreach (var u in only is null ? Unders.Where(u => !u.Hide && !u.NoSnap) : new[] { only })
        {
            if (DrawingOf(u) is not { } d || u.Scale <= 0) continue; var off = u.Off is { Count: > 0 } o ? d.Layers.Select(o.Contains).ToArray() : null;
            if (IndexOf(d).Find(u.Back(q), tol / u.Scale, modes, l => off is null || !off[l]) is not { } h) continue;
            var at = u.Map(h.At); double dd = (at - q).Len + (h.Mode == SnapMode.Face ? tol : 0); if (dd >= bd) continue;
            bd = dd; best = (new SnapHit(at, h.Mode, h.Mode == SnapMode.Face ? "vija e sfondit" : PlanSnap.Name(h.Mode) + " (sfondi)", u.Map(h.A), u.Map(h.B)), u, h.Path);
        }
        return best;
    }

    /// <summary>Ngjitja e mjetit "Sfondi": pika e parë e çdo çifti te vijat e sfondit, e dyta te struktura.</summary>
    SnapHit? UnderSnap(P2 q)
    {
        if (OneUnder is not { } u) return null; if (UnderMode is UnderMode.Take or UnderMode.Columns or UnderMode.Walls) return UnderFind(q, _tol, SnapMode.Face)?.Hit;
        return Points.Count % 2 == 0 ? UnderFind(q, _tol, Modes | SnapMode.End, u)?.Hit : _snap?.Find(q, _tol, Modes);
    }

    /// <summary>Shton një vizatim të lexuar nën këtë kat (ose nën të gjitha) dhe e vë në vendin më të mundshëm.</summary>
    public PlanUnder AddUnder(UnderDrawing d, bool all = false)
    {
        UnderPlaced = 0;
        // i njëjti skedar, i lexuar përsëri: vizatimi zëvendësohet, vendosjet mbeten
        if (d.Id.Length == 0) { int i = 1; while (S.Under.Drawings.Any(x => x.Id == $"s{i}")) i++; d.Id = $"s{i}"; }
        if (!S.Under.Drawings.Contains(d)) S.Under.Drawings.Add(d);
        int n = 1; while (S.Notes.Unders.Any(x => x.Id == $"u{n}")) n++;
        var u = new PlanUnder { Id = $"u{n}", Drawing = d.Id, Level = Level.Id, All = all, Off = d.Hidden?.ToList() }; Place(u, d);
        S.EditNotes(x => x.Unders.Add(u)); _underId = u.Id; UnderMode = UnderMode.None; LinesChanged?.Invoke(); Changed?.Invoke(); return u;
    }

    /// <summary>
    /// Vendi i parë: akset e tij mbi akset e strukturës kur përputhen; si një sfond tjetër i projektit kur të dy vijnë nga e njëjta rrjetë
    /// koordinatash; përndryshe mesi mbi mesin e strukturës, dhe te projekti bosh cepi i tij poshtë majtas te (0, 0).
    /// </summary>
    void Place(PlanUnder u, UnderDrawing d)
    {
        var b = d.Bounds; var plan = Box.Empty; foreach (var e in Lv.Els) foreach (var p in e.Poly) plan.Add(p); foreach (var g in S.Live.Grids.Where(g => g.C is null)) { plan.Add(g.A); plan.Add(g.B); }
        if (FitOf(u, d) is { } f) { u.At = f.At; u.Rot = f.Rot; u.Scale = f.Scale; UnderPlaced = f.Hits; return; }
        foreach (var o in S.Notes.Unders)
        {
            if (DrawingOf(o) is not { } od || od.Id == d.Id && o.On(Level)) continue; var at = o.Map(d.Origin - od.Origin);
            // dy skedarë të së njëjtës godinë: zhvendosja mes tyre është më e vogël se vetë vizatimi
            if ((d.Origin - od.Origin).Len > Math.Max(b.W, b.H) / 2) continue; u.At = at; u.Rot = o.Rot; u.Scale = o.Scale; return;
        }
        u.At = plan.IsEmpty ? new P2(0, 0) - b.Min : plan.Center - b.Center;
    }

    /// <summary>Sa akse të sfondit ranë mbi akset e strukturës kur u hap (0 = vendoset me pika).</summary>
    public int UnderPlaced { get; private set; }

    readonly Dictionary<string, (UnderDrawing D, List<Grid> L)> _underAx = new();
    /// <summary>Akset që lexohen te sfondi (koordinatat e vizatimit).</summary>
    public IReadOnlyList<Grid> AxesOf(PlanUnder u)
    {
        if (DrawingOf(u) is not { } d) return Array.Empty<Grid>(); if (_underAx.TryGetValue(d.Id, out var x) && ReferenceEquals(x.D, d)) return x.L;
        var l = UnderAxes.Read(d); _underAx[d.Id] = (d, l); return l;
    }
    List<Grid> PlanAxes => S.Live.Grids.Where(g => g.C is null && (g.Tower.Length == 0 || g.Tower == Level.Tower)).ToList();
    (P2 At, double Rot, double Scale, int Hits)? FitOf(PlanUnder u, UnderDrawing d)
    {
        // edhe me njësitë e tjera: shumë vizatime e kanë njësinë e shkruar gabim
        return UnderAxes.Fit(AxesOf(u), PlanAxes, new[] { u.Scale, 1 / d.Unit, 10 / d.Unit, 1000 / d.Unit }.Distinct());
    }
    /// <summary>Vendos sfondin e zgjedhur që akset e tij të bien mbi akset e strukturës.</summary>
    public bool FitUnder()
    {
        if (OneUnder is not { } u || DrawingOf(u) is not { } d) return false; if (FitOf(u, d) is not { } f) { Message = AxesOf(u).Count < 2 ? "Te sfondi nuk u gjetën akse: vendose me pika" : "Akset e sfondit nuk përputhen me akset e strukturës: vendose me pika"; Changed?.Invoke(); return false; }
        _underMode = UnderMode.None; Points.Clear(); EditUnder(x => { x.At = f.At; x.Rot = f.Rot; x.Scale = f.Scale; }); Message = $"Sfondi u vendos: {f.Hits} akse përputhen"; Changed?.Invoke(); return true;
    }
    /// <summary>Rrjeta e projektit bosh merret nga sfondi (emrat dhe hapësirat), dhe sfondi bie mbi të. Një hap i vetëm për ↶.</summary>
    public bool TakeAxes()
    {
        if (OneUnder is not { } u) return false; if (S.Live.Elements.Count > 0) { Message = "Struktura ka elemente: akset merren vetëm te projekti bosh"; Changed?.Invoke(); return false; }
        if (UnderAxes.Take(S.Live, AxesOf(u), u, Level.Tower) is not { } t) { Message = "Te sfondi nuk u gjetën akse"; Changed?.Invoke(); return false; }
        const string key = "akset-sfondi"; if (!Do(new[] { t.Op }, key)) return false; string text = Message; _underMode = UnderMode.None; Points.Clear();
        // akset e arkitektit janë tani akset e projektit: shtresa e tyre fiket
        var axes = DrawingOf(u)!.Layers.Where(UnderAxes.IsAxisLayer).ToList(); EditUnder(x => { x.At = t.At; x.Rot = t.Rot; if (axes.Count > 0) x.Off = (x.Off ?? new()).Union(axes).ToList(); }, key); Message = text; Changed?.Invoke(); return true;
    }

    /// <summary>Ndryshon sfondin e zgjedhur si një veprim që zbrapset.</summary>
    public void EditUnder(Action<PlanUnder> f, string? merge = null)
    {
        if (OneUnder is not { } u) return; string id = u.Id; S.EditNotes(n => { if (n.Unders.FirstOrDefault(x => x.Id == id) is { } x) f(x); }, merge); Track(); LinesChanged?.Invoke(); Changed?.Invoke(); Update();
    }
    public void RemoveUnder() { if (OneUnder is not { } u) return; string id = u.Id; S.EditNotes(n => n.Unders.RemoveAll(x => x.Id == id)); _underId = null; UnderMode = UnderMode.None; LinesChanged?.Invoke(); Changed?.Invoke(); }

    void UnderClick()
    {
        if (OneUnder is not { } u) { Message = "Hap më parë një plan (DWG ose DXF)"; return; }
        if (UnderMode == UnderMode.Take) { TakeLine(); return; }
        if (UnderMode == UnderMode.Columns) { TakeColumns(); return; }
        if (UnderMode == UnderMode.Walls) { TakeWalls(); return; }
        if (UnderMode == UnderMode.None) return;
        Points.Add(Cursor); if (UnderMode == UnderMode.Two && Points.Count == 3 && (Points[2] - Points[0]).Len < 100) { Points.RemoveAt(2); Message = "Pika e dytë duhet larg së parës"; return; }
        if (Points.Count < (UnderMode == UnderMode.Two ? 4 : 2)) return;
        var p = Points.ToList(); bool two = UnderMode == UnderMode.Two; _underMode = UnderMode.None; Points.Clear();
        EditUnder(x => { if (two) x.Align(p[0], p[1], p[2], p[3], UnderScale); else x.Align(p[0], p[1]); }); Message = "Sfondi u vendos";
    }

    /// <summary>Vija nën maus bëhet vijë e planit dhe mbetet e zgjedhur: "Ktheje në" e bën mur, tra, kolonë ose soletë.</summary>
    void TakeLine()
    {
        if (UnderFind(_raw, _tol, SnapMode.Face) is not { } f || DrawingOf(f.U) is not { } d) { Message = "Kliko mbi një vijë të sfondit"; return; }
        var l = UnderIndex.Line(d.Paths[f.Path], f.U); l.Level = Level.Id; string id = "";
        l.Id = id = S.Notes.NextLine(); EditLines(x => x.Add(l)); Sel.Clear(); SelLines.Clear(); SelLines.Add(id); Message = $"{l.Name} nga sfondi · te paneli: ktheje në element";
    }

    /// <summary>Konturet e mbyllura të shtresës së vijës që klikohet, 15 deri 300 cm, bëhen kolona; aty ku ka tashmë kolonë nuk shtohet tjetër.</summary>
    void TakeColumns()
    {
        if (UnderFind(_raw, _tol, SnapMode.Face) is not { } f || DrawingOf(f.U) is not { } d) { Message = "Kliko mbi konturin e një kolone të sfondit"; return; }
        var hit = d.Paths[f.Path]; if (Closed(hit, f.U) is null) { Message = "Kjo vijë nuk është kontur i mbyllur 15 deri 300 cm: merre me \"Merr vijën\""; return; }
        var lines = new List<PlanLine>(); bool own = OwnStorey(out _); var at = Lv.Els.Where(e => e.Cat == Cat.Column && !(own && e.Below)).Select(e => Geo.Centroid(e.Poly)).ToList();
        foreach (var (p, c, box) in d.Paths.Where(p => p.L == hit.L).Select(p => (P: p, C: Closed(p, f.U))).Where(x => x.C is not null).Select(x => (x.P, x.C!.Value.C, x.C.Value.B)).OrderByDescending(x => x.B.W * x.B.H))
        {
            // i njëjti kontur dy herë (vija dhe mbushja), ose kolonë që është vendosur
            if (at.Any(q => (q - c).Len < Math.Min(box.W, box.H) / 2)) continue;
            at.Add(c); var l = UnderIndex.Line(p, f.U); l.Level = Level.Id; l.Id = $"k{lines.Count}"; lines.Add(l);
        }
        if (lines.Count == 0) { Message = "Kolonat e kësaj shtrese janë vendosur"; return; }
        _underMode = UnderMode.None; Points.Clear(); if (!ConvertLines(lines, LineTo.Column, false, false)) return; Message = $"{HowMany(lines.Count)} nga shtresa {d.Layers[hit.L]}"; Changed?.Invoke();
    }
    static string HowMany(int n) => n == 1 ? "1 kolonë" : $"{n} kolona";
    static (P2 C, Box B)? Closed(UnderPath p, PlanUnder u)
    {
        if (!p.C || p.Count < 3) return null; var q = p.Pts.Select(u.Map).ToList(); var b = Box.Empty; foreach (var x in q) b.Add(x); if (Math.Max(b.W, b.H) > 3000 || Math.Abs(Geo.Area(q)) < 150 * 150) return null; return (Geo.Centroid(q), b);
    }

    void UnderGhost(P2 q)
    {
        GhostUnder = null; if (Tool == PlanTool.Back && UnderMode == UnderMode.Walls) { var hot = WallsAt(_raw); WallsHot = hot.Where(w => !Taken(w)).ToList(); _allTaken = hot.Count > 0 && WallsHot.Count == 0; foreach (var w in WallsHot) GhostParts.Add(w.Contour()); return; }
        if (Tool != PlanTool.Back || OneUnder is not { } u || Points.Count % 2 == 0) return; GhostUnder = u.Copy();
        if (Points.Count == 1) GhostUnder.Align(Points[0], q); else GhostUnder.Align(Points[0], Points[1], Points[2], q, UnderScale);
    }

    // ================================================================= muret

    /// <summary>Muret që merr klikimi i radhës.</summary>
    public IReadOnlyList<UnderWall> WallsHot { get; private set; } = Array.Empty<UnderWall>();
    public UnderScope WallScope { get; set; } = UnderScope.Joined;
    /// <summary>Muret e tjera merren vetëm kur kanë trashësinë e murit që klikohet.</summary>
    public bool WallSameT { get; set; } = true;
    /// <summary>Trashësia e mureve të marra (mm); 0 = si te plani, në cm të plotë.</summary>
    public double WallTakeT { get; set; }
    /// <summary>Ku faqet ndërpriten deri 200 cm mbetet derë me këtë lartësi (mm); 0 = dy mure pa lidhje.</summary>
    public double WallDoorH { get; set; } = 2200;
    /// <summary>Muret e marra janë mure bazamenti (në katet nën tokë).</summary>
    public bool WallsBasement { get; set; }

    (string Key, List<UnderWall> L)? _walls; int _wallLayer = -1; bool _allTaken;
    /// <summary>Struktura ka tashmë mur te ky vend i sfondit.</summary>
    bool Taken(UnderWall w) => Lv.Els.Any(e => e.Cat == Cat.Wall && !e.Below && new[] { 0.25, 0.5, 0.75 }.Select(k => w.Arc ? w.Axis[(int)(k * (w.Axis.Count - 1))] : w.A + (w.B - w.A) * k).All(p => Geo.Inside(e.Poly, p)));
    List<UnderWall> WallsOf(PlanUnder u, UnderDrawing d, int layer)
    {
        var cols = Lv.Els.Where(e => e.Cat == Cat.Column).ToList(); string key = $"{d.Id}|{d.Paths.Count}|{u.At.X:0.0}|{u.At.Y:0.0}|{u.Rot}|{u.Scale}|{layer}|{WallDoorH > 0}|{Level.Id}|{cols.Count}"; if (_walls is { } w && w.Key == key) return w.L;
        var l = UnderWalls.Read(d, u, layer, WallDoorH > 0, q => cols.Any(c => Geo.Inside(c.Poly, q))); _walls = (key, l); return l;
    }

    /// <summary>Muri nën pikën dhe ata që merren bashkë me të, me boshtet e lidhura te qoshet; bosh kur aty nuk ka mur.</summary>
    public List<UnderWall> WallsAt(P2 q)
    {
        PlanUnder? u; if (UnderFind(q, _tol, SnapMode.Face) is { } f && DrawingOf(f.U) is { } d) { u = f.U; _wallLayer = d.Paths[f.Path].L; } else { u = OneUnder; if (u is null || DrawingOf(u) is not { } d1 || _wallLayer < 0 || _wallLayer >= d1.Layers.Count || u.Hide || u.Off?.Contains(d1.Layers[_wallLayer]) == true) return new(); d = d1; }
        var all = WallsOf(u, d, _wallLayer); var hit = all.Select(w => (W: w, D: w.Dist(q))).Where(x => x.D <= x.W.T / 2 + _tol).OrderBy(x => x.D - x.W.T / 2 <= 0 ? 0 : 1).ThenBy(x => x.D).Select(x => x.W).FirstOrDefault(); if (hit is null) return new();
        var l = all.Where(w => !WallSameT || Math.Abs(w.T - hit.T) <= 5).ToList(); if (WallScope == UnderScope.One) l = new() { hit };
        else if (WallScope == UnderScope.Joined)
        {
            var got = new List<UnderWall> { hit }; var rest = l.Where(w => w != hit).ToList();
            for (int i = 0; i < got.Count && rest.Count > 0; i++) { var next = rest.Where(got[i].Meets).ToList(); got.AddRange(next); rest.RemoveAll(next.Contains); } l = got;
        }
        return UnderWalls.Joints(l);
    }
    double TakenT(UnderWall w) => WallTakeT > 0 ? WallTakeT : Math.Round(w.T / 10) * 10;
    /// <summary>"4 mure t=25 · 18.40 m · 1 derë".</summary>
    public string WallsText(IReadOnlyList<UnderWall> l)
    {
        int n = l.Sum(w => w.Doors.Count); var t = l.Select(TakenT).Distinct().OrderBy(x => x).ToList();
        return $"{(l.Count == 1 ? "1 mur" : $"{l.Count} mure")} t={string.Join("/", t.Take(4).Select(Cm))} · {Num.F(l.Sum(w => w.Len) / 1000, "0.00")} m{(n == 0 ? "" : n == 1 ? " · 1 derë" : $" · {n} dyer")}";
    }

    /// <summary>Muret e sfondit bëhen mure të strukturës si një veprim i vetëm: me trashësinë e vizatuar, të lidhura te qoshet, me dyert.</summary>
    void TakeWalls()
    {
        var l = WallsAt(_raw); if (l.Count == 0) { Message = "Kliko mbi një mur të sfondit: dy vija paralele të së njëjtës shtresë, 8 deri 65 cm larg"; return; }
        var (loc, off, wt, bt) = (Loc, LocOff, _wallT, _baseT); int doors = 0, had = 0; string none = "", door = ""; var to = WallsBasement ? LineTo.Basement : LineTo.Wall; bool ok;
        try
        {
            (Loc, LocOff) = (LineLoc.Mid, 0);
            ok = Together(() =>
            {
                foreach (var w in l)
                {
                    if (WallsBasement) _baseT = TakenT(w); else _wallT = TakenT(w);
                    string why = As(to, () => { var ops = w.Arc ? ArcWall(w.Axis.ToList()) : LineOps(w.A, w.B); if (ops.Count > 0) return Do(ops) ? "" : Message; had++; none = LineNote; return ""; }); if (why.Length > 0) { Message = why; return false; }
                }
                if (had == l.Count) { Message = none.Length > 0 ? char.ToUpper(none[0]) + none[1..] : "Asnjë mur për t'u marrë"; return false; }
                foreach (var (at, width) in l.SelectMany(w => w.Doors))
                    if (Lv.Els.FirstOrDefault(e => e.Cat == Cat.Wall && !e.Below && _added.Contains(e.Id) && Geo.Inside(e.Poly, at)) is { } el) { if (AddOpening(el.Id, at, new OpeningSpec { Width = Math.Round(width / 10) * 10, Head = WallDoorH })) doors++; else door = Message; }
                return true;
            });
        }
        finally { (Loc, LocOff, _wallT, _baseT) = (loc, off, wt, bt); }
        if (!ok) return; int n = l.Count - had, all = l.Sum(w => w.Doors.Count);
        Message = (n == 1 ? "1 mur" : $"{n} mure") + " nga sfondi" + (doors == 0 ? "" : doors == 1 ? ", 1 derë" : $", {doors} dyer") + (had > 0 ? $" · {had} ishin aty" : "") + (door.Length > 0 ? $" · {all - doors} dyer nuk u vunë: {door}" : ""); Applied?.Invoke(); Changed?.Invoke();
    }

    string UnderPrompt() => OneUnder is null ? "Hap planin e arkitektit (DWG ose DXF) nga paneli" : UnderMode switch
    {
        UnderMode.Point => Points.Count == 0 ? "Kliko një pikë të sfondit, p.sh. një kryqëzim aksesh ose cepin e një kolone" : "Ku bie kjo pikë te struktura?",
        UnderMode.Two => Points.Count switch { 0 => "Pika e parë te sfondi", 1 => "Ku bie pika e parë te struktura?", 2 => "Pika e dytë te sfondi, sa më larg së parës", _ => "Ku bie pika e dytë?" },
        UnderMode.Columns => "Kliko një kolonë të sfondit: merren të gjitha ato të shtresës së saj",
        UnderMode.Walls => _allTaken ? "Muret këtu janë marrë: kliko një mur tjetër të sfondit" : WallsHot.Count > 0 ? $"Kliko: {WallsText(WallsHot)}" : "Kliko një mur të sfondit: dy vija paralele, ose brenda tyre",
        UnderMode.Take => "Kliko një vijë të sfondit: bëhet vijë e planit",
        _ => "Vendose me një ose dy pika; pastaj vizato mbi të: mausi ngjitet te vijat e tij",
    };
}
