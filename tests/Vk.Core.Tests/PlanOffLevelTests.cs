using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trarët, kolonat dhe muret në −0.15 (deri 60 cm nga kuota e katit) dalin në planin e katit si soletat.</summary>
public class PlanOffLevelTests
{
    static readonly Urim R = new();
    static VkProject Model() => Demo.SunkenYard();
    static PlanSheet.Floor Ground(VkProject p) => PlanSheet.Floors(p, R).Single(f => f.Z == 0);
    static List<P2> Q(double x0, double y0, double x1, double y1) => new() { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };

    [Theory]
    [InlineData(0, "PERDHE")]
    [InlineData(-150, "PERDHE")]
    [InlineData(-600, "PERDHE")]
    [InlineData(-601, null)]
    [InlineData(450, "PERDHE")]
    [InlineData(-2500, "KATI -1")]
    public void Level_of_a_height(double z, string? name) => Assert.Equal(name, PlanSheet.LevelOf(z, Model().Levels)?.Name);

    [Fact]
    public void Exact_level_wins_and_the_upper_one_when_halfway()
    {
        var lv = new List<Level> { new() { Name = "jashtë", Elev = -150 }, new() { Name = "brenda", Elev = 0 }, new() { Name = "sipër", Elev = 800 } };
        Assert.Equal("jashtë", PlanSheet.LevelOf(-150, lv)!.Name);
        Assert.Equal("brenda", PlanSheet.LevelOf(0, lv)!.Name);
        Assert.Equal("sipër", PlanSheet.LevelOf(400, lv)!.Name);
    }

    [Fact]
    public void Every_beam_column_and_wall_of_the_model_is_in_a_plan()
    {
        var p = Model(); var fls = PlanSheet.Floors(p, R);
        foreach (var e in p.Of(Cat.Beam)) Assert.Single(fls.SelectMany(f => f.Beams), b => b.Id == e.Id);
        foreach (var e in p.Of(Cat.Column)) Assert.Contains(fls.SelectMany(f => f.Cuts), c => c.Column && Geo.Inside(c.Poly, e.P2.XY));
        var g = Ground(p);
        foreach (var e in p.Of(Cat.Wall)) Assert.Contains(g.Cuts, c => !c.Column && Geo.Inside(c.Poly, (e.P1.XY + e.P2.XY) / 2) && Math.Abs(c.Dz - PlanLevel.Top(e)) < 1);
    }

    [Fact]
    public void Yard_elements_carry_their_own_level()
    {
        var g = Ground(Model());
        Assert.Equal(5, g.Beams.Count(b => b.Dz == -150));
        Assert.Equal(8, g.Beams.Count(b => b.Dz == 0));
        var c = Assert.Single(g.Cuts, x => x.Column && x.Below);
        Assert.Equal(-150, c.Dz);
        Assert.DoesNotContain(g.Cuts, x => x.OnSlab || x.Free);                 // K te B/2 qëndron mbi mur, jo mbi soletë
        // muri i aksit 4 dhe ai i aksit D: gjysma në 0.00, gjysma në −0.15
        foreach (var m in g.Cuts.Where(x => !x.Column).GroupBy(x => x.Mark).Where(x => x.Count() > 1))
            Assert.Equal(new[] { -150.0, 0 }, m.Select(x => x.Dz).OrderBy(x => x));
        Assert.Equal(2, g.Cuts.Where(x => !x.Column).GroupBy(x => x.Mark).Count(x => x.Count() == 2));
    }

    [Fact]
    public void Labels_show_the_level_and_the_note_explains_it()
    {
        var p = Model(); var d = PlanSheet.View(p, Ground(p), 100, R);
        var t = d.Items.OfType<Text>().Select(x => x.S).ToList();
        // trau i pestë është i shkurtër: emri dhe përmasat i nxë, kuotën jo
        Assert.Equal(4, t.Count(x => x.StartsWith("T") && x.EndsWith("30x50 (-0.15)"))); Assert.Single(t, x => x.StartsWith("T") && x.EndsWith("30x50"));
        Assert.Single(t, x => x.StartsWith("K") && x.EndsWith("40x40 (-0.15)"));
        Assert.Equal(4, t.Count(x => x.StartsWith("M") && x.EndsWith("25 (-0.15)")));
        Assert.DoesNotContain(t, x => x.Contains("30x60 ("));
        var log = new List<string>();
        var s = PlanSheet.All(p, R, () => "K-SP-01", log)[1];
        Assert.Contains(s.Notes, n => n.Contains("kuota e sipërme në kllapa"));
    }

