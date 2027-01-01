using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Diafragma që fillon mbi një mur më të gjatë të bazamentit armohet më vete dhe skajet e saj zbresin deri te themeli.</summary>
public class WallOnWallTests
{
    static (VkProject P, Walls.Result R) Run()
    {
        var p = Demo.Plans();
        return (p, WallDetailer.Run(p, Urim.Default, new List<string>()));
    }

    [Fact]
    public void Shear_wall_above_a_long_basement_wall_is_a_wall_of_its_own()
    {
        var (_, res) = Run();
        var m1 = res.Stacks.Single(s => s.Mark == "M1");
        Assert.Equal(WallKind.Seismic, m1.Kind);
        Assert.Equal(0, m1.Base.Z0, 1);
        Assert.Equal(4, m1.Storeys.Count);
        Assert.True(m1.OnWall);
        // i njëjti aks vazhdon me një mur 25 cm pas qoshes: muri 30 dhe muri 25 janë dy mure, secili me faqet e veta
        Assert.Equal("MP-6.1", m1.WallBaseMark);
        Assert.Equal(-2800, m1.WallBase, 1);
        Assert.Equal(-3600, m1.FoundBot, 1);
        Assert.Equal(250, res.Stacks.Single(s => s.Mark == "MP-6.2").Base.T); var mp = res.Stacks.Single(s => s.Mark == "MP-6.1"); Assert.Equal(300, mp.Base.T);
        Assert.Equal(WallKind.Basement, mp.Kind);
        Assert.Single(mp.Storeys);
        Assert.False(mp.OnWall);
        // muret që vazhdojnë me të njëjtën gjatësi mbeten një mur nga themeli
        Assert.All(res.Of(WallKind.Core), s => Assert.Equal(-2800, s.Base.Z0, 1));
    }

    [Fact]
    public void Edge_bars_and_their_stirrups_go_down_to_the_foundation()
    {
        var (_, res) = Run();
        var m1 = res.Stacks.Single(s => s.Mark == "M1");
        var st = m1.Base.Bars.Where(b => b.Part == WallPart.Starter).ToList();
        var edge = st.Where(b => b.Curve.Min(q => q.Z) < m1.WallBase).ToList();
        var body = st.Except(edge).ToList();
        Assert.NotEmpty(edge); Assert.NotEmpty(body);
        Assert.All(edge, b => Assert.InRange(b.Curve.Min(q => q.Z), m1.FoundBot + 40, m1.FoundBot + 150));
        Assert.All(edge, b => Assert.Equal("L", b.Shape));
        // trupi: l0 poshtë ±0.00 brenda murit të bazamentit
        Assert.All(body, b => Assert.Equal(-Urim.Default.WallLap((int)b.Dia), b.Curve.Min(q => q.Z), 20.0));
        var low = m1.Base.Bars.Where(b => b.Part == WallPart.Hoop && b.Curve[0].Z < 0).ToList();
        Assert.NotEmpty(low);
        Assert.InRange(low.Min(b => b.Curve[0].Z), m1.WallBase + 40, m1.WallBase + 60);
        Assert.InRange(low.Max(b => b.Curve[0].Z + b.Dist.Z), -150, -40);
        Assert.All(low, b => Assert.True(b.Spacing <= 175));
    }

    [Fact]
    public void Every_wall_of_the_plans_demo_is_reinforced_and_passes()
    {
        var (p, _) = Run();
        var ck = Checker.Run(p, Urim.Default, Cat.Wall);
        Assert.All(ck, c => Assert.True(c.HasRebar, c.Where + " " + c.Level));
        Assert.All(ck, c => Assert.True(c.Lines.All(l => l.Ok), c.Where + " " + c.Level + ": " + string.Join("; ", c.Lines.Where(l => !l.Ok))));
        // hapi i trupit është ai i vërteti (Ø12 çdo ≤ 20 cm), edhe kur vertikalet ndahen në grupe rreth dyerve
        // muri me derë ka vetëm shtyllëza (≤ 4t): kontrollohen si kolona, me stafa të mbyllura në vend të rrjetës
        var lift = ck.Where(c => c.Mark.Contains("ASHENSORI")).ToList(); bool Stub(ElementCheck c) => c.Lines.Any(l => l.Name.StartsWith("Shtyllëzat pranë derës"));
        Assert.Contains(lift, Stub); Assert.Contains(lift, c => !Stub(c));
        Assert.All(lift.Where(c => !Stub(c)), c => Assert.InRange(double.Parse(c.Lines.Single(l => l.Name == "Hapi vertikal").Value.Split(' ')[0]), 100, 205));
    }

    [Fact]
    public void Too_wide_a_mesh_still_fails()
    {
        var (p, _) = Run();
        // hiq çdo vertikale trupi të dytë te muri M1: hapi del dyfish
        foreach (var e in p.Of(Cat.Wall).Where(e => e.Type == "MUR 25"))
            foreach (var b in e.Rebar.Where(b => b.Part is WallPart.Vert or WallPart.Starter && b.Dia == 12 && b.Count > 2).ToList())
            { b.Count = (b.Count + 1) / 2; b.Spacing *= 2; }
        var ck = Checker.Run(p, Urim.Default, Cat.Wall).Where(c => c.Mark == "MUR 25").ToList();
        Assert.NotEmpty(ck);
        Assert.All(ck, c => Assert.InRange(double.Parse(c.Lines.Single(l => l.Name == "Hapi vertikal").Value.Split(' ')[0]), 350, 450));
    }
}
