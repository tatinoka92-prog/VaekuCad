using System.Text.Json;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Optimizo fletët në A3 / A2 / A1" (Urimi): çdo lloj flete rregullohet në formatin e zgjedhur, pa humbur asgjë.</summary>
public class SheetFitTests
{
    static VkProject Project(string demo)
    {
        var p = demo switch
        {
            "walls" => Demo.Walls(), "beams" => Demo.Beams(3), "footings" => Demo.Footings(4), "stairs" => Demo.StairTypes(), "joists" => Demo.Joists(), "models" => Demo.Models(5), _ => Demo.Build(4),
        };
        Pipeline.Detail(p, new Urim(), new List<string>()); return p;
    }
    static List<Sheet> Sheets(VkProject p, string prefix, SheetOptions opt, out FitReport? rep)
    {
        FitReport? got = null; opt.OnFit = x => got = x; var kind = SheetKinds.All.First(k => k.Prefixes.Contains(prefix + "-")); var log = new List<string>();
        var l = kind == SheetKinds.Slabs ? Pipeline.SlabSheets(p, new Urim(), log, opt: opt, only: prefix) : kind.Build(p, new Urim(), opt, log); opt.OnFit = null; rep = got; return l;
    }
    static SheetOptions In(string prefix, string? target) { var o = new SheetOptions(); o.SetFit(prefix, target); return o; }
    /// <summary>Fleta si vizatim: çdo gjë përveç kodit.</summary>
    static string Look(Sheet s) => $"{s.Format.Name}|{s.Scales}|{s.Key}|" + string.Join("\n", s.Content.Items);
    static List<string> Texts(IEnumerable<Sheet> l) => l.SelectMany(s => s.Content.Items.OfType<Text>()).Select(t => t.S).ToList();

    [Theory]
    [InlineData("build", "K-K", "A3")]
    [InlineData("build", "K-SP", "A3")]
    [InlineData("build", "K-KP", "A3")]
    [InlineData("build", "K-TH", "A3")]
    [InlineData("build", "K-PR", "A3")]
    [InlineData("beams", "K-B", "A3")]
    [InlineData("beams", "K-B", "A1")]
    [InlineData("walls", "K-M", "A2")]
    [InlineData("walls", "K-M", "A3")]
    [InlineData("footings", "K-TH", "A1")]
    [InlineData("stairs", "K-SH", "A3")]
    [InlineData("joists", "K-ST", "A2")]
    [InlineData("models", "K-K", "A1")]
    public void Every_sheet_takes_the_format_inside_the_frame_without_overlaps(string demo, string prefix, string target)
    {
        var p = Project(demo); var l = Sheets(p, prefix, In(prefix, target), out var rep); Assert.NotNull(rep); Assert.NotEmpty(l);
        Assert.Equal(l.Select(s => s.Code), rep!.After.Select(x => x.Code)); Assert.Equal(prefix, rep.Prefix); var big = rep.Misfit.Select(x => x.Code).ToHashSet();
        foreach (var s in l)
        {
            if (!big.Contains(s.Code)) Assert.Equal(SheetFit.Class(SheetFit.Of(target, false)), SheetFit.Class(s.Format));
            else Assert.True(SheetFit.Class(s.Format) < SheetFit.Class(SheetFit.Of(target, false)), s.Code);   // më e madhe, jo e prerë
            var a = s.Format.Area.Inflate(1.5); var e = s.Content.Extents; Assert.True(e.MinX >= a.MinX && e.MinY >= a.MinY && e.MaxX <= a.MaxX && e.MaxY <= a.MaxY, $"{s.Code} {s.Key}: {e} jashtë {a}");
            var b = s.Content.BlockBoxes().Where(x => !x.Key.Contains("vendndodhja", StringComparison.OrdinalIgnoreCase)).ToList();
            // (kutia e një nyjeje te K11 prek kutinë e prerjes edhe te fleta e zakonshme, pa u prekur vijat)
            for (int i = 0; i < b.Count; i++) for (int j = i + 1; j < b.Count; j++) Assert.False(!(b[i].Key + b[j].Key).Contains("nyja") && b[i].Value.Inflate(-1.5).Overlaps(b[j].Value.Inflate(-1.5)), $"{s.Code}: {b[i].Key} mbi {b[j].Key}");
        }
        Assert.Empty(big);
        // numrat me radhë, çelësat një herë secili
        var no = l.Select(s => int.Parse(s.Code[(s.Code.LastIndexOf('-') + 1)..])).ToList(); Assert.Equal(Enumerable.Range(no[0], no.Count), no); Assert.Equal(l.Count, l.Select(s => s.Key).Distinct().Count());
    }

