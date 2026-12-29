using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shpimi i soletës pa trarë me momentin e vërtetë të kolonës (RS-13, EC2 6.4.3(3), (6.39), (6.41)).</summary>
public class PunchMomentTests
{
    const double Grid = 6500, C = 500, H = 280;
    static Urim R(int mode = 2, double q = 3) { var r = Urim.Default.Copy(); r.PunchMoment = mode; r.SpectrumQ = q; r.SlabCrack = 0; return r; }
    static FootAct U(double n, double mb, double mh = 0) => new("U1", false, false, n, mb, mh, 0, 0);
    static FootAct E(double n, double ne, double mbE, double mb = 0) => new("E1", true, false, n, mb, 0, 0, 0, ne, mbE);

    /// <summary>3×3 kolona 50×50 me soletë 28 cm; kolona <paramref name="ix"/>, <paramref name="iy"/> ka forcat e analizës poshtë dhe sipër katit.</summary>
    static PunchZone Zone(Urim r, int ix, int iy, FootAct head, FootAct foot, double deg = 0)
    {
        var x = new SlabCase().Storey(); foreach (int i in Enumerable.Range(0, 3)) foreach (int j in Enumerable.Range(0, 3)) { x.Col(Grid * i, Grid * j, C); x.Col(Grid * i, Grid * j, C, above: true); }
        x.Slab(H, 0, -300, -300, 13300, -300, 13300, 13300, -300, 13300); var at = new P2(Grid * ix, Grid * iy);
        foreach (var e in x.P.Of(Cat.Column).Where(e => (e.P1.XY - at).Len < 1)) { e.Angle = deg * Math.PI / 180; e.Req = new Requirement { NEd = 1000, AsLong = 2500, Source = "demo", Heads = e.P1.Z < 1 ? new() { head } : null, Feet = e.P1.Z < 1 ? null : new() { foot } }; }
        return SlabDesign.Run(x.P, r).First(f => f.Punch.Count > 0).Punch.Single(z => (z.Col.C - at).Len < 10);
    }

    [Fact]
    public void Beta_of_an_inner_column_follows_the_formula_of_the_code()
    {
        // V = 1900 − 1000 = 900 kN, M = 110 − (−90) = 200 kNm; W1 = c²/2 + c² + 4cd + 16d² + 2πdc
        var z = Zone(R(), 1, 1, U(1900, 110), U(1000, -90)); double d = z.D, w = C * C / 2 + C * C + 4 * C * d + 16 * d * d + 2 * Math.PI * d * C, u = 4 * C + 4 * Math.PI * d;
        Assert.Equal(900, z.VEd, 3); Assert.Equal(u, z.U1, 0); Assert.Equal(1 + 0.6 * 200e6 / 900e3 * u / w, z.Beta, 2); Assert.Equal("U1", z.Combo);
        // kolona e rrotulluar 90° me momentin sipas h jep të njëjtën gjë; pa moment mbetet 1.15 dhe forca e llogaritjes
        var t = Zone(R(), 1, 1, U(1900, 0, 110), U(1000, 0, -90), 90); Assert.Equal(z.Beta, t.Beta, 3);
        var off = Zone(R(0), 1, 1, U(1900, 110), U(1000, -90)); Assert.Equal(1.15, off.Beta, 6); Assert.Equal("", off.Combo); Assert.Equal(1.15, Zone(R(), 1, 1, U(1100, 0), U(1000, 0)).Beta, 6);
    }

    [Fact]
    public void Quake_moment_goes_with_the_full_displacements_but_not_over_what_the_slab_holds()
    {
        double B(int mode, double q, double m) => Zone(R(mode, q), 1, 1, E(1900, 0, m), E(1000, 0, m)).Beta; double one = B(1, 3, 40), three = B(2, 3, 40);
        // 80 kNm nga analiza → × 3 = 240 kNm, ose sa mban hekuri i soletës në c + 3h
        Assert.InRange(one, 1.15, 1.3); Assert.InRange((three - 1) / Math.Max(one - 1, 1e-6), 1.2, 3.01); double cap = B(2, 3, 300); Assert.Equal(cap, B(2, 4, 300), 3); Assert.True(B(1, 3, 300) <= cap + 1e-6);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, 1)]
    public void Wind_tells_the_sign_of_the_column_moments(int sb, int sh)
    {
        // kolona 3 m, njëra e kthyer 90°: era +X dhe +Y e rrit momentin nga lart (−15) poshtë (+15) në drejtimin e saj; marrëveshja e MIDAS-it mund ta kthejë shenjën
        var p = new VkProject(); var f = new MidasForces { Cases = { "G1", "WX", "WY" }, Types = { "D", "W", "W" } };
        foreach (var (id, deg) in new[] { ("K1", 0.0), ("K2", 90.0) })
        {
            p.Elements.Add(new Element { Id = id, Cat = Cat.Column, B = 400, H = 600, Angle = deg * Math.PI / 180, P2 = new P3(0, 0, 3000) }); var b = new P2(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));
            double[] F(P2 dir) { double mb = 15 * sb * b.Dot(dir), mh = 15 * sh * b.Perp.Dot(dir); return new[] { 0, 0, 0, 0, mb, mh, 0, 0, 0, 0, -mb, -mh }; } f.Members[id] = new MemberForces { S = new[] { 0.0, 3000 }, F = { new double[12], F(new(1, 0)), F(new(0, 1)) } };
        }
        Assert.Equal(new double[] { sb, sh, 1 }, ForceDesign.Turns(p, f)); f.Cases[1] = "P1"; f.Cases[2] = "P2"; Assert.Equal(0, ForceDesign.Turns(p, f)[2]);
    }

    [Fact]
    public void An_edge_column_counts_the_moment_that_pushes_outwards()
    {
        // skaji majtas (u = −): momenti brenda soletës e afron forcën te qendra e perimetrit, ai jashtë e largon
        var inn = Zone(R(), 0, 1, U(1500, 140), U(1000, 0)); var ou = Zone(R(), 0, 1, U(1500, -90), U(1000, 0)); Assert.Equal("anësore", inn.Type); Assert.Equal(1.4, inn.Beta, 6); Assert.True(ou.Beta > 1.6, $"{ou.Beta}");
    }
}
