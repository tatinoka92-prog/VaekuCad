using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trau që në model është një element mbi disa kolona: ndahet dhe lëviz vetëm një hapësirë (Urimi).</summary>
public class PlanSpansTests
{
    static readonly Urim R = Urim.Default;

    /// <summary>Dy kate, kolona 40×50 te x = 0, 5, 10, 15 m; në majë të çdo kati një tra i vetëm 30×50 mbi të katra kolonat.</summary>
    static VkProject Long(double tilt = 0)
    {
        var p = new VkProject { Source = "provë", Info = new ProjectInfo { Name = "PROVË", Object = "PROVË", Concrete = "C30/37" } };
        double[] z = { 0, 3000, 6000 }; string[] n = { "PERDHE", "KATI 1", "TARRACA" }; P2 At(double x, double y) => new P2(x, y).Rot(tilt);
        for (int i = 0; i < 3; i++) p.Levels.Add(new Level { Name = n[i], Elev = z[i] });
        for (int i = 0; i < 4; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = At(i * 5000, -2000), B = At(i * 5000, 7000) });
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < 4; i++) p.Elements.Add(new Element { Id = $"C{k}{i}", Cat = Cat.Column, B = 400, H = 500, Angle = tilt, Type = "K 40x50", P1 = new P3(At(i * 5000, 0).X, At(i * 5000, 0).Y, z[k]), P2 = new P3(At(i * 5000, 0).X, At(i * 5000, 0).Y, z[k + 1]) });
            p.Elements.Add(new Element { Id = $"B{k}", Cat = Cat.Beam, B = 300, H = 500, Type = "T 30x50", P1 = new P3(0, 0, z[k + 1]), P2 = new P3(At(15000, 0).X, At(15000, 0).Y, z[k + 1]), BaseLevel = n[k + 1], MidasIds = { 7 },
                                             Req = new Requirement { AsTop = new[] { 900.0, 300, 800 }, AsBot = new[] { 400.0, 700, 400 }, AsShear = 600, Source = "MIDAS" } });
        }
        return p;
    }

    static (PlanSession S, PlanEditor Ed) Open(VkProject p)
    {
        var s = new PlanSession(p, new PlanFile(), null, R); return (s, new PlanEditor(s, s.Live.Levels[1]) { SnapOn = false, TrackOn = false, StepOn = false, Ortho = false, All = false });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.372)]
    public void One_span_moves_after_the_long_beam_is_split(double tilt)
    {
        var (s, ed) = Open(Long(tilt)); ed.Select(new[] { "B0" });
        var c = Assert.Single(ed.Crossing()); Assert.Equal(2, c.Cuts.Count); Assert.Equal(new[] { "C01", "C02" }, c.At.Select(e => e.Id));
        Assert.True(ed.SplitBeams(), ed.Message); Assert.Empty(ed.Crossing()); Assert.Contains("3 trarë", Assert.Single(s.File.Steps()).Text);
        var beams = s.Live.Of(Cat.Beam).Where(b => b.P1.Z < 4000).ToList(); Assert.Equal(3, beams.Count); Assert.Equal("B0", beams[0].Id); Assert.Equal(3, beams.Select(b => b.Id).Distinct().Count());
        for (int i = 0; i < 3; i++)
        {
            var (a, b) = (new P2(i * 5000, 0).Rot(tilt), new P2((i + 1) * 5000, 0).Rot(tilt)); Assert.InRange((beams[i].P1.XY - a).Len, 0, 0.2); Assert.InRange((beams[i].P2.XY - b).Len, 0, 0.2);
            Assert.Equal(900, beams[i].Req!.AsTop![0]); Assert.Equal((300, 500, "T 30x50", 3000.0), (beams[i].B, beams[i].H, beams[i].Type, beams[i].P1.Z));
        }
        // vetëm hapësira e mesit lëviz; dy të tjerat dhe trau i katit tjetër jo
        var v = new P2(0, 400).Rot(tilt); ed.Select(new[] { beams[1].Id }); Assert.True(ed.By(v, PlanTool.Move), ed.Message);
        beams = s.Live.Of(Cat.Beam).Where(b => b.P1.Z < 4000).ToList(); Assert.InRange((beams[1].P1.XY - new P2(5000, 400).Rot(tilt)).Len, 0, 0.3);
        Assert.InRange((beams[0].P2.XY - new P2(5000, 0).Rot(tilt)).Len, 0, 0.3); Assert.InRange((beams[2].P1.XY - new P2(10000, 0).Rot(tilt)).Len, 0, 0.3); Assert.Single(s.Live.Of(Cat.Beam).Where(b => b.P1.Z > 4000));
        s.Undo(); s.Undo(); Assert.Equal(2, s.Live.Of(Cat.Beam).Count()); Assert.InRange(s.Live.Of(Cat.Beam).First(b => b.Id == "B0").Length, 14999, 15001);
    }

    [Fact]
    public void Splitting_does_not_change_the_reinforcement()
    {
        static string Bars(VkProject p)
        {
            Pipeline.Detail(p, R, new List<string>(), new ManualFile());
            return string.Join("\n", p.Of(Cat.Beam).SelectMany(b => b.Rebar).Select(r => $"{r.Dia} {r.Count} {Math.Round(r.Length)} {Math.Round(r.Curve[0].X)} {Math.Round(r.Curve[0].Z)}").OrderBy(x => x));
        }
        var (s, ed) = Open(Long()); string was = Bars(PlanSession.Geometry(Long(), new PlanFile(), new())); ed.Select(new[] { "B0" }); Assert.True(ed.SplitBeams());
        Assert.NotEmpty(was); Assert.Equal(was, Bars(PlanSession.Geometry(Long(), s.File, new())));
    }

    [Fact]
    public void Beams_between_two_columns_are_not_split()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, R); var ed = new PlanEditor(s, s.Floors()[1].Levels[0]); ed.Select(ed.Lv.Els.Where(e => e.Cat == Cat.Beam).Select(e => e.Id));
        Assert.Empty(ed.Crossing()); Assert.False(ed.SplitBeams()); Assert.Contains("asnjë kolonë", ed.Message); Assert.Empty(s.File.Ops);
    }

    [Fact]
    public void Claude_splits_a_beam_and_the_file_keeps_it()
    {
        var (s, _) = Open(Long()); var (ok, text) = PlanScript.Run(s, new JsonArray { new JsonObject { ["do"] = "split", ["ids"] = new JsonArray { "B0" } } }, "KATI 1");
        Assert.True(ok, text); Assert.Contains("u nda te", text); var f = s.File.Clone(); Assert.Equal(PlanKinds.Split, Assert.Single(f.Ops).Kind);
        // e njëjta listë mbi modelin e ri nga Revit-i; katet janë të njëjta (tip), prandaj ndahet edhe trau i katit tjetër
        var p = Long(); var log = new List<string>(); PlanEdit.ApplyAll(p, f, log); Assert.Equal(6, p.Of(Cat.Beam).Count());
        (ok, text) = PlanScript.Run(s, new JsonArray { new JsonObject { ["do"] = "split", ["ids"] = new JsonArray { "B0" } } }, "KATI 1"); Assert.False(ok); Assert.Contains("asnjë kolonë", text);
    }
}
