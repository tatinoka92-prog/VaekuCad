using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Ku muri ndryshon kënd: një stafë e vetme e mbyllur që thyhet bashkë me murin (mbi 100°), përndryshe dy stafa që kapërthehen.</summary>
public class WallBendTests
{
    static Element Wall(string id, P2 a, P2 b, double z, double t, bool basement)
    {
        return new Element
        {
            Id = id, Mark = basement ? "MP-" + id : id, Cat = Cat.Wall, Type = basement ? "MUR BAZAMENTI" : "MUR", Role = basement ? "basement" : "", B = t, H = 3000,
            P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z),
        };
    }

    static (VkProject P, Walls.Result R, Urim U) Corner(double deg, bool basement, double t2 = 250, int floors = 2)
    {
        var p = new VkProject(); double a = deg * Math.PI / 180;
        for (int i = 0; i <= floors; i++) p.Levels.Add(new Level { Name = $"KATI {i}", Elev = 3000 * i });
        for (int i = 0; i < floors; i++)
        {
            p.Elements.Add(Wall($"A{i}", new(5000, 0), new(0, 0), 3000 * i, 250, basement));
            p.Elements.Add(Wall($"B{i}", new(0, 0), new P2(5000, 0).Rot(a), 3000 * i, t2, basement));
        }
        var u = new Urim(); return (p, WallDetailer.Run(p, u, new List<string>()), u);
    }

    static IEnumerable<(WallStack S, WallStorey St, RebarSet B)> Hoops(Walls.Result r) => r.Stacks.SelectMany(s => s.Storeys.SelectMany(st => st.Bars.Where(b => b.Part == WallPart.Hoop).Select(b => (s, st, b))));

    /// <summary>Largësia e pikës nga boshti i krahut që nis te origjina.</summary>
    static double Off(P2 q, double deg) { var u = new P2(1, 0).Rot(deg * Math.PI / 180); return q.Dot(u) >= -200 ? Math.Abs(q.Cross(u)) : double.MaxValue; }

    [Theory]
    [InlineData(111, true)] [InlineData(120, true)] [InlineData(128, true)] [InlineData(160, true)]
    [InlineData(120, false)] [InlineData(159, false)] [InlineData(-128, true)] [InlineData(-160, false)]
    public void One_closed_stirrup_follows_the_bend_of_the_wall(double deg, bool basement)
    {
        var x = Corner(deg, basement); var bent = Hoops(x.R).Where(h => h.B.Curve.Count == 7).ToList();
        foreach (var g in new[] { 0.0, 3000 })
        {
            var at = bent.Where(h => Math.Abs(h.St.Z0 - g) < 10).ToList(); Assert.NotEmpty(at);
            Assert.Single(at.Select(h => h.S).Distinct());      // një mur e mban, që të mos numërohet dy herë
            Assert.Single(at.Select(h => string.Join("|", h.B.Curve.Select(q => $"{q.X:0},{q.Y:0}"))).Distinct());
            // një rresht për çdo kuotë
            var zs = at.SelectMany(h => Enumerable.Range(0, h.B.Count).Select(k => h.B.Curve[0].Z + h.B.Offset(k).Z)).OrderBy(z => z).ToList();
            Assert.True(zs.Zip(zs.Skip(1), (a, b) => b - a).Min() > 40); Assert.True(zs.Zip(zs.Skip(1), (a, b) => b - a).Max() <= 251);
        }
        var ring = bent[0].B.Curve.Select(q => q.XY).ToList(); Assert.True((ring[0] - ring[^1]).Len < 0.1);
        // në beton, me mbulesë; shkon në të dy krahët
        foreach (var (a, b) in ring.Zip(ring.Skip(1)))
            for (int i = 0; i <= 20; i++) { var q = a + (b - a) * (i / 20.0); Assert.True(Math.Min(Off(q, 0), Off(q, deg)) <= 125 - 20, $"{deg}°: {q}"); }
        Assert.Contains(ring, q => Off(q, 0) < 105 && q.X > 250); Assert.Contains(ring, q => Off(q, deg) < 105 && q.Dot(new P2(1, 0).Rot(deg * Math.PI / 180)) > 250);
        // skajet drejt 90°, dy kthesat me këndin e murit
        var ang = Enumerable.Range(0, 6).Select(i => { P2 u = (ring[(i + 1) % 6] - ring[i]).Unit, v = (ring[(i + 5) % 6] - ring[i]).Unit; return Math.Acos(Math.Clamp(u.Dot(v), -1, 1)) * 180 / Math.PI; }).ToList();
        Assert.Equal(4, ang.Count(q => Math.Abs(q - 90) < 0.5)); Assert.Equal(2, ang.Count(q => Math.Abs(q - Math.Abs(deg)) < 0.5));
        Assert.All(bent, h => Assert.True(Math.Abs(h.B.BarLength / 50 - Math.Round(h.B.BarLength / 50)) < 1e-6 && h.B.BarLength > ring.Zip(ring.Skip(1), (a, b) => (b - a).Len).Sum() + 100));
        // asnjë drejtkëndësh nuk del mbi kthesë; dy vertikalet e saj i lidh stafa C
        Assert.Contains(Hoops(x.R), h => h.B.Shape == "C" && h.B.Curve.Count == 2);
        Assert.DoesNotContain(Hoops(x.R).Where(h => h.B.Curve.Count == 5).SelectMany(h => h.B.Curve), q => Math.Min(Off(q.XY, 0), Off(q.XY, deg)) > 105);
    }

    /// <summary>Vija e murit te modeli e kalon qoshen: hekuri mbaron te qoshja, si betoni; kolona ngjitur me qoshen e mban vetë skajin e murit.</summary>
    [Theory]
    [InlineData(158, 480, false)] [InlineData(158, 480, true)] [InlineData(-150, 300, false)] [InlineData(158, 0, true)]
    public void A_wall_line_that_passes_the_corner_gives_no_steel_outside_the_concrete(double deg, double over, bool column)
    {
        var p = new VkProject(); double a = deg * Math.PI / 180; P2 u = new P2(1, 0).Rot(a), back = u * -over;
        for (int i = 0; i <= 2; i++) p.Levels.Add(new Level { Name = $"KATI {i}", Elev = 3000 * i });
        for (int i = 0; i < 2; i++)
        {
            p.Elements.Add(Wall($"A{i}", new(5000, 0), new(0, 0), 3000 * i, 250, false));
            p.Elements.Add(Wall($"B{i}", back, u * 5000, 3000 * i, 250, false));
            if (!column) continue;
            var c = u * 430 + u.Perp * -125;
            p.Elements.Add(new Element { Id = $"C{i}", Mark = "K1", Cat = Cat.Column, Type = "K80x50", B = 800, H = 500, Angle = a, P1 = new P3(c.X, c.Y, 3000 * i), P2 = new P3(c.X, c.Y, 3000 * i + 3000) });
        }
        var log = new List<string>(); var r = WallDetailer.Run(p, new Urim(), log); Assert.Equal(over > 0, log.Any(x => x.Contains("e kalon qoshen")));
        var col = p.Of(Cat.Column).Select(Beams.ColumnFootprint).FirstOrDefault();      // horizontalja që hyn te kolona është brenda betonit të saj
        foreach (var s in r.Stacks) foreach (var b in s.Storeys.SelectMany(x => x.Bars)) for (int k = 0; k < b.Count; k++) foreach (var q in b.CurveAt(k).Where(q => q.Z is > 0 and < 5700))
            Assert.True(col is not null && Geo.Inside(col, q.XY) || Math.Min(Off(q.XY, 0), Off(q.XY, deg)) <= 125, $"{b.Part} {b.Comment}: {q}");
        if (!column) return;
        // te kolona asnjë vertikale koloncine
        var ends = r.Stacks.Where(s => Math.Abs(s.U.Cross(u)) < 0.01).SelectMany(s => s.Storeys).SelectMany(x => x.Bars).Where(b => b.Part == WallPart.EndVert).SelectMany(b => Enumerable.Range(0, b.Count).Select(k => b.CurveAt(k).MinBy(q => q.Z)!.XY)).ToList();
        Assert.NotEmpty(ends); Assert.DoesNotContain(ends, q => q.Dot(u) < 850);
    }

    [Theory, InlineData(111), InlineData(128), InlineData(160)]
    public void Verticals_sit_inside_the_bent_stirrup_and_close_enough(double deg)
    {
        var x = Corner(deg, true); var s = Hoops(x.R).First(h => h.B.Curve.Count == 7); var ring = s.B.Curve.Take(6).Select(q => q.XY).ToList();
        var bars = x.R.Stacks.SelectMany(w => w.Storeys.Where(q => q.Z0 < 10).SelectMany(q => q.Bars)).Where(b => b.Part == WallPart.EndVert)
                    .SelectMany(b => Enumerable.Range(0, b.Count).Select(k => b.CurveAt(k).MinBy(q => q.Z)!.XY)).GroupBy(q => ((int)Math.Round(q.X / 5), (int)Math.Round(q.Y / 5))).Select(g => g.First())
                    .Where(q => Geo.Inside(ring, q)).ToList();
        Assert.True(bars.Count >= 12 && bars.Count % 2 == 0, $"{bars.Count} vertikale");
        // te secila kthesë e stafës një shufër, ngjitur me të
        double w = 0.5 * (16 + 8) / Math.Sin(deg * Math.PI / 360) + 6;
        foreach (int i in new[] { 1, 4 }) Assert.Contains(bars, q => (q - ring[i]).Len < w);
        // përgjatë çdo krahu hapi i shufrave të mbajtura ≤ 20 cm
        foreach (var pick in new Func<P2, bool>[] { q => (q - ring[0]).Len < 1e9 && Near(q, ring[0], ring[1]), q => Near(q, ring[1], ring[2]), q => Near(q, ring[3], ring[4]), q => Near(q, ring[4], ring[5]) })
        {
            var side = bars.Where(pick).ToList(); Assert.True(side.Count >= 3);
            var o = side[0]; var u = side.OrderByDescending(q => (q - o).Len).First() - o; var t = side.Select(q => (q - o).Dot(u.Unit)).OrderBy(q => q).ToList();
            Assert.True(t.Zip(t.Skip(1), (a, b) => b - a).Max() <= 201);
        }
        // shufrat L të kthesës rrinë brenda vertikaleve: nuk presin as stafën, as shufrat e saj
        var corner = x.R.Stacks.SelectMany(q => q.Storeys).SelectMany(q => q.Bars).Where(b => b.Part == WallPart.Corner).ToList(); Assert.NotEmpty(corner);
        foreach (var b in corner)
            for (int i = 1; i < b.Curve.Count; i++)
                Assert.All(bars, v => { P2 a = b.Curve[i - 1].XY, e = b.Curve[i].XY; var u = (e - a).Unit; double s0 = Math.Clamp((v - a).Dot(u), 0, (e - a).Len); Assert.True((v - (a + u * s0)).Len >= (16 + 12) / 2.0 - 1, $"{deg}°: {v}"); });
        static bool Near(P2 q, P2 a, P2 b) { var u = (b - a).Unit; double s = (q - a).Dot(u); return s > -20 && s < (b - a).Len + 20 && Math.Abs((q - a).Cross(u)) < 25; }
    }

    [Theory, InlineData(90), InlineData(60), InlineData(-90)]
    public void Right_and_acute_corners_keep_two_lapping_rectangles(double deg)
    {
        var x = Corner(deg, true); Assert.DoesNotContain(Hoops(x.R), h => h.B.Curve.Count == 7);
        Assert.Equal(2, Hoops(x.R).Where(h => h.B.Curve.Count == 5 && h.B.Curve.Any(q => q.XY.Len < 260)).Select(h => h.S).Distinct().Count());
    }

    [Fact]
    public void A_nearly_straight_joint_needs_no_corner_column()
    {
        var x = Corner(177, true); Assert.DoesNotContain(Hoops(x.R), h => h.B.Curve.Any(q => q.XY.Len < 1500));
    }

    [Fact]
    public void Both_walls_plan_the_same_bend_and_the_check_sees_the_stirrup_in_each_arm()
    {
        var x = Corner(128, false, 300); var plans = x.R.Stacks.Select(s => WallDetailer.Plan(x.P, x.R, s, x.U)).ToList(); Assert.Equal(2, plans.Count);
        for (int i = 0; i < plans[0].Levels.Count; i++)
        {
            var z = plans.Select(q => q.Levels[i].Zones.Single(y => y.Bend is not null)).ToList();
            Assert.Equal(1, plans.Count(q => z[0].Bend!.Owner(q)));
            for (int k = 0; k < 6; k++) Assert.True((z[0].Bend!.Ring[k] - z[1].Bend!.Ring[k]).Len < 0.5);
            foreach (int k in new[] { 0, 1 }) Assert.NotEmpty(WallBend.Outer(plans[k], plans[k].Levels[i], z[k]));
        }
        var res = Checker.Run(x.P, x.U).Where(c => c.Cat == Cat.Wall).ToList(); Assert.NotEmpty(res);
        var bad = res.SelectMany(c => c.Lines).Where(l => !l.Ok && (l.Name.Contains("skaj") || l.Name.Contains("ωwd") || l.Name.Contains("Staf"))).ToList();
        Assert.True(bad.Count == 0, string.Join("; ", bad.Select(l => $"{l.Name}: {l.Value} / {l.Limit}")));
    }

    [Fact]
    public void Bars_along_a_curved_wall_are_not_stirrups_and_the_table_gives_their_radius()
    {
        var p = Vk.Core.Sources.Demo.Wing(); var res = WallDetailer.Run(p, new Urim(), new List<string>()); var arc = res.Stacks.Where(s => s.Axis is not null).ToList(); Assert.NotEmpty(arc);
        var book = WallBook.Number(arc);
        var hor = arc.SelectMany(s => s.Storeys).SelectMany(q => q.Bars).Where(b => b.Part == WallPart.Hor).ToList(); Assert.NotEmpty(hor);
        Assert.All(hor, b => Assert.NotEqual(BarRole.Stirrup, b.Role));
        Assert.All(hor.Where(b => b.Shape == "hark"), b => { var q = book.Positions.Single(x => x.Nr == book.PosOf[b]); Assert.Equal(2, q.Sketch.Count); Assert.Contains("hark R=", q.Note); });
        // lidhëset dhe kapëset e shkurtra janë të njëjta në gjithë harkun: pak formate
        Assert.Equal(1, book.Positions.Count(q => book.PartOf[q.Nr] == WallPart.Link));
    }

    [Fact]
    public void The_corner_is_labelled_once_and_the_table_shows_the_bent_shape()
    {
        var x = Corner(160, true); var sheets = Pipeline.WallSheets(x.P, x.U, new List<string>()); Assert.NotEmpty(sheets);
        var tx = sheets.SelectMany(q => q.Content.Items.OfType<Text>()).Select(q => q.S).ToList();
        Assert.Single(tx.Where(q => q.StartsWith("koloncina: ") && q.EndsWith("e mbyllur")));
        Assert.Contains(tx, q => q.StartsWith("DETAJI I QOSHES 160°")); Assert.Contains(tx, q => q.EndsWith("C te kthesa"));
        Assert.Contains(tx, q => q is "160°" or "kënde 160°");
    }
}
