using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Muret që përdoruesi i zgjedh të armohen bashkë: koloncina ku takohen, hapjet me arkitrat e tyre, një prerje e përbashkët për çdo kat dhe një
/// tabelë, si kafazi. Muret e tjera që i takojnë mbeten jashtë grupit.
/// </summary>
public sealed class WallGroup
{
    public string Name { get; set; } = "";
    /// <summary>Id-të e mureve; muri vlen për të gjitha katet e tij, edhe kur këtu është vetëm njëri.</summary>
    public List<string> Walls { get; set; } = new();
    public WallGroup Copy() => new() { Name = Name, Walls = Walls.ToList() };
}

/// <summary>Grupet e mureve: kush është te cili, cilat mure lidhen me njëri-tjetrin.</summary>
public static class WallGroups
{
    /// <summary>Emri i lirë i radhës: "GRUPI 1", "GRUPI 2" …</summary>
    public static string NewName(VkProject p) { int i = 1; while (p.WallGroups?.Any(g => g.Name.Equals($"GRUPI {i}", StringComparison.OrdinalIgnoreCase)) == true) i++; return $"GRUPI {i}"; }

    public static WallGroup? Of(VkProject p, string id) => p.WallGroups?.FirstOrDefault(g => g.Walls.Contains(id));

    /// <summary>Grupi i çdo muri; muri me copa te dy grupe merr të parin.</summary>
    internal static Dictionary<WallStack, WallGroup> Map(VkProject p, List<WallStack> stacks)
    {
        var res = new Dictionary<WallStack, WallGroup>(ReferenceEqualityComparer.Instance); if (p.WallGroups is not { Count: > 0 } gs) return res;
        var of = new Dictionary<string, WallGroup>(); foreach (var g in gs) foreach (var id in g.Walls) of.TryAdd(id, g);
        foreach (var s in stacks) if (s.Storeys.SelectMany(t => t.Els).Select(e => of.GetValueOrDefault(e.Id)).FirstOrDefault(g => g is not null) is { } g) res[s] = g;
        return res;
    }

    public static WallStack? StackOf(Walls.Result w, string id) => w.Stacks.FirstOrDefault(s => s.Storeys.Any(t => t.Els.Any(e => e.Id == id)));

    /// <summary>
    /// A lidhen dy mure: takohen (L, T, +), mbajnë të njëjtën kolonë, njëri qëndron mbi tjetrin, ose i lidh një tra nga njëri te tjetri.
    /// </summary>
    static bool Linked(VkProject p, WallStack a, WallStack b, bool beams = true)
    {
        if (a.Joints.Any(j => ReferenceEquals(j.Other, b)) || b.Joints.Any(j => ReferenceEquals(j.Other, a))) return true;
        bool Ends(WallStack x, WallStack y) => x.Storeys.Any(t => t.Ends.Any(j => j is not null && ReferenceEquals(j.Other, y))); if (Ends(a, b) || Ends(b, a)) return true;
        if (a.Storeys.Any(s => b.Storeys.Any(t => Math.Min(s.Z1, t.Z1) - Math.Max(s.Z0, t.Z0) > 300 && s.Columns.Any(c => t.Columns.Any(d => ReferenceEquals(c.El, d.El)))))) return true;
        bool Stands(WallStack up, WallStack lo) => up.OnWall && lo.Storeys.Any(t => t.Els.Contains(up.Foundation!)); if (Stands(a, b) || Stands(b, a)) return true;
        bool At(WallStack s, P3 q) => s.Storeys.Any(t => q.Z > t.Z0 + 100 && q.Z < t.Z1 + 100 && s.Outline(t) is var o && (Geo.Inside(o, q.XY) || Geo.DistToPoly(o, q.XY) < 60));
        if (!beams) return false; var bb = Geo.BoundsOf(a.Outline(a.Base).Concat(b.Outline(b.Base)).ToList()).Inflate(500);
        return p.Of(Cat.Beam).Any(m => bb.Contains(m.P1.XY) && bb.Contains(m.P2.XY) && (At(a, m.P1) && At(b, m.P2) || At(a, m.P2) && At(b, m.P1)));
    }

