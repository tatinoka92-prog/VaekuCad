using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Te mbështetja e pjerrët (qoshja e dy mureve me kënd, kolona e rrotulluar ose e rrumbullakët) betoni mbaron për çdo shufër në një vend tjetër. Shufrat e së njëjtës
/// pjesë mbarojnë bashkë, jo me 5–15 cm ndryshim nga njëra-tjetra, dhe mbeten në beton me ankorimin e tyre.
/// </summary>
public class BeamTidyTests
{
    readonly ITestOutputHelper output;
    public BeamTidyTests(ITestOutputHelper o) => output = o;

    static List<P3> Rect(double x0, double y0, double x1, double y1, double z) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };

    /// <summary>Një hapësirë: majtas mbështetja e pjerrët, djathtas kolona 80x50.</summary>
    static VkProject One(string left, double b, double h, double len)
    {
        var p = new VkProject(); p.Levels.AddRange(new[] { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } });
        void Wall(string id, double x, double y) => p.Elements.Add(new() { Id = id, Cat = Cat.Wall, Type = "M", BaseLevel = "PERDHE", B = 250, H = 3000, P1 = new(x, y, 0), P2 = new(0, 0, 0) });
        void Col(string id, double x, double bc, double hc, double angle) => p.Elements.Add(new() { Id = id, Cat = Cat.Column, Mark = id, Type = "K", BaseLevel = "PERDHE", B = bc, H = hc, Angle = angle, P1 = new(x, 0, 0), P2 = new(x, 0, 3000) });
        if (left == "qoshe") { Wall("M1", -3560, 1320); Wall("M2", -660, -1780); }
        else if (left == "rreth") { Col("K1", 0, 900, 0, 0); p.Elements[^1].Profile = new() { Kind = ShapeKind.Circle, D = 900 }; }
        else Col("K1", 0, 900, 500, Math.PI / 5);
        Col("K9", len, 800, 500, 0);
        p.Elements.Add(new() { Id = "B1", Cat = Cat.Beam, Type = "T", BaseLevel = "KATI 1", B = b, H = h, P1 = new(0, 0, 3000), P2 = new(len, 0, 3000) });
        p.Elements.Add(new() { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", BaseLevel = "PERDHE", B = 600, Outline = Rect(-4500, -4500, len + 1500, 4500, 0) });
        p.Elements.Add(new() { Id = "S1", Cat = Cat.Slab, Type = "S20", BaseLevel = "KATI 1", B = 200, Outline = Rect(-400, -2000, len + 400, 2000, 3000) }); return p;
    }

    [Theory]
    [InlineData("qoshe", 1200, 300, 7000)]
    [InlineData("kolonë", 700, 300, 6000)]
    [InlineData("kolonë", 400, 600, 7000)]
    [InlineData("rreth", 700, 400, 6500)]
    public void BarsOfOnePartEndTogether(string left, double b, double h, double len)
    {
        var p = One(left, b, h, len); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); var ln = Beams.Lines(p).Single();
        var long1 = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && x.Part is not (BeamPart.TopExtra or BeamPart.BotExtra)).ToList(); Assert.NotEmpty(long1);
        foreach (var x in ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part))) output.WriteLine($"{x.Part} {x.Count}Ø{x.Dia} L={x.Length:0} {ln.PlanOf(x.Curve.MinBy(q => ln.PlanOf(q))):0}..{ln.PlanOf(x.Curve.MaxBy(q => ln.PlanOf(q))):0} v {ln.VOf(x.Curve[0]):0}");
        // pjesa e drejtë është e njëjtë; këmba mund të jetë më e gjatë vetëm aty ku poshtë ka mur ose kolonë për ta mbajtur
        double Flat(RebarSet x) { var s = x.Curve.Select(q => ln.PlanOf(q)).ToList(); return Math.Round(s.Max() - s.Min()); }
        foreach (var g in long1.GroupBy(x => (x.Part, x.Dia)))
        {
            var l = g.Select(Flat).Distinct().OrderBy(x => x).ToList(); Assert.True(l.Count == 1, $"{g.Key.Part} Ø{g.Key.Dia}: {string.Join(" / ", l)}"); Assert.True(g.Select(x => Math.Round(x.Length)).Distinct().Count() <= 2); Assert.All(g, x => Assert.Equal(0, Math.Round(x.Length) % r.LengthStep));
        }
        // mbeten në beton dhe asnjë kontroll ankorimi nuk prishet
        var bad = InsideConcreteTests.Faults(p, r, 15); foreach (var x in bad) output.WriteLine(x); Assert.Empty(bad);
        Assert.DoesNotContain(ln.Spans.SelectMany(s => Checker.BeamSpan(p, ln, s, r).Lines), l => !l.Ok && l.Name.Contains("Ankorim"));
    }
}
