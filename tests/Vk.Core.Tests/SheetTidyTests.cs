using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Fletët e një ndërtese të madhe pa mbivendosje: numrat e shufrave jo mbi muret, emrat e kolonave jo mbi hekurat, parapeti,
/// formati horizontal për murin e gjatë njëkatësh, vendndodhjet e lexueshme (gjeometri prove).
/// </summary>
public class SheetTidyTests
{
    static readonly Lazy<(VkProject P, Urim R, List<Sheet> Walls)> Made = new(() =>
    {
        var p = TwinCores.Build(3); int n = 0;
        void W(P2 a, P2 b, int from, int to, string type)
        {
            n++;
            for (int f = from; f < to; f++)
                p.Elements.Add(new Element { Id = $"X{n}_{f}", Cat = Cat.Wall, Type = type, B = 250, H = p.Levels[f + 1].Elev - p.Levels[f].Elev, P1 = new P3(a.X, a.Y, p.Levels[f].Elev), P2 = new P3(b.X, b.Y, p.Levels[f].Elev) });
        }
        // muri i pasmë i kafazit vazhdon në bodrum deri te aksi A: 11.85 m, vetëm një kat
        p.Elements.RemoveAll(e => e.Cat == Cat.Wall && e.P1.Z < -3000 && Math.Abs(e.P1.X - 18450) < 1 && Math.Abs(e.P2.X - 18450) < 1 && e.P1.Y < 12500);
        W(new(18450, 0), new(18450, 11850), 0, 1, "M25_ashensor");
        W(new(18450, 8700), new(23300, 8700), 0, 3, "M25_ashensor"); W(new(20500, 6850), new(20500, 8700), 0, 3, "M25_ashensor");
        // muri i vetëm mes dy kolonave dhe dy mure bodrumi të shkurtër, ngjitur
        W(new(0, 400), new(0, 4950), 0, 3, "MUR BAZAMENTI 25");
        W(new(5900, 0), new(7600, 0), 0, 1, "MUR BAZAMENTI 25"); W(new(7600, 0), new(9300, 0), 0, 1, "MUR BAZAMENTI 25");
        // parapeti 1 m mbi kafazin e parë
        double zt = p.Levels[^1].Elev; int k = 0;
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Wall && Math.Abs(e.P1.Z + e.H - zt) < 1 && e.P1.X is > 18000 and < 24000 && e.P1.Y < 12500).ToList())
            p.Elements.Add(new Element { Id = $"P{k++}", Cat = Cat.Wall, Type = "M25_ashensor", B = 250, H = 1000, P1 = new P3(e.P1.X, e.P1.Y, zt), P2 = new P3(e.P2.X, e.P2.Y, zt) });
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Wall && e.Type == "M 25")) e.Type = "M25_ashensor";
        var r = Urim.Default.For(p.Info); var log = new List<string>(); Pipeline.Detail(p, r, log);
        return (p, r, Pipeline.WallSheets(p, r, log));
    });

    static Box Of(Prim q) { var b = Box.Empty; q.Extend(ref b); return b; }
    static List<Text> Texts(Sheet s, string rx) => s.Content.Items.OfType<Text>().Where(t => Regex.IsMatch(t.S, rx)).ToList();

    [Fact]
    public void A_long_one_storey_wall_lies_on_a_horizontal_sheet()
    {
        var (_, r, walls) = Made.Value;
        var s = walls.Single(x => x.Title.Contains("PAMJA") && Texts(x, @"L = 11\.98 m").Count > 0);
        Assert.Equal(Formats.A2H.Name, s.Format.Name); Assert.Empty(s.Warnings);
        // asnjë vijë e ndërprerë mbi majën e murit
        double top = Texts(s, "^vertikalet në majë").Single().At.Y;
        Assert.DoesNotContain(s.Content.Items.OfType<Line>(), l => l.Layer == Layers.Hidden && Math.Abs(l.A.Y - l.B.Y) < 0.01 && l.A.Y > top);
    }

    [Fact]
    public void A_long_one_storey_wall_keeps_its_section_on_the_same_sheet()
    {
        // muri i lirë 10 m, vetëm në katin përdhe: pamja 1:50, prerja 1:25 dhe tabelat në një A2 horizontale
        var p = TwinCores.Build(3); const int g = 1;
        p.Elements.RemoveAll(e => e.Cat == Cat.Wall);
        p.Elements.Add(new Element { Id = "W1", Cat = Cat.Wall, Type = "M 25", B = 250, H = p.Levels[g + 1].Elev - p.Levels[g].Elev, P1 = new P3(1000, 2500, p.Levels[g].Elev), P2 = new P3(11000, 2500, p.Levels[g].Elev) });
        var r = Urim.Default.For(p.Info); var log = new List<string>(); Pipeline.Detail(p, r, log);
        var s = Assert.Single(Pipeline.WallSheets(p, r, log));
        Assert.Equal(Formats.A2H.Name, s.Format.Name); Assert.Equal("1:50, 1:25", s.Scales); Assert.Empty(s.Warnings);
        Assert.NotEmpty(Texts(s, "^PRERJA")); Assert.NotEmpty(Texts(s, "^PAMJA"));
    }

    [Fact]
    public void Bar_numbers_in_the_core_sections_do_not_lie_on_a_wall()
    {
        int seen = 0;
        foreach (var s in Made.Value.Walls.Where(x => x.Title.Contains("KAFAZI") && x.Title.Contains("PRERJ")))
        {
            var walls = s.Content.Items.OfType<Hatch>().Where(h => h.Layer == Layers.ConcreteFill).Select(Of).ToList();
            foreach (var t in Texts(s, @"^ShØ\d+/.*L=\d+")) { seen++; Assert.DoesNotContain(walls, w => w.Overlaps(Of(t).Inflate(-0.1))); }
        }
        Assert.True(seen > 10);
    }

    [Fact]
    public void The_column_name_stays_off_the_wall_bars()
    {
        var s = Made.Value.Walls.First(x => x.Title.StartsWith("M1"));
        var names = Texts(s, @"^kolonë 50x80$").Where(t => t.Rot == 0).ToList(); Assert.NotEmpty(names);
        var bars = s.Content.Items.OfType<PLine>().Where(q => q.Layer.StartsWith(Layers.Bar)).SelectMany(q => q.Pts.Zip(q.Pts.Skip(1))).ToList();
        foreach (var t in names)
        {
            var b = Of(t).Inflate(-0.1);
            Assert.DoesNotContain(bars, q => new Box(Math.Min(q.First.X, q.Second.X), Math.Min(q.First.Y, q.Second.Y), Math.Max(q.First.X, q.Second.X), Math.Max(q.First.Y, q.Second.Y)).Inflate(0.01).Overlaps(b));
        }
    }

    [Fact]
    public void Parapet_bar_labels_do_not_touch_the_next_bar_nor_leave_the_wall()
    {
        int seen = 0;
        foreach (var s in Made.Value.Walls.Where(x => x.Title.StartsWith("KAFAZI 1") && x.Title.Contains("PAMJ") && !x.Title.Contains("MURI 6")))
        {
            // shufrat vertikale në korsi (vija të trasha) dhe etiketat e tyre
            var lanes = s.Content.Items.OfType<PLine>().Where(q => q.Layer == Layers.Bar && !q.Closed).SelectMany(q => q.Pts.Zip(q.Pts.Skip(1))).Where(q => Math.Abs(q.First.X - q.Second.X) < 0.01 && Math.Abs(q.First.Y - q.Second.Y) > 10).ToList();
            foreach (var t in Texts(s, @"^\d+Ø\d+ L=\d+$").Where(t => t.Rot > 1))
            {
                seen++; var b = Of(t);
                Assert.DoesNotContain(lanes, q => q.First.X > b.MinX && q.First.X < b.MaxX && Math.Max(q.First.Y, q.Second.Y) > b.MinY + 0.2 && Math.Min(q.First.Y, q.Second.Y) < b.MaxY - 0.2);
            }
        }
        Assert.True(seen > 20);
    }

    [Fact]
    public void Names_of_short_neighbouring_walls_do_not_overlap_in_the_location_plan()
    {
        var s = Made.Value.Walls.Single(x => x.Title.Contains("BAZAMENTIT"));
        var names = Texts(s, @"^MP[-\w.]*$").Select(Of).ToList(); Assert.True(names.Count >= 2);
        for (int i = 0; i < names.Count; i++) for (int j = 0; j < i; j++) Assert.False(names[i].Overlaps(names[j], -0.05), $"{i} mbi {j}");
    }

    [Fact]
    public void Columns_in_a_small_location_plan_are_filled_and_separate()
    {
        var (p, r, _) = Made.Value; var log = new List<string>();
        var s = Pipeline.ColumnSheets(p, r, log).First();
        var plan = s.Content.Items.OfType<Hatch>().Where(h => h.Layer == Layers.Highlight).Select(Of).ToList();
        Assert.Equal(70, plan.Count);
        for (int i = 0; i < plan.Count; i++) for (int j = 0; j < i; j++) Assert.False(plan[i].Overlaps(plan[j]));
        // shtatëdhjetë akse nuk nxënë te titulli: pritet lista, jo rreshti tjetër
        var d = s.Build(p.Info); double under = d.Items.OfType<Text>().Single(t => t.S == "SHKALLA" && t.At.X > s.Format.W - 70).At.Y;
        var title = d.Items.OfType<Text>().Where(t => t.At.X > s.Format.W - 70 && t.Layer == Layers.Title && Regex.IsMatch(t.S, @"[A-G]/\d|ARMIMI")).ToList();
        Assert.True(title.Count > 2); Assert.All(title, t => Assert.True(Of(t).MinY > under)); Assert.Contains(title, t => Regex.IsMatch(t.S, @"… \+\d+\)"));
    }

    [Fact]
    public void A_long_list_in_the_title_is_cut_only_as_much_as_needed()
    {
        string t = "ARMIMI I KOLONËS K1 (A/1, A/2, A/3, A/4, A/5)";
        Assert.Equal(t, TitleBlock.Shorter(t, x => x.Length < 100).Replace(" … +1", ", A/5"));
        Assert.Equal("ARMIMI I KOLONËS K1 (A/1, A/2 … +3)", TitleBlock.Shorter(t, x => x.Length <= 35));
        Assert.Equal("KAFAZI 1 – PRERJA 1-1", TitleBlock.Shorter("KAFAZI 1 – PRERJA 1-1", _ => false));
    }

    [Fact]
    public void End_bars_in_a_core_section_keep_clear_of_the_dimension_numbers()
    {
        // "14Ø16" ndërmjet murit dhe kuotës: numri i kuotës mbetet i lexueshëm
        var (p, r, _) = Made.Value; var log = new List<string>(); int seen = 0;
        foreach (var s in Pipeline.WallSheets(p, r, log).Where(x => x.Title.StartsWith("KAFAZI") && x.Title.Contains("PRERJA")))
        {
            var dims = s.Content.Items.OfType<Dim>().ToList();
            foreach (var t in Texts(s, @"^\d+Ø\d+$").Where(t => t.H == 1.7))
            {
                seen++; var b = Of(t);
                Assert.DoesNotContain(dims, m => m.TextBox.Overlaps(b, 0.5));
            }
        }
        Assert.True(seen >= 6, $"{seen}");
    }

    [Fact]
    public void The_wall_of_the_upper_landing_is_named_above_the_opened_bars()
    {
        var (p, r, _) = Made.Value; var log = new List<string>(); int seen = 0;
        foreach (var s in Pipeline.StairSheets(p, r, log).Where(x => x.Title.Contains("ARMIMI")))
        {
            var bars = s.Content.Items.OfType<PLine>().Where(q => q.Layer == Layers.Bar).SelectMany(q => q.Pts.Zip(q.Pts.Skip(1))).ToList();
            foreach (var t in Texts(s, "^muri "))
            {
                seen++; var b = Of(t).Inflate(-0.1);
                Assert.DoesNotContain(bars, q => Enumerable.Range(0, 101).Any(i => b.Contains(q.First + (q.Second - q.First) * (i / 100.0))));
            }
        }
        Assert.True(seen >= 2);
    }
}
