using Vk.Core.Checks;

namespace Vk.Core.Rules;

/// <summary>Çfarë bën programi me rregullin.</summary>
public enum RuleHow
{
    /// <summary>Armon sipas tij dhe e kontrollon te çdo element (lista e kontrollit).</summary>
    Checked,
    /// <summary>Armon sipas tij, por nuk e kontrollon më vete te hekuri që vjen nga Revit-i ose me dorë.</summary>
    Applied,
    /// <summary>Programi nuk e sheh: e kontrollon inxhinieri.</summary>
    Manual,
}

/// <summary>Një element që nuk e plotëson rregullin: marka, kati dhe vlera me kufirin.</summary>
public sealed record RuleFail(Cat Cat, string Mark, string Level, string Why);

/// <summary>Si del rregulli në projektin e hapur: sa elemente u panë dhe cilat nuk e plotësojnë.</summary>
public sealed record RuleResult(int Count, IReadOnlyList<RuleFail> Fails)
{
    public static readonly RuleResult None = new(0, Array.Empty<RuleFail>());
}

/// <summary>Një rregull konstruktiv: çfarë kërkon, vlera me rregullat e tanishme, neni dhe vlerat e studios që ndryshohen.</summary>
public sealed class RuleItem
{
    public required string Id { get; init; }
    public required string Group { get; init; }
    public required string Title { get; init; }
    /// <summary>Rregulli me fjalë dhe formulë.</summary>
    public required string Text { get; init; }
    /// <summary>Neni ("EC8 5.4.3.2.2(11)a"); bosh = praktikë e studios.</summary>
    public string Clause { get; init; } = "";
    public RuleHow How { get; init; } = RuleHow.Applied;
    public IReadOnlyList<RuleField> Fields { get; init; } = Array.Empty<RuleField>();
    /// <summary>Vlera me rregullat e dhëna, p.sh. "≤ 17.5 cm"; bosh = vlerat e studios.</summary>
    public Func<Urim, string>? Shown { get; init; }
    /// <summary>Pse vlera e studios del jashtë normës; null = brenda.</summary>
    public Func<Urim, string?>? Bad { get; init; }
    /// <summary>Modelet e bibliotekës që e tregojnë me figurë.</summary>
    public string[] Models { get; init; } = Array.Empty<string>();
    /// <summary>Kategoria dhe fillimi i emrit të kontrolleve që i përkasin këtij rregulli.</summary>
    public Cat? In { get; init; }
    public string[] Checks { get; init; } = Array.Empty<string>();
    /// <summary>Kontroll i drejtpërdrejtë mbi modelin (përmasat), kur lista e kontrollit nuk e ka.</summary>
    public Func<VkProject, Urim, RuleResult>? Model { get; init; }

    public string Value(Urim r) => Shown is not null ? Shown(r) : string.Join(" · ", Fields.Select(f => f.Full(r)));

    /// <summary>Rezultati në projekt nga lista e kontrollit (<paramref name="checks"/>) ose drejt nga modeli.</summary>
    public RuleResult ResultOf(VkProject? p, Urim r, IReadOnlyList<ElementCheck> checks)
    {
        if (p is null) return RuleResult.None;
        if (Model is not null) return Model(p, r.For(p.Info));
        if (Checks.Length == 0) return RuleResult.None;
        int n = 0; var bad = new List<RuleFail>();
        foreach (var e in checks)
        {
            if (In is { } c && e.Cat != c) continue;
            var ls = e.Lines.Where(l => Checks.Any(c => l.Name.StartsWith(c, StringComparison.Ordinal))).ToList();
            if (ls.Count == 0) continue;
            n++;
            if (ls.FirstOrDefault(l => !l.Ok) is { } f) bad.Add(new RuleFail(e.Cat, e.Mark, e.Level, f.Limit.Length > 0 ? $"{f.Value} ({f.Limit})" : f.Value));
        }
        return new RuleResult(n, bad);
    }
}

/// <summary>
/// Libri i rregullave konstruktive: çdo rregull i EC2/EC8 dhe i studios që përdor programi, me vlerën e tanishme, nenin, a e zbaton
/// apo e kontrollon programi, dhe vlerat e studios që ndryshohen. Vlerat dalin nga të njëjtat funksione me të cilat armon programi.
/// </summary>
public static partial class RuleBook
{
    public const string General = "Materialet dhe klasa", Bars = "Hekurat", Columns = "Kolonat", Beams = "Trarët", Walls = "Muret",
                        Slabs = "Soletat", Joists = "Soletat me traveta", Found = "Themelet", Piles = "Pilotat dhe kokat",
                        Others = "Shkallët, rampat, pishinat", SheetsG = "Fletët";

    static readonly Lazy<IReadOnlyList<RuleItem>> _all = new(() => Build().ToList());
    public static IReadOnlyList<RuleItem> All => _all.Value;
    public static IEnumerable<string> Groups => All.Select(x => x.Group).Distinct();
    public static RuleItem? Find(string id) => All.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    /// <summary>Të gjitha vlerat që ndryshohen, secila një herë.</summary>
    public static IEnumerable<RuleField> Fields => All.SelectMany(x => x.Fields).GroupBy(f => f.Key).Select(g => g.First());

    public static string HowText(RuleHow h) => h switch
    {
        RuleHow.Checked => "programi e zbaton dhe e kontrollon",
        RuleHow.Applied => "programi e zbaton",
        _ => "kontrolloje vetë",
    };

    static string Cm(double mm) => Num.F(mm / 10, "0.#") + " cm";
    static string Pc(double x) => Num.F(100 * x, "0.##") + "%";
    static bool Dch(Urim r) => r.Class == Ductility.DCH;
    static string? If(bool bad, string why) => bad ? why : null;
    static string Name(Element e) => e.Mark.Length > 0 ? e.Mark : e.Type.Length > 0 ? e.Type : e.Id;

    static RuleResult Look(IEnumerable<Element> list, Func<Element, string?> bad)
    {
        int n = 0; var res = new List<RuleFail>();
        foreach (var e in list) { n++; if (bad(e) is { } why) res.Add(new RuleFail(e.Cat, Name(e), "", why)); }
        return new RuleResult(n, res.Distinct().ToList());
    }

    static (string, string?)[] Concretes => new[] { ("nga projekti", (string?)null) }
        .Concat(new[] { "C16/20", "C20/25", "C25/30", "C30/37", "C35/45", "C40/50", "C45/55", "C50/60" }.Select(c => (c, (string?)c))).ToArray();
}
