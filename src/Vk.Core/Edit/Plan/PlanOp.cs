using System.Text.Json;
using System.Text.Json.Serialization;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Llojet e ndryshimeve në planin e strukturave.</summary>
public static class PlanKinds
{
    public const string Move = "lëviz", Copy = "kopjo", Stretch = "shtrij", Rotate = "rrotullo", Delete = "fshi", Section = "seksioni",
        Slab = "soleta", AddColumn = "+kolonë", AddBeam = "+tra", AddWall = "+mur", AddSlab = "+soletë", Hole = "+çarje", HoleMove = "çarja", HoleDelete = "-çarje",
        Vertex = "kulmi", Edge = "brinja", Outline = "kontura", Joists = "travetat", Levels = "katet", CopyTo = "kopjo në kate", Height = "lartësia", Split = "ndaj",
        Opening = "+hapje", OpeningEdit = "hapja", OpeningDelete = "-hapje", AddStair = "+shkallë", Stair = "shkalla",
        Grids = "akset", Materials = "materialet", Loads = "ngarkesat", Midas = "modeli analitik", Towers = "kullat", TowerCopy = "+kullë", TowerEdit = "kulla", TowerDelete = "-kullë",
        AddEls = "+elemente", Mirror = "pasqyro", WallGroup = "grup muresh";
}

/// <summary>
/// Vargu: <see cref="N"/> vende me hapin e kopjes (Dx, Dy), bashkë me origjinalin, dhe <see cref="M"/> rreshta me hapin e dytë. Në rreth hapi
/// është këndi i kopjes rreth pikës bazë.
/// </summary>
public sealed class ArraySpec
{
    public int N { get; set; } = 2;
    public int M { get; set; } = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Dx2 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Dy2 { get; set; }
}

