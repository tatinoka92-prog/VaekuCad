using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Fletët K-PR: hekuri i gjithë projektit dhe plani i prerjes (raporti i dhjetorit 2026, A.7).</summary>
public class CuttingSheetTests
{
    static readonly Urim R = Urim.Default;

    static (VkProject P, List<Sheet> S, List<CutPlan> C, List<QuantityPart> Q) Make(VkProject p)
    {
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var s = Pipeline.CuttingSheets(p, R, log, out var c);
        Assert.DoesNotContain(log, l => l.StartsWith("KUJDES: sasitë"));
        return (p, s, c, Quantities.All(p, R));
    }

    [Fact]
    public void All_elements_are_in_the_plan_not_only_the_columns()
    {
        var (_, sheets, plans, parts) = Make(Demo.Plans());
        foreach (var g in new[] { Quantities.Columns, Quantities.Walls, Quantities.Beams, Quantities.Slabs, Quantities.Raft, Quantities.Stairs, Quantities.Ramps, Quantities.Pools, Quantities.Joists })
            Assert.Contains(parts, q => q.Group == g);
        // çdo rresht i tabelave gjendet në plan: gjatësia e prerë = gjatësia e tabelave (copat rrumbullakosen lart në cm)
        double need = parts.Sum(q => q.Sched.Rows.Sum(x => x.TotalM));
        double cut = plans.Sum(c => c.NeedM + c.CoilM + c.TooLong.Sum(t => t.Length * t.Qty / 1000));
        Assert.InRange(cut, need - 0.1, need * 1.01);
        // numrat e pozicioneve të soletave janë ata të fletëve K-S (jo 0)
        Assert.DoesNotContain(parts.Where(q => q.Group is Quantities.Slabs or Quantities.Raft).SelectMany(q => q.Sched.Rows), x => x.Nr <= 0);
        var text = sheets[0].Content.Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains("HEKURI I PROJEKTIT", text);
        Assert.Contains("Trarët (kg)", text);
    }

    [Fact]
    public void Weights_match_the_design_of_each_kind()
    {
        var (p, _, _, parts) = Make(Demo.Plans());
        double W(string g) => parts.Where(q => q.Group == g).Sum(q => q.Sched.TotalWeight);
        Assert.Equal(StairDesign.Run(p, R).Sum(c => c.Weight), W(Quantities.Stairs), 0);
        Assert.Equal(PoolDesign.Run(p, R).Sum(c => c.Weight), W(Quantities.Pools), 0);
        double slabs = SlabDesign.Run(p, R).Where(f => !f.Raft).Sum(f => f.Sets.Sum(s => s.Weight) * Math.Max(1, f.Fl.Levels.Count));
        Assert.InRange(W(Quantities.Slabs), slabs * 0.999, slabs * 1.02);        // copat me gjatësi të ndryshueshme: lart në 5 cm
    }

    [Theory]
    [InlineData("Build")]
    [InlineData("Plans")]
    [InlineData("Walls")]
    [InlineData("Piles")]
    public void Texts_stay_in_their_columns_and_sheets_are_filled(string demo)
    {
        var m = typeof(Demo).GetMethod(demo)!;
        var (_, sheets, plans, _) = Make((VkProject)m.Invoke(null, m.GetParameters().Select(q => q.DefaultValue).ToArray())!);
        Assert.All(plans, c => Assert.Empty(c.TooLong));
        int rows = 0;
        foreach (var s in sheets)
        {
            Assert.Contains(s.Format.Name, new[] { Formats.A3.Name, Formats.A2H.Name });
            var a = s.Format.Area; var e = s.Content.Extents;
            Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5, $"{s.Code} del nga korniza");
            // asnjë tekst nuk pret një vijë vertikale të tabelës
            var vert = s.Content.Items.OfType<Line>().Where(l => l.Layer == Layers.Table && Math.Abs(l.A.X - l.B.X) < 0.01).ToList();
            foreach (var t in s.Content.Items.OfType<Text>().Where(t => t.Rot == 0))
            {
                var b = Box.Empty; t.Extend(ref b);
                double y = (b.MinY + b.MaxY) / 2;
                Assert.DoesNotContain(vert, l => l.A.X > b.MinX + 0.3 && l.A.X < b.MaxX - 0.3 && y > Math.Min(l.A.Y, l.B.Y) && y < Math.Max(l.A.Y, l.B.Y));
            }
            rows += s.Content.Items.OfType<Text>().Count(t => t.S.EndsWith('×'));
        }
        Assert.Equal(plans.Sum(c => c.Patterns.Count + c.TooLong.Count), rows);
        // fleta e parë e mbushur kur ka vazhdim
        if (sheets.Count > 1) Assert.True(sheets[0].Content.Extents.H > sheets[0].Format.Area.H * 0.95);
    }

    [Fact]
    public void Position_labels_are_grouped_and_cut_to_the_column()
    {
        Assert.Equal("K1-1,4; K2-3", CuttingSheet.Marks("K1-4, K2-3, K1-1", 100));
        string s = CuttingSheet.Marks(string.Join(", ", Enumerable.Range(1, 60).Select(i => $"T{i}-1")), 60);
        Assert.EndsWith(" +" + (60 - s.Split("; ").Length + 1), s);
        Assert.True(TextMetrics.Width(s, 1.9) <= 60);
    }

    [Fact]
    public void Ring_longer_than_the_stock_bar_becomes_two_lapped_pieces()
    {
        // kokë pilote me perimetër 14 m: dy U me mbivendosje në mes të brinjëve të gjata
        var ring = new List<P2> { new(0, 0), new(4000, 0), new(4000, 3000), new(0, 3000) };
        var u = CapDesign.Along(ring, -300, 7000 + 600);
        Assert.Equal(7600, Enumerable.Range(1, u.Count - 1).Sum(i => (u[i] - u[i - 1]).Len), 1);
        Assert.Equal(1700, u[0].X, 1);
        Assert.Equal(2300 - 600, u[^1].X, 1);
        Assert.Equal(3000, u[^1].Y, 1);
        var (_, caps) = PileDesign.Run(Demo.Piles(), R);
        Assert.All(caps.SelectMany(c => c.Bars), b => Assert.True(b.Length <= R.StockLength, $"{b.Name} L={b.Length}"));
    }
}
