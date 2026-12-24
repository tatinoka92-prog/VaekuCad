using System.Text;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Një dritare për çdo komponent (Urimi: "dritare për secilën nga këto"): lista, paneli dhe fletët si te eksporti.</summary>
public class ComponentKindsTests
{
    static readonly Urim R = new();

    static VkProject Demo0(string name)
    {
        var m = typeof(Demo).GetMethod(name)!;
        return (VkProject)m.Invoke(null, m.GetParameters().Select(q => q.DefaultValue).ToArray())!;
    }

    static (VkProject P, List<ElementCheck> Checks) Detailed(string name)
    {
        var p = Demo0(name);
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        return (p, Pipeline.Check(p, R, log));
    }

    static string Text(Sheet s) => s.Title + s.Format.Name + string.Join(";", s.Content.Items.Select(i =>
        i is PLine l ? string.Join(",", l.Pts.Select(z => $"{Num.F(z.X, "0.000")} {Num.F(z.Y, "0.000")}")) : i is Hatch ? "h" : i.ToString()));

    [Theory]
    [InlineData("Plans")]
    [InlineData("Walls")]
    [InlineData("Piles")]
    [InlineData("Footings")]
    [InlineData("Joists")]
    [InlineData("StairTypes")]
    public void Every_window_shows_the_exported_sheets_and_opens_a_panel_for_every_row(string demo)
    {
        var (p, checks) = Detailed(demo);
        var log = new List<string>();
        int seen = 0;
        foreach (var k in ComponentKinds.All)
        {
            var items = Components.List(p, R, k.Key, checks);
            Assert.True(k.Has(p) == items.Count > 0, $"{k.Key}: skeda {(k.Has(p) ? "e hapur" : "gri")}, lista {items.Count}");
            if (items.Count == 0) continue;
            seen++;
            Assert.Equal(items.Count, items.Select(i => i.RowKey).Distinct().Count());
            var all = k.Sheets.SelectMany(x => x.Build(p, R, SheetOptions.Auto, log)).ToList();
            var codes = Components.Codes(p, R, k.Key, SheetOptions.Auto);
            // një rresht për çdo pronar mjafton: rreshtat e një kati kanë të njëjtat fletë (dhe jo më shumë se 6 për çdo dritare)
            foreach (var it in items.GroupBy(i => (i.Owner, i.SheetType)).Select(g => g.First()).Take(6))
            {
                if (it.Ref.Length > 0) Assert.True(RebarEditor.Open(p, R, it.Ref) is not null, $"{k.Key} {it.Mark}: pa panel ({it.Ref})");
                if (it.Status == Status.NoRebar) continue;
                var mine = Components.Sheets(p, R, k.Key, it.ElementId, null, log, codes);
                Assert.True(mine.Count > 0, $"{k.Key} {it.Mark}: pa fletë");
                foreach (var s in mine)
                {
                    var x = all.FirstOrDefault(a => a.Key == s.Key && a.Title == s.Title);
                    Assert.True(x is not null, $"{k.Key} {it.Mark}: {s.Code} {s.Title} nuk del te eksporti");
                    Assert.Equal(x!.Code, s.Code);
                    Assert.True(Text(x) == Text(s), $"{k.Key} {it.Mark}: {s.Code} ndryshe nga eksporti");
                    Assert.True(s.OwnedBy(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { it.Owner }), $"{s.Code} jo e {it.Owner}");
                    Assert.NotEmpty(ComponentKinds.Scales(it, s));
                }
            }
        }
        Assert.True(seen >= 3);
    }

    [Theory]
    [InlineData("Plans", "soletat", "K-S", 75)]
    [InlineData("Plans", "themeli", "K-TH", 75)]
    [InlineData("Piles", "themeli", "K-TH", 25)]
    [InlineData("Plans", "traret", "K-B", 25)]
    [InlineData("Plans", "rampa", "K-RA", 25)]
    [InlineData("Plans", "pishina", "K-PI", 20)]
    [InlineData("StairTypes", "shkallet", "K-SH", 20)]
    [InlineData("Walls", "bazamenti", "K-M", 75)]
    [InlineData("Walls", "kafazi", "K-M", 75)]
    public void Manual_view_scale_and_format_reach_the_sheet_of_every_component(string demo, string kind, string type, int scale)
    {
        var (p, checks) = Detailed(demo);
        var it = Components.List(p, R, kind, checks).First(i => i.SheetType == type && RebarEditor.Parse(i.Ref)?.Kind is not (CapDesign.Kind or Footings.Kind));
        var log = new List<string>();
        // kafazi: fleta e parë ka vetëm prerjet në plan (1:25); shkalla e pamjes vlen te fletët e mureve të tij
        bool View(Sheet s) => s.OptKey is null && ComponentKinds.Scales(it, s).Any(x => x.Slot == ScaleSlot.View);
        var auto = Components.Sheets(p, R, kind, it.ElementId, null, log).First(View);
        var opt = new SheetOptions();
        Assert.Null(opt.Set(it.SheetKey, "Auto", scale, 0));
        var one = Components.Sheets(p, R, kind, it.ElementId, opt, log).First(View);
        Assert.Contains($"1:{scale}", one.Scales);
        Assert.NotEqual(Text(auto), Text(one));
        Assert.Null(opt.Set(it.SheetKey, "A0", 0, 0));
        Assert.Equal("A0", Components.Sheets(p, R, kind, it.ElementId, opt, log).First(View).Format.Name);
    }

