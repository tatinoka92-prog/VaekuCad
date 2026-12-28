using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Gropa e ashensorit te redaktori: mausi brenda kafazit tregon gropën me dritën e tij, klikimi e vendos; pa kafaz vizatohet me dy cepa.
/// Enter vendos gropat e të gjithë kafazeve pa shkallë. Radieri merr hapjen vetë, dhe gropa ndjek kafazin kur ai lëviz, kopjohet ose fshihet.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Thellësia dhe trashësitë e gropës së re; 0 = dalin vetë.</summary>
    public PitSpec PitNew { get; set; } = new();
    (string Key, List<LiftWell> L, HashSet<string> Core) _wells = ("", new(), new());

    /// <summary>Puset e mbyllura nga muret te kuota e themelit.</summary>
    List<LiftWell> Wells()
    {
        string key = $"{S.Version}|{FoundZ:0}"; if (_wells.Key == key) return _wells.L; var l = FoundDraw.Wells(S.Live, FoundZ);
        var core = l.Count == 0 ? new HashSet<string>() : Vk.Core.Analysis.Walls.Build(S.Live, S.Rules).Cores.SelectMany(a => a.Stacks).SelectMany(s => s.Storeys).SelectMany(s => s.Els).Select(e => e.Id).ToHashSet();
        _wells = (key, l, core); return l;
    }

    /// <summary>Pusi me këtë pikë brenda: më i madhi pa shkallë, që dy ashensorë ngjitur të marrin një gropë.</summary>
    LiftWell? WellAt(P2 q) => Wells().Where(w => Geo.Inside(w.Poly, q)).OrderByDescending(w => w.Area).FirstOrDefault();

    /// <summary>Kafazet pa shkallë dhe pa gropë, mbi radier.</summary>
    List<LiftWell> OpenWells(double z)
    {
        var res = new List<LiftWell>(); var pits = FoundDraw.Pits(S.Live).Select(g => Geo.Centroid(g.Outline.Select(q => q.XY).ToList())).ToList(); bool Meets(IReadOnlyList<P2> a, IReadOnlyList<P2> b) => Geo.BoundsOf(a).Overlaps(Geo.BoundsOf(b)) && Region2.Area(Region2.And(new[] { Region2.Of(a) }, new[] { Region2.Of(b) })) > 1e5;
        foreach (var w in Wells().Where(w => w.Walls.All(e => _wells.Core.Contains(e.Id)) && FoundDraw.RaftAt(S.Live, Geo.Centroid(w.Poly), z) is not null).OrderByDescending(w => w.Area)) if (!res.Any(x => Meets(x.Poly, w.Poly)) && !pits.Any(c => Geo.Inside(w.Poly, c))) res.Add(w);
        return res;
    }

    FoundGhost PitGhost(IReadOnlyList<P2> poly, string from, IReadOnlyList<Element>? walls = null)
    {
        var k = FoundDraw.Pit(S.Live, S.Rules, FootN, poly, PitNew, FoundZ, from, walls, null, RaftBars()); return new FoundGhost { Poly = k.Poly, Rim = k.Outer, H = k.H, Pit = k, Ok = k.Ok, Why = k.Bad, Text = $"{k.Size} · {Num.Level(k.Zf)}" };
    }

    /// <summary>Gropa nën maus: brenda kafazit, ose mes dy cepave.</summary>
    FoundGhost? PitAt()
    {
        if (Points.Count > 0) { var l = RectPts(Points[0], Cursor); return Math.Min((l[1] - l[0]).Len, (l[2] - l[1]).Len) < 300 ? null : PitGhost(l, "dy cepa"); }
        if (WellAt(_raw) is not { } w) return null; if (Proposal().All.FirstOrDefault(g => ReferenceEquals(g.Pit?.Walls, w.Walls) || g.Pit is { } k && (Geo.Centroid(k.Poly) - Geo.Centroid(w.Poly)).Len < 1 && Math.Abs(Math.Abs(Geo.Area(k.Poly)) - w.Area) < 1e3) is { } had) return had;
        string key = $"pit|{string.Join(";", w.Poly.Select(q => $"{q.X:0},{q.Y:0}"))}"; var c = Proposal(); if (!c.One.TryGetValue(key, out var g1)) c.One[key] = g1 = FoundDraw.Pits(S.Live).Any(g => Geo.Inside(w.Poly, Geo.Centroid(g.Outline.Select(q => q.XY).ToList()))) ? null : PitGhost(w.Poly, "kafazi", w.Walls); return g1;
    }

    void PitClick()
    {
        if (Points.Count == 0 && WellAt(_raw) is not null) { if (PitAt() is { } g) PutPits(new[] { g }); else Message = "Gropa e këtij kafazi është vizatuar: zgjidhe për ta ndryshuar"; return; }
        if (Points.Count == 0) { Points.Add(Cursor); return; }
        if (PitAt() is { } r) PutPits(new[] { r }); else Message = "Gropa: cepi tjetër më larg";
    }

    /// <summary>Enter dhe butoni: gropa mes dy cepave, ose të gjitha që mungojnë.</summary>
    void PitEnd()
    {
        if (Points.Count > 0) { PitClick(); return; } var l = Proposal().All; if (l.Count == 0) { Message = NothingFound(); return; } PutPits(l);
    }

    bool PutPits(IReadOnlyList<FoundGhost> l)
    {
        var good = l.Where(g => g.Pit!.Bad.Length == 0).ToList(); if (good.Count == 0) { Message = "Gropa: " + l[0].Why; return false; }
        var ids = S.NewIds(good.Count); var els = good.Select((g, i) => FoundDraw.PitElement(ids[i], g.Pit!.Poly, PitNew, g.Pit.Z0, g.Pit.H, g.Pit.Wall)).ToList(); string t = PitText(good);
        if (!Do(new[] { new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = ids, Level = FoundLevel.Name, Text = "+ " + t } })) return false; Points.Clear(); GhostPoly.Clear();
        if (l.Count > good.Count) Message += $" · {l.Count - good.Count} jo: {l.First(g => g.Pit!.Bad.Length > 0).Why}"; return true;
    }

    string PitText(IReadOnlyList<FoundGhost> l) => l.Count == 1 && l[0].Pit is { } k ? $"gropë ashensori {k.Size} · fundi {Num.Level(k.Zf)}" + (k.Walls.Count > 0 ? $" · {GridRef.Label(S.Live, Geo.Centroid(k.Poly), 1e9)}" : "") : $"{l.Count} gropa ashensori · thellësia {Cm(PitNew.Depth)} cm";

    /// <summary>Gropë e re me numra (Claude, provat): një pikë brenda kafazit, ose dy cepat.</summary>
    public bool AddPit(IReadOnlyList<P2> at, PitSpec spec, double angle = 0)
    {
        OpenFound(); var was = (Tool, FoundMode, PitNew, RectAngle); Cancel(); Tool = PlanTool.Found; FoundMode = FoundMode.Pit;
        try
        {
            (PitNew, RectAngle) = (spec, angle); if (at.Count == 0) { Message = "Gropa: mungon pika"; return false; }
            if (at.Count > 1) { var l = RectPts(at[0], at[1]); return PutPits(new[] { PitGhost(l, "dy cepa") }); }
            if (WellAt(at[0]) is not { } w) { Message = "Gropa: këtu nuk ka kafaz të mbyllur pa shkallë; jep dy cepat"; return false; }
            if (FoundDraw.Pits(S.Live).Any(g => Geo.Inside(w.Poly, Geo.Centroid(g.Outline.Select(q => q.XY).ToList())))) { Message = "Gropa e këtij kafazi është vizatuar"; return false; }
            return PutPits(new[] { PitGhost(w.Poly, "kafazi", w.Walls) });
        }
        finally { string say = Message; (Tool, FoundMode, PitNew, RectAngle) = was; Message = say; }
    }

    /// <summary>Dritarja: puna e gjatë ecën jashtë fijes së ekranit, pastaj e dyta thirret në fijen e tij. Pa të gjithçka llogaritet në çast.</summary>
    public Action<Action, Action>? Aside { get; set; }
    (int V, Urim? R, IReadOnlyList<SlabFloorDesign>? D) _raftBars = (-1, null, null); (int V, Urim? R) _raftBusy = (-1, null);

    /// <summary>Radieri i armuar si te fletët K-TH: Ø dhe presioni i tij hyjnë te gropa. null = po llogaritet.</summary>
    IReadOnlyList<SlabFloorDesign>? RaftBars()
    {
        int v = S.Version; var r = S.Rules; if (_raftBars.V == v && ReferenceEquals(_raftBars.R, r)) return _raftBars.D;
        if (!FoundDraw.Plates(S.Live).Any(f => Vk.Core.Drawing.PlanSheet.KindOf(f) == Vk.Core.Drawing.SlabKind.Raft)) { _raftBars = (v, r, Array.Empty<SlabFloorDesign>()); return _raftBars.D; }
        if (_raftBusy.V == v && ReferenceEquals(_raftBusy.R, r)) return null; var p = PlanEdit.GeoClone(S.Live); IReadOnlyList<SlabFloorDesign> d = Array.Empty<SlabFloorDesign>(); void Work() => d = SlabDesign.Run(p, r, null, f => f.Lowest);
        if (Aside is null) { Work(); _raftBars = (v, r, d); return d; }
        _raftBusy = (v, r); Aside(Work, () => { if (_raftBusy.V != v || !ReferenceEquals(_raftBusy.R, r)) return; _raftBusy = (-1, null); if (S.Version != v) return; _raftBars = (v, r, d); if (FoundMode == FoundMode.Pit) _fc = new(); _pit = ("", null); });
        return null;
    }

    // ================================================================= gropa e zgjedhur

    (string Key, PitPlan? P) _pit = ("", null);
    /// <summary>Gropa e vetme e zgjedhur, me kontrollet e saj.</summary>
    public PitPlan? PitSel
    {
        get
        {
            if (One is not { } e || Vk.Core.Drawing.PlanSheet.KindOf(e.E) != Vk.Core.Drawing.SlabKind.Pit) return null; string key = $"{S.Version}|{e.Id}"; if (_pit.Key == key && ReferenceEquals(_pitRules, S.Rules)) return _pit.P;
            var el = S.Live.Elements.First(x => x.Id == e.Id); var poly = el.Outline.Select(q => q.XY).ToList(); var s = FoundDraw.SpecOf(S.Live, el); var w = Wells().FirstOrDefault(x => Same(x.Poly, poly)); _pitRules = S.Rules;
            _pit = (key, FoundDraw.Pit(S.Live, S.Rules, FootN, poly, s, PitZ(el), w is null ? "dy cepa" : "kafazi", w?.Walls, el, RaftBars())); return _pit.P;
            static bool Same(IReadOnlyList<P2> a, IReadOnlyList<P2> b) => a.All(q => b.Any(x => (x - q).Len < 15)) && b.All(q => a.Any(x => (x - q).Len < 15));
        }
    }
    Urim? _pitRules;
    double PitZ(Element pit) => pit.Outline.Max(q => q.Z) + FoundDraw.SpecOf(S.Live, pit).Depth;

    /// <summary>Kafazi rreth gropës së zgjedhur, kur drita e tij nuk është më ajo e gropës.</summary>
    public LiftWell? PitRefit { get { if (PitSel is not { } k || k.From == "kafazi") return null; var c = Geo.Centroid(k.Poly); return Wells().Where(w => Geo.Inside(w.Poly, c)).OrderByDescending(w => w.Area).FirstOrDefault(); } }

    /// <summary>Ndryshon gropën e zgjedhur: thellësinë, trashësitë, dritën (rreth të njëjtit mes), ose e përshtat te kafazi i saj.</summary>
    public bool EditPit(Func<PitSpec, PitSpec> f, (double Bx, double By)? size = null, bool refit = false)
    {
        if (PitSel is not { } k || One is not { } one) { Message = "Zgjidh një gropë ashensori"; return false; } var el = S.Live.Elements.First(x => x.Id == one.Id); var s = f(k.Spec); var poly = k.Poly.ToList();
        if (refit) { if (PitRefit is not { } w) { Message = "Rreth gropës nuk ka kafaz të mbyllur"; return false; } poly = w.Poly.ToList(); }
        else if (size is { } z) { double a = PitDesign.Turn(poly); var c = Geo.BoundsOf(poly.Select(q => q.Rot(-a)).ToList()).Center; poly = new[] { new P2(-1, -1), new(1, -1), new(1, 1), new(-1, 1) }.Select(q => (c + new P2(q.X * z.Bx / 2, q.Y * z.By / 2)).Rot(a)).ToList(); }
        var n = FoundDraw.Pit(S.Live, S.Rules, FootN, poly, s, k.Z0, k.From, null, el); if (n.Bad.Length > 0) { Message = "Gropa: " + n.Bad; return false; }
        var e = FoundDraw.PitElement(el.Id, poly, s, k.Z0, n.H, n.Wall); e.Mark = el.Mark; e.BaseLevel = el.BaseLevel; e.TopLevel = el.TopLevel; e.Material = el.Material;
        if (!Do(new[] { new PlanOp { Kind = PlanKinds.AddEls, Ids = new() { el.Id }, Els = new() { e }, New = new() { el.Id }, Level = Level.Name, Text = $"gropa {n.Size} · fundi {Num.Level(n.Zf)} · {Cm(n.H)} / {Cm(n.Wall)} cm" } })) return false;
        Select(new[] { el.Id }); return true;
    }

    /// <summary>Elementet e zgjedhura me gropat që i ndjekin: kur zgjidhen të gjitha muret e kafazit, gropa ecën me to.</summary>
    List<string> WithPits(List<string> ids) { var more = FoundDraw.PitsWith(S.Live, ids, FoundZ); return more.Count == 0 ? ids : ids.Concat(more).ToList(); }

    // ================================================================= kontrolli

    void PitNow(IReadOnlyList<FoundGhost> l, List<DrawCheck> c, List<DrawLink> k)
    {
        var all = l.Select(g => g.Pit!).ToList(); if (all.Count == 1) { PitRows(all[0], c, k); return; }
        foreach (var g in all.GroupBy(x => x.Bad.Length > 0 ? x.Bad : x.Ok ? "" : "armimi nuk mjafton")) c.Add(new(g.Key.Length == 0 ? "Kalojnë" : char.ToUpper(g.Key[0]) + g.Key[1..], $"{g.Count()}", "", g.Key.Length == 0));
        k.Add(new("Radieri merr hapjen e çdo grope vetë", true));
    }

    /// <summary>Kontrollet dhe lidhjet e gropës së zgjedhur.</summary>
    public (List<DrawCheck> Checks, List<DrawLink> Links) PitState() { var c = new List<DrawCheck>(); var k = new List<DrawLink>(); if (PitSel is { } p) PitRows(p, c, k); return (c, k); }

    void PitRows(PitPlan p, List<DrawCheck> c, List<DrawLink> k)
    {
        if (p.Bad.Length > 0) c.Add(new(char.ToUpper(p.Bad[0]) + p.Bad[1..], "", "", false));
        c.Add(new("Fundi i gropës", Num.Level(p.Zf), $"radieri {Num.Level(p.Z0)}", true));
        if (p.Design is null && p.Raft is not null && RaftBars() is null) c.Add(new("Armimi i gropës", "po llogaritet…", "", true));
        if (p.Design is { } d)
        {
            string As(double v) => Num.F(v / 100, "0.0"); bool f = d.AsFloorProv >= d.AsFloorReq - 1e-6, w = d.AsWallProv >= d.AsWallReq - 1e-6;
            c.Add(new($"Fundi {Cm(p.H)} cm: Ø{d.DU:0}/{Num.Cm5(d.SU)}", As(d.AsFloorProv), $"≥ {As(d.AsFloorReq)} cm²/m", f, false, f ? "" : "rrit trashësinë e fundit"));
            c.Add(new($"Anësoret {Cm(p.Wall)} cm: Ø{d.DL:0}/{Num.Cm5(d.SL)}", As(d.AsWallProv), $"≥ {As(d.AsWallReq)} cm²/m", w, false, w ? "" : "rrit trashësinë e anësoreve"));
            foreach (var x in d.Warnings.Where(x => x.Contains("ndarës") || x.Contains("drejtkëndësh"))) c.Add(new(x[(x.IndexOf(": ", StringComparison.Ordinal) + 2)..], "", "", false, true));
        }
        double tw = p.Walls.Count > 0 ? p.Walls.Max(e => e.B) : 0; if (tw > 0) c.Add(new("Anësoret mbajnë muret e kafazit", $"{Cm(p.Wall)} cm", $"≥ {Cm(tw)} cm", p.Wall >= tw - 0.5, false, p.Wall >= tw - 0.5 ? "" : "anësorja jo më e hollë se muri mbi të"));
        if (p.Walls.Count == 0) c.Add(new("Gropa nuk është nën një kafaz", "", "", false, true, "muret e kafazit nisin nga faqja e radierit, rreth dritës së saj"));
        if (p.Piles > 0) c.Add(p.New ? new("Pilota nën gropë", $"{p.Piles}", $"koka ulet vetë te {Num.Level(p.PileHead)}", true) : new("Pilota nën gropë", $"{p.Piles}", $"koka duhet te {Num.Level(p.PileHead)}", false, true, "koka e tyre del mbi fundin e gropës: ulet vetë kur ndryshon gropën, ose ule te Pilota"));
        k.Add(new("Radieri merr hapjen e gropës vetë", true)); k.Add(new(p.Raft is { } rf && PlanEdit.PilesOf(S.Live, rf).Count > 0 ? "Fundi pjesë e radierit, mbi pilota" : "Fundi mbi susta, i lidhur me radierin", true)); if (p.Walls.Count > 0) k.Add(new("Gropa ndjek kafazin kur ai lëviz", true));
    }
}
