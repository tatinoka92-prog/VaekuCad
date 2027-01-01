namespace Vk.Core.Sources;

/// <summary>Projekt prove (si MIDAS pa armim): 4×3 akse, themel + 7 kate. Për testet dhe vk-preview.</summary>
public static partial class Demo
{
    /// <summary>Ngarkesa në kombinimin sizmik G + ψ2Q për m² kati (kN/m²), për NEd e demos.</summary>
    const double QSeismic = 8;

    /// <summary>Gjerësia e ndikimit të një kolone në një drejtim: gjysma e hapave fqinjë.</summary>
    static double Trib(double[] g, double v)
    {
        int i = Array.FindIndex(g, x => Math.Abs(x - v) < 1);
        if (i < 0)
        {
            // jashtë akseve (kolona në mes të traut transferues): gjysma e hapësirës ndërmjet akseve fqinje
            int j = Array.FindIndex(g, x => x > v);
            return j > 0 ? (g[j] - g[j - 1]) / 2 : 0;
        }
        return ((i > 0 ? g[i] - g[i - 1] : 0) + (i < g.Length - 1 ? g[i + 1] - g[i] : 0)) / 2;
    }

    /// <summary>As,nev i trarëve 30x50 të demos (si MIDAS, I/M/J): për kontrollin kolonë e fortë – tra i dobët.</summary>
    static Requirement BeamReq() => new() { AsTop = new double[] { 900, 300, 900 }, AsBot = new double[] { 450, 700, 450 }, Source = "demo" };