    [Theory]
    [InlineData("walls", "K-M", "A3")]
    [InlineData("beams", "K-B", "A3")]
    [InlineData("build", "K-K", "A3")]
    [InlineData("stairs", "K-SH", "A3")]
    [InlineData("walls", "K-M", "A1")]
    [InlineData("walls", "K-M", "A2")]
    [InlineData("models", "K-K", "A3")]
    [InlineData("joists", "K-ST", "A3")]
    [InlineData("footings", "K-TH", "A3")]
    public void Nothing_is_lost(string demo, string prefix, string target)
    {
        var p = Project(demo); var was = Sheets(p, prefix, new SheetOptions(), out _); var now = Sheets(p, prefix, In(prefix, target), out _);
        Assert.Equal(was.SelectMany(s => s.Owners).Distinct().Order(), now.SelectMany(s => s.Owners).Distinct().Order());
        var had = SheetFit.Count(was); var has = SheetFit.Count(now); foreach (var (k, n) in had) Assert.True(has.GetValueOrDefault(k) >= n, $"{k}: {has.GetValueOrDefault(k)} nga {n}");   // pamjet, prerjet, detajet
        static List<string> Main(IEnumerable<Sheet> l) => Texts(l).Where(t => t.StartsWith("PRERJA ", StringComparison.Ordinal) || t.StartsWith("ELEMENTI – ", StringComparison.Ordinal)).Select(t => t.Split(" – ")[0] == "ELEMENTI" ? t.Replace(" (vazhdim)", "") : t.Split(" (")[0]).Distinct().Order().ToList();
        foreach (var t in Main(was)) Assert.Contains(Main(now), x => x == t || x.StartsWith(t, StringComparison.Ordinal) || x.EndsWith(t, StringComparison.Ordinal));
        // çdo tabelë ka titullin e saj, edhe kur vazhdon te fleta tjetër
        foreach (var s in now) foreach (var b in s.Content.BlockBoxes().Keys.Where(k => k.StartsWith("tabel", StringComparison.OrdinalIgnoreCase)))
            Assert.Contains(s.Content.Items.OfType<Text>().Where(t => t.Blk == b), t => t.S.Any(char.IsLetter) && t.S != "(vazhdim)" && t.S.Length > 5);
    }

    [Fact]
    public void Without_a_format_nothing_changes_and_Auto_removes_it()
    {
        var p = Project("walls"); var a = Sheets(p, "K-M", new SheetOptions(), out var none); var o = In("K-M", "A2"); Assert.Null(none); Assert.Equal("A2", o.FitFor("K-M"));
        o.SetFit("K-M", null); Assert.Null(o.FitFor("K-M")); Assert.Empty(o.Fit); Assert.Equal(a.Select(Look), Sheets(p, "K-M", o, out _).Select(Look));
        o.SetFit("K-M", "a3"); Assert.Equal("A3", o.FitFor("k-m")); o.SetFit("K-M", "Auto"); Assert.Null(o.FitFor("K-M")); o.SetFit("K-M", "B5"); Assert.Null(o.FitFor("K-M"));
    }

