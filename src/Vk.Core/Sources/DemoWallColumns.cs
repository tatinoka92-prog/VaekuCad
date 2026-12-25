namespace Vk.Core.Sources;

public static partial class Demo
{
    /// <summary>
    /// Muret që takojnë kolona dhe muret që takohen me njëri-tjetrin, krah për krah: muri ndërmjet dy kolonave, muri me kolonë në mes dhe
    /// skaje të lira, muri me derë që mbaron te një kolonë, qoshja me kolonë dhe qoshja pa kolonë, T-ja; poshtë bodrumi me mure bazamenti
    /// ku tri qoshe kanë kolonë dhe një jo.
    /// </summary>
    public static VkProject WallColumns()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-MK", Object = "NDËRTESË ME MURE DHE KOLONA – SKAJET E MUREVE TE KOLONAT", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 12000, 18000 }, gy = { 0, 6000, 12000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], gy[^1] + 1500) });
        for (int j = 0; j < gy.Length; j++) p.Grids.Add(new Grid { Name = "ABC"[j].ToString(), A = new P2(-1500, gy[j]), B = new P2(gx[^1] + 1500, gy[j]) });
        var names = new[] { "PODRUMI", "PERDHE", "KATI 1", "KATI 2", "KATI 3", "TARACA" }; var lv = new[] { -3200.0, 0, 3400, 6600, 9800, 13000 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        P3 At(P2 q, double z) => new(q.X, q.Y, z);
        int id = 1, nst = lv.Length - 1;
        p.Elements.Add(new Element
        {
            Id = "F1", Cat = Cat.Foundation, Type = "Radier 80", B = 800,
            Outline = new() { new P3(-800, -800, lv[0]), new P3(gx[^1] + 800, -800, lv[0]), new P3(gx[^1] + 800, gy[^1] + 800, lv[0]), new P3(-800, gy[^1] + 800, lv[0]) },
        });
        void Column(double x, double y, double b, double h, int f, string mark) => p.Elements.Add(new Element
        {
            Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{h / 10:0}", Mark = mark, B = b, H = h, P1 = At(new(x, y), lv[f]), P2 = At(new(x, y), lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
        });
        void Wall(string type, string mark, double t, P2 a, P2 b, int f, Opening? door = null)
        {
            var e = new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = type, Mark = mark, B = t, H = lv[f + 1] - lv[f], P1 = At(a, lv[f]), P2 = At(b, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1] };
            if (door is not null) e.Openings.Add(door);
            p.Elements.Add(e);
        }
        for (int f = 0; f < nst; f++)
        {
            // kolonat në çdo kryqëzim, përveç 4/C: aty qoshja e bazamentit është pa kolonë
            int k = 1;
            for (int j = 0; j < 3; j++) for (int i = 0; i < 4; i++, k++) if (!(i == 3 && j == 2)) Column(gx[i], gy[j], 400, 600, f, $"K{k}");
            // aksi B: muri ndërmjet dy kolonave, me fytyrën në një vijë me kolonat
            Wall("MUR 25", "M1", 250, new(gx[0], gy[1] + 175), new(gx[1], gy[1] + 175), f);
            // aksi 3: kolona në mes të murit, skajet e lira
            Wall("MUR 25", "M2", 250, new(gx[2], gy[1] - 1900), new(gx[2], gy[1] + 1900), f);
            // aksi 2, pas kolonës: mur me derë
            Wall("MUR 25", "M3", 250, new(gx[1], gy[1]), new(gx[1], gy[1] + 4200), f, new Opening { Offset = 2100, Width = 1000, Sill = 0, Head = 2200, Kind = "derë" });
            // qoshe dhe T pa kolonë: koloncina mbetet
            Wall("MUR 25", "M4", 250, new(gx[2] + 1800, gy[1] - 1500), new(gx[2] + 1800, gy[1] + 1500), f);
            Wall("MUR 25", "M5", 250, new(gx[2] + 1800, gy[1] + 1500), new(gx[2] + 4400, gy[1] + 1500), f);
        }
        // bodrumi: muret e bazamentit në akset e jashtme
        Wall("MUR BAZAMENTI 30", "", 300, new(gx[0], gy[0]), new(gx[3], gy[0]), 0); Wall("MUR BAZAMENTI 30", "", 300, new(gx[3], gy[0]), new(gx[3], gy[2]), 0);
        Wall("MUR BAZAMENTI 30", "", 300, new(gx[3], gy[2]), new(gx[0], gy[2]), 0); Wall("MUR BAZAMENTI 30", "", 300, new(gx[0], gy[2]), new(gx[0], gy[0]), 0);
        for (int f = 1; f <= nst; f++)
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 25", B = 250,
                Outline = new() { new P3(-300, -300, lv[f]), new P3(gx[^1] + 300, -300, lv[f]), new P3(gx[^1] + 300, gy[^1] + 300, lv[f]), new P3(-300, gy[^1] + 300, lv[f]) },
            });
        return p;
    }
}
