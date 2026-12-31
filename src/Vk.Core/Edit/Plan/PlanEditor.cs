using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

public enum PlanTool { Select, Move, Copy, Stretch, Rotate, Mirror, Array, Column, Beam, Wall, Slab, Hole, JoistAxis, JoistEdge, JoistLine, JoistStart, Opening, Measure, Area, Line, Stair, Dig, Axis, Load, Found, Ramp, Pool, Text, Dim, Cut, Back }

/// <summary>
/// Mausi dhe tastiera e planit të strukturave, pa ekran (dritarja vetëm i vizaton gjendjet e tij): zgjedhja, 9 pikat e kapjes,
/// lëvizja me pikë bazë, distanca në cm pranë mausit, orto (F8), ngjitja (F3), polar (F10), gjurmimi (F11), hapi (F9), elementet e reja
/// dhe hapjet. Pikat në mm plani; <c>tol</c> = sa mm plani është afërsia në ekran (sipas zmadhimit).
/// </summary>
public sealed partial class PlanEditor
{
    public PlanSession S { get; }
    public Level Level { get; private set; } = new();
    public PlanSheet.Floor? Floor { get; private set; }
    public PlanLevel Lv { get; private set; } = new();
    PlanSnap? _snap;
    int _version = -1;

    // ---------------- ndihmat (shiriti poshtë)
    public bool Ortho { get; set; }
    public bool SnapOn { get; set; } = true;
    public bool Polar { get; set; }
    public bool TrackOn { get; set; } = true;
    public bool StepOn { get; set; }
    public double StepMm { get; set; } = 50;
    public double PolarStep { get; set; } = 15;
    public SnapMode Modes { get; set; } = SnapMode.All;

    // ---------------- zgjedhjet e panelit
    /// <summary>Kolona dhe muri: gjithë lartësia; trau, soleta: të gjitha katet e grupit TIP. False = vetëm ky kat.</summary>
    public bool All { get; set; } = true;
    /// <summary>Trarët pingul me lëvizjen e kolonës e ndjekin (true) ose mbeten në aks.</summary>
    public bool Follow { get; set; }
    /// <summary>Pika bazë e kapjes (0…8, 4 = qendra).</summary>
    public int Grip { get; set; } = 4;
    public double ColB { get; set; } = 400;
    public double ColH { get; set; } = 400;
    /// <summary>Kolona e re rrethore (Ø = <see cref="ColB"/>).</summary>
    public bool ColRound { get => ColForm == ColForm.Round; set { if (value != ColRound) ColForm = value ? ColForm.Round : ColForm.Rect; } }
    /// <summary>Forma e kolonës së re, trashësia e krahut te L, T, + dhe U, dhe a është e pasqyruar (L).</summary>
    public ColForm ColForm { get; set; }
    public double ColT { get; set; } = 250;
    public bool ColMirror { get; set; }
    /// <summary>Kontura e kolonës së re në boshtet e saj; null te drejtkëndëshi dhe rrethi.</summary>
    public List<P2>? ColOutline => ColShapes.Of(ColForm, ColB, ColShapes.Regular(ColForm) ? ColB : ColH, ColT, ColMirror);
    /// <summary>Kutia e kolonës së re: aty janë pikat e kapjes.</summary>
    (double B, double H) ColBox { get { if (ColRound) return (ColB, ColB); if (ColOutline is not { } o) return (ColB, ColH); var b = Geo.BoundsOf(o); return (Math.Round(b.W, 1), Math.Round(b.H, 1)); } }
    public double ColAngle { get; set; }
    public double BeamB { get; set; } = 300;
    public double BeamH { get; set; } = 500;
    public double WallT { get => Basement ? _baseT : _wallT; set { if (Basement) _baseT = value; else _wallT = value; } }
    double _wallT = 250, _baseT = 300;
    /// <summary>Mjeti i murit vizaton mure bazamenti: vetëm katet nën tokë, me dheun në anën e jashtme (armohen si tip MP).</summary>
    public bool Basement { get; set; }
    /// <summary>Vija që klikohet te trau dhe te muri: mesi, faqja e jashtme ose e brendshme (Tab e ndërron gjatë vizatimit).</summary>
    public LineLoc Loc { get; set; }
    /// <summary>Largësia e vijës së klikuar nga faqja ose nga mesi (mm).</summary>
    public double LocOff { get; set; }
    /// <summary>Trau i përmbysur: fundi me fundin e soletës, maja mbi të (pika e poshtme e seksionit).</summary>
    public bool Upstand { get; set; }
    /// <summary>Trau me një vijë ndahet te çdo kolonë dhe mur nën të.</summary>
    public bool Split { get; set; } = true;
    /// <summary>Vija vazhdon nga skaji i fundit (Ctrl e kthen përkohësisht); Esc e mbyll.</summary>
    public bool ChainWalls { get; set; } = true;
    public bool ChainBeams { get; set; }
    /// <summary>Kolona dhe muri i ri: sa mbi (+) ose nën (−) katin nis dhe mbaron (mm).</summary>
    public double NewOff0 { get; set; }
    public double NewOff1 { get; set; }
    bool Chain => (Tool == PlanTool.Wall ? ChainWalls : ChainBeams) != _ctrl;
    public double SlabH { get; set; } = 200;
    public SlabKind NewSlab { get; set; } = SlabKind.Solid;
    public JoistSpec? NewJoist { get; set; }

    // ---------------- gjendja
    public PlanTool Tool { get; private set; } = PlanTool.Select;
    public List<string> Sel { get; } = new();
    /// <summary>Hapja e zgjedhur (soleta, një pikë brenda saj).</summary>
    public (string Slab, P2 At)? SelHole { get => _selHole; private set { _selHole = value; SelOpening = null; } }
    (string Slab, P2 At)? _selHole;
    public P2? Base { get; private set; }
    public List<P2> Points { get; } = new();
    public P2 Cursor { get; private set; }
    P2 _raw;
    public SnapHit? Hit { get; private set; }
    public (P2 From, P2 To)? TrackLine { get; private set; }
    public string Typed { get; private set; } = "";
    /// <summary>Kapja aktive e soletës: kulmi ose brinja që po tërhiqet.</summary>
    string _edgeKind = "";
    int _end;
    bool _shift, _ctrl;
    /// <summary>Pamja e provës gjatë veprimit: elementet e ndryshuara (blu) dhe pasojat.</summary>
    public List<PlanEl> Ghost { get; } = new();
    public List<P2> GhostPoly { get; } = new();
    public bool GhostOpen { get; private set; }
    public PlanResult? Preview { get; private set; }
    /// <summary>Pasojat e veprimit të fundit të zbatuar.</summary>
    public PlanResult? Last { get; private set; }
    public string Message { get; internal set; } = "";
    public bool Busy => Base is not null || Points.Count > 0;
    VkProject? _trial;
    /// <summary>Modeli me ndryshimin që po bëhet (elementi nën maus, muri që po vizatohet) para se të vendoset; null kur nuk ka.</summary>
    public VkProject? Trial => Busy || Ghost.Count > 0 || GhostPoly.Count > 0 ? _trial : null;

    /// <summary>Gjeometria u ndryshua (ripikturohet plani) dhe pamja e veprimit u ndryshua (vetëm shtresa sipër).</summary>
    public event Action? Applied;
    public event Action? Changed;

    public PlanEditor(PlanSession s, Level level) { S = s; Open(level); }

    public void Open(Level level) { Level = S.Home(level); Cancel(); NoLoad(); Sel.Clear(); SelHole = null; Refresh(true); }

    /// <summary>Rilexon planin pas një ndryshimi të gjeometrisë (edhe zbrapsje).</summary>
    public void Refresh(bool force = false)
    {
        if (!force && _version == S.Version) return;
        _version = S.Version; _trial = null; Level = S.Home(Same(S.Live.Levels, Level));
        Lv = PlanLevel.Of(S.Live, Level); LinesRead(); Floor = S.FloorOf(Level);
        Sel.RemoveAll(id => Lv.Get(id) is null);
        if (SelHole is { } h && Lv.HoleAt(h.At)?.El.Id != h.Slab) SelHole = null;
        if (SelOpening is { } o && Lv.OpeningAt(o.At)?.El.Id != o.Wall) SelOpening = null;
    }

    /// <summary>I njëjti kat pas një ndryshimi të kateve (çelësi i tij); kur u fshi, ai më afër në lartësi.</summary>
    public static Level Same(IReadOnlyList<Level> levels, Level l) =>
        levels.Contains(l) ? l : levels.FirstOrDefault(x => x.Id == l.Id) ?? levels.OrderBy(x => Math.Abs(x.Elev - l.Elev)).FirstOrDefault() ?? l;

    /// <summary>Zbaton tabelën e kateve si një veprim i vetëm (një Ctrl+Z).</summary>
    public bool SetLevels(LevelTable t)
    {
        Cancel(); if (Tool != PlanTool.Axis) Tool = PlanTool.Select;
        if (t.ToOp() is not { } op) { Message = "Katet nuk kanë ndryshuar"; return false; }
        op.Level = Level.Name;
        return Do(new[] { op });
    }

    /// <summary>Një veprim i modulit "Kullat" mbi seancën: rilexon planin dhe njofton dritaren.</summary>
    public PlanResult Towers(Func<PlanResult> f, string text)
    {
        Cancel(); Tool = PlanTool.Select; int v = S.Version; var r = f();
        if (!r.Ok) { Message = "Nuk u zbatua: " + r.Error; Last = null; Changed?.Invoke(); return r; }
        Last = r; Message = text; if (v != S.Version) { Refresh(); Applied?.Invoke(); }
        return r;
    }

    /// <summary>Hap një kat të kullës, kur i hapuri është i përbashkët ose i një kulle tjetër.</summary>
    public void OpenTower(string name)
    {
        if (Level.Tower != name && S.Live.Levels.Where(l => l.Tower == name).OrderBy(l => l.Elev).FirstOrDefault() is { } l) { Open(l); Applied?.Invoke(); }
    }

    public IEnumerable<PlanEl> Selected => Sel.Select(id => Lv.Get(id)).OfType<PlanEl>();
    public PlanEl? One => Sel.Count == 1 ? Lv.Get(Sel[0]) : null;

    // ================================================================= çfarë preket

    /// <summary>Elementet që ndryshohen bashkë me këtë: gjithë kolona ose muri; trau dhe soleta në katet e grupit TIP.</summary>
    public List<Element> Group(PlanEl e)
    {
        if (e.Cat == Cat.Stair) return StairIds(e);
        if (!All) return new() { e.E };
        if (e.Cat is Cat.Column or Cat.Wall) return PlanLevel.Stack(S.Live, e.E);
        return Levels().Select(l => PlanLevel.Twin(S.Live, e.E, Level, l)).OfType<Element>().Distinct().ToList();
    }
    IEnumerable<Level> Levels() => All ? Linked : new[] { Level };

    /// <summary>
    /// Katet ku del ç'vizatohet këtu: ato të lidhura me katin tip (<see cref="Level.Tip"/>); kur projekti nuk ka lidhje të tilla, grupi TIP i planit
    /// (kate të njëjta njëri mbi tjetrin). Kolonat e një projekti të ri i bëjnë të njëjta edhe kate që nuk janë tip, prandaj lidhja ka përparësi.
    /// </summary>
    public List<Level> Linked
    {
        get
        {
            bool ties = S.Live.Levels.Any(x => x.Tip.Length > 0); var l = !ties && Floor is { Typical: true } f ? f.Levels.ToList() : new List<Level> { Level }; string root = Level.Tip.Length > 0 ? Level.Tip : Level.Id;
            foreach (var x in S.Live.Levels) if ((x.Id == root || x.Tip == root) && l.All(o => o.Id != x.Id)) l.Add(x);
            return l.OrderBy(x => x.Elev).ToList();
        }
    }
    /// <summary>"KATI 1 ÷ KATI 3", ose "KATI 1, KATI 3" kur nuk janë njëri mbi tjetrin; bosh kur kati është më vete.</summary>
    public string LinkedText
    {
        get
        {
            var l = Linked; if (l.Count < 2) return ""; var ch = S.Live.LevelsOf(Level.Tower); int a = ch.FindIndex(x => x.Id == l[0].Id), b = ch.FindIndex(x => x.Id == l[^1].Id);
            return a >= 0 && b - a == l.Count - 1 ? $"{l[0].Name} ÷ {l[^1].Name}" : l.Count > 3 ? $"{l.Count} kate" : string.Join(", ", l.Select(x => x.Name));
        }
    }
    /// <summary>Kuotat e soletës së re: te katet e lidhura ku ajo është tashmë, nuk vihet e dyta.</summary>
    List<double[]> SlabZ(IReadOnlyList<P2> poly)
    {
        var c = Geo.Centroid(poly.ToList()); bool Has(double z) => S.Live.Of(Cat.Slab).Any(e => e.Outline.Count > 2 && Math.Abs(e.Outline[0].Z - z) < 60 && e.Outline.Count == poly.Count && (Geo.Centroid(e.Outline.Select(q => q.XY).ToList()) - c).Len < 100);
        return Levels().Where(l => l == Level || !Has(l.Elev + SlabDrop)).Select(l => new[] { l.Elev + SlabDrop }).ToList();
    }
    List<string> Ids(IEnumerable<PlanEl> els) => els.SelectMany(Group).Select(e => e.Id).Distinct().ToList();