/// <summary>Grupi i mureve: <see cref="PlanOp.Ids"/> hyjnë te grupi <see cref="Name"/> (i ri kur nuk ka të tillë) dhe dalin nga çdo grup tjetër.</summary>
public sealed class WallGroupEdit
{
    public string Name { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? NewName { get; set; }
    /// <summary>Muret dalin nga grupi; pa mure shpërbëhet i gjithë grupi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Off { get; set; }
}

/// <summary>Ndryshimet e konturës së soletës: brinja bëhet hark ose drejtohet, harku në kulm, kulm i ri, kulmi hiqet.</summary>
public static class ContourOps
{
    public const string Arc = "hark", Line = "drejt", Corner = "hark në kulm", Insert = "+kulm", Remove = "-kulm";
    /// <summary>Themeli i veçuar me përmasa të reja: qendra = Base, këndi (gradë) = R, përmasat = Dx × Dy.</summary>
    public const string Size = "përmasat";
    /// <summary>E gjithë kontura e re (Poly): soleta ndjek murin që zuri vendin e traut.</summary>
    public const string Whole = "e re";
}

/// <summary>
/// Një ndryshim i planit (dritarja "Plani i strukturave"). Ndryshimet ruhen si listë te vk_plani.json, pranë vk_cad.json, dhe zbatohen
/// me radhë mbi modelin e ardhur nga Revit/MIDAS: burimi nuk preket, secili ndryshim kthehet më vete dhe eksporti i ri nga Revit nuk i
/// humb. Gjatësitë në mm.
/// </summary>
public sealed class PlanOp
{
    public string Kind { get; set; } = "";
    /// <summary>Elementet që ndryshohen (te kolona: të gjitha katet e saj, ose vetëm një).</summary>
    public List<string> Ids { get; set; } = new();
    /// <summary>Elementet e reja (kopjo, +kolonë, +tra …): id-ja e re për çdo element; te kopja në rendin e <see cref="Ids"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? New { get; set; }
    /// <summary>Vjen bashkë me ndryshimin para tij (shkalla në çdo kat, vija që u bë disa mure): një rresht i listës, një ↶.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool With { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Dx { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Dy { get; set; }
    /// <summary>Rrotullimi (gradë, kundër orës).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Angle { get; set; }
    /// <summary>Pika bazë: qendra e rrotullimit; te hapja dhe te kulmi/brinja: pika me të cilën gjendet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public P2? Base { get; set; }
    /// <summary>Shtrirja: 1 = skaji P1, 2 = skaji P2 i trarit ose murit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int End { get; set; }
    /// <summary>Përmasat e reja: kolona dhe trau B × H, muri dhe soleta trashësia B; 0 = pa ndryshim.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double B { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double H { get; set; }
    /// <summary>Zmadhimi i seksionit: pika e kapjes që nuk lëviz (0…8, 4 = qendra; shih <see cref="PlanEl.Grips"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Anchor { get; set; }
    /// <summary>Trarët pingul me lëvizjen e kolonës: e ndjekin kolonën (true) ose mbeten në aks me jashtëqendërsi (false); te akset: elementet ndjekin aksin.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Follow { get; set; }
    /// <summary>False: lëviz vetëm elementi, asgjë nuk e ndjek (soletat, trarët mbi të).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Alone { get; set; }
    /// <summary>Tipi i ri i soletës ose i elementit të shtuar ("TRAVET 30", "Soletë 20").</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Type { get; set; }
    /// <summary>Travetat e soletës (lloji "soleta"); null = sipas rregullave.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JoistSpec? Joist { get; set; }
    /// <summary>Konturi i soletës ose i hapjes së re, në plan; +tra dhe +mur: dy pika për të gjitha katet, ose dy pika për çdo element të ri.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<P2>? Poly { get; set; }
    /// <summary>Elementet e reja: një çift kuotash (poshtë, lart) për çdo id te <see cref="New"/>; trari dhe soleta: kuota e sipërme.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double[]>? Z { get; set; }
    /// <summary>+kolonë: kontura e seksionit në boshtet e saj (origjina = <see cref="Poly"/>[0]); +mur: boshti me hark në plan. Null = drejtkëndësh, rreth ose vijë e drejtë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<P2>? Shape { get; set; }
    /// <summary>Ndryshimi "katet": çfarë ndryshon te çdo kat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<LevelEdit>? Levels { get; set; }
    /// <summary>Ndryshimi "akset": akset e reja, të zhvendosura, të riemërtuara ose të hequra; <see cref="Follow"/> = elementet i ndjekin.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<GridEdit>? Grids { get; set; }
    /// <summary>Ndryshimi "ngarkesat": ngarkesat e reja (<see cref="New"/>) dhe të ndryshuara, të plota; <see cref="Ids"/> = ato që hiqen.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Analysis.LoadItem>? Loads { get; set; }
    /// <summary>Ndryshimi "modeli analitik": çfarë lihet jashtë MIDAS-it ose kthehet, dhe cilat vërejtje pranohen.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Analysis.MidasChoice? Midas { get; set; }
    /// <summary>Ndryshimi "materialet": betoni dhe hekuri i projektit; null = nuk ndryshon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Concrete { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Steel { get; set; }
    /// <summary>Ndryshimet e kullave (zonat, kopja, emri, fshirja).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TowerSpec? Tower { get; set; }
    /// <summary>"kopjo në kate": çelësat e kateve (<see cref="Vk.Core.Level.Id"/>); <see cref="New"/> ka një id për çdo element dhe kat (elementi i parë në të gjitha katet, pastaj i dyti).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? To { get; set; }
    /// <summary>"kopjo në kate": elementi që është tashmë në atë vend zëvendësohet; përndryshe mbetet ai.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Over { get; set; }
    /// <summary>"lartësia": sa ngrihet fundi (Up0) dhe maja (Up1) e kolonës ose murit, mm; minus = ulet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Up0 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Up1 { get; set; }
    /// <summary>Hapja në mur: përmasat e reja (<see cref="Base"/> = qendra e saj në plan, <see cref="Up0"/> = sa nga dyshemeja niste); null = vetëm zhvendosja.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public OpeningSpec? Open { get; set; }
    /// <summary>"kontura": rrezja e harkut (mm); te brinja + = harku jashtë soletës, − = brenda saj. <see cref="Type"/> thotë çfarë bëhet
    /// (<see cref="ContourOps"/>), <see cref="Base"/> është pika te brinja ose te kulmi, <see cref="End"/> = 1 harku mbi gjysmërreth.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double R { get; set; }
    /// <summary>"+shkallë" dhe "shkalla": parametrat e shkallës së një kati; <see cref="Z"/>[0] = kuota ku nis dhe ku mbërrin.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StairSpec? Stair { get; set; }
    /// <summary>"+elemente": elementet e reja të plota (themeli me trarët e tij, koka me pilotat); id-të e tyre janë te <see cref="New"/>, ato te
    /// <see cref="Ids"/> hiqen, sepse zëvendësohen.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Element>? Els { get; set; }
    /// <summary>"+elemente" me rampë: soleta sipër saj hapet aty ku lartësia e lirë nuk del.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Cut { get; set; }
    /// <summary>+soletë: pllakë themeli (radier), jo solete kati.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Ground { get; set; }
    /// <summary>"kopjo": varg kopjesh (rresht, rrjetë ose në rreth); null = një kopje. Te <see cref="New"/> kopjet janë njëra pas tjetrës, secila në rendin e <see cref="Ids"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public ArraySpec? Array { get; set; }
    /// <summary>Ndryshimi "grup muresh".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public WallGroupEdit? Group { get; set; }
    /// <summary>Kati ku u bë ndryshimi (lista "Ndryshimet në KATI 1").</summary>
    public string Level { get; set; } = "";
    /// <summary>Përshkrimi për listën: "K3 C/4 → +20 cm sipas X".</summary>
    public string Text { get; set; } = "";

    [JsonIgnore] public P2 V => new(Dx, Dy);

