using Vk.Core.Schedule;
using Xunit;

namespace Vk.Core.Tests;

public class CuttingTests
{
    [Fact]
    public void PerfectFitUsesMinimumBars()
    {
        var plans = Cutting.Optimize(new[]
        {
            new CutPiece("A", 18, 4000, 3), new CutPiece("B", 18, 6000, 2), new CutPiece("C", 8, 1500, 8),
        });
        var p18 = plans.Single(p => p.Dia == 18);
        Assert.Equal(2, p18.Bars);
        Assert.Equal(0, p18.WasteM, 3);
        Assert.Equal(1, plans.Single(p => p.Dia == 8).Bars);
    }

    [Fact]
    public void AllPiecesAreCutAndNearLowerBound()
    {
        var rnd = new Random(7);
        var pieces = Enumerable.Range(0, 25).Select(i => new CutPiece($"P{i}", 16, 500 + rnd.Next(0, 110) * 50, 1 + rnd.Next(0, 30))).ToList();
        var plan = Cutting.Optimize(pieces).Single();
        foreach (var grp in pieces.GroupBy(p => p.Length))
        {
            int cut = plan.Patterns.Sum(t => t.Reps * t.Parts.Where(x => x.Piece.Length == grp.Key).Sum(x => x.N));
            Assert.Equal(grp.Sum(p => p.Qty), cut);
        }
        double need = pieces.Sum(p => p.Length * p.Qty);
        int lower = (int)Math.Ceiling(need / 12000);
        Assert.True(plan.Bars <= lower * 1.05 + 1, $"{plan.Bars} shufra, kufiri {lower}");
    }

    [Fact]
    public void TooLongPiecesAreReported()
    {
        var plan = Cutting.Optimize(new[] { new CutPiece("X", 20, 13500, 2) }).Single();
        Assert.Single(plan.TooLong);
        Assert.Equal(0, plan.Bars);
    }
}
