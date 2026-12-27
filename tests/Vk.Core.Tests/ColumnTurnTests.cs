using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>E njëjta kolonë e kthyer në plan është i njëjti tip: këmbët e shufrave nga ana tjetër nuk i japin markë tjetër.</summary>
public class ColumnTurnTests
{
    static ColumnStack Stack(double b, double h, P2 foot, bool tie = true, double y = 0)
    {
        var col = new Element { Id = $"C{y}", Cat = Cat.Column, B = b, H = h, P1 = new P3(0, y, 0), P2 = new P3(0, y, 3000) }; double x0 = b / 2 - 50, y0 = h / 2 - 50; int id = 0;
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            var q = new P2(sx * x0, y + sy * y0); var a = q + foot;
            col.Rebar.Add(new RebarSet { Id = $"{col.Id}-{id++}", Shape = "L", Dia = 20, Curve = { new P3(a.X, a.Y, -700), new P3(q.X, q.Y, -700), new P3(q.X, q.Y, 2900) } });
        }
        if (tie) col.Rebar.Add(new RebarSet { Id = $"{col.Id}-S", Dia = 8, Count = 20, Spacing = 150, Dist = new P3(0, 0, 2850), Shape = "stafe",
            Curve = { new P3(-x0, y - y0, 50), new P3(x0, y - y0, 50), new P3(x0, y + y0, 50), new P3(-x0, y + y0, 50), new P3(-x0, y - y0, 50) } });
        var p = new VkProject { Levels = { new Level { Name = "PERDHE" }, new Level { Name = "TARACA", Elev = 3000 } }, Elements = { col } };
        return Columns.Stacks(p, new Urim()).Single();
    }

    [Theory]
    [InlineData(400, 700, 300, 0, -300, 0, true)]       // 180°: i njëjti tip
    [InlineData(400, 700, 300, 0, 0, 300, false)]       // drejtkëndësh i kthyer 90°: këmba në anën tjetër të seksionit, tip tjetër
    [InlineData(500, 500, 300, 0, 0, 300, true)]        // katror: edhe 90°
    [InlineData(500, 500, 300, 0, 212, 212, false)]     // këmba 45°: tip tjetër
    public void Same_column_turned_in_plan_is_one_type(double b, double h, double ax, double ay, double bx, double by, bool same)
    {
        var g = Columns.Group(new() { Stack(b, h, new P2(ax, ay)), Stack(b, h, new P2(bx, by), y: 6000) });
        Assert.Equal(same ? 1 : 2, g.Count);
        if (same) Assert.Equal(new[] { 0, h > b ? 2 : 1 }, g[0].Members.Select(m => m.Turn == 3 ? 1 : m.Turn).OrderBy(x => x));   // fleta e thotë te cilat akse është e kthyer
    }

    [Fact]
    public void Different_stirrups_stay_two_types() =>
        Assert.Equal(2, Columns.Group(new() { Stack(500, 500, new P2(300, 0)), Stack(500, 500, new P2(-300, 0), false, 6000) }).Count);
}
