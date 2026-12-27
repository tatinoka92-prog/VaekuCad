using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Prerja e objektit 1-1: gjeometria e prerë, një kat ose të gjitha, hekuri, fletët K-PO, redaktori dhe Claude.</summary>
public class ObjectCutTests
{
    static readonly Urim R = Urim.Default;
    static VkProject P(string demo) { var p = demo switch { "walls" => Demo.Walls(), "footings" => Demo.Footings(4), "organic" => Demo.PlansOrganic(), "piles" => Demo.Piles(), "joists" => Demo.Joists(), _ => Demo.Plans() }; Pipeline.Detail(p, R, new List<string>()); return p; }
    static readonly Dictionary<string, VkProject> _p = new(); static VkProject Built(string demo) { lock (_p) return _p.TryGetValue(demo, out var p) ? p : _p[demo] = P(demo); }
    static PlanEditor Ed(VkProject? p = null) { var s = new PlanSession(p ?? Demo.Plans(), new PlanFile(), null, R); return new PlanEditor(s, s.Live.Levels.OrderBy(l => l.Elev).First(l => l.Elev > 100)) { SnapOn = false, TrackOn = false, Ortho = false }; }
    static ObjectCut Line(VkProject p, bool along = true) => new PlanEditor(new PlanSession(p, new PlanFile(), null, R), p.Levels[0]).CutProposal(along)!;

    // ================================================================= gjeometria

    [Fact]
    public void Section_cuts_every_storey_with_its_real_sizes()
    {
        var p = Built("plans"); var c = Line(p); var m = CutModel.Of(p, R, c); Assert.True(c.Error.Length == 0 && m.Pieces.Count > 20);
        // çdo soletë e drejtë del me trashësinë e vet dhe te kuota e vet
        var slabs = m.Pieces.Where(x => x.E.Cat == Cat.Slab && x.E.Outline.Count > 2 && x.E.Outline.Max(q => q.Z) - x.E.Outline.Min(q => q.Z) < 1).ToList(); Assert.NotEmpty(slabs);
        Assert.All(slabs, x => { Assert.Equal(x.E.Outline[0].Z, x.Box.MaxY, 0); Assert.Equal(x.E.B, x.Box.H, 0); });
        // akset me radhë, majtas djathtas; nga ana tjetër e kundërta
        var names = m.Axes.Select(a => a.Name).ToList(); Assert.True(names.Count >= 3); var back = c.Copy(); back.Flip = !back.Flip; var b = CutModel.Of(p, R, back); Assert.Equal(names, b.Axes.Select(a => a.Name).Reverse());
        double A(CutModel x) => Region2.Area(x.Concrete); Assert.InRange(A(b) / A(m), 0.995, 1.005); Assert.Equal(m.Box.W, b.Box.W, 0);
        Assert.Equal(p.Levels.Count(l => l.Elev >= m.Box.MinY - 200 && l.Elev <= m.Box.MaxY + 200), m.Levels.Sum(l => l.Ids.Count));
    }

    [Fact]
    public void Depth_decides_what_is_seen_behind()
    {
        var p = Built("plans"); var c = Line(p); double L(double depth) { var x = c.Copy(); x.Depth = depth; return CutModel.Of(p, R, x).Back.Sum(l => (l.B - l.A).Len); } double near = L(1000), mid = L(3000), all = L(0); Assert.True(near < mid && mid < all, $"{near:0} {mid:0} {all:0}");
    }

