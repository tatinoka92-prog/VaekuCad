using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Moduli "Vija": vizatimi si përdorues, ngjitja, kapjet, dhe kthimi në kolonë, tra, mur, soletë ose çarje.</summary>
public class PlanLinesTests
{
    const double Tol = 100;
    static PlanEditor Open(VkProject? p = null, int floor = 1)
    {
        var s = new PlanSession(p ?? Demo.Plans(), new PlanFile(), null, Urim.Default);
        var e = new PlanEditor(s, s.Floors()[floor].Levels[0]) { SnapOn = false, TrackOn = false, StepOn = false, Ortho = false, Polar = false }; return e;
    }
    static void Type(PlanEditor e, string s) { foreach (var c in s) Assert.True(e.Type(c), $"'{c}' nuk u mor"); }
    /// <summary>Një vend bosh jashtë objektit.</summary>
    static P2 Free(PlanEditor e) { var b = Geo.BoundsOf(e.Lv.Els.SelectMany(x => x.Poly)); return new P2(b.MaxX + 6000, Math.Round(b.MinY)); }
    static void Near(P2 a, P2 b, double tol = 0.2) => Assert.True((a - b).Len <= tol, $"{a} ≠ {b}");
    static void Draw(PlanEditor e, LineForm f, params P2[] p) { e.SetTool(PlanTool.Line); e.LineForm = f; foreach (var q in p) { e.Move(q, Tol); e.Click(q, Tol); } }
    static int Count(PlanEditor e, Cat c) => e.S.Live.Of(c).Count();

    // ================================================================= vizatimi

    [Fact]
    public void Line_goes_on_from_its_end_and_takes_a_typed_length()
    {
        var e = Open(); var o = Free(e); Draw(e, LineForm.Line, o); e.Ortho = true; e.Move(o + new P2(700, 40), Tol);
        Type(e, "300"); e.Key("Enter"); Assert.Single(e.Lines); Assert.Equal(3000, e.Lines.First().Len, 1);
        e.Move(o + new P2(3000, 900), Tol); Type(e, "200"); e.Key("Enter"); Assert.Equal(2, e.Lines.Count()); Near(e.Lines.Last().P[1], o + new P2(3000, 2000));
        e.Key("Escape"); Assert.False(e.Busy); Assert.Equal(PlanTool.Line, e.Tool);
        Assert.Empty(e.S.File.Ops); Assert.True(e.S.Dirty);                                          // vija nuk është pjesë e modelit, por ruhet
        e.Undo(); Assert.Single(e.Lines); e.Undo(); Assert.Empty(e.Lines); e.Redo(); Assert.Single(e.Lines);
    }

    [Fact]
    public void Polyline_with_an_arc_closes_on_its_first_point()
    {
        var e = Open(); var o = Free(e); Draw(e, LineForm.Poly, o, o + new P2(4000, 0));
        Assert.True(e.Key("Tab")); Assert.True(e.ArcNext); e.Click(o + new P2(4000, 2000), Tol); Type(e, "100"); e.Key("Enter");      // gjysmërreth R 100
        e.ArcNext = false; e.Click(o + new P2(0, 2000), Tol); e.Click(o + new P2(20, 20), Tol);                                      // mbi të parën: mbyllet
        var l = Assert.Single(e.Lines); Assert.True(l.Ring); Assert.Equal(4, l.P.Count); Assert.NotNull(l.Bulge); Assert.False(e.Busy);
        Assert.Equal(8.0 + Math.PI / 2, l.Area / 1e6, 1); Assert.Contains("m²", l.Text());
        // e hapur me Enter, Backspace heq pikën e fundit
        Draw(e, LineForm.Poly, o + new P2(0, 5000), o + new P2(1000, 5000), o + new P2(1000, 6000)); e.Key("Back"); e.Key("Enter");
        Assert.Equal(2, e.Lines.Count()); Assert.False(e.Lines.Last().Ring); Assert.Equal(2, e.Lines.Last().P.Count);
    }

