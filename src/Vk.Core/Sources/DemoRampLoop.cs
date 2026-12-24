namespace Vk.Core.Sources;

public static partial class Demo
{
    /// <summary>
    /// Garazh prove me dy nënkate (−6.00, −3.00, ±0.00) dhe rrugë rampash në hark: nga radieri R1 (çerek harku, mbi mbushje) → R2
    /// (e drejtë) → R3 (hark) → kati −3.00, pastaj R4 → R5 → R6 → ±0.00 fiks sipër tyre. Rrezja brenda 1.50 m, jashtë 6.50 m; muri i
    /// jashtëm ndjek harkun, muri i brendshëm është vetëm te pjesa e drejtë. Anash: parkimi 12.00 × 23.25 m me kolona, trarë, soletë S20.
    /// </summary>
    public static VkProject RampLoop()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-RL", Object = "GARAZH ME RAMPA NË HARK – PLANET E STRUKTURAVE", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        var names = new[] { "KATI -2", "KATI -1", "PERDHE" }; var lv = new[] { -6000.0, -3000, 0 };
        for (int i = 0; i < 3; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        const double Ri = 1500, Ro = 6500, T = 250, Yn = 10000, H = 200, Rw = Ro + T / 2;
        double[] gx = { -12000, -6000, 0 }, gy = { Yn + Rw, 11000, 5000, -1000, -Rw };
        for (int i = 0; i < 3; i++) p.Grids.Add(new Grid { Name = "ABC"[i].ToString(), A = new P2(gx[i], gy[^1] - 1500), B = new P2(gx[i], gy[0] + 1500) });
        for (int j = 0; j < 5; j++) p.Grids.Add(new Grid { Name = (j + 1).ToString(), A = new P2(gx[0] - 1500, gy[j]), B = new P2(Rw + 1500, gy[j]) });
        int id = 1;
        P3 At(P2 q, double z) => new(q.X, q.Y, z);
        P2 cn = new(0, Yn), cs = new(0, 0);
        // harku nga a0 te a1 (gradë) me hap 10°
        static List<P2> Arc(P2 c, double r, double a0, double a1) { int n = (int)Math.Round(Math.Abs(a1 - a0) / 10); return Enumerable.Range(0, n + 1).Select(i => c + new P2(r, 0).Rot((a0 + (a1 - a0) * i / n) * Math.PI / 180)).ToList(); }

        // radieri 60 cm: parkimi dhe rrethi i rampave me 50 cm jashtë mureve
        var raft = new List<P2> { new(gx[0] - 625, -Rw - 625), new(0, -Rw - 625) };
        raft.AddRange(Arc(cs, Rw + 625, -90, 0).Skip(1)); raft.AddRange(Arc(cn, Rw + 625, 0, 90)); raft.Add(new P2(gx[0] - 625, Yn + Rw + 625));
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", B = 600, Outline = raft.Select(q => At(q, lv[0])).ToList() });

        void Wall(string type, P2 a, P2 b, int f, List<P2>? path = null) => p.Elements.Add(new Element
        {
            Id = $"W{id++}", Cat = Cat.Wall, Type = type, B = T, H = lv[f + 1] - lv[f], P1 = At(a, lv[f]), P2 = At(b, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1], Path = path?.Select(q => At(q, lv[f])).ToList(),
        });
        for (int f = 0; f < 2; f++)
        {
            P2 a = new(gx[0], -Rw), b = new(0, -Rw), c = new(Rw, 0), d = new(Rw, Yn), e = new(0, Yn + Rw), g = new(gx[0], Yn + Rw);
            Wall("MUR BAZAMENTI 25", a, b, f); Wall("MUR BAZAMENTI 25", b, c, f, Arc(cs, Rw, -90, 0)); Wall("MUR BAZAMENTI 25", c, d, f);
            Wall("MUR BAZAMENTI 25", d, e, f, Arc(cn, Rw, 0, 90)); Wall("MUR BAZAMENTI 25", e, g, f); Wall("MUR BAZAMENTI 25", g, a, f);
            Wall("MUR 25", new P2(Ri - T / 2, 0), new P2(Ri - T / 2, Yn), f);
            int k = 1;
            for (int j = 1; j < 4; j++) for (int i = 1; i < 3; i++)
                p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K40x40", Mark = $"K{k++}", B = 400, H = 400, P1 = At(new P2(gx[i], gy[j]), lv[f]), P2 = At(new P2(gx[i], gy[j]), lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1] });
        }
        for (int f = 1; f < 3; f++)
        {
            int k = 1;
            void Beam(P2 a, P2 b, string mark) => p.Elements.Add(new Element { Id = $"T{id++}", Cat = Cat.Beam, Type = "T30x50", Mark = mark, B = 300, H = 500, P1 = At(a, lv[f]), P2 = At(b, lv[f]), BaseLevel = names[f] });
            for (int j = 1; j < 4; j++, k++) for (int i = 0; i < 2; i++) Beam(new P2(gx[i], gy[j]), new P2(gx[i + 1], gy[j]), $"T{k}-{i + 1}");
            for (int i = 1; i < 3; i++, k++) for (int j = 4; j > 0; j--) Beam(new P2(gx[i], gy[j]), new P2(gx[i], gy[j - 1]), $"T{k}-{5 - j}");
            for (int i = 0; i < 2; i++) for (int j = 0; j < 4; j++)
                p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "S20", B = H, Outline = Geo.Offset(new List<P2> { new(gx[i], gy[j + 1]), new(gx[i + 1], gy[j + 1]), new(gx[i + 1], gy[j]), new(gx[i], gy[j]) }, 150).Select(q => At(q, lv[f])).ToList() });
        }

        // rampat: tri copa për kat, si dysheme e pjerrët në Revit (harku si vijë e thyer me kuota)
        void ArcRamp(P2 c, double a0, double a1, double z0, double z1)
        {
            var o = Arc(c, Ro, a0, a1).Select((q, i) => (q, i)).ToList(); int m = o.Count - 1;
            var pts = o.Select(x => At(x.q, z0 + (z1 - z0) * x.i / m)).ToList();
            pts.AddRange(Arc(c, Ri, a1, a0).Select((q, i) => At(q, z1 + (z0 - z1) * i / m)));
            p.Elements.Add(new Element { Id = $"R{id++}", Cat = Cat.Slab, Type = "S20_rampa", B = H, Outline = pts });
        }
        for (int f = 0; f < 2; f++)
        {
            double z = lv[f];
            ArcRamp(cn, 90, 0, z, z + 600);
            p.Elements.Add(new Element { Id = $"R{id++}", Cat = Cat.Slab, Type = "S20_rampa", B = H, Outline = { At(new(Ri, Yn), z + 600), At(new(Ro, Yn), z + 600), At(new(Ro, 0), z + 2400), At(new(Ri, 0), z + 2400) } });
            ArcRamp(cs, 0, -90, z + 2400, z + 3000);
        }
        return p;
    }
}
