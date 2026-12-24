using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trarët e themelit (T i përmbysur) mbi tokë elastike, dhe trarët lidhës me kolonat e tyre.</summary>
public class GroundBeamTests
{
    static readonly Lazy<VkProject> P = new(() => { var p = Demo.GroundBeams(); Pipeline.Detail(p, Urim.Default, new List<string>()); return p; });
    static List<BeamLine> Lines(VkProject p) => Beams.Lines(p).Where(l => l.Elements.Any(Footings.IsRib)).ToList();

    [Fact]
    public void Long_beam_with_one_column_gives_the_analytic_moment_and_pressure()
    {
        // trau i pafundëm mbi tokë elastike: M(x) = P/(4λ)·e^(−λx)·(cos λx − sin λx), σ0 = P·λ/(2b), λ = ⁴√(k·b/(4EI))
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "THEMELI", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        p.Elements.Add(new Element { Id = "B1", Cat = Cat.Beam, Type = "TRA THEMELI 50x50", B = 500, H = 500, P1 = new P3(0, 0, 0), P2 = new P3(40000, 0, 0) });
        p.Elements.Add(new Element
        {
            Id = "C1", Cat = Cat.Column, Type = "K 30x30", B = 300, H = 300, P1 = new P3(20000, 0, 0), P2 = new P3(20000, 0, 3000),
            Req = new Requirement { NEd = 1000, Source = "test" },
        });
        var r = Urim.Default.For(p.Info);
        PileDesign.Normalize(p);
        GroundBeams.Solve(p, r);
        var g = p.Elements[0].Ground!;
        double e = 22000 * Math.Pow((r.Fck + 8) / 10.0, 0.3), i = Math.Pow(500, 4) / 12, ks = r.SoilKs * 1e-6;
        double L(double f) => Math.Pow(ks * f * 500 / (4 * e * i), 0.25);
        double l = L(0.5), x = 150, m = 1e6 / (4 * l) * Math.Exp(-l * x) * (Math.Cos(l * x) - Math.Sin(l * x)) / 1e6;
        Assert.InRange(g.Spans.Max(s => s.MBot), m * 0.98, m * 1.02);
        double sig = 1e6 * L(1) / (2 * 500) * 1000;
        Assert.InRange(g.SigmaMax, sig * 0.98, sig * 1.02);
        Assert.Equal(1000, g.NSum, 1);
    }

    [Fact]
    public void Ribs_and_wings_are_recognised_and_ties_and_rafts_are_not()
    {
        var p = P.Value;
        Assert.All(p.Of(Cat.Beam), b => Assert.True(Footings.IsRib(b)));
        Assert.All(p.Of(Cat.Foundation), f => Assert.True(Footings.IsStrip(f)));
        var g = p.Of(Cat.Beam).First().Ground!;
        Assert.Equal(1000, g.H, 0); Assert.Equal(400, g.Hf, 0); Assert.Equal(1500, g.Bf, 0); Assert.Equal(0, g.Off, 0);
        foreach (var q in new[] { Demo.Footings(), Demo.Raft(), Demo.Piles(), Demo.Beams(), Demo.Plans() })
        {
            PileDesign.Normalize(q);
            Assert.DoesNotContain(q.Elements, Footings.IsRib);
        }
    }

    [Fact]
    public void Grillage_carries_every_column_once()
    {
        var p = P.Value; var lines = Lines(p);
        double n = p.Of(Cat.Column).Where(c => Math.Abs(c.P1.Z + 3000) < 1).Sum(c => c.Req!.NEd);
        Assert.InRange(lines.Sum(l => l.Elements[0].Ground!.NSum), n * 0.995, n * 1.005);
        // simetria: aksi A = aksi C, aksi 1 = aksi 4
        double Of(string ax) => lines.First(l => l.Axis == ax).Elements[0].Ground!.Spans.Max(s => s.MBot);
        Assert.Equal(Of("A"), Of("C"), 1); Assert.Equal(Of("1"), Of("4"), 1);
        Assert.All(lines, l => Assert.True(l.Elements[0].Ground!.SigmaMin > 0));
    }

