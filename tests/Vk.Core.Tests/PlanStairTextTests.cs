using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>K-SP: shkrimet e shkallës tre krahëshe (8 + 3 + 8 ngjitje) nuk bien mbi njëra-tjetrën dhe kuotat e panelit nuk i mbulojnë.</summary>
public class PlanStairTextTests
{
    static Vk.Core.Drawing.Drawing Plan(bool mirror, int sheet)
    {
        var p = ThreeFlightCore.Build(mirror); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        return Pipeline.PlanSheets(p, r, new List<string>())[sheet].Content;
    }
    static Box Of(Text t) { var b = Box.Empty; t.Extend(ref b); return b; }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    public void A_flight_shorter_than_its_text_writes_the_steps_in_the_eye(bool mirror, int sheet)
    {
        var d = Plan(mirror, sheet); var all = d.Items.OfType<Text>().ToList();
        var steps = all.Where(t => t.S.Contains("×17/28")).ToList();
        Assert.Equal(3, steps.Count); Assert.Equal(2, all.Count(t => t.S.StartsWith("SHK1") && Of(t).Overlaps(Of(steps.Single(q => q.S == "3×17/28")).Inflate(30)))); var small = Assert.Single(steps, t => t.S == "3×17/28");
        Assert.Equal(0, small.Rot, 3);                                               // horizontal te vrima, jo përgjatë krahut 56 cm
        // kuotat e të dy pushimeve dhe ngjitjet: secila e lirë
        var levels = all.Where(t => t.S.StartsWith('+') && t.Bold && Of(t).Overlaps(Of(small).Inflate(30))).ToList(); Assert.Equal(2, levels.Count);
        var mine = steps.Concat(levels).ToList();
        for (int i = 0; i < mine.Count; i++) for (int j = i + 1; j < mine.Count; j++) Assert.False(Of(mine[i]).Overlaps(Of(mine[j]), 0.1), $"{mine[i].S} mbi {mine[j].S}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_start_level_is_free_of_the_beam_and_of_the_panel_dimensions(bool mirror)
    {
        var d = Plan(mirror, 1); var small = Of(d.Items.OfType<Text>().Single(t => t.S == "3×17/28"));
        var start = Assert.Single(d.Items.OfType<Text>(), t => t.S == "+3.23" && !t.Bold && Of(t).Overlaps(small.Inflate(30))); var b = Of(start);
        Assert.DoesNotContain(d.Items.OfType<Dim>(), q => q.TextBox.Overlaps(b, 0.1));
        Assert.DoesNotContain(d.Items.OfType<Text>(), t => t != start && Of(t).Overlaps(b, 0.1));
        // faqet e traut 25 cm para krahut nuk kalojnë nëpër shifra
        var lines = d.Items.OfType<PLine>().Where(l => l.Layer is Layers.PlanBeamEdge or Layers.PlanEdge).SelectMany(l => l.Pts.Zip(l.Pts.Skip(1))).Where(l => Math.Abs(l.First.X - l.Second.X) < 0.01).ToList();
        Assert.NotEmpty(lines);
        Assert.DoesNotContain(lines, l => l.First.X > b.MinX + 0.1 && l.First.X < b.MaxX - 0.1 && Math.Min(l.First.Y, l.Second.Y) < b.MaxY && Math.Max(l.First.Y, l.Second.Y) > b.MinY);
    }
}
