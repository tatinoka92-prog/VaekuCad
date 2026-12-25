using Vk.Core;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shpimi te kolonat e kthyera: përmasat janë të faqeve të veta, jo projeksioni mbi rrjetën e hekurit.</summary>
public class PunchSkewTests
{
    static readonly P2[] W = { new(1, 0), new(0, 1) };
    static List<P2> Rect(double b, double h, double deg) => new List<P2> { new(-b / 2, -h / 2), new(b / 2, -h / 2), new(b / 2, h / 2), new(-b / 2, h / 2) }.Select(q => q.Rot(deg * Math.PI / 180)).ToList();
    static double Ex(List<P2> q, P2 d) => q.Max(x => x.Dot(d)) - q.Min(x => x.Dot(d));

    [Theory]
    [InlineData(0)] [InlineData(21.3)] [InlineData(45)] [InlineData(75)] [InlineData(-30)] [InlineData(90)]
    public void Kolona_e_kthyer_matet_sipas_faqeve_te_veta(double deg)
    {
        var q = Rect(400, 600, deg); var o = SlabDesign.OwnAxes(q, W); var m = new[] { Ex(q, o[0]), Ex(q, o[1]) }.OrderBy(x => x).ToList();
        Assert.Equal(400, m[0], 3); Assert.Equal(600, m[1], 3); Assert.True(Math.Abs(o[0].Dot(W[0])) >= Math.Abs(o[1].Dot(W[0])) - 1e-9); Assert.Equal(0, o[0].Dot(o[1]), 6);
    }

    [Fact]
    public void Rrethi_dhe_seksioni_sipas_rrjetes_mbajne_drejtimet_e_rrjetes()
    {
        var c = Enumerable.Range(0, 32).Select(i => new P2(300, 0).Rot(i * Math.PI / 16)).ToList(); Assert.Equal(W, SlabDesign.OwnAxes(c, W)); Assert.Equal(W, SlabDesign.OwnAxes(Rect(500, 500, 0), W));
    }
}