    [Fact]
    public void Ribs_are_detailed_upside_down_and_pass_every_check()
    {
        var p = P.Value;
        foreach (var ln in Lines(p))
        {
            Assert.True(Beams.Flips(ln));
            Assert.All(ln.Supports, s => Assert.Equal(SupportKind.Column, s.Kind));
            Assert.StartsWith("TT", Mark(p, ln));
            double top = ln.Z, bot = top - 1000;
            Assert.All(ln.Rebar.SelectMany(x => x.Curve), q => Assert.InRange(q.Z, bot + p.Info.CoverFoundation, top - p.Info.CoverFoundation));
            // hekuri i vazhduar i poshtëm është pranë fundit, i sipërmi pranë majës
            Assert.All(ln.Rebar.Where(x => x.Part == BeamPart.BotCont), x => Assert.True(x.Curve.Min(q => q.Z) < bot + 120));
            Assert.All(ln.Rebar.Where(x => x.Part == BeamPart.TopCont), x => Assert.True(x.Curve.Max(q => q.Z) > top - 120));
            foreach (var part in new[] { BeamPart.BotCont, BeamPart.TopCont })
                foreach (var sp in ln.Spans)
                    Assert.True(ln.Rebar.Where(x => x.Part == part && x.Curve.Min(ln.SOf) <= sp.Mid && x.Curve.Max(ln.SOf) >= sp.Mid).Sum(x => x.Count * Math.PI * x.Dia * x.Dia / 4)
                                >= 0.004 * sp.B * (sp.H - 100));
        }
        var bad = Checker.Run(p, Urim.Default).SelectMany(c => c.Lines.Where(l => !l.Ok).Select(l => $"{c.Mark} {c.Where}: {l.Name} {l.Value} {l.Limit}")).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        Assert.Contains(Checker.Run(p, Urim.Default, Cat.Beam).SelectMany(c => c.Lines), l => l.Name == "Momenti mbi tokë elastike");
    }

    static string Mark(VkProject p, BeamLine ln) { var all = Beams.Lines(p); Beams.Group(all); return all.First(l => l.Id == ln.Id).Mark; }

    [Fact]
    public void Bigger_column_load_puts_more_steel_at_the_bottom_under_the_columns()
    {
        var p = Demo.GroundBeams();
        foreach (var c in p.Of(Cat.Column)) c.Req!.NEd *= 2;
        Pipeline.Detail(p, Urim.Default, new List<string>());
        double As(BeamLine ln, bool bottom, double s) => ln.Rebar.Where(x => x.Part.Length > 0 && x.Part is not (BeamPart.Stirrup or BeamPart.Side or BeamPart.Hanger)
            && x.Curve.Min(ln.SOf) <= s && x.Curve.Max(ln.SOf) >= s && (x.Curve.Average(q => q.Z) < ln.Z - 500) == bottom).Sum(x => x.Count * Math.PI * x.Dia * x.Dia / 4);
        var b = Lines(p).First(l => l.Axis == "2");
        var sup = b.Supports[1];
        Assert.True(As(b, true, sup.S) >= b.Elements[0].Ground!.Spans.Max(x => x.Req.BotI) - 1);
        Assert.Contains(b.Rebar, x => x.Part == BeamPart.BotExtra);
        Assert.DoesNotContain(b.Rebar, x => x.Part == BeamPart.TopExtra);
    }

    [Fact]
    public void Column_starters_go_down_to_the_wing_and_sheets_show_the_inverted_t()
    {
        var p = P.Value; var r = Urim.Default;
        foreach (var s in Columns.Stacks(p, r))
        {
            Assert.Equal("themel", s.SupportKind);
            Assert.Equal(-3000, s.FoundTop, 0); Assert.Equal(-4000, s.FoundBot, 0);
        }
        var (pads, strips) = Footings.Run(p, r.For(p.Info));
        Assert.Empty(pads);
        Assert.Equal(7, strips.Sum(x => x.Ids.Count));
        Assert.All(strips, f => { Assert.Equal(600, f.RibH, 0); Assert.Equal(500, f.WallT, 0); Assert.False(f.Fail); });
        Assert.Equal(new[] { 1200.0, 1500, 1800 }, strips.Select(f => f.Lv).OrderBy(x => x));
    }

    [Fact]
    public void Tie_beams_find_the_columns_standing_on_their_footings()
    {
        var p = Demo.Footings(); PileDesign.Normalize(p);
        var ties = Beams.Lines(p).Where(l => l.Elements.All(Footings.IsTie)).ToList();
        Assert.NotEmpty(ties);
        Assert.All(ties, l => Assert.Contains(l.Supports, s => s.Kind == SupportKind.Column));
        var a1 = ties.First(l => l.Axis == "1");
        Assert.Equal(3, a1.Supports.Count(s => s.Kind == SupportKind.Column));
        Assert.True(a1.Spans.Max(s => s.L) < 7000);
    }

    [Theory]
    [InlineData("Sipër, të vazhdueshëm", "Poshtë, të vazhdueshëm")]
    [InlineData("As sipër te mbështetja", "As poshtë te mbështetja")]
    [InlineData("shufrat e poshtme dhe të sipërme", "shufrat e sipërme dhe të poshtme")]
    [InlineData("stafa Ø8/10–20", "stafa Ø8/10–20")]
    public void Words_top_and_bottom_swap(string a, string b)
    {
        Assert.Equal(b, Beams.FlipWords(a));
        Assert.Equal(a, Beams.FlipWords(b));
    }
}
