using Vk.Core.Edit;

namespace Vk.Core.Sources;

public static partial class Demo
{
    /// <summary>
    /// Moduli "Kullat": tre objekte mbi një nëntokë të përbashkët. KULLA A (5 kate) dhe KULLA B (3 kate më të larta) vijnë nga modeli,
    /// KULLA C është tip i A-së, e rrotulluar 90° te ana tjetër e nëntokës.
    /// </summary>
    public static VkProject Towers()
    {
        var p = TwoBuildings();
        var s = new PlanSession(p, new PlanFile(), null, Rules.Urim.Default);
        s.Do(PlanTowers.Split(s.Live, PlanTowers.Propose(s.Live)));
        s.Do(PlanTowers.Copy(s, "KULLA A", "KULLA C", new P2(15000, 5000), 90, link: true));
        return Down(PlanSession.Geometry(p, s.File, new List<string>()));
    }

    /// <summary>Kolonat e kullave mbi murin rrethues zbresin deri te radieri: muri 25 nuk i mban shufrat e kolonës 40x50.</summary>
    static VkProject Down(VkProject p)
    {
        var top = p.Of(Cat.Column).Where(c => Math.Abs(c.P1.Z) < 1 && !p.Of(Cat.Column).Any(q => Math.Abs(q.P2.Z) < 1 && (q.P2.XY - c.P1.XY).Len < 1)).ToList(); int n = p.Elements.Count(e => e.Id.StartsWith("CB"));
        foreach (var c in top)
            p.Elements.Add(new Element
            {
                Id = $"CB{++n}", Cat = Cat.Column, Type = c.Type, B = c.B, H = c.H, Angle = c.Angle, P1 = new P3(c.P1.X, c.P1.Y, -3000), P2 = c.P1, BaseLevel = "KATI -1", TopLevel = "PERDHE",
                Req = c.Req is { } q ? new Requirement { AsLong = q.AsLong, NEd = q.NEd + 200, NEdMin = q.NEdMin + 120, Source = "demo" } : null,
            });
        return p;
    }