    /// <summary>"gjithë kolona (6 kate)", "KATI 2 ÷ KATI 4", për panelin.</summary>
    public string Scope(PlanEl e, bool all)
    {
        // kolona e modeluar si një copë nëpër disa kate nuk ndryshon dot te një kat i vetëm: thuhet sa kate prek vërtet
        if (!all) return e.Cat is Cat.Column or Cat.Wall && Storeys(e.E) is var own and > 1 ? $"vetëm kjo pjesë ({own} kate)" : "vetëm " + Level.Name;
        if (e.Cat == Cat.Stair) { int k = StairStack(e.E).Count; return k > 1 ? $"gjithë shkalla ({k} kate)" : Level.Name; }
        if (e.Cat is Cat.Column or Cat.Wall)
        {
            int n = PlanLevel.Stack(S.Live, e.E).Sum(Storeys);
            return (e.Cat == Cat.Column ? "gjithë kolona" : "gjithë muri") + (n > 1 ? $" ({n} kate)" : "");
        }
        return LinkedText is { Length: > 0 } lt ? lt : Level.Name;
    }

    /// <summary>Sa kate kalon kolona ose muri: kuotat që ka mbi fundin e vet, deri te maja (copa mund të jetë edhe disa kate e lartë).</summary>
    int Storeys(Element e)
    {
        double z0 = PlanLevel.Base(e), z1 = PlanLevel.Top(e);
        return Math.Max(1, S.Live.LevelsOf(Level.Tower).Count(l => l.Elev > z0 + 500 && l.Elev <= z1 + 300));
    }

    // ================================================================= zgjedhja

    public void SetTool(PlanTool t)
    {
        Cancel();
        Tool = t; Message = "";
        if (t is PlanTool.Column or PlanTool.Beam or PlanTool.Wall or PlanTool.Slab or PlanTool.Line or PlanTool.Stair or PlanTool.Dig or PlanTool.Axis or PlanTool.Load or PlanTool.Found or PlanTool.Ramp or PlanTool.Pool or PlanTool.Text or PlanTool.Dim or PlanTool.Cut or PlanTool.Back) { Sel.Clear(); SelLines.Clear(); SelHole = null; NoDig(); }
        FoundPicked.Clear(); FoundHot.Clear(); FoundTies.Clear();
        if (t != PlanTool.Axis) _grid = null; if (t != PlanTool.Load) NoLoad(); NoDim();
        Update();
    }

    void Cancel() { _trial = null; Base = null; Points.Clear(); _bulge.Clear(); _arcOpen = false; CantAt = null; BayAt.Clear(); EdgeMode = ContourMode.Move; Typed = ""; _edgeKind = ""; _lineGrip = null; _stairGrip = null; _digGrip = null; _cutGrip = null; GhostCut = null; StairDraft = null; RampDraft = null; RampNote = ""; PoolDraft = null; PoolNote = ""; TextDraft = null; _textEl = null; GhostStairs.Clear(); _end = 0; Ghost.Clear(); GhostPoly.Clear(); GhostParts.Clear(); GhostLines.Clear(); GhostLine = null; LineNote = ""; GhostOpen = false; Preview = null; Hit = null; TrackLine = null; NewAt = null; GhostDims.Clear(); }

    void Pick(P2 q, double tol, bool add)
    {
        Message = "";
        if (PickLine(q, tol, add)) return;
        var at = Under(q, tol);
        if ((at.Count == 0 || at.All(e => e.Plate)) && Lv.HoleAt(q) is null && PickDig(q, tol * 2, add)) return;
        if (!add || at.Count > 0) NoDig();
        // hapja e murit nën pikë; klikimi i dytë në të njëjtin vend merr vetë murin
        if (!add && Lv.OpeningAt(q) is { } op && (at.Count == 0 || at[0].Cat == Cat.Wall) && !(SelOpening is { } was && was.Wall == op.El.Id && (was.At - op.At).Len < 1))
        { Sel.Clear(); SelHole = null; SelOpening = (op.El.Id, op.At, op.Sill); return; }
        if (at.Count == 0)
        {
            if (Lv.HoleAt(q) is { } h) { Sel.Clear(); SelHole = (h.El.Id, q); return; }
            if (!add) { Sel.Clear(); SelLines.Clear(); SelHole = null; }
            return;
        }
        SelHole = null;
        // klikimi i dytë në të njëjtin vend: elementi tjetër poshtë
        int i = Sel.Count == 1 ? at.FindIndex(e => e.Id == Sel[0]) : -1;
        var pick = at[(i + 1) % at.Count];
        // shkalla: klikimi i parë merr të gjithë, i dyti vetëm pjesën nën maus (sheshpushimi me konturën e tij), i treti atë poshtë saj
        bool whole = Stair is { } st && Sel.Count > 1 && at.Any(e => st.Els.Any(x => x.Id == e.Id));
        if (whole && !add) { var part = at.First(e => Stair!.Els.Any(x => x.Id == e.Id)); _at[part.Id] = q; Sel.Clear(); SelLines.Clear(); Sel.Add(part.Id); return; }
        // pishina po ashtu: klikimi mbi fundin e merr të gjithë, i dyti vetëm fundin
        if (!add && Pool is { } pl && at.Any(e => e.Id == pl.Slab.Id)) { _at[pl.Slab.Id] = q; Sel.Clear(); SelLines.Clear(); Sel.Add(pl.Slab.Id); return; }
        _at[pick.Id] = q;
        if (add) { if (!Sel.Remove(pick.Id)) PickStair(pick, true); else if (pick.Cat == Cat.Stair && StairOf(pick.Id) is { } rest) Sel.RemoveAll(i => rest.Any(e => e.Id == i)); return; }
        Sel.Clear(); SelLines.Clear(); PickStair(pick, true);
    }

    /// <summary>Zgjedhja me dritare: majtas → djathtas vetëm brenda, djathtas → majtas edhe të prekurat (si në AutoCAD).</summary>
    public void Window(P2 a, P2 b, bool add)
    {
        if (Tool == PlanTool.Load) { WindowLoads(a, b, add); return; }
        if (Tool == PlanTool.Found) { FoundWindow(a, b, add); return; }
        var w = Geo.BoundsOf(new[] { a, b });
        if (!add) { Sel.Clear(); SelLines.Clear(); _at.Clear(); } NoDig();
        foreach (var e in Lv.InWindow(w, b.X < a.X)) if (!Sel.Contains(e.Id)) Sel.Add(e.Id);
        WindowLines(w, b.X < a.X);
        SelHole = null; Message = Sel.Count > 0 ? $"{Sel.Count} elemente{(SelLines.Count > 0 ? $" dhe {LineCount(SelLines.Count)}" : "")} të zgjedhura" : SelLines.Count > 0 ? $"{LineCount(SelLines.Count)} të zgjedhura" : "";
        Changed?.Invoke();
    }

    public void Select(IEnumerable<string> ids) { Sel.Clear(); SelLines.Clear(); NoDig(); _at.Clear(); Sel.AddRange(ids.Where(i => Lv.Get(i) is not null)); SelHole = null; Changed?.Invoke(); }

    /// <summary>Të gjitha si ky: e njëjta kategori, i njëjti seksion.</summary>
    public void SelectLike(PlanEl e) => Select(Lv.Els.Where(o => o.Cat == e.Cat && Math.Abs(o.E.B - e.E.B) < 1 && Math.Abs(o.E.H - e.E.H) < 1 && (!e.Plate || PlanSheet.KindOf(o.E) == PlanSheet.KindOf(e.E))).Select(o => o.Id));

    // ================================================================= kapjet

    /// <summary>
    /// Pikat e kapjes të elementit të zgjedhur: 9 pika te kolona, trau, muri; te soleta kulmet, meset e brinjëve dhe qendra.
    /// Kind: "lëviz" (pika bazë), "skaji" (shtrihet), "kulmi", "brinja", "harku".
    /// </summary>
    public List<(P2 At, string Kind, int Index)> GripsOf(PlanEl e)
    {
        var res = new List<(P2, string, int)>();
        var g = e.Grips();
        if (e.Cat == Cat.Stair && !OneLanding) return new() { (e.C, "lëviz", 4) };
        if (e.Plate || e.Cat == Cat.Stair)
        {
            // kulmet e vërteta; pikat brenda një harku nuk janë kulme, harku ka një pikë në mes (rrezja)
            var c = Contour.Of(e.Poly);
            for (int i = 0; i < c.Count; i++)
            {
                res.Add((c[i], "kulmi", i));
                if (c.N[i].Bulge != 0) res.Add((c.Mid(i), "harku", i)); else if (c.Chord(i) > 400) res.Add((c.Mid(i), "brinja", i));
            }
            // sheshpushimi: skajet ku mbërrijnë krahët mbeten ku janë
            if (e.Cat == Cat.Stair) { if (StairOf(e.Id) is { } sg) foreach (var f in sg.Where(StairForms.IsFlight)) foreach (var end in new[] { f.P1.XY, f.P2.XY }) { double w = StairPlan.WidthOf(f) / 2 + 30; var n = (f.P2.XY - f.P1.XY).Unit; res.RemoveAll(x => Math.Abs((x.Item1 - end).Dot(n)) < 30 && Math.Abs((x.Item1 - end).Dot(n.Perp)) < w); } return res; }
            res.Add((Geo.Inside(e.Poly, g[4]) ? g[4] : Geo.Centroid(e.Poly), "lëviz", 4));
            return res;
        }
        for (int i = 0; i < 9; i++) res.Add((g[i], e.Line && i is 3 or 5 ? "skaji" : "lëviz", i));
        return res;
    }

    (P2 At, string Kind, int Index)? GripAt(P2 q, double tol)
    {
        if (NodesNow) return null;          // pamja analitike: kapen pikat e modelit, jo trupat
        if (SelOpening is { } so) return (so.At - q).Len <= tol ? (so.At, "lëviz", 4) : null;
        if (OneLine is { } ln) { var lg = ln.Grips().Where(x => (x.At - q).Len <= tol).OrderBy(x => (x.At - q).Len).ToList(); return lg.Count > 0 ? lg[0] : null; }
        if (OneDig is { } dg) { var gg = GripsOf(dg).Where(x => (x.At - q).Len <= tol).OrderBy(x => (x.At - q).Len).ToList(); return gg.Count > 0 ? gg[0] : null; }
        if (Stair is { Spec: { } sp }) { var sg = StairGrips(sp).Where(x => (x.At - q).Len <= tol).OrderBy(x => (x.At - q).Len).ToList(); return sg.Count > 0 ? sg[0] : null; }
        if (One is not { } e) return null;
        var g = GripsOf(e).Where(x => (x.At - q).Len <= tol).OrderBy(x => (x.At - q).Len).ToList();
        return g.Count > 0 ? g[0] : null;
    }

    P2 BasePoint(PlanEl e) => e.Plate ? GripsOf(e)[^1].At : e.Grips()[Math.Clamp(Grip, 0, 8)];

    // ================================================================= mausi

    public void Move(P2 q, double tol, bool shift = false, bool ctrl = false)
    {
        _raw = q; _shift = shift; _ctrl = ctrl; _tol = tol;
        Track(); OnWall(); Hover();
        Update();
    }
    double _tol = 100;

    bool OrthoNow => Ortho != _shift;
    P2? From => Tool is PlanTool.Text or PlanTool.Dim or PlanTool.Back ? null : CutFrom is { } cf ? cf : Points.Count > 0 ? Points[^1] : Base;

    /// <summary>Drejtimet e ORTO-s përveç X dhe Y: akset pranë pikës bazë; pa akse aty, këndi i elementit të zgjedhur.</summary>
    List<double> OrthoAlong(P2 from)
    {
        var l = PlanSnap.AxisAngles(S.Live.Grids, from, 600); if (l.Count > 0 || Base is null) return l;
        return Selected.Take(1).Select(e => e.Cat == Cat.Column ? PlanSnap.Fold(new P2(1, 0).Rot(e.E.Angle)) : e.Line ? PlanSnap.Fold(e.B - e.A) : 0).Where(d => Math.Abs(d) > 0.05).ToList();
    }

