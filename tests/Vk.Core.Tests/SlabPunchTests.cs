using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Shpimi: perimetri pas hapjeve (EC2 6.4.2(3)) dhe kufiri kmax me kunja (6.4.5(1)).</summary>
public class SlabPunchTests
{
    static SlabCase Grid(double h, double c, double l, double[]? hole = null)
    {
        var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2, 3 }) foreach (int k in new[] { 0, 1, 2, 3 }) m.Col(i * l, k * l, c); m.Slab(h, 0, -300, -300, 3 * l + 300, -300, 3 * l + 300, 3 * l + 300, -300, 3 * l + 300);
        return hole is null ? m : m.Hole(hole);
    }
    static PunchZone At(SlabCase m, double x, double y) => m.Run().Punch.Single(z => (z.Col.C - new P2(x, y)).Len < 1);

    [Fact]
    public void A_hole_beside_the_column_shortens_the_control_perimeter()
    {
        var a = At(Grid(250, 400, 6000), 6000, 6000); Assert.Equal(1600 + 4 * Math.PI * a.D, a.U1, 1.0);
        // hapje 60×60 ngjitur me faqen: tangjentet ±56.3°; pika e tyre në perimetrin 2d dhe harku deri aty
        var b = At(Grid(250, 400, 6000, new double[] { 6200, 5700, 6800, 5700, 6800, 6300, 6200, 6300 }), 6000, 6000);
        double r = 2 * b.D, cs = 200 / Math.Sqrt(200 * 200 + 300 * 300), sn = 300 / Math.Sqrt(200 * 200 + 300 * 300), q = 200 * (cs + sn), t = q + Math.Sqrt(q * q - 80000 + r * r), arc = Math.Atan2(t * sn - 200, t * cs - 200) * r;
        Assert.Equal(1600 + 4 * Math.PI * b.D - (400 + 2 * arc), b.U1, 40.0); Assert.Equal(1200, b.U0, 30.0);
        // 10 herë d larg: asnjë ndikim
        var far = At(Grid(250, 400, 6000, new double[] { 8100, 7700, 8700, 7700, 8700, 8300, 8100, 8300 }), 6000, 6000); Assert.Equal(1600 + 4 * Math.PI * far.D, far.U1, 1.0);
    }

    [Fact]
    public void Studs_do_not_help_above_kmax()
    {
        var m = Grid(200, 450, 8000); var z = At(m, 8000, 8000); Assert.True(z.VEd0 <= z.VRdMax); Assert.True(z.VEd1 > 1.5 * z.VRdc, $"{z.VEd1:0.00} {z.VRdc:0.00}");
        Assert.True(z.Fail); Assert.Contains(m.Lines(), l => !l.Ok && l.Name.StartsWith("Shpimi në u1"));
        m.Rules = new Urim { PunchKMax = 3 }; Assert.DoesNotContain(m.Lines(), l => !l.Ok && l.Name.StartsWith("Shpimi në u1"));
    }
}
