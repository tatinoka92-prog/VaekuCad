using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trarët pa mbështetje lajmërohen; seksioni që ndryshon përgjatë linjës shkruhet te çdo hapësirë në plan.</summary>
public class BeamEndsTests
{
    static VkProject Row() => Demo.LongBeam(3);
    static Element Last(VkProject p) => p.Of(Cat.Beam).Where(e => Math.Abs(e.P1.Y) < 1 && Math.Abs(e.P2.Y) < 1).MaxBy(e => Math.Max(e.P1.X, e.P2.X))!;
    static void Stretch(VkProject p, double by) { var e = Last(p); if (e.P2.X > e.P1.X) e.P2 = new P3(e.P2.X + by, e.P2.Y, e.P2.Z); else e.P1 = new P3(e.P1.X + by, e.P1.Y, e.P1.Z); }

    [Fact]
    public void A_beam_that_ends_at_its_columns_has_no_warning() => Assert.Empty(BeamEnds.Warnings(Row()));

    [Fact]
    public void A_long_free_end_a_short_stub_and_a_beam_without_any_support_are_reported()
    {
        var p = Row(); Stretch(p, 3500);
        var w = Assert.Single(BeamEnds.Warnings(p)); Assert.StartsWith(Pipeline.Warn, w); Assert.Contains("3.25 m pa mbështetje", w); Assert.Contains("A/4", w);
        Assert.Contains(w, Pipeline.ModelWarnings(p, new Urim()));

        p = Row(); Stretch(p, 650); w = Assert.Single(BeamEnds.Warnings(p)); Assert.Contains("del 40 cm jashtë", w);
        // konsola e zakonshme (1.75 m) dhe trau që mbaron te faqja e kolonës nuk janë gabim
        p = Row(); Stretch(p, 2000); Assert.Empty(BeamEnds.Warnings(p));
        p = Row(); Stretch(p, 250); Assert.Empty(BeamEnds.Warnings(p));

        p = Row(); var b = Last(p); p.Elements.Add(new Element { Id = "vetem", Cat = Cat.Beam, Type = b.Type, B = b.B, H = b.H, P1 = new P3(2000, 3000, b.P1.Z), P2 = new P3(4500, 3000, b.P1.Z), BaseLevel = b.BaseLevel });
        w = Assert.Single(BeamEnds.Warnings(p)); Assert.Contains("tra pa mbështetje", w); Assert.Contains("2.50 m", w);
    }

    [Fact]
    public void A_section_that_changes_along_the_line_is_written_even_on_the_short_span()
    {
        var p = Row(); double x1 = 6000, x2 = 12000, to = 7500;
        P3 M(P3 q) => Math.Abs(q.X - x2) < 1 ? new P3(to, q.Y, q.Z) : q;
        foreach (var e in p.Elements) { e.P1 = M(e.P1); e.P2 = M(e.P2); }
        foreach (var g in p.Grids.Where(g => Math.Abs(g.A.X - x2) < 1 && Math.Abs(g.B.X - x2) < 1)) { g.A = new P2(to, g.A.Y); g.B = new P2(to, g.B.Y); }
        foreach (var e in p.Of(Cat.Beam).Where(e => Math.Abs((e.P1.X + e.P2.X) / 2 - (x1 + to) / 2) < 1)) { e.H -= 100; e.Type += " i ulët"; }
        var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var all = Pipeline.PlanSheets(p, r, new List<string>()).SelectMany(s => s.Content.Items.OfType<Text>()).Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.S, @"^T\d+-\d+")).ToList();
        Assert.NotEmpty(all); Assert.All(all, t => Assert.Matches(@"^T\d+-\d+ \d+x\d+", t.S)); Assert.All(all, t => Assert.True(t.H > 1.75, $"{t.S}: {t.H} mm"));
        Assert.Equal(2, all.Where(t => t.S.StartsWith("T1-")).Select(t => t.S.Split(' ')[1]).Distinct().Count());
    }
}
