using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Prit" dhe "Bashko" te fleta e trarëve: rreshtat e pamjes ndahen dhe bashkohen me dorë, trau nuk preket.</summary>
public class BeamRowTests
{
    static (VkProject P, Urim R) Project() { var p = Demo.LongBeam(5); var r = new Urim(); Pipeline.Detail(p, r, new()); return (p, r); }
    static Sheet SheetOf(VkProject p, Urim r, SheetOptions opt, string mark) => Pipeline.BeamSheets(p, r, new(), opt: opt).First(s => s.Rows.Any(x => x.Mark == mark));
    static List<int> SpansPerRow(VkProject p, Urim r, SheetOptions opt, string mark)
    {
        var g = Beams.Group(Beams.Lines(p)).First(x => x.Mark == mark);
        return BeamSheet.Rows(g.Rep, r.BeamRowSpans, opt.CutsFor(mark)).Select(w => g.Rep.Spans.Count(w.HasSpan)).ToList();
    }

    [Fact]
    public void Cut_splits_the_row_at_the_clicked_axis_and_join_puts_it_back()
    {
        var (p, r) = Project(); var opt = new SheetOptions();
        string mark = Beams.Group(Beams.Lines(p)).First(g => g.Rep.Spans.Count == 5).Mark;
        Assert.Equal(new[] { 2, 2, 1 }, SpansPerRow(p, r, opt, mark));
        var steel = p.Elements.Sum(e => e.Rebar.Count);
        var s = SheetOf(p, r, opt, mark); var row = s.Rows.First(x => x.Mark == mark && x.No == 1);
        var joint = Assert.Single(row.Joints);
        // klikimi 40 cm larg aksit: pritet te aksi
        Assert.Null(BeamRows.Cut(p, r, opt, mark, joint + 400));
        Assert.Equal(new[] { 1, 1, 2, 1 }, SpansPerRow(p, r, opt, mark));
        s = SheetOf(p, r, opt, mark);
        // çdo rresht është bllok më vete: lëvizja e njërit nuk i prek të tjerët
        var rows = s.Rows.Where(x => x.Mark == mark).ToList();
        Assert.Equal(4, rows.Select(x => x.Block).Distinct().Count());
        var was = s.Content.BlockBoxes(); opt.MoveBuilt(s, rows[1].Block, 12, -5); var now = s.Content.BlockBoxes();
        Assert.Equal(was[rows[1].Block].MinX + 12, now[rows[1].Block].MinX, 6);
        Assert.All(now.Keys.Where(k => k != rows[1].Block), k => Assert.Equal(was[k].Min, now[k].Min));
        // bashkimi i të parit me të dytin, pastaj i të gjithëve
        Assert.Null(BeamRows.Join(p, r, opt, rows.Take(2).ToList(), s.Key));
        Assert.Equal(new[] { 2, 2, 1 }, SpansPerRow(p, r, opt, mark));
        Assert.Null(opt.MovesFor(s.Key));   // rreshti i dytë nuk ekziston më
        s = SheetOf(p, r, opt, mark);
        Assert.Null(BeamRows.Join(p, r, opt, s.Rows.Where(x => x.Mark == mark && x.No != 2).ToList()));
        Assert.Equal(new[] { 5 }, SpansPerRow(p, r, opt, mark));
        Assert.Contains("një rresht", BeamRows.Join(p, r, opt, SheetOf(p, r, opt, mark).Rows.Where(x => x.Mark == mark).ToList()));
        Assert.Equal(steel, p.Elements.Sum(e => e.Rebar.Count));
    }

    [Fact]
    public void Row_joints_lie_on_the_support_axes_of_the_drawing()
    {
        var (p, r) = Project(); var opt = new SheetOptions();
        string mark = Beams.Group(Beams.Lines(p)).First(g => g.Rep.Spans.Count == 5).Mark;
        opt.SetCuts(mark, Array.Empty<double>());
        var s = SheetOf(p, r, opt, mark); var row = Assert.Single(s.Rows, x => x.Mark == mark);
        Assert.Equal(4, row.Joints.Count);
        // kolonat e prera: dy vija vertikale betoni, mesi i tyre është aksi
        var xs = s.Content.Items.OfType<Line>().Where(l => l.Blk == row.Block && l.Layer == Layers.Concrete && Math.Abs(l.A.X - l.B.X) < 1e-6).Select(l => l.A.X).Distinct().ToList();
        var g = Beams.Group(Beams.Lines(p)).First(x => x.Mark == mark).Rep;
        foreach (var j in row.Joints)
        {
            var c = g.Supports.First(q => Math.Abs(q.S - j) < 1); double h = c.W / 2 / row.Scale;
            Assert.Contains(xs, x => Math.Abs(x - (row.XOf(j) - h)) < 0.01); Assert.Contains(xs, x => Math.Abs(x - (row.XOf(j) + h)) < 0.01);
        }
    }

    [Fact]
    public void Undo_and_saved_choices_keep_the_cuts()
    {
        var (p, r) = Project(); var opt = new SheetOptions();
        string mark = Beams.Group(Beams.Lines(p)).First(g => g.Rep.Spans.Count == 5).Mark;
        var s = SheetOf(p, r, opt, mark);
        opt.MoveBlock(s.Key, $"tra-{mark}-2", 5, 5);
        var before = opt.Snapshot(s);
        Assert.Null(BeamRows.Cut(p, r, opt, mark, s.Rows.First(x => x.Mark == mark && x.No == 1).Joints[0], s.Key));
        Assert.True(opt.HasEdits(SheetOf(p, r, opt, mark)));
        Assert.Contains($"tra-{mark}-3", opt.MovesFor(s.Key)!.Keys);   // rreshti i zhvendosur mban vendin e vet
        // ruajtja dhe hapja
        var file = System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(System.Text.Json.JsonSerializer.Serialize(opt, VkJson.Options), VkJson.Options)!;
        Assert.Equal(new[] { 1, 1, 2, 1 }, SpansPerRow(p, r, file, mark));
        Assert.True(before.Of(SheetOf(p, r, opt, mark)));
        opt.Restore(before);
        Assert.Null(opt.CutsFor(mark));
        Assert.Equal(new[] { 2, 2, 1 }, SpansPerRow(p, r, opt, mark));
        Assert.Contains($"tra-{mark}-2", opt.MovesFor(s.Key)!.Keys);
    }

    [Fact]
    public void Rows_of_different_beams_are_not_joined()
    {
        var p = Demo.Beams(); var r = new Urim(); Pipeline.Detail(p, r, new()); var opt = new SheetOptions();
        var s = Pipeline.BeamSheets(p, r, new()).First(x => x.Rows.Select(q => q.Mark).Distinct().Count() > 1);
        var two = s.Rows.GroupBy(q => q.Mark).Take(2).Select(g => g.First()).ToList();
        Assert.Contains("trarë më vete", BeamRows.Join(p, r, opt, two));
        Assert.Empty(opt.BeamCuts);
    }
}
