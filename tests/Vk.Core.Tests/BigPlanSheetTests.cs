using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plan që mbush gati gjithë A1 (dy objekte mbi një bazament): tabelat e gjata, detaji i skajit dhe dy shkallët e njëjta.</summary>
public class BigPlanSheetTests
{
    static bool Inside(Sheet s) { var e = s.Content.Extents; var a = s.Format.Area; return e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5; }
    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void A_long_bar_table_goes_on_under_the_plan_and_the_sheet_stays_A1()
    {
        var p = TwinCores.Build(1, many: true); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var sheets = Pipeline.SlabSheets(p, r, new List<string>()).Where(s => s.Code.StartsWith("K-S-")).ToList();
        Assert.Equal(4, sheets.Count);
        Assert.All(sheets, s => { Assert.Equal("A1", s.Format.Name); Assert.True(Inside(s), s.Code); Assert.Empty(s.Warnings); });
        var more = sheets.Where(s => Texts(s).Any(t => t == "TABELA E HEKURIT (vazhdim)")).ToList();
        Assert.NotEmpty(more);
        // çdo pozicion i planit është në tabelë: numrat 1…n pa boshllëk
        foreach (var s in more)
        {
            var nr = Texts(s).Where(t => int.TryParse(t, out int v) && v is > 0 and < 100).Select(int.Parse).ToHashSet();
            var plan = Texts(s).Count(t => t.Contains("Ø8/20 L="));
            Assert.True(plan > 0); Assert.True(nr.Contains(1) && nr.Contains(46), s.Code);
        }
    }

    [Fact]
    public void The_edge_detail_of_the_raft_gets_its_own_sheet_when_no_plan_has_room_for_it()
    {
        var p = TwinCores.Build(1); int id = 9000; double z = p.Levels[0].Elev, top = p.Levels[1].Elev;
        foreach (var (a, b) in new[] { (new P2(0, 0), new P2(52600, 0)), (new P2(52600, 0), new P2(52600, 37050)), (new P2(52600, 37050), new P2(0, 37050)), (new P2(0, 37050), new P2(0, 0)) })
            p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR BAZAMENTI 30", B = 300, H = top - z, P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z) });
        var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var raft = Pipeline.SlabSheets(p, r, new List<string>()).Where(s => s.Code.StartsWith("K-TH-")).ToList();
        Assert.All(raft, s => Assert.True(Inside(s), s.Code));
        // detaji del një herë të paktën: te rrjetat ose në fletën e vet
        var with = raft.Where(s => Texts(s).Any(t => t.StartsWith("DETAJ – SKAJI I RADIERIT"))).ToList();
        Assert.NotEmpty(with);
        var own = raft.SingleOrDefault(s => s.Title.StartsWith("RADIERI: DETAJI I SKAJIT"));
        Assert.Equal(own is null, with.Any(s => s.Title.StartsWith("ARMIMI I RADIERIT")));
        if (own is not null) { Assert.True(own.Format.W * own.Format.H <= Formats.A2H.W * Formats.A2H.H); Assert.Equal("1:20", own.Scales); Assert.NotEmpty(own.Owners); }
    }

    [Fact]
    public void Two_equal_stairs_with_one_mark_are_drawn_once_as_two_pieces()
    {
        var p = TwinCores.Build(3); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var cases = StairDesign.Run(p, r);
        Assert.All(cases, c => { Assert.Equal(2, c.Flights.Count); Assert.Equal("", c.At); Assert.Equal(2 * c.Floors.Count, c.Same); });
        Assert.Equal(6, cases.Sum(c => c.Same));
        var tw = Assert.Single(StairTowers.Of(p)); Assert.Equal(2, tw.Copies); Assert.Equal("SHK1 (×2)", tw.Title); Assert.Equal(18, tw.Ids.Count); Assert.True(tw.Bounds.H < 6000);
        var sheets = Pipeline.StairSheets(p, r, new List<string>());
        Assert.Equal(1 + cases.Count, sheets.Count);
        Assert.All(sheets, s => { Assert.Contains("(×", s.Title); Assert.True(s.Format.W * s.Format.H <= Formats.A2H.W * Formats.A2H.H, $"{s.Code} {s.Format.Name}"); });
        // hekurat e të dy shkallëve numërohen
        var q = cases.Sum(c => c.Weight); var one = cases.Sum(c => c.Bars.Sum(b => b.Weight) * c.Floors.Count); Assert.Equal(2 * one, q, 1);
    }

