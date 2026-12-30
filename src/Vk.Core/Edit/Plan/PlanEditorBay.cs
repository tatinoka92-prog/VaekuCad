using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Soleta me një klikim: fusha ku ndodhet kursori, ose gjithë kati, me hapjet e puseve dhe të shkallëve (<see cref="PlanBays"/>).</summary>
public sealed partial class PlanEditor
{
    /// <summary>Vizatohet me një klikim (jo te radieri, që e ka "Nga muret").</summary>
    public bool BayNow => Tool == PlanTool.Slab && SlabForm is SlabForm.Bay or SlabForm.Floor && NewSlab != SlabKind.Raft;

    List<PlanBay>? _bays; PlanLevel? _baysOf;
    /// <summary>Fushat e mbyllura të katit që punohet; llogariten një herë për çdo gjendje të planit.</summary>
    public List<PlanBay> Bays { get { if (_bays is null || !ReferenceEquals(_baysOf, Lv)) { _bays = PlanBays.Of(S.Live, Lv, Level.Elev); _baysOf = Lv; } return _bays; } }

    /// <summary>Konturat që do të vendosen me klikimin: një te "Fusha", një ose disa te "Gjithë kati".</summary>
    public List<(List<P2> Poly, List<List<P2>> Holes)> BayAt { get; } = new();
    PlanBay? _bay;

    void BayHover()
    {
        BayAt.Clear(); _bay = null; if (!BayNow) return; Hit = null; TrackLine = null; Cursor = _raw;
        if (SlabForm == SlabForm.Floor) { BayAt.AddRange(PlanBays.Whole(Bays)); return; }
        _bay = PlanBays.At(Bays, _raw); if (_bay is { Slab.Length: 0 } b) BayAt.Add((b.Poly, b.Holes));
    }

    string BayWhy() => Bays.Count == 0 ? "Soleta: në këtë kat nuk ka ende fusha të mbyllura nga trarët, muret ose kolonat"
        : SlabForm == SlabForm.Floor ? "Soleta: të gjitha fushat e këtij kati e kanë soletën" : _bay is { } b ? $"Soleta: kjo fushë e ka soletën{(Lv.Get(b.Slab) is { } s ? " " + NameOf(new[] { s }) : "")}"
        : "Soleta: kliko brenda një fushe të mbyllur nga trarët, muret ose kolonat";

    /// <summary>Soletat e klikimit me hapjet e tyre, një veprim i vetëm.</summary>
    List<PlanOp> BayOps()
    {
        var ops = new List<PlanOp>(); if (BayAt.Count == 0) return ops; double sum = 0, cut = 0; int holes = 0, floors = 0; var all = new List<string>(); var ids = new Queue<string>(S.NewIds(BayAt.Count * Math.Max(1, Levels().Count())));
        foreach (var (poly, hs) in BayAt)
        {
            var z = SlabZ(poly); if (z.Count == 0) continue; floors = Math.Max(floors, z.Count); var mine = z.Select(_ => ids.Dequeue()).ToList(); all.AddRange(mine); sum += Math.Abs(Geo.Area(poly));
            ops.Add(new PlanOp { Kind = PlanKinds.AddSlab, New = mine, Z = z, Poly = poly.Select(R).ToList(), B = SlabH, Type = SlabTypes.TypeOf(NewSlab, SlabH), Joist = NewJoist?.Copy(), Level = Level.Name, Text = NewSlabText(poly) + InFloors(z.Count) });
            foreach (var h in hs) { holes++; cut += Math.Abs(Geo.Area(h)); var bb = Geo.BoundsOf(h); ops.Add(new PlanOp { Kind = PlanKinds.Hole, Ids = mine.ToList(), Poly = h.Select(R).ToList(), Level = Level.Name, Text = $"+ hapje {Cm(bb.W)}×{Cm(bb.H)}" }); }
        }
        if (ops.Count > 0) ops[0].Text = $"+ {(SlabForm == SlabForm.Floor ? "soleta e gjithë katit" : "soletë me një klikim")} h={Cm(SlabH)}{(SlabDrop == 0 ? "" : $" në {(SlabDrop < 0 ? "−" : "+")}{Cm(Math.Abs(SlabDrop))} cm")} · {Num.F((sum - cut) / 1e6, "0.0")} m²{(holes == 0 ? "" : holes == 1 ? ", 1 hapje" : $", {holes} hapje")}" + InFloors(floors);
        return ops;
    }

    /// <summary>
    /// Soleta me një klikim te pika q (ose e gjithë kati), me përmasat e panelit; e njëjta rrugë si mausi. Mesazhi thotë pse nuk u vendos.
    /// </summary>
    public bool FillBay(P2 q, bool floor = false)
    {
        Cancel(); var form = _form; var tool = Tool; if (NewSlab == SlabKind.Raft) NewSlab = SlabKind.Solid; Tool = PlanTool.Slab; _form = floor ? SlabForm.Floor : SlabForm.Bay;
        try { _raw = q; BayHover(); if (BayAt.Count == 0) { Message = BayWhy(); return false; } return Do(BayOps()); }
        finally { _form = form; Tool = tool == PlanTool.Slab ? PlanTool.Select : tool; BayAt.Clear(); _bay = null; GhostPoly.Clear(); }
    }
}
