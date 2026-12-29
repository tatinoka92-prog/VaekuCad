using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Panelet që modeli i Revit-it i lë pa soletë janë soleta me traveta të vërteta: të njëjtat shifra te plani, analiza, sasitë dhe 3D-ja.</summary>
public class JoistPanelsTests
{
    static VkProject Model() { var p = Demo.Joists(); p.Source = "revit"; p.Elements.Remove(p.Of(Cat.Slab).First()); return p; }

    static (double Kn, int Plates, double M3, double Kg, double Raft) Sum(VkProject q)
    {
        var r = new Urim(); q = PlanEdit.GeoClone(q); Pipeline.Detail(q, r, new()); var m = StructModel.Of(q, r);
        return (m.ModelWeight + m.Cases.Where(c => c.Name != "G1").Sum(c => m.Total(c.Name)), m.Plates.Count, ConcreteTakeoff.Of(q, r).Sum(c => c.Volume),
            Kg(x => x.Group != Quantities.Raft), Kg(x => x.Group == Quantities.Raft));
        double Kg(Func<QuantityPart, bool> which) => Quantities.All(q, r, new(), asSheets: true).Where(which).Sum(x => x.Sched.Rows.Sum(b => Urim.KgPerM(b.Dia) * b.LengthMm / 1000 * b.PerElement * b.Elements));
    }

    [Fact]
    public void OnlyTheMissingConcreteChanges()
    {
        var p = Model(); var a = Sum(p); int n = JoistPanels.Fill(p, new Urim()); Assert.True(n > 0); var b = Sum(p);
        // pesha vetjake del nga betoni i vërtetë i soletës (edhe brezat e plotë te trarët): paneli pa element nuk e ka, ndaj ngarkesa rritet pak kur ai bëhet element
        Assert.InRange(b.Kn / a.Kn, 1, 1.01); Assert.Equal(a.Plates, b.Plates); Assert.Equal(a.Kg, b.Kg, 3); Assert.True(b.M3 > a.M3 + 5);
        // radieri: ngarkesa e përkohshme e panelit ndryshon pjesën e përhershme te plasaritja, ndaj shtesat mund të kalojnë një shkallë Ø
        Assert.InRange(b.Raft / a.Raft, 0.97, 1.03);
        var sl = p.Of(Cat.Slab).Where(JoistPanels.Is).ToList(); Assert.Equal(n, sl.Count); Assert.All(sl, e => Assert.Equal(SlabKind.JoistCross, PlanSheet.KindOf(e))); Assert.Equal(sl.Count, sl.Select(e => e.Id).Distinct().Count());
    }

    [Fact]
    public void ThePlanLooksTheSame()
    {
        var p = Model(); var r = new Urim(); List<string> Slabs(VkProject q) => PlanSheet.Floors(q, r.For(q.Info)).SelectMany(f => f.Slabs.Select(s => $"{f.Z:0} {s.Kind} {s.Mark} {s.H:0} {Math.Abs(Geo.Area(s.Outer)) / 1e6:0.00}")).OrderBy(x => x).ToList();
        var a = Slabs(p); JoistPanels.Fill(p, r); Assert.Equal(a, Slabs(p));
    }

    [Fact]
    public void TheIdsStayWhenTheModelIsReadAgainAndTheRuleTurnsThemOff()
    {
        var p = Model(); var q = Model(); JoistPanels.Fill(p, new Urim()); JoistPanels.Fill(q, new Urim()); Assert.Equal(p.Elements.Select(e => e.Id), q.Elements.Select(e => e.Id));
        Assert.Equal(0, JoistPanels.Fill(p, new Urim())); JoistPanels.Again(p, new Urim { JoistDepth = 250 }); Assert.All(p.Elements.Where(JoistPanels.Is), e => Assert.Equal(250, e.B)); Assert.NotEmpty(p.Elements.Where(JoistPanels.Is));
        JoistPanels.Again(p, new Urim { PlanEmptyPanelsJoist = false }); Assert.Empty(p.Elements.Where(JoistPanels.Is)); Assert.All(PlanSheet.Floors(p, new Urim { PlanEmptyPanelsJoist = false }.For(p.Info)).SelectMany(f => f.Slabs), s => Assert.NotEqual("", s.Id));
    }

