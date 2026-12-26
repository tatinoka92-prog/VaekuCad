using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Align i blloqeve të zgjedhura dhe në grup (kërkesa e Urimit): skajet, mesi, rrjeta, shpërndarja dhe një aks i pjerrët. I zgjedhuri i pari mbetet
/// në vend, prerjet rreshtohen sipas mesit të betonit, asnjë bllok nuk bie mbi tjetrin dhe grupi i mban distancat brenda tij.
/// </summary>
public class AlignToolsTests
{
    static AlignUnit It(string k, double x, double y, double w = 40, double h = 30) => new(new[] { k }, new Box(x, y, x + w, y + h), new Box(x + 10, y + 5, x + w - 10, y + h - 5));
    static List<AlignUnit> After(IEnumerable<AlignUnit> l, Dictionary<string, P2> m) => l.Select(i =>
    {
        var d = m.GetValueOrDefault(i.Keys[0], new P2(0, 0));
        Box B(Box b) => new(b.MinX + d.X, b.MinY + d.Y, b.MaxX + d.X, b.MaxY + d.Y);
        return new AlignUnit(i.Keys, B(i.Box), i.Core is { } c ? B(c) : null);
    }).ToList();
    static Dictionary<string, P2> Col(IReadOnlyList<AlignUnit> l, Box? area = null) => AlignTools.Side(l, NoteAlign.CenterX, apart: true, area: area);
    static Dictionary<string, P2> Line(IReadOnlyList<AlignUnit> l) => AlignTools.Side(l, NoteAlign.CenterY, apart: true);
    static void NoOverlap(List<AlignUnit> l) { for (int i = 0; i < l.Count; i++) for (int j = 0; j < i; j++) Assert.False(l[i].Box.Overlaps(l[j].Box, -0.2), $"{l[i].Keys[0]} mbi {l[j].Keys[0]}"); }

    [Fact]
    public void Vertical_puts_the_centres_on_the_first_blocks_line_and_leaves_heights_alone()
    {
        var l = new[] { It("b", 103, 100), It("a", 100, 160), It("c", 95, 50) };
        var m = Col(l);
        Assert.False(m.ContainsKey("b"));   // i pari mbetet në vend
        Assert.Equal(new P2(3, 0), m["a"]); Assert.Equal(new P2(8, 0), m["c"]);
    }

    [Fact]
    public void Horizontal_puts_the_centres_on_the_first_blocks_line()
    {
        var m = Line(new[] { It("a", 0, 100), It("b", 60, 104), It("c", 120, 91) });
        Assert.Equal(2, m.Count); Assert.Equal(new P2(0, -4), m["b"]); Assert.Equal(new P2(0, 9), m["c"]);
    }

    [Fact]
    public void Both_makes_a_grid_of_rows_and_columns()
    {
        var l = new[] { It("a", 0, 100), It("b", 62, 103), It("c", 3, 52), It("d", 58, 47) };
        var a = After(l, AlignTools.Rows(l)).ToDictionary(x => x.Keys[0], x => x.Box.Center);
        Assert.Equal(a["a"].X, a["c"].X, 3); Assert.Equal(a["b"].X, a["d"].X, 3); Assert.Equal(a["a"].Y, a["b"].Y, 3); Assert.Equal(a["c"].Y, a["d"].Y, 3);
        Assert.Equal(new P2(20, 115), a["a"]);
    }

    [Theory, InlineData("kolonë"), InlineData("rresht"), InlineData("rrjetë")]
    public void Blocks_that_would_fall_on_each_other_are_spread_in_their_order(string mode)
    {
        // tre krah njëri-tjetrit → vertikalisht; tre njëri mbi tjetrin → horizontalisht; shpërndarje e çrregullt → të dyja
        var l = mode switch
        {
            "kolonë" => new[] { It("a", 0, 100), It("b", 50, 101), It("c", 100, 99) },
            "rresht" => new[] { It("a", 0, 100), It("b", 1, 60), It("c", 2, 20) },
            _ => new[] { It("a", 0, 100, 60, 30), It("b", 30, 70, 60, 35), It("c", 70, 40, 50, 45), It("d", 10, 20, 30, 60) },
        };
        var a = After(l, mode == "kolonë" ? Col(l) : mode == "rresht" ? Line(l) : AlignTools.Rows(l)); NoOverlap(a);
        if (mode == "kolonë") { Assert.True(a[0].Box.MinY > a[1].Box.MaxY && a[1].Box.MinY > a[2].Box.MaxY); Assert.All(a, x => Assert.Equal(20, x.Core!.Value.Center.X, 3)); }
        if (mode == "rresht") { Assert.True(a[0].Box.MaxX < a[1].Box.MinX && a[1].Box.MaxX < a[2].Box.MinX); Assert.All(a, x => Assert.Equal(115, x.Core!.Value.Center.Y, 3)); }
    }

