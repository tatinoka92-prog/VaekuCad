using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Paneli i kolonës te dritarja e komponentëve (mockup-i i Urimit): shufrat, forma e stafave, krehri me zonat, mbivendosja,
/// këmba/maja, shtrirja (katet me të njëjtin seksion, i gjithë tipi) dhe kontrolli live.
/// </summary>
public class ColumnPanelTests
{
    static readonly Urim R = Urim.Default;

    static VkProject Detailed()
    {
        var p = Demo.Build();
        Pipeline.Detail(p, R, new List<string>());
        return p;
    }

    static ComponentItem Rect(VkProject p) =>
        Components.List(p, R, Components.Columns).First(i => StoreyOf(p, i.ElementId).Sec.IsRect && StoreyOf(p, i.ElementId).Long.Count > 0);

    static Storey StoreyOf(VkProject p, string id) =>
        Columns.Stacks(p, R.For(p.Info)).SelectMany(s => s.Storeys).First(t => t.Col.Id == id);

    [Fact]
    public void Panel_has_storeys_bars_zones_lap_and_checks()
    {
        var p = Detailed();
        var item = Rect(p);
        var s = RebarEditor.Open(p, R, item.Ref)!;
        var c = s.View.Column;
        Assert.NotNull(c);
        Assert.Equal(item.Mark, c!.Mark);
        Assert.True(c.Storeys.Count >= 2);
        Assert.Single(c.Storeys, x => x.Selected);
        Assert.True(c.IsRect && c.Nb >= 2 && c.Nh >= 2 && c.Dia > 0);
        Assert.Equal(2 * c.Nb + 2 * c.Nh - 4, c.Count);
        Assert.Equal(c.Count * Urim.Area(c.Dia), c.As, 3);
        Assert.NotEmpty(c.Bars);
        Assert.NotEmpty(c.Hoops);
        Assert.NotEmpty(c.Ties);
        Assert.Single(c.Ties, t => t.Selected);
        // krehri: zonat me emra, njëra pas tjetrës
        Assert.True(c.Zones.Count >= 3);
        Assert.Contains(c.Zones, z => z.Name.StartsWith("Kritike poshtë") || z.Name.StartsWith("Mbivendosja"));
        Assert.Contains(c.Zones, z => z.Name == "Mesi");
        Assert.Contains(c.Zones, z => z.Name.StartsWith("Kritike lart") || z.Name == "Nyja");
        for (int i = 1; i < c.Zones.Count; i++) Assert.True(c.Zones[i].Z0 > c.Zones[i - 1].Z1);
        Assert.NotEmpty(c.Checks);
        Assert.NotEqual(Status.NoRebar, c.Verdict);
        // vlerat e pluginit për fushat e reja
        Assert.True(s.Auto.ContainsKey("hapi lart"));
        Assert.Equal(R.ColumnFoot, s.Auto["te themeli"]);
    }

    [Fact]
    public void Upper_storey_panel_has_lap_zone_and_lap_length()
    {
        var p = Detailed();
        var item = Rect(p);
        var s0 = RebarEditor.Open(p, R, item.Ref)!;
        var up = s0.View.Column!.Storeys[1];
        var s = RebarEditor.Open(p, R, $"{ColumnDetailer.Kind}:{up.ElementId}")!;
        var c = s.View.Column!;
        Assert.True(c.HasLap);
        Assert.True(c.LapLen > 0);
        Assert.True(c.LapAuto >= 40);
        Assert.Equal("Mbivendosja mbi soletë", c.Zones[0].Name);
        Assert.Equal("hapi mbivendosje", c.Zones[0].Field);
    }

    [Fact]
    public void Lap_and_top_spacing_and_lap_length_by_hand()
    {
        var p = Detailed();
        var item = Rect(p);
        var up = RebarEditor.Open(p, R, item.Ref)!.View.Column!.Storeys[1];
        var s = RebarEditor.Open(p, R, $"{ColumnDetailer.Kind}:{up.ElementId}")!;
        var v = s.Update(new Dictionary<string, string> { ["hapi mbivendosje"] = "7.5", ["hapi lart"] = "10", ["mbivendosja"] = "60Ø" });
        Assert.Contains(v.Fields, f => f.Key == "hapi mbivendosje" && f.Manual);
        var st = StoreyOf(s.Current, up.ElementId);
        Assert.Contains(st.Stirrups, x => x.Zone == "mbivendosja" && Math.Abs(x.Spacing - 75) < 0.1);
        Assert.All(st.Stirrups.Where(x => x.Zone is "kritike lart" or "nyja"), x => Assert.Equal(100, x.Spacing, 1));
        var c = v.Column!;
        Assert.Equal(60, c.LapDia);
        // mbivendosja e re: shufrat e katit poshtë hyjnë 60Ø mbi soletë
        var below = StoreyOf(s.Current, c.Storeys[0].ElementId);
        var d = below.Long.Max(x => x.Dia);
        double top = below.Long.SelectMany(x => x.Curve).Max(q => q.Z);
        Assert.True(top - st.Z0 >= 60 * d - 10, $"mbivendosja {top - st.Z0} < {60 * d}");
        // projekti nuk preket pa "Ruaj"; pas Commit ndryshimet ruhen dhe lexohen sërish
        Assert.Empty(p.Manual.Columns);
        s.Commit();
        var sp = Assert.Single(p.Manual.Columns);
        Assert.Equal(75, sp.SLap, 1);
        Assert.Equal(100, sp.STop, 1);
        Assert.Equal(60, sp.LapDia);
        var again = RebarEditor.Open(p, R, $"{ColumnDetailer.Kind}:{up.ElementId}")!;
        Assert.Equal("7.5", again.Values["hapi mbivendosje"]);
        Assert.Equal("60Ø", again.Values["mbivendosja"]);
    }

