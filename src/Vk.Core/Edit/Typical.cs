using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// "Vetëm tipikë" (oponenca): për çdo tip prerjeje të kolonave dhe të trarëve dalin vetëm fletët e përfaqësuesit, ai me më shumë hekur
/// për metër; soletat, themeli, muret dhe pjesa tjetër mbeten të plota. Markat mbeten ato të projektit; fletët rigrupohen, që të dalin
/// sa më pak dhe të mbushura.
/// </summary>
public static class Typical
{
    /// <summary>Përfaqësuesi: marka, tipi ("60x60", "40x60, i vazhduar"), sa copë ka tipi dhe markat e tjera që mbulon.</summary>
    public sealed record Item(string Mark, string Type, int Pieces, IReadOnlyList<string> Also);

    static double Kg(IEnumerable<RebarSet> bars) => bars.Sum(b => Urim.KgPerM(b.Dia) * b.BarLength / 1000 * b.Pieces);

    static List<Item> Pick(IEnumerable<(string Mark, string Type, int Count, double KgM)> all) =>
        all.GroupBy(x => x.Type).Select(g =>
        {
            var rep = g.OrderByDescending(x => Math.Round(x.KgM, 1)).ThenByDescending(x => x.Count).ThenBy(x => x.Mark, NaturalComparer.Instance).First();
            return new Item(rep.Mark, g.Key, g.Sum(x => x.Count), g.Select(x => x.Mark).Where(m => m != rep.Mark).OrderBy(m => m, NaturalComparer.Instance).ToList());
        }).OrderBy(i => i.Mark, NaturalComparer.Instance).ToList();

    /// <summary>Kolonat sipas prerjes nga poshtë lart (reduktimet janë tip më vete), kapitelit, pjerrësisë dhe mbështetjes mbi tra.</summary>
    public static List<Item> Columns(VkProject p, Urim r) =>
        Pick(Analysis.Columns.Group(Analysis.Columns.Stacks(p, r.For(p.Info))).Where(g => g.Rep.Storeys.Any(s => s.Long.Count > 0)).Select(g =>
        {
            var c = g.Rep; var dims = new List<string>();
            foreach (var s in c.Storeys) if (s.Sec.Label is var t && (dims.Count == 0 || dims[^1] != t)) dims.Add(t);
            string type = string.Join(" → ", dims) + (c.Storeys.Any(s => s.Capital is not null) ? ", kapitel" : "") + (c.Inclined ? ", e pjerrët" : "") + (c.OnTransferBeam ? ", mbi tra" : "");
            double m = c.Storeys.Sum(s => s.Height) / 1000;
            return (g.Mark, type, g.Count, m > 0 ? Kg(c.Storeys.SelectMany(s => s.Long.Concat(s.Stirrups).Concat(s.Other))) / m : 0);
        }));

    /// <summary>Trarët sipas prerjeve të hapësirave dhe skemës: një hapësirë, i vazhduar, me konsol, i pjerrët, trau lidhës i themelit.</summary>
    public static List<Item> Beams(VkProject p, Urim r) =>
        Pick(Analysis.Beams.Group(Analysis.Beams.Lines(p)).Select(g =>
        {
            var l = g.Rep;
            string type = string.Join(" / ", l.Spans.Select(s => $"{Num.Cm(s.B)}x{Num.Cm(s.H)}").Distinct().OrderBy(x => x, NaturalComparer.Instance))
                        + (l.Elements.Any(Footings.IsTie) ? ", lidhës" : l.Spans.Count(s => !s.Cantilever) > 1 ? ", i vazhduar" : l.Spans.All(s => s.Cantilever) ? "" : ", një hapësirë")
                        + (l.Spans.Any(s => s.Cantilever) ? ", konsol" : "") + (l.Spans.Any(s => s.Sloped) ? ", i pjerrët" : "") + (l.Planted.Count > 0 ? ", mban kolonë/mur" : "");
            double m = l.Spans.Sum(s => s.L) / 1000;
            return (g.Mark, type, g.Count, m > 0 ? Kg(l.Rebar) / m : 0);
        }));

    static List<Item>? Of(SheetKind k, VkProject p, Urim r) =>
        k == SheetKinds.Columns ? Columns(p, r) : k == SheetKinds.Beams ? Beams(p, r) : null;

    /// <summary>Markat përfaqësuese të këtij lloji fletësh (projekti është armuar); null = lloji del i plotë.</summary>
    public static HashSet<string>? Marks(SheetKind k, VkProject p, Urim r) =>
        Of(k, p, r) is { Count: > 0 } items ? items.Select(i => i.Mark).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;

    /// <summary>Fletët vetëm me përfaqësuesit (K-K ose K-B), të numëruara me radhë.</summary>
    public static List<Sheet> Sheets(SheetKind k, VkProject p, Urim r, SheetOptions opt, List<string> log, ICollection<string> marks) =>
        k == SheetKinds.Columns ? Pipeline.ColumnSheets(p, r, log, 1, opt, marks) : Pipeline.BeamSheets(p, r, log, 1, opt, marks);

    /// <summary>Rreshtat për listën e fletëve, sipas prefiksit (K-K-, K-B-): cilin tip dhe cilat marka mbulon çdo përfaqësues.</summary>
    public static Dictionary<string, List<string>> Notes(VkProject p, Urim r)
    {
        var res = new Dictionary<string, List<string>>();
        foreach (var (k, name) in new[] { (SheetKinds.Columns, "kolona"), (SheetKinds.Beams, "trarë") })
            if (Of(k, p, r) is { Count: > 0 } items)
                res[k.Prefixes[0]] = items.Select(i => $"{i.Mark}: {i.Type} ({i.Pieces} {name})" + (i.Also.Count > 0 ? "; përfaqëson " + string.Join(", ", i.Also) : "")).ToList();
        return res;
    }
}
