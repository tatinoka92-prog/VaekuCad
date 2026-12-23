using System.Text.Json;
using Vk.Core;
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
        var items = Components.List(p, R, Components.Walls, Pipeline.Check(p, R, log));
        Assert.Contains(items, i => i.Group.StartsWith("KAFAZI"));
        Assert.Contains(items, i => i.Mark == Components.Basement);
        var all = Pipeline.WallSheets(p, R, log, 1);
        var core = items.First(i => i.Group.StartsWith("KAFAZI"));
        var mine = Components.Sheets(p, R, Components.Walls, core.ElementId, null, log);
        Assert.NotEmpty(mine);
        Assert.All(mine, s => Assert.Contains(all, x => x.Title == s.Title));
        // fleta e pamjes së murit ka çelësin e markës së tij
        Assert.Contains(mine, s => s.Key == core.Mark);
        var bs = Components.Sheets(p, R, Components.Walls, items.First(i => i.Mark == Components.Basement).ElementId, null, log);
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
