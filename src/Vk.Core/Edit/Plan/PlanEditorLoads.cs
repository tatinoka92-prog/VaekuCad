using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Ç'bën klikimi te hapi 3: zgjedh fushën ose ngarkesën, ose vizaton një ngarkesë të re.</summary>
public enum LoadMode { Field, Zone, Line, Wall, Point }
/// <summary>Ku vlen ngarkesa: vetëm te kati i hapur, te katet e njëjta (TIP), ose te të gjitha pa tarracën.</summary>
public enum LoadScope { Here, Same, All }

/// <summary>
/// Mjeti "Ngarkesë" (hapi 3 i modulit "Modeli"): çdo fushë mes trarëve merr përdorimin e saj, muret ndarëse vizatohen si vija dhe bëhen
/// kN/m, pikat janë kN. Çdo vlerë është një ndryshim i planit, prandaj zbrapset me Ctrl+Z.
/// </summary>
public sealed partial class PlanEditor
{
    LoadMode _loadMode; readonly List<P2> _fieldSel = new(); string? _loadSel;
    public LoadMode LoadMode { get => _loadMode; set { if (_loadMode == value) return; _loadMode = value; Points.Clear(); Typed = ""; if (value != LoadMode.Field) NoLoad(); Message = ""; Update(); } }
    /// <summary>Mjeti zgjedh, nuk vizaton: pa kapje pikash.</summary>
    bool LoadPick => Tool == PlanTool.Load && LoadMode == LoadMode.Field;
    public LoadScope LoadFor { get; set; } = LoadScope.Same;
    /// <summary>Fushat ngjyrosen sipas peshës gjithsej në vend të përdorimit.</summary>
    public bool LoadMap { get; set; }

    // ç'vizatohet: vlerat e fundit mbeten për të tjerat
    public string NewWall { get; set; } = "tullë 12";
    /// <summary>Lartësia e murit të ri (mm); 0 = deri te trau ose soleta sipër tij.</summary>
    public double NewWallH { get; set; }
    public double NewWallOpen { get; set; }
    public double NewLineG { get; set; } = 3; public double NewLineQ { get; set; } public string NewLineName { get; set; } = "";
    public double NewPointG { get; set; } = 5; public double NewPointQ { get; set; } public string NewPointName { get; set; } = "bojler";
    public string NewZone { get; set; } = "magazinë";

    (int V, string Lv, Rules.Urim R, LoadPlan P)? _loads; (string Key, double Kn)? _loadSelf;
    /// <summary>Plani i ngarkesave i katit të hapur; null kur kati nuk ka plan.</summary>
    public LoadPlan? LoadsNow
    {
        get
        {
            if (Floor is not { } fl) return null; if (_loads is { } c && c.V == S.Version && c.Lv == Level.Id && ReferenceEquals(c.R, S.Rules)) return c.P;
            // betoni ndryshon vetëm me strukturën: ngarkesat nuk e rillogaritin
            string key = Level.Id + "|" + string.Join(",", Lv.Els.Select(e => $"{e.Id}:{e.E.B:0}:{e.E.H:0}:{e.E.P1.X:0}:{e.E.P1.Y:0}:{e.E.P1.Z:0}:{e.E.P2.X:0}:{e.E.P2.Y:0}:{e.E.P2.Z:0}:{(e.E.Outline.Count > 2 ? Geo.Area(e.Poly) : 0):0}:{e.E.Holes.Count}"));
            if (_loadSelf is not { } w || w.Key != key) _loadSelf = w = (key, LoadPlan.Concrete(S.Live, Level, S.Rules));
            var p = LoadPlan.Of(S.Live, fl, Level, S.Rules, w.Kn); _loads = (S.Version, Level.Id, S.Rules, p); return p;
        }
    }

    // ---------------------------------------------------------------- zgjedhja

    public List<LoadField> SelFields => LoadsNow is { } p ? _fieldSel.Select(p.FieldAt).OfType<LoadField>().Distinct().ToList() : new();
    /// <summary>Muri, vija, pika ose zona e zgjedhur.</summary>
    public LoadItem? SelLoad => _loadSel is null ? null : (S.Live.Loads ?? new()).FirstOrDefault(l => l.Id == _loadSel && l.Levels.Contains(Level.Id));
    public LoadField? HoverField { get; private set; }
    public LoadItem? HoverLoad { get; private set; }

    void NoLoad() { _fieldSel.Clear(); _loadSel = null; HoverField = null; HoverLoad = null; }
    bool LoadBack() { if (_fieldSel.Count == 0 && _loadSel is null) { if (LoadMode == LoadMode.Field) return false; LoadMode = LoadMode.Field; return true; } NoLoad(); return true; }

