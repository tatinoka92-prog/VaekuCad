using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Panelet bosh të mbyllura nga trarët kudo që janë (trarë dytësorë, panel L, trapez) dhe vijat e betonit monolit në plan.</summary>
public class JoistRegionTests
{
    internal static VkProject Model()
    {
        var p = new VkProject { Source = "test" };
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        int g = 0; foreach (var x in new[] { 0.0, 6000, 12000 }) p.Grids.Add(new Grid { Name = (++g).ToString(), A = new P2(x, -1000), B = new P2(x, 11000) });
        g = 0; foreach (var y in new[] { 0.0, 5000, 10000 }) p.Grids.Add(new Grid { Name = ((char)('A' + g++)).ToString(), A = new P2(-1000, y), B = new P2(15000, y) });
        int id = 0;
        void C(double x, double y) => p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        void B(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(x0, y0, 3000), P2 = new P3(x1, y1, 3000) });
        void W(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, B = 250, H = 3000, P1 = new P3(x0, y0, 0), P2 = new P3(x1, y1, 0) });
        foreach (var (x, y) in new[] { (0.0, 0.0), (6000, 0), (12000, 0), (0, 5000), (6000, 5000), (12000, 5000), (0, 10000), (6000, 10000), (3000, 10000), (3000, 7500), (6000, 7500), (12000, 8000) }) C(x, y);
        B(0, 0, 6000, 0); B(6000, 0, 12000, 0); B(0, 5000, 6000, 5000); B(6000, 5000, 12000, 5000); B(0, 0, 0, 5000); B(0, 5000, 0, 10000); B(6000, 0, 6000, 5000); B(12000, 0, 12000, 5000);
        B(9000, 0, 9000, 5000);                                                  // tra dytësor jashtë akseve
        B(0, 10000, 3000, 10000); B(3000, 7500, 3000, 10000); B(3000, 7500, 6000, 7500); B(6000, 5000, 6000, 7500);   // paneli L
        B(6000, 7500, 6000, 10000); B(6000, 10000, 12000, 8000); B(12000, 5000, 12000, 8000);                          // paneli trapez
        W(12600, 0, 14600, 0); W(12600, 2000, 14600, 2000); W(12600, 0, 12600, 2000); W(14600, 0, 14600, 2000);       // pusi: mbetet bosh
        p.Elements.Add(new Element { Id = "S1", Cat = Cat.Slab, Type = "S20", B = 200, Outline = new() { new P3(0, 0, 3000), new P3(6000, 0, 3000), new P3(6000, 5000, 3000), new P3(0, 5000, 3000) } });
        return p;
    }

    static readonly Urim R = new();

    static List<PlanSheet.SlabEl> Auto(VkProject p, Urim r) =>
        PlanSheet.Floors(p, r).Where(f => !f.Lowest).SelectMany(f => f.Slabs).Where(s => s.Mark == "ST" && s.Id.Length == 0).ToList();

    static double Area(IReadOnlyList<P2> q) => Math.Abs(Geo.Area(q)) / 1e6;

    [Fact]
    public void Empty_panels_follow_the_beams_not_the_axes()
    {
        var a = Auto(Model(), R).OrderBy(s => Area(s.Outer)).ToList();
        Assert.Equal(4, a.Count);                                              // dy copat te trau dytësor, L-ja dhe trapezi; pusi mbetet bosh
        foreach (var s in a) Assert.DoesNotContain(s.Outer, q => q.X > 12400);
        Assert.All(a.Take(2), s => { Assert.Equal(4, s.Outer.Count); Assert.Equal(2.9 * 4.9, Area(s.Outer), 2); });
        // L = 5.7×2.2 + 2.7×2.5 (faqe–faqe) plus futja nën trarë; jo kutia e plotë 5.7×4.7
        var l = a.Single(s => s.Outer.Count == 6); Assert.Equal(5.9 * 2.4 + 2.9 * 2.5, Area(l.Outer), 2); Assert.Equal(6, l.Outer.Count);
        Assert.Equal(3, a.Count(s => s.Outer.Count == 4));
        // skaji i soletës bie brenda trarëve, jo në dritë
        var fl = PlanSheet.Floors(Model(), R).First(f => !f.Lowest);
        foreach (var s in a)
            foreach (var q in s.Outer)
                Assert.True(fl.Beams.Any(b => Geo.Inside(b.Poly, q)) || fl.Cuts.Any(c => Geo.Inside(c.Poly, q)), $"{q.X:0},{q.Y:0}");
    }

    [Fact]
    public void Every_joist_panel_on_the_plan_is_reinforced()
    {
        // soleta e madhe e katit zëvendësohet me një copë të vogël: të gjitha panelet e tjera dalin me traveta
        var missing = Demo.Plans();
        foreach (var e in missing.Elements.Where(e => e.Cat == Cat.Slab && e.Type == "Soletë 20").ToList())
        {
            double z = e.Outline[0].Z; e.Outline.Clear(); e.Openings.Clear();
            e.Outline.AddRange(new[] { new P3(0, 0, z), new P3(5000, 0, z), new P3(5000, 5500, z), new P3(0, 5500, z) });
        }
        Assert.True(Auto(missing, R).Count > 8, $"{Auto(missing, R).Count} panele");
        foreach (var p in new[] { Model(), Demo.Plans(), Demo.Joists(), Demo.Joists(true), Demo.PlansOrganic(), missing })
        {
            // katet me traveta të njëjta ndajnë fletën (Same): krahasohet shuma për të gjitha nivelet
            int plan = 0;
            foreach (var fl in PlanSheet.Floors(p, R).Where(f => !f.Lowest))
            {
                var obs = fl.Beams.Select(b => (IReadOnlyList<P2>)b.Poly).Concat(fl.Cuts.Where(c => !c.OnSlab).Select(c => (IReadOnlyList<P2>)c.Poly)).ToList();
                plan += fl.Levels.Count * PlanSheet.Panels(fl, obs).Count(x => PlanSheet.IsJoist(x.S.Kind));
            }
            Assert.Equal(plan, JoistDesign.Run(p, R).Sum(x => x.Panels.Count * x.Same));
        }
    }

    [Fact]
    public void Irregular_panels_are_designed_for_the_most_loaded_rib()
    {
        var jf = JoistDesign.Run(Model(), R).Single();
        var free = jf.Panels.Where(x => x.Area is not null).OrderBy(x => x.C.X).ToList();
        Assert.Equal(2, free.Count);
        Assert.All(free, x => Assert.Contains(x.Warnings, w => w.Contains("gjatësi të ndryshme")));
        Assert.Equal(5700, free[0].Dirs[0].Ln, 0); Assert.Equal(4700, free[0].Dirs[1].Ln, 0);     // L
        Assert.InRange(free[1].Dirs[0].Ln, 5200, 5701); Assert.InRange(free[1].Dirs[1].Ln, 4300, 4750); // trapezi
        // asnjë skaj nuk është i lirë: çdo brinjë mbaron në tra
        Assert.All(jf.Panels.SelectMany(x => x.Dirs), d => Assert.DoesNotContain(JoistEnd.Free, d.Ends));
        // L-ja ka më pak brinjë se kutia e saj e plotë
        Assert.True(free[0].Dirs[0].Ribs < 5.7 / 0.625 && free[0].Dirs[1].Ribs < 5.7 / 0.625);
        Assert.InRange(free[0].Part01, 0.65, 0.80);
    }

    [Fact]
    public void Blocks_stay_inside_an_irregular_panel()
    {
        var p = Model(); var fl = PlanSheet.Floors(p, R).First(f => !f.Lowest);
        var d = PlanSheet.View(p, fl, 100, R);
        var blocks = d.Items.OfType<PLine>().Where(x => x.Layer == Layers.PlanBlock && x.Closed && x.Pts.Count == 4).ToList();
        Assert.True(blocks.Count > 40, $"{blocks.Count} blloqe");
        foreach (var b in blocks)
            foreach (var q in b.Pts.Select(v => v * 100))
                Assert.DoesNotContain(fl.Beams, x => Geo.Inside(x.Poly, q) && Geo.DistToPoly(x.Poly, q) > 5);
        // asnjë bllok te pjesa bosh e L-së ose jashtë traut të pjerrët
        Assert.DoesNotContain(blocks, b => { var c = Geo.Centroid(b.Pts) * 100; return c.X is > 3000 and < 6000 && c.Y > 7500 || c.Y > 10000 - (c.X - 6000) / 3 && c.X > 6000; });
    }

    /// <summary>Urimi: brinjët vazhdojnë deri te trau, blloqet te trau i pjerrët priten (trekëndësh, trapez) dhe nuk hiqen.</summary>
    [Fact]
    public void Blocks_are_cut_along_an_inclined_beam()
    {
        var p = Model(); var fl = PlanSheet.Floors(p, R).First(f => !f.Lowest); var obs = fl.Obstacles;
        var pn = PlanSheet.Panels(fl, obs).Single(q => PlanSheet.IsJoist(q.S.Kind) && q.Pole.X > 6000 && q.Pole.Y > 5000);
        var bl = PlanSheet.Blocks(pn, R, obs); double rib = R.JoistRib, blk = R.JoistBlock;
        P2 a = new(6000, 10000), b = new(12000, 8000), n = (b - a).Unit.Perp; double Gap(P2 q) => -(q - a).Dot(n) - 150;     // nga faqja e traut të pjerrët
        var cut = bl.List.Where(x => Math.Abs(Geo.Area(x)) < blk * blk - 1).ToList();
        var skew = cut.Where(x => x.Any(q => Math.Abs(Gap(q) - rib) < 2)).ToList();
        Assert.True(skew.Count >= 6, $"{skew.Count} të prera nga {cut.Count}"); Assert.Contains(skew, x => x.Count is 4 or 5);
        // ana paralele me brinjët: gjysmë blloku ose më shumë, përndryshe beton
        Assert.All(cut.Except(skew), x => { var z = Geo.BoundsOf(x); Assert.True(Math.Min(z.W, z.H) >= blk / 2 - 1, $"{z.W:0}×{z.H:0}"); });
        // brezi i plotë: sa brinja, i njëjtë përgjatë gjithë traut; asnjë bllok nuk futet te ai
        Assert.Equal(rib, bl.List.SelectMany(x => x).Min(Gap), 0);
        foreach (var x in skew) Assert.True(x.Count(q => Math.Abs(Gap(q) - rib) < 2) == 2, string.Join(" ", x.Select(q => $"{Gap(q):0}")));
        // brinjët mbeten: mes dy blloqeve ka gjithmonë 12.5 cm
        foreach (var x in bl.List) foreach (var y in bl.List) if (x != y) Assert.DoesNotContain(x, q => Geo.Inside(y, q) || Geo.DistToPoly(y, q) < rib - 1);
        // sipër trupit të blloqeve të plota nuk mbetet zonë e zbrazët: përgjatë traut mbulohet sa raporti bllok / hap
        int on = 0, all = 0; for (double t = 400; t < (b - a).Len - 400; t += 25) { all++; var q = a + (b - a).Unit * t - n * (150 + rib + 60); if (bl.List.Any(x => Geo.Inside(x, q))) on++; }
        Assert.InRange((double)on / all, 0.45, 0.80);
        // sasitë: ato të prera kanë rreshtin e vet
        Assert.Equal("50x50x25 cm", Schedule.QuantityBook.BlockSize(bl.List.First(x => !cut.Contains(x)), blk, 250)); Assert.StartsWith("të prera", Schedule.QuantityBook.BlockSize(cut[0], blk, 250));
    }

    [Fact]
    public void One_way_strips_run_to_the_inclined_beam()
    {
        var p = Model(); foreach (var (x0, y0, x1, y1) in new[] { (6000.0, 5000.0, 12000.0, 8000.0) })
            p.Elements.Add(new Element { Id = "SJ", Cat = Cat.Slab, Type = "TRAVETA NJËDREJTIMËSHE 30", B = 300, Joist = new JoistSpec { Dir = "y" },
                                         Outline = new() { new P3(x0, y0, 3000), new P3(x1, y0, 3000), new P3(x1, y1, 3000), new P3(x0, 10000, 3000) } });
        var fl = PlanSheet.Floors(p, R).First(f => !f.Lowest); var obs = fl.Obstacles;
        var pn = PlanSheet.Panels(fl, obs).Single(q => q.S.Id == "SJ"); var bl = PlanSheet.Blocks(pn, R, obs);
        P2 a = new(6000, 10000), n = (new P2(12000, 8000) - a).Unit.Perp;
        Assert.True(bl.List.Count >= 7, $"{bl.List.Count}");
        // çdo shirit: poshtë drejt, 12.5 cm nga trau; sipër i prerë sipas traut të pjerrët, brenda brezit 12.5 cm
        foreach (var g in bl.List.GroupBy(x => Math.Round(Geo.Centroid(x).X / 100)))
        {
            Assert.Equal(5150 + R.JoistRib, g.SelectMany(x => x).Min(q => q.Y), 0);
            var up = g.SelectMany(x => x).OrderByDescending(q => (q - a).Dot(n)).Take(2).ToList();
            Assert.All(up, q => Assert.Equal(150 + R.JoistRib, -(q - a).Dot(n), 0));
        }
    }

    [Fact]
    public void Monolithic_concrete_has_no_split_lines()
    {
        var p = Model(); var fl = PlanSheet.Floors(p, R).First(f => !f.Lowest);
        var d = PlanSheet.View(p, fl, 100, R);
        var edge = d.Items.OfType<PLine>().Where(x => x.Layer == Layers.PlanEdge).SelectMany(x => x.Pts.Zip(x.Pts.Skip(1), (a, b) => (A: a * 100, B: b * 100))).ToList();
        Assert.NotEmpty(edge);
        // asnjë vijë e plotë brenda një trau (larg faqeve)
        foreach (var (a, b) in edge)
        {
            var m = (a + b) / 2;
            Assert.DoesNotContain(fl.Beams, x => Geo.Inside(x.Poly, m) && Geo.DistToPoly(x.Poly, m) > 20);
        }
        // faqja e jashtme e trarit skajor shihet nga lart: vijë e plotë; faqja nga soleta: e ndërprerë
        Assert.Contains(edge, e => Math.Abs(e.A.Y + 150) < 2 && Math.Abs(e.B.Y + 150) < 2 && (e.B - e.A).Len > 4000);
        Assert.DoesNotContain(edge, e => Math.Abs(e.A.Y - 150) < 2 && Math.Abs(e.B.Y - 150) < 2 && e.A.X < 5800 && (e.B - e.A).Len > 1000);
    }

    [Fact]
    public void Slab_sheets_point_to_the_joist_sheet()
    {
        var p = Model(); var sheets = Pipeline.SlabSheets(p, R, new List<string>());
        // në çdo plan (X, Y, poshtë, sipër) shenja del te të katër panelet, sado plane të ketë fleta
        var tx = sheets.Select(s => s.Build(p.Info).Items.OfType<Text>().ToList()).ToList();
        Assert.Contains(tx, t => t.Any(x => x.S == "shih K-ST"));
        Assert.All(tx.Where(t => t.Any(x => x.S == "shih K-ST")), t => Assert.Equal(4 * t.Count(x => x.S.StartsWith("ARMIMI I SOLETËS") && x.S.Contains("DREJTIM") && x.H > 3), t.Count(x => x.S == "shih K-ST")));
    }

    /// <summary>Kati me traveta dhe një soletë të vogël: X dhe Y e një shtrese në një plan, me të njëjtat hekura; me 0 te rregulli planet dalin veç.</summary>
    [Fact]
    public void A_joist_floor_with_a_small_plate_draws_both_directions_in_one_plan()
    {
        var one = Pipeline.SlabSheets(Model(), new Urim(), new List<string>()); var two = Pipeline.SlabSheets(Model(), new Urim { SlabOnePlan = 0 }, new List<string>());
        static List<string> Titles(List<Sheet> s) => s.SelectMany(x => x.Content.Items.OfType<Text>()).Where(t => t.S.StartsWith("ARMIMI I SOLETËS")).Select(t => t.S).ToList();
        Assert.Equal(2, Titles(one).Count(t => t.EndsWith("DREJTIMET X DHE Y"))); Assert.Equal(2, Titles(one).Count);
        Assert.Equal(4, Titles(two).Count); Assert.DoesNotContain(Titles(two), t => t.Contains("DREJTIMET"));
        // asnjë pozicion nuk humbet: çdo etiketë "nØd/s L=" e planeve të ndara del edhe te plani i bashkuar
        static List<string> Marks(List<Sheet> s) => s.SelectMany(x => x.Content.Items.OfType<Text>()).Select(t => t.S).Where(t => t.Contains('Ø') && t.Contains(" L=")).OrderBy(t => t).ToList();
        Assert.NotEmpty(Marks(two)); Assert.Equal(Marks(two), Marks(one));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public void The_joist_label_follows_a_narrow_panel(double deg)
    {
        // brez 1 m i gjerë dhe 6 m i gjatë mes dy trarëve: "ST h=30" shkruhet përgjatë tij, jo tërthor
        var p = new VkProject { Source = "test" }; p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); double a = deg * Math.PI / 180; P3 At(double x, double y) => new(x * Math.Cos(a) - y * Math.Sin(a), x * Math.Sin(a) + y * Math.Cos(a), 3000);
        void Beam(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = id, Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = At(x0, y0), P2 = At(x1, y1) });
        Beam("B1", 0, 0, 0, 6000); Beam("B2", 1300, 0, 1300, 6000); Beam("B3", 0, 0, 1300, 0); Beam("B4", 0, 6000, 1300, 6000); Beam("B5", 1300, 0, 7000, 0); Beam("B6", 1300, 6000, 7000, 6000); Beam("B7", 7000, 0, 7000, 6000);
        p.Elements.Add(new Element { Id = "S1", Cat = Cat.Slab, Type = "ST 30 dy drejtime", B = 300, Outline = new() { At(0, 0), At(1300, 0), At(1300, 6000), At(0, 6000) } }); p.Elements.Add(new Element { Id = "S2", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = new() { At(1300, 0), At(7000, 0), At(7000, 6000), At(1300, 6000) } });
        var tx = Pipeline.SlabSheets(p, R, new List<string>()).SelectMany(s => s.Build(p.Info).Items.OfType<Text>()).Where(t => t.S.StartsWith("ST h=") || t.S == "shih K-ST").ToList(); Assert.NotEmpty(tx);
        double want = deg == 0 ? 90 : deg + 90 - 180; Assert.All(tx, t => Assert.Equal(want, t.Rot * 180 / Math.PI, 0));
    }

    /// <summary>Dy panele 6 × 5 m me trarë 30 cm rreth tyre, çdo soletë me konturin e vet që mbaron sa gap para faqes së trarëve.</summary>
    static VkProject TwoBays(double gap, double rot)
    {
        var p = new VkProject { Source = "test" }; p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); int id = 0;
        P3 At(double x, double y, double z = 3000) { var q = new P2(x, y).Rot(rot); return new P3(q.X, q.Y, z); }
        foreach (double x in new[] { 0.0, 6000, 12000 }) foreach (double y in new[] { 0.0, 5000 }) p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, B = 400, H = 400, Angle = rot, P1 = At(x, y, 0), P2 = At(x, y) });
        void B(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "T30x50", B = 300, H = 500, P1 = At(x0, y0), P2 = At(x1, y1) });
        foreach (double y in new[] { 0.0, 5000 }) { B(0, y, 6000, y); B(6000, y, 12000, y); }
        foreach (double x in new[] { 0.0, 6000, 12000 }) B(x, 0, x, 5000);
        foreach (double x in new[] { 0.0, 6000 })
        {
            double a = 150 + gap; p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = Vk.Core.Edit.SlabTypes.TypeOf(SlabKind.JoistCross, 300), B = 300, Outline = new() { At(x + a, a), At(x + 6000 - a, a), At(x + 6000 - a, 5000 - a), At(x + a, 5000 - a) } });
        }
        return p;
    }

    [Theory, InlineData(0), InlineData(0.37)]
    public void A_slab_drawn_a_little_short_of_the_beam_still_rests_on_it(double rot)
    {
        List<string> Ends(double gap)
        {
            var jf = Assert.Single(JoistDesign.Run(TwoBays(gap, rot), R)); Assert.Equal(2, jf.Panels.Count);
            return jf.Panels.OrderBy(q => q.C.X).SelectMany(q => q.Dirs.Select(d => $"{d.Ends[0]} {d.Ends[1]} {Math.Round(d.Ln / 10)} {Math.Round(d.T[0] / 10)} {Math.Round(d.T[1] / 10)} {d.MSup[0]:0.0} {d.MSup[1]:0.0}")).ToList();
        }
        var full = Ends(0); Assert.Equal(1, full.Count(t => t.StartsWith("Edge Cont"))); Assert.Equal(1, full.Count(t => t.StartsWith("Cont Edge")));
        foreach (double gap in new[] { 1.5, 2.5, 5, 30 }) Assert.Equal(full, Ends(gap));
        Assert.All(Ends(200), t => Assert.Contains("Free", t));       // 20 cm larg: vërtet pa mbështetje
    }
}
