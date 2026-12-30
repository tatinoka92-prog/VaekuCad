using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plani i strukturave si përdorues: klikime, kapje, distanca të shkruara, zbrapsje (pa ekran).</summary>
public class PlanEditorTests
{
    const double Tol = 100;
    readonly Xunit.Abstractions.ITestOutputHelper _out;
    public PlanEditorTests(Xunit.Abstractions.ITestOutputHelper o) => _out = o;
    static PlanEditor Open(int floor = 1, VkProject? p = null)
    {
        p ??= Demo.Plans();
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default);
        return new PlanEditor(s, s.Floors()[floor].Levels[0]);
    }
    static PlanEl Inner(PlanEditor e) => e.Lv.Els.Where(x => x.Cat == Cat.Column && !x.Below).OrderBy(x => (x.A - Geo.BoundsOf(e.Lv.Els.Where(c => c.Cat == Cat.Column).Select(c => c.A)).Center).Len).First();
    static void Type(PlanEditor e, string s) { foreach (var c in s) Assert.True(e.Type(c), $"'{c}' nuk u mor"); }

    /// <summary>"Vlen për": katet që kalon kolona, jo copat e modelit; copa disa kate e lartë nuk premton "vetëm KATI 3".</summary>
    [Fact]
    public void The_scope_of_a_column_counts_storeys_and_not_pieces()
    {
        // një kolonë e modeluar me një copë nga themeli te maja
        var p = Demo.Raft(5); var lv = p.Levels.OrderBy(l => l.Elev).ToList(); var low = p.Of(Cat.Column).OrderBy(x => x.P1.Z).First(); var pile = PlanLevel.Stack(p, low); Assert.True(pile.Count > 2);
        low.P2 = pile[^1].P2; low.TopLevel = pile[^1].TopLevel; p.Elements.RemoveAll(x => x != low && pile.Contains(x)); var s = new PlanSession(p, new PlanFile(), null, Urim.Default);
        var e = new PlanEditor(s, lv[3]); var c = e.Lv.Els.First(x => x.Id == low.Id);
        int n = pile.Count; Assert.Single(PlanLevel.Stack(e.S.Live, c.E));
        Assert.Equal($"gjithë kolona ({n} kate)", e.Scope(c, true)); Assert.Equal($"vetëm kjo pjesë ({n} kate)", e.Scope(c, false));
        // kolona kat për kat
        e = Open(); c = Inner(e); int k = PlanLevel.Stack(e.S.Live, c.E).Count;
        Assert.Equal("vetëm " + e.Level.Name, e.Scope(c, false)); Assert.Equal("gjithë kolona" + (k > 1 ? $" ({k} kate)" : ""), e.Scope(c, true));
    }

    [Fact]
    public void Column_moves_by_a_grip_and_a_typed_distance_in_cm()
    {
        var e = Open(); var c = Inner(e); var at = c.A;
        e.Click(at, Tol); Assert.Equal(c.Id, Assert.Single(e.Sel));
        var g = e.GripsOf(e.One!); Assert.Equal(9, g.Count);
        e.Click(g[8].At, Tol);                      // cepi lart djathtas = pika bazë
        Assert.Equal(PlanTool.Move, e.Tool); Assert.Equal(8, e.Grip);
        e.Ortho = true; e.SnapOn = false; e.TrackOn = false;
        e.Move(g[8].At + new P2(900, 200), Tol);    // F8: vetëm X
        Assert.Equal(g[8].At.Y, e.Cursor.Y, 3);
        Type(e, "20"); Assert.True(e.Ghost.Any(x => x.Id == c.Id)); Assert.NotEmpty(e.Preview!.Effects);
        e.Key("Enter");
        Assert.Equal(at.X + 200, e.Lv.Get(c.Id)!.A.X, 3); Assert.Equal(at.Y, e.Lv.Get(c.Id)!.A.Y, 3);
        // e gjithë kolona, në çdo kat
        Assert.All(PlanLevel.Stack(e.S.Live, e.Lv.Get(c.Id)!.E), x => Assert.Equal(at.X + 200, x.P1.X, 3));
        Assert.Equal(PlanTool.Select, e.Tool); Assert.Contains("+20 cm sipas X", e.S.File.Ops[0].Text); Assert.True(e.S.Dirty);
        e.Undo(); Assert.Equal(at.X, e.Lv.Get(c.Id)!.A.X, 3); Assert.False(e.S.Dirty);
        e.Redo(); Assert.Equal(at.X + 200, e.Lv.Get(c.Id)!.A.X, 3);
    }

    [Fact]
    public void Shift_turns_ortho_for_a_moment_and_escape_steps_back()
    {
        var e = Open(); var c = Inner(e); e.SnapOn = e.TrackOn = false;
        e.Click(c.A, Tol); e.Start(PlanTool.Move); Assert.Equal(c.A, e.Base);
        e.Move(c.A + new P2(500, 90), Tol, shift: true); Assert.Equal(c.A.Y, e.Cursor.Y, 6);
        e.Move(c.A + new P2(500, 90), Tol); Assert.Equal(c.A.Y + 90, e.Cursor.Y, 6);
        Type(e, "3"); e.Key("Escape"); Assert.Equal("", e.Typed); Assert.True(e.Busy);
        e.Key("Escape"); Assert.False(e.Busy); Assert.Equal(PlanTool.Select, e.Tool); Assert.Single(e.Sel);
        e.Key("Escape"); Assert.Empty(e.Sel); Assert.Empty(e.S.File.Ops);
    }

    [Fact]
    public void Arrows_join_into_one_change()
    {
        var e = Open(); var c = Inner(e); e.Click(c.A, Tol); var now = DateTime.UtcNow; e.S.Clock = () => now;   // ora e provës: pa varësi nga ngarkesa e makinës
        for (int i = 0; i < 5; i++) { now += TimeSpan.FromSeconds(1); e.Nudge(1, 0, false); }
        Assert.Single(e.S.File.Ops); Assert.Equal(c.A.X + 50, e.Lv.Get(c.Id)!.A.X, 3);
        now += TimeSpan.FromSeconds(3); e.Nudge(1, 0, false); Assert.Equal(2, e.S.File.Ops.Count); e.Undo();   // pas një pushimi: ndryshim më vete
        e.Undo(); Assert.Empty(e.S.File.Ops); Assert.Equal(c.A.X, e.Lv.Get(c.Id)!.A.X, 3);
    }

    [Fact]
    public void Beam_moves_and_the_slab_edge_follows()
    {
        var e = Open(); var bb = Geo.BoundsOf(e.Lv.Els.Where(x => x.Cat == Cat.Column && !x.Below).Select(x => x.A));
        var b = e.Lv.Els.Where(x => x.Cat == Cat.Beam && Math.Abs(x.A.Y - x.B.Y) < 1 && x.C.Y > bb.MinY + 1000 && x.C.Y < bb.MaxY - 1000).OrderBy(x => (x.C - bb.Center).Len).First();
        e.Select(new[] { b.Id }); e.SnapOn = e.TrackOn = false; e.Ortho = true;
        e.Start(PlanTool.Move); e.Move(e.Base!.Value + new P2(0, 400), Tol); Type(e, "15"); e.Key("Enter");
        Assert.Equal(b.C.Y + 150, e.Lv.Get(b.Id)!.C.Y, 3);
        Assert.NotNull(e.Last); Assert.True(e.Last!.Changed.Count > 1);
    }

    [Fact]
    public void Hole_is_typed_as_80_tab_60()
    {
        var e = Open(); var s = e.Lv.Els.Where(x => x.Cat == Cat.Slab && x.Poly.Count == 4 && PlanSheet.KindOf(x.E) == SlabKind.Solid).MaxBy(x => Geo.Area(x.Poly))!;
        int n = s.Holes.Count; e.SnapOn = e.TrackOn = false;
        var q = Enumerable.Range(1, 400).Select(i => { var b = Geo.BoundsOf(s.Poly); return new P2(b.MinX + b.W * (0.1 + 0.8 * (i % 20) / 20), b.MinY + b.H * (0.1 + 0.8 * (i / 20) / 20.0)); })
            .First(v => Geo.Inside(s.Poly, v) && Geo.Inside(s.Poly, v + new P2(800, -600)) && !s.Holes.Any(h => Geo.Inside(h, v)) && e.Lv.At(v).First().Id == s.Id && e.Lv.At(v + new P2(800, -600)).First().Id == s.Id);
        e.SetTool(PlanTool.Hole); e.Click(q, Tol); e.Move(q + new P2(300, -200), Tol);
        Type(e, "80"); e.Key("Tab"); Type(e, "60");
        Assert.Equal(4, e.GhostPoly.Count); Assert.Equal(800, Geo.BoundsOf(e.GhostPoly).W, 3);
        e.Key("Enter");
        var h = e.Lv.Get(s.Id)!.Holes; Assert.Equal(n + 1, h.Count);
        var bx = Geo.BoundsOf(h[^1]); Assert.Equal(800, bx.W, 3); Assert.Equal(600, bx.H, 3); Assert.True(bx.MaxY <= q.Y + 1);
        // hapja zgjidhet dhe fshihet
        e.Key("Escape"); e.Click(bx.Center, Tol); Assert.NotNull(e.SelHole); e.Key("Delete"); Assert.Equal(n, e.Lv.Get(s.Id)!.Holes.Count);
    }

    [Fact]
    public void New_column_snaps_to_the_axes_and_goes_through_every_storey()
    {
        var e = Open(); var c = Inner(e); int n = PlanLevel.Stack(e.S.Live, c.E).Count;
        e.Select(new[] { c.Id }); e.Key("Delete"); Assert.Null(e.Lv.Get(c.Id));
        e.SetTool(PlanTool.Column); e.ColB = 500; e.ColH = 600; e.Grip = 4;
        e.Click(c.A + new P2(60, -40), 200);
        var op = e.S.File.Ops[^1]; Assert.Equal(PlanKinds.AddColumn, op.Kind); Assert.Equal(n, op.New!.Count);
        var k = e.Lv.Els.First(x => op.New.Contains(x.Id)); Assert.Equal(c.A.X, k.A.X, 1); Assert.Equal(c.A.Y, k.A.Y, 1); Assert.Equal(500, k.E.B);
        // ↶ te fshirja: kolona e vjetër kthehet, e reja mbetet
        e.Remove(0); Assert.NotNull(e.Lv.Get(c.Id)); Assert.Single(e.S.File.Ops);
    }

    [Fact]
    public void Removing_an_added_element_also_removes_its_later_changes()
    {
        var e = Open(); e.SnapOn = e.TrackOn = false; var c = Inner(e);
        e.SetTool(PlanTool.Column); e.Click(c.A + new P2(1500, 1500), Tol); e.Key("Escape");
        e.Click(c.A + new P2(1500, 1500), Tol); Assert.Single(e.Sel); e.Nudge(1, 0, true); Assert.Equal(2, e.S.File.Ops.Count);
        Assert.Equal(2, e.Remove(0)); Assert.Empty(e.S.File.Ops);
    }

    [Fact]
    public void Beam_end_is_stretched_and_slab_vertex_is_pulled()
    {
        var e = Open(); e.SnapOn = e.TrackOn = false;
        var b = e.Lv.Els.First(x => x.Cat == Cat.Beam); double L = (b.B - b.A).Len; var u = (b.B - b.A).Unit;
        e.Select(new[] { b.Id }); var g = e.GripsOf(b).Where(x => x.Kind == "skaji").OrderBy(x => (x.At - b.B).Len).First();
        e.Click(g.At, 50); Assert.Equal(PlanTool.Stretch, e.Tool); Assert.Equal(b.B, e.Base);
        e.Move(b.B + u * 700, 50); Type(e, "30"); e.Key("Enter");
        var b2 = e.Lv.Get(b.Id)!; Assert.Equal(L + 300, (b2.B - b2.A).Len, 1);
        var s = e.Lv.Els.First(x => x.Cat == Cat.Slab && x.Poly.Count == 4); e.Select(new[] { s.Id });
        e.Click(s.Poly[0], 20); e.Move(s.Poly[0] - new P2(500, 0), 20); Type(e, "10"); e.Key("Enter");
        Assert.Contains(e.Lv.Get(s.Id)!.Poly, q => (q - (s.Poly[0] - new P2(100, 0))).Len < 1);
    }

    [Fact]
    public void Rotation_and_resize_keep_the_chosen_grip()
    {
        var e = Open(); var c = Inner(e); e.Click(c.A, Tol); e.Start(PlanTool.Rotate); e.Move(c.A + new P2(800, 300), Tol); Type(e, "30"); e.Key("Enter");
        Assert.Equal(c.E.Angle + Math.PI / 6, e.Lv.Get(c.Id)!.E.Angle, 4);
        e.Undo(); e.Grip = 0; var g0 = e.Lv.Get(c.Id)!.Grips()[0];
        Assert.True(e.Resize(c.E.B + 100, c.E.H + 100), e.Message);
        var g1 = e.Lv.Get(c.Id)!.Grips()[0]; Assert.Equal(g0.X, g1.X, 3); Assert.Equal(g0.Y, g1.Y, 3);
    }

    [Fact]
    public void Windows_select_inside_or_crossing()
    {
        var e = Open(); var c = Inner(e); var b = Geo.BoundsOf(c.Poly);
        e.Window(b.Min - new P2(50, 50), b.Max + new P2(50, 50), false); Assert.Equal(new[] { c.Id }, e.Sel);
        e.Window(b.Max + new P2(50, 50), b.Min - new P2(50, 50), false); Assert.True(e.Sel.Count > 1);
    }

    [Fact]
    public void Notes_are_picked_and_undone_with_the_geometry()
    {
        var e = Open(); var d = PlanSheet.View(e.S.Live, e.Floor!, 100, Urim.Default); var pick = new PlanNotePick(d.Items);
        string k = pick.Keys.First(x => PlanNotes.ClassOf(x) == PlanNotes.Column); Assert.Equal(k, pick.At(pick.BoxOf(k).Center));
        string row = pick.Keys.First(x => PlanNotes.ClassOf(x) == PlanNotes.Outer); Assert.NotNull(pick.DimNormal(row));
        e.S.EditNotes(n => n.Move(k, 4, 0)); Assert.True(e.S.Dirty); Assert.False(e.S.Notes.Empty);
        e.Undo(); Assert.True(e.S.Notes.Empty);
    }

    [Fact]
    public void Build_gives_a_detailed_and_checked_project_and_leaves_the_source_alone()
    {
        var p = Demo.Plans(); var e = Open(1, p); var c = Inner(e); double x0 = p.Elements.First(q => q.Id == c.Id).P1.X;
        e.Click(c.A, Tol); e.Nudge(1, 0, true);
        var (b, checks, _) = PlanSession.Build(e.S.Source, e.S.File, Urim.Default, new ManualFile());
        Assert.Equal(x0 + 100, b.Elements.First(q => q.Id == c.Id).P1.X, 3); Assert.Equal(x0, p.Elements.First(q => q.Id == c.Id).P1.X, 3);
        Assert.NotEmpty(b.Elements.First(q => q.Id == c.Id).Rebar); Assert.NotEmpty(checks);
    }

    [Fact]
    public void Failing_column_gets_the_first_section_that_passes()
    {
        var p = Demo.Plans(); var e0 = Open(1, p); var c = Inner(e0); var ids = PlanLevel.Stack(p, p.Elements.First(x => x.Id == c.Id)).Select(x => x.Id).ToList();
        foreach (var x in p.Elements.Where(x => ids.Contains(x.Id)))
            x.Req = new Requirement { Source = "MIDAS", NEd = 5200, NEdMin = 2500, Forces = new() {
                new() { Combo = "cLCB1", End = "I", N = 5200, Mb = 120, Mh = 90 }, new() { Combo = "cLCB1", End = "J", N = 5180, Mb = -120, Mh = -90 } } };
        var (live, checks, _) = PlanSession.Build(p, new PlanFile(), Urim.Default, new ManualFile());
        var el = live.Elements.First(x => x.Id == c.Id);
        Assert.Contains(checks, k => k.Cat == Cat.Column && k.Ids.Contains(el.Id) && k.Status == Vk.Core.Checks.Status.Fail);
        string geo = $"{el.B}x{el.H}"; var sw = System.Diagnostics.Stopwatch.StartNew();
        var opt = SectionSuggest.For(live, Urim.Default, new ManualFile(), el, ids); sw.Stop();
        foreach (var o in opt) _out.WriteLine($"{o.B:0}x{o.H:0} {o.Status} {o.Provided} {o.Why}");
        _out.WriteLine($"{sw.ElapsedMilliseconds} ms");
        Assert.Equal(Vk.Core.Checks.Status.Fail, opt[0].Status); Assert.NotEqual("", opt[0].Why);
        var ok = opt.First(o => o.Ok); Assert.True(ok.B * ok.H > el.B * el.H); Assert.Equal(0, ok.B % 50); Assert.Equal(geo, $"{el.B}x{el.H}");
        // i njëjti përfundim kur zbatohet te gjithë projekti
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default);
        s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = ids, B = ok.B, H = ok.H });
        var (_, after, _) = PlanSession.Build(p, s.File, Urim.Default, new ManualFile());
        Assert.DoesNotContain(after, k => k.Cat == Cat.Column && k.Ids.Any(ids.Contains) && k.Status == Vk.Core.Checks.Status.Fail);
    }

    [Fact]
    public void Suggestions_exist_for_beams_and_walls_too()
    {
        var p = Demo.Walls(); var (live, _, _) = PlanSession.Build(p, new PlanFile(), Urim.Default, new ManualFile());
        var w = live.Of(Cat.Wall).First(); var o = SectionSuggest.For(live, Urim.Default, new ManualFile(), w, PlanLevel.Stack(live, w).Select(x => x.Id).ToList());
        Assert.True(o.Count >= 2); _out.WriteLine(string.Join(" | ", o.Select(x => $"{x.B:0} {x.Status} {x.Why}")));
        var q = Demo.Beams(); var (lb, _, _) = PlanSession.Build(q, new PlanFile(), Urim.Default, new ManualFile());
        var b = lb.Of(Cat.Beam).First(); var ob = SectionSuggest.For(lb, Urim.Default, new ManualFile(), b, new[] { b.Id });
        Assert.True(ob.Count >= 2); _out.WriteLine(string.Join(" | ", ob.Select(x => $"{x.B:0}x{x.H:0} {x.Status} {x.Why}")));
    }

    /// <summary>
    /// Lista e elementeve që nuk kalojnë, pa analizë nga MIDAS: prova bëhet me një pjesë të ndërtesës, por me ngarkesat e gjithë soletave. Seksioni i
    /// tanishëm del "nuk kalon" si te projekti, dhe ai i propozuari kalon edhe kur vendoset te projekti i tërë.
    /// </summary>
    [Fact]
    public void Advice_for_failing_beams_holds_in_the_whole_building()
    {
        var p = Demo.Build(3); var weak = p.Of(Cat.Beam).Where(b => b.B > 0).OrderByDescending(b => (b.P2 - b.P1).XY.Len).First();
        foreach (var b in p.Of(Cat.Beam).Where(b => Math.Abs(b.P1.Z - weak.P1.Z) < 10 && Math.Abs((b.P2 - b.P1).XY.Unit.Cross((weak.P2 - weak.P1).XY.Unit)) < 0.01 && Math.Abs((b.P1 - weak.P1).XY.Cross((weak.P2 - weak.P1).XY.Unit)) < 10)) { b.B = 200; b.H = 250; }
        var hand = new ManualFile(); var (live, checks, _) = PlanSession.Build(p, new PlanFile(), Urim.Default, hand); var l = SectionSuggest.Advice(live, Urim.Default, hand, checks);
        foreach (var a in l) _out.WriteLine($"{a.Of.Cat} {a.Check.Mark} {a.Of.B:0}x{a.Of.H:0} -> {(a.Pass is { } o ? $"{o.B:0}x{o.H:0}" : "-")} | {(a.Flat is { } f ? $"{f.B:0}x{f.H:0}" : "-")}; tani {a.Now.Status} {a.Now.Provided} {a.Now.Why}; projekti {a.Check.Provided} {string.Join(", ", a.Check.Lines.Where(x => !x.Ok).Select(x => $"{x.Name} {x.Value} {x.Limit}"))}");
        var fails = checks.Where(c => c.Status == Vk.Core.Checks.Status.Fail && c.Cat is Cat.Column or Cat.Beam).SelectMany(c => c.Ids).ToHashSet(); Assert.NotEmpty(l); Assert.True(fails.IsSubsetOf(l.SelectMany(a => a.Ids).ToHashSet()));
        Assert.All(l, a => Assert.False(a.Now.Ok)); var beams = l.Where(a => a.Of.Cat == Cat.Beam && a.Pass is not null).ToList(); Assert.NotEmpty(beams);
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default); foreach (var a in beams) s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = a.Ids.ToList(), B = a.Pass!.B, H = a.Pass.H });
        var (_, after, _) = PlanSession.Build(p, s.File, Urim.Default, hand); var bad = after.Where(k => k.Cat == Cat.Beam && k.Status == Vk.Core.Checks.Status.Fail).ToList();
        foreach (var k in bad) _out.WriteLine($"{k.Mark} {k.Section}: {string.Join("; ", k.Lines.Where(x => !x.Ok).Select(x => $"{x.Name} {x.Value} {x.Limit}"))}");
        Assert.Empty(bad);
    }

    [Fact]
    public void A_flat_beam_may_also_grow_only_in_width()
    {
        var e = new Element { Id = "B", Cat = Cat.Beam, B = 700, H = 300 }; Assert.All(SectionSuggest.Widths(e), x => Assert.Equal(300, x.H)); Assert.Equal(800, SectionSuggest.Widths(e)[0].B);
        Assert.Empty(SectionSuggest.Widths(new Element { Id = "B", Cat = Cat.Beam, B = 300, H = 600 }));
        var had = SectionSuggest.Sizes(e); Assert.All(SectionSuggest.Larger(e), x => { Assert.DoesNotContain(x, had); Assert.True(x.B * x.H > 700 * 300); });
    }

    [Fact]
    public void Change_list_shows_the_section_before_and_after()
    {
        var e = Open(); var c = Inner(e); e.Click(c.A, Tol);
        string before = $"{c.E.B / 10:0}x{c.E.H / 10:0}", after = $"{c.E.B / 10 + 10:0}x{c.E.H / 10 + 10:0}", id = c.E.Id;
        Assert.True(e.Resize(c.E.B + 100, c.E.H + 100), e.Message);
        var rows = PlanReport.Csv(e.S).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Nr;Ndryshimi;Kati;", rows[0]);
        var row = Assert.Single(rows.Skip(1), q => q.Split(';')[3] == id).Split(';');
        Assert.Equal("1", row[0]); Assert.Equal(before, row[4]); Assert.Equal(after, row[5]);
        Assert.Equal(row[6], row[7]);                              // vendi nuk ndryshoi
        Assert.All(rows, q => Assert.Equal(8, q.Split(';').Length));
    }
}
