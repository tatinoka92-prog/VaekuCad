using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Muret me hark, qoshet me kënd çfarëdo, rampat me hark dhe trarët e gjerë mbi kolonë: forma e vërtetë në çdo vend.</summary>
public class CurvedAndSkewTests
{
    static Element ArcWall(double r = 4000, double t = 250, double h = 3000)
    {
        var pts = Enumerable.Range(0, 13).Select(i => new P2(r, 0).Rot(Math.PI / 2 * i / 12)).Select(q => new P3(q.X, q.Y, 0)).ToList();
        return new Element { Id = "H1", Cat = Cat.Wall, Mark = "M1", Type = "MUR 25", B = t, H = h, P1 = pts[0], P2 = pts[^1], Path = pts };
    }
    static Element Straight(string id, P2 a, P2 b, double t = 250, double h = 3000) =>
        new() { Id = id, Cat = Cat.Wall, Mark = id, Type = "MUR 25", B = t, H = h, P1 = new P3(a.X, a.Y, 0), P2 = new P3(b.X, b.Y, 0) };
    static double Vol(Element e, VkProject p) => Solids.Of(p, new Urim()).Single(s => s.E == e).Parts.Sum(Volume);
    static double Volume(Solid s) => (Math.Abs(Geo.Area(s.Outer)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h)))) * Math.Abs(s.Depth);
    static VkProject Of(params Element[] e)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        p.Elements.AddRange(e); return p;
    }

    [Fact]
    public void The_arc_axis_is_measured_along_the_curve_and_goes_with_the_wall()
    {
        var e = ArcWall(); var ax = CurveAxis.Of(e)!;
        Assert.InRange(ax.R!.Value, 3999, 4001); Assert.InRange(ax.Len, 6275, 6284);   // π/2 · 4 m
        foreach (var (u, v) in new[] { (0.0, 0.0), (1500, 125), (3000, -125), (6000, 60), (-200, 40), (ax.Len + 300, -50) })
        {
            var q = ax.Local(ax.At(u, v)); Assert.InRange(q.X, u - 3, u + 3); Assert.InRange(q.Y, v - 1.5, v + 1.5);
        }
        // muri i zhvendosur dhe i kthyer 90°: harku shkon me të
        e.P1 = new P3(10000, 0, 0); e.P2 = new P3(10000, 0, 0) + new P3(-4000, -4000, 0);
        var mv = CurveAxis.Of(e)!; Assert.InRange(mv.Len, 6275, 6284); Assert.InRange((mv.At(mv.Len / 2) - new P2(8000, -2000)).Len, 1168, 1176);   // shigjeta R(1 − cos 45°)
        Assert.Null(CurveAxis.Of(Straight("A", new(0, 0), new(5000, 0))));
    }

    [Fact]
    public void The_arc_wall_has_its_real_plan_volume_and_bars()
    {
        var e = ArcWall(); var p = Of(e); double L = Math.PI / 2 * 4000;
        Assert.InRange(Vol(e, p) / (L * 250 * 3000), 0.995, 1.005);
        Assert.InRange(PlanEl.Outline(e).Average(q => q.Len), 3995, 4005);
        Pipeline.Detail(p, new Urim(), new());
        Assert.NotEmpty(e.Rebar); Assert.Contains(e.Rebar, b => b.Axis is not null);
        foreach (var b in e.Rebar.Where(b => WallPart.IsHor(b.Part) || b.Part is WallPart.Hoop or WallPart.Link))
            for (int k = 0; k < b.Count; k++)
                foreach (var q in b.CurveAt(k)) Assert.InRange(q.XY.Len, 3875, 4125);     // çdo shufër brenda betonit të lakuar
        var one = e.Rebar.First(b => b.Axis is not null && b.Count > 2);
        Assert.InRange((one.Curve[0] + one.Offset(1) - one.CurveAt(1)[0]).Len, 0, 0.01);
        Assert.InRange(ConcreteTakeoff.Of(p, new Urim()).Single(x => x.Id == "H1").Volume / (L * 250 * 3000 / 1e9), 0.99, 1.01);
    }

    [Theory, InlineData(90), InlineData(60), InlineData(120), InlineData(21.3)]
    public void Two_walls_meet_in_a_full_corner_at_any_angle(double deg)
    {
        double a = deg * Math.PI / 180, L = 5000, t = 250, h = 3000;
        var x = Straight("A", new(0, 0), new(L, 0)); var y = Straight("B", new P2(L, 0).Rot(a), new(0, 0));
        var p = Of(x, y);
        // bashkimi i dy shiritave me qoshen e plotë: secili humb brenda sa fiton jashtë, pra L·t për mur
        Assert.InRange(Vol(x, p) / (L * t * h), 0.999, 1.001); Assert.InRange(Vol(y, p) / (L * t * h), 0.999, 1.001);
        var tip = Solids.Of(p, new Urim()).SelectMany(s => s.Parts).SelectMany(s => s.Outer.Select(q => (s.O + s.U * q.X + s.V * q.Y).XY)).Max(q => q.Dot(new P2(-Math.Cos(a / 2), -Math.Sin(a / 2))));
        Assert.InRange(tip, t / 2 / Math.Sin(a / 2) - 1, t / 2 / Math.Sin(a / 2) + 1);
    }

    [Fact]
    public void A_wall_that_ends_in_another_is_cut_at_its_near_face()
    {
        var x = Straight("A", new(0, 0), new(8000, 0)); var y = Straight("B", new(4000, 0), new(4000, 5000)); var p = Of(x, y);
        Assert.InRange(Vol(x, p) / (8000d * 250 * 3000), 0.999, 1.001); Assert.InRange(Vol(y, p) / (4875d * 250 * 3000), 0.999, 1.001);
    }

    static Element Ramp(IEnumerable<P3> o) => new() { Id = "R1", Cat = Cat.Slab, Type = "RAMPA 20", B = 200, Outline = o.ToList() };

    [Fact]
    public void An_arc_ramp_rises_with_its_angle_in_3d()
    {
        P3 At(double r, double t) { var q = new P2(r, 0).Rot(Math.PI / 2 * t); return new P3(q.X, q.Y, 550 * t); }
        var e = Ramp(Enumerable.Range(0, 17).Select(i => At(7000, i / 16.0)).Concat(Enumerable.Range(0, 11).Select(i => At(1500, 1 - i / 10.0))));
        var arc = RampArc.Of(e.Outline)!;
        Assert.InRange(arc.R0, 1495, 1505); Assert.InRange(arc.R1, 6995, 7005); Assert.InRange(Math.Abs(arc.Sweep), 1.56, 1.58);
        Assert.InRange(arc.Slope(arc.Rm), 0.081, 0.083);                         // 0.55 / (π/2 · 4.25)
        Assert.InRange(arc.Z(new P2(3000, 3000)), 270, 280);
        var tris = Solids.Of(Of(e), new Urim()).Single().Solid3D.SelectMany(s => s.Mesh().Tris).SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
        foreach (var q in tris.Where(q => q.XY.Len is > 1400 and < 7100))
        {
            double z = arc.Z(q.XY); Assert.True(q.Z < z + 40 && q.Z > z - 260, $"{q}");     // pllaka 20 cm nën sipërfaqen e vet, jo e sheshtë
        }
        Assert.InRange(tris.Max(q => q.Z), 545, 560);
    }

    [Fact]
    public void A_straight_ramp_with_transitions_keeps_its_slopes_and_is_no_arc()
    {
        double[] s = { 0, 2000, 7000, 9000 }, z = { 0, 217, 1303, 1520 };
        var e = Ramp(s.Select((v, i) => new P3(0, -v, z[i])).Concat(s.Reverse().Select((v, i) => new P3(5250, -v, z[3 - i]))));
        Assert.Null(RampArc.Of(e.Outline));
        var b = Solids.Of(Of(e), new Urim()).Single(); Assert.Equal(3, b.Parts.Count);
        Assert.InRange(b.Parts.Sum(Volume) / (9000d * 5250 * 200), 0.98, 1.03);
    }

    [Fact]
    public void A_wide_beam_over_the_column_gives_no_span_of_zero_length()
    {
        // trau hyn te trau i gjerë 120 cm që qëndron mbi murin; muri është 47 cm nga aksi i trarit të gjerë
        var p = Of(); p.Info.Name = "x";
        Element B(string id, P2 a, P2 b, double w) => new() { Id = id, Cat = Cat.Beam, Mark = id, Type = "TRA", B = w, H = 300, P1 = new P3(a.X, a.Y, 3000), P2 = new P3(b.X, b.Y, 3000) };
        p.Elements.Add(Straight("M", new(475, -2000), new(475, 2000))); p.Elements.Add(B("W", new(0, -3000), new(0, 3000), 1200)); p.Elements.Add(B("T", new(0, 0), new(6000, 0), 300));
        p.Elements.Add(new Element { Id = "K", Cat = Cat.Column, Mark = "K1", Type = "K 50x50", B = 500, H = 500, P1 = new P3(6000, 0, 0), P2 = new P3(6000, 0, 3000) });
        var ln = Beams.Lines(p).Single(l => l.Elements.Any(e => e.Id == "T"));
        var sp = Assert.Single(ln.Spans); Assert.InRange(sp.Face1 - sp.Face0, 5145, 5155); Assert.Equal(SupportKind.Wall, sp.Left!.Kind);
    }

    [Fact]
    public void In_the_turned_wing_no_beam_span_is_zero_or_negative()
    {
        Assert.All(Beams.Lines(Demo.Wing()).SelectMany(l => l.Spans), s => Assert.True(s.Face1 - s.Face0 > 100, s.Label("T")));
    }
}