    [Fact]
    public void Different_stairs_with_one_mark_stay_apart_and_say_where_they_are()
    {
        var bare = TwinCores.Build(1, other: true);
        if (bare.Of(Cat.Stair).All(e => e.Mark.Length == 0))        // pa markë: secila merr emrin e vet, pa vendin
        {
            var own = StairDesign.Run(bare, Urim.Default.For(bare.Info)); Assert.Equal(new[] { "SHK1", "SHK2" }, own.Select(c => c.Mark).OrderBy(m => m)); Assert.All(own, c => Assert.Equal("", c.At));
        }
        var p = TwinCores.Build(1, other: true); foreach (var e in p.Of(Cat.Stair)) e.Mark = "SHK1"; var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var cases = StairDesign.Run(p, r);
        Assert.Equal(2, cases.Count); Assert.All(cases, c => { Assert.Equal(1, c.Same); Assert.NotEqual("", c.At); }); Assert.NotEqual(cases[0].At, cases[1].At);
        var towers = StairTowers.Of(p); Assert.Equal(2, towers.Count); Assert.NotEqual(towers[0].Name, towers[1].Name);
        var titles = Pipeline.StairSheets(p, r, new List<string>()).Select(s => s.Title).ToList(); Assert.Equal(titles.Count, titles.Distinct().Count());
    }

    [Fact]
    public void Stairs_apart_in_plan_are_found_by_distance()
    {
        Element St(string id, double x, double y) => new() { Id = id, Cat = Cat.Stair, Outline = new() { new(x, y, 0), new(x + 1000, y, 0), new(x + 1000, y + 1000, 0), new(x, y + 1000, 0) } };
        var s = StairTowers.Spots(new[] { St("a", 0, 0), St("c", 20000, 0), St("b", 1000, 900), St("d", 0, 9000), St("e", 0, 2500) });
        Assert.Equal(s["a"], s["b"]); Assert.Equal(s["a"], s["e"]); Assert.Equal(3, s.Values.Distinct().Count()); Assert.Equal(0, s["d"]); Assert.Equal(1, s["a"]); Assert.Equal(2, s["c"]);
    }

    [Fact]
    public void A_joist_floor_with_many_types_is_split_into_full_sheets_and_equal_ribs_are_drawn_once()
    {
        var p = TwinCores.Build(1, joists: true); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var jf = Assert.Single(JoistDesign.Run(p, r)); int dirs = jf.Types.Sum(t => t.Rep.Dirs.Count + t.Rep.Zones.Count);
        var sheets = Pipeline.JoistSheets(p, r, new List<string>());
        Assert.InRange(sheets.Count, 2, 4); Assert.All(sheets, s => { Assert.True(Inside(s), s.Code); Assert.True(s.Format.W * s.Format.H <= Formats.A1.W * Formats.A1.H); Assert.DoesNotContain(s.Warnings, w => w.Contains("nuk nxë")); });
        Assert.Equal(Enumerable.Range(1, sheets.Count).Select(i => $"K-ST-{i:00}"), sheets.Select(s => s.Code)); Assert.Equal(sheets.Count, sheets.Select(s => s.Key).Distinct().Count());
        var tx = sheets.SelectMany(Texts).ToList(); var ribs = tx.Where(t => t.StartsWith("PRERJA GJATË BRINJËS – ")).ToList();
        Assert.True(ribs.Count < dirs / 2, $"{ribs.Count} prerje për {dirs} drejtime"); Assert.Equal(ribs.Count, ribs.Distinct().Count());
        // çdo tip dhe drejtim është te një prerje, vetëm një herë
        var named = ribs.SelectMany(t => t["PRERJA GJATË BRINJËS – ".Length..].Split("; ")).SelectMany(g => { var q = g.Split(" – "); return Spread(q[0]).Select(m => m + " " + q[1]); }).ToList();
        Assert.Equal(dirs, named.Count); Assert.Equal(dirs, named.Distinct().Count());
        Assert.Equal(jf.Types.Select(t => t.Mark).Order(), named.Select(n => n.Split(' ')[0]).Distinct().Order());
        // tabelat: çdo pozicion një herë, përmbledhja dhe plani i tipeve një herë
        Assert.Single(tx, t => t.StartsWith("PLANI I TIPEVE")); Assert.Single(tx, t => t == "TABELA PËRMBLEDHËSE"); Assert.Single(tx, t => t.StartsWith("TABELA E BRINJËVE (për"));
        // dritarja: të njëjtat fletë
        var one = JoistSheet.All(p, r, new() { jf }, () => "K-ST-01", new List<string>()); Assert.Equal(sheets.Select(s => s.Key), one.Select(s => s.Key));
    }

    /// <summary>"TR1–TR3, TR7" → TR1 TR2 TR3 TR7.</summary>
    static IEnumerable<string> Spread(string marks) => marks.Split(", ").SelectMany(m => { var q = m.Split('–').Select(x => int.Parse(x[2..])).ToArray(); return Enumerable.Range(q[0], q[^1] - q[0] + 1).Select(i => $"TR{i}"); });

    [Fact]
    public void A_joist_floor_that_fits_one_sheet_stays_on_one()
    {
        var p = Vk.Core.Sources.Demo.Joists(); var s = Assert.Single(Pipeline.JoistSheets(p, Urim.Default, new List<string>())); Assert.DoesNotContain("(1/", s.Title);
    }
}
