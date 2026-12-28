using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Hekuri minimal sipër dhe shufrat te mbështetja me kënd.</summary>
public class SlabMinTests
{
    static readonly P2 Y = new(0, 1);

    [Theory]
    [InlineData(30)]
    [InlineData(45)]
    public void Bars_at_a_skew_support_stay_in_the_concrete(double deg)
    {
        double t = 6000 / Math.Tan(deg * Math.PI / 180), e = 150 / Math.Sin(deg * Math.PI / 180);
        var m = new SlabCase().Beam(0, 0, 5000, 0).Beam(0, 6000, 5000 + t, 6000).Beam(0, 0, 0, 6000).Beam(5000, 0, 5000 + t, 6000).Col(0, 0).Col(5000, 0).Col(0, 6000).Col(5000 + t, 6000)
            .Slab(180, 0, -150, -150, 5000 + e - 150 * t / 6000, -150, 5000 + t + e + 150 * t / 6000, 6150, -150, 6150);
        var fd = m.Run(); Assert.All(fd.Sets.SelectMany(s => s.Bars), b => { Assert.True(In(b.S), $"{b.S.X:0},{b.S.Y:0}"); Assert.True(In(b.E), $"{b.E.X:0},{b.E.Y:0}"); });
        bool In(P2 q) => fd.Fl.Slabs.Any(s => Geo.Inside(s.Outer, q) || Geo.DistToPoly(s.Outer, q) < 5) || fd.Fl.Beams.Any(b => Geo.Inside(b.Poly, q)) || fd.Fl.Cuts.Any(c => Geo.Inside(c.Poly, q));
    }

    [Fact]
    public void Support_steel_is_never_below_the_minimum()
    {
        var m = new SlabCase(); foreach (double y in new[] { 0.0, 3000, 6000 }) { m.Beam(0, y, 9000, y); m.Col(0, y); m.Col(9000, y); }
        var (p, j) = SlabCase.At(m.Slab(250, 0, 0, -150, 9000, -150, 9000, 6150, 0, 6150).Run(), 4500, 1500, Y);
        // As,min = 0.0015·b·d për C30/37, por jo më shumë se 1.2 herë hekuri i momentit (EC2 9.2.1.1(1), shënimi 2)
        double d = 250 - m.P.Info.CoverSlab - 15; int e = p.MSup[j, 0] > p.MSup[j, 1] ? 0 : 1; double a = WallDesign.AsBending(p.MSup[j, e], d, m.R); Assert.True(a > 0 && a < 0.0015 * 1000 * d); Assert.True(p.AsSup[j, e] >= Math.Min(1.12 * a, 0.0015 * 1000 * d), $"{p.AsSup[j, e]:0} {a:0}");
    }
}
