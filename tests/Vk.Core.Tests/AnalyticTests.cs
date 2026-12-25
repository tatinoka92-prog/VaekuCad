using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Lidhjet analitike: kolona në mes, trau dhe muri i vizatuar te cepi ose te faqja lidhet vetë në vendin e duhur.</summary>
public class AnalyticTests
{
    static readonly Level Up = new() { Name = "KATI 1", Elev = 3000 };
    static VkProject New(params Element[] els)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(Up); p.Elements.AddRange(els); return p;
    }
    static Element Col(string id, double x, double y, double b = 500, double h = 500, double angle = 0, double z0 = 0, double z1 = 3000) => new() { Id = id, Mark = id, Cat = Cat.Column, B = b, H = h, Angle = angle, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1) };
    static Element Beam(string id, double x1, double y1, double x2, double y2, double b = 300, double h = 500, double z = 3000) => new() { Id = id, Mark = id, Cat = Cat.Beam, B = b, H = h, P1 = new P3(x1, y1, z), P2 = new P3(x2, y2, z) };
    static Element Wall(string id, double x1, double y1, double x2, double y2, double t = 250, double z0 = 0, double h = 3000) => new() { Id = id, Mark = id, Cat = Cat.Wall, B = t, H = h, P1 = new P3(x1, y1, z0), P2 = new P3(x2, y2, z0) };
    static AnalyticFloor Of(VkProject p, string level = "KATI 1") => Analytic.Floor(p, PlanLevel.Of(p, p.Levels.First(l => l.Name == level)));
    static ALink One(AnalyticFloor f, string elem, string host) => Assert.Single(f.Links, l => l.Elem == elem && l.Host == host);
    static void Near(P2 a, double x, double y, double tol = 1) => Assert.True((a - new P2(x, y)).Len <= tol, $"{a} ≠ {x}, {y}");

    [Fact]
    public void A_beam_on_the_column_axis_goes_straight_to_its_node()
    {
        var f = Of(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 0, 6000, 0)));
        foreach (var (k, end) in new[] { ("K1", 0), ("K2", 1) }) { var l = One(f, "T1", k); Assert.Equal(LinkKind.Direct, l.Kind); Assert.Equal(end, l.End); Assert.True(l.Ok); }
        Assert.Equal(2, f.Links.Count); Assert.Equal("2 direkt", Analytic.Sum(f));
    }

    [Theory]
    [InlineData(40, LinkKind.Direct, true)]       // ≤ 5 cm: çohet te nyja
    [InlineData(100, LinkKind.Rigid, true)]       // faqja e traut te faqja e kolonës, e = 10 ≤ bc/4
    [InlineData(200, LinkKind.Rigid, false)]      // mbi bc/4 = 12.5
    public void A_beam_at_the_side_of_the_column_gets_a_rigid_link(double e, LinkKind kind, bool ok)
    {
        var f = Of(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, e, 6000, e)));
        var l = One(f, "T1", "K1"); Assert.Equal(kind, l.Kind); Assert.Equal(ok, l.Ok); Near(l.Node, 0, 0); Near(l.Axis, 0, e); Assert.Equal(125, l.Limit, 1);
        Near(l.E, 0, e);                                                                                   // modeli fizik mbetet ku u vizatua
    }

    [Fact]
    public void A_beam_that_ends_on_the_column_face_is_carried_to_the_centre()
    {
        var f = Of(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 250, 0, 5750, 0)));
        Assert.Equal(LinkKind.Direct, One(f, "T1", "K1").Kind); Assert.Equal(LinkKind.Direct, One(f, "T1", "K2").Kind);
        var b = Assert.Single(f.Bars, x => x.Elem == "T1"); Near(b.Pts[0], 0, 0); Near(b.Pts[^1], 6000, 0);
    }

    [Fact]
    public void In_a_turned_column_the_offsets_follow_its_own_sides()
    {
        double a = 21.3 * Math.PI / 180; P2 u = new(Math.Cos(a), Math.Sin(a)), n = u.Perp, q0 = n * 100, q1 = u * 6000 + n * 100;
        var f = Of(New(Col("K1", 0, 0, 800, 500, a), Col("K2", u.X * 6000, u.Y * 6000, 800, 500, a), Beam("T1", q0.X, q0.Y, q1.X, q1.Y)));
        var l = One(f, "T1", "K1"); var v = Analytic.Local(l, Col("K1", 0, 0, 800, 500, a)); Near(v, 0, 100); Assert.Equal(LinkKind.Rigid, l.Kind); Assert.Equal(125, l.Limit, 1); Assert.True(l.Ok);
    }

    [Fact]
    public void A_beam_over_a_middle_column_gets_a_node_there_and_a_cantilever_end_stays_free()
    {
        var f = Of(New(Col("K1", 0, 0), Col("K2", 5000, 0), Beam("T1", 0, 0, 7000, 0)));
        Assert.Equal(2, One(f, "T1", "K2").End); var free = Assert.Single(f.Links, l => l.Kind == LinkKind.Free); Assert.Equal(1, free.End); Near(free.Axis, 7000, 0); Assert.True(free.Ok);
        Assert.Equal(3, Assert.Single(f.Bars, b => b.Elem == "T1").Pts.Count);
    }

    [Fact]
    public void A_beam_that_touches_nothing_is_open()
    {
        var f = Of(New(Col("K1", 0, 0), Beam("T1", 3000, 3000, 6000, 3000))); Assert.Equal(2, f.Count(LinkKind.Open)); Assert.All(f.Links, l => Assert.False(l.Ok)); Assert.Contains("2 pa lidhje", Analytic.Sum(f));
    }

    [Theory]
    [InlineData(3000, true)]                 // pingul: mbaron te faqja e murit
    [InlineData(4500, true)]                 // i pjerrët
    public void A_beam_that_ends_at_a_wall_goes_to_the_wall_axis(double y, bool direct)
    {
        var f = Of(New(Wall("M1", 6000, 0, 6000, 6000), Col("K1", 0, 3000), Beam("T1", 0, 3000, 5875, y)));
        var l = One(f, "T1", "M1"); Assert.Equal(1, l.End); Assert.Equal(direct, l.Kind == LinkKind.Direct); Assert.Equal(6000, l.Node.X, 1); Near(f.Bars.First(b => b.Elem == "T1").Pts[^1], 6000, l.Node.Y);
    }

    [Fact]
    public void A_beam_in_line_with_a_wall_goes_to_the_wall_end()
    {
        var f = Of(New(Wall("M1", 0, 0, 2000, 0), Col("K1", 7000, 0), Beam("T1", 2000, 0, 7000, 0))); var l = One(f, "T1", "M1"); Assert.Equal(LinkKind.Direct, l.Kind); Near(l.Node, 2000, 0);
        // faqe më faqe: zhvendosja mbetet si lidhje e ngurtë te skaji i murit
        f = Of(New(Wall("M1", 0, 0, 2000, 0, 200), Col("K1", 7000, 100, 600, 600), Beam("T1", 2000, 100, 7000, 100, 400))); l = One(f, "T1", "M1"); Assert.Equal(LinkKind.Rigid, l.Kind); Near(l.E, 0, 100);
    }

    [Fact]
    public void A_secondary_beam_goes_to_the_axis_of_the_beam_that_carries_it()
    {
        var f = Of(New(Col("K1", 0, 0), Col("K2", 6000, 0), Col("K3", 3000, 5000), Beam("T1", 0, 0, 6000, 0), Beam("T2", 3000, 150, 3000, 5000)));
        var l = One(f, "T2", "T1"); Assert.Equal(LinkKind.Direct, l.Kind); Assert.Equal(0, l.End); Near(l.Node, 3000, 0); Assert.DoesNotContain(f.Links, x => x.Elem == "T1" && x.Host == "T2");
    }

    [Fact]
    public void A_wall_drawn_at_the_column_corner_is_tied_to_its_centre()
    {
        // faqja e murit te faqja e kolonës 50x50: aksi 12.5 cm nga qendra
        var f = Of(New(Col("K1", 0, 0), Col("K2", 6000, 0), Wall("M1", 250, 125, 5750, 125)), "PERDHE"); var l = One(f, "M1", "K1");
        Assert.Equal(LinkKind.Rigid, l.Kind); Assert.Equal(0, l.End); Near(l.Node, 0, 0); Near(l.Axis, 250, 125); Assert.True(l.Ok); Assert.Equal(1, One(f, "M1", "K2").End);
    }

    [Fact]
    public void Two_walls_share_the_node_where_their_axes_meet()
    {
        // muret vizatohen deri te faqja e tjetrit: akset zgjaten deri te kryqëzimi
        var f = Of(New(Wall("M1", 0, 0, 4000, 0), Wall("M2", 0, 125, 0, 3000)), "PERDHE"); var l = One(f, "M2", "M1"); Assert.Equal(LinkKind.Direct, l.Kind); Near(l.Node, 0, 0); Near(f.Bars.First(b => b.Elem == "M2").Pts[0], 0, 0);
    }

    [Fact]
    public void A_smaller_column_above_keeps_a_rigid_link_to_the_one_below()
    {
        var p = New(Col("K1", 0, 0, 500, 500), Col("K1b", 100, 0, 300, 500, 0, 3000, 6000)); p.Levels.Add(new Level { Name = "KATI 2", Elev = 6000 });
        var l = One(Of(p), "K1b", "K1"); Assert.Equal(LinkKind.Rigid, l.Kind); Near(l.E, 100, 0); Assert.Equal(Cat.Column, l.Cat);
        // trau i katit mbahet nga kolona poshtë, por duket edhe te ajo që niset nga plani
        p.Elements.Add(Beam("T1", 0, 0, 6000, 0)); p.Elements.Add(Col("K2", 6000, 0)); p.Elements.Add(Col("K2b", 6000, 0, 500, 500, 0, 3000, 6000)); var f = Of(p);
        Assert.Equal(new[] { "K1b", "T1" }, f.Of("K1b").Select(x => x.Elem).OrderBy(x => x)); Assert.Equal("T1", Assert.Single(f.Of("K2b")).Elem); Assert.Equal("T1", Assert.Single(f.Of("K2").Where(x => x.Cat != Cat.Column)).Elem);
    }

    [Fact]
    public void A_column_planted_on_a_beam_goes_to_the_beam_axis()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 0, 6000, 0, 500, 700), Col("K3", 3000, 40, 400, 400, 0, 3000, 6000)); p.Levels.Add(new Level { Name = "KATI 2", Elev = 6000 });
        var l = One(Of(p), "K3", "T1"); Assert.Equal(LinkKind.Direct, l.Kind); Near(l.Node, 3000, 0);
    }

    [Fact]
    public void The_merge_distance_is_a_rule_of_the_project()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 100, 6000, 100)); var r = Urim.Default.Copy(); Assert.Equal(50, r.AnalyticMerge); r.AnalyticMerge = 120;
        Assert.Equal(LinkKind.Direct, Analytic.Floor(p, PlanLevel.Of(p, Up), r.AnalyticMerge).Links[0].Kind);
    }

    [Fact]
    public void No_beam_of_the_demos_stays_open()
    {
        foreach (var p in new[] { Demo.Plans(), Demo.Beams(), Demo.StairTypes(), Demo.Walls() })
            foreach (var l in p.Levels) { var f = Analytic.Floor(p, PlanLevel.Of(p, l)); Assert.Empty(f.Links.Where(x => x.Kind == LinkKind.Open).Select(x => $"{l.Name} {x.Elem}")); }
    }

    // ================================================================= te plani

    static PlanEditor Open()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, Urim.Default); return new PlanEditor(s, s.Floors()[1].Levels[0]) { SnapOn = false, TrackOn = false, StepOn = false, Ortho = false, Polar = false, LinksOn = true };
    }

    [Fact]
    public void Moving_a_beam_shows_the_new_link_before_the_click()
    {
        var e = Open(); var l = e.Links().Links.First(x => x.Cat == Cat.Beam && x.HostCat == Cat.Column && x.Kind == LinkKind.Direct); var b = e.Lv.Get(l.Elem)!; var n = (b.B - b.A).Unit.Perp;
        e.Select(new[] { b.Id }); e.Start(PlanTool.Move); if (e.Base is null) e.Click(b.A, 50); var to = e.Base!.Value + n * 100; e.Move(to, 50); var g = e.GhostLinks.First(x => x.Elem == b.Id && x.Host == l.Host); Assert.Equal(LinkKind.Rigid, g.Kind); Assert.Equal(100, g.E.Len, 1);
        Assert.Equal(LinkKind.Direct, e.Links().Links.First(x => x.Elem == b.Id && x.Host == l.Host).Kind);          // modeli ende i pandryshuar
        e.Click(to, 50); Assert.Empty(e.GhostLinks); Assert.Equal(LinkKind.Rigid, e.Links().Links.First(x => x.Elem == b.Id && x.Host == l.Host).Kind);
        e.Undo(); Assert.Equal(LinkKind.Direct, e.Links().Links.First(x => x.Elem == b.Id && x.Host == l.Host).Kind);
        e.LinksOn = false; e.Select(new[] { b.Id }); e.Start(PlanTool.Move); if (e.Base is null) e.Click(b.A, 50); e.Move(to, 50); Assert.NotEmpty(e.Ghost); Assert.Empty(e.GhostLinks);
    }

    [Fact]
    public void Claude_reads_the_links_of_a_storey()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, Urim.Default); var (ok, t) = PlanScript.List(s, "KATI 1"); Assert.True(ok); Assert.Contains("Lidhjet analitike: ", t); Assert.Contains(" direkt", t);
        var b = PlanLevel.Of(s.Live, s.Live.Levels.First(l => l.Name == "KATI 1")).Els.First(e => e.Cat == Cat.Beam);
        var n = (b.B - b.A).Unit.Perp * 25; var (done, text) = PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "move", ["ids"] = new JsonArray(b.Id), ["dx"] = n.X, ["dy"] = n.Y }), "KATI 1", false); Assert.True(done, text);
        t = PlanScript.List(s, "KATI 1").Text; Assert.Contains("e = 25 cm, e ngurtë", t);
    }
}
