using System.Text.Json.Nodes;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plani i strukturave me numra (mjeti edit_plan): i njëjti rezultat si me miun, dhe asgjë përgjysmë.</summary>
public class PlanScriptTests
{
    static PlanSession Open() => new(Demo.Plans(), new PlanFile(), null, Urim.Default);
    static JsonArray Steps(string json) => (JsonArray)JsonNode.Parse(json)!;
    static PlanEl Column(PlanSession s) => PlanLevel.Of(s.Live, PlanScript.LevelOf(s.Live, null)!).Els.First(e => e.Cat == Cat.Column && !e.Below);

    [Fact]
    public void List_gives_ids_and_places_in_cm()
    {
        var s = Open(); var c = Column(s); var (ok, text) = PlanScript.List(s, null);
        Assert.True(ok); Assert.Contains($"  {c.Id} | ", text);
        var (bad, why) = PlanScript.List(s, "KATI 99"); Assert.False(bad); Assert.Contains(s.Live.Levels[0].Name, why);
    }

    [Fact]
    public void Move_is_the_same_change_as_with_the_mouse()
    {
        var s = Open(); var c = Column(s); double x = c.A.X; var id = c.Id;
        var (ok, text) = PlanScript.Run(s, Steps($$"""[{"do":"move","ids":["{{id}}"],"dx":20}]"""), null);
        Assert.True(ok, text);
        Assert.All(PlanLevel.Stack(s.Live, s.Live.Elements.First(e => e.Id == id)), e => Assert.Equal(x + 200, e.P1.X, 3));
        Assert.Contains("1. ", PlanScript.Changes(s.File));
        Assert.Equal(1, s.Remove(0)); Assert.Equal(x, s.Live.Elements.First(e => e.Id == id).P1.X, 3);
    }

    [Fact]
    public void One_bad_step_undoes_all()
    {
        var s = Open(); var c = Column(s);
        foreach (var bad in new[] { """{"do":"fluturo"}""", """{"do":"move","ids":["nuk ka"],"dx":5}""", """{"do":"move","dx":5}""", $$"""{"do":"move","ids":["{{c.Id}}"]}""", $$"""{"do":"slab","ids":["{{c.Id}}"],"type":"solid"}""", "7" })
        {
            var (ok, text) = PlanScript.Run(s, Steps($$"""[{"do":"move","ids":["{{c.Id}}"],"dx":20},{{bad}}]"""), null);
            Assert.False(ok, bad); Assert.StartsWith("Hapi 2: ", text); Assert.Empty(s.File.Ops); Assert.False(s.Dirty);
        }
    }

    [Fact]
    public void New_elements_sizes_and_openings()
    {
        var s = Open(); var c = Column(s); int n = s.Live.Elements.Count; double x = c.A.X / 10, y = c.A.Y / 10;
        string N(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var (ok, text) = PlanScript.Run(s, Steps($$"""
            [{"do":"size","ids":["{{c.Id}}"],"b":60,"h":60},
             {"do":"add_column","x":{{N(x + 250)}},"y":{{N(y + 250)}},"b":40,"h":50,"angle":30},
             {"do":"add_beam","x":{{N(x)}},"y":{{N(y)}},"x2":{{N(x + 250)}},"y2":{{N(y + 250)}},"b":30,"h":50},
             {"do":"rotate","ids":["{{c.Id}}"],"angle":90}]
            """), null, allStoreys: false);
        Assert.True(ok, text); Assert.Equal(4, s.File.Ops.Count); Assert.True(s.Live.Elements.Count > n);
        var e = s.Live.Elements.First(k => k.Id == c.Id); Assert.Equal(600, e.B, 3);
        Assert.Contains(s.Live.Elements, k => k.Cat == Cat.Beam && Math.Abs(k.B - 300) < 1 && Math.Abs(k.H - 500) < 1 && Math.Abs(k.P1.X - c.A.X) < 400 && Math.Abs((k.P2 - k.P1).XY.X) > 100 && Math.Abs((k.P2 - k.P1).XY.Y) > 100);
    }

    [Fact]
    public void Compare_names_what_changed()
    {
        var s = Open(); var before = PlanSession.Build(s.Source, s.File, s.Rules, new ManualFile()).Checks;
        Assert.DoesNotContain("Nuk kalojnë më", PlanScript.Compare(before, before));
        var c = Column(s);
        Assert.True(PlanScript.Run(s, Steps($$"""[{"do":"size","ids":["{{c.Id}}"],"b":20,"h":20}]"""), null).Ok);
        var after = PlanSession.Build(s.Source, s.File, s.Rules, new ManualFile()).Checks;
        var t = PlanScript.Compare(before, after); Assert.StartsWith("Kontrolli pas ndryshimit", t);
    }
}