    [Fact]
    public void Spline_runs_through_its_points_and_closes()
    {
        var e = Open(); var o = Free(e); var p = new[] { o, o + new P2(2000, 1500), o + new P2(4000, 0), o + new P2(6000, 1500) };
        Draw(e, LineForm.Spline, p); e.Key("Enter"); var l = Assert.Single(e.Lines); var q = l.Pts(); Assert.All(p, v => Assert.Contains(q, x => (x - v).Len < 0.2));
        double chord = Enumerable.Range(1, 3).Sum(i => (p[i] - p[i - 1]).Len); Assert.InRange(l.Len, chord, chord * 1.25); Assert.False(l.Ring);
        Assert.False(PlanEdit.SelfCuts(PlanLine.Spline(new P2[] { new(0, 0), new(3000, 0), new(3000, 3000), new(0, 3000) }, true)));
        Draw(e, LineForm.Spline, p.Select(v => v + new P2(0, 6000)).ToArray()); e.Click(p[0] + new P2(10, 6010), Tol); Assert.True(e.Lines.Last().Ring);
    }

    [Theory, InlineData(0.0), InlineData(21.3)]
    public void Rectangle_takes_two_corners_or_typed_sizes_and_the_grid_angle(double deg)
    {
        var e = Open(); var o = Free(e); e.RectAngle = deg; double a = deg * Math.PI / 180; Draw(e, LineForm.Rect, o); e.Move(o + new P2(900, 700).Rot(a), Tol);
        Assert.NotEmpty(e.GhostPoly); Type(e, "60"); Assert.True(e.Key("Tab")); Type(e, "40"); e.Key("Enter");
        var l = Assert.Single(e.Lines); Near(l.P[1], o + new P2(600, 0).Rot(a)); Near(l.P[2], o + new P2(600, 400).Rot(a)); Assert.Equal("drejtkëndësh 60×40 cm", l.Text());
    }

    [Fact]
    public void Circle_takes_a_typed_radius_and_snaps_give_its_centre()
    {
        var e = Open(); var o = Free(e); Draw(e, LineForm.Circle, o); e.Move(o + new P2(300, 0), Tol); Type(e, "25"); e.Key("Enter");
        var l = Assert.Single(e.Lines); Assert.Equal(250, l.R, 3); Assert.Equal("rreth R 25 cm", l.Text());
        e.SnapOn = true; e.SetTool(PlanTool.Column); e.Move(o + new P2(30, 20), Tol); Assert.Equal(SnapMode.Center, e.Hit!.Mode); Near(e.Cursor, o); e.Move(o + new P2(180, 190), 60); Assert.Equal("vija", e.Hit!.Label);
        e.Move(o + new P2(240, 20), 60); Near(e.Cursor, o + new P2(250, 0));
    }

    [Fact]
    public void Crossing_of_a_line_and_an_axis_is_a_snap_point()
    {
        var e = Open(); var g = e.S.Live.Grids.First(x => x.C is null && Math.Abs(x.A.X - x.B.X) < 1); double y = (g.A.Y + g.B.Y) / 2 + 123;
        e.AddLine(new PlanLine { Form = LineForm.Line, P = { new(g.A.X - 900, y), new(g.A.X + 900, y) } });
        e.SnapOn = true; e.SetTool(PlanTool.Line); e.Move(new P2(g.A.X + 25, y + 20), 60); Near(e.Cursor, new P2(g.A.X, y));
    }

    // ================================================================= zgjedhja dhe ndryshimi

