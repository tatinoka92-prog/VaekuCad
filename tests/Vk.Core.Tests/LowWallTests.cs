using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Muri i ulët (parapet, vaskë pishine) në një vijë me një mur të plotë armohet si mur më vete; muri i hollë nga dheu ka kapëse që përkulen
/// dhe kontrolli thotë kur dy rrjetat nuk kanë vend.
/// </summary>
public class LowWallTests
{
    static Element Low(VkProject p, double x0, double x1, double y, double z, double h, double t)
    {
        var e = new Element { Id = "LOW", Mark = "", Cat = Cat.Wall, Type = "MUR", B = t, H = h, P1 = new P3(x0, y, z), P2 = new P3(x1, y, z) }; p.Elements.Add(e); return e;
    }

    /// <summary>Muri i plotë M1 shkon 4–8 m; i ulëti nis ku ai mbaron, ose e mbivendos me faqe të zhvendosur 10 cm (vaska pranë kafazit).</summary>
    [Theory]
    [InlineData(8000, 11700, 0, 0, 900, 250)]
    [InlineData(600, 4800, 100, 2400, 600, 200)]
    [InlineData(600, 4000, 0, 2400, 600, 250)]
    public void A_low_wall_in_line_with_a_full_one_is_reinforced(double x0, double x1, double y, double dz, double h, double t)
    {
        var p = WallForceTests.Tower(); var r = Urim.Default.Copy(); double top = p.Levels[^2].Elev; var low = Low(p, x0, x1, y, top + dz, h, t);
        Pipeline.Detail(p, r, new List<string>());
        var w = Walls.Build(p, r, true); var mine = Assert.Single(w.Stacks, s => s.Storeys.Any(q => q.Els.Contains(low))); var st = Assert.Single(mine.Storeys);
        Assert.Equal(h, st.Z1 - st.Z0, 0); Assert.Equal(x1 - x0, st.U1 - st.U0, 0); Assert.DoesNotContain(st.Els, e => e.Id.StartsWith("M1"));
        Assert.NotEmpty(low.Rebar); Assert.True(Checker.Run(p, r).Single(c => c.Ids.Contains("LOW")).HasRebar);
        // muri i plotë mbetet i vetmi në vijën e vet, me gjatësinë e tij
        var full = Assert.Single(w.Stacks, s => s.Storeys.Any(q => q.Els.Any(e => e.Id == "M1-0"))); Assert.All(full.Storeys, q => Assert.Equal(4000, q.U1 - q.U0, 0));
    }

    /// <summary>Mur bazamenti 15, 20 dhe 25 cm me skaje të lira: mandrina e kapëses U është së paku 4Ø (boshti 5Ø); 15 cm nuk mban dy rrjeta me mbulesë 5 cm.</summary>
    [Theory]
    [InlineData(150, true)]
    [InlineData(200, false)]
    [InlineData(250, false)]
    public void End_caps_of_a_thin_basement_wall_can_be_bent(double t, bool thin)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } }; p.Levels.Add(new Level { Name = "THEMELI", Elev = -3000 }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3200 });
        p.Elements.Add(new Element { Id = "B1", Cat = Cat.Wall, Type = "MUR BAZAMENTI", B = t, H = 2800, P1 = new P3(0, 0, -3000), P2 = new P3(9000, 0, -3000), BaseLevel = "THEMELI", TopLevel = "PERDHE" });
        p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "S20", B = 200, BaseLevel = "PERDHE", Outline = new() { new(-200, -200, 0), new(9200, -200, 0), new(9200, 6000, 0), new(-200, 6000, 0) } });
        var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>());
        var e = p.Elements.Single(x => x.Id == "B1"); Assert.Equal(WallKind.Basement, Walls.Build(p, r, true).Stacks.Single().Kind);
        var caps = e.Rebar.Where(b => b.Part == WallPart.EndCap).ToList(); Assert.NotEmpty(caps);
        Assert.All(caps, b => Assert.True((b.Curve![2] - b.Curve[1]).Len >= 5 * b.Dia - 1, $"Ø{b.Dia}: {(b.Curve[2] - b.Curve[1]).Len:0} mm"));
        Assert.Equal(thin, Checker.Run(p, r).Single(c => c.Ids.Contains("B1")).Lines.Any(l => l.Name == "Vendi mes dy rrjetave" && !l.Ok));
    }
}
