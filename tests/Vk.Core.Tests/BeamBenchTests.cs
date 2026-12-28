using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Dritarja "Armimi" e trarëve: shufrat dhe stafat që vizaton përdoruesi, kontrolli live, kopjet (T3 → T3a),
/// ruajtja te vk_manual.json dhe ndjekja e seksionit kur trau ndryshon.
/// </summary>
public class BeamBenchTests
{
    static readonly Urim R = new() { BeamAlike = 0 };       // çdo tra me armimin e vet: grupimi provohet te TypesTests
    const double W = 235, Tol = 1.6;

    static VkProject Detailed(VkProject p) { BeamDetailer.Run(p, R, new List<string>()); return p; }
    static List<BeamLine> Lines(VkProject p) { var l = Beams.Lines(p); Beams.Group(l); return l; }
    static BeamBench Bench(VkProject p, string mark, int span = 0, int copy = 0) => BeamBench.Open(p, R, Lines(p).Where(l => l.Mark == mark).ElementAt(copy).Spans[0].El.Id, span)!;
    static bool Click(BeamBench b, double at, bool top = false)
    {
        var d = b.Elevation(W, out var m); double y = (top ? b.Sp.Off - 80 : b.Sp.Off - b.Sp.H + 80) * m.Ky; return b.Click(new P2(m.X(b.Sp.S0 + at), y), m, d, Tol, true);
    }
    static List<string> Long(BeamLine ln) => ln.Rebar.Where(x => x.Role == BarRole.Long).Select(x => $"{x.Dia}/{x.Count}/{x.Length:0}").OrderBy(x => x, StringComparer.Ordinal).ToList();
    static CheckLine Named(ElementCheck c, string part) => c.Lines.First(l => l.Name.Contains(part, StringComparison.OrdinalIgnoreCase));

    public static TheoryData<string> Demos => new() { "beams", "plans", "long", "planted", "footings" };
    static VkProject Of(string name) => name switch { "beams" => Demo.Beams(), "plans" => Demo.Plans(), "long" => Demo.LongBeam(), "planted" => Demo.PlantedOnBeams(), _ => Demo.Footings() };

    [Theory, MemberData(nameof(Demos))]
    public void TakingTheProgramsBarsByHandChangesNothing(string demo)
    {
        var p = Detailed(Of(demo)); var before = Lines(p); p.Manual = new ManualFile();
        foreach (var ln in before) p.Manual.Beams.Add(new HandBeam { Key = BeamDetailer.Key(ln), Spans = ln.Spans.Count, Bars = BeamHand.Snapshot(ln) });
        Detailed(p); var after = Lines(p).ToDictionary(BeamDetailer.Key);
        foreach (var ln in before) Assert.Equal(Long(ln), Long(after[BeamDetailer.Key(ln)]));
    }

    [Fact]
    public void OpeningAndEditingLeavesTheProjectAlone()
    {
        var p = Detailed(Demo.Beams()); Lines(p); string was = JsonSerializer.Serialize(p, VkJson.Options); var b = Bench(p, "T3");
        Assert.False(b.Dirty); b.Tool = BenchTool.Straight; Assert.True(Click(b, 1500)); Assert.True(b.TypeLength(2400)); b.SetLegs(null, 4); Assert.True(b.Dirty);
        Assert.Equal(was, JsonSerializer.Serialize(p, VkJson.Options));
    }