    [Fact]
    public void Line_is_picked_moved_copied_turned_and_deleted()
    {
        var e = Open(); var o = Free(e); e.AddLine(new PlanLine { Form = LineForm.Rect, Closed = true, P = { o, o + new P2(2000, 0), o + new P2(2000, 1000), o + new P2(0, 1000) } });
        e.SetTool(PlanTool.Select); e.Click(o + new P2(700, 5), Tol); Assert.NotNull(e.OneLine); Assert.Empty(e.Sel);
        e.Start(PlanTool.Move); e.Move(o + new P2(5000, 500), Tol); Assert.Single(e.GhostLines); e.Ortho = true; e.Move(e.Base!.Value + new P2(500, 0), Tol); Type(e, "150"); e.Key("Enter"); Near(e.Lines.First().P[0], o + new P2(1500, 0));
        e.Start(PlanTool.Copy); e.Move(e.Base!.Value + new P2(0, 900), Tol); Type(e, "300"); e.Key("Enter"); e.Key("Escape"); Assert.Equal(2, e.Lines.Count()); Near(e.Lines.Last().P[0], o + new P2(1500, 3000));
        e.SelectLines(new[] { "v1" }); e.Start(PlanTool.Rotate); e.Move(e.Base!.Value + new P2(1000, 0), Tol); Type(e, "90"); e.Key("Enter"); Assert.Equal(2000, (e.Lines.First().P[1] - e.Lines.First().P[0]).Len, 0); Assert.Equal(0, (e.Lines.First().P[1] - e.Lines.First().P[0]).X, 0);
        e.SelectLines(new[] { "v2" }); e.Delete(); Assert.Equal("v1", Assert.Single(e.Lines).Id); e.Undo(); Assert.Equal(2, e.Lines.Count());
    }

    [Fact]
    public void Arrows_on_a_line_join_into_one_step()
    {
        var e = Open(); var o = Free(e); var now = DateTime.UtcNow; e.S.Clock = () => now; e.AddLine(new PlanLine { Form = LineForm.Line, P = { o, o + new P2(1000, 0) } }); e.SetTool(PlanTool.Select); e.SelectLines(new[] { "v1" });
        for (int i = 0; i < 4; i++) { now += TimeSpan.FromMilliseconds(500); e.Nudge(1, 0, false); }
        Near(e.Lines.First().P[0], o + new P2(40, 0)); e.Undo(); Near(e.Lines.First().P[0], o); e.Undo(); Assert.Empty(e.Lines);
    }

    [Fact]
    public void Corner_arc_and_radius_grips_reshape_the_line()
    {
        var e = Open(); var o = Free(e); e.AddLine(new PlanLine { Form = LineForm.Poly, P = { o, o + new P2(2000, 0), o + new P2(2000, 2000) }, Bulge = new() { 0, 0.5, 0 } }); e.SetTool(PlanTool.Select); e.SelectLines(new[] { "v1" });
        Assert.True(e.OnGrip(o, Tol)); e.Click(o, Tol); Assert.True(e.Busy); e.Click(o + new P2(-500, -300), Tol); Near(e.Lines.First().P[0], o + new P2(-500, -300)); Assert.Equal(PlanTool.Select, e.Tool);
        var arc = e.OneLine!.Grips().First(g => g.Kind == "~harku"); e.Click(arc.At, Tol); e.Move(arc.At + new P2(100, 0), Tol); Assert.Single(e.GhostLines); Type(e, "125"); e.Key("Enter");
        Assert.Equal(1250, Contour.RadiusOf(2000, Math.Abs(e.Lines.First().Bulge![1])), 0);
        e.AddLine(new PlanLine { Form = LineForm.Circle, P = { o + new P2(0, 5000) }, R = 500 }); e.SelectLines(new[] { "v2" }); e.Click(o + new P2(500, 5000), Tol); e.Move(o + new P2(640, 5000), Tol); Type(e, "80"); e.Key("Enter"); Assert.Equal(800, e.Lines.Last().R, 2);
    }

