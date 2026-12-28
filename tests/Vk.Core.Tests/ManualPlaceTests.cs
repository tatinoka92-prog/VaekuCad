using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Hekuri me dorë ndjek elementin e vet kur ndryshojnë emrat e akseve dhe të kateve; ai që mbetet pa element thuhet.</summary>
public class ManualPlaceTests
{
    static readonly Urim R = Urim.Default;
    static ManualFile Hand(string at = "B/2") { var m = new ManualFile(); m.Columns.Add(new ManualSpec { Target = at, Level = "*", Long = "16Ø25", Section = "60x80" }); return m; }
    static ColumnStack At(VkProject p, string where) => Columns.Stacks(p, R.For(p.Info)).First(s => s.Where == where);
    static string Steel(VkProject p, string id)
    {
        var e = p.Elements.First(x => x.Id == id); var l = e.Rebar.Where(x => x.Role == BarRole.Long && x.Partition != ColumnDetailer.CapitalPartition).ToList();
        return $"{Math.Min(e.B, e.H) / 10:0}x{Math.Max(e.B, e.H) / 10:0} {l.Sum(x => x.Count)}Ø{l.Select(x => x.Dia).DefaultIfEmpty(0).Max()}";
    }
    static (VkProject P, List<string> Warn) Build(PlanSession s) { var b = PlanSession.Build(s.Source, s.File, R, s.ManualFor(s.File)); return (b.P, b.P.Manual.Orphans(b.P, R)); }
    static void Rename(PlanSession s, params (string From, string To)[] names) { foreach (var (f, t) in names) Assert.True(s.Do(PlanGrids.Rename(s.Live.Grids.First(g => g.Name == f), t)!).Ok); }
    static void Run(PlanSession s, string level, params JsonObject[] steps) { foreach (var x in steps) { var (ok, t) = PlanScript.Run(s, new JsonArray(x), level, true); Assert.True(ok, t); } }

    [Fact]
    public void Column_steel_follows_the_column_and_not_the_name_of_its_axes()
    {
        var src = Demo.Build(); string b2 = At(src, "B/2").Storeys[0].Col.Id, c2 = At(src, "C/2").Storeys[0].Col.Id, lv = src.Levels.OrderBy(l => l.Elev).First().Name;
        var plain = Build(new PlanSession(src, new PlanFile(), null, R)).P; string auto = Steel(plain, c2); Assert.DoesNotContain("16Ø25", auto);
        PlanSession S() => new(src, new PlanFile(), null, R, Hand());
        void Is(PlanSession s, string where) { var (p, w) = Build(s); Assert.Equal("60x80 16Ø25", Steel(p, b2)); Assert.Equal(auto, Steel(p, c2)); Assert.Empty(w); Assert.Equal(where, At(p, At(p, where).Where).Where); Assert.Equal(where, s.ManualFor(s.File).Columns[0].Target); }
        Is(S(), "B/2");
        var a = S(); Rename(a, ("B", "K")); Is(a, "K/2"); Assert.True(a.Undo()); Is(a, "B/2"); Assert.True(a.Redo()); Is(a, "K/2");
        var x = S(); Rename(x, ("B", "tmp"), ("C", "B"), ("tmp", "C")); Is(x, "C/2");       // B dhe C ndërrojnë emrat: hekuri nuk shkon te kolona fqinje
        foreach (int dx in new[] { 100, -100 })
        {
            var s = S(); Run(s, lv, new JsonObject { ["do"] = "move", ["ids"] = new JsonArray(b2), ["dx"] = dx, ["dy"] = 0 });
            var (p, w) = Build(s); Assert.Equal("60x80 16Ø25", Steel(p, b2)); Assert.Empty(w); Assert.NotEqual("B/2", s.ManualFor(s.File).Columns[0].Target);
        }
    }