    [Fact]
    public void DrawnBarHasTheTypedLengthAndUndoTakesItBack()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); int n = b.Bars.Count; double bot = b.Curve(0).Max(q => q.Bot);
        b.Tool = BenchTool.Straight; b.DrawDia = 20; b.DrawCount = 2; Click(b, 1500); b.TypeLength(2400);
        var x = b.Selected!; Assert.Equal((2, 20, 2400.0, BarFace.Bottom), (x.Data.Count, x.Data.Dia, x.Length, x.Face)); Assert.Equal(n + 1, b.Bars.Count);
        Assert.True(b.Curve(0).Max(q => q.Bot) > bot + 500); Assert.True(b.CanUndo);
        b.Undo(); Assert.Equal(n, b.Bars.Count); Assert.Equal(bot, b.Curve(0).Max(q => q.Bot), 1); b.Redo(); Assert.Equal(n + 1, b.Bars.Count);
    }

    [Fact]
    public void ShortenedTopBarIsRedWhereTheMomentIsNotCovered()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); Assert.Equal(Status.Ok, b.Check(0).Status);
        var x = b.InSpan(0).First(q => q.Data.Part == BeamPart.TopExtra); b.Pick(x.Id); Assert.True(b.SetRange(b.Sp.Face1 - 300, x.S1));
        var c = b.Check(0); Assert.Equal(Status.Fail, c.Status); Assert.False(Named(c, "mbulojnë momentin").Ok); b.Undo(); Assert.Equal(Status.Ok, b.Check(0).Status);
    }

    [Fact]
    public void ZoneLengthsAreTheOnesInTheDrawing()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); int n = b.Stirrups().Zones.Count; Assert.True(n >= 3);
        Assert.Equal(b.Sp.Ln, Enumerable.Range(0, n).Sum(b.ZoneLen), 1);
        Assert.True(b.SetZone(0, len: 1500)); Assert.Equal(1500, b.ZoneLen(0), 1); Assert.True(b.SetZone(n - 1, len: 450)); Assert.Equal(450, b.ZoneLen(n - 1), 1);
        Assert.Equal(b.Sp.Ln, Enumerable.Range(0, n).Sum(b.ZoneLen), 1); Assert.False(b.SetZone(b.Stirrups().Flex, len: 1000));
    }

    [Theory, InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6)]
    public void LegsAreAsManyAsAsked(int legs)
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); b.SetLegs(null, legs); Assert.All(b.Stirrups().Zones, z => Assert.Equal(legs, b.Legs(z)));
        Assert.True(b.Stirrups().Zones[0].Loops[0].Pts.Count >= 4);     // e jashtmja është gjithmonë e mbyllur
    }

    [Fact]
    public void TieBetweenTwoBarsAddsOneLegAndIsAnOpenC()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); b.LoopAllZones = false; b.Tool = BenchTool.Tie; var dots = b.DotsAt(b.Cuts[1]); var view = b.Section(1);
        foreach (bool top in new[] { false, true }) { var q = dots.Where(d => d.Top == top).OrderBy(d => d.V).First(); b.ClickSection(1, b.SecAt(q.V, q.Zr), view, Tol); }
        int z = b.ZoneAt(b.Cuts[1]); Assert.Equal(3, b.Legs(b.Stirrups().Zones[z])); Assert.Equal(2, b.Legs(b.Stirrups().Zones[0]));
        Assert.Contains(b.Stirrups().Zones[z].Loops, l => l.Kind == HandLoop.Tie && l.Pts.Count == 2);
        // pa stafën e mbyllur rreth e qark kontrolli bie: C-ja vetëm nuk mjafton
        Assert.False(b.RemoveLoop(z, 0) && b.Check(0).Status == Status.Ok);
    }

    [Fact]
    public void DotMovesSidewaysInsideTheCover()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); var x = b.InSpan(0).First(q => q.Data.Part == BeamPart.TopExtra); double s = (Math.Max(x.S0, b.Sp.Face0) + Math.Min(x.S1, b.Sp.Face1)) / 2;
        Assert.True(b.MoveDot(x.Id, 0, 40)); Assert.Equal(40, b.DotsAt(s).First(d => d.Id == x.Id).V, 1);
        b.MoveDot(x.Id, 0, 900); double v = b.DotsAt(s).First(d => d.Id == x.Id).V; Assert.InRange(v, 41, b.Sp.B / 2 - b.Cover);
    }

    [Fact]
    public void OneCopyChangedGetsItsOwnMark()
    {
        var p = Detailed(Demo.Beams()); var b = Bench(p, "T3"); Assert.Equal(2, b.Copies.Count); b.AllCopies = false; b.SetZone(0, step: 80); Assert.Single(b.Result());
        p.Manual.Beams.AddRange(b.Result()); Detailed(p); var l = Lines(p); Assert.Single(l, x => x.Mark == "T3"); var own = Assert.Single(l, x => x.Mark == "T3a"); Assert.Equal(b.Key, BeamDetailer.Key(own));
        // të dyja bashkë mbeten një tip
        var q = Detailed(Demo.Beams()); var c = Bench(q, "T3"); c.SetZone(0, step: 80); Assert.Equal(2, c.Result().Count); q.Manual.Beams.AddRange(c.Result()); Detailed(q); Assert.Equal(2, Lines(q).Count(x => x.Mark == "T3"));
    }

    [Fact]
    public void WholeBeamPutsTheStirrupsInEverySpan()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); b.WholeBeam = true; b.SetLegs(null, 4);
        for (int i = 0; i < b.Ln.Spans.Count; i++) { Assert.True(b.HandSpan(i)); Assert.All(b.Stirrups(i).Zones, z => Assert.Equal(4, b.Legs(z, b.Ln.Spans[i]))); }
        b.ResetStirrups(); Assert.All(Enumerable.Range(0, b.Ln.Spans.Count), i => Assert.False(b.HandSpan(i)));
    }

    [Fact]
    public void SaveGoesThroughTheEditSessionAndTheFile()
    {
        var p = Detailed(Demo.Beams()); var b = Bench(p, "T3"); b.Tool = BenchTool.Straight; Click(b, 1500); b.TypeLength(2400); b.SetLegs(null, 3); var want = Long(b.Ln);
        var s = RebarEditor.Open(p, R, $"tra:{b.Key}"); s.SetHand(b.Result()); s.ApplyTo(p, new List<string>());
        var ln = Lines(p).First(l => BeamDetailer.Key(l) == b.Key); Assert.Equal(want, Long(ln)); Assert.True(ln.Rebar.Any(BeamHand.Own));
        // vk_manual.json: lexohet i njëjtë
        var back = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(p.Manual, VkJson.Options), VkJson.Options)!; var q = Detailed(Demo.Beams()); q.Manual = back; Detailed(q);
        Assert.Equal(want, Long(Lines(q).First(l => BeamDetailer.Key(l) == b.Key)));
        // hapja e dytë: zbrapsja mbetet dhe kthimi te programi e heq hyrjen
        var again = BeamBench.Open(p, R, b.Key, 0)!; Assert.True(again.HandBars); Assert.False(again.Dirty); again.Adopt(b); Assert.True(again.CanUndo);
        again.ResetAll(); s = RebarEditor.Open(p, R, $"tra:{b.Key}"); s.SetHand(again.Result()); s.ApplyTo(p, new List<string>()); Assert.Empty(p.Manual.Beams);
        Assert.Equal(Long(Lines(Detailed(Demo.Beams())).First(l => BeamDetailer.Key(l) == b.Key)), Long(Lines(p).First(l => BeamDetailer.Key(l) == b.Key)));
    }

    [Fact]
    public void HandBarsFollowTheSectionWhenTheBeamGrows()
    {
        var p = Detailed(Demo.Beams()); var b = Bench(p, "T3"); b.Tool = BenchTool.Straight; Click(b, 1500); b.TypeLength(2400); b.SetLegs(null, 4); p.Manual.Beams.AddRange(b.Result());
        foreach (var ln in Lines(p).Where(l => l.Mark == "T3").ToList()) foreach (var e in ln.Spans.Select(s => s.El).Distinct()) { e.H += 100; e.B += 100; }
        Detailed(p); var now = Lines(p).First(l => BeamDetailer.Key(l) == b.Key); double cover = Beams.Cover(p, now);
        foreach (var x in now.Rebar.Where(BeamHand.Own)) foreach (var q in x.Curve)
        {
            var (s, zr, sp) = now.Local(q); if (s < sp.Face0 || s > sp.Face1) continue;
            Assert.InRange(zr, -sp.H + cover - 1, -cover + 1); Assert.InRange(Math.Abs(now.VOf(q)), 0, sp.B / 2 - cover + 1);
        }
        // e poshtmja mbetet poshtë: larg faqes së re po aq sa më parë
        Assert.True(now.Rebar.Where(x => BeamHand.Own(x) && x.Dia == 20 && Math.Abs(x.Length - 2400) < 1).All(x => now.Local(x.Curve[0]).Item2 < -now.Spans[0].H + cover + 60));
    }

    [Fact]
    public void OtherNumberOfSpansGoesBackToTheProgramWithAWarning()
    {
        var p = Detailed(Demo.Beams()); var b = Bench(p, "T3"); b.SetZone(0, step: 80); var h = b.Result(); foreach (var x in h) x.Spans++; p.Manual.Beams.AddRange(h);
        var log = new List<string>(); BeamDetailer.Run(p, R, log); Assert.DoesNotContain(Lines(p).Where(l => l.Mark == "T3").SelectMany(l => l.Rebar), BeamHand.Own); Assert.Contains(log, l => l.Contains("T3") || l.Contains("dorë"));
    }

    [Fact]
    public void StirrupZonesOutOfRuleAreRed()
    {
        var b = Bench(Detailed(Demo.Beams()), "T3"); b.SetZone(0, step: 300); Assert.Equal(Status.Fail, b.Check(0).Status); b.Undo(); Assert.Equal(Status.Ok, b.Check(0).Status);
        b.SetDia(20); Assert.False(b.SetDia(20));       // pa shufër të zgjedhur nuk ndryshon asgjë
    }

    [Fact]
    public void EveryDemoBeamOpensAndDraws()
    {
        foreach (var p in new[] { Demo.Beams(), Demo.BeamLevels(), Demo.GroundBeams(), Demo.PlansOrganic() }.Select(Detailed))
            foreach (var ln in Lines(p))
            {
                var b = BeamBench.Open(p, R, ln.Spans[0].El.Id); Assert.NotNull(b); if (b!.Ln.Spans.Count == 0) continue;
                for (int i = 0; i < b.Ln.Spans.Count; i++)
                {
                    b.Span = i; Assert.NotEmpty(b.Elevation(W, out _).Items); Assert.NotEmpty(b.Strip(W).Items); for (int k = 0; k < b.Cuts.Count; k++) Assert.NotEmpty(b.Section(k).Items);
                    Assert.NotEmpty(b.Check(i).Lines); Assert.True(b.Steel(i).Kg > 0);
                }
            }
    }
}
