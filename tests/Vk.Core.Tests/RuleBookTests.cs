using System.Reflection;
using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Library;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Export;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Libri i rregullave: çdo vlerë e studios gjendet në të, lexohet e shkruhet pa humbje, dhe kontrollet lidhen me rregullat.</summary>
public class RuleBookTests
{
    readonly ITestOutputHelper output;
    public RuleBookTests(ITestOutputHelper o) => output = o;

    static string Temp() => Path.Combine(Path.GetTempPath(), "vk_" + Guid.NewGuid().ToString("N"), RuleStore.FileName);

    /// <summary>Vetitë që nuk janë në libër, me arsyen. Një veti e re duhet futur në libër ose këtu.</summary>
    static readonly Dictionary<string, string> NotInBook = new()
    {
        ["WallVertFirst"] = "copat e para të grupeve të zhvendosura (renditja ka kuptim)",
        ["StudRailsMin"] = "tre numra për brenda / anë / qoshe",
        ["PoolOverflow"] = "ende nuk përdoret", ["PileEmbed"] = "ende nuk përdoret",
        ["DefaultSlab"] = "kur modeli s'ka soletë", ["DefaultFoundation"] = "kur modeli s'ka themel",
        ["ColumnTies"] = "për kolonë, te dritarja", ["ColumnLegsB"] = "për kolonë", ["ColumnLegsH"] = "për kolonë", ["ColumnFoot"] = "për kolonë", ["ColumnTop"] = "për kolonë",
    };

