using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Zgjedhjet e fletëve ndjekin elementin kur markat numërohen përsëri (T4 bëhet T5 pasi shtohet ose hiqet një element).</summary>
public class SheetMarksTests(ITestOutputHelper o)
{
    static readonly Urim R = new() { BeamAlike = 0, ColumnAlike = 0 };       // markat ndahen sipas armimit të secilit
    static VkProject Build(VkProject src, PlanFile? f = null) => PlanSession.Build(src, f ?? new PlanFile(), R, new ManualFile()).P;
    static PlanSession Without(VkProject src, params string[] ids)
    {
        // çdo kat ka planin e vet: elementi fshihet te plani ku është
        var s = new PlanSession(src, new PlanFile(), null, R); foreach (var id in ids) Assert.Contains(src.Levels, l => PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "delete", ["ids"] = new JsonArray(id) }), l.Name, true).Item1); return s;
    }
    static Dictionary<string, string> Beams1(VkProject p) => Beams.Group(Beams.Lines(p)).SelectMany(g => g.Lines.Select(l => (BeamDetailer.Key(l), g.Mark))).ToDictionary(x => x.Item1, x => x.Mark);
    static SheetOptions Reload(SheetOptions o) => JsonSerializer.Deserialize<SheetOptions>(JsonSerializer.Serialize(o.Stored(), VkJson.Options), VkJson.Options)!;

    [Fact]
    public void Beam_choices_go_with_the_beam()
    {
        // pa një tra të T3-së, T3 dhe T4 i ndërrojnë numrat
        var src = Demo.Build(); var p0 = Build(src); var m0 = Beams1(p0); var p1 = Build(src, Without(src, "B102").File); var m1 = Beams1(p1);
        string To(string was) => Assert.Single(m0.Where(x => x.Value == was && m1.ContainsKey(x.Key)).Select(x => m1[x.Key]).Distinct()); Assert.Equal(("T4", "T3", "T1"), (To("T3"), To("T4"), To("T1")));
        var opt = new SheetOptions(); opt.PerMark["T3"] = "A1V"; opt.ViewPerMark["T3"] = 75; opt.SetCuts("T3", new[] { 6000.0 }); opt.SetCuts("T4", new[] { 3000.0 }); opt.MoveBlock("T3 · A2", "tra-T3-1", 10, 5); opt.HideBlock("T3", "tabela"); opt.HideBlock("T3", "T3 · prerja1");
        opt.SetBound("T3", new List<List<string>> { new() { "tra-T3-1", "tabela" } }); opt.MoveBlock("T1, T3", "tra-T1-1", 1, 1); opt.PerMark["K-M"] = "A1"; Assert.Null(opt.Join("K-B", new[] { "T3" }, new[] { "T1" }, true));
        opt.StampMarks(p0, R); opt = Reload(opt); Assert.Equal(new[] { "T1", "T3", "T4" }, opt.Marks!.Where(m => m.Ids.Count > 0).Select(m => m.Key).Order());
        Assert.True(opt.FollowMarks(p1, R));
        Assert.Equal("A1V", opt.PerMark["T4"]); Assert.False(opt.PerMark.ContainsKey("T3")); Assert.Equal("A1", opt.PerMark["K-M"]); Assert.Equal(75, opt.ViewPerMark["T4"]); Assert.Equal(new[] { 6000.0 }, opt.CutsFor("T4")); Assert.Equal(new[] { 3000.0 }, opt.CutsFor("T3"));
        Assert.Equal(new[] { 10.0, 5 }, opt.MovesFor("T4 · A2")!["tra-T4-1"]); Assert.Equal(new[] { "tabela", "T4 · prerja1" }, opt.HiddenFor("T4")); Assert.Equal("tra-T4-1", opt.BoundFor("T4")[0][0]); Assert.NotNull(opt.MovesFor("T1, T4"));
        Assert.Equal(new[] { "T1", "T4" }, opt.Groups.Single().Keys.Order());
        Assert.False(opt.FollowMarks(p1, R)); Assert.True(opt.FollowMarks(p0, R)); Assert.Equal("A1V", opt.PerMark["T3"]); Assert.Equal(new[] { 3000.0 }, opt.CutsFor("T4"));       // zbrapsja e kthen
    }

    [Fact]
    public void A_type_that_splits_keeps_its_choices_on_both_sides()
    {
        // pa një kolonë, T4 ×6 bëhet T7 ×5 dhe T4 ×1, dhe T7 e re nuk merr asgjë nga të tjerët
        var src = Demo.Build(); var p0 = Build(src); var m0 = Beams1(p0); var p1 = Build(src, Without(src, "C1").File); var m1 = Beams1(p1);
        var now = m0.Where(x => x.Value == "T4").GroupBy(x => m1[x.Key]).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList(); Assert.Equal(2, now.Count);
        var opt = new SheetOptions(); opt.SetCuts("T4", new[] { 6000.0 }); opt.PerMark["T4"] = "A1V"; opt.MoveBlock("T4", "tra-T4-1", 10, 5); opt.StampMarks(p0, R); Assert.True(opt.FollowMarks(p1, R));
        Assert.Equal(now.Order(), opt.BeamCuts.Keys.Order()); Assert.Equal(now.Order(), opt.PerMark.Keys.Order()); Assert.Equal(now[0], opt.Moves.Keys.Single()); Assert.NotSame(opt.BeamCuts[now[0]], opt.BeamCuts[now[1]]);
        // zgjedhja që përdoruesi heq më pas nuk kthehet vetë
        opt.PerMark.Remove(now[1]); opt.BeamCuts.Remove(now[1]); opt.StampMarks(p1, R); Assert.False(opt.FollowMarks(p1, R)); Assert.False(opt.PerMark.ContainsKey(now[1]));
        Assert.True(opt.FollowMarks(p0, R)); Assert.Equal("T4", opt.BeamCuts.Keys.Single()); Assert.Equal("T4", opt.PerMark.Keys.Single());
    }

    [Fact]
    public void Choices_of_an_element_that_is_gone_wait_for_it()
    {
        var src = Demo.Build(); var p0 = Build(src); var opt = new SheetOptions(); var g = Columns.Group(Columns.Stacks(p0, R.For(p0.Info))).Last(); string k = g.Mark;
        opt.PerMark[k] = "A1V"; opt.StampMarks(p0, R); var ids = opt.Marks!.Single().Ids; Assert.NotEmpty(ids);
        // hiqen të gjitha kolonat e tipit
        var p1 = Demo.Build(); var all = g.Members.SelectMany(m => m.Storeys).Select(s => s.Col.Id).ToHashSet(); p1.Elements.RemoveAll(e => all.Contains(e.Id)); p1 = Build(p1);
        Assert.True(opt.FollowMarks(p1, R)); Assert.False(opt.Picked(k)); Assert.Equal(k + " (pa element)", opt.PerMark.Keys.Single()); Assert.False(opt.FollowMarks(p1, R));
        opt = Reload(opt); Assert.True(opt.FollowMarks(p0, R)); Assert.Equal("A1V", opt.PerMark[k]);
    }

    [Fact]
    public void Old_files_keep_the_mark_as_written()
    {
        var p = Build(Demo.Build()); var opt = JsonSerializer.Deserialize<SheetOptions>("""{"perMark":{"T1":"A1V","K1":"A2","K-B":"A1","S'KA":"A2"},"moves":{"T1, T2":{"tra-T1-1":[1,2]}}}""", VkJson.Options)!;
        Assert.False(opt.FollowMarks(p, R)); Assert.Equal(new[] { "K1", "T1", "T2" }, opt.Marks!.Where(m => m.Ids.Count > 0).Select(m => m.Key).Order()); Assert.Contains(opt.Marks!, m => m.Key == "S'KA" && m.Ids.Count == 0); Assert.Equal("A1V", opt.PerMark["T1"]); Assert.Contains("T1, T2", opt.Moves.Keys);
        // pa zgjedhje nuk shkruhet asgjë e re
        var none = new SheetOptions(); none.StampMarks(p, R); Assert.Null(none.Marks); Assert.DoesNotContain("marks", JsonSerializer.Serialize(none, VkJson.Options));
    }

    [Theory]
    [InlineData("ndërtesa")] [InlineData("muret")] [InlineData("planet")] [InlineData("themelet")] [InlineData("shkallet")] [InlineData("pilotat")]
    public void Every_sheet_key_finds_its_elements_after_a_deletion(string name)
    {
        var src = name switch { "muret" => Demo.Walls(), "planet" => Demo.Plans(), "themelet" => Demo.Footings(), "shkallet" => Demo.StairTypes(), "pilotat" => Demo.Piles(), _ => Demo.Build() };
        var p0 = Build(src); var opt = new SheetOptions(); var log = new List<string>(); var keys = new List<(string Kind, string Atom)>();
        foreach (var k in SheetKinds.All.Where(k => SheetOptions.CanGroup(k.Name) && k.In(p0, opt)))
            foreach (var s in k.Build(p0, R, opt, log)) foreach (var a in SheetOptions.Atoms(k.Name, s)) keys.Add((k.Name, a));
        foreach (var (_, a) in keys) opt.PerMark[a] = "A1V"; opt.StampMarks(p0, R);
        // pa elemente mbeten vetëm fletët që nuk janë të një elementi, dhe pjesa e dytë e një titulli kur e para ka elemente ("KAFAZI – PRERJET 1-1 ÷ 5-5")
        var loose = opt.Marks!.Where(m => m.Ids.Count == 0).Select(m => m.Key).Where(k => !System.Text.RegularExpressions.Regex.IsMatch(k, "^(PIKETIMI|PRERJA|PLANET E STRUKTURAVE|KOPERTINA|LISTA|SPECIFIKIME|RREGULLAT)")).Where(k => !opt.Marks!.Any(m => m.Ids.Count > 0 && (k.Contains(m.Key + " – ") || m.Key.StartsWith(k + " – ")))).ToList();
        o.WriteLine($"{keys.Count} çelësa, pa elemente: {string.Join(" | ", loose)}"); o.WriteLine(string.Join(" ", opt.Marks!.Where(m => m.Ids.Count > 0).Select(m => $"{m.Key}={m.Kind}:{m.Ids[0]}")));
        Assert.Empty(loose);
        // çdo markë, pas fshirjes së një elementi, është te elementi i vet
        var gone = src.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall or Cat.Beam).GroupBy(e => e.Cat).Select(g => g.OrderBy(e => e.P1.X + e.P1.Y).First()).Select(e => e.Id).ToHashSet();
        var was = opt.Marks!.ToDictionary(m => m.Key, m => m.Ids.ToList()); var q = JsonSerializer.Deserialize<VkProject>(JsonSerializer.Serialize(src, VkJson.Options), VkJson.Options)!; q.Elements.RemoveAll(e => gone.Contains(e.Id));
        var p1 = Build(q); bool any = opt.FollowMarks(p1, R); int n = 0;
        foreach (var kind in opt.Marks!.Select(m => m.Kind.Split('|')[0]).Distinct())
        {
            if (!ComponentKinds.All.Any(k => k.Key == kind)) continue; var list = Components.List(p1, R, kind);
            foreach (var m in opt.Marks!.Where(m => m.Kind.Split('|')[0] == kind && !m.Key.EndsWith(")") && list.Any(i => i.SheetKey.Equals(m.Key, StringComparison.OrdinalIgnoreCase)))) { Assert.Contains(list.Where(i => i.SheetKey.Equals(m.Key, StringComparison.OrdinalIgnoreCase)), i => m.Ids.Any(i.Ids.Contains)); n++; }
        }
        o.WriteLine($"ndryshuan: {any}, u kontrolluan {n}: {string.Join(", ", was.Keys.Except(opt.Marks!.Select(m => m.Key)))}"); Assert.True(n > 0);
    }

    [Fact]
    public void Slab_sheets_follow_the_storey()
    {
        // titulli i fletës ka emrin dhe kuotën e katit: pas riemërtimit formati, shkalla dhe blloqet e lëvizura janë ende te ajo fletë
        var src = Demo.Walls(); var p0 = Build(src); var log = new List<string>(); var none = new SheetOptions(); var all = Pipeline.SlabSheets(p0, R, log, opt: none); var s0 = all.First(s => s.Key.Contains("KATI 1")); string sum = SlabSheet.Owner(PlanSheet.Floors(p0, R.For(p0.Info)).First(f => f.Levels.Any(l => l.Name == "KATI 1")));
        var opt = new SheetOptions(); opt.PerMark[s0.Key] = "A1V"; opt.PerMark[sum] = "A0"; opt.MoveBlock(s0.Key, "x", 5, 5); opt.PerMark["PIKETIMI 1"] = "A2"; opt.StampMarks(p0, R);
        var s = new PlanSession(src, new PlanFile(), null, R); var (ok, t) = PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "level_set", ["name"] = "KATI 1", ["rename"] = "MEZANINI" }), "KATI 1", true); Assert.True(ok, t);
        var p1 = Build(src, s.File); Assert.True(opt.FollowMarks(p1, R)); var now = Pipeline.SlabSheets(p1, R, log, opt: none).Select(x => x.Key).ToList(); string key = Assert.Single(opt.Moves.Keys); o.WriteLine($"{s0.Key} → {key}");
        Assert.NotEqual(s0.Key, key); Assert.Contains(key, now); Assert.Contains("MEZANINI", key); Assert.Equal("A1V", opt.PerMark[key]); Assert.Equal("A2", opt.PerMark["PIKETIMI 1"]);
        Assert.Equal("A0", opt.PerMark[SlabSheet.Owner(PlanSheet.Floors(p1, R.For(p1.Info)).First(f => f.Levels.Any(l => l.Name == "MEZANINI")))]); Assert.True(opt.FollowMarks(p0, R)); Assert.Equal(s0.Key, opt.Moves.Keys.Single());
    }
}
