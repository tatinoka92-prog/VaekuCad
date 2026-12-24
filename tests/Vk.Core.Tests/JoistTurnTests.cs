using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Komanda "Këndi i travetave" dhe brinjët e paneleve me forma të lira: konsolat e cepave, rripat e ngushtë, fqinjët.</summary>
public class JoistTurnTests
{
    static readonly Urim R = new();

    static VkProject Base(int storeys, params double[] xs)
    {
        var p = new VkProject { Source = "test" };
        for (int i = 0; i <= storeys; i++) p.Levels.Add(new Level { Name = i == 0 ? "PERDHE" : $"KATI {i}", Elev = i * 3000 });
        int g = 0; foreach (var x in xs) p.Grids.Add(new Grid { Name = (++g).ToString(), A = new P2(x, -1000), B = new P2(x, 7000) });
        g = 0; foreach (var y in new[] { 0.0, 6000 }) p.Grids.Add(new Grid { Name = ((char)('A' + g++)).ToString(), A = new P2(-1000, y), B = new P2(xs[^1] + 1000, y) });
        p.Grids.Add(new Grid { Name = "D", A = new P2(-2000, -4000), B = new P2(-2000 + 8000 * Math.Cos(0.35), -4000 + 8000 * Math.Sin(0.35)) });   // aks i pjerrët 20.05°
        return p;
    }

