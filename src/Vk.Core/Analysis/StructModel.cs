using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Rregullat e kalimit nga modeli fizik te ai analitik (hapi 4).</summary>
public sealed class StructOptions
{
    /// <summary>Deri kaq (mm) akset bashkohen në një nyje; mbi këtë vihet lidhje e ngurtë.</summary>
    public double Merge { get; init; } = 50;
    /// <summary>Skaji i lirë i traut deri kaq (mm) para një mbështetjeje kërkon vendimin e përdoruesit.</summary>
    public double Ask { get; init; } = 300;
    /// <summary>Hapi i rrjetës së pllakave (mm).</summary>
    public double Mesh { get; init; } = 500;
    /// <summary>Ngurtësia e plasaritur (EC8 4.3.1(7)): pjesa e E që mbetet.</summary>
    public double Cracked { get; init; } = 0.5;
}

/// <summary>Sa e rëndë është një gjetje: e zgjidhur vetë, pyet Urimin, ose gabim që ndal dërgimin.</summary>
public enum IssueKind { Solved, Ask, Error }

/// <summary>Çfarë gjeti programi; sipas saj propozohet zgjidhja (<see cref="Edit.PlanFixes"/>).</summary>
public enum IssueCode { Other, Shape, ShortWall, HiddenWall, ColumnAir, WallAir, Loose, BeamEnd, NoMesh, BeamSide, Tilts }

/// <param name="End">Te trau: skaji 0 (nisja) ose 1 (fundi).</param>
public sealed record StructIssue(IssueKind Kind, string Text, IReadOnlyList<string> Elems, P3? At = null, IssueCode Code = IssueCode.Other, int End = 0)
{
    /// <summary>Përdoruesi e pranoi siç është.</summary>
    public bool Accepted { get; init; }
    /// <summary>E njëjta gjetje edhe pas rillogaritjes: lloji, elementet dhe skaji.</summary>
    public string Key => $"{Code}|{string.Join(",", Elems)}|{End}";
}

/// <summary>Vendimet e përdoruesit te hapi 4; te një ndryshim i planit <see cref="Back"/> dhe <see cref="Reopen"/> i kthejnë.</summary>
public sealed class MidasChoice
{
    /// <summary>Elementet që nuk shkojnë te MIDAS.</summary>
    public List<string> Skip { get; set; } = new();
    /// <summary>Vërejtjet e pranuara (<see cref="StructIssue.Key"/>).</summary>
    public List<string> Ok { get; set; } = new();
    /// <summary>Pikat analitike të vendosura me dorë; te një ndryshim: ato që vendosen tani.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public List<NodeMove>? Nodes { get; set; }
    /// <summary>Vetëm te një ndryshim: pikat që kthehen te vendi automatik (<see cref="NodeMove.Key"/>); "*" = të gjitha.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public List<string>? Auto { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public List<string>? Back { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public List<string>? Reopen { get; set; }
}

/// <summary>Një lloj lidhjeje që programi e zgjidhi vetë: sa janë dhe si shkojnë në analizë.</summary>
public sealed record LinkSum(string Title, string Text, int Count, IReadOnlyList<string> Elems);

/// <summary>
/// Modeli analitik i gjithë ndërtesës: nyje, shufra (kolona, trarë), pllaka (mure, soleta), lidhje të ngurta dhe mbështetje.
/// Gjatësitë mm, forcat kN. Numrat janë ata që merr MIDAS; <see cref="Of"/> i lidh me elementet e projektit.
/// </summary>
public sealed class StructModel
{
    public sealed record Node(int Id, P3 P);
    public sealed class Bar
    {
        public int Id { get; init; }
        public string Elem { get; init; } = "";
        public Cat Cat { get; init; }
        public int A { get; init; }
        public int B { get; init; }
        public int Sec { get; init; }
        public int Mat { get; init; }
        /// <summary>Këndi i seksionit rreth aksit (gradë).</summary>
        public double Angle { get; init; }
        /// <summary>Pjesa e peshës vetjake që numërohet këtu: betoni i përbashkët me soletën dhe kolonën i takon atyre.</summary>
        public double Weight { get; set; } = 1;
    }
    public sealed class Plate
    {
        public int Id { get; init; }
        public string Elem { get; init; } = "";
        public Cat Cat { get; init; }
        public int[] N { get; init; } = Array.Empty<int>();
        public int Thk { get; init; }
        public int Mat { get; init; }
        public double Area { get; init; }
        /// <summary>Vetëm diafragma: shtresa mbi travetat në një drejtim, pa peshë dhe pa ngarkesë. Nuk mban asgjë dhe nuk quhet mbështetje.</summary>
        public bool Skin { get; init; }
    }
    /// <param name="Round">Rreth me diametër <paramref name="H"/>; përndryshe H × B (mm).</param>
    public sealed record Section(int Id, string Name, bool Round, double H, double B)
    {
        public double Area => Round ? Math.PI * H * H / 4 : H * B;
    }
    public sealed record Thickness(int Id, string Name, double T);
    /// <param name="E">Moduli i plotë (MPa), pa uljen për plasaritjen.</param>
    /// <param name="Gamma">Pesha (kN/m³); 0 te pllaka e barazvlershme e travetave, që e ka peshën si ngarkesë.</param>
    public sealed record Material(int Id, string Class, double E, double Gamma);

