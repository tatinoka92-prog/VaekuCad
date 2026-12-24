using System.Text.Json;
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
/// Dritarja e komponentëve (Urimi: lista majtas, fleta në mes, paneli djathtas; blloqet e fletës lëvizen me dorë; asgjë në
/// CAD pa DESIGN): pjesa pa AutoCAD – lista, fletët e një elementi, blloqet dhe zhvendosjet që ruhen.
/// </summary>
public class ComponentWindowTests
{
    static readonly Urim R = Urim.Default;

    static VkProject Detailed(VkProject p)
    {
        Pipeline.Detail(p, R, new List<string>());
        return p;
    }

    [Fact]
    public void Column_sheet_is_made_of_named_blocks_inside_the_drawing_area()
    {
        var p = Detailed(Demo.Build());
        var sh = Pipeline.ColumnSheets(p, R, new List<string>(), 1)[0];
        var boxes = sh.Content.BlockBoxes();
        foreach (var k in new[] { "pamja", "tabela", "permbledhje", "vendndodhja", "prerja1", "nyja N1" })
            Assert.True(boxes.ContainsKey(k), $"mungon blloku {k}: {string.Join(", ", boxes.Keys)}");
        var a = sh.Format.Area;
        Assert.All(boxes, kv => Assert.True(kv.Value.MinX >= a.MinX - 0.6 && kv.Value.MaxX <= a.MaxX + 0.6 &&
                                            kv.Value.MinY >= a.MinY - 0.6 && kv.Value.MaxY <= a.MaxY + 0.6, kv.Key));
        // emrat e nyjeve në pamje lëvizin bashkë me pamjen
        Assert.Contains(sh.Content.Items.OfType<Text>(), t => t.S == "N1" && t.Layer == Layers.Title && t.Blk == "pamja");
        // korniza dhe shiriti i titullit nuk janë blloqe
        Assert.All(sh.Build(p.Info).Items.Where(x => x.Blk is null), x => Assert.DoesNotContain(x, sh.Content.Items));
    }

    [Fact]
    public void Stirrup_sketches_are_separate_blocks_one_per_stirrup_type()
    {
        var p = Detailed(Demo.Build());
        foreach (var sh in Pipeline.ColumnSheets(p, R, new List<string>(), 1).Take(4))
        {
            var boxes = sh.Content.BlockBoxes();
            var stafa = boxes.Keys.Where(k => k.StartsWith("stafa")).ToList();
            Assert.NotEmpty(stafa);
            Assert.DoesNotContain(stafa, k => k.Contains('#'));               // asnjë skicë e përsëritur për katet
            // një skicë për çdo pozicion stafe të tabelës (jo për çdo kat / prerje)
            var g = Columns.Group(Columns.Stacks(p, R.For(p.Info))).First(x => x.Mark == sh.Key);
            var pos = g.Positions.Where(x => x.Role == BarRole.Stirrup).Select(x => $"stafa{x.Nr}").ToHashSet();
            Assert.True(stafa.ToHashSet().SetEquals(pos), $"{sh.Key}: {string.Join(",", stafa)} / {string.Join(",", pos)}");
            // skica nuk është pjesë e bllokut të prerjes: lëviz vetëm ajo
            var opt = new SheetOptions();
            var k0 = stafa[0];
            var pre = boxes.Where(b => b.Key.StartsWith("prerja")).ToDictionary(b => b.Key, b => b.Value);
            opt.MoveBuilt(sh, k0, 7, 3);
            var after = sh.Content.BlockBoxes();
            Assert.Equal(boxes[k0].MinX + 7, after[k0].MinX, 3);
            foreach (var kv in pre) Assert.Equal(kv.Value.MinX, after[kv.Key].MinX, 3);
        }
    }

    [Fact]
    public void Elevation_shows_the_wide_face_with_the_bars_of_that_face()
    {
        var p = Detailed(Demo.Build());
        var r = R.For(p.Info);
        var all = Columns.Stacks(p, r);
        int seen = 0;
        foreach (var g in Columns.Group(all).Where(x => x.Rep.Storeys.All(t => t.Sec.IsRect) && !x.Rep.Inclined
                                                         && x.Rep.Storeys.All(t => t.Col.Corbels.Count == 0)).Take(6))
        {
            var b = g.Rep.Storeys[0].Sec.Bounds;
            if (Math.Abs(b.W - b.H) < 1) continue;
            bool along = ColumnSheet.ViewAlongV(g.Rep);
            Assert.Equal(b.H > b.W, along);
            // shufrat vertikale të katit të parë në pamje = shufrat e faqes së gjerë në prerje
            var st = g.Rep.Storeys[0];
            var ms = st.Col.Rebar.Where(x => x.Role == BarRole.Long).ToList();
            var sec = ColumnSheet.Make(p, g, all, r, "K-K-99");
            var bars = sec.Content.Items.OfType<PLine>().Where(x => x.Blk == "pamja" && x.Layer == Layers.Bar).ToList();
            Assert.NotEmpty(bars);
            int faceBars = g.Rep.Storeys[0].Long.SelectMany(set => Enumerable.Range(0, set.Count).Select(k =>
            {
                var l = g.Rep.Local(set.Curve[0] + set.Offset(k));
                return Math.Round((along ? l.Y : l.X) / 5);
            })).Distinct().Count();
            var ns = ManualSpec.ParseLong(p.Chosen[ColumnDetailer.Kind + ":" + st.Col.Id]["gjatësor"], st.Sec.B, st.Sec.H);
            if (ns is not null) { Assert.Equal(along ? ns.Ny : ns.Nx, faceBars); seen++; }
        }
        Assert.True(seen > 0);
    }