    /// <summary>Kursori i ngjitur dhe i drejtuar: ngjitja e pikës ka përparësi, pastaj orto/polar, hapi dhe gjurmimi.</summary>
    void Track()
    {
        var q = _raw; Hit = null; TrackLine = null;
        var from = RadiusField || StairGrip ? null : From; bool rect = RectNow;
        bool wants = Tool is not (PlanTool.Select or PlanTool.JoistAxis or PlanTool.JoistEdge or PlanTool.Text or PlanTool.Dim) && !LoadPick && (Tool != PlanTool.Found || FoundMode is FoundMode.Ties or FoundMode.Pit) || Base is not null;
        ISet<string>? skip = Base is not null && Tool is PlanTool.Move or PlanTool.Stretch or PlanTool.Rotate ? MovingIds() : null;
        if (Tool == PlanTool.Back) { Hit = UnderMode == UnderMode.None ? null : UnderSnap(q); Cursor = Hit?.At ?? q; return; }
        if (wants && SnapOn && _snap is not null) Hit = _snap.Find(q, _tol, Modes, from, skip);
        // vijat e sfondit: pikat e tyre para faqeve dhe akseve të strukturës, vijat pas tyre
        if (wants && SnapOn && Hit is null or { Mode: SnapMode.Face or SnapMode.Axis } && S.Notes.Unders.Count > 0 && UnderFind(q, _tol, Modes) is { } bk && (Hit is null || bk.Hit.Mode is not SnapMode.Face)) Hit = bk.Hit;
        bool ortho = OrthoNow && !rect && from is not null && Tool != PlanTool.Rotate;
        bool point = Hit is { Mode: not (SnapMode.Face or SnapMode.Axis) };
        if (Hit is { } h)
        {
            if (!ortho) { Cursor = h.At; if (point) return; }
            else
            {
                // orto me ngjitje: si në AutoCAD, distanca merret nga pika e ngjitur, drejtimi mbetet X, Y ose i akseve
                Cursor = PlanSnap.Constrain(from!.Value, h.At, true, along: OrthoAlong(from.Value));
                return;
            }
        }
        else Cursor = q;
        if (from is { } f && !rect)
        {
            if (ortho || Polar) Cursor = PlanSnap.Constrain(f, Hit?.At ?? q, ortho, PolarStep, along: ortho ? OrthoAlong(f) : null);
            if (StepOn && Hit is null) Cursor = PlanSnap.Step(f, Cursor, StepMm);
        }
        else if (from is { } r && StepOn && Hit is null) Cursor = PlanSnap.Step(r, Cursor, StepMm);
        if (wants && TrackOn && Hit is null && !ortho && _snap?.Track(q, _tol, 12000, skip) is { } t) { Cursor = t.At; TrackLine = (t.From, t.At); }
    }

    HashSet<string> MovingIds() => _edgeKind.Length > 0 || SelHole is not null ? new() : Sel.Concat(SelLines.Select(i => "~" + i)).ToHashSet();

    /// <summary>Klikimi i majtë.</summary>
    public void Click(P2 q, double tol, bool shift = false, bool ctrl = false)
    {
        Message = "";     // mesazhi i këtij klikimi, jo i të mëparshmit
        Move(q, tol, false, ctrl);
        if (_cutsMode) { CutClick(tol); Track(); Update(); return; }
        if (JoistClick()) { Track(); Update(); return; }
        if (Tool is PlanTool.Measure or PlanTool.Area) { MeasureClick(tol); Track(); Update(); return; }
        if (Tool == PlanTool.Opening) { OpeningClick(); return; }
        if (Tool == PlanTool.Dig) { DigClick(); Track(); Update(); return; }
        if (Tool == PlanTool.Axis) { AxisClick(tol); Track(); Update(); return; }
        if (Tool == PlanTool.Load) { LoadClick(tol, shift || ctrl); Track(); Update(); return; }
        if (Tool == PlanTool.Found) { FoundClick(shift || ctrl); Track(); Update(); return; }
        if (Tool == PlanTool.Ramp) { RampPoint(Cursor); Track(); Update(); return; }
        if (Tool == PlanTool.Pool) { PoolClick(tol); Track(); Update(); return; }
        if (Tool == PlanTool.Text) { TextClick(tol); Update(); return; }
        if (Tool == PlanTool.Dim) { DimClick(tol); Update(); return; }
        if (Tool == PlanTool.Back) { UnderClick(); Track(); Update(); return; }
        if (SlabClick(tol)) { Track(); Hover(); Update(); return; }
        switch (Tool)
        {
            case PlanTool.Select when Base is null:
                if (!shift && GripAt(q, tol) is { } g) { StartGrip(g); break; }
                Pick(q, tol * 0.4, shift || ctrl);      // Shift ose Ctrl: disa bashkë, si te fleta
                break;
            case PlanTool.Select or PlanTool.Move or PlanTool.Copy or PlanTool.Stretch or PlanTool.Rotate or PlanTool.Mirror or PlanTool.Array:
                if (Base is null)
                {
                    if (Sel.Count == 0 && SelLines.Count == 0 && SelHole is null && SelOpening is null && OneDig is null) { Pick(q, tol * 0.4, false); if (Sel.Count == 1) Message = ""; break; }
                    if (OneDig is { } dn && GripAt(q, tol) is null) { StartDig(GripsOf(dn)[^1]); break; }
                    if (Tool == PlanTool.Mirror) { Base = Cursor; break; }
                    if (Ring) { Commit(Cursor); break; }
                    if (GripAt(q, tol) is { } g2) StartGrip(g2, Tool);
                    else if (Tool == PlanTool.Stretch) StartStretch(Cursor);
                    else Base = Cursor;
                }
                else Commit(Cursor);
                break;
            case PlanTool.Column: Commit(Cursor); break;
            default:
                if (Points.Count > 0) { Commit(Cursor); break; }
                Points.Add(Cursor);
                break;
        }
        Track(); OnWall(); Update();
    }

    /// <summary>Pse pika e dytë nuk vendosi gjë: arsyeja e mjetit, ose <paramref name="tiny"/> kur është tepër afër. Klikimi i dyfishtë në të njëjtin vend nuk thotë gjë.</summary>
    string Refused(P2 q, string what, string why, string tiny) => why.Length > 0 ? $"{what}: {why}" : Points.Count > 0 && (q - Points[^1]).Len < 1 ? "" : $"{what}: {tiny}";

    void StartGrip((P2 At, string Kind, int Index) g, PlanTool tool = PlanTool.Select)
    {
        if (g.Kind.StartsWith('~')) { StartLineGrip(g, tool); return; }
        if (g.Kind.StartsWith('^')) { StartDig(g); return; }
        if (g.Kind.StartsWith('§')) { if (tool is PlanTool.Select or PlanTool.Stretch) StartStairGrip(g); else Base = g.At; return; }
        _edgeKind = g.Kind is "kulmi" or "brinja" or "harku" && tool is PlanTool.Select or PlanTool.Stretch ? g.Kind : "";
        Base = g.At; EdgeMode = g.Kind == "harku" ? ContourMode.Arc : ContourMode.Move;
        if (_edgeKind.Length > 0) { Tool = PlanTool.Stretch; return; }
        if (g.Kind == "skaji" && tool is PlanTool.Select or PlanTool.Stretch) { StartStretch(g.At); return; }
        Grip = g.Index;
        if (tool == PlanTool.Select) Tool = PlanTool.Move;
    }

    void StartDig((P2 At, string Kind, int Index) g) { Base = g.At; _digGrip = (g.Kind, g.Index); Tool = g.Kind == "^lëviz" ? PlanTool.Move : PlanTool.Stretch; }

    void StartStretch(P2 q)
    {
        if (One is not { Line: true } e) { Message = "Shtrirja: zgjidh një tra, një mur ose një kulm/brinjë solete"; return; }
        _end = (q - e.A).Len <= (q - e.B).Len ? 1 : 2;
        Base = _end == 1 ? e.A : e.B; Tool = PlanTool.Stretch;
    }

    /// <summary>Fillon lëvizjen (ose kopjen, rrotullimin) e zgjedhjes nga pika bazë e panelit: tasti M, butoni, menuja.</summary>
    public void Start(PlanTool t)
    {
        SetTool(t);
        if (t is PlanTool.Mirror or PlanTool.Array)
        {
            string no = SelHole is not null || SelOpening is not null ? "Hapja pasqyrohet dhe përsëritet bashkë me murin ose soletën e saj" : OneDig is not null ? "Gropa: lëvize (M) ose kap një pikë blu" : "";
            if (no.Length > 0) { Tool = PlanTool.Select; Message = no; Update(); return; } if (t == PlanTool.Mirror || Ring) { Update(); return; }
        }
        if (OneDig is { } dg) { if (t == PlanTool.Move) StartDig(GripsOf(dg)[^1]); else if (t != PlanTool.Stretch) { Tool = PlanTool.Select; Message = "Gropa: lëvize (M) ose kap një pikë blu"; } Update(); return; }
        if (SelHole is { } h) { Base = h.At; Update(); return; }
        if (SelOpening is { } o) { if (t == PlanTool.Move) Base = o.At; else Tool = PlanTool.Select; Update(); return; }
        if (t is PlanTool.Move or PlanTool.Copy or PlanTool.Rotate or PlanTool.Array && Selected.FirstOrDefault() is { } e) { Base = BasePoint(e); Update(); }
        else if (t is PlanTool.Move or PlanTool.Copy or PlanTool.Rotate or PlanTool.Array && LinesOf().FirstOrDefault() is { } l) { Base = l.C; Update(); }
    }

    // ================================================================= tastiera

    /// <summary>Një shkronjë te kutia pranë mausit; true kur u mor.</summary>
    public bool Type(char c)
    {
        if (Tool is PlanTool.Text or PlanTool.Dim) return false;
        if (!Busy && Tool is not (PlanTool.Column or PlanTool.Opening) && !(Tool == PlanTool.Slab && SlabForm == SlabForm.Cantilever)) return false;
        if (!(char.IsDigit(c) || c is ',' or '.' or '-' or '<' or ';' or '@')) return false;
        Typed += c; Update(); return true;
    }

    public bool Key(string key)
    {
        if (_cutsMode && CutKey(key)) return true;
        if (NodeKey(key)) return true;
        switch (key)
        {
            case "Back": if (Typed.Length == 0) { if (!DropPoint()) return false; Track(); Update(); return true; } Typed = Typed[..^1]; Update(); return true;
            case "Tab":
                if (Tool == PlanTool.Dim) { if (DimEls.Count == 0) return false; DimTurn(); return true; }
                if (Typed.Length > 0 && !RadiusField && !StairGrip && !Typed.Contains('<') && !Typed.Contains(';')) { Typed += RectNow ? ';' : '<'; Update(); return true; }
                if (Typed.Length == 0 && NextPoint()) { Update(); return true; }
                return Busy;
            case "Enter":
                if (Tool == PlanTool.Text) return false;
                if (Tool == PlanTool.Dim) { if (DimEls.Count == 0) return false; DimPut(); Update(); return true; }
                if (Typed.Length > 0) { Enter(); return true; }
                if (Tool == PlanTool.Slab && SlabForm != SlabForm.Poly && Points.Count > 0) { Finish(); Track(); Update(); return true; }
                if (Tool == PlanTool.Slab && Points.Count > 2) { if (_arcOpen) CloseArc(Cursor); if (Points.Count > 2) Finish(); Update(); return true; }
                if (Tool is PlanTool.Measure or PlanTool.Area) { if (!Busy) return false; MeasureEnd(); Update(); return true; }
                if (Tool == PlanTool.Line) { if (Points.Count == 0) return false; LineEnd(); Track(); Update(); return true; }
                if (Tool == PlanTool.Dig) { DigEnd(); Track(); Update(); return true; }
                if (Tool == PlanTool.Axis) { if (!Busy) return false; AxisGo(); Track(); Update(); return true; }
                if (Tool == PlanTool.Load) { if (!Busy) return false; LoadEnd(); Track(); Update(); return true; }
                if (Tool == PlanTool.Found) { if (Points.Count > 0) FoundClick(false); else FoundEnd(); Track(); Update(); return true; }
                if (Tool == PlanTool.Ramp) { if (!Busy) return false; RampEnd(); Track(); Update(); return true; }
                if (Tool == PlanTool.Pool) { if (!Busy) return false; PoolEnd(); Track(); Update(); return true; }
                if (Busy && Tool != PlanTool.Slab) { Commit(Cursor); Track(); Update(); return true; }
                if (Tool == PlanTool.Column && GhostPoly.Count > 2) { Commit(Cursor); Track(); Update(); return true; }
                if (Tool == PlanTool.Opening && NewAt is not null) { OpeningClick(); return true; }
                if (Tool == PlanTool.Slab && (CantAt is not null || BayAt.Count > 0)) { Finish(); Track(); Hover(); Update(); return true; }
                return false;
            case "Escape":
                if (Typed.Length > 0) Typed = "";
                else if (Busy) { bool keep = Tool is PlanTool.Column or PlanTool.Beam or PlanTool.Wall or PlanTool.Slab or PlanTool.Hole or PlanTool.Measure or PlanTool.Area or PlanTool.Line or PlanTool.Stair or PlanTool.Dig or PlanTool.Axis or PlanTool.Load or PlanTool.Found or PlanTool.Ramp or PlanTool.Pool or PlanTool.Text or PlanTool.Cut; Cancel(); if (!keep) Tool = PlanTool.Select; }
                else if (Tool == PlanTool.Dim && DimEls.Count > 0) NoDim();
                else if (Measured is not null) Measured = null;
                else if (_grid is not null) _grid = null;
                else if (Tool == PlanTool.Load && LoadBack()) { }
                else if (Tool == PlanTool.Found && FoundPicked.Count > 0) FoundPicked.Clear();
                else if (Tool != PlanTool.Select) Tool = PlanTool.Select;
                else { Sel.Clear(); SelLines.Clear(); SelHole = null; NoDig(); }
                Track(); Message = ""; Update(); return true;
            case "Delete": if (EdgeKind == "kulmi") EdgeOnce(ContourOps.Remove); else Delete(); return true;
        }
        return false;
    }