    [Fact]
    public void Soil_fills_the_space_between_two_pits_but_not_the_pits()
    {
        var p = Demo.Walls(2, 2, true); var c = new ObjectCut { Id = "p1", Name = "1", Depth = 3000 }; foreach (var q in new[] { new P2(-1500, 12500), new P2(6000, 12500), new P2(6000, 7500), new P2(19500, 7500) }) c.P.Add(q);
        var m = CutModel.Of(p, R, c); var pits = m.Pieces.Where(x => x.E.Type.StartsWith("GROPA")).Select(x => x.Box).OrderBy(b => b.MinX).ToList(); Assert.Equal(2, pits.Count); double raft = p.Elements.Single(e => e.Id == "F1").Outline[0].Z - 800;
        var soil = Region2.Of(m.Soil); bool Earth(double x, double z) => soil.Has(new P2(x, z));
        double mid = (pits[0].MaxX + pits[1].MinX) / 2; Assert.True(pits[0].MaxX < pits[1].MinX - 1000);
        for (double z = pits[0].MinY + 50; z < raft - 150; z += 100) Assert.True(Earth(mid, z), $"mes gropave, z = {z:0}");
        foreach (var b in pits) for (double z = b.MinY + 50; z < 3000; z += 100) Assert.False(Earth(b.Center.X, z), $"brenda gropës, z = {z:0}");
        for (double z = raft + 850; z < -200; z += 100) Assert.False(Earth(mid, z), $"në bodrum, z = {z:0}");
    }

    [Fact]
    public void A_line_with_jogs_keeps_the_lengths_and_refuses_to_turn_back()
    {
        var c = new ObjectCut { P = new() { new(0, 0), new(6000, 0), new(6000, 2500), new(12000, 2500) } }; Assert.Equal("", c.Error); var l = c.Legs(); Assert.Equal(2, l.Count); Assert.Equal(12000, l.Sum(x => x.L), 0); Assert.Equal(6000, l[1].S0, 0);
        Assert.NotEqual("", new ObjectCut { P = new() { new(0, 0), new(6000, 0), new(3000, 500) } }.Error); Assert.NotEqual("", new ObjectCut { P = new() { new(0, 0), new(10, 0) } }.Error);
    }

    // ================================================================= hekuri

    [Theory] [InlineData("plans", true)] [InlineData("plans", false)] [InlineData("walls", true)] [InlineData("footings", true)]
    public void Bars_lie_inside_the_concrete_that_is_cut(string demo, bool along)
    {
        var p = Built(demo); var c = Line(p, along); var m = CutModel.Of(p, R, c); var runs = CutBars.Of(p, R, m); Assert.NotEmpty(runs); var dots = runs.SelectMany(r => r.Dots).ToList(); Assert.True(dots.Count > 20);
        int outside = dots.Count(d => !m.Solid(d.C)); Assert.True(outside <= dots.Count * 0.005, $"{outside} nga {dots.Count} shufra jashtë betonit");
        Assert.All(runs, r => { Assert.Matches(@"Ø\d", r.Spec); Assert.NotEmpty(r.Where); }); Assert.Contains(runs, r => r.Part == CutPage.BarsSlab); Assert.Contains(runs, r => r.Stirrup);
    }

    [Fact]
    public void One_storey_with_bars_shows_only_that_storey()
    {
        var p = Built("plans"); var lv = p.Levels.OrderBy(l => l.Elev).Where(l => l.Elev > 100).Skip(1).First(); var c = Line(p); var one = new CutPage { Bars = true, Levels = new() { lv.Id } }; var m = CutModel.Of(p, R, c); var w = CutView.Window(m, one); var all = CutView.Window(m, new CutPage());
        Assert.True(w.H < all.H * 0.6 && w.MinY < lv.Elev && w.MaxY > lv.Elev); var x = CutSheet.Prepare(p, R, c, one, m); Assert.All(x.Runs.SelectMany(r => r.Dots), d => Assert.InRange(d.C.Y, w.MinY - 1, w.MaxY + 1)); Assert.Equal(Enumerable.Range(1, x.Runs.Count), x.Runs.Select(r => r.Nr));
        Assert.Equal($"PRERJA {c.Title}, {lv.Name}, ME ARMIM", x.Title); Assert.NotEmpty(x.Details); Assert.All(x.Details, d => Assert.True(d.Z1 <= w.MaxY + 100));
        one.Set(CutPage.BarsColumn, false); Assert.DoesNotContain(CutSheet.Prepare(p, R, c, one, m).Runs, r => r.Part == CutPage.BarsColumn);
    }