    [Fact]
    public void Tables_align_by_their_left_and_top_edges_and_the_group_stays_inside_the_sheet()
    {
        var t = new[] { new AlignUnit(new[] { "tabela" }, new Box(200, 100, 290, 160)), new AlignUnit(new[] { "shenimet" }, new Box(207, 60, 260, 90)), new AlignUnit(new[] { "permbledhja" }, new Box(196, 30, 250, 50)) };
        Assert.All(After(t, AlignTools.Side(t, NoteAlign.Left, apart: true)), x => Assert.Equal(200, x.Box.MinX, 3));
        // prerjet krah njëra-tjetrës te fundi i fletës: kolona e re nuk del jashtë fushës
        var l = new[] { It("a", 0, 5), It("b", 50, 5), It("c", 100, 5) }; var area = new Box(0, 0, 200, 150);
        var a = After(l, Col(l, area)); NoOverlap(a);
        Assert.All(a, x => Assert.True(x.Box.MinY >= -0.1 && x.Box.MaxY <= 150.1));
        Assert.Empty(AlignTools.Rows(new[] { It("a", 0, 0) }));
    }

    [Fact]
    public void Column_sections_of_a_real_sheet_line_up_and_undo_brings_everything_back()
    {
        var p = Demo.Build(); var r = new Urim(); Pipeline.Detail(p, r, new());
        var opt = new SheetOptions();
        var s = SheetKinds.Columns.Build(p, r, opt, new()).First(x => x.Content.Items.Select(i => i.Blk).Where(b => b?.StartsWith("prerja") == true).Distinct().Count() >= 3);
        AlignUnit Item(string k) => AlignTools.Unit(new[] { k }, s.Content.Items.Where(i => i.Blk == k).ToList());
        var keys = s.Content.Items.Select(i => i.Blk).OfType<string>().Where(b => b.StartsWith("prerja")).Distinct().Take(3).ToList();
        Assert.All(keys, k => Assert.NotNull(Item(k).Core));
        var was = keys.ToDictionary(k => k, k => Item(k).Box);
        // çrregullohen me dorë, pastaj rreshtohen
        opt.MoveBuilt(s, keys[1], 7, 3);
        var before = opt.Snapshot(s.Key);
        var m = Col(keys.Select(Item).ToList(), s.Format.Area);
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
        Assert.All(keys, k => Assert.Equal(was[k].Min, AlignTools.BoxAt(again.Content.Items.Where(i => i.Blk == k)).Min));
    }

    static List<Prim> R(double x, double y, double w = 40, double h = 30, string layer = Layers.Text) => new() { new PLine(new[] { new P2(x, y), new P2(x + w, y), new P2(x + w, y + h), new P2(x, y + h) }, true, layer) };

    [Theory]
    [InlineData(NoteAlign.Left, false), InlineData(NoteAlign.Right, false), InlineData(NoteAlign.Top, false), InlineData(NoteAlign.Bottom, false), InlineData(NoteAlign.CenterY, false)]
    [InlineData(NoteAlign.Left, true), InlineData(NoteAlign.Right, true), InlineData(NoteAlign.Top, true), InlineData(NoteAlign.Bottom, true)]
    public void Skajet_rreshtohen_me_të_parin_ose_me_skajin_e_zgjedhjes(NoteAlign how, bool edge)
    {
        var l = new[] { It("b", 60, 100), It("a", 10, 160, 60), It("c", 95, 20, 30, 50) }; var a = After(l, AlignTools.Side(l, how, edge: edge));
        double At(Box b) => how switch { NoteAlign.Left => b.MinX, NoteAlign.Right => b.MaxX, NoteAlign.Top => b.MaxY, NoteAlign.Bottom => b.MinY, _ => b.Center.Y };
        double to = !edge ? At(l[0].Box) : how switch { NoteAlign.Left => 10, NoteAlign.Right => 125, NoteAlign.Top => 190, _ => 20 }; Assert.All(a, x => Assert.Equal(to, At(x.Box), 3));
    }

