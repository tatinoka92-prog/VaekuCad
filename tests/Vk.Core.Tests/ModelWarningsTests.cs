using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Vërejtjet e modelit që programi i tregon në hapje, dhe trau i supozuar i pushimit në planin K-SP (raporti, E).</summary>
public class ModelWarningsTests
{
    [Fact]
    public void Landings_without_support_are_reported_once_for_each_stair_with_their_levels()
    {
        var w = Pipeline.ModelWarnings(Demo.StairTypes(), new Urim());
        Assert.All(w, x => Assert.StartsWith(Pipeline.Warn, x));
        var one = Assert.Single(w, x => x.Contains("shkalla SHK1:"));
        Assert.Contains("+1.60, +4.80, +8.00", one); Assert.Contains("25×40", one);
        Assert.DoesNotContain(w, x => x.Contains("SHK2") || x.Contains("SHK6"));       // pa pushim
    }

    [Fact]
    public void A_beam_at_the_far_edge_of_the_landing_removes_the_warning()
    {
        var p = Demo.StairTypes(); var r = new Urim();
        var lost = StairDesign.Unsupported(p, r).Where(x => x.Flight.Mark == "SHK1").ToList();
        Assert.NotEmpty(lost);
        foreach (var (_, l) in lost)
        {
            var (a, b) = l.Supposed!.Value; double z = l.Z;
            p.Elements.Add(new Element { Id = "TP" + l.Id, Cat = Cat.Beam, Type = "25x40", B = 250, H = 400, P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z) });
        }
        Assert.DoesNotContain(StairDesign.Unsupported(p, r), x => x.Flight.Mark == "SHK1");
    }

    [Fact]
    public void Plan_draws_the_supposed_landing_beam_dashed_and_says_so_in_the_notes()
    {
        var p = Demo.StairTypes(); var r = new Urim();
        var s = SheetKinds.Plans.Build(p, r, SheetOptions.Auto, new())[0];
        Assert.Contains(s.Content.Items.OfType<Text>(), t => t.S == "tra 25x40 (supozuar)");
        Assert.Contains(s.Content.Items.OfType<PLine>(), l => l.Layer == Layers.PlanBeamEdge && l.Closed);
        var all = s.Build(p.Info).Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(all, t => t.Contains("KUJDES: trau i pushimit"));
    }
}