    /// <summary>Projektimet e përbashkëta (travetat, soletat, shkallët një herë) japin të njëjtin hekur, dhe çdo fletë e numëron vetë.</summary>
    [Theory] [InlineData("plans")] [InlineData("joists")]
    public void Shared_designs_give_the_same_bars_and_every_sheet_its_own_numbers(string demo)
    {
        var p = Built(demo); var c = Line(p); var m = CutModel.Of(p, R, c); var ds = new BarDesigns(p, R); string Text(IEnumerable<CutRun> l) => string.Join("\n", l.Select(r => $"{r.Nr} {r.Where} {r.Spec} {r.Len} {r.Lines.Count} {r.Dots.Count}"));
        var all = CutSheet.Prepare(p, R, c, new CutPage { Bars = true }, m, null, ds); string before = Text(all.Runs); Assert.NotEmpty(all.Runs); Assert.Equal(Text(CutSheet.Prepare(p, R, c, new CutPage { Bars = true }, m).Runs), before);
        var few = new CutPage { Bars = true }; few.Set(CutPage.BarsSlab, false); var b = CutSheet.Prepare(p, R, c, few, m, null, ds); Assert.True(b.Runs.Count < all.Runs.Count); Assert.Equal(Enumerable.Range(1, b.Runs.Count), b.Runs.Select(r => r.Nr)); Assert.Equal(before, Text(all.Runs));
        if (demo == "joists") { Assert.Contains(all.Runs, r => r.Part == CutPage.BarsSlab); var e = p.Elements.First(JoistDesign.IsJoistSlab); var a = Bars3D.Of(ds, JoistDesign.Kind, e.Id); var z = Bars3D.Of(p, R, JoistDesign.Kind, e.Id); Assert.Equal(z?.Bars.Count, a?.Bars.Count); }
    }

    // ================================================================= fletët

