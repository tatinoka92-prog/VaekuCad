using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Çfarë vihet nën ndërtesë: radieri nga muret, themelet nën kolona, shiritat nën mure, trarët lidhës, kokat me pilota, pilotat nën radier, gropa e ashensorit.</summary>
public enum FoundMode { Raft, Pads, Strips, Ties, Caps, WallCaps, PileGrid, Pit }

/// <summary>Një themel i propozuar, siç del në plan para se të vendoset.</summary>
public sealed class FoundGhost
{
    public List<Element> On { get; init; } = new();
    public List<P2> Poly { get; init; } = new();
    public List<P2> Piles { get; init; } = new();
    public double D { get; init; }
    /// <summary>"1200 kN · 260×260×60".</summary>
    public string Text { get; init; } = "";
    public bool Ok { get; init; } = true;
    public string Why { get; init; } = "";
    public PadPlan? Pad { get; init; }
    public CapPlan? Cap { get; init; }
    public RaftCheck? Raft { get; init; }
    public PitPlan? Pit { get; init; }
    /// <summary>Kontura e jashtme e gropës, me anësoret.</summary>
    public List<P2> Rim { get; init; } = new();
    public double H { get; init; }
    /// <summary>Themelet e vjetra që zëvendëson.</summary>
    public List<string> Old { get; init; } = new();
    public double Volume => Pit is { } g ? g.Volume : (Pad is null && Cap is { Head: not null } ? 0 : Math.Abs(Geo.Area(Poly)) * H) + (Cap is { } c ? c.Piles.Count * Math.PI * c.D * c.D / 4 * c.Length : 0);
}

/// <summary>
/// Themelet te redaktori (Urimi: vizatimi nga fillimi). Mausi mbi një kolonë ose mur tregon themelin me madhësinë që del nga forca dhe nga toka;
/// klikimi e vendos, Shift ose dritarja zgjedhin disa, Enter i vendos të gjitha ato që mungojnë, bashkë me trarët lidhës.
/// </summary>
public sealed partial class PlanEditor
{
    public FoundMode FoundMode { get => _found; set { if (_found == value) return; _found = value; FoundPicked.Clear(); Points.Clear(); Typed = ""; Message = ""; Track(); Update(); } }
    FoundMode _found = FoundMode.Pads;
    /// <summary>Përmasat e themelit të ri; 0 = dalin vetë.</summary>
    public PadSpec PadNew { get; set; } = new();
    /// <summary>Pilota që vizatohet. Aftësia del nga rregulli RP-08 për diametrin dhe gjatësinë e saj (<see cref="Rules.Urim.PileCap"/>).</summary>
    public PileSpec PileNew { get { _pile ??= new PileSpec(600, S.Rules.PileLength); return _pile with { Capacity = S.Rules.PileCap(_pile.D, _pile.Length) }; } set => _pile = value; }
    PileSpec? _pile;
    public double RaftH { get; set; } = 800;
    public double RaftOut { get => _raftOut ?? S.Rules.RaftOut; set => _raftOut = value; }
    double? _raftOut;
    /// <summary>Bashkë me themelet dhe kokat vihen edhe trarët lidhës me fqinjët.</summary>
    public bool WithTies { get; set; } = true;

    /// <summary>Kolonat ose muret e zgjedhura me Shift ose me dritare.</summary>
    public List<string> FoundPicked { get; } = new();
    /// <summary>Themelet nën maus dhe ato të zgjedhura.</summary>
    public List<FoundGhost> FoundHot { get; } = new();
    /// <summary>Propozimi për gjithë ato që mungojnë: vizatohet i zbehtë dhe vendoset me Enter.</summary>
    public IReadOnlyList<FoundGhost> FoundAll => Tool == PlanTool.Found ? Proposal().All : Array.Empty<FoundGhost>();
    /// <summary>Trarët lidhës që do të vihen me këtë propozim.</summary>
    public List<(P2 A, P2 B)> FoundTies { get; } = new();

    // ================================================================= kuota e themelit

