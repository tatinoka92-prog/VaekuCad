using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Align i blloqeve të zgjedhura (kërkesa e Urimit): vertikalisht, horizontalisht dhe të dyja bashkë. I zgjedhuri i pari mbetet në
/// vend, prerjet rreshtohen sipas mesit të betonit dhe asnjë bllok nuk bie mbi tjetrin.
/// </summary>
public class SheetAlignTests
{
    static SheetAlign.Item It(string k, double x, double y, double w = 40, double h = 30) => new(k, new Box(x, y, x + w, y + h), new Box(x + 10, y + 5, x + w - 10, y + h - 5));
    static List<SheetAlign.Item> After(IEnumerable<SheetAlign.Item> l, Dictionary<string, P2> m) => l.Select(i =>
    {
        var d = m.GetValueOrDefault(i.Key, new P2(0, 0));
        Box B(Box b) => new(b.MinX + d.X, b.MinY + d.Y, b.MaxX + d.X, b.MaxY + d.Y);
        return new SheetAlign.Item(i.Key, B(i.Box), i.Core is { } c ? B(c) : null);
    }).ToList();
    static void NoOverlap(List<SheetAlign.Item> l) { for (int i = 0; i < l.Count; i++) for (int j = 0; j < i; j++) Assert.False(l[i].Box.Overlaps(l[j].Box, -0.2), $"{l[i].Key} mbi {l[j].Key}"); }

    [Fact]
    public void Vertical_puts_the_centres_on_the_first_blocks_line_and_leaves_heights_alone()
    {
        var l = new[] { It("b", 103, 100), It("a", 100, 160), It("c", 95, 50) };
        var m = SheetAlign.Moves(l, AlignMode.Column);
        Assert.False(m.ContainsKey("b"));   // i pari mbetet në vend
        Assert.Equal(new P2(3, 0), m["a"]); Assert.Equal(new P2(8, 0), m["c"]);
    }

    [Fact]
    public void Horizontal_puts_the_centres_on_the_first_blocks_line()
    {
        var m = SheetAlign.Moves(new[] { It("a", 0, 100), It("b", 60, 104), It("c", 120, 91) }, AlignMode.Row);
        Assert.Equal(2, m.Count); Assert.Equal(new P2(0, -4), m["b"]); Assert.Equal(new P2(0, 9), m["c"]);
    }

    [Fact]
    public void Both_makes_a_grid_of_rows_and_columns()
    {
        var l = new[] { It("a", 0, 100), It("b", 62, 103), It("c", 3, 52), It("d", 58, 47) };
        var a = After(l, SheetAlign.Moves(l, AlignMode.Both)).ToDictionary(x => x.Key, x => x.Box.Center);
        Assert.Equal(a["a"].X, a["c"].X, 3); Assert.Equal(a["b"].X, a["d"].X, 3); Assert.Equal(a["a"].Y, a["b"].Y, 3); Assert.Equal(a["c"].Y, a["d"].Y, 3);
        Assert.Equal(new P2(20, 115), a["a"]);
    }

    [Theory, InlineData(AlignMode.Column), InlineData(AlignMode.Row), InlineData(AlignMode.Both)]
    public void Blocks_that_would_fall_on_each_other_are_spread_in_their_order(AlignMode mode)
    {
        // tre krah njëri-tjetrit → vertikalisht; tre njëri mbi tjetrin → horizontalisht; shpërndarje e çrregullt → të dyja
        var l = mode switch
        {
            AlignMode.Column => new[] { It("a", 0, 100), It("b", 50, 101), It("c", 100, 99) },
            AlignMode.Row => new[] { It("a", 0, 100), It("b", 1, 60), It("c", 2, 20) },
            _ => new[] { It("a", 0, 100, 60, 30), It("b", 30, 70, 60, 35), It("c", 70, 40, 50, 45), It("d", 10, 20, 30, 60) },
        };
        var a = After(l, SheetAlign.Moves(l, mode)); NoOverlap(a);
        if (mode == AlignMode.Column) { Assert.True(a[0].Box.MinY > a[1].Box.MaxY && a[1].Box.MinY > a[2].Box.MaxY); Assert.All(a, x => Assert.Equal(20, x.Core!.Value.Center.X, 3)); }
        if (mode == AlignMode.Row) { Assert.True(a[0].Box.MaxX < a[1].Box.MinX && a[1].Box.MaxX < a[2].Box.MinX); Assert.All(a, x => Assert.Equal(115, x.Core!.Value.Center.Y, 3)); }
    }

