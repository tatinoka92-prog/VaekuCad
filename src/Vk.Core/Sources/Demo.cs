namespace Vk.Core.Sources;

/// <summary>Projekt prove (si MIDAS pa armim): 4×3 akse, themel + 7 kate. Për testet dhe vk-preview.</summary>
public static class Demo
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
            Name = "DEMO", Object = "NDËRTESË BANIMI 7 KATE – PROVË E PLUGINIT", Location = "Tiranë",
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
            Name = "DEMO-K", Object = "MODELET E KOLONAVE – PROVË E PLUGINIT", Location = "Tiranë",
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
                double asReq = Math.Round(area * (0.014 - 0.0015 * f));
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
    /// </summary>
    public static VkProject Walls(int floorsAbove = 6, int lifts = 1, bool apart = false)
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
        }
        if (lifts <= 1) Core(9000, 7500, 1);
        else if (!apart) Core(9000, 7500, lifts);
        else { Core(9000, 7500, 1); for (int i = 1; i < lifts; i++) Core(3000, 12500 - (i - 1) * 6000, 1); }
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
            Name = "DEMO-TG", Object = "TRA I GJATË – PROVË E PLUGINIT", Location = "Tiranë",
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
            Name = "DEMO-T", Object = "MODELET E TRARËVE – PROVË E PLUGINIT", Location = "Tiranë",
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
}
