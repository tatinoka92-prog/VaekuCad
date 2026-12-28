using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Muret e bazamentit: nga cila anë shtyn dheu, ku mbështeten (soletë ose jo) dhe a e mban hekuri momentin në çdo kat. Numrat janë llogaritur me dorë.</summary>
public class WallEarthTests
{
    static int id;
    static List<P3> Rect(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
    static VkProject New(params double[] lv)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = $"L{i}", Elev = lv[i] }); return p;
    }
    static Element Wall(VkProject p, double ax, double ay, double bx, double by, double z0, double z1, double t, string type = "MUR")
    { var e = new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = type, B = t, H = z1 - z0, P1 = new P3(ax, ay, z0), P2 = new P3(bx, by, z0) }; p.Elements.Add(e); return e; }
    static void Col(VkProject p, double x, double y, double z0, double z1) => p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K", B = 500, H = 500, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1) });
    /// <summary>Kuti 12 × 12 m mbi radier 80 cm: mure perimetrale në <paramref name="walls"/> kate, trashësia sipas katit; soletat 20 cm nga kati <paramref name="slab0"/>.</summary>
    static VkProject Box(double[] lv, int walls, double[] t, int slab0 = 0, double x0 = 0, VkProject? into = null, string type = "MUR")
    {
        var p = into ?? New(lv); double x1 = x0 + 12000, e = into is null && x0 == 0 ? 1000 : 150;
        p.Elements.Add(new Element { Id = $"F{id++}", Cat = Cat.Foundation, Type = "Radier", B = 800, Outline = Rect(lv[0], x0 - e, -1000, x1 + e, 13000) });
        for (int f = 0; f + 1 < lv.Length; f++)
        {
            double h = t[Math.Min(f, t.Length - 1)], a = lv[f], b = lv[f + 1];
            if (f < walls) { Wall(p, x0, 0, x1, 0, a, b, h, type); Wall(p, x0, 12000, x1, 12000, a, b, h, type); Wall(p, x0, 0, x0, 12000, a, b, h, type); Wall(p, x1, 0, x1, 12000, a, b, h, type); }
            else foreach (var x in new[] { x0, x1 }) foreach (var y in new[] { 0.0, 12000 }) Col(p, x, y, a, b);
            Col(p, x0 + 6000, 6000, a, b);
            if (f >= slab0) p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë", B = 200, Outline = Rect(b, x0 - 150, -150, x1 + 150, 12150) });
        }
        return p;
    }
    static (Walls.Result Res, Urim R) Detail(VkProject p, Action<Urim>? mod = null) { var r0 = new Urim(); mod?.Invoke(r0); var r = r0.For(p.Info); Pipeline.Detail(p, r, new List<string>()); return (Walls.Build(p, r, pools: false), r); }
    static WallStack At(Walls.Result res, double x, double y) => res.Stacks.OrderBy(s => (s.Mid - new P2(x, y)).Len).First();
    static List<CheckLine> Lines(VkProject p, Urim r, WallStack s, int k = 0) { var ids = s.Storeys[k].Els.Select(e => e.Id).ToHashSet(); return Checker.Run(p, r).Where(c => c.Ids.Any(ids.Contains)).SelectMany(c => c.Lines).ToList(); }

    // ------------------------------------------------------------------ ana e dheut

    [Theory]
    [InlineData("asgjë")] [InlineData("kolonë")] [InlineData("mur")]
    public void Something_standing_outside_does_not_take_the_earth_off_the_basement_wall(string outside)
    {
        var p = Box(new[] { -4000.0, 0, 3000 }, 1, new[] { 300.0 });
        if (outside == "kolonë") Col(p, 17000, 6000, -4000, 0); if (outside == "mur") Wall(p, 16000, 0, 16000, 12000, -2800, 0, 250, "MUR MBAJTES");
        var (res, r) = Detail(p); var s = At(res, 12000, 6000);
        Assert.Equal(WallKind.Basement, s.Kind); Assert.NotEqual(0, s.Soil); Assert.True(s.N.X * s.Soil > 0);
        // H = 4 m, K0 = 0.5, γ = 19, q = 10, ΔP = 0.25·1.15·19·4.8 = 26.2 kPa: M = 96.0 kNm/m → 990 mm²/m nga dheu
        var pl = WallDetailer.Plan(p, res, s, r); Assert.Equal(96.0, pl.Basement!.MSupport, 0); Assert.True(Urim.Area(pl.DvOut) * 1000 / pl.Sv >= 985);
    }

    [Fact]
    public void Walls_between_two_basements_and_inner_walls_get_no_earth()
    {
        var lv = new[] { -4000.0, 0, 3000 }; var p = Box(lv, 1, new[] { 300.0 }); p.Elements.RemoveAll(e => e.Cat == Cat.Foundation); Box(lv, 1, new[] { 300.0 }, x0: 12400, into: p);
        p.Elements.Add(new Element { Id = "F0", Cat = Cat.Foundation, Type = "Radier", B = 800, Outline = Rect(-4000, -1000, -1000, 12150, 13000) });
        // kafaz i brendshëm dhe një mur i shkurtër pranë murit perimetral: pika të mureve të tjera vetëm në njërën anë të tij
        Wall(p, 3000, 7000, 5500, 7000, -4000, 3000, 250); Wall(p, 5500, 7000, 5500, 9500, -4000, 3000, 250); Wall(p, 8000, 9000, 10500, 9000, -4000, 3000, 250);
        var (res, _) = Detail(p); foreach (var (x, y) in new[] { (12000.0, 6000.0), (12400, 6000), (4250, 7000), (5500, 8250), (9250, 9000) }) Assert.Equal(0, At(res, x, y).Soil);
        foreach (var (x, y) in new[] { (0.0, 6000.0), (24400, 6000), (6000, 0), (18400, 0), (6000, 12000) }) { var s = At(res, x, y); Assert.Equal(WallKind.Basement, s.Kind); Assert.NotEqual(0, s.Soil); }
    }
}
