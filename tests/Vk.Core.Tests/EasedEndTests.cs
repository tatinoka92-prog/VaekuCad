using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Trarët e gjerë dhe të hollë te kolona e ngushtë, te muri tërthor dhe te qoshja e dy mureve, kur forcat janë ende vlerësim: shtesat rrinë mbi kolonë, momenti që
/// skaji nuk e mban dot shkon te mesi i hapësirës (EC2 5.5) dhe kontrolli thotë të njëjtën gjë te fleta dhe te dritarja "Armimi".
/// </summary>
public class EasedEndTests
{
    readonly ITestOutputHelper output;
    public EasedEndTests(ITestOutputHelper o) => output = o;

    /// <summary>Një hapësirë 7 m: majtas kolona ose muri, djathtas kolona 80x50; soleta 20 cm e ngarkon.</summary>
    static VkProject One(double b, double h, Action<VkProject> left, double len = 7000)
    {
        var p = new VkProject(); p.Levels.AddRange(new[] { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } });
        left(p); p.Elements.Add(Col("K9", len, 0, 800, 500)); p.Elements.Add(Beam("B1", 0, 0, len, 0, b, h));
        p.Elements.Add(new() { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", BaseLevel = "PERDHE", B = 600, Outline = Rect(-1500, -4500, len + 1500, 4500, 0) });
        p.Elements.Add(new() { Id = "S1", Cat = Cat.Slab, Type = "S20", BaseLevel = "KATI 1", B = 200, Outline = Rect(-125, -2000, len + 400, 2000, 3000) }); return p;
    }
    static List<P3> Rect(double x0, double y0, double x1, double y1, double z) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
    static Element Col(string id, double x, double y, double b, double h) => new() { Id = id, Cat = Cat.Column, Mark = "K1", Type = "K", BaseLevel = "PERDHE", B = b, H = h, P1 = new(x, y, 0), P2 = new(x, y, 3000) };
    static Element Beam(string id, double x, double y, double x2, double y2, double b, double h) => new() { Id = id, Cat = Cat.Beam, Type = "T", BaseLevel = "KATI 1", B = b, H = h, P1 = new(x, y, 3000), P2 = new(x2, y2, 3000) };
    static Element Wall(string id, double x, double y, double x2, double y2, double t) => new() { Id = id, Cat = Cat.Wall, Type = "M", BaseLevel = "PERDHE", B = t, H = 3000, P1 = new(x, y, 0), P2 = new(x2, y2, 0) };
    static BeamLine Line(VkProject p) => Beams.Lines(p).Single(l => l.Elements.Any(e => e.Id == "B1"));
    List<CheckLine> Bad(VkProject p, Urim r) { var ln = Line(p); var bad = ln.Spans.SelectMany(s => Checker.BeamSpan(p, ln, s, r).Lines).Where(l => !l.Ok).ToList(); foreach (var l in bad) output.WriteLine($"{l.Name}: {l.Value} / {l.Limit}"); return bad; }
    static IEnumerable<double> Lanes(BeamLine ln, RebarSet x) { double v = (x.Curve[0].XY - ln.A).Dot(ln.V), d = x.Dist.XY.Dot(ln.V); return Enumerable.Range(0, Math.Max(1, x.Count)).Select(i => v + (x.Count > 1 ? d * i / (x.Count - 1) : 0)); }

    /// <summary>Qoshja e dy mureve 25: muri tërthor mban vetëm gjysmën e gjerësisë së traut.</summary>
    static void Corner(VkProject p) { p.Elements.Add(Wall("M1", 0, 0, 0, 4000, 250)); p.Elements.Add(Wall("M2", 0, 0, -1400, 0, 250)); }
    static void Cross(VkProject p) => p.Elements.Add(Wall("M1", 0, -3000, 0, 3000, 250));

    [Fact]
    public void TheExtraBarsAtAnEndColumnAreOverTheColumn()
    {
        var p = One(1200, 300, p => p.Elements.Add(Col("K1", 0, 0, 800, 500))); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); var ln = Line(p);
        var extra = ln.Rebar.Where(x => x.Part == BeamPart.TopExtra).ToList(); Assert.NotEmpty(extra);
        // kolona 80x50 e shtrirë përgjatë traut: 50 cm anash tij, pa mbulesën, stafën dhe gjysmën e shufrës
        foreach (var x in extra) foreach (double v in Lanes(ln, x)) Assert.True(Math.Abs(v) <= 250 - 30 - 8, $"{x.Part} Ø{x.Dia} v = {v:0}");
    }

