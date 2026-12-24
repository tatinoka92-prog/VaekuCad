namespace Vk.Core.Sources;

public static partial class Demo
{
    /// <summary>
    /// Projekt prove me krah të kthyer: godina drejtkëndore me akset B–E / 3–5 (7.40 / 6.80 m) dhe krahu me akset A'–D' / 1–2 i
    /// kthyer 21.3°, ndërmjet tyre paneli në formë pyke. Kolona 80x50 sipas rrjetës së vet, trarë të sheshtë 70x30, soletë me
    /// traveta ST 30, kafazi "ASH-A1" i kthyer me derë 125/230 në çdo kat, dy mure që takohen me kënd të ngushtë dhe bodrumi me
    /// mur në hark (R = 4.00 m) te këndi E/5.
    /// </summary>
    public static VkProject Wing()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-K", Object = "NDËRTESË ME KRAH TË KTHYER – PLANET E STRUKTURAVE", Location = "Durrës",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        const double L = 7400, B = 6800, D = 6600; double ang = -21.3 * Math.PI / 180, h = 300;
        var names = new[] { "BODRUM", "PERDHE", "KATI 1", "TARRACA" }; var lv = new[] { -3000.0, 0, 3200, 6400 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Length - 1, id = 1;
        P2 u = new P2(1, 0).Rot(ang), v = u.Perp, o = new(-3000, 8500);
        P2 W(double x, double y) => o + u * x + v * y;                       // krahu: pika në rrjetën e vet
        P3 At(P2 q, double z) => new(q.X, q.Y, z);
        double[] gx = { 0, L, 2 * L, 3 * L }, gy = { 0, -B, -2 * B };
        for (int i = 0; i < 4; i++) p.Grids.Add(new Grid { Name = "BCDE"[i].ToString(), A = new P2(gx[i], gy[2] - 1500), B = new P2(gx[i], 1500) });
        for (int j = 0; j < 3; j++) p.Grids.Add(new Grid { Name = (j + 3).ToString(), A = new P2(-1500, gy[j]), B = new P2(gx[3] + 1500, gy[j]) });
        for (int i = 0; i < 4; i++) p.Grids.Add(new Grid { Name = "ABCD"[i] + "'", A = W(i * L, -1500), B = W(i * L, D + 1500) });
        for (int j = 0; j < 2; j++) p.Grids.Add(new Grid { Name = (2 - j).ToString(), A = W(-1500, j * D), B = W(3 * L + 1500, j * D) });

        // themeli: kontura e gjithë objektit, 80 cm
        var rim = new[] { new P2(-1200, gy[2] - 1200), new(gx[3] + 1200, gy[2] - 1200), new(gx[3] + 1200, 1200), W(3 * L + 1200, 0), W(3 * L + 1200, D + 1200), W(-1200, D + 1200), W(-1200, -1200), new(-1200, 1200) };
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 80", B = 800, Outline = rim.Select(q => At(q, lv[0])).ToList() });

        void Column(P2 q, double a, int f, string mark) => p.Elements.Add(new Element
        {
            Id = $"C{id++}", Cat = Cat.Column, Type = "K80x50", Mark = mark, B = 800, H = 500, Angle = a, P1 = At(q, lv[f]), P2 = At(q, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
        });
        void Beam(P2 a, P2 b, int f, string mark) => p.Elements.Add(new Element
        { Id = $"T{id++}", Cat = Cat.Beam, Type = "T70x30", Mark = mark, B = 700, H = h, P1 = At(a, lv[f]), P2 = At(b, lv[f]), BaseLevel = names[f] });
        void Wall(string type, string mark, P2 a, P2 b, int f, Opening? door = null, List<P2>? path = null)
        {
            var e = new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = type, Mark = mark, B = 250, H = lv[f + 1] - lv[f], P1 = At(a, lv[f]), P2 = At(b, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1] };
            if (door is not null) e.Openings.Add(door);
            if (path is not null) e.Path = path.Select(q => At(q, lv[f])).ToList();
            p.Elements.Add(e);
        }
        // paneli ndërmjet trarëve: soleta fillon te faqja e tyre
        void Panel(int f, params P2[] c) => p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "ST 30 traveta", B = h, Outline = Geo.Offset(c, 350).Select(q => At(q, lv[f])).ToList() });

        var cc = new P2(gx[3] - 4000, gy[2] + 4000);                          // harku te këndi E/5
        for (int f = 0; f < nst; f++)
        {
            int k = 1;
            for (int j = 0; j < 3; j++) for (int i = 0; i < 4; i++) if (!(i == 3 && j == 2)) Column(new P2(gx[i], gy[j]), 0, f, $"K{k++}");
            for (int j = 0; j < 2; j++) for (int i = 0; i < 4; i++) Column(W(i * L, j * D), ang, f, $"K{k++}");
            // kafazi 2.05 × 2.05 m (aks–aks) në panelin A'–B' / 1–2, dera në anën e poshtme
            P2 k0 = W(1500, 2600), k1 = W(3550, 2600), k2 = W(3550, 4650), k3 = W(1500, 4650);
            Wall("MUR ASHENSORI 25", "ASH-A1-S", k0, k1, f, f == 0 ? null : new Opening { Offset = 400, Width = 1250, Sill = 0, Head = 2300, Kind = "derë" });
            Wall("MUR ASHENSORI 25", "ASH-A1-L", k1, k2, f); Wall("MUR ASHENSORI 25", "ASH-A1-V", k2, k3, f); Wall("MUR ASHENSORI 25", "ASH-A1-P", k3, k0, f);
            // dy mure me kënd 21.3° ndërmjet tyre (një sipas B–E, një sipas A'–D')
            var t = new P2(4000, -1500);
            Wall("MUR 25", "M1", new P2(4000, -4500), t, f); Wall("MUR 25", "M2", t, t - v * 3100, f);
        }
        // bodrumi: muret e bazamentit në anën E dhe 5 me kalimin në hark
        var arc = Enumerable.Range(0, 13).Select(i => cc + new P2(4000, 0).Rot(-Math.PI / 2 * i / 12)).ToList();
        Wall("MUR BAZAMENTI 25", "", new P2(gx[3], 0), arc[0], 0);
        Wall("MUR BAZAMENTI 25", "", arc[0], arc[^1], 0, null, arc);
        Wall("MUR BAZAMENTI 25", "", arc[^1], new P2(0, gy[2]), 0);
        for (int f = 1; f <= nst; f++)
        {
            int k = 1; double e = 0;
            for (int j = 0; j < 3; j++) { for (int i = 0; i < 3; i++) if (!(i == 2 && j == 2)) Beam(new P2(gx[i], gy[j]), new P2(gx[i + 1], gy[j]), f, $"T{k}-{i + 1}"); k++; }
            for (int i = 0; i < 4; i++) { for (int j = 1; j >= 0; j--) if (!(i == 3 && j == 1)) Beam(new P2(gx[i], gy[j + 1]), new P2(gx[i], gy[j]), f, $"T{k}-{2 - j}"); k++; }
            for (int j = 0; j < 2; j++) { for (int i = 0; i < 3; i++) Beam(W(i * L, j * D), W((i + 1) * L, j * D), f, $"T{k}-{i + 1}"); k++; }
            for (int i = 0; i < 4; i++) Beam(W(i * L, 0), W(i * L, D), f, $"T{k++}");
            // lidhja e dy pjesëve
            for (int i = 0; i < 3; i++) Beam(new P2(gx[i], e), W(i * L, 0), f, $"T{k++}");
            for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++)
                if (!(i == 2 && j == 1)) Panel(f, new(gx[i], gy[j + 1]), new(gx[i + 1], gy[j + 1]), new(gx[i + 1], gy[j]), new(gx[i], gy[j]));
            // këndi E/5: soleta në konsol me skaj në hark
            Panel(f, new List<P2> { new(gx[2], gy[2]), new(gx[2], gy[1]), new(gx[3], gy[1]) }.Concat(arc).Reverse().ToArray());
            for (int i = 0; i < 2; i++) Panel(f, new(gx[i], 0), new(gx[i + 1], 0), W((i + 1) * L, 0), W(i * L, 0));
            for (int i = 1; i < 3; i++) Panel(f, W(i * L, 0), W((i + 1) * L, 0), W((i + 1) * L, D), W(i * L, D));
            var core = new[] { W(1625, 2725), W(3425, 2725), W(3425, 4525), W(1625, 4525) };
            Panel(f, W(0, 0), W(L, 0), W(L, D), W(0, D));
            p.Elements[^1].Holes.Add(core.Select(q => At(q, lv[f])).ToList());
        }
        return p;
    }
}
