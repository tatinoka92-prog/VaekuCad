using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Zbatimi i ndryshimeve të planit mbi modelin. Rregullat e Urimit: kolona lëviz me trarët që mbarojnë te ajo (përgjatë zgjaten ose
/// shkurtohen, pingul mbeten në aks ose e ndjekin); trau dhe muri marrin me vete skajin e soletave dhe trarët që mbështeten mbi ta.
/// Të njëjtat funksione përdor edhe pamja live gjatë tërheqjes me maus (mbi <see cref="GeoClone"/>).
/// </summary>
public static partial class PlanEdit
{
    const double ZTol = 60;

    /// <summary>Kopje e lehtë vetëm e gjeometrisë, për pamjen live (pa hekurin; kërkesat janë të përbashkëta, nuk ndryshohen).</summary>
    public static VkProject GeoClone(VkProject p)
    {
        var c = new VkProject { Source = p.Source, Info = p.Info, Levels = p.Levels, Grids = p.Grids, Manual = p.Manual, Towers = p.Towers, Loads = p.Loads, Midas = p.Midas, WallGroups = p.WallGroups, PanelsFilled = p.PanelsFilled, Skipped = p.Skipped, Results = p.Results };
        c.Elements.Capacity = p.Elements.Count + 8;
        foreach (var e in p.Elements) c.Elements.Add(GeoClone(e));
        return c;
    }

    internal static Element GeoClone(Element e) => new()
    {
        Id = e.Id, Cat = e.Cat, Mark = e.Mark, Type = e.Type, B = e.B, H = e.H, P1 = e.P1, P2 = e.P2, Angle = e.Angle,
        Outline = e.Outline.ToList(), Holes = e.Holes.Select(h => h.ToList()).ToList(), Steps = e.Steps, Path = e.Path?.ToList(),
        Profile = e.Profile, Capital = e.Capital, Corbels = e.Corbels, Openings = e.Openings, BaseLevel = e.BaseLevel, TopLevel = e.TopLevel,
        Material = e.Material, SrcB = e.SrcB, SrcH = e.SrcH, Req = e.Req, MidasIds = e.MidasIds, Role = e.Role, Joist = e.Joist?.Copy(),
    };

    /// <summary>"1 ndryshim i planit nuk u zbatua: 'K1 u zhvendos' (elementi C1 nuk ekziston)"; shumë: tre të parat dhe numri i të tjerave.</summary>
    public static string SkippedText(IReadOnlyList<string> skipped, int first = 3) =>
        $"{(skipped.Count == 1 ? "1 ndryshim i planit nuk u zbatua" : $"{skipped.Count} ndryshime të planit nuk u zbatuan")}: {string.Join("; ", skipped.Take(first))}{(skipped.Count > first ? $"; dhe {skipped.Count - first} të tjera" : "")}";

    /// <summary>Zbaton gjithë listën; ndryshimet që nuk zbatohen dot (elementi nuk ekziston më) shënohen në log dhe kalohen.</summary>
    public static int ApplyAll(VkProject p, PlanFile file, List<string>? log = null)
    {
        int n = 0; var skip = new List<string>(); void Skip(PlanOp op, string why) { skip.Add($"'{op.Text}' ({why.Trim().TrimEnd('.')})"); log?.Add($"Plani: ndryshimi '{op.Text}' u kalua: {why}"); }
        // kullat tip dalin në fund: janë gjithmonë kopje e kullës së tyre pas të gjitha ndryshimeve
        foreach (var op in file.Ops.OrderBy(o => o.Tower is { Link: true } ? 1 : 0))
        {
            PlanResult res;
            try { res = Apply(p, op); }
            catch (Exception ex) { Skip(op, ex.Message); continue; }
            if (res.Ok) n++; else Skip(op, res.Error);
        }
        p.Skipped = skip;
        if (file.Ops.Count > 0) log?.Add($"Plani i strukturave: {n} nga {file.Ops.Count} ndryshime nga {PlanFile.FileName}.");
        return n;
    }

    /// <summary>Zbaton një ndryshim. <paramref name="name"/> jep emrin e elementit për përdoruesin (T11-3, K3 C/4).</summary>
    public static PlanResult Apply(VkProject p, PlanOp op, Func<Element, string>? name = null)
    {
        var x = new Ctx(p, op, name ?? DefaultName);
        // katet, kopjet dhe kullat lexojnë rolin e elementit (themel, pilotë, lidhës): gjendet nga gjeometria këtu, që lista e ruajtur të japë të njëjtin model kur rihapet
        if (op.Kind is PlanKinds.Levels or PlanKinds.CopyTo or PlanKinds.Towers or PlanKinds.TowerCopy or PlanKinds.TowerEdit or PlanKinds.TowerDelete) Rules.PileDesign.Normalize(p);
        if (op.Kind is PlanKinds.Towers or PlanKinds.TowerCopy or PlanKinds.TowerEdit or PlanKinds.TowerDelete) { PlanTowers.Apply(p, op, x.Res); return x.Res; }
        if (op.Kind == PlanKinds.Levels) { PlanLevels.Apply(p, op.Levels ?? new(), x.Res); return x.Res; }
        if (op.Kind == PlanKinds.Loads) { PlanLoads.Apply(p, op, x.Res); return x.Res; }
        if (op.Kind == PlanKinds.Midas) { PlanFixes.Apply(p, op, x.Res); return x.Res; }
        if (op.Kind == PlanKinds.WallGroup) { Analysis.WallGroups.Apply(p, op, x.Res); return x.Res; }
        if (op.Kind == PlanKinds.Materials && op.Ids.Count > 0)
        {
            // klasa e betonit vetëm për elementet e zgjedhura
            if (op.Concrete is not { Length: > 0 } cls || ConcreteClass.In(cls) is null) { x.Res.Error = "klasa e betonit nuk lexohet"; return x.Res; } var ids = op.Ids.ToHashSet(); var on = p.Elements.Where(e => ids.Contains(e.Id)).ToList();
            if (on.Count == 0) { x.Res.Error = "elementi nuk gjendet në model"; return x.Res; }
            foreach (var g in on.GroupBy(e => ConcreteClass.Of(p.Info, e)).Where(g => g.Key != cls)) x.Say(g.First(), g.Count() == 1 ? "betoni" : $"betoni i {g.Count()} elementeve", $"{g.Key} → {cls}", Impact.Info);
            foreach (var e in on) ConcreteClass.Set(e, cls); return x.Res;
        }
        if (op.Kind == PlanKinds.Materials)
        {
            // kopje: Info është i përbashkët me burimin
            var now = p.Info.Copy(); now.ModelConcrete = now.ModelSteel = null; if (op.Concrete is { Length: > 0 } cc) now.Concrete = cc; if (op.Steel is { Length: > 0 } ss) now.Steel = ss;
            if (now.Concrete != p.Info.Concrete) x.Res.Effects.Add(new PlanEffect("", "Betoni", $"{p.Info.Concrete} → {now.Concrete}", ""));
            // elementet me klasën e mëparshme të projektit e ndjekin; ato me klasë të vetën mbeten
            if (now.Concrete != p.Info.Concrete) { string was = p.Info.Concrete; int own = 0; foreach (var e in p.Elements) if (ConcreteClass.In(e.Material) is { } mc) { if (mc == was) ConcreteClass.Set(e, now.Concrete); else if (mc != now.Concrete) own++; } if (own > 0) x.Res.Effects.Add(new PlanEffect("", "Betoni i vet", $"{own} elemente mbajnë klasën e tyre", "")); }
            if (now.Steel != p.Info.Steel) x.Res.Effects.Add(new PlanEffect("", "Hekuri", $"{p.Info.Steel} → {now.Steel}", "")); p.Info = now; return x.Res;
        }
        if (op.Kind == PlanKinds.Grids)
        {
            var w0 = p.Of(Cat.Wall).Where(w => w.Openings.Count > 0).ToDictionary(w => w, w => (w.P1.XY, w.P2.XY));
            PlanGrids.Apply(p, op, x.Res, x.Name); if (x.Res.Ok) PlanOpenings.Keep(p, w0, x.Res, x.Name); return x.Res;
        }
        bool add = op.Kind is PlanKinds.AddColumn or PlanKinds.AddBeam or PlanKinds.AddWall or PlanKinds.AddSlab or PlanKinds.AddStair or PlanKinds.AddEls;
        if (!add)
        {
            x.Set = op.Ids.Select(id => p.Elements.FirstOrDefault(e => e.Id == id)).OfType<Element>().ToList();
            if (x.Set.Count == 0) { x.Res.Error = "elementi nuk gjendet në model"; return x.Res; }
            if (x.Set.Count < op.Ids.Count) x.Say(x.Set[0], "një pjesë e elementeve nuk gjendet më në model", $"{x.Set.Count} nga {op.Ids.Count}", Impact.Warn);
        }
        var walls = p.Of(Cat.Wall).Where(w => w.Openings.Count > 0).ToDictionary(w => w, w => (w.P1.XY, w.P2.XY));
        // shkalla e lëvizur, e kopjuar ose e fshirë merr me vete hapjen e saj në soletë
        List<StairPlan.Shaft>? shafts = null; Func<IEnumerable<string>, List<StairPlan.Shaft>> find = l => StairPlan.Shafts(p, l); bool carry = op.Kind is PlanKinds.Move or PlanKinds.Copy or PlanKinds.CopyTo or PlanKinds.Rotate or PlanKinds.Mirror or PlanKinds.Delete or PlanKinds.Vertex or PlanKinds.Edge or PlanKinds.Outline;
        if (op.Stair is { Hole: true } || op.Stair is null && carry && x.Set.Any(e => e.Cat == Cat.Stair)) shafts = find(op.Ids);
        // rampa po ashtu: hapja del nga lartësia e lirë mbi të; pishina: hapja është faqja e ujit
        else if (op.Cut || carry && x.Set.Any(e => Rules.RampDesign.IsRamp(e) || Rules.PoolDesign.IsPoolSlab(e)))
        {
            bool pools = op.Cut || x.Set.Where(Rules.PoolDesign.IsPoolSlab).ToList() is { Count: > 0 } ps && PoolPlan.Shafts(p, ps.Select(e => e.Id), true).Count == ps.Count;
            find = l => { var i = l.ToList(); var r = RampPlan.Shafts(p, i, Rules.Urim.Default.RampHeadroom + 100); if (pools) r.AddRange(PoolPlan.Shafts(p, i)); return r; }; shafts = find(op.Ids);
        }
        if (shafts is not null) x.Own = StairPlan.HolesOf(p, shafts); var pits = PitsBefore(p, op);
        switch (op.Kind)
        {
            case PlanKinds.Opening or PlanKinds.OpeningEdit or PlanKinds.OpeningDelete: PlanOpenings.Apply(p, op, x.Res, x.Set, x.Name); return x.Res;
            case PlanKinds.Move: Move(x, e => op.V, e => op.V); break;
            case PlanKinds.Stretch: Move(x, e => op.End == 1 ? op.V : default, e => op.End == 2 ? op.V : default); break;
            case PlanKinds.Rotate: Rotate(x); break;
            case PlanKinds.Mirror: Mirror(x); break;
            case PlanKinds.Copy: Copy(x); break;
            case PlanKinds.CopyTo: PlanLevels.CopyTo(p, op, x.Res, x.Name); break;
            case PlanKinds.Height: PlanLevels.Height(p, op, x.Res, x.Set, x.Name); break;
            case PlanKinds.Delete: Delete(x); break;
            case PlanKinds.Split: Split(x); break;
            case PlanKinds.Section: SectionOf(x); break;
            case PlanKinds.Slab: SlabOf(x); break;
            case PlanKinds.Joists: JoistsOf(x); break;
            case PlanKinds.Hole: Hole(x); break;
            case PlanKinds.HoleMove: HoleMove(x); break;
            case PlanKinds.HoleDelete: HoleDelete(x); break;
            case PlanKinds.Vertex: Vertex(x); break;
            case PlanKinds.Edge: Edge(x); break;
            case PlanKinds.Outline: Outline(x); break;
            case PlanKinds.AddStair or PlanKinds.Stair: StairPlan.Apply(p, op, x.Res, x.Name); break;
            case PlanKinds.AddColumn or PlanKinds.AddBeam or PlanKinds.AddWall or PlanKinds.AddSlab: Add(x); break;
            case PlanKinds.AddEls: AddWhole(x); break;
            default: x.Res.Error = $"lloj i panjohur ndryshimi '{op.Kind}'"; break;
        }
        PlanOpenings.Keep(p, walls, x.Res, x.Name);
        if (shafts is not null && x.Res.Ok) StairPlan.Holes(p, shafts, find(op.Ids.Concat(op.New ?? new()).Concat(x.Res.Changed).Concat(shafts.SelectMany(s => s.Key.Split(',')))), x.Res, x.Name);
        if (pits is { } pb && x.Res.Ok) PitPiles(x, pb.Pits, pb.Heads);
        // soleta e lëvizur ose e kopjuar mbi një tjetër: thuhet menjëherë, jo vetëm te rezultatet
        if (x.Res.Ok && op.Kind is PlanKinds.Move or PlanKinds.Stretch or PlanKinds.Rotate or PlanKinds.Mirror or PlanKinds.Copy or PlanKinds.CopyTo or PlanKinds.AddSlab or PlanKinds.Outline or PlanKinds.Edge or PlanKinds.Vertex
            && p.Elements.Where(e => e.Cat == Cat.Slab && x.Res.Changed.Contains(e.Id)).Select(e => e.Id).ToHashSet() is { Count: > 0 } moved)
            foreach (var (a, b, both) in Analysis.SamePlace.Slabs(p, moved)) x.Say(moved.Contains(b.Id) ? b : a, $"mbulon {x.Name(moved.Contains(b.Id) ? a : b)}: betoni dhe hekuri aty do numëroheshin dy herë", $"{Num.F(both / 1e6, "0.0")} m²", Impact.Bad);
        // po ashtu kolona, trau ose muri që bie fiks mbi një tjetër
        if (x.Res.Ok && op.Kind is PlanKinds.Move or PlanKinds.Stretch or PlanKinds.Rotate or PlanKinds.Mirror or PlanKinds.Copy or PlanKinds.CopyTo)
        {
            var ch = x.Res.Changed.ToHashSet();
            foreach (var cat in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Beam or Cat.Wall && ch.Contains(e.Id)).Select(e => e.Cat).Distinct().ToList())
                if (Analysis.SamePlace.Find(p, cat).Where(g => g.Any(e => ch.Contains(e.Id))).ToList() is { Count: > 0 } same)
                {
                    var g = same[0]; var e = g.Last(q => ch.Contains(q.Id)); int more = same.Sum(q => q.Count - 1) - 1;
                    x.Say(e, $"bie fiks mbi {x.Name(g.First(q => q != e))}: betoni dhe hekuri do numëroheshin dy herë", more > 0 ? $"dhe {more} të tjera" : "", Impact.Bad);
                }
        }
        return x.Res;
    }

    public static string DefaultName(Element e) => (e.Mark.Length > 0 ? e.Mark : e.Cat switch
    {
        Cat.Column => "Kolona", Cat.Beam => "Trau", Cat.Wall => "Muri", Cat.Slab => "Soleta", Cat.Foundation => "Themeli", Cat.Stair => "Shkalla", _ => "Elementi",
    });

    sealed class Ctx
    {
        public readonly VkProject P; public readonly PlanOp Op; readonly Func<Element, string> name;
        public List<Element> Set = new();
        public readonly PlanResult Res = new();
        /// <summary>Hapjet e shkallës, rampës ose pishinës që lëviz: rihapen te vendi i ri, muret e saj nuk i tërheqin.</summary>
        public HashSet<List<P3>> Own = new(ReferenceEqualityComparer.Instance);
        public Ctx(VkProject p, PlanOp op, Func<Element, string> n) { P = p; Op = op; name = n; }
        public string Name(Element e) => name(e);
        public void Say(Element e, string what, string value, Impact i = Impact.Info, bool quiet = false)
        {
            // i njëjti element në disa kate: një rresht
            string nm = name(e);
            if (!Res.Effects.Any(f => f.Name == nm && f.What == what && f.Value == value)) Res.Effects.Add(new PlanEffect(e.Id, nm, what, value, i) { Quiet = quiet });
        }
    }

    static string M(double mm) => Num.F(mm / 1000, "0.00");
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    static P3 Add(P3 a, P2 v) => new(a.X + v.X, a.Y + v.Y, a.Z);
    static P3 At(P2 q, double z) => new(q.X, q.Y, z);
    static P2 Turn(P2 q, P2 c, double a) => c + (q - c).Rot(a);

    // ================================================================================================ lëvizja dhe shtrirja

    static void Shift(Element e, P2 v)
    {
        e.P1 = Add(e.P1, v); e.P2 = Add(e.P2, v);
        for (int i = 0; i < e.Outline.Count; i++) e.Outline[i] = Add(e.Outline[i], v);
        foreach (var h in e.Holes) for (int i = 0; i < h.Count; i++) h[i] = Add(h[i], v);
        if (e.Path is { } path) for (int i = 0; i < path.Count; i++) path[i] = Add(path[i], v);
        if (e.Joist?.Turns is { } turns) foreach (var t in turns) { t.At += v; t.Start += v; }
    }

    /// <summary>Aksi i një trau ose muri para dhe pas ndryshimit.</summary>
    sealed record LineMove(Element E, P2 A0, P2 B0, P2 A1, P2 B1)
    {
        public P2 U0 => (B0 - A0).Unit;
        public P2 U1 => (B1 - A1).Unit;
        public double L0 => (B0 - A0).Len;
        public double L1 => (B1 - A1).Len;
        /// <summary>Kuotat që prek: trau – kuota e tij; muri – baza dhe maja.</summary>
        public (double Lo, double Hi) Zs => E.Cat == Cat.Wall ? (Math.Min(E.P1.Z, E.P2.Z), PlanLevel.Top(E)) : (Math.Min(E.P1.Z, E.P2.Z), Math.Max(E.P1.Z, E.P2.Z));
        /// <summary>Ndryshon vija (jo vetëm gjatësia mbi të njëjtin aks).</summary>
        public bool Off => Math.Abs((A1 - A0).Dot(U0.Perp)) > 0.5 || Math.Abs((B1 - A0).Dot(U0.Perp)) > 0.5;
    }

    static void Move(Ctx x, Func<Element, P2> d1, Func<Element, P2> d2)
    {
        var p = x.P;
        var set = x.Set.ToHashSet();
        // gjendja para ndryshimit: prerjet e kolonave dhe akset e trarëve/mureve
        var cols = p.Of(Cat.Column).Where(c => c.Role.Length == 0).Select(c => (E: c, Poly: PlanEl.Outline(c), C1: c.P1.XY, C2: c.P2.XY)).ToList();
        var lines = x.Set.Where(e => e.Cat is Cat.Beam or Cat.Wall).Select(e => new LineMove(e, e.P1.XY, e.P2.XY, e.P1.XY + d1(e), e.P2.XY + d2(e))).ToList();
        foreach (var l in lines) if (l.L1 < 100) { x.Res.Error = "elementi do dilte më i shkurtër se 10 cm"; return; }
        var was = x.Set.Where(e => e.Cat is Cat.Column or Cat.Wall && e.Role.Length == 0).ToDictionary(e => e, e => (e.P1.XY, e.P2.XY));

        foreach (var e in x.Set)
        {
            if (e.Cat is Cat.Beam or Cat.Wall) { e.P1 = Add(e.P1, d1(e)); e.P2 = Add(e.P2, d2(e)); }
            else Shift(e, d1(e));
            x.Res.Changed.Add(e.Id);
        }
        foreach (var l in lines.Where(l => Math.Abs(l.L1 - l.L0) > 1)) x.Say(l.E, l.L1 > l.L0 ? "zgjatet" : "shkurtohet", $"{M(l.L0)} → {M(l.L1)} m");
        if (x.Op.Alone) { Supports(x, lines, cols, set); return; }

        // kolonat e lëvizura: trarët dhe muret që mbarojnë te ato
        var moved = cols.Where(c => set.Contains(c.E)).ToList();
        if (moved.Count > 0) AttachToColumns(x, moved, cols, set, d1);
        Follow(x, lines, cols, set);
        FoundFollow(x, was, set, (e, q) => e.Cat == Cat.Wall && (q - was[e].Item2).Len < (q - was[e].Item1).Len ? q + d2(e) : q + d1(e), false);
        Supports(x, lines, cols, set);
    }

    /// <summary>Pas lëvizjes, shtrirjes ose rrotullimit të trarëve/mureve: soletat dhe trarët e tjerë ndjekin.</summary>
    static void Follow(Ctx x, List<LineMove> lines, List<(Element E, List<P2> Poly, P2 C1, P2 C2)> cols, HashSet<Element> set)
    {
        foreach (var l in lines)
        {
            if (l.Off) SlabsFollow(x, l, set);
            LinesFollow(x, l, cols, set);
        }
    }

    static bool ZHit(Element col, double z) => z >= col.P1.Z - 300 && z <= col.P2.Z + 300;

    /// <summary>Trarët dhe muret me skaj te kolona e lëvizur, dhe ata që kalojnë përmes saj.</summary>
    static void AttachToColumns(Ctx x, List<(Element E, List<P2> Poly, P2 C1, P2 C2)> moved, List<(Element E, List<P2> Poly, P2 C1, P2 C2)> cols, HashSet<Element> set, Func<Element, P2> dv)
    {
        var p = x.P;
        // kati i vetëm: kolona sipër dhe poshtë nuk lëviz
        foreach (var c in moved)
            foreach (var o in cols.Where(o => !set.Contains(o.E) && (Math.Abs(o.E.P2.Z - c.E.P1.Z) <= 300 && (o.C2 - c.C1).Len < 100 || Math.Abs(o.E.P1.Z - c.E.P2.Z) <= 300 && (o.C1 - c.C2).Len < 100)))
            {
                var v = dv(c.E); double half = Math.Min(c.E.B, c.E.H) / 2;
                x.Say(o.E, "kati tjetër i kolonës nuk lëviz", $"zhvendosja {Cm(v.Len)} cm", v.Len > half ? Impact.Bad : Impact.Warn);
            }
        var followed = new List<LineMove>();   // trarët që e ndoqën kolonën anash: edhe ata marrin trarët e tyre me vete
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Beam or Cat.Wall && !set.Contains(e)).ToList())
        {
            var a0 = e.P1.XY; var b0 = e.P2.XY; double L0 = (b0 - a0).Len;
            if (L0 < 1) continue;
            var u = (b0 - a0) / L0; var n = u.Perp;
            (P2 V, bool Hit, bool Stay) EndOf(P3 q)
            {
                double zq = q.Z;
                var here = cols.Where(c => ZHit(c.E, zq) && Near(c.Poly, q.XY, 60)).ToList();
                var mv = here.Where(c => set.Contains(c.E)).ToList();
                if (mv.Count == 0) return (default, false, false);
                if (here.Any(c => !set.Contains(c.E))) return (dv(mv[0].E), true, true);   // një kat i kolonës mbetet: trau nuk e ndjek
                return (dv(mv[0].E), true, false);
            }
            var (va, ha, sa) = EndOf(e.P1); var (vb, hb, sb) = EndOf(e.P2);
            if (ha || hb)
            {
                P2 New(P2 v, bool stay) => stay ? default : u * v.Dot(u) + (x.Op.Follow ? n * v.Dot(n) : default);
                var na = a0 + (ha ? New(va, sa) : default); var nb = b0 + (hb ? New(vb, sb) : default);
                // të dy skajet lëvizin njësoj (dy kolona bashkë): trau i ndjek i tëri
                if (ha && hb && !sa && !sb && (va - vb).Len < 0.5) { na = a0 + va; nb = b0 + vb; }
                double L1 = (nb - na).Len;
                if (L1 < 100) { x.Say(e, "do mbetej më i shkurtër se 10 cm", $"{M(L0)} m", Impact.Bad); continue; }
                var lm = new LineMove(e, a0, b0, na, nb);
                e.P1 = At(na, e.P1.Z); e.P2 = At(nb, e.P2.Z);
                if ((na - a0).Len > 0.5 || (nb - b0).Len > 0.5)
                {
                    x.Res.Changed.Add(e.Id);
                    if (Math.Abs(L1 - L0) > 1) x.Say(e, L1 > L0 ? "zgjatet" : "shkurtohet", $"{M(L0)} → {M(L1)} m");
                    else x.Say(e, "ndjek kolonën", $"{Cm(Math.Max((na - a0).Len, (nb - b0).Len))} cm");
                    SlabsFollow(x, lm, set);
                    if (lm.Off) followed.Add(lm);
                }
                if (sa || sb) x.Say(e, "mbetet te kolona që nuk lëviz", "", Impact.Warn);
            }
            // jashtëqendërsia e kolonave të lëvizura ndaj aksit të trarit (EC8 5.4.1.2.1: e ≤ bc/4)
            foreach (var c in moved.Where(c => ZHit(c.E, e.P1.Z)))
            {
                var c0 = c.C1; double t = (c0 - a0).Dot(u);
                if (t < -60 - Half(c.E) || t > L0 + 60 + Half(c.E) || Math.Abs((c0 - a0).Dot(n)) > Half(c.E) + e.B / 2) continue;
                double e0 = Math.Abs((c0 - a0).Dot(n)), e1 = Math.Abs((c.E.P1.XY - e.P1.XY).Dot((e.P2.XY - e.P1.XY).Unit.Perp));
                Ecc(x, e, c.E, e0, e1);
            }
        }
        foreach (var lm in followed) LinesFollow(x, lm, cols, set);
        foreach (var c in moved)
            foreach (var s in p.Elements.Where(s => s.Cat is Cat.Slab && s.Outline.Count >= 3 && Math.Abs(s.Outline.Max(q => q.Z) - c.E.P2.Z) <= 650))
                if (Geo.Inside(s.Outline.Select(q => q.XY).ToList(), c.E.P2.XY) || Near(s.Outline.Select(q => q.XY).ToList(), c.E.P2.XY, 400))
                    x.Say(s, "rillogaritet", Num.Level(s.Outline.Max(q => q.Z)), quiet: true);
    }

    static double Half(Element c) => Math.Max(c.B, c.H) / 2;

    static bool Near(IReadOnlyList<P2> poly, P2 q, double tol) => Geo.Inside(poly, q) || Geo.DistToPoly(poly, q) <= tol;

    static void Ecc(Ctx x, Element beam, Element col, double e0, double e1)
    {
        if (e1 <= e0 + 0.5 || e1 < 5) return;
        var u = (beam.P2.XY - beam.P1.XY).Unit;
        // gjerësia e kolonës pingul me trarin
        var w = PlanEl.Outline(col).Select(q => q.Dot(u.Perp)).ToList(); double bc = w.Max() - w.Min();
        if (e1 > bc / 2 + beam.B / 2) x.Say(beam, $"nuk mbështetet më te {x.Name(col)}", $"e = {Cm(e1)} cm", Impact.Bad);
        else if (e1 > bc / 4) x.Say(beam, $"jashtëqendërsi te {x.Name(col)} mbi bc/4 (EC8 5.4.1.2.1)", $"e = {Cm(e1)} > {Cm(bc / 4)} cm", Impact.Bad);
        else x.Say(beam, $"mbetet në aks te {x.Name(col)}", $"e = {Cm(e1)} cm", Impact.Warn);
    }

    /// <summary>Trarët e lëvizur ndaj kolonave që nuk lëvizin: jashtëqendërsia ose humbja e mbështetjes.</summary>
    static void Supports(Ctx x, List<LineMove> lines, List<(Element E, List<P2> Poly, P2 C1, P2 C2)> cols, HashSet<Element> set)
    {
        foreach (var l in lines.Where(l => l.E.Cat == Cat.Beam))
        {
            foreach (var c in cols.Where(c => !set.Contains(c.E) && ZHit(c.E, l.E.P1.Z)))
            {
                double t0 = (c.C1 - l.A0).Dot(l.U0), e0 = Math.Abs((c.C1 - l.A0).Dot(l.U0.Perp));
                if (t0 < -60 - Half(c.E) || t0 > l.L0 + 60 + Half(c.E) || e0 > Half(c.E) + 60) continue;   // nuk ishte mbështetje
                double t1 = (c.C1 - l.A1).Dot(l.U1), e1 = Math.Abs((c.C1 - l.A1).Dot(l.U1.Perp));
                if (t1 < -Half(c.E) - 60 || t1 > l.L1 + Half(c.E) + 60) { x.Say(l.E, $"nuk arrin më te {x.Name(c.E)}", $"{Cm(Math.Max(-t1, t1 - l.L1) - Half(c.E))} cm larg", Impact.Bad); continue; }
                Ecc(x, l.E, c.E, e0, e1);
            }
        }
    }

    /// <summary>Trarët dhe muret që mbarojnë mbi trarin/murin e lëvizur: skaji i tyre shkon te aksi i ri, përgjatë aksit të vet.</summary>
    static void LinesFollow(Ctx x, LineMove l, List<(Element E, List<P2> Poly, P2 C1, P2 C2)> cols, HashSet<Element> set)
    {
        double half = l.E.B / 2 + 60; var (z0, z1) = l.Zs;
        foreach (var e in x.P.Elements.Where(e => e.Cat is Cat.Beam or Cat.Wall && !set.Contains(e)).ToList())
        {
            var a0 = e.P1.XY; var b0 = e.P2.XY; var u = (b0 - a0).Unit;
            double den = u.Cross(l.U1);
            if (Math.Abs(den) < 0.2 || (b0 - a0).Len < 1) continue;
            P2? End(P3 q3)
            {
                var q = q3.XY;
                bool z = l.E.Cat == Cat.Wall ? q3.Z >= z0 - ZTol && q3.Z <= z1 + ZTol : Math.Abs(q3.Z - z1) <= 650;
                if (!z) return null;
                double t = (q - l.A0).Dot(l.U0), d = (q - l.A0).Dot(l.U0.Perp);
                if (t < -half || t > l.L0 + half || Math.Abs(d) > half) return null;
                if (cols.Any(c => !set.Contains(c.E) && ZHit(c.E, q3.Z) && Near(c.Poly, q, 30))) return null;   // mbështetet te kolona
                // pika me të njëjtën largësi me shenjë nga aksi i ri
                var o = l.A1 + l.U1.Perp * d;
                double s = (o - q).Cross(l.U1) / den;
                return q + u * s;
            }
            var na = End(e.P1); var nb = End(e.P2);
            if (na is null && nb is null) continue;
            var a1 = na ?? a0; var b1 = nb ?? b0;
            if ((a1 - a0).Len < 0.5 && (b1 - b0).Len < 0.5)
            {
                // aksi nuk u zhvendos, por trau mund të jetë shkurtuar para tij
                foreach (var q in new[] { na, nb }) if (q is { } v && ((v - l.A1).Dot(l.U1) < -half || (v - l.A1).Dot(l.U1) > l.L1 + half)) x.Say(e, $"nuk mbështetet më te {x.Name(l.E)}", "", Impact.Bad);
                continue;
            }
            double L0 = (b0 - a0).Len, L1 = (b1 - a1).Dot(u);
            if (L1 < 100) { x.Say(e, "do mbetej më i shkurtër se 10 cm", $"{M(L0)} m", Impact.Bad); continue; }
            e.P1 = At(a1, e.P1.Z); e.P2 = At(b1, e.P2.Z);
            x.Res.Changed.Add(e.Id);
            x.Say(e, L1 > L0 ? "zgjatet" : "shkurtohet", $"{M(L0)} → {M(L1)} m");
            foreach (var q in new[] { na, nb })
                if (q is { } v && ((v - l.A1).Dot(l.U1) < -half || (v - l.A1).Dot(l.U1) > l.L1 + half)) x.Say(e, $"nuk mbështetet më te {x.Name(l.E)}", "", Impact.Bad);
        }
    }

    /// <summary>Soletat me skaj mbi trarin/murin: brinja (ose copa e saj mbi të) shkon te vija e re; hapjet anash tij gjithashtu.</summary>
    static void SlabsFollow(Ctx x, LineMove l, HashSet<Element> set)
    {
        var (z0, z1) = l.Zs;
        foreach (var s in x.P.Elements.Where(s => s.Cat is Cat.Slab or Cat.Foundation && s.Role.Length == 0 && s.Outline.Count >= 3 && !set.Contains(s)).ToList())
        {
            double zs = s.Outline.Max(q => q.Z);
            bool z = l.E.Cat == Cat.Wall ? Math.Abs(zs - z1) <= 650 || Math.Abs(zs - z0) <= 650 : Math.Abs(zs - z1) <= 650;
            if (!z) continue;
            var o0 = s.Outline.Select(q => q.XY).ToList();
            double area0 = Math.Abs(Geo.Area(o0)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h.Select(q => q.XY).ToList())));
            bool any = false, bad = false;
            void Ring(List<P3> ring)
            {
                var pts = ring.Select(q => q.XY).ToList();
                var np = MoveEdges(pts, l);
                if (np is null) return;
                if (np.Count < 3 || Math.Sign(Geo.Area(np)) != Math.Sign(Geo.Area(pts)) || SelfCuts(np)) { bad = true; return; }
                double Z(P2 q) { var k = ring.MinBy(v => (v.XY - q).Len); return k.Z; }
                var r3 = np.Select(q => At(q, Z(q))).ToList();
                ring.Clear(); ring.AddRange(r3); any = true;
            }
            Ring(s.Outline);
            foreach (var h in s.Holes) if (!x.Own.Contains(h)) Ring(h);
            if (bad) x.Say(s, "konturi do prishej: soleta mbeti si ishte", "", Impact.Bad);
            if (any)
            {
                double area1 = Math.Abs(Geo.Area(s.Outline.Select(q => q.XY).ToList())) - s.Holes.Sum(h => Math.Abs(Geo.Area(h.Select(q => q.XY).ToList())));
                x.Res.Changed.Add(s.Id);
                x.Say(s, area1 >= area0 ? "zgjatet deri te vija e re" : "shkurtohet deri te vija e re", $"{Num.F(area0 / 1e6, "0.0")} → {Num.F(area1 / 1e6, "0.0")} m²");
            }
            else if (Geo.Inside(o0, (l.A1 + l.B1) / 2) && !bad) x.Say(s, "panelet rillogariten", Num.Level(zs), quiet: true);
        }
    }

    /// <summary>Poligoni me brinjët mbi aksin e vjetër të kaluara te aksi i ri; null kur asnjë brinjë nuk është mbi të.</summary>
    static List<P2>? MoveEdges(List<P2> pts, LineMove l)
    {
        double half = l.E.B / 2 + 60;
        P2 Map(P2 q)
        {
            double t = (q - l.A0).Dot(l.U0), d = (q - l.A0).Dot(l.U0.Perp);
            // pika përgjatë aksit të ri me të njëjtën largësi anash; përgjatë vetëm me rrotullimin/zhvendosjen pingul të aksit
            var foot = l.A1 + l.U1 * (l.A0 + l.U0 * t - l.A1).Dot(l.U1);
            return foot + l.U1.Perp * d;
        }
        int n = pts.Count;
        // brinjët e prekura: (indeksi, fillimi, fundi i copës mbi trarin)
        var hit = new Dictionary<int, (double S0, double S1, double L)>();
        for (int i = 0; i < n; i++)
        {
            var a = pts[i]; var b = pts[(i + 1) % n]; double L = (b - a).Len;
            if (L < 50) continue;
            var u = (b - a) / L;
            if (Math.Abs(u.Cross(l.U0)) > 0.02) continue;
            if (Math.Abs((a - l.A0).Dot(l.U0.Perp)) > half || Math.Abs((b - l.A0).Dot(l.U0.Perp)) > half) continue;
            double s0 = (l.A0 - a).Dot(u), s1 = (l.B0 - a).Dot(u);
            if (s0 > s1) (s0, s1) = (s1, s0);
            s0 = Math.Max(0, s0); s1 = Math.Min(L, s1);
            if (s1 - s0 < Math.Min(200, 0.5 * L)) continue;
            hit[i] = (s0, s1, L);
        }
        if (hit.Count == 0) return null;
        // çdo brinjë si vijë (pikë + drejtim) dhe kulmet si prerje të vijave fqinje; copat krijojnë një shkallë
        var segs = new List<(P2 A, P2 B, bool Moved)>();
        for (int i = 0; i < n; i++)
        {
            var a = pts[i]; var b = pts[(i + 1) % n];
            if (!hit.TryGetValue(i, out var h)) { segs.Add((a, b, false)); continue; }
            var u = (b - a) / h.L;
            bool from = h.S0 <= 350, to = h.S1 >= h.L - 350;   // deri te skaji (gjysma e kolonës) merret gjithë brinja
            var m0 = from ? a : a + u * h.S0; var m1 = to ? b : a + u * h.S1;
            if (!from) segs.Add((a, m0, false));
            segs.Add((Map(m0), Map(m1), true));
            if (!to) segs.Add((m1, b, false));
        }
        var res = new List<P2>();
        for (int i = 0; i < segs.Count; i++)
        {
            var s = segs[i]; var prev = segs[(i - 1 + segs.Count) % segs.Count];
            if (!s.Moved && !prev.Moved) { res.Add(s.A); continue; }
            var d1 = prev.B - prev.A; var d2 = s.B - s.A; double den = d1.Unit.Cross(d2.Unit);
            if (Math.Abs(den) > 0.05) res.Add(prev.A + d1.Unit * ((s.A - prev.A).Cross(d2.Unit) / den));
            else { res.Add(prev.B); if ((prev.B - s.A).Len > 0.5) res.Add(s.A); }
        }
        return Geo.Clean(res);
    }

    /// <summary>Konturi pret veten (brinjë jo fqinje që kryqëzohen).</summary>
    public static bool SelfCuts(IReadOnlyList<P2> p)
    {
        int n = p.Count;
        for (int i = 0; i < n; i++)
            for (int j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;
                if (Geo.Intersect(p[i], p[(i + 1) % n], p[j], p[(j + 1) % n], out _)) return true;
            }
        return false;
    }

    // ================================================================================================ të tjerat

    static void Rotate(Ctx x)
    {
        double a = x.Op.Angle * Math.PI / 180;
        var c = x.Op.Base ?? PlanCenter(x.Set[0]);
        Carry(x, q => Turn(q, c, a), e => Place(e, q => Turn(q, c, a), a, x.Op.Angle));
    }

    /// <summary>Elementet e zgjedhura si një trup te vendi i ri (<paramref name="f"/> për çdo pikë); themelet e tyre i ndjekin, dhe me <paramref name="pull"/> edhe trarët e soletat.</summary>
    static void Carry(Ctx x, Func<P2, P2> f, Action<Element> place, bool pull = true)
    {
        var set = x.Set.ToHashSet();
        var cols = x.P.Of(Cat.Column).Where(q => q.Role.Length == 0).Select(q => (E: q, Poly: PlanEl.Outline(q), C1: q.P1.XY, C2: q.P2.XY)).ToList();
        var lines = new List<LineMove>(); var was = x.Set.Where(e => e.Cat is Cat.Column or Cat.Wall && e.Role.Length == 0).ToDictionary(e => e, e => (e.P1.XY, e.P2.XY));
        foreach (var e in x.Set)
        {
            var a0 = e.P1.XY; var b0 = e.P2.XY;
            place(e);
            x.Res.Changed.Add(e.Id);
            if (e.Cat is Cat.Beam or Cat.Wall) lines.Add(new LineMove(e, a0, b0, e.P1.XY, e.P2.XY));
        }
        if (!x.Op.Alone) { if (pull) Follow(x, lines, cols, set); FoundFollow(x, was, set, (e, q) => f(q), true); }
        Supports(x, lines, cols, set);
    }

    /// <summary>Elementi te vendi i ri: <paramref name="f"/> për çdo pikë të planit, a = rrotullimi (rad), deg = i njëjti në gradë.</summary>
    internal static void Place(Element e, Func<P2, P2> f, double a, double deg)
    {
        e.P1 = At(f(e.P1.XY), e.P1.Z); e.P2 = At(f(e.P2.XY), e.P2.Z);
        if (e.Cat == Cat.Column) e.Angle = Math.IEEERemainder(e.Angle + a, 2 * Math.PI);
        for (int i = 0; i < e.Outline.Count; i++) e.Outline[i] = At(f(e.Outline[i].XY), e.Outline[i].Z);
        foreach (var h in e.Holes) for (int i = 0; i < h.Count; i++) h[i] = At(f(h[i].XY), h[i].Z);
        if (e.Path is { } path) for (int i = 0; i < path.Count; i++) path[i] = At(f(path[i].XY), path[i].Z);
        foreach (var t in e.Joist?.Turns ?? new())
        {
            if (t.At is { } q) t.At = f(q);
            if (t.Start is { } s) t.Start = f(s);
            if (t.Angle is { } g) t.Angle = Math.Round(Math.IEEERemainder(g + deg, 180), 3);
        }
    }

    static P2 PlanCenter(Element e) => e.Cat switch
    {
        Cat.Column => e.P1.XY, Cat.Beam or Cat.Wall => (e.P1.XY + e.P2.XY) / 2, _ => Geo.BoundsOf(e.Outline.Select(q => q.XY)).Center,
    };

    /// <summary>Kopje me id të re. Elementi i ri nuk është në modelin e MIDAS-it: pa forca, armohet me minimumet.</summary>
    internal static Element Fresh(Element src, string id)
    {
        var e = GeoClone(src);
        e.Id = id; e.Openings = src.Openings.ToList(); e.Corbels = src.Corbels.ToList(); e.Req = null; e.MidasIds = new();
        return e;
    }

    static void Copy(Ctx x)
    {
        var copies = x.Op.Copies(); int n = x.Op.Ids.Count;
        Clones(x, i => i / n < copies.Count ? i % n : -1, (e, i) =>
        {
            var (v, deg) = copies[i / n]; Shift(e, v);
            if (deg != 0 && x.Op.Base is { } c) { double a = deg * Math.PI / 180; Place(e, q => Turn(q, c, a), a, deg); }      // vargu në rreth: rreth qendrës
        }, "aty janë tashmë të njëjtat elemente", "asgjë për të kopjuar");
    }

    /// <summary>
    /// Elementet e reja sipas id-ve te New: <paramref name="of"/> jep indeksin e origjinalit, <paramref name="place"/> e çon te vendi i ri. Ajo që
    /// bie mbi një element të njëjtë nuk dyfishohet (dy kolona në të njëjtin vend do t'i numëronte dy herë edhe MIDAS-i).
    /// </summary>
    static void Clones(Ctx x, Func<int, int> of, Action<Element, int> place, string there, string none)
    {
        var nw = x.Op.New ?? new(); var by = new Dictionary<string, Element>(); foreach (var e in x.P.Elements) by.TryAdd(e.Id, e);
        var at = x.P.Elements.GroupBy(e => e.Cat).ToDictionary(g => g.Key, g => g.ToList()); int twice = 0; var made = new List<Element>();
        for (int i = 0; i < nw.Count; i++)
        {
            int k = of(i); if (k < 0 || !by.TryGetValue(x.Op.Ids[k], out var src) || by.ContainsKey(nw[i])) continue;
            var e = Fresh(src, nw[i]); e.Mark = src.Cat is Cat.Slab or Cat.Stair ? src.Mark : ""; place(e, i);
            if (at[e.Cat].Any(h => SamePlace(h, e))) { twice++; continue; }
            x.P.Elements.Add(e); by[e.Id] = e; at[e.Cat].Add(e); made.Add(e); x.Res.Changed.Add(e.Id);
        }
        if (made.Count == 0) { x.Res.Error = twice > 0 ? there : none; return; }
        foreach (var e in made.Count <= 14 ? made : made.Take(1)) x.Say(e, made.Count <= 14 ? "element i ri, pa forca nga MIDAS-i" : $"dhe {made.Count - 1} elemente të tjera të reja, pa forca nga MIDAS-i", "armimi minimal", Impact.Warn);
        if (twice > 0) x.Say(x.Set[0], twice == 1 ? "një kopje bie mbi të njëjtin element: nuk u dyfishua" : $"{twice} kopje bien mbi të njëjtat elemente: nuk u dyfishuan", "");
    }

    static void Delete(Ctx x)
    {
        var p = x.P; var set = x.Set.ToHashSet();
        foreach (var c in x.Set.Where(e => e.Cat is Cat.Column or Cat.Wall or Cat.Beam))
            foreach (var b in p.Of(Cat.Beam).Where(b => !set.Contains(b)))
                foreach (var q in new[] { b.P1, b.P2 })
                {
                    bool on = c.Cat == Cat.Column ? ZHit(c, q.Z) && Near(PlanEl.Outline(c), q.XY, 60)
                            : c.Cat == Cat.Wall ? q.Z >= c.P1.Z && q.Z <= PlanLevel.Top(c) + ZTol && Near(PlanEl.Outline(c), q.XY, 60)
                            : Math.Abs(q.Z - c.P1.Z) <= 650 && Near(PlanEl.Outline(c), q.XY, 60);
                    if (!on) continue;
                    bool other = p.Elements.Any(o => !set.Contains(o) && o != b && (o.Cat == Cat.Column && ZHit(o, q.Z) || o.Cat == Cat.Wall && q.Z >= o.P1.Z && q.Z <= PlanLevel.Top(o) + ZTol)
                                                     && Near(PlanEl.Outline(o), q.XY, 60));
                    if (!other) x.Say(b, $"mbetet pa mbështetjen {x.Name(c)}", "", Impact.Bad);
                }
        FoundLeft(x, set);
        foreach (var e in x.Set) { p.Elements.Remove(e); x.Res.Changed.Add(e.Id); }
    }

    /// <summary>
    /// Trau që kalon mbi kolona bëhet një tra për çdo hapësirë. Pjesa e parë mban id-në dhe hekurin e burimit (linja është e njëjtë);
    /// As,nev i MIDAS-it vlejnë për secilën hapësirë siç vlenin më parë për traun e gjatë.
    /// </summary>
    static void Split(Ctx x)
    {
        var nw = (x.Op.New ?? new()).Where(id => x.P.Elements.All(e => e.Id != id)).ToList(); int k = 0;
        foreach (var e in x.Set.Where(e => e.Cat == Cat.Beam && e.Path is null))
        {
            var (a, b) = (e.P1, e.P2); double l = (b - a).XY.Len; if (l < 1) continue; var u = (b.XY - a.XY) / l;
            var at = (x.Op.Poly ?? new()).Select(q => q - a.XY).Where(v => Math.Abs(v.Dot(u.Perp)) < Math.Max(100, e.B / 2)).Select(v => v.Dot(u)).Where(s => s > 300 && s < l - 300)
                .OrderBy(s => s).ToList();
            for (int i = at.Count - 1; i > 0; i--) if (at[i] - at[i - 1] < 300) at.RemoveAt(i);
            at = at.Take(nw.Count - k).ToList(); if (at.Count == 0) continue;
            P3 P(double s) => new(a.X + u.X * s, a.Y + u.Y * s, a.Z + (b.Z - a.Z) * s / l);
            int row = x.P.Elements.IndexOf(e); e.P2 = P(at[0]); x.Res.Changed.Add(e.Id);
            for (int i = 0; i < at.Count; i++)
            {
                var n = GeoClone(e); n.Id = nw[k++]; n.Req = e.Req?.Clone(false); n.MidasIds = e.MidasIds.ToList(); n.P1 = P(at[i]); n.P2 = i + 1 < at.Count ? P(at[i + 1]) : b;
                x.P.Elements.Insert(++row, n); x.Res.Changed.Add(n.Id);
            }
            x.Say(e, "u nda te mbështetjet", $"{at.Count + 1} trarë", Impact.Info);
        }
        if (x.Res.Changed.Count == 0) x.Res.Error = "trau nuk kalon mbi asnjë mbështetje";
    }

    static readonly Regex Size2 = new(@"\d+(?:[.,]\d+)?\s*[xX×]\s*\d+(?:[.,]\d+)?");
    static readonly Regex Size1 = new(@"\d+(?:[.,]\d+)?(?!.*\d)");

    static void SectionOf(Ctx x)
    {
        var op = x.Op;
        foreach (var e in x.Set)
        {
            double b0 = e.B, h0 = e.H, b1 = op.B > 0 ? op.B : b0, h1 = op.H > 0 ? op.H : h0;
            if (e.Cat is Cat.Slab or Cat.Foundation)
            {
                e.B = b1; if (e.Cat == Cat.Foundation) Thicken(x, e, b0); else Renumber(e, b0, b1);
                x.Say(e, "trashësia", $"h = {Cm(b0)} → {Cm(b1)} cm");
            }
            else if (e.Cat == Cat.Stair)
            {
                e.B = b1; Renumber(e, b0, b1); x.Say(e, "trashësia", $"t = {Cm(b0)} → {Cm(b1)} cm");
            }
            else if (e.Cat == Cat.Wall)
            {
                // faqja që mbetet: rreshti i poshtëm ose i sipërm i rrjetës së kapjeve
                int j = (op.Anchor ?? 4) / 3;
                if (j != 1)
                {
                    var n = (e.P2.XY - e.P1.XY).Unit.Canon.Perp * ((j == 0 ? 1 : -1) * (b1 - b0) / 2);
                    e.P1 = Add(e.P1, n); e.P2 = Add(e.P2, n);
                }
                e.B = b1; e.Type = Size1.IsMatch(e.Type) ? Size1.Replace(e.Type, Cm(b1), 1) : e.Type;
                x.Say(e, "trashësia", $"t = {Cm(b0)} → {Cm(b1)} cm");
            }
            else
            {
                if (e.Cat == Cat.Column && e.Profile is { } pr)
                {
                    if (pr.Kind == ShapeKind.Circle || pr.D > 0 && pr.Outline.Count == 0)
                    {
                        double d0 = pr.D > 0 ? pr.D : Math.Max(b0, h0);
                        e.Profile = new Profile { Kind = pr.Kind, D = b1, Steel = pr.Steel, SteelAngle = pr.SteelAngle, SteelGrade = pr.SteelGrade };
                        e.B = e.H = b1; e.Type = Size1.IsMatch(e.Type) ? Size1.Replace(e.Type, Cm(b1), 1) : e.Type;
                        x.Say(e, "seksioni", $"Ø{Cm(d0)} → Ø{Cm(b1)}");
                        x.Res.Changed.Add(e.Id);
                        continue;
                    }
                    x.Say(e, e.Id.StartsWith("vk", StringComparison.Ordinal) ? "forma e veçantë: fshije dhe vizatoje me përmasat e reja" : "forma e veçantë: përmasat ndryshohen te burimi (Revit)", "", Impact.Warn);
                    continue;
                }
                int g = op.Anchor ?? 4; int gi = g % 3 - 1, gj = g / 3 - 1;
                if (e.Cat == Cat.Column && (gi != 0 || gj != 0))
                {
                    // pika e kapur mbetet në vend: qendra zhvendoset me gjysmën e ndryshimit
                    var v = new P2(-gi * (b1 - b0) / 2, -gj * (h1 - h0) / 2).Rot(e.Angle);
                    e.P1 = Add(e.P1, v); e.P2 = Add(e.P2, v);
                }
                else if (e.Cat == Cat.Beam && gj != 0)
                {
                    var n = (e.P2.XY - e.P1.XY).Unit.Canon.Perp * (-gj * (b1 - b0) / 2);
                    e.P1 = Add(e.P1, n); e.P2 = Add(e.P2, n);
                }
                e.B = b1; e.H = h1; e.SrcB = e.SrcH = 0;
                e.Type = Size2.IsMatch(e.Type) ? Size2.Replace(e.Type, $"{Cm(b1)}x{Cm(h1)}", 1) : e.Type;
                x.Say(e, "seksioni", $"{Cm(b0)}×{Cm(h0)} → {Cm(b1)}×{Cm(h1)}");
            }
            x.Res.Changed.Add(e.Id);
        }
    }

    /// <summary>Numri i trashësisë te tipi dhe marka e soletës: "Soletë 20" → "Soletë 25", "S20" → "S25".</summary>
    static void Renumber(Element e, double b0, double b1)
    {
        string a = Cm(b0), b = Cm(b1);
        e.Type = Regex.Replace(e.Type, $@"(?<![\d.,]){Regex.Escape(a)}(?![\d.,])", b);
        if (Regex.IsMatch(e.Mark, $@"^[A-Za-z]+{Regex.Escape(a)}$")) e.Mark = Regex.Replace(e.Mark, @"\d+$", b);
    }

    static void SlabOf(Ctx x)
    {
        var op = x.Op;
        foreach (var e in x.Set.Where(e => e.Cat is Cat.Slab))
        {
            var k0 = PlanSheet.KindOf(e); double b0 = e.B;
            if (op.Type is { Length: > 0 } t) { e.Type = t; if (Regex.IsMatch(e.Mark, @"^(S\d*|ST|HC|SP|SK|SW|SB)$")) e.Mark = ""; }
            if (op.B > 0) e.B = op.B;
            // këndi me dorë i paneleve mbetet edhe kur ndryshon blloku ose trashësia
            var turns = e.Joist?.Turns; e.Joist = op.Joist?.Copy();
            var k1 = PlanSheet.KindOf(e);
            if (e.Joist is { } js) js.Turns = turns; else if (turns is not null && PlanSheet.IsJoist(k1)) e.Joist = new JoistSpec { Turns = turns };
            x.Say(e, k0 == k1 ? "lloji i soletës" : $"{SlabTypes.Name(k0)} → {SlabTypes.Name(k1)}", $"h = {Cm(b0)} → {Cm(e.B)} cm");
            if (SlabTypes.NotDesigned(k1) is { } why) x.Say(e, "nuk armohet nga programi", why, Impact.Warn);
            x.Res.Changed.Add(e.Id);
        }
        if (x.Res.Changed.Count == 0) x.Res.Error = "lloji ndryshon vetëm te soletat";
    }

    /// <summary>Këndi i travetave dhe cepi i bllokut të parë, te panelet ku bien pikat (pa pika: gjithë soleta).</summary>
    static void JoistsOf(Ctx x)
    {
        var op = x.Op;
        foreach (var e in x.Set.Where(e => e.Cat is Cat.Slab && PlanSheet.IsJoist(PlanSheet.KindOf(e))))
        {
            var o = e.Outline.Select(q => q.XY).ToList();
            var at = op.Poly is { Count: > 0 } l ? l.Where(q => Geo.Inside(o, q)).Select(q => (P2?)q).ToList() : new List<P2?> { null };
            if (at.Count == 0) continue;
            var j = e.Joist?.Copy() ?? new JoistSpec(); var turns = j.Turns ??= new();
            foreach (var q in at)
            {
                if (q is null) { var keep = turns.LastOrDefault(t => t.At is null); turns.RemoveAll(t => t != keep); }   // gjithë soleta: zëvendëson vlerat e paneleve
                var t = turns.LastOrDefault(v => q is { } a ? v.At is { } b && (a - b).Len < 1 : v.At is null);
                if (t is null)
                {
                    // paneli merr vlerat e gjithë soletës dhe pastaj ndryshon më vete
                    var all = turns.LastOrDefault(v => v.At is null);
                    turns.Add(t = new JoistTurn { At = q, Angle = all?.Angle, Start = all?.Start });
                }
                switch (op.Type)
                {
                    case JoistOps.Auto: t.Angle = null; break;
                    case JoistOps.Angle: t.Angle = op.Angle; break;
                    case JoistOps.Start: t.Start = op.Base; break;
                    case JoistOps.Centre: t.Start = null; break;
                    default: x.Res.Error = $"travetat: '{op.Type}' nuk njihet"; return;
                }
            }
            // vlera bosh mbetet vetëm kur mban një panel larg vlerës së gjithë soletës
            if (!turns.Any(t => t.At is null && !t.Empty)) turns.RemoveAll(t => t.Empty);
            if (turns.Count == 0) j.Turns = null;
            e.Joist = e.Joist is null && j.Turns is null ? null : j;
            x.Say(e, op.Type is JoistOps.Start or JoistOps.Centre ? "nisja e blloqeve" : "këndi i travetave", op.Type switch { JoistOps.Angle => Num.F(op.Angle, "0.##") + "°", JoistOps.Auto => "automatik", JoistOps.Centre => "të qendërzuara", _ => "me dorë" });
            x.Res.Changed.Add(e.Id);
        }
        if (x.Res.Changed.Count == 0) x.Res.Error = "këndi i travetave vlen vetëm te soletat me traveta";
    }

    static void Hole(Ctx x)
    {
        if (x.Op.Poly is not { Count: >= 3 } poly) { x.Res.Error = "hapja nuk ka kontur"; return; }
        foreach (var s in x.Set.Where(s => s.Outline.Count >= 3))
        {
            var o = s.Outline.Select(q => q.XY).ToList();
            var cut = Geo.Clean(poly);
            cut = ClipHole(cut, o);
            if (cut.Count < 3) { x.Say(s, "hapja bie jashtë soletës", "", Impact.Warn); continue; }
            double z = s.Outline.Max(q => q.Z);
            s.Holes.Add(cut.Select(q => At(q, z)).ToList());
            x.Res.Changed.Add(s.Id);
            var bb = Geo.BoundsOf(cut);
            x.Say(s, "hapje e re", $"{Cm(bb.W)}×{Cm(bb.H)} cm");
            foreach (var b in x.P.Of(Cat.Beam).Where(b => Math.Abs(b.P1.Z - z) <= 650))
            {
                int k = 0; for (int i = 1; i < 20; i++) if (Geo.Inside(cut, b.P1.XY + (b.P2.XY - b.P1.XY) * (i / 20.0))) k++;
                if (k > 0) x.Say(b, "kalon mbi hapjen", "", Impact.Warn);
            }
        }
        if (x.Res.Changed.Count == 0) x.Res.Error = "hapja bie jashtë soletës";
    }

    /// <summary>Hapja e prerë te konturi i soletës kur soleta është konvekse; përndryshe hapja si është, kur qendra bie brenda.</summary>
    static List<P2> ClipHole(List<P2> hole, List<P2> slab)
    {
        if (hole.All(q => Geo.Inside(slab, q) || Geo.DistToPoly(slab, q) < 1)) return hole;
        if (Geo.IsConvex(slab) || Geo.IsConvex(Enumerable.Reverse(slab).ToList()))
        {
            var c = PlanSheet.ClipConvex(hole, slab);
            return c.Count >= 3 && Math.Abs(Geo.Area(c)) > 1e4 ? c : new();
        }
        return Geo.Inside(slab, Geo.Centroid(hole)) ? hole : new();
    }

    static int HoleIndex(Element s, P2 q)
    {
        for (int i = 0; i < s.Holes.Count; i++) if (s.Holes[i].Count >= 3 && Geo.Inside(s.Holes[i].Select(v => v.XY).ToList(), q)) return i;
        return -1;
    }

    static void HoleMove(Ctx x)
    {
        foreach (var s in x.Set)
        {
            int i = x.Op.Base is { } q ? HoleIndex(s, q) : -1;
            if (i < 0) continue;
            for (int k = 0; k < s.Holes[i].Count; k++) s.Holes[i][k] = Add(s.Holes[i][k], x.Op.V);
            x.Res.Changed.Add(s.Id); x.Say(s, "hapja zhvendoset", $"{Cm(x.Op.V.Len)} cm");
        }
        if (x.Res.Changed.Count == 0) x.Res.Error = "hapja nuk gjendet më";
    }

    static void HoleDelete(Ctx x)
    {
        foreach (var s in x.Set)
        {
            int i = x.Op.Base is { } q ? HoleIndex(s, q) : -1;
            if (i < 0) continue;
            s.Holes.RemoveAt(i); x.Res.Changed.Add(s.Id); x.Say(s, "hapja mbyllet", "");
        }
        if (x.Res.Changed.Count == 0) x.Res.Error = "hapja nuk gjendet më";
    }

    /// <summary>Kulmi i konturit të soletës më afër pikës bazë, i zhvendosur; harku pranë tij ruan formën.</summary>
    static void Vertex(Ctx x)
    {
        foreach (var s in x.Set.Where(s => s.Outline.Count >= 3))
        {
            if (x.Op.Base is not { } q) continue;
            var o = s.Outline.Select(v => v.XY).ToList(); var c = Contour.Of(o); int i = c.NodeAt(q);
            if (i >= 0) { c.N[i].P += x.Op.V; Replace(x, s, c.Points()); continue; }
            // kulm i vjetër brenda një harku (ndryshime të ruajtura para se harqet të njiheshin)
            i = Enumerable.Range(0, o.Count).MinBy(k => (o[k] - q).Len); if ((o[i] - q).Len > 100) continue;
            o[i] += x.Op.V; Replace(x, s, o);
        }
        if (x.Res.Changed.Count == 0 && x.Res.Error.Length == 0) x.Res.Error = "kulmi nuk gjendet më";
    }

    /// <summary>Brinja e konturit më afër pikës bazë, e zhvendosur pingul; kulmet rrinë mbi brinjët fqinje.</summary>
    static void Edge(Ctx x)
    {
        foreach (var s in x.Set.Where(s => s.Outline.Count >= 3))
        {
            if (x.Op.Base is not { } q) continue;
            var c = Contour.Of(s.Outline.Select(v => v.XY).ToList()); int n = c.Count, i = n < 3 ? -1 : c.EdgeAt(q);
            if (i < 0) continue;
            P2 p0 = c[i], p1 = c[i + 1], nrm = (p1 - p0).Unit.Perp, v = nrm * x.Op.V.Dot(nrm), a = p0 + v, b = p1 + v, u = (b - a).Unit;
            // fqinji i drejtë zgjatet ose shkurtohet; pranë një harku kulmi lëviz me brinjën
            P2 Cut(P2 far, P2 near, P2 moved, bool straight) { var d = (near - far).Unit; double den = d.Cross(u); return !straight || Math.Abs(den) < 0.05 ? moved : far + d * ((a - far).Cross(u) / den); }
            P2 na = Cut(c[i - 1], p0, a, c.N[(i - 1 + n) % n].Bulge == 0), nb = Cut(c[i + 2], p1, b, c.N[(i + 1) % n].Bulge == 0);
            c.N[i].P = na; c.N[(i + 1) % n].P = nb; Replace(x, s, c.Points());
        }
        if (x.Res.Changed.Count == 0 && x.Res.Error.Length == 0) x.Res.Error = "brinja nuk gjendet më";
    }

    /// <summary>Harqet dhe kulmet e konturës: brinja bëhet hark me rreze, harku drejtohet, harku në kulm, kulm i ri, kulmi hiqet.</summary>
    static void Outline(Ctx x)
    {
        var op = x.Op; bool node = op.Type is ContourOps.Corner or ContourOps.Remove;
        foreach (var s in x.Set.Where(s => s.Outline.Count >= 3))
        {
            if (op.Type == ContourOps.Whole) { if (op.Poly is not { Count: >= 3 } to) continue; var l = to.ToList(); if (Math.Sign(Geo.Area(l)) != Math.Sign(Geo.Area(s.Outline.Select(v => v.XY).ToList()))) l.Reverse(); if (!Replace(x, s, l)) return; continue; }
            if (op.Base is not { } q) continue;
            if (op.Type == ContourOps.Size)
            {
                var np = FoundDraw.Box(q, op.R * Math.PI / 180, op.Dx, op.Dy); if (Math.Sign(Geo.Area(np)) != Math.Sign(Geo.Area(s.Outline.Select(v => v.XY).ToList()))) np.Reverse(); if (!Replace(x, s, np)) return;
                s.Type = System.Text.RegularExpressions.Regex.Replace(s.Type, @"\d+(?:[.,]\d+)?x\d+(?:[.,]\d+)?(?=x\d)", $"{Cm(op.Dx)}x{Cm(op.Dy)}"); x.Say(s, "përmasat", $"{Cm(op.Dx)}×{Cm(op.Dy)} cm"); continue;
            }
            var c = Contour.Of(s.Outline.Select(v => v.XY).ToList()); int i = node ? c.NodeAt(q) : c.EdgeAt(q); if (i < 0) continue;
            string r = $"R {Num.F(Math.Abs(op.R) / 1000, "0.00")} m";
            switch (op.Type)
            {
                case ContourOps.Arc:
                    double side = Geo.Area(c.Points()) > 0 ? 1 : -1, b = Contour.BulgeOf(c.Chord(i), op.R * side, op.End == 1);
                    if (b == 0) { x.Res.Error = $"rrezja duhet të paktën {Cm(Math.Ceiling(c.Chord(i) / 20) * 10)} cm (gjysma e brinjës)"; return; }
                    c.N[i].Bulge = b; if (!Replace(x, s, c.Points())) return; x.Say(s, "brinja bëhet hark", r); break;
                case ContourOps.Line:
                    c.N[i].Bulge = 0; if (!Replace(x, s, c.Points())) return; x.Say(s, "harku drejtohet", ""); break;
                case ContourOps.Corner:
                    if (c.Fillet(i, op.R) is { Length: > 0 } why) { x.Res.Error = why; return; }
                    if (!Replace(x, s, c.Points())) return; x.Say(s, "hark në kulm", r); break;
                case ContourOps.Insert: c.Insert(i, q + op.V); if (!Replace(x, s, c.Points())) return; x.Say(s, "kulm i ri", ""); break;
                case ContourOps.Remove:
                    if (c.Count <= 3) { x.Res.Error = "soletës i duhen të paktën tre kulme"; return; }
                    c.Remove(i); if (!Replace(x, s, c.Points())) return; x.Say(s, "kulmi hiqet", ""); break;
                default: x.Res.Error = $"kontura: '{op.Type}' nuk njihet"; return;
            }
        }
        if (x.Res.Changed.Count == 0 && x.Res.Error.Length == 0) x.Res.Error = node ? "kulmi nuk gjendet më" : "brinja nuk gjendet më";
    }

    static bool Replace(Ctx x, Element s, List<P2> np)
    {
        var pts = s.Outline.Select(v => v.XY).ToList(); double a0 = Geo.Area(pts), a1 = Geo.Area(np);
        if (Math.Sign(a0) != Math.Sign(a1) || SelfCuts(np)) { x.Res.Error = "konturi do priste veten"; return false; }
        if (np.Count == s.Outline.Count) for (int k = 0; k < np.Count; k++) s.Outline[k] = At(np[k], s.Outline[k].Z);
        else if (PlaneOf(s.Outline) is { } z) s.Outline = np.Select(q => At(q, z(q))).ToList();
        else { x.Res.Error = "soleta e përkulur në lartësi ndryshohet vetëm te kulmet"; return false; }
        x.Res.Changed.Add(s.Id);
        x.Say(s, "konturi", $"{Num.F(Math.Abs(a0) / 1e6, "0.0")} → {Num.F(Math.Abs(a1) / 1e6, "0.0")} m²");
        foreach (var h in s.Holes.Where(h => h.Count >= 3 && h.Any(q => !Geo.Inside(np, q.XY) && Geo.DistToPoly(np, q.XY) > 5))) { x.Say(s, "një hapje del jashtë konturit", "", Impact.Warn); break; }
        return true;
    }

    /// <summary>Kuota e soletës si rrafsh (e sheshtë ose e pjerrët); null kur kulmet nuk janë në një rrafsh.</summary>
    static Func<P2, double>? PlaneOf(List<P3> o)
    {
        if (o.All(q => Math.Abs(q.Z - o[0].Z) < 0.5)) { double z = o[0].Z; return _ => z; }
        // tre kulmet me trekëndëshin më të madh nga i pari
        var a = o[0]; var b = o.MaxBy(q => (q.XY - a.XY).Len); var c = o.MaxBy(q => Math.Abs((q.XY - a.XY).Cross(b.XY - a.XY))); double d = (b.XY - a.XY).Cross(c.XY - a.XY); if (Math.Abs(d) < 1e4) return null;
        double At(P2 q) => a.Z + (q - a.XY).Cross(c.XY - a.XY) / d * (b.Z - a.Z) + (b.XY - a.XY).Cross(q - a.XY) / d * (c.Z - a.Z);
        return o.All(q => Math.Abs(At(q.XY) - q.Z) < 5) ? At : null;
    }

    static void Add(Ctx x)
    {
        var op = x.Op; var ids = op.New ?? new(); var zs = op.Z ?? new();
        if (ids.Count == 0 || op.Poly is null) { x.Res.Error = "mungojnë të dhënat e elementit të ri"; return; }
        string LevelAt(double z) => x.P.LevelAt(z, op.Poly is { Count: > 0 } at ? at[0] : default)?.Name ?? "";
        for (int i = 0; i < ids.Count; i++)
        {
            if (x.P.Elements.Any(e => e.Id == ids[i])) continue;
            double z0 = i < zs.Count && zs[i].Length > 0 ? zs[i][0] : 0, z1 = i < zs.Count && zs[i].Length > 1 ? zs[i][1] : z0;
            var e = new Element { Id = ids[i], B = op.B, H = op.H, BaseLevel = LevelAt(z0), TopLevel = LevelAt(z1) };
            // trau i ndarë te mbështetjet: një çift pikash për çdo element të ri; përndryshe i njëjti vend në çdo kat
            var q = op.Poly.Count == 2 * ids.Count && op.Kind is PlanKinds.AddBeam or PlanKinds.AddWall ? op.Poly.GetRange(2 * i, 2) : op.Poly;
            switch (op.Kind)
            {
                case PlanKinds.AddColumn:
                    e.Cat = Cat.Column; e.P1 = At(q[0], z0); e.P2 = At(q[0], z1); e.Angle = op.Angle * Math.PI / 180;
                    e.Type = op.Type ?? ColShapes.TypeOf(op.B, op.H, op.Shape);
                    if (op.H <= 0) { e.H = op.B; e.Profile = new Profile { Kind = ShapeKind.Circle, D = op.B }; }
                    else if (op.Shape is { Count: > 2 } sh) e.Profile = new Profile { Kind = Section.FromOutline(sh).Kind, Outline = sh.ToList() };
                    break;
                case PlanKinds.AddBeam:
                    if (q.Count < 2 || (q[1] - q[0]).Len < 100) { x.Res.Error = "trau ka nevojë për dy pika"; return; }
                    e.Cat = Cat.Beam; e.P1 = At(q[0], z0); e.P2 = At(q[1], z0); e.Type = op.Type ?? $"T {Cm(op.B)}x{Cm(op.H)}"; e.TopLevel = "";
                    break;
                case PlanKinds.AddWall:
                    if (q.Count < 2 || (q[1] - q[0]).Len < 100) { x.Res.Error = "muri ka nevojë për dy pika"; return; }
                    e.Cat = Cat.Wall; e.P1 = At(q[0], z0); e.P2 = At(q[1], z0); e.H = z1 - z0; e.Type = op.Type ?? $"MUR {Cm(op.B)}";
                    if (op.Shape is { Count: > 2 } ax) e.Path = ax.Select(v => At(v, z0)).ToList();
                    break;
                default:
                    var o = Geo.Clean(q);
                    if (o.Count < 3 || Math.Abs(Geo.Area(o)) < 1e5 || SelfCuts(o)) { x.Res.Error = "konturi i soletës nuk është i vlefshëm"; return; }
                    if (Geo.Area(o) < 0) o.Reverse();
                    e.Cat = op.Ground ? Cat.Foundation : Cat.Slab; e.Outline = o.Select(v => At(v, z0)).ToList(); e.H = 0; e.Type = op.Type ?? $"Soletë {Cm(op.B)}"; e.TopLevel = ""; e.Joist = op.Joist?.Copy();
                    break;
            }
            if (e.Cat == Cat.Slab) foreach (var o in Analysis.JoistPanels.Under(x.P, e)) { x.P.Elements.Remove(o); x.Say(o, "paneli me traveta i modelit", "zëvendësohet nga soleta e re"); }
            x.P.Elements.Add(e);
            x.Res.Changed.Add(e.Id);
            if (e.Cat is not (Cat.Slab or Cat.Foundation)) x.Say(e, "element i ri, pa forca nga MIDAS-i", "armimi minimal", Impact.Warn);
        }
    }

    /// <summary>Elemente të gatshme (themele, koka me pilota, trarë lidhës …): hyjnë siç janë; ato që zëvendësojnë hiqen.</summary>
    static void AddWhole(Ctx x)
    {
        if (x.Op.Els is not { Count: > 0 } els) { x.Res.Error = "mungojnë të dhënat e elementit të ri"; return; }
        foreach (var id in x.Op.Ids) if (x.P.Elements.FirstOrDefault(e => e.Id == id) is { } old) { x.Say(old, "zëvendësohet", ""); x.P.Elements.Remove(old); }
        foreach (var src in els)
        {
            if (x.P.Elements.Any(e => e.Id == src.Id)) continue;
            var e = Fresh(src, src.Id); e.Mark = src.Mark; e.BaseLevel = src.BaseLevel; e.TopLevel = src.TopLevel; if (e.BaseLevel.Length == 0) e.BaseLevel = x.P.LevelAt(e.Outline.Count > 0 ? e.Outline.Max(q => q.Z) : e.P2.Z, Mid(e))?.Name ?? "";
            x.P.Elements.Add(e); x.Res.Changed.Add(e.Id);
        }
        Rules.PileDesign.Normalize(x.P); Rules.Footings.Normalize(x.P);
        static P2 Mid(Element e) => e.Outline.Count > 0 ? Geo.BoundsOf(e.Outline.Select(q => q.XY)).Center : (e.P1.XY + e.P2.XY) / 2;
    }
}

