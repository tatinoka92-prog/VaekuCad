using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Muret e fasadës me një klikim: mbi trarët e perimetrit, me lartësinë e katit, një herë të vetme.</summary>
public class FacadeTests
{
    /// <summary>Kornizë 2 × 1 hapësira 6 × 5 m, tre kate me nga 3 m; soletë në çdo kat, trarë 30×50.</summary>
    static VkProject Frame(double setback = 0)
    {
        var p = new VkProject { Source = "vaeku", PanelsFilled = true }; p.Info.Concrete = "C30/37"; int id = 1; string N() => (id++).ToString();
        for (int i = 0; i < 4; i++) p.Levels.Add(new Level { Name = i == 0 ? "THEMELI" : $"KATI {i}", Elev = 3000 * i });
        for (int f = 0; f < 3; f++)
        {
            double z = 3000 * f, w = f == 2 ? 12000 - setback : 12000; var xs = w > 6000 ? new[] { 0.0, 6000, 12000 } : new[] { 0.0, 6000 };
            foreach (double x in xs) foreach (double y in new[] { 0.0, 5000 }) p.Elements.Add(new Element { Id = N(), Cat = Cat.Column, B = 300, H = 300, P1 = new(x, y, z), P2 = new(x, y, z + 3000), Type = "K30x30" });
            void Beam(double a, double b, double c, double d) => p.Elements.Add(new Element { Id = N(), Cat = Cat.Beam, B = 300, H = 500, P1 = new(a, b, z + 3000), P2 = new(c, d, z + 3000), Type = "T30x50" });
            foreach (double x in xs) Beam(x, 0, x, 5000); foreach (double y in new[] { 0.0, 5000 }) for (int i = 1; i < xs.Length; i++) Beam(xs[i - 1], y, xs[i], y);
            p.Elements.Add(new Element { Id = N(), Cat = Cat.Slab, B = 180, Type = "Soletë 18", Outline = new() { new(0, 0, z + 3000), new(w, 0, z + 3000), new(w, 5000, z + 3000), new(0, 5000, z + 3000) } });
        }
        return p;
    }

    static double Len(IEnumerable<PlanFacade.Run> l) => l.Sum(r => r.Len) / 1000;

    [Fact]
    public void ItRunsOnThePerimeterBeamsOnly()
    {
        var p = Frame(); var l = PlanFacade.Of(p, p.Levels[1]); Assert.Equal(4, l.Count); Assert.Equal(34, Len(l), 1); Assert.DoesNotContain(l, r => Math.Abs(r.A.X - 6000) < 100 && Math.Abs(r.B.X - 6000) < 100);
        Assert.Empty(PlanFacade.Of(p, p.Levels[3]));
    }

    /// <summary>Kati i fundit është më i vogël: fasada ndjek trarët e tij, edhe kur poshtë tyre trau është i brendshëm.</summary>
    [Fact]
    public void ItFollowsTheStoreyAbove()
    {
        var p = Frame(6000); Assert.Equal(34, Len(PlanFacade.Of(p, p.Levels[1])), 1); var l = PlanFacade.Of(p, p.Levels[2]); Assert.Equal(22, Len(l), 1); Assert.Contains(l, r => Math.Abs(r.A.X - 6000) < 5 && Math.Abs(r.B.X - 6000) < 5);
    }

    [Fact]
    public void AConcreteWallCarriesNoFacade()
    {
        var p = Frame(); p.Elements.Add(new Element { Id = "w", Cat = Cat.Wall, B = 250, H = 3000, P1 = new(0, 0, 3000), P2 = new(0, 5000, 3000), Type = "M25" }); Assert.InRange(Len(PlanFacade.Of(p, p.Levels[1])), 28, 29); Assert.Equal(34, Len(PlanFacade.Of(p, p.Levels[2])), 1);
    }

    /// <summary>Kati sipër del një hapësirë përtej këtij: aty poshtë ka vetëm kolona të lira, dhe fasada mbaron te skaji i këtij kati.</summary>
    [Fact]
    public void AColumnAloneCarriesNoFacade()
    {
        var p = Frame(); double z = 3000; p.Elements.RemoveAll(e => e.Cat == Cat.Slab && e.Outline[0].Z == z || e.Cat == Cat.Beam && e.P1.Z == z && Math.Max(e.P1.X, e.P2.X) > 6500);
        p.Elements.Add(new Element { Id = "s1", Cat = Cat.Slab, B = 180, Type = "Soletë 18", Outline = new() { new(0, 0, z), new(6000, 0, z), new(6000, 5000, z), new(0, 5000, z) } });
        var l = PlanFacade.Of(p, p.Levels[1]); Assert.DoesNotContain(l, r => Math.Min(r.A.X, r.B.X) > 6500); Assert.All(l, r => Assert.True(Math.Max(r.A.X, r.B.X) <= 6000 + 200 + 5, $"{r.A} – {r.B}")); Assert.True(Len(l) >= 17, $"{Len(l):0.0} m");
    }

    [Fact]
    public void TheStepPutsTheWallsOnceWithTheHeightOfTheStorey()
    {
        var r = new Urim { MasonryG = 11 }; var s = new PlanSession(Frame(), new PlanFile(), null, r); var step = JsonNode.Parse("[{\"do\":\"load\",\"kind\":\"facade\",\"use\":\"tullë 20\",\"on\":\"all\"}]")!.AsArray();
        var (ok, text) = PlanScript.Run(s, step, "KATI 1", true); Assert.True(ok, text); var on = Loads.On(s.Live, s.Live.Levels[1].Id).ToList(); Assert.Equal(4, on.Count); Assert.All(on, l => Assert.Equal(LoadKinds.Wall, l.Kind));
        // 3.0 kN/m² × (3.00 − 0.50) m = 7.5 kN/m; të dy katet që kanë kat sipër
        Assert.All(on, l => Assert.Equal(7.5, Loads.G(s.Live, s.Live.Levels[1], l, r), 2)); Assert.All(on, l => Assert.Equal(2, l.Levels.Count)); Assert.Single(s.File.Ops);
        Assert.False(PlanScript.Run(s, JsonNode.Parse("[{\"do\":\"load\",\"kind\":\"facade\",\"use\":\"tullë 20\"}]")!.AsArray(), "KATI 1", true).Ok); Assert.Equal(4, Loads.On(s.Live, s.Live.Levels[1].Id).Count());
        // e gjithë pesha arrin te modeli i analizës: 34 m × 7.5 kN/m për çdo kat, dhe ndarëset e soletës mbeten si ishin
        var q = PlanEdit.GeoClone(s.Live); Pipeline.Detail(q, r, new()); var m = StructModel.Of(q, r); Assert.Equal(2 * 34 * 7.5, m.Total("G3"), 0); var no = Frame(); Pipeline.Detail(no, r, new()); Assert.Equal(StructModel.Of(no, r).Total("G2"), m.Total("G2"), 1);
    }
}