    [Fact]
    public void A_joist_type_is_edited_alone_even_when_its_panels_share_one_slab()
    {
        var (p, checks) = Detailed("Joists");
        var rows = Components.List(p, R, Components.Slabs, checks).Where(i => i.SheetType == "K-ST").ToList();
        // dy tipe në të njëjtën soletë
        var g = rows.GroupBy(i => i.ElementId).First(x => x.Count() > 1).ToList();
        var a = g[0]; var b = g[1];
        var before = b.Bars;
        var s = RebarEditor.Open(p, R, a.Ref, type: true)!;
        Assert.Contains($" {a.Mark} ", s.View.Title);
        Assert.StartsWith("i gjithë tipi", s.View.Fields.First(f => f.Key == EditSession.Scope).Value);
        s.Update(new Dictionary<string, string> { ["poshtë"] = "2Ø14" });
        Assert.Equal("2Ø14", s.View.Fields.First(f => f.Key == "poshtë").Value);
        s.ApplyTo(p, new List<string>());
        var now = Components.List(p, R, Components.Slabs, Pipeline.Check(p, R, new List<string>())).Where(i => i.SheetType == "K-ST").ToList();
        Assert.Equal(rows.Count, now.Count);   // tipi ndryshoi i gjithi: nuk u nda dhe nuk u shtua fletë
        Assert.Contains("poshtë 2Ø14", now.First(i => i.Mark == a.Mark).Bars);
        Assert.True(now.First(i => i.Mark == a.Mark).Manual);
        Assert.Equal(before, now.First(i => i.Mark == b.Mark).Bars);
        Assert.False(now.First(i => i.Mark == b.Mark).Manual);
        // kthimi te automatiku
        var s2 = RebarEditor.Open(p, R, now.First(i => i.Mark == a.Mark).Ref, type: true)!;
        s2.Update(new Dictionary<string, string>());
        s2.ApplyTo(p, new List<string>());
        Assert.All(Components.List(p, R, Components.Slabs), i => Assert.False(i.Manual));
    }

    [Fact]
    public void A_change_in_the_beams_window_applies_to_the_whole_type()
    {
        var (p, checks) = Detailed("Plans");
        var it = Components.List(p, R, Components.Beams, checks).First(i => i.Copies > 1);
        var s = RebarEditor.Open(p, R, it.Ref, type: true)!;
        s.Update(new Dictionary<string, string> { ["stafat"] = "Ø10/10/15" });
        s.ApplyTo(p, new List<string>());
        var now = Components.List(p, R, Components.Beams, Pipeline.Check(p, R, new List<string>())).First(i => i.Ids.Contains(it.ElementId));
        Assert.Equal(it.Copies, now.Copies);
        Assert.Contains("Ø10/10/15", now.Bars);
    }

    [Fact]
    public void Every_element_opens_in_the_window_that_lists_it()
    {
        foreach (var demo in new[] { "Plans", "Walls", "Piles", "Footings" })
        {
            var (p, checks) = Detailed(demo);
            var lists = ComponentKinds.All.ToDictionary(k => k.Key, k => Components.List(p, R, k.Key, checks));
            foreach (var e in p.Elements)
            {
                if (ComponentKinds.For(p, R, e) is not { } k) continue;
                Assert.True(k.Has(p), $"{demo} {e.Id}: skeda {k.Key} është gri");
                if (e.Cat is Cat.Slab && PlanSheet.KindOf(e) is not (SlabKind.Solid or SlabKind.Other or SlabKind.Raft or SlabKind.Pit)) continue;
                Assert.True(lists[k.Key].Any(i => i.Ids.Contains(e.Id)), $"{demo} {e.Cat} {e.Id} {e.Mark} {e.Type}: nuk është te lista {k.Key}");
            }
        }
    }

    [Fact]
    public void Three_d_has_concrete_for_every_component_and_bars_for_the_designed_ones()
    {
        var (p, checks) = Detailed("Plans");
        foreach (var k in ComponentKinds.All.Where(k => k.Has(p)))
        {
            var it = Components.List(p, R, k.Key, checks)[0];
            var (bars, solids) = Components.Model3D(p, R, it, it.ElementId);
            Assert.True(solids.Count > 0, $"{k.Key}: 3D pa beton");
            Assert.Contains(solids, s => s.Here);
            if (k.Key is not "plani") Assert.True(bars.Count > 0, $"{k.Key}: 3D pa hekur");
        }
    }

