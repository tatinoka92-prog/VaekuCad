using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>K-KP: plani i piketimit – largësitë nga akset, pilotat me numër, pikat e topografit dhe letra.</summary>
public class SettingOutTests
{
    static readonly Lazy<(VkProject P, List<Sheet> S)> Piles = new(() => Of(Demo.Piles())), Plans = new(() => Of(Demo.Plans())), Organic = new(() => Of(Demo.PlansOrganic()));

    static (VkProject, List<Sheet>) Of(VkProject p) => (p, Pipeline.SettingOutSheets(p, new Urim(), new List<string>()));
    static List<string> Texts(IEnumerable<Sheet> s) => s.SelectMany(x => x.Content.Items.OfType<Text>()).Select(t => t.S).ToList();

    static VkProject Grid()
    {
        var p = new VkProject();
        p.Grids.Add(new Grid { Name = "1", A = new P2(0, -1000), B = new P2(0, 9000) });
        p.Grids.Add(new Grid { Name = "2", A = new P2(5000, -1000), B = new P2(5000, 9000) });
        p.Grids.Add(new Grid { Name = "A", A = new P2(-1000, 0), B = new P2(9000, 0) });
        return p;
    }

    static P2[] Rect(double x0, double y0, double x1, double y1) => new[] { new P2(x0, y0), new P2(x1, y0), new P2(x1, y1), new P2(x0, y1) };

    [Fact]
    public void OffsetsAreMeasuredFromTheNearestGridToTheFaces()
    {
        var p = Grid();
        var c = Rect(4800, -150, 5300, 250);
        var x = SettingOutSheet.Nearest(p, c, true)!; var y = SettingOutSheet.Nearest(p, c, false)!;
        Assert.Equal(("2", "20 | 30"), (x.Axis, x.Text));
        Assert.Equal(("A", "15 | 25"), (y.Axis, y.Text));
        // e gjithë forma në njërën anë të aksit: të dyja faqet me shenjë
        Assert.Equal("+130 ÷ +170", SettingOutSheet.Nearest(p, Rect(1300, 1000, 1700, 1400), true)!.Text);
        Assert.Equal("−170 ÷ −130", SettingOutSheet.Nearest(p, Rect(3300, 1000, 3700, 1400), true)!.Text);
        // drejtimi i vizatimit të aksit nuk e ndryshon shenjën
        (p.Grids[1].A, p.Grids[1].B) = (p.Grids[1].B, p.Grids[1].A);
        Assert.Equal("20 | 30", SettingOutSheet.Nearest(p, c, true)!.Text);
    }

    [Fact]
    public void EveryPileHasItsRowAndItsNumberInThePlan()
    {
        var (p, s) = Piles.Value;
        int n = p.Elements.Count(PileDesign.IsPile);
        Assert.True(n > 10);
        var rows = Texts(s).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        for (int i = 1; i <= n; i++) Assert.True(rows.GetValueOrDefault(i.ToString()) >= 2, $"pilota {i}: duhet në plan dhe në tabelë");
        Assert.Contains(s[0].Notes, x => x.Contains("numri në plan"));
    }

    [Fact]
    public void EveryColumnIsInTheTable()
    {
        foreach (var (p, s) in new[] { Piles.Value, Plans.Value })
        {
            var cols = s[0].Content.Items.Where(x => x.Blk?.StartsWith("tabela e kolonave") == true).OfType<Text>().ToList();
            var fl = PlanSheet.Floors(p, new Urim()).First(f => f.Lowest);
            // kolona "Copë": numrat e plotë të kolonës së pestë mblidhen sa kolonat e prera
            double x = cols.Single(t => t.S == "Copë").At.X;
            Assert.Equal(fl.Cuts.Count(c => c.Column && !c.Below), cols.Where(t => Math.Abs(t.At.X - x) < 0.01 && int.TryParse(t.S, out _)).Sum(t => int.Parse(t.S)));
        }
    }

    [Fact]
    public void SheetsStayInsideTheFrameAndBlocksDoNotOverlap()
    {
        foreach (var s in Piles.Value.S.Concat(Plans.Value.S).Concat(Organic.Value.S))
        {
            var a = s.Format.Area; var e = s.Content.Extents;
            Assert.True(e.MinX >= a.MinX - 1 && e.MaxX <= a.MaxX + 1 && e.MinY >= a.MinY - 1 && e.MaxY <= a.MaxY + 1, $"{s.Code} {s.Format.Name}: {e.MinX:0}…{e.MaxX:0} x {e.MinY:0}…{e.MaxY:0}");
            var blocks = s.Content.Items.Where(i => i.Blk is not null).GroupBy(i => i.Blk!).Select(g => { var b = Box.Empty; foreach (var i in g) i.Extend(ref b); return (g.Key, B: b); }).ToList();
            Assert.True(blocks.Count >= 2 || s != Piles.Value.S[0], "blloqet mungojnë");
            Assert.All(s.Content.Items, i => Assert.NotNull(i.Blk));
            for (int i = 0; i < blocks.Count; i++)
                for (int j = i + 1; j < blocks.Count; j++)
                    Assert.False(blocks[i].B.Inflate(-0.5).Overlaps(blocks[j].B.Inflate(-0.5)), $"{s.Code}: {blocks[i].Key} mbi {blocks[j].Key}");
        }
    }

    [Fact]
    public void ThePlanStaysAtOneToHundredAndTheSurveyorColumnsAreEmpty()
    {
        var s = Plans.Value.S;
        Assert.StartsWith("1:100", s[0].Scales);
        var t = Texts(s);
        Assert.Contains("X KRGJSH-2010", t);
        foreach (var n in new[] { "P1", "P2", "P3", "P4" }) Assert.True(t.Count(x => x == n) >= 2, n);
        // kopertina e rendit: K-KP para planeve K-SP
        Assert.Equal(new[] { "K-KP-01", "K-SP-01" }, CoverSheet.Sorted(new[] { "K-SP-01", "K-KP-01" }, x => x));
    }

    [Fact]
    public void AHandPickedFormatIsUsedWhenItFitsAndReportedWhenItDoesNot()
    {
        var p = Demo.Plans();
        var opt = new SheetOptions(); Assert.Null(opt.Set("K-KP", "A1", null, null));
        var s = Pipeline.SettingOutSheets(p, new Urim(), new List<string>(), opt: opt);
        Assert.Equal("A1", s[0].Format.Name); Assert.Empty(s[0].Warnings);
        opt.Set("K-KP", "A3", null, null);
        s = Pipeline.SettingOutSheets(p, new Urim(), new List<string>(), opt: opt);
        Assert.NotEqual("A3", s[0].Format.Name); Assert.Single(s[0].Warnings);
    }
}
