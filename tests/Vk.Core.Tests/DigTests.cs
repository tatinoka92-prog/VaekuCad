using Vk.Core.Details;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Moduli "Gërmimi": llogaritja kundrejt vlerave me dorë, kontura nga radieri, redaktori dhe fletët K-GR.</summary>
public class DigTests
{
    static readonly Urim R = Urim.Default;
    static double Rad(double d) => d * Math.PI / 180;
    static readonly DigSoil Sand = new("s", 18, 30, 0, 30000, 0, 100);
    static List<(double, double, DigSoil)> Soil => new() { (0, 1000, Sand) };

    /// <summary>Ndërtesa e planeve me radier drejtkëndësh: gropa me katër anë (me L-në nën muret e rampës do të kishte gjashtë).</summary>
    static VkProject Plans()
    {
        var p = Demo.Plans(); var f = p.Elements.Single(e => e.Id == "F1"); double z = f.Outline[0].Z; f.Outline = new() { new(-1200, -1200, z), new(30600, -1200, z), new(30600, 16700, z), new(-1200, 16700, z) }; return p;
    }

    static Dig Pit(double h = 3700, double? water = null, string soil = "argjilë e ngurtë")
    {
        var g = Dig.AroundRaft(Plans(), R)!; g.Id = "g1"; g.Bottom = g.Ground - h; g.Water = water is { } w ? g.Ground - w : null; g.Soil = new() { new DigLayer { Soil = soil } }; return g.Tidy();
    }
    static void Near(double a, double b) => Assert.InRange(b, a - 2e4, a + 2e4);
    static PlanEditor Ed(string level = "")
    {
        var p = Plans(); var s = new PlanSession(p, new PlanFile(), null, R); var ed = new PlanEditor(s, s.Live.Levels.OrderBy(l => l.Elev).First(l => level.Length == 0 || l.Name == level)) { SnapOn = false, TrackOn = false }; return ed;
    }

    // ================================================================= llogaritja

    [Fact]
    public void Earth_pressure_matches_the_tables()
    {
        Assert.Equal(0.333, DigWall.Ka(Rad(30), 0), 3); Assert.Equal(3.0, DigWall.Kp(Rad(30), 0), 2);
        Assert.Equal(0.279, DigWall.Ka(Rad(30), Rad(20)), 2); Assert.InRange(DigWall.Kp(Rad(30), Rad(20)), 4.3, 5.3);
    }

    [Fact]
    public void Embedment_matches_the_hand_calculation()
    {
        // konsol 4 m në rërë φ 30°: (h + d)³·Ka = d³·Kp → d = 3.70, ×1.2 = 4.44 m
        Assert.InRange(new DigWall { Soil = Soil, L = 9, H = 4, EI = 1e6, Delta = 0 }.Need(), 4.35, 4.75);
        // i mbajtur te maja: momentet rreth mbështetjes, d = 1.60 m
        Assert.InRange(new DigWall { Soil = Soil, L = 6, H = 4, EI = 1e6, Delta = 0, Props = new[] { new DigProp(0, 1e6, 0) } }.Need(), 1.55, 1.85);
    }

    [Fact]
    public void Wall_moment_and_equilibrium()
    {
        var w = new DigWall { Soil = Soil, L = 12, H = 4, EI = 1e6, Delta = 0 }.Run(); var st = w.Stages[^1]; Assert.True(w.Stable);
        // te fundi i gropës M = Ka·γ·h³/6 = 64 kNm/m; më poshtë kufiri plastik 144
        Assert.InRange(Math.Abs(st.M[Array.FindIndex(w.Z, z => z >= 4)]), 62, 68); Assert.InRange(w.MaxM, 135, 165);
        var a = new DigWall { Soil = Soil, L = 6.5, H = 4, EI = 1e5, Delta = 0, Props = new[] { new DigProp(1, 20000, 0) } }.Run(); var s = a.Stages[^1]; double dz = a.Z[1], sum = 0;
        for (int i = 0; i < a.Z.Length; i++) sum += (s.Out[i] - s.In[i]) * (i == 0 || i == a.Z.Length - 1 ? dz / 2 : dz);
        Assert.Equal(sum, s.R.Sum(), 0);
    }

    [Fact]
    public void Water_can_lift_the_bottom()
    {
        double Up(double l) => new DigWall { Soil = Soil, L = l, H = 5, EI = 1e6, WaterOut = 1, WaterIn = 5.5 }.Heave();
        Assert.Equal(3.0, Up(10), 1); Assert.True(Up(7) < Up(10));
    }

    // ================================================================= mënyrat

