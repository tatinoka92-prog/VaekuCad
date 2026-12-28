using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Ulja e soletave me hapësirë/lartësi (EC2 7.4.2, formula 7.16 dhe tabela 7.4N).</summary>
public class SlabDeflTests
{
    static readonly P2 Y = new(0, 1);

    [Fact]
    public void Span_depth_follows_table_7_4N()
    {
        // C30/37: 14 për ρ = 1.5%, 20 për ρ = 0.5% (K = 1.0); konsoli 6 dhe 8
        Assert.Equal(14, Eurocode.SpanDepth(1, 0.015, 30), 0.1); Assert.Equal(20.5, Eurocode.SpanDepth(1, 0.005, 30), 0.1);
        Assert.Equal(5.6, Eurocode.SpanDepth(0.4, 0.015, 30), 0.1); Assert.Equal(30.8, Eurocode.SpanDepth(1.5, 0.005, 30), 0.2);
    }

    [Fact]
    public void Deflection_adds_steel_first_and_goes_red_when_it_is_not_enough()
    {
        CheckLine Ld(SlabCase m) => m.Lines().Single(l => l.Name.StartsWith("Ulja"));
        SlabCase One(double h, double b) => Room(3 * b, b).Slab(h, 0, -150, -150, 3 * b + 150, -150, 3 * b + 150, b + 150, -150, b + 150);
        // 5 m × 15 m, h = 18: l/d = 4.88/0.15 = 32.6; ρ = 0.41% jep 24 × 1.5: kalon vetëm me më shumë hekur poshtë
        var m1 = One(180, 5000); var (p, j) = At(m1.Run(), 7500, 2500, Y); double d = 180 - m1.P.Info.CoverSlab - 5, req = WallDesign.AsBending(p.MSpan[j], d, m1.R);
        Assert.True(Ld(m1).Ok, Ld(m1).Line); Assert.True(p.ProvBot(j) > 1.1 * req, $"{p.ProvBot(j):0} {req:0}");
        Assert.False(Ld(One(140, 6000)).Ok); Assert.True(Ld(Room(6000, 6000).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150)).Ok);
    }
}