    [Theory] [InlineData("plans", true)] [InlineData("plans", false)] [InlineData("walls", true)] [InlineData("footings", false)] [InlineData("organic", true)] [InlineData("piles", true)]
    public void Sheets_fit_and_have_no_overlapping_text(string demo, bool along)
    {
        var p = Built(demo); var c = Line(p, along); c.Id = "p1"; var lv = p.Levels.OrderBy(l => l.Elev).First(l => l.Elev > 100); c.Pages.Add(new CutPage { Id = "f1" }); c.Pages.Add(new CutPage { Id = "f2", Bars = true, Levels = new() { lv.Id } });
        var n = new PlanNotes(); n.Cuts.Add(c); var log = new List<string>(); var l = Pipeline.SectionSheets(p, R, log, 1, new SheetOptions { Plan = n }); Assert.Equal(new[] { "K-PO-01", "K-PO-02" }, l.Select(s => s.Code)); Assert.Single(log);
        foreach (var s in l) { Assert.Empty(s.Warnings); var e = s.Content.Extents; var a = s.Format.Area; Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5, $"{s.Code}: {e.W:0}×{e.H:0} në {s.Format.Name}"); }
        var bad = l.SelectMany(s => SheetClashTests.Clashes(s.Content).Select(c => $"{s.Code} {s.Format.Name}: {c}")).ToList(); Assert.True(bad.Count == 0, $"{bad.Count}\n" + string.Join("\n", bad.Take(25)));
    }

    [Fact]
    public void Point_on_the_sheet_reads_back_as_position_and_level()
    {
        var p = Built("plans"); var c = Line(p); c.Id = "p1"; var pg = new CutPage(); var m = CutModel.Of(p, R, c); var s = CutSheet.Make(p, R, c, pg, CutSheet.Prepare(p, R, c, pg, m)); s.Code = "K-PO-01";
        var box = Box.Empty; foreach (var x in s.Build(p.Info).Items.Where(x => x.Blk == "prerja")) x.Extend(ref box); var hatch = s.Content.Items.OfType<Vk.Core.Drawing.Text>().First(t => t.Blk == "prerja" && t.S == m.Axes[0].Name);
        Assert.Equal(m.Axes[0].S, s.Section!.At(box, hatch.At).X, 0);
    }

    [Fact]
    public void Blocks_moved_by_hand_stay_until_the_format_changes()
    {
        var p = Built("plans"); var c = Line(p); c.Id = "p1"; c.Pages.Add(new CutPage()); var n = new PlanNotes(); n.Cuts.Add(c); Sheet One() => Assert.Single(Pipeline.SectionSheets(p, R, new(), 1, new SheetOptions { Plan = n.Clone() })); var a = One(); var was = a.Content.BlockBoxes()["vendndodhja"].Min;
        c.Pages[0].Move("vendndodhja", new(-12, 5), a.Format.Name); var b = One(); var now = b.Content.BlockBoxes()["vendndodhja"].Min; Assert.Equal(-12, now.X - was.X, 1); Assert.Equal(5, now.Y - was.Y, 1);
        c.Pages[0].Format = a.Format.Name.StartsWith("A1") ? "A0" : "A1"; var d = One(); Assert.NotEqual(a.Format.Name, d.Format.Name); c.Pages[0].Moves = null; Assert.Equal(d.Content.BlockBoxes()["vendndodhja"].Min, One().Content.BlockBoxes()["vendndodhja"].Min);
    }

    [Fact]
    public void Sections_follow_the_sheet_kinds_and_the_chosen_format()
    {
        Assert.Contains(SheetKinds.Sections, SheetKinds.Of(Components.Plan)); var p = Built("plans"); var o = new SheetOptions { Plan = new PlanNotes() }; Assert.False(SheetKinds.Sections.In(p, o)); Assert.Empty(Pipeline.SectionSheets(p, R, new(), 1, o));
        var c = Line(p); c.Id = "p1"; c.Pages.Add(new CutPage()); o.Plan!.Cuts.Add(c); Assert.True(SheetKinds.Sections.In(p, o)); o.SetFit("K-PO", "A3"); Assert.Equal("A3", o.Plan.FitOf("K-PO")); var l = Pipeline.SectionSheets(p, R, new(), 1, o); Assert.NotEmpty(l); Assert.All(l, s => Assert.StartsWith("A3", s.Format.Name)); Assert.All(l, s => Assert.StartsWith("K-PO-", s.Code));
    }

    // ================================================================= shënimet, redaktori, Claude

    [Fact]
    public void Cuts_are_saved_with_the_plan()
    {
        var n = new PlanNotes(); Assert.True(n.Empty); n.Cuts.Add(new ObjectCut { Id = "p1", Name = "A", P = new() { new(0, 0), new(9000, 0) }, Flip = true, Depth = 0, Pages = { new CutPage { Bars = true, Levels = new() { "x" }, Scale = 75, Format = "A2H", Off = { "toka" }, Details = new() { new CutDetail { S0 = 100, S1 = 900, Z0 = 0, Z1 = 700, Scale = 10 } } } } }); Assert.False(n.Empty);
        var b = JsonSerializer.Deserialize<PlanNotes>(JsonSerializer.Serialize(n, VkJson.Options), VkJson.Options)!; Assert.Equal(JsonSerializer.Serialize(n, VkJson.Options), JsonSerializer.Serialize(b, VkJson.Options)); var c = Assert.Single(b.Cuts); Assert.Equal(("A-A", true, 0.0, 9000.0), (c.Title, c.Flip, c.Depth, c.Length)); Assert.Equal(10, c.Pages[0].Details![0].Scale);
        var k = n.Clone(); k.Cuts[0].P[0] = new(5, 5); k.Cuts[0].Pages[0].Off.Clear(); Assert.Equal(new P2(0, 0), n.Cuts[0].P[0]); Assert.Contains("toka", n.Cuts[0].Pages[0].Off);
    }

    [Fact]
    public void The_line_is_drawn_dragged_turned_and_undone()
    {
        var ed = Ed(); int seen = 0; ed.CutsChanged += () => seen++; ed.CutsMode = true; ed.SetTool(PlanTool.Cut); ed.Move(new(-1000, 9000), 50); ed.Click(new(-1000, 9000), 50); ed.Move(new(27000, 9000), 50); Assert.NotNull(ed.GhostCut); Assert.StartsWith("↑", PlanEditor.LookName(ed.GhostCut!));
        ed.Click(new(27000, 9000), 50); var c = ed.OneCut!; Assert.Equal(("1-1", 28000.0, 1), (c.Title, c.Length, c.Pages.Count)); Assert.Equal((PlanTool.Select, false), (ed.Tool, ed.Busy)); Assert.Equal("K-PO-01", ed.CutCode(c, ed.OnePage!)); Assert.Equal(1, seen); Assert.Empty(ed.Sel);
        // mesi zhvendoset pingul; numri i shkruar është zhvendosja
        ed.Click(new(13000, 9000), 60); Assert.True(ed.CutSlides); ed.Move(new(14000, 9500), 50); foreach (var ch in "120") ed.Type(ch); ed.Key("Enter"); Assert.All(ed.OneCut!.P, q => Assert.Equal(10200, q.Y, 0));
        ed.Click(new(27000, 10200), 60); ed.Move(new(24000, 10200), 50); ed.Click(new(24000, 10200), 50); Assert.Equal(25000, ed.OneCut!.Length, 0);
        ed.Key("Tab"); Assert.StartsWith("↓", PlanEditor.LookName(ed.OneCut!)); Assert.True(ed.SetCutAxis(1000)); Assert.Equal(1000, Math.Abs(ed.CutAxis(ed.OneCut!)!.Value.D), 0);
        Assert.True(ed.AddPage(true, new[] { ed.Level.Id })); Assert.Equal(2, ed.OneCut!.Pages.Count); Assert.Equal("K-PO-02", ed.CutCode(ed.OneCut, ed.OnePage!)); Assert.True(ed.AddPage(true, new[] { ed.Level.Id })); Assert.Equal(2, ed.OneCut!.Pages.Count);
        ed.Key("Delete"); Assert.Empty(ed.AllCuts); ed.Undo(); Assert.Single(ed.AllCuts); for (int i = 0; i < 12; i++) ed.Undo(); Assert.Empty(ed.AllCuts); Assert.Null(ed.OneCut);
        // elementet nuk zgjidhen këtu; te plani i zakonshëm po
        var col = ed.Lv.Els.First(e => e.Cat == Cat.Column && !e.Below); ed.SetTool(PlanTool.Select); ed.Click(col.A, 50); Assert.Empty(ed.Sel); ed.CutsMode = false; ed.Click(col.A, 50); Assert.NotEmpty(ed.Sel);
    }

    [Fact]
    public void Jogged_line_ends_with_enter_and_bad_ones_are_refused()
    {
        var ed = Ed(); ed.CutsMode = true; ed.CutBreaks = true; ed.SetTool(PlanTool.Cut); foreach (var q in new P2[] { new(0, 6000), new(12000, 6000), new(12000, 8000), new(24000, 8000) }) { ed.Move(q, 50); ed.Click(q, 50); } Assert.Empty(ed.AllCuts); ed.Key("Enter"); Assert.Equal(2, Assert.Single(ed.AllCuts).Legs().Count);
        Assert.False(ed.EditCut(c => c.P = new() { new(0, 0), new(1, 0) }, "x")); Assert.Equal(4, ed.OneCut!.P.Count); Assert.Contains("shkurtër", ed.Message);
    }

    [Theory] [InlineData("plans")] [InlineData("organic")] [InlineData("walls")] [InlineData("piles")]
    public void Proposed_lines_cross_the_whole_building(string demo)
    {
        var p = Built(demo); var ed = new PlanEditor(new PlanSession(p, new PlanFile(), null, R), p.Levels[0]); foreach (var along in new[] { true, false }) { var c = ed.CutProposal(along)!; Assert.Equal("", c.Error); var m = CutModel.Of(p, R, c); Assert.True(m.Pieces.Count > 5 && m.Box.W < c.Length, $"{demo} {along}: {m.Pieces.Count}"); Assert.NotEmpty(ed.CutText(c)); }
    }

    [Fact]
    public void Claude_makes_changes_and_removes_a_section()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, R); string lv = s.Live.Levels.OrderBy(l => l.Elev).First(l => l.Elev > 100).Name; (bool Ok, string Text) Go(string js) => PlanScript.Run(s, (JsonArray)JsonNode.Parse(js.Replace("LV", lv))!, lv);
        var a = Go("""[{"do":"section","points":[[-100,900],[2700,900]],"look":"south","depth":500}]"""); Assert.True(a.Ok, a.Text); var c = Assert.Single(s.Notes.Cuts); Assert.Equal(("1-1", 5000.0), (c.Title, c.Depth)); Assert.StartsWith("↓", PlanEditor.LookName(c)); Assert.Contains("K-PO-01", a.Text); Assert.Contains("+ prerja 1-1", a.Text);
        var b = Go("""[{"do":"section","name":"1","sheet":"new","bars":true,"levels":["LV"]},{"do":"section","name":"1-1","sheet":"K-PO-02","scale":50,"format":"A1","off":["toka"]},{"do":"section","along":"width"}]"""); Assert.True(b.Ok, b.Text); c = s.Notes.Cuts[0]; Assert.Equal(2, c.Pages.Count); Assert.Equal((50, "A1", true, true), (c.Pages[1].Scale, c.Pages[1].Format, c.Pages[1].Bars, c.Pages[1].Off.Contains("toka"))); Assert.Equal((0, false), (c.Pages[0].Scale, c.Pages[0].Bars)); Assert.Equal("2-2", s.Notes.Cuts[1].Title);
        Assert.Contains("K-PO-03", PlanScript.List(s, lv).Text);
        foreach (var bad in new[] { """[{"do":"section","points":[[0,0],[1,0]]}]""", """[{"do":"section","name":"1","levels":["nuk ka"]}]""", """[{"do":"section","name":"1","format":"A9"}]""", """[{"do":"section"}]""", """[{"do":"delete_section","name":"9"}]""", """[{"do":"section","name":"1","depth":900},{"do":"section","name":"1","off":["x"]}]""" }) { var x = Go(bad); Assert.False(x.Ok, bad); Assert.Equal(5000, s.Notes.Cuts[0].Depth); Assert.Equal(2, s.Notes.Cuts.Count); }
        Assert.True(Go("""[{"do":"delete_section","name":"1","sheet":"K-PO-01"},{"do":"delete_section","name":"2"}]""").Ok); Assert.True(Assert.Single(Assert.Single(s.Notes.Cuts).Pages).Bars);
    }

    [Fact]
    public void Formats_chosen_for_plan_sheets_return_with_one_undo()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, R); s.EditNotes(n => { foreach (var k in new[] { "K-SP", "K-KP", "K-GR", "K-PO" }) n.SetFit(k, "A3"); }); Assert.All(new[] { "K-SP", "K-KP", "K-GR", "K-PO" }, k => Assert.Equal("A3", s.Notes.FitOf(k))); Assert.True(s.Undo()); Assert.All(new[] { "K-SP", "K-KP", "K-GR", "K-PO" }, k => Assert.Null(s.Notes.FitOf(k))); Assert.False(s.Dirty);
        // zgjedhjet e vjetra, të ruajtura jashtë shënimeve, kalojnë te plani
        var old = JsonSerializer.Deserialize<SheetOptions>("""{"fit":{"K-KP":"A2","K-B":"A3"}}""", VkJson.Options)!; var now = old.Moved(); Assert.Equal("A2", now.FitFor("K-KP")); Assert.Equal("A2", now.Plan!.FitOf("K-KP")); Assert.Equal("A3", now.FitFor("K-B")); Assert.False(now.Fit!.ContainsKey("K-KP"));
    }
}
