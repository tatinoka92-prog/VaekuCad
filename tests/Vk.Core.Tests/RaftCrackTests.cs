using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plasaritja e radierit (EC2 7.3.4): formula me shifra me dorë, hekuri që shtohet prej saj dhe çfarë thotë kontrolli.</summary>
public class RaftCrackTests
{
    // C30/37, h = 80, d = 74 cm. Ø16/10: x = 183.3 mm, σs = 219.8 MPa, hc,ef = 150 mm, ρp,eff = 1.34%, sr,max = 3.4·52 + 0.17·16/0.0134 = 379.7 mm
    [Theory]
    [InlineData(300, 0.2504)]       // εsm − εcm = 0.6·σs/Es
    [InlineData(400, 0.3789)]       // (293.0 − 93.5)/Es
    public void Width_follows_the_hand_calculation(double m, double wk) => Assert.Equal(wk, Crack.Width(m, 800, 740, new[] { (16.0, 2010.6) }, 30), 0.0005);

    [Fact]
    public void Two_groups_count_with_their_equivalent_diameter()
    {
        // 10Ø16 + 5Ø20: Ø = (10·16² + 5·20²)/(10·16 + 5·20) = 17.54 mm
        double a16 = 10 * Urim.Area(16), a20 = 5 * Urim.Area(20); Assert.Equal((10 * 256 + 5 * 400) / 260.0, Crack.Mean((16, a16), (20, a20)), 1e-6);
        Assert.Equal(0.1135, Crack.Width(300, 800, 740, new[] { (16.0, a16), (20.0, a20) }, 30), 0.0005); Assert.Equal(0, Crack.Width(0, 800, 740, new[] { (16.0, a16) }, 30)); Assert.True(double.IsInfinity(Crack.Width(10, 800, 740, Array.Empty<(double, double)>(), 30)));
    }

    [Fact]
    public void Steel_for_a_width_is_the_smallest_that_holds_and_thicker_bars_need_more()
    {
        double a = Crack.Steel(300, 800, 740, 16, 30, 0.3), b = Crack.Steel(300, 800, 740, 25, 30, 0.3); Assert.Equal(0.3, Crack.Width(300, 800, 740, new[] { (16.0, a) }, 30), 0.001); Assert.True(b > 1.05 * a); Assert.Equal(0, Crack.Steel(300, 800, 740, 16, 30, 0));
    }

    /// <summary>Radier 14 × 14 m, h = 70, nën nëntë kolona 50×50 çdo 6 m, me moment të njëtrajtshëm nga MIDAS: g në të përhershmet, ULS = 1.35·g.</summary>
    static VkProject Raft(double g, double n = 1500)
    {
        var c = new SlabCase(); foreach (double x in new[] { 0.0, 6000, 12000 }) foreach (double y in new[] { 0.0, 6000, 12000 }) c.Col(x, y, 500, n);
        var e = new Element { Id = "R1", Cat = Cat.Foundation, Type = "Radier 70", Role = "", B = 700, BaseLevel = "THEMELI", Outline = new() { new(-1000, -1000, 0), new(13000, -1000, 0), new(13000, 13000, 0), new(-1000, 13000, 0) } }; c.P.Elements.Add(e);
        if (g == 0) return c.P; var at = new List<P2>(); for (double x = -750; x < 13000; x += 500) for (double y = -750; y < 13000; y += 500) at.Add(new(x, y)); int v = (int)Math.Round(g / SlabMoments.Unit);
        var f = new MidasForces { Cases = { "G1" }, Types = { "D" }, Combos = { new("SGJK1", "SGJK", new[] { 1.35 }), new("SGJP1", "SGJP", new[] { 1.0 }) } };
        f.Slabs["R1"] = new SlabMoments { X = at.SelectMany(q => new[] { q.X, q.Y }).ToArray(), A = at.Select(_ => 0.25).ToArray(), U = at.Select(_ => 0.0).ToArray(), Base = true, F = { at.SelectMany(_ => new[] { v, v, 0 }).ToArray() } }; c.P.Results = f; return c.P;
    }
    static SlabFloorDesign Run(VkProject p, Urim r) => SlabDesign.Run(p, r.For(p.Info), null, f => f.Lowest).Single(f => f.Raft);
    static List<CheckLine> Lines(VkProject p, Urim r) => Checker.Run(p, r.For(p.Info)).Where(c => c.Ids.Contains("R1")).SelectMany(c => c.Lines).ToList();

