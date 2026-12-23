using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Një rresht i listës majtas në dritaren e komponentëve: kolona (tipi K1) ose muri.</summary>
/// <param name="Group">Grupi ku bën pjesë (KAFAZI 1); bosh për kolonat dhe muret e lirë.</param>
/// <param name="Ref">Shenja për redaktorin (<see cref="RebarEditor.Open"/>); bosh kur elementi nuk redaktohet.</param>
/// <param name="ElementId">Elementi përfaqësues: me të gjenden fletët edhe pasi ndryshon grupimi.</param>
/// <param name="SheetKey">Çelësi i zgjedhjeve me dorë (<see cref="SheetOptions"/>): marka e elementit.</param>
public sealed record ComponentItem(string Kind, string Mark, string Group, string Sub, string Ref, string ElementId, string SheetKey,
                                   Status? Status)
{
    public string Verdict => Status switch { Checks.Status.Ok => "KALON", Checks.Status.Fail => "NUK KALON", Checks.Status.NoRebar => "PA ARMIM", _ => "—" };
}

/// <summary>
/// Të dhënat e dritares së komponentëve (Urimi: "majtas lista, në mes fleta me pamjen dhe prerjet, djathtas paneli i
/// kontrollit; asgjë nuk shkon në CAD pa DESIGN"): lista e elementeve me gjendjen e kontrollit dhe fletët e një elementi,
/// të ndërtuara pikërisht si te VKKOLONA / VKMUR (me zgjedhjet e fletës dhe zhvendosjet me dorë).
/// </summary>
public static class Components
{
    public const string Columns = "kolonat", Walls = "muret";
    public static readonly string[] Kinds = { Columns, Walls };
    public const string Basement = "BAZAMENTI";

    public static string Title(string kind) => kind == Columns ? "Kolonat" : "Muret";
    /// <summary>Lloji i fletës për <see cref="SheetOptions"/>.</summary>
    public static string SheetType(string kind) => kind == Columns ? "K-K" : "K-M";