    [Fact]
    public void Every_studio_value_is_in_the_book()
    {
        var props = typeof(Urim).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.SetMethod!.IsPublic).Select(p => p.Name).ToHashSet();
        var inBook = RuleBook.Fields.Select(f => f.Key).ToHashSet();
        var miss = props.Except(inBook).Except(NotInBook.Keys).ToList();
        Assert.True(miss.Count == 0, "jo në libër: " + string.Join(", ", miss));
        Assert.Empty(NotInBook.Keys.Intersect(inBook));
        Assert.Empty(NotInBook.Keys.Except(props));
        // një vlerë ndryshohet vetëm në një vend
        Assert.Equal(RuleBook.All.Sum(x => x.Fields.Count), inBook.Count);
        Assert.Equal(RuleBook.All.Count, RuleBook.All.Select(x => x.Id).Distinct().Count());
        // "e kontrollon" vetëm kur ka vërtet një kontroll pas tij
        foreach (var x in RuleBook.All) Assert.True((x.How == RuleHow.Checked) == (x.Checks.Length > 0 || x.Model is not null), $"{x.Id}: {x.How}, {x.Checks.Length} kontrolle");
        foreach (var m in RuleBook.All.SelectMany(x => x.Models)) Assert.True(LibCatalog.Find(m) is not null, "modeli " + m);
    }

    [Fact]
    public void Default_values_are_inside_the_code_and_read_back_the_same()
    {
        foreach (var cls in new[] { Ductility.DCM, Ductility.DCH })
        {
            var r = new Urim { Class = cls };
            foreach (var x in RuleBook.All)
            {
                string v = x.Value(r);
                Assert.True(v.Length > 0 && !Regex.IsMatch(v, "NaN|∞|Infinity"), $"{x.Id}: \"{v}\"");
                if (cls == Ductility.DCM) Assert.True(x.Bad?.Invoke(r) is null, $"{x.Id}: {x.Bad?.Invoke(r)}");
                foreach (var f in x.Fields)
                {
                    var to = new Urim();
                    var err = f.Read(f.Text(r), to);
                    Assert.True(err is null && f.Same(r, to), $"{x.Id} {f}: \"{f.Text(r)}\" → {err ?? f.Text(to)}");
                }
            }
        }
        // klasa DCH me vlerat e DCM-së: libri thotë cilat kufij vlejnë
        Assert.NotNull(RuleBook.Find("RK-10")!.Bad!(new Urim { Class = Ductility.DCH }));
    }

    [Fact]
    public void Values_are_read_like_the_user_writes_them()
    {
        RuleField F(string k) => RuleBook.Fields.Single(f => f.Key == k);
        var r = new Urim();
        Assert.Null(F("StirrupCritMax").Read("12,5", r)); Assert.Equal(125, r.StirrupCritMax);
        Assert.Null(F("ColumnDia").Read("Ø16/20, 25", r)); Assert.Equal(new[] { 16, 20, 25 }, r.ColumnDia);
        Assert.Null(F("SlabSpacing").Read("10, 20, 12.5", r)); Assert.Equal(new[] { 200, 125, 100 }, r.SlabSpacing);
        Assert.Null(F("RhoMinColumn").Read("1.2", r)); Assert.Equal(0.012, r.RhoMinColumn, 9);
        Assert.Null(F("Class").Read("DCH", r)); Assert.Equal(Ductility.DCH, r.Class);
        Assert.Null(F("Concrete").Read("C35/45", r)); Assert.Equal("C35/45", r.Concrete);
        Assert.Null(F("Concrete").Read("nga projekti", r)); Assert.Null(r.Concrete);
        Assert.Null(F("PlanScale").Read("1:150", r)); Assert.Equal(150, r.PlanScale);
        // vlera e gabuar nuk prek asgjë dhe thotë pse
        Assert.NotNull(F("StirrupDia").Read("9", r)); Assert.Equal(8, r.StirrupDia);
        Assert.NotNull(F("MinBarsPerFace").Read("3.5", r)); Assert.Equal(3, r.MinBarsPerFace);
        Assert.NotNull(F("LengthStep").Read("abc", r)); Assert.NotNull(F("LengthStep").Read("900", r)); Assert.Equal(50, r.LengthStep);
        Assert.NotNull(F("ColumnDia").Read("", r));
    }

    [Fact]
    public void Project_rules_cover_studio_rules_and_stay_when_the_studio_changes()
    {
        string studio = Temp(), project = Temp();
        try
        {
            var std = new Urim();
            var st = new Urim { StirrupNormalMax = 150, ColumnDia = new[] { 16, 20 } };
            RuleStore.Save(studio, st);
            Assert.DoesNotContain("lengthStep", File.ReadAllText(studio));       // vetëm ndryshimet
            var r = RuleStore.Load(studio, project);
            Assert.Equal(150, r.StirrupNormalMax); Assert.Equal(new[] { 16, 20 }, r.ColumnDia); Assert.Equal(std.LengthStep, r.LengthStep);
            r.StirrupNormalMax = 200; r.LengthStep = 100;                       // projekti kthehet te vlera e paracaktuar
            RuleStore.Save(project, r, st);
            var again = RuleStore.Load(studio, project);
            Assert.Equal(200, again.StirrupNormalMax); Assert.Equal(100, again.LengthStep);
            RuleStore.Save(studio, new Urim { StirrupNormalMax = 125, ColumnDia = new[] { 22 } });
            again = RuleStore.Load(studio, project);
            Assert.Equal(200, again.StirrupNormalMax); Assert.Equal(new[] { 16, 20 }, again.ColumnDia);
            // fushat që libri nuk i njeh dhe komentet e skedarit nuk e prishin leximin
            File.WriteAllText(project, "// rregullat\n{ \"DefaultSlab\": 250, \"LengthStep\": 50, }");
            var p = RuleStore.Load(null, project); p.LengthStep = 100; RuleStore.Save(project, p);
            p = RuleStore.Load(project);
            Assert.Equal(250, p.DefaultSlab); Assert.Equal(100, p.LengthStep);
            File.WriteAllText(project, "{ \"lengthStep\": ");
            Assert.Contains(project, Assert.Throws<InvalidDataException>(() => RuleStore.Load(project)).Message);
        }
        finally { foreach (var f in new[] { studio, project }) Directory.Delete(Path.GetDirectoryName(f)!, true); }
    }

    [Fact]
    public void Every_check_name_in_the_book_appears_in_a_real_check()
    {
        var log = new List<string>();
        var names = new List<(Cat Cat, string Name)>(); int cols = 0;
        var demos = new[] { Demo.Build(), Demo.Models(), Demo.Walls(), Demo.Beams(), Demo.Plans(), Demo.Raft(), Demo.Piles(), Demo.Footings(), Demo.GroundBeams(), Demo.SlabCases(), Demo.Joists(), Demo.StairTypes(), Demo.PlantedOnBeams(), Demo.RampLoop(), Demo.WallColumns() }.Concat(RampArcTests.Faulty());
        foreach (var (p, dch) in demos.Select(d => (d, false)).Append((Demo.Build(), true)))
        {
            var r = new Urim { Class = dch ? Ductility.DCH : Ductility.DCM };
            Pipeline.Detail(p, r, log);
            var checks = Pipeline.Check(p, r, log);
            names.AddRange(checks.SelectMany(c => c.Lines.Select(l => (c.Cat, l.Name))));
            foreach (var x in RuleBook.All)
            {
                var res = x.ResultOf(p, r, checks);
                if (x.Id == "RK-02") cols = Math.Max(cols, res.Count);
                Assert.True(res.Fails.Count <= res.Count, x.Id);
            }
        }
        Assert.True(cols > 0);
        var set = names.Distinct().ToList();
        var never = RuleBook.All.SelectMany(x => x.Checks.Where(c => !set.Any(n => (x.In is null || x.In == n.Cat) && n.Name.StartsWith(c))).Select(c => $"{x.Id} \"{c}\"")).ToList();
        output.WriteLine("pa asnjë kontroll në demo: " + string.Join("; ", never));
        output.WriteLine("kontrolle pa rregull: " + string.Join("; ", set.Where(n => !RuleBook.All.Any(x => (x.In is null || x.In == n.Cat) && x.Checks.Any(n.Name.StartsWith))).Select(n => $"{n.Cat} {n.Name}").Distinct().Where(n => !n.Contains("MIDAS"))));
        // këto dalin vetëm kur ka gabim, kur mungon hekuri, ose me forcat e MIDAS-it: kontrollohet që emri ekziston te Checker
        var rare = new[] { "RK-25 \"MEd ≤ αM\"", "RK-25 \"Përkulja në dy drejtime\"", "RV-03 \"Sipër te cepi i lirë\"", "RV-03 \"Mbështetja e brinjëve\"", "RK-22 \"Hollësia\"", "RP-06 \"Brezat\"", "RB-02 \"Paralajmërime\"", "RK-27 \"Përkulja biaksiale\"", "RT-21 \"Prerja te skajet\"", "RT-12 \"Shufrat mbulojnë momentin\"", "RT-11 \"Stafë e mbyllur në çdo vend\"", "RT-21 \"Prerja në mes\"", "RT-21 \"Shtypja e betonit nga prerja\"", "RT-21 \"Prerja nga kapaciteti γRd\"", "RT-23 \"Përdredhja\"", "RK-27 \"Seksioni mjafton\"", "RK-25 \"MEd ≤ αM\"", "RK-25 \"Përkulja në dy drejtime\"", "RK-18 \"Prerja nga analiza\"", "RK-27 \"As nga MIDAS\"", "RK-02 \"Hekuri gjatësor\"", "RT-02 \"Hekuri gjatësor\"",
            // soletat dhe radierin pa hekur nga Revit-i i armon programi; "mungon" del vetëm kur soleta nuk projektohet dot
            "RS-01 \"Rrjeta e poshtme\"", "RB-07 \"Rrjeta e poshtme\"",
            // muret i armon programi të gjitha; "mungon" del vetëm kur muri nuk njihet
            "RM-02 \"Rrjeta vertikale\"",
            // pa mbështetje në model ose vaskë që programi nuk e projekton (StairTests, StairOtherTests, RampArcTests, PoolTests)
            "RL-02 \"Mbështetja e krahut\"", "RL-02 \"Shkalla e pa projektuar\"", "RL-05 \"Bashkimi i rampave\"", "RL-08 \"Fundi i varur\"", "RL-08 \"Pishina e pa projektuar\"",
            // νd > 0.15 në zonën kritike: demot janë nën këtë kufi (WallEarthTests)
            "RM-08 \"Trashësia e elementit skajor\"",
            // vetëm për hekurin e modeluar në Revit (RevitRebarTests): programi i vendos vetë fitilat
            "RK-21 \"Fitilat te themeli\"", "RK-21 \"Fitilat: mbivendosja mbi themel\"",
            // vetëm me forcat e pllakave nga MIDAS-i (WallForceTests)
            "RM-23 \"N dhe M te muri\"", "RM-23 \"Prerja e murit\"",
            // vetëm me forcat e MIDAS-it (LintelTests, SlideTests)
            "RM-16 \"Arkitra: ankorimi\"", "RM-16 \"Arkitra: diagonalet\"", "RB-12 \"Rrëshqitja\"",
            // kolona mbi murin e bazamentit, pa themel poshtë: gabim i modelit (ModelsTests, PlanTowersTests)
            "RK-21 \"Kolona nis mbi murin\"" };
        Assert.Empty(never.Except(rare));
    }

    [Fact]
    public void The_sheet_is_readable_and_every_sign_prints()
    {
        foreach (var r in new[] { new Urim(), new Urim { Class = Ductility.DCH, StirrupHookFactor = 5, ColumnDia = new[] { 12, 14, 16, 18, 20, 22, 25, 28, 32 } } })
        {
            var s = RuleSheet.Make(r);
            var x = s.Content.Extents; var a = s.Format.Area;
            Assert.True(x.MinX >= a.MinX - 1 && x.MaxX <= a.MaxX + 1 && x.MinY >= a.MinY - 1 && x.MaxY <= a.MaxY + 1, $"{x.W:0}×{x.H:0} nuk hyn në {s.Format.Name}");
            PitTests.NoOverlaps(s, output);
            foreach (var t in s.Content.Items.OfType<Text>()) foreach (var c in t.S) Assert.True(PdfExport.Shows(c), $"'{c}' te \"{t.S}\"");
        }
        Assert.Contains(RuleSheet.Make(new Urim { StirrupHookFactor = 5 }).Notes, n => n.StartsWith("Me të kuqe"));
    }
}
