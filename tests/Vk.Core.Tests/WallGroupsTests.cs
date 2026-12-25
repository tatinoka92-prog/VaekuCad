using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Grupi i mureve: muret e lidhura që zgjedh përdoruesi armohen bashkë; muret e bazamentit dalin një herë, te fleta tip.</summary>
public class WallGroupsTests
{
    readonly ITestOutputHelper output;
    public WallGroupsTests(ITestOutputHelper o) => output = o;

    static Walls.Result Build(VkProject p) => Walls.Build(p, new Urim().For(p.Info), pools: false);
    static WallStack St(Walls.Result w, string mark) => Assert.Single(w.Stacks, s => s.Mark == mark);
    static WallAssembly Asm(Walls.Result w, string mark) => Assert.Single(w.Assemblies, a => a.Stacks.Contains(St(w, mark)));
    static string Marks(WallAssembly a) => string.Join(" ", a.Stacks.Select(s => s.Mark).OrderBy(x => x, StringComparer.Ordinal));
    static List<string> Ids(Walls.Result w, params string[] marks) => marks.SelectMany(m => St(w, m).Storeys).SelectMany(t => t.Els).Select(e => e.Id).Distinct().ToList();
    static VkProject Grouped(VkProject p, string name, params string[] marks) { p.WallGroups = new() { new WallGroup { Name = name, Walls = Ids(Build(p), marks) } }; return p; }
    static PlanEditor Ed(VkProject p, string level = "PERDHE") { var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Live.Levels.First(l => l.Name == level)) { SnapOn = false, Ortho = false }; }
    static void Pick(PlanEditor ed, params string[] marks) { var ids = Ids(ed.WallsNow, marks).ToHashSet(); ed.Select(ed.Lv.Els.Where(e => ids.Contains(e.Id)).Select(e => e.Id).ToList()); Assert.NotEmpty(ed.Selected); }
    static string Txt(Sheet s) => string.Join("|", s.Content.Items.OfType<Text>().Select(t => t.S));
    static List<Sheet> Sheets(VkProject p) { var log = new List<string>(); var r = new Urim(); Pipeline.Detail(p, r, log); return Pipeline.WallSheets(p, r, log).ToList(); }

    // ================================================================= muret e bazamentit pranë mureve të tjera

    [Fact]
    public void A_basement_wall_that_meets_other_walls_stays_out_of_their_assembly()
    {
        var w = Build(Demo.WallColumns()); Assert.Equal("M1 M3", Marks(Asm(w, "M1"))); Assert.Equal(WallKind.Seismic, Asm(w, "M1").Kind); Assert.Equal("MP-1 MP-4 MP-A MP-C", Marks(Asm(w, "MP-1"))); Assert.Equal(WallKind.Basement, Asm(w, "MP-1").Kind);
        Assert.Equal(w.Stacks.Count, w.Assemblies.Sum(a => a.Stacks.Count)); Assert.All(w.Assemblies.Where(a => a.Kind != WallKind.Basement), a => Assert.DoesNotContain(a.Stacks, s => s.Kind == WallKind.Basement));
    }

    [Fact]
    public void Every_wall_is_drawn_and_counted_once()
    {
        var p = Demo.WallColumns(); var sheets = Sheets(p); var views = sheets.Where(s => s.Title.Contains("PAMJA") || s.Title.Contains("PAMJET")).ToList(); Assert.NotEmpty(views); Assert.DoesNotContain(views, s => s.Title.Contains("MP-")); Assert.Contains(sheets, s => s.Title.StartsWith("MURET E BAZAMENTIT"));
        var q = Quantities.All(p, new Urim()).Where(x => x.Group == Quantities.Walls).ToList(); var typ = Assert.Single(q, x => x.Mark == "MB"); Assert.Contains("MP-1", typ.Title); Assert.DoesNotContain(q, x => x.Mark != "MB" && x.Mark.Contains("MP"));
        // pesha e përgjithshme = shufrat e çdo muri, një herë
        var w = Build(p); double one = WallsWeight(w.Stacks), all = q.Sum(x => x.Sched.Rows.Sum(r => r.Total * r.LengthMm * r.Dia * r.Dia)); Assert.InRange(all / one, 0.999, 1.001);
    }
    static double WallsWeight(IEnumerable<WallStack> l) => l.Sum(s => WallBook.Number(new List<WallStack> { s }).Schedule().Rows.Sum(r => r.Total * r.LengthMm * r.Dia * r.Dia));

    // ================================================================= grupi te motori

    [Fact]
    public void A_group_leaves_its_neighbours_outside()
    {
        var w = Build(Grouped(Demo.Walls(3, wings: true), "MURET E SHKALLËS", "M2", "M3", "KAFAZI – MURI 3")); var g = Assert.Single(w.Assemblies, a => a.Group is not null);
        Assert.Equal("MURET E SHKALLËS", g.Mark); Assert.Equal(3, g.Stacks.Count); Assert.True(g.Together); var core = Assert.Single(w.Assemblies, a => a.Kind == WallKind.Core); Assert.Equal(5, core.Stacks.Count); Assert.Null(core.Group);
    }

    [Fact]
    public void A_basement_wall_in_a_group_leaves_the_typical_sheet()
    {
        var p = Grouped(Demo.WallColumns(), "GRUPI 1", "M1", "M3", "MP-1"); var w = Build(p); Assert.Equal("M1 M3 MP-1", Marks(Asm(w, "M1"))); Assert.DoesNotContain(w.Typical, s => s.Mark == "MP-1"); Assert.Equal(3, w.Typical.Count()); Assert.Equal(WallKind.Basement, St(w, "MP-1").Kind);
        var sheets = Sheets(p); Assert.Contains(sheets, s => s.Title.StartsWith("GRUPI 1 – PRERJ")); Assert.Contains(sheets, s => s.Title.Contains("MP-1") && s.Title.Contains("PAMJ")); Assert.Contains(sheets, s => s.Title.StartsWith("MURET E BAZAMENTIT"));
        var q = Quantities.All(p, new Urim()).Where(x => x.Group == Quantities.Walls).ToList(); Assert.DoesNotContain("MP-1", Assert.Single(q, x => x.Mark == "MB").Title); Assert.Contains(q, x => x.Mark == "GRUPI 1");
        foreach (var s in sheets.Where(s => s.Title.Contains("GRUPI 1"))) PitTests.NoOverlaps(s, output);
    }

    [Fact]
    public void The_group_section_shows_where_the_neighbour_wall_begins()
    {
        var p = Grouped(Demo.WallColumns(), "GRUPI 1", "M1", "M3"); var sheets = Sheets(p).Where(s => s.Title.StartsWith("GRUPI 1 – PRERJ")).ToList(); Assert.NotEmpty(sheets); Assert.Contains("MP-1", Txt(sheets[0])); Assert.DoesNotContain("MP-A", Txt(sheets[0]));
        Assert.All(sheets, s => Assert.Contains("K5", Txt(s))); foreach (var s in sheets) PitTests.NoOverlaps(s, output);
        // mbi bodrum muri i bazamentit nuk ekziston më
        Assert.DoesNotContain("MP-1", Txt(sheets[^1]).Split("PRERJA").Last());
    }

    [Fact]
    public void The_change_says_what_was_grouped()
    {
        // muret e kafazit pa emër në model: lista e ndryshimeve nuk shkruan "Muri, Muri, Muri"
        var ed = Ed(Demo.Walls(wings: true), "KATI 1"); var core = ed.WallsNow.Stacks.Where(s => s.Mark.StartsWith("KAFAZI")).ToList(); Assert.Equal(6, core.Count);
        ed.Select(ed.Here(core).Select(e => e.Id).ToList()); Assert.True(ed.GroupWalls(), ed.Message); Assert.Equal("KAFAZI: 6 mure armohen bashkë", ed.S.File.Ops[^1].Text);
        ed.S.Undo(); ed.Select(ed.Here(core.Take(2)).Select(e => e.Id).ToList()); if (ed.PickedWalls()!.Can) { Assert.True(ed.GroupWalls(), ed.Message); Assert.DoesNotContain("Muri,", ed.S.File.Ops[^1].Text); Assert.Contains("MURI", ed.S.File.Ops[^1].Text); }
        output.WriteLine(ed.S.File.Ops[^1].Text);
    }

    [Fact]
    public void Section_labels_do_not_cross_each_other()
    {
        // kafazi me dy mure të lidhura: vijat e etiketave nuk presin shkrimin e një etikete tjetër dhe shkrimet nuk bien mbi njëri-tjetrin
        var p = Grouped(Demo.Walls(wings: true), "KAFAZI", Enumerable.Range(1, 6).Select(i => $"KAFAZI – MURI {i}").ToArray());
        var sheets = Sheets(p).Where(s => s.Title.Contains("KAFAZI") && s.Title.Contains("PRERJ")).ToList(); Assert.NotEmpty(sheets); int n = 0;
        foreach (var s in sheets)
        {
            var texts = s.Content.Items.OfType<Text>().Where(t => t.H == 1.8 && t.S.Contains('Ø')).Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b.Inflate(-0.2)); }).ToList(); n += texts.Count;
            foreach (var l in s.Content.Items.OfType<Line>().Where(l => l.Layer == Layers.Thin))
                Assert.DoesNotContain(texts, t => Enumerable.Range(0, 101).Select(i => l.A + (l.B - l.A) * (i / 100.0)).Any(q => t.B.Contains(q)));
            for (int i = 0; i < texts.Count; i++) for (int j = 0; j < i; j++) Assert.False(texts[i].B.Overlaps(texts[j].B), $"{s.Code}: {texts[i].S} mbi {texts[j].S}");
        }
        output.WriteLine($"{sheets.Count} fletë, {n} etiketa"); Assert.True(n > 40);
    }

    [Fact]
    public void Grouped_walls_keep_their_joint_columns_doors_and_pass()
    {
        var p = Grouped(Demo.Walls(3, wings: true), "GRUPI 1", "M2", "M3", "KAFAZI – MURI 3"); var r = new Urim(); var log = new List<string>(); Pipeline.Detail(p, r, log); var w = Build(p); var g = Assert.Single(w.Assemblies, a => a.Group is not null);
        Assert.Contains(g.Stacks, s => s.Joints.Count > 0); Assert.All(g.Stacks, s => Assert.NotEmpty(s.Storeys[0].Bars)); var bad = Pipeline.Check(p, r, log).Where(c => c.Cat == Cat.Wall && c.Status == Status.Fail).Select(c => $"{c.Mark}: {string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Name))}"); Assert.Empty(bad);
    }

    // ================================================================= redaktori

    [Fact]
    public void Grouping_takes_the_whole_wall_and_undo_brings_the_old_state()
    {
        var ed = Ed(Demo.WallColumns()); Pick(ed, "M1", "M3"); var w = ed.PickedWalls()!; Assert.True(w.Can, w.Why); Assert.Null(w.Into); Assert.True(ed.GroupWalls(), ed.Message); Assert.Contains("GRUPI 1: 2 mure armohen bashkë", ed.Message);
        var g = Assert.Single(ed.S.Live.WallGroups!); Assert.Equal(10, g.Walls.Count);       // 2 mure × 5 kate, megjithëse u zgjodhën te një kat
        Assert.Equal(2, ed.Selected.Count()); Assert.Equal("GRUPI 1", ed.AssemblyOf(ed.Selected.First())!.Mark); Assert.Contains("GRUPI 1", ed.PickedWalls()!.Why); Assert.False(ed.PickedWalls()!.Can);
        ed.S.Undo(); Assert.Null(ed.S.Live.WallGroups); Assert.Equal("M1 M3", Marks(Asm(ed.WallsNow, "M1"))); ed.S.Redo(); Assert.Single(ed.S.Live.WallGroups!);
    }

    [Fact]
    public void Walls_that_do_not_touch_are_refused_with_the_reason()
    {
        var ed = Ed(Demo.WallColumns()); Pick(ed, "M1", "M4"); int v = ed.S.Version; Assert.False(ed.GroupWalls()); Assert.Contains("nuk takon", ed.Message); Assert.Equal(v, ed.S.Version); Assert.Null(ed.S.Live.WallGroups);
        Pick(ed, "M1"); Assert.False(ed.GroupWalls()); Assert.Contains("edhe një mur", ed.Message); ed.Select(new List<string>()); Assert.Null(ed.PickedWalls()); Assert.False(ed.GroupWalls());
    }

    [Fact]
    public void A_group_grows_loses_a_wall_and_never_stays_with_one()
    {
        var ed = Ed(Demo.WallColumns(), "PODRUMI"); if (ed.Lv.Els.All(e => e.Cat != Cat.Wall)) ed = Ed(Demo.WallColumns()); Pick(ed, "M1", "M3"); Assert.True(ed.GroupWalls()); var one = ed.S.Live.WallGroups![0].Walls.Count;
        ed.S.Do(new[] { new PlanOp { Kind = PlanKinds.WallGroup, Ids = Ids(ed.WallsNow, "MP-1"), Group = new() { Name = "GRUPI 1" } } }); Assert.Equal(one + 1, ed.S.Live.WallGroups![0].Walls.Count); Assert.Equal("M1 M3 MP-1", Marks(Asm(ed.WallsNow, "M1")));
        Pick(ed, "M3"); Assert.True(ed.UngroupWalls(only: true)); Assert.Equal("M1 MP-1", Marks(Asm(ed.WallsNow, "M1"))); Pick(ed, "M1"); Assert.True(ed.UngroupWalls(only: true)); Assert.Contains("mbeti me një mur", ed.Message); Assert.Null(ed.S.Live.WallGroups);
    }

    [Fact]
    public void The_group_takes_the_name_the_user_gives()
    {
        var ed = Ed(Demo.WallColumns()); Pick(ed, "M1", "M3"); Assert.True(ed.GroupWalls()); Pick(ed, "M4", "M5"); Assert.True(ed.GroupWalls()); Assert.Equal(new[] { "GRUPI 1", "GRUPI 2" }, ed.S.Live.WallGroups!.Select(g => g.Name));
        Assert.False(ed.RenameGroup("GRUPI 2", "grupi 1")); Assert.Contains("grupi tjetër", ed.Message); Assert.True(ed.RenameGroup("GRUPI 2", " MURI I SHKALLËS ")); Assert.Equal("MURI I SHKALLËS", Asm(ed.WallsNow, "M4").Mark); Pick(ed, "M4"); Assert.True(ed.UngroupWalls()); Assert.Single(ed.S.Live.WallGroups!);
    }

    [Fact]
    public void Connected_walls_are_found_with_one_command()
    {
        var ed = Ed(Demo.WallColumns()); Pick(ed, "M4"); Assert.Equal(2, ed.SelectWalls(ed.Selected.First(), chain: true)); Assert.True(ed.GroupWalls()); Pick(ed, "M5"); Assert.Equal(2, ed.SelectWalls(ed.Selected.First(), chain: false));
    }

    [Fact]
    public void The_lift_core_brings_only_its_own_walls_and_gives_the_group_its_name()
    {
        // kafazi lidhet me perimetrin vetëm me trarë: komanda merr katër muret e tij
        var ed = Ed(Demo.Plans()); var core = ed.WallsNow.Cores.Single(); ed.Select(ed.Here(core.Stacks.Take(1).ToList()).Select(e => e.Id)); Assert.Equal(4, ed.SelectWalls(ed.Selected.First(), chain: true));
        Assert.True(ed.GroupWalls(), ed.Message); Assert.Equal("KAFAZI", Assert.Single(ed.S.Live.WallGroups!).Name); Assert.StartsWith("KAFAZI: 4 mure", ed.Message);
    }

    [Fact]
    public void Grouping_does_not_rename_the_walls()
    {
        foreach (var (demo, pick) in new (Func<VkProject>, string[])[] { (Demo.Plans, new[] { "KAFAZI – MURI 1", "KAFAZI – MURI 2", "KAFAZI – MURI 3", "KAFAZI – MURI 4", "MP-A", "MP-1" }), (Demo.WallColumns, new[] { "M1", "M3", "MP-1" }), (() => Demo.Walls(wings: true), new[] { "KAFAZI – MURI 1", "KAFAZI – MURI 2" }) })
        {
            string All(VkProject p) => string.Join(" | ", Build(p).Stacks.Select(s => s.Id + " " + s.Mark)); var p = demo(); string before = All(p); var w = Build(p); var marks = pick.Where(m => w.Stacks.Any(s => s.Mark == m)).ToArray(); Assert.True(marks.Length >= 2, before);
            var g = Grouped(demo(), "BËRTHAMA B", marks); Assert.Equal(before, All(g)); Assert.Equal("BËRTHAMA B", Asm(Build(g), marks[0]).Mark);
        }
    }

    [Fact]
    public void The_group_survives_the_file_and_a_deleted_wall()
    {
        var ed = Ed(Demo.WallColumns()); Pick(ed, "M1", "M3"); Assert.True(ed.GroupWalls()); var f = JsonSerializer.Deserialize<PlanFile>(JsonSerializer.Serialize(ed.S.File, VkJson.Options), VkJson.Options)!; var (live, _, _) = PlanSession.Build(Demo.WallColumns(), f, new Urim(), new ManualFile());
        Assert.Equal("GRUPI 1", Assert.Single(live.WallGroups!).Name); Assert.Equal("GRUPI 1", Asm(Build(live), "M1").Mark); Assert.Null(Demo.WallColumns().WallGroups);
        var p = Demo.WallColumns(); Assert.DoesNotContain("wallGroups", JsonSerializer.Serialize(p, VkJson.Options), StringComparison.OrdinalIgnoreCase);
        // muri i fshirë: grupi me murin që mbetet nuk prish asgjë
        p = Grouped(Demo.WallColumns(), "GRUPI 1", "M1", "M3"); var gone = Ids(Build(p), "M3").ToHashSet(); p = p.With(p.Elements.Where(e => !gone.Contains(e.Id)).ToList()); Assert.Equal("M1", Marks(Asm(Build(p), "M1"))); Assert.Null(Asm(Build(p), "M1").Group);
    }

    [Fact]
    public void Script_groups_and_ungroups()
    {
        var ed = Ed(Demo.WallColumns()); var s = ed.S; Pick(ed, "M1", "M3"); var ids = ed.Selected.Select(e => e.Id).ToList(); JsonArray Arr() => new(ids.Select(i => (JsonNode)i!).ToArray());
        var (ok, t) = PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "group_walls", ["ids"] = Arr(), ["name"] = "BERTHAMA B" }), "PERDHE"); Assert.True(ok, t); Assert.Equal("BERTHAMA B", Assert.Single(s.Live.WallGroups!).Name);
        var (_, list) = PlanScript.List(s, "PERDHE"); Assert.Contains("Grupi i mureve BERTHAMA B", list);
        (ok, t) = PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "ungroup_walls", ["ids"] = new JsonArray(ids[0]) }), "PERDHE"); Assert.True(ok, t); Assert.Null(s.Live.WallGroups);
        (ok, t) = PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "group_walls", ["ids"] = new JsonArray(ids[0]) }), "PERDHE"); Assert.False(ok); Assert.Contains("edhe një mur", t);
    }
}
