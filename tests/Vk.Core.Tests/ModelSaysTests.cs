using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Çfarë i thotë programi përdoruesit: ndryshimet e planit që nuk u zbatuan, elementet e modeluara dy herë, dhe numrat me pikë në çdo gjuhë.</summary>
public class ModelSaysTests
{
    static readonly Urim R = Urim.Default;
    static Element Copy(Element e, string id) { var c = JsonSerializer.Deserialize<Element>(JsonSerializer.Serialize(e, VkJson.Options), VkJson.Options)!; c.Id = id; return c; }

    // ------------------------------------------------------------------------------------------------ ndryshimet e planit

    static void Run(PlanSession s, string level, JsonObject step) { var (ok, t) = PlanScript.Run(s, new JsonArray(step), level, true); Assert.True(ok, t); }

    [Fact]
    public void A_change_that_no_longer_applies_is_said_and_the_undo_is_not_refused()
    {
        var src = Demo.Build(); var lv = src.Levels.OrderBy(l => l.Elev).ToList(); var c = src.Elements.First(e => e.Cat == Cat.Column); var s = new PlanSession(src, new PlanFile(), null, R);
        // modeli i ri nuk e ka më elementin e ndryshuar
        s.Do(new PlanOp { Kind = PlanKinds.Move, Ids = { c.Id }, Dx = 100, Text = "K1 u zhvendos" }); Assert.Single(s.File.Ops); Assert.Empty(s.Live.Skipped); Assert.Equal("", s.RemovedNote);
        var next = Demo.Build(); next.Elements.RemoveAll(e => e.Id == c.Id); var log = new List<string>(); var p = PlanSession.Geometry(next, s.File, log);
        Assert.Contains("'K1 u zhvendos' (elementi nuk gjendet në model)", Assert.Single(p.Skipped)); Assert.Contains(log, l => l.StartsWith("Plani: ndryshimi 'K1 u zhvendos' u kalua: "));
        var w = Assert.Single(Pipeline.ModelWarnings(p, R), x => x.Contains("ndryshim i planit")); Assert.StartsWith(Pipeline.Warn + "1 ndryshim i planit nuk u zbatua: 'K1 u zhvendos'", w);
        var b = PlanSession.Build(next, s.File, R, new ManualFile()); Assert.Single(b.P.Skipped); Assert.DoesNotContain(Pipeline.ModelWarnings(PlanSession.Build(src, s.File, R, new ManualFile()).P, R), x => x.Contains("ndryshim i planit"));
        // shumë njëherësh: tre të parat dhe numri
        Assert.EndsWith("; dhe 2 të tjera", PlanEdit.SkippedText(new[] { "'a' (x)", "'b' (x)", "'c' (x)", "'d' (x)", "'e' (x)" })); Assert.StartsWith("5 ndryshime të planit nuk u zbatuan: 'a' (x); ", PlanEdit.SkippedText(new[] { "'a' (x)", "'b' (x)", "'c' (x)", "'d' (x)", "'e' (x)" }));
    }

    [Fact]
    public void Taking_back_an_early_change_says_what_no_longer_holds()
    {
        // aksi i riemërtuar, pastaj një ndryshim mbi emrin e ri: pa të parin i dyti nuk ka mbi çfarë të zbatohet
        var src = Demo.Build(); var s = new PlanSession(src, new PlanFile(), null, R); Assert.True(s.Do(PlanGrids.Rename(s.Live.Grids.First(g => g.Name == "B"), "K")!).Ok); Assert.True(s.Do(PlanGrids.Rename(s.Live.Grids.First(g => g.Name == "K"), "Q")!).Ok);
        Assert.Equal(1, s.Remove(0)); Assert.Single(s.File.Ops); Assert.Equal(new[] { "'Aksi K quhet Q' (asnjë aks nuk ndryshon)" }, s.Live.Skipped);
        Assert.Equal("Pa të, 1 ndryshim i planit nuk u zbatua: 'Aksi K quhet Q' (asnjë aks nuk ndryshon). Mbeten te lista; Ctrl+Z e kthen si ishte.", s.RemovedNote);
        Assert.True(s.Undo()); Assert.Empty(s.Live.Skipped); Assert.Contains(s.Live.Grids, g => g.Name == "Q");
        // kthimi i një ndryshimi të pavarur nuk thotë asgjë
        var c = src.Elements.First(e => e.Cat == Cat.Column); s.Do(new PlanOp { Kind = PlanKinds.Move, Ids = { c.Id }, Dx = 100, Text = "K1" }); Assert.Equal(1, s.Remove(s.File.Ops.Count - 1)); Assert.Equal("", s.RemovedNote);
    }

    // ------------------------------------------------------------------------------------------------ dy herë në të njëjtin vend