    [Fact]
    public void Lines_move_together_with_elements_as_one_step()
    {
        var e = Open(); var c = e.Lv.Els.First(x => x.Cat == Cat.Column && !x.Below); e.AddLine(new PlanLine { Form = LineForm.Line, P = { c.A + new P2(600, 0), c.A + new P2(600, 700) } });
        e.SetTool(PlanTool.Select); e.Select(new[] { c.Id }); e.Click(c.A + new P2(600, 400), Tol, true); Assert.Single(e.Sel); Assert.Single(e.SelLines); int undo = e.S.File.Ops.Count;
        e.Start(PlanTool.Move); var b = e.Base!.Value; e.Move(b + new P2(80, 0), Tol); e.Click(b + new P2(80, 0), Tol);
        Assert.Equal(c.A.X + 80, e.Lv.Get(c.Id)!.A.X, 1); Near(e.Lines.First().P[0], c.A + new P2(680, 0)); Assert.Equal(undo + 1, e.S.File.Ops.Count);
        e.Undo(); Assert.Equal(c.A.X, e.Lv.Get(c.Id)!.A.X, 1); Near(e.Lines.First().P[0], c.A + new P2(600, 0));
    }

    [Fact]
    public void Lines_belong_to_their_storey_unless_shown_everywhere()
    {
        var e = Open(); var o = Free(e); e.AddLine(new PlanLine { Form = LineForm.Line, P = { o, o + new P2(1000, 0) } }); e.AddLine(new PlanLine { Form = LineForm.Line, All = true, P = { o, o + new P2(0, 1000) } });
        var up = new PlanEditor(e.S, e.S.Floors()[2].Levels[0]); Assert.Equal("v2", Assert.Single(up.Lines).Id);
        var l = new PlanLine { Level = "KATI 1" }; Assert.True(l.On(new Level { Name = "x", Key = "KATI 1@@KULLA A" })); Assert.False(l.On(new Level { Name = "KATI 10" }));
    }

    // ================================================================= kthimi në element

    [Fact]
    public void Polyline_becomes_a_column_in_every_storey_with_one_undo()
    {
        var e = Open(); var o = Free(e); int n = Count(e, Cat.Column); e.Into = LineTo.Column;
        Draw(e, LineForm.Poly, o, o + new P2(900, 0), o + new P2(900, 300), o + new P2(300, 300), o + new P2(300, 900), o + new P2(0, 900)); e.Key("Enter");
        Assert.Empty(e.Lines); Assert.True(Count(e, Cat.Column) > n, e.Message); var c = e.Lv.Els.Last(x => x.Cat == Cat.Column && (x.C - o).Len < 1500);
        Assert.Equal("K L 90x90x30", c.E.Type); Assert.Equal(270000 + 180000, Math.Abs(Geo.Area(c.Poly)), 0); foreach (var q in new[] { o, o + new P2(900, 300), o + new P2(0, 900) }) Assert.Contains(c.Poly, v => (v - q).Len < 1);
        Assert.Equal(PlanTool.Line, e.Tool); Assert.Single(e.S.File.Ops); e.Undo(); Assert.Equal(n, Count(e, Cat.Column));
    }

    [Theory]
    [InlineData("rect", 0, "K 60x40")] [InlineData("rect", 21.3, "K 60x40")] [InlineData("circle", 0, "K Ø50")] [InlineData("poly", 0, null)]
    public void Chosen_line_becomes_a_column_of_its_own_shape(string kind, double deg, string? type)
    {
        var e = Open(); var o = Free(e); double a = deg * Math.PI / 180; P2[] at = { new(0, 0), new(600, 0), new(600, 400), new(0, 400) };
        var l = kind == "circle" ? new PlanLine { Form = LineForm.Circle, P = { o }, R = 250 } : kind == "rect" ? new PlanLine { Form = LineForm.Rect, Closed = true, P = at.Select(q => o + q.Rot(a)).ToList() }
              : new PlanLine { Form = LineForm.Poly, Closed = true, P = new P2[] { new(0, 0), new(700, 0), new(500, 450), new(100, 450) }.Select(q => o + q).ToList() };
        Assert.True(e.AddLine(l)); var (text, err) = e.AsColumn(l); Assert.Equal("", err); Assert.NotEmpty(text); e.SelectLines(new[] { "v1" });
        Assert.True(e.ConvertSelected(LineTo.Column, false), e.Message); Assert.Empty(e.Lines); var c = Assert.Single(e.Selected); Assert.Equal(Cat.Column, c.Cat); if (type is not null) Assert.Equal(type, c.E.Type);
        Assert.Equal(l.Area, Math.Abs(Geo.Area(c.Poly)), l.Area * 0.02);
        if (kind != "circle") Assert.All(l.P, q => Assert.Contains(c.Poly, v => (v - q).Len < 1.5));
        e.Undo(); Assert.Single(e.Lines); Assert.DoesNotContain(e.Lv.Els, x => x.Cat == Cat.Column && (x.C - o).Len < 2000);      // vija kthehet bashkë me elementin
        e.SelectLines(new[] { "v1" }); Assert.True(e.ConvertSelected(LineTo.Column, true)); Assert.Single(e.Lines);                    // "mbaj edhe vijën"
    }