    [Fact]
    public void Deleted_block_is_saved_left_out_at_design_and_comes_back_with_reset()
    {
        var p = Detailed(Demo.Build());
        var opt = new SheetOptions();
        var sh = Pipeline.ColumnSheets(p, R, new List<string>(), 1, opt)[0];
        string key = sh.Key;
        var stafa = sh.Content.BlockBoxes().Keys.First(k => k.StartsWith("stafa"));
        opt.HideBuilt(sh, stafa);
        Assert.False(sh.Content.BlockBoxes().ContainsKey(stafa));
        Assert.True(opt.HasEdits(key));
        var json = JsonSerializer.Serialize(opt, VkJson.Options);
        var back = JsonSerializer.Deserialize<SheetOptions>(json, VkJson.Options)!;
        Assert.Contains(stafa, back.HiddenFor(key.ToLowerInvariant())!);
        // ndërtimi i ri (Design) e lë jashtë; blloqet e tjera mbeten
        var again = Pipeline.ColumnSheets(p, R, new List<string>(), 1, back)[0];
        Assert.False(again.Content.BlockBoxes().ContainsKey(stafa));
        Assert.True(again.Content.BlockBoxes().ContainsKey("pamja"));
        Assert.DoesNotContain(again.Build(p.Info).Items, x => x.Blk == stafa);
        // "↺ vendet e pluginit" e kthen
        Assert.True(back.ClearMoves(key));
        Assert.False(back.HasEdits(key));
        Assert.True(Pipeline.ColumnSheets(p, R, new List<string>(), 1, back)[0].Content.BlockBoxes().ContainsKey(stafa));
    }

    [Fact]
    public void Every_sheet_knows_the_elements_it_draws_for_a_partial_design()
    {
        var p = Detailed(Demo.Build());
        var cols = Pipeline.ColumnSheets(p, R, new List<string>(), 1);
        var items = Components.List(p, R, Components.Columns);
        Assert.All(cols, s => Assert.Contains(s.Key, s.Owners));
        var pick = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { items[0].Mark.ToLowerInvariant() };
        Assert.Single(cols, s => s.OwnedBy(pick));
        var walls = Pipeline.WallSheets(p, R, new List<string>(), 1);
        var witems = new[] { Components.Walls, Components.Cores, Components.BasementWalls }.SelectMany(k => Components.List(p, R, k)).ToList();
        // çdo mur i listës ka të paktën një fletë; bazamenti fletën tip
        foreach (var it in witems.Where(i => i.Status != Status.NoRebar))
            Assert.Contains(walls, s => s.OwnedBy(new HashSet<string> { it.Owner }));
        // një mur i kafazit vizaton gjithë kafazin
        if (witems.FirstOrDefault(i => i.Group.StartsWith("KAFAZI")) is { } core)
        {
            var mine = walls.Where(s => s.OwnedBy(new HashSet<string> { core.Mark })).ToList();
            Assert.True(mine.Count >= 2);
            Assert.All(mine, s => Assert.Contains(core.Group, s.Owners));
        }
    }

    [Fact]
    public void Moved_block_shifts_exactly_and_is_kept_in_the_sheet_options()
    {
        var p = Detailed(Demo.Build());
        var before = Pipeline.ColumnSheets(p, R, new List<string>(), 1)[0];
        var opt = new SheetOptions();
        opt.MoveBlock("K1", "prerja1", 10, -5);
        opt.MoveBlock("k1", "PRERJA1", 2.5, 0);   // mblidhet, pa dallim shkronjash
        var json = JsonSerializer.Serialize(opt, VkJson.Options);
        var back = JsonSerializer.Deserialize<SheetOptions>(json, VkJson.Options)!;
        Assert.Equal(new[] { 12.5, -5.0 }, back.MovesFor("K1")!["prerja1"]);

        var after = Pipeline.ColumnSheets(p, R, new List<string>(), 1, back)[0];
        var b0 = before.Content.BlockBoxes();
        var b1 = after.Content.BlockBoxes();
        Assert.Equal(b0["prerja1"].MinX + 12.5, b1["prerja1"].MinX, 3);
        Assert.Equal(b0["prerja1"].MinY - 5, b1["prerja1"].MinY, 3);
        Assert.Equal(b0["pamja"].MinX, b1["pamja"].MinX, 3);
        // fletët e tjera nuk preken
        var o0 = Pipeline.ColumnSheets(p, R, new List<string>(), 1)[1].Content.BlockBoxes();
        var o1 = Pipeline.ColumnSheets(p, R, new List<string>(), 1, back)[1].Content.BlockBoxes();
        Assert.Equal(o0["prerja1"].MinX, o1["prerja1"].MinX, 3);

        // jashtë fushës: paralajmërim; kthimi në vendet e pluginit
        back.MoveBlock("K1", "tabela", 0, 900);
        var outside = Pipeline.ColumnSheets(p, R, new List<string>(), 1, back)[0];
        Assert.Contains(outside.Warnings, w => w.Contains("'tabela'") && w.Contains("jashtë"));
        Assert.True(back.ClearMoves("K1"));
        Assert.Null(back.MovesFor("K1"));
        // zhvendosja zero fshihet
        back.MoveBlock("K2", "pamja", 3, 0);
        back.MoveBlock("K2", "pamja", -3, 0);
        Assert.Null(back.MovesFor("K2"));
    }