    [Fact]
    public void Elements_modelled_twice_are_said()
    {
        foreach (var d in new[] { Demo.Build(), Demo.Walls(), Demo.Plans(), Demo.Towers(), Demo.Beams() }) Assert.Empty(SamePlace.Warnings(d));
        var p = Demo.Build(); var cols = p.Of(Cat.Column).Take(6).ToList(); var beam = p.Of(Cat.Beam).First();
        foreach (var c in cols) p.Elements.Add(Copy(c, c.Id + "x")); p.Elements.Add(Copy(cols[0], "tri"));
        // trau i kthyer nga ana tjetër dhe 1 cm larg është i njëjti; ai 5 cm larg jo
        var b = Copy(beam, "bx"); (b.P1, b.P2) = (beam.P2 + new P3(10, 0, 0), beam.P1); p.Elements.Add(b); var far = Copy(beam, "by"); far.P1 += new P3(0, 50, 0); far.P2 += new P3(0, 50, 0); p.Elements.Add(far);
        var g = SamePlace.Find(p, Cat.Column); Assert.Equal(6, g.Count); Assert.Equal(new[] { cols[0].Id, cols[0].Id + "x", "tri" }, g.Single(x => x.Count == 3).Select(e => e.Id)); Assert.Equal(new[] { beam.Id, "bx" }, Assert.Single(SamePlace.Find(p, Cat.Beam)).Select(e => e.Id));
        var w = Pipeline.ModelWarnings(p, R).Where(x => x.Contains("të njëjtin vend")).ToList(); Assert.Equal(2, w.Count); Assert.StartsWith(Pipeline.Warn + "7 kolona janë në të njëjtin vend me një tjetër: ", w[0]); Assert.Contains($"(id {cols[0].Id} dhe {cols[0].Id}x dhe tri)", w[0]); Assert.Contains("; dhe 2 vende të tjera", w[0]); Assert.StartsWith(Pipeline.Warn + "1 tra është në", w[1]);
    }

    [Fact]
    public void Two_arcs_between_the_same_ends_are_two_beams()
    {
        Element Arc(string id, double y) => new() { Id = id, Cat = Cat.Beam, B = 250, H = 500, P1 = new P3(0, 0, 3000), P2 = new P3(6000, 0, 3000), Path = new() { new P3(0, 0, 3000), new P3(3000, y, 3000), new P3(6000, 0, 3000) } };
        var p = new VkProject(); p.Elements.Add(Arc("a", 3000)); p.Elements.Add(Arc("b", -3000)); Assert.Empty(SamePlace.Find(p, Cat.Beam)); p.Elements.Add(Arc("c", 3000)); Assert.Single(SamePlace.Find(p, Cat.Beam));
    }

    // ------------------------------------------------------------------------------------------------ numrat me pikë

    static T Comma<T>(Func<T> f)
    {
        // si gjuha shqipe: presje për dhjetoret, hapësirë për mijëshet
        var was = CultureInfo.CurrentCulture; var c = (CultureInfo)CultureInfo.InvariantCulture.Clone(); c.NumberFormat.NumberDecimalSeparator = ","; c.NumberFormat.NumberGroupSeparator = " "; CultureInfo.CurrentCulture = c;
        try { Assert.Equal("1,5", 1.5.ToString()); return f(); } finally { CultureInfo.CurrentCulture = was; }
    }

    [Fact]
    public void Texts_and_checks_are_the_same_in_every_language()
    {
        static List<string> All()
        {
            var res = new List<string>();
            foreach (var p in new[] { Demo.Build(), Demo.Walls(), Demo.StairTypes() })
            {
                var log = new List<string>(); Pipeline.Detail(p, R, log, new ManualFile()); res.AddRange(Pipeline.Check(p, R, log).Select(c => JsonSerializer.Serialize(c, VkJson.Options))); res.AddRange(log);
                res.AddRange(p.Chosen.SelectMany(k => k.Value.Select(x => $"{k.Key} {x.Key} {x.Value}"))); res.AddRange(Pipeline.ModelWarnings(p, R)); p.Grids.Clear(); res.AddRange(Columns.Stacks(p, R.For(p.Info)).Select(s => s.Where));
            }
            return res.Order(StringComparer.Ordinal).ToList();      // zgjedhjet mblidhen nga disa fije: radha e tyre ndryshon nga një herë te tjetra
        }
        var a = All(); Assert.Contains(a, x => System.Text.RegularExpressions.Regex.IsMatch(x, @"\d\.\d")); Assert.Equal(a, Comma(All));
    }

    [Theory]
    [InlineData(3)] [InlineData(4000)]
    public void Interpolated_texts_keep_width_format_and_length(int n)
    {
        // projekti i testeve ka të njëjtin InvariantText.cs: tekstet këtu shkruhen si te Vk.Core
        string s = new('x', n); object? none = null; string? empty = null; Cat cat = Cat.Beam; DateTime t = new(2026, 3, 4); double v = 1.5, big = 1234.567; int? no = null, yes = 7;
        Assert.Equal("[" + s + "||" + s + "]", Comma(() => $"[{s}|{none}{empty}{no}|{s}]"));
        Assert.Equal("1234.6|  1.50|1.5   |ab   |   ab|Beam|04.03.2026|True|x|7|{}", Comma(() => $"{big:0.0}|{v,6:0.00}|{v,-6}|{"ab",-5}|{"ab",5}|{cat}|{t:dd.MM.yyyy}|{true}|{'x'}|{yes}|{{}}"));
        Assert.Equal("(1.5, 2, 3)", Comma(() => $"{new P3(1.5, 2, 3)}")); Assert.Equal(string.Concat(Enumerable.Repeat("0.25;", 500)), Comma(() => string.Concat(Enumerable.Range(0, 500).Select(_ => $"{0.25};"))));
        Assert.Equal(new string(' ', 300) + "a", $"{"a",301}"); Assert.Equal("a" + new string(' ', 300), $"{"a",-301}");
    }
}
