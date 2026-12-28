using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Pishinat: njohja (fundi + 4 mure), rastet A/B, minimumi kundër ngurtësimit, plasaritja EN 1992-3, nyjet dhe fleta K-PI.</summary>
public class PoolTests
{
    readonly ITestOutputHelper _o;
    public PoolTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    [Fact]
    public void Demo_pool_is_recognised_and_designed_for_water_tightness()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        var cases = PoolDesign.Run(p, R, log);
        foreach (var l in log) _o.WriteLine(l);
        var pc = Assert.Single(cases);
        _o.WriteLine($"{pc.Mark} Lx={pc.Lx:0} Ly={pc.Ly:0} tw={pc.Tw} hb={pc.Hb} H={pc.H:0} Hw={pc.Hw:0} proj={pc.Proj:0} susp={pc.Suspended} " +
                     $"MA={pc.MA:0.0} MB={pc.MB:0.0} VA={pc.VA:0.0} VB={pc.VB:0.0}/{pc.VRdc:0.0} AsMin={pc.AsMinWall:0}/{pc.AsMinBot:0} wk1={pc.Wk1:0.000} " +
                     $"wkR={pc.WkRestraint:0.000} wkW={pc.WkFlexW:0.000} wkE={pc.WkFlexE:0.000}");
        foreach (var b in pc.Bars) _o.WriteLine($"  ({b.Nr}) {b.Name}: {b.Count}Ø{b.Dia}/{b.Spacing} L={b.Length} [{b.Text}] {b.Note}");
        foreach (var c in pc.Checks) _o.WriteLine($"  {(c.Ok ? "✓" : "✗")} {c.Name}: {c.Value} ({c.Limit})");
        foreach (var w in pc.Warnings) _o.WriteLine("  ! " + w);