    [Fact]
    public void Tie_form_by_hand_changes_the_hoops()
    {
        var p = Detailed();
        var item = Rect(p);
        var s = RebarEditor.Open(p, R, item.Ref)!;
        int before = StoreyOf(s.Current, item.ElementId).Stirrups.Select(x => x.Curve.Count).Count();
        var v = s.Set("forma", "perimetri");
        var st = StoreyOf(s.Current, item.ElementId);
        var zones = st.Stirrups.Select(x => x.Zone).Distinct().Count();
        Assert.Equal(zones, st.Stirrups.Count);   // vetëm stafa e jashtme: një set për zonë
        Assert.True(before > st.Stirrups.Count);
        Assert.Single(v.Column!.Ties, t => t.Selected && t.Key == "perimetri");
        // perimetri vetëm nuk i mban shufrat e ndërmjetme → kontrolli e thotë
        Assert.Contains(v.Checks, l => !l.Ok);
    }

    [Fact]
    public void Straight_foot_and_straight_top_remove_the_legs()
    {
        var p = Detailed();
        var item = Rect(p);
        var s = RebarEditor.Open(p, R, item.Ref)!;
        var c0 = s.View.Column!;
        var first = StoreyOf(s.Current, item.ElementId);
        Assert.Contains(first.Long, x => x.Curve.Count >= 3);    // me këmbë
        s.Update(new Dictionary<string, string> { ["te themeli"] = "drejt" });
        first = StoreyOf(s.Current, item.ElementId);
        Assert.All(first.Long.Where(x => x.Curve[0].Z <= first.Z0), x => Assert.True(Math.Abs(x.Curve[1].X - x.Curve[0].X) < 1 && Math.Abs(x.Curve[1].Y - x.Curve[0].Y) < 1));
        var lastId = c0.Storeys[^1].ElementId;
        var s2 = RebarEditor.Open(p, R, $"{ColumnDetailer.Kind}:{lastId}")!;
        s2.Set("te maja", "drejt");
        var last = StoreyOf(s2.Current, lastId);
        Assert.All(last.Long, x => Assert.True(Math.Abs(x.Curve[^1].X - x.Curve[^2].X) < 1 && Math.Abs(x.Curve[^1].Y - x.Curve[^2].Y) < 1));
    }

    [Fact]
    public void Same_section_scope_and_whole_type_write_one_spec_per_level_and_all_axes()
    {
        var p = Detailed();
        var item = Rect(p);
        var s = RebarEditor.Open(p, R, item.Ref)!;
        Assert.True(s.SameLevels.Count >= 1);
        var vals = new Dictionary<string, string> { ["stafat"] = "Ø10/10/15", [EditSession.Scope] = EditSession.ColSame };
        if (s.TypeAxes.Count > 1) vals[EditSession.TypeKey] = EditSession.TypeAll + " " + s.TypeMark;
        s.Update(vals);
        s.Commit();
        Assert.Equal(s.SameLevels.Count, p.Manual.Columns.Count);
        Assert.Equal(s.SameLevels.OrderBy(x => x), p.Manual.Columns.Select(c => c.Level).OrderBy(x => x));
        foreach (var sp in p.Manual.Columns)
            Assert.Equal(s.TypeAxes.OrderBy(x => x), new[] { sp.Target }.Concat(sp.Locations).OrderBy(x => x));
        // kthimi i automatikut për një kolonë të tipit e heq vetëm atë aks
        if (s.TypeAxes.Count > 1)
        {
            var other = Columns.Stacks(p, R.For(p.Info)).First(x => GridRef.Label(p, x.At) == s.TypeAxes[^1]).Storeys[0].Col.Id;
            RebarEditor.Open(p, R, $"{ColumnDetailer.Kind}:{other}")!.Reset();
            Assert.All(p.Manual.Columns, sp => Assert.DoesNotContain(s.TypeAxes[^1], new[] { sp.Target }.Concat(sp.Locations)));
            Assert.NotEmpty(p.Manual.Columns);
        }
    }

