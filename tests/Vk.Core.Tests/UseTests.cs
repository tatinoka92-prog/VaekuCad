using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Shfrytëzimi i soletave, themeleve dhe shkallëve: çdo element ka përqindjen e vet, dhe mbi 100 % është pikërisht rreshti që nuk kalon.</summary>
public class UseTests(ITestOutputHelper o)
{
    static bool Flat(ElementCheck c) => c.Cat is Cat.Slab or Cat.Foundation or Cat.Stair;

    void Look(List<ElementCheck> checks)
    {
        var flat = checks.Where(c => Flat(c) && c.HasRebar).ToList(); Assert.NotEmpty(flat);
        foreach (var c in flat)
        {
            foreach (var l in c.Lines.Where(l => l.Use > 0))
            {
                if ((l.Use > 1.0005) == l.Ok) o.WriteLine($"{c.Mark} {l.Name}: {l.Value} {l.Limit} → {l.Use:0.000} {(l.Ok ? "kalon" : "nuk kalon")}");
                Assert.True(double.IsFinite(l.Use)); if (l.Use > 1.0005) Assert.False(l.Ok, $"{c.Mark} {l.Name} {l.Value} {l.Limit}: {l.Use:0.000}");
            }
            Assert.Equal(c.Lines.Select(l => l.Use).DefaultIfEmpty(0).Max(), c.Use, 6);
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(42)]
    [InlineData(83)]
    public void Over_one_hundred_percent_is_a_check_that_fails(int seed)
    {
        var s = RandomBuilding.Make(seed, new RandomBuilding.Info()); var checks = PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()).Checks; Look(checks);
        var flat = checks.Where(c => Flat(c) && c.HasRebar).ToList(); foreach (var c in flat.Where(c => c.Use <= 0)) o.WriteLine($"pa përqindje: {c.Mark} {c.Section} {c.Level}"); Assert.True(flat.Count(c => c.Use > 0) >= 0.9 * flat.Count);
    }

    [Fact]
    public void Every_slab_pad_cap_pile_and_stair_of_the_examples_has_its_share()
    {
        foreach (var p in new[] { Demo.Piles(), Demo.Footings(), Demo.StairTypes(), Demo.Build(2) }) { var log = new List<string>(); Pipeline.Detail(p, new Urim(), log); Look(Checker.Run(p, new Urim())); }
    }

    [Theory]
    [InlineData(200, 30, 0.2)]
    [InlineData(900, 30, 1.0)]
    public void Bending_is_one_where_the_steel_of_the_limit_strain_is_needed(double d, double fck, double part)
    {
        // As e x = 0.45·d (EC2 5.6.3(2)): 0.8·0.45·d·1000·fcd/fyd; me gjysmën e hekurit më pak se gjysma e momentit
        double fcd = fck / 1.5, fyd = 500 / 1.15, max = 0.8 * 0.45 * d * 1000 * fcd / fyd, use = SlabChecks.Bending(max * part, d, fcd, fyd); o.WriteLine($"{use:0.000}");
        if (part >= 1) Assert.Equal(1, use, 2); else { Assert.True(use > part && use < 1); }
        Assert.True(SlabChecks.Bending(max * 1.2, d, fcd, fyd) > 1);
    }

    [Fact]
    public void A_slab_too_thin_for_its_moment_fails_with_words()
    {
        // 8 cm soletë me 6 m dritë dhe 30 kN/m²: hekuri mund të futet, betoni i shtypur jo
        List<CheckLine> Of(double h, double q) { var c = SlabCase.Room(6000, 6000).Slab(h, 0, 0, 0, 6000, 0, 6000, 6000, 0, 6000); c.Rules = new Urim { SlabQ = q }; return c.Lines(); }
        var thin = Of(80, 30); foreach (var l in thin) o.WriteLine($"{l.Name}: {l.Value} {l.Limit} {l.Ok} {l.Use:0.00}"); var bad = Assert.Single(thin, l => l.Name.Contains("betoni i shtypur")); Assert.False(bad.Ok); Assert.True(bad.Use > 1); Assert.Equal("M", bad.UseBy);
        Assert.DoesNotContain(Of(200, 2), l => l.Name.Contains("betoni i shtypur"));
    }
}
