using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Tests;

/// <summary>Vijat e holla nuk kalojnë përmes shkrimit; prerja në plan tregon vetëm shufrat e kuotës së vet.</summary>
public class LinesOverTextTests
{
    static List<Sheet> Walls(VkProject p, Urim r)
    {
        Pipeline.Detail(p, r, new());
        return ComponentKinds.All.Where(k => k.Key == "muret").SelectMany(k => k.Sheets).SelectMany(g => g.Build(p, r, SheetOptions.Auto, new())).Select(s => s.Content).ToList();
    }

    [Fact]
    public void A_thin_line_stops_before_the_text_and_goes_on_after_it()
    {
        var d = new Sheet();
        d.L(new P2(0, 0), new P2(50, 0), Layers.Thin); d.L(new P2(0, -1.6), new P2(50, -1.6), Layers.Thin); d.L(new P2(20, -5), new P2(20, 5), Layers.Concrete);
        var t = d.T(new P2(20, 0), 2, "DERË", Layers.Text, HA.Left, VA.Middle);
        Assert.Equal(1, d.LineGaps(Drawing.Drawing.GapLayers));
        var thin = d.Items.OfType<Line>().Where(l => l.Layer == Layers.Thin).ToList();
        Assert.Equal(3, thin.Count);                                         // dy copa dhe nënvizimi i paprekur
        Assert.Equal(19.5, thin[0].B.X, 3); Assert.Equal(20 + t.Width + 0.5, thin[1].A.X, 3); Assert.Equal(50, thin[1].B.X, 3);
        Assert.Single(d.Items.OfType<Line>(), l => l.Layer == Layers.Concrete);
        Assert.Equal(0, d.LineGaps(Drawing.Drawing.GapLayers));                      // herën e dytë nuk ndryshon asgjë
    }

    [Fact]
    public void A_line_stops_at_the_number_in_a_circle_and_a_bent_leader_is_cut_too()
    {
        var d = new Sheet(); d.Bubble(new P2(10, 0), 7); d.L(new P2(0, 0), new P2(20, 0), Layers.Level);
        d.Add(new PLine(new[] { new P2(0, 10), new P2(20, 10), new P2(25, 15) }, false, Layers.Thin) { Note = "x" }); d.T(new P2(10, 10), 2, "110", Layers.Text, HA.Center, VA.Middle);
        Assert.Equal(2, d.LineGaps(Drawing.Drawing.GapLayers));
        var l = d.Items.OfType<Line>().Where(q => q.Layer == Layers.Level).ToList();
        Assert.Equal(new[] { 0.0, 8, 12, 20 }, l.SelectMany(q => new[] { Math.Round(q.A.X, 3), Math.Round(q.B.X, 3) }));
        Assert.Empty(d.Items.OfType<PLine>()); Assert.Equal(3, d.Items.OfType<Line>().Count(q => q.Note == "x"));
    }

    [Theory, InlineData("Walls"), InlineData("Plans")]
    public void No_thin_line_crosses_a_text_on_the_wall_sheets(string demo)
    {
        var p = demo == "Walls" ? Demo.Walls() : Demo.Plans(); var bad = new List<string>();
        foreach (var d in Walls(p, new Urim()))
        {
            var boxes = d.Items.OfType<Text>().Where(t => t.S.Trim().Length > 0).Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b); })
                         .Concat(d.Items.OfType<Dim>().Select(q => (S: q.Value, B: q.TextBox)))
                         .Select(q => (q.S, B: new Box(q.B.MinX + q.B.W * 0.12, q.B.MinY + q.B.H * 0.22, q.B.MaxX - q.B.W * 0.12, q.B.MaxY - q.B.H * 0.22))).ToList();
            foreach (var l in d.Items.OfType<Line>().Where(l => Drawing.Drawing.GapLayers.Contains(l.Layer) && (Math.Abs(l.A.X - l.B.X) < 1e-6 || Math.Abs(l.A.Y - l.B.Y) < 1e-6)))
            {
                var b = Box.Empty; l.Extend(ref b);
                bad.AddRange(boxes.Where(q => b.MaxX > q.B.MinX && b.MinX < q.B.MaxX && b.MaxY > q.B.MinY && b.MinY < q.B.MaxY).Select(q => $"{l.Layer} mbi '{q.S}' te ({q.B.Center.X:0}, {q.B.Center.Y:0})"));
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }

    /// <summary>Prerja nëpër dritare: horizontalet e parapetit dhe të brezit mbi dritare nuk kalojnë nëpër hapje; stafat dhe lidhëset rrinë në beton.</summary>
    [Fact]
    public void A_plan_section_through_a_window_has_no_bar_in_the_opening()
    {
        int gaps = 0; var bad = new List<string>();
        foreach (var d in Walls(Demo.Walls(), new Urim()))
            foreach (var g in d.Items.Where(i => i.Blk?.StartsWith("prerja", StringComparison.OrdinalIgnoreCase) == true).GroupBy(i => i.Blk))
            {
                var solid = g.OfType<Hatch>().Where(h => h.Layer == Layers.ConcreteFill).Select(h => Geo.BoundsOf(h.Boundary.ToList())).ToList();
                if (solid.Count < 2) continue;
                var all = Box.Empty; foreach (var b in solid) { all.Add(b.Min); all.Add(b.Max); }
                foreach (var pl in g.OfType<PLine>().Where(q => q.Layer is Layers.Bar or Layers.Stirrup))
                    for (int i = 0; i + 1 < pl.Pts.Count; i++)
                        foreach (var t in new[] { 0.25, 0.5, 0.75 })
                        {
                            var q = pl.Pts[i] + (pl.Pts[i + 1] - pl.Pts[i]) * t;
                            if (q.X < all.MinX || q.X > all.MaxX || q.Y < all.MinY || q.Y > all.MaxY) continue;   // skicat jashtë prerjes
                            gaps++;
                            if (!solid.Any(b => q.X > b.MinX - 0.3 && q.X < b.MaxX + 0.3 && q.Y > b.MinY - 0.3 && q.Y < b.MaxY + 0.3)) bad.Add($"{g.Key}: ({q.X:0}, {q.Y:0})");
                        }
            }
        Assert.True(gaps > 100, $"vetëm {gaps} pika");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }

    /// <summary>Numrat e brinjëve të stafës (edhe te anët vertikale të poligonit) rrinë jashtë vijës së stafës.</summary>
    [Fact]
    public void Side_lengths_stay_outside_the_stirrup()
    {
        var hex = Enumerable.Range(0, 6).Select(i => new P2(300 * Math.Cos(Math.PI / 6 + i * Math.PI / 3), 300 * Math.Sin(Math.PI / 6 + i * Math.PI / 3))).ToList();
        var set = new RebarSet { Dia = 8, Shape = "poligon", Curve = hex.Append(hex[0]).Select(q => new P3(q.X, q.Y, 0)).ToList() };
        var d = ColumnSheet.Sketch(1, set, hex, new Urim(), 0.05);
        var pts = d.Items.OfType<PLine>().First(q => q.Closed).Pts.ToList();
        var sides = d.Items.OfType<Text>().Where(t => t.H == 1.6).ToList();
        Assert.Equal(6, sides.Count);
        foreach (var t in sides) { var b = Box.Empty; t.Extend(ref b); Assert.False(Geo.Inside(pts, b.Center), $"{t.S} brenda stafës"); }
    }
}
