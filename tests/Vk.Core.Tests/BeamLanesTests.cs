using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shpërndarja e shufrave në gjerësi: simetrike, e barabartë dhe me një shufër në çdo kënd të stafës (EC2 8.5(1)).</summary>
public class BeamLanesTests
{
    static (VkProject P, List<BeamLine> L, Urim R) Wide(double b, double h, double[]? top = null, Action<Urim>? set = null)
    {
        var p = Demo.Beams(1); foreach (var e in p.Elements.Where(e => e.Cat == Cat.Beam)) { e.B = b; e.H = h; if (top is not null) e.Req = new Requirement { AsTop = top, AsBot = new[] { top[0] / 2, top[1], top[2] / 2 }, Source = "demo" }; }
        var r = Urim.Default.For(p.Info); set?.Invoke(r); Pipeline.Detail(p, r, new List<string>()); return (p, Beams.Lines(p), r);
    }

    /// <summary>Vendet e shufrave të drejta në prerjen s, sipër ose poshtë, pa anësoret.</summary>
    static List<double> At(BeamLine ln, double s, bool top)
    {
        double h = ln.SpanAt(s).H; var lng = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && x.Part != BeamPart.Side).ToList();
        return Checker.BarsIn(ln, lng, s).Where(q => q.Z > -h / 2 == top).Select(q => q.V).OrderBy(v => v).ToList();
    }

    [Theory]
    [InlineData(3, 3), InlineData(4, 2), InlineData(3, 2), InlineData(6, 4), InlineData(2, 5), InlineData(4, 7)]
    public void Extra_bars_are_shared_over_the_whole_width(int cont, int extra)
    {
        var at = BeamLanes.Even(310, cont); var room = Enumerable.Repeat(6, cont - 1).ToArray(); var n = BeamLanes.Share(at, room, extra);
        Assert.True(n.Zip(n.Reverse(), (a, b) => a == b).All(x => x), string.Join(",", n)); Assert.InRange(n.Max() - n.Min(), 0, 1 + (cont - 1) % 2); Assert.InRange(extra - n.Sum(), 0, 1);
    }

    /// <summary>Një hapësirë e vetme do stafa Ø10: këmbët e stafave në të gjitha hapësirat bien prapë te shufrat e linjës.</summary>
    [Theory]
    [InlineData(590, 300), InlineData(600, 300), InlineData(730, 250), InlineData(705, 350), InlineData(800, 300)]
    public void A_thicker_stirrup_in_one_span_keeps_a_bar_in_every_corner_of_the_others(double b, double h)
    {
        for (double most = 2200; most <= 4200; most += 500)
        {
            var p = Demo.Beams(1); foreach (var g in p.Elements.Where(e => e.Cat == Cat.Beam).GroupBy(e => Math.Abs(e.P1.X - e.P2.X) > Math.Abs(e.P1.Y - e.P2.Y))) { int i = 0; foreach (var e in g) { e.B = b; e.H = h; e.Req = new Requirement { AsTop = new[] { 600.0, 200, 600 }, AsBot = new[] { 300.0, 500, 300 }, AsShear = i++ == 0 ? most : 700 }; } }
            var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
            foreach (var ln in Beams.Lines(p))
            {
                foreach (var sp in ln.Spans) Assert.All(Checker.BeamSpan(p, ln, sp, r).Lines.Where(l => l.Name.StartsWith("Një shufër në çdo kënd")), l => Assert.True(l.Ok, $"{b}x{h} {most} {ln.Where} {sp.I}: {l.Value}"));
            }
        }
    }

    /// <summary>Hekuri poshtë te nyja ≥ gjysma e atij sipër (EC8 5.4.3.1.2(4)): shufra e shtuar nxë edhe kur copat mbivendosen atje, duke u vendosur mbi njëra-tjetrën.</summary>
    [Theory]
    [InlineData(400, 500, 400)] [InlineData(400, 500, 450)] [InlineData(350, 500, 400)] [InlineData(450, 450, 450)] [InlineData(450, 500, 400)]
    public void Half_of_the_top_steel_is_placed_at_the_bottom_of_every_joint(double b, double h, double column)
    {
        var bad = new List<string>(); int all = 0;
        for (double top = 1400; top <= 2000; top += 60)
            foreach (bool end in new[] { true, false })
            {
                var p = Demo.Beams(1); foreach (var c in p.Of(Cat.Column)) { c.B = column; c.H = column; } foreach (var e in p.Of(Cat.Beam)) { e.B = b; e.H = h; e.Req = new Requirement { AsTop = new[] { end ? 500 : top, 200, top }, AsBot = new[] { 300.0, 500, 300 }, AsShear = 700 }; }
                var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
                foreach (var ln in Beams.Lines(p)) foreach (var sp in ln.Spans) foreach (var l in Checker.BeamSpan(p, ln, sp, r).Lines.Where(l => l.Name.StartsWith("As,shtypur"))) { all++; if (!l.Ok) bad.Add($"{b}x{h} {top} {end} {ln.Where} {sp.I} {l.Name}: {l.Value}"); }
            }
        Assert.True(all > 100); Assert.True(bad.Count == 0, $"{bad.Count}/{all}: {string.Join(" | ", bad.Take(6))}");
    }

    [Theory]
    [InlineData(2, 6), InlineData(3, 6), InlineData(4, 6), InlineData(5, 6), InlineData(2, 4), InlineData(3, 4), InlineData(4, 8), InlineData(6, 8)]
    public void Thin_bars_take_the_corners_the_main_bars_leave(int n, int corners)
    {
        var (main, fit) = BeamLanes.Mixed(300, n, corners); Assert.Equal(n, main.Count); Assert.Equal(corners - (n - n % 2), fit.Count);
        Assert.Equal(-300, main[0], 1); Assert.Equal(300, main[^1], 1);
        foreach (var row in new[] { main, fit }) Assert.All(row, v => Assert.Contains(row, o => Math.Abs(o + v) < 0.5));
        Assert.Empty(fit.Where(v => main.Any(o => Math.Abs(o - v) < 5)));
    }

    [Theory]
    [InlineData(700, 300, 0), InlineData(700, 300, 1700), InlineData(700, 300, 2900), InlineData(1200, 300, 2600), InlineData(600, 300, 2100), InlineData(800, 600, 2600), InlineData(300, 500, 1500)]
    public void Every_stirrup_corner_holds_a_bar_and_the_row_is_symmetric(double b, double h, double need)
    {
        var (p, lines, r) = Wide(b, h, need > 0 ? new[] { need, need / 2, need } : null); var bad = new List<string>();
        foreach (var ln in lines.Where(l => l.Rebar.Any() && l.Spans.All(s => Math.Abs(s.B - b) < 1)))
            foreach (var sp in ln.Spans)
                for (double s = sp.Face0 + 20; s < sp.Face1; s += 250)
                    foreach (bool top in new[] { true, false })
                    {
                        var v = At(ln, s, top); int lap = v.Count(x => v.Any(o => o != x && Math.Abs(o - x) < 32)); if (v.Count == 0 || lap > 0) continue;
                        if (v.Select((x, i) => Math.Abs(x + v[^(i + 1)])).Max() > 3) bad.Add($"{ln.Axis} s {s:0} {(top ? "sipër" : "poshtë")} {string.Join(" ", v.Select(x => $"{x:0}"))}");
                    }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(6)));
        var lines2 = Pipeline.Check(p, r, new List<string>()).Where(c => c.Cat == Cat.Beam).SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Një shufër në çdo kënd")).ToList();
        Assert.NotEmpty(lines2); Assert.All(lines2, l => Assert.True(l.Ok, l.Full));
    }

    [Fact]
    public void Three_continuous_bars_with_extras_are_not_bunched_to_one_side()
    {
        var (_, lines, _) = Wide(700, 300, new[] { 2000.0, 700, 2000 }, r => { r.BeamCornerBars = false; });
        foreach (var ln in lines.Where(l => l.Rebar.Any(x => x.Part == BeamPart.TopExtra)))
            foreach (var x in ln.Supports.Where(x => x.S > ln.S0 + 300 && x.S < ln.S1 - 300))
            {
                var v = At(ln, x.S, true); if (v.Count < 4) continue; int left = v.Count(q => q < -1), right = v.Count(q => q > 1); Assert.Equal(left, right);
            }
    }

    [Fact]
    public void Without_thin_bars_every_corner_gets_a_main_bar()
    {
        var (_, lines, _) = Wide(700, 300, null, r => r.BeamFitDia = 0); Assert.DoesNotContain(lines.SelectMany(l => l.Rebar), x => BeamPart.IsFit(x.Part));
        foreach (var ln in lines.Where(l => l.Rebar.Any())) { var sp = ln.Spans[0]; Assert.True(At(ln, (sp.S0 + sp.S1) / 2, false).Count >= 6); }
        var thin = Wide(700, 300).L; Assert.Contains(thin.SelectMany(l => l.Rebar), x => x.Part == BeamPart.BotFit); Assert.True(Kg(thin) < 0.85 * Kg(lines));
    }
    static double Kg(List<BeamLine> l) => l.SelectMany(x => x.Rebar).Where(x => !BeamPart.IsStirrup(x.Part)).Sum(x => x.Count * x.BarLength * Urim.Area(x.Dia));

    [Fact]
    public void The_check_names_the_empty_corners()
    {
        var (p, _, r) = Wide(700, 300, null, r => { r.BeamCornerBars = false; }); r.BeamCornerBars = true;
        var l = Pipeline.Check(p, r, new List<string>()).Where(c => c.Cat == Cat.Beam).SelectMany(c => c.Lines).First(l => l.Name.StartsWith("Një shufër në çdo kënd") && !l.Ok);
        Assert.Contains("mungon", l.Value); Assert.Contains("montimi", l.Fix);
    }
}
