using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Hapi 4: pikat analitike lëvizin me dorë ose shkojnë vetë te vendi më i mirë; struktura rri ku u vizatua.</summary>
public class NodeMovesTests
{
    static VkProject New(params Element[] els)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); p.Levels.Add(new Level { Name = "KATI 2", Elev = 6000 }); p.Elements.AddRange(els); return p;
    }
    static Element Col(string id, double x, double y, double b = 500, double h = 500, double deg = 0, double z0 = 0) => new() { Id = id, Mark = id, Cat = Cat.Column, B = b, H = h, Angle = deg * Math.PI / 180, P1 = new P3(x, y, z0), P2 = new P3(x, y, z0 + 3000) };
    static Element Beam(string id, double x1, double y1, double x2, double y2, double b = 300, double h = 500, double z = 3000) => new() { Id = id, Mark = id, Cat = Cat.Beam, B = b, H = h, P1 = new P3(x1, y1, z), P2 = new P3(x2, y2, z) };
    static Element Wall(string id, double x1, double y1, double x2, double y2, double t = 250, double z0 = 0) => new() { Id = id, Mark = id, Cat = Cat.Wall, B = t, H = 3000, P1 = new P3(x1, y1, z0), P2 = new P3(x2, y2, z0) };
    static VkProject With(VkProject p, params (string Id, int End, double Dx, double Dy)[] m) => NodeMoves.With(p, m.Select(x => new NodeMove { Elem = x.Id, End = x.End, Dx = x.Dx, Dy = x.Dy }));
    static AnalyticFloor Of(VkProject p, string level = "KATI 1") => Analytic.Floor(p, PlanLevel.Of(p, p.Levels.First(l => l.Name == level)));
    static ALink One(AnalyticFloor f, string elem, string host) => Assert.Single(f.Links, l => l.Elem == elem && l.Host == host);
    static ABar Line(AnalyticFloor f, string elem) => Assert.Single(f.Bars, b => b.Elem == elem);
    static void Near(P2 a, double x, double y, double tol = 1) => Assert.True((a - new P2(x, y)).Len <= tol, $"{a} ≠ {x}, {y}");

    // ================================================================= kolona

    [Fact]
    public void The_moved_column_node_takes_the_beam_with_it()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 100, 6000, 100)); Assert.Equal(LinkKind.Rigid, One(Of(p), "T1", "K1").Kind);
        var f = Of(With(p, ("K1", 0, 0, 100))); var l = One(f, "T1", "K1"); Assert.Equal(LinkKind.Direct, l.Kind); Near(l.Node, 0, 100); Near(Line(f, "T1").Pts[0], 0, 100);
        Assert.Equal(LinkKind.Rigid, One(f, "T1", "K2").Kind); Assert.Equal(new P3(0, 0, 0), p.Elements[0].P1);       // struktura rri
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(200, false)]       // mbi bc/4 = 12.5 cm: pika analitike nuk e fsheh jashtëqendërsinë e trupave
    public void The_quarter_width_limit_still_reads_the_real_eccentricity(double e, bool ok)
    {
        var f = Of(With(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, e, 6000, e)), ("K1", 0, 0, e))); var l = One(f, "T1", "K1"); Assert.Equal(LinkKind.Direct, l.Kind); Assert.Equal(e, l.Real!.Value, 1); Assert.Equal(ok, l.Ok);
    }

    [Fact]
    public void The_node_never_leaves_the_section()
    {
        var f = Of(With(New(Col("K1", 0, 0, 800, 400), Col("K2", 6000, 0), Beam("T1", 0, 0, 6000, 0)), ("K1", 0, 900, 150))); Near(One(f, "T1", "K1").Node, 400, 150);
        var m = NodeMoves.ForColumn(Col("K1", 0, 0, 800, 400, 90), new P2(0, 2000)); Assert.Equal(400, m.Dx, 1); Assert.Equal(0, m.Dy, 1);       // e rrotulluar: përgjatë b
    }

    [Fact]
    public void The_offset_turns_with_the_column()
    {
        var c = Col("K1", 1000, 1000, 800, 400, 30); var q = new P2(1000, 1000) + new P2(200, 100).Rot(Math.PI / 6); var m = NodeMoves.ForColumn(c, q); Assert.Equal(200, m.Dx, 1); Assert.Equal(100, m.Dy, 1);
        var f = Of(With(New(c, Col("K2", 7000, 1000), Beam("T1", 1000, 1000, 7000, 1000)), ("K1", 0, 200, 100))); Near(One(f, "T1", "K1").Node, q.X, q.Y);
    }

    // ================================================================= skajet e vijave

    [Fact]
    public void A_beam_end_pulled_to_the_node_is_joined_and_the_line_stays_straight()
    {
        var f = Of(With(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 100, 6000, 100)), ("T1", 0, 0, -100))); var a = One(f, "T1", "K1"); Assert.Equal(LinkKind.Direct, a.Kind); Assert.Equal(0, a.End);
        var pts = Line(f, "T1").Pts; Assert.Equal(2, pts.Count); Near(pts[0], 0, 0); Near(pts[1], 6000, 100); Assert.Equal(LinkKind.Rigid, One(f, "T1", "K2").Kind); Assert.Equal(100, a.Real!.Value, 1);
    }

    [Fact]
    public void Sideways_the_line_stays_inside_the_beam()
    {
        var f = Of(With(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 0, 6000, 0)), ("T1", 0, 0, 900), ("T1", 1, 0, 900))); Near(Line(f, "T1").Pts[0], 0, 150); Near(Line(f, "T1").Pts[^1], 6000, 150);
    }

    [Fact]
    public void A_line_stretched_to_a_wall_is_held_by_it()
    {
        var p = New(Col("K1", 0, 0), Beam("T1", 0, 0, 5000, 0), Wall("M1", 6000, -2000, 6000, 2000)); Assert.Equal(LinkKind.Free, One(Of(p), "T1", "").Kind);
        var f = Of(With(p, ("T1", 1, 1000, 0))); var l = One(f, "T1", "M1"); Assert.Equal(LinkKind.Direct, l.Kind); Near(l.Node, 6000, 0); Assert.DoesNotContain(f.Links, x => x.Kind is LinkKind.Free or LinkKind.Open);
    }

    [Fact]
    public void A_middle_column_keeps_its_node_on_the_new_line()
    {
        var f = Of(With(New(Col("K1", 0, 0), Col("K2", 5000, 0), Col("K3", 10000, 0), Beam("T1", 0, 100, 10000, 100)), ("T1", 0, 0, -100), ("T1", 1, 0, -100)));
        Assert.All(new[] { "K1", "K2", "K3" }, k => Assert.Equal(LinkKind.Direct, One(f, "T1", k).Kind)); Assert.Equal(3, Line(f, "T1").Pts.Count); Assert.Equal(2, One(f, "T1", "K2").End);
    }

    [Fact]
    public void A_secondary_beam_follows_the_moved_axis_of_its_support()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 0, 6000, 0, 400), Col("K3", 3000, 4000), Beam("T2", 3000, 0, 3000, 4000)); Near(One(Of(p), "T2", "T1").Node, 3000, 0);
        var f = Of(With(p, ("T1", 0, 0, 150), ("T1", 1, 0, 150))); var l = One(f, "T2", "T1"); Assert.Equal(LinkKind.Direct, l.Kind); Near(l.Node, 3000, 150); Near(Line(f, "T2").Pts[0], 3000, 150);
    }

    [Fact]
    public void A_wall_end_goes_to_the_column_node()
    {
        var p = New(Col("K1", 0, 0), Wall("M1", 250, 100, 5000, 100)); Assert.Equal(LinkKind.Rigid, One(Of(p, "PERDHE"), "M1", "K1").Kind);
        var f = Of(With(p, ("M1", 0, -250, -100)), "PERDHE"); Assert.Equal(LinkKind.Direct, One(f, "M1", "K1").Kind); Near(Line(f, "M1").Pts[0], 0, 0);
    }

    // ================================================================= vendi më i mirë

    [Fact]
    public void The_best_place_is_where_the_axes_meet()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Col("K3", 0, 6000), Beam("T1", 0, -100, 6000, -100), Beam("T2", -100, 0, -100, 6000)); int Rigid(VkProject x) => Of(x).Count(LinkKind.Rigid); Assert.Equal(4, Rigid(p));
        var b = NodeMoves.Best(p, new Urim()); Assert.Equal(4, b.Before); Assert.Equal(0, b.After); var k = Assert.Single(b.Moves, m => m.Elem == "K1"); Assert.Equal(-100, k.Dx, 1); Assert.Equal(-100, k.Dy, 1); Assert.Equal(0, Rigid(NodeMoves.With(p, b.Moves)));
        Assert.Equal(-100, b.Moves.Single(m => m.Elem == "K2").Dy, 1); Assert.Equal(0, b.Moves.Single(m => m.Elem == "K2").Dx, 1); Assert.InRange(b.Lever, 140, 142);
    }

    [Fact]
    public void One_column_only_when_asked()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 100, 6000, 100)); var b = NodeMoves.Best(p, new Urim(), new[] { "K2" }); Assert.Equal("K2", Assert.Single(b.Moves).Elem); Assert.Equal(1, b.Before); Assert.Equal(0, b.After);
    }

    [Fact]
    public void A_centred_column_stays_in_its_middle() => Assert.Empty(NodeMoves.Best(New(Col("K1", 0, 0), Col("K2", 6000, 0), Beam("T1", 0, 0, 6000, 0), Beam("T2", 0, 0, 0, 5000)), new Urim()).Moves);

    [Fact]
    public void Beyond_a_quarter_of_the_section_the_rigid_link_keeps_the_moment()
    {
        var p = New(Col("K1", 0, 0), Col("K2", 6000, 0, 500, 800), Beam("T1", 0, 170, 6000, 170, 200)); var b = NodeMoves.Best(p, new Urim()); Assert.Equal((2, 1), (b.Before, b.After)); Assert.Equal("K2", Assert.Single(b.Moves).Elem);
    }

    [Fact]
    public void Every_storey_of_the_column_gets_the_same_node()
    {
        var p = New(Col("A0", 0, 0, 600, 600), Col("A1", 100, 0, 400, 600, 0, 3000), Col("B0", 6000, 0, 600, 600), Col("B1", 6000, 0, 600, 600, 0, 3000), Beam("T1", 0, 95, 6000, 95), Beam("T2", 100, 95, 6000, 95, z: 6000));
        var b = NodeMoves.Best(p, new Urim()); var q = NodeMoves.With(p, b.Moves); var mv = NodeMoves.Of(q); P2 At(string id) { var e = q.Elements.Single(x => x.Id == id); return NodeMoves.Column(e, PlanEl.Outline(e), mv); }
        Near(At("A1"), At("A0").X, At("A0").Y); Assert.Equal(0, b.After);
    }

    [Theory]
    [InlineData("plane")] [InlineData("organike")] [InlineData("mure")]
    public void The_same_building_goes_to_midas_joined(string demo)
    {
        var p = demo switch { "plane" => Demo.Plans(), "organike" => Demo.PlansOrganic(), _ => Demo.Walls() }; var r = new Urim(); var m0 = StructModel.Of(p, r); var b = NodeMoves.Best(p, r); Assert.True(b.After <= b.Before); var m1 = StructModel.Of(NodeMoves.With(p, b.Moves), r);
        int Err(StructModel m) => m.Issues.Count(i => i.Kind == IssueKind.Error); Assert.True(Err(m1) <= Err(m0), string.Join("\n", m1.Issues.Where(i => i.Kind == IssueKind.Error).Select(i => i.Text)));
        Assert.True(m1.Rigids.Sum(x => x.Slaves.Count) <= m0.Rigids.Sum(x => x.Slaves.Count)); double w0 = m0.Total("G2"), w1 = m1.Total("G2"); Assert.InRange(w1 / w0, 0.98, 1.02);
    }

    static Element Slab(string id, double x0, double y0, double x1, double y1) => new() { Id = id, Mark = id, Cat = Cat.Slab, Type = "S20", B = 200, Outline = new() { new(x0, y0, 3000), new(x1, y0, 3000), new(x1, y1, 3000), new(x0, y1, 3000) } };

    [Fact]
    public void A_room_with_facade_beams_keeps_its_slab_and_loses_its_rigid_links()
    {
        const double e = 120; var p = New(Col("K1", 0, 0), Col("K2", 6000, 0), Col("K3", 6000, 5000), Col("K4", 0, 5000), Beam("T1", 0, -e, 6000, -e), Beam("T2", 6000 + e, 0, 6000 + e, 5000), Beam("T3", 6000, 5000 + e, 0, 5000 + e), Beam("T4", -e, 5000, -e, 0), Slab("S1", 0, 0, 6000, 5000));
        var r = new Urim { SnowS = 0, WindVb = 0 }; var m0 = StructModel.Of(p, r); Assert.Equal(8, m0.Rigids.Sum(x => x.Slaves.Count)); var b = NodeMoves.Best(p, r); Assert.Equal((8, 0), (b.Before, b.After)); var m = StructModel.Of(NodeMoves.With(p, b.Moves), r);
        Assert.Empty(m.Rigids); Assert.DoesNotContain(m.Issues, i => i.Kind != IssueKind.Solved); double A(StructModel x) => x.Plates.Where(q => q.Cat == Cat.Slab).Sum(q => q.Area) / 1e6; Assert.InRange(A(m), 6.24 * 5.24 - 0.15, 6.24 * 5.24 + 0.15); Assert.InRange(A(m) - A(m0), -0.02, 0.2); Assert.InRange(m.ModelWeight / m0.ModelWeight, 0.99, 1.02);
        foreach (var (id, x, y) in new[] { ("K1", -e, -e), ("K3", 6000 + e, 5000 + e) }) { var bar = m.Bars.First(q => q.Elem == id); Near(m.At(bar.A).XY, x, y); Near(m.At(bar.B).XY, x, y); }
    }

    [Fact]
    public void The_door_of_a_moved_wall_keeps_its_nodes()
    {
        var w = Wall("M1", 0, 0, 5000, 0, 300); w.Openings.Add(new() { Offset = 1000, Width = 900, Sill = 0, Head = 2200 }); var p = New(w, Beam("T1", 5000, 0, 9000, 0), Col("K1", 9000, 0)); var q = With(p, ("M1", 0, 0, 120), ("M1", 1, 0, 120));
        double A(VkProject x) => StructModel.Of(x, new Urim { SnowS = 0, WindVb = 0 }).Plates.Where(t => t.Cat == Cat.Wall).Sum(t => t.Area) / 1e6; Assert.Equal(A(p), A(q), 1); Assert.Equal(5 * 3 - 0.9 * 2.2, A(q), 0);
    }

    // ================================================================= redaktori

    static PlanEditor Open(VkProject p, string level = "KATI 1") => new(new PlanSession(p, new PlanFile(), null, new Urim()), p.Levels.First(l => l.Name == level)) { NodesOn = true, All = true };
    static VkProject Frame() => New(Col("K1", 0, 0), Col("K1b", 0, 0, z0: 3000), Col("K2", 6000, 0), Col("K2b", 6000, 0, z0: 3000), Beam("T1", 0, 100, 6000, 100), Beam("T2", 0, 100, 6000, 100, z: 6000));

    [Fact]
    public void The_point_is_dragged_snaps_to_the_beam_axis_and_undoes_in_one_step()
    {
        var ed = Open(Frame()); var n = ed.NodeAt(new P2(30, 20), 80)!; Assert.Equal(Cat.Column, n.Cat); Assert.False(n.Set); ed.StartPull(n); ed.PullTo(new P2(20, 85), 60); Assert.Equal("aksi i traut T1", ed.S.Name(ed.S.Live.Elements.Single(e => e.Id == "T1")) is { } nm ? ed.Pull!.Snap.Replace(nm, "T1") : "");
        Near(ed.Pull!.To, 20, 100); Assert.Equal(LinkKind.Direct, One(ed.Pull.Floor, "T1", "K1").Kind); Assert.Null(ed.S.Live.Midas?.Nodes);        // para lëshimit asgjë
        Assert.True(ed.DropPull()); Assert.Equal(2, ed.S.Live.Midas!.Nodes!.Count); Assert.Equal(LinkKind.Direct, One(ed.Links(), "T1", "K1").Kind); Assert.All(ed.Nodes().Where(x => x.Cat == Cat.Column && x.At.X < 100), x => Assert.True(x.Set));
        ed.S.Undo(); Assert.Null(ed.S.Live.Midas?.Nodes);
    }

    [Fact]
    public void The_selected_beam_gives_its_ends_and_its_middle()
    {
        var ed = Open(Frame()); ed.Select(new[] { "T1" }); var ends = ed.Nodes().Where(x => x.Elem == "T1").ToList(); Assert.Equal(new[] { 0, 1, 2 }, ends.Select(x => x.End)); var mid = ed.NodeAt(new P2(3000, 100), 50)!; Assert.Equal(2, mid.End);
        ed.StartPull(mid); ed.PullTo(new P2(3100, 10), 60); Near(ed.Pull!.To, 3000, 0); Assert.StartsWith("nyja e ", ed.Pull.Snap); Assert.True(ed.DropPull()); var f = ed.Links(); Assert.Equal(0, f.Count(LinkKind.Rigid)); Assert.Equal(new[] { "T1" }, ed.Sel);
        Assert.Equal((0, -100), (Math.Round(ed.NodeXY(ed.Nodes().First(x => x.Elem == "T1" && x.End == 1)).X), Math.Round(ed.NodeXY(ed.Nodes().First(x => x.Elem == "T1" && x.End == 1)).Y)));
    }

    [Fact]
    public void Numbers_place_the_point_and_the_automatic_place_comes_back()
    {
        var ed = Open(Frame()); var n = ed.Nodes().First(x => x.Elem == "K1b"); Assert.True(ed.NodeTo(n, 50, 120)); var now = ed.Nodes().First(x => x.Elem == "K1b"); Near(now.At, 50, 120); Assert.Equal((50, 120), ed.NodeXY(now)); Assert.True(now.Set);
        Assert.True(ed.NodeTo(now, null, 0)); Near(ed.Nodes().First(x => x.Elem == "K1b").At, 50, 0); Assert.True(ed.NodesAuto(new[] { "K1b" })); Assert.Null(ed.S.Live.Midas?.Nodes); Assert.False(ed.NodesAuto());
    }

    [Fact]
    public void A_point_dropped_on_its_automatic_place_is_automatic_again()
    {
        var ed = Open(Frame()); Assert.True(ed.NodeTo(ed.Nodes().First(x => x.Elem == "T1" && x.End == 1), 200, -50)); var n = ed.Nodes().First(x => x.Elem == "T1" && x.End == 1); Assert.True(n.Set); Near(n.At, 6200, 50);
        ed.Select(new[] { "T1" }); ed.StartPull(n); ed.PullTo(new P2(6010, 95), 40); Assert.Equal("vendi automatik", ed.Pull!.Snap); Assert.True(ed.DropPull()); Assert.Null(ed.S.Live.Midas?.Nodes);
    }

    [Fact]
    public void The_line_of_a_wall_moves_in_its_whole_height()
    {
        var p = New(Wall("M0", 0, 0, 5000, 0), Wall("M1", 0, 0, 5000, 0, z0: 3000)); var ed = Open(p, "PERDHE"); ed.Select(new[] { "M0" }); ed.StartPull(ed.Nodes().First(x => x.End == 2)); ed.PullTo(new P2(2000, 80), 10); Assert.True(ed.DropPull());
        var m = ed.S.Live.Midas!.Nodes!; Assert.Equal(4, m.Count); Assert.All(m, x => Assert.Equal(80, x.Dy, 1)); Assert.Equal(new P3(0, 0, 0), ed.S.Live.Elements[0].P1);
    }

    [Fact]
    public void The_seen_line_is_picked_before_the_wall_under_it()
    {
        // trau 10 cm nga boshti mbi murin e bazamentit 30 cm: te pamja fizike merret muri, te ajo analitike vija që shihet
        var p = New(Wall("B", 0, 0, 6000, 0, 300), Col("K1", 0, 0, z0: 3000), Col("K2", 6000, 0, z0: 3000), Beam("T", 0, 100, 6000, 100)); var ed = Open(p); var q = new P2(3000, 100);
        ed.NodesOn = true; ed.Click(q, 100); Assert.Equal(new[] { "T" }, ed.Sel); ed.Click(q, 100); Assert.Equal(new[] { "B" }, ed.Sel); ed.Click(new P2(60, 110), 20); Assert.Equal(new[] { "K1" }, ed.Sel);
        ed.Select(Array.Empty<string>()); ed.NodesOn = false; ed.Click(q, 100); Assert.Equal(new[] { "B" }, ed.Sel);
    }

    [Fact]
    public void Walls_standing_on_each_other_are_one_line()
    {
        // muri i bazamentit 15 m mban dy mure më të shkurtër; një mur tjetër pranë dhe ai pingul nuk hyjnë te vija
        var p = New(Wall("B", 0, 0, 15000, 0, 300), Wall("M1", 2000, 20, 5000, 20, 200, 3000), Wall("M2", 9000, 0, 12000, 0, 200, 3000), Wall("M3", 2000, 1500, 5000, 1500, 200, 3000), Wall("P", 0, 0, 0, 5000, 300)); var b = p.Elements[0];
        Assert.Equal(new[] { "B", "M1", "M2" }, NodeMoves.Line(p, b).Select(e => e.Id).OrderBy(x => x)); Assert.Equal(new[] { "B", "M1", "M2" }, NodeMoves.Line(p, p.Elements[1]).Select(e => e.Id).OrderBy(x => x));
        var ed = Open(p, "PERDHE"); ed.Select(new[] { "B" }); ed.StartPull(ed.Nodes().First(x => x.Elem == "B" && x.End == 2)); ed.PullTo(new P2(7000, 90), 10); Assert.True(ed.DropPull()); double Y(string id, string lv) => Line(Of(ed.S.Live, lv), id).Pts[0].Y;
        Assert.Equal(90, Y("B", "PERDHE"), 1); Assert.Equal(90, Y("M1", "KATI 1"), 1); Assert.Equal(90, Y("M2", "KATI 1"), 1);
        // më larg se trupi i murit më të hollë (faqja e M2: 100 mm) vija nuk shkon
        ed.StartPull(ed.Nodes().First(x => x.Elem == "B" && x.End == 2)); ed.PullTo(new P2(7000, 148), 1); Assert.True(ed.DropPull()); Assert.Equal(100, Y("B", "PERDHE"), 1); Assert.Equal(100, Y("M2", "KATI 1"), 1);
    }

    /// <summary>Plani demo me trarët e fasadës 10 cm jashtë aksit të kolonave, mbi mure bazamenti që rrinë te aksi.</summary>
    static VkProject Facade()
    {
        var p = Demo.Plans(); var c = p.Of(Cat.Column).ToList(); double x0 = c.Min(e => e.P1.X), x1 = c.Max(e => e.P1.X), y0 = c.Min(e => e.P1.Y), y1 = c.Max(e => e.P1.Y);
        foreach (var e in p.Of(Cat.Beam))
        {
            P3 a = e.P1, b = e.P2; P2 v = default; if (Math.Abs(a.Y - b.Y) < 1) v = new(0, Math.Abs(a.Y - y0) < 1 ? -100 : Math.Abs(a.Y - y1) < 1 ? 100 : 0); else if (Math.Abs(a.X - b.X) < 1) v = new(Math.Abs(a.X - x0) < 1 ? -100 : Math.Abs(a.X - x1) < 1 ? 100 : 0, 0);
            e.P1 = new(a.X + v.X, a.Y + v.Y, a.Z); e.P2 = new(b.X + v.X, b.Y + v.Y, b.Z);
        }
        return p;
    }

    [Fact]
    public void Best_moves_a_facade_together_and_keeps_every_wall_on_its_base()
    {
        var p = Facade(); var r = new Urim(); var f = NodeMoves.Best(p, r); Assert.True(f.Before > 100, $"{f.Before}"); Assert.Equal(0, f.After); Assert.InRange(f.Lever, 90, 150); var q = NodeMoves.With(p, f.Moves);
        // çdo mur i zhvendosur ka të njëjtën vijë me murin poshtë tij
        var by = p.Elements.ToDictionary(e => e.Id); foreach (var g in f.Moves.Where(m => by[m.Elem].Cat == Cat.Wall).GroupBy(m => m.Elem)) Assert.All(NodeMoves.Line(p, by[g.Key]), w => Assert.Contains(f.Moves, m => m.Elem == w.Id));
        var a = Centers.Of(p, r); var b = Centers.Of(q, r); Assert.Equal(a.Floors.Count, b.Floors.Count); for (int i = 0; i < a.Floors.Count; i++) Assert.True((a.Floors[i].Cr!.Value - b.Floors[i].Cr!.Value).Len < 50, $"{a.Floors[i].Level.Name}: {a.Floors[i].Cr} → {b.Floors[i].Cr}");
        for (int i = 0; i < 3; i++) Assert.InRange(b.Modes[i].T / a.Modes[i].T, 0.99, 1.01);
        var m0 = StructModel.Of(p, r); var m1 = StructModel.Of(q, r); Assert.Equal(m0.Issues.Count(i => i.Kind != IssueKind.Solved), m1.Issues.Count(i => i.Kind != IssueKind.Solved)); Assert.True(m1.Rigids.Sum(x => x.Slaves.Count) <= 3);
    }

    [Fact]
    public void A_wall_flush_with_the_face_below_keeps_its_base_in_the_estimate()
    {
        // muri 20 cm te faqja e jashtme e bazamentit 40 cm: vijat 10 cm larg njëra-tjetrës
        Centers At(double off) => Centers.Of(New(Wall("B1", 0, 0, 9000, 0, 400), Wall("B2", 0, 9000, 9000, 9000, 400), Wall("B3", 0, 0, 0, 9000, 400), Wall("B4", 9000, 0, 9000, 9000, 400), Wall("M1", 2000, -off, 5000, -off, 200, 3000), Wall("M2", 0, 2000, 0, 5000, 200, 3000), Wall("M3", 9000, 4000, 9000, 7000, 200, 3000), Slab0(0), Slab0(3000), Slab0(6000)), new Urim());
        static Element Slab0(double z) { var s = Slab("S" + z, 0, 0, 9000, 9000); s.Outline = s.Outline.Select(q => new P3(q.X, q.Y, z)).ToList(); return s; }
        var a = At(0); var b = At(100); Assert.InRange(b.Modes[0].T / a.Modes[0].T, 0.97, 1.03); Assert.True((a.Floors[^1].Cr!.Value - b.Floors[^1].Cr!.Value).Len < 400, $"{a.Floors[^1].Cr} → {b.Floors[^1].Cr}");
    }

    [Fact]
    public void The_points_are_kept_in_the_project_file()
    {
        var ed = Open(Frame()); ed.NodeTo(ed.Nodes().First(x => x.Elem == "K1b"), 0, 100); var file = JsonSerializer.Deserialize<PlanFile>(JsonSerializer.Serialize(ed.S.File, VkJson.Options), VkJson.Options)!; var p = PlanEdit.GeoClone(Frame()); PlanEdit.ApplyAll(p, file, new());
        Assert.Equal(2, p.Midas!.Nodes!.Count); Assert.All(p.Midas.Nodes, m => Assert.Equal(100, m.Dy, 1)); Assert.DoesNotContain("\"nodes\"", JsonSerializer.Serialize(new MidasChoice(), VkJson.Options), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Best_for_the_whole_project_is_one_change()
    {
        var ed = Open(Frame()); var b = NodeMoves.Best(ed.S.Live, ed.S.Rules); Assert.True(ed.Fit(b, "Projekti")); Assert.Equal(0, ed.Links().Count(LinkKind.Rigid)); Assert.False(ed.Fit(NodeMoves.Best(ed.S.Live, ed.S.Rules), "Projekti")); ed.S.Undo(); Assert.Equal(2, ed.Links().Count(LinkKind.Rigid));
    }
}
