using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Mjeti "Kuotë" i trarëve: dy pika, ana, ndjekja e shufrave dhe e zonave, ruajtja dhe fleta K-B.</summary>
public class BeamNoteTests
{
    const double W = 280, Tol = 2; static readonly Urim R = Urim.Default;
    static VkProject Detailed(VkProject p) { p.Manual = new ManualFile(); Pipeline.Detail(p, R, new List<string>(), p.Manual); return p; }
    static BeamBench Bench(VkProject p, string mark, int span = 0)
    {
        var groups = Beams.Group(Beams.Lines(p)); var ln = groups.SelectMany(g => g.Lines).First(l => l.Mark == mark); return BeamBench.Open(p, R, ln.Spans[0].El.Id, span)!;
    }
    static bool Click(BeamBench b, double s, double y, bool free = false) { var d = b.Elevation(W, out var m); var q = new P2(m.X(s), y); b.Move(q, m, Tol, free); return b.Click(q, m, d, Tol, free); }
    /// <summary>Kuotë nga s0 te s1, sipër ose poshtë traut.</summary>
    static BeamDim Dim(BeamBench b, double s0, double s1, bool up, bool free = false)
    {
        b.FitAll(); b.Tool = BenchTool.Dim; Assert.True(Click(b, s0, 0)); Assert.True(Click(b, s1, 0, free)); Assert.Contains("aty del kuota", b.Prompt); Assert.True(Click(b, (s0 + s1) / 2, up ? 40 : -60), b.Message); return b.Notes[^1];
    }
    static BenchBar Extra(BeamBench b) => b.Bars.First(x => x.Data.Part == BeamPart.TopExtra);
    static VkProject Save(VkProject p, BeamBench b)
    {
        var es = RebarEditor.Open(p, R, "tra:" + b.Ln.Spans[0].El.Id, bench: true)!; es.SetHand(b.Result()); es.ApplyTo(p, new List<string>());
        p.Manual = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(p.Manual, VkJson.Options), VkJson.Options)!; Pipeline.Detail(p, R, new List<string>(), p.Manual); return p;
    }

    [Fact]
    public void ADimensionBetweenTwoAxesIsTheSpanAndUndoRemovesIt()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); string bars = string.Join("|", b.Bars.Select(x => x.Text + x.Length)); var sp = b.Ln.Spans[0]; var n = Dim(b, sp.S0, sp.S1, true);
        Assert.Equal(sp.L, b.LengthOf(n), 1.0); Assert.True(n.Up); Assert.True(b.Dirty); Assert.False(b.HandBars); Assert.True(b.Hand.Empty); Assert.False(b.Hand.Blank); Assert.Equal(bars, string.Join("|", b.Bars.Select(x => x.Text + x.Length)));
        Assert.Contains(b.Elevation(W, out _).Items.OfType<Text>(), t => t.Note == "kuote|" + n.Id && t.S == Num.Cm5(sp.L)); b.Undo(); Assert.Empty(b.Notes); b.Redo(); Assert.Single(b.Notes);
    }

    [Fact]
    public void ADimensionFollowsTheBarAndTheZone()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); var x = Extra(b); var n = Dim(b, x.S0, x.S1, true); Assert.Equal(x.S1 - x.S0, b.LengthOf(n), 1.0); b.Tool = BenchTool.Select; b.Pick(x.Id); double was = x.S1 - x.S0;
        Assert.True(b.SetRange(x.S0, x.S1 + 300)); Assert.Equal(was + 300, b.LengthOf(b.Notes[0]), 1.0); Assert.True(b.ResetBars()); Assert.Equal(was, b.LengthOf(b.Notes[0]), 1.0);
        var z = b.Borders(0); var k = Dim(b, b.Ln.Spans[0].Face0, z[1], false); Assert.StartsWith("zona|0|1", k.B.On); Assert.StartsWith("faqja|1", k.A.On); double len = b.LengthOf(k); b.MoveBorder(0, z[1] + 200, live: false); Assert.Equal(b.Borders(0)[1] - b.Ln.Spans[0].Face0, b.LengthOf(b.Notes[^1]), 1.0); Assert.NotEqual(len, b.LengthOf(b.Notes[^1]), 5.0);
    }

    [Fact]
    public void ADimensionOfADeletedBarIsNotSaved()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); var x = Extra(b); Dim(b, x.S0, x.S1, true); foreach (var id in b.Bars.Where(q => q.Data.Part == BeamPart.TopExtra).Select(q => q.Id).ToList()) { b.Pick(id); Assert.True(b.DeletePicked()); }
        Assert.Equal(0, b.LengthOf(b.Notes[0])); Assert.All(b.Result(), h => Assert.Empty(h.Notes)); b.Elevation(W, out _);
    }

    [Fact]
    public void DimensionsOfOneSideFormAChainAndTheOuterOnesGoFurther()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); var l = b.Ln; Assert.True(l.Spans.Count > 1); Dim(b, l.Spans[0].S0, l.Spans[1].S1, true); Dim(b, l.Spans[0].S0, l.Spans[0].S1, true); Dim(b, l.Spans[1].S0, l.Spans[1].S1, true); Dim(b, l.Spans[0].S0, l.Spans[0].S1, false);
        var at = new BeamNotes(b.Ln, b.Hand, b.Cover, R.For(b.P.Info).Of(b.Ln.Elements)); var rows = at.Rows(b.Notes, true); Assert.Equal(new[] { 2, 1 }, rows.Select(r => r.Count)); Assert.Single(at.Rows(b.Notes, false)); Assert.Equal(l.Spans[0].L + l.Spans[1].L, rows[1][0].B - rows[1][0].A, 1.0);
    }

    [Fact]
    public void ADimensionIsPickedDraggedToTheOtherSideAndDeleted()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); var sp = b.Ln.Spans[0]; var n = Dim(b, sp.S0, sp.S1, true); b.Tool = BenchTool.Select; var d = b.Elevation(W, out var m); var t = d.Items.OfType<Text>().First(x => x.Note == "kuote|" + n.Id); var q = t.At + new P2(0, 1);
        Assert.True(b.StartDrag(q, m, d, Tol)); Assert.NotNull(b.Note); b.DragTo(new P2(q.X, -80), m, Tol); b.EndDrag(); Assert.False(b.Note!.Up); Assert.Contains("poshtë", b.Message); b.Undo(); Assert.True(b.Notes[0].Up);
        b.PickNote(n.Id); Assert.Contains("Kuota", b.Prompt); Assert.True(b.DeletePicked()); Assert.Empty(b.Notes); Assert.Null(b.Note);
    }

    [Fact]
    public void SavingKeepsTheDimensionsForAllCopiesAndTheSheetShowsThem()
    {
        var p = Detailed(Demo.Beams()); int Count(VkProject q, string v) => Pipeline.BeamSheets(q, R, new List<string>()).Sum(s => s.Content.Items.OfType<Drawing.Dim>().Count(t => t.Value == v)); int was = Count(p, "123");
        var b = Bench(p, "T3"); var sp = b.Ln.Spans[0]; Dim(b, sp.Face0, sp.Face0 + 1230, true, free: true); Assert.Equal(1230, b.LengthOf(b.Notes[0]), 1.0); double len = b.LengthOf(b.Notes[0]); string t = Num.Cm(len); was = Count(p, t); Save(p, b);
        Assert.Equal(b.Copies.Count, p.Manual.Beams.Count(h => h.Notes.Count == 1)); Assert.Empty(p.Manual.Orphans(p, R)); var again = Bench(p, "T3"); Assert.Equal(len, again.LengthOf(Assert.Single(again.Notes)), 1.0); Assert.False(again.HandBars); Assert.Equal(was + 1, Count(p, t));
    }

    [Fact]
    public void TheSheetShowsTheSameZoneLengthsAsTheWindow()
    {
        var p = Detailed(Demo.Beams()); var b = Bench(p, "T3"); var z = b.Marks(0); var want = Enumerable.Range(0, z.Count - 1).Select(i => z[i + 1] - z[i]).ToList();
        var seen = Pipeline.BeamSheets(p, R, new List<string>()).SelectMany(s => s.Content.Items.OfType<Drawing.Dim>()).ToList(); var t = want.Select(x => Num.Cm(x)).ToList();
        Assert.Contains(Enumerable.Range(0, seen.Count - t.Count), i => t.Select((v, k) => seen[i + k].Value == v).All(v => v));
    }

    [Fact]
    public void ADimensionAcrossTheSplitOfTheRowsIsSharedAtTheAxis()
    {
        var a = new BeamSheet.Seg(0, 10000, 1, 2); var b = new BeamSheet.Seg(10000, 20000, 2, 2);
        Assert.Equal((2000d, 10000d), a.Share(2000, 14000)); Assert.Equal((10000d, 14000d), b.Share(2000, 14000)); Assert.Equal((2000d, 10200d), a.Share(2000, 10200)); Assert.Null(b.Share(2000, 10200));
        Assert.Null(a.Share(9750, 10250)); Assert.Equal((9750d, 10250d), b.Share(9750, 10250)); Assert.Equal((9900d, 14000d), b.Share(9900, 14000)); Assert.Null(a.Share(9900, 14000)); Assert.Null(a.Share(10000, 12000)); Assert.Equal((10000d, 12000d), b.Share(10000, 12000));
    }

    [Theory]
    [InlineData(1350, 1500, 1350)]      // hapi 10: cm i plotë
    [InlineData(1775, 1947, 1800)]      // hapi 7.5: 5 cm i plotë para stafës së parë të rrallë
    [InlineData(1175, 1190, 1175)]      // s'ka 5 cm të plotë mes tyre
    [InlineData(1170, 1300, 1170)]
    public void ZoneLengthsAreWholeNumbersMeasuredFromTheDenseSide(double dense, double sparse, double want)
    {
        Assert.Equal(400 + want, BeamHand.Mark(400 + dense, 400 + sparse, 400), 1e-6); Assert.Equal(9000 - want, BeamHand.Mark(9000 - dense, 9000 - sparse, 9000), 1e-6);
    }

    [Fact]
    public void ANumberMovesAsideWhenAnAxisWouldCrossIt()
    {
        Assert.Equal(0, BeamBench.Aside(0, 60, 6, new[] { 10d, 50 })); double s = BeamBench.Aside(0, 60, 6, new[] { 30d }); Assert.InRange(Math.Abs(s), 3.7, 3.8); Assert.Equal(0, BeamBench.Aside(0, 8, 6, new[] { 4d }));
    }
}
