using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Radha e pamjes në plan: kolona, muri, trau, soleta; trarët e plotë deri te mbështetja; elementet që kalojnë nga kati.</summary>
public class PlanPriorityTests
{
    static readonly Urim R = new();
    static int _id;

    static Element Col(double x, double y, double z0 = 0, double z1 = 6000, double b = 800, double h = 500, double ang = 0) =>
        new() { Id = $"C{++_id}", Cat = Cat.Column, Type = "K", B = b, H = h, P1 = new(x, y, z0), P2 = new(x, y, z1), Angle = ang };
    static Element Beam(P2 a, P2 b, double w = 300, double h = 600, double z = 3000) =>
        new() { Id = $"B{++_id}", Cat = Cat.Beam, Type = "T", B = w, H = h, P1 = new(a.X, a.Y, z), P2 = new(b.X, b.Y, z) };
    static Element Wall(P2 a, P2 b, double z0, double h, double t = 250) =>
        new() { Id = $"W{++_id}", Cat = Cat.Wall, Type = "M25", B = t, H = h, P1 = new(a.X, a.Y, z0), P2 = new(b.X, b.Y, z0) };
    static Element Slab(double z, params P2[] q) =>
        new() { Id = $"S{++_id}", Cat = Cat.Slab, Type = "S20", B = 200, Outline = q.Select(v => new P3(v.X, v.Y, z)).ToList() };

