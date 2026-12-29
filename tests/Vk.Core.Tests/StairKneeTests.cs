using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kryqëzimi i shufrave te gjunjët e shkallës: te soleta që vazhdon shufra zgjatet sa duhet, sado e trashë të jetë pllaka.</summary>
public class StairKneeTests
{
    [Theory, InlineData(160), InlineData(200), InlineData(240), InlineData(280)]
    public void The_bars_reach_the_anchorage_in_the_floor_slab_for_any_thickness(double t)
    {
        var p = Demo.StairTypes(); foreach (var e in p.Of(Cat.Stair)) e.B = t; foreach (var s in p.Of(Cat.Slab)) if (s.B > 0) s.B = Math.Min(s.B, 130);
        var fl = StairDesign.Run(p, Urim.Default.For(p.Info)).SelectMany(c => c.Flights).Where(f => !f.F.Upper.Landing && f.F.Upper.Rest.Length == 0 && !f.F.Upper.Missing).ToList();
        Assert.NotEmpty(fl);
        foreach (var f in fl)
        {
            var b = f.Bars.Single(x => x.Name == "kryesoret poshtë"); double inSlab = b.Path[^1].X - f.F.Lh;
            Assert.True(f.F.Lower.Landing || f.Knee.Got >= f.Knee.Need - 5, $"{f.F.Id} t={t}: {f.Knee.Got:0} < {f.Knee.Need:0}"); Assert.True(inSlab > 0, $"{f.F.Id}: {inSlab:0}");
        }
    }

    [Fact]
    public void Risers_and_goings_are_written_with_one_decimal()
    {
        Assert.Equal("16.7", Num.Step(3000 / 18.0)); Assert.Equal("17", Num.Step(170)); Assert.Equal("30", Num.Step(299.96)); Assert.Equal("17.1", Num.Step(170.8));
    }
}