    [Fact]
    public void Line_across_the_columns_becomes_beams_split_at_each()
    {
        var p = Demo.Plans(); p.Elements.RemoveAll(x => x.Cat is Cat.Beam or Cat.Slab or Cat.Wall); var e = Open(p);
        var row = e.Lv.Els.Where(x => x.Cat == Cat.Column && !x.Below).GroupBy(x => Math.Round(x.A.Y / 50)).OrderByDescending(g => g.Count()).First().OrderBy(x => x.A.X).ToList(); Assert.True(row.Count > 2);
        e.BeamB = 300; e.BeamH = 500; e.All = false; e.AddLine(new PlanLine { Form = LineForm.Line, P = { row[0].A, row[^1].A } }); e.SelectLines(new[] { "v1" });
        Assert.True(e.ConvertSelected(LineTo.Beam, false), e.Message); Assert.Equal(row.Count - 1, e.Selected.Count()); Assert.All(e.Selected, b => Assert.Equal(300, b.E.B)); Assert.Single(e.S.File.Ops.Select(x => x.Level).Distinct());
        e.Undo(); Assert.Single(e.Lines); Assert.Empty(e.Lv.Els.Where(x => x.Cat == Cat.Beam));
    }

    [Fact]
    public void Closed_line_becomes_four_walls_that_make_a_core()
    {
        var e = Open(); var o = Free(e); int n = e.Lv.Els.Count(x => x.Cat == Cat.Wall); e.WallT = 250; e.Loc = LineLoc.Outer;
        e.AddLine(new PlanLine { Form = LineForm.Rect, Closed = true, P = { o, o + new P2(2500, 0), o + new P2(2500, 2200), o + new P2(0, 2200) } }); e.SelectLines(new[] { "v1" });
        Assert.True(e.ConvertSelected(LineTo.Wall, false), e.Message); var w = e.Lv.Els.Where(x => x.Cat == Cat.Wall && Geo.BoundsOf(x.Poly).MinX > o.X - 500).ToList(); Assert.Equal(4, w.Count); Assert.Equal(n + 4, e.Lv.Els.Count(x => x.Cat == Cat.Wall));
        var b = Geo.BoundsOf(w.SelectMany(x => x.Poly)); Near(b.Min, o, 1); Near(b.Max, o + new P2(2500, 2200), 1);              // vija e zgjedhur = faqja e jashtme
        Assert.NotNull(e.Lv.Els.FirstOrDefault(x => x.Cat == Cat.Wall)); e.Undo(); Assert.Equal(n, e.Lv.Els.Count(x => x.Cat == Cat.Wall));
    }