    [Fact]
    public void Tables_align_by_their_left_and_top_edges_and_the_group_stays_inside_the_sheet()
    {
        var t = new[] { new SheetAlign.Item("tabela", new Box(200, 100, 290, 160)), new SheetAlign.Item("shenimet", new Box(207, 60, 260, 90)), new SheetAlign.Item("permbledhja", new Box(196, 30, 250, 50)) };
        Assert.All(After(t, SheetAlign.Moves(t, AlignMode.Column)), x => Assert.Equal(200, x.Box.MinX, 3));
        // prerjet krah njëra-tjetrës te fundi i fletës: kolona e re nuk del jashtë fushës
        var l = new[] { It("a", 0, 5), It("b", 50, 5), It("c", 100, 5) }; var area = new Box(0, 0, 200, 150);
        var a = After(l, SheetAlign.Moves(l, AlignMode.Column, area)); NoOverlap(a);
        Assert.All(a, x => Assert.True(x.Box.MinY >= -0.1 && x.Box.MaxY <= 150.1));
        Assert.Empty(SheetAlign.Moves(new[] { It("a", 0, 0) }, AlignMode.Both));
    }

    [Fact]
    public void Column_sections_of_a_real_sheet_line_up_and_undo_brings_everything_back()
    {
        var p = Demo.Build(); var r = new Urim(); Pipeline.Detail(p, r, new());
        var opt = new SheetOptions();
        var s = SheetKinds.Columns.Build(p, r, opt, new()).First(x => x.Content.Items.Select(i => i.Blk).Where(b => b?.StartsWith("prerja") == true).Distinct().Count() >= 3);
        SheetAlign.Item Item(string k) => SheetAlign.Of(k, s.Content.Items.Where(i => i.Blk == k));
        var keys = s.Content.Items.Select(i => i.Blk).OfType<string>().Where(b => b.StartsWith("prerja")).Distinct().Take(3).ToList();
        Assert.All(keys, k => Assert.NotNull(Item(k).Core));
        var was = keys.ToDictionary(k => k, k => Item(k).Box);
        // çrregullohen me dorë, pastaj rreshtohen
        opt.MoveBuilt(s, keys[1], 7, 3);
        var before = opt.Snapshot(s.Key);
        var m = SheetAlign.Moves(keys.Select(Item).ToList(), AlignMode.Column, s.Format.Area);
        Assert.NotEmpty(m);
        foreach (var kv in m) opt.MoveBuilt(s, kv.Key, kv.Value.X, kv.Value.Y);
        var x0 = Item(keys[0]).Core!.Value.Center.X;
        Assert.All(keys, k => Assert.InRange(Item(k).Core!.Value.Center.X, x0 - 0.11, x0 + 0.11));
        NoOverlap(keys.Select(Item).ToList());
        // Ctrl+Z: gjendja para rreshtimit, pastaj "vendet e pluginit"
        opt.HideBlock(s.Key, keys[2]);
        opt.Restore(before);
        Assert.Null(opt.HiddenFor(s.Key));
        Assert.Equal(new[] { 7.0, 3.0 }, Assert.Single(opt.MovesFor(s.Key)!).Value);
        opt.Restore(new SheetOptions().Snapshot(s.Key));
        Assert.False(opt.HasEdits(s.Key));
        var again = SheetKinds.Columns.Build(p, r, opt, new()).Single(x => x.Code == s.Code);
        Assert.All(keys, k => Assert.Equal(was[k].Min, SheetAlign.Of(k, again.Content.Items.Where(i => i.Blk == k)).Box.Min));
    }
}
