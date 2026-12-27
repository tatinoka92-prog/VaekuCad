using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Etiketat e shufrave te fletët K-S rrinë në mes të shufrës, në një vijë me panelet fqinje, dhe jo mbi njëra-tjetrën.</summary>
public class SlabLabelTests
{
    [Fact]
    public void Labels_sit_at_the_middle_of_their_bar()
    {
        var p = TwinCores.Build(2); var r = new Urim().For(p.Info); int all = 0, mid = 0;
        foreach (var s in Pipeline.SlabSheets(p, r, new List<string>()).Where(s => s.Code.StartsWith("K-S-") && s.Title.Contains("DREJTIMI X")))
        {
            var it = s.Build(p.Info).Items; var bars = it.OfType<PLine>().Where(b => b.Layer == Layers.Bar && !b.Closed).SelectMany(b => b.Pts.Zip(b.Pts.Skip(1))).Where(x => Math.Abs(x.First.Y - x.Second.Y) < 0.01 && Math.Abs(x.First.X - x.Second.X) > 30).ToList();
            var tx = it.OfType<Text>().Where(t => t.S.Contains("Ø8/") && t.S.Contains(" L=") && Math.Abs(t.Rot) < 0.01 && t.Layer == Layers.Text).ToList();
            foreach (var t in tx)
            {
                double x0 = t.At.X, x1 = x0 + t.Width; var b = bars.Where(q => Math.Abs(q.First.Y - t.At.Y) < 3 && Math.Min(q.First.X, q.Second.X) < x1 && Math.Max(q.First.X, q.Second.X) > x0).OrderBy(q => Math.Abs(q.First.Y - t.At.Y)).ToList(); if (b.Count == 0) continue;
                double c = (b[0].First.X + b[0].Second.X) / 2, len = Math.Abs(b[0].First.X - b[0].Second.X); all++; if (Math.Abs((x0 + x1) / 2 - c) < 0.1 * len) mid++;
            }
            foreach (var (a, i) in tx.Select((t, i) => (t, i))) Assert.DoesNotContain(tx.Skip(i + 1), q => Math.Abs(q.At.Y - a.At.Y) < 1.5 && q.At.X < a.At.X + a.Width && q.At.X + q.Width > a.At.X);
        }
        Assert.True(all > 60, $"{all} etiketa"); Assert.True(mid > 0.85 * all, $"vetëm {mid} nga {all} etiketa në mes të shufrës");
    }
}
