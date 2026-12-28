using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Auditi i fletëve të mureve: emrat e grupeve, prerjet me radhë dhe shkrimet me kënd.</summary>
public class WallSheetOrderTests
{
    static WallAssembly Group(params string[] marks)
    {
        var a = new WallAssembly { Mark = string.Join(" + ", marks), Kind = WallKind.Seismic };
        foreach (var m in marks) a.Stacks.Add(new WallStack { Mark = m });
        return a;
    }

    [Fact]
    public void A_long_group_of_walls_has_a_short_name()
    {
        Assert.Equal("M3÷M7 + ASH-A3", WallSheet.GroupName(Group("M3", "M4", "M5", "M6", "M7", "ASH-A3-W-1", "ASH-A3-S-1")));
        Assert.Equal("M1 + M2 + M9÷M11", WallSheet.GroupName(Group("M10", "M9", "M1", "M11", "M2")));
        Assert.Equal("M1 + M2 + M3", WallSheet.GroupName(Group("M1", "M2", "M3")));      // grupi i vogël: çdo emër
    }

    static Vk.Core.Drawing.Drawing Block(string name, double w, double h)
    {
        var d = new Vk.Core.Drawing.Drawing { Name = name }; d.Add(new Line(new P2(0, 0), new P2(w, h), Layers.Thin)); return d;
    }

    [Fact]
    public void Sections_stand_in_order_in_aligned_columns()
    {
        var secs = Enumerable.Range(0, 6).Select(i => Block("prerja", 150, 100 + 10 * i)).ToList();
        var area = new Box(0, 0, 700, 560);
        var res = WallSheet.InColumns(area, Block("pamja", 250, 520), secs.Prepend(Block("tabela", 160, 120)).ToList(), Block("vendndodhja", 100, 90));
        Assert.NotNull(res);
        var at = secs.Select(s => res!.Items.Count > 0 ? Find(res, s) : new P2(0, 0)).ToList();
        // e njëjta majë e majtë në kolonë; radha: nga lart poshtë, pastaj djathtas
        for (int i = 1; i < at.Count; i++) Assert.True(Math.Abs(at[i].X - at[i - 1].X) < 0.1 ? at[i].Y < at[i - 1].Y : at[i].X > at[i - 1].X, $"prerja {i + 1}");
        Assert.True(at.Select(q => Math.Round(q.X, 1)).Distinct().Count() <= 2);
        var e = res!.Extents; Assert.True(e.MinX > -0.1 && e.MinY > -0.1 && e.MaxX < 700.1 && e.MaxY < 560.1);
    }

    static P2 Find(Vk.Core.Drawing.Drawing d, Vk.Core.Drawing.Drawing block)
    {
        var l = (Line)block.Items[0]; var len = (l.B - l.A);
        var m = d.Items.OfType<Line>().First(x => Math.Abs((x.B - x.A).X - len.X) < 0.01 && Math.Abs((x.B - x.A).Y - len.Y) < 0.01);
        return new P2(Math.Min(m.A.X, m.B.X), Math.Max(m.A.Y, m.B.Y));
    }

    [Fact]
    public void Parallel_skew_texts_side_by_side_stay_where_they_are()
    {
        // dy rreshta me kënd 68°: katrorët e tyre mbivendosen, shkrimet jo
        double rot = 68 * Math.PI / 180; var n = new P2(1, 0).Rot(rot).Perp; var d = new Vk.Core.Drawing.Drawing();
        d.Add(new Text(new P2(50, 50), 1.8, "8Ø16 + StØ8/10", Layers.Text, HA.Center, VA.Middle, rot));
        d.Add(new Text(new P2(50, 50) + n * 5, 1.8, "2×Ø12/20 vertikale", Layers.Text, HA.Center, VA.Middle, rot));
        Assert.Equal(0, d.Declutter());
        // një shkrim mbi tjetrin: njëri largohet pingul me drejtimin e vet
        var q = new Vk.Core.Drawing.Drawing();
        q.Add(new Text(new P2(50, 50), 1.8, "8Ø16 + StØ8/10", Layers.Text, HA.Center, VA.Middle, rot));
        q.Add(new Text(new P2(50, 50) + n * 1, 1.8, "2×Ø12/20 vertikale", Layers.Text, HA.Center, VA.Middle, rot));
        Assert.True(q.Declutter() > 0); var t = q.Items.OfType<Text>().ToList(); var gap = t[1].At - t[0].At;
        Assert.True(Math.Abs(gap.Dot(n)) > 1.8 && Math.Abs(gap.Dot(n.Perp)) < 0.1, $"{gap}");
    }
}