    /// <summary>Vija, muri, pika ose zona nën pikë; fushat nuk janë këtu.</summary>
    public LoadItem? LoadAt(P2 q, double tol) => Loads.On(S.Live, Level.Id).Where(l => l.Kind != LoadKinds.Field).Select(l => (L: l, D: l.Kind == LoadKinds.Zone ? Geo.Inside(l.Pts, q) ? tol * 0.9 : double.MaxValue
            : l.Kind == LoadKinds.Point ? (l.Pts[0] - q).Len - tol * 0.5 : Enumerable.Range(1, l.Pts.Count - 1).Select(i => Geo.DistToSeg(q, l.Pts[i - 1], l.Pts[i])).DefaultIfEmpty(double.MaxValue).Min() - Math.Max(l.T, 100) / 2))
        .Where(x => x.D <= tol * 0.95).OrderBy(x => x.D).Select(x => x.L).FirstOrDefault();

    void LoadClick(double tol, bool add)
    {
        Message = ""; if (LoadMode != LoadMode.Field) { LoadPoint(tol); return; }
        if (!add && LoadAt(_raw, tol * 0.5) is { } l) { NoLoad(); _loadSel = l.Id; return; }
        _loadSel = null; var f = LoadsNow?.FieldAt(_raw); if (f is null) { if (!add) _fieldSel.Clear(); return; }
        bool was = SelFields.Contains(f); if (!add) _fieldSel.Clear(); else _fieldSel.RemoveAll(q => LoadsNow!.FieldAt(q) == f);
        if (!add || !was) _fieldSel.Add(f.At);
    }

    void WindowLoads(P2 a, P2 b, bool add)
    {
        var w = Geo.BoundsOf(new[] { a, b }); if (!add) NoLoad(); _loadSel = null;
        foreach (var f in LoadsNow?.Fields ?? new()) if (w.Contains(f.At) && !SelFields.Contains(f)) _fieldSel.Add(f.At);
        Message = _fieldSel.Count > 0 ? $"{_fieldSel.Count} {(_fieldSel.Count == 1 ? "fushë e zgjedhur" : "fusha të zgjedhura")}" : ""; Changed?.Invoke();
    }

    /// <summary>Të gjitha fushat me të njëjtin përdorim si ajo e zgjedhura; pa zgjedhje të gjitha.</summary>
    public void SelectFields(string? use = null) { NoLoad(); foreach (var f in LoadsNow?.Fields ?? new()) if (use is null || f.Use.Key == use) _fieldSel.Add(f.At); Changed?.Invoke(); }
    public void SelectLoad(string id) { NoLoad(); _loadSel = id; Changed?.Invoke(); }

    // ---------------------------------------------------------------- katet

    /// <summary>Katet me soletë të kësaj kulle, pa themelin dhe pa tarracën (ajo ka ngarkesat e saj).</summary>
    List<Level> LoadFloors()
    {
        var l = S.Live.LevelsOf(Level.Tower).Where(x => S.FloorOf(x) is { Lowest: false, Slabs.Count: > 0 }).OrderBy(x => x.Elev).ToList(); if (l.Count > 1 && l[^1].Id != Level.Id) l.RemoveAt(l.Count - 1); return l;
    }
    public List<string> LoadLevels(LoadScope s)
    {
        var l = s switch { LoadScope.All => LoadFloors().Select(x => x.Id).ToList(), LoadScope.Same when Floor is { Levels.Count: > 1 } fl => fl.Levels.Select(x => x.Id).ToList(), _ => new() { Level.Id } }; if (!l.Contains(Level.Id)) l.Add(Level.Id); return l;
    }
    /// <summary>"KATI 1", "KATI 1 → KATI 4".</summary>
    public string LoadScopeText(LoadScope s) => PlanLoads.LevelsText(S.Live, LoadLevels(s));

    // ---------------------------------------------------------------- vlerat

