namespace Vk.Core.Sources;

public static partial class Demo
{
    /// <summary>
    /// Bodrum që del jashtë ndërtesës: brenda soleta është në ±0.00, jashtë (oborri mbi bodrum) në −0.15. Trarët, kolonat dhe muret e
    /// bazamentit nën oborr mbarojnë edhe ata në −0.15 dhe duhet të dalin në planin e katit ±0.00, si soleta që mbajnë. Një panel i
    /// oborrit është me traveta. Akset A–D × 1–4; ndërtesa B–D × 2–4, oborri A–B × 2–4 dhe B–D × 1–2.
    /// </summary>
    public static VkProject SunkenYard()
    {
        const double Low = -150, T = 250;
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-OB", Object = "BODRUM ME OBORR NË KUOTËN −0.15", Location = "Tiranë", Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        var names = new[] { "KATI -1", "PERDHE", "KATI 1" }; var lv = new[] { -3000.0, 0, 3200 };
        for (int i = 0; i < 3; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        double[] gx = { 0, 6000, 12000, 18000 }, gy = { -5000, 0, 5500, 11000 };
        for (int i = 0; i < 4; i++) p.Grids.Add(new Grid { Name = "ABCD"[i].ToString(), A = new P2(gx[i], gy[0] - 1500), B = new P2(gx[i], gy[3] + 1500) });
        for (int j = 0; j < 4; j++) p.Grids.Add(new Grid { Name = (j + 1).ToString(), A = new P2(gx[0] - 1500, gy[j]), B = new P2(gx[3] + 1500, gy[j]) });
        int id = 1;
        static P3 At(P2 q, double z) => new(q.X, q.Y, z);
        P2 G(int i, int j) => new(gx[i], gy[j]);
        var line = new List<P2> { G(1, 0), G(3, 0), G(3, 3), G(0, 3), G(0, 1), G(1, 1) };                     // bodrumi në formë L
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 50", B = 500, Outline = Geo.Offset(line, -(T / 2 + 500)).Select(q => At(q, lv[0])).ToList() });

        void Wall(P2 a, P2 b, double top) => p.Elements.Add(new Element
        {
            Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR BAZAMENTI 25", B = T, H = top - lv[0], P1 = At(a, lv[0]), P2 = At(b, lv[0]), BaseLevel = names[0], TopLevel = names[1],
        });
        Wall(G(1, 0), G(3, 0), Low); Wall(G(3, 0), G(3, 1), Low); Wall(G(3, 1), G(3, 3), 0); Wall(G(3, 3), G(1, 3), 0);
        Wall(G(1, 3), G(0, 3), Low); Wall(G(0, 3), G(0, 1), Low); Wall(G(0, 1), G(1, 1), Low); Wall(G(1, 1), G(1, 0), Low);

        void Column(P2 c, double z0, double z1) => p.Elements.Add(new Element
        {
            Id = $"C{id++}", Cat = Cat.Column, Type = "K40x40", B = 400, H = 400, P1 = At(c, z0), P2 = At(c, z1), BaseLevel = z0 < -100 ? names[0] : names[1], TopLevel = z0 < -100 ? names[1] : names[2],
        });
        var mid = new P2(gx[0] + 3500, gy[2]);
        foreach (var c in new[] { G(1, 2), G(2, 2), G(2, 1) }) Column(c, lv[0], 0);
        Column(mid, lv[0], Low);
        foreach (int i in new[] { 1, 2 }) foreach (int j in new[] { 1, 2 }) Column(G(i, j), 0, lv[2]);

        void Beam(P2 a, P2 b, double z, double h, int f) => p.Elements.Add(new Element { Id = $"T{id++}", Cat = Cat.Beam, Type = $"T30x{h / 10:0}", B = 300, H = h, P1 = At(a, z), P2 = At(b, z), BaseLevel = names[f] });
        // ndërtesa ±0.00
        Beam(G(1, 1), G(1, 2), 0, 600, 1); Beam(G(1, 2), G(1, 3), 0, 600, 1); Beam(G(2, 1), G(2, 2), 0, 600, 1); Beam(G(2, 2), G(2, 3), 0, 600, 1);
        Beam(G(1, 1), G(2, 1), 0, 600, 1); Beam(G(2, 1), G(3, 1), 0, 600, 1); Beam(G(1, 2), G(2, 2), 0, 600, 1); Beam(G(2, 2), G(3, 2), 0, 600, 1);
        // oborri −0.15
        Beam(G(0, 2), mid, Low, 500, 1); Beam(mid, G(1, 2), Low, 500, 1);
        Beam(new P2(mid.X, gy[1]), mid, Low, 500, 1); Beam(mid, new P2(mid.X, gy[3]), Low, 500, 1);
        Beam(G(2, 0), G(2, 1), Low, 500, 1);
        // kati 1
        Beam(G(1, 1), G(2, 1), lv[2], 500, 2); Beam(G(1, 2), G(2, 2), lv[2], 500, 2); Beam(G(1, 1), G(1, 2), lv[2], 500, 2); Beam(G(2, 1), G(2, 2), lv[2], 500, 2);

        // soletat, panel për panel, nga faqja në faqe (si në Revit)
        void Slab(double x0, double y0, double x1, double y1, double z, double h, string type) => p.Elements.Add(new Element
        {
            Id = $"S{id++}", Cat = Cat.Slab, Type = type, B = h, Outline = new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) },
        });
        const double B = 150, W = T / 2;
        for (int i = 1; i < 3; i++) for (int j = 1; j < 3; j++)
            Slab(gx[i] + B, gy[j] + B, gx[i + 1] - (i == 2 ? W : B), gy[j + 1] - (j == 2 ? W : B), 0, 200, "S20");
        for (int i = 0; i < 2; i++) for (int j = 1; j < 3; j++)
            Slab(i == 0 ? W : mid.X + B, gy[j] + (j == 1 ? W : B), i == 0 ? mid.X - B : gx[1] - B, gy[j + 1] - (j == 2 ? W : B), Low, 200, "S20");
        Slab(gx[1] + W, gy[0] + W, gx[2] - B, gy[1] - B, Low, 200, "S20");
        Slab(gx[2] + B, gy[0] + W, gx[3] - W, gy[1] - B, Low, 300, "TRAVETA 30");
        Slab(gx[1] + B, gy[1] + B, gx[2] - B, gy[2] - B, lv[2], 200, "S20");
        return p;
    }
}
