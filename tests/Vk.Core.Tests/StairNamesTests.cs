using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shkallët pa markë (nga Revit-i): SHK1, SHK2, … për shkallë të ndryshme, i njëjti emër për të njëjtat; "LART", vija e prerjes, trau i supozuar.</summary>
public class StairNamesTests
{
    static VkProject Bare() { var p = Demo.StairTypes(); foreach (var e in p.Of(Cat.Stair)) e.Mark = ""; return p; }

    [Fact]
    public void Stairs_without_a_mark_get_their_own_names_and_a_name_is_shared_only_by_equal_stairs()
    {
        var was = Demo.StairTypes().Of(Cat.Stair).ToDictionary(e => e.Id, e => e.Mark); var p = Bare(); var now = StairTowers.Marks(p);
        Assert.Equal(was.Count, now.Count); Assert.All(now.Values, m => Assert.Matches(@"^SHK\d+$", m));
        // çdo shkallë e vërtetë ka një emër të vetëm dhe numrat vijnë radhazi nga 1
        Assert.All(was.GroupBy(x => x.Value), g => Assert.Single(g.Select(x => now[x.Key]).Distinct()));
        var names = now.Values.Distinct().OrderBy(m => m, NaturalComparer.Instance).ToList(); Assert.True(names.Count >= 7, string.Join(" ", names));
        Assert.Equal(Enumerable.Range(1, names.Count).Select(i => $"SHK{i}"), names);
        // projektimi përdor të njëjtët emra
        var runs = StairDesign.Run(p, new Urim()).Select(c => c.Mark).ToHashSet(); Assert.Subset(names.ToHashSet(), runs); Assert.True(runs.Count > 3, string.Join(" ", runs));
    }

    [Fact]
    public void A_given_mark_stays_and_the_unnamed_landing_takes_the_mark_of_its_stair()
    {
        var p = Demo.StairTypes(); var one = p.Of(Cat.Stair).Where(e => e.Mark == "SHK1").ToList(); var landing = one.First(e => !StairForms.IsFlight(e)); landing.Mark = "";
        Assert.Equal("SHK1", StairTowers.MarkOf(p, landing)); Assert.Equal("SHK1", StairTowers.Marks(p)[landing.Id]);
        p = Bare(); foreach (var e in p.Of(Cat.Stair).Where(e => one.Any(o => o.Id == e.Id))) e.Mark = "SHK2";
        var m = StairTowers.Marks(p); Assert.All(one, e => Assert.Equal("SHK2", m[e.Id])); Assert.Contains("SHK1", m.Values); Assert.DoesNotContain(m, x => x.Value == "SHK2" && one.All(o => o.Id != x.Key));
    }

    [Fact]
    public void Two_unnamed_stairs_two_metres_apart_are_not_one_stair()
    {
        Element F(string id, double x, double y, int steps, string mark = "") => new()
        {
            Id = id, Cat = Cat.Stair, Type = "VK Shkallë monolite 18 cm", Mark = mark, B = 1200, H = 180, Steps = steps, P1 = new P3(x, y + 600, 0), P2 = new P3(x + (steps - 1) * 280, y + 600, steps * 170),
            Outline = new() { new(x, y, 0), new(x + (steps - 1) * 280, y, 0), new(x + (steps - 1) * 280, y + 1200, 0), new(x, y + 1200, 0) },
        };
        var p = Demo.LongBeam(3); p.Elements.Add(F("a", 0, 1000, 10)); p.Elements.Add(F("b", 0, 1000 + 1200 + 1900, 16));
        var m = StairTowers.Marks(p); Assert.Equal("SHK1", m["b"]); Assert.Equal("SHK2", m["a"]);          // nga lart
        foreach (var e in p.Of(Cat.Stair)) e.Mark = "S1"; Assert.Single(StairTowers.Spots(p.Of(Cat.Stair)).Values.Distinct());     // marka e dhënë: e njëjta shkallë deri 3 m
    }

    [Fact]
    public void The_plan_says_up_at_the_first_flight_and_cuts_it_and_shows_the_supposed_beam_in_red()
    {
        var p = Demo.StairTypes(); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>()); var s = Pipeline.PlanSheets(p, r, new List<string>())[0]; var d = s.Content;
        var up = d.Items.OfType<Text>().Where(t => t.S == "LART").ToList(); int stairs = p.Of(Cat.Stair).Select(e => e.Mark).Distinct().Count();
        Assert.True(up.Count >= stairs, $"{up.Count} LART, {stairs} shkallë"); Assert.All(up, t => Assert.True(t.H > 1.75));
        // pranë kuotës ku nis shkalla
        var zero = d.Items.OfType<Text>().Where(t => t.S.StartsWith('±') || t.S.StartsWith('+')).ToList(); Assert.All(up, t => Assert.Contains(zero, z => (z.At - t.At).Len < 16));
        // vija e prerjes: dy vija të thyera për krah
        int cuts = d.Items.OfType<PLine>().Count(l => !l.Closed && l.Pts.Count == 6 && l.Layer == Layers.Thin); Assert.True(cuts >= 8, $"{cuts} vija"); Assert.Equal(0, cuts % 2);
        Assert.Contains(d.Items.OfType<PLine>(), l => l.Closed && l.Layer == Layers.PlanAssumed); Assert.Contains(d.Items.OfType<Text>(), t => t.S.Contains("supozuar") && t.Layer == Layers.PlanAssumed);
        Assert.Equal("HIDDEN", Layers.All.Single(l => l.Name == Layers.PlanAssumed).Ltype);
        Assert.Contains(d.Items.OfType<Text>(), t => t.S.StartsWith("Tra i supozuar"));
        var q = Demo.LongBeam(3); Pipeline.Detail(q, r, new List<string>());
        Assert.DoesNotContain(Pipeline.PlanSheets(q, r, new List<string>()).SelectMany(x => x.Content.Items), i => i.Layer == Layers.PlanAssumed || i is Text { S: "LART" });
    }
}
