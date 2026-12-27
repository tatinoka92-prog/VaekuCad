using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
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

    [Fact]
    public void A_bar_continues_only_where_there_is_a_slab()
    {
        // skaji me hark i lirë: qelizat e panelit dalin pak jashtë tij, por përtej s'ka soletë → këmba, jo vazhdim
        var p = Demo.PlansOrganic(); var r = new Urim(); int free = 0, cont = 0;
        foreach (var fd in SlabDesign.Run(p, r))
            foreach (var b in fd.Sets.Where(s => s.Layer == SlabLayer.Bottom && s.Role == SlabSet.Mesh).SelectMany(s => s.Bars).Where(b => !b.Split))
                foreach (var (at, dir, k, leg) in new[] { (b.S, (b.S - b.E).Unit, b.KS, b.LegS), (b.E, (b.E - b.S).Unit, b.KE, b.LegE) })
                {
                    if (k == SlabEnd.Free) { free++; Assert.True(leg != 0, $"skaj i lirë pa këmbë te {at.X:0};{at.Y:0} kuota {fd.Fl.Z:0} L={b.Length:0} Ø split {b.Split} {b.KS}-{b.KE} legs {b.LegS}/{b.LegE}"); }
                    if (k != SlabEnd.Cont) continue;
                    cont++; Assert.True(new[] { 60, 110, 160, 210, 260, 310, 360, 460, 560 }.Any(t => fd.Fl.Slabs.Any(s => Geo.Inside(s.Outer, at + dir * t) && !s.Holes.Any(h => Geo.Inside(h, at + dir * t)))), $"shufra te {at.X:0};{at.Y:0} vazhdon ku s'ka soletë");
                }
        Assert.True(free > 20 && cont > 100, $"{free} skaje të lira, {cont} vazhdime");
    }

    [Theory, InlineData("organike"), InlineData("plane")]
    public void No_label_covers_another_text(string demo)
    {
        var p = demo == "plane" ? Demo.Plans() : Demo.PlansOrganic(); var r = new Urim(); int all = 0; var bad = new List<string>();
        foreach (var s in Pipeline.SlabSheets(p, r, new List<string>()).Where(s => s.Code.StartsWith("K-S-")))
        {
            var it = s.Build(p.Info).Items; var tx = it.OfType<Text>().Where(t => t.S.Contains('Ø') && t.S.Contains(" L=") && t.Layer == Layers.Text).ToList(); all += tx.Count;
            bool Hit(Text a, Text b)
            {
                List<P2> Q(Text t) { var u = new P2(Math.Cos(t.Rot), Math.Sin(t.Rot)); double x0 = t.Ha == HA.Left ? 0 : t.Ha == HA.Center ? -t.Width / 2 : -t.Width, y0 = t.Va == VA.Bottom ? 0 : t.Va == VA.Middle ? -t.H / 2 : -t.H; P2 O(double x, double y) => t.At + u * x + u.Perp * y; return new() { O(x0 + 0.2, y0 + 0.2), O(x0 + t.Width - 0.2, y0 + 0.2), O(x0 + t.Width - 0.2, y0 + t.H - 0.2), O(x0 + 0.2, y0 + t.H - 0.2) }; }
                var qa = Q(a); var qb = Q(b); foreach (var e in new[] { qa[1] - qa[0], qa[3] - qa[0], qb[1] - qb[0], qb[3] - qb[0] }) { var n = e.Unit; if (qa.Max(q => q.Dot(n)) <= qb.Min(q => q.Dot(n)) || qb.Max(q => q.Dot(n)) <= qa.Min(q => q.Dot(n))) return false; }
                return true;
            }
            for (int i = 0; i < tx.Count; i++) for (int j = i + 1; j < tx.Count; j++) if (Hit(tx[i], tx[j])) bad.Add($"{s.Code}: «{tx[i].S}» mbi «{tx[j].S}»");
        }
        Assert.True(all > 30, $"{all} etiketa"); Assert.True(bad.Count == 0, string.Join("\n", bad.Take(8)));
    }
}
