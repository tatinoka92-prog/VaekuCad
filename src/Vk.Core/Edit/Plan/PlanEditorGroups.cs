using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Muret e zgjedhura, siç i sheh grupimi.</summary>
/// <param name="Stacks">Muret e plota (të gjitha katet e tyre).</param>
/// <param name="Group">Grupi ku janë të gjitha; null kur asnjë, ose kur janë te disa.</param>
/// <param name="Into">Grupi që zgjerohet nëse grupohen tani; null = grup i ri.</param>
/// <param name="Why">Pse nuk grupohen dot; "" = mund të grupohen.</param>
public sealed record WallPick(IReadOnlyList<WallStack> Stacks, WallGroup? Group, WallGroup? Into, string Why)
{
    public bool Can => Why.Length == 0;
}

/// <summary>
/// Grupi i mureve (Ctrl+G): muret e lidhura që zgjedh përdoruesi armohen bashkë, si kafazi. Muri numërohet i tëri, me të gjitha katet; në plan mjafton
/// të zgjidhet te njëri.
/// </summary>
public sealed partial class PlanEditor
{
    Analysis.Walls.Result? _wallsNow; int _wallsAt = -1;
    /// <summary>Muret e projektit siç armohen: të bashkuara vertikalisht, me takimet dhe grupet.</summary>
    public Analysis.Walls.Result WallsNow { get { if (_wallsNow is null || _wallsAt != S.Version) { _wallsNow = Analysis.Walls.Build(S.Live, S.Rules.For(S.Live.Info), pools: false); _wallsAt = S.Version; } return _wallsNow; } }

    public WallAssembly? AssemblyOf(PlanEl e) => e.Cat == Cat.Wall && WallGroups.StackOf(WallsNow, e.Id) is { } s ? WallsNow.Assemblies.FirstOrDefault(a => a.Id == s.Assembly) : null;

    static IEnumerable<string> IdsOf(IEnumerable<WallStack> l) => l.SelectMany(s => s.Storeys).SelectMany(t => t.Els).Select(e => e.Id).Distinct();
    // muri pa emër në model quhet si në fletën e armimit, jo vetëm "Muri"
    string NameOf(WallStack s) { var e = s.Storeys.SelectMany(t => t.Els).FirstOrDefault(e => Lv.Get(e.Id) is not null) ?? s.Base.El; var n = S.Name(e); return e.Mark.Length == 0 && n == PlanEdit.DefaultName(e) ? s.Mark : n; }
    string NamesOf(IReadOnlyCollection<WallStack> l) => string.Join(", ", l.Take(6).Select(NameOf)) + (l.Count > 6 ? $" dhe {l.Count - 6} të tjera" : "");

    /// <summary>Çfarë bën grupimi me zgjedhjen e tanishme; null kur nuk ka asnjë mur të zgjedhur.</summary>
    public WallPick? PickedWalls()
    {
        var els = Selected.Where(e => e.Cat == Cat.Wall).ToList(); if (els.Count == 0) return null; var st = els.Select(e => WallGroups.StackOf(WallsNow, e.Id)).OfType<WallStack>().Distinct().ToList(); var p = S.Live;
        if (st.Count == 0) return new(st, null, null, "Muret e pishinës armohen te Pishina");
        var gs = st.Select(s => IdsOf(new[] { s }).Select(id => WallGroups.Of(p, id)).FirstOrDefault(g => g is not null)).ToList(); var one = gs[0] is { } g0 && gs.All(g => ReferenceEquals(g, g0)) ? g0 : null; var into = gs.OfType<WallGroup>().Distinct().ToList() is { Count: 1 } l ? l[0] : null;
        if (one is not null) return new(st, one, one, $"Janë tashmë te {one.Name}");
        if (st.Count < 2 && into is null) return new(st, null, null, "Zgjidh edhe një mur tjetër që e takon (Ctrl + klik)");
        // grupi që zgjerohet: lidhja kontrollohet bashkë me muret që ka
        var all = into is null ? st : WallsNow.Stacks.Where(s => IdsOf(new[] { s }).Any(into.Walls.Contains)).Concat(st).Distinct().ToList(); var parts = WallGroups.Parts(p, all).OrderByDescending(x => x.Count).ToList();
        return new(st, null, into, parts.Count == 1 ? "" : $"{NamesOf(parts.Skip(1).SelectMany(x => x).ToList())} nuk {(parts.Skip(1).Sum(x => x.Count) == 1 ? "takon" : "takojnë")} muret e tjera: grupohen vetëm mure të lidhura");
    }

