using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Hapjet në soletë: shufrat anash (EC2 9.3.1.4), hapësira përtej hapjes së ngushtë.</summary>
public class SlabHoleTests
{
    [Fact]
    public void Bars_beside_a_hole_replace_the_ones_it_cuts()
    {
        var m = Room(6000, 6000).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150).Hole(1500, 2000, 4500, 2000, 4500, 4000, 1500, 4000); var fd = m.Run(); var p = Assert.Single(fd.Panels);
        // hapje 3.0 × 2.0 m: në çdo anë ≥ gjysma e hekurit të prerë, 2 m × As për shufrat X dhe 3 m × As për ato Y
        for (int j = 0; j < 2; j++)
        {
            double wide = Math.Abs(p.W[j].X) > 0.9 ? 2.0 : 3.0; var sides = fd.Sets.Where(s => s.Role == SlabSet.Trim && s.Layer == SlabLayer.Bottom && Math.Abs(s.W.Dot(p.W[j])) > 0.9).ToList(); Assert.Equal(2, sides.Count);
            Assert.All(sides, s => Assert.True(s.Count * Urim.Area(s.Dia) >= p.AsBot[j] * wide / 2 - 1, $"{s.Count}Ø{s.Dia} {p.AsBot[j] * wide / 2:0}"));
        }
    }

    [Fact]
    public void A_narrow_hole_does_not_turn_the_span_into_a_cantilever()
    {
        var p = Assert.Single(Room(6000, 6000).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150).Hole(2700, 2700, 3300, 2700, 3300, 3300, 2700, 3300).Run().Panels);
        Assert.All(p.Kind, k => Assert.Equal("hapësirë", k)); Assert.All(p.Ln, l => Assert.Equal(5700, l, 5.0));
    }
}