    [Fact]
    public void Secant_piles_bite_and_alternate()
    {
        var g = Pit(5500, 3000); for (int i = 0; i < 4; i++) { g.Sides[i].Kind = DigKind.Secant; g.Sides[i] = DigDesign.Fit(Plans(), g, i, g.Sides[i], R); }
        var d = DigDesign.Run(Plans(), g, R); var q = d.Parts[0]; Assert.True(d.Ok, string.Join("; ", d.Parts.SelectMany(p => p.Checks).Where(c => c.Ok == false).Select(c => $"{c.Name} {c.Value} {c.Limit}")));
        // një me armim, një pa; hapi më i vogël se diametri, edhe në fund mbeten të kafshuara (0.5 % larg vertikales secila)
        Assert.True(q.Step <= 0.85 * q.D); Assert.True(q.D - q.Step - 2 * 0.005 * q.Wall * 1000 > 0);
        for (int i = 1; i < q.Piles.Count; i++) Assert.NotEqual(q.Piles[i - 1].Steel, q.Piles[i].Steel);
        // ato pa armim shpohen para fqinjëve me armim
        for (int i = 1; i + 1 < q.Piles.Count; i++) if (q.Piles[i].Steel) { Assert.True(q.Piles[i].Order > q.Piles[i - 1].Order); Assert.True(q.Piles[i].Order > q.Piles[i + 1].Order); }
        Assert.Contains(d.Qty, x => x.Name == "Pilota me armim" && x.Value > 0); Assert.Contains(d.Qty, x => x.Name == "Pilota pa armim" && x.Value > 0);
    }

    [Theory]
    [InlineData(DigKind.Slope)] [InlineData(DigKind.Berms)] [InlineData(DigKind.Berlin)] [InlineData(DigKind.Secant)] [InlineData(DigKind.Tangent)] [InlineData(DigKind.Spaced)] [InlineData(DigKind.TwoRows)]
    [InlineData(DigKind.Diaphragm)] [InlineData(DigKind.SheetPile)] [InlineData(DigKind.Micropiles)] [InlineData(DigKind.Jet)] [InlineData(DigKind.Nails)] [InlineData(DigKind.Panels)]
    public void Every_method_solves_a_shallow_dry_pit(DigKind k)
    {
        var p = Plans(); var g = Pit(); g.Sides[0].Kind = k; g.Sides[0] = DigDesign.Fit(p, g, 0, g.Sides[0], R); var q = DigDesign.Run(p, g, R).Parts[0];
        Assert.True(q.Ok, string.Join("; ", q.Checks.Where(c => c.Ok == false).Select(c => $"{c.Name} {c.Value} {c.Limit}"))); Assert.NotEmpty(q.Label); Assert.NotEmpty(q.Phases); Assert.NotEmpty(q.Qty);
        if (g.Sides[0].Embedded) Assert.True(q.Embed >= q.Need - 0.01);
    }

    [Fact]
    public void Leaking_walls_fail_under_water_and_the_program_says_why()
    {
        var p = Plans(); var g = Pit(6000, 2000, "rërë mesatare"); foreach (var k in new[] { DigKind.Berlin, DigKind.Tangent, DigKind.Spaced, DigKind.Slope })
        { g.Sides[0].Kind = k; Assert.Contains(DigDesign.Part(p, g, 0, R).Checks, c => c.Name.StartsWith("Uji") && c.Ok != true); Assert.False(DigDesign.Suggest(g, 0).First(x => x.Kind == k).Ok); }
        Assert.True(DigDesign.Suggest(g, 0)[0].Kind is DigKind.Secant or DigKind.SheetPile);
        g.Sides[0].Near = 1000; g.Sides[0].NearFloors = 5; Assert.Equal(DigKind.Secant, DigDesign.Suggest(g, 0)[0].Kind);
    }

    [Fact]
    public void Deeper_pit_needs_a_longer_wall_and_anchors()
    {
        var p = Plans(); double last = 0; foreach (double h in new[] { 3000.0, 5500, 8000 }) { var g = Pit(h); g.Sides[0] = DigDesign.Fit(p, g, 0, g.Sides[0], R); var q = DigDesign.Part(p, g, 0, R); Assert.True(q.Wall > last); last = q.Wall; if (h > 5000) Assert.NotEmpty(q.Ties); }
        // konsol i kërkuar me dorë: mbetet pa ankera edhe kur nuk kalon
        var c = Pit(8000); c.Sides[0].Held = DigHold.None; Assert.Equal(DigHold.None, DigDesign.Fit(p, c, 0, c.Sides[0], R).Hold);
    }

    // ================================================================= kontura

