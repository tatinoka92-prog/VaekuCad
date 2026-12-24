using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

public class ConcreteTakeoffTests
{
    static Element Col(string id, double x, double y, double z0, double z1) => new() { Id = id, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1), Type = "40x40" };
    static Element Beam(string id, P2 a, P2 b, double z) => new() { Id = id, Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z), Type = "30x50" };

    /// <summary>Një kuti 6 x 5 m me 4 kolona, 4 trarë dhe një soletë 20 cm: gjithçka llogaritet edhe me dorë.</summary>
    static VkProject Frame()
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        P2 a = new(0, 0), b = new(6000, 0), c = new(6000, 5000), d = new(0, 5000);
        int k = 0; foreach (var q in new[] { a, b, c, d }) p.Elements.Add(Col("K" + ++k, q.X, q.Y, 0, 3000));
        p.Elements.Add(Beam("T1", a, b, 3000)); p.Elements.Add(Beam("T2", b, c, 3000)); p.Elements.Add(Beam("T3", d, c, 3000)); p.Elements.Add(Beam("T4", a, d, 3000));
        p.Elements.Add(new Element
        {
            Id = "S", Cat = Cat.Slab, B = 200, Type = "S20",
            Outline = new() { new(-150, -150, 3000), new(6150, -150, 3000), new(6150, 5150, 3000), new(-150, 5150, 3000) },
        });
        return p;
    }

    [Fact]
    public void Volumes_and_formwork_of_a_simple_frame_match_the_hand_calculation()
    {
        var c = ConcreteTakeoff.Of(Frame(), new Urim());
        double V(string id) => c.Single(x => x.Id == id).Volume;
        double F(string id) => c.Single(x => x.Id == id).Formwork;
        // kolona: e gjithë lartësia
        Assert.Equal(0.4 * 0.4 * 3.0, V("K1"), 6);
        // trarët: drita ndërmjet kolonave × seksioni i plotë
        Assert.Equal(5.6 * 0.3 * 0.5, V("T1"), 6); Assert.Equal(4.6 * 0.3 * 0.5, V("T2"), 6);
        // soleta: 6.3 × 5.3 pa trarët dhe pa cepat që zënë kolonat
        double beams = 2 * 5.6 * 0.3 + 2 * 4.6 * 0.3, cols = 4 * 0.35 * 0.35;
        Assert.Equal((6.3 * 5.3 - beams - cols) * 0.2, V("S"), 6);
        // kallëpi i traut: fundi + ana e jashtme e plotë + ana e brendshme deri te soleta
        Assert.Equal(5.6 * (0.3 + 0.5 + 0.3), F("T1"), 3);
        // kolona: perimetri × 3 m, pa vendet ku lidhen dy trarë (30x50) dhe pa soletën mes tyre (5 cm te dy faqet e brendshme)
        Assert.Equal(1.6 * 3.0 - 2 * 0.3 * 0.5 - 2 * 0.05 * 0.2, F("K1"), 2);
        // soleta: vetëm fundi, skajet i kanë trarët
        Assert.Equal(6.3 * 5.3 - beams - cols, F("S"), 2);
    }

    [Fact]
    public void Wall_openings_reduce_the_concrete_and_add_their_reveals()
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        p.Elements.Add(new Element { Id = "M", Cat = Cat.Wall, B = 250, H = 3000, P1 = new P3(0, 0, 0), P2 = new P3(4000, 0, 0), Openings = { new Opening { Offset = 1000, Width = 1000, Sill = 0, Head = 2200 } } });
        var c = ConcreteTakeoff.Of(p, new Urim()).Single(x => x.Id == "M");
        Assert.Equal(0.25 * (4 * 3 - 1 * 2.2), c.Volume, 6);
        Assert.Equal(2 * (4 * 3 - 1 * 2.2) + 2 * 0.25 * 3 + 0.25 * (2 * 2.2 + 1), c.Formwork, 2);
    }

    /// <summary>Kontroll i pavarur: vëllimi i bashkimit të të gjithë trupave, me pika të shpërndara në hapësirë (një e rastit në çdo qelizë, që hapi të mos bjerë njësoj te çdo soletë).</summary>
    [Theory, InlineData("Walls"), InlineData("Footings"), InlineData("GroundBeams"), InlineData("Plans"), InlineData("Joists")]
    public void The_sum_of_the_elements_is_the_volume_of_the_whole_structure(string demo)
    {
        var mi = typeof(Demo).GetMethods().First(m => m.Name == demo);
        var p = (VkProject)mi.Invoke(null, mi.GetParameters().Select(q => q.DefaultValue).ToArray())!;
        var r = new Urim();
        double net = ConcreteTakeoff.Of(p, r).Where(x => x.What != ConcreteTakeoff.Lean).Sum(x => x.Volume);
        var solids = Solids.Of(p, r).SelectMany(e => e.Parts.Select(s => (S: s, V: e.Voids.Select(v => v.S).ToList()))).ToList();
        var boxes = solids.Select(t => { var q = t.S.Outer.SelectMany(o => new[] { t.S.At(o), t.S.At(o) + t.S.D * t.S.Depth }).ToList(); return (Lo: new P3(q.Min(x => x.X), q.Min(x => x.Y), q.Min(x => x.Z)), Hi: new P3(q.Max(x => x.X), q.Max(x => x.Y), q.Max(x => x.Z))); }).ToList();
        const double d = 97;
        static bool In(Solid s, P3 q)
        {
            var v = q - s.O; double det = Solid.Dot(Solid.Cross(s.U, s.V), s.D);
            double a = Solid.Dot(Solid.Cross(v, s.V), s.D) / det, b = Solid.Dot(Solid.Cross(s.U, v), s.D) / det, c = Solid.Dot(Solid.Cross(s.U, s.V), v) / det;
            return c > 0 && c < s.Depth && Geo.Inside(s.Outer, new P2(a, b)) && !s.Holes.Any(h => Geo.Inside(h, new P2(a, b)));
        }
        double x0 = boxes.Min(b => b.Lo.X), x1 = boxes.Max(b => b.Hi.X), y0 = boxes.Min(b => b.Lo.Y), y1 = boxes.Max(b => b.Hi.Y), z0 = boxes.Min(b => b.Lo.Z), z1 = boxes.Max(b => b.Hi.Z);
        long n = 0;
        var seeds = new Random(7); var rnds = Enumerable.Range(0, (int)((x1 - x0) / (2 * d)) + 2).Select(_ => new Random(seeds.Next())).ToArray();
        Parallel.For(0, (int)((x1 - x0) / (2 * d)) + 1, i =>
        {
            var rnd = rnds[i];
            double xc = x0 + i * 2 * d;
            var bx = Enumerable.Range(0, boxes.Count).Where(k => boxes[k].Lo.X <= xc + 2 * d && boxes[k].Hi.X >= xc).ToList(); if (bx.Count == 0) return;
            for (double yc = y0; yc < y1; yc += 2 * d)
            {
                var by = bx.Where(k => boxes[k].Lo.Y <= yc + 2 * d && boxes[k].Hi.Y >= yc).ToList(); if (by.Count == 0) continue;
                for (double zc = z0; zc < z1; zc += d)
                {
                    double x = xc + rnd.NextDouble() * 2 * d, y = yc + rnd.NextDouble() * 2 * d, z = zc + rnd.NextDouble() * d;
                    var q = new P3(x, y, z);
                    if (by.Any(k => boxes[k].Lo.Z <= z && boxes[k].Hi.Z >= z && In(solids[k].S, q) && !solids[k].V.Any(v => In(v, q)))) Interlocked.Increment(ref n);
                }
            }
        });
        double union = n * 4 * d * d * d / 1e9;
        Assert.True(Math.Abs(net / union - 1) < 0.01, $"{demo}: shuma {net:0.0} m³, bashkimi {union:0.0} m³");
    }
}