    /// <summary>Elementet e llojit, me radhën e fletëve.</summary>
    public static List<ComponentItem> List(VkProject p, Urim r, string kind, IReadOnlyList<ElementCheck>? checks = null)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        var res = new List<ComponentItem>();
        if (kind == Columns)
        {
            var stacks = Analysis.Columns.Stacks(p, r);
            foreach (var g in Analysis.Columns.Group(stacks))
            {
                var ids = g.Members.SelectMany(m => m.Storeys).Select(s => s.Col.Id).ToHashSet();
                bool bars = g.Rep.Storeys.Any(s => s.Long.Count > 0);
                string secs = string.Join(", ", g.Rep.Storeys.Select(s => s.Sec.Label).Distinct());
                string where = GridRef.List(g.Members.Select(m => GridRef.Label(p, m.At)));
                string id = g.Rep.Storeys[0].Col.Id;
                res.Add(new ComponentItem(kind, g.Mark, "", $"{secs} · {g.Count} copë · {where}", $"{ColumnDetailer.Kind}:{id}", id, g.Mark,
                                          bars ? Worst(checks, Cat.Column, ids) : Status.NoRebar));
            }
            return res;
        }
        var wr = Analysis.Walls.Build(p, r, pools: false);
        foreach (var a in Order(wr))
            foreach (var s in a.Stacks.OrderBy(x => x.Mark, NaturalComparer.Instance))
            {
                var ids = s.Storeys.SelectMany(t => t.Els).Select(e => e.Id).ToHashSet();
                bool bars = s.Storeys.Any(t => t.Bars.Count > 0);
                string group = a.Kind == WallKind.Core ? a.Mark : a.Stacks.Count > 1 ? a.Mark : "";
                string id = s.Storeys[0].El.Id;
                string sub = $"t={Num.Cm(s.Base.T)} · L={Num.F(s.Lw / 1000, "0.00")} m · {s.Storeys.Count} kate{(s.Where.Length > 0 ? " · " + s.Where : "")}";
                res.Add(new ComponentItem(kind, s.Mark, group, sub, $"{WallDetailer.Kind}:{id}", id, s.Mark,
                                          bars ? Worst(checks, Cat.Wall, ids) : Status.NoRebar));
            }
        var bs = wr.Of(WallKind.Basement).ToList();
        if (bs.Count > 0)
        {
            var ids = bs.SelectMany(s => s.Storeys).SelectMany(t => t.Els).Select(e => e.Id).ToHashSet();
            string id = bs[0].Storeys[0].El.Id;
            res.Add(new ComponentItem(kind, Basement, "", $"fleta tip · {bs.Count} mure", $"{WallDetailer.Kind}:{id}", id, BasementKey,
                                      Worst(checks, Cat.Wall, ids)));
        }
        return res;
    }

    /// <summary>Çelësi i fletës tip të bazamentit (titulli i saj).</summary>
    public const string BasementKey = "MURET E BAZAMENTIT – DETAJI TIP DHE TABELAT";

    /// <summary>
    /// Fletët e elementit (kolona: fleta e tipit; muri: fletët e grupit të tij – prerjet e kafazit dhe pamjet e mureve; bazamenti:
    /// fleta tip), me zgjedhjet me dorë. Numrat e fletëve këtu janë të përkohshëm: DESIGN i numëron të gjitha me radhë.
    /// </summary>
    public static List<Sheet> Sheets(VkProject p, Urim r, string kind, string elementId, SheetOptions? opt, List<string> log)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        opt ??= SheetOptions.Auto;
        var res = new List<Sheet>();
        if (kind == Columns)
        {
            var stacks = Analysis.Columns.Stacks(p, r);
            var groups = Analysis.Columns.Group(stacks).Where(g => g.Rep.Storeys.Any(s => s.Long.Count > 0)).ToList();
            int i = groups.FindIndex(g => g.Members.Any(m => m.Storeys.Any(s => s.Col.Id == elementId)));
            if (i < 0) { log.Add("Kolona nuk ka armim gjatësor – fleta nuk ndërtohet."); return res; }
            var sh = ColumnSheet.Make(p, groups[i], stacks, r, $"K-K-{i + 1:00}", opt);
            opt.Apply(sh);
            res.Add(sh);
            return res;
        }
        var wr = Analysis.Walls.Build(p, r, pools: false);
        var st = wr.Stacks.FirstOrDefault(s => s.Storeys.Any(t => t.Els.Any(e => e.Id == elementId)));
        if (st is null) { log.Add("Muri nuk u gjet."); return res; }
        int no = 1;
        string Next() => $"K-M-{no++:00}";
        if (st.Kind == WallKind.Basement)
        {
            if (WallSheet.Basement(p, wr, r, Next()) is { } b) { opt.Apply(b); res.Add(b); }
            return res;
        }
        var a = wr.Assemblies.FirstOrDefault(x => x.Stacks.Contains(st));
        if (a is null) return res;
        if (a.Stacks.All(s => s.Storeys.All(t => t.Bars.Count == 0))) { log.Add($"Muri {a.Mark}: pa armim."); return res; }
        foreach (var sh in WallSheet.Assembly(p, wr, a, r, Next, opt)) { opt.Apply(sh); res.Add(sh); }
        return res;
    }

    /// <summary>Grupet e mureve me radhën e fletëve K-M (kafazet, pastaj muret sipas markës).</summary>
    static IEnumerable<WallAssembly> Order(Analysis.Walls.Result wr) =>
        wr.Assemblies.Where(a => a.Kind != WallKind.Basement)
                     .OrderBy(a => a.Kind == WallKind.Core ? 0 : 1).ThenBy(a => a.Mark, NaturalComparer.Instance);

    static Status? Worst(IReadOnlyList<ElementCheck>? checks, Cat cat, HashSet<string> ids)
    {
        if (checks is null) return null;
        var mine = checks.Where(c => c.Cat == cat && c.Ids.Any(ids.Contains)).ToList();
        if (mine.Count == 0) return null;
        if (mine.Any(c => c.Status == Status.Fail)) return Status.Fail;
        if (mine.Any(c => c.Status == Status.NoRebar)) return Status.NoRebar;
        return Status.Ok;
    }
}
