using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Muret e bazamentit: nga cila anë shtyn dheu, ku mbështeten (soletë ose jo) dhe a e mban hekuri momentin në çdo kat. Numrat janë llogaritur me dorë.</summary>
public class WallEarthTests
{
    static int id;
    static List<P3> Rect(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
    static VkProject New(params double[] lv)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = $"L{i}", Elev = lv[i] }); return p;
    }
    static Element Wall(VkProject p, double ax, double ay, double bx, double by, double z0, double z1, double t, string type = "MUR")
    { var e = new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = type, B = t, H = z1 - z0, P1 = new P3(ax, ay, z0), P2 = new P3(bx, by, z0) }; p.Elements.Add(e); return e; }
    static void Col(VkProject p, double x, double y, double z0, double z1) => p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K", B = 500, H = 500, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1) });
    /// <summary>Kuti 12 × 12 m mbi radier 80 cm: mure perimetrale në <paramref name="walls"/> kate, trashësia sipas katit; soletat 20 cm nga kati <paramref name="slab0"/>.</summary>
    static VkProject Box(double[] lv, int walls, double[] t, int slab0 = 0, double x0 = 0, VkProject? into = null, string type = "MUR")
    {
        var p = into ?? New(lv); double x1 = x0 + 12000, e = into is null && x0 == 0 ? 1000 : 150;
        p.Elements.Add(new Element { Id = $"F{id++}", Cat = Cat.Foundation, Type = "Radier", B = 800, Outline = Rect(lv[0], x0 - e, -1000, x1 + e, 13000) });
        for (int f = 0; f + 1 < lv.Length; f++)
        {
            double h = t[Math.Min(f, t.Length - 1)], a = lv[f], b = lv[f + 1];
            if (f < walls) { Wall(p, x0, 0, x1, 0, a, b, h, type); Wall(p, x0, 12000, x1, 12000, a, b, h, type); Wall(p, x0, 0, x0, 12000, a, b, h, type); Wall(p, x1, 0, x1, 12000, a, b, h, type); }
            else foreach (var x in new[] { x0, x1 }) foreach (var y in new[] { 0.0, 12000 }) Col(p, x, y, a, b);
            Col(p, x0 + 6000, 6000, a, b);
            if (f >= slab0) p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë", B = 200, Outline = Rect(b, x0 - 150, -150, x1 + 150, 12150) });
        }
        return p;
    }
    static (Walls.Result Res, Urim R) Detail(VkProject p, Action<Urim>? mod = null) { var r0 = new Urim(); mod?.Invoke(r0); var r = r0.For(p.Info); Pipeline.Detail(p, r, new List<string>()); return (Walls.Build(p, r, pools: false), r); }
    static WallStack At(Walls.Result res, double x, double y) => res.Stacks.OrderBy(s => (s.Mid - new P2(x, y)).Len).First();
    static List<CheckLine> Lines(VkProject p, Urim r, WallStack s, int k = 0) { var ids = s.Storeys[k].Els.Select(e => e.Id).ToHashSet(); return Checker.Run(p, r).Where(c => c.Ids.Any(ids.Contains)).SelectMany(c => c.Lines).ToList(); }

    // ------------------------------------------------------------------ ana e dheut

    [Theory]
    [InlineData("asgjë")] [InlineData("kolonë")] [InlineData("mur")]
    public void Something_standing_outside_does_not_take_the_earth_off_the_basement_wall(string outside)
    {
        var p = Box(new[] { -4000.0, 0, 3000 }, 1, new[] { 300.0 });
        if (outside == "kolonë") Col(p, 17000, 6000, -4000, 0); if (outside == "mur") Wall(p, 16000, 0, 16000, 12000, -2800, 0, 250, "MUR MBAJTES");
        var (res, r) = Detail(p); var s = At(res, 12000, 6000);
        Assert.Equal(WallKind.Basement, s.Kind); Assert.NotEqual(0, s.Soil); Assert.True(s.N.X * s.Soil > 0);
        // H = 4 m, K0 = 0.5, γ = 19, q = 10, ΔP = 0.25·1.15·19·4.8 = 26.2 kPa: M = 96.0 kNm/m → 990 mm²/m nga dheu
        var pl = WallDetailer.Plan(p, res, s, r); Assert.Equal(96.0, pl.Basement!.MSupport, 0); Assert.True(Urim.Area(pl.DvOut) * 1000 / pl.Sv >= 985);
    }

    [Fact]
    public void Walls_between_two_basements_and_inner_walls_get_no_earth()
    {
        var lv = new[] { -4000.0, 0, 3000 }; var p = Box(lv, 1, new[] { 300.0 }); p.Elements.RemoveAll(e => e.Cat == Cat.Foundation); Box(lv, 1, new[] { 300.0 }, x0: 12400, into: p);
        p.Elements.Add(new Element { Id = "F0", Cat = Cat.Foundation, Type = "Radier", B = 800, Outline = Rect(-4000, -1000, -1000, 12150, 13000) });
        // kafaz i brendshëm dhe një mur i shkurtër pranë murit perimetral: pika të mureve të tjera vetëm në njërën anë të tij
        Wall(p, 3000, 7000, 5500, 7000, -4000, 3000, 250); Wall(p, 5500, 7000, 5500, 9500, -4000, 3000, 250); Wall(p, 8000, 9000, 10500, 9000, -4000, 3000, 250);
        var (res, _) = Detail(p); foreach (var (x, y) in new[] { (12000.0, 6000.0), (12400, 6000), (4250, 7000), (5500, 8250), (9250, 9000) }) Assert.Equal(0, At(res, x, y).Soil);
        foreach (var (x, y) in new[] { (0.0, 6000.0), (24400, 6000), (6000, 0), (18400, 0), (6000, 12000) }) { var s = At(res, x, y); Assert.Equal(WallKind.Basement, s.Kind); Assert.NotEqual(0, s.Soil); }
    }

    // ------------------------------------------------------------------ mbështetja dhe hekuri i katit

    static CheckLine Row(List<CheckLine> l, string start) => l.First(x => x.Name.StartsWith(start));

    [Fact]
    public void Basement_wall_without_a_slab_on_top_is_a_cantilever()
    {
        // H = 4 m, soleta e parë te +3.00: tërmeti 9.5·4³/6 + 0.3·5·4²/2 + 26.2·4²/2 = 101.3 + 12 + 209.8 = 323 kNm/m (me soletë te ±0.00: 96)
        var p = Box(new[] { -4000.0, 0, 3000 }, 1, new[] { 300.0 }, slab0: 1); var (res, r) = Detail(p); var s = At(res, 12000, 6000); var pl = WallDetailer.Plan(p, res, s, r);
        Assert.Equal(4000, pl.Basement!.Free, 0); Assert.InRange(pl.Basement.MSupport, 318, 328); Assert.InRange(pl.Basement.MSpan, 0, 1);
        Assert.True(Urim.Area(pl.DvOut) * 1000 / pl.Sv >= 3800); var row = Row(Lines(p, r, s), "Shtytja e dheut: vertikalet"); Assert.True(row.Ok, row.Value + " " + row.Limit); Assert.Contains("konsol 4.00 m", row.Limit);
        var sheets = Pipeline.WallSheets(p, r, new List<string>(), 1); Assert.Contains(sheets.SelectMany(x => x.Notes), x => x.Contains("punon konsol 4.0 m"));
        // detaji tip vizatohet pa soletë dhe ankerat e dy faqeve lexohen veç
        var words = sheets.SelectMany(x => x.Content.Items.OfType<Vk.Core.Drawing.Text>()).Select(x => x.S).ToList(); Assert.DoesNotContain(words, x => x.StartsWith("armimi i soletës")); Assert.Contains(words, x => x.StartsWith("ankera") && x.Contains("faqja nga dheu")); Assert.Contains(words, x => x.StartsWith("ankera") && x.Contains("faqja e brendshme"));
        Assert.All(sheets, x => Assert.Empty(SheetClashTests.Clashes(x.Content)));
        // i njëjti mur me soletë te ±0.00 nuk ndryshon
        var q = Box(new[] { -4000.0, 0, 3000 }, 1, new[] { 300.0 }); var (rq, r1) = Detail(q); var b = WallDetailer.Plan(q, rq, At(rq, 12000, 6000), r1).Basement!; Assert.Equal(0, b.Free); Assert.Equal(96.0, b.MSupport, 0);
    }

    [Fact]
    public void Weak_mesh_by_hand_on_a_basement_wall_is_red()
    {
        var p = Box(new[] { -4000.0, 0, 3000 }, 1, new[] { 300.0 }); var r = new Urim().For(p.Info);
        foreach (var s in Walls.Build(p, r, pools: false).Stacks) p.Manual.Set(WallDetailer.Kind, WallDetailer.Key(s), new Dictionary<string, string> { ["vertikale"] = "Ø10/20" });
        var (res, r1) = Detail(p); var row = Row(Lines(p, r1, At(res, 12000, 6000)), "Shtytja e dheut: vertikalet");
        Assert.False(row.Ok); Assert.Contains("nga dheu 39", row.Value);      // Ø10/20 = 393 < 985 mm²/m
    }

    [Fact]
    public void Every_buried_storey_is_checked_with_its_own_thickness()
    {
        // −6.50/−3.25/±0.00, muri 40 poshtë dhe 30 sipër: te soleta −3.25 momenti 75.6 kNm/m (i njëjti seksion) kërkon rreth 770 mm²/m në murin 30, jo 646
        var p = Box(new[] { -6500.0, -3250, 0, 3000 }, 2, new[] { 400.0, 300 }); var (res, r) = Detail(p); var s = At(res, 12000, 6000); var b = WallDetailer.Plan(p, res, s, r).Basement!;
        Assert.Equal(new[] { 400.0, 300 }, b.Parts.Select(x => x.T)); var up = b.PartAt(-3250)!; Assert.InRange(up.MSupport, 62, 82); var pl = WallDetailer.Plan(p, res, s, r);
        double d = 300 - pl.CoverOut - pl.Dl - pl.DvOut / 2.0; Assert.True(Urim.Area(pl.DvOut) * 1000 / pl.Sv >= up.MSupport * 1e6 / (0.95 * d * r.Fyd));
        for (int k = 0; k < 2; k++) { var l = Lines(p, r, s, k); Assert.True(Row(l, "Shtytja e dheut: vertikalet").Ok); Assert.True(Row(l, "Shtytja e dheut: prerja").Ok); }
    }

    [Fact]
    public void Wall_partly_above_ground_carries_the_earth_below_it()
    {
        // −3.00 → +1.60, toka ±0.00, soleta te +1.60: diafragma nuk ishte llogaritur fare për dheun
        var p = Box(new[] { -3000.0, 1600, 4600 }, 2, new[] { 250.0 }); p.Levels.Insert(1, new Level { Name = "Toka", Elev = 0 }); var (res, r) = Detail(p); var s = At(res, 12000, 6000);
        Assert.NotEqual(0, s.Soil); var row = Row(Lines(p, r, s), "Shtytja e dheut: vertikalet"); Assert.True(row.Ok, row.Value + " " + row.Limit);
        var pl = WallDetailer.Plan(p, res, s, r); Assert.True(pl.Basement!.MSupport > 35, $"{pl.Basement.MSupport:0.0}");
    }

    [Fact]
    public void Shear_is_taken_at_the_support_that_governs()
    {
        // −7.00/−4.50/±0.00, t = 35: prerjen e jep soleta −4.50 poshtë hapësirës 4.5 m, jo themeli
        var r = new Urim(); var b = WallDesign.Basement(350, new[] { -7000.0, -4500, 0 }, 0, r, 25, 50, 8, -7800);
        var (_, v) = (0, b.VEd); Assert.InRange(v, 160, 176);
    }

    // ------------------------------------------------------------------ trashësitë (EC8)

    static VkProject Tall(double t, double h, double? nu = null)
    {
        var lv = Enumerable.Range(0, 5).Select(i => i * h).ToArray(); var p = Box(lv, 4, new[] { t }); var r = new Urim().For(p.Info);
        if (nu is { } n) foreach (var s in Walls.Build(p, r, pools: false).Stacks) p.Manual.Set(WallDetailer.Kind, WallDetailer.Key(s), new Dictionary<string, string> { ["NEd"] = $"{n * s.Base.Length * t * r.Fck / 1.5 / 1000:0}" });
        return p;
    }

    [Theory]
    [InlineData(200, 6000, false, 290)]      // hs = 6.0 − 0.2 = 5.8 m → 29 cm
    [InlineData(300, 6000, true, 290)] [InlineData(150, 3000, true, 150)]
    public void Web_thickness_follows_the_clear_height(double t, double h, bool ok, double need)
    {
        var p = Tall(t, h); var (res, r) = Detail(p); var row = Row(Lines(p, r, At(res, 12000, 6000), 1), "Trashësia e murit"); Assert.Equal(ok, row.Ok); Assert.StartsWith($"≥ {need:0} mm", row.Limit);
    }

    [Fact]
    public void Boundary_thickness_is_asked_only_where_the_end_is_confined()
    {
        // νd ≤ 0.15: pa element skajor të ngujuar (5.4.3.4.2(12)), pa rresht
        var a = Tall(200, 6000, 0.10); var (ra, r) = Detail(a); Assert.DoesNotContain(Lines(a, r, At(ra, 12000, 6000)), x => x.Name.StartsWith("Trashësia e elementit skajor"));
        // νd = 0.30, mure të veçuara 7 m: zona e ngujuar del më e gjatë se max(2bw, 0.2lw) = 1.4 m, prandaj hs/10 = 60 cm për hs = 6 m; me 60 cm kalon
        foreach (var (t, ok) in new[] { (200.0, false), (600, true) })
        {
            var p = New(0, 6000, 12000); p.Elements.Add(new Element { Id = $"F{id++}", Cat = Cat.Foundation, Type = "Radier", B = 800, Outline = Rect(0, -2000, -2000, 9000, 6000) });
            for (int f = 0; f < 2; f++) { Wall(p, 0, 0, 7000, 0, f * 6000, f * 6000 + 6000, t); Wall(p, 0, 4000, 7000, 4000, f * 6000, f * 6000 + 6000, t); p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "Soletë", B = 200, Outline = Rect(f * 6000 + 6000, -500, -500, 7500, 4500) }); }
            var r0 = new Urim().For(p.Info); foreach (var s in Walls.Build(p, r0, pools: false).Stacks) p.Manual.Set(WallDetailer.Kind, WallDetailer.Key(s), new Dictionary<string, string> { ["NEd"] = $"{0.30 * 7000 * t * 20 / 1000:0}" });
            var (res, r1) = Detail(p); var row = Row(Lines(p, r1, At(res, 3500, 0)), "Trashësia e elementit skajor"); Assert.Equal(ok, row.Ok); Assert.StartsWith(ok ? "≥ " : "≥ 600 mm", row.Limit);
        }
    }

    // ------------------------------------------------------------------ arkitra

    [Theory]
    [InlineData(400, 3)]      // h = 90: As,min = 0.26·2.9/500·400·850 = 512 mm² → 3Ø16 (2Ø16 = 402)
    [InlineData(250, 2)]      // 320 mm² → 2Ø16
    public void Lintel_keeps_the_minimum_steel(double t, int bars)
    {
        var p = Box(new[] { 0.0, 3000, 6000 }, 2, new[] { t }); var w = p.Of(Cat.Wall).First(e => Math.Abs(e.P1.Y) < 1 && Math.Abs(e.P2.Y) < 1); w.Openings.Add(new Opening { Offset = 5000, Width = 1000, Sill = 0, Head = 2100 }); Detail(p);
        var l = w.Rebar.Where(b => b.Part == WallPart.Lintel && b.Dia == 16).ToList(); int bot = l.Where(b => b.Curve.Min(q => q.Z) < 2300).Sum(b => Math.Max(1, b.Count)), all = l.Sum(b => Math.Max(1, b.Count));
        Assert.Equal((bars, 2 * bars), (bot, all));
    }
}
