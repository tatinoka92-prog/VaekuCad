using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shpimi te fundi i lirë dhe te qoshja e murit: ku ka nyje, sa është copa e ngarkuar, perimetri me dorë dhe ngarkesa e saj.</summary>
public class WallNodeTests
{
    static PlanSheet.CutEl Cut(string mark, double x0, double y0, double x1, double y1, bool column = false) => new(new() { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) }, column, mark, "", new((x0 + x1) / 2, (y0 + y1) / 2), false, "", false) { Id = mark };
    static List<WallNode> Nodes(double d, params PlanSheet.CutEl[] all) => WallNode.Of(all.Where(x => !x.Column).ToList(), all.Where(x => x.Column).ToList(), d);

    [Fact]
    public void A_free_wall_has_two_ends_of_one_and_a_half_d()
    {
        var l = Nodes(400, Cut("M1", 0, -150, 5000, 150)); Assert.Equal(2, l.Count); Assert.All(l, n => { Assert.False(n.Corner); Assert.Equal("fund muri", n.Type); Assert.Equal(1.35, n.Beta); Assert.Equal("M1", n.At.Mark); Assert.Equal(600 * 300, Math.Abs(Geo.Area(n.At.Poly)), 1.0); });
        var a = l.Single(n => n.Tip.X < 1); Assert.True(a.Tip.Len < 1); Assert.True((a.Arms[0].U - new P2(1, 0)).Len < 1e-6); Assert.True(a.Blind(new P2(700, 500))); Assert.False(a.Blind(new P2(500, 500))); Assert.True(a.Into(new P2(1, 0))); Assert.False(a.Into(new P2(-1, 0)));
    }

    [Fact]
    public void A_short_wall_is_checked_whole_and_an_end_at_a_column_is_not_free()
    {
        Assert.Empty(Nodes(400, Cut("M1", 0, -150, 1100, 150))); var l = Nodes(400, Cut("M1", 0, -150, 5000, 150), Cut("K1", -500, -250, 0, 250, column: true)); Assert.Equal(5000, Assert.Single(l).Tip.X, 1.0);
    }

    [Fact]
    public void A_box_core_has_four_corners_and_a_tee_only_its_ends()
    {
        var core = new[] { Cut("KAFAZI – MURI 1", 0, 0, 3000, 250), Cut("KAFAZI – MURI 2", 0, 2750, 3000, 3000), Cut("KAFAZI – MURI 3", 0, 250, 250, 2750), Cut("KAFAZI – MURI 4", 2750, 250, 3000, 2750) }; var l = Nodes(400, core);
        Assert.Equal(4, l.Count); Assert.All(l, n => { Assert.True(n.Corner); Assert.Equal(1.20, n.Beta); Assert.Equal("KAFAZI", n.At.Mark); Assert.Equal(600 * 600, Math.Abs(Geo.Area(n.At.Poly)), 5.0); });
        Assert.Equal(new[] { (0.0, 0.0), (0, 3000), (3000, 0), (3000, 3000) }, l.Select(n => (Math.Round(n.Tip.X), Math.Round(n.Tip.Y))).OrderBy(q => q));
        // dera lë dy copa 45 cm: qoshja mbetet një, skaji te dera nuk është qoshe e dytë
        var door = Nodes(400, Cut("KAFAZI – MURI 1", 0, 0, 450, 250), Cut("KAFAZI – MURI 1", 2550, 0, 3000, 250), core[1], Cut("KAFAZI – MURI 3", 0, 0, 250, 3000), Cut("KAFAZI – MURI 4", 2750, 0, 3000, 3000));
        Assert.Equal(new[] { (0.0, 0.0), (0, 3000), (3000, 0), (3000, 3000) }, door.Select(n => (Math.Round(n.Tip.X), Math.Round(n.Tip.Y))).OrderBy(q => q));
        // e njëjta kur boshtet takohen, dhe kur muri i parë është ai që mbaron te faqja
        foreach (var other in new[] { new[] { Cut("A1", 125, 0, 3000, 250), Cut("A2", 0, 125, 250, 3000) }, new[] { Cut("A1", 250, 0, 3000, 250), Cut("A2", 0, 0, 250, 3000) } }) { var one = Assert.Single(Nodes(400, other).Where(n => n.Corner)); Assert.True(one.Tip.Len < 1); Assert.Equal(3, Nodes(400, other).Count); }
        // T: muri i dytë vjen në mes të të parit
        var tee = Nodes(400, Cut("M1", 0, 0, 5000, 250), Cut("M2", 2400, 250, 2650, 4000)); Assert.Equal(3, tee.Count); Assert.DoesNotContain(tee, n => n.Corner);
    }

    [Theory]
    [InlineData("M1,M2", "M1+M2")] [InlineData("M10,M2,M1", "M1…M10")] [InlineData("KAFAZI – MURI 1,KAFAZI – MURI 2", "KAFAZI")] [InlineData("M3", "M3")]
    public void Marks_stay_short(string all, string want) => Assert.Equal(want, WallNode.Marks(all.Split(',')));

    [Fact]
    public void The_end_takes_the_slab_that_is_nearer_to_it_than_to_the_rest_of_the_wall()
    {
        // pllaka −2.0 … 7.0 × ±1.5 m, d = 40: copa 0.6 m → 2.6 × 3.0 = 7.8 m²; mbështetja tjetër në x = −2.0 merr gjysmën e hapësirës para fundit
        var n = Nodes(400, Cut("M1", 0, -150, 5000, 150)).Single(x => x.Tip.X < 1); bool In(P2 q) => q.X is > -2000 and < 7000 && q.Y is > -1500 and < 1500; var wall = new List<P2> { new(0, -150), new(5000, -150), new(5000, 150), new(0, 150) };
        Assert.Equal(7.8, n.Tributary(In, new[] { wall }), 0.35); var beam = new List<P2> { new(-2200, -1500), new(-2000, -1500), new(-2000, 1500), new(-2200, 1500) }; Assert.Equal((1.0 + 0.6) * 3.0, n.Tributary(In, new[] { wall, beam }), 0.45);
    }

    [Fact]
    public void The_corner_counts_only_the_slab_outside_the_angle()
    {
        // L me krahë 4 m, d = 40, pllaka 2 m jashtë: krahët 0.6 × 2.0 + 0.6 × 2.0 + këndi 2.0 × 2.0 + vetë copa 0.36 = 6.76 m²
        var w1 = Cut("M1", 0, 0, 4000, 250); var w2 = Cut("M2", 0, 250, 250, 4000); var n = Nodes(400, w1, w2).Single(x => x.Corner); bool In(P2 q) => q.X > -2000 && q.Y > -2000 && q.X < 6000 && q.Y < 6000;
        Assert.Equal(6.76, n.Tributary(In, new IReadOnlyList<P2>[] { w1.Poly, w2.Poly }), 0.45);
    }

    // ================================================================= te soleta

    /// <summary>Soletë pa trarë 12 × 12 m, h = 25, me kolona te qoshet dhe në mes të anëve, dhe një mur 25 cm në mes.</summary>
    static SlabCase Flat(double x0 = 4000, double x1 = 8000)
    {
        var c = new SlabCase(); foreach (var (x, y) in new[] { (0.0, 0.0), (6000, 0), (12000, 0), (0, 6000), (12000, 6000), (0, 12000), (6000, 12000), (12000, 12000) }) c.Col(x, y, 500); c.Wall(x0, 6000, x1, 6000); return c.Slab(250, 0, -300, -300, 12300, -300, 12300, 12300, -300, 12300);
    }

    [Fact]
    public void A_flat_slab_is_checked_at_the_free_ends_with_the_u_shaped_perimeter()
    {
        var fd = Flat().Run(); var z = fd.Punch.Where(x => x.Wall).ToList(); Assert.Equal(2, z.Count); double q = fd.Panels.First().PEd;
        Assert.All(z, x =>
        {
            Assert.Equal(1.35, x.Beta); Assert.Equal(250 + 2 * 1.5 * x.D, x.U0, 5.0); Assert.Equal(x.U0 + Math.PI * 2 * x.D, x.U1, 0.01 * x.U1); Assert.StartsWith("fundi i murit", x.Name);
            // të dy fundet janë njësoj; mbi mur shkon më pak se fusha 6 × 6 m
            Assert.InRange(x.VEd, 0.2 * q * 36, 0.8 * q * 36); Assert.False(x.Fail);
        });
        Assert.Equal(z[0].VEd, z[1].VEd, 0.04 * z[0].VEd);
    }

    [Fact]
    public void Nothing_is_checked_where_a_beam_holds_the_end()
    {
        var c = Flat(); c.Beam(4000, 0, 4000, 12000).Beam(8000, 0, 8000, 12000); Assert.DoesNotContain(c.Run().Punch, x => x.Wall);
    }

    [Fact]
    public void The_checker_names_the_wall_end()
    {
        var l = Flat().Lines(); Assert.Contains(l, x => x.Name.Contains("Shpimi")); Assert.True(l.Where(x => x.Name.Contains("Shpimi")).All(x => !x.Name.Contains("kolona  ")));
    }
}
