using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Soletat e Revit-it larg çdo kati (mbulesa e ashensorit) marrin katin e vet: plani, armimi, analiza dhe kontrolli i gjejnë.</summary>
public class SlabLevelsTests
{
    /// <summary>Dy kafazet ngrihen <paramref name="up"/> mm mbi katin e fundit dhe mbulohen me soletë 20 cm.</summary>
    static VkProject Roofs(double up)
    {
        var p = TwinCores.Build(2); double top = p.Levels.Max(l => l.Elev); int i = 0;
        foreach (var g in p.Of(Cat.Wall).Where(w => w.P1.Z + w.H >= top - 1).GroupBy(w => w.P1.Y > 18000).ToList())
        {
            var b = Box.Empty; foreach (var w in g) { w.H += up; b.Add(w.P1.XY); b.Add(w.P2.XY); }
            p.Elements.Add(Slab($"MB{++i}", b.MinX - 125, b.MinY - 125, b.MaxX + 125, b.MaxY + 125, top + up));
        }
        p.Source = "revit"; return p;
    }

    static Element Slab(string id, double x0, double y0, double x1, double y1, double z) => new()
    { Id = id, Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) } };

    static VkProject Load(VkProject p, List<string> log)
    {
        string f = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.json"); try { VkJson.Save(p, f); return Pipeline.Load(f, null, log); } finally { File.Delete(f); }
    }

    [Fact]
    public void TheLiftRoofGetsItsPlanItsBarsAndItsPlaceInTheAnalysis()
    {
        var log = new List<string>(); var p = Load(Roofs(1200), log); var r = new Urim().For(p.Info); double z = p.Levels.Max(l => l.Elev);
        var lv = Assert.Single(p.Levels.Where(SlabLevels.Is)); Assert.Equal("MBULESA E ASHENSORIT", lv.Name); Assert.Equal(4430, lv.Elev, 3); Assert.Equal(z, lv.Elev); Assert.Contains(log, l => l.Contains("2 soleta") && l.Contains(lv.Name));
        Pipeline.Detail(p, r, log); var mb = Checker.Run(p, r).Where(c => c.Ids.Any(i => i.StartsWith("MB"))).ToList(); Assert.Equal(2, mb.Count); Assert.All(mb, c => Assert.Equal(Status.Ok, c.Status));
        Assert.Contains(Pipeline.PlanSheets(p, r, log), s => s.Title.Contains(lv.Name)); Assert.Contains(Pipeline.SlabSheets(p, r, log), s => s.Title.Contains(lv.Name));
        var m = StructModel.Of(p, r); double a = m.Plates.Where(q => q.Elem.StartsWith("MB")).Sum(q => q.Area); Assert.True(a > 0, "mbulesa nuk është te modeli i analizës"); Assert.DoesNotContain(m.Issues, i => i.Kind == IssueKind.Error);
        // kafazi mbi tarracë nuk është kat: masa e tij e vogël nuk e bën ndërtesën jo të rregullt në lartësi
        var said = Vk.Core.Report.ReportBuilder.Build(p, r, new List<ElementCheck>()).Chapters.First(c => c.No == "9").Blocks.OfType<Vk.Core.Report.Para>().Select(b => b.Text).ToList(); Assert.Contains(said, t => t.StartsWith(lv.Name) && t.Contains("nuk numërohet si kat")); Assert.DoesNotContain(said, t => t.StartsWith("Masa ndryshon") && t.Contains(lv.Name));
    }

    [Fact]
    public void ASlabNearALevelStaysOnThatLevel()
    {
        var p = Load(Roofs(500), new()); Assert.DoesNotContain(p.Levels, SlabLevels.Is); Assert.Equal(3, p.Levels.Count);
    }

    [Fact]
    public void ASmallSlabBetweenTwoFloorsIsNotAFloor()
    {
        var p = TwinCores.Build(2); p.Elements.Add(Slab("RAFT", 0, 0, 2000, 2000, 1500)); Assert.Equal(0, SlabLevels.Fill(p));
        p.Elements.Add(Slab("MEZ", 6000, 0, 12000, 5000, 1500)); var log = new List<string>(); Assert.Equal(1, SlabLevels.Fill(p, log)); var l = Assert.Single(p.Levels.Where(SlabLevels.Is)); Assert.Equal(1500, l.Elev); Assert.Equal("KUOTA +1.50", l.Name);
        Assert.Equal(p.Levels.OrderBy(x => x.Elev).Select(x => x.Name), p.Levels.Select(x => x.Name)); Assert.Equal(0, SlabLevels.Fill(p));   // e dyta herë s'ka çfarë të shtojë
    }

    [Fact]
    public void TheKeyStaysAndAHandMadeLevelTakesItsPlace()
    {
        var p = Load(Roofs(1200), new()); var q = Load(Roofs(1204), new()); var a = p.Levels.Single(SlabLevels.Is); Assert.StartsWith(SlabLevels.Prefix, a.Key); Assert.Equal(a.Key, q.Levels.Single(SlabLevels.Is).Key);
        // projekti i ruajtur më parë, ku kati ishte bërë me dorë në të njëjtën kuotë: mbetet ai
        var res = new PlanResult(); PlanLevels.Apply(p, new[] { new LevelEdit { Key = "N1", New = true, Name = "ÇATIA", Elev = a.Elev } }, res); Assert.Equal("", res.Error);
        Assert.DoesNotContain(p.Levels, l => l.Id == a.Id); Assert.Single(p.Levels.Where(l => Math.Abs(l.Elev - a.Elev) < 1)); Assert.Equal("ÇATIA", PlanSheet.Owner(p.Elements.First(e => e.Id == "MB1"), new LevelBook(p))?.Name);
        // riemërtimi i katit të shtuar ruhet
        var t = Load(Roofs(1200), new()); res = new(); PlanLevels.Apply(t, new[] { new LevelEdit { Key = a.Id, Name = "KOKA E KAFAZIT" } }, res); Assert.Equal("", res.Error); Assert.Contains(t.Levels, l => l.Name == "KOKA E KAFAZIT" && l.Id == a.Id);
    }
}