    public static VkProject Build(int floors = 7)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO", Object = "NDËRTESË BANIMI 7 KATE – PROVË", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 12000, 18000 }, gy = { 0, 5500, 11000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 12500) });
        string[] L = { "A", "B", "C" };
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-1500, gy[i]), B = new P2(19500, gy[i]) });

        double zf = -500;
        p.Levels.Add(new Level { Name = "THEMELI", Elev = zf });
        var lv = new List<double> { zf };
        double z = 3400;
        for (int f = 1; f <= floors; f++)
        {
            p.Levels.Add(new Level { Name = f == floors ? "TARACA" : $"KATI {f}", Elev = z });
            lv.Add(z);
            z += f == 1 ? 3400 : 3200;
        }
        // themeli (radier) 60 cm
        p.Elements.Add(new Element
        {
            Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", B = 600,
            Outline = new() { new P3(-1000, -1000, zf), new P3(19000, -1000, zf), new P3(19000, 12000, zf), new P3(-1000, 12000, zf) },
        });
        int id = 1;
        foreach (var x in gx)
            foreach (var y in gy)
            {
                bool edge = x == gx[0] || x == gx[^1] || y == gy[0] || y == gy[^1];
                for (int f = 0; f < floors; f++)
                {
                    bool lower = f < 3;
                    double b = 400, h = lower ? 600 : 500;
                    double asReq = (edge ? 2200 : 3000) * (1 - 0.1 * f);
                    double nEd = Trib(gx, x) * Trib(gy, y) / 1e6 * QSeismic * (floors - f);
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{h / 10:0}", B = b, H = h,
                        P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]),
                        BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name,
                        Req = new Requirement { AsLong = Math.Round(asReq), NEd = Math.Round(nEd), NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
            }
        // trarët 30x50 sipas akseve në çdo kat
        for (int f = 1; f <= floors; f++)
        {
            foreach (var y in gy) p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(gx[0], y, lv[f]), P2 = new P3(gx[^1], y, lv[f]) });
            foreach (var x in gx) p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(x, gy[0], lv[f]), P2 = new P3(x, gy[^1], lv[f]) });
        }
        return p;
    }

    /// <summary>
    /// Projekt prove me të gjitha modelet e kolonave (docs/KOLONAT_MODELET.md): reduktim qendror dhe ekscentrik,
    /// rreth, ovale, L, T, +, gjashtëkëndësh, ndryshim forme (katror → rreth), kolona e rrotulluar,
    /// kolona me kapitel / pllakë trashësimi në rreshtin C (soletë pa trarë) dhe L me kënd jo 90° në rreshtin D
    /// (60°, 120°, 135°, 120° me krahë të ndryshëm), si në qoshet e fasadave të pjerrëta.
    /// </summary>
    public static VkProject Models(int floors = 5)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-K", Object = "MODELET E KOLONAVE – PROVË", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 7000, 14000, 21000 }, gy = { 0, 6000, 12000, 18000, 24000, 30000, 36000, 42000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 43500) });
        string[] L = { "A", "B", "C", "D", "E", "F", "G", "H" };
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-1500, gy[i]), B = new P2(22500, gy[i]) });
        double zf = -500;
        p.Levels.Add(new Level { Name = "THEMELI", Elev = zf });
        var lv = new List<double> { zf };
        double z = 3400;
        for (int f = 1; f <= floors; f++)
        {
            p.Levels.Add(new Level { Name = f == floors ? "TARACA" : $"KATI {f}", Elev = z });
            lv.Add(z); z += 3200;
        }
        p.Elements.Add(new Element
        {
            Id = "F1", Cat = Cat.Foundation, Type = "Radier 70", B = 700,
            Outline = new() { new P3(-1500, -1500, zf), new P3(22500, -1500, zf), new P3(22500, 43500, zf), new P3(-1500, 43500, zf) },
        });
        int id = 1;
        Profile Poly(params double[] xy) { var pr = new Profile { Kind = ShapeKind.Polygon }; for (int k = 0; k < xy.Length; k += 2) pr.Outline.Add(new P2(xy[k], xy[k + 1])); return pr; }
        Profile Rect(double b, double h) => Poly(-b / 2, -h / 2, b / 2, -h / 2, b / 2, h / 2, -b / 2, h / 2);
        Profile Circ(double d) => new() { Kind = ShapeKind.Circle, D = d };
        Profile Oval(double lg, double sh)
        {
            var pr = new Profile { Kind = ShapeKind.Oval }; double R = sh / 2, a = lg / 2 - R;
            for (int k = 0; k <= 12; k++) { double t = -Math.PI / 2 + Math.PI * k / 12; pr.Outline.Add(new P2(a + R * Math.Cos(t), R * Math.Sin(t))); }
            for (int k = 0; k <= 12; k++) { double t = Math.PI / 2 + Math.PI * k / 12; pr.Outline.Add(new P2(-a + R * Math.Cos(t), R * Math.Sin(t))); }
            return pr;
        }
        Profile Ngon(int n, double d)
        {
            var pr = new Profile { Kind = ShapeKind.Polygon }; double R = d / 2 / Math.Cos(Math.PI / n);
            for (int k = 0; k < n; k++) { double t = Math.PI / n + 2 * Math.PI * k / n; pr.Outline.Add(new P2(R * Math.Cos(t), R * Math.Sin(t))); }
            return pr;
        }
        // L me kënd α ndërmjet krahëve: krahu 1 sipas x, krahu 2 i rrotulluar α; l1, l2 faqet e jashtme, t1, t2 trashësitë.
        // Qendra e rëndesës në origjinë (pika e vendosjes).
        Profile SkewL(double alpha, double l1, double l2, double t1, double t2)
        {
            double ar = alpha * Math.PI / 180;
            var u1 = new P2(1, 0); var n1 = u1.Perp; var u2 = new P2(Math.Cos(ar), Math.Sin(ar)); var n2 = u2.Perp * -1;
            var o = new P2(0, 0);
            // qoshja e brendshme: faqja e brendshme e krahut 1 (q1 = t1) pret atë të krahut 2 (q2 = t2)
            double sI = (t2 - t1 * n1.Dot(n2)) / u1.Dot(n2);
            var pts = new List<P2> { o, u1 * l1, u1 * l1 + n1 * t1, u1 * sI + n1 * t1, u2 * l2 + n2 * t2, u2 * l2 };
            var c = Geo.Centroid(pts);
            return new Profile { Kind = ShapeKind.Polygon, Outline = pts.Select(q => new P2(Math.Round(q.X - c.X, 1), Math.Round(q.Y - c.Y, 1))).ToList() };
        }
        Profile Hollow(double b, double h, double hb, double hh)
        {
            var pr = Rect(b, h);
            pr.Holes.Add(new List<P2> { new(-hb / 2, -hh / 2), new(-hb / 2, hh / 2), new(hb / 2, hh / 2), new(hb / 2, -hh / 2) });
            return pr;
        }
        Profile WithSteel(Profile pr, string steel) { pr.Steel = steel; return pr; }
        // L 80x80/30 (qoshja e jashtme në -400,-400), T 100x70/30, + 90/30
        var Lp = Poly(-400, -400, 400, -400, 400, -100, -100, -100, -100, 400, -400, 400);
        var Tp = Poly(-500, 50, -150, 50, -150, -350, 150, -350, 150, 50, 500, 50, 500, 350, -500, 350);
        var Xp = Poly(-150, -450, 150, -450, 150, -150, 450, -150, 450, 150, 150, 150, 150, 450, -150, 450, -150, 150, -450, 150, -450, -150, -150, -150);

        // (x, y, profili sipas katit, zhvendosja e qendrës sipas katit, këndi, kapiteli në katin e fundit të çdo kati)
        var models = new List<(double X, double Y, string Name, Func<int, Profile> Prof, Func<int, P2> Off, double Ang, Func<int, Capital?> Cap)>
        {
            (gx[0], gy[0], "reduktim qendror", f => f < 2 ? Rect(600, 600) : f < 4 ? Rect(500, 500) : Rect(400, 400), f => default, 0, f => null),
            // fasada në y = -300: faqja e jashtme mbetet në vijë, kolona ngushtohet nga brenda (60 → 40)
            (gx[1], gy[0], "reduktim ekscentrik", f => f < 3 ? Rect(600, 600) : Rect(600, 400), f => f < 3 ? default : new P2(0, -100), 0, f => null),
            (gx[2], gy[0], "rreth", f => f < 3 ? Circ(600) : Circ(500), f => default, 0, f => null),
            (gx[3], gy[0], "ovale", f => Oval(1500, 500), f => default, 0, f => null),
            (gx[0], gy[1], "L", f => Lp, f => default, 0, f => null),
            (gx[1], gy[1], "T", f => Tp, f => default, 0, f => null),
            (gx[2], gy[1], "+", f => Xp, f => default, 0, f => null),
            (gx[3], gy[1], "6-kendesh", f => Ngon(6, 600), f => default, 0, f => null),
            (gx[0], gy[2], "katror → rreth", f => f < 2 ? Rect(600, 600) : Circ(600), f => default, 0, f => null),
            (gx[1], gy[2], "8-kendesh + kapitel", f => Ngon(8, 700), f => default, 0,
                f => new Capital { Kind = "kapitel+pllake", B = 1400, H = 1400, Depth = 400, DropB = 2400, DropH = 2400, DropT = 150, Source = "demo" }),
            (gx[2], gy[2], "rreth Ø70 + kapitel", f => Circ(700), f => default, 0,
                f => new Capital { Kind = "kapitel", B = 1500, H = 1500, Depth = 450, Round = true, Source = "demo" }),
            (gx[3], gy[2], "e rrotulluar 30°", f => Rect(400, 800), f => default, Math.PI / 6, f => null),
            (gx[0], gy[3], "L 60°", f => SkewL(60, 1000, 1000, 300, 300), f => default, 0, f => null),
            (gx[1], gy[3], "L 120°", f => SkewL(120, 900, 900, 300, 300), f => default, 0, f => null),
            (gx[2], gy[3], "L 135°", f => SkewL(135, 900, 900, 300, 300), f => default, 0, f => null),
            (gx[3], gy[3], "L 120° 25/35", f => SkewL(120, 1000, 800, 250, 350), f => default, 0, f => null),
            // rreshti E: kolona e zbrazët 120x120 me vrimë 70x70 (muri 25) dhe çelik–beton me HEB300
            (gx[0], gy[4], "e zbrazët", f => Hollow(1200, 1200, 700, 700), f => default, 0, f => null),
            (gx[1], gy[4], "çelik–beton", f => WithSteel(f < 2 ? Rect(600, 600) : Rect(500, 500), "HEB300"), f => default, 0, f => null),
            // rreshti F: rreth me spirale Ø60; kolona 40x40 që fillon te KATI 1 mbi traun transferues 50x90 (F/2–F/3),
            // e mbështetur nga dy kolona 50x60
            (gx[0], gy[5], "rreth spirale", f => Circ(600), f => default, 0, f => null),
            (gx[1], gy[5], "mbështetje tra transferues", f => Rect(500, 600), f => default, 0, f => null),
            ((gx[1] + gx[2]) / 2, gy[5], "mbi tra transferues", f => Rect(400, 400), f => default, 0, f => null),
            (gx[2], gy[5], "mbështetje tra transferues", f => Rect(500, 600), f => default, 0, f => null),
            // rreshti G: kolona 50x50 e pjerrët 10° sipas x në dy katet e para (maja zhvendoset H·tan10°), pastaj vertikale
            (gx[0], gy[6], "e pjerrët 10°", f => Rect(500, 500), f => default, 0, f => null),
            // rreshti H: kolona 50x50 me konsol në +x nën KATI 1 (maja 0.5 m nën nivel) për një tra parafabrikat
            (gx[0], gy[7], "me konsol", f => Rect(500, 500), f => default, 0, f => null),
        };
        // zhvendosja e boshtit të kolonës së pjerrët në kuotën e nivelit f
        double Lean(int f) => Enumerable.Range(0, Math.Min(f, 2)).Sum(j => (lv[j + 1] - lv[j]) * Math.Tan(10 * Math.PI / 180));
        foreach (var m in models)
            for (int f = m.Name == "mbi tra transferues" ? 1 : 0; f < floors; f++)
            {
                var pr = m.Prof(f);
                var sec = Section.Of(new Element { Profile = pr });
                var off = m.Off(f);
                var off2 = off;
                if (m.Name.StartsWith("e pjerrët")) { off = new P2(Lean(f), 0); off2 = new P2(Lean(f + 1), 0); }
                double area = sec.Area;
                // L 135°: në drejtimin y prerjen e mban vetëm krahu i pjerrët, prandaj hekuri (MRc) mbahet pak më i vogël, që VEd e kapacitetit të mos kalojë VRd,max
                double asReq = Math.Round(area * (0.014 - 0.0015 * f) * (m.Name == "L 135°" ? 0.95 : 1));
                double nEd = Math.Round(Trib(gx, m.X) * Trib(gy, m.Y) / 1e6 * QSeismic * (floors - f));
                p.Elements.Add(new Element
                {
                    Id = $"C{id++}", Cat = Cat.Column, Type = $"K {m.Name}", B = sec.B, H = sec.H, Profile = pr, Angle = m.Ang,
                    P1 = new P3(m.X + off.X, m.Y + off.Y, lv[f]), P2 = new P3(m.X + off2.X, m.Y + off2.Y, lv[f + 1]),
                    BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name,
                    Req = new Requirement { AsLong = asReq, NEd = nEd, NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    Capital = m.Cap(f),
                    Corbels = m.Name == "me konsol" && f == 0
                        ? new() { new Corbel { Face = "+x", Top = lv[1] - 500, Width = 500, Depth = 600, OuterDepth = 350, Length = 400,
                                               LoadAt = 250, FEd = 350, HEd = 70, Source = "demo" } }
                        : new(),
                });
            }
        // rreshtat A, B, D, E, G: trarë 30x50; rreshti C: soletë pa trarë (h = 25) me kapitele;
        // rreshti H: trarë 30x50 përveç KATI 1, ku trau parafabrikat mbështetet te konsola
        for (int f = 1; f <= floors; f++)
        {
            foreach (var y in f == 1 ? new[] { gy[0], gy[1], gy[3], gy[4], gy[6] } : new[] { gy[0], gy[1], gy[3], gy[4], gy[6], gy[7] }) p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(gx[0], y, lv[f]), P2 = new P3(gx[^1], y, lv[f]) });
            // rreshti F: te KATI 1 trau transferues 50x90 (F/2–F/3) mban kolonën 40x40; katet e tjera 30x50
            if (f == 1)
            {
                p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(gx[0], gy[5], lv[f]), P2 = new P3(gx[1], gy[5], lv[f]) });
                p.Elements.Add(new Element
                {
                    Id = $"B{id++}", Cat = Cat.Beam, Type = "TT 50x90", B = 500, H = 900, P1 = new P3(gx[1], gy[5], lv[f]), P2 = new P3(gx[2], gy[5], lv[f]),
                    Req = new Requirement { AsTop = new double[] { 2400, 800, 2400 }, AsBot = new double[] { 1200, 3000, 1200 }, Source = "demo" },
                });
                p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(gx[2], gy[5], lv[f]), P2 = new P3(gx[3], gy[5], lv[f]) });
            }
            else
                p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(gx[0], gy[5], lv[f]), P2 = new P3(gx[^1], gy[5], lv[f]) });
            foreach (var x in gx) p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, Req = BeamReq(), P1 = new P3(x, gy[0], lv[f]), P2 = new P3(x, gy[1], lv[f]) });
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = "S25", B = 250,
                Outline = new() { new P3(-1000, -1000, lv[f]), new P3(22000, -1000, lv[f]), new P3(22000, 13000, lv[f]), new P3(-1000, 13000, lv[f]) },
            });
        }
        return p;
    }

    /// <summary>
    /// Projekt prove për muret (docs/MURET_MODELET.md): radier 80 cm në −6.40, dy kate bazament me mure perimetrale 30 cm,
    /// kafaz ashensori 25 cm me derë në çdo kat (nga radieri deri në taracë), mur i drejtë M1 25 cm, mur L me dritare
    /// në çdo kat mbi tokë, kolona dhe soleta. Si Revit: një mur për kat, aksi i mureve takohet te qoshet.
    /// <paramref name="lifts"/> = 2: dy ashensorë krah për krah në një kafaz me murin ndarës të përbashkët (T te të dy
    /// skajet), me nga një derë për çdo ashensor; me <paramref name="apart"/> dy kafaze të veçantë.
    /// Me <paramref name="wings"/> kafazit i shtohen mure të lidhura: një mur që del nga muri lindor (T) dhe një mur
    /// tërthor që kalon mbi murin verior (kryq), që koloncinat e bashkimeve të shihen të gjitha.
    /// </summary>
    public static VkProject Walls(int floorsAbove = 6, int lifts = 1, bool apart = false, bool wings = false)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-M", Object = "NDËRTESË ME BAZAMENT DHE ASHENSOR – MODELET E MUREVE", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 12000, 18000 }, gy = { 0, 5000, 10000, 15000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 16500) });
        string[] L = { "A", "B", "C", "D" };
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-1500, gy[i]), B = new P2(19500, gy[i]) });
        var names = new List<string> { "THEMELI", "PODRUMI -1", "PERDHE" };
        var lv = new List<double> { -6400, -3200, 0 };
        double z = 3400;
        for (int f = 1; f <= floorsAbove; f++) { names.Add(f == floorsAbove ? "TARACA" : $"KATI {f}"); lv.Add(z); z += 3200; }
        for (int i = 0; i < lv.Count; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Count - 1;
        p.Elements.Add(new Element
        {
            Id = "F1", Cat = Cat.Foundation, Type = "Radier 80", B = 800,
            Outline = new() { new P3(-650, -650, lv[0]), new P3(18650, -650, lv[0]), new P3(18650, 15650, lv[0]), new P3(-650, 15650, lv[0]) },
        });
        int id = 1;
        void Wall(string type, double t, P2 a, P2 b, int f, List<Opening>? ops = null)
        {
            var e = new Element
            {
                Id = $"W{id++}", Cat = Cat.Wall, Type = type, B = t, H = lv[f + 1] - lv[f],
                P1 = new P3(a.X, a.Y, lv[f]), P2 = new P3(b.X, b.Y, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1],
            };
            if (ops is not null) e.Openings.AddRange(ops);
            p.Elements.Add(e);
        }
        // muret perimetrale të bazamentit (dy katet nën tokë), aksi në akset A, D, 1, 4
        for (int f = 0; f < 2; f++)
        {
            Wall("MUR BAZAMENTI 30", 300, new P2(0, 0), new P2(18000, 0), f);
            Wall("MUR BAZAMENTI 30", 300, new P2(18000, 0), new P2(18000, 15000), f);
            Wall("MUR BAZAMENTI 30", 300, new P2(18000, 15000), new P2(0, 15000), f);
            Wall("MUR BAZAMENTI 30", 300, new P2(0, 15000), new P2(0, 0), f);
        }
        // kafazi i ashensorit 2.40 × 2.60 m jashtë (për çdo ashensor), mure 25 cm, dera 90/210 në murin jugor
        Opening Door(double at) => new() { Offset = at - 450, Width = 900, Sill = 0, Head = 2100, Kind = "derë" };
        void Core(double cx, double cy, int n)
        {
            double hx = (2400 - 250) / 2.0, hy = (2600 - 250) / 2.0, w = 2 * hx;
            double x0 = cx - n * hx, x1 = cx + n * hx;
            var sw = new P2(x0, cy - hy); var se = new P2(x1, cy - hy); var ne = new P2(x1, cy + hy); var nw = new P2(x0, cy + hy);
            for (int f = 0; f < nst; f++)
            {
                Wall("MUR ASHENSORI 25", 250, sw, se, f, Enumerable.Range(0, n).Select(i => Door(i * w + hx)).ToList());
                Wall("MUR ASHENSORI 25", 250, se, ne, f);
                Wall("MUR ASHENSORI 25", 250, ne, nw, f);
                Wall("MUR ASHENSORI 25", 250, nw, sw, f);
                // muri ndarës ndërmjet ashensorëve: T te muri jugor dhe verior
                for (int i = 1; i < n; i++) Wall("MUR ASHENSORI 25", 250, new P2(x0 + i * w, cy - hy), new P2(x0 + i * w, cy + hy), f);
            }
            // gropa e ashensorit nën kafaz: drita = faqet e brendshme të kafazit, thellësia 1.40 m nga radieri, fundi 80 dhe
            // anësoret sa fundi (80, më të trasha se muret 25 të kafazit, si Objekti D K.06)
            double gz = lv[0] - 1400, ix0 = x0 + 125, ix1 = x1 - 125, iy0 = cy - hy + 125, iy1 = cy + hy - 125;
            p.Elements.Add(new Element
            {
                Id = $"G{id++}", Cat = Cat.Foundation, Type = "GROPA ASHENSORI 80", Mark = "G1", B = 800,
                Outline = new() { new P3(ix0, iy0, gz), new P3(ix1, iy0, gz), new P3(ix1, iy1, gz), new P3(ix0, iy1, gz) },
            });
        }
        if (lifts <= 1) Core(9000, 7500, 1);
        else if (!apart) Core(9000, 7500, lifts);
        else { Core(9000, 7500, 1); for (int i = 1; i < lifts; i++) Core(3000, 12500 - (i - 1) * 6000, 1); }
        if (wings)
        {
            double hx = (2400 - 250) / 2.0 * Math.Max(1, lifts), hy = (2600 - 250) / 2.0;
            for (int f = 0; f < nst; f++)
            {
                Wall("MUR 25", 250, new P2(9000 + hx, 7500), new P2(9000 + hx + 2500, 7500), f);
                double xc = lifts > 1 ? 9000 - hx / 2 : 9000;
                Wall("MUR 25", 250, new P2(xc, 7500 + hy - 900), new P2(xc, 7500 + hy + 2400), f);
            }
        }
        // M1: mur i drejtë 3 m në aksin 2, nga radieri deri lart
        for (int f = 0; f < nst; f++) Wall("MUR 25", 250, new P2(6000, 1000), new P2(6000, 4000), f);
        // M2: mur L (4.0 + 2.5 m), dritare 120/150 në krahun e gjatë në çdo kat mbi tokë
        for (int f = 0; f < nst; f++)
        {
            var win = f >= 2 ? new List<Opening> { new() { Offset = 1600, Width = 1200, Sill = 900, Head = 2400, Kind = "dritare" } } : null;
            Wall("MUR 25", 250, new P2(13000, 10000), new P2(17000, 10000), f, win);
            Wall("MUR 25", 250, new P2(13000, 10000), new P2(13000, 12500), f);
        }
        // kolonat: perimetri (brenda mureve në bazament) dhe të brendshmet
        foreach (var x in gx)
            foreach (var y in gy)
            {
                bool edge = x == gx[0] || x == gx[^1] || y == gy[0] || y == gy[^1];
                for (int f = 0; f < nst; f++)
                {
                    double b = 400, h = f < 4 ? 600 : 500;
                    double nEd = Trib(gx, x) * Trib(gy, y) / 1e6 * QSeismic * (nst - f);
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{h / 10:0}", B = b, H = h,
                        P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = edge ? 2400 : 3200, NEd = Math.Round(nEd), NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
            }
        // soletat 20 cm (perdhe 25 cm), deri te faqja e jashtme e mureve
        for (int f = 1; f <= nst; f++)
        {
            double zz = lv[f];
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = zz == 0 ? "Soletë 25" : "Soletë 20", B = zz == 0 ? 250 : 200,
                Outline = new() { new P3(-150, -150, zz), new P3(18150, -150, zz), new P3(18150, 15150, zz), new P3(-150, 15150, zz) },
            });
        }
        return p;
    }

    /// <summary>
    /// Radier 100 cm nën një ndërtesë 10-katëshe pa bazament (THEMELI −1.50): 4 × 3 hapësira 7.0 × 6.5 m, kolona 60/70, soleta
    /// pa trarë 28 cm, dy mure brenda (njëri paralel me X, tjetri me Y) dhe skaji i lirë i radierit 1.0 m jashtë akseve.
    /// NEd e kolonave si nga MIDAS në kombinimin ULS (13 kN/m² për kat): radieri merr shtesa poshtë nën kolona dhe mure dhe
    /// kontrollin e shpimit me reaksionin e tokës.
    /// </summary>
    public static VkProject Raft(int floors = 10)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-R", Object = "NDËRTESË 10-KATËSHE MBI RADIER", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 7000, 14000, 21000, 28000 }, gy = { 0, 6500, 13000, 19500 };
        string[] GY = { "A", "B", "C", "D" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -2500), B = new P2(gx[i], 22000) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = GY[i], A = new P2(-2500, gy[i]), B = new P2(30500, gy[i]) });
        var names = new List<string> { "THEMELI", "PERDHE" };
        var lv = new List<double> { -1500, 0 };
        for (int f = 1; f <= floors; f++) { names.Add(f == floors ? "TARACA" : $"KATI {f}"); lv.Add(f * 3200); }
        for (int i = 0; i < lv.Count; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Count - 1;
        p.Elements.Add(new Element
        {
            Id = "F1", Cat = Cat.Foundation, Type = "Radier 100", B = 1000,
            Outline = new() { new P3(-1000, -1000, lv[0]), new P3(29000, -1000, lv[0]), new P3(29000, 20500, lv[0]), new P3(-1000, 20500, lv[0]) },
        });
        int id = 1;
        foreach (var x in gx)
            foreach (var y in gy)
            {
                bool edge = x == gx[0] || x == gx[^1] || y == gy[0] || y == gy[^1];
                // kolonat pranë mureve mbajnë më pak (muri merr pjesën tjetër)
                double share = x == gx[1] && y == gy[1] || x == gx[3] && y == gy[2] ? 0.6 : 1.0;
                for (int f = 0; f < nst; f++)
                {
                    double b = edge ? 600 : f < 4 ? 700 : 600;
                    double nEd = Math.Round(Trib(gx, x) * Trib(gy, y) / 1e6 * 13 * (nst - f) * share);
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{b / 10:0}", B = b, H = b,
                        P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = edge ? 3600 : 4900, NEd = nEd, NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
            }
        // muret: M1 në aksin B ndërmjet 1 dhe 2 (paralel me X), M2 në aksin 4 ndërmjet C dhe D (paralel me Y)
        for (int f = 0; f < nst; f++)
        {
            p.Elements.Add(new Element
            {
                Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR 30", B = 300, H = lv[f + 1] - lv[f],
                P1 = new P3(1200, 6500, lv[f]), P2 = new P3(5800, 6500, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1],
            });
            p.Elements.Add(new Element
            {
                Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR 30", B = 300, H = lv[f + 1] - lv[f],
                P1 = new P3(21000, 14200, lv[f]), P2 = new P3(21000, 18300, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1],
            });
        }
        for (int f = 1; f <= nst; f++)
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 28", B = 280,
                Outline = new() { new P3(-400, -400, lv[f]), new P3(28400, -400, lv[f]), new P3(28400, 19900, lv[f]), new P3(-400, 19900, lv[f]) },
            });
        return p;
    }

    /// <summary>
    /// Ndërtesë 7-katëshe mbi koka pilotash (tokë e butë): 5×3 kolona në aksin 7.0 × 6.5 m, kolonat dhe pilotat si nga Revit
    /// (kolona të rrumbullakëta "PILOTA D60/D80" nën themel), kokat si themele "Kokë …" me kontur. Kokat: qoshet me 2 pilota,
    /// anët e gjata me 3 (trekëndësh), anët e shkurtra me 1 pilotë D80, brendësia me 4 dhe qendra me 6 pilota. Majat në −18.00.
    /// </summary>
    public static VkProject Piles(int floors = 6)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-P", Object = "NDËRTESË 7-KATËSHE MBI PILOTA", Location = "Durrës",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 7000, 14000, 21000, 28000 }, gy = { 0, 6500, 13000 };
        string[] GY = { "A", "B", "C" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -3000), B = new P2(gx[i], 16000) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = GY[i], A = new P2(-3000, gy[i]), B = new P2(31000, gy[i]) });
        var names = new List<string> { "THEMELI", "PERDHE" };
        var lv = new List<double> { -1500, 0 };
        for (int f = 1; f <= floors; f++) { names.Add(f == floors ? "TARACA" : $"KATI {f}"); lv.Add(f * 3200); }
        for (int i = 0; i < lv.Count; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Count - 1, id = 1;
        double top = lv[0], tip = -18000;

        void Cap(string type, double h, IEnumerable<P2> outline, P2 at, IEnumerable<P2> piles, double d)
        {
            p.Elements.Add(new Element
            {
                Id = $"F{id++}", Cat = Cat.Foundation, Type = type, B = h,
                Outline = outline.Select(q => new P3(at.X + q.X, at.Y + q.Y, top)).ToList(),
            });
            foreach (var q in piles)
                p.Elements.Add(new Element
                {
                    Id = $"P{id++}", Cat = Cat.Column, Type = $"PILOTA D{d / 10:0}", B = d, H = d,
                    Profile = new Profile { Kind = ShapeKind.Circle, D = d },
                    P1 = new P3(at.X + q.X, at.Y + q.Y, top - h + 100), P2 = new P3(at.X + q.X, at.Y + q.Y, d > 700 ? tip - 3000 : tip),     // D80 e vetme mban gjithë kolonën: më e gjatë
                });
        }
        static List<P2> Rect(double a, double b) => new() { new(-a / 2, -b / 2), new(a / 2, -b / 2), new(a / 2, b / 2), new(-a / 2, b / 2) };

        foreach (var x in gx)
            foreach (var y in gy)
            {
                bool ex = x == gx[0] || x == gx[^1], ey = y == gy[0] || y == gy[^1];
                double s = 1800;                          // 3D për D60
                if (ex && ey)                             // qoshe: 2 pilota përgjatë X
                    Cap("Kokë 2P h100", 1000, Rect(2700, 900), new P2(x, y), new[] { new P2(-s / 2, 0), new P2(s / 2, 0) }, 600);
                else if (ex)                              // anët e shkurtra: 1 pilotë D80
                    Cap("Kokë 1P h80", 800, Rect(1200, 1200), new P2(x, y), new[] { new P2(0, 0) }, 800);
                else if (ey)                              // anët e gjata: 3 pilota në trekëndësh (maja drejt brendësisë)
                {
                    double rr = s / Math.Sqrt(3), sg = y == gy[0] ? 1 : -1;
                    var pts = new[] { new P2(0, sg * rr), new P2(-s / 2, -sg * rr / 2), new P2(s / 2, -sg * rr / 2) };
                    // gjashtëkëndësh: brinjët e trekëndëshit dhe qoshet e prera, të gjitha 450 nga qendra e pilotës
                    double e = 450, w = e * Math.Tan(Math.PI / 6);
                    var poly = pts.SelectMany(c => new[] { c + c.Unit * e + c.Unit.Perp * w, c + c.Unit * e - c.Unit.Perp * w })
                                  .OrderBy(q => Math.Atan2(q.Y, q.X)).ToList();
                    Cap("Kokë 3P h120", 1200, poly, new P2(x, y), pts, 600);
                }
                else if (x == gx[2])                      // qendra: 6 pilota 3×2
                    Cap("Kokë 6P h200", 2000, Rect(4500, 2700), new P2(x, y),
                        new[] { -s, 0, s }.SelectMany(px => new[] { new P2(px, -s / 2), new P2(px, s / 2) }), 600);
                else                                       // brendësia: 4 pilota
                    Cap("Kokë 4P h130", 1300, Rect(2700, 2700), new P2(x, y),
                        new[] { new P2(-s / 2, -s / 2), new P2(s / 2, -s / 2), new P2(s / 2, s / 2), new P2(-s / 2, s / 2) }, 600);

                double share = x == gx[2] && y == gy[1] ? 1.45 : 1.0;   // qendra merr edhe peshën e shkallës/çatisë teknike
                for (int f = 0; f < nst; f++)
                {
                    double b = ex || ey ? 500 : f < 3 ? 700 : 600;
                    double nEd = Math.Round(Trib(gx, x) * Trib(gy, y) / 1e6 * 13 * (nst - f) * share);
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{b / 10:0}", B = b, H = b,
                        P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = ex || ey ? 2500 : 4900, NEd = nEd, NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
            }
        for (int f = 1; f <= nst; f++)
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 25", B = 250,
                Outline = new() { new P3(-400, -400, lv[f]), new P3(28400, -400, lv[f]), new P3(28400, 13400, lv[f]), new P3(-400, 13400, lv[f]) },
            });
        Rules.PileDesign.Normalize(p);
        return p;
    }

    /// <summary>
    /// Ndërtesë 5-katëshe (bodrum + 4) me soleta pa trarë mbi themele të veçuara, tokë σlej = 200 kN/m² (Tirana):
    /// aksi A në kufirin e pronës (themelet ekscentrikë me tra balancues 40x80 drejt aksit B), kolonat 2.8 m larg në aksin B mbi
    /// një themel të përbashkët, dy mure shkalle mbi shirita 1.2 m dhe trarë lidhës 30x60 në të gjitha akset (−1.50).
    /// </summary>
    public static VkProject Footings(int floors = 4)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-T", Object = "NDËRTESË 5-KATËSHE ME THEMELE TË VEÇUARA", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 5000, 10000, 12800, 17800 }, gy = { 0, 5500, 11000 };
        string[] GY = { "A", "B", "C" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -3000), B = new P2(gx[i], 14000) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = GY[i], A = new P2(-3000, gy[i]), B = new P2(20800, gy[i]) });
        var names = new List<string> { "THEMELI", "PERDHE" };
        var lv = new List<double> { -1500, 0 };
        for (int f = 1; f <= floors; f++) { names.Add(f == floors ? "TARACA" : $"KATI {f}"); lv.Add(f * 3200); }
        for (int i = 0; i < lv.Count; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Count - 1, id = 1;
        double top = lv[0];
        void Foot(string type, double h, double x0, double y0, double x1, double y1) =>
            p.Elements.Add(new Element
            {
                Id = $"F{id++}", Cat = Cat.Foundation, Type = type, B = h,
                Outline = new() { new P3(x0, y0, top), new P3(x1, y0, top), new P3(x1, y1, top), new P3(x0, y1, top) },
            });

        foreach (var x in gx)
            foreach (var y in gy)
            {
                bool ex = x == gx[0] || x == gx[^1], a = y == gy[0], c = y == gy[^1], pair = x == gx[2] || x == gx[3];
                double b = ex || a || c ? 500 : 600;
                // themelet: aksi A ekscentrik (faqja e kolonës në kufi), aksi B në mes të përbashkët, të tjerët të veçuar
                if (a)
                {
                    double w = ex ? 1600 : pair ? 2000 : 2200, l = ex ? 1800 : pair ? 2200 : 2200;
                    Foot($"THEMEL I VEÇUAR {w / 10:0}x{l / 10:0}x80", 800, x - w / 2, -b / 2, x + w / 2, -b / 2 + l);
                }
                else if (y == gy[1] && x == gx[2])
                    Foot("THEMEL I PËRBASHKËT 560x220x90", 900, gx[2] - 1400, y - 1100, gx[3] + 1400, y + 1100);
                else if (y == gy[1] && x == gx[3]) { }
                else if (y == gy[1] && !ex) Foot("THEMEL I VEÇUAR 280x280x80", 800, x - 1400, y - 1400, x + 1400, y + 1400);
                else
                {
                    double w = ex && c ? 1600 : 2000;
                    Foot($"THEMEL I VEÇUAR {w / 10:0}x{w / 10:0}x80", 800, x - w / 2, y - w / 2, x + w / 2, y + w / 2);
                }
                for (int f = 0; f < nst; f++)
                {
                    double nEd = Math.Round(Trib(gx, x) * Trib(gy, y) / 1e6 * 12 * (nst - f));
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{b / 10:0}", B = b, H = b,
                        P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = ex || a || c ? 2500 : 3600, NEd = nEd, NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
            }
        // muret e shkallës (x = 6500 dhe 8500, y 6250…10250) mbi shirita 1.2 m
        foreach (var x in new[] { 6500.0, 8500.0 })
        {
            Foot("THEMEL SHIRIT 120x50", 500, x - 600, 5650, x + 600, 10850);
            for (int f = 0; f < nst; f++)
                p.Elements.Add(new Element
                {
                    Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = lv[f + 1] - lv[f],
                    P1 = new P3(x, 6250, lv[f]), P2 = new P3(x, 10250, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1],
                    Req = f == 0 ? new Requirement { NEd = 4.0 * 210, Source = "demo" } : null,
                });
        }
        // trarët lidhës 30x60 (sipër −1.50) ndërmjet kolonave, jo brenda themelit të përbashkët; A–B trarë balancues 40x80
        for (int j = 0; j < gy.Length; j++)
            for (int i = 0; i + 1 < gx.Length; i++)
            {
                if (j == 1 && i == 2) continue;
                p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "TRA LIDHËS 30x60", B = 300, H = 600, P1 = new P3(gx[i], gy[j], top), P2 = new P3(gx[i + 1], gy[j], top) });
            }
        for (int i = 0; i < gx.Length; i++)
            for (int j = 0; j + 1 < gy.Length; j++)
                p.Elements.Add(j == 0
                    ? new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "TRA BALANCUES 40x80", B = 400, H = 800, P1 = new P3(gx[i], gy[j], top), P2 = new P3(gx[i], gy[j + 1], top) }
                    : new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "TRA LIDHËS 30x60", B = 300, H = 600, P1 = new P3(gx[i], gy[j], top), P2 = new P3(gx[i], gy[j + 1], top) });
        for (int f = 1; f <= nst; f++)
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 25", B = 250,
                Outline = new() { new P3(-400, -250, lv[f]), new P3(18200, -250, lv[f]), new P3(18200, 11400, lv[f]), new P3(-400, 11400, lv[f]) },
            });
        Rules.PileDesign.Normalize(p);
        return p;
    }

    /// <summary>
    /// Ndërtesë 6-katëshe (bodrum + 5) mbi një skarë trarësh themeli (T të përmbysur): brinjë 50x100 nën çdo rresht kolonash në të dy
    /// drejtimet, krahë 40 cm të trashë dhe 120–180 cm të gjerë, me 60 cm konsol përtej kolonave të fundit.
    /// </summary>
    public static VkProject GroundBeams(int floors = 5)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-TT", Object = "NDËRTESË 6-KATËSHE MBI TRARË THEMELI", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 5000, 10500, 15500 }, gy = { 0, 5500, 11000 };
        string[] GY = { "A", "B", "C" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -3000), B = new P2(gx[i], 14000) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = GY[i], A = new P2(-3000, gy[i]), B = new P2(18500, gy[i]) });
        var names = new List<string> { "THEMELI", "PERDHE" };
        var lv = new List<double> { -3000, 0 };
        for (int f = 1; f <= floors; f++) { names.Add(f == floors ? "TARACA" : $"KATI {f}"); lv.Add(f * 3200); }
        for (int i = 0; i < lv.Count; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Count - 1, id = 1;
        const double b = 500, h = 1000, hf = 400, ov = 600;
        double top = lv[0], zf = top - h + hf;
        void Wing(double w, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element
        {
            Id = $"F{id++}", Cat = Cat.Foundation, Type = $"KRAH THEMELI {w / 10:0}x{hf / 10:0}", B = hf,
            Outline = new() { new P3(x0, y0, zf), new P3(x1, y0, zf), new P3(x1, y1, zf), new P3(x0, y1, zf) },
        });
        void Rib(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element
        {
            Id = $"B{id++}", Cat = Cat.Beam, Type = "TRA THEMELI 50x100", B = b, H = h, P1 = new P3(x0, y0, top), P2 = new P3(x1, y1, top),
        });
        double[] Ends(double[] g) => g.Select((v, i) => i == 0 ? v - b / 2 - ov : i == g.Length - 1 ? v + b / 2 + ov : v).ToArray();
        var ex = Ends(gx); var ey = Ends(gy);
        for (int j = 0; j < gy.Length; j++)
        {
            double w = j == 1 ? 1800 : 1500;
            Wing(w, ex[0], gy[j] - w / 2, ex[^1], gy[j] + w / 2);
            for (int i = 0; i + 1 < gx.Length; i++) Rib(ex[i], gy[j], ex[i + 1], gy[j]);
        }
        for (int i = 0; i < gx.Length; i++)
        {
            double w = i is 0 or 3 ? 1200 : 1500;
            Wing(w, gx[i] - w / 2, ey[0], gx[i] + w / 2, ey[^1]);
            for (int j = 0; j + 1 < gy.Length; j++) Rib(gx[i], ey[j], gx[i], ey[j + 1]);
        }
        foreach (var x in gx)
            foreach (var y in gy)
                for (int f = 0; f < nst; f++)
                {
                    double nEd = Math.Round(Trib(gx, x) * Trib(gy, y) / 1e6 * 12 * (nst - f));
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500,
                        P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = 2500, NEd = nEd, NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
        for (int f = 1; f <= nst; f++)
            p.Elements.Add(new Element
            {
                Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 25", B = 250,
                Outline = new() { new P3(-250, -250, lv[f]), new P3(15750, -250, lv[f]), new P3(15750, 11250, lv[f]), new P3(-250, 11250, lv[f]) },
            });
        Rules.PileDesign.Normalize(p);
        return p;
    }

    /// <summary>
    /// As,nev i trarit si nga MIDAS (I/M/J): q·L²/10 mbi mbështetje, q·L²/14 në hapësirë, poshtë te mbështetja 0.4 e sipërmes
    /// (sizmika), stafat nga V = 1.2·qL/2. q = 40 kN/m për 30x50, në përpjesëtim me sipërfaqen.
    /// </summary>
    static Requirement SpanReq(double L, double b, double h, double k = 1, bool endI = false, bool endJ = false)
    {
        double q = 40 * k * (b * h) / (300 * 500), Lm = L / 1000, d = h - 50, z = 0.9 * d, fyd = 435;
        double As(double m) => Math.Round(m * 1e6 / (z * fyd) / 10) * 10;
        double sup = As(q * Lm * Lm / 10), span = As(q * Lm * Lm / 14);
        double tI = endI ? 0.6 * sup : sup, tJ = endJ ? 0.6 * sup : sup;
        double v = 1.2 * q * Lm / 2 * 1000 / (z * fyd * 2.5) * 1000;
        return new Requirement
        {
            AsTop = new[] { tI, Math.Round(0.2 * span / 10) * 10, tJ }, AsBot = new[] { Math.Round(0.4 * tI / 10) * 10, span, Math.Round(0.4 * tJ / 10) * 10 },
            AsShear = Math.Round(v / 10) * 10, Source = "demo",
        };
    }

    /// <summary>
    /// Tra shumë i gjatë (aksi A, <paramref name="spans"/> hapësira 6 m, 30x50) me trarët tërthor deri te aksi B: prova që
    /// trau që nuk nxë as në A0 në 1:50 vazhdon në fletën tjetër, i ndarë te një aks.
    /// </summary>
    public static VkProject LongBeam(int spans = 12, int floors = 1)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-TG", Object = "TRA I GJATË – PROVË", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        var gx = Enumerable.Range(0, spans + 1).Select(i => i * 6000.0).ToArray();
        double[] gy = { 0, 6000 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 7500) });
        p.Grids.Add(new Grid { Name = "A", A = new P2(-1500, 0), B = new P2(gx[^1] + 1500, 0) });
        p.Grids.Add(new Grid { Name = "B", A = new P2(-1500, 6000), B = new P2(gx[^1] + 1500, 6000) });
        double zf = -500;
        p.Levels.Add(new Level { Name = "THEMELI", Elev = zf });
        var lv = new List<double> { zf };
        double z = 3400;
        for (int f = 1; f <= floors; f++) { p.Levels.Add(new Level { Name = f == floors ? "TARACA" : $"KATI {f}", Elev = z }); lv.Add(z); z += 3200; }
        int id = 1;
        foreach (var x in gx)
            foreach (var y in gy)
                for (int f = 0; f < floors; f++)
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new P3(x, y, lv[f]), P2 = new P3(x, y, lv[f + 1]),
                        BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name,
                        Req = new Requirement { AsLong = 2000, NEd = 600 * (floors - f + 1), NEdMin = 360 * (floors - f + 1), Source = "demo" },
                    });
        for (int f = 1; f <= floors; f++)
        {
            double zz = lv[f];
            void Beam(P2 a, P2 b, bool endI, bool endJ) =>
                p.Elements.Add(new Element
                {
                    Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(a.X, a.Y, zz), P2 = new P3(b.X, b.Y, zz),
                    Req = SpanReq((b - a).Len, 300, 500, 1, endI, endJ),
                });
            foreach (var y in gy)
                for (int i = 1; i < gx.Length; i++) Beam(new P2(gx[i - 1], y), new P2(gx[i], y), i == 1, i == gx.Length - 1);
            foreach (var x in gx) Beam(new P2(x, gy[0]), new P2(x, gy[1]), true, true);
        }
        return p;
    }

    /// <summary>
    /// Projekt prove i trarëve (docs/TRARET_MODELET.md): tra me 5 hapësira (30x50), tra 40x50 me konsol 1.8 m
    /// dhe tra sekondar që mbështetet mbi të, tra i thellë 30x70 (hekur anësor), tra i fshehur 60x25, trarë tërthor;
    /// kolonat 50x50, si në Revit: trarët të ndarë te kolonat. Katet 1 dhe 2 identikë, taraca më e lehtë.
    /// </summary>
    public static VkProject Beams(int floors = 3)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-T", Object = "MODELET E TRARËVE – PROVË", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 11000, 15500, 21000, 27500 }, gy = { 0, 5500, 11000, 16500 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 18000) });
        string[] L = { "A", "B", "C", "D" };
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-1500, gy[i]), B = new P2(31000, gy[i]) });
        double zf = -500;
        p.Levels.Add(new Level { Name = "THEMELI", Elev = zf });
        var lv = new List<double> { zf };
        double z = 3400;
        for (int f = 1; f <= floors; f++) { p.Levels.Add(new Level { Name = f == floors ? "TARACA" : $"KATI {f}", Elev = z }); lv.Add(z); z += 3200; }
        int id = 1;
        // kolonat: A, B, C në të gjitha akset; D vetëm 1–3 (tra i fshehur)
        var pts = new List<P2>();
        foreach (var x in gx) foreach (var y in gy.Take(3)) pts.Add(new P2(x, y));
        foreach (var x in gx.Take(3)) pts.Add(new P2(x, gy[3]));
        foreach (var c in pts)
            for (int f = 0; f < floors; f++)
                p.Elements.Add(new Element
                {
                    Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new P3(c.X, c.Y, lv[f]), P2 = new P3(c.X, c.Y, lv[f + 1]),
                    BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name,
                    Req = new Requirement { AsLong = 2000, NEd = 600 * (floors - f), NEdMin = 360 * (floors - f), Source = "demo" },
                });
        for (int f = 1; f <= floors; f++)
        {
            double k = f == floors ? 0.8 : 1, zz = lv[f];
            void Beam(P2 a, P2 b, double bw, double h, string type, bool endI = false, bool endJ = false) =>
                p.Elements.Add(new Element
                {
                    Id = $"B{id++}", Cat = Cat.Beam, Type = type, B = bw, H = h, P1 = new P3(a.X, a.Y, zz), P2 = new P3(b.X, b.Y, zz),
                    Req = SpanReq((b - a).Len, bw, h, k, endI, endJ),
                });
            // A: 5 hapësira 30x50
            for (int i = 1; i < gx.Length; i++) Beam(new P2(gx[i - 1], gy[0]), new P2(gx[i], gy[0]), 300, 500, "T 30x50", i == 1, i == gx.Length - 1);
            // B: 40x50 me konsol 1.8 m djathtas
            for (int i = 1; i < gx.Length; i++) Beam(new P2(gx[i - 1], gy[1]), new P2(gx[i], gy[1]), 400, 500, "T 40x50", i == 1);
            p.Elements.Add(new Element
            {
                Id = $"B{id++}", Cat = Cat.Beam, Type = "T 40x50", B = 400, H = 500, P1 = new P3(gx[^1], gy[1], zz), P2 = new P3(gx[^1] + 1800, gy[1], zz),
                Req = new Requirement { AsTop = new double[] { 760, 300, 0 }, AsBot = new double[] { 380, 300, 0 }, AsShear = 300, Source = "demo" },
            });
            // C: tra i thellë 30x70 në 1–3 (hekur anësor), pastaj 30x50: fundi i trarit ndryshon kuotë te aksi 3
            Beam(new P2(gx[0], gy[2]), new P2(gx[1], gy[2]), 300, 700, "T 30x70", true, false);
            Beam(new P2(gx[1], gy[2]), new P2(gx[2], gy[2]), 300, 700, "T 30x70");
            for (int i = 3; i < gx.Length; i++) Beam(new P2(gx[i - 1], gy[2]), new P2(gx[i], gy[2]), 300, 500, "T 30x50", false, i == gx.Length - 1);
            // D: tra i fshehur 60x25 në dy hapësira
            Beam(new P2(gx[0], gy[3]), new P2(gx[1], gy[3]), 600, 250, "TF 60x25", true);
            Beam(new P2(gx[1], gy[3]), new P2(gx[2], gy[3]), 600, 250, "TF 60x25", false, true);
            // tërthor 30x50 në akset 1–6 (A–C) dhe 1–3 (C–D)
            for (int i = 0; i < gx.Length; i++)
                for (int j = 1; j < (i < 3 ? 4 : 3); j++) Beam(new P2(gx[i], gy[j - 1]), new P2(gx[i], gy[j]), 300, 500, "T 30x50", j == 1, j == (i < 3 ? 3 : 2));
            // sekondari 25x40 ndërmjet akseve 4 dhe 5, nga B te C (mbi trarët)
            Beam(new P2(18250, gy[1]), new P2(18250, gy[2]), 250, 400, "TS 25x40", true, true);
        }
        return p;
    }

    /// <summary>
    /// Trarët në kuota të ndryshme dhe në pjerrësi, një kat mbi themel (akset 1–5 / A–E), kolonat deri te maja e trarit:
    /// A: shkallëzime te kolonat (1–2 +3.40, 2–3 +3.20, 3–4 +3.40, 4–5 +3.37 hap i vogël → hekuri thyhet 1:6);
    /// B: çati me dy ujëra, kulmi mbi kolonën 3 (+3.40 → +5.00 → +3.40);
    /// C: tra i pjerrët me thyerje në hapësirë (1–2 +3.40, nga 2 ngjitet deri në x = 8.50 m në +4.40, pastaj horizontal deri te 4);
    /// D: hap në mes të hapësirës pa kolonë ("joggle"): 60 cm i lartë, 1–mesi +3.40, mesi–3 +3.10;
    /// E: hap më i madh se lartësia (1–2 +3.40, 2–3 +2.40): dy linja të veçanta, secila e ankoruar te kolona;
    /// F: forma dhe përmasa të ndryshme përgjatë aksit (30x70 → 60x25 i sheshtë → 40x60 → 25x45);
    /// G: konsolë (majtas 1.50 m në +3.20, djathtas 2.20 m); H: konsol i pjerrët (strehë −20%, 1.80 m).
    /// </summary>
    public static VkProject BeamLevels()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-TK", Object = "TRARË NË KUOTA TË NDRYSHME DHE NË PJERRËSI – PROVË", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 11000, 16000, 22000 }, gy = { 0, 5000, 10000, 15000, 20000, 25000, 30000, 35000 };
        string[] L = { "A", "B", "C", "D", "E", "F", "G", "H" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 36500) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-3000, gy[i]), B = new P2(23500, gy[i]) });
        double zf = -500;
        p.Levels.Add(new Level { Name = "THEMELI", Elev = zf });
        p.Levels.Add(new Level { Name = "KATI 1", Elev = 3400 });
        p.Levels.Add(new Level { Name = "MEZANINA", Elev = 4400 });
        p.Levels.Add(new Level { Name = "ÇATIA", Elev = 5000 });
        int id = 1;
        var tops = new Dictionary<(double, double), double>();
        void Col(double x, double y, double top)
        {
            var key = (x, y);
            tops[key] = tops.TryGetValue(key, out var t) ? Math.Max(t, top) : top;
        }
        void Beam(double x0, double z0, double x1, double z1, double y, double bw, double h, string type, bool endI = false, bool endJ = false)
        {
            double len = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            p.Elements.Add(new Element
            {
                Id = $"B{id++}", Cat = Cat.Beam, Type = type, B = bw, H = h, P1 = new P3(x0, y, z0), P2 = new P3(x1, y, z1),
                Mark = type.StartsWith("TP") ? "TP1" : "", Req = SpanReq(len, bw, h, 1, endI, endJ),
            });
        }
        // A: shkallëzime te kolonat
        double ya = gy[0];
        double[] za = { 3400, 3200, 3400, 3370 };
        for (int i = 0; i < 4; i++) Beam(gx[i], za[i], gx[i + 1], za[i], ya, 300, 500, "T 30x50", i == 0, i == 3);
        Col(gx[0], ya, 3400); Col(gx[1], ya, 3400); Col(gx[2], ya, 3400); Col(gx[3], ya, 3400); Col(gx[4], ya, 3370);
        // B: çati me dy ujëra (kulmi mbi kolonën 3)
        double yb = gy[1];
        double ZB(double x) => x <= gx[2] ? 3400 + 1600 * x / gx[2] : 5000 - 1600 * (x - gx[2]) / (gx[4] - gx[2]);
        for (int i = 0; i < 4; i++) Beam(gx[i], ZB(gx[i]), gx[i + 1], ZB(gx[i + 1]), yb, 300, 500, "TP 30x50", i == 0, i == 3);
        foreach (var x in gx) Col(x, yb, ZB(x));
        // C: tra i pjerrët me thyerje në hapësirë
        double yc = gy[2];
        Beam(gx[0], 3400, gx[1], 3400, yc, 300, 500, "T 30x50", true);
        Beam(gx[1], 3400, 8500, 4400, yc, 300, 500, "T 30x50");
        Beam(8500, 4400, gx[2], 4400, yc, 300, 500, "T 30x50");
        Beam(gx[2], 4400, gx[3], 4400, yc, 300, 500, "T 30x50", false, true);
        Col(gx[0], yc, 3400); Col(gx[1], yc, 3400); Col(gx[2], yc, 4400); Col(gx[3], yc, 4400);
        // D: hap në mes të hapësirës pa kolonë
        double yd = gy[3];
        Beam(gx[0], 3400, 3000, 3400, yd, 300, 600, "T 30x60", true);
        Beam(3000, 3100, gx[1], 3100, yd, 300, 600, "T 30x60");
        Beam(gx[1], 3100, gx[2], 3100, yd, 300, 600, "T 30x60", false, true);
        Col(gx[0], yd, 3400); Col(gx[1], yd, 3100); Col(gx[2], yd, 3100);
        // E: hap më i madh se lartësia te kolona 2 → dy linja
        double ye = gy[4];
        Beam(gx[0], 3400, gx[1], 3400, ye, 300, 500, "T 30x50", true, true);
        Beam(gx[1], 2400, gx[2], 2400, ye, 300, 500, "T 30x50", true, true);
        Col(gx[0], ye, 3400); Col(gx[1], ye, 3400); Col(gx[2], ye, 2400);
        // F: forma dhe përmasa të ndryshme përgjatë aksit (maja e njëjtë +3.40): 30x70 i thellë, 60x25 i sheshtë, 40x60, 25x45
        double yf = gy[5];
        (double B, double H, string T)[] fs = { (300, 700, "T 30x70"), (600, 250, "TF 60x25"), (400, 600, "T 40x60"), (250, 450, "T 25x45") };
        for (int i = 0; i < 4; i++) Beam(gx[i], 3400, gx[i + 1], 3400, yf, fs[i].B, fs[i].H, fs[i].T, i == 0, i == 3);
        foreach (var x in gx) Col(x, yf, 3400);
        // G: konsolë: majtas 1.50 m në kuotë tjetër (+3.20), djathtas 2.20 m horizontal; hekuri kryesor sipër
        double yg = gy[6];
        Requirement Cant(double len, double h, double k = 1)
        {
            double q = 45 * k, m = q * len * len / 2 / 1e6, z = 0.9 * (h - 50), asT = Math.Round(m * 1e6 / (z * 435) / 10) * 10;
            return new Requirement { AsTop = new[] { asT, Math.Round(0.3 * asT / 10) * 10, 0 }, AsBot = new[] { Math.Round(0.5 * asT / 10) * 10, 0, 0 },
                                     AsShear = Math.Round(1.2 * q * len / 1000 / (z * 435 * 2.5) * 1e6 / 10) * 10, Source = "demo" };
        }
        void CantBeam(double xr, double zr, double xf, double zf, double y, double bw, double h, string type)
        {
            double len = Math.Sqrt((xf - xr) * (xf - xr) + (zf - zr) * (zf - zr));
            p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = type, B = bw, H = h, P1 = new P3(xr, y, zr), P2 = new P3(xf, y, zf), Req = Cant(len, h) });
        }
        CantBeam(gx[0], 3200, -1500, 3200, yg, 300, 500, "TK 30x50");
        Beam(gx[0], 3400, gx[1], 3400, yg, 300, 500, "T 30x50");
        Beam(gx[1], 3400, gx[2], 3400, yg, 300, 500, "T 30x50");
        CantBeam(gx[2], 3400, gx[2] + 2200, 3400, yg, 300, 500, "TK 30x50");
        // mbështetja e konsolit: shufrat sipër te kolona fundore marrin momentin e konsolit
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Beam && Math.Abs(e.P1.Y - yg) < 1 && e.Type == "T 30x50"))
        {
            var rq = e.Req!;
            double c0 = Cant(1500, 500).AsTop[0], c1 = Cant(2200, 500).AsTop[0];
            if (Math.Abs(e.P1.X - gx[0]) < 1) rq.AsTop[0] = Math.Max(rq.AsTop[0], c0);
            if (Math.Abs(e.P2.X - gx[2]) < 1) rq.AsTop[2] = Math.Max(rq.AsTop[2], c1);
        }
        Col(gx[0], yg, 3400); Col(gx[1], yg, 3400); Col(gx[2], yg, 3400);
        // H: konsol i pjerrët (strehë që zbret 20%, 1.80 m) pas hapësirës 1–2
        double yh = gy[7];
        Beam(gx[0], 3400, gx[1], 3400, yh, 300, 500, "T 30x50", true);
        CantBeam(gx[1], 3400, gx[1] + 1800, 3400 - 360, yh, 300, 500, "TK 30x50");
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Beam && Math.Abs(e.P1.Y - yh) < 1 && e.Type == "T 30x50"))
            e.Req!.AsTop[2] = Math.Max(e.Req.AsTop[2], Cant(1835, 500).AsTop[0]);
        Col(gx[0], yh, 3400); Col(gx[1], yh, 3400);
        foreach (var ((x, y), top) in tops.OrderBy(q => q.Key.Item2).ThenBy(q => q.Key.Item1))
            p.Elements.Add(new Element
            {
                Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new P3(x, y, zf), P2 = new P3(x, y, top),
                BaseLevel = "THEMELI", TopLevel = top > 4700 ? "ÇATIA" : top > 3900 ? "MEZANINA" : "KATI 1",
                Req = new Requirement { AsLong = 2000, NEd = 600, NEdMin = 360, Source = "demo" },
            });
        return p;
    }

    /// <summary>
    /// Projekt prove për kolonat dhe muret që mbillen mbi tra (Urimi): akset 1–4 / A–C, dy kate.
    /// A: kolona K-T 40x40 fillon te KATI 1 në mes të traut 50x90 (A 1–2, jashtë aksit) dhe vazhdon deri te KATI 2;
    /// C: muri M1 t=25 (4.00 m) fillon te KATI 1 mbi traun 40x80 (C 1–2), pa mur poshtë; B dhe akset tërthore trarë 30x50.
    /// </summary>
    public static VkProject PlantedOnBeams()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-MT", Object = "KOLONA DHE MURE MBI TRA – PROVË", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 11000, 16000 }, gy = { 0, 5000, 10000 };
        string[] L = { "A", "B", "C" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -1500), B = new P2(gx[i], 11500) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-1500, gy[i]), B = new P2(17500, gy[i]) });
        double[] lv = { -500, 3400, 6800 };
        string[] names = { "THEMELI", "KATI 1", "KATI 2" };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int id = 1;
        void Beam(P2 a, P2 b, double z, double bw, double h, string type, Requirement rq) =>
            p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = type, B = bw, H = h, P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z), Req = rq });
        void Col(P2 at, int f0, int f1, double b, double h, double n) =>
            p.Elements.Add(new Element
            {
                Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{h / 10:0}", B = b, H = h, P1 = new P3(at.X, at.Y, lv[f0]), P2 = new P3(at.X, at.Y, lv[f1]),
                BaseLevel = names[f0], TopLevel = names[f1], Req = new Requirement { AsLong = 0.01 * b * h, NEd = n, NEdMin = Math.Round(0.6 * n), Source = "demo" },
            });
        // trau transferues: ngarkesa e njëtrajtshme + NEd e përqendruar në a nga mbështetja majtas (vazhdimësia ≈ 0.8 e momentit të thjeshtë)
        Requirement Transfer(double Lm, double bw, double h, double n, double a)
        {
            double q = 40, Ls = Lm / 1000, am = a / 1000, d = h - 50, z = 0.9 * d, fyd = 435;
            double As(double m) => Math.Round(m * 1e6 / (z * fyd) / 10) * 10;
            double mp = n * am * (Ls - am) / Ls;
            double sup = As(q * Ls * Ls / 10 + 0.4 * mp), span = As(q * Ls * Ls / 14 + 0.8 * mp);
            double v = 1.2 * q * Ls / 2 + n * Math.Max(am, Ls - am) / Ls;
            return new Requirement
            {
                AsTop = new[] { sup, Math.Round(0.25 * sup / 10) * 10, sup }, AsBot = new[] { Math.Round(0.5 * span / 10) * 10, span, Math.Round(0.5 * span / 10) * 10 },
                AsShear = Math.Round(v * 1000 / (z * fyd * 2.5) * 1000 / 10) * 10, Source = "demo",
            };
        }
        foreach (var f in new[] { 1, 2 })
        {
            double z = lv[f];
            for (int j = 0; j < gy.Length; j++)
                for (int i = 0; i + 1 < gx.Length; i++)
                {
                    var a = new P2(gx[i], gy[j]); var b = new P2(gx[i + 1], gy[j]);
                    double Lb = gx[i + 1] - gx[i];
                    if (f == 1 && i == 0 && j == 0) Beam(a, b, z, 500, 900, "TT 50x90", Transfer(Lb, 500, 900, 520, 3000));
                    else if (f == 1 && i == 0 && j == 2) Beam(a, b, z, 400, 800, "TT 40x80", Transfer(Lb, 400, 800, 380, 3000));
                    else Beam(a, b, z, 300, 500, "T 30x50", SpanReq(Lb, 300, 500, 1, i == 0, i == gx.Length - 2));
                }
            for (int i = 0; i < gx.Length; i++)
                for (int j = 0; j + 1 < gy.Length; j++)
                    Beam(new P2(gx[i], gy[j]), new P2(gx[i], gy[j + 1]), z, 300, 500, "T 30x50", SpanReq(gy[j + 1] - gy[j], 300, 500, 1, j == 0, j == gy.Length - 2));
        }
        // kolonat që mbajnë trarët transferues (akset 1 dhe 2 te A dhe C) 60x60 deri te KATI 1: kolonë e fortë – tra i dobët
        foreach (var y in gy)
            foreach (var x in gx)
            {
                bool tr = y != gy[1] && x <= gx[1];
                Col(new P2(x, y), 0, 1, tr ? 600 : 500, tr ? 600 : 500, 1400);
                Col(new P2(x, y), 1, 2, 500, 500, 700);
            }
        // A: kolona K-T 40x40 mbi traun transferues (jashtë aksit, x = 3.00 m), KATI 1 → KATI 2
        Col(new P2(3000, gy[0]), 1, 2, 400, 400, 520);
        // C: muri M1 t=25 mbi traun 40x80, KATI 1 → KATI 2
        p.Elements.Add(new Element
        {
            Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR 25", Mark = "M1", B = 250, H = lv[2] - lv[1],
            P1 = new P3(1000, gy[2], lv[1]), P2 = new P3(5000, gy[2], lv[1]), BaseLevel = names[1], TopLevel = names[2],
            Req = new Requirement { NEd = 380, Source = "demo" },
        });
        return p;
    }

    /// <summary>
    /// Projekt prove për planet e strukturave (K-SP): akset 1–6 / A–D me hapësira të ndryshme, bodrum me radier dhe mure
    /// bazamenti (−2.80), kafazi i ashensorit me derë, shkallë U në çdo kat, muri M1, kolona me reduktim në KATI 2, kolonë e
    /// rrumbullakët, tra sekondar, rampë makinash jashtë ndërtesës (±0.00 → −2.80, i = 16.5%), pishinë në oborr (fundi −1.50),
    /// terracë jashtë në −0.15 te përdhesa, ballkone në konsol (−0.15), soletë e ulur −0.30 te KATI 1 dhe një panel me traveta
    /// të kryqëzuara. KATI 2 dhe KATI 3 janë identikë (plan TIP).
    /// </summary>
    public static VkProject Plans()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-P", Object = "NDËRTESË BANIMI 4 KATE – PLANET E STRUKTURAVE", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 5000, 10500, 16000, 21500, 26500 }, gy = { 0, 5500, 10000, 15500 };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(gx[i], -2500), B = new P2(gx[i], 22000) });
        string[] L = { "A", "B", "C", "D" };
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = L[i], A = new P2(-1500, gy[i]), B = new P2(31500, gy[i]) });
        var names = new[] { "THEMELI", "PERDHE", "KATI 1", "KATI 2", "KATI 3", "TARACA" };
        var lv = new[] { -2800.0, 0, 3400, 6600, 9800, 13000 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Length - 1, id = 1;
        P3 At(double x, double y, double z) => new(x, y, z);
        List<P3> Poly(double z, params double[] xy) { var r = new List<P3>(); for (int k = 0; k < xy.Length; k += 2) r.Add(new P3(xy[k], xy[k + 1], z)); return r; }

        // radieri: ndërtesa + shiriti i rampës deri te kthesa e poshtme
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 80", B = 800, Outline = Poly(lv[0], -1200, -1200, 30600, -1200, 30600, 21300, 26200, 21300, 26200, 16700, -1200, 16700) });       // edhe nën muret e rampës
        // kafazi 2.60 × 2.60 m (aks–aks), mure 25 cm, dera 90/210 në murin verior
        double cx0 = 10500, cx1 = 13100, cy0 = 5500, cy1 = 8100;
        void Wall(string type, P2 a, P2 b, int f, List<Opening>? ops = null)
        {
            var e = new Element
            {
                Id = $"W{id++}", Cat = Cat.Wall, Type = type, B = 250, H = lv[f + 1] - lv[f],
                P1 = At(a.X, a.Y, lv[f]), P2 = At(b.X, b.Y, lv[f]), BaseLevel = names[f], TopLevel = names[f + 1],
            };
            if (ops is not null) e.Openings.AddRange(ops);
            p.Elements.Add(e);
        }
        for (int f = 0; f < nst; f++)
        {
            var door = f == 0 ? null : new List<Opening> { new() { Offset = 850, Width = 900, Sill = 0, Head = 2100, Kind = "derë" } };
            Wall("MUR ASHENSORI 25", new P2(cx0, cy0), new P2(cx1, cy0), f);
            Wall("MUR ASHENSORI 25", new P2(cx1, cy0), new P2(cx1, cy1), f);
            Wall("MUR ASHENSORI 25", new P2(cx1, cy1), new P2(cx0, cy1), f, door);
            Wall("MUR ASHENSORI 25", new P2(cx0, cy1), new P2(cx0, cy0), f);
            // M1 në aksin 6, ndërmjet B dhe C (në bodrum e zë muri i bazamentit)
            if (f > 0) Wall("MUR 25", new P2(gx[5], 6500), new P2(gx[5], 9000), f);
        }
        // bodrumi: mure bazamenti 30 cm në akset e perimetrit, me portën e garazhit (3.00 × 2.40) në aksin 6, A–B
        void WallT(string type, P2 a, P2 b, double z0, double z1, double t, List<Opening>? ops = null)
        {
            var e = new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = type, B = t, H = z1 - z0, P1 = At(a.X, a.Y, z0), P2 = At(b.X, b.Y, z0) };
            if (ops is not null) e.Openings.AddRange(ops);
            p.Elements.Add(e);
        }
        WallT("MUR BAZAMENTI 30", new P2(gx[0], gy[0]), new P2(gx[5], gy[0]), lv[0], lv[1], 300);
        WallT("MUR BAZAMENTI 30", new P2(gx[0], gy[3]), new P2(gx[5], gy[3]), lv[0], lv[1], 300);
        WallT("MUR BAZAMENTI 30", new P2(gx[0], gy[0]), new P2(gx[0], gy[3]), lv[0], lv[1], 300);
        WallT("MUR BAZAMENTI 30", new P2(gx[5], gy[0]), new P2(gx[5], gy[3]), lv[0], lv[1], 300,
              new List<Opening> { new() { Offset = 800, Width = 3000, Sill = 0, Head = 2400, Kind = "portë" } });
        // rampa: shiriti 3.50 m në lindje të aksit 6, nga y = 21.00 (±0.00) te y = 4.00 (−2.80), mure mbajtëse 25 cm
        double rx0 = gx[5] + 150, rx1 = rx0 + 3500;
        WallT("MUR MBAJTES RAMPE 25", new P2(rx1 + 125, -1200), new P2(rx1 + 125, 21000), lv[0], lv[1], 250);
        WallT("MUR MBAJTES RAMPE 25", new P2(rx0 - 125, gy[3]), new P2(rx0 - 125, 21000), lv[0], lv[1], 250);
        WallT("MUR MBAJTES RAMPE 25", new P2(rx0 - 125, -1075), new P2(rx1 + 125, -1075), lv[0], lv[1], 250);
        p.Elements.Add(new Element
        {
            Id = $"S{id++}", Cat = Cat.Slab, Type = "Rampë 25", B = 250,
            Outline = new() { At(rx0, 4000, lv[0]), At(rx1, 4000, lv[0]), At(rx1, 21000, 0), At(rx0, 21000, 0) },
        });
        // pishina në oborr: 8.00 × 3.50 m, fundi −1.50, mure 25 cm deri në ±0.00
        double px0 = 1500, px1 = 9500, py0 = 17500, py1 = 21000;
        WallT("MUR PISHINE 25", new P2(px0 - 125, py0 - 125), new P2(px1 + 125, py0 - 125), -1500, 0, 250);
        WallT("MUR PISHINE 25", new P2(px1 + 125, py0 - 125), new P2(px1 + 125, py1 + 125), -1500, 0, 250);
        WallT("MUR PISHINE 25", new P2(px1 + 125, py1 + 125), new P2(px0 - 125, py1 + 125), -1500, 0, 250);
        WallT("MUR PISHINE 25", new P2(px0 - 125, py1 + 125), new P2(px0 - 125, py0 - 125), -1500, 0, 250);
        p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë pishine 30", B = 300, Outline = Poly(-1500, px0 - 250, py0 - 250, px1 + 250, py0 - 250, px1 + 250, py1 + 250, px0 - 250, py1 + 250) });
        // terraca jashtë te përdhesa, −0.15
        p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë jashtë 15", B = 150, Outline = Poly(-150, -200, -1800, gx[2], -1800, gx[2], -200, -200, -200) });
        // shkallët U ndërmjet çdo dy kateve: krahu 1 lart në gjysmën lindore, pushimi në veri, krahu 2 poshtë në perëndim
        for (int f = 0; f < nst; f++)
        {
            double z0 = lv[f], h = lv[f + 1] - z0;
            int n = (int)Math.Round(h / 170), n1 = (n + 1) / 2, n2 = n - n1;
            double rh = h / n, tr = 280, yl = 8420, xs0 = 13225, xs1 = 15850, xm0 = 14475, xm1 = 14600;
            double zl = z0 + n1 * rh, y1 = yl - (n1 - 1) * tr, y2 = yl - (n2 - 1) * tr;
            p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Mark = "SHK1", Type = "Shkallë monolite 18", B = 180, Steps = n1,
                P1 = At((xm1 + xs1) / 2, y1, z0), P2 = At((xm1 + xs1) / 2, yl, zl), Outline = Poly(z0, xm1, y1, xs1, y1, xs1, yl, xm1, yl) });
            p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Mark = "SHK1", Type = "Shkallë monolite 18", B = 180,
                P1 = At(xs0, yl, zl), P2 = At(xs1, yl, zl), Outline = Poly(zl, xs0, yl, xs1, yl, xs1, 9800, xs0, 9800) });
            p.Elements.Add(new Element { Id = $"H{id++}", Cat = Cat.Stair, Mark = "SHK1", Type = "Shkallë monolite 18", B = 180, Steps = n2,
                P1 = At((xs0 + xm0) / 2, yl, zl), P2 = At((xs0 + xm0) / 2, y2, z0 + h), Outline = Poly(zl, xs0, y2, xm0, y2, xm0, yl, xs0, yl) });
        }
        // kolonat: perimetri 40x60 (40x50 nga KATI 2), brenda 50x50, Ø50 te 2/C; asnjë kolonë te 3/B (qoshja e kafazit)
        foreach (var x in gx)
            foreach (var y in gy)
            {
                if (x == gx[2] && y == gy[1]) continue;
                bool edge = x == gx[0] || x == gx[^1] || y == gy[0] || y == gy[^1];
                bool round = x == gx[1] && y == gy[2];
                for (int f = 0; f < nst; f++)
                {
                    double b = edge ? 400 : 500, h = edge ? (f >= 3 ? 500 : 600) : 500;
                    // kolonat e anëve 1 dhe 6 kthehen: faqja e gjatë sipas aksit
                    double ang = edge && (x == gx[0] || x == gx[^1]) && y != gy[0] && y != gy[^1] ? Math.PI / 2 : 0;
                    double nEd = Trib(gx, x) * Trib(gy, y) / 1e6 * QSeismic * (nst - f);
                    var e = new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = round ? "K Ø50" : $"K {b / 10:0}x{h / 10:0}", B = b, H = h, Angle = ang,
                        P1 = At(x, y, lv[f]), P2 = At(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = edge ? 2400 : 3000, NEd = Math.Round(nEd), NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    };
                    if (round) e.Profile = new Profile { Kind = ShapeKind.Circle, D = 500 };
                    p.Elements.Add(e);
                }
            }
        for (int f = 1; f <= nst; f++)
        {
            double z = lv[f];
            bool typ = f >= 2 && f <= 4;   // KATI 1–3: ballkoni dhe travetat
            void Beam(P2 a, P2 b, double bw, double h)
            {
                p.Elements.Add(new Element
                {
                    Id = $"B{id++}", Cat = Cat.Beam, Type = $"T {bw / 10:0}x{h / 10:0}", B = bw, H = h, P1 = At(a.X, a.Y, z), P2 = At(b.X, b.Y, z),
                    Req = SpanReq((b - a).Len, bw, h),
                });
            }
            // gjatësore A–D (B dhe C 40x50), pa pjesën mbi murin e kafazit
            for (int j = 0; j < gy.Length; j++)
                for (int i = 1; i < gx.Length; i++)
                {
                    double x0 = gx[i - 1], x1 = gx[i], bw = j is 1 or 2 ? 400 : 300;
                    if (j == 1 && i == 3) x0 = cx1;
                    Beam(new P2(x0, gy[j]), new P2(x1, gy[j]), bw, 500);
                }
            // tërthore 1–6 (30x50); aksi 3 nga kafazi te C
            for (int i = 0; i < gx.Length; i++)
                for (int j = 1; j < gy.Length; j++)
                {
                    double y0 = gy[j - 1], y1 = gy[j];
                    if (i == 2 && j == 2) y0 = cy1;
                    if (i == 5 && j == 2) continue;   // muri M1 + kolonat 6/B, 6/C: trau vetëm mbi murin
                    Beam(new P2(gx[i], y0), new P2(gx[i], y1), 300, 500);
                }
            Beam(new P2(gx[5], gy[1]), new P2(gx[5], gy[2]), 300, 500);
            // sekondari 25x40 në panelin 1–2 / A–B
            Beam(new P2(2500, gy[0]), new P2(2500, gy[1]), 250, 400);
            if (typ)
            {
                // ballkoni: konsola 1.50 m në akset 2–5 dhe trau i skajit 25x40
                foreach (var x in gx.Skip(1).Take(4)) Beam(new P2(x, gy[0]), new P2(x, -1500 + 125), 300, 500);
                for (int i = 1; i < 4; i++) Beam(new P2(gx[i], -1500 + 125), new P2(gx[i + 1], -1500 + 125), 250, 400);
                p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë ballkoni 15", B = 150, Outline = Poly(z - 150, gx[1] - 150, -1500, gx[4] + 150, -1500, gx[4] + 150, 0, gx[1] - 150, 0) });
            }
            // soleta 20 cm; panelet 5–6 / C–D me traveta në KATI 1–3; hapja e ashensorit dhe e shkallëve (jo te taraca)
            var outer = typ
                ? Poly(z, -200, -200, 26700, -200, 26700, gy[2], gx[4], gy[2], gx[4], 15700, -200, 15700)
                : Poly(z, -200, -200, 26700, -200, 26700, 15700, -200, 15700);
            var slab = new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = outer };
            slab.Holes.Add(Poly(z, cx0 + 125, cy0 + 125, cx1 - 125, cy0 + 125, cx1 - 125, cy1 - 125, cx0 + 125, cy1 - 125));
            slab.Holes.Add(Poly(z, cx1 + 125, cy0 + 200, gx[3] - 150, cy0 + 200, gx[3] - 150, gy[2] - 200, cx1 + 125, gy[2] - 200));
            // KATI 1: paneli 4–5 / A–B i ulur −0.30 (banja, terracë me shtresa të trasha)
            if (f == 2)
            {
                slab.Holes.Add(Poly(z, gx[3], gy[0], gx[4], gy[0], gx[4], gy[1], gx[3], gy[1]));
                p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë e ulur 20", B = 200, Outline = Poly(z - 300, gx[3], gy[0], gx[4], gy[0], gx[4], gy[1], gx[3], gy[1]) });
            }
            p.Elements.Add(slab);
            if (typ)
                p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "ST 30 (traveta)", B = 300, Outline = Poly(z, gx[4], gy[2], 26700, gy[2], 26700, 15700, gx[4], 15700) });
        }
        return p;
    }

    /// <summary>
    /// Projekt prove për soletat pa trarë dhe transferuese: rrjeta 4 × 3 hapësira 6.00 m, kolona 50x50 nga radieri deri te
    /// KATI 1; PERDHE soletë e sheshtë 25 cm mbi kolona (pa trarë, me një hapje 1.20 × 1.20 në shiritin e mesit dhe një
    /// pranë kolonës 3/B); KATI 1 soletë transferuese 80 cm: kolonat e kateve sipër janë në akset 1, 2', 3', 5 dhe ato në
    /// 2' (x = 9.00) dhe 3' (x = 15.00) nuk vazhdojnë poshtë – soleta i mban. Mbi të, KATI 2–TARACA me trarë dhe soletë 20 cm.
    /// </summary>
    public static VkProject SlabCases()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-S", Object = "NDËRTESË ME SOLETË PA TRARË DHE SOLETË TRANSFERUESE", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        double[] gx = { 0, 6000, 12000, 18000, 24000 }, gy = { 0, 6000, 12000, 18000 }, ux = { 0, 9000, 15000, 24000 };
        string[] GX = { "1", "2", "3", "4", "5" }, GY = { "A", "B", "C", "D" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = GX[i], A = new P2(gx[i], -2500), B = new P2(gx[i], 20500) });
        p.Grids.Add(new Grid { Name = "2'", A = new P2(ux[1], -2500), B = new P2(ux[1], 20500) });
        p.Grids.Add(new Grid { Name = "3'", A = new P2(ux[2], -2500), B = new P2(ux[2], 20500) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = GY[i], A = new P2(-2500, gy[i]), B = new P2(26500, gy[i]) });
        var names = new[] { "THEMELI", "PERDHE", "KATI 1", "KATI 2", "KATI 3", "TARACA" };
        var lv = new[] { -3000.0, 0, 4000, 7400, 10600, 13800 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int id = 1;
        P3 At(double x, double y, double z) => new(x, y, z);
        List<P3> Poly(double z, params double[] xy) { var r = new List<P3>(); for (int k = 0; k < xy.Length; k += 2) r.Add(new P3(xy[k], xy[k + 1], z)); return r; }

        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 80", B = 800, Outline = Poly(lv[0], -1000, -1000, 25000, -1000, 25000, 19000, -1000, 19000) });
        // kolonat poshtë soletës transferuese: THEMELI → KATI 1
        foreach (var x in gx)
            foreach (var y in gy)
                for (int f = 0; f < 2; f++)
                {
                    bool edge = x == gx[0] || x == gx[^1] || y == gy[0] || y == gy[^1];
                    double nEd = Trib(gx, x) * Trib(gy, y) / 1e6 * QSeismic * (5 - f) * 1.3;
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = edge ? "K 50x50" : "K 60x60", B = edge ? 500 : 600, H = edge ? 500 : 600,
                        P1 = At(x, y, lv[f]), P2 = At(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = 3200, NEd = Math.Round(nEd), NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                        Capital = f == 0 ? HeadAt(x, y) : null,
                    });
                }
        // kokat nën soletën pa trarë (PERDHE): pllaka trashësimi, kapitel katror dhe konik, kapitel + pllakë; 3/B (pranë hapjes)
        // dhe kolonat anësore pa kokë (kunja)
        static Capital? HeadAt(double x, double y) => (x, y) switch
        {
            (6000, 6000) or (18000, 12000) => new Capital { Kind = "pllake", DropB = 2400, DropH = 2400, DropT = 150, Source = "demo" },
            (6000, 12000) => new Capital { Kind = "kapitel", B = 1400, H = 1400, Depth = 400, Source = "demo" },
            (12000, 12000) => new Capital { Kind = "kapitel", B = 1500, H = 1500, Depth = 450, Round = true, Source = "demo" },
            (18000, 6000) => new Capital { Kind = "kapitel+pllake", B = 1200, H = 1200, Depth = 300, DropB = 2400, DropH = 2400, DropT = 150, Source = "demo" },
            _ => null,
        };
        // kolonat sipër: KATI 1 → TARACA, në akset 1, 2', 3', 5 (2' dhe 3' të transferuara)
        foreach (var x in ux)
            foreach (var y in gy)
                for (int f = 2; f < 5; f++)
                {
                    double nEd = Trib(ux, x) * Trib(gy, y) / 1e6 * QSeismic * (5 - f);
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = "K 40x50", B = 400, H = 500,
                        P1 = At(x, y, lv[f]), P2 = At(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = 2000, NEd = Math.Round(nEd), NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
        // PERDHE: soletë pa trarë 22 cm, buza 30 cm jashtë akseve; hapje në shiritin e mesit (2–3 / B–C) dhe pranë kolonës 3/B
        var flat = new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë pa trarë 22", B = 220, Outline = Poly(lv[1], -300, -300, 24300, -300, 24300, 18300, -300, 18300) };
        flat.Holes.Add(Poly(lv[1], 8400, 8400, 9600, 8400, 9600, 9600, 8400, 9600));
        flat.Holes.Add(Poly(lv[1], 12700, 6400, 13700, 6400, 13700, 7400, 12700, 7400));
        p.Elements.Add(flat);
        // KATI 1: soletë transferuese 80 cm
        p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë transferuese 80", B = 800, Outline = Poly(lv[2], -300, -300, 24300, -300, 24300, 18300, -300, 18300) });
        // KATI 2 – TARACA: trarë 30x50 ndërmjet kolonave të sipërme dhe soletë 20 cm
        for (int f = 3; f <= 5; f++)
        {
            double z = lv[f];
            void Beam(P2 a, P2 b)
            {
                p.Elements.Add(new Element
                {
                    Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = At(a.X, a.Y, z), P2 = At(b.X, b.Y, z),
                    Req = SpanReq((b - a).Len, 300, 500),
                });
            }
            foreach (var y in gy) for (int i = 1; i < ux.Length; i++) Beam(new P2(ux[i - 1], y), new P2(ux[i], y));
            foreach (var x in ux) for (int j = 1; j < gy.Length; j++) Beam(new P2(x, gy[j - 1]), new P2(x, gy[j]));
            p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = Poly(z, -200, -200, 24200, -200, 24200, 18200, -200, 18200) });
        }
        return p;
    }

    /// <summary>
    /// Projekt prove për soletat me traveta: akset 1–4 (5.00 / 6.00 / 5.00 m) dhe A–C (7.50 / 5.50 m), kolona 40x40, trarë 30x50
    /// në të gjitha akset, KATI 1 dhe KATI 2 të njëjtë (plan TIP). A–B: "ST 30 traveta një drejtim" – brinjët gjatë X, të vazhduara
    /// mbi trarët 2 dhe 3 (hapësirat e skajit dhe e mesit); B–C: "ST 30 traveta" e kryqëzuar (blloqe 50×50, brinjë në X dhe Y).
    /// </summary>
    public static VkProject Joists(bool tip = false)
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-T", Object = "NDËRTESË ME SOLETA ME TRAVETA", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C25/30",
        };
        double[] gx = { 0, 5000, 11000, 16000 }, gy = { 0, 7500, 13000 };
        string[] GX = { "1", "2", "3", "4" }, GY = { "A", "B", "C" };
        for (int i = 0; i < gx.Length; i++) p.Grids.Add(new Grid { Name = GX[i], A = new P2(gx[i], -2500), B = new P2(gx[i], 15500) });
        for (int i = 0; i < gy.Length; i++) p.Grids.Add(new Grid { Name = GY[i], A = new P2(-2500, gy[i]), B = new P2(18500, gy[i]) });
        var names = new[] { "THEMELI", "KATI 1", "KATI 2" };
        var lv = new[] { -1200.0, 3200, 6400 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int id = 1;
        P3 At(double x, double y, double z) => new(x, y, z);
        List<P3> Poly(double z, params double[] xy) { var r = new List<P3>(); for (int k = 0; k < xy.Length; k += 2) r.Add(new P3(xy[k], xy[k + 1], z)); return r; }
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", B = 600, Outline = Poly(lv[0], -800, -800, 16800, -800, 16800, 13800, -800, 13800) });
        foreach (var x in gx)
            foreach (var y in gy)
                for (int f = 0; f < 2; f++)
                {
                    double nEd = Trib(gx, x) * Trib(gy, y) / 1e6 * QSeismic * (2 - f);
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400,
                        P1 = At(x, y, lv[f]), P2 = At(x, y, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = 1600, NEd = Math.Round(nEd), NEdMin = Math.Round(0.6 * nEd), Source = "demo" },
                    });
                }
        for (int f = 1; f <= 2; f++)
        {
            double z = lv[f];
            void Beam(P2 a, P2 b)
            {
                p.Elements.Add(new Element
                {
                    Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = At(a.X, a.Y, z), P2 = At(b.X, b.Y, z),
                    Req = SpanReq((b - a).Len, 300, 500),
                });
            }
            foreach (var y in gy) for (int i = 1; i < gx.Length; i++) Beam(new P2(gx[i - 1], y), new P2(gx[i], y));
            foreach (var x in gx) for (int j = 1; j < gy.Length; j++) Beam(new P2(x, gy[j - 1]), new P2(x, gy[j]));
            p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "ST 30 traveta një drejtim", B = 300, Outline = Poly(z, -150, -150, 16150, -150, 16150, gy[1], -150, gy[1]) });
            p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "ST 30 traveta", B = 300, Outline = Poly(z, -150, gy[1], 16150, gy[1], 16150, 13150, -150, 13150) });
            // konsol me traveta 1.50 m pas aksit 4 (brinjët vazhdojnë nga paneli 3–4)
            if (tip) p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "ST 30 traveta një drejtim", B = 300, Outline = Poly(z, 16150, -150, 17650, -150, 17650, gy[1], 16150, gy[1]) });
        }
        return p;
    }

    /// <summary>
    /// Projekt prove me formë organike: akse radiale 1–6 nga qendra O çdo 15° (gjithsej 75°), akse harkore A, B, C (R = 8, 14,
    /// 20 m), kolona të rrotulluara sipas rrezes (Ø50 te A, 50x50 te B, 40x60 te C), trarë radialë dhe trarë harkorë (dy
    /// korda për çdo hapësirë), skaji i brendshëm hark R = 7.00 m, skaji i jashtëm i lirë (valë, konsolë 0.8–2.2 m) dhe kafazi
    /// i ashensorit i rrotulluar 37.5° në panelin 3–4 / B–C.
    /// </summary>
    public static VkProject PlansOrganic()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-O", Object = "NDËRTESË ME FORMË ORGANIKE – PLANET E STRUKTURAVE", Location = "Durrës",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        var O = new P2(0, 0);
        P2 Pol(double r, double deg) => O + new P2(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180)) * r;
        double[] th = { 0, 15, 30, 45, 60, 75 }, rad = { 8000, 14000, 20000 };
        string[] an = { "A", "B", "C" };
        for (int i = 0; i < th.Length; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = Pol(5000, th[i]), B = Pol(25000, th[i]) });
        for (int j = 0; j < rad.Length; j++) p.Grids.Add(new Grid { Name = an[j], A = Pol(rad[j], -6), B = Pol(rad[j], 81), C = O });
        var names = new[] { "THEMELI", "PERDHE", "KATI 1", "TARACA" };
        var lv = new[] { -1500.0, 0, 3400, 6800 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Length - 1, id = 1;
        P3 At(P2 q, double z) => new(q.X, q.Y, z);

        // konturi i soletës: hark i brendshëm R = 7.00, anët paralele me akset 1 dhe 6 (30 cm jashtë), skaji i jashtëm valë
        List<P2> Outline()
        {
            var pts = new List<P2>();
            var d6 = Pol(1, 75); var n6 = new P2(-d6.Y, d6.X);
            double Rw(double deg) => 21300 + 700 * Math.Sin((deg + 10) * Math.PI / 180 * 4.2);
            // skaji i jashtëm (valë), pastaj ana 6, harku i brendshëm dhe ana 1
            for (double a = -0.8; a <= 75.8 + 1e-9; a += 1.5) pts.Add(Pol(Rw(a), a));
            var inner6 = d6 * Math.Sqrt(7000 * 7000 - 300 * 300) + n6 * 300;
            var inner1 = new P2(Math.Sqrt(7000 * 7000 - 300 * 300), -300);
            pts.Add(inner6);
            double a6 = Math.Atan2(inner6.Y, inner6.X) * 180 / Math.PI, a1 = Math.Atan2(inner1.Y, inner1.X) * 180 / Math.PI;
            for (int i = 1; i < 40; i++) pts.Add(Pol(7000, a6 + (a1 - a6) * i / 40));
            pts.Add(inner1);
            return pts;
        }
        var outline = Outline();
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 70", B = 700, Outline = Geo.Offset(outline, -1000).Select(q => At(q, lv[0])).ToList() });

        // kafazi 2.60 × 2.60 m i rrotulluar 37.5°, qendra në R = 17.00
        var cc = Pol(17000, 37.5); var cu = Pol(1, 37.5); var cv = new P2(-cu.Y, cu.X);
        P2 Cq(double u, double v) => cc + cu * u + cv * v;
        var corners = new[] { Cq(-1300, -1300), Cq(1300, -1300), Cq(1300, 1300), Cq(-1300, 1300) };
        for (int f = 0; f < nst; f++)
            for (int i = 0; i < 4; i++)
            {
                var e = new Element
                {
                    Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR ASHENSORI 25", B = 250, H = lv[f + 1] - lv[f],
                    P1 = At(corners[i], lv[f]), P2 = At(corners[(i + 1) % 4], lv[f]), BaseLevel = names[f], TopLevel = names[f + 1],
                };
                if (i == 0 && f > 0) e.Openings.Add(new Opening { Offset = 850, Width = 900, Sill = 0, Head = 2100, Kind = "derë" });
                p.Elements.Add(e);
            }
        // kolonat në kryqëzimet: Ø50 te A, 50x50 te B, 40x60 te C (faqja e gjatë sipas rrezes)
        for (int i = 0; i < th.Length; i++)
            for (int j = 0; j < rad.Length; j++)
                for (int f = 0; f < nst; f++)
                {
                    var q = Pol(rad[j], th[i]);
                    double b = j == 2 ? 400 : 500, h = j == 2 ? 600 : 500;
                    var e = new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = j == 0 ? "K Ø50" : $"K {b / 10:0}x{h / 10:0}", B = b, H = h,
                        Angle = th[i] * Math.PI / 180 + Math.PI / 2,
                        P1 = At(q, lv[f]), P2 = At(q, lv[f + 1]), BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = 2400, NEd = 900 * (nst - f), NEdMin = 500 * (nst - f), Source = "demo" },
                    };
                    if (j == 0) e.Profile = new Profile { Kind = ShapeKind.Circle, D = 500 };
                    p.Elements.Add(e);
                }
        for (int f = 1; f <= nst; f++)
        {
            double z = lv[f];
            void Beam(P2 a, P2 b, double bw, double hh) => p.Elements.Add(new Element
            {
                Id = $"B{id++}", Cat = Cat.Beam, Type = $"T {bw / 10:0}x{hh / 10:0}", B = bw, H = hh, P1 = At(a, z), P2 = At(b, z),
                Req = SpanReq((b - a).Len, bw, hh),
            });
            // radialë A–B, B–C
            foreach (var t in th) for (int j = 1; j < rad.Length; j++) Beam(Pol(rad[j - 1], t), Pol(rad[j], t), 300, 500);
            // harkorë: dy korda për çdo hapësirë
            foreach (var R in rad)
                for (int i = 1; i < th.Length; i++)
                {
                    var mid = Pol(R, (th[i - 1] + th[i]) / 2);
                    Beam(Pol(R, th[i - 1]), mid, 300, 500);
                    Beam(mid, Pol(R, th[i]), 300, 500);
                }
            var slab = new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = outline.Select(q => At(q, z)).ToList() };
            slab.Holes.Add(new[] { Cq(-1175, -1175), Cq(1175, -1175), Cq(1175, 1175), Cq(-1175, 1175) }.Select(q => At(q, z)).ToList());
            p.Elements.Add(slab);
        }
        return p;
    }

    /// <summary>
    /// Të gjitha mënyrat e shkallëve në një ndërtesë prove (docs/SHKALLET_MODELET.md): 9 hapësira 6.00 × 6.00 m, radier 60 cm,
    /// PERDHE ±0.00 → TARACA +9.60 (3 kate, h = 3.20 m, 18 ngritje 17.8 cm), çdo hapësirë me një shkallë tjetër:
    /// SHK1 U me pushim në mes, SHK2 një krah, SHK3 në vijë me pushim, SHK4 L me pushim në qoshe, SHK5 tre krahë rreth vrimës,
    /// SHK6 helikoidale (300° për kat, pushimi 60° te soleta), SHK7 konsol nga muri qendror, SHK8 sharrë (U), SHK9 tërthore
    /// ndërmjet dy mureve. Krahu i parë i çdo shkalle nis nga radieri.
    /// </summary>
    public static VkProject StairTypes()
    {
        var p = new VkProject { Source = "demo" };
        p.Info = new ProjectInfo
        {
            Name = "DEMO-SH", Object = "NDËRTESË PROVE – LLOJET E SHKALLËVE", Location = "Tiranë",
            Investor = "—", Engineer = "Ing. Urim", Date = "12.2026", Concrete = "C30/37",
        };
        const int nb = 9; const double B = 6000;
        for (int i = 0; i <= nb; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(i * B, -2000), B = new P2(i * B, 8000) });
        p.Grids.Add(new Grid { Name = "A", A = new P2(-2000, 0), B = new P2(nb * B + 2000, 0) });
        p.Grids.Add(new Grid { Name = "B", A = new P2(-2000, B), B = new P2(nb * B + 2000, B) });
        var names = new[] { "PERDHE", "KATI 1", "KATI 2", "TARACA" };
        var lv = new[] { 0.0, 3200, 6400, 9600 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = names[i], Elev = lv[i] });
        int nst = lv.Length - 1, id = 1;
        const int N = 18; double rh = 3200.0 / N;
        P3 At(double x, double y, double z) => new(x, y, z);
        List<P3> Rect(double z, double x0, double y0, double x1, double y1) => new() { At(x0, y0, z), At(x1, y0, z), At(x1, y1, z), At(x0, y1, z) };
        List<P3> Poly(double z, params double[] xy) { var r = new List<P3>(); for (int k = 0; k < xy.Length; k += 2) r.Add(new P3(xy[k], xy[k + 1], z)); return r; }

        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", B = 600, Outline = Rect(0, -1000, -1000, nb * B + 1000, B + 1000) });
        // kolonat 40x40 dhe trarët 30x50 në akset
        for (int f = 0; f < nst; f++)
            for (int i = 0; i <= nb; i++)
                foreach (var y in new[] { 0.0, B })
                    p.Elements.Add(new Element
                    {
                        Id = $"C{id++}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = At(i * B, y, lv[f]), P2 = At(i * B, y, lv[f + 1]),
                        BaseLevel = names[f], TopLevel = names[f + 1],
                        Req = new Requirement { AsLong = 1600, NEd = 400 * (nst - f), NEdMin = 240 * (nst - f), Source = "demo" },
                    });
        for (int f = 1; f <= nst; f++)
        {
            double z = lv[f];
            void Beam(P2 a, P2 b) => p.Elements.Add(new Element
            {
                Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = At(a.X, a.Y, z), P2 = At(b.X, b.Y, z),
                Req = SpanReq((b - a).Len, 300, 500),
            });
            for (int i = 0; i < nb; i++) { Beam(new P2(i * B, 0), new P2((i + 1) * B, 0)); Beam(new P2(i * B, B), new P2((i + 1) * B, B)); }
            for (int i = 0; i <= nb; i++) Beam(new P2(i * B, 0), new P2(i * B, B));
        }
        // shkallët: (marka, tipi, t) dhe ndërtimi i një kati në hapësirën i
        var holes = new List<List<P2>>();
        void Flight(string mark, string type, double t, int n, P2 a, P2 b, double w, double z0)
        {
            var d = (b - a).Unit; var nn = d.Perp * (w / 2);
            p.Elements.Add(new Element
            {
                Id = $"H{id++}", Cat = Cat.Stair, Mark = mark, Type = type, B = t, Steps = n,
                P1 = At(a.X, a.Y, z0), P2 = At(b.X, b.Y, z0 + n * rh),
                Outline = new() { At((a - nn).X, (a - nn).Y, z0), At((b - nn).X, (b - nn).Y, z0), At((b + nn).X, (b + nn).Y, z0), At((a + nn).X, (a + nn).Y, z0) },
            });
        }
        void Landing(string mark, string type, double t, double z, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element
        {
            Id = $"H{id++}", Cat = Cat.Stair, Mark = mark, Type = type, B = t, P1 = At(x0, (y0 + y1) / 2, z), P2 = At(x1, (y0 + y1) / 2, z),
            Outline = Rect(z, x0, y0, x1, y1),
        });
        void WallS(double x0, double y0, double x1, double y1, double t, int f) => p.Elements.Add(new Element
        {
            Id = $"W{id++}", Cat = Cat.Wall, Type = $"MUR {t / 10:0}", B = t, H = lv[f + 1] - lv[f], P1 = At(x0, y0, lv[f]), P2 = At(x1, y1, lv[f]),
            BaseLevel = names[f], TopLevel = names[f + 1],
        });
        P2 Q(double x, double y) => new(x, y);
        for (int f = 0; f < nst; f++)
        {
            double z0 = lv[f];
            // 1) U me pushim në mes
            {
                double x = 0 * B; const string m = "SHK1", ty = "Shkallë monolite 18";
                Flight(m, ty, 180, 9, Q(x + 1000, 1600), Q(x + 3240, 1600), 1200, z0);
                Landing(m, ty, 180, z0 + 9 * rh, x + 3240, 1000, x + 4640, 3600);
                Flight(m, ty, 180, 9, Q(x + 3240, 3000), Q(x + 1000, 3000), 1200, z0 + 9 * rh);
            }
            // 2) një krah ndërmjet kateve
            {
                double x = 1 * B;
                Flight("SHK2", "Shkallë monolite 20", 200, N, Q(x + 700, 1600), Q(x + 700 + 17 * 270, 1600), 1200, z0);
            }
            // 3) në vijë: dy krahë me pushim ndërmjet
            {
                double x = 2 * B; const string m = "SHK3", ty = "Shkallë monolite 18";
                Flight(m, ty, 180, 9, Q(x + 400, 1600), Q(x + 2480, 1600), 1200, z0);
                Landing(m, ty, 180, z0 + 9 * rh, x + 2480, 1000, x + 3580, 2200);
                Flight(m, ty, 180, 9, Q(x + 3580, 1600), Q(x + 5660, 1600), 1200, z0 + 9 * rh);
            }
            // 4) L: pushim në qoshe
            {
                double x = 3 * B; const string m = "SHK4", ty = "Shkallë monolite 18";
                Flight(m, ty, 180, 9, Q(x + 1000, 1600), Q(x + 3240, 1600), 1200, z0);
                Landing(m, ty, 180, z0 + 9 * rh, x + 3240, 1000, x + 4440, 2200);
                Flight(m, ty, 180, 9, Q(x + 3840, 2200), Q(x + 3840, 4440), 1200, z0 + 9 * rh);
            }
            // 5) tre krahë rreth vrimës
            {
                double x = 4 * B; const string m = "SHK5", ty = "Shkallë monolite 18";
                Flight(m, ty, 180, 6, Q(x + 1500, 1600), Q(x + 2900, 1600), 1200, z0);
                Landing(m, ty, 180, z0 + 6 * rh, x + 2900, 1000, x + 4100, 2200);
                Flight(m, ty, 180, 6, Q(x + 3500, 2200), Q(x + 3500, 3600), 1200, z0 + 6 * rh);
                Landing(m, ty, 180, z0 + 12 * rh, x + 2900, 3600, x + 4100, 4800);
                Flight(m, ty, 180, 6, Q(x + 2900, 4200), Q(x + 1500, 4200), 1200, z0 + 12 * rh);
            }
            // 6) helikoidale: 300° për kat rreth vrimës R = 0.45 m, R jashtë 1.75 m, vija e ecjes R = 1.10 m
            {
                var c = Q(5 * B + 3000, 3000); double a0 = -Math.PI / 2, sweep = 300 * Math.PI / 180, ri = 450, ro = 1750, rw = 1100;
                P2 Pol(double r, double a) => c + new P2(Math.Cos(a), Math.Sin(a)) * r;
                // vija e ecjes e copëzuar si nga Revit (4 pika për shkelës), z rritet njëtrajtësisht
                var path = new List<P3>();
                int np = 4 * (N - 1);
                for (int i = 0; i <= np; i++) { var q = Pol(rw, a0 + sweep * i / np); path.Add(At(q.X, q.Y, z0 + 3200.0 * i / np)); }
                var ol = new List<P3>();
                for (int i = 0; i <= 30; i++) { var q = Pol(ro, a0 + sweep * i / 30); ol.Add(At(q.X, q.Y, z0)); }
                for (int i = 30; i >= 0; i--) { var q = Pol(ri, a0 + sweep * i / 30); ol.Add(At(q.X, q.Y, z0)); }
                p.Elements.Add(new Element
                {
                    Id = $"H{id++}", Cat = Cat.Stair, Mark = "SHK6", Type = "Shkallë helikoidale 20", B = 200, Steps = N,
                    P1 = path[0], P2 = new P3(path[^1].X, path[^1].Y, z0 + 3200), Path = path, Outline = ol,
                });
            }
            // 7) shkelës konsolë nga muri qendror 25 cm (U)
            {
                double x = 6 * B; const string m = "SHK7", ty = "Shkallë konsol 16";
                WallS(x + 1000, 2600, x + 3240, 2600, 250, f);
                Flight(m, ty, 160, 9, Q(x + 1000, 1875), Q(x + 3240, 1875), 1200, z0);
                Landing(m, ty, 180, z0 + 9 * rh, x + 3240, 1275, x + 4640, 3925);
                Flight(m, ty, 160, 9, Q(x + 3240, 3325), Q(x + 1000, 3325), 1200, z0 + 9 * rh);
            }
            // 8) sharrë (pllakë e palosur), U
            {
                double x = 7 * B; const string m = "SHK8", ty = "Shkallë sharrë 15";
                Flight(m, ty, 150, 9, Q(x + 1000, 1600), Q(x + 3240, 1600), 1200, z0);
                Landing(m, ty, 180, z0 + 9 * rh, x + 3240, 1000, x + 4640, 3600);
                Flight(m, ty, 150, 9, Q(x + 3240, 3000), Q(x + 1000, 3000), 1200, z0 + 9 * rh);
            }
            // 9) tërthore: një krah ndërmjet dy mureve 25 cm
            {
                double x = 8 * B;
                WallS(x + 700, 875, x + 700 + 17 * 270, 875, 250, f);
                WallS(x + 700, 2325, x + 700 + 17 * 270, 2325, 250, f);
                Flight("SHK9", "Shkallë tërthore 15", 150, N, Q(x + 700, 1600), Q(x + 700 + 17 * 270, 1600), 1200, z0);
            }
        }
        // hapjet e soletave (në çdo kat sipër radierit)
        holes.Add(new() { Q(1000, 1000), Q(4640, 1000), Q(4640, 3600), Q(1000, 3600) });
        holes.Add(new() { Q(B + 700, 1000), Q(B + 5290, 1000), Q(B + 5290, 2200), Q(B + 700, 2200) });
        holes.Add(new() { Q(2 * B + 400, 1000), Q(2 * B + 5660, 1000), Q(2 * B + 5660, 2200), Q(2 * B + 400, 2200) });
        holes.Add(new() { Q(3 * B + 1000, 1000), Q(3 * B + 4440, 1000), Q(3 * B + 4440, 4440), Q(3 * B + 3240, 4440), Q(3 * B + 3240, 2200), Q(3 * B + 1000, 2200) });
        holes.Add(new() { Q(4 * B + 1500, 1000), Q(4 * B + 4100, 1000), Q(4 * B + 4100, 4800), Q(4 * B + 1500, 4800) });
        {
            var c = Q(5 * B + 3000, 3000); double a0 = -Math.PI / 2, sweep = 300 * Math.PI / 180;
            P2 Pol(double r, double a) => c + new P2(Math.Cos(a), Math.Sin(a)) * r;
            var h = new List<P2>();
            for (int i = 0; i <= 40; i++) h.Add(Pol(1750, a0 + sweep * i / 40));
            for (int i = 0; i <= 8; i++) h.Add(Pol(450, a0 + sweep + (2 * Math.PI - sweep) * i / 8));
            holes.Add(h);
        }
        holes.Add(new() { Q(6 * B + 1000, 1275), Q(6 * B + 4640, 1275), Q(6 * B + 4640, 3925), Q(6 * B + 1000, 3925) });
        holes.Add(new() { Q(7 * B + 1000, 1000), Q(7 * B + 4640, 1000), Q(7 * B + 4640, 3600), Q(7 * B + 1000, 3600) });
        holes.Add(new() { Q(8 * B + 700, 1000), Q(8 * B + 5290, 1000), Q(8 * B + 5290, 2200), Q(8 * B + 700, 2200) });
        for (int f = 1; f <= nst; f++)
        {
            double z = lv[f];
            var slab = new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = Rect(z, -200, -200, nb * B + 200, B + 200) };
            foreach (var h in holes) slab.Holes.Add(h.Select(q => At(q.X, q.Y, z)).ToList());
            p.Elements.Add(slab);
        }
        return p;
    }
}
