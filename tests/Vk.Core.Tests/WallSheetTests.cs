using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Fletët e mureve: prerjet 1:25 që mbushin fletën, çdo mur në fletën e vet, bazamenti një fletë tip.</summary>
public class WallSheetTests
{
    static readonly Urim R = Urim.Default;

    static (VkProject P, List<Sheet> Sheets, Walls.Result Res) Build()
    {
        var p = Demo.Walls();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.WallSheets(p, R, log);
        return (p, sheets, Walls.Build(p, R.For(p.Info)));
    }

    static IEnumerable<int> SecNums(string title) =>
        System.Text.RegularExpressions.Regex.Matches(title, @"(\d+)-\1").Select(m => int.Parse(m.Groups[1].Value)) is var n && n.Count() == 2
            ? Enumerable.Range(n.First(), n.Last() - n.First() + 1) : System.Text.RegularExpressions.Regex.Matches(title, @"(\d+)-\1").Select(m => int.Parse(m.Groups[1].Value));

    [Fact]
    public void Plan_sections_are_1_25_and_fill_each_sheet_before_the_next()
    {
        var (_, sheets, res) = Build();
        var core = res.Assemblies.Single(a => a.Kind == WallKind.Core);
        var secs = sheets.Where(s => s.Title.StartsWith(core.Mark + " – PRERJ")).ToList();
        Assert.NotEmpty(secs);
        Assert.All(secs, s => Assert.Equal("1:25", s.Scales));
        // prerjet me radhë, secila një herë
        var nums = secs.SelectMany(s => SecNums(s.Title)).ToList();
        Assert.Equal(Enumerable.Range(1, nums.Count), nums);
        // fleta e parë mbushet me më shumë se një prerje
        Assert.Contains("÷", secs[0].Title);
        foreach (var w in core.Stacks)
            Assert.Single(sheets, s => s.Title == $"{w.Mark} – PAMJA DHE ARMIMI");
        // edhe prerjet e mureve të tjera në 1:25
        Assert.All(sheets.Where(s => s.Title.Contains("PRERJ") && !s.Title.Contains("BAZAMENT")), s => Assert.EndsWith("1:25", s.Scales));
    }

    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Wall_elevation_has_the_zone_ruler_combs_and_storey_lanes_with_the_bar_chain()
    {
        var (_, sheets, res) = Build();
        var w = res.Assemblies.First(a => a.Kind == WallKind.Seismic).Stacks[0];
        var sh = sheets.Single(s => s.Title == $"{w.Mark} – PAMJA DHE ARMIMI");
        var t = Texts(sh);
        // krehri i stafave (/10 pranë soletave, /20 në mes) dhe i horizontaleve
        Assert.Contains(t, x => x.StartsWith("StØ8/10"));
        Assert.Contains(t, x => x.StartsWith("StØ8/20"));
        Assert.Contains(t, x => x.StartsWith("ShØ12/"));
        Assert.Contains(t, x => x.StartsWith("ShØ12/") && x.Contains("L="));
        // vertikalet kat për kat si te kolonat (Urimi): pa grupe, korsitë "nØd L=" për çdo kat
        Assert.DoesNotContain(t, x => x.Contains("grupet e vertikaleve"));
        var lanes = sh.Content.Items.OfType<Text>().Where(x => System.Text.RegularExpressions.Regex.IsMatch(x.S, @"^\d+Ø\d+ L=\d+$")).ToList();
        Assert.True(lanes.Count >= w.Storeys.Count, $"{lanes.Count} korsi për {w.Storeys.Count} kate");
        // zinxhiri djathtas korsive: ku fillon dhe mbaron çdo shufër (l0 mbi çdo soletë)
        double laneX = lanes.Max(x => x.At.X);
        var chain = sh.Content.Items.OfType<Dim>().Where(dm => Math.Abs(dm.A.X - dm.B.X) < 0.01 && dm.A.X > laneX).ToList();
        Assert.True(chain.Count >= 2 * w.Storeys.Count - 1, $"zinxhiri ka {chain.Count} pjesë");
    }

    [Fact]
    public void Objekti_D_group_lanes_remain_an_option()
    {
        var r = new Urim { WallVertStagger = true };
        var p = Demo.Walls();
        var log = new List<string>();
        Pipeline.Detail(p, r, log);
        var sheets = Pipeline.WallSheets(p, r, log);
        var w = Walls.Build(p, r.For(p.Info)).Assemblies.First(a => a.Kind == WallKind.Seismic).Stacks[0];
        var t = Texts(sheets.Single(s => s.Title == $"{w.Mark} – PAMJA DHE ARMIMI"));
        Assert.Contains(t, x => x.Contains("grupet e vertikaleve"));
    }

    [Fact]
    public void Core_sections_carry_horizontals_and_stirrup_sketches_around_like_K15()
    {
        var (_, sheets, res) = Build();
        var core = res.Assemblies.Single(a => a.Kind == WallKind.Core);
        var sec = sheets.First(s => s.Title.StartsWith(core.Mark + " – PRERJ"));
        var t = Texts(sec);
        Assert.Contains(t, x => x.StartsWith("ShØ12/") && x.Contains("L="));
        Assert.Contains(t, x => x.StartsWith("StØ8/"));
        Assert.Contains(t, x => x.StartsWith("L="));
        // pa bllokun e skicave poshtë: skicat janë rreth prerjes
        Assert.DoesNotContain(t, x => x.StartsWith("SKICAT E"));
        // "nØd" te elementet skajore
        Assert.Contains(t, x => System.Text.RegularExpressions.Regex.IsMatch(x, @"^\d+Ø16$"));
    }