    static void Slab(VkProject p, string id, double z, params (double X, double Y)[] o) =>
        p.Elements.Add(new Element { Id = id, Cat = Cat.Slab, Type = "TRAVETA 30", B = 300, Outline = o.Select(q => new P3(q.X, q.Y, z)).ToList() });
    static void Beam(VkProject p, string id, double z, double x0, double y0, double x1, double y1) =>
        p.Elements.Add(new Element { Id = id, Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(x0, y0, z), P2 = new P3(x1, y1, z) });
    static void Col(VkProject p, string id, double z, double x, double y) =>
        p.Elements.Add(new Element { Id = id, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, z - 3000), P2 = new P3(x, y, z) });

    /// <summary>Dy kate; në çdo kat një soletë me traveta mbi dy panele 7×6 m, e ndarë nga trau te x = 7 m.</summary>
    static VkProject Two()
    {
        var p = Base(2, 0, 7000, 14000);
        for (int k = 1; k <= 2; k++)
        {
            double z = k * 3000;
            foreach (var x in new[] { 0.0, 7000, 14000 }) foreach (var y in new[] { 0.0, 6000 }) Col(p, $"C{k}-{x}-{y}", z, x, y);
            for (int i = 0; i < 2; i++) foreach (var y in new[] { 0.0, 6000 }) Beam(p, $"H{k}-{i}-{y}", z, i * 7000, y, (i + 1) * 7000, y);
            foreach (var x in new[] { 0.0, 7000, 14000 }) Beam(p, $"V{k}-{x}", z, x, 0, x, 6000);
            Slab(p, "S" + k, z, (0, 0), (14000, 0), (14000, 6000), (0, 6000));
        }
        return p;
    }

    static PlanEditor Ed(PlanSession s, string level = "KATI 1") => new(s, s.Live.Levels.First(l => l.Name == level));
    static List<JoistPanel> Panels(VkProject p) => JoistDesign.Run(p, R).SelectMany(f => f.Panels).OrderBy(x => x.C.X).ToList();
    static double Deg(P2 w) { double a = Math.Atan2(w.Y, w.X) * 180 / Math.PI; return (a % 90 + 90) % 90; }
    static void At(PlanEditor ed, double x, double y) { ed.SetTool(PlanTool.Select); ed.Click(new P2(x, y), 60); }

    [Fact]
    public void One_panel_turns_in_the_plan_the_design_the_detail_sheet_and_the_check()
    {
        var s = new PlanSession(Two(), new PlanFile(), null, R); var ed = Ed(s); ed.All = false;
        double ln0 = Panels(s.Live)[0].Dirs[0].Ln;
        At(ed, 3500, 3000); Assert.Equal("S1", ed.One?.Id);
        var st = ed.Joists(ed.One!)!; Assert.Equal((0, false, 2, 1), (st.Angle, st.Manual, st.Panels, st.Others));
        Assert.True(ed.SetJoistAngle(20), ed.Message);
        st = ed.Joists(ed.One!)!; Assert.Equal(20, st.Angle, 1); Assert.True(st.Manual);

        var fl = s.FloorOf(ed.Level)!;
        Assert.Equal(new[] { "KATI 1" }, fl.Levels.Select(l => l.Name));                 // kati nuk është më si ai sipër: del plan më vete
        // K-SP: blloqet e panelit të parë me 20°, të dytit drejt
        double Side(PLine b) { var q = b.Pts[1] - b.Pts[0]; return Deg(q); }
        var blocks = PlanSheet.View(s.Live, fl, 100, R).Items.OfType<PLine>().Where(x => x.Layer == Layers.PlanBlock).ToList();
        var left = blocks.Where(b => b.Pts.All(q => q.X < 70)).ToList(); var right = blocks.Where(b => b.Pts.All(q => q.X > 70)).ToList();
        Assert.True(left.Count > 40 && right.Count > 40, $"{left.Count}, {right.Count}");
        Assert.All(left, b => Assert.Equal(20, Side(b), 1)); Assert.All(right, b => Assert.Equal(0, Side(b), 1));

        // llogaritja: dritat e reja, i njëjti kënd; paneli tjetër dhe kati tjetër mbeten
        var jf = JoistDesign.Run(s.Live, R); var a = jf.Single(f => f.Fl.Levels[0].Name == "KATI 1").Panels.OrderBy(x => x.C.X).ToList();
        Assert.All(a[0].Dirs, d => Assert.Equal(20, Deg(d.W), 1)); Assert.All(a[1].Dirs, d => Assert.Equal(0, Deg(d.W), 1));
        Assert.True(Math.Abs(a[0].Dirs[0].Ln - ln0) > 100);
        Assert.All(jf.Single(f => f.Fl.Levels[0].Name == "KATI 2").Panels.SelectMany(x => x.Dirs), d => Assert.Equal(0, Deg(d.W), 1));
        // K-ST dhe kontrolli lexojnë të njëjtin panel
        var log = new List<string>(); var q = JsonSerializer.Deserialize<VkProject>(JsonSerializer.Serialize(s.Live, VkJson.Options), VkJson.Options)!;
        var chk = Checker.Run(q, R, Cat.Slab, new HashSet<string> { "S1" });
        Assert.Contains(chk.SelectMany(x => x.Lines), i => i.Name.StartsWith("Poshtë X (M+ = " + a[0].Dirs[0].MSpan.ToString("0.0")));
        int n = 0; var sheets = JoistSheet.All(s.Live, R, jf, () => $"K-ST-{++n:00}", log);
        Assert.True(sheets.Count > 0);
        Assert.Contains($"{ln0 / 10:0}", string.Join("|", sheets.SelectMany(x => x.Build(s.Live.Info).Items).OfType<Text>().Select(t => t.S)));
    }

    [Fact]
    public void Angle_by_axis_by_beam_by_two_points_and_automatic()
    {
        var p = Two(); Beam(p, "SK", 3000, 1000, -6000, 5000, -5000);       // tra i pjerrët 14.04° jashtë paneleve
        var s = new PlanSession(p, new PlanFile(), null, R); var ed = Ed(s); ed.All = false; ed.SnapOn = false;
        double Now() => ed.Joists(ed.One!)!.Angle;
        At(ed, 3500, 3000); ed.SetTool(PlanTool.JoistAxis); Assert.Equal("S1", ed.One?.Id);
        var u = new P2(Math.Cos(0.35), Math.Sin(0.35)); ed.Click(new P2(-2000, -4000) + u * 700 + u.Perp * 40, 60);
        Assert.Equal(20.05, Now(), 1); Assert.Equal(PlanTool.Select, ed.Tool); Assert.Contains("aksit D", s.File.Ops[^1].Text);
        ed.SetTool(PlanTool.JoistEdge); ed.Click(new P2(3000, -5500), 60);
        Assert.Equal(14.04, Now(), 1); Assert.Contains("traut", s.File.Ops[^1].Text);
        ed.SetTool(PlanTool.JoistLine); ed.Click(new P2(1000, 1000), 60); ed.Click(new P2(2000, 2000), 60);
        Assert.Equal(45, Now(), 1);
        // klikimi në bosh nuk ndryshon gjë dhe e thotë
        int n = s.File.Ops.Count; ed.SetTool(PlanTool.JoistAxis); ed.Click(new P2(3500, 2000), 60); Assert.Equal(n, s.File.Ops.Count); Assert.Contains("nuk ka aks", ed.Message);
        ed.SetTool(PlanTool.Select);
        Assert.True(ed.SetJoistAngle(null), ed.Message); Assert.Equal(0, Now(), 1); Assert.False(ed.Joists(ed.One!)!.Manual);
        Assert.Null(s.Live.Elements.Single(e => e.Id == "S1").Joist?.Turns);
        // zbrapsja e kthen 45°
        ed.Undo(); Assert.Equal(45, Now(), 1);
    }

    [Fact]
    public void Start_point_puts_the_corner_of_the_first_block()
    {
        var s = new PlanSession(Two(), new PlanFile(), null, R); var ed = Ed(s); ed.All = false;
        At(ed, 3500, 3000);
        Assert.True(ed.SetJoistStart(new P2(500, 400)), ed.Message);
        var fl = s.FloorOf(ed.Level)!; var pn = PlanSheet.PanelAreas(fl, fl.Supports, only: "S1").Select(x => x.P).OrderBy(x => x.Pole.X).First();
        var bl = PlanSheet.Blocks(pn, R, fl.Supports).List;
        Assert.Contains(bl, b => b.Any(q => (q - new P2(500, 400)).Len < 1));
        Assert.Equal(500, bl.SelectMany(b => b).Min(q => q.X), 0); Assert.Equal(400, bl.SelectMany(b => b).Min(q => q.Y), 0);
        Assert.False(ed.Joists(ed.One!)!.Manual); Assert.NotNull(ed.Joists(ed.One!)!.Start);
        Assert.True(ed.SetJoistStart(null)); Assert.Null(s.Live.Elements.Single(e => e.Id == "S1").Joist?.Turns);
    }

    [Fact]
    public void Turned_angle_survives_type_move_rotation_and_reload()
    {
        var src = Two(); var s = new PlanSession(src, new PlanFile(), null, R); var ed = Ed(s); ed.All = false;
        At(ed, 3500, 3000); ed.SetJoistAngle(20);
        Element S1() => s.Live.Elements.Single(e => e.Id == "S1");
        Assert.True(ed.SetSlab(SlabKind.JoistCross, 350, new JoistSpec { Fill = "tullë", Block = 400 }));
        Assert.Equal(20, S1().Joist!.Turns!.Single().Angle!.Value, 2); Assert.Equal(400, S1().Joist!.Block);
        var at = S1().Joist!.Turns!.Single().At!.Value;
        s.Do(new PlanOp { Kind = PlanKinds.Move, Ids = { "S1" }, Dx = 100, Dy = 50, Alone = true });
        Assert.True((S1().Joist!.Turns!.Single().At!.Value - at - new P2(100, 50)).Len < 0.5);
        s.Do(new PlanOp { Kind = PlanKinds.Rotate, Ids = { "S1" }, Angle = 10, Base = new P2(0, 0), Alone = true });
        Assert.Equal(30, S1().Joist!.Turns!.Single().Angle!.Value, 2);
        // burimi nuk preket; ndryshimet e ruajtura japin të njëjtin model
        Assert.Null(src.Elements.Single(e => e.Id == "S1").Joist);
        var file = JsonSerializer.Deserialize<PlanFile>(JsonSerializer.Serialize(s.File, VkJson.Options), VkJson.Options)!;
        var again = Two(); PlanEdit.ApplyAll(again, file);
        Assert.Equal(JsonSerializer.Serialize(S1().Joist, VkJson.Options), JsonSerializer.Serialize(again.Elements.Single(e => e.Id == "S1").Joist, VkJson.Options));
        // soleta pa traveta i lë këndet mënjanë
        ed.Select(new[] { "S1" }); Assert.True(ed.SetSlab(SlabKind.Solid, 200, null)); Assert.Null(ed.Joists(ed.One!));
        Assert.False(ed.SetJoistAngle(10));
    }

    [Fact]
    public void Same_panels_on_all_floors_and_the_whole_slab()
    {
        var s = new PlanSession(Two(), new PlanFile(), null, R); var ed = Ed(s); ed.All = false;
        At(ed, 10500, 3000); ed.SetJoistAngle(-35); ed.SetJoistStart(new P2(7600, 500));
        Assert.Equal(2, JoistDesign.Run(s.Live, R).Count);
        Assert.True(ed.JoistsToAllFloors(), ed.Message);
        var jf = JoistDesign.Run(s.Live, R).Single(); Assert.Equal(2, jf.Fl.Levels.Count);         // prapë kat tip
        var l = jf.Panels.OrderBy(x => x.C.X).ToList();
        Assert.All(l[0].Dirs, d => Assert.Equal(0, Deg(d.W), 1)); Assert.All(l[1].Dirs, d => Assert.Equal(55, Deg(d.W), 1));
        foreach (var id in new[] { "S1", "S2" }) Assert.Equal((-35.0, new P2(7600, 500)), (s.Live.Elements.Single(e => e.Id == id).Joist!.Turns!.Single().Angle!.Value, s.Live.Elements.Single(e => e.Id == id).Joist!.Turns!.Single().Start!.Value));
        // gjithë soleta
        ed.JoistWhole = true; Assert.True(ed.SetJoistAngle(15));
        Assert.All(JoistDesign.Run(s.Live, R).Single(f => f.Fl.Levels.Any(x => x.Name == "KATI 1")).Panels.SelectMany(x => x.Dirs), d => Assert.Equal(15, Deg(d.W), 1));
    }

    [Fact]
    public void Claude_turns_the_joists_with_edit_plan()
    {
        var s = new PlanSession(Two(), new PlanFile(), null, R);
        var (ok, text) = PlanScript.Run(s, (JsonArray)JsonNode.Parse("""[{"do":"joists","ids":["S1"],"x":350,"y":300,"angle":20,"start":[60,50],"all_floors":true}]""")!, "KATI 1");
        Assert.True(ok, text);
        foreach (var id in new[] { "S1", "S2" }) { var t = s.Live.Elements.Single(e => e.Id == id).Joist!.Turns!.Single(); Assert.Equal((20.0, new P2(600, 500)), (t.Angle!.Value, t.Start!.Value)); }
        (ok, text) = PlanScript.Run(s, (JsonArray)JsonNode.Parse("""[{"do":"joists","ids":["S1"],"angle":"auto","start":"center"}]""")!, "KATI 1", false);
        Assert.True(ok, text); Assert.Null(s.Live.Elements.Single(e => e.Id == "S1").Joist?.Turns); Assert.NotNull(s.Live.Elements.Single(e => e.Id == "S2").Joist?.Turns);
        (ok, text) = PlanScript.Run(s, (JsonArray)JsonNode.Parse("""[{"do":"joists","ids":["S1"]}]""")!, "KATI 1"); Assert.False(ok); Assert.Contains("angle", text);
        (ok, text) = PlanScript.Run(s, (JsonArray)JsonNode.Parse("""[{"do":"joists","ids":["H1-0-0"],"angle":5}]""")!, "KATI 1"); Assert.False(ok); Assert.Contains("traveta", text);
    }

    [Fact]
    public void Turned_blocks_are_cut_out_of_the_3D_solid()
    {
        var s = new PlanSession(Two(), new PlanFile(), null, R); var ed = Ed(s); ed.All = false;
        double Vol(string id) => Solids.Of(s.Live, R).Single(x => x.E.Id == id).Parts.Sum(b => b.Volume) / 1e9;
        double v0 = Vol("S1"), full = 14 * 6 * 0.3;
        At(ed, 3500, 3000); ed.SetJoistAngle(20); double v1 = Vol("S1");
        // paneli i kthyer: blloqet e prera e mbushin deri te brezi 12.5 cm, jo më shumë se blloqe/hap² e dritës pa brezat (5.7 × 6.7 m)
        double most = (5.70 - 0.25) * (6.70 - 0.25) * 0.64 * 0.25;
        Assert.True(v0 < 0.65 * full && v1 < 0.65 * full, $"{v0:0.00} {v1:0.00} {full:0.00}");
        Assert.InRange(5.0 + v0 - v1, 0.93 * most, 1.02 * most);
        // te trarët dalin copa trekëndëshe dhe trapeze, jo vetëm blloqe të plota
        var kinds = new List<int>();
        foreach (var deg in new[] { 20.0, 45 })
        {
            ed.SetJoistAngle(deg); var fl = s.FloorOf(ed.Level)!; var pn = PlanSheet.PanelAreas(fl, fl.Supports, only: "S1").Select(x => x.P).OrderBy(x => x.Pole.X).First();
            kinds.AddRange(PlanSheet.Blocks(pn, R, fl.Supports).List.Where(b => Math.Abs(Geo.Area(b)) < 249000).Select(b => b.Count));
        }
        Assert.True(kinds.Count(k => k == 3) >= 2 && kinds.Count(k => k == 4) >= 8 && kinds.Count(k => k == 5) >= 20, string.Join(" ", kinds.GroupBy(k => k).Select(g => $"{g.Key}:{g.Count()}")));
    }

    // ---- brinjët e paneleve me forma të lira

    /// <summary>Soleta 0…8 × 0…6 m me trarë majtas, poshtë dhe sipër vetëm deri te x = 5 m: cepi djathtas është i lirë.</summary>
    static VkProject Corner()
    {
        var p = Base(1, 0, 5000); double z = 3000;
        foreach (var (x, y) in new[] { (0.0, 0.0), (5000, 0), (0, 6000), (5000, 6000) }) Col(p, $"C{x}-{y}", z, x, y);
        Beam(p, "B1", z, 0, 0, 5000, 0); Beam(p, "B2", z, 0, 6000, 5000, 6000); Beam(p, "B3", z, 0, 0, 0, 6000);
        Slab(p, "S1", z, (0, 0), (7500, 0), (7500, 6000), (0, 6000));
        return p;
    }

    [Fact]
    public void A_free_corner_is_a_cantilever_with_its_own_top_bars()
    {
        var p = Corner(); var jf = JoistDesign.Run(p, R).Single(); var pn = jf.Panels.Single();
        // brinjët Y mes trarëve mbajnë pjesën majtas; djathtas tyre brinjët X janë konsol
        var y = pn.Dirs.Single(d => Math.Abs(d.W.Y) > 0.9); Assert.DoesNotContain(JoistEnd.Free, y.Ends); Assert.Equal(5700, y.Ln, 0);
        var z = pn.Zones.Single(); Assert.True(z.Zone && Math.Abs(z.W.X) > 0.9); Assert.InRange(z.Ln, 2300, 2900);
        Assert.True(z.MSup.Max() > 10, $"{z.MSup.Max()}"); Assert.False(pn.Loose);
        Assert.True(z.Top[1 - z.Tip].N * Urim.Area(z.Top[1 - z.Tip].D) >= z.AsTop[1 - z.Tip] - 1);
        Assert.Contains(pn.Checks, c => c.Name.StartsWith("Sipër") && c.Name.Contains("te cepi i lirë"));
        // në tabelë: aq shufra sa brinjë × copë, dhe në fletë prerja e saj
        var bar = jf.Bars.Single(b => b.Key.Contains("te cepi i lirë")); Assert.Equal(z.Ribs * z.Top[1 - z.Tip].N, bar.Count);
        int n = 0; var txt = string.Join("|", JoistSheet.All(p, R, new() { jf }, () => $"K-ST-{++n:00}", new()).SelectMany(x => x.Build(p.Info).Items).OfType<Text>().Select(t => t.S));
        Assert.Contains("CEPI I LIRË", txt);
        // me dorë
        p.Manual.Set(JoistDesign.Kind, pn.Key, new Dictionary<string, string> { ["konsola"] = "2Ø20" });
        var m = JoistDesign.Run(p, R).Single().Panels.Single(); Assert.Equal((2, 20), m.Zones.Single().Top[1 - m.Zones.Single().Tip]);
    }

    [Fact]
    public void A_part_without_any_support_fails_with_its_reason()
    {
        // pa traun majtas dhe pa brinjë Y të mbajtura: vetëm trau poshtë, në një drejtim
        var p = Corner(); p.Elements.RemoveAll(e => e.Id is "B2" or "B3" or "C0-6000" or "C5000-6000");
        p.Elements.Single(e => e.Id == "S1").Joist = new JoistSpec { Dir = "x" }; p.Elements.Single(e => e.Id == "S1").Type = "TRAVETA NJË DREJTIM 30";
        var pn = JoistDesign.Run(p, R).Single().Panels.Single();
        Assert.Contains(pn.Warnings, w => w.Contains("nuk ka mbështetje"));
    }

    [Fact]
    public void The_same_warning_of_many_types_is_written_once()
    {
        var l = JoistSheet.Together(new[] { ("TR3", "a"), ("TR1", "a"), ("TR2", "a"), ("TR5", "a"), ("TR10", "a"), ("TR11", "a"), ("TR2", "b"), ("TR2", "b") });
        Assert.Equal(new[] { "TR1–TR3, TR5, TR10, TR11: a", "TR2: b" }, l);
    }

    [Fact]
    public void The_slab_mark_shows_the_real_direction_of_the_ribs()
    {
        // kënd me dorë 20°: shigjetat e rombit janë paralele me brinjët, jo me soletën
        var p = Two(); p.Elements.Single(e => e.Id == "S1").Joist = new JoistSpec { Turns = new() { new JoistTurn { Angle = 20 } } };
        var fl = PlanSheet.Floors(p, R).First(f => f.Levels.Any(x => x.Name == "KATI 1")); var pn = PlanSheet.PanelAreas(fl, fl.Supports, only: "S1").Select(x => x.P).ToList();
        Assert.All(pn, x => Assert.Equal(20, Deg(PlanSheet.JoistDirs(x)[0]) % 90, 1));
        var tilted = PlanSheet.View(p, fl, 100, R).Items.OfType<Line>().Count(q => (q.B - q.A).Len > 2 && Math.Abs(Deg(q.B - q.A) - 20) < 0.5);
        Assert.True(tilted >= 8, $"{tilted}");
    }

    /// <summary>Ballkon në L me krahë 1.5 m te dy trarë pingul; <paramref name="inner"/>: në cepin e brendshëm të objektit, përndryshe rreth cepit të jashtëm.</summary>
    static VkProject Balcony(bool inner)
    {
        var p = Base(1, 0, 6000); double z = 3000;
        foreach (var (x, y) in inner ? new[] { (0.0, 6000.0), (6000, 6000), (6000, 0) } : new[] { (0.0, 0.0), (6000, 0), (0, 6000) }) Col(p, $"C{x}-{y}", z, x, y);
        if (inner)
        {
            Beam(p, "B1", z, 0, 6000, 6000, 6000); Beam(p, "B2", z, 6000, 0, 6000, 6000);
            Slab(p, "S1", z, (0, 4500), (4500, 4500), (4500, 0), (6000, 0), (6000, 6000), (0, 6000));
        }
        else
        {
            Beam(p, "B1", z, 0, 0, 6000, 0); Beam(p, "B2", z, 0, 0, 0, 6000);
            Slab(p, "S1", z, (-1500, -1500), (6000, -1500), (6000, 0), (0, 0), (0, 6000), (-1500, 6000));
        }
        return p;
    }

    [Fact]
    public void An_L_balcony_in_the_inner_corner_is_carried_by_the_nearest_beam()
    {
        // brinja përgjatë krahut është 5.85 m, por e mban çdo 1.35 m trau pingul: konsola është 1.35 m në të dy drejtimet
        var pn = JoistDesign.Run(Balcony(true), R).Single().Panels.Single();
        Assert.Equal(2, pn.Dirs.Count);
        foreach (var d in pn.Dirs) { Assert.Contains(JoistEnd.Free, d.Ends); Assert.InRange(d.Ln, 1250, 1500); Assert.InRange(d.MSup.Max(), 5, 25); }
        Assert.False(pn.Loose);
    }

    [Fact]
    public void An_L_balcony_around_the_outer_corner_warns_about_the_corner()
    {
        // cepi 1.5 × 1.5 m nuk mbahet nga asnjë brinjë: programi e thotë, nuk e kalon në heshtje
        var pn = JoistDesign.Run(Balcony(false), R).Single().Panels.Single();
        foreach (var d in pn.Dirs) { Assert.Contains(JoistEnd.Free, d.Ends); Assert.InRange(d.Ln, 1250, 1500); }
        Assert.True(pn.Loose); Assert.Contains(pn.Checks, c => c.Name.StartsWith("Mbështetja e brinjëve") && !c.Ok);
    }

    [Fact]
    public void The_thin_strip_beyond_an_edge_beam_has_no_joists_and_no_continuity()
    {
        var p = Two(); foreach (var id in new[] { "S1", "S2" }) { var e = p.Elements.Single(x => x.Id == id); double z = e.Outline[0].Z; e.Outline = new() { new P3(0, -550, z), new P3(14000, -550, z), new P3(14000, 6000, z), new P3(0, 6000, z) }; }
        var jf = JoistDesign.Run(p, R).Single(); Assert.Equal(2, jf.Panels.Count);
        foreach (var d in jf.Panels.SelectMany(x => x.Dirs).Where(d => Math.Abs(d.W.Y) > 0.9)) Assert.Equal(new[] { JoistEnd.Edge, JoistEnd.Edge }, d.Ends);
        var blocks = PlanSheet.View(p, jf.Fl, 100, R).Items.OfType<PLine>().Where(x => x.Layer == Layers.PlanBlock);
        Assert.DoesNotContain(blocks, b => b.Pts.Any(q => q.Y < 0));
    }
}