    /// <summary>Muret e ndara sipas lidhjeve: çdo pjesë është e lidhur brenda vetes.</summary>
    public static List<List<WallStack>> Parts(VkProject p, IReadOnlyList<WallStack> set, bool beams = true)
    {
        var left = set.Distinct().ToList(); var res = new List<List<WallStack>>();
        while (left.Count > 0)
        {
            var part = new List<WallStack> { left[0] }; left.RemoveAt(0);
            for (int i = 0; i < part.Count; i++) foreach (var s in left.Where(x => Linked(p, part[i], x, beams)).ToList()) { part.Add(s); left.Remove(s); }
            res.Add(part);
        }
        return res;
    }

    /// <summary>
    /// Të gjitha muret që takohen me këtë, me radhë, bashkë me të. Trarët nuk e zgjasin zinxhirin, dhe muret e bazamentit nuk hyjnë vetë te muret
    /// sipër (kanë fletën e tyre tip); të dyja mund të zgjidhen me Ctrl.
    /// </summary>
    public static List<WallStack> Chain(VkProject p, Walls.Result w, WallStack s) =>
        Parts(p, w.Stacks.Where(x => !ReferenceEquals(x, s) && (x.Kind == WallKind.Basement) == (s.Kind == WallKind.Basement)).Prepend(s).ToList(), false)[0];

    /// <summary>Emri i propozuar: grupi që ka brenda një kafaz mban emrin e tij, tjetri "GRUPI n".</summary>
    public static string NameFor(VkProject p, Walls.Result w, IReadOnlyCollection<WallStack> set) =>
        w.Assemblies.Where(a => a.Kind == WallKind.Core && a.Group is null && a.Stacks.All(set.Contains) && p.WallGroups?.Any(g => g.Name.Equals(a.Mark, StringComparison.OrdinalIgnoreCase)) != true).Select(a => a.Mark).FirstOrDefault() ?? NewName(p);

    /// <summary>Muret e grupit që punojnë si një seksion me këtë: ato që takohen me të, vetë ose nëpërmjet të tjerëve.</summary>
    internal static List<WallStack> OneSection(WallAssembly a, WallStack s)
    {
        var part = new List<WallStack> { s };
        for (int i = 0; i < part.Count; i++) foreach (var x in a.Stacks) if (!part.Contains(x) && (part[i].Joints.Any(j => ReferenceEquals(j.Other, x)) || x.Joints.Any(j => ReferenceEquals(j.Other, part[i])))) part.Add(x);
        return part;
    }

    internal static void Apply(VkProject p, Edit.PlanOp op, Edit.PlanResult res)
    {
        if (op.Group is not { } d) { res.Error = "nuk ka asnjë grup"; return; }
        var gs = (p.WallGroups ?? new()).Select(g => g.Copy()).ToList(); var g0 = d.Name.Length > 0 ? gs.FirstOrDefault(g => g.Name == d.Name) : null; var ids = op.Ids.ToHashSet();
        if (d.Off)
        {
            // pa mure të dhëna shpërbëhet i gjithë grupi
            if (ids.Count == 0) { if (g0 is null) { res.Error = $"grupi {d.Name} nuk gjendet më"; return; } gs.Remove(g0); } else foreach (var g in gs) g.Walls.RemoveAll(ids.Contains);
        }
        else if (ids.Count > 0)
        {
            var have = p.Of(Cat.Wall).Select(e => e.Id).ToHashSet(); var add = op.Ids.Where(have.Contains).ToList(); if (add.Count == 0) { res.Error = "muret nuk gjenden në model"; return; }
            foreach (var g in gs) if (!ReferenceEquals(g, g0)) g.Walls.RemoveAll(ids.Contains); if (g0 is null) gs.Add(g0 = new() { Name = d.Name.Length > 0 ? d.Name : NewName(p) }); g0.Walls = g0.Walls.Concat(add).Distinct().ToList();
        }
        if (d.NewName is { Length: > 0 } nn)
        {
            if (g0 is null) { res.Error = $"grupi {d.Name} nuk gjendet më"; return; } if (gs.Any(g => !ReferenceEquals(g, g0) && g.Name.Equals(nn, StringComparison.OrdinalIgnoreCase))) { res.Error = $"emri {nn} është i një grupi tjetër"; return; } g0.Name = nn;
        }
        gs.RemoveAll(g => g.Walls.Count == 0); p.WallGroups = gs.Count > 0 ? gs : null; res.Changed.Add(""); res.Effects.Add(new Edit.PlanEffect("", "Grupet e mureve", op.Text, ""));
    }
}