    /// <summary>
    /// Muret e fasadës mbi trarët e perimetrit (<see cref="PlanFacade"/>), me llojin, lartësinë dhe hapjet e murit që është zgjedhur; te katet e
    /// <paramref name="scope"/>, secili me perimetrin e vet. Ku ka tashmë një mur në atë vijë, nuk vihet dy herë.
    /// </summary>
    public bool Facade(LoadScope scope)
    {
        var l = new List<LoadItem>(); int had = 0;
        foreach (var id in LoadLevels(scope))
        {
            if (S.Live.Levels.FirstOrDefault(x => x.Id == id) is not { } lv) continue; var on = Loads.On(S.Live, id).Where(x => x.Kind == LoadKinds.Wall && x.Pts.Count > 1).ToList();
            foreach (var r in PlanFacade.Of(S.Live, lv))
            {
                var m = (r.A + r.B) / 2; if (on.Any(w => Enumerable.Range(1, w.Pts.Count - 1).Any(i => Geo.DistToSeg(m, w.Pts[i - 1], w.Pts[i]) < 200))) { had++; continue; }
                if (l.FirstOrDefault(x => (x.Pts[0] - r.A).Len < 5 && (x.Pts[1] - r.B).Len < 5) is { } same) { same.Levels.Add(id); continue; }
                l.Add(new() { Kind = LoadKinds.Wall, Name = "fasadë", Use = NewWall, T = Loads.Wall(NewWall).T, H = NewWallH, Open = NewWallOpen, Levels = new() { id }, Pts = new() { r.A, r.B } });
            }
        }
        if (l.Count == 0) { Message = had > 0 ? "Fasada: trarët e perimetrit e kanë tashmë murin" : "Fasada: nuk ka trarë perimetri me kat sipër tyre"; Changed?.Invoke(); return false; }
        double m0 = l.Sum(x => (x.Pts[1] - x.Pts[0]).Len * x.Levels.Count) / 1000; var lvs = l.SelectMany(x => x.Levels).Distinct().ToList();
        if (!LoadDo(PlanLoads.AddAll(S, l, $"+ fasada {NewWall} · {Num.F(m0, "0")} m · {PlanLoads.LevelsText(S.Live, lvs)}"))) return false;
        Message = $"Fasada: {l.Count} mure, {Num.F(m0, "0")} m gjithsej, {PlanLoads.LevelsText(S.Live, lvs)}"; Changed?.Invoke(); return true;
    }

    internal bool LoadDo(PlanOp? op, string? merge = null) { if (op is null) return false; op.Level = Level.Name; return Do(new[] { op }, merge); }

    /// <summary>Përdorimi i fushave të zgjedhura; bosh = si te rregullat. Vlerat e shkruara me dorë zëvendësohen nga ato të përdorimit.</summary>
    public bool SetUse(string use)
    {
        var f = SelFields; if (f.Count == 0) { Message = "Zgjidh një fushë në plan"; Changed?.Invoke(); return false; }
        return LoadDo(PlanLoads.SetFields(S, f, LoadLevels(LoadFor), x => (use, x.Item?.G, null)));
    }

    /// <summary>Shtresat (G2) ose e përkohshmja (Q) e fushave të zgjedhura, kN/m²; secila e mban përdorimin e vet.</summary>
    public bool SetFieldValues(double? g, double? q)
    {
        var f = SelFields; if (f.Count == 0 || g is < 0 or > 100 || q is < 0 or > 100) return false;
        return LoadDo(PlanLoads.SetFields(S, f, LoadLevels(LoadFor), x => (x.Use.Key, g ?? x.Item?.G, q ?? x.Item?.Q)));
    }

    public bool NameFields(string name) { var f = SelFields; return f.Count > 0 && LoadDo(PlanLoads.SetFields(S, f, LoadLevels(LoadFor), x => (x.Use.Key, x.Item?.G, x.Item?.Q), name.Trim())); }

    /// <summary>Ndryshon ngarkesën e zgjedhur (murin, vijën, pikën, zonën).</summary>
    public bool EditLoad(Action<LoadItem> set, string? merge = null) { if (SelLoad is not { } l) return false; var c = l.Copy(); set(c); return LoadDo(PlanLoads.Edit(S, new[] { c }), merge); }

    void NudgeLoad(P2 v) => EditLoad(c => c.Pts = c.Pts.Select(q => R(q + v)).ToList(), "ngarkesa-shigjetat");

    public bool DeleteLoad()
    {
        if (SelLoad is { } l) { bool ok = LoadDo(PlanLoads.Remove(S, new[] { l })); _loadSel = null; Changed?.Invoke(); return ok; }
        return SelFields.Any(f => f.Item is not null) && LoadDo(PlanLoads.SetFields(S, SelFields, LoadLevels(LoadFor), "", null, null));
    }

    /// <summary>Tasti K: ngarkesat e këtij kati edhe te të gjitha katet e tjera, pa tarracën.</summary>
    public bool SpreadLoads()
    {
        var to = LoadLevels(LoadScope.All); if (PlanLoads.Spread(S, Level.Id, to) is { } op) return LoadDo(op);
        Message = Loads.On(S.Live, Level.Id).Any() ? "Katet e tjera i kanë të njëjtat ngarkesa" : "Ky kat nuk ka ngarkesa të vendosura: vlejnë rregullat"; Changed?.Invoke(); return false;
    }

    // ---------------------------------------------------------------- vizatimi

