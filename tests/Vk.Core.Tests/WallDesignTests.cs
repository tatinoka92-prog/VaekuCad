using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

public class WallDesignTests
{
    [Fact]
    public void ContinuousBeamFixedPinned()
    {
        // 1 hapësirë 3 m, e ngulitur poshtë, e lirë në rrotullim lart, q = 10 kPa
        var (m, v) = WallDesign.ContinuousBeam(new[] { 0.0, 3000.0 }, _ => 10, 30);
        double ql2 = 10 * 9;
        Assert.Equal(-ql2 / 8, m[0].M, 2);                 // momenti te baza (faqja nga dheu)
        Assert.Equal(9 * ql2 / 128, m.Max(x => x.M), 1);     // momenti maksimal në hapësirë
        Assert.Equal(5 * 10 * 3 / 8.0, v, 2);                // reaksioni te baza 5qL/8
    }

    [Fact]
    public void ContinuousBeamTriangular()
    {
        // e ngulitur–e lirë me ngarkesë trekëndëshe 0 lart → p0 poshtë: M_baza = −p0·L²/15
        var (m, _) = WallDesign.ContinuousBeam(new[] { 0.0, 3000.0 }, z => 30 * (3000 - z) / 3000, 40);
        Assert.Equal(-30 * 9 / 15.0, m[0].M, 1);
    }

    [Fact]
    public void BasementTypical()
    {
        var r = Urim.Default.For(new ProjectInfo { Concrete = "C30/37", Steel = "B500C" });
        // dy kate bazamenti 3.2 m, toka te soleta lart
        var b = WallDesign.Basement(300, new[] { -6400.0, -3200.0, 0.0 }, 0, r, 25, 50, 8);
        Assert.True(b.MSupport > b.MSpan);
        Assert.True(b.VIn.Dia >= 12 && b.VOut.Dia >= 12);
        Assert.True(Urim.Area(b.VOut.Dia) * 1000 / b.VOut.S >= b.AsOut - 1);
        Assert.True(b.SigmaOut <= b.SigmaMaxOut + 1e-6);
        Assert.True(b.H.S <= 200 && b.H.S >= 100);
        Assert.True(b.VEd < b.VRdc);
    }

    [Fact]
    public void SeismicLimits()
    {
        Assert.Equal(5000, WallDesign.Hcr(3000, 30000, 3000, 10));   // max(lw, hw/6) = 5000 ≤ 2lw, ≤ 2hs
        Assert.Equal(3000, WallDesign.Hcr(3000, 12000, 3000, 4));    // n ≤ 6 → ≤ hs
        Assert.Equal(450, WallDesign.BoundaryLength(2000, 300));      // 1.5·bw
        Assert.Equal(600, WallDesign.BoundaryLength(4000, 250));      // 0.15·lw
        Assert.Equal(160, WallDesign.MinThickness(3200));
        var r = Urim.Default;
        Assert.Equal(100, WallDesign.HoopCrit(242, 16, r));   // min(b0/2 = 121, 175, 8dbL = 128) → poshtë me hapin 25
    }
}