    [Fact]
    public void Arc_becomes_a_curved_wall_and_straight_beams()
    {
        var e = Open(); var o = Free(e); e.Loc = LineLoc.Mid; e.WallT = 250; PlanLine L() => new() { Form = LineForm.Poly, P = { o, o + new P2(6000, 0) }, Bulge = new() { 0.4, 0 } };
        e.AddLine(L()); e.SelectLines(new[] { "v1" }); Assert.True(e.ConvertSelected(LineTo.Wall, true), e.Message);
        var w = Assert.Single(e.Lv.Els.Where(x => x.Cat == Cat.Wall && x.C.X > o.X - 500)); Assert.NotNull(CurveAxis.Of(w.E)); Assert.Equal(L().Len, CurveAxis.Of(w.E)!.Len, 30.0);
        Assert.All(L().Pts(), q => Assert.True(Geo.Inside(w.Poly, q) || Geo.DistToPoly(w.Poly, q) < 5));
        e.Undo(); e.SelectLines(new[] { "v1" }); e.All = false; Assert.True(e.ConvertSelected(LineTo.Beam, false), e.Message); var b = e.Selected.ToList(); Assert.InRange(b.Count, 3, 6);
        Assert.All(b, x => Assert.True(x.E.PlanLength >= 700)); Assert.Equal(L().Len, b.Sum(x => x.E.PlanLength), 60.0);
    }

    [Fact]
    public void Contour_becomes_a_slab_or_an_opening()
    {
        var e = Open(); var o = Free(e); e.SlabH = 200; e.SlabDrop = -150; e.All = false; e.Into = LineTo.Slab; Draw(e, LineForm.Circle, o + new P2(3000, 0)); e.Move(o + new P2(4000, 0), Tol); Type(e, "200"); e.Key("Enter");
        var s = Assert.Single(e.Lv.Els.Where(x => x.Cat == Cat.Slab && x.C.X > o.X)); Assert.Equal(Math.PI * 4, Math.Abs(Geo.Area(s.Poly)) / 1e6, 1); Assert.Equal(e.Level.Elev - 150, s.E.Outline[0].Z, 1);
        // çarja në një solete ekzistuese; jashtë soletave del arsyeja dhe asgjë nuk mbetet
        var big = e.Lv.Els.Where(x => x.Cat == Cat.Slab && x.C.X < o.X && x.Holes.Count == 0).OrderByDescending(x => Math.Abs(Geo.Area(x.Poly))).First(); var c = Geo.Centroid(big.Poly); int ops = e.S.File.Ops.Count;
        e.Into = LineTo.Hole; Draw(e, LineForm.Poly, c, c + new P2(800, 0), c + new P2(500, 700)); e.Key("Enter"); Assert.Equal(ops + 1, e.S.File.Ops.Count); Assert.Single(e.Lv.Get(big.Id)!.Holes);
        Draw(e, LineForm.Rect, o + new P2(0, 9000), o + new P2(700, 9900)); Assert.Contains("jashtë", e.Message); Assert.Equal(ops + 1, e.S.File.Ops.Count);
    }

    [Theory]
    [InlineData("open", "konturë e mbyllur")] [InlineData("thin", "15 cm")] [InlineData("big", "shumë për një kolonë")] [InlineData("cross", "pret vetveten")]
    public void A_line_that_is_no_column_says_why_and_leaves_nothing(string kind, string why)
    {
        var e = Open(); var o = Free(e); P2[] p = kind switch { "open" => new P2[] { new(0, 0), new(500, 0), new(500, 500) }, "thin" => new P2[] { new(0, 0), new(900, 0), new(900, 100), new(0, 100) },
            "big" => new P2[] { new(0, 0), new(9000, 0), new(9000, 400), new(0, 400) }, _ => new P2[] { new(0, 0), new(800, 800), new(800, 0), new(0, 800) } };
        e.AddLine(new PlanLine { Form = LineForm.Poly, Closed = kind != "open", P = p.Select(q => o + q).ToList() }); e.SelectLines(new[] { "v1" }); Assert.False(e.ConvertSelected(LineTo.Column, false));
        Assert.Contains(why, e.Message, StringComparison.OrdinalIgnoreCase); Assert.Empty(e.S.File.Ops); Assert.Single(e.Lines); e.Undo(); Assert.Empty(e.Lines);                                            // dështimi nuk lë hap zbrapsjeje
    }

    // ================================================================= format e kolonës