    [Fact]
    public void The_format_is_saved_and_the_plans_keep_theirs_in_the_plan_notes()
    {
        var o = In("K-B", "A3"); o.SetFit("K-SP", "A2"); Assert.False(o.Fit.ContainsKey("K-SP")); Assert.Equal("A2", o.Plan!.Fit);
        var q = JsonSerializer.Deserialize<SheetOptions>(JsonSerializer.Serialize(o, VkJson.Options), VkJson.Options)!; Assert.Equal("A3", q.FitFor("K-B")); Assert.Equal("A2", q.FitFor("K-SP"));
        var n = q.NoFit(); Assert.Null(n.FitFor("K-B")); Assert.Null(n.FitFor("K-SP")); Assert.Equal("A2", q.FitFor("K-SP"));   // kopja nuk e prek origjinalin
        q.SetFit("K-SP", null); Assert.Null(q.Plan); Assert.DoesNotContain("\"fit\"", JsonSerializer.Serialize(new PlanNotes(), VkJson.Options), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Sheets_arranged_by_hand_stay_as_they_are()
    {
        var p = Project("walls"); var o = new SheetOptions(); var was = Sheets(p, "K-M", o, out _); var m1 = was.First(s => s.Key == "M1"); var block = m1.Content.BlockBoxes().Keys.First(k => k.StartsWith("tabela", StringComparison.Ordinal));
        o.MoveBlock("M1", block, 0, -12); var hand = Sheets(p, "K-M", o, out _).First(s => s.Key == "M1"); o.SetFit("K-M", "A3");
        var l = Sheets(p, "K-M", o, out var rep); var now = l.First(s => s.Key == "M1"); Assert.Equal(Look(hand), Look(now)); Assert.Equal(SheetFit.ByHand, rep!.After.First(x => x.Key == "M1").How);
        // edhe elementi me formatin e vet
        var q = In("K-M", "A3"); q.PerMark["M2"] = "A1V"; Assert.Equal(Formats.A1V.Name, Sheets(p, "K-M", q, out _).First(s => s.Key == "M2").Format.Name);
    }

    [Fact]
    public void A_block_moved_on_the_new_sheet_stays_there_and_does_not_touch_the_old_one()
    {
        var p = Project("walls"); var o = In("K-M", "A3"); var l = Sheets(p, "K-M", o, out _); var s = l.First(x => x.Key == "M1"); Assert.NotEqual(s.Key, s.EditKey);
        var (name, box) = s.Content.BlockBoxes().First(k => k.Key == "pamja"); o.MoveBuilt(s, name, 20, 5);
        var again = Sheets(p, "K-M", o, out _); Assert.Equal(l.Select(x => (x.Code, x.Key, x.Format.Name)), again.Select(x => (x.Code, x.Key, x.Format.Name)));   // fleta mbetet në A3
        var at = again.First(x => x.Key == "M1"); var b = at.Content.BlockBoxes()[name]; Assert.Equal(box.MinX + 20, b.MinX, 1); Assert.Equal(box.MinY + 5, b.MinY, 1); Assert.True(o.HasEdits(at));
        o.SetFit("K-M", null); var auto = Sheets(p, "K-M", o, out _).First(x => x.Key == "M1"); Assert.False(o.HasEdits(auto)); Assert.Equal(Look(Sheets(p, "K-M", new SheetOptions(), out _).First(x => x.Key == "M1")), Look(auto));
        o.SetFit("K-M", "A3"); Assert.Equal(Look(at), Look(Sheets(p, "K-M", o, out _).First(x => x.Key == "M1")));   // kthehet kur kthehet formati
    }

    [Fact]
    public void Pieces_stay_with_their_wall_and_the_basement_has_its_own_sheets()
    {
        var p = Project("walls"); foreach (var t in new[] { "A3", "A2", "A1" }) foreach (var s in Sheets(p, "K-M", In("K-M", t), out _))
        {
            if (s.Owners.Contains(Components.Basement)) Assert.Equal(new[] { Components.Basement }, s.Owners.Distinct());
            if (s.Key.Contains(" (")) Assert.Single(s.Key.Split(", ").Select(k => k.Split(" – ")[0].Split(" (")[0].Replace("MURI ", "")).Distinct());
        }
    }

    [Theory]
    [InlineData("A1")]
    [InlineData("A3")]
    public void The_window_builds_only_its_sheets_and_they_are_those_of_the_export(string target)
    {
        var p = Project("walls"); var o = In("K-M", target); var r = new Urim(); var all = Sheets(p, "K-M", o, out _); int seen = 0;
        foreach (var kind in new[] { Components.Walls, Components.Cores, Components.BasementWalls })
        {
            var codes = Components.Codes(p, r, kind, o);
            foreach (var it in Components.List(p, r, kind, new List<Vk.Core.Checks.ElementCheck>()).Where(i => i.Owner.Length > 0))
                foreach (var s in Components.Sheets(p, r, kind, it.ElementId, o, new List<string>(), codes)) { var x = all.First(a => a.Code == s.Code); Assert.Equal(Look(x), Look(s)); Assert.Equal(x.EditKey, s.EditKey); seen++; }
        }
        Assert.True(seen >= all.Count, $"{seen} nga {all.Count}");
    }

    [Fact]
    public void The_elevation_of_a_split_wall_opens_its_sheets_and_the_key_plan_stays_bottom_right()
    {
        var p = Project("walls"); var l = Sheets(p, "K-M", In("K-M", "A3"), out _); var first = l.First(s => s.Key == "M1"); Assert.Contains("pamja", first.Content.BlockBoxes().Keys);
        foreach (var s in l) foreach (var b in s.Content.BlockBoxes().Where(b => b.Key.StartsWith("vendndodhja", StringComparison.Ordinal))) { Assert.Equal(s.Format.Area.MaxX, b.Value.MaxX, 1); Assert.Equal(s.Format.Area.MinY, b.Value.MinY, 1); }
        Assert.Contains(l, s => s.Key == "M1 (2)" && s.Content.BlockBoxes().ContainsKey("vendndodhja") && s.Content.BlockBoxes().ContainsKey("tabela"));
    }

    [Fact]
    public void A_summary_table_apart_from_its_beam_carries_the_name_of_the_beam()
    {
        var p = Project("beams"); var l = Sheets(p, "K-B", In("K-B", "A3"), out _); int named = 0;
        foreach (var g in l.GroupBy(s => s.Key.Split(" (")[0]))
        {
            var sums = g.SelectMany(s => s.Content.Items.OfType<Text>()).Where(t => t.S.StartsWith("TABELA PËRMBLEDHËSE", StringComparison.Ordinal)).Select(t => t.S).ToList(); Assert.Equal(sums.Count, sums.Distinct().Count());
            if (sums.Count > 1) { named++; Assert.Equal(g.Key.Split(", ").Select(m => "TABELA PËRMBLEDHËSE – " + m).OrderBy(x => x.Length).ThenBy(x => x, StringComparer.Ordinal), sums.OrderBy(x => x.Length).ThenBy(x => x, StringComparer.Ordinal)); }
        }
        Assert.True(named > 0);
    }

    /// <summary>Përmbledhësja e një trau rri nën tabelën e elementeve të vet; kur nuk nxë aty, fleta ka një të përbashkët për gjithë trarët e saj.</summary>
    [Fact]
    public void A_summary_table_never_stands_alone_away_from_its_beam()
    {
        int own = 0, common = 0;
        foreach (var p in new[] { Demo.Plans(), Demo.Towers(), Demo.BeamLevels() })
        {
            var log = new List<string>(); Pipeline.Detail(p, new Urim(), log);
            foreach (var s in Pipeline.BeamSheets(p, new Urim(), log))
            {
                var tx = s.Content.Items.OfType<Text>().ToList(); var el = tx.Where(t => t.S.StartsWith("ELEMENTI – ", StringComparison.Ordinal)).ToList(); var sums = tx.Where(t => t.S.StartsWith("TABELA PËRMBLEDHËSE – ", StringComparison.Ordinal)).ToList();
                if (el.Count < 2) continue;
                if (sums.Count == 1) { common++; Assert.All(el, e => Assert.Contains(e.S.Split(" – ")[1].Split(' ', ',')[0], sums[0].S.Split(" – ")[1].Split(", "))); }
                else { own++; Assert.Equal(el.Count, sums.Count); }
                Assert.All(sums, q => Assert.Contains(el, e => Math.Abs(e.At.X - q.At.X) < 1 && e.At.Y > q.At.Y));
            }
        }
        Assert.True(own > 0 && common > 0, $"{own} / {common}");
    }

    [Fact]
    public void Preview_tells_the_same_as_the_real_thing_and_changes_nothing()
    {
        var p = Project("build"); var o = new SheetOptions(); var have = SheetKinds.PrefixesIn(p, o); Assert.Contains("K-SP", have); Assert.DoesNotContain("K-PI", have);
        foreach (var x in new[] { "K-K", "K-SP", "K-TH" })
        {
            var rep = SheetKinds.Preview(x, p, new Urim(), o, "A3"); var real = Sheets(p, x, In(x, "A3"), out _); Assert.NotNull(rep); Assert.Equal(real.Select(s => (s.Code, s.Key, s.Format.Name)), rep!.After.Select(b => (b.Code, b.Key, b.Format)));
            Assert.Equal(Sheets(p, x, o, out _).Select(s => (s.Code, s.Format.Name)), rep.Before.Select(b => (b.Code, b.Format))); Assert.All(rep.After, b => Assert.InRange(b.Fill, 0.02, 1)); Assert.NotEqual(x, SheetKinds.NameOf(x));
        }
        Assert.Null(SheetKinds.Preview("K-PI", p, new Urim(), o, "A3")); Assert.Empty(o.Fit); Assert.Null(o.Plan);
    }
}
