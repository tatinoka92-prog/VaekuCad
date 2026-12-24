using Vk.Core.Analysis;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Panelet e hapura: brezi pa element midis dy soletave (raporti i projektit, B: 25 cm te aksi B pranë kafazit).</summary>
public class PlanGapsTests
{
    const double Z = 3000;

    /// <summary>Dy panele 5.75 × 5.75 m me trarë 25 cm në të gjitha akset; trau i mesit (aksi B) sipas parametrit.</summary>
    static VkProject Two(bool middle, double gap = 250, bool second = true)
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "KATI 1", Elev = Z });
        foreach (var (n, y) in new[] { ("A", 0.0), ("B", 6000.0), ("C", 12000.0) }) p.Grids.Add(new Grid { Name = n, A = new P2(-1000, y), B = new P2(7000, y) });
        foreach (var (n, x) in new[] { ("1", 0.0), ("2", 6000.0) }) p.Grids.Add(new Grid { Name = n, A = new P2(x, -1000), B = new P2(x, 13000) });
        void Slab(string id, double y0, double y1) => p.Elements.Add(new Element
        {
            Id = id, Cat = Cat.Slab, Type = "S20", Mark = id, B = 200,
            Outline = new() { new P3(125, y0, Z), new P3(5875, y0, Z), new P3(5875, y1, Z), new P3(125, y1, Z) },
        });
        void Beam(string id, P2 a, P2 b) => p.Elements.Add(new Element
        {
            Id = id, Cat = Cat.Beam, Type = "25x50", B = 250, H = 500, P1 = new P3(a.X, a.Y, Z), P2 = new P3(b.X, b.Y, Z),
        });
        Slab("S1", 125, 6000 - gap / 2);
        if (second) Slab("S2", 6000 + gap / 2, 11875);
        Beam("T1", new P2(0, 0), new P2(6000, 0)); Beam("T3", new P2(0, 12000), new P2(6000, 12000));
        Beam("T4", new P2(0, 0), new P2(0, 12000)); Beam("T5", new P2(6000, 0), new P2(6000, 12000));
        if (middle) Beam("T2", new P2(0, 6000), new P2(6000, 6000));
        return p;
    }

    [Fact]
    public void Strip_without_a_beam_between_two_slabs_is_reported_once_with_its_place()
    {
        var g = Assert.Single(PlanGaps.Find(Two(middle: false)));       // një herë, edhe pse e shohin të dyja soletat
        Assert.InRange(g.Width, 220, 270);
        Assert.InRange(g.Length, 5000, 5760);
        var w = Assert.Single(PlanGaps.Warnings(Two(middle: false)));
        Assert.StartsWith("KUJDES: panel i hapur te B/1", w);
        Assert.Contains("mungon një tra", w);
    }

    [Fact]
    public void Beam_free_edge_and_narrow_joint_are_not_reported()
    {
        Assert.Empty(PlanGaps.Find(Two(middle: true)));
        Assert.Empty(PlanGaps.Find(Two(middle: false, gap: 60)));           // fugë
        Assert.Empty(PlanGaps.Find(Two(middle: false, second: false)));     // buzë e lirë: përballë nuk ka element
    }

    [Fact]
    public void Demos_have_no_open_panels()
    {
        foreach (var p in new[] { Demo.Plans(), Demo.PlansOrganic(), Demo.SlabCases(), Demo.StairTypes(), Demo.Walls(), Demo.Joists() })
            Assert.Empty(PlanGaps.Warnings(p));
    }
}
