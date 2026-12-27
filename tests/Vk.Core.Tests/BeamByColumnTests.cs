using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Trau që kalon anash kolonës dhe takon aty trarin tërthor që mbështetet mbi të: vendi është mbështetje, jo mes i hapësirës
/// (dy trarë me të njëjtën lartësi, kolona 10 cm larg faqes së traut).
/// </summary>
public class BeamByColumnTests
{
    /// <summary>Trau gjatësor 30x60 te x = 0, 7 + 5.4 m; kolona e mesit 50x80 me aksin <paramref name="off"/> mm larg tij, mbi trarin tërthor.</summary>
    static VkProject Project(double off, double cross = 600)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "PROVE", Object = "PROVE", Concrete = "C35/45" } }; int id = 1;
        p.Grids.Add(new Grid { Name = "2", A = new P2(-off, -1500), B = new P2(-off, 14000) });
        foreach (var (n, y) in new[] { ("A", 0.0), ("B", 7000.0), ("C", 12400.0) }) p.Grids.Add(new Grid { Name = n, A = new P2(-7000, y), B = new P2(7000, y) });
        p.Levels.Add(new Level { Name = "THEMELI", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        void Col(double x, double y) => p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K 50x80", B = 500, H = 800, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000), BaseLevel = "THEMELI", TopLevel = "KATI 1" });
        void Beam(string name, P2 a, P2 b, double h = 600) => p.Elements.Add(new Element { Id = name, Cat = Cat.Beam, Type = $"T 30x{h / 10}", B = 300, H = h, P1 = new P3(a.X, a.Y, 3000), P2 = new P3(b.X, b.Y, 3000) });
        Col(0, 0); Col(0, 12400); Col(-off, 7000); Col(-6000, 7000); Col(6000, 7000);
        Beam("G1", new(0, 0), new(0, 7000)); Beam("G2", new(0, 7000), new(0, 12400));
        Beam("X1", new(-6000, 7000), new(-off, 7000), cross); Beam("X2", new(-off, 7000), new(6000, 7000), cross);
        return p;
    }

    /// <summary>Trau mes dy trarëve nuk ka asnjë aks te mbështetjet: titulli merr aksin më të afërt, jo kllapa bosh.</summary>
    [Fact]
    public void A_beam_between_beams_has_a_place_in_its_title()
    {
        var p = Project(0); p.Elements.Add(new Element { Id = "Z1", Cat = Cat.Beam, Type = "T 30x60", B = 300, H = 600, P1 = new P3(3000, 7000, 3000), P2 = new P3(3000, 10000, 3000) }); p.Elements.Add(new Element { Id = "Z2", Cat = Cat.Beam, Type = "T 30x60", B = 300, H = 600, P1 = new P3(0, 10000, 3000), P2 = new P3(6000, 10000, 3000) });
        var r = Urim.Default.For(p.Info); var log = new List<string>(); Pipeline.Detail(p, r, log); var t = Pipeline.BeamSheets(p, r, log).SelectMany(s => s.Content.Items).OfType<Text>().Select(x => x.S).Where(x => x.StartsWith("ARMIMI I TRAUT")).ToList(); Assert.NotEmpty(t); Assert.DoesNotContain(t, x => x.Contains("()"));
        Assert.DoesNotContain(Pipeline.Check(p, r, log).SelectMany(c => c.Lines), l => l.Name.Contains("nyjen  "));
    }

    static BeamLine Long(VkProject p) => Beams.Lines(p).Single(l => l.Elements.Any(e => e.Id == "G1"));

    [Theory]
    [InlineData(500, 600, true)]    // faqja e kolonës 10 cm nga trau (−500 + 250 = −250, trau deri te −150)
    [InlineData(700, 600, true)]    // 30 cm
    [InlineData(1200, 600, false)]  // 80 cm: trarët e barabartë mbajnë njëri-tjetrin, nuk ka mbështetje
    [InlineData(500, 300, false)]   // trari tërthor i sheshtë nuk e mban trarin 60 cm
    public void A_beam_beside_a_column_is_held_by_the_crossing_beam(double off, double cross, bool held)
    {
        var ln = Long(Project(off, cross));
        Assert.Equal(held ? 2 : 1, ln.Spans.Count);
        if (!held) return;
        var mid = ln.Spans[0].Right!; Assert.Equal(SupportKind.Beam, mid.Kind); Assert.Equal(300, mid.W, 1); Assert.False(mid.Critical);
        Assert.Equal(7000, mid.S - ln.Spans[0].Left!.S, 1);
        var x = Beams.Lines(Project(off, cross)).Single(l => l.Elements.Any(e => e.Id == "X2")); Assert.Equal(2, x.Spans.Count); Assert.Single(x.Carried);
    }

    [Fact]
    public void The_two_spans_are_reinforced_and_pass()
    {
        var p = Project(500); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>()); var ln = Long(p);
        foreach (var c in Pipeline.Check(p, r, new List<string>()).Where(c => c.Cat == Cat.Beam)) Assert.True(c.Verdict == "KALON", $"{c.Mark} {c.Where}: {string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Line))}");
        // hekuri sipër kalon pa ndërprerje mbi mbështetjen e mesit; stafat varëse te trau tërthor
        double s = ln.Spans[0].S1; Assert.Contains(ln.Rebar.Where(x => x.Part == BeamPart.TopCont), x => x.Curve.Min(q => ln.SOf(q)) < s - 300 && x.Curve.Max(q => ln.SOf(q)) > s + 300);
        Assert.Contains(Beams.Lines(p).Single(l => l.Elements.Any(e => e.Id == "X2")).Rebar, x => x.Part == BeamPart.Hanger);
        // të dy copat kanë emrin e hapësirës së vet në plan
        var names = PlanSheet.Floors(p, r).SelectMany(f => f.Beams).ToDictionary(b => b.Id, b => b.Label); Assert.EndsWith("-1", names["G1"]); Assert.EndsWith("-2", names["G2"]);
    }

    [Fact]
    public void Every_piece_inside_one_span_has_the_name_of_the_span()
    {
        var p = Project(1200); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var b = PlanSheet.Floors(p, r).SelectMany(f => f.Beams).Single(x => x.Id is "G1" or "G2"); Assert.Equal(new[] { "G1", "G2" }, b.Also.Prepend(b.Id).Order());
        var names = CutNames.From(p, r); Assert.All(new[] { "G1", "G2" }, id => Assert.Equal(b.Label, names.Of(p.Elements.Single(e => e.Id == id)).Mark));
    }
}