    /// <summary>Hekuri në 3D është ai i tabelës së fletës: pesha për çdo element del njësoj (pa grepat, mbivendosjet dhe rrumbullakimet).</summary>
    [Theory, InlineData("Footings"), InlineData("Piles"), InlineData("GroundBeams"), InlineData("Walls"), InlineData("StairTypes"), InlineData("Plans"), InlineData("Joists")]
    public void Three_d_bars_weigh_as_the_steel_table(string demo)
    {
        var p = Demo0(demo); Pipeline.Detail(p, R, new List<string>());
        var r = R.For(p.Info); var bad = new List<string>(); int n = 0;
        double Kg(string kind, string id, string part = "") => Bars3D.Of(p, R, kind, id, part)!.Value.Bars.Sum(b => (b.B - b.A).Len / 1000 * Urim.KgPerM(b.Dia));
        void Same(string what, double d, double t, double lo = 0.92, double hi = 1.05) { n++; if (d < lo * t || d > hi * t) bad.Add($"{what}: 3D {d:0} kg, tabela {t:0} kg"); }
        double Sum(IEnumerable<PitBar> bars) => bars.Sum(b => b.Weight);
        var (pads, strips) = Footings.Run(p, r);
        foreach (var f in pads) Same(f.Mark, Kg(Footings.Kind, f.Ids[0]), Sum(f.Bars));
        foreach (var f in strips) Same(f.Mark, Kg(Footings.Kind, f.Ids[0]), Sum(f.Bars) * f.Lu / f.Length);
        var (piles, caps) = PileDesign.Run(p, r);
        foreach (var f in caps) Same(f.Mark, Kg(CapDesign.Kind, f.Ids[0]), Sum(f.Bars));
        foreach (var f in piles) Same(f.Mark, Kg(PileDesign.Kind, f.Ids[0]), Sum(f.Bars));
        foreach (var f in PitDesign.Run(p, r)) Same(f.Mark, Kg(PitDesign.Kind, f.Id), Sum(f.Bars));
        foreach (var f in StairDesign.Run(p, r)) Same(f.Title, Kg(StairDesign.Kind, f.Ids[0]), Sum(f.Bars));
        foreach (var f in RampDesign.Run(p, r)) Same(f.Mark, Kg(RampDesign.Kind, f.Ids[0]), Sum(f.Bars));
        foreach (var f in PoolDesign.Run(p, r)) Same(f.Mark, Kg(PoolDesign.Kind, f.Id), Sum(f.Bars));
        // travetat: hekuri sipër mbi tra u përket dy paneleve, te tabela numërohet një herë
        foreach (var f in JoistDesign.Run(p, r)) Same(f.Name, f.Panels.Sum(q => Kg(JoistDesign.Kind, q.S.Id, q.Part)), Sum(f.Bars), 0.92, 1.2);
        Assert.True(n > 0 && bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>Shkalla në 3D dhe IFC: n ngritës, n − 1 shkelës; shufrat kryesore të krahut qëndrojnë brenda betonit.</summary>
    [Theory, InlineData("StairTypes"), InlineData("Plans")]
    public void Stair_bars_lie_inside_the_concrete_of_the_flight(string demo)
    {
        var p = Demo0(demo); Pipeline.Detail(p, R, new List<string>());
        var solids = Solids.Of(p, R).ToDictionary(s => s.E.Id); int n = 0;
        foreach (var fd in StairDesign.Run(p, R).SelectMany(c => c.Flights).Where(f => f.F.Form == Vk.Core.Analysis.StairForm.Monolit))
        {
            var f = fd.F; var s = Assert.Single(solids[f.Id].Parts); var poly = s.Outer;
            Assert.Equal(f.Lh, poly.Where(q => q.Y > 0).Where(q => Math.Abs(q.Y - (f.N - 1) * f.R) < 1).Max(q => q.X), 1);   // shkelësi i fundit mbaron te pushimi
            var path = fd.Bars[0].Path;
            for (int i = 1; i < path.Count; i++)
                for (int k = 0; k <= 20; k++)
                {
                    var q = path[i - 1] + (path[i] - path[i - 1]) * (k / 20.0);
                    if (q.X < 50 || q.X > f.Lh - 50 || (!f.Lower.Landing && q.Y < 30)) continue;   // poshtë zeros: brenda pllakës ku nis krahu
                    Assert.True(Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) > 15, $"{demo} {f.Id}: shufra jashtë betonit te s = {q.X:0}, z = {q.Y:0}"); n++;
                }
        }
        Assert.True(n > 0);
    }

    [Fact]
    public void Slab_checks_come_from_the_design_and_follow_the_manual_change()
    {
        var (p, checks) = Detailed("Plans");
        var it = Components.List(p, R, Components.Slabs, checks).First(i => i.Section.StartsWith("h=20"));
        Assert.Equal(Status.Ok, it.Status);
        Assert.Contains("poshtë X", it.Bars);
        var s = RebarEditor.Open(p, R, it.Ref)!;
        var f = s.View.Fields.First(x => x.Key.StartsWith("poshtë X"));
        s.Update(new Dictionary<string, string>(s.Values) { [f.Key] = "Ø8/25" });
        Assert.Contains(s.View.Checks, c => !c.Ok);
        var log = new List<string>();
        var ids = s.ApplyTo(p, log);
        var now = Checker.Run(p, R, Cat.Slab, ids);
        Assert.Contains(now, c => c.Status == Status.Fail && c.Ids.Any(it.Ids.Contains));
    }
}
