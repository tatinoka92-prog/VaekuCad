using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Trau që në Revit është një element mbi disa hapësira. Që të lëvizë vetëm një hapësirë (Urimi), ndahet te kolonat dhe muret që kalon:
/// një tra për çdo hapësirë, në të njëjtin vend, me të njëjtin seksion dhe As,nev.
/// </summary>
public sealed partial class PlanEditor
{
    int _spansAt = -1; string _spansKey = ""; List<(PlanEl E, List<P2> Cuts, List<Element> At)> _spans = new();

    /// <summary>Trarët e zgjedhur që kalojnë mbi një mbështetje: pikat ku ndahen dhe elementet që i mbajnë aty.</summary>
    public List<(PlanEl E, List<P2> Cuts, List<Element> At)> Crossing()
    {
        string key = Level.Id + "|" + string.Join(",", Sel); if (_spansAt == S.Version && _spansKey == key) return _spans;
        _spansAt = S.Version; _spansKey = key; _spans = new();
        foreach (var e in Selected.Where(e => e.Cat == Cat.Beam && e.E.Path is null && e.E.Role.Length == 0))
            if (Cuts(e.E) is { Cuts.Count: > 0 } c) _spans.Add((e, c.Cuts, c.At));
        return _spans;
    }

    (List<P2> Cuts, List<Element> At) Cuts(Element b)
    {
        var at = new List<Element>(); double z = Math.Max(b.P1.Z, b.P2.Z);
        var parts = LineDraw.Parts(S.Live, b.P1.XY, b.P2.XY, b.B, b.H, z, at); var cuts = new List<P2>();
        for (int i = 1; i < parts.Count; i++) if ((parts[i].A - parts[i - 1].B).Len < 1) cuts.Add(R(parts[i].A));
        return (cuts, at);
    }

    /// <summary>"Ndaje te kolonat": çdo hapësirë e trarëve të zgjedhur bëhet tra më vete; në katin tip, në çdo kat të tij.</summary>
    public bool SplitBeams()
    {
        Cancel(); Tool = PlanTool.Select; var all = Crossing(); if (all.Count == 0) { Message = "Trarët e zgjedhur nuk kalojnë mbi asnjë kolonë"; return false; }
        var ops = new List<PlanOp>();
        foreach (var (e, cuts, at) in all)
        {
            var ids = Ids(new[] { e });
            ops.Add(new PlanOp { Kind = PlanKinds.Split, Ids = ids, New = S.NewIds(ids.Count * cuts.Count), Poly = cuts, Level = Level.Name, With = ops.Count > 0,
                Text = $"{S.Name(e.E)} u nda te {string.Join(", ", at.Take(3).Select(S.Name))}: {cuts.Count + 1} trarë" });
        }
        // mbetet i zgjedhur vetëm trari i parë: hapësira tjetër zgjidhet me një klik
        return Do(ops);
    }
}