    [Fact]
    public void Reserve_is_the_smallest_numeric_margin()
    {
        var lines = new[]
        {
            new CheckLine("As ≥ As,nev", "EC2", "2545 mm²", "≥ 1980 mm²", true, ""),
            new CheckLine("vd", "EC8", "0.08", "≤ 0.65", true, ""),
            new CheckLine("teksti", "", "po", "", true, ""),
        };
        Assert.Equal("29% (As)", ColumnPanel.Reserve(lines));
    }

    [Fact]
    public void Moving_a_built_block_shifts_it_in_place_and_keeps_the_move()
    {
        var p = Detailed();
        var sh = Pipeline.ColumnSheets(p, R, new List<string>(), 1)[0];
        var b0 = sh.Content.BlockBoxes()["prerja1"];
        var opt = new SheetOptions();
        opt.MoveBuilt(sh, "prerja1", 5, 2);
        var b1 = sh.Content.BlockBoxes()["prerja1"];
        Assert.Equal(b0.MinX + 5, b1.MinX, 3);
        Assert.Equal(b0.MinY + 2, b1.MinY, 3);
        Assert.Equal(new[] { 5.0, 2.0 }, opt.MovesFor(sh.Key)!["prerja1"]);
        // e njëjta si ndërtimi nga e para me zhvendosjen
        var re = Pipeline.ColumnSheets(p, R, new List<string>(), 1, opt)[0].Content.BlockBoxes()["prerja1"];
        Assert.Equal(re.MinX, b1.MinX, 3);
        Assert.Equal(re.MinY, b1.MinY, 3);
    }

    [Fact]
    public void Section_can_be_enlarged_in_the_plugin_and_goes_back_with_the_plugin_values()
    {
        var p = Detailed();
        var item = Rect(p);
        var st0 = StoreyOf(p, item.ElementId);
        double b0 = st0.Col.B, h0 = st0.Col.H;
        var s = RebarEditor.Open(p, R, item.Ref)!;
        Assert.True(s.View.Column!.CanResize);
        Assert.Equal($"{Num.Cm(b0)}x{Num.Cm(h0)}", s.Auto["seksioni"]);
        string big = $"{Num.Cm(b0 + 100)}x{Num.Cm(h0 + 50)}";
        var v = s.Update(new Dictionary<string, string> { ["seksioni"] = big });
        var c = v.Column!;
        Assert.Equal(b0 + 100, c.B, 0);
        Assert.Equal(h0 + 50, c.H, 0);
        Assert.Equal(b0, c.SrcB, 0);
        Assert.Contains("seksioni", s.Values.Keys);
        // ruajtja te projekti: përmasat e reja, origjinalet mbahen; "kthe" i rikthen
        s.ApplyTo(p);
        var st1 = StoreyOf(p, item.ElementId);
        Assert.Equal(b0 + 100, st1.Col.B, 0);
        Assert.Equal(b0, st1.Col.SrcB, 0);
        Assert.Contains(p.Manual.Columns, m => m.Section == big);
        p.Manual.Columns.Clear();
        Pipeline.Detail(p, R, new List<string>());
        Assert.Equal(b0, StoreyOf(p, item.ElementId).Col.B, 0);
    }

    [Fact]
    public void Stirrup_legs_per_direction_change_the_hoops()
    {
        var p = Detailed();
        var item = Components.List(p, R, Components.Columns).First(i =>
        {
            var st = StoreyOf(p, i.ElementId);
            return st.Sec.IsRect && st.Long.Count > 0 && p.Chosen.TryGetValue(ColumnDetailer.Kind + ":" + i.ElementId, out var ch)
                   && ManualSpec.ParseLong(ch["gjatësor"], st.Sec.B, st.Sec.H) is { Nx: >= 3, Ny: >= 3 };
        });
        var s = RebarEditor.Open(p, R, item.Ref)!;
        var c0 = s.View.Column!;
        Assert.True(c0.LegsB >= 2 && c0.LegsH >= 2);
        Assert.Contains(s.View.Fields, f => f.Key == "këmbë b" && f.Options.Contains(c0.Nb.ToString()));
        var v = s.Update(new Dictionary<string, string> { ["këmbë b"] = "2", ["këmbë h"] = "2" });
        Assert.Equal(2, v.Column!.LegsB);
        Assert.Equal(2, v.Column.LegsH);
        Assert.Single(v.Column.Hoops);                                       // vetëm stafa e jashtme
        Assert.Contains(v.Column.Checks, x => x.Name.Contains("mbajtur") && !x.Ok);   // shufrat e mesit pa stafë
        var v2 = s.Update(new Dictionary<string, string> { ["këmbë b"] = c0.Nb.ToString(), ["këmbë h"] = c0.Nh.ToString() });
        Assert.Equal(c0.Nb, v2.Column!.LegsB);
        Assert.Equal(c0.Nh, v2.Column.LegsH);
        Assert.True(v2.Column.Hoops.Count >= 2);
    }
}