    /// <summary>Kokat e pilotave dalin pak nga rreshti: gërmimi hapet drejt, jo me anë të thyera; objekti në L mbetet me formën e vet.</summary>
    [Fact]
    public void Pit_around_separate_footings_has_straight_sides()
    {
        VkProject P(params (double X, double Y, double W)[] pads)
        {
            var p = new VkProject(); p.Levels.Add(new Level { Name = "THEMELI", Elev = -3000 }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); int i = 0;
            foreach (var (x, y, w) in pads) p.Elements.Add(new Element { Id = $"f{i++}", Cat = Cat.Foundation, Type = "THEMEL", B = 800, Outline = new() { new(x - w, y - 450, -3000), new(x + w, y - 450, -3000), new(x + w, y + 450, -3000), new(x - w, y + 450, -3000) } });
            return p;
        }
        var g = Dig.AroundRaft(P((0, 0, 450), (0, 5500, 1350), (0, 11000, 1350), (0, 16500, 450), (12000, 0, 450), (12000, 16500, 450)), R)!; Assert.Equal(4, g.P.Count);
        Assert.Equal(-1350 - R.DigSpace, g.P.Min(q => q.X), 0); Assert.Equal(12450 + R.DigSpace, g.P.Max(q => q.X), 0);
        // një cep i prerë i madh nuk mbushet: drejtkëndëshi do të gërmonte shumë më tepër
        var cut = Dig.AroundRaft(P((0, 0, 450), (20000, 0, 450), (20000, 6000, 450), (6000, 18000, 450), (0, 18000, 450)), R)!; Assert.True(cut.P.Count > 4); Assert.True(Math.Abs(Geo.Area(cut.P)) < 0.9 * 23300 * 21300);
    }

    [Fact]
    public void Pit_goes_around_the_raft_with_working_space()
    {
        var p = Plans(); var g = Dig.AroundRaft(p, R)!; Assert.True(Geo.Area(g.P) > 0); Assert.Equal(4, g.P.Count); Assert.InRange(g.Room(p)!.Value, R.DigSpace - 2, R.DigSpace + 2);
        double low = Dig.Base(p).Min(e => e.Outline[0].Z - e.B); Assert.Equal(low - R.DigLean, g.Bottom, 0); Assert.Equal("", g.Error);
        Assert.Null(Dig.AroundRaft(new VkProject(), R));
        // radieri L: gropa ndjek edhe krahun e rampës, me të njëjtën hapësirë pune
        var l = Demo.Plans(); var h = Dig.AroundRaft(l, R)!; Assert.Equal(6, h.P.Count); Assert.InRange(h.Room(l)!.Value, R.DigSpace - 2, R.DigSpace + 2); Assert.Equal("", h.Error);
    }

    [Fact]
    public void Edge_moves_parallel_and_keeps_every_protection()
    {
        var g = Pit(); for (int i = 0; i < 4; i++) g.Sides[i].Kind = (DigKind)i; double a = g.Area, l = (g.Edge(1).B - g.Edge(1).A).Len; g.MoveEdge(1, 2000); g.Tidy();
        Near(a + l * 2000, g.Area); for (int i = 0; i < 4; i++) Assert.Equal((DigKind)i, g.Sides[i].Kind);
        // brinjë e pjerrët: fqinjët zgjaten në drejtimin e vet
        var s = new Dig { P = new() { new(0, 0), new(10000, 0), new(12000, 8000), new(0, 8000) } }; s.Tidy(); s.MoveEdge(1, 1000); Assert.Equal(0, s.P[1].Y, 0); Assert.Equal(8000, s.P[2].Y, 0); Assert.Equal(1000, Geo.DistToSeg(new P2(11000, 4000), s.P[1], s.P[2]), 0);
        // kontura e re merr mbrojtjen e anës më të afërt
        g.Reshape(new List<P2> { g.P[0], g.P[1], g.P[2], (g.P[2] + g.P[3]) / 2, g.P[3] }); Assert.Equal(new[] { 0, 1, 2, 2, 3 }, g.Sides.Select(x => (int)x.Kind));
    }

    // ================================================================= redaktori

