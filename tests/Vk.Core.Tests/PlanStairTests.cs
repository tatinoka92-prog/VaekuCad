using System.Globalization;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Moduli "Shkalla": format, këndi i krahut, sheshpushimi (i drejtë, i thyer, me hark, me kënd, me dorë), hapja në soletë.</summary>
public class PlanStairTests
{
    static PlanSession Session(VkProject p) => new(p, new PlanFile(), null, Urim.Default);

    /// <summary>Soletë e plotë 16×12 m mbi katër kolona, 4 kate × 3.20 m.</summary>
    static VkProject Plate(int floors = 4)
    {
        var p = new VkProject(); int id = 1; for (int i = 0; i <= floors; i++) p.Levels.Add(new Level { Name = i == 0 ? "PERDHE" : $"KATI {i}", Elev = 3200 * i });
        foreach (var (n, x) in new[] { ("A", 0.0), ("B", 16000.0) }) p.Grids.Add(new Grid { Name = n, A = new(x, -1000), B = new(x, 13000) });
        foreach (var (n, y) in new[] { ("1", 0.0), ("2", 12000.0) }) p.Grids.Add(new Grid { Name = n, A = new(-1000, y), B = new(17000, y) });
        for (int f = 0; f <= floors; f++)
        {
            double z = 3200 * f; if (f > 0) p.Elements.Add(new Element { Id = $"S{id++}", Cat = Cat.Slab, Mark = "S20", Type = "S20", B = 200, P1 = new(0, 0, z), P2 = new(0, 0, z), Outline = new() { new(0, 0, z), new(16000, 0, z), new(16000, 12000, z), new(0, 12000, z) } });
            if (f < floors) foreach (var (x, y) in new[] { (0.0, 0.0), (16000.0, 0.0), (16000.0, 12000.0), (0.0, 12000.0) }) p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Mark = "K1", Type = "K 40x40", B = 400, H = 400, P1 = new(x, y, z), P2 = new(x, y, z + 3200) });
        }
        return p;
    }
    static PlanEditor Ed(VkProject p, int level = 0) { var s = Session(p); return new PlanEditor(s, s.Live.Levels[level]); }
    static double Area(IEnumerable<P2> l) => Math.Abs(Geo.Area(l.ToList()));
    static List<P2> Xy(IEnumerable<P3> l) => l.Select(q => q.XY).ToList();

    static readonly StairShape[] Shapes = Enum.GetValues<StairShape>();
    static readonly LandForm[] Forms = { LandForm.Straight, LandForm.Cut, LandForm.Arc, LandForm.Skew };

    /// <summary>Krahët nisin dhe mbarojnë te skaji i sheshpushimit, kontura nuk pret veten dhe nuk hyn te krahët.</summary>
    static void Sound(StairSpec s, string what)
    {
        var l = StairPlan.Of(s); Assert.Equal(s.Legs.Count, l.Legs.Count); Assert.Equal(s.Legs.Count - 1, l.Lands.Count);
        for (int i = 0; i < l.Lands.Count; i++)
        {
            var o = l.Lands[i].Poly; Assert.True(o.Count >= 3 && Geo.Area(o) > 1e5, $"{what}: sheshpushimi {i} pa sipërfaqe"); Assert.False(PlanEdit.SelfCuts(o), $"{what}: sheshpushimi {i} pret veten");
            foreach (var (q, d, w) in new[] { (l.Legs[i].To, l.Legs[i].Dir, l.Legs[i].W), (l.Legs[i + 1].From, l.Legs[i + 1].Dir, l.Legs[i + 1].W) })
                foreach (double k in new[] { -0.45, 0, 0.45 }) Assert.True(Geo.DistToPoly(o, q + d.Perp * (k * w)) < 2, $"{what}: krahu nuk prek sheshpushimin {i} (k={k}, {Geo.DistToPoly(o, q + d.Perp * (k * w)):0})");
            foreach (var g in new[] { l.Legs[i], l.Legs[i + 1] }) if (g.N > 1) Assert.True(Region2.Area(Region2.And(new[] { Region2.Of(o) }, new[] { Region2.Of(g.Poly) })) < 2e3, $"{what}: sheshpushimi {i} mbi krah");
        }
        Assert.True(l.Foot.Count > 2 && !PlanEdit.SelfCuts(l.Foot), what + ": gjurma"); foreach (var g in l.Legs) Assert.True(Geo.Inside(l.Foot, (g.From + g.To) / 2), what + ": krahu jashtë gjurmës");
    }

    [Fact]
    public void Every_shape_with_every_landing_is_sound_and_reads_back_the_same()
    {
        foreach (var shape in Shapes) foreach (var form in Forms) foreach (double turn in new[] { 20.0, 45, 60, 100, 130, 150 }) foreach (bool right in new[] { false, true })
        {
            if (shape != StairShape.Angle && turn != 60) continue; string what = $"{shape} {form} {turn}° {(right ? "djathtas" : "majtas")}";
            var s = StairPlan.New(shape, new P2(1234, 567), 21.3, 19, 1200, 300, 180, new StairLand { Form = form, Skew = form == LandForm.Skew ? 12 : 0 }, turn, 100, right); Assert.Equal(19, s.N); Sound(s, what);
            // vendoset te modeli dhe lexohet si shkalla e Revit-it
            var p = Plate(1); var op = new PlanOp { Kind = PlanKinds.AddStair, Stair = s, Z = new() { new double[] { 0, 3200 } }, New = Enumerable.Range(0, 2 * s.Legs.Count - 1).Select(i => $"N{i}").ToList() };
            var res = PlanEdit.Apply(p, op); Assert.True(res.Ok, what + ": " + res.Error); var g = StairPlan.Group(p, p.Elements.First(e => e.Id == "N0")); Assert.Equal(2 * s.Legs.Count - 1, g.Count);
            var b = StairPlan.Read(g); Assert.NotNull(b); Assert.Equal(s.N, b!.N); Assert.True((b.At - s.At).Len < 1, what); Assert.Equal(s.Angle, b.Angle, 1); Assert.Equal(s.Shape, b.Shape);
            var l0 = StairPlan.Of(s); var l1 = StairPlan.Of(b);
            for (int i = 0; i < l0.Legs.Count; i++) Assert.True((l0.Legs[i].To - l1.Legs[i].To).Len < 5, $"{what}: krahu {i} {(l0.Legs[i].To - l1.Legs[i].To).Len:0.0}");
            for (int i = 0; i < l0.Lands.Count; i++) { Assert.InRange(Area(l1.Lands[i].Poly) / Area(l0.Lands[i].Poly), 0.98, 1.02); Assert.True(form == LandForm.Arc && turn < 25 || shape == StairShape.Line || b.Legs[i + 1].Land!.Form == form, $"{what}: lexohet {b.Legs[i + 1].Land!.Form}"); }
        }
    }

    [Fact]
    public void A_landing_of_another_depth_reads_back()
    {
        int free = 0; foreach (double turn in new[] { 30.0, 90, 120, 134, 140, 155, 180 }) foreach (double d in new[] { 1250.0, 1600, 2300 }) foreach (var form in Forms)
        {
            var s = StairPlan.New(StairShape.Angle, new P2(500, 900), -14, 18, 1200, 290, 180, new StairLand { Form = form, D = d, Skew = form == LandForm.Skew ? 10 : 0, R = form == LandForm.Cut ? 350 : form == LandForm.Arc ? 700 : 0 }, turn); var p = Plate(1); var ids = new List<string> { "a", "b", "c" };
            Sound(s, $"{turn}° D {d} {form}"); Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.AddStair, Stair = s, Z = new() { new double[] { 0, 3200 } }, New = ids }).Ok); var b = StairPlan.Read(StairPlan.Group(p, p.Elements.First(e => e.Id == "a")))!;
            if (b.Legs[1].Land!.Form == LandForm.Free) free++; double a0 = Area(StairPlan.Of(s).Lands[0].Poly); Assert.InRange(Area(StairPlan.Of(b).Lands[0].Poly), 0.98 * a0, 1.02 * a0);
        }
        Assert.True(free <= 4, $"{free} forma nuk lexohen nga kontura");
    }

    [Fact]
    public void The_stairs_of_the_demo_read_as_what_they_are()
    {
        var p = Demo.StairTypes(); var g = StairPlan.Groups(p).Where(x => x.Min(e => Math.Min(e.P1.Z, e.P2.Z)) < p.Levels[0].Elev + 10).ToDictionary(x => x[0].Mark, StairPlan.Read);
        Assert.Equal("U", g["SHK1"]!.Shape); Assert.Equal("një krah", g["SHK2"]!.Shape); Assert.Equal("në vijë", g["SHK3"]!.Shape); Assert.Equal("L", g["SHK4"]!.Shape); Assert.Equal("tre krahë", g["SHK5"]!.Shape); Assert.Null(g["SHK6"]);
        Assert.Equal(200, g["SHK1"]!.Legs[1].Gap, 1); Assert.Equal(1400, g["SHK1"]!.Legs[1].Land!.D, 1); Assert.Equal(1100, g["SHK3"]!.Legs[1].Land!.D, 1); Assert.All(new[] { "SHK1", "SHK3", "SHK4", "SHK5" }, m => Assert.Equal(LandForm.Straight, g[m]!.Legs[1].Land!.Form));
        // të lexuara dhe të vendosura përsëri: asgjë nuk lëviz
        foreach (var (m, s) in g.Where(x => x.Value is not null))
        {
            var grp = StairPlan.Groups(p).First(x => x[0].Mark == m); var was = grp.Select(e => (e.Id, Xy(e.Outline), e.P1, e.P2)).ToList(); var (z0, z1) = StairPlan.Span(grp);
            var res = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Stair, Ids = grp.Select(e => e.Id).ToList(), Stair = StairPlan.Read(grp), Z = new() { new[] { z0, z1 } } }); Assert.True(res.Ok, res.Error);
            foreach (var (id, o, a, b) in was) { var e = p.Elements.First(x => x.Id == id); Assert.True((e.P1 - a).Len < 2 && (e.P2 - b).Len < 2 || e.Steps == 0, $"{m} {id}"); Assert.All(Xy(e.Outline), q => Assert.True(Geo.DistToPoly(o, q) < 2, $"{m} {id}")); }
        }
    }

    [Fact]
    public void A_box_that_is_a_little_short_says_why_and_which_tread_fits()
    {
        var ed = Ed(Plate()); ed.SetTool(PlanTool.Stair); ed.Click(new P2(6000, 4000), 100); ed.Move(new P2(8500, 9000), 100); ed.Drawing(); double need = Geo.BoundsOf(ed.GhostStairs[0].Foot).H;
        ed.Move(new P2(8500, 4000 + need - 60), 100); Assert.Empty(ed.GhostStairs); var c = Assert.Single(ed.Drawing().Checks); Assert.False(c.Ok); Assert.Contains("Kutia është e shkurtër", c.Why); Assert.Contains("ose shkelje g = 29", c.Why);
        ed.StairG = 290; ed.Move(new P2(8500, 4000 + need - 59), 100); Assert.Single(ed.GhostStairs); Assert.DoesNotContain(ed.Drawing().Checks, x => x.Name.StartsWith("Shkalla nuk"));
    }

    [Fact]
    public void A_stair_drawn_in_a_box_opens_the_slab_in_every_storey_as_one_step()
    {
        var ed = Ed(Plate()); ed.SetTool(PlanTool.Stair); Assert.True(ed.StairBoxNow); ed.Click(new P2(6000, 4000), 100); ed.Move(new P2(8500, 9000), 100);
        Assert.Single(ed.GhostStairs); Assert.Contains("ngritje", ed.StairNote); ed.Click(new P2(8500, 9000), 100);
        var p = ed.S.Live; Assert.Equal(12, p.Of(Cat.Stair).Count()); Assert.All(p.Of(Cat.Stair), e => Assert.Equal("SHK1", e.Mark)); Assert.Equal(4, ed.S.File.Ops.Count);
        foreach (var s in p.Of(Cat.Slab)) { var h = Assert.Single(s.Holes); var b = Geo.BoundsOf(Xy(h)); Assert.True(b.MinX > 5999 && b.MaxX < 8501 && b.MinY > 3999 && b.MaxY < 9001); Assert.Equal(2500, b.W, 0); Assert.Equal(0, 5000 - b.MaxY + 4000, 0); }
        ed.Undo(); Assert.Empty(ed.S.Live.Of(Cat.Stair)); Assert.All(ed.S.Live.Of(Cat.Slab), s => Assert.Empty(s.Holes));
    }

    [Theory] [InlineData(StairShape.L)] [InlineData(StairShape.Angle)] [InlineData(StairShape.Three)] [InlineData(StairShape.One)]
    public void A_stair_from_a_start_and_a_direction(StairShape shape)
    {
        var ed = Ed(Plate(2)); ed.StairShape = shape; ed.StairBox = false; ed.All = false; ed.SetTool(PlanTool.Stair); ed.Click(new P2(5000, 5000), 1); foreach (var c in "300<0") ed.Type(c); ed.Key("Enter");
        var p = ed.S.Live; Assert.NotEmpty(p.Of(Cat.Stair)); Assert.All(p.Of(Cat.Stair), e => Assert.InRange(e.P1.Z, 0, 3200)); Assert.Equal(1, p.Of(Cat.Slab).Count(s => s.Holes.Count == 1)); Assert.Equal(3200, p.Of(Cat.Stair).Max(e => e.P2.Z), 1);
    }

    static PlanEditor WithU(out string id, int floors = 4)
    {
        var ed = Ed(Plate(floors)); Assert.True(ed.AddStair(StairShape.U, new P2(6000, 4000), new P2(8500, 9000), true)); id = ed.S.Live.Of(Cat.Stair).First(e => e.P1.Z < 10).Id; Assert.True(ed.SelectStair(id)); Assert.NotNull(ed.Stair?.Spec); return ed;
    }

    [Fact]
    public void The_first_click_takes_the_whole_stair_and_the_second_only_the_landing()
    {
        var ed = WithU(out _); ed.Select(Array.Empty<string>()); ed.Click(new P2(6600, 5500), 10); Assert.Equal(3, ed.Sel.Count); Assert.Equal("U", ed.Stair!.Spec!.Shape);
        ed.Click(new P2(7200, 8600), 10); Assert.True(ed.OneLanding); var k = ed.GripsOf(ed.One!); Assert.DoesNotContain(k, g => g.Kind == "lëviz"); Assert.Equal(2, k.Count(g => g.Kind == "kulmi"));
    }

    [Fact]
    public void The_flight_turns_with_the_mouse_and_with_typed_degrees_and_the_opening_follows()
    {
        var ed = WithU(out string id); var s = ed.Stair!.Spec!; var g = ed.StairGrips(s).First(x => x.Kind == "§krahu" && x.Index == 1); ed.Click(g.At, 50); Assert.Equal(PlanTool.Stretch, ed.Tool); foreach (var c in "120") ed.Type(c); Assert.Equal("120°", ed.Readout()!.Value.A); ed.Key("Enter");
        Assert.Equal(PlanTool.Select, ed.Tool); Assert.Equal(120, Math.Abs(ed.Stair!.Spec!.Legs[1].Turn), 1); Sound(ed.Stair.Spec, "120°");
        // në të gjitha katet, dhe hapja është gjurma e re
        foreach (var st in StairPlan.Groups(ed.S.Live)) Assert.Equal(120, Math.Abs(StairPlan.Read(st)!.Legs[1].Turn), 1);
        double foot = Area(StairPlan.Of(ed.Stair.Spec).Foot); foreach (var sl in ed.S.Live.Of(Cat.Slab)) Assert.Equal(foot / 1e6, Area(Xy(Assert.Single(sl.Holes))) / 1e6, 2);
        // me maus: skaji i krahut ndjek kursorin, ngjitet te 15°
        g = ed.StairGrips(ed.Stair.Spec).First(x => x.Kind == "§krahu" && x.Index == 1); ed.Click(g.At, 50); var l = StairPlan.Of(ed.Stair.Spec); var f = l.Legs[1].From; ed.Move(f + (g.At - f).Rot(-0.5 * Math.Sign(ed.Stair.Spec.Legs[1].Turn)), 1); Assert.Single(ed.GhostStairs); ed.Click(ed.Cursor, 1);
        double t = Math.Abs(ed.Stair!.Spec!.Legs[1].Turn); Assert.InRange(t, 60, 118); Assert.Equal(0, Math.IEEERemainder(t, 1), 1);
        g = ed.StairGrips(ed.Stair.Spec).First(x => x.Kind == "§krahu" && x.Index == 1); l = StairPlan.Of(ed.Stair.Spec); var to = StairPlan.Of(Turned(ed.Stair.Spec, 88.5)).Legs[1].To; ed.Click(g.At, 50); ed.Click(to, 1); Assert.Equal(90, Math.Abs(ed.Stair!.Spec!.Legs[1].Turn), 1);
        static StairSpec Turned(StairSpec s, double a) { var c = s.Copy(); StairPlan.SetTurn(c, 1, a * Math.Sign(s.Legs[1].Turn)); return c; }
        ed.Undo(); ed.Undo(); ed.Undo(); Assert.Equal("U", ed.SelectStair(id) ? ed.Stair!.Spec!.Shape : "");
    }

    [Fact]
    public void The_first_flight_turns_and_the_second_stays()
    {
        var s = StairPlan.New(StairShape.L, new P2(0, 0), 0, 18, 1200, 300, 180); var was = StairPlan.Of(s).Legs[1]; StairPlan.SetFirst(s, 30); var now = StairPlan.Of(s).Legs[1];
        Assert.True((was.From - now.From).Len < 1 && (was.To - now.To).Len < 1); Assert.Equal(60, s.Legs[1].Turn, 1); Sound(s, "krahu i parë");
    }

    [Theory] [InlineData(LandForm.Cut)] [InlineData(LandForm.Arc)] [InlineData(LandForm.Skew)]
    public void The_landing_takes_another_form_in_all_storeys(LandForm form)
    {
        var ed = WithU(out _); double was = Area(ed.S.Live.Of(Cat.Stair).First(e => e.Steps == 0).Outline.Select(q => q.XY)); Assert.True(ed.SetStair(s => StairPlan.SetForm(s, 1, form), "sheshpushimi")); Assert.Equal(form, ed.Stair!.Spec!.Legs[1].Land!.Form);
        var land = ed.S.Live.Of(Cat.Stair).Where(e => e.Steps == 0).ToList(); Assert.Equal(4, land.Count); Assert.All(land, e => Assert.True(form == LandForm.Skew ? Area(Xy(e.Outline)) > was + 1e4 : Area(Xy(e.Outline)) < was - 1e4)); Assert.Equal(12, ed.S.Live.Of(Cat.Stair).Count());
    }

    [Fact]
    public void The_landing_depth_follows_the_grip_and_the_outline_takes_an_arc_by_hand()
    {
        var ed = WithU(out string id); var g = ed.StairGrips(ed.Stair!.Spec!).First(x => x.Kind == "§pushimi"); ed.Click(g.At, 50); foreach (var c in "180") ed.Type(c); ed.Key("Enter"); Assert.Equal(1800, ed.Stair!.Spec!.Legs[1].Land!.D, 1);
        // klikimi i dytë: kontura e sheshpushimit; brinja e largët bëhet hark
        ed.Click(new P2(7200, 8700), 10); Assert.True(ed.OneLanding); var e = ed.One!; var far = ed.GripsOf(e).Where(x => x.Kind == "brinja").MaxBy(x => x.At.Y); Assert.True(ed.Reshape(e, ContourOps.Arc, far.At, default, 2000, false), ed.Message);
        Assert.True(ed.SelectStair(id)); Assert.Equal(LandForm.Free, ed.Stair!.Spec!.Legs[1].Land!.Form); foreach (var s in ed.S.Live.Of(Cat.Slab)) Assert.True(Geo.BoundsOf(Xy(Assert.Single(s.Holes))).MaxY > 9900);
        // krahu kthehet: kontura me dorë bëhet përsëri e drejtë
        Assert.True(ed.SetStair(s => StairPlan.SetTurn(s, 1, 150 * Math.Sign(s.Legs[1].Turn)), "këndi")); Assert.Equal(LandForm.Straight, ed.Stair!.Spec!.Legs[1].Land!.Form);
    }

    [Fact]
    public void Another_shape_keeps_the_ids_and_removes_the_rest()
    {
        var ed = WithU(out string id); Assert.True(ed.SetStair(s => { var c = StairPlan.Reshape(s, StairShape.Three); s.Legs.Clear(); s.Legs.AddRange(c.Legs); }, "tre krahë")); Assert.Equal(20, ed.S.Live.Of(Cat.Stair).Count()); Assert.Contains(ed.S.Live.Elements, e => e.Id == id);
        Assert.True(ed.SetStair(s => { var c = StairPlan.Reshape(s, StairShape.One); s.Legs.Clear(); s.Legs.AddRange(c.Legs); }, "një krah")); Assert.Equal(4, ed.S.Live.Of(Cat.Stair).Count()); Assert.All(ed.S.Live.Of(Cat.Slab), s => Assert.Single(s.Holes));
    }

    [Fact]
    public void A_form_that_the_outline_does_not_show_comes_from_the_change_that_made_it()
    {
        var ed = Ed(Plate(1)); ed.StairShape = StairShape.Angle; ed.StairTurn = 134; ed.StairLand.Form = LandForm.Arc; ed.StairLand.R = 700; ed.StairLand.D = 1600; Assert.True(ed.AddStair(StairShape.Angle, new P2(5000, 5000), new P2(8000, 5000), false), ed.Message);
        string id = ed.S.Live.Of(Cat.Stair).First().Id; ed.SelectStair(id); Assert.Equal(LandForm.Arc, ed.Stair!.Spec!.Legs[1].Land!.Form); Assert.True(ed.Turn(17)); ed.SelectStair(id); Assert.Equal(LandForm.Arc, ed.Stair!.Spec!.Legs[1].Land!.Form); Assert.Equal(17, ed.Stair.Spec.Angle, 1);
    }

    [Fact]
    public void Flights_of_different_length_leave_the_step_of_the_landing()
    {
        // si te projekti: krahu i dytë nis 28 cm më larg, skaji i sheshpushimit ndjek murin e pjerrët
        var s = StairPlan.New(StairShape.U, new P2(0, 0), 180, 16, 1300, 280, 180, new StairLand { Form = LandForm.Skew, Skew = -21.3 }); s.Legs[0].N = 9; s.Legs[1].N = 7; s.Legs[1].Land!.A = 280; Sound(s, "shkallëza");
        var p = Plate(1); Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.AddStair, Stair = s, Z = new() { new double[] { 0, 2720 } }, New = new() { "a", "b", "c" } }).Ok); var b = StairPlan.Read(StairPlan.Group(p, p.Elements.First(e => e.Id == "a")))!; Assert.Equal(LandForm.Skew, b.Legs[1].Land!.Form); Assert.Equal(280, b.Legs[1].Land!.A!.Value, 1); Assert.True(StairPlan.Alike(s, b));
    }

    [Fact]
    public void Move_rotate_and_delete_take_the_whole_stair_with_its_opening()
    {
        var ed = WithU(out string id); Assert.True(ed.By(new P2(2000, 0), PlanTool.Move)); Assert.All(ed.S.Live.Of(Cat.Slab), s => Assert.Equal(8000, Geo.BoundsOf(Xy(Assert.Single(s.Holes))).MinX, 0)); Assert.Equal(8000, ed.S.Live.Of(Cat.Stair).SelectMany(e => e.Outline).Min(q => q.X), 0);
        ed.SelectStair(id); Assert.True(ed.Turn(30, new P2(9250, 6500))); Assert.Equal(30, Math.Abs(Math.IEEERemainder(ed.Stair!.Spec!.Angle, 90)), 1); Assert.All(ed.S.Live.Of(Cat.Slab), s => Assert.Single(s.Holes));
        ed.SelectStair(id); ed.Delete(); Assert.Empty(ed.S.Live.Of(Cat.Stair)); Assert.All(ed.S.Live.Of(Cat.Slab), s => Assert.Empty(s.Holes));
    }

    [Fact]
    public void Only_this_storey_when_asked()
    {
        var ed = WithU(out _); ed.All = false; Assert.True(ed.SetStair(s => StairPlan.SetTurn(s, 1, 90 * Math.Sign(s.Legs[1].Turn)), "këndi")); var g = StairPlan.Groups(ed.S.Live).Select(x => (Z: x[0].P1.Z, S: StairPlan.Read(x)!.Shape)).OrderBy(x => x.Z).ToList(); Assert.Equal("L", g[0].S); Assert.All(g.Skip(1), x => Assert.Equal("U", x.S));
    }

    [Fact]
    public void An_architects_larger_opening_stays()
    {
        var p = Plate(1); var s = p.Of(Cat.Slab).First(); s.Holes.Add(new() { new(5800, 3800, 3200), new(8700, 3800, 3200), new(8700, 9200, 3200), new(5800, 9200, 3200) }); var ed = Ed(p);
        Assert.True(ed.AddStair(StairShape.U, new P2(6000, 4000), new P2(8500, 9000), true)); Assert.Equal(2900 * 5400, Area(Xy(Assert.Single(ed.S.Live.Of(Cat.Slab).First().Holes))), 0);
        ed.SelectStair(ed.S.Live.Of(Cat.Stair).First().Id); ed.Delete(); Assert.Single(ed.S.Live.Of(Cat.Slab).First().Holes);
    }

    [Fact]
    public void Storeys_of_another_height_get_their_own_risers()
    {
        var p = Plate(3); p.Levels[3].Elev = 10400; foreach (var e in p.Elements) { P3 F(P3 q) => Math.Abs(q.Z - 9600) < 1 ? new P3(q.X, q.Y, 10400) : q; e.P1 = F(e.P1); e.P2 = F(e.P2); e.Outline = e.Outline.Select(F).ToList(); }
        var ed = Ed(p); Assert.True(ed.AddStair(StairShape.U, new P2(6000, 4000), new P2(8500, 9500), true)); var g = StairPlan.Groups(ed.S.Live); Assert.Equal(3, g.Count); foreach (var x in g) { var (z0, z1) = StairPlan.Span(x); Assert.InRange((z1 - z0) / StairPlan.Read(x)!.N, 150, 180); }
        Assert.True(g.Max(x => StairPlan.Read(x)!.N) > g.Min(x => StairPlan.Read(x)!.N));
        // sheshpushimi rri njësoj në çdo kat (mbi trarin e vet), edhe pas ndryshimeve; ngritja e parë zhvendoset
        void Same(string what) { var l = StairPlan.Groups(ed.S.Live).Select(x => Geo.BoundsOf(StairPlan.Of(StairPlan.Read(x)!).Lands[0].Poly)).ToList(); Assert.Equal(3, l.Count); Assert.All(l, b => Assert.True((b.Min - l[0].Min).Len < 2 && (b.Max - l[0].Max).Len < 2, $"{what}: {b.Min.X:0},{b.Min.Y:0} / {l[0].Min.X:0},{l[0].Min.Y:0} max {b.Max.X:0},{b.Max.Y:0} / {l[0].Max.X:0},{l[0].Max.Y:0} | {string.Join(" ; ", StairPlan.Groups(ed.S.Live).Select(x => { var c = StairPlan.Read(x)!; var ld = c.Legs[1].Land!; return $"{c.Legs[0].N}+{c.Legs[1].N} turn {c.Legs[1].Turn} D{ld.D:0} {ld.Form} A{ld.A} B{ld.B} gap{c.Legs[1].Gap}"; }))}")); }
        Same("kutia"); foreach (var h in ed.S.Live.Of(Cat.Slab).SelectMany(x => x.Holes)) { var q = Xy(h); Assert.True(q.Count <= 6 && Geo.IsOrtho(q), string.Join(" ", q.Select(v => $"{v.X:0},{v.Y:0}"))); }
        ed.SelectStair(StairPlan.Groups(ed.S.Live)[0][0].Id);
        foreach (var (f, what) in new (Action<StairSpec>, string)[] { (s => StairPlan.SetTurn(s, 1, -90), "L"), (s => s.Angle = 30, "drejtimi"), (s => StairPlan.SetRisers(s, 23), "ngritjet"), (s => StairPlan.SetWidth(s, 1000), "krahu") }) { Assert.True(ed.SetStair(f, what), ed.Message); Same(what); }
    }

    [Fact]
    public void The_checks_show_what_does_not_fit()
    {
        var p = Plate(1); var s = StairPlan.New(StairShape.U, new P2(8000, 5000), 0, 19, 1200, 300, 180); Assert.All(StairPlan.Checks(p, s, 0, 3200, e => e.Mark), c => Assert.True(c.Ok, $"{c.Name}: {c.Value}"));
        StairPlan.SetWidth(s, 900); StairPlan.SetDepth(s, 1, 700); s.At = new P2(0, 300); s.T = 1200; var bad = StairPlan.Checks(p, s, 0, 3200, e => e.Mark).Where(c => !c.Ok).Select(c => c.Name).ToList(); foreach (var n in new[] { "Gjerësia e krahut", "Sheshpushimi ≥ krahu", "Lartësia e lirë", "Nuk përplaset" }) Assert.Contains(n, bad);
    }

    [Theory] [InlineData(130.0)] [InlineData(100.0)] [InlineData(45.0)] [InlineData(-120.0)]
    public void Changing_the_landing_form_back_and_forth_keeps_its_depth(double turn)
    {
        var ed = Ed(Plate(2)); ed.StairRight = turn < 0; ed.StairTurn = Math.Abs(turn); Assert.True(ed.AddStair(StairShape.Angle, new P2(6000, 4000), new P2(7000, 4000), false)); string id = ed.S.Live.Of(Cat.Stair).First().Id; ed.SelectStair(id);
        double Size() { var b = Geo.BoundsOf(StairPlan.Of(ed.Stair!.Spec!).Lands[0].Poly); return (b.Max - b.Min).Len; } double was = Size();
        foreach (var (f, r, k) in new[] { (LandForm.Arc, 0.0, 0.0), (LandForm.Cut, 0, 0), (LandForm.Arc, 0, 0), (LandForm.Skew, 0, 15.0), (LandForm.Straight, 0, 0) })
        {
            Assert.True(ed.SetStair(s => StairPlan.SetForm(s, 1, f, r, k), f.ToString()), ed.Message); Assert.Equal(f, ed.Stair!.Spec!.Legs[1].Land!.Form); Assert.InRange(Size(), 0.75 * was, 1.25 * was);
            // edhe pa historinë e ndryshimeve lexohet e njëjta gjeometri
            var g = StairPlan.Group(ed.S.Live, ed.S.Live.Elements.First(e => e.Id == id)); Assert.True(StairPlan.Alike(StairPlan.Read(g)!, ed.Stair.Spec), f.ToString());
        }
        Assert.Equal(was, Size(), 0);
    }

    [Theory] [InlineData(180.0)] [InlineData(130.0)] [InlineData(60.0)]
    public void An_arc_landing_gets_one_supposed_beam_and_keeps_the_walking_width(double turn)
    {
        var p = Plate(1); var s = StairPlan.New(StairShape.Angle, new P2(8000, 5000), 0, 19, 1300, 300, 180, new StairLand { Form = LandForm.Arc }, turn); Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.AddStair, Stair = s, Z = new() { new double[] { 0, 3200 } }, New = Enumerable.Range(0, 9).Select(i => $"N{i}").ToList() }).Ok);
        var x = Assert.Single(StairDesign.Unsupported(p, Urim.Default)); var (a, b) = x.Landing.Supposed!.Value; Assert.True((b - a).Len > 1300, $"{(b - a).Len:0}");
        Assert.True(StairPlan.Checks(p, s, 0, 3200, e => e.Mark).Single(c => c.Name.StartsWith("Sheshpushimi")).Ok);
        // hapja me hark në plan: rrezja nuk bie mbi kuotën e sheshpushimit
        var ed = Ed(Plate(2)); ed.StairShape = StairShape.Angle; ed.StairTurn = turn; Assert.True(ed.AddStair(StairShape.Angle, new P2(8000, 5000), new P2(9000, 5000), false)); ed.SelectStair(ed.S.Live.Of(Cat.Stair).First().Id); Assert.True(ed.SetStair(q => StairPlan.SetForm(q, 1, LandForm.Arc, 0, 0), "hark"), ed.Message);
        int radii = 0; foreach (var f in PlanSheet.Floors(ed.S.Live, Urim.Default).Where(f => f.Stairs.Count > 0))
        {
            var t = PlanSheet.View(ed.S.Live, f, 100, Urim.Default).Items.OfType<Text>().Select(q => (q.S, Q: PlanSheet.TextQuad(q)!)).ToList(); radii += t.Count(q => q.S.StartsWith("R="));
            // krahët janë me kënd: krahasohet vetë shkrimi i rrotulluar, jo kutia rreth tij
            for (int i = 0; i < t.Count; i++) for (int j = 0; j < i; j++) Assert.False(PlanSheet.QuadsMeet(t[i].Q, t[j].Q), $"{f.Levels[0].Name}: {t[i].S} · {t[j].S}");
        }
        if (turn == 180) Assert.True(radii > 0);
    }

    [Fact]
    public void A_beam_over_the_landing_takes_the_headroom()
    {
        var p = Plate(1); var s = StairPlan.New(StairShape.U, new P2(8000, 5000), 0, 19, 1200, 300, 180); (string V, bool Ok) Head() { var c = StairPlan.Checks(p, s, 0, 3200, e => e.Mark).Single(c => c.Name == "Lartësia e lirë"); return (c.Value, c.Ok); }
        Assert.True(Head().Ok); var ld = Geo.BoundsOf(StairPlan.Of(s).Lands[0].Poly); Element B(double x, double z) => new() { Id = $"T{x}", Cat = Cat.Beam, Mark = "T-9", B = 300, H = 500, P1 = new(x, 3000, z), P2 = new(x, 8000, z) };
        // trau i katit sipër kalon mbi sheshpushim: 3.20 − 0.50 − 1.68 = 1.02 m
        p.Elements.Add(B((ld.MinX + ld.MaxX) / 2, 3200)); Assert.False(Head().Ok); Assert.Equal("1.02 ≥ 2.10 m (T-9)", Head().V);
        // trau që mban sheshpushimin (nën këmbëz) dhe trau i katit poshtë nuk e prekin
        p.Elements.RemoveAt(p.Elements.Count - 1); p.Elements.Add(B((ld.MinX + ld.MaxX) / 2, 3200.0 / 19 * 10)); p.Elements.Add(B(ld.MinX + 50, 0)); Assert.True(Head().Ok, Head().V);
    }

    [Theory] [InlineData(LandForm.Straight, 60.0)] [InlineData(LandForm.Cut, 90.0)] [InlineData(LandForm.Arc, 180.0)] [InlineData(LandForm.Skew, 180.0)] [InlineData(LandForm.Arc, 120.0)]
    public void The_rebar_design_takes_a_landing_with_an_angle_or_an_arc(LandForm form, double turn)
    {
        var p = Plate(1); var s = StairPlan.New(StairShape.Angle, new P2(7000, 5000), 0, 19, 1200, 300, 180, new StairLand { Form = form, Skew = form == LandForm.Skew ? 15 : 0 }, turn); Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.AddStair, Stair = s, Z = new() { new double[] { 0, 3200 } }, New = new() { "a", "b", "c" } }).Ok);
        var c = Assert.Single(StairDesign.Run(p, Urim.Default)); Assert.Equal(2, c.Flights.Count); var ld = Assert.Single(c.Landings); Assert.True(ld.Skew); Assert.InRange(ld.Depth, 1190, 2600); Assert.All(c.Flights, f => Assert.InRange(f.AsReq, 1, 3000));
        // trau i supozuar rri brenda sheshpushimit, larg fillimit të krahut
        foreach (var (f, l) in StairDesign.Unsupported(p, Urim.Default)) { var (a, b) = l.Supposed!.Value; Assert.True(Geo.DistToPoly(ld.Outline, a) < 5 && Geo.DistToPoly(ld.Outline, b) < 5 && Geo.Inside(ld.Outline, (a + b) / 2)); Assert.True((b - a).Len > 900, $"{(b - a).Len:0}"); }
        // një mur te skaji i largët mban sheshpushimin
        var x = StairDesign.Unsupported(p, Urim.Default)[0]; var (u, v) = x.Landing.Supposed!.Value; p.Elements.Add(new Element { Id = "M", Cat = Cat.Wall, Mark = "M1", B = 250, H = 3200, P1 = new(u.X, u.Y, 0), P2 = new(v.X, v.Y, 0) });
        Assert.Contains(StairDesign.Flights(p, Urim.Default), f => (f.Upper.Landing ? f.Upper : f.Lower).SupportFound); int k = 0; Assert.NotEmpty(StairSheet.All(p, Urim.Default, StairDesign.Run(p, Urim.Default), () => $"K-SH-{++k:00}", new List<string>()));
    }

    [Fact]
    public void A_stair_in_every_storey_is_one_line_of_the_change_list()
    {
        var ed = Ed(Plate(4)); Assert.True(ed.AddStair(StairShape.U, new P2(6000, 4000), new P2(8500, 9500), true)); Assert.Equal(4, ed.S.File.Ops.Count);
        var one = Assert.Single(ed.S.File.Steps()); Assert.Equal(4, one.Count); Assert.Equal("+ shkallë SHK1 U · 4 kate", one.Text);
        ed.SelectStair(ed.S.Live.Of(Cat.Stair).First().Id); Assert.True(ed.SetStair(s => StairPlan.SetTurn(s, 1, 120), "120°")); Assert.Equal(new[] { 0, 4 }, ed.S.File.Steps().Select(s => s.Index)); Assert.EndsWith("120° · 4 kate", ed.S.File.Steps()[1].Text);
        // ruhet te skedari; ↶ kthen kthesën në çdo kat, pastaj gjithë shkallën
        var f = System.Text.Json.JsonSerializer.Deserialize<PlanFile>(System.Text.Json.JsonSerializer.Serialize(ed.S.File, VkJson.Options), VkJson.Options)!; Assert.Equal(2, f.Steps().Count);
        Assert.Equal(4, ed.Remove(4)); Assert.All(StairPlan.Groups(ed.S.Live), g => Assert.Equal(180, Math.Abs(StairPlan.Read(g)!.Legs[1].Turn), 1)); Assert.True(ed.S.Undo()); Assert.Equal(2, ed.S.File.Steps().Count);
        Assert.Equal(8, ed.Remove(0)); Assert.Empty(ed.S.File.Ops); Assert.Empty(ed.S.Live.Of(Cat.Stair));
    }

    [Fact]
    public void Claude_draws_and_changes_a_stair_with_numbers()
    {
        var s = Session(Plate(2)); (bool Ok, string Text) Run(string j) => PlanScript.Run(s, (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(j)!, "PERDHE");
        var r = Run("""[{"do":"add_stair","shape":"u","x":600,"y":400,"x2":850,"y2":900}]"""); Assert.True(r.Ok, r.Text); Assert.Equal(6, s.Live.Of(Cat.Stair).Count()); string id = s.Live.Of(Cat.Stair).First(e => e.P1.Z < 10).Id;
        Assert.Contains("SHK1", PlanScript.List(s, "PERDHE").Text); Assert.Contains("U, ", PlanScript.List(s, "PERDHE").Text);
        r = Run($$"""[{"do":"set_stair","id":"{{id}}","turn":120,"landing":"arc"},{"do":"set_stair","id":"{{id}}","steps":[8,11],"width":130}]"""); Assert.True(r.Ok, r.Text);
        var c = StairPlan.Read(StairPlan.Group(s.Live, s.Live.Elements.First(e => e.Id == id)))!; Assert.Equal(120, Math.Abs(c.Legs[1].Turn), 1); Assert.Equal(new[] { 8, 11 }, c.Legs.Select(l => l.N)); Assert.Equal(1300, c.W, 0); Assert.Equal(LandForm.Arc, c.Legs[1].Land!.Form);
        r = Run("""[{"do":"add_stair","shape":"angle","x":300,"y":200,"angle":21.3,"turn":45,"right":true,"landing":"cut","depth":150}]"""); Assert.True(r.Ok, r.Text); Assert.Contains(s.Live.Of(Cat.Stair), e => e.Mark == "SHK2");
        // një hap i gabuar kthen gjithçka
        int v = s.Live.Of(Cat.Stair).Count(); r = Run($$"""[{"do":"set_stair","id":"{{id}}","width":100},{"do":"set_stair","id":"{{id}}","steps":[8]}]"""); Assert.False(r.Ok); Assert.Contains("duhen 2 numra", r.Text); Assert.Equal(1300, StairPlan.Read(StairPlan.Group(s.Live, s.Live.Elements.First(e => e.Id == id)))!.W, 0); Assert.Equal(v, s.Live.Of(Cat.Stair).Count());
        Assert.False(Run("""[{"do":"add_stair","shape":"l","x":0,"y":0,"x2":100,"y2":100}]""").Ok);
    }

    [Fact]
    public void A_box_too_small_says_what_is_missing()
    {
        var ed = Ed(Plate(1)); Assert.False(ed.AddStair(StairShape.U, new P2(6000, 4000), new P2(8500, 6000), true)); Assert.Contains("e shkurtër", ed.Message); Assert.False(ed.AddStair(StairShape.U, new P2(6000, 4000), new P2(7000, 9000), true)); Assert.Contains("e ngushtë", ed.Message);
    }
}
