using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Paneli i vogël me traveta që mbaron te një tra tërthor, pas të cilit nis një tra në vazhdim të brinjës së mesit: gjerësia e
/// mbështetjes është ajo e traut tërthor, dhe shufrat ankorohen aty, jo përgjatë gjithë traut tjetër.
/// </summary>
public class JoistWideSupportTests
{
    internal static VkProject Model()
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        int n = 0;
        void Col(double x, double y) => p.Elements.Add(new Element { Id = $"C{n++}", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000), BaseLevel = "PERDHE", TopLevel = "KATI 1" });
        void Beam(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = $"B{n++}", Cat = Cat.Beam, Type = "T25x50", B = 250, H = 500, P1 = new P3(x0, y0, 3000), P2 = new P3(x1, y1, 3000), BaseLevel = "KATI 1" });
        // paneli i vogël 2.0 × 2.0 m (akse) dhe poshtë tij traun në mes, në vazhdim të brinjës
        foreach (var x in new[] { 0.0, 2000 }) foreach (var y in new[] { 0.0, 2000 }) Col(x, y);
        Beam(0, 0, 2000, 0); Beam(0, 2000, 2000, 2000); Beam(0, 0, 0, 2000); Beam(2000, 0, 2000, 2000);
        Col(1000, -4000); Beam(1000, -4000, 1000, 0);
        p.Elements.Add(new Element { Id = "S1", Cat = Cat.Slab, Type = "ST 30 traveta", B = 300, Outline = new() { new(-125, -125, 3000), new(2125, -125, 3000), new(2125, 2125, 3000), new(-125, 2125, 3000) } });
        return p;
    }

    [Fact]
    public void Support_width_is_the_cross_beam_not_the_beam_in_line_with_the_rib()
    {
        var p = Model();
        var r = Urim.Default.For(p.Info);
        var log = new List<string>();
        Pipeline.Detail(p, r, log);
        var pn = Assert.Single(JoistDesign.Run(p, r).SelectMany(f => f.Panels));
        Assert.Equal(2, pn.Dirs.Count);
        Assert.All(pn.Dirs, d => Assert.All(d.T, t => Assert.InRange(t, 200, 450)));
    }

    /// <summary>Ballkoni 1.75 × 6.5 m mbahet nga trau i gjatë; paneli te ana e tij e ngushtë nuk e mban si konsol 6.5 m.</summary>
    [Fact]
    public void Balcony_beside_the_panel_is_carried_by_its_short_side()
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        int n = 0;
        void Col(double x, double y) => p.Elements.Add(new Element { Id = $"C{n++}", Cat = Cat.Column, B = 250, H = 250, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000), BaseLevel = "PERDHE", TopLevel = "KATI 1" });
        void Beam(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = $"B{n++}", Cat = Cat.Beam, Type = "T25x50", B = 250, H = 500, P1 = new P3(x0, y0, 3000), P2 = new P3(x1, y1, 3000), BaseLevel = "KATI 1" });
        void Slab(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = id, Cat = Cat.Slab, Type = "ST 30 traveta", B = 300, Outline = new() { new(x0, y0, 3000), new(x1, y0, 3000), new(x1, y1, 3000), new(x0, y1, 3000) } });
        Col(0, 0); Col(3000, 0); Col(0, 3125); Col(3000, 3125); Col(1875, 9675);
        Beam(0, 0, 3000, 0); Beam(0, 3125, 3000, 3125); Beam(0, 0, 0, 3125); Beam(3000, 0, 3000, 3125); Beam(1875, 3125, 1875, 9675);
        Slab("S1", -125, -125, 3125, 3125); Slab("BALLKON", 0, 3125, 1875, 9800);
        var r = Urim.Default.For(p.Info);
        Pipeline.Detail(p, r, new List<string>());
        var ps = JoistDesign.Run(p, r).SelectMany(f => f.Panels).ToList();
        var dy = ps.Where(x => x.S.Id == "S1").SelectMany(x => x.Dirs).Single(d => Math.Abs(d.W.Y) > 0.9);
        int k = Array.FindIndex(dy.NbTip, x => x);
        Assert.True(k >= 0);
        Assert.InRange(dy.LnNb[k], 6000, 6700);
        Assert.InRange(dy.LcNb[k], 1500, 2000);
        Assert.InRange(dy.MSup[k], 3, 40);
    }
}
