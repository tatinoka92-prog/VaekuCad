using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Qendra e masës dhe e ngurtësisë gjatë punës, pa MIDAS: ndërtesa simetrike, muri që e tërheq qendrën, katet dhe driftet.</summary>
public class CentersTests
{
    const double H = 3000;
    static Element Col(string id, double x, double y, int k) => new() { Id = $"{id}.{k}", Mark = id, Cat = Cat.Column, B = 500, H = 500, P1 = new P3(x, y, k * H), P2 = new P3(x, y, (k + 1) * H) };
    static Element Wall(string id, double x1, double y1, double x2, double y2, int k) => new() { Id = $"{id}.{k}", Mark = id, Cat = Cat.Wall, B = 250, H = H, P1 = new P3(x1, y1, k * H), P2 = new P3(x2, y2, k * H) };
    static Element Beam(string id, double x1, double y1, double x2, double y2, double z, double b) => new() { Id = $"{id}@{z}", Mark = id, Cat = Cat.Beam, B = b, H = 500, P1 = new P3(x1, y1, z), P2 = new P3(x2, y2, z) };

    /// <summary>Ndërtesë 3 × 2 hapësira 6 × 5 m me <paramref name="n"/> kate; soletat mbarojnë te faqja e trarëve.</summary>
    static VkProject Block(int n = 3, double beam = 300, Func<int, Element?>? wall = null)
    {
        var p = new VkProject(); for (int k = 0; k <= n; k++) p.Levels.Add(new Level { Name = k == 0 ? "PERDHE" : $"KATI {k}", Elev = k * H });
        for (int k = 0; k < n; k++)
        {
            double z = (k + 1) * H;
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++)
            {
                p.Elements.Add(Col($"K{i}{j}", i * 6000, j * 5000, k));
                if (i < 3) p.Elements.Add(Beam($"X{i}{j}", i * 6000, j * 5000, (i + 1) * 6000, j * 5000, z, beam)); if (j < 2) p.Elements.Add(Beam($"Y{i}{j}", i * 6000, j * 5000, i * 6000, (j + 1) * 5000, z, beam));
                if (i < 3 && j < 2) { double x0 = i * 6000 + beam / 2, x1 = (i + 1) * 6000 - beam / 2, y0 = j * 5000 + beam / 2, y1 = (j + 1) * 5000 - beam / 2; p.Elements.Add(new() { Id = $"S{i}{j}@{z}", Mark = "S20", Cat = Cat.Slab, Type = "S20", B = 200, Outline = new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) } }); }
            }
            if (wall?.Invoke(k) is { } w) p.Elements.Add(w);
        }
        return p;
    }

    [Fact]
    public void A_symmetric_building_has_both_centres_in_the_middle()
    {
        var c = Centers.Of(Block(), new Urim()); Assert.Equal(3, c.Floors.Count);
        Assert.All(c.Floors, f => { Assert.InRange(f.Cm.X, 8995, 9005); Assert.InRange(f.Cm.Y, 4995, 5005); Assert.True(f.E.Len < 5, $"e = {f.E.Len:0.0}"); Assert.True(f.OkX && f.OkY); });
        Assert.NotEmpty(c.Modes); Assert.True(c.Modes[0].T > c.Modes[1].T || c.Modes[1].T > 0); Assert.Equal(3, c.Drifts.Count);
    }

    [Fact]
    public void A_wall_on_one_side_pulls_the_centre_of_rigidity_towards_it()
    {
        var plain = Centers.Of(Block(), new Urim()); var left = Centers.Of(Block(wall: k => Wall("M1", 0, 0, 0, 5000, k)), new Urim()); var right = Centers.Of(Block(wall: k => Wall("M1", 18000, 0, 18000, 5000, k)), new Urim());
        for (int i = 0; i < 3; i++)
        {
            var (o, l, r) = (plain.Floors[i], left.Floors[i], right.Floors[i]); Assert.True(l.Cr!.Value.X < 5000, $"CR.X = {l.Cr.Value.X:0}"); Assert.True(l.E.X < -3000); Assert.False(l.OkX); Assert.True(l.OkY); Assert.False(l.Ok);
            // muri e rëndon pak katin nga ana e vet, prandaj edhe masa shkon pak majtas; ndërtesa e pasqyruar jep të njëjtin numër
            Assert.InRange(l.Cm.X, o.Cm.X - 600, o.Cm.X); Assert.Equal(18000 - l.Cr.Value.X, r.Cr!.Value.X, 0); Assert.Equal(-l.E.X, r.E.X, 0); Assert.Equal(l.Ry, r.Ry, 0); Assert.True(l.W > o.W);
        }
    }

    /// <summary>Dy blloqe të njëjta në të njëjtat kate: akset A–C dhe E–G.</summary>
    internal static VkProject Twins()
    {
        var p = Block(); foreach (var e in Block().Elements) { var q = new P3(0, 25000, 0); e.Id = "b" + e.Id; e.P1 += q; e.P2 += q; e.Outline = e.Outline.Select(x => x + q).ToList(); p.Elements.Add(e); }
        foreach (var (n, y) in new[] { ("A", 0.0), ("B", 5000), ("C", 10000), ("E", 25000), ("F", 30000), ("G", 35000) }) p.Grids.Add(new Grid { Name = n, A = new P2(-2000, y), B = new P2(20000, y) });
        for (int i = 0; i < 4; i++) p.Grids.Add(new Grid { Name = $"{i + 1}", A = new P2(i * 6000, -2000), B = new P2(i * 6000, 37000) });
        return p;
    }

    /// <summary>Dy kulla në të njëjtat kate: çdo pjesë e katit merr akset që i ka vetëm ajo; ndërtesa e vetme mban emrin e katit.</summary>
    [Fact]
    public void Two_towers_on_the_same_storeys_are_told_apart_by_their_axes()
    {
        var one = Block(); var c1 = Centers.Of(one, new Urim()); Assert.All(c1.Floors, f => Assert.Equal(f.Level.Name, c1.Name(one, f)));
        var p = Twins(); var c = Centers.Of(p, new Urim()); Assert.Equal(6, c.Floors.Count); Assert.Equal(new[] { "KATI 1, A–C", "KATI 1, E–G", "KATI 2, A–C", "KATI 2, E–G", "KATI 3, A–C", "KATI 3, E–G" }, c.Floors.Select(f => c.Name(p, f)).OrderBy(x => x));
        p.Grids.Clear(); Assert.Equal(6, c.Floors.Select(f => c.Name(p, f)).Distinct().Count()); Assert.All(c.Floors, f => Assert.Contains(", pjesa ", c.Name(p, f)));
    }

    /// <summary>Gjatë vizatimit muri mund ta mbulojë krejt një tra të shkurtër: trau bëhet pjesë e murit dhe llogaritja vazhdon.</summary>
    [Theory]
    [InlineData(700, 1700, 0)]
    [InlineData(100, 2100, 0)]
    [InlineData(0, 2200, 0)]
    [InlineData(900, 1200, 0)]
    [InlineData(1000, 1000, 120)]
    [InlineData(1000, 1000, 200)]
    public void A_beam_swallowed_by_a_wall_does_not_stop_the_plan(double a, double b, double across)
    {
        var p = Block(wall: k => Wall("M1", 6000, 2500, 8200, 2500, k)); p.Elements.Add(Beam("T9", 6000 + a, 2500 - across, 6000 + b, 2500 + across, H, 300));
        var r = new Urim(); var lines = Beams.Lines(p); Assert.All(lines, l => Assert.NotEmpty(l.Spans)); Assert.NotEmpty(Vk.Core.Drawing.PlanSheet.Floors(p, r)); Assert.Equal(3, Centers.Of(p, r).Floors.Count);
    }

    [Fact]
    public void Two_walls_placed_symmetrically_bring_the_centre_back()
    {
        var p = Block(wall: k => Wall("M1", 0, 0, 0, 5000, k)); for (int k = 0; k < 3; k++) p.Elements.Add(Wall("M2", 18000, 5000, 18000, 10000, k));
        var c = Centers.Of(p, new Urim()); var one = Centers.Of(Block(wall: k => Wall("M1", 0, 0, 0, 5000, k)), new Urim());
        for (int i = 0; i < 3; i++) { Assert.True(Math.Abs(c.Floors[i].E.X) < 60, $"ex = {c.Floors[i].E.X:0}"); Assert.True(c.Floors[i].Ry > one.Floors[i].Ry); Assert.True(c.Floors[i].Stiff); }
    }

    [Fact]
    public void Slabs_that_end_at_the_face_of_wide_beams_belong_to_the_floor()
    {
        var narrow = Centers.Of(Block(beam: 300), new Urim()); var wide = Centers.Of(Block(beam: 700), new Urim());
        // trarët 70 cm janë më të rëndë: kati i plotë, jo vetëm trarët (rreth 18 × 10 m me 12 – 16 kN/m²)
        Assert.All(narrow.Floors, f => Assert.InRange(f.W, 1700, 3200)); for (int i = 0; i < 3; i++) Assert.InRange(wide.Floors[i].W / narrow.Floors[i].W, 1.0, 1.4);
    }

    [Fact]
    public void Drift_is_the_movement_of_one_storey_not_of_all_below()
    {
        var c = Centers.Of(Block(6), new Urim()); Assert.Equal(6, c.Drifts.Count); Assert.All(c.Drifts, d => { Assert.Equal(H, d.H, 0); Assert.InRange(d.X, 1e-5, 0.05); Assert.InRange(d.Y, 1e-5, 0.05); });
        var top = c.Drift(c.Floors.MaxBy(f => f.Z)!)!; var second = c.Drift(c.Floors.OrderBy(f => f.Z).ElementAt(1))!; Assert.True(top.X < second.X && top.Y < second.Y, "kati i fundit lëviz më pak se i dyti kundrejt katit poshtë");
        // përdredhja i shtohet anës së largët: muri në një anë e rrit driftin sipas Y krahas atij në mes
        var side = Centers.Of(Block(6, wall: k => Wall("M1", 0, 0, 0, 5000, k)), new Urim()); var mid = Centers.Of(Block(6, wall: k => Wall("M1", 6000, 0, 6000, 5000, k)), new Urim()); Assert.True(side.Drifts.Max(d => d.Y) > mid.Drifts.Max(d => d.Y));
    }

    [Fact]
    public void The_plan_shows_the_floor_its_columns_carry()
    {
        var p = Block(); var c = Centers.Of(p, new Urim()); Assert.Equal("KATI 1", c.For(p.Levels[0])[0].Level.Name); Assert.Equal("KATI 3", c.For(p.Levels[2])[0].Level.Name); Assert.Equal("KATI 3", c.For(p.Levels[3])[0].Level.Name);
        Assert.Equal(p.Levels[1].Id, c.PlanOf(c.Floors.Single(f => f.Level.Name == "KATI 2")));
    }

    [Fact]
    public void The_cache_changes_the_time_and_not_the_numbers()
    {
        var r = new Urim(); var cache = new Centers.Cache(); Centers.Of(Block(), r, cache); var moved = Block(wall: k => Wall("M1", 0, 0, 0, 5000, k)); var a = Centers.Of(moved, r, cache); var b = Centers.Of(moved, r);
        Assert.Equal(b.Floors.Count, a.Floors.Count); foreach (var (x, y) in a.Floors.Zip(b.Floors)) { Assert.Equal(y.W, x.W, 6); Assert.Equal(y.Cm.X, x.Cm.X, 6); Assert.Equal(y.Cr!.Value.X, x.Cr!.Value.X, 3); }
        foreach (var (x, y) in a.Drifts.Zip(b.Drifts)) Assert.Equal(y.Y, x.Y, 8);
        // ngarkesa e ndryshuar nuk merret nga kujtesa
        var heavy = new Urim { SlabG2 = 6 }; Assert.True(Centers.Of(moved, heavy, cache).Floors[0].W > a.Floors[0].W * 1.1);
    }

    [Fact]
    public void An_empty_or_unfinished_project_gives_no_error()
    {
        Assert.Empty(Centers.Of(new VkProject(), new Urim()).Floors); var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = H }); p.Elements.Add(Col("K1", 0, 0, 0));
        Assert.Empty(Centers.Of(p, new Urim()).Floors); p.Elements.Add(Block(1).Of(Cat.Slab).First()); var c = Centers.Of(p, new Urim()); Assert.True(c.Floors.Count <= 1); Assert.Empty(c.For(new Level { Name = "X", Elev = 9e5 }));
    }

    /// <summary>Periodat e demove kundrejt analizës me elemente të fundme (baza e ngulur): brenda ±20 %.</summary>
    [Theory]
    [InlineData("mure", 1.132, 0.849)]
    [InlineData("plane", 0.589, 0.542)]
    public void Demo_periods_stay_near_the_finite_element_model(string demo, double t1, double t2)
    {
        var c = Centers.Of(demo == "mure" ? Demo.Walls() : Demo.Plans(), new Urim()); Assert.InRange(c.Modes[0].T, t1 * 0.8, t1 * 1.2); Assert.InRange(c.Modes[1].T, t2 * 0.8, t2 * 1.2);
        Assert.All(c.Floors, f => Assert.NotNull(f.Cr)); Assert.InRange(c.Modes.Sum(m => m.X), 0.5, 1.01); Assert.InRange(c.Modes.Sum(m => m.Y), 0.5, 1.01);
    }

    [Fact]
    public void While_a_wall_is_drawn_the_editor_offers_the_model_with_it()
    {
        var s = new PlanSession(Block(), new PlanFile(), null, new Urim()); var ed = new PlanEditor(s, s.Live.Levels[0]) { SnapOn = false, Ortho = false }; Assert.Null(ed.Trial);
        ed.SetTool(PlanTool.Wall); ed.Click(new P2(0, 0), 50); ed.Move(new P2(0, 5000), 50); ed.Drawing(); var t = ed.Trial; Assert.NotNull(t); Assert.True(t!.Of(Cat.Wall).Any()); Assert.Empty(s.Live.Of(Cat.Wall));
        Assert.True(Centers.Of(t, new Urim()).For(s.Live.Levels[0])[0].E.X < -1000); ed.Key("Escape"); Assert.Null(ed.Trial);
        // kolona që zhvendoset: provë gjatë lëvizjes, asgjë pasi vendoset
        ed.SetTool(PlanTool.Select); ed.Select(new[] { ed.Lv.Els.First(e => e.Cat == Cat.Column).Id }); ed.Start(PlanTool.Move); ed.Move(new P2(900, 700), 50); Assert.True(ed.Preview is { Ok: true }, ed.Preview?.Error ?? $"pa veprim, {ed.Tool}, {ed.Base}"); Assert.NotNull(ed.Trial); ed.Key("Escape"); Assert.Null(ed.Trial);
    }
}
