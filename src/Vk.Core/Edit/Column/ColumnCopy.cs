using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Kolonat e një tipi tjetër me të njëjtin seksion te katet e zgjedhura, ku mund të vihet armimi i kolonës së hapur.</summary>
public sealed record ColumnTarget(IReadOnlyList<string> Axes, string Mark, string Section, bool Hand);

/// <summary>"Kopjo armimin te…" i kolonave: armimi i katit të hapur (ose i kateve të zgjedhura) vihet te kolona të tjera.</summary>
public static class ColumnCopy
{
    /// <summary>
    /// Armimi i plotë i një kati siç është te modeli i armuar (i programit ose me dorë), si specifikim për një kolonë tjetër. Këmba, maja,
    /// mbivendosja e programit dhe seksioni i takojnë çdo kolone vetë; forma e stafave shkruhet vetëm kur është zgjedhur me dorë (për të njëjtat
    /// shufra programi vë vetë të njëjtat stafa).
    /// </summary>
    internal static ManualSpec Spec(VkProject p, Urim r, ColumnStack s, Storey st)
    {
        var own = p.Manual.For(Columns.BaseMark(st.Col.Mark), s.Where, st.BaseName); var v = EditSession.StoreyValues(p, r, st.Col.Id, ColumnPanel.Build(p, r, st.Col.Id, own, new List<ElementCheck>()));
        foreach (var k in new[] { "mbivendosja", "te themeli", "te maja", "seksioni", "forma", "këmbë b", "këmbë h" }) v.Remove(k); var sp = EditSession.ToSpec(v, st.BaseName) ?? new ManualSpec { Level = st.BaseName }; if (own is null) return sp;
        if (own.Long.Length > 0) sp.Long = own.Long; if (own.Ties.Length > 0) sp.Ties = own.Ties; if (own.LegsB > 0) sp.LegsB = own.LegsB; if (own.LegsH > 0) sp.LegsH = own.LegsH; sp.LapDia = own.LapDia;
        sp.Bars = own.Bars; sp.Hoops = own.Hoops; sp.ZoneBot = own.ZoneBot; sp.ZoneTop = own.ZoneTop; return sp;
    }
    public static IReadOnlyList<string> Axes(IEnumerable<KeyValuePair<string, string>> values) => values.FirstOrDefault(k => k.Key == EditSession.CopyKey).Value is { } s ? s.Split('|', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
}

public sealed partial class ColumnBench
{
    /// <summary>Kolonat e tjera (akset) që marrin këtë armim kur ruhet.</summary>
    public IReadOnlyList<string> Also => ColumnCopy.Axes(Values);
    readonly IReadOnlyList<string> _typeAxes; readonly VkProject _live; List<ColumnGroup>? _rest; readonly Dictionary<string, BeamTry> _tries = new(); int _triesFor = -1;
    /// <summary>Tipet siç i tregon lista: ndryshimet e paruajtura nuk i kanë ndryshuar ende shenjat.</summary>
    List<ColumnGroup> Rest() => _rest ??= Columns.Group(Columns.Stacks(_live, _r));
    List<Storey> Scoped => S.Storeys.Where((_, i) => InScope(i)).ToList();

    /// <summary>Tipet e tjera ku ky armim hyn: i njëjti seksion te çdo kat i zgjedhur, pa hekur nga Revit. <c>Others</c> = sa kolona të tjera nuk e marrin dot.</summary>
    public (List<ColumnTarget> Fit, int Others) Targets()
    {
        var res = new List<ColumnTarget>(); int others = 0; var mine = WholeType && _typeAxes.Count > 0 ? _typeAxes.ToHashSet() : new HashSet<string>(); mine.Add(S.Where); var need = Scoped;
        foreach (var g in Rest())
        {
            var cand = g.Members.Where(m => !mine.Contains(m.Where)).ToList(); var fit = cand.Where(Fits).ToList(); others += cand.Count - fit.Count; if (fit.Count == 0) continue;
            res.Add(new ColumnTarget(fit.Select(m => m.Where).ToList(), g.Mark, St.Sec.Label, fit.Any(m => need.Any(t => P.Manual.For(Columns.BaseMark(m.Storeys[0].Col.Mark), m.Where, t.BaseName) is not null))));
        }
        return (res.OrderBy(t => t.Mark, NaturalComparer.Instance).ToList(), others);
        bool Fits(ColumnStack m) => (Scope != EditSession.ColAll || m.Storeys.Count == S.Storeys.Count) && need.All(t => m.Storeys.FirstOrDefault(x => x.BaseName == t.BaseName) is { } o && ColumnDetailer.SameSection(o, t)) && m.Storeys.SelectMany(x => x.Long.Concat(x.Stirrups)).All(x => x.Origin is "auto" or "dore");
    }

    /// <summary>Kontrolli i kolonave <paramref name="t"/> me këtë armim, te katet e zgjedhura; projekti i hapur mbetet siç është.</summary>
    public BeamTry TryOn(ColumnTarget t)
    {
        if (_triesFor != Version) { _tries.Clear(); _triesFor = Version; } string key = string.Join("|", t.Axes); if (_tries.TryGetValue(key, out var had)) return had;
        var p = RebarEditor.Clone(P, chosen: true); EditSession.CopyTo(p.Manual, P, _r, t.Axes, Scoped.Select(x => ColumnCopy.Spec(P, _r, S, x)).ToList()); ColumnDetailer.Run(p, _r, new List<string>(), p.Manual);
        var names = Scoped.Select(x => x.BaseName).ToHashSet(); var ids = Columns.Stacks(p, _r).Where(s => t.Axes.Contains(s.Where)).SelectMany(s => s.Storeys).Where(x => names.Contains(x.BaseName)).Select(x => x.Col.Id).ToHashSet();
        var ck = Checker.Run(p, _r, Cat.Column, ids); var bad = ck.SelectMany(c => c.Lines).Where(l => !l.Ok).ToList();
        return _tries[key] = new BeamTry(ck.Any(c => c.Status == Status.Fail) ? Status.Fail : ck.Count == 0 || ck.Any(c => c.Status == Status.NoRebar) ? Status.NoRebar : Status.Ok, bad.Count > 0 ? $"{bad[0].Name}: {bad[0].Value}{(bad[0].Limit.Length > 0 ? $" ({bad[0].Limit})" : "")}" : "", bad.Count);
    }

    /// <summary>Zgjedh kolonat që marrin këtë armim kur ruhet; asnjë = kopjimi hiqet. Zbrapset si çdo ndryshim.</summary>
    public void CopyTo(IEnumerable<ColumnTarget> to)
    {
        if (Locked.Length > 0) { Message = Locked; Touch(); return; } var l = to.ToList(); var v = new Dictionary<string, string>(Values); var axes = l.SelectMany(t => t.Axes).Distinct().ToList(); if (axes.Count == 0) v.Remove(EditSession.CopyKey); else v[EditSession.CopyKey] = string.Join("|", axes);
        Message = axes.Count == 0 ? "Kopjimi te kolonat e tjera u hoq" : $"Armimi i {Mark} kopjohet te {string.Join(", ", l.Take(6).Select(t => t.Mark))}{(l.Count > 6 ? "…" : "")} ({axes.Count} {(axes.Count == 1 ? "kolonë" : "kolona")}) me \"Ruaj ndryshimet\""; Commit(v, null);
    }
}
