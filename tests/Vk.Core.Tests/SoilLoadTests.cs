using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Dheu dhe uji te modeli i analizës: nënpresioni nën radier, shtytja mbi muret e bazamentit dhe shtesa e saj nga tërmeti.</summary>
public class SoilLoadTests
{
    /// <summary>Kuti 12 × 10 m nën tokë (radier 60 cm, mure 30 cm, soletë te ±0.00) me një kat kolonash sipër.</summary>
    static VkProject Box()
    {
        var p = new VkProject { Source = "vaeku", PanelsFilled = true }; p.Info.Concrete = "C30/37"; int id = 1; string N() => (id++).ToString();
        foreach (var (n, z) in new[] { ("THEMELI", -3000.0), ("PERDHE", 0), ("KATI 1", 3000) }) p.Levels.Add(new Level { Name = n, Elev = z });
        p.Elements.Add(new Element { Id = "R", Cat = Cat.Foundation, B = 600, Type = "Radier 60", Outline = new() { new(0, 0, -3000), new(12000, 0, -3000), new(12000, 10000, -3000), new(0, 10000, -3000) } });
        void Wall(string i, double a, double b, double c, double d) => p.Elements.Add(new Element { Id = i, Cat = Cat.Wall, B = 300, H = 3000, P1 = new(a, b, -3000), P2 = new(c, d, -3000), Type = "M30 bazament" });
        Wall("W1", 0, 0, 12000, 0); Wall("W2", 12000, 0, 12000, 10000); Wall("W3", 12000, 10000, 0, 10000); Wall("W4", 0, 10000, 0, 0);
        foreach (double x in new[] { 0.0, 6000, 12000 }) foreach (double y in new[] { 0.0, 5000, 10000 }) foreach (double z in new[] { -3000.0, 0 }) if (z >= 0 || x == 6000 && y == 5000) p.Elements.Add(new Element { Id = N(), Cat = Cat.Column, B = 400, H = 400, P1 = new(x, y, z), P2 = new(x, y, z + 3000), Type = "K40x40" });
        foreach (double z in new[] { 0.0, 3000 }) p.Elements.Add(new Element { Id = N(), Cat = Cat.Slab, B = 200, Type = "Soletë 20", Outline = new() { new(0, 0, z), new(12000, 0, z), new(12000, 10000, z), new(0, 10000, z) } });
        return p;
    }
    static StructModel Model(Urim r) { var p = Box(); Pipeline.Detail(p, r, new()); return StructModel.Of(p, r); }
    static double F(StructModel m, string c, Func<P3, double> of, Func<P3, bool>? at = null) => m.NodeLoads.Where(x => x.Key.Case == c && (at is null || at(m.At(x.Key.Node)))).Sum(x => of(x.Value));

    [Fact]
    public void TheWaterLiftsTheRaft()
    {
        Assert.DoesNotContain(Model(new Urim()).Cases, c => c.Name == "UW");
        // uji −0.60, fundi i radierit −3.60: 30 kN/m² mbi 120 m²
        var m = Model(new Urim { WaterDepth = 0.6 }); var uw = Assert.Single(m.Cases, c => c.Name == "UW"); Assert.Equal("WP", uw.Type); Assert.All(m.PlateLoads.Where(x => x.Case == "UW"), x => Assert.Equal(-30, x.P, 6)); Assert.Equal(-3600, m.Total("UW"), 0); Assert.Equal(3600, m.Uplift, 0); Assert.Equal(120, m.RaftArea, 1);
        Assert.True(m.HeldDown > 3600 / 0.9); Assert.DoesNotContain(m.Issues, i => i.Text.Contains("UPL"));
        // e njëjta kuti me ujë dhe pa peshë sipër: më e rëndë se vetë ndërtesa
        Assert.Contains(m.Combos, c => c.Parts.Contains(("UW", 1.35)) && c.Parts.Contains(("G1", 1.0)) && !c.Parts.Any(x => x.Case.StartsWith("Q") && x.F != 0));
    }

    [Fact]
    public void TheSoilPushesTheWallsInAndBalances()
    {
        var r = new Urim { SeismicAg = 0.25, GroundType = "C", SoilK0 = 0.5, SoilGamma = 20, Surcharge = 10 }; var m = Model(r); Assert.Equal("EP", m.Cases.Single(c => c.Name == "EP").Type);
        // K0·(γ·H²/2 + q·H) = 0.5·(90 + 30) = 60 kN/m; te muri 10 m i gjatë 600 kN, kundër atij përballë
        Assert.Equal(600, F(m, "EP", f => f.X, q => q.X < 1), 0); Assert.Equal(-600, F(m, "EP", f => f.X, q => q.X > 11999), 0); Assert.Equal(0, F(m, "EP", f => f.X), 3); Assert.Equal(0, F(m, "EP", f => f.Y), 3); Assert.Equal(0, F(m, "EP", f => f.Z), 6);
        // tërmeti: α·S·γ·H = 0.25·1.15·20·3.6 = 20.7 kPa mbi 3 m
        double dp = WallDesign.EarthQuake(3600, r); Assert.Equal(0.25 * r.SoilS * 20 * 3.6, dp, 6); Assert.Equal(dp * 30, F(m, "EPE", f => f.X, q => q.X < 1), 0);
        // dheu nuk është masë: nuk hyn te pesha sizmike dhe as te peshat
        Assert.All(m.Combos.Where(c => c.Kind == "SIZ"), c => { Assert.Contains(("EP", 1.0), c.Parts); Assert.Contains(("EPE", 1.0), c.Parts); }); Assert.All(m.Combos.Where(c => c.Kind != "SIZ"), c => Assert.DoesNotContain(c.Parts, x => x.Case == "EPE"));
        Assert.Contains(m.Combos, c => c.Kind == "SGJK" && c.Parts.Contains(("EP", 1.35)));
        Assert.DoesNotContain(Model(new Urim { SeismicAg = 0.25, SoilSeismic = false }).Cases, c => c.Name == "EPE");
    }

    [Fact]
    public void TheQuakeCanRuleTheBasementWall()
    {
        var sup = new[] { -3000.0, 0 }; var r = new Urim { SeismicAg = 0.3, GroundType = "C" }; var on = WallDesign.Basement(300, sup, 0, r, 25, 50, 8, -4000); r.SoilSeismic = false; var off = WallDesign.Basement(300, sup, 0, r, 25, 50, 8, -4000);
        Assert.Equal(0, off.PQuake); Assert.True(on.QuakeRules && on.MSupport > off.MSupport && on.MSpan > off.MSpan && on.VEd > off.VEd); Assert.Equal(off.MSpanQp, on.MSpanQp, 6);
    }
}