    /// <summary>Shigjetat: 1 cm (Shift 10 cm); shtypjet e njëpasnjëshme janë një ndryshim.</summary>
    public void Nudge(int x, int y, bool big)
    {
        if (_cutsMode) { CutNudge(new P2(x, y) * (big ? 100 : 10)); return; }
        if (NodeNudge(x, y, big)) return;
        if (Tool == PlanTool.Axis && !Busy && SelGrid is { } ag)
        {
            var n = ag.C is null ? FamilyOf(ag)?.N ?? new P2(1, 0) : new P2(1, 0); double by = new P2(x, y).Dot(n) * (big ? 100 : 10); if (Math.Abs(by) >= 0.5 && AxisOp(ag, by) is { } aop) Do(new[] { aop }, "aksi-shigjetat"); return;
        }
        if (Tool == PlanTool.Load) { if (!Busy) NudgeLoad(new P2(x, y) * (big ? 100 : 10)); return; }
        if (Busy || Sel.Count == 0 && SelLines.Count == 0 && SelOpening is null && OneDig is null) return;
        var v = new P2(x, y) * (big ? 100 : 10);
        if (OneDig is not null) { EditDig(c => { c.P = c.P.Select(p => R(p + v)).ToList(); c.FromRaft = false; }, VText(v), "gropa-shigjetat"); return; }
        if (SelLines.Count > 0) { Shift(v, PlanTool.Move, "vija-shigjetat"); return; }
        Do(new[] { MoveOp(v) }, "shigjetat");
    }

    void Enter()
    {
        string t = Typed;
        if (Tool == PlanTool.Axis && Points.Count == 0) { AxisGo(); Track(); Update(); return; }
        if (Tool == PlanTool.Opening) { if (TypedOpening() is not { } at) { Message = $"'{t}' nuk lexohet: shkruaj largësinë në cm"; Update(); return; } Typed = ""; NewAt = at; OpeningClick(); return; }
        if (Tool == PlanTool.Mirror) { if (Num1(t) is not { } deg || Math.Abs(deg) > 360 || Base is not { } mb) { Message = $"'{t}' nuk lexohet: shkruaj këndin e boshtit në gradë"; Update(); return; } Typed = ""; Mirrored(mb, deg); return; }
        if (Tool == PlanTool.Rotate)
        {
            if (!double.TryParse(t.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var a) || Math.Abs(a) > 360) { Message = $"'{t}' nuk lexohet: shkruaj këndin në gradë"; Update(); return; }
            Typed = ""; Rotate(a); return;
        }
        if (StairGrip) { if (_stairGrip!.Value.Kind == "§pushimi" ? TypedR() is null : TypedDeg() is null) { Message = $"'{t}' nuk lexohet: shkruaj {(_stairGrip.Value.Kind == "§pushimi" ? "thellësinë në cm" : "këndin në gradë")}"; Update(); return; } Commit(Cursor); Typed = ""; Update(); return; }
        if (DigEdge) { if (TypedR() is null) { Message = $"'{t}' nuk lexohet: shkruaj sa cm lëviz ana"; Update(); return; } Commit(Cursor); Typed = ""; Update(); return; }
        if (SlabEnter()) { Track(); Hover(); Update(); return; }
        if (LineArc) { if (TypedR() is null) { Message = $"'{t}' nuk lexohet: shkruaj rrezen në cm"; Update(); return; } Commit(Cursor); Typed = ""; Update(); return; }
        if (ContourArc) { if (TypedR() is null) { Message = $"'{t}' nuk lexohet: shkruaj rrezen në cm"; Update(); return; } Commit(Cursor); Typed = ""; Update(); return; }
        var f = From ?? Cursor;
        if (PlanSnap.Typed(t, Cursor - f) is not { } v) { Message = $"'{t}' nuk lexohet: 20, 12,5, 20<45 ose 20;-15 (cm)"; Update(); return; }
        // hapja: përmasat e shkruara shkojnë nga ana e kursorit
        if (RectNow && t.Contains(';') && !t.StartsWith('@')) v = BoxBy(v, Cursor - f);
        Typed = "";
        if (Tool is PlanTool.Measure or PlanTool.Area) { Points.Add(f + v); Cursor = f + v; Update(); return; }
        if (Tool == PlanTool.Slab) { Cursor = f + v; if (SlabForm == SlabForm.Rect && Points.Count > 0) Finish(); else AddPoint(f + v); Update(); return; }
        if (Tool == PlanTool.Line) { Cursor = f + v; LinePoint(f + v); Update(); return; }
        if (Tool == PlanTool.Dig) { Cursor = f + v; DigPoint(f + v); Update(); return; }
        if (Tool == PlanTool.Axis) { Cursor = f + v; AxisGo(); Track(); Update(); return; }
        if (Tool == PlanTool.Load) { Cursor = f + v; LoadPoint(); Track(); Update(); return; }
        if (Tool == PlanTool.Ramp) { Cursor = f + v; RampPoint(f + v); Update(); return; }
        if (Tool == PlanTool.Found && FoundMode == FoundMode.Pit) { Cursor = f + v; PitClick(); Track(); Update(); return; }
        if (Tool == PlanTool.Pool) { Cursor = f + v; if (PoolForm == PoolForm.Rect && Points.Count > 0) PoolEnd(); else AddPoint(f + v); Update(); return; }
        Commit(f + v); Update();
    }

    // ================================================================= ndryshimet

    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    string NameOf(IEnumerable<PlanEl> els) { var l = els.Take(3).Select(e => S.Name(e.E)).ToList(); int n = els.Count(); return string.Join(", ", l) + (n > 3 ? $" … ({n})" : ""); }
    static string VText(P2 v) => Math.Abs(v.Y) < 0.5 ? $"{(v.X < 0 ? "−" : "+")}{Cm(Math.Abs(v.X))} cm sipas X" : Math.Abs(v.X) < 0.5 ? $"{(v.Y < 0 ? "−" : "+")}{Cm(Math.Abs(v.Y))} cm sipas Y" : $"{Cm(v.X)}; {Cm(v.Y)} cm";
    static P2 R(P2 v) => new(Math.Round(v.X, 1), Math.Round(v.Y, 1));

    PlanOp MoveOp(P2 v, PlanTool t = PlanTool.Move)
    {
        v = R(v);
        if (SelHole is { } h)
            return new PlanOp { Kind = PlanKinds.HoleMove, Ids = Ids(new[] { Lv.Get(h.Slab)! }), Base = h.At, Dx = v.X, Dy = v.Y, Level = Level.Name, Text = $"Hapja në {S.Name(Lv.Get(h.Slab)!.E)} → {VText(v)}" };
        if (SelOpening is { } so) return OpeningMove(so, v);
        var els = Selected.ToList(); var ids = Ids(els); if (_edgeKind.Length == 0 && _end == 0) ids = WithPits(ids);
        if (t == PlanTool.Copy || t == PlanTool.Move && _ctrl && Base is not null)
            return new PlanOp { Kind = PlanKinds.Copy, Ids = ids, New = S.NewIds(ids.Count), Dx = v.X, Dy = v.Y, Level = Level.Name, Text = $"{NameOf(els)} kopje {VText(v)}" };
        if (_edgeKind.Length > 0)
            return new PlanOp { Kind = _edgeKind == "kulmi" ? PlanKinds.Vertex : PlanKinds.Edge, Ids = ids, Base = Base, Dx = v.X, Dy = v.Y, Level = Level.Name, Text = $"{NameOf(els)} {_edgeKind} {VText(v)}" };
        if (_end > 0)
            return new PlanOp { Kind = PlanKinds.Stretch, Ids = ids, End = _end, Dx = v.X, Dy = v.Y, Level = Level.Name, Text = $"{NameOf(els)} skaji {VText(v)}" };
        return new PlanOp { Kind = PlanKinds.Move, Ids = ids, Dx = v.X, Dy = v.Y, Follow = Follow, Level = Level.Name, Text = $"{NameOf(els)} → {VText(v)}" };
    }

    internal const string HasWall = "këtu ka tashmë mur", HasColumn = "këtu ka tashmë kolonë";