    [Fact]
    public void AWallAsWideAsTheBeamHoldsTheWholeMoment()
    {
        var p = One(1200, 300, Cross); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); Assert.Empty(Bad(p, r)); Assert.Equal(1, Line(p).Spans[0].Req.Ease);
    }

    [Fact]
    public void TheMomentAThinWallCannotHoldGoesToTheSpan()
    {
        var p = One(1200, 300, Corner); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); Assert.Empty(Bad(p, r));
        var ln = Line(p); var s = ln.Spans[0]; Assert.False(BeamAnchor.Hinge(ln, s.Left!)); output.WriteLine($"ulja {s.Req.Ease:0.00}: {s.Req.TopI:0}/{s.Req.BotM:0}/{s.Req.TopJ:0}"); Assert.InRange(s.Req.Ease, 0.3, 0.99);
        // ekuilibri: sa ulet momenti te skaji, aq (sipas vijës së drejtë) rritet te mesi
        var eased = s.Req; BeamGravity.Ease(p, ln, r, Array.Empty<(int, bool, double, bool, double)>()); var raw = Line(p).Spans[0].Req; Assert.Equal(1, raw.Ease);
        Assert.True(eased.TopI < raw.TopI && eased.BotM > raw.BotM && Math.Abs(eased.TopJ - raw.TopJ) < 1, $"{raw.TopI:0} → {eased.TopI:0}, {raw.BotM:0} → {eased.BotM:0}, {raw.TopJ:0} → {eased.TopJ:0}");
    }

    /// <summary>I njëjti tra në tri kate, me ngarkesë pak të ndryshme: skaji nuk e mban momentin te asnjëri, por mbeten një tip, një markë dhe një fletë.</summary>
    [Fact]
    public void AlikeBeamsShareTheMomentTheyMove()
    {
        var p = new VkProject(); string[] name = { "PERDHE", "KATI 1", "KATI 2", "KATI 3" }; for (int k = 0; k < 4; k++) p.Levels.Add(new Level { Name = name[k], Elev = 3000 * k });
        p.Elements.Add(new() { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", BaseLevel = "PERDHE", B = 600, Outline = Rect(-1500, -4500, 8500, 4500, 0) });
        for (int k = 0; k < 3; k++)
        {
            double z = 3000 * k; var one = new VkProject(); Corner(one); one.Elements.Add(Col("K9", 7000, 0, 800, 500)); one.Elements.Add(Beam("B", 0, 0, 7000, 0, 1200, 300));
            one.Elements.Add(new() { Id = "S", Cat = Cat.Slab, Type = "S20", B = 200, Outline = Rect(-125, -2000 - 100 * k, 7400, 2000 + 100 * k, 3000) }); var up = new P3(0, 0, z);
            foreach (var e in one.Elements) { e.Id += k; e.BaseLevel = name[e.Cat is Cat.Beam or Cat.Slab ? k + 1 : k]; e.P1 += up; e.P2 += up; for (int i = 0; i < e.Outline.Count; i++) e.Outline[i] += up; p.Elements.Add(e); }
        }
        var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); List<BeamLine> Mine() => Beams.Lines(p).Where(l => l.Elements.Any(e => e.Id.StartsWith('B'))).OrderBy(l => l.Z).ToList();
        var lines = Mine(); Assert.Equal(3, lines.Count); string Bars(BeamLine ln) => string.Join("\n", ln.Rebar.Select(x => $"{x.Part} {x.Count}Ø{x.Dia} L={x.Length:0} {string.Join(' ', x.Curve.Select(q => $"{ln.SOf(q):0};{ln.VOf(q):0};{q.Z - ln.Z:0}"))}").Order());
        foreach (var ln in lines) { var s = ln.Spans[0]; output.WriteLine($"{ln.Level} {ln.Mark} × {s.Req.Ease:0.00}"); Assert.InRange(s.Req.Ease, 0.3, 0.99); Assert.Empty(Checker.BeamSpan(p, ln, s, r).Lines.Where(l => !l.Ok)); }
        Assert.Single(lines.Select(l => l.Mark).Distinct()); Assert.Single(lines.Select(Bars).Distinct());
        // trau i armuar vetëm (dritarja "Armimi") merr të njëjtin hekur si bashkë me të tjerët
        string was = Bars(lines[1]); BeamDetailer.Run(p, r, new List<string>(), new HashSet<string> { BeamDetailer.Key(lines[1]) }); Assert.Equal(was, Bars(Mine()[1]));
    }

    [Fact]
    public void AlikeBeamsLaidAtTheSameTimeReadEachOthersConcrete()
    {
        // trarët e një tipi llogariten njëkohësisht dhe secili pyet për betonin te mbështetjet e të tjerëve
        var p = Vk.Core.Sources.Demo.Build(4); List<BeamLine> Kin() { var g = Beams.Lines(p).GroupBy(l => l.Supports.Count).MaxBy(x => x.Count())!.ToList(); foreach (var l in g) l.Kin = g; return g; }
        static bool[] Ask(List<BeamLine> g, int i) { var l = g[i % g.Count]; return l.Supports.SelectMany(x => new[] { -300.0, 0, 300 }.Select(d => l.Solid(x, x.S + d, 0, l.Z - 100))).ToArray(); }
        var one = Kin(); Assert.True(one.Count >= 4); var want = one.Select((_, i) => Ask(one, i)).ToList(); Assert.Contains(want, x => x.Any(y => y));
        for (int t = 0; t < 150; t++)
        {
            // të gjitha nisin në të njëjtin çast, kur asnjë përgjigje nuk është gjetur ende
            var g = Kin(); var got = new bool[8][]; var bad = new Exception?[8]; using var start = new Barrier(8);
            var run = Enumerable.Range(0, 8).Select(i => new Thread(() => { start.SignalAndWait(); try { got[i] = Ask(g, i); } catch (Exception ex) { bad[i] = ex; } })).ToList(); run.ForEach(x => x.Start()); run.ForEach(x => x.Join());
            for (int i = 0; i < 8; i++) { Assert.Null(bad[i]); Assert.Equal(want[i % g.Count], got[i]); }
        }
    }

    [Fact]
    public void TheMomentOfOneCaseMovesAsAStraightLine()
    {
        var p = One(1200, 300, Cross); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); var ln = Line(p); var s = ln.Spans[0]; var none = Array.Empty<(int, bool, double, bool, double)>();
        BeamGravity.Ease(p, ln, r, none); var a = s.El.Gravity!; var (vi, vj) = (s.Req.F!.VI, s.Req.F.VJ); BeamGravity.Ease(p, ln, r, new[] { (0, true, 0.6, false, 1.0) }); var b = s.El.Gravity!; Assert.Equal(a.S.Length, b.S.Length);
        double x0 = s.Face0, x1 = s.Face1; double At(BeamDemand g, double x) => g.MMin[Enumerable.Range(0, g.S.Length).MinBy(i => Math.Abs(g.S[i] - x))]; double m0 = At(a, x0);
        double near = At(b, x0) - m0; Assert.InRange(near / -m0, 0.33, 0.47); Assert.InRange((At(b, x1) - At(a, x1)) / -m0, -0.05, 0.05);
        // prerja te skaji i lehtësuar ulet, te tjetri rritet po aq (te vetë faqja mbetet vlera më e madhe e dy anëve)
        double dv = near / ((x1 - x0) / 1000); double V(BeamDemand g, double x) => g.V[Enumerable.Range(0, g.S.Length).MinBy(i => Math.Abs(g.S[i] - x))];
        Assert.InRange((V(a, x0 + 800) - V(b, x0 + 800)) / dv, 0.8, 1.2); Assert.InRange((V(b, x1 - 800) - V(a, x1 - 800)) / dv, 0.8, 1.2); Assert.True(s.Req.F!.VI <= vi + 0.1 && s.Req.F.VJ > vj);
        BeamGravity.Ease(p, ln, r, none); Assert.Equal(a.MMin, s.El.Gravity!.MMin);
    }

    [Fact]
    public void TheEditorLaysTheSameBarsAsTheSheets()
    {
        var p = One(1200, 300, Corner); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); var ln = Line(p); Assert.True(ln.Spans[0].Req.Ease < 0.99);
        static string Key(BeamLine l) => string.Join("\n", l.Rebar.Select(x => $"{x.Part} {x.Count}Ø{x.Dia} {string.Join(" ", x.Curve.Select(q => $"{q.X:0},{q.Y:0},{q.Z:0}"))}").Order(StringComparer.Ordinal));
        var b = BeamBench.Open(p, r, "B1")!; Assert.Equal(Key(ln), Key(b.Ln)); Assert.Equal(ln.Spans[0].Req.Ease, b.Ln.Spans[0].Req.Ease);
        // edhe llogaritja e dytë mbi të njëjtin model
        Pipeline.Detail(p, r, new List<string>()); Assert.Equal(Key(ln), Key(Line(p)));
    }

    [Fact]
    public void ABeamInLineWithAThinnerWallReachesIntoIt()
    {
        // muri 25 në vijë me traun 30: shufrat e cepit përkulen nga brenda dhe hyjnë te muri, nuk ndalen para tij
        var p = One(300, 600, p => p.Elements.Add(Wall("M1", -3000, 0, 0, 0, 250)), 6000); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); Assert.Empty(Bad(p, r)); var ln = Line(p);
        var top = ln.Rebar.Where(x => x.Part is BeamPart.TopCont or BeamPart.BotCont && x.Curve.Min(ln.PlanOf) < 1000).ToList(); Assert.NotEmpty(top); Assert.All(top, x => Assert.True(x.Curve.Min(ln.PlanOf) < -200, $"{x.Part} {x.Curve.Min(ln.PlanOf):0}"));
    }

    [Theory]
    [InlineData(0, 3000, 40, 2950, true)]      // shkallëza te faqja e pjerrët: e njëjta shufër
    [InlineData(0, 3000, 900, 6000, false)]     // mbivendosje
    public void StepsOfOneSetAreNotLaps(double a0, double a1, double b0, double b1, bool same) => Assert.Equal(same, BeamCurve.Together(a0, a1, b0, b1));
}
