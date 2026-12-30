using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// "Trashësia / seksioni që kalon": prova bëhet te një pjesë e modelit, por duhet të thotë të njëjtën gjë si kontrolli i ndërtesës së tërë –
/// ndryshe propozohet një seksion për një mangësi që projekti nuk e ka.
/// </summary>
public class SectionTrialTests
{
    readonly ITestOutputHelper _out;
    public SectionTrialTests(ITestOutputHelper o) => _out = o;

    static (VkProject P, Urim R, List<ElementCheck> Checks) Built(VkProject src) { var r = Urim.Default.Copy(); var s = PlanSession.Build(src, new PlanFile(), r, new ManualFile()); return (s.P, r, s.Checks); }

    static (string Why, bool Ok) Project(IEnumerable<ElementCheck> checks, Cat cat, IReadOnlyList<string> ids)
    {
        var bad = checks.FirstOrDefault(c => c.Cat == cat && c.Ids.Any(i => ids.Contains(i)) && c.Status == Status.Fail); var l = bad?.Lines.FirstOrDefault(x => !x.Ok); return (l is null ? "" : $"{l.Name}: {l.Value} ({l.Limit})", bad is null);
    }

    /// <summary>Sa elemente të llojit u provuan; çdo provë me seksionin e tanishëm jep verdiktin dhe arsyen e projektit.</summary>
    int Same(VkProject p, Urim r, List<ElementCheck> checks, Cat cat, int most, Func<Element, bool>? only = null)
    {
        int n = 0; var seen = new HashSet<string>();
        foreach (var e in p.Of(cat).Where(e => only?.Invoke(e) ?? true))
        {
            var ids = cat == Cat.Wall ? PlanLevel.Stack(p, e).Select(x => x.Id).ToList() : checks.FirstOrDefault(c => c.Cat == cat && c.Ids.Contains(e.Id))?.Ids.Where(i => i.Length > 0).ToList(); if (ids is null || !seen.Add(string.Join(",", ids)) || !checks.Any(c => c.Cat == cat && c.Ids.Any(i => ids.Contains(i)))) continue;
            var now = SectionSuggest.Try(p, r, new ManualFile(), e, ids, 0, 0); var own = Project(checks, cat, ids); Assert.True(own.Ok == now.Ok && own.Why == now.Why, $"{e.Id} {e.Mark}: projekti \"{own.Why}\", prova {now.Status} \"{now.Why}\""); if (++n >= most) break;
        }
        return n;
    }

    [Theory]
    [InlineData("mure")]
    [InlineData("themele")]
    [InlineData("radier")]
    public void The_trial_of_a_section_says_what_the_project_says(string demo)
    {
        var (p, r, checks) = Built(demo switch { "mure" => Demo.Walls(), "themele" => Demo.Footings(), _ => Demo.Raft() });
        foreach (var (cat, most) in new[] { (Cat.Wall, 12), (Cat.Column, 4), (Cat.Beam, 4) }) _out.WriteLine($"{demo} {cat}: {Same(p, r, checks, cat, most)}");
        if (demo == "mure") Assert.True(Same(p, r, checks, Cat.Wall, 12) >= 4);
        if (demo == "themele") Assert.True(Same(p, r, checks, Cat.Beam, 3, Footings.IsTie) >= 2);      // trarët lidhës e ndajnë mes tyre rrëshqitjen e themeleve
    }

    [Fact]
    public void The_core_inside_the_basement_is_not_taken_for_a_wall_against_the_earth()
    {
        var (p, r, _) = Built(Demo.Walls()); var full = Walls.Build(p, r); var core = full.Stacks.Where(s => s.Kind == WallKind.Core && s.Soil == 0).ToList(); Assert.NotEmpty(core); Assert.Contains(full.Stacks, s => s.Kind == WallKind.Basement);
        // vetëm muret e kafazit, pa ndërtesën: motori nuk di se ku është dheu; me ndërtesën lexon të njëjtën gjë si projekti
        var part = p.With(p.Elements.Where(e => core.Any(s => s.Els.Contains(e))).ToList()); part.Building = p; part.BuildingLoads = new();
        foreach (var s in Walls.Build(part, r).Stacks) { var o = core.Single(x => x.Els.Any(e => s.Els.Contains(e))); Assert.Equal((o.Kind, o.Soil, o.EarthSide), (s.Kind, s.Soil, s.EarthSide)); Assert.Equal(o.Storeys.Select(x => x.SlabDepth), s.Storeys.Select(x => x.SlabDepth)); Assert.Equal(o.FoundTop, s.FoundTop); }
        var all = Takedown.Of(p, r); var mine = Takedown.Of(part, r); foreach (var e in part.Elements) Assert.Equal(all.GetValueOrDefault(e.Id), mine.GetValueOrDefault(e.Id), 6);
    }

    [Fact]
    public async Task A_thicker_wall_is_never_weaker()
    {
        var (p, r, _, _) = await WallForceTests.Solved(WallForceTests.Tower(250, (1500, 1000)), f => f.Quake = 5); var e = p.Elements.First(x => x.Id == "M1-0"); var ids = PlanLevel.Stack(p, e).Select(x => x.Id).ToList(); double last = double.MaxValue;
        foreach (double t in new double[] { 300, 400, 450 }) { var o = SectionSuggest.Try(p, r, new ManualFile(), e, ids, t, 0); _out.WriteLine($"t={t / 10:0} {o.Status} {o.Use:0.000} {o.UseBy} {o.Why}"); Assert.True(o.Use <= last + 0.005, $"t = {t / 10:0} cm: {o.Use:0.00} > {last:0.00}"); last = o.Use; }
    }

    [Fact]
    public async Task The_short_pier_beside_a_door_takes_denser_end_bars_before_a_thicker_wall()
    {
        var (p, r, _, _) = await WallForceTests.Solved(WallForceTests.Tower(250, (1500, 1000)), f => f.Quake = 4); var pl = WallForceTests.Plan(p, r, "M1"); var low = pl.Levels[0]; double se = pl.EndStep(0, r); Assert.InRange(se, 100, 125);
        // hapi i vërtetë i shufrave të skajit, dhe përkulja kalon në çdo prerje
        foreach (var z in low.Zones.Where(z => z.Bars.Count > 1)) { var u = z.Bars.Order().ToList(); Assert.True(u.Zip(u.Skip(1), (a, b) => b - a).Max() <= se + 1); }
        Assert.All(WallStrength.Check(pl, 0, r, p.Results!), x => Assert.True(x.Bends, $"{x.Util:0.00}"));
        // kati sipër nuk ka shufra që mbeten pa vazhdim: secila është mbi një shufër të katit poshtë
        for (int k = 1; k < pl.Levels.Count; k++) foreach (var z in pl.Levels[k].Zones) Assert.All(z.Bars, u => Assert.Contains(pl.Levels[k - 1].Us, q => Math.Abs(q.U - u) < 60));
        // pa forca të mëdha hapi mbetet ai i rregullave
        var (q0, r0, _, _) = await WallForceTests.Solved(WallForceTests.Tower(250, (1500, 1000)), f => f.Quake = 0.5); Assert.Equal(r0.WallEndBarSpacing, WallForceTests.Plan(q0, r0, "M1").EndStep(0, r0));
    }
}