    /// <summary>Katet ku kolona e re ka vend: një kolonë nuk vihet mbi një tjetër (klikimi i dyfishtë do t'i numëronte dy herë peshën dhe hekurin).</summary>
    List<double[]> NoColumn(List<double[]> zs, P2 c, double b, double h)
    {
        static double Least(double b, double h) => h > 0 ? Math.Min(b, h) : b;
        double w = Least(b, h); var near = S.Live.Of(Cat.Column).Where(e => ((e.P1.XY + e.P2.XY) * 0.5 - c).Len < 3000).ToList();
        bool Has(double[] z) => near.Any(e => { double z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z), m = (Math.Max(z0, z[0]) + Math.Min(z1, z[1])) / 2, t = z1 - z0 > 1 ? (m - e.P1.Z) / (e.P2.Z - e.P1.Z) : 0;
                                                     return Math.Min(z1, z[1]) - Math.Max(z0, z[0]) > 199 && (e.P1.XY + (e.P2.XY - e.P1.XY) * t - c).Len < (e.B > 0 ? Math.Min(w, Least(e.B, e.H)) : w) / 2; });
        return zs.Where(z => !Has(z)).ToList();
    }

    /// <summary>Elementi i ri deri te pika q; trau dhe muri: edhe skajet e mureve ose trarëve ku lidhen (qoshet).</summary>
    List<PlanOp> AddOps(P2 q)
    {
        if (Tool is PlanTool.Beam or PlanTool.Wall) return Points.Count > 0 ? LineOps(Points[^1], q) : new();
        if (Tool == PlanTool.Stair) return StairOps(q);
        return AddOp(q) is { } op ? new() { op } : new();
    }

    PlanOp? AddOp(P2 q)
    {
        var zs = new List<double[]>();
        switch (Tool)
        {
            case PlanTool.Column:
                foreach (var (a, b) in Storeys(q)) zs.Add(new[] { a, b });
                if (zs.Count == 0) { LineNote = "nuk ka kat sipër: shtoje te \"Katet…\""; return null; }
                if ( (zs = NoColumn(zs, ColCenter(q), ColBox.B, ColRound ? 0 : ColBox.H)).Count == 0)
                {
                    // kolona mbaron te kjo kuotë dhe klikimi me "gjithë katet" merr katet e saj: për ta vazhduar lart duhet kati i këtij plani
                    var up = S.Live.LevelsOf(Level.Tower); bool ends = All && up.IndexOf(Level) is >= 0 and var i && i + 1 < up.Count && !S.Live.Of(Cat.Column).Any(e => Math.Min(e.P1.Z, e.P2.Z) > Level.Elev - 300 && (e.P1.XY - ColCenter(q)).Len < 300);
                    LineNote = ends ? $"{HasColumn} deri këtu; për ta vazhduar lart zgjidh \"vetëm {Level.Name}\"" : HasColumn; return null;
                }
                return new PlanOp { Kind = PlanKinds.AddColumn, New = S.NewIds(zs.Count), Z = zs, Poly = new() { R(ColCenter(q)) }, B = ColBox.B, H = ColRound ? 0 : ColBox.H, Shape = ColOutline, Angle = ColAngle, Level = Level.Name,
                                    Text = $"+ kolonë {ColShapes.TypeOf(ColBox.B, ColRound ? 0 : ColBox.H, ColOutline)[2..].Replace('x', '×')} {GridRef.Label(S.Live, q)}".TrimEnd() + SpanText(zs) };
            case PlanTool.Hole when Points.Count > 0:
            {
                var b = Geo.BoundsOf(new[] { Points[0], q });
                var poly = new List<P2> { R(b.Min), R(new P2(b.MaxX, b.MinY)), R(b.Max), R(new P2(b.MinX, b.MaxY)) };
                // soletat nën hapje: ato që e përmbajnë qendrën, ose ku bie një qoshe
                var on = Lv.Els.Where(e => e.Cat == Cat.Slab && e.Poly.Count >= 3 && poly.Append(b.Center).Any(v => Geo.Inside(e.Poly, v))).ToList();
                if (on.Count == 0) return null;
                return new PlanOp { Kind = PlanKinds.Hole, Ids = Ids(on), Poly = poly, Level = Level.Name, Text = $"+ hapje {Cm(b.W)}×{Cm(b.H)} në {NameOf(on)}" };
            }
            case PlanTool.Slab:
                if (SlabPoly(q) is not { } sp) return null;
                if (NewSlab == SlabKind.Raft)
                    return new PlanOp { Kind = PlanKinds.AddSlab, Ground = true, New = S.NewIds(1), Z = new() { new[] { FoundZ + SlabDrop } }, Poly = sp.Select(R).ToList(), B = RaftH, Type = SlabTypes.TypeOf(NewSlab, RaftH), Level = Level.Name, Text = NewSlabText(sp) };
                zs.AddRange(SlabZ(sp));
                return new PlanOp { Kind = PlanKinds.AddSlab, New = S.NewIds(zs.Count), Z = zs, Poly = sp.Select(R).ToList(), B = SlabH, Type = SlabTypes.TypeOf(NewSlab, SlabH), Joist = NewJoist?.Copy(), Level = Level.Name, Text = NewSlabText(sp) + InFloors(zs.Count) };
        }
        return null;
    }

    // ================================================================= trau dhe muri me një vijë

    /// <summary>Pamja e pjesëve të traut ose murit që po vizatohet.</summary>
    public List<List<P2>> GhostParts { get; } = new();
    /// <summary>Vija që klikohet, kur nuk është mesi i elementit.</summary>
    public (P2 A, P2 B)? GhostLine { get; private set; }
    /// <summary>"3 pjesë: 420 | 500 | 380 cm, te K2 dhe M1", për rreshtin e gjendjes.</summary>
    public string LineNote { get; private set; } = "";
    /// <summary>Emri i pikës së vendosjes që është zgjedhur, për panelin dhe rreshtin e gjendjes.</summary>
    public string LocName => (Loc switch { LineLoc.Outer => "nga faqja e jashtme", LineLoc.Inner => "nga faqja e brendshme", _ => "nga mesi" }) + (Tool == PlanTool.Beam && Upstand ? ", i përmbysur" : "");

    /// <summary>Pika tjetër e vendosjes (Tab): kolona dhe trau 5 pika (qendra dhe 4 cepat), muri 3 vija.</summary>
    bool NextPoint()
    {
        switch (Tool)
        {
            case PlanTool.Column: int[] c = { 4, 0, 2, 8, 6 }; Grip = c[(Array.IndexOf(c, Grip) + 1) % 5]; return true;
            case PlanTool.Wall: Loc = (LineLoc)(((int)Loc + 1) % 3); return true;
            case PlanTool.Stair when !StairBoxNow: if (Points.Count == 0) StairSide = StairSide == 0 ? -1 : StairSide < 0 ? 1 : 0; else StairRight = !StairRight; return true;
            case PlanTool.Ramp: if (Points.Count == 0) FlipRamp(); else RampLine = (RampLine)(((int)RampLine + 1) % 3); return true;
            case PlanTool.Pool when PoolForm != PoolForm.Poly || Points.Count == 0: PoolFace = PoolFace == PoolFace.Water ? PoolFace.Outer : PoolFace.Water; return true;
            case PlanTool.Slab or PlanTool.Line or PlanTool.Pool when PolyNow && !_arcOpen: ArcNext = !ArcNext; return true;
            case PlanTool.Stretch when EdgeKind.Length > 0:
                EdgeMode = EdgeMode switch { ContourMode.Move => _edgeKind == "kulmi" ? ContourMode.Arc : ContourMode.Point, ContourMode.Point => ContourMode.Arc, _ => ContourMode.Move }; return true;
            case PlanTool.Beam:
                (Loc, Upstand) = (Loc, Upstand) switch { (LineLoc.Mid, _) => (LineLoc.Outer, false), (LineLoc.Outer, false) => (LineLoc.Inner, false), (LineLoc.Inner, false) => (LineLoc.Outer, true), (LineLoc.Outer, true) => (LineLoc.Inner, true), _ => (LineLoc.Mid, false) };
                return true;
            default: return false;
        }
    }

    P2? _mid; int _midAt = -1; Level? _midLv;
    P2? Mid() { if (_midAt != S.Version || _midLv != Level) { _mid = LineDraw.Center(Lv); _midAt = S.Version; _midLv = Level; } return _mid; }

    /// <summary>Boshti i elementit të ri për vijën a→b, i lidhur te kolonat dhe te muret ose trarët e tjerë.</summary>
    (P2 A, P2 B, List<(Element E, int End, P2 V)> Others) Axis(P2 a, P2 b, double w, Cat cat)
    {
        var v = LineDraw.Shift(a, b, w, Loc, LocOff, _inside is { } side ? side(a, b) : Mid()); a += v; b += v;
        var j = LineDraw.Joined(Lv.Els.Where(e => e.Cat == cat && !e.Below).Select(e => e.E), a, b, w);
        var u = (b - a).Unit;
        return ((j.A - a).Len > 0.5 ? j.A : LineDraw.ToColumn(Lv, a, u, w), (j.B - b).Len > 0.5 ? j.B : LineDraw.ToColumn(Lv, b, u, w), j.Others);
    }

    /// <summary>Kuota e majës së traut të ri: me soletën; i përmbysur: fundi me fundin e soletës.</summary>
    double BeamTop(Level l, P2 q)
    {
        if (!Upstand) return l.Elev;
        var at = PlanLevel.Of(S.Live, l).Els.Where(e => e.Cat == Cat.Slab && Geo.DistToPoly(e.Poly, q) < 600 | Geo.Inside(e.Poly, q)).Select(e => e.E.B).DefaultIfEmpty(200).Max();
        return l.Elev - at + BeamH;
    }

    /// <summary>Muri që po vizatohet mbyll një kafaz: vija nuk vazhdon më.</summary>
    bool _closed;

    List<PlanOp> LineOps(P2 a, P2 b)
    {
        var ops = new List<PlanOp>(); LineNote = "";
        if ((b - a).Len < 100) return ops;
        if (Tool == PlanTool.Wall)
        {
            var w = Axis(a, b, WallT, Cat.Wall); var zs = WallZ(w.A, w.B); if (zs.Count == 0) return ops;
            // katet ku ka tashmë mur në këtë vend (muri i bazamentit poshtë) mbeten si janë
            var free = zs.Select(z => LineDraw.Unwalled(S.Live, w.A, w.B, z[0], z[1])).ToList(); if (free.All(q => q.Count == 0)) { LineNote = HasWall; return ops; }
            var ids0 = S.NewIds(free.Sum(q => q.Count)); int used = 0;
            foreach (var g in free.Select((q, i) => (Parts: q, Z: zs[i])).Where(q => q.Parts.Count > 0).GroupBy(q => string.Join(";", q.Parts.Select(x => $"{x.A.X:0},{x.A.Y:0},{x.B.X:0},{x.B.Y:0}"))))
                foreach (var (pa, pb) in g.First().Parts)
                {
                    var zg = g.Select(q => q.Z).ToList();
                    ops.Add(new PlanOp { Kind = PlanKinds.AddWall, New = ids0.GetRange((used += zg.Count) - zg.Count, zg.Count), Z = zg, Poly = new() { R(pa), R(pb) }, B = WallT, Type = Basement ? $"MUR BAZAMENTI {Cm(WallT)}" : null, Level = Level.Name, Text = $"+ mur{(Basement ? " bazamenti" : "")} t={Cm(WallT)}, {Num.F((pb - pa).Len / 1000, "0.00")} m{SpanText(zg)}" });
                }
            zs = free.Select((q, i) => (q, i)).Where(q => q.q.Count > 0).Select(q => zs[q.i]).ToList(); double left = free.Where(q => q.Count > 0).Min(q => q.Sum(x => (x.B - x.A).Len)); if (left < (w.B - w.A).Len - 100) LineNote = $"vihet vetëm ku nuk ka mur: {Num.F(left / 1000, "0.00")} nga {Num.F((w.B - w.A).Len / 1000, "0.00")} m";
            Corners(w.Others); _closed = false; List<P2>? shaft = null;
            // katër mure që mbyllen = kafaz: soletat që kalojnë brenda tij hapen; ajo poshtë dhe ajo mbi krye mbeten
            if (!Basement && LineDraw.Shaft(Lv.Els.Where(e => e.Cat == Cat.Wall && !e.Below).Select(e => Moved(e.E)), w.A, w.B, WallT) is { } pit)
            {
                _closed = true; shaft = pit; double lo = zs[0][0] + 300, hi = zs[^1][1] - 300; var mid = Geo.Centroid(pit); var bb = Geo.BoundsOf(pit);
                var cut = S.Live.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && PlanSheet.KindOf(s) != SlabKind.Ramp && s.Outline.Max(q => q.Z) is var z && z > lo && z < hi && Geo.Inside(s.Outline.Select(q => q.XY).ToList(), mid)
                                                                 && !s.Holes.Any(o => Geo.Inside(o.Select(q => q.XY).ToList(), mid))).Select(s => s.Id).ToList();
                LineNote = $"mbyllet kafazi, brenda {Cm(bb.W)}×{Cm(bb.H)} cm";
                if (cut.Count > 0) ops.Add(new PlanOp { Kind = PlanKinds.Hole, Ids = cut, Poly = pit.Select(R).ToList(), Level = Level.Name, Text = $"+ hapja e kafazit {Cm(bb.W)}×{Cm(bb.H)} në {(cut.Count == 1 ? "1 soletë" : $"{cut.Count} soleta")}" });
            }
            ops.AddRange(BeamsAway(w.A, w.B, WallT, zs, shaft, ids0.Count, out string away)); if (away.Length > 0) LineNote = LineNote.Length > 0 ? $"{LineNote} · {away}" : away;
            return ops;
            // muri tjetër i qoshes me skajin që sapo lëviz
            Element Moved(Element e)
            {
                var m = w.Others.Where(o => o.E == e).ToList(); if (m.Count == 0) return e; var c = PlanEdit.GeoClone(e);
                foreach (var o in m) { if (o.End == 1) c.P1 = new P3(c.P1.X + o.V.X, c.P1.Y + o.V.Y, c.P1.Z); else c.P2 = new P3(c.P2.X + o.V.X, c.P2.Y + o.V.Y, c.P2.Z); } return c;
            }
        }
        if (Upstand && BeamH - 200 > 600) { LineNote = "trau i përmbysur del mbi 60 cm mbi soletë: nuk bie më në planin e këtij kati"; return ops; }
        var x = Axis(a, b, BeamB, Cat.Beam); var ids = new List<string>(); var poly = new List<P2>(); var z1 = new List<double[]>(); int had = 0, n = 0; string cuts = "";
        foreach (var l in Levels())
        {
            double top = BeamTop(l, (x.A + x.B) / 2); var at = new List<Element>();
            var parts = Split ? LineDraw.Parts(S.Live, x.A, x.B, BeamB, BeamH, top, at) : new() { (x.A, x.B) };
            if (l == Level) { n = parts.Count; cuts = string.Join(", ", at.Take(4).Select(S.Name)) + (at.Count > 4 ? " …" : ""); LineNote = n == 0 ? "vija bie mbi një mur: nuk ka vend për tra" : (n > 1 ? $"{n} pjesë: " : "") + string.Join(" | ", parts.Select(q => Cm((q.B - q.A).Len))) + " cm" + (cuts.Length > 0 ? $", te {cuts}" : ""); }
            foreach (var (pa, pb) in parts)
            {
                if (LineDraw.Taken(S.Live, pa, pb, BeamB, top)) { had++; continue; }
                poly.Add(R(pa)); poly.Add(R(pb)); z1.Add(new[] { top });
            }
        }
        if (z1.Count == 0) { if (had > 0) LineNote = "këtu ka tashmë tra"; return ops; }
        ops.Add(new PlanOp { Kind = PlanKinds.AddBeam, New = S.NewIds(z1.Count), Z = z1, Poly = poly, B = BeamB, H = BeamH, Level = Level.Name,
                             Text = $"+ tra {Cm(BeamB)}×{Cm(BeamH)}{(Upstand ? " i përmbysur" : "")}, {(n > 1 ? $"{n} pjesë, " : "")}{Num.F((x.B - x.A).Len / 1000, "0.00")} m" + (had > 0 ? $" ({had} pjesë ishin tashmë)" : "") + InFloors(z1.Select(z => z[0]).Distinct().Count()) });
        Corners(x.Others); return ops;

        // skajet e tjera te qoshja: në të gjitha katet ku elementi ka të njëjtin skaj
        void Corners(List<(Element E, int End, P2 V)> others)
        {
            foreach (var (e, end, v) in others)
            {
                var el = Lv.Get(e.Id); if (el is null) continue; var c = end == 1 ? e.P1.XY : e.P2.XY; var by = new[] { new List<string>(), new List<string>() };
                foreach (var g in Group(el)) if ((g.P1.XY - c).Len < 60) by[0].Add(g.Id); else if ((g.P2.XY - c).Len < 60) by[1].Add(g.Id);
                for (int k = 0; k < 2; k++) if (by[k].Count > 0) ops.Add(new PlanOp { Kind = PlanKinds.Stretch, Ids = by[k], End = k + 1, Dx = R(v).X, Dy = R(v).Y, Alone = true, Level = Level.Name, Text = $"{S.Name(e)} skaji → qoshja" });
            }
        }
    }

    /// <summary>Katet e murit të ri a–b; bosh (me arsyen te <see cref="LineNote"/>) kur nuk ka.</summary>
    List<double[]> WallZ(P2 a, P2 b)
    {
        var zs = (Basement ? Underground() : Storeys((a + b) / 2, (a, b))).Select(z => new[] { z.Z0, z.Z1 }).ToList();
        if (zs.Count == 0) LineNote = Basement ? "nuk ka kat nën tokë: shtoje te \"Katet…\"" : "nuk ka kat sipër: shtoje te \"Katet…\"";
        return zs;
    }

    void LineGhost(P2 a, P2 b)
    {
        double w = Tool == PlanTool.Beam ? BeamB : WallT;
        if (Loc != LineLoc.Mid || LocOff != 0) GhostLine = (a, b);
        var ops = LineOps(a, b);
        if (ops.Count == 0 || ops[0].Poly is not { } q) return;
        for (int i = 0; i + 1 < q.Count; i += 2)
        {
            if (ops[0].Z is { } z && ops[0].Kind == PlanKinds.AddBeam && Math.Abs(z[i / 2][0] - BeamTop(Level, (a + b) / 2)) > 1) continue;      // katet e tjera të grupit
            var n = (q[i + 1] - q[i]).Unit.Perp * (w / 2); GhostParts.Add(new() { q[i] - n, q[i + 1] - n, q[i + 1] + n, q[i] + n });
        }
    }

    /// <summary>Qendra e kolonës së re kur kapet nga një qoshe ose faqe (pika bazë e panelit).</summary>
    P2 ColCenter(P2 q)
    {
        int i = Grip % 3 - 1, j = Grip / 3 - 1; var (b, h) = ColBox;
        return q - new P2(i * b / 2, j * h / 2).Rot(ColAngle * Math.PI / 180);
    }

    /// <summary>
    /// Katet e një kolone ose muri të ri: si kolona më e afërt e planit (nga themeli te taraca), ose vetëm kati i këtij plani.
    /// </summary>
    List<(double Z0, double Z1)> Storeys(P2 q, (P2 A, P2 B)? to = null)
    {
        var l = Storeys1(q, to); if (l.Count == 0) return l;
        l[0] = (l[0].Z0 + NewOff0, l[0].Z1); l[^1] = (l[^1].Z0, l[^1].Z1 + NewOff1); return l.Where(z => z.Z1 - z.Z0 > 199).ToList();
    }

    /// <summary>Katet nën tokë ku shkon muri i bazamentit: të gjitha, ose vetëm ai i këtij plani (nga një plan mbi tokë: i pari poshtë).</summary>
    List<(double Z0, double Z1)> Underground()
    {
        var lv = S.Live.LevelsOf(Level.Tower); double zg = Analysis.Walls.Ground(S.Live); var l = new List<(double Z0, double Z1)>();
        for (int i = 1; i < lv.Count; i++) if (lv[i].Elev <= zg + 300) l.Add((lv[i - 1].Elev, lv[i].Elev));
        if (l.Count == 0) return l;
        if (!All) l = new() { l.Where(z => z.Z0 <= Level.Elev + 1).DefaultIfEmpty(l[0]).Last() };
        l[0] = (l[0].Z0 + NewOff0, l[0].Z1); l[^1] = (l[^1].Z0, l[^1].Z1 + NewOff1); return l.Where(z => z.Z1 - z.Z0 > 199).ToList();
    }

    /// <summary>" · PERDHE ÷ KATI 3" për tekstin e një kolone ose muri të ri.</summary>
    /// <summary>Sa kate e morën elementin me një vizatim ("Vlen për": katet TIP ose të gjitha).</summary>
    static string InFloors(int n) => n > 1 ? $" · në {n} kate" : "";

    string SpanText(List<double[]> zs)
    {
        if (zs.Count == 0) return ""; var lv = S.Live.LevelsOf(Level.Tower); string N(double z) => PlanSheet.LevelOf(z, lv)?.Name ?? Num.Level(z);
        return zs.Count == 1 ? $" · {N(zs[0][0])}, h = {Num.F((zs[0][1] - zs[0][0]) / 1000, "0.00")} m" : $" · {N(zs[0][0])} ÷ {N(zs[^1][0])}";
    }

    static double DistSeg(P2 a, P2 b, P2 q) { var d = b - a; double t = d.Len < 1 ? 0 : Math.Clamp((q - a).Dot(d) / d.Dot(d), 0, 1); return (a + d * t - q).Len; }
    /// <summary>"Vetëm ky kat" është kati mbi këtë kuotë: kolona ose muri që mbaron këtu (Below) i përket katit poshtë. Vetëm te plani i fundit nuk ka kat tjetër.</summary>
    bool OwnStorey(out List<Level> lv) { lv = S.Live.LevelsOf(Level.Tower); return !All && lv.IndexOf(Level) is >= 0 and var k && k + 1 < lv.Count; }

    List<(double Z0, double Z1)> Storeys1(P2 q, (P2 A, P2 B)? to)
    {
        bool own = OwnStorey(out var lv); int k = lv.IndexOf(Level);
        var near = Lv.Els.Where(e => e.Cat == Cat.Column && !(own && e.Below)).OrderBy(e => (e.A - q).Len).ToList();
        // muri që lidhet me një mur tjetër merr katet e tij, që kafazi të ngjitet njësoj
        if (to is { } s && Lv.Els.Where(e => e.Cat == Cat.Wall && !e.Below).Select(e => (E: e, D: Math.Min(DistSeg(e.A, e.B, s.A), DistSeg(e.A, e.B, s.B)))).Where(x => x.D < x.E.E.B / 2 + 40).OrderBy(x => x.D).Select(x => x.E).FirstOrDefault() is { } wall) near = new() { wall };
        if (near.Count == 0) near = Lv.Els.Where(e => e.Cat == Cat.Wall && !(own && e.Below)).OrderBy(e => (e.C - q).Len).ToList();
        if (near.Count == 0)
        {
            if (!All && k + 1 < lv.Count) return new() { (Level.Elev, lv[k + 1].Elev) };
            var r = new List<(double, double)>(); for (int i = 1; i < lv.Count; i++) r.Add((lv[i - 1].Elev, lv[i].Elev)); return r;
        }
        static (double, double) Z(Element e) => e.Cat == Cat.Wall ? (Math.Min(e.P1.Z, e.P2.Z), PlanLevel.Top(e)) : (e.P1.Z, e.P2.Z);
        return All ? PlanLevel.Stack(S.Live, near[0].E).Select(Z).ToList() : new() { Z(near[0].E) };
    }

    void Commit(P2 q)
    {
        if (Tool == PlanTool.Rotate) { Rotate(AngleTo(q)); return; }
        if (Tool == PlanTool.Mirror) { if (Base is not { } mb) return; if ((q - mb).Len < 0.5) { Message = "Boshti: kliko një pikë tjetër"; return; } Mirrored(mb, AxisDeg(q)); return; }
        if (Tool == PlanTool.Array) { Arrayed(q); return; }
        if (IsJoistTool(Tool)) { Cursor = q; JoistClick(); return; }
        List<PlanOp> ops; bool add = Tool is PlanTool.Column or PlanTool.Beam or PlanTool.Wall or PlanTool.Slab or PlanTool.Hole or PlanTool.Stair;
        if (add)
        {
            ops = AddOps(q);
            if (ops.Count == 0) { if (Tool == PlanTool.Wall && Chain && LineNote == HasWall) { Points.Clear(); Points.Add(q); Ghost.Clear(); GhostPoly.Clear(); GhostParts.Clear(); GhostLine = null; Preview = null; Typed = ""; Message = "Këtu ka tashmë mur: vazhdo nga kjo pikë"; } else if (Tool is PlanTool.Beam or PlanTool.Wall) Message = Refused(q, Tool == PlanTool.Beam ? "Trau" : "Muri", LineNote, "shumë i shkurtër, largoje pikën tjetër");
                else if (Tool == PlanTool.Stair) Message = Refused(q, "Shkalla", StairNote, StairBoxNow ? "kutia është shumë e ngushtë, largoje cepin tjetër" : "largoje pikën e drejtimit"); else { Message = Tool == PlanTool.Hole ? "Hapja bie jashtë soletave" : Tool == PlanTool.Column ? $"Kolona: {LineNote}" : ""; Points.Clear(); } return; }
        }
        else
        {
            if (Base is not { } b) return;
            if (DigGrip) { DigGripTo(q); return; }
            if (LineGrip) { LineGripTo(q); return; }
            if (StairGrip) { StairGripTo(q); return; }
            if (_edgeKind.Length > 0 && EdgeMode != ContourMode.Move)
            {
                if (EdgeOp(q) is not { } eo) { Message = EdgeMode == ContourMode.Arc ? "Harku: largoje mausin nga vija, ose shkruaj rrezen" : "Kulmi i ri: kliko vendin e tij"; return; }
                if (Do(new[] { eo })) Drop(); return;
            }
            if ((q - b).Len < 0.5) { Message = "Zhvendosja është zero"; return; }
            if (SelLines.Count > 0) { if (Shift(q - b, Tool == PlanTool.Move && _ctrl ? PlanTool.Copy : Tool)) Drop(); return; }
            ops = new() { MoveOp(q - b, Tool) };
        }
        var tool = Tool; bool closed = tool == PlanTool.Wall && _closed;
        if (!Do(ops) && !add) return;
        Points.Clear(); Ghost.Clear(); GhostPoly.Clear(); GhostParts.Clear(); GhostLine = null; Preview = null; Typed = "";
        // mjetet e shtimit vazhdojnë (Esc i mbyll); muri vazhdon nga skaji i fundit, trau me Ctrl ose kur zgjidhet te paneli
        if (add) { if (tool is PlanTool.Beam or PlanTool.Wall && Chain && !closed) Points.Add(q); return; }
        Base = null; _edgeKind = ""; _end = 0; EdgeMode = ContourMode.Move; Tool = PlanTool.Select;
    }

    /// <summary>Mbyll konturin e soletës së re.</summary>
    void Finish()
    {
        if (Tool == PlanTool.Line) { LineFinish(true); return; } if (Tool == PlanTool.Pool) { PoolEnd(); return; }
        if (BayNow) { if (BayOps() is { Count: > 0 } bay) Do(bay); BayAt.Clear(); }
        else if (AddOp(Cursor) is { } op) Do(new[] { op });
        Points.Clear(); _bulge.Clear(); _arcOpen = false; GhostPoly.Clear(); Typed = ""; CantAt = null;
    }

    double AngleTo(P2 q)
    {
        if (Base is not { } b || (q - b).Len < 1) return 0;
        double a = Math.Atan2(q.Y - b.Y, q.X - b.X) * 180 / Math.PI;
        if (OrthoNow) a = Math.Round(a / 90) * 90; else if (Polar || StepOn) a = Math.Round(a / PolarStep) * PolarStep;
        return Math.Round(a, 1);
    }

    PlanOp RotateOp(double a) => new() { Kind = PlanKinds.Rotate, Ids = WithPits(Ids(Selected)), Angle = a, Base = Base, Level = Level.Name, Text = $"{NameOf(Selected)} ↻ {Num.F(a, "0.#")}°" };
    void Rotate(double a)
    {
        if (Sel.Count == 0 && SelLines.Count == 0) return;
        if (Math.Abs(a) < 0.01) { Message = "Këndi është zero"; return; }
        if (SelLines.Count > 0) { if (!TurnLines(a)) return; }
        else if (!Do(new[] { RotateOp(a) })) return;
        Cancel(); Tool = PlanTool.Select; Changed?.Invoke();
    }

    public void Delete()
    {
        if (Tool == PlanTool.Axis) { DeleteGrid(); return; }
        if (Tool == PlanTool.Load) { DeleteLoad(); return; }
        if (SelHole is { } h) { Do(new[] { new PlanOp { Kind = PlanKinds.HoleDelete, Ids = Ids(new[] { Lv.Get(h.Slab)! }), Base = h.At, Level = Level.Name, Text = $"− hapja në {S.Name(Lv.Get(h.Slab)!.E)}" } }); return; }
        if (SelOpening is not null) { DeleteOpening(); return; }
        if (SelLines.Count > 0) { DeleteLines(); return; }
        if (OneDig is not null) { DeleteDig(); return; }
        if (Sel.Count == 0) return;
        Cancel(); Tool = PlanTool.Select;
        Do(new[] { new PlanOp { Kind = PlanKinds.Delete, Ids = WithPits(Ids(Selected)), Level = Level.Name, Text = $"− {NameOf(Selected)}" } });
    }

    /// <summary>Përmasat e reja për zgjedhjen (mm); 0 = pa ndryshim. Pika bazë e panelit mbetet në vend.</summary>
    public bool Resize(double b, double h)
    {
        var els = Selected.ToList(); if (els.Count == 0) return false;
        string size = els[0].Cat is Cat.Column or Cat.Beam && els[0].E.Profile is null ? $"{Cm(b > 0 ? b : els[0].E.B)}×{Cm(h > 0 ? h : els[0].E.H)}" : (els[0].Cat == Cat.Column ? "Ø" : els[0].Plate ? "h=" : "t=") + Cm(b);
        return Do(new[] { new PlanOp { Kind = PlanKinds.Section, Ids = Ids(els), B = b, H = h, Anchor = Grip, Level = Level.Name, Text = $"{NameOf(els)} → {size}" } });
    }

    /// <summary>Përmasat në plan të themeleve të veçuara të zgjedhura (0 = mbetet ajo që është); null te lloje të tjera.</summary>
    public (double B, double L)? PadSize => Selected.ToList() is { Count: > 0 } l && l.All(e => e.Cat == Cat.Foundation) && l.Select(e => FoundDraw.PadSize(S.Live, e.E)).ToList() is var s && s.All(x => x is not null) ? s[0] : null;

    public bool SizePads(double b, double l)
    {
        var ops = new List<PlanOp>();
        foreach (var e in Selected.ToList())
        {
            if (FoundDraw.PadSize(S.Live, e.E) is not { } was) { Message = $"{S.Name(e.E)} nuk është themel i veçuar drejtkëndësh"; return false; }
            double nb = b > 0 ? b : was.B, nl = l > 0 ? l : was.L; if (Math.Abs(nb - was.B) < 0.5 && Math.Abs(nl - was.L) < 0.5) continue; var q = FoundDraw.PadAt(S.Live, e.E, nb, nl)!.Value;
            ops.Add(new() { Kind = PlanKinds.Outline, Type = ContourOps.Size, Ids = Ids(new[] { e }), Base = q.At, R = Math.Round(q.Angle * 180 / Math.PI, 4), Dx = nb, Dy = nl, Level = Level.Name, Text = $"{S.Name(e.E)} → {Cm(nb)}×{Cm(nl)}" });
        }
        return ops.Count == 0 || Do(ops.ToArray());
    }

    /// <summary>Lloji, trashësia dhe travetat e soletave të zgjedhura.</summary>
    public bool SetSlab(SlabKind kind, double h, JoistSpec? joist)
    {
        var els = Selected.Where(e => e.Cat == Cat.Slab).ToList(); if (els.Count == 0) return false;
        // e njëjta soletë me të njëjtin lloj: tipi i burimit mbetet
        bool same = els.All(e => PlanSheet.KindOf(e.E) == kind && Math.Abs(e.E.B - h) < 0.5);
        return Do(new[] { new PlanOp { Kind = PlanKinds.Slab, Ids = Ids(els), B = h, Type = same ? null : SlabTypes.TypeOf(kind, h), Joist = joist?.Copy(), Level = Level.Name, Text = $"{NameOf(els)} → {SlabTypes.Name(kind)} h={Cm(h)}" } });
    }

    // ---- me numra, pa miun (mjeti edit_plan i Claude-it): të njëjtat ndryshime dhe të njëjtat pasoja

    /// <summary>Lëviz, kopjon ose shtrin zgjedhjen (mm). <paramref name="end"/>: skaji 1 ose 2 i trarit a murit te shtrirja.</summary>
    public bool By(P2 v, PlanTool t, int end = 0)
    {
        Cancel(); Tool = PlanTool.Select;
        if (Sel.Count == 0 || v.Len < 0.5) { Message = "Zhvendosja është zero"; return false; }
        if (t == PlanTool.Stretch && One is not { Line: true }) { Message = "Shtrirja: një tra ose një mur"; return false; }
        if (t == PlanTool.Stretch) _end = end == 2 ? 2 : 1;
        try { return Do(new[] { MoveOp(v, t) }); } finally { _end = 0; }
    }

    /// <summary>Rrotullon zgjedhjen rreth pikës (null = qendra e elementit të parë), gradë kundër orës.</summary>
    public bool Turn(double deg, P2? about = null)
    {
        Cancel(); Tool = PlanTool.Select;
        if (Selected.FirstOrDefault() is not { } e || Math.Abs(deg) < 0.01) { Message = "Këndi është zero"; return false; }
        Base = about ?? e.C;
        try { return Do(new[] { RotateOp(deg) }); } finally { Base = null; }
    }

    // ================================================================= kopja në kate dhe lartësia

    /// <summary>Katet ku mund të kopjohet zgjedhja: kati, lartësia që merr kolona ose muri atje (0 = vetëm trarë e soleta), a është kati i saj.</summary>
    public List<(Level L, double H, bool Here)> CopyTargets()
    {
        var els = Selected.ToList(); var lv = S.Live.LevelsOf(Level.Tower.Length > 0 ? Level.Tower : els.Count > 0 ? S.Live.TowerOf(els[0].E)?.Name ?? "" : "");
        var up = els.Where(e => e.Cat is Cat.Column or Cat.Wall).Select(e => e.E).ToList(); var from = els.Select(e => PlanLevels.Storey(S.Live, e.E).From).Distinct().ToList();
        var res = new List<(Level, double, bool)>();
        foreach (var l in lv)
        {
            var h = up.Select(e => PlanLevels.HeightAt(S.Live, e, l)).ToList();
            if (up.Count > 0 && up.Count == els.Count && h.All(x => x is null)) continue;       // mbi katin e fundit nuk ngrihen kolona
            res.Add((l, h.Max() ?? 0, from.Count == 1 && from[0] == l));
        }
        return res;
    }

    /// <summary>Kopjon zgjedhjen në katet e dhëna, me lartësinë e secilit. <paramref name="over"/>: zëvendëson ato që janë në të njëjtin vend.</summary>
    public bool CopyTo(IReadOnlyList<Level> to, bool over = false)
    {
        Cancel(); Tool = PlanTool.Select;
        var els = Selected.ToList(); if (els.Count == 0 || to.Count == 0) { Message = els.Count == 0 ? "Zgjidh elementet" : "Zgjidh katet"; return false; }
        return Do(new[] { new PlanOp { Kind = PlanKinds.CopyTo, Ids = els.Select(e => e.Id).ToList(), To = to.Select(l => l.Id).ToList(), New = S.NewIds(els.Count * to.Count), Over = over, Level = Level.Name,
                                       Text = $"{NameOf(els)} kopje në {string.Join(", ", to.Take(3).Select(l => l.Name))}{(to.Count > 3 ? $" … ({to.Count} kate)" : "")}" } });
    }

    /// <summary>Fundi dhe maja e kolonës ose murit (e gjithë, ose vetëm ky kat): kati më i afërt, zbritja prej tij dhe kuota.</summary>
    public (Level? Low, double Off0, double Z0, Level? High, double Off1, double Z1) Heights(PlanEl e)
    {
        var g = Group(e); double z0 = g.Min(x => Math.Min(x.P1.Z, x.P2.Z)), z1 = g.Max(x => x.Cat == Cat.Wall ? Beams.WallTop(S.Live, x) : x.P2.Z);
        var lv = S.Live.LevelsOf(S.Live.TowerOf(e.E)?.Name ?? ""); var a = PlanSheet.LevelOf(z0, lv); var b = PlanSheet.LevelOf(z1, lv);
        return (a, z0 - (a?.Elev ?? z0), z0, b, z1 - (b?.Elev ?? z1), z1);
    }

    /// <summary>Zbritja e re e fundit dhe e majës nga kati i vet (mm, plus = mbi kat), ose lartësia e re (ndryshon maja); null = pa ndryshim.</summary>
    public bool SetHeight(double? off0, double? off1, double? height = null)
    {
        Cancel(); Tool = PlanTool.Select;
        var els = Selected.Where(e => e.Cat is Cat.Column or Cat.Wall).ToList(); if (els.Count == 0) { Message = "Zgjidh kolonat ose muret"; return false; }
        var by = els.Select(e => { var h = Heights(e); double d0 = off0 is { } a ? a - h.Off0 : 0; return (E: e, D0: Math.Round(d0, 1), D1: Math.Round(height is { } t ? h.Z0 + d0 + t - h.Z1 : off1 is { } b ? b - h.Off1 : 0, 1)); })
            .Where(x => Math.Abs(x.D0) + Math.Abs(x.D1) > 0.5).GroupBy(x => (x.D0, x.D1)).ToList();
        if (by.Count == 0) { Message = "Lartësia mbetet e njëjtë"; return false; }
        static string Sign(double mm) => $"{(mm < 0 ? "−" : "+")}{Cm(Math.Abs(mm))} cm";
        return Do(by.Select(g => new PlanOp { Kind = PlanKinds.Height, Ids = Ids(g.Select(x => x.E)), Up0 = g.Key.D0, Up1 = g.Key.D1, Level = Level.Name,
            Text = $"{NameOf(g.Select(x => x.E))}{(g.Key.D0 != 0 ? $" fundi {Sign(g.Key.D0)}" : "")}{(g.Key.D1 != 0 ? $" maja {Sign(g.Key.D1)}" : "")}" }).ToList());
    }

    /// <summary>Shton një kolonë (1 pikë), tra, mur ose hapje (2 pika) ose soletë (konturi), me përmasat e panelit.</summary>
    public bool Add(PlanTool t, IReadOnlyList<P2> pts)
    {
        int need = t switch { PlanTool.Column => 1, PlanTool.Slab => 3, _ => 2 };
        Cancel();
        if (pts.Count < need) { Message = $"Duhen {need} pika"; return false; }
        Tool = t; var form = _form; double round = SlabRound; if (t == PlanTool.Slab) { _form = SlabForm.Poly; SlabRound = 0; }
        try
        {
            Points.AddRange(t == PlanTool.Slab ? pts : pts.Take(need - 1));
            if (AddOps(pts[^1]) is { Count: > 0 } ops) return Do(ops);
            Message = t == PlanTool.Hole ? "Hapja bie jashtë soletave" : LineNote.Length > 0 ? LineNote : "Elementi nuk u shtua"; return false;
        }
        finally { Points.Clear(); Tool = PlanTool.Select; _form = form; SlabRound = round; }
    }

    /// <summary>Disa ndryshime të gatshme si një veprim (p.sh. zmadhimi i të gjitha kolonave që nuk kalojnë).</summary>
    public bool Apply(IReadOnlyList<PlanOp> ops) { Cancel(); Tool = PlanTool.Select; return Do(ops); }

    bool Do(IReadOnlyList<PlanOp> ops, string? merge = null)
    {
        var r = S.Do(ops, merge);
        if (!r.Ok) { Message = "Nuk u zbatua: " + r.Error; Last = null; if (_all is null) Changed?.Invoke(); return false; }
        if (_all is { } sum) { sum.Changed.UnionWith(r.Changed); foreach (var e in r.Effects) if (!sum.Effects.Any(x => x.Name == e.Name && x.What == e.What && x.Value == e.Value)) sum.Effects.Add(e); }
        Last = r; Message = ops.Count > 1 && ops[0].Stair is not null ? S.File.Steps()[^1].Text : ops[0].Text;
        // hapja e zhvendosur mbetet e zgjedhur
        if (SelOpening is { } so && ops[0].Kind == PlanKinds.OpeningEdit && S.Live.Elements.FirstOrDefault(e => e.Id == so.Wall) is { } sw && ops[0].Base is { } b0)
            _movedOpening = (so.Wall, PlanOpenings.At(sw, PlanOpenings.Local(sw, b0 + ops[0].V).X), ops[0].Open?.Sill ?? so.Sill);
        var added = ops.Where(o => o.New is not null).SelectMany(o => o.New!).ToHashSet();
        if (_movedOpening is { } mo) { SelOpening = mo; _movedOpening = null; }
        Refresh();
        if (added.Count > 0 && Tool is PlanTool.Copy or PlanTool.Move) { Sel.Clear(); Sel.AddRange(Lv.Els.Where(e => added.Contains(e.Id)).Select(e => e.Id)); }
        if (_all is not null) { _added.UnionWith(added); return true; }
        Applied?.Invoke();
        return true;
    }

    public void Undo() { Cancel(); if (Tool is not (PlanTool.Axis or PlanTool.Load or PlanTool.Found)) Tool = PlanTool.Select; if (S.Undo()) { DigsRead(); CutsRead(); LinesBack(); DigsChanged?.Invoke(); CutsChanged?.Invoke(); Last = null; Message = "U kthye mbrapsht"; Applied?.Invoke(); } }
    public void Redo() { Cancel(); if (Tool is not (PlanTool.Axis or PlanTool.Load or PlanTool.Found)) Tool = PlanTool.Select; if (S.Redo()) { DigsRead(); CutsRead(); LinesBack(); DigsChanged?.Invoke(); CutsChanged?.Invoke(); Last = null; Message = "U përsërit"; Applied?.Invoke(); } }
    public int Remove(int index) { Cancel(); Tool = PlanTool.Select; int n = S.Remove(index); if (n > 0) { Refresh(); Last = null; Applied?.Invoke(); } return n; }

    // ================================================================= pamja e provës

    /// <summary>Ndërton pamjen blu të veprimit: elementet pas ndryshimit dhe pasojat, me kursorin ose distancën e shkruar.</summary>
    void Update()
    {
        Ghost.Clear(); GhostPoly.Clear(); GhostParts.Clear(); GhostLine = null; GhostOpen = false; Preview = null; GhostDims.Clear(); GhostLines.Clear(); GhostStairs.Clear(); StairDraft = null; GhostLinks.Clear(); GhostAxis.Clear(); GhostAxisName = "";
        var q = Cursor;
        if (Typed.Length > 0 && Tool is not (PlanTool.Rotate or PlanTool.Mirror) && !RadiusField && !StairGrip && !DigEdge && !CutSlides && From is { } f && PlanSnap.Typed(Typed, Cursor - f) is { } v)
        {
            if (RectNow && Typed.Contains(';') && !Typed.StartsWith('@')) v = BoxBy(v, Cursor - f);
            q = f + v;
        }
        _to = q; PlanOp? op = null; if (_cutsMode) { CutGhost(q); Changed?.Invoke(); return; }
        UnderGhost(q);
        if (IsJoistTool(Tool)) JoistGhost();
        else if (Tool == PlanTool.Axis) op = AxisGhost();
        else if (Tool == PlanTool.Load) LoadGhost(q);
        else if (Tool == PlanTool.Found) FoundShow(q);
        else if (Tool == PlanTool.Ramp) RampGhost(q);
        else if (Tool == PlanTool.Pool) PoolGhost(q);
        else if (Tool == PlanTool.Dim) DimGhost(_raw);
        else if (Tool == PlanTool.Text) { }     // e vizaton pamja: shkrimi nën maus
        else if (Tool is PlanTool.Measure or PlanTool.Area) { if (Points.Count > 0) { GhostPoly.AddRange(Points); GhostPoly.Add(q); GhostOpen = Tool == PlanTool.Measure || Points.Count < 2; } }
        else if (Tool == PlanTool.Opening) OpeningGhost();
        else if (Tool == PlanTool.Stair || StairGrip) StairGhost(q);
        else if (Tool == PlanTool.Line) { if (Points.Count > 0) LineShape(q); }
        else if (DigGrip) DigGhost(q);
        else if (Tool == PlanTool.Dig) { if (Points.Count > 0) { if (DigForm == DigForm.Rect) GhostPoly.AddRange(RectPts(Points[0], q)); else { GhostPoly.AddRange(Points); GhostPoly.Add(q); GhostOpen = GhostPoly.Count < 3; } } }
        else if ((Base is not null || Ring) && SelLines.Count > 0) LinesGhost(q);
        else if (Tool is PlanTool.Mirror or PlanTool.Array) op = CopiesOp(q);
        else if (Base is { } b && (Sel.Count > 0 || SelHole is not null || SelOpening is not null))
        {
            if (Tool == PlanTool.Rotate)
            {
                double a = Typed.Length > 0 && double.TryParse(Typed.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : AngleTo(q);
                if (Math.Abs(a) > 0.01) op = RotateOp(a);
            }
            else if (_edgeKind.Length > 0 && EdgeMode != ContourMode.Move) op = EdgeOp(q);
            else if ((q - b).Len > 0.5) op = MoveOp(q - b, Tool);
        }
        else if (BayNow) { }
        else if (Tool == PlanTool.Slab && SlabForm == SlabForm.Cantilever) { if (TypedR() is { } d0 && d0 >= 200) { double was = CantOut; CantOut = d0; Hover(); CantOut = was; } GhostPoly.AddRange(CantAt?.Poly ?? new()); }
        else if (Tool == PlanTool.Column) { var c = ColCenter(q); double w = ColB / 2, h = ColH / 2; GhostPoly.AddRange(ColRound ? Geo.CirclePts(c, w, 32) : (ColOutline ?? new() { new P2(-w, -h), new P2(w, -h), new P2(w, h), new P2(-w, h) }).Select(x => c + x.Rot(ColAngle * Math.PI / 180))); }
        else if (Points.Count > 0)
        {
            if (Tool == PlanTool.Hole) { var x = Geo.BoundsOf(new[] { Points[0], q }); GhostPoly.AddRange(new[] { x.Min, new P2(x.MaxX, x.MinY), x.Max, new P2(x.MinX, x.MaxY) }); }
            else if (Tool == PlanTool.Slab) { GhostOpen = SlabForm == SlabForm.Poly && Draft(q).Count < 3; GhostPoly.AddRange((SlabForm == SlabForm.Poly ? Draft(q, GhostOpen) : SlabPoly(q)) ?? new()); }
            else { LineGhost(Points[^1], q); LinksDraw(q); }
        }
        if (op is not null)
        {
            var (p, res) = S.Try(new[] { op }); Preview = res; _trial = res.Ok ? p : null;
            foreach (var e in PlanLevel.Of(p, Level).Els) if (res.Changed.Contains(e.Id)) Ghost.Add(e);
            if (res.Ok) LinksLive(p, res.Changed);
            if (SelOpening is { } so && op.Kind == PlanKinds.OpeningEdit && Lv.Get(so.Wall) is { } sw) { double u = PlanOpenings.Local(sw.E, so.At + op.V).X; if (Lv.OpeningAt(so.At) is { } was) { Ghost.Clear(); OpeningShape(sw, u, was.El.E.Openings[was.Index].Width, was.El.E.Openings[was.Index]); } }
        }
        Changed?.Invoke();
    }

    /// <summary>Vlerat e kutisë pranë mausit: distanca (cm) dhe këndi, përmasat e hapjes ose këndi i rrotullimit.</summary>
    public (string A, string B)? Readout()
    {
        if (Tool == PlanTool.Axis) return AxisReadout(); if (CutSlides) return (Cm(CutPull(Cursor)), "cm");
        if (Tool == PlanTool.Opening) return NewAt is not null && GhostDims.Count > 1 ? (GhostDims[0].Text, GhostDims[1].Text) : null;
        if (Tool == PlanTool.Slab && SlabForm == SlabForm.Cantilever) return CantAt is null ? null : (Cm(CantOut), "dalja");
        if (From is not { } f || Tool == PlanTool.Select) return null;
        if (StairGrip) return StairPull(Cursor) is { } sp ? (sp.A, sp.B) : null;
        if (RadiusField) return (Cm(RadiusNow(Cursor)), "R");
        if (DigEdge) return (Cm(DigPull(Cursor)), "cm");
        if (Tool == PlanTool.Rotate) return (Num.F(AngleTo(Cursor), "0.#") + "°", "");
        if (Tool == PlanTool.Mirror) return (Num.F(Math.Round(AxisDeg(Cursor), 1), "0.#") + "°", "boshti");
        var v = Cursor - f;
        if (RectNow) { v = v.Rot(-RectRot); return (Cm(Math.Abs(v.X)), Cm(Math.Abs(v.Y))); }
        double a = v.Len < 0.5 ? 0 : Math.Atan2(v.Y, v.X) * 180 / Math.PI;
        return (Cm(v.Len), Num.F(Math.Round(a, 1), "0.#") + "°");
    }

    /// <summary>Çfarë pritet tani, për rreshtin e gjendjes.</summary>
    public string Prompt => _cutsMode ? CutPrompt() : Tool switch
    {
        PlanTool.Select when Pull is { } pull => pull.Snap.Length > 0 ? $"Te {pull.Snap} · lësho për ta vendosur · Esc anulon" : "Brenda trupit të elementit · lësho për ta vendosur · Esc anulon",
        PlanTool.Select when NodesOn && NodePick is not null => "Zvarrite ose shkruaj numrat te paneli · shigjetat: 1 cm (Shift 10 cm) · Del: vendi automatik",
        PlanTool.Select when NodesOn => "Zvarrit një pikë: nyja e kolonës (e kuqe) ose skaji i vijës (blu); struktura nuk lëviz",
        PlanTool.Select when SelOpening is not null => "Kap pikën e hapjes ose shtyp M · shigjetat: 1 cm (Shift 10 cm) · klik i dyfishtë: dritarja · Del: fshi",
        PlanTool.Select when Stair is not null => "Tërhiq skajin e krahut (këndi) ose të sheshpushimit (thellësia) · kliko përsëri sheshpushimin: kontura e tij · Del: fshi",
        PlanTool.Select when Pool is not null => "Përmasat ndryshohen te paneli · M: lëviz · kliko përsëri fundin: vetëm ai · Del: fshi",
        PlanTool.Select when OneLanding => "Sheshpushimi: kap kulmin, brinjën ose harkun · kliko jashtë për ta mbyllur",
        PlanTool.Select when OneDig is not null => "Kliko një anë (Shift ose Ctrl: disa) dhe zgjidh mbrojtjen te paneli · kap kulmin ose brinjën · M: lëviz · Del: fshi",
        PlanTool.Stretch or PlanTool.Move when DigGrip => DigGripPrompt(),
        PlanTool.Dig => DigPrompt(),
        PlanTool.Axis => AxisPrompt(),
        PlanTool.Load => LoadPrompt(),
        PlanTool.Found => FoundPrompt(),
        PlanTool.Ramp => RampPrompt(),
        PlanTool.Pool => PoolPrompt(),
        PlanTool.Text => TextPrompt(),
        PlanTool.Dim => DimPrompt(),
        PlanTool.Back => UnderPrompt(),
        PlanTool.Select when OneLine is not null => "Kap një pikë blu: kulmi, harku ose qendra · shigjetat: 1 cm · Del: fshi · te paneli: ktheje në element",
        PlanTool.Select => Sel.Count == 0 && SelLines.Count == 0 ? "Kliko një element · tërhiq një dritare për disa · klik djathtas për menunë" : "Kap një nga pikat blu ose shtyp M · shigjetat: 1 cm (Shift 10 cm) · Del: fshi",
        PlanTool.Stretch when StairGrip => StairGripPrompt(),
        PlanTool.Stretch when EdgeKind.Length > 0 => EdgePrompt(),
        PlanTool.Move or PlanTool.Copy or PlanTool.Stretch => Sel.Count == 0 && SelLines.Count == 0 && SelHole is null && SelOpening is null ? "Zgjidh elementin" : Base is null ? "Pika bazë: kap një pikë" : "Pika e dytë: kliko ose shkruaj distancën në cm → Enter · Tab = këndi",
        PlanTool.Rotate => Sel.Count == 0 && SelLines.Count == 0 ? "Zgjidh elementin" : Base is null ? "Qendra e rrotullimit" : "Këndi: kliko ose shkruaj gradët → Enter",
        PlanTool.Mirror or PlanTool.Array => CopiesPrompt(),
        PlanTool.JoistAxis => "Këndi i travetave: kliko mbi aksin",
        PlanTool.JoistEdge => "Këndi i travetave: kliko mbi traun, murin ose skajin e soletës",
        PlanTool.JoistLine => Points.Count == 0 ? "Këndi i travetave: pika e parë" : "Këndi i travetave: pika e dytë",
        PlanTool.JoistStart => "Kliko cepin ku nis blloku i parë",
        PlanTool.Column => $"Kliko vendin e kolonës (ngjitet te kryqëzimi i akseve) · Tab: {PlanEl.GripNames[Math.Clamp(Grip, 0, 8)]}",
        PlanTool.Beam => (Points.Count == 0 ? "Trau: pika e parë" : LineNote.Length > 0 ? LineNote : "Trau: pika e dytë, ose distanca në cm → Enter") + $" · Tab: {LocName}",
        PlanTool.Wall => (Points.Count == 0 ? (Basement ? "Muri i bazamentit: pika e parë" : "Muri: pika e parë") : LineNote.Length > 0 ? LineNote : "Muri: pika e dytë, ose distanca në cm → Enter") + (Points.Count > 0 && ChainWalls ? " · Esc e mbyll" : "") + $" · Tab: {LocName}",
        PlanTool.Opening => NewAt is null ? "Hapja: afro mausin te një mur" : "Hapja: kliko vendin, ose shkruaj largësinë nga faqja më e afërt në cm → Enter",
        PlanTool.Measure => Points.Count == 0 ? (Measured is null ? "Matja: pika e parë" : Measured.Text + " · kliko për matje të re, Esc e heq") : MeasureText(Cursor) + " · Enter e mbaron",
        PlanTool.Area => Points.Count < 2 ? (Measured is null || Points.Count > 0 ? "Sipërfaqja: kliko kulmet me radhë" : Measured.Text + " · kliko për matje të re, Esc e heq") : MeasureText(Cursor) + " · Enter e mbyll",
        PlanTool.Slab => SlabPrompt(),
        PlanTool.Line => LinePrompt(),
        PlanTool.Stair => StairPrompt(),
        _ => Points.Count == 0 ? "Hapja: cepi i parë" : "Hapja: cepi i dytë, ose shkruaj 80 Tab 60 → Enter",
    };
}
