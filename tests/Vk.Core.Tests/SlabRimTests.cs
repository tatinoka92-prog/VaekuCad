using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shkalla e zë gati gjithë fushën: çfarë mbetet nga soleta, si armohet dhe si shfaqet në plan.</summary>
public class SlabRimTests
{
    /// <summary>Fushë 3×5 m mes trarëve (drita 2.7×4.7 m) me hapje që lë poshtë një rrip me gjerësi <paramref name="strip"/>.</summary>
    static SlabCase Stair(double strip) => SlabCase.Room(3000, 5000).Slab(200, 0, 0, 0, 3000, 0, 3000, 5000, 0, 5000).Hole(250, 150 + strip, 2750, 150 + strip, 2750, 4750, 250, 4750);

    /// <summary>E njëjta, me një fushë të plotë përbri.</summary>
    static SlabCase Room(double strip)
    {
        var c = Stair(strip); var s = c.S; c.Beam(3000, 0, 7000, 0).Beam(3000, 5000, 7000, 5000).Beam(7000, 0, 7000, 5000).Col(7000, 0).Col(7000, 5000).Slab(200, 0, 3000, 0, 7000, 0, 7000, 5000, 3000, 5000); c.S = s; return c;
    }

    static ElementCheck Check(SlabCase c) => Checker.Run(c.P, c.R).Single(x => x.Cat == Cat.Slab && x.Ids.Contains(c.S.Id));

    static int Marks(SlabCase c) => PlanSheet.All(c.P, c.R, () => "K-SP-01", new List<string>()).Sum(s => s.Build(c.P.Info).Items.OfType<Text>().Count(t => t.S == "S20"));

    [Fact]
    public void A_strip_of_35_cm_beside_the_stair_is_reinforced()
    {
        var c = Room(350); var fd = c.Run(); Assert.Equal(2, fd.Panels.Count);
        // shufra të rrjetës që kalojnë nga rripi, poshtë dhe sipër
        foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top }) Assert.Contains(fd.Sets, s => s.Role == SlabSet.Mesh && s.Layer == layer && s.Bars.Any(b => b.S.Y < 500 && b.E.Y < 500 && Math.Min(b.S.X, b.E.X) < 1000));
        var ck = Check(c); Assert.NotEqual(Status.NoRebar, ck.Status); Assert.NotEmpty(ck.Lines);
    }

    [Fact]
    public void A_rim_of_10_cm_is_cast_with_the_beam_and_not_called_unreinforced()
    {
        var c = Room(100); Assert.Single(c.Run().Panels); var ck = Check(c);
        Assert.Equal(Status.Ok, ck.Status); var l = Assert.Single(ck.Lines); Assert.Equal("Buza rreth hapjes", l.Name); Assert.Contains("derdhet me traun", l.Limit);
        // rombi S20 do të binte mbi shkallë: nuk vihet; te fusha ku mbetet soletë po
        Assert.Equal(1, Marks(c)); Assert.Equal(2, Marks(Room(1500)));
        // shufrat rreth hapjes mbeten
        Assert.Contains(c.Run().Sets, s => s.Role == SlabSet.Trim);
    }

    /// <summary>Strehë pa hapje përtej traut të skajit: 35 cm armohet, 15 cm thotë çfarë mungon, jo vetëm "mungon rrjeta".</summary>
    [Fact]
    public void A_strip_beyond_the_edge_beam_is_reinforced_from_30_cm()
    {
        SlabCase Eave(double w) => SlabCase.Room(5000, 5000).Slab(200, 0, 0, 0, 5000, 0, 5000, 5000, 0, 5000).Slab(200, 0, 0, -150 - w, 5000, -150 - w, 5000, 0, 0, 0);
        var c = Eave(350); Assert.Equal(2, c.Run().Panels.Count); var ck = Check(c); Assert.NotEqual(Status.NoRebar, ck.Status); Assert.DoesNotContain(ck.Lines, l => l.Value == "mungon");
        var bad = Check(Eave(150)); var line = Assert.Single(bad.Lines); Assert.False(line.Ok); Assert.Equal("Gjerësia jashtë trarëve", line.Name); Assert.Contains("fshije", line.Fix);
    }
}