    /// <summary>Kuota ku mbështeten kolonat dhe muret e para të kullës së hapur; pa to, kati më i ulët.</summary>
    public double FoundZ
    {
        get
        {
            var lv = S.Live.LevelsOf(Level.Tower); if (FoundDraw.Feet(S.Live, Level.Elev).Count + FoundDraw.WallFeet(S.Live, Level.Elev).Count > 0 && lv.Count > 0 && Level.Elev <= lv[0].Elev + 1) return Level.Elev;
            var z = S.Live.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && e.Role.Length == 0 && (Level.Tower.Length == 0 || S.Live.TowerOf(e) is not { } t || t.Name == Level.Tower)).Select(e => Math.Min(e.P1.Z, e.P2.Z)).ToList();
            return z.Count > 0 ? z.Min() : lv.Count > 0 ? lv[0].Elev : Level.Elev;
        }
    }

    /// <summary>Plani ku vizatohen themelet: kati te <see cref="FoundZ"/>.</summary>
    public Level FoundLevel { get { double z = FoundZ; return S.Home(S.Live.LevelsOf(Level.Tower).OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault() ?? Level); } }

    /// <summary>Hap planin e themelit, kur i hapuri është një kat sipër; true kur u ndryshua.</summary>
    public bool OpenFound() { var l = FoundLevel; if (l.Id == Level.Id) return false; Open(l); Applied?.Invoke(); return true; }

    // ================================================================= propozimi

    sealed class FoundCache { public string Key = ""; public Urim? Rules; public List<FoundGhost> All = new(); public Dictionary<string, FoundGhost?> One = new(); public FootLoads? N; public double Z; }
    FoundCache _fc = new(); (int Version, Urim Rules, FootLoads N)? _loads1;

    /// <summary>Forcat te këmbët e kolonave dhe mureve: nga MIDAS kur janë marrë, përndryshe nga ngarkesat e vizatuara.</summary>
    public FootLoads FootN { get { if (_loads1 is not { } l || l.Version != S.Version || !ReferenceEquals(l.Rules, S.Rules)) _loads1 = l = (S.Version, S.Rules, FootLoads.Of(S.Live, S.Rules, _detailed)); return l.N; } }

    VkProject? _detailed; string _bars = "";
    /// <summary>Projekti i armuar i kontrollit të fundit: themeli merr Ø e fitilave nga kolonat e tij. Propozimi rillogaritet vetëm kur ato ndryshojnë.</summary>
    public VkProject? Detailed
    {
        get => _detailed;
        set
        {
            _detailed = value; string k = value is null ? "" : string.Join("|", value.Of(Cat.Column).Where(e => e.Rebar.Count > 0).Select(e => $"{e.Id}:{e.Rebar.Max(b => b.Dia):0}:{e.Req?.AsLong ?? 0:0}"));
            if (k == _bars) return; _bars = k; _loads1 = null; _fc = new();
        }
    }

    (double B, double H)? TieNew => WithTies ? (PadNew.TieB, PadNew.TieH) : null;

    FoundCache Proposal()
    {
        string key = $"{S.Version}|{Level.Id}|{FoundMode}|{WithTies}|{PadNew}|{PileNew}|{PitNew}|{RaftH}|{RaftOut}"; if (_fc.Key == key && ReferenceEquals(_fc.Rules, S.Rules)) return _fc;
        var c = _fc = new FoundCache { Key = key, Rules = S.Rules, N = FootN, Z = FoundZ }; var p = S.Live; var r = S.Rules; double z = c.Z;
        var cols = FoundDraw.Alone(p, z).Where(e => FoundDraw.Under(p, FoundDraw.Base(e).XY, z) is null).ToList(); var walls = FoundDraw.WallFeet(p, z).Where(e => FoundDraw.Under(p, (e.P1.XY + e.P2.XY) / 2, z) is null).ToList();
        switch (FoundMode)
        {
            case FoundMode.Raft:
                if (FoundDraw.Plates(p).Any(f => PlanSheet.KindOf(f) == SlabKind.Raft && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 300)) break;
                if (FoundDraw.Raft(p, z, RaftOut) is { } o) c.All.Add(RaftGhost(o.Poly, o.From)); break;
            case FoundMode.Pads: c.All.AddRange(FoundDraw.Pads(p, r, c.N, cols, PadNew, z, out var old).Select(Of)); if (old.Count > 0 && c.All.Count > 0) c.All[0].Old.AddRange(old); break;
            case FoundMode.Strips: c.All.AddRange(FoundDraw.Strips(p, r, c.N, walls, PadNew, z).Select(Of)); break;
            case FoundMode.Caps: c.All.AddRange(FoundDraw.Caps(p, r, c.N, cols, PileNew, z, out _, TieNew).Select(Of)); break;
            case FoundMode.WallCaps: c.All.AddRange(FoundDraw.WallCaps(p, r, c.N, walls, PileNew, z).Select(Of)); break;
            case FoundMode.PileGrid: foreach (var f in Rafts(z)) if (Grid(f) is { Piles.Count: > 0 } g) c.All.Add(g); break;
            case FoundMode.Pit: c.All.AddRange(OpenWells(z).Select(w => PitGhost(w.Poly, "kafazi", w.Walls))); break;
        }
        return c;
    }

    IEnumerable<Element> Rafts(double z) => FoundDraw.Plates(S.Live).Where(f => PlanSheet.KindOf(f) == SlabKind.Raft && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 300);
    FoundGhost Grid(Element raft) => Of(FoundDraw.PileGrid(S.Live, S.Rules, FootN, raft, PileNew, FoundDraw.Directions(S.Live).FirstOrDefault() + PileNew.Turn * Math.PI / 2)) is var g ? new FoundGhost { On = new() { raft }, Poly = raft.Outline.Select(q => q.XY).ToList(), Piles = g.Piles, D = g.D, H = 0, Text = $"{g.Cap!.Piles.Count} pilota Ø{Cm(g.D)}", Ok = g.Ok, Why = g.Why, Cap = g.Cap } : g;

    FoundGhost RaftGhost(List<P2> poly, string from) { var k = FoundDraw.Check(S.Live, S.Rules, FootN, poly, RaftH, FoundZ); return new FoundGhost { Poly = poly, H = RaftH, Raft = k, Ok = k.Ok, Why = from, Text = $"h={Cm(RaftH)} · {Num.F(k.Area, "0.0")} m²" }; }
    static string Kn1(double n) => Num.F(n, "0");
    static FoundGhost Of(PadPlan f) => new() { On = f.On, Poly = f.Poly, H = f.H, Pad = f, Ok = f.Ok, Why = f.Why, Text = $"{Kn1(f.Strip ? f.N : f.N)} kN{(f.Strip ? "/m" : "")} · {f.Size}" };
    static FoundGhost Of(CapPlan c) => new() { On = c.On, Poly = c.Poly, Piles = c.Piles, D = c.D, H = c.H, Cap = c, Ok = c.Ok, Why = c.Why, Text = $"{Kn1(c.N + c.G)} / {Kn1(c.Piles.Count > 0 ? c.Capacity / c.Piles.Count : 0)} kN → {c.Piles.Count} {(c.Piles.Count == 1 ? "pilotë" : "pilota")}" };

    /// <summary>Themeli për një kolonë, mur ose radier: nga propozimi, ose i rillogaritur kur aty ka tashmë një themel.</summary>
    FoundGhost? FoundFor(Element e)
    {
        var c = Proposal(); if (c.All.FirstOrDefault(g => g.On.Contains(e)) is { } g0) return g0; if (c.One.TryGetValue(e.Id, out var was)) return was;
        FoundGhost? g = null; var p = S.Live; List<string> old;
        switch (FoundMode)
        {
            case FoundMode.Pads when e.Cat == Cat.Column: g = Of(FoundDraw.Pads(p, S.Rules, c.N!, new[] { e }, PadNew, c.Z, out old)[0]); g.Old.AddRange(old); break;
            case FoundMode.Caps when e.Cat == Cat.Column: g = Of(FoundDraw.Caps(p, S.Rules, c.N!, new[] { e }, PileNew, c.Z, out old, TieNew)[0]); g.Old.AddRange(old); break;
        }
        return c.One[e.Id] = g;
    }

    /// <summary>Kolona, muri ose radieri nën maus, sipas asaj që vizatohet.</summary>
    Element? FoundAt(P2 q)
    {
        double z = Proposal().Z, best = Math.Max(_tol, 300); Element? on = null;
        IEnumerable<Element> l = FoundMode switch
        {
            FoundMode.Pads or FoundMode.Caps => FoundDraw.Feet(S.Live, z).Where(c => FoundDraw.Under(S.Live, FoundDraw.Base(c).XY, z) is not { } f || Footings.IsPad(f) || PileDesign.IsCap(f)),
            FoundMode.Strips or FoundMode.WallCaps => FoundDraw.WallFeet(S.Live, z).Where(w => FoundDraw.Under(S.Live, (w.P1.XY + w.P2.XY) / 2, z) is null),
            _ => Array.Empty<Element>(),
        };
        foreach (var e in l) { var o = PlanEl.Outline(e); double d = o.Count > 2 && Geo.Inside(o, q) ? 0 : o.Count > 2 ? Geo.DistToPoly(o, q) : 1e9; if (d < best) { best = d; on = e; } }
        if (on is not null) return on;
        // brenda një themeli të propozuar: ai themel
        foreach (var g in Proposal().All) if (g.Poly.Count > 2 && Geo.Inside(g.Poly, q) && g.On.Count > 0) return g.On.OrderBy(e => Geo.DistToPoly(PlanEl.Outline(e), q)).First();
        return null;
    }

    // ================================================================= mausi dhe tastiera

    void FoundShow(P2 q)
    {
        FoundHot.Clear(); FoundTies.Clear(); var c = Proposal();
        if (FoundMode == FoundMode.Ties)
        {
            if (Points.Count > 0 && (q - Points[0]).Len > 200) { var u = (q - Points[0]).Unit.Perp * (PadNew.TieB / 2); GhostPoly.AddRange(new[] { Points[0] - u, q - u, q + u, Points[0] + u }); }
            else FoundTies.AddRange(TiesFor(null)); return;
        }
        if (FoundMode == FoundMode.Raft) { FoundHot.AddRange(c.All); return; }
        if (FoundMode == FoundMode.Pit) { if (PitAt() is { } pg) FoundHot.Add(pg); else if (Points.Count > 0) { GhostOpen = true; GhostPoly.AddRange(new[] { Points[0], q }); } return; }
        foreach (var id in FoundPicked) if (S.Live.Elements.FirstOrDefault(e => e.Id == id) is { } e && FoundFor(e) is { } g && !FoundHot.Contains(g)) FoundHot.Add(g);
        if (FoundAt(_raw) is { } h && FoundFor(h) is { } hg && !FoundHot.Contains(hg)) FoundHot.Add(hg);
        if (WithTies && FoundMode is FoundMode.Pads or FoundMode.Caps) FoundTies.AddRange(TiesFor(FoundHot.Count > 0 ? FoundHot : c.All));
    }

    /// <summary>Trarët lidhës që u duhen këtyre themeleve; null = të gjithë ata që mungojnë te themelet e vendosura.</summary>
    List<(P2 A, P2 B)> TiesFor(IReadOnlyList<FoundGhost>? l)
    {
        double z = Proposal().Z; var all = FoundDraw.Ties(S.Live, z, PadNew.TieB, l?.Select(g => (IReadOnlyList<P2>)g.Poly)); if (l is null) return all;
        var straps = l.Select(g => g.Pad?.Strap).Where(x => x.HasValue).Select(x => x!.Value).ToList();
        return all.Where(t => l.Any(g => Geo.Inside(g.Poly, t.A) || Geo.Inside(g.Poly, t.B)) && !straps.Any(s => (s.A - t.A).Len + (s.B - t.B).Len < 1500 || (s.A - t.B).Len + (s.B - t.A).Len < 1500)).ToList();
    }

    void FoundClick(bool add)
    {
        switch (FoundMode)
        {
            case FoundMode.Raft: FoundEnd(); return;
            case FoundMode.Pit: PitClick(); return;
            case FoundMode.Ties:
                if (Points.Count == 0) { Points.Add(Cursor); return; }
                if ((Cursor - Points[0]).Len < 500) { Message = "Trau lidhës: kliko themelin tjetër"; return; }
                var (a, b) = (Points[0], Cursor); Points.Clear(); GhostPoly.Clear(); PutFound(Array.Empty<FoundGhost>(), new() { (a, b) }); return;
            case FoundMode.PileGrid:
                if (Rafts(Proposal().Z).FirstOrDefault(f => Geo.Inside(f.Outline.Select(q => q.XY).ToList(), Cursor)) is not { } raft) { Message = "Pilotat: kliko mbi radierin"; return; }
                PutFound(new[] { Grid(raft) }, new()); return;
        }
        if (FoundAt(_raw) is not { } e) { Message = FoundMode is FoundMode.Strips or FoundMode.WallCaps ? "Kliko një mur pa themel" : "Kliko një kolonë"; return; }
        if (add) { if (!FoundPicked.Remove(e.Id)) FoundPicked.Add(e.Id); Message = FoundPicked.Count == 0 ? "" : $"{FoundPicked.Count} të zgjedhura: Enter i vendos{(FoundMode == FoundMode.Pads && FoundPicked.Count is > 1 and < 5 ? ", B një themel të përbashkët" : "")}"; return; }
        if (FoundPicked.Count > 0) { if (!FoundPicked.Contains(e.Id)) FoundPicked.Add(e.Id); FoundEnd(); return; }
        if (FoundFor(e) is { } g) PutFound(new[] { g }, WithTies && FoundMode is FoundMode.Pads or FoundMode.Caps ? TiesFor(new[] { g }) : new());
    }

    /// <summary>Enter dhe butoni "Vendos …": ato të zgjedhura, ose të gjitha që mungojnë.</summary>
    void FoundEnd()
    {
        if (FoundMode == FoundMode.Pit) { PitEnd(); return; }
        if (FoundMode == FoundMode.Ties) { var t = TiesFor(null); if (t.Count == 0) Message = "Asnjë tra lidhës nuk mungon"; else PutFound(Array.Empty<FoundGhost>(), t); return; }
        var l = FoundPicked.Count > 0 ? FoundPicked.Select(id => S.Live.Elements.FirstOrDefault(e => e.Id == id)).OfType<Element>().Select(FoundFor).OfType<FoundGhost>().Distinct().ToList() : Proposal().All.ToList();
        if (l.Count == 0) { Message = NothingFound(); return; }
        PutFound(l, WithTies && FoundMode is FoundMode.Pads or FoundMode.Caps ? TiesFor(l) : new());
    }

    string NothingFound() => FoundMode switch
    {
        FoundMode.Raft => Rafts(Proposal().Z).Any() ? "Radieri është vizatuar: zgjidhe për ta ndryshuar" : "Radieri: vizato më parë kolonat ose muret e bazamentit",
        FoundMode.PileGrid => Rafts(Proposal().Z).Any() ? "Pilotat nën radier janë vendosur" : "Pilotat: vizato më parë radierin",
        FoundMode.Pit => !Rafts(Proposal().Z).Any() ? "Gropa: vizato më parë radierin" : FoundDraw.Pits(S.Live).Any() ? "Asnjë kafaz pa gropë" : "Asnjë kafaz i mbyllur: vizato gropën me dy cepa",
        FoundMode.Strips or FoundMode.WallCaps => "Asnjë mur pa themel", _ => "Asnjë kolonë pa themel",
    };

    /// <summary>Një themel i përbashkët nën kolonat e zgjedhura (tasti B).</summary>
    public bool FoundJoin()
    {
        var on = FoundPicked.Select(id => S.Live.Elements.FirstOrDefault(e => e.Id == id)).OfType<Element>().Where(e => e.Cat == Cat.Column).ToList(); if (FoundMode != FoundMode.Pads || on.Count is < 2 or > 4) { Message = "Bashko: zgjidh 2 deri 4 kolona me Shift"; Changed?.Invoke(); return false; }
        var c = Proposal(); var g = Of(FoundDraw.Pad(S.Live, S.Rules, c.N!, on, PadNew with { Side = PadSide.Mid, B = 0, L = 0 }, c.Z)); g.Old.AddRange(FoundDraw.Own(S.Live, on, c.Z).Select(e => e.Id)); PutFound(new[] { g }, WithTies ? TiesFor(new[] { g }) : new()); return true;
    }

    /// <summary>Një pilotë më shumë ose më pak te kokat (tastet + dhe −); 0 = numri del vetë nga forca.</summary>
    public void PileStep(int by)
    {
        int now = PileNew.Count > 0 ? PileNew.Count : FoundHot.FirstOrDefault()?.Cap?.Piles.Count ?? Proposal().All.Select(g => g.Piles.Count).DefaultIfEmpty(1).Max(); int i = Array.FindIndex(FoundDraw.CapCounts, n => n >= now);
        i = Math.Clamp((i < 0 ? FoundDraw.CapCounts.Length - 1 : i) + by, 0, FoundDraw.CapCounts.Length - 1); PileNew = PileNew with { Count = FoundDraw.CapCounts[i] }; Update();
    }

    /// <summary>Tastet e themeleve: + dhe − pilota, R rrotullon kokën, B bashkon.</summary>
    public bool FoundKey(char c)
    {
        if (Tool != PlanTool.Found) return false; bool cap = FoundMode is FoundMode.Caps or FoundMode.PileGrid;
        switch (char.ToUpperInvariant(c))
        {
            case '+' or '=' when FoundMode == FoundMode.Caps: PileStep(1); return true;
            case '-' when FoundMode == FoundMode.Caps: PileStep(-1); return true;
            case 'R' when cap: PileNew = PileNew with { Turn = (PileNew.Turn + 1) % 4 }; Update(); return true;
            case 'B' when FoundMode == FoundMode.Pads: FoundJoin(); return true;
        }
        return false;
    }

    void FoundWindow(P2 a, P2 b, bool add)
    {
        if (!add) FoundPicked.Clear(); var w = Geo.BoundsOf(new[] { a, b }); double z = Proposal().Z; bool cross = b.X < a.X;
        var l = FoundMode is FoundMode.Strips or FoundMode.WallCaps ? FoundDraw.WallFeet(S.Live, z).Where(e => FoundDraw.Under(S.Live, (e.P1.XY + e.P2.XY) / 2, z) is null) : FoundMode is FoundMode.Pads or FoundMode.Caps ? FoundDraw.Feet(S.Live, z) : Array.Empty<Element>();
        foreach (var e in l) { var o = Geo.BoundsOf(PlanEl.Outline(e)); bool hit = cross ? o.MinX <= w.MaxX && o.MaxX >= w.MinX && o.MinY <= w.MaxY && o.MaxY >= w.MinY : o.MinX >= w.MinX && o.MaxX <= w.MaxX && o.MinY >= w.MinY && o.MaxY <= w.MaxY; if (hit && !FoundPicked.Contains(e.Id) && FoundFor(e) is not null) FoundPicked.Add(e.Id); }
        Message = FoundPicked.Count > 0 ? $"{FoundPicked.Count} të zgjedhura: Enter i vendos" : ""; Update();
    }

    // ================================================================= përshtatja me forcat e analizës

    (int Version, object? Loads, List<(Element Old, PadPlan New)> L)? _fit;

    /// <summary>Themelet e veçuara që nuk kalojnë me forcat e tanishme, me përmasat që u duhen (themelet e të njëjtit tip rriten bashkë).</summary>
    public IReadOnlyList<(Element Old, PadPlan New)> PadsToFit
    {
        get { var n = FootN; if (_fit is not { } f || f.Version != S.Version || !ReferenceEquals(f.Loads, n)) _fit = f = (S.Version, n, FoundDraw.Fit(S.Live, S.Rules, n)); return f.L; }
    }

    /// <summary>Vendos përmasat e reja të këtyre themeleve (null = të gjitha që nuk kalojnë). Themeli mban emrin dhe vendin e vet.</summary>
    public bool FitPads(IReadOnlyCollection<string>? only = null)
    {
        var all = PadsToFit; var l = only is null ? all.ToList() : all.Where(x => only.Contains(x.Old.Id) || all.Any(o => only.Contains(o.Old.Id) && o.Old.Type == x.Old.Type && o.New.Size == x.New.Size)).ToList();
        if (l.Count == 0) { Message = "Asnjë themel nuk ka nevojë të rritet"; Changed?.Invoke(); return false; }
        var els = l.Select(x => { var e = FoundDraw.Make(x.New, x.Old.Id, x.Old.Outline.Max(q => q.Z)); e.Mark = x.Old.Mark; e.BaseLevel = x.Old.BaseLevel; e.TopLevel = x.Old.TopLevel; e.Material = x.Old.Material; return e; }).ToList();
        string t = l.Count == 1 ? $"{S.Name(l[0].Old)} → {l[0].New.Size}" : $"{l.Count} themele sipas forcave";
        return Apply(new[] { new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = els.Select(e => e.Id).ToList(), Ids = els.Select(e => e.Id).ToList(), Level = FoundLevel.Name, Text = t } });
    }

    // ================================================================= vendosja

    bool PutFound(IReadOnlyList<FoundGhost> l, List<(P2 A, P2 B)> ties)
    {
        var c = Proposal(); double z = c.Z; var els = new List<Element>(); var old = l.SelectMany(g => g.Old).Distinct().ToList(); var r = S.Rules;
        int need = l.Sum(g => 1 + (g.Pad?.Strap is null ? 0 : 1) + g.Piles.Count) + ties.Count; var ids = new Queue<string>(S.NewIds(need));
        foreach (var g in l)
        {
            if (g.Raft is not null) els.Add(FoundDraw.Plate(ids.Dequeue(), SlabTypes.TypeOf(SlabKind.Raft, RaftH), g.Poly, RaftH, z));
            else if (g.Pad is { } f) { els.Add(FoundDraw.Make(f, ids.Dequeue(), z)); if (f.Strap is { } s) els.Add(FoundDraw.Tie(s.A, s.B, PadNew.TieB, PadNew.TieH, z, ids.Dequeue(), true)); }
            else if (g.Cap is { } k) els.AddRange(FoundDraw.Elements(k, r, z, Enumerable.Range(0, k.Piles.Count + (k.Head is null ? 1 : 0)).Select(_ => ids.Dequeue()).ToList()));
        }
        foreach (var (a, b) in ties) els.Add(FoundDraw.Tie(a, b, PadNew.TieB, PadNew.TieH, z, ids.Dequeue()));
        if (els.Count == 0) return false;
        string t = FoundText(l, ties.Count); FoundPicked.Clear();
        return Do(new[] { new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = els.Select(e => e.Id).ToList(), Ids = old, Level = FoundLevel.Name, Text = "+ " + t } });
    }

    /// <summary>"9 themele · 15 trarë lidhës", "themel 260×260×60 nën K5 · 2 trarë lidhës", "3 koka · 9 pilota Ø60".</summary>
    string FoundText(IReadOnlyList<FoundGhost> l, int ties)
    {
        string Under(FoundGhost g)
        {
            var n = g.On.Select(Spot).Distinct().OrderBy(x => x, Analysis.NaturalComparer.Instance).ToList(); if (n.Count == 0) return "";
            // muret e një kafazi: emri i kafazit, jo lista e mureve
            int cut = n[0].IndexOf(" – ", StringComparison.Ordinal); return " nën " + (n.Count > 1 && cut > 0 && n.All(x => x.StartsWith(n[0][..(cut + 3)], StringComparison.Ordinal)) ? n[0][..cut] : string.Join(" + ", n.Take(3)));
        }
        var s = new List<string>(); int piles = l.Sum(g => g.Piles.Count);
        if (l.Count > 0) s.Add(FoundMode switch
        {
            FoundMode.Raft => $"radier h={Cm(RaftH)} · {Num.F(l[0].Raft!.Area, "0.0")} m² · nga {l[0].Why}",
            FoundMode.PileGrid => $"{piles} pilota Ø{Cm(l[0].D)} nën radier",
            FoundMode.Pit => PitText(l),
            FoundMode.Caps or FoundMode.WallCaps => (l.Count == 1 ? $"{(FoundMode == FoundMode.Caps ? "kokë" : l[0].Cap!.Core ? "pllakë mbi pilota" : "shirit mbi pilota")} h={Cm(l[0].H)}{Under(l[0])}" : $"{l.Count} {(FoundMode == FoundMode.Caps ? "koka" : l.Any(g => g.Cap!.Core) ? "themele mbi pilota" : "shirita mbi pilota")}") + $" · {piles} {(piles == 1 ? "pilotë" : "pilota")} Ø{Cm(l[0].D)}",
            FoundMode.Strips => l.Count == 1 ? $"{(l[0].Pad!.Core ? "pllakë nën kafaz" : "themel shirit")} {l[0].Pad!.Size}{Under(l[0])}" : $"{l.Count} themele nën mure",
            _ => l.Count == 1 ? $"themel {l[0].Pad!.Size}{Under(l[0])}" : $"{l.Count} themele",
        });
        if (ties > 0) s.Add(ties == 1 ? $"tra lidhës {Cm(PadNew.TieB)}×{Cm(PadNew.TieH)}" : $"{ties} trarë lidhës {Cm(PadNew.TieB)}×{Cm(PadNew.TieH)}");
        return string.Join(" · ", s);
    }

    /// <summary>Emri i kolonës me vendin e saj në akse, një herë: "K1 C/2".</summary>
    string Spot(Element e) { string n = S.Name(e), at = e.Cat == Cat.Column ? GridRef.Label(S.Live, FoundDraw.Base(e).XY) : ""; return at.Length == 0 || n.Contains(at) ? n : n + " " + at; }

    string FoundPrompt() => FoundMode switch
    {
        FoundMode.Raft => FoundAll.Count > 0 ? $"Radieri nga {FoundAll[0].Why}: kliko ose Enter për ta vendosur" : NothingFound(),
        FoundMode.Pads => FoundAll.Count == 0 && FoundHot.Count == 0 ? "Asnjë kolonë pa themel · kliko një për ta ndryshuar" : "Kliko kolonën · Shift: disa · Enter: të gjitha · B: një themel i përbashkët",
        FoundMode.Strips => FoundAll.Count == 0 ? NothingFound() : "Kliko murin · Shift ose dritare: disa · Enter: të gjithë muret pa themel",
        FoundMode.Ties => Points.Count > 0 ? "Trau lidhës: kliko themelin tjetër" : "Kliko dy themele, ose Enter: të gjithë trarët lidhës që mungojnë",
        FoundMode.Caps => FoundAll.Count == 0 && FoundHot.Count == 0 ? NothingFound() : "Kliko kolonën · Shift: disa · Enter: të gjitha · + / −: pilota · R: rrotullo",
        FoundMode.WallCaps => FoundAll.Count == 0 ? NothingFound() : "Kliko murin · Enter: të gjithë muret pa themel",
        FoundMode.Pit => Points.Count > 0 ? "Gropa: cepi tjetër, ose shkruaj 180 Tab 200 → Enter" : FoundAll.Count > 0 ? $"Kliko brenda kafazit · Enter: {(FoundAll.Count == 1 ? "gropa" : $"të {FoundAll.Count} gropat")} · pa kafaz: dy cepa" : NothingFound(),
        _ => FoundAll.Count == 0 ? NothingFound() : "Kliko radierin ose Enter: pilotat nën të · R: rrotullo rrjetën",
    };

    // ================================================================= kontrolli gjatë vizatimit

    /// <summary>Te themelet nën kolona: muret që mbeten pa themel (kafazi, muri sizmik) thuhen, se pa të nuk kanë ku mbështeten.</summary>
    void WallsLeft(List<DrawCheck> c)
    {
        if (FoundMode is not (FoundMode.Pads or FoundMode.Caps) || FoundPicked.Count > 0) return; double z = FoundZ; int n = FoundDraw.WallFeet(S.Live, z).Count(w => FoundDraw.Under(S.Live, (w.P1.XY + w.P2.XY) / 2, z) is null); if (n == 0) return;
        c.Add(new(n == 1 ? "Një mur ende pa themel" : "Mure ende pa themel", n == 1 ? "" : $"{n}", "", false, true, FoundMode == FoundMode.Pads ? "Modeli \"Shirit\" i mban: muret që mbyllin një pus marrin një pllakë të përbashkët. Kur ajo prek themelet fqinje, duhet radier." : "Modeli \"Shirit nën mur\" i mban me pilota."));
    }

    void FoundNow(List<DrawCheck> c, List<DrawLink> k)
    {
        var l = FoundHot.Count > 0 ? FoundHot : Proposal().All.ToList(); var r = S.Rules; var ties = FoundTies.Count; double m3 = l.Sum(g => g.Volume) + FoundTies.Sum(t => (t.B - t.A).Len * PadNew.TieB * PadNew.TieH);
        if (FoundMode == FoundMode.Pit) ties = 0; if (l.Count == 0 && ties == 0) { WallsLeft(c); return; } _sum = FoundText(l, ties) + (m3 > 0 ? " · " + M3(m3) : ""); bool many = l.Count > 1; string Most(string s) => many ? s + ", më i madhi" : s;
        void Load(bool midas, double n, string unit = "kN") => c.Add(new(many ? "Forca gjithsej" : "Forca", $"{Kn1(n)} {unit}", midas ? "nga MIDAS" : "vlerësim", midas, true, midas ? "" : "Pa rezultate nga MIDAS: forca del nga ngarkesat e vizatuara dhe pesha. Pas analizës madhësia rishikohet."));
        if (l.Count > 0 && l[0].Pit is not null) { PitNow(l, c, k); return; }
        if (l.Count > 0 && l[0].Raft is { } rk)
        {
            Load(rk.Midas, rk.N); c.Add(new("Presioni mesatar", Kn1(rk.Sigma), $"≤ {Kn1(rk.Allow)} kPa", rk.Sigma <= rk.Allow + 0.5)); c.Add(new("Forca larg qendrës", Cm(rk.E), $"≤ {Cm(rk.Kern)} cm", rk.E <= rk.Kern));
            if (rk.Worst is { } w)
            {
                c.Add(new($"Shpimi te {Spot(w)}" + $" me {Cm(RaftH)} cm", Num.Ratio(rk.Punch), "≤ 1.00", rk.Punch <= 1, true, rk.Punch <= 1 ? "" : "Me stafa shpimi llogaritet te fleta K-TH; ose rrit trashësinë."));
                if (rk.Punch > 1) c.Add(new("… kalon me trashësi", Cm(rk.NeedH), "cm", true));
            }
            k.Add(new("Pllakë mbi susta: " + Kn1(r.SoilKs / 1000) + " MN/m³", true)); k.Add(new("Kolonat dhe muret: nyje të përbashkëta", true)); k.Add(new("Njihet si themel, jo si soletë kati", true)); return;
        }
        if (l.Count > 0 && l[0].Pad is not null)
        {
            var pads = l.Select(g => g.Pad!).ToList(); if (pads.All(f => f.Strip)) Load(pads.All(f => f.Midas), pads.Max(f => f.N), "kN/m"); else Load(pads.All(f => f.Midas), pads.Where(f => !f.Strip).Sum(f => f.N));
            c.Add(new(Most("Presioni"), Kn1(pads.Max(f => f.Sigma)), $"≤ {Kn1(pads[0].Allow)} kPa", pads.All(f => f.Sigma <= f.Allow + 0.5)));
            if (pads.Any(f => f.Punch > 0)) c.Add(new(Most("Shpimi"), Num.Ratio(pads.Max(f => f.Punch)), "≤ 1.00", pads.All(f => f.Punch <= 1))); if (pads.Any(f => f.Shear > 0)) c.Add(new(Most("Prerja"), Num.Ratio(pads.Max(f => f.Shear)), "≤ 1.00", pads.All(f => f.Shear <= 1)));
            foreach (var g in pads.Where(f => !f.Ok && f.Why.Length > 0).GroupBy(f => f.Why)) c.Add(new(many ? $"{g.Count()} {(g.Count() == 1 ? "themel nuk kalon" : "themele nuk kalojnë")}" : "Nuk kalon", "", "", false, false, char.ToUpper(g.Key[0]) + g.Key[1..]));
            if (pads.All(f => f.Ok)) c.Add(new("Themelet nuk mbivendosen", "po", "", true));
            if (FoundMode == FoundMode.Pads) c.Add(new("Trarë lidhës (sizmikë)", ties > 0 ? $"{Cm(PadNew.TieB)}×{Cm(PadNew.TieH)}" : WithTies ? "kur vihet fqinji" : "pa ta", "", WithTies, true, WithTies ? "" : "EC8 5.8.2: themelet e veçuara lidhen me trarë në dy drejtime."));
            WallsLeft(c); k.Add(new("Susta nga toka nën gjithë themelin", true)); k.Add(new(pads.All(f => f.On.All(e => e.Cat == Cat.Wall)) ? "Muri: nyje të përbashkëta me themelin" : "Kolona te qendra e themelit", true)); if (ties > 0) k.Add(new("Trarët lidhës: nga kolona në kolonë", true)); return;
        }
        if (l.Count > 0 && l[0].Cap is not null)
        {
            var caps = l.Select(g => g.Cap!).ToList(); var w = caps.OrderByDescending(x => (x.N + x.G) / Math.Max(1, x.Capacity)).First(); double sp = caps.Where(x => x.Piles.Count > 1).Select(x => x.Spacing).DefaultIfEmpty(0).Min();
            Load(caps.All(x => x.Midas), caps.Sum(x => x.N)); c.Add(new(many ? "Me peshën, koka më e ngarkuar" : FoundMode == FoundMode.PileGrid ? "Forca me radierin" : "Forca me peshën e kokës", Kn1(w.N + w.G), $"≤ {Kn1(w.Capacity)} kN", w.N + w.G <= w.Capacity + 0.5)); if (caps.Max(x => x.Most) is > 0 and var top) c.Add(new("Pilota më e ngarkuar", Kn1(top), $"≤ {Kn1(PileNew.Capacity)} kN", top <= PileNew.Capacity + 0.5));
            if (sp > 0) c.Add(new("Largësia mes pilotave", Cm(sp), $"≥ {Cm(r.PileSpacing * w.D)} cm", sp >= r.PileSpacing * w.D - 1, sp >= 2.5 * w.D)); if (FoundMode != FoundMode.PileGrid) { c.Add(new("Skaji i kokës", Cm(r.CapEdgeMin), $"≥ {Cm(r.CapEdgeMin)} cm", true)); if (caps.Any(x => x.Piles.Count > 1 && x.Theta < 89)) c.Add(new("Këndi i shtyllave të betonit", $"{Num.F(caps.Where(x => x.Piles.Count > 1).Min(x => x.Theta), "0")}°", $"≥ {Num.F(r.CapThetaMin, "0")}°", caps.Where(x => x.Piles.Count > 1).Min(x => x.Theta) >= r.CapThetaMin - 0.5)); }
            foreach (var g in caps.Where(x => !x.Ok && x.Why.Length > 0).GroupBy(x => x.Why)) c.Add(new(many ? $"{g.Count()} {(g.Count() == 1 ? "kokë nuk kalon" : "koka nuk kalojnë")}" : "Nuk kalon", "", "", false, false, char.ToUpper(g.Key[0]) + g.Key[1..]));
            if (caps.Any(x => x.Core)) c.Add(new("Tërmeti te kafazi", "pas analizës", "", false, true, "Pilotat e kafazit dalin këtu nga ngarkesat; momentin e tërmetit u jep analiza me pilotat brenda. Dërgo përsëri te MIDAS dhe shiko Rezultatet."));
            if (caps.Max(x => x.TieM) is > 0 and var tm) c.Add(new(many ? "Momenti te trarët lidhës, deri" : "Momenti te trarët lidhës", Kn1(tm), "kNm", false, true, "Një pilotë ose një rresht nuk e mban momentin e kolonës: e marrin trarët. Pasi t'i vendosësh, dërgo përsëri te MIDAS që trarët të armohen për të."));
            WallsLeft(c); k.Add(new($"Çdo pilotë: sustë vertikale {Kn1(w.Capacity / Math.Max(1, w.Piles.Count) / r.PileSettle)} kN/mm", true)); k.Add(new(FoundMode == FoundMode.PileGrid ? "Radieri mbështetet te pilotat" : "Koka e ngurtë mbi pilotat", true)); return;
        }
        if (ties > 0) { double len = FoundTies.Max(t => (t.B - t.A).Len); c.Add(new("Trarët lidhës që mungojnë", $"{ties}", "", true)); c.Add(new("Lartësia / hapësira më e gjatë", $"1/{Num.F(len / PadNew.TieH, "0")}", "≥ 1/15", len / PadNew.TieH <= 15, true)); }
    }
}
