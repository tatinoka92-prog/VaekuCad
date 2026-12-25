using Vk.Core.Drawing;
using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Një rresht i filtrit: "Kolona · 40×60 · 8 copë" me elementet e veta.</summary>
public sealed record FilterRow(Cat Cat, string Size, List<string> Ids);

/// <summary>
/// Filtri i zgjedhjes (Urimi: "i selektoj të gjitha, te filteri të ketë elementin, dimensionin etj"): zgjedhja e ndarë sipas elementit
/// dhe përmasave, që të mbahet vetëm ajo që duhet.
/// </summary>
public static class PlanFilter
{
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");

    /// <summary>Përmasat si në planin K-SP: kolona dhe trau b×h, muri t, soleta lloji dhe trashësia.</summary>
    public static string Size(Element e) => e.Cat switch
    {
        Cat.Column when e.Profile is { Kind: ShapeKind.Circle } => $"Ø{Cm(e.B)}",
        Cat.Column or Cat.Beam => $"{Cm(e.B)}×{Cm(e.H)}" + (e.Cat == Cat.Column && e.Profile is not null ? " (formë)" : ""),
        Cat.Wall => $"t = {Cm(e.B)}",
        Cat.Stair => "",
        _ => $"{SlabTypes.Name(PlanSheet.KindOf(e))} h = {Cm(e.B)}",
    };

    public static List<FilterRow> Of(IEnumerable<PlanEl> els) => els.GroupBy(e => (e.Cat, S: Size(e.E))).OrderBy(g => g.Key.Cat).ThenByDescending(g => g.Count()).ThenBy(g => g.Key.S, NaturalComparer.Instance)
        .Select(g => new FilterRow(g.Key.Cat, g.Key.S, g.Select(e => e.Id).ToList())).ToList();
}