    [Theory]
    [InlineData(ColForm.L, 600, 500, 250, "K L 60x50x25")] [InlineData(ColForm.T, 700, 600, 300, "K T 70x60x30")] [InlineData(ColForm.Plus, 700, 700, 300, "K + 70x70x30")] [InlineData(ColForm.U, 900, 600, 250, null)]
    [InlineData(ColForm.Oval, 800, 400, 0, null)] [InlineData(ColForm.Hex, 500, 0, 0, "K 6-këndësh 50")] [InlineData(ColForm.Oct, 500, 0, 0, "K 8-këndësh 50")]
    public void Shaped_column_is_drawn_and_gets_reinforced(ColForm f, double b, double h, double t, string? type)
    {
        var e = Open(); var o = Free(e); e.SetTool(PlanTool.Column); e.ColForm = f; e.ColB = b; if (h > 0) e.ColH = h; if (t > 0) e.ColT = t; e.Grip = 4;
        e.Move(o, Tol); Assert.True(e.GhostPoly.Count > 4); double ghost = Math.Abs(Geo.Area(e.GhostPoly)); e.Click(o, Tol);
        var c = e.Lv.Els.Last(x => x.Cat == Cat.Column && (x.C - o).Len < 400); if (type is not null) Assert.Equal(type, c.E.Type); Assert.Equal(ghost, Math.Abs(Geo.Area(c.Poly)), 1.0);
        // i njëjti seksion te armimi dhe te kontrolli
        var r = PlanSession.Build(e.S.Source, e.S.File, Urim.Default, null); var x = r.P.Elements.First(y => y.Id == c.Id); Assert.Contains(r.Checks, k => k.Cat == Cat.Column && k.Ids.Contains(c.Id));
        Assert.NotNull(x.Profile); Assert.NotEmpty(x.Rebar);
    }

    [Fact]
    public void Mirrored_leg_turns_the_other_way_and_a_leg_too_thick_stays_a_rectangle()
    {
        var a = ColShapes.Of(ColForm.L, 600, 500, 250)!; var b = ColShapes.Of(ColForm.L, 600, 500, 250, true)!; Assert.True(Geo.Area(a) > 0 && Geo.Area(b) > 0); Assert.Equal(-Geo.Centroid(a).X, Geo.Centroid(b).X, 3);
        Assert.Null(ColShapes.Of(ColForm.L, 600, 250, 250)); Assert.Null(ColShapes.Of(ColForm.Oval, 400, 400, 0)); Assert.Null(ColShapes.Of(ColForm.Rect, 400, 400, 0));
        Assert.Equal(500, Geo.BoundsOf(ColShapes.Of(ColForm.Oct, 500, 0, 0)!).W, 0);
    }

    // ================================================================= fleta, ruajtja, Claude

    [Fact]
    public void Printed_line_is_on_the_sheet_and_the_layer_hides_it()
    {
        var e = Open(); var c = e.Lv.Els.First(x => x.Cat == Cat.Column).A; e.AddLine(new PlanLine { Form = LineForm.Line, Print = true, Dash = true, P = { c, c + new P2(4000, 2500) } }); e.AddLine(new PlanLine { Form = LineForm.Line, P = { c, c + new P2(4000, -2500) } });
        var view = PlanSheet.View(e.S.Live, e.Floor, 100, e.S.Rules, null, out _, notes: e.S.Notes); var l = view.Items.OfType<PLine>().Where(p => p.Layer is Layers.PlanLine or Layers.PlanLineDash).ToList(); Assert.Equal(Layers.PlanLineDash, Assert.Single(l).Layer);
        Assert.Equal(PlanLayers.Lines, PlanLayer.Of(new PLine(new List<P2> { c, c }, false, Layers.PlanLine))); Assert.Contains(Layers.All, x => x.Name == Layers.PlanLine);
    }