    [Fact]
    public void Saved_names_go_on_from_the_new_model()
    {
        // riemërtimi ruhet; hekuri i ruajtur ka emrin e ri dhe kolonën, dhe një riemërtim i dytë e gjen përsëri
        var src = Demo.Build(); string b2 = At(src, "B/2").Storeys[0].Col.Id; var s = new PlanSession(src, new PlanFile(), null, R, Hand()); Rename(s, ("B", "K"));
        var man = s.ManualFor(s.File); s.Saved(); s.Use(R, man); Assert.Same(man, s.ManualFor(s.File));
        var read = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(man, VkJson.Options), VkJson.Options)!; Assert.Contains(b2, Assert.Single(read.Columns[0].Places!).Ids);
        var t = new PlanSession(src, s.File, null, R, read); Rename(t, ("K", "Z")); Assert.Equal("Z/2", t.ManualFor(t.File).Columns[0].Target); Assert.Equal("60x80 16Ø25", Steel(Build(t).P, b2));
        // modeli i ri nga Revit-i me akse të tjera: i njëjti element, emër tjetër
        var next = Demo.Build(); foreach (var g in next.Grids.Where(g => g.Name == "B")) g.Name = "Q"; var log = new List<string>(); Pipeline.Detail(next, R, log, read.Clone()); Assert.Equal("60x80 16Ø25", Steel(next, b2)); Assert.Equal("Q/2", next.Manual.Columns[0].Target);
    }

    [Fact]
    public void Old_files_without_places_are_read_by_name()
    {
        var p = Demo.Build(); string b2 = At(p, "B/2").Storeys[0].Col.Id; var m = JsonSerializer.Deserialize<ManualFile>("""{"columns":[{"target":"b/2","level":"*","long":"16Ø25","section":"60x80"},{"target":"*","level":"KATI 9","stirrups":"Ø10/10"}]}""", VkJson.Options)!;
        Pipeline.Detail(p, R, new(), m); Assert.Equal("60x80 16Ø25", Steel(p, b2)); Assert.Same(m, p.Manual); Assert.Contains(b2, m.Columns[0].Places![0].Ids); Assert.Null(m.Columns[1].Places);
        var w = Assert.Single(m.Orphans(p, R)); Assert.Contains("KATI 9", w);
    }

    [Fact]
    public void A_type_keeps_all_its_columns()
    {
        var src = Demo.Build(); var m = new ManualFile(); m.Columns.Add(new ManualSpec { Target = "B/2", Locations = { "C/2", "B/3" }, Long = "16Ø25", Section = "60x80" }); string[] ids = { "B/2", "C/2", "B/3" };
        ids = ids.Select(w => At(src, w).Storeys[0].Col.Id).ToArray(); var s = new PlanSession(src, new PlanFile(), null, R, m); Rename(s, ("B", "tmp"), ("C", "B"), ("tmp", "C"));
        var c = s.ManualFor(s.File).Columns[0]; Assert.Equal(new[] { "C/2", "B/2", "C/3" }, c.Locations.Prepend(c.Target)); var p = Build(s).P; Assert.All(ids, i => Assert.Equal("60x80 16Ø25", Steel(p, i)));
    }

    [Fact]
    public void Steel_without_its_column_waits_and_is_said()
    {
        var src = Demo.Build(); var st = At(src, "B/2"); string c2 = At(src, "C/2").Storeys[0].Col.Id; string auto = Steel(Build(new PlanSession(src, new PlanFile(), null, R)).P, c2);
        var s = new PlanSession(src, new PlanFile(), null, R, Hand());
        // çdo kat ka planin e vet
        foreach (var id in st.Storeys.Select(t => t.Col.Id)) if (s.Live.Elements.Any(e => e.Id == id)) Assert.Contains(src.Levels, l => PlanScript.Run(s, new JsonArray(new JsonObject { ["do"] = "delete", ["ids"] = new JsonArray(id) }), l.Name, true).Item1);
        var (p, w) = Build(s);
        Assert.DoesNotContain(p.Elements, e => e.Id == st.Storeys[0].Col.Id); Assert.Equal("hekuri me dorë për B/2 nuk gjeti kolonë", Assert.Single(w)); Assert.Contains(Pipeline.ModelWarnings(p, R), x => x.StartsWith(Pipeline.Warn + "hekuri me dorë për B/2 nuk gjeti kolonë"));
        // aksi B merr emrin e C-së: kolona që tani quhet B/2 nuk e merr hekurin e tjetrës; pas zbrapsjes ai kthehet te e veta
        Rename(s, ("B", "tmp"), ("C", "B")); p = Build(s).P; Assert.Equal(auto, Steel(p, c2)); Assert.Single(s.ManualFor(s.File).Columns); var man = s.ManualFor(s.File); s.Saved(); s.Use(R, man);
        while (s.Undo()) { } Assert.Empty(s.File.Ops); (p, w) = Build(s); Assert.Equal("60x80 16Ø25", Steel(p, st.Storeys[0].Col.Id)); Assert.Empty(w); Assert.Equal("B/2", s.ManualFor(s.File).Columns[0].Target);
    }

    [Fact]
    public void Wall_steel_follows_the_storey()
    {
        var src = Demo.Walls(); var p0 = PlanSession.Build(src, new PlanFile(), R, new ManualFile()).P; var st = Walls.Build(p0, R).Stacks.Where(x => x.Storeys.Count >= 4).OrderBy(x => x.Storeys[0].Z0).First();
        var k = st.Storeys[3]; var ids = k.Els.Select(e => e.Id).ToHashSet(); var lv = src.Levels.OrderBy(l => l.Elev).ToList(); string below = lv[lv.FindIndex(l => l.Name == k.BaseName) - 1].Name;
        PlanSession S() { var m = new ManualFile(); m.Walls.Add(new HandWall { Key = WallDetailer.Key(st), Label = "muri", Levels = { new HandWallLevel { Level = k.BaseName, Dv = 25 } } }); return new(src, new PlanFile(), null, R, m); }
        void Is(PlanSession s, string level)
        {
            var (p, w) = Build(s); Assert.Empty(w); Assert.Equal(level, s.ManualFor(s.File).Walls[0].Levels.Single().Level);
            bool Has(Element e) => e.Rebar.Any(x => x.Part == "V" && x.Dia == 25);
            Assert.All(p.Elements.Where(e => ids.Contains(e.Id)), e => Assert.True(Has(e))); Assert.All(p.Elements.Where(e => e.Cat == Cat.Wall && !ids.Contains(e.Id)), e => Assert.False(Has(e), e.Id));
        }
        Is(S(), k.BaseName);
        var a = S(); Run(a, below, new JsonObject { ["do"] = "level_set", ["name"] = k.BaseName, ["rename"] = "KATI X" }); Is(a, "KATI X"); Assert.True(a.Undo()); Is(a, k.BaseName);
        // një kat i ri poshtë tij dhe emrat me radhë: kati i murit quhet ndryshe, dhe emrin e tij të vjetër e ka kati i ri
        var b = S(); Run(b, below, new JsonObject { ["do"] = "level_add", ["above"] = below, ["h"] = 300 }, new JsonObject { ["do"] = "level_names" }); string now = b.ManualFor(b.File).Walls[0].Levels.Single().Level; Assert.NotEqual(k.BaseName, now); Is(b, now);
        // pa emrin e ri (hekuri i lexuar me një model tjetër): thuhet
        var q = Demo.Walls(); foreach (var l in q.Levels.Where(l => l.Name == k.BaseName)) l.Name = "TJETËR"; Pipeline.Detail(q, R, new(), S().ManualFor(new PlanFile())); Assert.Contains(k.BaseName, Assert.Single(q.Manual.Orphans(q, R)));
    }

    [Fact]
    public void Beam_and_slab_steel_without_a_place_is_said()
    {
        var src = Demo.Build(); var p0 = PlanSession.Build(src, new PlanFile(), R, new ManualFile()).P; var ln = Beams.Lines(p0).First(l => l.Spans.Count > 2); var slab = src.Elements.FirstOrDefault(e => e.Cat == Cat.Slab);
        var m = new ManualFile(); m.Beams.Add(new HandBeam { Key = BeamDetailer.Key(ln), Label = "T9", Spans = ln.Spans.Count, Stirrups = { new HandStirrups { Span = 0 } } });
        Assert.Empty(m.Orphans(p0, R)); m.Beams[0].Spans++; Assert.Contains("nuk vlen më", Assert.Single(m.Orphans(p0, R))); m.Beams[0].Key = "s'ka"; Assert.Contains("T9 nuk gjeti traun", Assert.Single(m.Orphans(p0, R)));
        m = new ManualFile(); m.Slabs.Add(new HandSlab { Key = "s'ka", Label = "S-01", Gone = { new SlabMark() } }); Assert.Contains("S-01 nuk gjeti soletën", Assert.Single(m.Orphans(p0, R)));
        if (slab is not null) { m.Slabs[0].Key = slab.Id; Assert.Empty(m.Orphans(p0, R)); }
        // akset e reja nuk e prekin traun: çelësi është elementi
        m = new ManualFile(); m.Beams.Add(new HandBeam { Key = BeamDetailer.Key(ln), Spans = ln.Spans.Count, Stirrups = { new HandStirrups { Span = 0 } } });
        var s = new PlanSession(src, new PlanFile(), null, R, m); foreach (var g in src.Grids.Select(g => g.Name).ToList()) Rename(s, (g, "R" + g)); Assert.Empty(Build(s).Warn);
    }
}