    public StructOptions Options { get; init; } = new();
    public List<Node> Nodes { get; } = new();
    public List<Bar> Bars { get; } = new();
    public List<Plate> Plates { get; } = new();
    public List<Section> Sections { get; } = new();
    public List<Thickness> Thicknesses { get; } = new();
    public List<Material> Materials { get; } = new();
    /// <summary>Lidhjet e ngurta: nyja që drejton (kolona) dhe ato që e ndjekin.</summary>
    public List<(int Master, List<int> Slaves)> Rigids { get; } = new();
    /// <summary>Nyjet e inkastruara: këmbët mbi themel.</summary>
    public List<int> Fixed { get; } = new();
    /// <summary>Radieri mbi tokë: ngurtësia vertikale e çdo nyjeje (kN/m).</summary>
    public Dictionary<int, double> Springs { get; } = new();
    /// <summary>Koka mbi një pilotë të vetme: nyjet e tjera të saj mbahen vetëm në plan, përndryshe pllaka rrotullohet lirisht rreth pilotës.</summary>
    public List<int> Held { get; } = new();
    /// <summary>Sa nga sustat janë pilota (të tjerat janë toka nën pllakë).</summary>
    public int Piles { get; set; }
    /// <summary>Nyja e kokës së çdo pilote: aty lexohet reaksioni i saj.</summary>
    public Dictionary<string, int> PileNodes { get; } = new();
    public List<(string Name, double Z)> Stories { get; } = new();
    public List<StructIssue> Issues { get; } = new();
    /// <summary>Lidhjet që programi i zgjidhi vetë, sipas llojit.</summary>
    public List<LinkSum> Solved { get; } = new();
    /// <summary>Kuotat e modelit: kati (<see cref="Level.Id"/>, bosh te trarët jashtë kateve) dhe lartësia e nyjeve të tij.</summary>
    public List<(string Level, double Z)> Floors { get; } = new();

    /// <param name="Type">D e përhershme, L e përkohshme, S bora, W era, E forcë sizmike statike (përdredhja rastësore).</param>
    /// <param name="Psi2">Pjesa që hyn te masa sizmike dhe te kombinimi sizmik.</param>
    public sealed record Case(string Name, string Type, string Desc, double Psi0, double Psi2);
    public List<Case> Cases { get; } = new();
    /// <summary>Forcat te nyjet (kN), për çdo rast dhe nyje.</summary>
    public Dictionary<(string Case, int Node), P3> NodeLoads { get; } = new();
    /// <summary>Ngarkesa mbi pllaka (kN/m²), pozitive poshtë.</summary>
    public List<(int Plate, string Case, double P)> PlateLoads { get; } = new();
    /// <summary>Spektri i projektimit: perioda (s) dhe Sd/g.</summary>
    public List<(double T, double Sd)> Spectrum { get; } = new();
    /// <summary>Perioda e përafërt (s) me të cilën u llogaritën forcat e përdredhjes rastësore TX, TY; 0 = disa kulla, secila me të vetën.</summary>
    public double TwistT { get; set; }
    /// <summary>Drejtimi X i tërmetit, i erës dhe i përdredhjes rastësore: gradë nga X i planit (<see cref="AxisOf"/>). Y është pingul me të.</summary>
    public double Axis { get; set; }
    /// <summary>Pesha sizmike G + ψ2·Q (kN) e modelit te çdo kuotë kati, pa nyjet e mbështetura.</summary>
    public List<(double Z, double W)> Tiers { get; } = new();
    /// <param name="Kind">SGJK, SGJP, SIZ ose MBËSHTJELLËSE.</param>
    public sealed record Combo(string Name, string Kind, IReadOnlyList<(string Case, double F)> Parts);
    public List<Combo> Combos { get; } = new();
    /// <summary>Elementet që nuk janë vetë te modeli, por e çojnë peshën te mbështetjet e tyre (shkallët, rampat).</summary>
    public List<string> AsLoad { get; } = new();
    /// <summary>Betoni i elementeve që janë te modeli × 25 (kN), i matur nga vëllimi, me tullat e travetave kur ka: krahasohet me peshën e modelit.</summary>
    public double Concrete { get; set; }
    /// <summary>I njëjti pa radierin, themelet dhe kokat; dhe pesha e tyre te modeli (kN).</summary>
    public double ConcreteAbove { get; set; }
    public double GroundWeight { get; set; }
    /// <summary>Pesha e modelit kundrejt vëllimit, pa themelet kur ka edhe pjesë tjetër: (vëllimi × 25, modeli), kN.</summary>
    public (double Volume, double Model) WeightCheck => ConcreteAbove > 0 ? (ConcreteAbove, ModelWeight - GroundWeight) : (Concrete, ModelWeight);
    /// <summary>Pesha e betonit te modeli: vetja e elementeve dhe pjesa që hyn si ngarkesë te rasti G1 (kN).</summary>
    public double ModelWeight => SelfWeight + Total("G1");
    /// <summary>Ngritja nga uji nën radier (kN), sipërfaqja e tij (m²) dhe pesha e përhershme që e mban (kN).</summary>
    public double Uplift { get; set; }
    public double RaftArea { get; set; }
    public double HeldDown { get; set; }
    /// <summary>Shuma vertikale e një rasti (kN), pa peshën vetjake.</summary>
    public double Total(string name) { var a = Plates.ToDictionary(p => p.Id, p => p.Area); return -NodeLoads.Where(x => x.Key.Case == name).Sum(x => x.Value.Z) + PlateLoads.Where(x => x.Case == name).Sum(x => x.P * a[x.Plate] / 1e6); }

