using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Një lloj fletësh: emri, prefikset e kodeve (një, ose dy si radieri + soletat), ikona, a ka projekti elemente të tilla dhe
/// ndërtimi i fletëve.
/// </summary>
public sealed record SheetKind(string Name, string[] Prefixes, string Icon, Func<VkProject, bool> Has,
                               Func<VkProject, Urim, SheetOptions, List<string>, List<Sheet>> Build)
{
    /// <summary>"K-K" ose "K-TH, K-S".</summary>
    public string Codes => string.Join(", ", Prefixes.Select(p => p.TrimEnd('-')));
    /// <summary>Çfarë duhet te planet përveç modelit (gropa); null = mjafton modeli.</summary>
    public Func<SheetOptions, bool>? Needs { get; init; }
    /// <summary>A del ndonjë fletë e këtij lloji nga projekti me këto rregullime.</summary>
    public bool In(VkProject p, SheetOptions opt) => Has(p) && Needs?.Invoke(opt) != false;
}

/// <summary>
/// Të gjitha llojet e fletëve, në rendin e rreshtave në model space. VAEKU struct i ndërton këtu dhe i dërgon te AutoCAD-i
/// (si paketë) ose i shkruan në DWG / DXF / PDF; pluginu ndërton të njëjtat fletë me komandat e veta.
/// </summary>
public static class SheetKinds
{
    public static readonly SheetKind Columns = new("Kolonat", new[] { "K-K-" }, "column",
        p => p.Of(Cat.Column).Any(), (p, r, o, l) => Pipeline.ColumnSheets(p, r, l, 1, o));
    public static readonly SheetKind Walls = new("Muret", new[] { "K-M-" }, "wall",
        p => p.Of(Cat.Wall).Any(), (p, r, o, l) => Pipeline.WallSheets(p, r, l, 1, o));
    public static readonly SheetKind Beams = new("Trarët", new[] { "K-B-" }, "beam",
        p => p.Of(Cat.Beam).Any(), (p, r, o, l) => Pipeline.BeamSheets(p, r, l, opt: o));
    public static readonly SheetKind Plans = new("Planet e strukturave", new[] { "K-SP-" }, "plan",
        p => p.Levels.Count > 0, (p, r, o, l) => Pipeline.PlanSheets(p, r, l, opt: o));
    public static readonly SheetKind SettingOut = new("Plani i piketimit", new[] { "K-KP-" }, "plan",
        p => p.Levels.Count > 0, (p, r, o, l) => Pipeline.SettingOutSheets(p, r, l, opt: o));
    public static readonly SheetKind Digs = new("Gërmimi", new[] { "K-GR-" }, "plan",
        p => p.Levels.Count > 0, (p, r, o, l) => Pipeline.DigSheets(p, r, l, opt: o)) { Needs = o => o.Plan?.Digs.Count > 0 };
    public static readonly SheetKind Sections = new("Prerjet e objektit", new[] { "K-PO-" }, "cut",
        p => p.Levels.Count > 0, (p, r, o, l) => Pipeline.SectionSheets(p, r, l, opt: o)) { Needs = o => o.Plan?.Cuts.Any(c => c.Pages.Count > 0) == true };
    public static readonly SheetKind Slabs = new("Soletat dhe themelet", new[] { "K-TH-", "K-S-" }, "slab",
        p => p.Of(Cat.Slab).Any() || p.Of(Cat.Foundation).Any(), (p, r, o, l) => Pipeline.SlabSheets(p, r, l, opt: o));
    public static readonly SheetKind Stairs = new("Shkallët", new[] { "K-SH-" }, "stair",
        p => p.Of(Cat.Stair).Any(), (p, r, o, l) => Pipeline.StairSheets(p, r, l, opt: o));
    public static readonly SheetKind Ramps = new("Rampat", new[] { "K-RA-" }, "ramp",
        p => p.Elements.Any(RampDesign.IsRamp), (p, r, o, l) => Pipeline.RampSheets(p, r, l, opt: o));
    public static readonly SheetKind Pools = new("Pishinat", new[] { "K-PI-" }, "pool",
        p => p.Elements.Any(PoolDesign.IsPoolSlab), (p, r, o, l) => Pipeline.PoolSheets(p, r, l, opt: o));
    public static readonly SheetKind Joists = new("Soletat me traveta", new[] { "K-ST-" }, "joist",
        p => p.Of(Cat.Slab).Any() || p.Of(Cat.Beam).Any(), (p, r, o, l) => Pipeline.JoistSheets(p, r, l, opt: o));

    /// <summary>Fletët me detaje nga biblioteka: vetëm kur përdoruesi ka shtuar faqe.</summary>
    public static readonly SheetKind Details = new("Detajet konstruktive", new[] { "K-D-" }, "detail",
        p => true, (p, r, o, l) => Pipeline.DetailSheets(p, r, l, opt: o)) { Needs = o => o.Pages.Any(x => !x.IsDig) };

    /// <summary>Hekuri i projektit dhe plani i prerjes: nga të gjitha elementet, prandaj vjen i fundit.</summary>
    public static readonly SheetKind Cutting = new("Hekuri dhe prerja", new[] { "K-PR-" }, "cut",
        p => p.Elements.Count > 0, (p, r, o, l) => Pipeline.CuttingSheets(p, r, l, out _, 1, o));