        // demo: 8.00 × 3.50 m, fundi −1.50, mure 25 deri në ±0.00, fundi 30
        Assert.Equal(8000, pc.Lx, 0);
        Assert.Equal(3500, pc.Ly, 0);
        Assert.Equal(250, pc.Tw);
        Assert.Equal(1500, pc.H, 0);
        Assert.Equal(4, pc.WallIds.Count);
        Assert.False(pc.Suspended);
        // vendos minimumi kundër ngurtësimit (≈ 725 mm²/m për h = 25 me C30/37), jo momenti
        Assert.True(pc.AsMinWall > pc.AsReqW && pc.AsMinWall > pc.AsReqE);
        Assert.True(pc.Area(pc.DiaH, pc.SH) >= pc.AsMinWall - 1);
        Assert.All(new[] { pc.SVW, pc.SVE, pc.SH, pc.SBB, pc.SBT }, s => Assert.True(s <= 150));
        Assert.True(pc.Wk1 > 0.15 && pc.Wk1 <= 0.20);
        Assert.False(pc.Fail, string.Join("; ", pc.Checks.Where(c => !c.Ok).Select(c => c.Name)));
        Assert.All(pc.Bars, b => Assert.True(Math.Abs(b.Length % 50) < 1e-6 && b.Length <= R.MaxBarLength && b.Count > 0, $"({b.Nr}) {b.Name} L={b.Length}"));
    }

    [Fact]
    public void Pool_walls_and_slab_leave_wall_and_slab_sheets_and_open_the_pool_editor()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var slab = p.Elements.Single(PoolDesign.IsPoolSlab);
        var walls = PoolDesign.WallsOf(p, slab);
        Assert.Equal(4, walls.Count);
        // muret e pishinës nuk armohen si mure (K-M), por mbeten në planet K-SP
        Assert.All(walls, w => Assert.DoesNotContain(w.Rebar, x => x.Origin == "auto"));
        var wres = Vk.Core.Analysis.Walls.Build(p, R, pools: false);
        Assert.DoesNotContain(wres.Stacks.SelectMany(s => s.Storeys).SelectMany(t => t.Els), e => walls.Any(w => w.Id == e.Id));
        var plans = Pipeline.PlanSheets(p, R, new List<string>());
        var items = plans.SelectMany(x => x.Build(new ProjectInfo()).Items).ToList();
        Assert.Contains(items, x => x.Ref == "pishinë:" + slab.Id);
        Assert.True(items.Count(x => x.Ref == "pishinë:" + slab.Id) >= 3, "muret dhe fundi hapin pishinën");
        // soletat: fundi nuk armohet dy herë, por shënohet
        var sd = SlabDesign.Run(p, R);
        Assert.DoesNotContain(sd.SelectMany(f => f.Panels), x => x.P.S.Id == slab.Id);
        Assert.Contains(sd.SelectMany(f => f.Notes), n => n.Contains("K-PI"));
        // kontrolli: një rresht "Pishina P1" që kalon; muret e saj nuk dalin si "pa armim"
        var all = Checker.Run(p, R);
        var c = Assert.Single(all, x => x.Mark.StartsWith("Pishina"));
        Assert.True(c.Lines.All(l => l.Ok), string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Name)));
        Assert.DoesNotContain(all, x => x.Cat == Cat.Wall && x.Ids.Any(id => walls.Any(w => w.Id == id)));

        // fleta K-PI: horizontale, e vogël, me shenjat e redaktorit dhe pa "/0"
        var sheets = Pipeline.PoolSheets(p, R, log);
        var sh = Assert.Single(sheets);
        Assert.Equal("K-PI-01", sh.Code);
        Assert.True(sh.Format.W >= sh.Format.H);
        Assert.Equal(Formats.A2H, sh.Format);
        var d = sh.Build(new ProjectInfo { Object = "PROVË" });
        Assert.DoesNotContain(d.Items.OfType<Text>(), t => t.S.Contains("/0 ") || t.S.EndsWith("/0"));

        // redaktori live: klikimi i një muri hap pishinën; horizontale më të rralla → plasaritja nuk kalon; ruaj → p.Manual; fshi → kthehet
        var s = RebarEditor.Open(p, R, "pishinë:" + slab.Id)!;
        Assert.NotNull(s);
        var v0 = s.View;
        _o.WriteLine($"{v0.Title} | {v0.Section} | {v0.Where}");
        foreach (var fl in v0.Fields) _o.WriteLine($"  {fl.Key} = {fl.Value} ({fl.Auto})");
        Assert.StartsWith("PISHINA", v0.Title);
        Assert.Contains(v0.Fields, x => x.Key == "horizontale" && x.Auto.StartsWith("Ø"));
        Assert.NotNull(v0.Preview);
        var v1 = s.Update(new Dictionary<string, string> { ["horizontale"] = "Ø12/25" });
        Assert.Contains(v1.Checks, x => !x.Ok);
        var v2 = s.Update(new Dictionary<string, string> { ["horizontale"] = "Ø14/15" });
        Assert.All(v2.Checks, x => Assert.True(x.Ok, x.Name));
        s.Commit();
        Assert.Contains(p.Manual.Edits, m => m.Kind == PoolDesign.Kind);
        var after = PoolDesign.Run(p, R).Single();
        Assert.Equal(14, after.DiaH); Assert.Equal(150, after.SH); Assert.True(after.Manual);
        var s2 = RebarEditor.Open(p, R, "pishinë:" + slab.Id)!;
        s2.Update(new Dictionary<string, string>());
        s2.Commit();
        Assert.False(PoolDesign.Run(p, R).Single().Manual);
    }

    [Fact]
    public void Deep_pool_with_groundwater_needs_thicker_walls_and_checks_uplift()
    {
        var p = Demo.Plans();
        // pishinë 2.4 m e thellë me ujë nëntokësor 1.0 m nën terren
        var slab = p.Elements.Single(PoolDesign.IsPoolSlab);
        foreach (var w in PoolDesign.WallsOf(p, slab)) { w.P1 = w.P1 with { Z = w.P1.Z - 900 }; w.P2 = w.P2 with { Z = w.P2.Z - 900 }; w.H += 900; }
        for (int i = 0; i < slab.Outline.Count; i++) slab.Outline[i] = slab.Outline[i] with { Z = slab.Outline[i].Z - 900 };
        var r = new Urim { WaterDepth = 1.0 };
        var pc = Assert.Single(PoolDesign.Run(p, r));
        _o.WriteLine($"H={pc.H:0} MA={pc.MA:0.0} MB={pc.MB:0.0} V={Math.Max(pc.VA, pc.VB):0.0}/{pc.VRdc:0.0} upl={pc.Upl:0}/{0.9 * pc.Stb:0} wk1={pc.Wk1:0.000}");
        foreach (var c in pc.Checks) _o.WriteLine($"  {(c.Ok ? "✓" : "✗")} {c.Name}: {c.Value} ({c.Limit})");
        Assert.Equal(2400, pc.H, 0);
        Assert.True(pc.MA > 30, "dheu + uji nëntokësor japin moment të madh");
        // hw = 25 < 30 cm për H = 2.4 m → kontrolli i trashësisë nuk kalon
        Assert.Contains(pc.Checks, c => c.Name.StartsWith("Trashësia e murit") && !c.Ok);
        // ngritja kontrollohet
        Assert.False(double.IsNaN(pc.Upl));
        Assert.Contains(pc.Checks, c => c.Name.StartsWith("Ngritja"));
        Assert.True(pc.Area(pc.DiaVE, pc.SVE) >= pc.AsReqE - 1);
    }

    // ------------------------------------------------------------------ pishina jo të zakonshme

    static VkProject Pool(double h, double lx, double ly, double[] t, string form = "rect", double z = 0, double slab = 300)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } }; int id = 0;
        foreach (var l in new[] { z - h, z, z + 3000 }) p.Levels.Add(new Level { Name = $"L{l:0}", Elev = l });
        void W(double a, double b, double c, double d, double b0) => p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR PISHINE", B = b0, H = h, P1 = new P3(a, b, z - h), P2 = new P3(c, d, z - h) });
        List<P3> O(params double[] q) => Enumerable.Range(0, q.Length / 2).Select(i => new P3(q[2 * i], q[2 * i + 1], z - h)).ToList();
        if (form == "L")
        {
            W(0, 0, 12000, 0, t[0]); W(12000, 0, 12000, 4000, t[0]); W(12000, 4000, 4000, 4000, t[0]); W(4000, 4000, 4000, 12000, t[0]); W(4000, 12000, 0, 12000, t[0]); W(0, 12000, 0, 0, t[0]);
            p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "Soletë pishine 30", B = slab, Outline = O(-150, -150, 12150, -150, 12150, 4150, 4150, 4150, 4150, 12150, -150, 12150) }); return p;
        }
        // t: majtas, djathtas, poshtë, sipër; akset sipas faqeve të ujit
        if (form != "3") W(-t[0] / 2, 0, -t[0] / 2, ly, t[0]);
        W(lx + t[1] / 2, 0, lx + t[1] / 2, ly, t[1]); W(0, -t[2] / 2, lx, -t[2] / 2, t[2]); W(0, ly + t[3] / 2, lx, ly + t[3] / 2, t[3]);
        p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "Soletë pishine 30", B = slab, Outline = O(-t[0], -t[2], lx + t[1], -t[2], lx + t[1], ly + t[3], -t[0], ly + t[3]) }); return p;
    }

    [Theory]
    [InlineData("L")] [InlineData("3")]
    public void Pool_that_is_not_a_closed_rectangle_shows_red_and_keeps_its_walls(string form)
    {
        var p = Pool(1500, 8000, 4000, new[] { 250.0, 250, 250, 250 }, form); var log = new List<string>(); Pipeline.Detail(p, R, new List<string>());
        Assert.Empty(PoolDesign.Run(p, R, log)); Assert.Empty(PoolDesign.PoolWallIds(p)); Assert.Contains(log, l => l.Contains("nuk projektohet për ujin"));
        var c = Assert.Single(Checker.Run(p, R), x => x.Mark.StartsWith("Pishina")); Assert.Equal(Status.Fail, c.Status); Assert.Equal(1 + p.Of(Cat.Wall).Count(), c.Ids.Count);
        Assert.All(p.Of(Cat.Wall), w => Assert.Contains(w.Rebar, x => x.Origin == "auto"));      // muret mbeten te muret, nuk zhduken
    }

    [Fact]
    public void Each_pool_wall_gets_bars_for_its_own_thickness()
    {
        // muret e shkurtra 20 dhe 25, të gjatat 35, H = 3.0: momenti 85.4 (dheu) dhe 64.2 (uji) kNm/m vendoset nga d e murit 20
        var p = Pool(3000, 8000, 4000, new[] { 200.0, 250, 350, 350 }, slab: 350); var pc = Assert.Single(PoolDesign.Run(p, R));
        Assert.Equal((8000.0, 4000.0), (Math.Round(pc.Lx), Math.Round(pc.Ly))); Assert.Equal(new[] { 200.0, 250, 350, 350 }, pc.T); Assert.InRange(pc.MA, 83, 88); Assert.InRange(pc.MB, 62, 67);
        double d = 200 - pc.CE - 21; Assert.Equal(pc.MA * 1e6 / (0.9 * d * R.Fyd), pc.AsReqE, 0);
        foreach (double t in new[] { 200.0, 250, 350 })
        {
            var v = pc.Bars.Single(b => b.Name.StartsWith("vertikale faqja e dheut") && b.Name.EndsWith($"muri {Num.Cm(t)}")); Assert.Equal(-t + pc.CE + pc.DiaH + pc.DiaVE / 2, v.Path[^1].X, 1);
            var u = pc.Bars.Single(b => b.Name.StartsWith("U horizontale") && b.Name.EndsWith($"muri {Num.Cm(t)}")); Assert.Equal(t - pc.CW - pc.CE - pc.DiaH, u.Path[2].Y, 1);
        }
        Assert.Contains(pc.Checks, c => !c.Ok && c.Name.StartsWith("Trashësia e murit")); Assert.All(pc.Bars, b => Assert.True(b.Length <= R.MaxBarLength, b.Name));
        var sh = Pipeline.PoolSheets(p, R, new List<string>()).Single(); Assert.Contains(sh.Notes, x => x.Contains("nuk kanë të njëjtën trashësi")); Assert.Contains(sh.Content.Items.OfType<Text>(), x => x.S.Contains("djathtas")); Assert.Empty(SheetClashTests.Clashes(sh.Content));
        // në 3D çdo shufër mbetet brenda betonit dhe pesha është ajo e tabelës
        var (bars, _, _) = Bars3D.Of(p, R, PoolDesign.Kind, "S")!.Value; Assert.All(bars, b => Assert.All(new[] { b.A, b.B }, q => Assert.True(q.X > -200 + 20 && q.X < 8250 - 20 && q.Y > -350 + 20 && q.Y < 4350 - 20, $"{q.X:0},{q.Y:0},{q.Z:0}")));
        Assert.Equal(1, bars.Sum(b => (b.B - b.A).Len / 1000 * Urim.KgPerM(b.Dia)) / pc.Weight, 1);
        Assert.NotNull(RebarEditor.Open(p, R, "pishinë:S"));
    }

    [Theory]
    [InlineData(0)] [InlineData(-300)]
    public void Pool_on_columns_is_suspended_and_its_bottom_is_not_green(double top)
    {
        // kolonat mbarojnë te kuota e fundit (si i vendos modeli) ose te faqja e poshtme e tij
        var p = Pool(1500, 10000, 7000, new[] { 250.0, 250, 250, 250 }, z: 6000); p.Levels.Insert(0, new Level { Name = "0", Elev = 0 }); int k = 0;
        foreach (var x in new[] { 1000.0, 9000 }) foreach (var y in new[] { 1000.0, 6000 }) p.Elements.Add(new Element { Id = $"K{k++}", Cat = Cat.Column, Type = "K", B = 500, H = 500, P1 = new P3(x, y, 0), P2 = new P3(x, y, 4500 + top) });
        var pc = Assert.Single(PoolDesign.Run(p, R)); Assert.True(pc.Suspended); Assert.Equal(0, pc.MA); Assert.Contains(pc.Checks, c => !c.Ok && c.Name.StartsWith("Fundi i varur"));
        // rrjetat e fundit nga llogaria e vetë inxhinierit e mbyllin rreshtin
        p.Manual.Set(PoolDesign.Kind, "S", new Dictionary<string, string> { ["fundi poshtë"] = "Ø16/12.5", ["fundi sipër"] = "Ø16/12.5" }); Assert.DoesNotContain(PoolDesign.Run(p, R).Single().Checks, c => !c.Ok && c.Name.StartsWith("Fundi i varur"));
    }

    [Fact]
    public void Long_pool_bars_are_cut_into_pieces_that_fit()
    {
        // 25 × 10 m: shufra e sipërme 25.7 m = 3 copa rreth 9.05 m, jo 3 shufra të plota
        var p = Pool(1500, 25000, 10000, new[] { 250.0, 250, 250, 250 }); var pc = Assert.Single(PoolDesign.Run(p, R)); Assert.All(pc.Bars, b => Assert.True(b.Length <= R.MaxBarLength && b.Length % 50 == 0, $"{b.Name} {b.Length}"));
        var ends = pc.Bars.Single(b => b.Name == "fundi sipër X"); var mid = pc.Bars.Single(b => b.Name == "fundi sipër X – copa e mesit"); Assert.Equal(3, ends.Path.Count); Assert.Equal(2, mid.Path.Count); Assert.Equal(ends.Count, 2 * mid.Count); Assert.InRange(ends.Length, 8800, 9300);
        double lap = R.Lap(ends.Dia); Assert.InRange(2 * ends.Length + mid.Length - 2 * Num.Up(lap, 50), 26300, 26500);      // 25.35 m + dy këmbët nga 48 cm
        Assert.All(Pipeline.PoolSheets(p, R, new List<string>()), s => Assert.Empty(SheetClashTests.Clashes(s.Content)));
    }
}