    public P3 At(int node) => Nodes[node - 1].P;
    /// <summary>Numrat e shufrave dhe pllakave të një elementi të projektit.</summary>
    public IEnumerable<int> Of(string elem) => Bars.Where(b => b.Elem == elem).Select(b => b.Id).Concat(Plates.Where(p => p.Elem == elem).Select(p => p.Id));
    public int Count(Cat c) => c is Cat.Column or Cat.Beam ? Bars.Where(b => b.Cat == c).Select(b => b.Elem).Distinct().Count() : Plates.Where(b => b.Cat == c).Select(b => b.Elem).Distinct().Count();

    /// <summary>Pesha vetjake e modelit (kN), siç do ta llogarisë MIDAS.</summary>
    public double SelfWeight
    {
        get
        {
            var s = Sections.ToDictionary(x => x.Id); var t = Thicknesses.ToDictionary(x => x.Id); var m = Materials.ToDictionary(x => x.Id);
            return Bars.Sum(b => s[b.Sec].Area * (At(b.A) - At(b.B)).Len * b.Weight * m[b.Mat].Gamma) / 1e9 + Plates.Sum(p => p.Area * t[p.Thk].T * m[p.Mat].Gamma) / 1e9;
        }
    }

    /// <summary>Moduli i betonit Ecm (EC2 tab. 3.1), MPa.</summary>
    public static double Ecm(string cls) => 22000 * Math.Pow((Eurocode.Fck(cls) + 8) / 10, 0.3);

    /// <summary>Modeli i projektit, pa elementet që përdoruesi i la jashtë dhe me vërejtjet e pranuara të kaluara te të zgjidhurat.</summary>
    /// <summary>
    /// Drejtimi i akseve kryesore të godinës (gradë, −45…45): ai që ka më shumë gjatësi aksesh të drejta, me të gjitha akset brenda 1° prej tij. 0 kur akset ndjekin X dhe Y,
    /// kur nuk ka akse ose kur dy drejtime janë njësoj. EC8 4.3.3.1(11): veprimi sizmik merret sipas drejtimeve kryesore të strukturës.
    /// </summary>
    public static double AxisOf(VkProject p)
    {
        static double Off(double a, double b) => a - b - 90 * Math.Round((a - b) / 90); var l = p.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1000).Select(g => (A: Off(Math.Atan2(g.B.Y - g.A.Y, g.B.X - g.A.X) * 180 / Math.PI, 0), L: (g.B - g.A).Len)).ToList(); if (l.Count == 0) return 0;
        var (a, on) = l.Select(x => (x.A, On: l.Where(y => Math.Abs(Off(y.A, x.A)) < 1).ToList())).OrderByDescending(x => Math.Round(x.On.Sum(y => y.L))).ThenBy(x => Math.Abs(x.A)).First(); double r = Math.Round(a + on.Sum(y => Off(y.A, a) * y.L) / on.Sum(y => y.L), 2); return Math.Abs(r) < 0.5 ? 0 : r <= -45 ? r + 90 : r;
    }

    public static StructModel Of(VkProject p, Urim r, StructOptions? o = null)
    {
        var q = p; var pick = p.Midas; if (pick is { Skip.Count: > 0 }) { var off = pick.Skip.ToHashSet(); q = p.With(p.Elements.Where(e => !off.Contains(e.Id)).ToList()); }
        var m = new StructBuild(q, r.For(p.Info), o ?? new StructOptions { Merge = r.AnalyticMerge, Ask = r.AnalyticAsk, Mesh = r.MeshStep, Cracked = r.CrackedE }).Run();
        if (pick is { Ok.Count: > 0 }) for (int i = 0; i < m.Issues.Count; i++) if (m.Issues[i] is { Kind: IssueKind.Ask } x && pick.Ok.Contains(x.Key)) m.Issues[i] = x with { Kind = IssueKind.Solved, Accepted = true };
        return m;
    }
}
