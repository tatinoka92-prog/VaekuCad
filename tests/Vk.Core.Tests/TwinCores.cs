using Vk.Core;

namespace Vk.Core.Tests;

/// <summary>
/// Dy objekte mbi një bazament (gjeometri prove): 10 akse × 7 akse me hapësira të ndryshme, radier, dy kafaze me nga një shkallë U,
/// e dyta e pasqyruar. Planet 1:100 mbushin gati gjithë fletën A1 dhe tabelat e hekurit janë të gjata.
/// </summary>
static class TwinCores
{
    static readonly double[] GX = { 0, 5650, 12450, 18050, 23700, 30500, 36100, 42100, 48500, 52600 }, GY = { 0, 5350, 12150, 18500, 24800, 30950, 37050 };

    /// <param name="storeys">Katet mbi radierin.</param>
    /// <param name="other">Shkalla e dytë me pllakë më të trashë, jo e njëjtë me të parën.</param>
    /// <param name="many">Trarë dytësorë në vende të ndryshme në çdo fushë: tabela e hekurit me shumë rreshta.</param>
    /// <param name="joists">Soletat me traveta në dy drejtime, 30 cm.</param>
    public static VkProject Build(int storeys = 3, bool other = false, bool many = false, bool joists = false)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "DY KAFAZE", Object = "PROVE", Concrete = "C30/37" } }; int id = 1;
        const string names = "ABCDEFG";
        for (int i = 0; i < GX.Length; i++) p.Grids.Add(new Grid { Name = $"{i + 1}", A = new P2(GX[i], -3000), B = new P2(GX[i], GY[^1] + 3000) });
        for (int j = 0; j < GY.Length; j++) p.Grids.Add(new Grid { Name = names[j].ToString(), A = new P2(-3000, GY[j]), B = new P2(GX[^1] + 3000, GY[j]) });
        double[] lv = Enumerable.Range(0, storeys + 1).Select(i => -3230 + 3230.0 * i).ToArray();
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = i == 0 ? "THEMELI" : i == 1 ? "KATI PERDHE" : $"KATI {i - 1}", Elev = lv[i] });
        List<P3> Rect(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
        p.Elements.Add(new Element { Id = $"F{id++}", Cat = Cat.Foundation, Type = "Radier 80", B = 800, Outline = Rect(lv[0], -800, -800, GX[^1] + 800, GY[^1] + 800) });
        // kafazet: ndërmjet akseve 4 dhe 5, nën C dhe mbi E
        var cores = new[] { (Y0: GY[1] + 1500, Y1: GY[2] - 300, Up: true), (Y0: GY[4] + 300, Y1: GY[5] - 850, Up: false) };
        double cx0 = GX[3], cx1 = GX[4];
        for (int f = 0; f < storeys; f++)
        {
            double z0 = lv[f], z1 = lv[f + 1];
            foreach (var x in GX) foreach (var y in GY)
                p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x80", B = 500, H = 800, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1), BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name });
            void Beam(double ax, double ay, double bx, double by) => p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x60", B = 300, H = 600, P1 = new P3(ax, ay, z1), P2 = new P3(bx, by, z1) });
            for (int j = 0; j < GY.Length; j++) for (int i = 0; i + 1 < GX.Length; i++) Beam(GX[i], GY[j], GX[i + 1], GY[j]);
            for (int i = 0; i < GX.Length; i++) for (int j = 0; j + 1 < GY.Length; j++) Beam(GX[i], GY[j], GX[i], GY[j + 1]);
            if (many) for (int j = 0; j + 1 < GY.Length; j++) foreach (int i in new[] { 0, 1, 5, 7 }) { double x = GX[i] + 2000 + 310 * j + 130 * i; Beam(x, GY[j], x, GY[j + 1]); }
            var slab = new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = joists ? "ST 30 dy drejtime" : "Soletë 20", B = joists ? 300 : 200, Outline = Rect(z1, -150, -150, GX[^1] + 150, GY[^1] + 150) };
            foreach (var (y0, y1, up) in cores)
            {
                void Wall(double ax, double ay, double bx, double by) => p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = "M 25", B = 250, H = z1 - z0, P1 = new P3(ax, ay, z0), P2 = new P3(bx, by, z0) });
                Wall(cx0 + 400, y0, cx1 - 400, y0); Wall(cx0 + 400, y1, cx1 - 400, y1); Wall(cx0 + 400, y0, cx0 + 400, y1);
                slab.Holes.Add(Rect(z1, cx0 + 525, y0 + 125, cx0 + 4000, y1 - 125));
                // dy krahë dhe pushimi te muri majtas; te kafazi i dytë krahët ndërrojnë vend (pasqyrim)
                int n = 19, n1 = 10, n2 = 9; double rh = (z1 - z0) / n, tr = 280, xl = cx0 + 525 + 1300, zl = z0 + n1 * rh, ya0 = y0 + 125, yb1 = y1 - 125, w = 1300, t = other && !up ? 200 : 170;
                var (a0, b0) = up ? (ya0, yb1 - w) : (yb1 - w, ya0);
                void St(double sx, double z, double sy, double ex, double ze, double ey, int steps, List<P3> ol) => p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Type = "Shkallë monolite", B = t, Steps = steps, P1 = new P3(sx, sy, z), P2 = new P3(ex, ey, ze), Outline = ol });
                double x1 = xl + (n1 - 1) * tr, x2 = xl + (n2 - 1) * tr;
                St(x1, z0, a0 + w / 2, xl, zl, a0 + w / 2, n1, Rect(z0, xl, a0, x1, a0 + w));
                St(cx0 + 525, zl, (ya0 + yb1) / 2, xl, zl, (ya0 + yb1) / 2, 0, Rect(zl, cx0 + 525, ya0, xl, yb1));
                St(xl, zl, b0 + w / 2, x2, z1, b0 + w / 2, n2, Rect(zl, xl, b0, x2, b0 + w));
            }
            p.Elements.Add(slab);
        }
        return p;
    }
}