    [Fact]
    public void Lines_survive_saving_and_do_not_count_as_label_changes()
    {
        var n = new PlanNotes(); Assert.True(n.Empty); n.Lines.Add(new PlanLine { Id = "v1", Level = "KATI 1", Form = LineForm.Poly, Closed = true, P = { new(0, 0), new(1000, 0), new(1000, 500) }, Bulge = new() { 0, 0.3, 0 }, Dash = true });
        Assert.False(n.Empty); Assert.True(n.Plain); var b = System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(System.Text.Json.JsonSerializer.Serialize(new SheetOptions { Plan = n }, VkJson.Options), VkJson.Options)!.Plan!;
        var l = Assert.Single(b.Lines); Assert.Equal(LineForm.Poly, l.Form); Assert.Equal(0.3, l.Bulge![1], 6); Assert.True(l.Dash && l.Ring && !l.Print); Near(l.P[2], new P2(1000, 500)); Assert.Equal("v2", b.NextLine());
        b.Clone().Lines[0].P[0] = new P2(9, 9); Near(b.Lines[0].P[0], new P2(0, 0));
    }

    [Fact]
    public void Claude_draws_lines_and_turns_them_into_elements()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, Urim.Default); var e = new PlanEditor(s, PlanScript.LevelOf(s.Live, null)!); var o = Free(e); string X(double mm) => Num.F((o.X + mm) / 10, "0.#"); string Y(double mm) => Num.F((o.Y + mm) / 10, "0.#");
        (bool Ok, string Text) Run(string json) => PlanScript.Run(s, (JsonArray)JsonNode.Parse(json)!, null);
        var r = Run($$"""[{"do":"add_line","form":"rect","x":{{X(0)}},"y":{{Y(0)}},"b":60,"h":40,"angle":15},{"do":"add_line","form":"circle","x":{{X(5000)}},"y":{{Y(0)}},"radius":25},{"do":"add_line","points":[[{{X(0)}},{{Y(5000)}},400],[{{X(6000)}},{{Y(5000)}}],[{{X(6000)}},{{Y(9000)}}]],"form":"polyline"}]""");
        Assert.True(r.Ok, r.Text); Assert.Equal(3, s.Notes.Lines.Count); Assert.Contains("[v3]", r.Text); var (_, list) = PlanScript.List(s, null); Assert.Contains("v2 | rreth R 25 cm", list);
        r = Run("""[{"do":"convert_line","ids":["v1","v2"],"to":"column"},{"do":"convert_line","id":"v3","to":"wall","bw":30,"line":"outer"}]"""); Assert.True(r.Ok, r.Text); Assert.Empty(s.Notes.Lines); Assert.Contains(s.Live.Of(Cat.Column), c => c.Type == "K 60x40"); Assert.Contains(s.Live.Of(Cat.Column), c => c.Type == "K Ø50"); Assert.Contains(s.Live.Of(Cat.Wall), w => w.Path is not null && w.B == 300);
        r = Run($$"""[{"do":"add_column","x":{{X(12000)}},"y":{{Y(0)}},"shape":"l","b":80,"h":60,"t":25,"mirror":true},{"do":"add_line","into":"column","points":[[{{X(15000)}},{{Y(0)}}],[{{X(15500)}},{{Y(0)}}],[{{X(15400)}},{{Y(500)}}],[{{X(15100)}},{{Y(500)}}]]}]"""); Assert.True(r.Ok, r.Text);
        Assert.Contains(s.Live.Of(Cat.Column), c => c.Type == "K L 80x60x25"); int n = s.File.Ops.Count, v = s.Notes.Lines.Count;
        r = Run($$"""[{"do":"add_line","form":"line","x":{{X(0)}},"y":{{Y(0)}},"x2":{{X(900)}},"y2":{{Y(0)}} },{"do":"convert_line","id":"v1","to":"slab"}]"""); Assert.False(r.Ok); Assert.Contains("Hapi 2", r.Text); Assert.Equal((n, v), (s.File.Ops.Count, s.Notes.Lines.Count));
        Assert.False(Run("""[{"do":"add_line","form":"zigzag"}]""").Ok); Assert.False(Run("""[{"do":"delete_line","id":"v9"}]""").Ok);
    }
}