    static VkProject Of(params Element[] els)
    {
        var p = new VkProject();
        p.Levels.AddRange(new[] { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 }, new Level { Name = "KATI 2", Elev = 6000 } });
        p.Elements.AddRange(els);
        return p;
    }
    static PlanSheet.Floor At(VkProject p, double z) => PlanSheet.Floors(p, R).Single(f => f.Z == z);

    /// <summary>Kolona 80x50 te skaji: në të majtë trau 30x60, në të djathtë muri; trau 120x30 vjen i pjerrët dhe në model mbaron te aksi i saj.</summary>
    static (VkProject P, Element Col, Element Edge, Element Wall, Element Wide) Corner()
    {
        var c = Col(0, 0); var c2 = Col(-6000, 0); var c3 = Col(-3500, -5000);
        var edge = Beam(new(-6000, 100), new(0, 100)); var w = Wall(new(0, 100), new(3000, 100), 0, 6000);
        var wide = Beam(new(-3500, -5000), new(0, 0), 1200, 300);
        return (Of(c, c2, c3, edge, w, wide, Beam(new(-6000, -5000), new(3000, -5000)),
                   Slab(3000, new(-6400, -5400), new(3150, -5400), new(3150, 225), new(-6400, 225))), c, edge, w, wide);
    }

    static bool Held(IReadOnlyList<P2> p, P2 q) => Geo.Inside(p, q) || Geo.DistToPoly(p, q) < 1;

    [Fact]
    public void Wide_beam_runs_to_the_wall_and_beam_beyond_the_column_axis()
    {
        var (p, col, _, _, wide) = Corner(); var f = At(p, 3000);
        var b = f.Beams.Single(x => x.Id == wide.Id);
        var others = f.Beams.Where(x => x != b).Select(x => x.Poly).Concat(f.Cuts.Select(x => x.Poly)).ToList();
        foreach (var q in new[] { b.Poly[1], b.Poly[2] }) Assert.Contains(others, o => Held(o, q));
        // drejtimi dhe gjerësia mbeten
        Assert.True(Math.Abs((b.Poly[1] - b.Poly[0]).Unit.Cross((wide.P2.XY - wide.P1.XY).Unit)) < 1e-6);
        Assert.Equal(1200, Math.Abs((b.Poly[2] - b.Poly[1]).Dot((wide.P2.XY - wide.P1.XY).Unit.Perp)), 3);
        // nuk del përtej skajit të ndërtesës
        Assert.All(b.Poly, q => Assert.True(q.Y < 250));
    }

    [Theory]
    [InlineData(0.0, 150)]
    [InlineData(0.37, 0)]
    [InlineData(0.37, 150)]
    [InlineData(-0.5, 120)]
    public void Beam_that_stops_short_reaches_the_face_of_the_carrying_beam(double turn, double gap)
    {
        // trau mbajtës vertikal te x = 0; trau tjetër vjen nga e djathta i kthyer me "turn" dhe në model mbaron "gap" para faqes
        var u = new P2(1, 0).Rot(turn); var start = new P2(150 + gap, 0);
        var low = Beam(start, start + u * 5000, 800, 800, 2830);
        var end = start + u * 5000;
        var p = Of(Col(0, -4000), Col(0, 4000), Beam(new(0, -4000), new(0, 4000)), low, Col(end.X, end.Y));
        var f = At(p, 3000); var b = f.Beams.Single(x => x.Id == low.Id); var main = f.Beams.Single(x => x != b);
        var near = b.Poly.OrderBy(q => (q - start).Len).Take(2).ToList();
        Assert.All(near, q => { Assert.True(Held(main.Poly, q)); Assert.InRange(q.X, -150, 151); });
        // faqja e traut më të lartë mbetet e plotë edhe ku i ngjitet trau −0.17 (shkalla shihet)
        var d = PlanSheet.View(p, f, 100, R);
        Assert.Contains(Lines(d, new(150, -300), new(150, 300)), l => l is Layers.PlanEdge or Layers.PlanBeamEdge);
    }

    [Fact]
    public void Free_cantilever_and_far_beams_stay_as_modelled()
    {
        var cant = Beam(new(0, 0), new(2000, 0)); var far = Beam(new(2600, -3000), new(2600, 3000));
        var p = Of(Col(0, 0), Beam(new(0, 0), new(-5000, 0)), Col(-5000, 0), cant, far, Col(2600, -3000), Col(2600, 3000));
        Assert.Equal(2000, At(p, 3000).Beams.Where(b => b.Id != far.Id).SelectMany(b => b.Poly).Max(q => q.X), 3);
    }

    [Fact]
    public void Two_beams_close_the_corner()
    {
        var a = Beam(new(-5000, 0), new(0, 0)); var b = Beam(new(0, 0), new(0, -5000));
        var f = At(Of(Col(-5000, 0), Col(0, -5000), a, b), 3000);
        Assert.Contains(f.Beams, x => Held(x.Poly, new P2(145, 145)));
    }

    [Fact]
    public void Beams_in_one_line_on_both_sides_of_a_beam_do_not_grow_into_each_other()
    {
        // qoshja: trau 80x100 mbaron mbi traun vertikal, trau −0.17 vazhdon në të njëjtën vijë pak më tej (faqet e jashtme në një vijë)
        var u = new P2(1, 0).Rot(-0.37); P2 L(double t) => u * t;
        var hi = Beam(L(-5000), L(20), 800, 1000); var lo = Beam(L(280), L(5000), 800, 800, 2830);
        var main = Beam(new(0, -5000), new(0, 0));
        var p = Of(Col(L(-5000).X, L(-5000).Y), Col(0, -5000), Col(L(5000).X, L(5000).Y), hi, lo, main);
        var f = At(p, 3000); var a = f.Beams.Single(x => x.Id == hi.Id).Poly; var b = f.Beams.Single(x => x.Id == lo.Id).Poly; var m = f.Beams.Single(x => x.Id == main.Id).Poly;
        Assert.Equal(4, a.Count); Assert.Equal(4, b.Count);
        Assert.True(a.Max(q => q.Dot(u)) < 25);                                 // si në model, pingul
        Assert.All(b.OrderBy(q => q.Dot(u)).Take(2), q => Assert.True(Held(m, q) || Held(a, q), $"{q.X:0},{q.Y:0}"));
    }

    [Fact]
    public void Spans_of_a_wide_beam_have_no_seam_at_the_column()
    {
        var p = Of(Col(-5000, 0), Col(0, 0, h: 300), Col(5000, 0), Beam(new(-5000, 0), new(5000, 0), 1200, 300));
        var f = At(p, 3000); Assert.Equal(2, f.Beams.Count);
        var d = PlanSheet.View(p, f, 100, R);
        Assert.DoesNotContain(Lines(d, new(0, 300), new(0, 500)), Outline); Assert.DoesNotContain(Lines(d, new(0, -500), new(0, -300)), Outline);
        Assert.Contains(Lines(d, new(2000, 600), new(3000, 600)), Outline);
    }

    [Fact]
    public void Beam_end_does_not_enter_the_shaft()
    {
        // kafaz 2.5 x 2.5 m; trau 70x30 vjen i pjerrët te muri i sipërm, gjysma e tij jashtë murit të majtë
        P2 a = new(0, 0), b = new(2500, 0), c = new(2500, 2500), e = new(0, 2500); var beam = Beam(new(300, 7000), new(60, 2500), 700, 300);
        var p = Of(Wall(a, b, 0, 6000), Wall(b, c, 0, 6000), Wall(c, e, 0, 6000), Wall(e, a, 0, 6000), Col(300, 7000), beam);
        var q = At(p, 3000).Beams.Single().Poly;
        for (double x = 135; x < 2300; x += 40) for (double y = 135; y < 2300; y += 40) Assert.False(Geo.Inside(q, new(x, y)), $"{x},{y}");
    }

    [Fact]
    public void Corner_of_a_skew_beam_does_not_cross_the_wall_it_ends_on()
    {
        // trau 70x30 kalon mbi murin e sipërm të kafazit me 22° dhe mbaron te qoshja: cepi i poshtëm dilte në dritën e kafazit
        P2 a = new(0, 0), b = new(3800, 0), c = new(3800, -2000), e = new(0, -2000);
        var p = Of(Wall(a, b, 0, 6000), Wall(b, c, 0, 6000), Wall(c, e, 0, 6000), Wall(e, a, 0, 6000), Col(0, 1550), Beam(new(0, 1550), new(3800, 0), 700, 300));
        var q = At(p, 3000).Beams.Single().Poly;
        for (double x = 135; x < 3660; x += 40) for (double y = -1860; y < -135; y += 40) Assert.False(Geo.Inside(q, new(x, y)), $"{x},{y}");
        Assert.True(Geo.Inside(q, new(1900, 775)));
    }

    [Theory]
    [InlineData(0)]          // muri në drejtimin e traut: trau mbaron te balli i tij
    [InlineData(45)]         // muri i pjerrët 45° te skaji
    [InlineData(20)]
    public void Beam_end_on_a_wall_that_is_not_perpendicular_is_supported(double deg)
    {
        var d = new P2(-1, 0).Rot(deg * Math.PI / 180); P2 o = new(0, 0);
        var p = Of(Wall(deg == 0 ? o : o - d * 1000, o + d * 2000, 0, 3000), Col(6000, 0), Beam(o, new(6000, 0)));
        var ln = Beams.Lines(p).Single(); var sp = Assert.Single(ln.Spans);
        Assert.Equal(SupportKind.Wall, sp.Left?.Kind); Assert.Equal(SupportKind.Column, sp.Right?.Kind);
        Assert.InRange(sp.Left!.Hi, -1, 400);
    }

    [Fact]
    public void Wall_that_runs_along_the_beam_is_not_a_point_support()
    {
        var p = Of(Wall(new(0, 0), new(4000, 0), 0, 3000), Col(6000, 0), Beam(new(0, 0), new(6000, 0)));
        Assert.DoesNotContain(Beams.Lines(p).Single().Supports, x => x.Kind == SupportKind.Wall);
    }

    /// <summary>Shtresat e vijave (mm letre 1:100) që kalojnë mbi mesin e segmentit a–b.</summary>
    static List<string> Lines(Vk.Core.Drawing.Drawing d, P2 a, P2 b)
    {
        var m = (a + b) / 2 * 0.01; var u = (b - a).Unit;
        bool On(P2 p, P2 q) => Math.Abs((q - p).Unit.Cross(u)) < 0.01 && Geo.DistToSeg(m, p, q) < 0.05;
        return Segs(d).Where(s => On(s.A, s.B)).Select(s => s.L).ToList();
    }
    static IEnumerable<(P2 A, P2 B, string L)> Segs(Vk.Core.Drawing.Drawing d) => d.Items.SelectMany(i => i switch
    {
        Line l => new[] { (l.A, l.B, l.Layer) },
        PLine l => Enumerable.Range(0, l.Closed ? l.Pts.Count : l.Pts.Count - 1).Select(k => (l.Pts[k], l.Pts[(k + 1) % l.Pts.Count], l.Layer)).ToArray(),
        _ => Array.Empty<(P2, P2, string)>(),
    });
    static bool Outline(string l) => l is Layers.Concrete or Layers.PlanEdge or Layers.PlanBeamEdge;

    [Fact]
    public void Column_outline_is_complete_and_the_others_stop_at_its_face()
    {
        var (p, col, _, wall, _) = Corner(); var f = At(p, 3000); var d = PlanSheet.View(p, f, 100, R);
        var c = f.Cuts.Single(x => x.Id == col.Id).Poly;
        for (int i = 0; i < 4; i++)
            for (double t = 0.05; t < 1; t += 0.1)
            {
                var q = c[i] + (c[(i + 1) % 4] - c[i]) * t; var u = (c[(i + 1) % 4] - c[i]).Unit;
                Assert.Contains(Layers.Concrete, Lines(d, q - u, q + u));
            }
        // brenda kolonës nuk hyn asnjë vijë e murit, traut a soletës; brenda murit asnjë vijë e traut a soletës
        var inner = Geo.Offset(c, Geo.Area(c) > 0 ? 25 : -25);
        Assert.DoesNotContain(Segs(d).Where(s => Outline(s.L)), s => Crosses(s.A * 100, s.B * 100, inner));
        var w = f.Cuts.Single(x => !x.Column).Poly; var wi = Geo.Offset(w, Geo.Area(w) > 0 ? 25 : -25);
        Assert.DoesNotContain(Segs(d).Where(s => s.L is Layers.PlanEdge or Layers.PlanBeamEdge), s => Crosses(s.A * 100, s.B * 100, wi));
    }

    static bool Crosses(P2 a, P2 b, IReadOnlyList<P2> poly) => Enumerable.Range(0, 201).Any(i => Geo.Inside(poly, a + (b - a) * (i / 200.0)));

    [Fact]
    public void Fills_follow_the_same_order()
    {
        var (p, _, _, _, _) = Corner(); var d = PlanSheet.View(p, At(p, 3000), 100, R);
        var refs = d.Items.OfType<Hatch>().Select(h => (h.Ref ?? "").Split(':')[0]).Where(x => x is "soletë" or "tra" or "mur" or "kolonë").ToList();
        int Rank(string s) => Array.IndexOf(new[] { "soletë", "tra", "mur", "kolonë" }, s);
        Assert.Equal(refs.OrderBy(Rank), refs);
        Assert.Contains("kolonë", refs); Assert.Contains("mur", refs); Assert.Contains("tra", refs);
    }

    [Fact]
    public void Lower_line_is_cut_at_the_face()
    {
        var box = new List<P2> { new(0, 0), new(100, 0), new(100, 100), new(0, 100) }; var over = new[] { (IReadOnlyList<P2>)box };
        // kalon përmes: dy copa
        var r = PlanSheet.CutLine(new() { new(-500, 50), new(500, 50) }, false, over, 0.5);
        Assert.Equal(2, r.Count); Assert.Equal(0, r[0].P[^1].X, 0); Assert.Equal(100, r[1].P[0].X, 0);
        // mbi faqe: hiqet pjesa e përbashkët
        r = PlanSheet.CutLine(new() { new(-500, 0), new(500, 0) }, false, over, 0.5);
        Assert.Equal(new[] { 500.0, 400 }, r.Select(x => Math.Round((x.P[^1] - x.P[0]).Len)));
        // larg: i njëjti kontur, i mbyllur
        var q = new List<P2> { new(300, 300), new(400, 300), new(400, 400) };
        r = PlanSheet.CutLine(q, true, over); Assert.Same(q, Assert.Single(r).P); Assert.True(r[0].Closed);
        // konturi i mbyllur që pritet: një copë e vetme e hapur, pa kulme të tepërta
        r = PlanSheet.CutLine(new() { new(50, 50), new(400, 50), new(400, 400), new(50, 400) }, true, over, 0.5);
        var o = Assert.Single(r); Assert.False(o.Closed); Assert.Equal(5, o.P.Count);
        Assert.Empty(PlanSheet.CutLine(new() { new(10, 10), new(90, 10), new(90, 90) }, true, over, 0.5));
    }

    [Fact]
    public void Column_and_wall_passing_a_level_are_drawn_there()
    {
        var c = Col(0, 0); var w = Wall(new(4000, 0), new(7000, 0), 0, 6000);
        var p = Of(c, w, Col(0, 5000, 0, 3000), Beam(new(-3000, 0), new(-3000, 5000)), Col(-3000, 0, 0, 3000), Col(-3000, 5000, 0, 3000));
        var f = At(p, 3000);
        Assert.All(new[] { c.Id, w.Id }, id => { var x = f.Cuts.Single(q => q.Id == id); Assert.False(x.Below); Assert.False(x.OnSlab); Assert.Equal(0, x.Dz); });
        Assert.True(f.Cuts.Single(q => q.Id == c.Id).Through);                  // muri ndahet vetë në kate, kolona jo
        // në redaktor zgjidhen edhe ato
        var ed = PlanLevel.Of(p, p.Levels[1]);
        Assert.NotNull(ed.Get(c.Id)); Assert.NotNull(ed.Get(w.Id));
        // niveli pa asgjë tjetër nuk merr plan
        var only = Of(Col(0, 0)); Assert.DoesNotContain(PlanSheet.Floors(only, R), x => x.Z == 3000);
    }

    [Fact]
    public void Column_cut_by_a_joined_wall_gets_its_full_section()
    {
        // muri 25 cm në gjysmën e sipërme të kolonës 80x50: Revit-i jep vetëm gjysmën tjetër
        Profile Half() => new() { Kind = ShapeKind.Polygon, Outline = { new(400, 0), new(400, -250), new(-400, -250), new(-400, 0) } };
        var cut = Col(0, 0, 0, 3000); cut.Profile = Half();
        var turned = Col(20000, 0, 0, 3000, ang: 0.6); turned.Profile = Half();
        var own = Col(10000, 0, 0, 3000); own.Profile = Half();                 // seksion i vërtetë: aty nuk ka mur
        var d = new P2(1, 0).Rot(0.6); var c0 = new P2(20000, 0) + d.Perp * 125;
        var p = Of(cut, turned, own, Wall(new(0, 125), new(5000, 125), 0, 3000), Wall(c0, c0 + d * 4000, 0, 3000));
        string path = Path.Combine(Path.GetTempPath(), $"vk_cut_{Guid.NewGuid():N}.json");
        try
        {
            VkJson.Save(p, path); var log = new List<string>(); var q = Pipeline.Load(path, null, log);
            Element E(Element e) => q.Elements.Single(x => x.Id == e.Id);
            Assert.Null(E(cut).Profile); Assert.Null(E(turned).Profile); Assert.NotNull(E(own).Profile);
            Assert.Contains(log, l => l.Contains("seksionin e plotë: 2"));
            Assert.Equal(800 * 500, Math.Abs(Geo.Area(PlanEl.Outline(E(cut)))), 0);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Skew_wall_supports_only_the_strip_under_the_beam()
    {
        // muri 5 m i gjatë, 65° me traun 30x60: mbështetja është sa pjesa nën tra, jo sa gjithë muri
        double al = 65 * Math.PI / 180; var wu = new P2(Math.Cos(al), Math.Sin(al)) * 2500;
        var b = Beam(new(0, 0), new(8000, 0)); var w = Wall(new P2(8000, 0) - wu, new P2(8000, 0) + wu, 0, 3000);
        var p = Of(Col(0, 0, 0, 3000), w, b);
        var ln = Beams.Lines(p).Single(); var s = ln.Supports.Single(x => x.Kind == SupportKind.Wall);
        Assert.Equal(8000, s.S, 0); Assert.Equal(300 / Math.Tan(al) + 250 / Math.Sin(al), s.W, 0);
        // në plan trau pritet sipas murit, jo përtej tij
        var f = At(p, 3000); var wp = f.Cuts.Single(x => !x.Column).Poly; var poly = f.Beams.Single().Poly;
        Assert.All(new[] { poly[1], poly[2] }, q => Assert.True(Held(wp, q)));
    }
}
