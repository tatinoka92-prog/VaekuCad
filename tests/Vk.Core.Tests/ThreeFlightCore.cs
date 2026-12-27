using Vk.Core;

namespace Vk.Core.Tests;

/// <summary>Kafaz me shkallë tre krahëshe rreth një vrime të ngushtë (gjeometri prove): 8 + 3 + 8 ngjitje 17/28, krahu i mesit vetëm 56 cm.</summary>
static class ThreeFlightCore
{
    public static VkProject Build(bool mirror = false)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "SHKALLË", Object = "PROVE", Concrete = "C30/37" } }; int id = 1;
        double[] gx = { 0, 5600, 11200, 16800 }, gy = { 0, 6000, 12000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = $"{i + 1}", A = new P2(gx[i], -2000), B = new P2(gx[i], gy[^1] + 2000) });
        for (int j = 0; j < gy.Length; j++) p.Grids.Add(new Grid { Name = "ABC"[j].ToString(), A = new P2(-2000, gy[j]), B = new P2(gx[^1] + 2000, gy[j]) });
        double[] lv = { 0, 3230, 6460, 9690 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = i == 0 ? "THEMELI" : $"KATI {i}", Elev = lv[i] });
        List<P3> Rect(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
        p.Elements.Add(new Element { Id = $"F{id++}", Cat = Cat.Foundation, Type = "Radier 60", B = 600, Outline = Rect(0, -600, -600, gx[^1] + 600, gy[^1] + 600) });
        double x0 = gx[1] + 125, x1 = x0 + 3550, y0 = 1000, y1 = y0 + 3000; double M(double y) => mirror ? y0 + y1 - y : y;
        for (int f = 0; f + 1 < lv.Length; f++)
        {
            double z0 = lv[f], z1 = lv[f + 1], rh = (z1 - z0) / 19;
            foreach (var x in gx) foreach (var y in gy) p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1) });
            void Beam(double ax, double ay, double bx, double by, double b = 300) => p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "T", B = b, H = 500, P1 = new P3(ax, ay, z1), P2 = new P3(bx, by, z1) });
            foreach (var y in gy) for (int i = 0; i + 1 < gx.Length; i++) Beam(gx[i], y, gx[i + 1], y);
            foreach (var x in gx) for (int j = 0; j + 1 < gy.Length; j++) Beam(x, gy[j], x, gy[j + 1]);
            Beam(x1 + 125, y0 - 1000, x1 + 125, gy[1], 250);                                     // trau te fillimi i krahut: faqja e tij 0–25 cm nga ngjitja e parë
            void Wall(double ax, double ay, double bx, double by) => p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = "M 25", B = 250, H = z1 - z0, P1 = new P3(ax, ay, z0), P2 = new P3(bx, by, z0) });
            Wall(x0 - 125, y0 - 125, x1, y0 - 125); Wall(x0 - 125, y1 + 125, x1, y1 + 125); Wall(x0 - 125, y0 - 125, x0 - 125, y1 + 125);
            var slab = new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = Rect(z1, -150, -150, gx[^1] + 150, gy[^1] + 150) }; slab.Holes.Add(Rect(z1, x0, y0, x1, y1)); p.Elements.Add(slab);
            // krahu 1 poshtë, pushimi, 3 ngjitje, pushimi, krahu 2 sipër
            double w = 1220, tr = 280, xl = x1 - 7 * tr, za = z0 + 8 * rh, zb = z0 + 11 * rh;
            void St(double sx, double sy, double sz, double ex, double ey, double ez, int n, double ax, double ay, double bx, double by) =>
                p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Mark = "SHK1", Type = "Shkallë monolite", B = 180, Steps = n, P1 = new P3(sx, M(sy), sz), P2 = new P3(ex, M(ey), ez), Outline = Rect(sz, ax, Math.Min(M(ay), M(by)), bx, Math.Max(M(ay), M(by))) });
            St(x1, y0 + w / 2, z0, xl, y0 + w / 2, za, 8, xl, y0, x1, y0 + w);
            St(x0, y0 + w / 2, za, xl, y0 + w / 2, za, 0, x0, y0, xl, y0 + w);
            St((x0 + xl) / 2, y0 + w, za, (x0 + xl) / 2, y1 - w, zb, 3, x0, y0 + w, xl, y1 - w);
            St(x0, y1 - w / 2, zb, xl, y1 - w / 2, zb, 0, x0, y1 - w, xl, y1);
            St(xl, y1 - w / 2, zb, x1, y1 - w / 2, z1, 8, xl, y1 - w, x1, y1);
        }
        return p;
    }
}