    [Fact]
    public void Drawing_picking_and_undo()
    {
        var ed = Ed(); int n = 0; ed.DigsChanged += () => n++; ed.SetTool(PlanTool.Dig); ed.Click(new P2(5000, 5000), 100); Assert.Single(ed.Digs); Assert.NotNull(ed.OneDig); Assert.Equal("GROPA 1", ed.OneDig!.Name); Assert.True(n > 0);
        Assert.Equal(PlanTool.Select, ed.Tool); Assert.Equal(0, ed.S.File.Ops.Count);
        // kliko anën 1: zgjidhet; përsëri: gjithë gropa; Shift: dy anë
        var d = ed.OneDig!; P2 M(int i) => (d.Edge(i).A * 0.7 + d.Edge(i).B * 0.3) + d.Out(i) * 200; ed.Key("Escape"); Assert.Null(ed.OneDig);
        ed.Click(M(0), 100); Assert.Equal(new[] { 0 }, ed.SelSides); ed.Click(M(0), 100); Assert.Empty(ed.SelSides); Assert.NotNull(ed.OneDig); ed.Click(M(1), 100); ed.Click(M(2), 100, true); Assert.Equal(new[] { 1, 2 }, ed.SelSides); ed.Click(M(3), 100, false, true); Assert.Equal(new[] { 1, 2, 3 }, ed.SelSides); ed.Click(M(3), 100, false, true); Assert.Equal(new[] { 1, 2 }, ed.SelSides);
        Assert.True(ed.SetSide(DigKind.Berlin)); Assert.Equal(new[] { false, true, true, false }, ed.OneDig!.Sides.Select(s => s.Kind == DigKind.Berlin)); Assert.Contains("anët 2, 3", ed.Message);
        ed.Undo(); Assert.DoesNotContain(ed.OneDig!.Sides, s => s.Kind == DigKind.Berlin); ed.Undo(); Assert.Empty(ed.Digs); Assert.Null(ed.OneDig); ed.Redo(); Assert.Single(ed.Digs);
        ed.SelectDig("g1"); ed.Key("Delete"); Assert.Empty(ed.Digs); ed.Undo(); Assert.Single(ed.Digs);
    }

    [Fact]
    public void Grips_move_an_edge_by_the_typed_distance()
    {
        var ed = Ed(); ed.AddDig(); var d = ed.OneDig!; var g = PlanEditor.GripsOf(d).First(x => x.Kind == "^brinja" && x.Index == 1); double w = d.Area;
        ed.Click(g.At, 50); Assert.True(ed.DigEdge); ed.Move(g.At + d.Out(1) * 300 + d.Out(1).Perp * 900, 50); Assert.NotEmpty(ed.GhostPoly); foreach (char c in "150") ed.Type(c); ed.Key("Enter");
        Near(w + (d.Edge(1).B - d.Edge(1).A).Len * 1500, ed.OneDig!.Area); Assert.False(ed.OneDig.FromRaft); Assert.Equal(PlanTool.Select, ed.Tool); Assert.False(ed.Busy);
        // sipas radierit përsëri
        Assert.True(ed.DigToRaft()); Near(w, ed.OneDig!.Area); Assert.True(ed.OneDig.FromRaft);
        // kulmi dhe qendra; konturë që pret vetveten nuk pranohet
        var k = PlanEditor.GripsOf(ed.OneDig)[0]; ed.Click(k.At, 50); ed.Click(k.At + new P2(-1000, -500), 50); Assert.True(ed.OneDig!.Area > w);
        ed.Nudge(1, 0, true); var p0 = ed.OneDig!.P[0]; ed.Start(PlanTool.Move); ed.Click(ed.Base!.Value + new P2(0, 2000), 50); Assert.Equal(2000, ed.OneDig!.P[0].Y - p0.Y, 0);
        double a = ed.OneDig.Area; var v = PlanEditor.GripsOf(ed.OneDig).First(x => x.Kind == "^kulmi" && x.Index == 0); ed.Click(v.At, 50); ed.Click(ed.OneDig.P[2] + new P2(9000, 9000), 50); Assert.Equal(a, ed.OneDig!.Area, 0); Assert.Contains("pret", ed.Message);
    }