    static List<string> Lines(Vk.Core.Drawing.Drawing d, P2 a, P2 b)
    {
        // shtresat e vijave që mbulojnë mesin e segmentit a–b (mm letre 1:100)
        var m = (a + b) / 2 * 0.01; var u = (b - a).Unit;
        bool On(P2 p, P2 q) => Math.Abs((q - p).Unit.Cross(u)) < 0.01 && Geo.DistToSeg(m, p, q) < 0.05;
        return d.Items.Select(i => i switch
        {
            Line l when On(l.A, l.B) => l.Layer,
            PLine l when Enumerable.Range(0, l.Closed ? l.Pts.Count : l.Pts.Count - 1).Any(k => On(l.Pts[k], l.Pts[(k + 1) % l.Pts.Count])) => l.Layer,
            _ => "",
        }).Where(x => x == Layers.PlanEdge || x == Layers.PlanBeamEdge).ToList();
    }

    [Fact]
    public void Monolithic_faces_are_hidden_and_steps_are_visible()
    {
        var p = Model(); var d = PlanSheet.View(p, Ground(p), 100, R);
        // muri i aksit A: faqja e jashtme duket, faqja ku i ngjitet soleta −0.15 është e fshehur
        Assert.Equal(new[] { Layers.PlanEdge }, Lines(d, new(-125, 1500), new(-125, 2500)));
        Assert.Equal(new[] { Layers.PlanBeamEdge }, Lines(d, new(125, 1500), new(125, 2500)));
        // trau −0.15 ndërmjet dy soletave −0.15: të dyja faqet të fshehura
        foreach (double x in new[] { 3350.0, 3650 }) Assert.Equal(new[] { Layers.PlanBeamEdge }, Lines(d, new(x, 1500), new(x, 2500)));
        // trau i aksit B: majtas shkalla 0.00/−0.15, djathtas soleta në kuotën e tij
        Assert.Contains(Layers.PlanEdge, Lines(d, new(5850, 1500), new(5850, 2500)));
        Assert.Equal(new[] { Layers.PlanBeamEdge }, Lines(d, new(6150, 1500), new(6150, 2500)));
    }

    [Fact]
    public void Joist_slab_at_another_level_stays_a_joist_slab()
    {
        var p = Model(); var g = Ground(p);
        var st = Assert.Single(g.Slabs, s => PlanSheet.IsJoist(s.Kind));
        Assert.True(st.Off); Assert.Equal(-150, st.Z);
        var jf = Assert.Single(JoistDesign.Run(p, R));
        Assert.Single(jf.Panels);
    }

