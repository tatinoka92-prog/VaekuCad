using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Hapësira e fundit më e shkurtër se mbivendosja: shufrat sipër bashkohen aty ku l0 nxihet e plotë, jo te fundi i trarit.</summary>
public class BeamShortSpanTests
{
    /// <summary>Tra 30x60 mbi dy kolona 50x80, që vazhdon <paramref name="tail"/> mm deri te një tra tërthor.</summary>
    static VkProject Project(double span, double tail)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "PROVE", Object = "PROVE", Concrete = "C35/45" } }; int id = 1;
        p.Grids.Add(new Grid { Name = "1", A = new P2(0, -1500), B = new P2(0, span + 3000) }); p.Grids.Add(new Grid { Name = "A", A = new P2(-4500, 0), B = new P2(4500, 0) }); p.Grids.Add(new Grid { Name = "B", A = new P2(-4500, span), B = new P2(4500, span) });
        p.Levels.Add(new Level { Name = "THEMELI", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        void Col(double x, double y, double b, double h) => p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = $"K {b / 10}x{h / 10}", B = b, H = h, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000), BaseLevel = "THEMELI", TopLevel = "KATI 1" });
        void Beam(P2 a, P2 b) => p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = "T 30x60", B = 300, H = 600, P1 = new P3(a.X, a.Y, 3000), P2 = new P3(b.X, b.Y, 3000) });
        Col(0, 0, 500, 800); Col(0, span, 500, 800); Col(-3000, span + tail, 500, 500); Col(3000, span + tail, 500, 500);
        Beam(new P2(0, 0), new P2(0, span)); Beam(new P2(0, span), new P2(0, span + tail)); Beam(new P2(-3000, span + tail), new P2(3000, span + tail));
        return p;
    }

    [Theory]
    [InlineData(7200, 1062)]
    [InlineData(7200, 1500)]
    [InlineData(7200, 2200)]
    [InlineData(11500, 1062)]
    public void Laps_keep_their_full_length_next_to_a_short_span(double span, double tail)
    {
        var p = Project(span, tail); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        foreach (var c in Pipeline.Check(p, r, new List<string>()).Where(c => c.Cat == Cat.Beam)) Assert.True(c.Verdict == "KALON", $"{c.Mark} {c.Where}: {string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Line))}");
        var ln = Beams.Lines(p).Single(l => l.Spans.Count == 2);
        foreach (var part in new[] { BeamPart.TopCont, BeamPart.BotCont })
        {
            var pcs = ln.Rebar.Where(x => x.Part == part).Distinct().Select(x => (A: x.Curve.Min(q => ln.SOf(q)), B: x.Curve.Max(q => ln.SOf(q)), x.Dia, x.BarLength)).OrderBy(x => x.A).ToList();
            Assert.True(pcs[0].A < 0 && pcs[^1].B > span + tail); Assert.All(pcs, x => Assert.True(x.BarLength <= r.MaxBarLength));
            for (int i = 1; i < pcs.Count; i++) Assert.True(pcs[i - 1].B - pcs[i].A >= r.BeamLap(pcs[i].Dia, part == BeamPart.TopCont, 600) - 5, $"{part}: {pcs[i - 1].B - pcs[i].A:0}");
        }
    }

    [Fact]
    public void The_foot_detail_names_the_transfer_beam()
    {
        var p = Demo.PlantedOnBeams(); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var groups = Columns.Group(Columns.Stacks(p, r)); var seen = new HashSet<bool>();
        foreach (var g in groups)
            foreach (var j in ColumnSheet.Joints(g, false).Where(j => j.Kind == ColumnSheet.JointKind.Base))
            {
                var texts = ColumnSheet.JointDetail(j, "N1", new() { j }, 25).Items.OfType<Text>().Select(t => t.S).ToList(); seen.Add(g.Rep.OnTransferBeam);
                Assert.Contains(texts, t => t.EndsWith(g.Rep.OnTransferBeam ? "këmbë në traun transferues" : "këmbë në themel"));
            }
        Assert.Equal(2, seen.Count);
    }
}
