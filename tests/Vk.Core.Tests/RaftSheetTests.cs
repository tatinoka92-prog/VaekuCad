using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Radieri (raporti i Urimit, A.2 dhe C.1): shtesat e poshtme në fletën e tyre K-TH, rrjeta pa mijëra pozicione kur skaji është i
/// pjerrët; çdo rresht i mbuluar nga skaji në skaj me mbivendosje ≥ l0 dhe asnjë shufër mbi 12 m.
/// </summary>
public class RaftSheetTests
{
    static VkProject Raft(params (double X, double Y)[] outline)
    {
        var p = Demo.Raft(); var f = p.Elements.First(e => e.Cat == Cat.Foundation);
        if (outline.Length > 0) { double z = f.Outline[0].Z; f.Outline = outline.Select(q => new P3(q.X, q.Y, z)).ToList(); }
        return p;
    }
    static List<Sheet> Sheets(VkProject p, Urim r) { int n = 1, k = 1; return SlabSheet.All(p, r, raft => raft ? $"K-TH-{n++:00}" : $"K-S-{k++:00}", new List<string>()).Where(s => s.Code.StartsWith("K-TH")).ToList(); }
    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Extra_bars_have_their_own_sheet_with_both_directions_the_punching_table_and_a_section()
    {
        var r = new Urim(); var p = Raft();
        var sheets = Sheets(p, r);
        Assert.Equal(new[] { "K-TH-01", "K-TH-02", "K-TH-03", "K-TH-04", "K-TH-05" }, sheets.Select(s => s.Code));
        var ex = sheets[^1];
        Assert.EndsWith("SHTESAT E POSHTME, DREJTIMET X DHE Y", ex.Title);
        var tx = Texts(ex);
        Assert.Contains(tx, t => t.StartsWith("SHPIMI NËN KOLONAT")); Assert.Contains(tx, t => t.StartsWith("DETAJ – SHTESAT NËN KOLONËN"));
        // rrjeta: pa shtesa dhe pa shpimin, por me shënimin ku janë
        foreach (var s in sheets.Take(4))
        {
            Assert.DoesNotContain(Texts(s), t => t == "shtesë" || t.StartsWith("SHPIMI NËN KOLONAT"));
            Assert.DoesNotContain(s.Notes, n => n.Contains('«'));
        }
        Assert.All(sheets.Take(2), s => Assert.Contains(s.Notes, n => n.Contains("fleta K-TH-05")));
        Assert.Equal(sheets[0].Format, ex.Format);
        // i gjithë hekuri i shtesave është aty: pesha e tabelës = pesha e projektimit
        var fd = SlabDesign.Run(p, r).Single(f => f.Raft);
        double want = fd.Sets.Where(s => s.Role == SlabSet.Extra).Sum(s => s.Weight);
        double got = tx.Where(t => t.EndsWith(" kg")).Sum(t => double.Parse(t[..^3], System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(got, want * 0.99, want * 1.01);
        // numrat e shtesave vijnë pas rrjetave dhe nuk përsëriten
        SlabSheet.Number(fd, SlabSheet.OwnExtras(fd, r));
        var bot = fd.Sets.Where(s => s.Layer == SlabLayer.Bottom).ToList();
        Assert.True(bot.Where(s => s.Role == SlabSet.Extra).Min(s => s.Nr) > bot.Where(s => s.Role == SlabSet.Mesh).Max(s => s.Nr));
    }

    [Fact]
    public void Few_extra_bars_or_the_rule_off_keep_them_on_the_mesh_sheet()
    {
        var sheets = Sheets(Raft(), new Urim { RaftExtraSheetMin = 0 });
        Assert.DoesNotContain(sheets, s => s.Title.Contains("SHTESAT E POSHTME"));
        Assert.Contains(Texts(sheets[0]), t => t == "shtesë");
    }

    public static TheoryData<string> Shapes => new() { "drejt", "trapez", "pjerrët", "hark", "dhëmbë" };
    static (double, double)[] Shape(string n) => n switch
    {
        "trapez" => new[] { (-1000.0, -1000.0), (29000, -3500), (31000, 20500), (-2500, 22500) },
        "pjerrët" => new[] { (-1000.0, -1000.0), (29000, -1000), (29000, 14000), (20000, 20500), (-1000, 20500) },
        "hark" => Enumerable.Range(0, 40).Select(i => (14000 + 17000 * Math.Cos(i * Math.PI / 20), 9750 + 13500 * Math.Sin(i * Math.PI / 20))).ToArray(),
        "dhëmbë" => new[] { (-1000.0, -1000.0), (9000, -1000), (9000, -2000), (17000, -2000), (17000, -1000), (29000, -1000), (29000, 9000), (30200, 9000), (30200, 20500), (12000, 20500), (12000, 21700), (-1000, 21700) },
        _ => Array.Empty<(double, double)>(),
    };

    [Theory, MemberData(nameof(Shapes))]
    public void Rows_are_covered_end_to_end_with_full_laps_and_few_positions(string shape)
    {
        var r = new Urim { RaftMeshDia = 16, RaftMeshSpacing = 120 }; var p = Raft(Shape(shape));
        var fd = SlabDesign.Run(p, r).Single(f => f.Raft); SlabSheet.Number(fd, SlabSheet.OwnExtras(fd, r));
        double lap = r.Lap(16);
        foreach (var g in fd.Sets.Where(s => s.Role == SlabSet.Mesh).GroupBy(s => (s.Layer, s.DirX)))
        {
            int nr = g.Select(s => s.Nr).Distinct().Count();
            Assert.True(nr <= 32, $"{shape} {g.Key}: {nr} pozicione");
            var rows = g.SelectMany(s => s.Bars.Select(b => (B: b, s.W))).GroupBy(x => Math.Round(x.B.T)).OrderBy(x => x.Key).ToList();
            var joints = new List<(double T, List<double> At)>();
            foreach (var row in rows)
            {
                var l = row.OrderBy(x => x.B.S.Dot(x.W)).ToList();
                Assert.All(l, x => { Assert.True(x.B.Length <= 12000, $"{x.B.Length}"); Assert.Equal(0, Math.Round(x.B.Length) % 50); Assert.InRange((x.B.E - x.B.S).Len + Math.Abs(x.B.LegS) + Math.Abs(x.B.LegE), x.B.Length - 30, x.B.Length + 30); });
                // këmbët vetëm te skajet e radierit; ndërmjet copave mbivendosja e plotë
                Assert.True(l[0].B.LegS != 0 && l[^1].B.LegE != 0);
                for (int i = 1; i < l.Count; i++)
                {
                    double ov = l[i - 1].B.E.Dot(l[i].W) - l[i].B.S.Dot(l[i].W);
                    Assert.True(ov >= lap - 30, $"{shape} {g.Key} T={row.Key}: mbivendosja {ov:0} < {lap:0}");
                    Assert.Equal(0, l[i - 1].B.LegE); Assert.Equal(0, l[i].B.LegS);
                }
                // rregulli i Urimit: prerja vetëm te shufra e parë dhe e fundit, në mes shufra të plota 12 m
                Assert.All(l.Skip(1).Take(Math.Max(0, l.Count - 2)), x => Assert.Equal(12000, x.B.Length));
                joints.Add((row.Key, l.Skip(1).Select((x, i) => (l[i].B.E.Dot(x.W) + x.B.S.Dot(x.W)) / 2).ToList()));
            }
            // rreshtat fqinjë nuk bashkohen në të njëjtin vend (EC2 8.7.2: larg 1.3·l0): vetëm për copat e plota
            int bad = 0, all = 0;
            for (int i = 1; i < joints.Count; i++) foreach (var a in joints[i].At) { all++; if (joints[i - 1].At.Any(b => Math.Abs(a - b) < lap)) bad++; }
            Assert.True(bad <= 0.05 * all, $"{shape} {g.Key}: {bad} nga {all} bashkime krah njëri-tjetrit");
        }
        // firoja e rrjetave (më parë mbi 20%, sepse çdo copë dilte rreth 8–10 m)
        var cut = Vk.Core.Schedule.Cutting.Optimize(fd.Sets.Where(s => s.Role == SlabSet.Mesh).SelectMany(s => s.Bars).GroupBy(b => b.Length).Select(g => new Vk.Core.Schedule.CutPiece("", 16, g.Key, g.Count())));
        Assert.True(cut.Sum(c => c.WasteM) < 0.09 * cut.Sum(c => c.BoughtM), $"{shape}: firo {cut.Sum(c => c.WasteM) / cut.Sum(c => c.BoughtM):P1}");
    }

    [Fact]
    public void A_rectangular_raft_is_cut_only_at_the_row_ends_and_the_rest_are_full_12_m_bars()
    {
        var fd = SlabDesign.Run(Raft(), new Urim()).Single(f => f.Raft);
        foreach (var g in fd.Sets.Where(s => s.Role == SlabSet.Mesh).GroupBy(s => (s.Layer, s.DirX)))
        {
            var lengths = g.SelectMany(s => s.Bars).GroupBy(b => b.Length).ToDictionary(x => x.Key, x => x.Count());
            // X (30 m): e shkurtra në një skaj, tjetra e plotë; Y (21.5 m): dy të plota nuk mjaftojnë, priten të dy skajet
            Assert.Equal(g.Key.DirX ? 2 : 3, lengths.Count); Assert.Contains(12000, lengths.Keys);
            int rows = g.SelectMany(s => s.Bars).Select(b => Math.Round(b.T)).Distinct().Count();
            Assert.All(lengths.Where(x => x.Key != 12000), x => Assert.Equal(rows, x.Value));
        }
    }

    [Theory, InlineData(12950), InlineData(17000), InlineData(20500), InlineData(23800), InlineData(24000), InlineData(31750), InlineData(47300), InlineData(100000)]
    public void Row_ends_stay_within_the_market_bar_and_keep_the_joints_apart(double total)
    {
        double lap = 800, shift = 1050, minP = 1850;
        var (n, a, b) = SlabDesign.RowEnds(total, lap, 12000, 12000, minP, shift);
        Assert.InRange(a, minP, 12000); Assert.InRange(b, a + shift, 12000);
        Assert.Equal(total, a + b + (n - 2) * 12000 - (n - 1) * lap, 3);
        Assert.Equal(0, a % 50, 6);
    }
}
