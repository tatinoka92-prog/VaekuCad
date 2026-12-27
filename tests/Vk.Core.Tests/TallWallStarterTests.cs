using Vk.Core.Analysis;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Muri që në Revit është një element i vetëm për shumë kate dhe mbillet mbi tra: ankerat e tij janë nën bazë, jashtë çdo kati,
/// prandaj numërohen vetëm te kati i parë, si te muri i ndarë kat për kat.
/// </summary>
public class TallWallStarterTests
{
    static VkProject Model(int floors, bool one)
    {
        var p = new VkProject();
        for (int i = -1; i <= floors; i++) p.Levels.Add(new Level { Name = i < 0 ? "THEMELI" : i == 0 ? "PERDHE" : $"KATI {i}", Elev = i * 3000 });
        string L(int i) => p.Levels[i + 1].Name;
        for (int f = -1; f < floors; f++)
            foreach (var x in new[] { 0.0, 8000 })
                if (x == 0 || f < 0)
                    p.Elements.Add(new Element { Id = $"C{x}_{f}", Cat = Cat.Column, B = 500, H = 800, P1 = new P3(x, 0, f * 3000), P2 = new P3(x, 0, f * 3000 + 3000), BaseLevel = L(f), TopLevel = L(f + 1) });
        p.Elements.Add(new Element { Id = "B1", Cat = Cat.Beam, B = 600, H = 1200, P1 = new P3(0, 0, 0), P2 = new P3(8000, 0, 0), BaseLevel = L(0) });
        int n = one ? 1 : floors;
        for (int f = 0; f < n; f++)
            p.Elements.Add(new Element { Id = $"W{f}", Cat = Cat.Wall, B = 250, H = one ? 3000 * floors : 3000, P1 = new P3(400, 0, f * 3000), P2 = new P3(3180, 0, f * 3000), BaseLevel = L(f), TopLevel = one ? L(floors) : L(f + 1) });
        return p;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Starters_of_a_wall_on_a_beam_are_counted_once(bool one)
    {
        var p = Model(5, one);
        var r = Urim.Default.For(p.Info);
        var log = new List<string>();
        Pipeline.Detail(p, r, log);
        var s = Assert.Single(Walls.Build(p, r).Stacks);
        Assert.True(s.OnBeam);
        Assert.Equal(5, s.Storeys.Count);
        int Starters(WallStorey st) => st.Bars.Where(b => b.Part == WallPart.Starter).Sum(b => b.Count);
        int Verticals(WallStorey st) => st.Bars.Where(b => b.Part is WallPart.Vert or WallPart.EndVert).Sum(b => b.Count);
        Assert.Equal(Verticals(s.Base), Starters(s.Base));      // çdo vertikale ka një anker
        Assert.All(s.Storeys.Skip(1), st => Assert.Equal(0, Starters(st)));
        // një shufër numërohet në një kat të vetëm
        var all = s.Storeys.SelectMany(st => st.Bars).ToList();
        Assert.Equal(all.Count, all.Distinct(ReferenceEqualityComparer.Instance).Count());
    }
}