/// <summary>Llojet e soletave që zgjidhen te plani: emri, tipi që shkruhet te elementi dhe a ka traveta.</summary>
public static class SlabTypes
{
    public static readonly (SlabKind Kind, string Name, string Type)[] All =
    {
        (SlabKind.Solid, "Monolite (e plotë)", "Soletë"),
        (SlabKind.JoistCross, "Traveta të kryqëzuara", "TRAVETA të kryqëzuara"),
        (SlabKind.JoistOne, "Traveta të drejta (një drejtim)", "TRAVETA NJËDREJTIMËSHE"),
        (SlabKind.Waffle, "Kasetonë (waffle)", "KASETON"),
        (SlabKind.Voided, "Me boshllëqe (BubbleDeck, U-Boot)", "BUBBLEDECK"),
        (SlabKind.HollowCore, "Pllaka me zbrazëti (hollow-core)", "HOLLOW CORE"),
        (SlabKind.Predalle, "Predala", "PREDALLE"),
        (SlabKind.Deck, "Kompozite mbi llamarinë", "LLAMARINË kompozite"),
    };

    public static string Name(SlabKind k) => All.FirstOrDefault(x => x.Kind == k).Name ?? k switch
    {
        SlabKind.Raft => "Radier", SlabKind.Ramp => "Rampë", SlabKind.Pool => "Pishinë", SlabKind.Pit => "Gropë ashensori", SlabKind.Other => "Soletë në kuotë tjetër",
        SlabKind.Cap => "Kokë pilotash", SlabKind.Footing => "Themel", _ => "Soletë",
    };

    /// <summary>Pse programi nuk e armon këtë lloj, dhe ç'bëhet; null = armohet (plotë, traveta).</summary>
    public static string? NotDesigned(SlabKind k) => k switch
    {
        SlabKind.Waffle => "programi vizaton kasetat, por nuk i armon: zgjidh \"Traveta të kryqëzuara\" me të njëjtat përmasa",
        SlabKind.Voided => "sipas sistemit të prodhuesit (sferat, rrjetat, zona e plotë te kolonat)",
        SlabKind.HollowCore => "paneli zgjidhet nga tabela e prodhuesit (drita, g + q), sipër vjen shtresa e betonit me rrjetë",
        SlabKind.Predalle => "hekuri poshtë vjen brenda predalës: sipas prodhuesit, ose zgjidh \"Monolite\" që ta llogaritë programi",
        SlabKind.Deck => "llamarina dhe rrjeta sipër zgjidhen nga katalogu i prodhuesit",
        _ => null,
    };

    public static string TypeOf(SlabKind k, double h) => k == SlabKind.Raft ? $"Radier {Num.F(h / 10, "0.#")}" : $"{All.FirstOrDefault(x => x.Kind == k).Type ?? "Soletë"} {Num.F(h / 10, "0.#")}";
}