    [Fact]
    public void The_raft_mesh_holds_the_crack_under_the_quasi_permanent_moment()
    {
        var p = Raft(260); Urim on = new() { SlabMidas = 1 }, off = new() { SlabMidas = 1, RaftCrack = 0 }; var a = Run(p, on).Panels.Single(); var b = Run(p, off).Panels.Single();
        for (int j = 0; j < 2; j++)
        {
            Assert.Equal(260, a.MqMesh[j], 1.0); Assert.True(a.ProvBot(j) > b.ProvBot(j) * 1.05); Assert.InRange(Crack.Width(260, 700, a.DMesh[j], new[] { (a.Bot[j].D, a.ProvBot(j)) }, 30), 0.15, 0.3005);
            Assert.True(Crack.Width(260, 700, a.DMesh[j], new[] { (b.Bot[j].D, b.ProvBot(j)) }, 30) > 0.3); Assert.Equal(a.Bot[j], a.Top[j]);
        }
        Assert.Equal(0, b.MqMesh[0]);
    }

    [Fact]
    public void Every_place_with_extras_holds_the_crack_too_and_the_check_says_the_widest()
    {
        var p = Raft(330); var r = new Urim { SlabMidas = 1 }; var fd = Run(p, r); var need = fd.Needs.Where(n => n.Mq > 1).ToList(); Assert.Contains(need, n => n.Kind == "kolona"); Assert.Contains(need, n => n.Kind == "hapësira");
        var wk = need.Select(n => Crack.Width(n.Mq, 700, n.D, new[] { (n.Dia, n.Now) }, 30)).ToList(); Assert.All(wk, w => Assert.InRange(w, 0.01, 0.305)); var line = Lines(p, r).Single(l => l.Name.StartsWith("Plasaritja")); Assert.True(line.Ok); Assert.Contains($"wk = {Num.F(wk.Max(), "0.00")} mm", line.Value); Assert.Equal("≤ 0.3 mm", line.Limit);
        Assert.DoesNotContain(Lines(p, new Urim { SlabMidas = 1, RaftCrack = 0 }), l => l.Name.StartsWith("Plasaritja")); Assert.Contains(fd.Notes, n => n.StartsWith("Plasaritja (EC2 7.3.4): wk ≤ 0.3 mm") && n.Contains("MIDAS"));
    }

    [Fact]
    public void When_the_densest_mesh_is_not_enough_the_check_fails()
    {
        var p = Raft(420); var line = Lines(p, new Urim { SlabMidas = 1 }).Single(l => l.Name.StartsWith("Plasaritja")); Assert.False(line.Ok); Assert.NotEqual("", line.Fix);
    }

    [Fact]
    public void A_weaker_mesh_by_hand_is_told()
    {
        var p = Raft(260); p.Manual.Set("soletë", "R1", new Dictionary<string, string> { ["poshtë X"] = "Ø14/20", ["sipër X"] = "Ø14/20" }); var line = Lines(p, new Urim { SlabMidas = 1 }).Single(l => l.Name.StartsWith("Plasaritja")); Assert.False(line.Ok); Assert.Contains("te rrjeta", line.Name);
    }

    [Fact]
    public void Without_midas_the_moment_comes_from_the_own_design_divided_to_service()
    {
        var p = Raft(0); var r = new Urim(); var pd = Run(p, r).Panels.Single(); double most = Math.Max(pd.MSpan[0], pd.MidTop[0]); Assert.InRange(pd.MqMesh[0] / most, 0.5 / 1.4 - 1e-6, 1 / 1.4 + 1e-6); Assert.DoesNotContain(Run(p, r).Notes, n => n.StartsWith("Plasaritja") && n.Contains("MIDAS"));
    }

    [Fact]
    public void The_limit_can_be_tighter_for_water()
    {
        var p = Raft(260); double a = Run(p, new Urim { SlabMidas = 1 }).Panels[0].ProvBot(0), b = Run(p, new Urim { SlabMidas = 1, RaftCrack = 0.2 }).Panels[0].ProvBot(0); Assert.True(b > a * 1.1);
    }
}