    /// <summary>I njëjti projekt siç vjen nga Revit-i ose MIDAS-i: katet e të dy objekteve në një listë, pa kulla.</summary>
    public static VkProject TwoBuildings()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo { Name = "KULLAT", Object = "KOMPLEKS BANIMI ME TRE KULLA – PROVË", Location = "Tiranë", Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37" };
        double[] gx = { 0, 5000, 10000, 15000, 20000, 25000 }, gy = { 0, 5000, 10000, 15000, 20000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 21500) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = "ABCDE"[i].ToString(), A = new P2(-1500, gy[i]), B = new P2(26500, gy[i]) });
        void L(string n, double z) => p.Levels.Add(new Level { Name = n, Elev = z });
        L("KATI -1", -3000); L("PERDHE", 0);
        double[] za = { 0, 3000, 6000, 9000, 12000, 15000 }, zb = { 0, 3000, 6600, 10200 };
        for (int i = 1; i < za.Length; i++) L(i == za.Length - 1 ? "TARRACA A" : $"KATI {i}", za[i]);
        L("KATI 2 B", zb[2]); L("TARRACA B", zb[3]);
        string At(double z) => p.LevelAt(z)?.Name ?? "";
        int id = 1;
        void Col(double x, double y, double z0, double z1, double n, double b = 400) => p.Elements.Add(new Element
        {
            Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x50", B = b, H = 500, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1), BaseLevel = At(z0), TopLevel = At(z1),
            Req = new Requirement { AsLong = 2000, NEd = Math.Round(n), NEdMin = Math.Round(0.6 * n), Source = "demo" },
        });
        void Beam(double x0, double y0, double x1, double y1, double z) => p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(x0, y0, z), P2 = new P3(x1, y1, z), Req = BeamReq() });
        void Wall(double x0, double y0, double x1, double y1, double z0, double z1) => p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = z1 - z0, P1 = new P3(x0, y0, z0), P2 = new P3(x1, y1, z0), BaseLevel = At(z0), TopLevel = At(z1) });
        Element Slab(double x0, double y0, double x1, double y1, double z, double h, Cat c = Cat.Slab)
        {
            var e = new Element { Id = $"S{id++}", Cat = c, Type = c == Cat.Foundation ? "Radier 60" : $"Soletë {h / 10:0}", B = h, Outline = new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) } };
            p.Elements.Add(e); return e;
        }
        // nëntoka: radieri, muret rreth e qark, kolonat, soleta e përdhesës
        Slab(-600, -600, 25600, 20600, -3000, 600, Cat.Foundation);
        Wall(0, 0, 25000, 0, -3000, 0); Wall(25000, 0, 25000, 20000, -3000, 0); Wall(25000, 20000, 0, 20000, -3000, 0); Wall(0, 20000, 0, 0, -3000, 0);
        foreach (var x in gx[1..^1]) foreach (var y in gy[1..^1]) Col(x, y, -3000, 0, 1500, 500);
        foreach (var y in gy[1..^1]) Beam(0, y, 25000, y, 0);
        foreach (var x in gx[1..^1]) Beam(x, 0, x, 20000, 0);
        var ground = Slab(-125, -125, 25125, 20125, 0, 200);
        // kulla: kolonat çdo 5 m, trarët, soleta me hapjen e shkallës, muri i ngurtësimit dhe shkalla
        void Body(double x0, double y0, int nx, int ny, double[] z, bool stair)
        {
            double x1 = x0 + nx * 5000, y1 = y0 + ny * 5000;
            for (int f = 0; f + 1 < z.Length; f++)
            {
                for (int i = 0; i <= nx; i++) for (int j = 0; j <= ny; j++) Col(x0 + i * 5000, y0 + j * 5000, z[f], z[f + 1], (i % nx == 0 || j % ny == 0 ? 110 : 200) * (z.Length - 1 - f));
                for (int j = 0; j <= ny; j++) Beam(x0, y0 + j * 5000, x1, y0 + j * 5000, z[f + 1]);
                for (int i = 0; i <= nx; i++) Beam(x0 + i * 5000, y0, x0 + i * 5000, y1, z[f + 1]);
                Wall(x0 + 1500, y0, x0 + 3500, y0, z[f], z[f + 1]);
                var s = Slab(x0 - 150, y0 - 150, x1 + 150, y1 + 150, z[f + 1], 180);
                if (!stair) continue;
                double hx = x0 + 6000, hy = y0 + 5400, r = (z[f + 1] - z[f]) / 2;
                List<P3> Hole(double q) => new() { new(hx, hy, q), new(hx + 2600, hy, q), new(hx + 2600, hy + 4000, q), new(hx, hy + 4000, q) };
                if (f + 2 < z.Length) s.Holes.Add(Hole(z[f + 1]));
                if (f + 2 >= z.Length) continue;          // mbi katin e fundit nuk ngjitet
                p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Type = "Shkallë 20", Mark = "SHK1", B = 200, Steps = 9, P1 = new P3(hx + 600, hy, z[f]), P2 = new P3(hx + 600, hy + 2400, z[f] + r),
                    Outline = new() { new(hx, hy, z[f]), new(hx + 1200, hy, z[f]), new(hx + 1200, hy + 2400, z[f] + r), new(hx, hy + 2400, z[f] + r) } });
                p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Type = "Pushim 20", Mark = "SHK1", B = 200, P1 = new P3(hx, hy + 2400, z[f] + r), P2 = new P3(hx, hy + 2400, z[f] + r),
                    Outline = new() { new(hx, hy + 2400, z[f] + r), new(hx + 2600, hy + 2400, z[f] + r), new(hx + 2600, hy + 4000, z[f] + r), new(hx, hy + 4000, z[f] + r) } });
                p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Type = "Shkallë 20", Mark = "SHK1", B = 200, Steps = 9, P1 = new P3(hx + 2000, hy + 2400, z[f] + r), P2 = new P3(hx + 2000, hy, z[f + 1]),
                    Outline = new() { new(hx + 1400, hy + 2400, z[f] + r), new(hx + 2600, hy + 2400, z[f] + r), new(hx + 2600, hy, z[f + 1]), new(hx + 1400, hy, z[f + 1]) } });
            }
        }
        Body(0, 5000, 2, 2, za, true);
        Body(15000, 0, 2, 1, zb, false);
        return Down(p);
    }
}
