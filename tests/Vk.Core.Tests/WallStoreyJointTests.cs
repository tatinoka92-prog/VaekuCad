using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Muri që në bodrum vazhdon deri te një mur tjetër dhe sipër mbaron më herët: skaji i çdo kati sipas mureve të atij kati.</summary>
public class WallStoreyJointTests
{
    static readonly Urim R = new();

    static VkProject Model()
    {
        var p = new VkProject();
        foreach (var (n, z) in new[] { ("KATI -1", -3000.0), ("PERDHE", 0), ("KATI 1", 3000), ("KATI 2", 6000) }) p.Levels.Add(new Level { Name = n, Elev = z });
        void Wall(string id, double x0, double y0, double x1, double y1, double z, string b, string t) => p.Elements.Add(new Element
        { Id = id, Cat = Cat.Wall, Type = "M25", B = 250, H = 3000, P1 = new P3(x0, y0, z), P2 = new P3(x1, y1, z), BaseLevel = b, TopLevel = t });
        // bodrumi: muri A 13 m, me murin C në skajin majtas dhe murin e pjerrët B që e takon në mes
        Wall("A0", 0, 0, 13000, 0, -3000, "KATI -1", "PERDHE");
        Wall("C0", 0, 0, 0, 6000, -3000, "KATI -1", "PERDHE");
        Wall("B0", 6000, 0, 8000, 5000, -3000, "KATI -1", "PERDHE");
        // sipër: vetëm nga qoshja me murin e pjerrët djathtas
        foreach (var (k, z, b, t) in new[] { (1, 0.0, "PERDHE", "KATI 1"), (2, 3000, "KATI 1", "KATI 2") })
        {
            Wall($"A{k}", 6000, 0, 13000, 0, z, b, t);
            Wall($"B{k}", 6000, 0, 8000, 5000, z, b, t);
        }
        return p;
    }

    [Fact]
    public void Each_storey_ends_at_the_walls_that_exist_there()
    {
        var res = Walls.Build(Model(), R);
        var a = res.Stacks.Single(s => s.Storeys.Any(x => x.Els.Any(e => e.Id == "A1")));
        Assert.Equal(3, a.Storeys.Count);
        string Other(WallStorey st) => st.Ends[0]!.Other.Storeys.First(x => Math.Abs(x.Z0 - st.Z0) < 1).El.Id;
        Assert.Equal(new[] { "C0", "B1", "B2" }, a.Storeys.Select(Other));
        Assert.All(a.Storeys, st => Assert.Equal("L", st.Ends[0]!.Kind));
        Assert.All(a.Storeys, st => Assert.Null(st.Ends[1]));
        // muri i pjerrët: T mbi murin e bodrumit, qoshe L sipër
        var b = res.Stacks.Single(s => s.Storeys.Any(x => x.Els.Any(e => e.Id == "B1")));
        int end = b.Local(new P2(6000, 0)).X < b.Local(new P2(8000, 5000)).X ? 0 : 1;
        Assert.Equal(new[] { "T", "L", "L" }, b.Storeys.Select(s => s.Ends[end]!.Kind));
    }

    [Fact]
    public void Plan_does_not_stretch_the_upper_wall_to_the_basement_wall()
    {
        var p = Model(); var fls = PlanSheet.Floors(p, R);
        foreach (double z in new[] { 0.0, 3000 })
        {
            var cut = fls.SelectMany(f => f.Cuts.Where(c => Math.Abs(f.Z - z) < 1 && !c.Below && !c.Column)).Single(c => c.Poly.All(q => Math.Abs(q.Y) < 126));
            Assert.InRange(cut.Poly.Min(q => q.X), 5750, 5950);       // maja e mprehtë e qoshes, jo x = −125
            Assert.Equal(13000, cut.Poly.Max(q => q.X), 1);
        }
        // te PERDHE pjesa e murit të bodrumit nga C te qoshja del si mur poshtë
        var g = fls.Single(f => Math.Abs(f.Z) < 1);
        Assert.Contains(g.Cuts, c => c.Below && !c.Column && Geo.Inside(c.Poly, new P2(3000, 0)));
    }

    [Fact]
    public void Upper_corner_gets_its_boundary_element_at_the_corner()
    {
        var p = Model(); Pipeline.Detail(p, R, new());
        var a = Walls.Build(p, R).Stacks.Single(s => s.Storeys.Any(x => x.Els.Any(e => e.Id == "A1")));
        foreach (var st in a.Storeys.Skip(1))
        {
            Assert.NotEmpty(st.Bars);
            var xs = st.Bars.SelectMany(b => b.Curve).Select(q => q.X).ToList();
            Assert.True(xs.Min() > 5700, $"hekur jashtë murit: {xs.Min():0}");
        }
    }
}
