using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Raporti i Urimit, F.4 dhe F.5: hekuri i modeluar në Revit vjen si gjeometri e zhveshur (vija qendrore me grepa dhe harqe, pa pjesë, pa zona,
/// fitilat te radieri). I njëjti hekur duhet të japë të njëjtat rezultate si kur e vendosin rregullat.
/// </summary>
public class RevitRebarTests
{
    static P3 U(P3 a, P3 b) { var v = b - a; return v * (1 / v.Len); }

    /// <summary>Stafa e mbyllur si vija qendrore e Revit-it: grepat 135° në qoshen e parë; me <paramref name="arc"/> edhe harqet si korda.</summary>
    static List<P3> Hooked(List<P3> c, double d, bool arc)
    {
        int n = c.Count; var res = new List<P3>(); double l = 10 * d;
        var u = U(c[0], c[1]); var v = U(c[0], c[n - 1]); var diag = u + v; diag *= 1 / diag.Len;
        res.Add(c[0] + diag * l);
        for (int i = 0; i <= n; i++)
        {
            var b = c[i % n]; if (!arc) { res.Add(b); continue; }
            var t0 = U(b, c[(i - 1 + n) % n]); var t1 = U(b, c[(i + 1) % n]); double rr = 2.5 * d;
            for (int k = 0; k <= 3; k++) { double w = k / 3.0; res.Add(b + t0 * (rr * (1 - w) * (1 - w)) + t1 * (rr * w * w)); }
        }
        res.Add(c[0] + diag * l + v * (2 * d)); return res;
    }

    /// <summary>Projekti i armuar nga rregullat, i shkruar si vk_cad.json i Revit-it dhe i lexuar përsëri.</summary>
    static VkProject FromRevit(VkProject p, Urim r0, bool arc, List<string>? log = null)
    {
        var q = JsonSerializer.Deserialize<VkProject>(JsonSerializer.Serialize(p, VkJson.Options), VkJson.Options)!; int id = 900000; var r = r0.For(p.Info);
        var stacks = Columns.Stacks(q, r);
        foreach (var x in q.Elements.SelectMany(e => e.Rebar))
        {
            bool st = x.Role == BarRole.Stirrup;
            if (st && x.Curve.Count is >= 4 and <= 9 && (x.Curve[0] - x.Curve[^1]).Len < 1) x.Curve = Hooked(x.Curve.Take(x.Curve.Count - 1).ToList(), x.Dia, arc);
            x.Id = (id++).ToString(); x.Shape = st ? "stafe" : x.Curve.Count == 2 ? "drejt" : "tjeter";
            x.Mark = ""; x.Origin = ""; x.Part = ""; x.Zone = null; x.Comment = ""; x.Partition = "G1"; x.Group = 0; x.HooksAlternate = false;
        }
        foreach (var s in stacks.Where(s => s.Foundation is { Cat: Cat.Foundation or Cat.Slab }))
            foreach (var x in s.Storeys[0].Col.Rebar.Where(x => x.Role == BarRole.Long && x.Curve.Min(z => z.Z) < s.FoundTop - 50).ToList())
            {
                var c = x.Curve; int i = c.FindIndex(z => z.Z > s.FoundTop); if (i < 1) continue;
                var dir = (c[i] - c[i - 1]) * (1 / (c[i].Z - c[i - 1].Z)); var at = c[i - 1] + dir * (s.FoundTop - c[i - 1].Z);
                s.Foundation!.Rebar.Add(new RebarSet { Id = (id++).ToString(), Dia = x.Dia, Count = x.Count, Spacing = x.Spacing, Shape = "tjeter", Dist = x.Dist, Partition = "G1", Curve = c.Take(i).Append(at + dir * r.Lap(x.Dia)).ToList() });
                x.Curve = new[] { at }.Concat(c.Skip(i)).ToList(); x.Length = 0;
            }
        var f = Path.GetTempFileName();
        try { File.WriteAllText(f, JsonSerializer.Serialize(q, VkJson.Options)); return Pipeline.Load(f, null, log ?? new()); }
        finally { File.Delete(f); }
    }

    static VkProject Demo_(string name) => name switch
    {
        "Build" => Demo.Build(3), "Walls" => Demo.Walls(2), "BeamLevels" => Demo.BeamLevels(), "Raft" => Demo.Raft(3), "Plans" => Demo.Plans(),
        "Footings" => Demo.Footings(2), _ => throw new ArgumentException(name),
    };

    static List<string> Bad(VkProject p, Urim r) => Checker.Run(p, r).Where(c => c.Cat is Cat.Column or Cat.Wall or Cat.Beam)
        .SelectMany(c => (c.HasRebar ? Array.Empty<string>() : new[] { $"{c.Mark} {c.Level} {c.Where}: pa armim" }).Concat(c.Lines.Where(l => !l.Ok).Select(l => $"{c.Mark} {c.Level} {c.Where}: {l.Name} {l.Value} {l.Limit}"))).ToList();

    [Theory]
    [InlineData("Build", false)]
    [InlineData("Build", true)]
    [InlineData("Walls", true)]
    [InlineData("BeamLevels", true)]
    [InlineData("Raft", true)]
    [InlineData("Plans", true)]
    [InlineData("Footings", false)]
    public void The_same_bars_from_revit_give_the_same_checks(string demo, bool arc)
    {
        var r = new Urim { RevitRebar = true }; var p = Demo_(demo); Pipeline.Detail(p, r, new());
        Assert.Empty(Bad(p, r));
        var log = new List<string>(); var q = FromRevit(p, r, arc, log);
        Assert.True(q.Elements.Where(e => e.Cat is Cat.Column or Cat.Beam or Cat.Wall).Any(e => e.Rebar.Count > 0));
        Pipeline.Detail(q, r, log);
        var bad = Bad(q, r); Assert.True(bad.Count == 0, string.Join("\n", bad.Take(12)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hooked_stirrup_becomes_a_closed_ring_with_the_same_corners(bool arc)
    {
        foreach (var ring in new[]
        {
            new List<P3> { new(0, 0, 100), new(340, 0, 100), new(340, 540, 100), new(0, 540, 100) },
            new List<P3> { new(0, 0, 100), new(600, 0, 100), new(600, 200, 100), new(200, 200, 100), new(200, 700, 100), new(0, 700, 100) },
            new List<P3> { new(200, 0, 100), new(400, 0, 100), new(600, 200, 100), new(600, 400, 100), new(400, 600, 100), new(200, 600, 100), new(0, 400, 100), new(0, 200, 100) },
        })
        {
            var x = new RebarSet { Dia = 8, Count = 5, Spacing = 100, Shape = "stafe", Dist = new P3(0, 0, 400), Length = 1950, Curve = Hooked(ring, 8, arc) };
            RevitRebar.Loop(x);
            Assert.Equal(ring.Count + 1, x.Curve.Count); Assert.True((x.Curve[0] - x.Curve[^1]).Len < 0.01);
            Assert.All(ring, c => Assert.Contains(x.Curve, q => (q - c).Len < 1)); Assert.Equal(1950, x.BarLength);
        }
    }

    [Fact]
    public void Round_hoop_stays_round_and_a_two_hook_tie_becomes_an_open_link()
    {
        var c = Enumerable.Range(0, 25).Select(k => new P3(200 * Math.Cos(k * Math.PI / 12), 200 * Math.Sin(k * Math.PI / 12), 0)).ToList();
        var o = new RebarSet { Dia = 8, Count = 1, Shape = "stafe", Curve = c.ToList() }; RevitRebar.Loop(o); Assert.Equal(25, o.Curve.Count); Assert.Equal("stafe", o.Shape);
        var t = new RebarSet { Dia = 8, Count = 1, Shape = "stafe", Curve = new() { new(50, 50, 0), new(0, 0, 0), new(0, 400, 0), new(50, 350, 0) } };
        double len = t.BarLength; RevitRebar.Loop(t); Assert.Equal("C", t.Shape); Assert.Equal(2, t.Curve.Count); Assert.Equal(len, t.BarLength, 3);
    }

    /// <summary>Kolona e parë e demos me hekur "nga Revit-i", para leximit.</summary>
    static (VkProject P, Element Col) OneColumn()
    {
        var p = Demo.Build(2); var r = new Urim { RevitRebar = true }; Pipeline.Detail(p, r, new());
        foreach (var e in p.Elements) foreach (var x in e.Rebar) { x.Origin = ""; x.Part = ""; x.Zone = null; x.Partition = ""; x.Comment = ""; x.HooksAlternate = false; }
        return (p, Columns.Stacks(p, r)[0].Storeys[0].Col);
    }

    [Fact]
    public void Two_interleaved_sets_with_turned_hooks_are_one_set_with_half_the_spacing()
    {
        var (p, col) = OneColumn();
        var st = col.Rebar.Where(x => x.Role == BarRole.Stirrup).OrderByDescending(x => x.Count).First(); int n = st.Count / 2 * 2; double s = st.Spacing;
        double n0 = col.Rebar.Count; var z = st.Curve;
        st.Count = n / 2; st.Spacing = 2 * s; st.Dist = new P3(0, 0, 2 * s * (n / 2 - 1));
        col.Rebar.Add(new RebarSet { Id = "b", Dia = st.Dia, Count = n / 2, Spacing = 2 * s, Shape = "stafe", Dist = st.Dist, Curve = z.Skip(2).Concat(z.Skip(1).Take(2)).Select(q => q + new P3(0, 0, s)).ToList() });
        RevitRebar.Normalize(p, new());
        Assert.Equal(n0, col.Rebar.Count); Assert.Equal(n, st.Count); Assert.Equal(s, st.Spacing, 3); Assert.Equal(s * (n - 1), st.Dist.Z, 3); Assert.True(st.HooksAlternate);
    }

    [Fact]
    public void Sets_distributed_downwards_are_read_from_the_bottom()
    {
        var (p, col) = OneColumn(); var st = col.Rebar.Where(x => x.Role == BarRole.Stirrup && x.Count > 2).First();
        double z0 = st.Curve[0].Z; var d = st.Dist; st.Curve = st.Curve.Select(q => q + d).ToList(); st.Dist = d * -1;
        RevitRebar.Normalize(p, new()); Assert.Equal(z0, st.Curve[0].Z, 3); Assert.Equal(d.Z, st.Dist.Z, 3);
    }

    [Fact]
    public void Column_bars_without_starters_in_the_foundation_get_a_clear_message()
    {
        var r = new Urim { RevitRebar = true }; var p = Demo.Build(2); Pipeline.Detail(p, r, new()); var log = new List<string>(); var q = FromRevit(p, r, false, log);
        Assert.Contains(log, l => l.Contains("fitilash"));
        var s = Columns.Stacks(q, r)[0]; var col = s.Storeys[0].Col; string id = col.Id;
        CheckLine? Line(string n) => Checker.Run(q, r, Cat.Column).First(c => c.Ids.Contains(id)).Lines.FirstOrDefault(l => l.Name == n);
        Assert.True(Line("Fitilat: mbivendosja mbi themel")!.Ok); Assert.True(Line("Ankorimi në themel")!.Ok); Assert.Null(Line("Fitilat te themeli"));
        // shkurto fitilat: mbivendosja nuk mjafton
        foreach (var x in col.Rebar.Where(x => x.Curve.Min(z => z.Z) < s.FoundTop - 50)) x.Curve[^1] = x.Curve[^1] with { Z = s.FoundTop + 400 };
        Assert.False(Line("Fitilat: mbivendosja mbi themel")!.Ok);
        // hiqi: del se mungojnë, jo një numër i pakuptimtë te ankorimi
        col.Rebar.RemoveAll(x => x.Curve.Min(z => z.Z) < s.FoundTop - 50);
        var miss = Line("Fitilat te themeli"); Assert.False(miss!.Ok); Assert.Contains("mungojnë", miss.Value); Assert.Null(Line("Ankorimi në themel"));
    }

    [Fact]
    public void Lapped_starters_are_counted_once_in_the_section()
    {
        var r = new Urim { RevitRebar = true }; var p = Demo.Build(2); Pipeline.Detail(p, r, new()); var q = FromRevit(p, r, false); var s = Columns.Stacks(q, r)[0]; var st = s.Storeys[0];
        int n = Columns.BarsAt(s, st, s.FoundTop + 2000).Count;
        Assert.Equal(n, Columns.BarsAt(s, st, s.FoundTop + 300).Count); Assert.Equal(2 * n, Columns.BarsAt(s, st, s.FoundTop + 300, laps: true).Count);
    }

    [Fact]
    public void Corbel_bars_modelled_in_revit_are_recognised()
    {
        var r = new Urim { RevitRebar = true }; var p = Demo.Models(1); Pipeline.Detail(p, r, new()); var q = FromRevit(p, r, true);
        List<string> Lines(VkProject x) => Checker.Run(x, r, Cat.Column).SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Konsola")).Select(l => $"{l.Name}|{l.Value}|{l.Ok}").ToList();
        Assert.NotEmpty(Lines(p)); Assert.Equal(Lines(p), Lines(q));
    }

    [Fact]
    public void Beam_sheets_show_every_stirrup_zone_with_its_spacing()
    {
        var r = new Urim { RevitRebar = true }; var p = Demo.Build(2); Pipeline.Detail(p, r, new()); var q = FromRevit(p, r, true); Pipeline.Detail(q, r, new());
        List<string> Texts(VkProject x) => Edit.ComponentKinds.All.First(k => k.Key == "traret").Sheets.SelectMany(g => g.Build(x, r, Drawing.SheetOptions.Auto, new()))
            .SelectMany(s => s.Content.Items.OfType<Drawing.Text>()).Select(t => t.S).Where(t => t.StartsWith("StØ") && t.Contains('/')).ToList();
        // hapi nga Revit-i është ai i modeluari (6.5 cm), jo ai nominal i rregullave (7.5 cm); zonat janë të njëjtat
        var a = Texts(p); var b = Texts(q); Assert.NotEmpty(a); Assert.Equal(a.Count, b.Count); Assert.DoesNotContain(b, t => t.Contains("/0"));
    }
}
