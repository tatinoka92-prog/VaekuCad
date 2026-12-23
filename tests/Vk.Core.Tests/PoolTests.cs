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
}