    [Fact]
    public void Shpërndarja_bën_hapësira_të_barabarta_ose_me_largësinë_e_dhënë()
    {
        var l = new[] { It("m", 47, 0), It("a", 0, 0, 30), It("z", 200, 0, 50), It("n", 90, 0, 20) }; var a = After(l, AlignTools.Spread(l, false)).OrderBy(x => x.Box.MinX).ToList();
        Assert.Equal(new[] { "a", "m", "n", "z" }, a.Select(x => x.Keys[0])); Assert.Equal(0, a[0].Box.MinX, 3); Assert.Equal(250, a[3].Box.MaxX, 3);
        var gaps = Enumerable.Range(0, 3).Select(i => a[i + 1].Box.MinX - a[i].Box.MaxX).ToList(); Assert.All(gaps, g => Assert.InRange(g, 110 / 3.0 - 0.11, 110 / 3.0 + 0.11));
        // me 12 mm: i pari i zgjedhur (m) mbetet, të tjerët në të dy anët e tij
        var b = After(l, AlignTools.Spread(l, false, 0, 12)).OrderBy(x => x.Box.MinX).ToList(); Assert.Equal(47, b[1].Box.MinX, 3); Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(12, b[i + 1].Box.MinX - b[i].Box.MaxX, 3));
        // vertikalisht, nga lart poshtë
        var v = new[] { It("a", 0, 200), It("b", 0, 150), It("c", 0, 0) }; var c = After(v, AlignTools.Spread(v, true)); Assert.Equal(100, c[1].Box.MinY, 3); Assert.Equal(200, c[0].Box.MinY, 3); Assert.Equal(0, c[2].Box.MinY, 3);
    }

    [Fact]
    public void Tre_detaje_të_grupuara_rreshtohen_me_një_tabelë_dhe_distancat_mes_tyre_nuk_ndryshojnë()
    {
        var at = new Dictionary<string, List<Prim>> { ["tabela"] = R(300, 200, 90, 60), ["d1"] = R(20, 40), ["d2"] = R(70, 44), ["d3"] = R(33, 90) }; var g = Bundles.Bind(null, new[] { "d1", "d2", "d3" });
        var sel = Bundles.Whole(g, new[] { "tabela", "d2" }); Assert.Equal(new[] { "tabela", "d2", "d1", "d3" }, sel);
        var u = AlignTools.Units(sel, g, false, k => at[k]); Assert.Equal(2, u.Count); var m = AlignTools.Side(u, NoteAlign.Top, apart: true);
        Assert.Equal(3, m.Count); Assert.Single(m.Values.Distinct()); Assert.Equal(260 - 120, m["d1"].Y, 3); Assert.Equal(0, m["d1"].X, 3);
        // brenda grupit çdo detaj është më vete
        var i = AlignTools.Units(new[] { "d1", "d2", "d3" }, g, true, k => at[k]); Assert.Equal(3, i.Count); Assert.Equal(20 - 70, AlignTools.Side(i, NoteAlign.Left)["d2"].X, 3);
        // zbërthimi, dhe blloku që kalon te një grup tjetër
        Assert.Empty(Bundles.Loose(g, new[] { "d3" })); var two = Bundles.Bind(g, new[] { "tabela", "d1" }); Assert.Equal(2, two.Count); Assert.Equal(new[] { "d2", "d3" }, two[0]); Assert.Single(Bundles.Bind(two, new[] { "d2", "tabela" }));
    }

    [Fact]
    public void Rreshtimi_paralel_me_një_aks_të_pjerrët()
    {
        Assert.Equal(-20.9, AlignTools.Frame(69.1), 2); Assert.Equal(0, AlignTools.Frame(180)); Assert.Equal(45, AlignTools.Frame(-45), 2); Assert.Equal(21.3, AlignTools.Frame(201.3), 2);
        var gr = new[] { new Grid { Name = "2", A = new P2(0, 0), B = new P2(1000, 0) }, new Grid { Name = "10", A = new P2(0, 0), B = new P2(1000, 389) }, new Grid { Name = "3", A = new P2(0, 0), B = new P2(-389, 1000) } };
        var d = Assert.Single(AlignTools.Directions(gr)); Assert.StartsWith("aksi 3 · 111", d.Name); Assert.Equal(21.3, d.Deg, 1);
        double rad = d.Deg * Math.PI / 180; var at = new Dictionary<string, List<Prim>> { ["a"] = R(0, 0), ["b"] = R(80, 10), ["c"] = R(170, 95) };
        var u = AlignTools.Units(at.Keys.ToList(), null, false, k => at[k], rad); var m = AlignTools.Side(u, NoteAlign.CenterY, rad, digits: 2); Assert.False(m.ContainsKey("a"));
        // qendrat bien në një vijë paralele me aksin dhe lëvizja është vetëm pingul me të
        var c = at.Select(kv => AlignTools.BoxAt(kv.Value).Center + m.GetValueOrDefault(kv.Key)).ToList(); var dir = new P2(Math.Cos(rad), Math.Sin(rad)); Assert.All(c, q => Assert.InRange((q - c[0]).Dot(dir.Perp), -0.02, 0.02)); Assert.All(m.Values, v => Assert.InRange(v.Dot(dir), -0.02, 0.02));
    }

    [Fact]
    public void Grupet_ruhen_me_projektin_dhe_kthehen_me_Ctrl_Z()
    {
        var o = new SheetOptions(); var was = o.Snapshot("K1"); o.SetBound("K1", Bundles.Bind(o.BoundFor("K1"), new[] { "prerja1", "tabela" })); Assert.False(o.HasEdits("K1"));
        var q = System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(System.Text.Json.JsonSerializer.Serialize(o))!; Assert.Equal(new[] { "prerja1", "tabela" }, Assert.Single(q.BoundFor("k1")));
        o.Restore(was); Assert.Null(o.Bound); Assert.DoesNotContain("Bound", System.Text.Json.JsonSerializer.Serialize(o));
        // etiketat e planit: edhe kur kati merr emër tjetër
        var n = new PlanNotes(); Assert.True(n.Empty); n.SetBound(Bundles.Bind(null, new[] { "kuota-mur|KATI 1|M2|v", "kolona|C1" })); Assert.False(n.Empty); n.RenameLevels(new Dictionary<string, string> { ["KATI 1"] = "PERDHE" });
        Assert.Contains("kuota-mur|PERDHE|M2|v", Assert.Single(n.Clone().Bound!));
    }
}