    [Fact]
    public void Column_cut_at_the_slab_step_is_not_transferred()
    {
        // në Revit kolona e bodrumit mbaron në −0.15 dhe ajo sipër fillon në 0.00
        var p = Model();
        foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z < -100)) c.P2 = c.P2 with { Z = -150 };
        Assert.DoesNotContain(Ground(p).Cuts, c => c.OnSlab);
        Assert.Equal(4, Ground(p).Cuts.Count(c => c.Column && !c.Below));
    }

    [Theory]
    [InlineData(-550, false)]
    [InlineData(-190, true)]
    public void Beam_far_below_a_slab_does_not_support_it(double z, bool holds)
    {
        var p = Model(); int n = PlanSheet.Panels(Ground(p), Ground(p).Obstacles).Count;
        p.Elements.Add(new Element { Id = "TX", Cat = Cat.Beam, Type = "T30x30", B = 300, H = 300, P1 = new P3(12000, 8000, z), P2 = new P3(18000, 8000, z), BaseLevel = "PERDHE" });
        var g = Ground(p); var b = Assert.Single(g.Beams, x => x.Id == "TX");
        Assert.Equal(holds, !b.Free);
        Assert.Equal(holds ? n + 1 : n, PlanSheet.Panels(g, g.Obstacles).Count);
    }

    [Fact]
    public void Empty_bay_between_lowered_beams_gets_its_slab_at_their_level()
    {
        var p = Model();
        p.Elements.RemoveAll(e => e.Cat == Cat.Slab && e.Outline.Average(q => q.X) < 3000 && e.Outline.Average(q => q.Y) > 5500);
        // i mbyllur nga trarë në katër anët, jo nga muret
        p.Elements.RemoveAll(e => e.Cat == Cat.Wall && (e.P1.X + e.P2.X) / 2 < 6000 && e.P1.Y > 5500);
        void Beam(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = id, Cat = Cat.Beam, Type = "T30x50", B = 300, H = 500, P1 = new P3(x0, y0, -150), P2 = new P3(x1, y1, -150), BaseLevel = "PERDHE" });
        Beam("TA", 0, 5500, 0, 11000); Beam("TB", 0, 11000, 6000, 11000);
        var s = Assert.Single(Ground(p).Slabs, x => x.Id.Length == 0);
        Assert.Equal(-150, s.Z); Assert.True(s.Off);
    }

    [Fact]
    public void Editor_level_has_the_same_elements_as_the_plan()
    {
        var p = Model(); var lv = p.Levels.Single(l => l.Elev == 0); var g = Ground(p);
        var ed = PlanLevel.Of(p, lv);
        Assert.Equal(g.Beams.Select(b => b.Id).Distinct().OrderBy(x => x), ed.Els.Where(e => e.E.Cat == Cat.Beam).Select(e => e.Id).OrderBy(x => x));
        Assert.Contains(ed.Els, e => e.E.Cat == Cat.Column && e.Below);
        Assert.Equal(8, ed.Els.Count(e => e.E.Cat == Cat.Wall && e.Below));
    }

    [Fact]
    public void Low_parapet_stays_a_cut_element_and_does_not_hold_the_slab()
    {
        var p = Model();
        p.Elements.Add(new Element { Id = "PX", Cat = Cat.Wall, Type = "PARAPET 15", B = 150, H = 500, P1 = new P3(1000, 2000, -150), P2 = new P3(2500, 2000, -150), BaseLevel = "PERDHE" });
        var c = Assert.Single(Ground(p).Cuts, x => x.Id == "PX");
        Assert.True(c.Free);
        // parapeti që fillon në vetë kuotën e katit pritet si më parë
        var q = Model(); q.Elements.Add(new Element { Id = "PY", Cat = Cat.Wall, Type = "PARAPET 15", B = 150, H = 500, P1 = new P3(8000, 2000, 0), P2 = new P3(9500, 2000, 0), BaseLevel = "PERDHE" });
        Assert.False(Assert.Single(Ground(q).Cuts, x => x.Id == "PY").Below);
    }

    [Fact]
    public void Lower_wall_that_runs_past_the_wall_above_shows_the_rest()
    {
        // muri sipër zë 60% të atij poshtë: pjesa tjetër duhet të dalë si mur poshtë soletës
        var p = Model(); var up = p.Levels.Single(l => l.Elev == 0);
        p.Elements.Add(new Element { Id = "WU", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 3200, P1 = new P3(18000, 4000, 0), P2 = new P3(18000, 11000, 0), BaseLevel = "PERDHE", TopLevel = "KATI 1" });
        var on = Ground(p).Cuts.Where(c => !c.Column && Math.Abs(c.Poly.Average(q => q.X) - 18000) < 50).ToList();
        Assert.Contains(on, c => !c.Below && Geo.Inside(c.Poly, new P2(18000, 7000)));
        Assert.Contains(on, c => c.Below && Geo.Inside(c.Poly, new P2(18000, 2000)));
        Assert.Contains(on, c => c.Below && Geo.Inside(c.Poly, new P2(18000, -2500)) && c.Dz == -150);
    }

    [Fact]
    public void Same_plan_at_two_storeys_is_typical_only_when_the_drop_is_the_same()
    {
        VkProject Two(double drop)
        {
            var p = new VkProject(); foreach (var (n, z) in new[] { ("THEMELI", -3000.0), ("KATI 1", 0), ("KATI 2", 3000) }) p.Levels.Add(new Level { Name = n, Elev = z });
            int id = 1;
            foreach (var (z, dz) in new[] { (0.0, -150.0), (3000, drop) })
            {
                p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Type = "S20", B = 200, Outline = Q(0, 0, 5000, 5000).Select(q => new P3(q.X, q.Y, z)).ToList() });
                p.Elements.Add(new Element { Id = $"T{id++}", Cat = Cat.Beam, Type = "T30x50", B = 300, H = 500, P1 = new P3(0, -2000, z + dz), P2 = new P3(5000, -2000, z + dz) });
            }
            return p;
        }
        Assert.Contains(PlanSheet.Floors(Two(-150), R), f => f.Typical);
        Assert.DoesNotContain(PlanSheet.Floors(Two(-300), R), f => f.Typical);
    }
}
