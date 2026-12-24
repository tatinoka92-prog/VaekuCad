using Xunit;

namespace Vk.Core.Tests;

/// <summary>Bashkimi, prerja dhe ndryshimi i sipërfaqeve në plan.</summary>
public class Region2Tests
{
    static List<P2> Box(double x, double y, double w, double h, double rot = 0) =>
        new[] { new P2(0, 0), new P2(w, 0), new P2(w, h), new P2(0, h) }.Select(q => q.Rot(rot) + new P2(x, y)).ToList();
    static Region2.Set S(params List<P2>[] l) => Region2.Of(l);
    static void Near(double a, double b) => Assert.True(Math.Abs(a - b) < Math.Max(5, Math.Abs(a) * 1e-4), $"{a} {b}");

    [Theory]
    [InlineData(0)]
    [InlineData(0.37)]
    [InlineData(1.2)]
    public void Two_boxes(double rot)
    {
        var a = S(Box(0, 0, 1000, 1000, rot)); var b = S(Box(0, 0, 500, 3000, rot));   // një qoshe dhe një vijë e përbashkët
        Near(2_000_000, Region2.Area(Region2.Union(new[] { a, b }))); Near(500_000, Region2.Area(Region2.And(new[] { a }, new[] { b })));
        Near(500_000, Region2.Area(Region2.Minus(new[] { a }, new[] { b })));
        Assert.Single(Region2.Union(new[] { a, b }));
        Assert.Equal(6, Region2.Union(new[] { a, b })[0].Count);
    }

    [Fact]
    public void A_hole_is_clockwise_and_an_island_stays()
    {
        var slab = S(Box(0, 0, 10000, 8000)); var hole = S(Box(2000, 2000, 3000, 3000)); var col = S(Box(3000, 3000, 500, 500));
        var r = Region2.Minus(new[] { slab }, new[] { hole });
        Assert.Equal(2, r.Count); Assert.Equal(new[] { true, false }, r.OrderByDescending(l => Geo.Area(l)).Select(l => Geo.Area(l) > 0)); Near(71_000_000, Region2.Area(r));
        // çift–tek: konturi me vrimën brenda, pastaj kolona te vrima
        var u = Region2.Union(new[] { S(r.ToArray()), col }); Assert.Equal(3, u.Count); Near(71_250_000, Region2.Area(u));
    }

    [Fact]
    public void Touching_boxes_merge_and_equal_ones_vanish()
    {
        var a = S(Box(0, 0, 1000, 250)); var b = S(Box(1000, 0, 800, 250));
        Assert.Equal(4, Assert.Single(Region2.Union(new[] { a, b })).Count);
        Assert.Empty(Region2.Minus(new[] { a }, new[] { S(Box(0, 0, 1000, 250)) }));
        Near(50_000, Region2.Area(Region2.Combine(new[] { a }, new[] { S(Box(200, 0, 1000, 250)) }, (x, y) => x && !y)));
    }

    [Fact]
    public void Boxes_that_meet_at_one_corner_stay_two_loops()
    {
        var r = Region2.Union(new[] { S(Box(0, 0, 100, 100)), S(Box(100, 100, 100, 100)) });
        Near(20_000, Region2.Area(r)); Assert.Equal(2, r.Count);
    }

    [Fact]
    public void Many_random_boxes_agree_with_counting_points()
    {
        var rnd = new Random(5);
        for (int k = 0; k < 12; k++)
        {
            Region2.Set R() => S(Box(rnd.Next(0, 3000), rnd.Next(0, 3000), rnd.Next(200, 2500), rnd.Next(200, 2500), rnd.NextDouble() * 3));
            var a = Enumerable.Range(0, 5).Select(_ => R()).ToList(); var b = Enumerable.Range(0, 3).Select(_ => R()).ToList();
            var res = Region2.Of(Region2.Minus(a, b)); int bad = 0;
            for (int i = 0; i < 1500; i++)
            {
                var q = new P2(rnd.NextDouble() * 9000 - 3000, rnd.NextDouble() * 9000 - 3000);
                if (res.Has(q) != (a.Any(s => s.Has(q)) && !b.Any(s => s.Has(q)))) bad++;
            }
            Assert.True(bad <= 1, $"{k}: {bad}");
        }
    }
}
