using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Katet që në Revit quhen bashkë me kuotën: në fletë kuota del një herë, ndryshimet e ruajtura e gjejnë prapë katin.</summary>
public class LevelNamesTests
{
    [Theory]
    [InlineData("KATI 1 +2.72", 2720, "KATI 1")]
    [InlineData("KATI PERDHE ±0.00", 0, "KATI PERDHE")]
    [InlineData("THEMELI -3.23", -3230, "THEMELI")]
    [InlineData("THEMELI −3.23", -3230, "THEMELI")]
    [InlineData("TARRACA (+23,07 m)", 23070, "TARRACA")]
    [InlineData("KATI 7 - +20.57", 20570, "KATI 7")]
    [InlineData("KATI 1 +2.72", 3000, "KATI 1 +2.72")]     // kuotë tjetër nga ajo e katit: emri nuk preket
    [InlineData("KATI -1", -1000, "KATI -1")]
    [InlineData("KATI 12", 12000, "KATI 12")]
    [InlineData("+2.72", 2720, "+2.72")]
    public void The_elevation_at_the_end_is_dropped_only_when_it_is_the_level_itself(string name, double z, string want) => Assert.Equal(want, LevelNames.Bare(name, z));

    static VkProject Named()
    {
        var p = ThreeFlightCore.Build(); var map = p.Levels.ToDictionary(l => l.Name, l => $"{l.Name} {Num.Level(l.Elev)}");
        foreach (var e in p.Elements) { if (map.TryGetValue(e.BaseLevel, out var b)) e.BaseLevel = b; if (map.TryGetValue(e.TopLevel, out var t)) e.TopLevel = t; }
        foreach (var l in p.Levels) l.Name = map[l.Name];
        return p;
    }

    [Fact]
    public void Sheets_write_the_elevation_once_and_saved_changes_still_find_the_level()
    {
        string dir = Directory.CreateTempSubdirectory("vk_kate").FullName, f = Path.Combine(dir, "vk_cad.json"); VkJson.Save(Named(), f); var log = new List<string>();
        var p = Pipeline.Load(f, null, log); Assert.Equal(new[] { "THEMELI", "KATI 1", "KATI 2", "KATI 3" }, p.Levels.OrderBy(l => l.Elev).Select(l => l.Name));
        Assert.Equal("KATI 1 +3.23", p.Levels.Single(l => l.Name == "KATI 1").Id);
        var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, log); var s = Pipeline.PlanSheets(p, r, log);
        Assert.Contains(s, x => x.Title.Contains("+9.69 m (KATI 3)")); Assert.DoesNotContain(s, x => x.Title.Contains("KATI 3 +9.69"));
        // ngarkesa dhe etiketa e lëvizur, të ruajtura me emrin e Revit-it
        var file = JsonSerializer.Deserialize<PlanFile>("""{"schema":"vk-plani/1","ops":[{"kind":"ngarkesat","ids":[],"new":["vk1"],"loads":[{"id":"vk1","kind":"fushë","levels":["KATI 1 +3.23"],"use":"ballkon","name":"Oborr","pts":[[2000,8000]],"g":2,"q":4}]}]}""", VkJson.Options)!;
        var notes = new PlanNotes(); notes.Items["etiketa-kolona|KATI 1 +3.23|K1"] = new();
        var live = new PlanSession(Pipeline.Load(f, null, log), file, notes, Urim.Default);
        Assert.Contains(live.Live.Loads!, x => x.Levels.Contains(live.Live.Levels.Single(l => l.Name == "KATI 1").Id));
        Assert.Contains("etiketa-kolona|KATI 1|K1", live.Notes.Items.Keys);
        Assert.Equal("KATI 1", PlanScript.LevelOf(live.Live, "KATI 1 +3.23")?.Name);
        Assert.True(new ManualSpec { Target = "K1", Level = "KATI 2 +6.46" }.Matches("K1", "A/1", "KATI 2"));
    }

    [Fact]
    public void Two_levels_that_would_become_the_same_keep_their_names()
    {
        var p = new VkProject { Levels = { new Level { Name = "KATI 1 +3.00", Elev = 3000 }, new Level { Name = "KATI 1 +3.40", Elev = 3400 } } };
        Assert.Equal(0, LevelNames.Clean(p)); Assert.Equal("KATI 1 +3.00", p.Levels[0].Name);
    }
}
