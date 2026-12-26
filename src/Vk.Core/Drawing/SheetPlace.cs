using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Një fletë te lista "Fletët" e dritares: kodi, çfarë mban, formati dhe sa është e mbushur.</summary>
public sealed record SheetCard(string Kind, string Code, string Key, SheetFormat Format, IReadOnlyList<string> Atoms, IReadOnlyList<string> Owners, double Fill, Drawing Content)
{
    public static SheetCard Of(string kind, Sheet s) => new(kind, s.Code, s.Key, s.Format, SheetOptions.Atoms(kind, s), s.Owners.ToList(), SheetFit.Fill(s), s.Content);
    /// <summary>Fletë pothuaj bosh: ia vlen të sillet një element tjetër aty.</summary>
    public bool Low => Fill < 0.40;
}

/// <summary>
/// "Nga fletë tjetër": fletët e një lloji me radhë, dhe prova e një zhvendosjeje – si del fleta me elementin e ri, para se të ruhet gjë.
/// </summary>
public static class SheetPlace
{
    /// <summary>"K-B-07" → "K-B".</summary>
    public static string KindOf(string code) => code.LastIndexOf('-') is > 0 and var i ? code[..i] : code;

    /// <summary>Të gjitha fletët e një prefiksi ("K-B"), siç dalin te eksporti. Projekti duhet të jetë i armuar.</summary>
    public static List<Sheet> All(string kind, VkProject p, Urim r, SheetOptions opt, List<string> log)
    {
        if (SheetKinds.All.FirstOrDefault(k => k.Prefixes.Contains(kind + "-")) is not { } of || !of.In(p, opt)) return new();
        var l = of == SheetKinds.Slabs ? Pipeline.SlabSheets(p, r, log, opt: opt, only: kind) : of.Build(p, r, opt, log);
        return l.Where(s => KindOf(s.Code) == kind).ToList();
    }
    public static List<SheetCard> Cards(string kind, VkProject p, Urim r, SheetOptions opt) => All(kind, p, r, opt, new()).Select(s => SheetCard.Of(kind, s)).ToList();

    /// <summary>Si del fleta me elementet e sjellë: <c>Sheet</c> = fleta e re (null = asnjëri nuk nxë), cilët hynë, cilët jo, dhe sa fletë dalin.</summary>
    public sealed record Trial(string Kind, List<string> Host, List<string> What, Sheet? Sheet, List<string> In, List<string> Out, int Before, int After, string Say) { public bool Fits => Sheet is not null; }

    /// <summary>
    /// Ndërton fletët sikur <paramref name="what"/> të ishin te fleta e <paramref name="host"/>, mbi një kopje të zgjedhjeve. Me
    /// <paramref name="copy"/> elementi mbetet edhe te fleta e vet; fleta e re është e njëjta.
    /// </summary>
    public static Trial Try(string kind, VkProject p, Urim r, SheetOptions opt, IReadOnlyList<string> host, IReadOnlyList<string> what, bool copy = false, IReadOnlyList<SheetCard>? before = null)
    {
        before ??= Cards(kind, p, r, opt); bool Has(IReadOnlyList<string> l, string k) => l.Contains(k, StringComparer.OrdinalIgnoreCase);
        Trial No(string why) => new(kind, host.ToList(), what.ToList(), null, new(), what.ToList(), before.Count, before.Count, why);
        var o = opt.Copy(); if (o.Join(kind, host, what, copy) is { } why) return No(why);
        var after = All(kind, p, r, o, new()); var add = what.Where(w => !Has(host, w)).ToList(); string all = string.Join(", ", add);
        var s = after.Select(x => (S: x, A: SheetOptions.Atoms(kind, x))).Where(x => host.Any(h => Has(x.A, h)) && add.Any(w => Has(x.A, w))).OrderByDescending(x => add.Count(w => Has(x.A, w))).FirstOrDefault();
        if (s.S is null) return No($"{all}: nuk {(add.Count > 1 ? "nxënë" : "nxë")} në këtë fletë, as me formatin më të madh.");
        var on = add.Where(w => after.Any(x => SheetOptions.Atoms(kind, x) is var a && Has(a, w) && host.Any(h => Has(a, h)))).ToList(); var off = add.Except(on).ToList();
        var was = before.FirstOrDefault(c => host.All(h => Has(c.Atoms, h))) ?? before.FirstOrDefault(c => Has(c.Atoms, host[0])); bool grown = was is not null && was.Format.Name != s.S.Format.Name;
        string say = $"{string.Join(", ", on)}: " + (grown ? $"fleta bëhet {s.S.Format.Name} (ishte {was!.Format.Name})" : $"{(on.Count > 1 ? "nxënë" : "nxë")} në {s.S.Format.Name}")
            + (off.Count > 0 ? $"; {string.Join(", ", off)} nuk {(off.Count > 1 ? "nxënë dhe mbeten" : "nxë dhe mbetet")} te fleta e vet" : "") + ".";
        return new(kind, host.ToList(), what.ToList(), s.S, on, off, before.Count, after.Count, say);
    }
}
