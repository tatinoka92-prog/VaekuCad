using System.Text.RegularExpressions;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Klasa e betonit e çdo elementi: ajo e materialit të tij te modeli (Revit, MIDAS, plani), përndryshe ajo e projektit. Kur rregullat japin një klasë
/// (RG-02), ajo vlen për gjithë projektin. Analiza, armimi, kontrolli dhe shënimet e fletëve e marrin të gjitha këtej.
/// </summary>
public static class ConcreteClass
{
    static readonly Regex Rx = new(@"C\s?(\d{2,3})\s?/\s?(\d{2,3})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>"Beton C 35/45 – trarë" → "C35/45"; null kur emri i materialit nuk ka klasë.</summary>
    public static string? In(string? material) => material is not { Length: > 0 } ? null : Seen.GetOrAdd(material, s => Rx.Match(s) is { Success: true } m ? $"C{m.Groups[1].Value}/{m.Groups[2].Value}" : null);
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string?> Seen = new();

    /// <summary>I jep elementit klasën e re; emri i materialit mbetet: "Beton C30/37 armuar" → "Beton C35/45 armuar".</summary>
    public static void Set(Element e, string cls) => e.Material = In(e.Material) is null ? cls : Rx.Replace(e.Material, cls, 1);

    public static string Of(ProjectInfo info, Element? e) => info.OneConcrete || e is null ? info.Concrete : In(e.Material) ?? info.Concrete;

    /// <summary>Klasa e elementit vetëm kur ndryshon nga ajo e projektit, përndryshe bosh (për tipat dhe markat).</summary>
    public static string Own(ProjectInfo info, Element e) => Of(info, e) is var c && c == info.Concrete ? "" : c;
    public static string Own(ProjectInfo info, IEnumerable<Element> els) => string.Concat(els.Select(e => Own(info, e)).Distinct());

    /// <summary>A ka projekti elemente me klasë tjetër nga ajo e projektit.</summary>
    public static bool Mixed(VkProject p) => !p.Info.OneConcrete && p.Elements.Any(e => Of(p.Info, e) != p.Info.Concrete);

    /// <summary>
    /// Për shënimet e fletës: "C30/37", ose kur elementet kanë klasa të ndryshme "C30/37 (K1, K4), C35/45 (K2, K3)"; markat e shumta shkurtohen "C35/45 (të tjerat)".
    /// </summary>
    public static string Text(ProjectInfo info, IEnumerable<(string Mark, Element E)> of)
    {
        var g = of.Select(x => (x.Mark, C: Of(info, x.E))).Distinct().GroupBy(x => x.C).OrderBy(x => Eurocode.Fck(x.Key)).ToList();
        if (g.Count == 0) return info.Concrete; if (g.Count == 1) return g[0].Key;
        string? rest = g.Max(x => x.Count()) > 6 ? g.MaxBy(x => x.Count())!.Key : null;
        return string.Join(", ", g.OrderBy(x => x.Key == rest).Select(x => $"{x.Key} ({(x.Key == rest ? "të tjerat" : string.Join(", ", x.Select(y => y.Mark).Distinct().OrderBy(y => y, NaturalComparer.Instance)))})"));
    }

    static readonly (Cat Cat, string All, string Others, string Some)[] Names = { (Cat.Foundation, "themelet", "themelet e tjera", "themele"), (Cat.Column, "kolonat", "kolonat e tjera", "kolona"), (Cat.Wall, "muret", "muret e tjera", "mure"),
        (Cat.Beam, "trarët", "trarët e tjerë", "trarë"), (Cat.Slab, "soletat", "soletat e tjera", "soleta"), (Cat.Stair, "shkallët", "shkallët e tjera", "krahë shkalle") };

    /// <summary>
    /// Klasat e betonit me elementet ku përdoren, nga më e ulëta: C30/37 → "soletat, kolonat e tjera", C35/45 → "trarët, kolonat K3, K7".
    /// Kur një lloj elementi ka disa klasa, më e shpeshta merr "të tjerat" dhe të tjerat shkruhen me marka.
    /// </summary>
    /// <param name="mark">Marka me të cilën duket elementi te fleta; pa të, ajo e modelit.</param>
    public static List<(string Class, string What)> Kinds(ProjectInfo info, IEnumerable<Element> of, Func<Element, string>? mark = null)
    {
        var res = new List<(string C, string W)>(); var els = of.ToList();
        foreach (var (cat, all, rest, some) in Names)
        {
            var g = els.Where(e => e.Cat == cat).GroupBy(e => Of(info, e)).OrderByDescending(x => x.Count()).ThenBy(x => Eurocode.Fck(x.Key)).ToList(); if (g.Count == 0) continue;
            if (g.Count == 1) { res.Add((g[0].Key, all)); continue; }
            res.Add((g[0].Key, rest));
            foreach (var x in g.Skip(1))
            {
                // e njëjta markë me dy klasa (kolona me klasë tjetër vetëm te katet e poshtme): "K5 (pjesërisht)"
                var name = mark ?? (e => e.Mark); var both = g.Where(o => o != x).SelectMany(o => o.Select(name)).ToHashSet();
                var m = x.Select(name).Where(q => q.Length > 0).Distinct().OrderBy(q => q, NaturalComparer.Instance).Select(q => both.Contains(q) ? q + " (pjesërisht)" : q).ToList();
                res.Add((x.Key, m.Count is > 0 and <= 8 ? $"{all} {string.Join(", ", m)}" : $"{x.Count()} {some}"));
            }
        }
        return res.GroupBy(x => x.C).OrderBy(g => Eurocode.Fck(g.Key)).Select(g => (g.Key, string.Join(", ", g.Select(x => x.W)))).ToList();
    }

    /// <summary>Një rresht për shënimet: "C30/37", ose "C30/37 te soletat, muret; C35/45 te trarët".</summary>
    public static string KindText(ProjectInfo info, IEnumerable<Element> of, Func<Element, string>? mark = null) { var k = Kinds(info, of, mark); return k.Count == 0 ? info.Concrete : k.Count == 1 ? k[0].Class : string.Join("; ", k.Select(x => $"{x.Class} te {x.What}")); }

    /// <summary>Klasat e gjithë projektit, për shiritat dhe shënimet e përgjithshme: "C30/37" ose "C30/37 / C35/45".</summary>
    public static string All(VkProject p) => Join(p.Info, p.Elements.Where(e => e.Cat != Cat.Other).Select(e => Own(p.Info, e)));

    /// <summary>Klasat e disa projektimeve ("" = ajo e projektit): "C30/37" ose "C30/37 / C35/45".</summary>
    public static string Join(ProjectInfo info, IEnumerable<string> cls) => string.Join(" / ", cls.Select(c => c.Length > 0 ? c : info.Concrete).DefaultIfEmpty(info.Concrete).Distinct().OrderBy(Eurocode.Fck));

    public static string Text(ProjectInfo info, IEnumerable<Element> of) => string.Join(" / ", of.Select(e => Of(info, e)).DefaultIfEmpty(info.Concrete).Distinct().OrderBy(Eurocode.Fck));
}
