using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Rrjeta bazë e radierit si rregull i Urimit (Ø16/12 poshtë e sipër në të dy drejtimet, shtesat vetëm ku duhen) dhe rrjeta e
/// poshtme në të dy drejtimet te çdo panel monolit i projektuar.
/// </summary>
public class RaftMeshTests
{
    static SlabFloorDesign Raft(Urim r) => SlabDesign.Run(Demo.Raft(), r).Single(f => f.Raft);

    [Fact]
    public void The_base_mesh_is_the_same_on_both_faces_and_directions()
    {
        var fd = Raft(new Urim { RaftMeshDia = 20, RaftMeshSpacing = 120 });
        Assert.NotEmpty(fd.Panels);
        Assert.All(fd.Panels, p =>
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.Equal((20.0, 120.0), p.Bot[j]);
                Assert.Equal((20.0, 120.0), p.Top[j]);
                Assert.True(p.ProvBot(j) >= p.AsBot[j] - 1);
            }
        });
        Assert.All(fd.Sets.Where(s => s.Role == SlabSet.Mesh), s =>
        {
            Assert.Equal(20, s.Dia);
            // mbivendosjet e alternuara: dy grupe të zhvendosura, secili me hap të dyfishtë
            Assert.Contains(Math.Round(s.S), new[] { 120.0, 240.0 });
        });
        Assert.DoesNotContain(fd.Warnings, w => w.Contains("rrjeta bazë"));
    }

    [Fact]
    public void A_stronger_base_needs_less_extra_steel_under_the_columns()
    {
        static double Extra(SlabFloorDesign f) => f.Sets.Where(s => s.Role == SlabSet.Extra).Sum(s => s.Weight);
        double weak = Extra(Raft(new Urim())), strong = Extra(Raft(new Urim { RaftMeshDia = 25, RaftMeshSpacing = 100 }));
        Assert.True(strong < weak, $"{strong:0} ≥ {weak:0} kg");
    }

    [Fact]
    public void A_base_that_is_too_small_is_replaced_and_reported()
    {
        var fd = Raft(new Urim { RaftMeshDia = 10, RaftMeshSpacing = 200 });
        Assert.Contains(fd.Warnings, w => w.Contains("rrjeta bazë Ø10/20"));
        Assert.All(fd.Panels, p => { for (int j = 0; j < 2; j++) Assert.True(p.ProvBot(j) >= p.AsBot[j] - 1); });
    }

    public static TheoryData<string> Demos => new() { "Plans", "SlabCases", "Raft", "PlansOrganic", "Build", "Piles" };

    /// <summary>Kontrolli i projektit (C.2): asnjë panel monolit pa hekur poshtë në njërin drejtim.</summary>
    [Theory, MemberData(nameof(Demos))]
    public void Every_monolithic_panel_has_bottom_bars_in_both_directions(string demo)
    {
        var p = demo switch
        {
            "Plans" => Demo.Plans(), "SlabCases" => Demo.SlabCases(), "Raft" => Demo.Raft(), "PlansOrganic" => Demo.PlansOrganic(),
            "Piles" => Demo.Piles(), _ => Demo.Build(),
        };
        foreach (var fd in SlabDesign.Run(p, new Urim()))
            for (int i = 0; i < fd.Panels.Count; i++)
            {
                var pd = fd.Panels[i];
                var bars = fd.Sets.Where(s => s.Role == SlabSet.Mesh && s.Layer == SlabLayer.Bottom && s.Panel == i && s.Count > 0).ToList();
                Assert.True(bars.Any(s => s.DirX) && bars.Any(s => !s.DirX),
                    $"{demo} {string.Join("+", fd.Fl.Levels.Select(l => l.Name))}: paneli {i} ({pd.P.S.Type}) ka poshtë vetëm {string.Join(", ", bars.Select(s => s.DirX ? "X" : "Y"))}");
                Assert.All(pd.AsBot, a => Assert.True(a > 0));
            }
    }
}