    [Fact]
    public void Drawn_pit_and_automatic_sizes_follow_the_depth()
    {
        var ed = Ed(); ed.SetTool(PlanTool.Dig); ed.DigForm = DigForm.Rect; ed.Click(new P2(-2000, -2000), 50); ed.Move(new P2(8000, 6000), 50); foreach (char c in "2000") ed.Type(c); ed.Key("Tab"); foreach (char c in "1500") ed.Type(c); ed.Key("Enter");
        Assert.Equal(300, ed.OneDig!.Area / 1e6, 0);
        ed.EditDig(d => { d.Bottom = d.Ground - 3000; foreach (var s in d.Sides) s.Kind = DigKind.Secant; }, "3 m"); double w3 = DigDesign.Of(ed.S.Live, ed.OneDig!, R).Parts[0].Wall;
        ed.EditDig(d => d.Bottom = d.Ground - 6000, "6 m"); var six = DigDesign.Of(ed.S.Live, ed.OneDig!, R); Assert.True(six.Ok); Assert.True(six.Parts[0].Wall > w3 + 2);
        // me dorë: mbetet, kontrolli tregon
        ed.SelectDig("g1", 0); ed.EditSides(s => s.Len = 7000, "L 700", own: true); ed.EditDig(d => d.Bottom = d.Ground - 6500, "6.5 m"); Assert.False(ed.OneDig!.Sides[0].Auto); Assert.Equal(7000, ed.OneDig.Sides[0].Len); Assert.False(DigDesign.Of(ed.S.Live, ed.OneDig, R).Parts[0].Ok);
        Assert.True(ed.SolveSides(false)); Assert.True(DigDesign.Of(ed.S.Live, ed.OneDig!, R).Parts[0].Ok);
        // polilinja: Enter e mbyll; Backspace heq kulmin
        ed.SetTool(PlanTool.Dig); ed.DigForm = DigForm.Poly; foreach (var q in new[] { new P2(40000, 0), new P2(50000, 0), new P2(52000, 9000), new P2(55000, 9000) }) ed.Click(q, 50); ed.Key("Back"); ed.Click(new P2(40000, 9000), 50); ed.Key("Enter"); Assert.Equal(2, ed.S.Notes.Digs.Count); Assert.Equal("g2", ed.OneDig!.Id); Assert.Equal(4, ed.OneDig.P.Count);
        // gropa është poshtë: katet lart nuk e tregojnë
        ed.Open(ed.S.Live.Levels.OrderBy(l => l.Elev).Last()); Assert.Empty(ed.Digs);
    }

    [Fact]
    public void Notes_keep_the_pit()
    {
        var ed = Ed(); ed.AddDig(); ed.SelectDig("g1", 1); ed.EditSides(s => { s.Near = 2000; s.NearFloors = 4; }, "fqinji"); var n = ed.S.Notes;
        string js = System.Text.Json.JsonSerializer.Serialize(n, VkJson.Options); var b = System.Text.Json.JsonSerializer.Deserialize<PlanNotes>(js, VkJson.Options)!;
        Assert.Equal(js, System.Text.Json.JsonSerializer.Serialize(b, VkJson.Options)); Assert.Equal(2000, b.Digs[0].Sides[1].Near); Assert.False(b.Empty); Assert.Equal(n.Digs[0].P, b.Digs[0].P);
        Assert.DoesNotContain("pits", System.Text.Json.JsonSerializer.Serialize(new PlanNotes(), VkJson.Options));
        var c = n.Clone(); c.Digs[0].Bottom -= 1000; Assert.NotEqual(c.Digs[0].Bottom, n.Digs[0].Bottom);
    }

    [Theory]
    [InlineData(600)] [InlineData(800)] [InlineData(1000)] [InlineData(1200)]
    public void Pile_bars_stay_within_20_cm_of_each_other(double dia)
    {
        // EC2 9.8.5(3): ≥ 6 shufra, largësia e lirë ≤ 200 mm në perimetër; As ≥ tab. 9.6N
        var p = Plans(); var g = Dig.AroundRaft(p, R)!.Tidy(); foreach (var s in g.Sides) { s.Kind = DigKind.Secant; s.Auto = false; s.D = dia; s.Step = 0.8 * dia; s.Len = 9000; }
        var q = DigDesign.Run(p, g, R).Parts[0]; double rad = dia / 2 - R.PileCover - (dia <= 600 ? 8 : dia <= 1000 ? 10 : 12) - q.Dia / 2, free = 2 * Math.PI * rad / q.Bars - q.Dia;
        Assert.True(q.Bars >= 6 && free is >= 79 and <= 201, $"{q.Steel}: {free:0} mm"); Assert.True(q.Bars * Urim.Area(q.Dia) >= PileDesign.AsMinPile(dia) - 1, q.Steel);
        g.Sides[0].Bars = "6Ø28"; if (dia >= 1000) Assert.Contains(DigDesign.Run(p, g, R).Parts[0].Checks, c => c.Name == "Mes shufrave" && c.Ok == false);
    }

