using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Rrjeta bazë e radierit si rregull i Urimit (Ø16/12 poshtë e sipër në të dy drejtimet, shtesat vetëm ku duhen) dhe rrjeta e
/// poshtme në të dy drejtimet te çdo panel monolit i projektuar.
/// </summary>
public class RaftMeshTests
{
    readonly ITestOutputHelper output;
    public RaftMeshTests(ITestOutputHelper o) => output = o;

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

    static List<P3> Ring(double z, params double[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new P3(xy[2 * i], xy[2 * i + 1], z)).ToList();
    static Element Of(string id, Cat cat, double t, List<P3> o) => new() { Id = id, Cat = cat, Type = cat == Cat.Foundation ? "Radier" : "S", BaseLevel = cat == Cat.Foundation ? "THEMELI" : "PERDHE", B = t, Outline = o };

    /// <summary>Radieri del 1.2 m jashtë mureve të bazamentit dhe ka formë L, T, U ose drejtkëndëshi: e gjithë sipërfaqja duhet të jetë te rrjeta.</summary>
    [Theory]
    [InlineData("drejtkëndësh", 0)]
    [InlineData("drejtkëndësh", 75)]
    [InlineData("L", 0)]
    [InlineData("L", 75)]
    [InlineData("T", 75)]
    [InlineData("U", 75)]
    public void The_whole_raft_is_in_the_analysis_model(string form, double wall)
    {
        var p = new VkProject(); p.Levels.AddRange(new[] { new Level { Name = "THEMELI", Elev = -3000 }, new Level { Name = "PERDHE", Elev = 0 } });
        void Wall(string id, double x, double y, double x2, double y2) => p.Elements.Add(new() { Id = id, Cat = Cat.Wall, Type = "M", BaseLevel = "THEMELI", B = 250, H = 3000, P1 = new(x, y, -3000), P2 = new(x2, y2, -3000) });
        Wall("M1", 0, 0, 20000, 0); Wall("M2", 20000, 0, 20000, 12000); Wall("M3", 20000, 12000, 0, 12000); Wall("M4", 0, 12000, 0, 0);
        // rampa jashtë bazamentit: muri i hyrjes është rrafsh me skajin e radierit dhe ai anash 400 ose 325 mm nga cepi
        Wall("M7", 20000, -1075, 24000 + wall, -1075); Wall("M5", 24000 + wall, -1075, 24000 + wall, 17000); if (form != "drejtkëndësh") Wall("M6", 20000, 12000, 20000, 17000);
        foreach (var (i, x) in new[] { 5000.0, 10000, 15000 }.Select((x, i) => (i, x))) p.Elements.Add(new() { Id = $"K{i}", Cat = Cat.Column, Type = "K", BaseLevel = "THEMELI", B = 500, H = 500, P1 = new(x, 6000, -3000), P2 = new(x, 6000, 0) });
        var o = form switch
        {
            "L" => Ring(-3000, -1200, -1200, 24400, -1200, 24400, 17300, 19600, 17300, 19600, 13200, -1200, 13200),
            "T" => Ring(-3000, -1200, -1200, 24400, -1200, 24400, 17300, 19600, 17300, 19600, 13200, 12000, 13200, 12000, 15500, 7000, 15500, 7000, 13200, -1200, 13200),
            "U" => Ring(-3000, -1200, -1200, 24400, -1200, 24400, 17300, 19600, 17300, 19600, 13200, 4000, 13200, 4000, 17300, -1200, 17300),
            _ => Ring(-3000, -1200, -1200, 24400, -1200, 24400, 17300, -1200, 17300),
        };
        p.Elements.Add(Of("F1", Cat.Foundation, 600, o)); p.Elements.Add(Of("S1", Cat.Slab, 200, Ring(0, 0, 0, 20000, 0, 20000, 12000, 0, 12000)));
        var m = StructModel.Of(p, Urim.Default.Copy()); double all = Math.Abs(Geo.Area(o.Select(q => q.XY).ToList())) / 1e6, got = m.Plates.Where(x => x.Elem == "F1").Sum(x => x.Area) / 1e6;
        output.WriteLine($"{form}: {got:0.0} nga {all:0.0} m²"); Assert.InRange(got / all, 0.95, 1.02); Assert.DoesNotContain(m.Issues, i => i.Text.Contains("nuk hynë te modeli"));
    }

    [Fact]
    public void The_raft_under_the_ramp_walls_is_not_lost()
    {
        // radieri në L i demos "Plans": muri i rampës e lë skajin e poshtëm vetëm me një bisht 14 cm te cepi. Pa të kontura mbetej hapur dhe humbisnin 171 m²
        var p = Demo.Plans(); var f = p.Elements.Single(e => e.Id == "F1"); f.Outline = Ring(f.Outline[0].Z, -1200, -1200, 30600, -1200, 30600, 21300, 26200, 21300, 26200, 16700, -1200, 16700);
        var m = StructModel.Of(p, Urim.Default.Copy()); double all = Math.Abs(Geo.Area(f.Outline.Select(q => q.XY).ToList())) / 1e6, got = m.Plates.Where(x => x.Elem == "F1").Sum(x => x.Area) / 1e6; output.WriteLine($"{got:0.0} nga {all:0.0} m²"); Assert.InRange(got / all, 0.97, 1.01);
    }

    [Fact]
    public void An_open_outline_loses_only_the_gap_not_the_field()
    {
        // kontura 10x8 m me një hapje 0.6 m te cepi: rrjeta lidhet me jashtë vetëm aty
        var pts = new List<P2> { new(0, 0), new(5000, 0), new(10000, 0), new(10000, 4000), new(10000, 8000), new(5000, 8000), new(600, 8000), new(0, 7600), new(0, 4000) }; var edges = Enumerable.Range(0, pts.Count).Where(i => i != 6).Select(i => (i, (i + 1) % pts.Count)).ToList();
        var ring = new List<P2> { new(0, 0), new(10000, 0), new(10000, 8000), new(0, 8000) }; var m = MeshPlan.Of(pts, edges, 1000, q => Geo.Inside(ring, q) ? 1 : 0); output.WriteLine($"{m.Area / 1e6:0.0} m²"); Assert.InRange(m.Area / 1e6, 79, 80.1); Assert.True(m.Faces.Count > 60);
        // pa asnjë soletë aty nuk mbetet asgjë
        Assert.Empty(MeshPlan.Of(pts, edges, 1000, _ => 0).Faces);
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
