using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Elementët e njëjtë marrin të njëjtin numër: dy stafat e brendshme të traut të gjerë janë një pozicion me dy copë për çdo hap.</summary>
public class BeamTiePositionTests
{
    [Fact]
    public void Equal_inner_stirrups_share_one_position_and_are_all_drawn()
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (var x in new[] { 0.0, 6000 })
            p.Elements.Add(new Element { Id = $"C{x}", Cat = Cat.Column, B = 500, H = 800, P1 = new P3(x, 0, 0), P2 = new P3(x, 0, 3000), BaseLevel = "PERDHE", TopLevel = "KATI 1" });
        p.Elements.Add(new Element { Id = "B1", Cat = Cat.Beam, B = 700, H = 300, P1 = new P3(0, 0, 3000), P2 = new P3(6000, 0, 3000), BaseLevel = "KATI 1" });
        var r = Urim.Default.For(p.Info);
        var log = new List<string>();
        Pipeline.Detail(p, r, log);
        var g = Assert.Single(Beams.Group(Beams.Lines(p)));
        var ties = g.Positions.Where(q => q.Role == BarRole.Stirrup).ToList();
        // stafa e jashtme dhe e brendshmja: dy pozicione, e brendshmja dy copë për çdo stafë të jashtme
        Assert.Equal(2, ties.Count);
        var (outer, inner) = (ties.MaxBy(q => q.Length)!, ties.MinBy(q => q.Length)!);
        Assert.Equal(2 * outer.PerElement, inner.PerElement);
        Assert.Equal(g.Rep.Rebar.Where(x => BeamPart.IsStirrup(x.Part)).Sum(x => x.Count), ties.Sum(q => q.PerElement));
        // te vendosja vizatohen të tria stafat, me dy numra
        var s = Pipeline.BeamSheets(p, r, log).Single();
        var lay = s.Content.Items.OfType<Text>().Single(t => t.S.StartsWith("vendosja "));
        var blk = s.Content.Items.Where(q => q.Blk == lay.Blk).ToList();
        var c = blk.OfType<PLine>().Single(q => q.Closed && q.Layer == Layers.Concrete).Pts;
        bool In(P2 q) => q.X > c.Min(a => a.X) && q.X < c.Max(a => a.X) && q.Y > c.Min(a => a.Y) && q.Y < c.Max(a => a.Y);
        Assert.Equal(3, blk.OfType<PLine>().Count(q => q.Closed && q.Layer == Layers.Stirrup && q.Pts.All(In)));
    }
}