    [Fact]
    public void Claude_makes_changes_and_removes_a_pit()
    {
        var p = Plans(); var s = new PlanSession(p, new PlanFile(), null, R); string low = s.Live.Levels.OrderBy(l => l.Elev).First().Name;
        (bool Ok, string Text) Go(string js) => PlanScript.Run(s, (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(js)!, low);
        var a = Go("""[{"do":"dig","depth":550,"water":300,"soil":[{"name":"mbushje","t":150},{"name":"argjilë e ngurtë","phi":26,"e":25}],"sides":[{"side":0,"kind":"secant"},{"side":2,"near":150,"floors":5}]}]"""); Assert.True(a.Ok, a.Text);
        var d = Assert.Single(s.Notes.Digs); Assert.Equal(5500, d.H, 0); Assert.Equal(d.Ground - 3000, d.Water!.Value, 0); Assert.All(d.Sides, x => Assert.Equal(DigKind.Secant, x.Kind)); Assert.True(d.Sides[1].HasNear); Assert.Equal(26, d.Soil[1].Values.Phi); Assert.Contains("ana 4", a.Text); Assert.Contains("| kalon |", a.Text);
        var b = Go("""[{"do":"dig","id":"g1","sides":[{"side":1,"kind":"berlin"},{"side":3,"d":80,"step":60,"len":1200}]}]"""); Assert.True(b.Ok, b.Text); d = s.Notes.Digs[0]; Assert.Equal(DigKind.Berlin, d.Sides[0].Kind); Assert.Equal((800, 600, 12000, false), (d.Sides[2].D, d.Sides[2].Step, d.Sides[2].Len, d.Sides[2].Auto)); Assert.Contains("lëshon", b.Text);
        Assert.Contains("GROPA 1", PlanScript.List(s, low).Text);
        // një gabim: asnjë nga hapat nuk mbetet
        foreach (var bad in new[] { """[{"do":"dig","id":"g1","depth":900},{"do":"dig","id":"g7"}]""", """[{"do":"dig","id":"g1","sides":[{"side":9,"kind":"jet"}]}]""", """[{"do":"dig","id":"g1","sides":[{"side":1,"kind":"murale"}]}]""", """[{"do":"dig","soil":[{"name":"baltë"}]}]""" }) { var x = Go(bad); Assert.False(x.Ok, x.Text); Assert.Equal(5500, Assert.Single(s.Notes.Digs).H, 0); Assert.Equal(DigKind.Berlin, s.Notes.Digs[0].Sides[0].Kind); }
        Assert.True(Go("""[{"do":"dig","points":[[0,0],[1000,0],[1000,800],[0,800]],"by_base":true,"space":100,"depth":300}]""").Ok); Assert.Equal(120, s.Notes.Digs[1].Area / 1e6, 0);
        Assert.True(Go("""[{"do":"delete_dig","id":"g1"},{"do":"delete_dig","id":"g2"}]""").Ok); Assert.Empty(s.Notes.Digs);
    }

    // ================================================================= fletët

    [Theory]
    [InlineData("Secant,Berlin,Slope,Diaphragm", 5500, 3000, "")] [InlineData("Tangent,Spaced,Nails,SheetPile", 4500, 0, "")] [InlineData("Micropiles,Jet,Panels,TwoRows", 3700, 0, "")]
    [InlineData("Secant,Diaphragm,Berms,SheetPile", 8000, 0, "Struts,Slabs")]
    public void Sheets_show_plan_and_sections_without_clashes(string kinds, double h, double water, string holds)
    {
        var p = Plans(); var g = Pit(h, water > 0 ? water : null, "argjilë mesatare"); g.Soil.Insert(0, new DigLayer { Soil = "mbushje", T = 1500 }); var ks = kinds.Split(',').Select(Enum.Parse<DigKind>).ToArray(); var hs = holds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<DigHold>).ToArray();
        for (int i = 0; i < 4; i++) { g.Sides[i].Kind = ks[i]; if (i < hs.Length) g.Sides[i].Held = hs[i]; if (i == 0) { g.Sides[i].Near = 2000; g.Sides[i].NearFloors = 4; } g.Sides[i] = DigDesign.Fit(p, g, i, g.Sides[i], R); }
        var n = new PlanNotes(); n.Digs.Add(g); var log = new List<string>(); var l = Pipeline.DigSheets(p, R, log, 1, new SheetOptions { Plan = n });
        Assert.True(l.Count >= 6); Assert.Equal(5, l.Count(s => s.Page is null)); Assert.Equal(DetailPage.Dig, l[5].Page); Assert.Equal("K-GR-06", l[5].Code); Assert.Equal("K-GR-01", l[0].Code); Assert.Contains("PLANI I GËRMIMIT", l[0].Title); Assert.Single(log); Assert.All(l.Skip(1).Take(4), s => Assert.StartsWith("PRERJA", s.Title));
        var bad = l.SelectMany(s => SheetClashTests.Clashes(s.Content).Concat(SheetClashTests.Misread(s.Content)).Select(c => $"{s.Code} {s.Title}: {c}")).ToList(); Assert.True(bad.Count == 0, string.Join("\n", bad.Take(25)));
        foreach (var s in l) { var e = s.Content.Extents; var a = s.Format.Area; Assert.True(e.W <= a.W + 0.5 && e.H <= a.H + 0.5, $"{s.Code}: {e.W:0}×{e.H:0} në {a.W:0}×{a.H:0}"); }
        Assert.Empty(Pipeline.DigSheets(p, R, log)); Assert.Contains(SheetKinds.Digs, SheetKinds.Of(Components.Plan));
    }