    [Fact]
    public void Column_list_matches_the_sheets_and_one_column_sheet_matches_VKKOLONA()
    {
        var p = Detailed(Demo.Build());
        var log = new List<string>();
        var checks = Pipeline.Check(p, R, log);
        var items = Components.List(p, R, Components.Columns, checks);
        var sheets = Pipeline.ColumnSheets(p, R, log, 1);
        Assert.Equal(sheets.Select(s => s.Key), items.Where(i => i.Status != Status.NoRebar).Select(i => i.Mark));
        Assert.All(items, i => Assert.StartsWith("kolonë:", i.Ref));
        Assert.All(items, i => Assert.NotEqual("—", i.Verdict));

        var one = Components.Sheets(p, R, Components.Columns, items[1].ElementId, null, log);
        Assert.Single(one);
        Assert.Equal(sheets[1].Code, one[0].Code);
        Assert.Equal(sheets[1].Format.Name, one[0].Format.Name);
        Assert.Equal(sheets[1].Content.Items.Count, one[0].Content.Items.Count);
    }

    [Fact]
    public void Wall_list_has_every_wall_and_the_basement_and_gives_the_sheets_of_its_group()
    {
        var p = Detailed(Demo.Walls());
        var log = new List<string>();
        var checks = Pipeline.Check(p, R, log);
        // Urimi: "dritare për secilën": muret, kafazi dhe bazamenti ndahen, dhe asnjë mur nuk humbet
        var plain = Components.List(p, R, Components.Walls, checks);
        var items = Components.List(p, R, Components.Cores, checks);
        var base0 = Components.List(p, R, Components.BasementWalls, checks);
        Assert.All(items, i => Assert.StartsWith("KAFAZI", i.Group));
        Assert.DoesNotContain(plain, i => i.Group.StartsWith("KAFAZI") || i.Owner == Components.Basement);
        Assert.NotEmpty(base0);
        Assert.All(base0, i => Assert.Equal(Components.Basement, i.Owner));
        var pool = Vk.Core.Rules.PoolDesign.PoolWallIds(p);
        var got = plain.Concat(items).Concat(base0).SelectMany(i => i.Ids).ToHashSet();
        Assert.All(p.Of(Cat.Wall).Where(e => !pool.Contains(e.Id)), e => Assert.Contains(e.Id, got));
        var all = Pipeline.WallSheets(p, R, log, 1);
        var core = items.First(i => i.Group.StartsWith("KAFAZI"));
        var mine = Components.Sheets(p, R, Components.Cores, core.ElementId, null, log);
        Assert.NotEmpty(mine);
        Assert.All(mine, s => Assert.Contains(all, x => x.Title == s.Title));
        // fleta e pamjes së murit ka çelësin e markës së tij
        Assert.Contains(mine, s => s.Key == core.Mark);
        var bs = Components.Sheets(p, R, Components.BasementWalls, base0[0].ElementId, null, log);
        Assert.Equal(Components.BasementKey, Assert.Single(bs).Key);
        Assert.Contains("pamja", mine.First(s => s.Key == core.Mark).Content.BlockBoxes().Keys);
    }

    [Fact]
    public void Panel_change_is_shown_on_the_sheet_before_it_is_applied()
    {
        var p = Detailed(Demo.Build());
        var log = new List<string>();
        var item = Components.List(p, R, Components.Columns)[0];
        var s = RebarEditor.Open(p, R, item.Ref)!;
        Assert.NotNull(s);
        var v = s.Set("gjatësor", "12Ø22");
        Assert.Contains(v.Fields, f => f.Key == "gjatësor" && f.Manual);
        var live = Components.Sheets(s.Current, R, Components.Columns, item.ElementId, null, log)[0];
        Assert.Contains(live.Content.Items.OfType<Text>(), t => t.S.Contains("Ø22"));
        // projekti nuk preket pa "Ruaj"
        var orig = Components.Sheets(p, R, Components.Columns, item.ElementId, null, log)[0];
        Assert.DoesNotContain(orig.Content.Items.OfType<Text>(), t => t.S.Contains("Ø22"));
    }
}