    /// <summary>Muret e zgjedhura bëhen grup, ose hyjnë te grupi i njërit prej tyre.</summary>
    public bool GroupWalls()
    {
        if (PickedWalls() is not { } w) { Message = "Zgjidh muret që do të armohen bashkë"; Changed?.Invoke(); return false; } if (!w.Can) { Message = w.Why; Changed?.Invoke(); return false; }
        string name = w.Into?.Name ?? WallGroups.NameFor(S.Live, WallsNow, w.Stacks); bool ok = GroupDo(IdsOf(w.Stacks).ToList(), new() { Name = name }, w.Into is null ? $"{name}: {(w.Stacks.Count > 4 ? $"{w.Stacks.Count} mure" : NamesOf(w.Stacks))} armohen bashkë" : $"{name}: + {NamesOf(w.Stacks.Where(s => !IdsOf(new[] { s }).Any(w.Into.Walls.Contains)).ToList())}");
        if (ok) { int n = S.Live.WallGroups?.FirstOrDefault(g => g.Name == name) is { } made ? StacksOf(made).Count : w.Stacks.Count; Message = $"{name}: {n} mure armohen bashkë"; Changed?.Invoke(); } return ok;
    }

    public List<WallStack> StacksOf(WallGroup g) => WallsNow.Stacks.Where(s => IdsOf(new[] { s }).Any(g.Walls.Contains)).ToList();

    /// <summary>Grupi i mureve të zgjedhura shpërbëhet; me <paramref name="only"/> dalin vetëm muret e zgjedhura.</summary>
    public bool UngroupWalls(bool only = false)
    {
        var st = Selected.Where(e => e.Cat == Cat.Wall).Select(e => WallGroups.StackOf(WallsNow, e.Id)).OfType<WallStack>().Distinct().ToList(); var gs = st.SelectMany(s => IdsOf(new[] { s })).Select(id => WallGroups.Of(S.Live, id)).OfType<WallGroup>().Distinct().ToList();
        if (gs.Count == 0) { Message = "Muret e zgjedhura nuk janë në grup"; Changed?.Invoke(); return false; }
        if (only)
        {
            // me një mur nuk mbetet grup
            var left = gs.Where(g => StacksOf(g).Except(st).Count() < 2).ToList(); var ids = IdsOf(st).Concat(left.SelectMany(g => g.Walls)).Distinct().ToList();
            bool ok1 = GroupDo(ids, new() { Off = true }, $"{NamesOf(st)}: jashtë {string.Join(", ", gs.Select(g => g.Name))}"); if (ok1) { Message = left.Count > 0 ? $"{left[0].Name} u shpërbë: mbeti me një mur" : $"{NamesOf(st)} doli nga {gs[0].Name}"; Changed?.Invoke(); } return ok1;
        }
        string names = string.Join(", ", gs.Select(g => g.Name)); bool ok = GroupDo(gs.SelectMany(g => g.Walls).Distinct().ToList(), new() { Off = true }, $"{names}: u shpërbë"); if (ok) { Message = $"{names} u shpërbë: muret bashkohen përsëri vetë, sipas takimeve"; Changed?.Invoke(); } return ok;
    }

    public bool RenameGroup(string name, string to)
    {
        to = to.Trim(); if (to.Length == 0 || to == name) return false; if (S.Live.WallGroups?.Any(g => g.Name != name && g.Name.Equals(to, StringComparison.OrdinalIgnoreCase)) == true) { Message = $"Emri {to} është i një grupi tjetër"; Changed?.Invoke(); return false; }
        return GroupDo(new(), new() { Name = name, NewName = to }, $"{name} → {to}");
    }

    bool GroupDo(List<string> ids, WallGroupEdit d, string text) { var keep = Sel.ToList(); bool ok = Apply(new[] { new PlanOp { Kind = PlanKinds.WallGroup, Ids = ids, Group = d, Level = Level.Name, Text = text } }); if (ok && keep.Count > 0) Select(keep); return ok; }

    /// <summary>Muret e këtij kati që i përkasin këtyre mureve të plota.</summary>
    public List<PlanEl> Here(IEnumerable<WallStack> st) { var ids = IdsOf(st).ToHashSet(); return Lv.Els.Where(e => e.Cat == Cat.Wall && ids.Contains(e.Id)).ToList(); }

    /// <summary>Zgjedh në këtë kat gjithë grupin e murit, ose të gjitha muret e lidhura me të.</summary>
    public int SelectWalls(PlanEl e, bool chain)
    {
        if (WallGroups.StackOf(WallsNow, e.Id) is not { } s) return 0; var st = !chain && AssemblyOf(e) is { Group: { } g } ? StacksOf(g) : WallGroups.Chain(S.Live, WallsNow, s); var l = Here(st); if (l.Count > 0) Select(l.Select(x => x.Id).ToList()); return l.Count;
    }
}