    /// <summary>Vendi i çdo kopjeje: zhvendosja dhe rrotullimi (gradë) rreth <see cref="Base"/>.</summary>
    public List<(P2 V, double Deg)> Copies()
    {
        if (Array is not { } g) return new() { (V, Angle) };
        var res = new List<(P2, double)>(); if (Angle != 0) { for (int k = 1; k < g.N; k++) res.Add((default, Angle * k)); return res; }
        for (int j = 0; j < Math.Max(1, g.M); j++) for (int i = 0; i < Math.Max(1, g.N); i++) if (i + j > 0) res.Add((V * i + new P2(g.Dx2, g.Dy2) * j, 0));
        return res;
    }
    public PlanOp Copy() => JsonSerializer.Deserialize<PlanOp>(JsonSerializer.Serialize(this, VkJson.Options), VkJson.Options)!;
}

/// <summary>Ndryshimet e planit të projektit (vk_plani.json).</summary>
/// <summary>Një veprim i listës së ndryshimeve: ndryshimi i parë i tij, sa janë, teksti dhe kati ku u bë.</summary>
public sealed record PlanStep(int Index, int Count, string Text, string Level);

public sealed class PlanFile
{
    public const string FileName = "vk_plani.json";
    public string Schema { get; set; } = "vk-plani/1";
    public List<PlanOp> Ops { get; set; } = new();

    public static PlanFile Load(string? path)
    {
        if (path is null || !File.Exists(path)) return new PlanFile();
        var f = JsonSerializer.Deserialize<PlanFile>(File.ReadAllText(path), VkJson.Options) ?? new PlanFile(); (f.Ops ??= new()).RemoveAll(o => o is null); return f;
    }

    /// <summary>Ruan listën; pa ndryshime skedari hiqet.</summary>
    public void Save(string path)
    {
        if (Ops.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
        Sources.SafeFile.Write(path, JsonSerializer.Serialize(this, VkJson.Options));
    }

    /// <summary>Ndryshimet siç i sheh përdoruesi: ato që u bënë bashkë janë një rresht.</summary>
    public List<PlanStep> Steps()
    {
        var res = new List<PlanStep>();
        for (int i = 0; i < Ops.Count;)
        {
            int n = 1; while (i + n < Ops.Count && Ops[i + n].With) n++; var o = Ops[i]; string t = o.Text;
            if (n > 1 && Ops.Skip(i).Take(n).All(x => x.Kind == o.Kind && x.Stair is not null)) t = $"{(o.Kind == PlanKinds.AddStair ? $"+ shkallë {o.Stair!.Mark} {o.Stair.Shape}" : t)} · {n} kate";
            else if (n > 1 && !t.StartsWith($"+ {n} ") && Ops.Skip(i).Take(n).Any(x => x.Text != t)) t += n == 2 ? " + 1 tjetër" : $" + {n - 1} të tjera";
            res.Add(new PlanStep(i, n, t, o.Level)); i += n;
        }
        return res;
    }

    public PlanFile Clone() => new() { Ops = Ops.Select(o => o.Copy()).ToList() };

    /// <summary>Id e lirë për një element të ri: "vk1", "vk2" …</summary>
    public string NextId(VkProject p, ISet<string>? also = null)
    {
        var used = p.Elements.Select(e => e.Id).Concat(Ops.SelectMany(o => o.New ?? new())).ToHashSet();
        if (also is not null) used.UnionWith(also);
        int i = 1;
        while (used.Contains($"vk{i}")) i++;
        also?.Add($"vk{i}");
        return $"vk{i}";
    }
}

/// <summary>Sa e rëndë është pasoja e një ndryshimi.</summary>
public enum Impact { Info, Warn, Bad }

/// <summary>Çfarë i ndodh një elementi tjetër kur zbatohet ndryshimi: "T11-3 zgjatet 5.00 → 5.20 m".</summary>
public sealed record PlanEffect(string Id, string Name, string What, string Value, Impact Impact = Impact.Info)
{
    /// <summary>Vetëm te paneli "Ndikimi": soleta që rillogaritet pa ndryshuar formë nuk ka ç'thotë mbi plan.</summary>
    public bool Quiet { get; init; }

    /// <summary>
    /// Mbishkrimet pranë elementeve gjatë një lëvizjeje: gabimet dhe vërejtjet të parat, pastaj pak nga ndryshimet e zakonshme. Të gjitha janë
    /// te paneli; mbi plan ato mbulonin vetë elementin që lëvizej.
    /// </summary>
    public static IReadOnlyList<PlanEffect> OnPlan(IEnumerable<PlanEffect> all, int most = 5, int plain = 3)
    {
        var l = all.Where(x => x.Id.Length > 0 && !x.Quiet).OrderByDescending(x => x.Impact).ToList(); int info = 0;
        return l.Where(x => x.Impact != Impact.Info || info++ < plain).Take(most).ToList();
    }
}

/// <summary>Rezultati i zbatimit: elementet e prekura dhe pasojat.</summary>
public sealed class PlanResult
{
    public List<PlanEffect> Effects { get; } = new();
    /// <summary>Id-të e elementeve që ndryshuan gjeometri (edhe ato që ndjekin).</summary>
    public HashSet<string> Changed { get; } = new();
    /// <summary>Arsyeja kur ndryshimi nuk u zbatua (elementi nuk gjendet më, soleta do prishej …).</summary>
    public string Error { get; set; } = "";
    public bool Ok => Error.Length == 0;
}
