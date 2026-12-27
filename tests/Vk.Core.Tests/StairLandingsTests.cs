using Vk.Core.Analysis;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Sheshpushimi i modeluar në Revit si dysheme: merret si pushim i shkallës, jo si soletë pa plan.</summary>
public class StairLandingsTests
{
    static VkProject Model(double z = 1500, double t = 180)
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "P", Elev = 0 }); p.Levels.Add(new Level { Name = "K1", Elev = 3000 });
        Element Flight(string id, double x, double y0, double y1, double z0, double z1) => new()
        {
            Id = id, Cat = Cat.Stair, Type = "Shkallë", B = 180, Steps = 9, P1 = new P3(x, y0, z0), P2 = new P3(x, y1, z1),
            Outline = new() { new(x - 600, y0, z0), new(x + 600, y0, z0), new(x + 600, y1, z0), new(x - 600, y1, z0) },
        };
        p.Elements.Add(Flight("A", 600, 0, 2400, 0, z)); p.Elements.Add(Flight("B", 1900, 2400, 0, z, 3000));
        p.Elements.Add(new Element { Id = "L", Cat = Cat.Slab, Type = "S18_pushim", B = t, Outline = new() { new(0, 2400, z), new(2500, 2400, z), new(2500, 3700, z), new(0, 3700, z) } });
        return p;
    }

    [Fact]
    public void Floor_between_two_flights_becomes_a_landing_and_is_reinforced()
    {
        var p = Model(); var log = new List<string>();
        Assert.Equal(1, StairLandings.Normalize(p, log));
        Assert.Single(log); Assert.Equal(Cat.Stair, p.Elements.Single(e => e.Id == "L").Cat);
        var fl = StairDesign.Flights(p, new Urim());
        Assert.True(fl.Single(f => f.Id == "A").Upper.Landing); Assert.True(fl.Single(f => f.Id == "B").Lower.Landing);
        Assert.Contains(StairDesign.Run(p, new Urim()), s => s.Ids.Contains("L") && s.LandingBars.Count > 0);
        Assert.Equal(0, StairLandings.Normalize(p, log));   // herën e dytë s'ka çfarë të kthejë
    }

    [Fact]
    public void Slab_of_a_level_or_with_one_flight_stays_a_slab()
    {
        var near = Model(2500); Assert.Equal(0, StairLandings.Normalize(near, new()));   // 50 cm nën kat: soletë e ulur
        var one = Model(); one.Elements.RemoveAll(e => e.Id == "B"); Assert.Equal(0, StairLandings.Normalize(one, new()));
        var thick = Model(t: 400); Assert.Equal(0, StairLandings.Normalize(thick, new()));
    }
}
