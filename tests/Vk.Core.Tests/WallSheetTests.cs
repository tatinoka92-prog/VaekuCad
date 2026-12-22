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
        // muret janë fletë vertikale
        Assert.All(sheets, s => Assert.True(s.Format.H > s.Format.W, $"{s.Code} {s.Format.Name}"));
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