    LoadItem NewLoad(params P2[] pts) => LoadMode switch
    {
        LoadMode.Wall => new() { Kind = LoadKinds.Wall, Use = NewWall, T = Loads.Wall(NewWall).T, H = NewWallH, Open = NewWallOpen, Levels = LoadLevels(LoadFor), Pts = pts.ToList() },
        LoadMode.Line => new() { Kind = LoadKinds.Line, Name = NewLineName, G = NewLineG, Q = NewLineQ > 0 ? NewLineQ : null, Levels = LoadLevels(LoadFor), Pts = pts.ToList() },
        LoadMode.Point => new() { Kind = LoadKinds.Point, Name = NewPointName, G = NewPointG, Q = NewPointQ > 0 ? NewPointQ : null, Levels = LoadLevels(LoadFor), Pts = pts.ToList() },
        _ => new() { Kind = LoadKinds.Zone, Use = NewZone, Levels = LoadLevels(LoadFor), Pts = pts.ToList() },
    };

    void LoadPoint(double tol = 100)
    {
        switch (LoadMode)
        {
            case LoadMode.Point: LoadPut(NewLoad(Cursor)); break;
            case LoadMode.Zone: if (Points.Count > 2 && (Cursor - Points[0]).Len < tol) { LoadEnd(); return; } if (Points.Count == 0 || (Cursor - Points[^1]).Len > 20) Points.Add(Cursor); break;
            default:
                if (Points.Count == 0) { Points.Add(Cursor); break; } if ((Cursor - Points[0]).Len < 50) { Message = "Pikat janë shumë afër"; break; }
                var b = Cursor; if (LoadPut(NewLoad(Points[0], b))) { Points.Clear(); Points.Add(b); } break;      // vazhdon nga skaji, si muri
        }
    }

    bool LoadPut(LoadItem l) { if (Floor is not { Slabs.Count: > 0 }) { Message = $"{Level.Name} nuk ka soletë: vizatoje te hapi 2, pastaj ngarkesat"; return false; } return LoadDo(PlanLoads.Add(S, l)); }

    void LoadEnd()
    {
        if (LoadMode == LoadMode.Zone && Points.Count > 2) { var p = Points.ToArray(); Points.Clear(); if (Math.Abs(Geo.Area(p)) < 1e4) { Message = "Zona nuk ka sipërfaqe"; return; } LoadPut(NewLoad(p)); return; }
        Points.Clear(); Typed = "";
    }

    /// <summary>Ç'del po të klikohet tani: "mur 12 cm: 4.4 kN/m".</summary>
    public string GhostLoad { get; private set; } = "";

    void LoadGhost(P2 q)
    {
        GhostLoad = ""; HoverField = null; HoverLoad = null;
        if (LoadMode == LoadMode.Field) { HoverLoad = LoadAt(_raw, _tol * 0.5); HoverField = HoverLoad is null ? LoadsNow?.FieldAt(_raw) : null; return; }
        if (LoadMode == LoadMode.Zone) { if (Points.Count > 0) { GhostPoly.AddRange(Points); GhostPoly.Add(q); GhostOpen = Points.Count < 2; } GhostLoad = PlanLoads.Text(S.Live, NewLoad(q), S.Rules, Level); return; }
        if (LoadMode == LoadMode.Point) { GhostLoad = PlanLoads.Text(S.Live, NewLoad(q), S.Rules, Level); return; }
        if (Points.Count == 0 || (q - Points[0]).Len < 1) return; GhostLine = (Points[0], q); GhostLoad = PlanLoads.Text(S.Live, NewLoad(Points[0], q), S.Rules, Level);
    }

    string LoadPrompt() => LoadMode switch
    {
        LoadMode.Field => SelLoad is { } l ? $"{PlanLoads.Text(S.Live, l, S.Rules, Level)} · shigjetat: 1 cm (Shift 10 cm) · Del: fshi" : _fieldSel.Count > 0 ? "Përdorimi dhe vlerat te paneli · Shift: disa fusha · K: në të gjitha katet · Del: si te rregullat" : "Kliko një fushë për ta ndryshuar · Shift: disa fusha · tërhiq një dritare për shumë",
        LoadMode.Zone => Points.Count < 3 ? "Zona: kulmet me radhë" : "Zona: kulmi tjetër · Enter e mbyll",
        LoadMode.Point => "Ngarkesa në pikë: kliko vendin",
        LoadMode.Wall => Points.Count == 0 ? "Muri ndarës: pika e parë" : $"{GhostLoad} · pika e dytë, ose gjatësia në cm → Enter · Esc e mbyll",
        _ => Points.Count == 0 ? "Vija: pika e parë" : $"{GhostLoad} · pika e dytë, ose gjatësia në cm → Enter · Esc e mbyll",
    };
}