    /// <summary>
    /// Emri i propozuar i skedarit: objekti, çka ka brenda dhe data ("Vila_A_K-SP_K-KP_20261230"), që dy objekte në të njëjtën dosje të mos
    /// ngatërrohen. Shenjat që Windows nuk i pranon hiqen; pa emër objekti mbetet "VAEKU".
    /// </summary>
    public static string FileName(string? project, string what, DateTime day)
    {
        var name = string.Join("_", new string((project ?? "").Select(c => char.IsLetterOrDigit(c) || c is '-' or '.' ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', '-', '_');
        if (name.Length > 40) name = name[..40].TrimEnd('.', '-', '_'); return $"{(name.Length > 0 ? name : "VAEKU")}_{what}_{day:yyyyMMdd}";
    }

    /// <summary>Pjesa e mesit e emrit: kodet e fletëve ("K-SP_K-KP"); shumë lloje bashkë = "PROJEKTI".</summary>
    public static string Codes(IReadOnlyList<SheetKind> kinds) => kinds.Count is > 0 and <= 4 ? string.Join("_", kinds.SelectMany(k => k.Prefixes).Select(x => x.TrimEnd('-'))) : "PROJEKTI";

    public static readonly SheetKind[] All = { Columns, Walls, Beams, Plans, SettingOut, Digs, Sections, Slabs, Stairs, Ramps, Pools, Joists, Details, Cutting };

    /// <summary>Emri i shkurtër i çdo prefiksi, për "Optimizo fletët": trarët, muret …</summary>
    public static string NameOf(string prefix) => prefix switch
    {
        "K-K" => "kolonat", "K-M" => "muret", "K-B" => "trarët", "K-SP" => "planet e strukturave", "K-KP" => "piketimi", "K-GR" => "gërmimi", "K-PO" => "prerjet e objektit", "K-TH" => "themelet", "K-S" => "soletat",
        "K-SH" => "shkallët", "K-RA" => "rampat", "K-PI" => "pishinat", "K-ST" => "travetat", "K-D" => "detajet", "K-PR" => "hekuri dhe prerja", _ => prefix,
    };
    /// <summary>Prefiksat e llojeve që ka projekti (K-K, K-M …), me radhën e fletëve.</summary>
    public static List<string> PrefixesIn(VkProject p, SheetOptions opt) => All.Where(k => k.In(p, opt)).SelectMany(k => k.Prefixes).Select(x => x.TrimEnd('-')).ToList();

    /// <summary>
    /// Si do të dilnin fletët e një prefiksi në formatin <paramref name="target"/> ("Shiko si dalin"): ndërtohen vërtet, por asgjë nuk
    /// ruhet. Projekti duhet të jetë i armuar. Null = lloji nuk ka fletë.
    /// </summary>
    public static FitReport? Preview(string prefix, VkProject p, Urim r, SheetOptions opt, string target)
    {
        var o = opt.NoFit(); o.SetFit(prefix, target); FitReport? rep = null; o.OnFit = x => rep = x; var log = new List<string>();
        if (All.FirstOrDefault(k => k.Prefixes.Contains(prefix + "-")) is not { } kind || !kind.In(p, o)) return null;
        if (kind == Slabs) Pipeline.SlabSheets(p, r, log, opt: o, only: prefix); else kind.Build(p, r, o, log);
        return rep;
    }

    /// <summary>Fletët që prodhon një skedë e dritares së armimit (soletat: K-S dhe K-ST).</summary>
    public static SheetKind[] Of(string component) => component == Components.Plan ? new[] { Plans, SettingOut, Digs, Sections } : component == Components.Details ? new[] { Details } : ComponentKinds.Get(component).Sheets;

    /// <summary>
    /// Paketat e llojit, një për çdo prefiks: radieri K-TH- dhe soletat K-S- ndajnë rreshtin, soletat nisin pas radierit (si te
    /// VKSOLETE). <paramref name="only"/> = vetëm fletët e këtyre markave; <paramref name="typical"/> = te kolonat dhe trarët vetëm
    /// përfaqësuesit (<see cref="Typical"/>). Projekti armohet para ndërtimit.
    /// </summary>
    public static List<SheetPack> Packs(SheetKind k, VkProject p, Urim r, SheetOptions opt, ManualFile manual, ICollection<string>? only,
                                        List<string> log, Action<string, Exception>? failed = null, bool typical = false)
    {
        var packs = new List<SheetPack>();
        if (!k.In(p, opt)) return packs;
        Pipeline.Detail(p, r, log, manual);
        var typ = typical && only is null ? Typical.Marks(k, p, r) : null;
        var sheets = typ is null ? k.Build(p, r, opt, log) : Typical.Sheets(k, p, r, opt, log, typ);
        double x0 = 0;
        foreach (var pre in k.Prefixes)
        {
            var part = sheets.Where(s => s.Code.StartsWith(pre, StringComparison.OrdinalIgnoreCase)).ToList();
            if (part.Count == 0) continue;
            var pk = SheetPack.Make(part, pre, p.Info, SheetRows.Of(pre), x0, only, failed);
            if (pk.Sheets.Count > 0 || pk.Errors.Count > 0) packs.Add(pk);
            x0 += part.Sum(s => s.Format.W + SheetRows.Gap);
        }
        return packs;
    }
}