    [Fact]
    public void ANewSlabTakesThePlaceOfThePanel()
    {
        var p = Model(); JoistPanels.Fill(p, new Urim()); var e = p.Elements.First(JoistPanels.Is); int n = p.Elements.Count(JoistPanels.Is); var poly = e.Outline.Select(q => q.XY).ToList();
        var op = new PlanOp { Kind = PlanKinds.AddSlab, New = new() { "vk1" }, Z = new() { new[] { e.Outline[0].Z } }, Poly = poly, B = 200, Type = "Soletë 20" };
        var g = PlanSession.Geometry(p, new PlanFile { Ops = { op } }, new()); Assert.Equal(n - 1, g.Elements.Count(JoistPanels.Is)); Assert.DoesNotContain(g.Elements, x => x.Id == e.Id); Assert.Contains(g.Elements, x => x.Id == "vk1");
        // fusha quhet pa soletë për klikimin, si më parë: soleta e zgjedhur vihet mbi panelin
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default); var ed = new PlanEditor(s, p.LevelAt(e.Outline[0].Z)!) { All = false }; Assert.True(ed.FillBay(Geo.Centroid(poly))); Assert.DoesNotContain(s.Live.Elements, x => x.Id == e.Id);
    }

    [Fact]
    public void AProjectDrawnHereHasNoHiddenSlabs()
    {
        var p = NewProject.Create(); Assert.True(p.PanelsFilled); p = Model(); p.Source = NewProject.Source; JoistPanels.Again(p, new Urim()); Assert.DoesNotContain(p.Elements, JoistPanels.Is);
    }

    [Fact]
    public void TheSpectrumTakesTheCornersOfTheSiteStudy()
    {
        var r = new Urim { SeismicAg = 0.276, SpectrumQ = 2.4, GroundType = "C" }; Assert.Equal((0.2, 0.6, 2.0), r.Corners); double plateau = 0.276 * 1.15 * 2.5 / 2.4;
        Assert.Equal(plateau, StructLoads.Sd(0.55, r), 6); r.SpectrumTC = 0.5; Assert.Equal((0.2, 0.5, 2.0), r.Corners); Assert.Equal(plateau * 0.5 / 0.55, StructLoads.Sd(0.55, r), 6); Assert.Equal(plateau, StructLoads.Sd(0.5, r), 6);
        r.SpectrumTB = 0.1; Assert.Equal(plateau, StructLoads.Sd(0.1, r), 6); Assert.True(StructLoads.Sd(0.05, r) < plateau);
    }

    [Fact]
    public void TheRebarOfRevitIsLeftAsideUnlessTheRuleKeepsIt()
    {
        var p = Demo.Build(2); Pipeline.Detail(p, new Urim(), new()); foreach (var x in p.Elements.SelectMany(e => e.Rebar)) x.Origin = ""; var col = p.Of(Cat.Column).First(); int n = col.Rebar.Count; Assert.True(n > 0); var log = new List<string>();
        Pipeline.Detail(p, new Urim(), log); Assert.Contains(log, l => l.Contains("RG-11")); Assert.All(p.Elements.SelectMany(e => e.Rebar), x => Assert.NotEqual("", x.Origin)); Assert.True(col.Rebar.Count > 0);
        var copy = RebarEditor.Clone(p); Pipeline.Detail(copy, new Urim { RevitRebar = true }, new()); var c = copy.Elements.First(e => e.Id == col.Id); Assert.Equal(n, c.Rebar.Count); Assert.All(c.Rebar, x => Assert.Equal("", x.Origin));
    }

    /// <summary>C12/15 te informacioni i projektit të Revit-it është betoni i varfër: struktura merr klasën e MIDAS-it, ose vetëm paralajmërim pa të.</summary>
    [Fact]
    public void LeanConcreteIsNotTheClassOfTheStructure()
    {
        var p = Demo.Build(1); p.Source = "revit"; p.Info.Concrete = "C12/15"; var f = Path.GetTempFileName();
        try { VkJson.Save(p, f); var log = new List<string>(); Assert.Equal("C12/15", Pipeline.Load(f, null, log).Info.Concrete); Assert.Contains(log, l => l.StartsWith(Pipeline.Warn) && l.Contains("RG-02")); }
        finally { File.Delete(f); }
        var md = new VkProject(); md.Info.Concrete = "C35/45_pa_peshe"; var l2 = new List<string>(); Pipeline.Class(p, md, l2); Assert.Equal("C35/45", p.Info.Concrete); Assert.Contains(l2, l => l.Contains("U mor C35/45"));
    }
}