    [Fact]
    public void Every_other_wall_gets_its_own_sheet()
    {
        var (_, sheets, res) = Build();
        foreach (var a in res.Assemblies.Where(a => a.Kind is not (WallKind.Core or WallKind.Basement)))
            foreach (var w in a.Stacks)
                Assert.Single(sheets, s => s.Title == $"{w.Mark} – PAMJA DHE ARMIMI");
    }

    [Fact]
    public void Basement_walls_give_exactly_one_typical_sheet()
    {
        var (_, sheets, res) = Build();
        Assert.Contains(res.Stacks, s => s.Kind == WallKind.Basement);
        var b = Assert.Single(sheets, s => s.Title.Contains("BAZAMENTIT"));
        Assert.Contains("DETAJI TIP", b.Title);
        Assert.DoesNotContain(sheets, s => res.Stacks.Where(x => x.Kind == WallKind.Basement).Any(x => s.Title.StartsWith(x.Mark + " –")));
    }

    [Fact]
    public void Wall_sheets_fit_without_warnings_and_codes_run_in_order()
    {
        var (_, sheets, _) = Build();
        Assert.All(sheets, s => Assert.Empty(s.Warnings));
        Assert.Equal(Enumerable.Range(1, sheets.Count).Select(i => $"K-M-{i:00}"), sheets.Select(s => s.Code));
        // pamjet e mureve (dhe fleta tip e bazamentit) janë fletë vertikale; fletët e prerjeve në plan horizontale (Urimi)
        Assert.All(sheets, s => Assert.True(s.Title.Contains("PRERJ") == (s.Format.W > s.Format.H), $"{s.Code} {s.Format.Name} {s.Title}"));
    }

    /// <summary>Dy ashensorë krah për krah: një kafaz me murin ndarës të përbashkët (T te të dy skajet).</summary>
    [Fact]
    public void Two_lifts_share_one_core_with_the_dividing_wall_tied_at_both_tees()
    {
        var p = Demo.Walls(lifts: 2);
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var r = R.For(p.Info);
        var res = Walls.Build(p, r);
        var core = Assert.Single(res.Assemblies, a => a.Kind == WallKind.Core);
        Assert.Equal("KAFAZI", core.Mark);
        Assert.Equal(5, core.Stacks.Count);
        // muri ndarës takon murin jugor dhe verior në trup (T te të dy skajet)
        var mid = Assert.Single(core.Stacks, s => s.Joints.Count(j => j.End >= 0 && j.Kind == "T") == 2);
        // në çdo kat: element skajor me stafa të mbyllura te të dy T-të
        var pl = WallDetailer.Plan(p, res, mid, r);
        Assert.All(pl.Levels, L => Assert.True(L.Zones.Count >= 2, $"{L.St.Z0}: {L.Zones.Count} zona"));
        Assert.Contains(mid.Storeys.SelectMany(q => q.Bars), b => b.Role == BarRole.Stirrup && b.Shape == "stafe");
        // kontrolli kalon
        var checks = Pipeline.Check(p, R, log).Where(c => c.Cat == Cat.Wall).ToList();
        Assert.DoesNotContain(checks, c => c.Status == Status.Fail);
        // fletët: pa vërejtje; prerjet e kafazit horizontale, një për çdo kat, me radhë
        var sheets = Pipeline.WallSheets(p, R, log);
        Assert.All(sheets, s => Assert.Empty(s.Warnings));
        var secs = sheets.Where(s => s.Title.StartsWith("KAFAZI – PRERJ")).ToList();
        Assert.All(secs, s => Assert.True(s.Format.W > s.Format.H, s.Format.Name));
        Assert.Equal(Enumerable.Range(1, mid.Storeys.Count), secs.SelectMany(s => SecNums(s.Title)));
        // dy dyer në murin jugor: çdo ashensor me derën e vet
        Assert.Contains(core.Stacks, s => s.Storeys.All(q => q.Els.Sum(e => e.Openings.Count) == 2));
    }

    [Fact]
    public void Two_separate_lift_cores_get_their_own_marks_and_sheets()
    {
        var p = Demo.Walls(lifts: 2, apart: true);
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var res = Walls.Build(p, R.For(p.Info));
        var cores = res.Assemblies.Where(a => a.Kind == WallKind.Core).Select(a => a.Mark).OrderBy(x => x).ToList();
        Assert.Equal(new[] { "KAFAZI 1", "KAFAZI 2" }, cores);
        var sheets = Pipeline.WallSheets(p, R, log);
        Assert.All(sheets, s => Assert.Empty(s.Warnings));
        foreach (var m in cores) Assert.Contains(sheets, s => s.Title.StartsWith(m + " – PRERJ"));
        Assert.DoesNotContain(Pipeline.Check(p, R, log), c => c.Cat == Cat.Wall && c.Status == Status.Fail);
    }

    [Fact]
    public void Wall_checks_pass_on_the_demo()
    {
        var p = Demo.Walls();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var checks = Pipeline.Check(p, R, log).Where(c => c.Cat == Cat.Wall).ToList();
        Assert.NotEmpty(checks);
        Assert.DoesNotContain(checks, c => c.Status == Status.Fail);
    }
}