    // ================================================================= detajet e mbrojtjes (Urimi: "flet per germimin dhe detajet e saj")

    static (VkProject P, SheetOptions O, Dig G) Sheeted(DigKind k, double h = 5500, DigHold? hold = null)
    {
        var p = Plans(); var g = Pit(h); for (int i = 0; i < g.Sides.Count; i++) { g.Sides[i].Kind = k; if (hold is { } x) g.Sides[i].Held = x; g.Sides[i] = DigDesign.Fit(p, g, i, g.Sides[i], R); } var n = new PlanNotes(); n.Digs.Add(g); return (p, new SheetOptions { Plan = n }, g);
    }
    static List<Sheet> Gr(VkProject p, SheetOptions o) => Pipeline.DigSheets(p, R, new(), 1, o);
    static List<string> Ids(SheetOptions o) { var c = o.Copy(); c.Plan = o.Plan; c.Settle(); return c.Details.Where(d => d.Sheet == DetailPage.Dig).Select(d => d.Detail).ToList(); }
    static string Text(Sheet s) => string.Join(" ", s.Content.Items.OfType<Text>().Select(t => t.S));

    [Theory]
    [InlineData(DigKind.Secant, DigHold.Anchors, "G-01,G-03,G-06,G-08")] [InlineData(DigKind.Spaced, DigHold.Struts, "G-01,G-04,G-11")] [InlineData(DigKind.Berlin, DigHold.Anchors, "G-09")] [InlineData(DigKind.SheetPile, DigHold.Anchors, "G-09")]
    [InlineData(DigKind.Nails, null, "G-10")] [InlineData(DigKind.Slope, null, "G-07")] [InlineData(DigKind.Berms, null, "G-07")] [InlineData(DigKind.Micropiles, null, "G-01")] [InlineData(DigKind.Diaphragm, DigHold.Struts, "G-01,G-04")]
    public void Detail_sheet_follows_the_protection(DigKind k, DigHold? hold, string want)
    {
        var (p, o, _) = Sheeted(k, k == DigKind.Slope ? 3000 : 5500, hold); var ids = Ids(o); foreach (var w in want.Split(',')) Assert.Contains(w, ids); Assert.Contains("G-05", ids); Assert.Contains("F-07", ids); if (!want.Contains("G-01")) Assert.DoesNotContain("G-01", ids);
        var s = Assert.Single(Gr(p, o), x => x.Page is not null); Assert.Equal(DetailSheet.DigTitle, s.Title); Assert.Empty(s.Warnings); Assert.Equal(ids.Count, s.Content.BlockBoxes().Count); Assert.Contains("GROPA 1", s.Owners);
        var bad = SheetClashTests.Clashes(s.Content).ToList(); Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10))); Assert.Empty(o.Details); Assert.Empty(o.Pages);      // ndërtimi nuk prek zgjedhjet
    }

    [Fact]
    public void Details_take_the_sizes_of_the_design()
    {
        var (p, o, g) = Sheeted(DigKind.Secant, 5500, DigHold.Anchors); var q = DigDesign.Of(p, g, R).Parts[0]; var src = DetailSources.For(p, R, o); var it = src.Items("gropë"); Assert.NotEmpty(it); Assert.StartsWith("GROPA 1", it[0].Mark);
        var v = src.Values("gropë", it[0].Mark)!; Assert.Equal(q.D + 300, v["gb"]); Assert.Equal(q.Ties[0].Tilt, v["ga"]); Assert.Equal(q.Ties[0].Strands, v["gf"]); Assert.Equal(q.D, src.Values("pilotë", src.Default("pilotë", DetailCatalog.Find("G-01")!, Array.Empty<string>())!)!["pd"]);
        var s = Gr(p, o).Single(x => x.Page is not null); Assert.Contains($"Ø{q.D / 10:0}", Text(s));
        // skarpata: këndi dhe hapësira e punës vijnë nga gropa
        var (p2, o2, g2) = Sheeted(DigKind.Slope, 3000); var t = DetailSources.For(p2, R, o2); var w = t.Values("gropë", t.Items("gropë")[0].Mark)!; Assert.Equal(3000, w["gz"]); Assert.Equal(g2.Space, w["gw"]);
    }

    [Fact]
    public void Removed_and_edited_details_stay_as_the_user_left_them()
    {
        var (p, o, g) = Sheeted(DigKind.Secant, 5500, DigHold.Anchors); var s = Gr(p, o).Single(x => x.Page is not null); var was = o.Snapshot(s); int n = s.Content.BlockBoxes().Count; string At(string id) => PlacedDetail.Block + PlacedDetail.AutoId(id);
        o.HideBuilt(s, At("G-08")); Assert.DoesNotContain("G-08", Ids(o)); var s2 = Gr(p, o).Single(x => x.Page is not null); Assert.Equal(n - 1, s2.Content.BlockBoxes().Count); Assert.DoesNotContain(At("G-08"), s2.Content.BlockBoxes().Keys);
        o.Restore(was); Assert.Contains("G-08", Ids(o)); Assert.Equal(n, Gr(p, o).Single(x => x.Page is not null).Content.BlockBoxes().Count);
        // me përmasë të shkruar rri edhe kur mbrojtja bëhet skarpatë; të tjerat ndërrohen vetë
        o.Settle(); o.Details.Single(d => d.Detail == "G-01").Values = new() { ["gh"] = 900 }; foreach (var x in g.Sides) { x.Kind = DigKind.Slope; x.Held = DigHold.None; } var l = Ids(o); Assert.Contains("G-01", l); Assert.Contains("G-07", l); Assert.DoesNotContain("G-03", l); Assert.DoesNotContain("G-06", l);
        // pa gropë nuk ka fletë; e fikur nuk del
        o.DropPage(DetailPage.Dig); Assert.DoesNotContain(Gr(p, o), x => x.Page is not null); o.Plan!.Digs.Clear(); Assert.Empty(Gr(p, o));
    }

    [Fact]
    public void An_untouched_detail_page_is_not_written_to_the_file()
    {
        // një detaj lëvizet dhe kthehet me Ctrl+Z: te skedari nuk mbetet asgjë, që programi të mos pyesë "ta ruaj?" pa pasur ndryshime
        var (p, o, _) = Sheeted(DigKind.Secant, 5500, DigHold.Anchors); static string Json(SheetOptions x) => System.Text.Json.JsonSerializer.Serialize(x, VkJson.Options); string start = Json(o); var s = Gr(p, o).Single(x => x.Page is not null);
        o.Settle(); var was = o.Snapshot(s); Assert.NotEqual(start, Json(o)); Assert.Equal(start, Json(o.Stored())); string k = s.Content.BlockBoxes().Keys.First();
        o.MoveDetails(s, new Dictionary<string, P2> { [k] = new(20, 5) }); Assert.Same(o, o.Stored()); o.Restore(was); Assert.Equal(start, Json(o.Stored())); Assert.NotEmpty(o.Details);
        // pa gropën e ruajtur te plani, dhe kur përdoruesi e ka fikur faqen
        var plan = o.Plan; o.Plan = null; Assert.Empty(o.Stored().Details); o.Plan = plan; o.DropPage(DetailPage.Dig); Assert.Same(o, o.Stored());
    }

    [Fact]
    public void Detail_sheets_alone_carry_the_same_numbers_and_the_chosen_format()
    {
        var (p, o, _) = Sheeted(DigKind.Secant, 5500, DigHold.Anchors); int before = -1; var a = Gr(p, o).Where(x => x.Page is not null).ToList(); var b = Pipeline.DigDetailSheets(p, R, o, ref before); Assert.Equal(2, before); Assert.Equal(a.Select(x => x.Code), b.Select(x => x.Code)); Assert.Equal(a[0].Format.Name, b[0].Format.Name);
        o.SetFit("K-GR", "A3"); var l = Gr(p, o); Assert.All(l.Where(x => x.Page is not null), x => Assert.StartsWith("A3", x.Format.Name)); Assert.True(l.Count(x => x.Page is not null) >= 2); Assert.Equal(l.Count, l.Select(x => x.Code).Distinct().Count());
        before = -1; Assert.Equal(l.Where(x => x.Page is not null).Select(x => x.Code), Pipeline.DigDetailSheets(p, R, o, ref before).Select(x => x.Code)); Assert.Empty(Pipeline.DetailSheets(p, R, new(), 1, o)); Assert.DoesNotContain(SheetKinds.All, k => k == SheetKinds.Details && k.In(p, o));
    }

    [Fact]
    public void Setting_out_is_only_for_the_base()
    {
        var p = Plans(); Pipeline.Detail(p, R, new List<string>()); var l = Pipeline.SettingOutSheets(p, R, new List<string>(), 1, new SheetOptions()); Assert.NotEmpty(l); Assert.Equal("PIKETIMI 1", l[0].Key); Assert.Contains("PIKETIMI", l[0].Title); Assert.Contains("(THEMELI)", l[0].Title); Assert.Single(l, s => s.Title.StartsWith("PLANI I PIKETIMIT", StringComparison.Ordinal));
    }
}
