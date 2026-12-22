using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Stili VAEKU i armimit të mureve (Urban Homes, K-10…K-14).</summary>
public class WallStyleTests
{
    static Walls.Result Build(Urim r)
    {
        var p = Demo.Walls();
        Pipeline.Detail(p, r, new List<string>());
        return Walls.Build(p, r.For(p.Info));
    }

    static IEnumerable<RebarSet> Bars(Walls.Result res, Func<WallStack, bool> which) =>
        res.Stacks.Where(which).SelectMany(s => s.Storeys).SelectMany(st => st.Bars);

    [Fact]
    public void Body_horizontals_are_straight_distribution_bars_and_closed_stirrups_stay_at_junctions_and_ends()
    {
        var res = Build(Urim.Default);
        var seismic = Bars(res, s => s.Kind != WallKind.Basement).ToList();
        Assert.Contains(seismic, b => b.Part == WallPart.Hor);
        Assert.DoesNotContain(seismic, b => b.Part is WallPart.HorHoop or WallPart.HorU);
        // stafat e mbyllura: vetëm te elementet skajore (skajet, qoshet, T-të), jo sa gjithë krahu
        var hoops = seismic.Where(b => b.Part == WallPart.Hoop).ToList();
        Assert.NotEmpty(hoops);
        Assert.All(hoops, b =>
        {
            double span = b.Curve.Max(q => q.XY.X) - b.Curve.Min(q => q.XY.X);
            double spanY = b.Curve.Max(q => q.XY.Y) - b.Curve.Min(q => q.XY.Y);
            Assert.True(Math.Max(span, spanY) <= 1500, $"stafë {Math.Max(span, spanY):0} mm");
        });
    }

    [Fact]
    public void Verticals_end_with_a_hook_into_the_slab_instead_of_top_caps()
    {
        var r = Urim.Default;
        var res = Build(r);
        foreach (var s in res.Stacks.Where(s => s.Kind != WallKind.Basement))
        {
            var top = s.Storeys[^1];
            Assert.DoesNotContain(top.Bars, b => b.Part == WallPart.TopCap && b.Curve[1].Z > top.Z1 - top.SlabDepth - 150);
            var v = top.Bars.Where(b => b.Part is WallPart.Vert or WallPart.EndVert && b.Curve.Max(q => q.Z) > top.Z1 - 100).ToList();
            Assert.NotEmpty(v);
            Assert.All(v, b =>
            {
                // këmba e fundit horizontale, brenda soletës
                Assert.True(Math.Abs(b.Curve[^1].Z - b.Curve[^2].Z) < 1, $"{s.Mark}: maja pa kthim");
                Assert.InRange(b.Curve[^1].Z, top.Z1 - top.SlabDepth, top.Z1);
                Assert.True((b.Curve[^1] - b.Curve[^2]).Len >= 140);
            });
        }
    }

    [Fact]
    public void Lintels_have_90_degree_hooks_and_skin_bars_when_deep()
    {
        var res = Build(Urim.Default);
        var core = res.Stacks.Where(s => s.Kind == WallKind.Core).ToList();
        var lintel = Bars(res, s => s.Kind == WallKind.Core).Where(b => b.Part == WallPart.Lintel).ToList();
        Assert.NotEmpty(lintel);
        Assert.All(lintel, b => Assert.Equal(4, b.Curve.Count));
        // dera 210 në kat 320 → arkitra 110 cm: ka shufra anësore Ø12
        Assert.Contains(lintel, b => b.Dia == Urim.Default.LintelSkinDia);
    }

    [Fact]
    public void Horizontals_are_cranked_into_the_boundary_elements_without_caps_or_corner_L()
    {
        var res = Build(Urim.Default);
        var core = Bars(res, s => s.Kind == WallKind.Core).ToList();
        // thyerja: v ndryshon përgjatë shufrës (brenda stafës te skaji)
        Assert.Contains(core, b => b.Part == WallPart.Hor && b.Curve.Count >= 4);
        Assert.DoesNotContain(core, b => b.Part is WallPart.Corner);
        Assert.All(core.Where(b => b.Part == WallPart.Hor), b => Assert.True(b.Length <= Urim.Default.MaxBarLength));
    }

    [Fact]
    public void Verticals_go_storey_by_storey_like_columns()
    {
        // Urimi (dhjetor 2026): "edhe te muret armimi vertikal bëhet çdo kat si kolonat" – çdo shufër fillon te soleta
        // (ose ankeri në themel) dhe del l0 mbi soletën sipër; asnjë mbivendosje në mes të murit, asnjë grup
        var r = Urim.Default;
        Assert.False(r.WallVertStagger);
        var res = Build(r);
        foreach (var s in res.Stacks.Where(x => x.Kind != WallKind.Basement))
            foreach (var st in s.Storeys)
                foreach (var b in st.Bars.Where(b => b.Part is WallPart.Vert or WallPart.EndVert))
                {
                    Assert.Equal(0, b.Group);
                    double lap = r.WallLap(b.Dia), lo = b.Curve.Min(q => q.Z), hi = b.Curve.Max(q => q.Z);
                    Assert.True(lo >= st.Z0 - lap - st.SlabDepth - 1, $"{s.Mark}: vertikalja fillon {st.Z0 - lo:0} mm nën katin");
                    // l0 mbi soletë (+ deri 5 cm nga gjatësia me numër fiks, p.sh. 410 jo 407)
                    Assert.True(hi <= st.Z1 + lap + r.LengthStep + 1, $"{s.Mark}: vertikalja del {hi - st.Z1:0} mm mbi katin");
                    // pa mbivendosje në mes të katit: fillon poshtë ose te soleta, ose mbi një hapje
                    Assert.True(lo <= st.Z0 + 1 || st.Openings.Count > 0, $"{s.Mark}: vertikalja fillon në mes të katit ({lo - st.Z0:0} mm)");
                }
    }

    [Fact]
    public void Verticals_come_in_staggered_groups_with_stock_lengths()
    {
        // opsioni i Objektit D (wallVertStagger = true)
        var r = new Urim { WallVertStagger = true };
        var res = Build(r);
        var core = res.Stacks.First(s => s.Kind == WallKind.Core);
        var v = core.Storeys.SelectMany(st => st.Bars).Where(b => WallPart.IsVertical(b.Part)).ToList();
        // ankerat 3 m dhe 4 m, copat e mesme 6 m (pjesëtues të 12 m)
        var starters = v.Where(b => b.Part == WallPart.Starter).Select(b => b.Length).Distinct().ToList();
        Assert.Contains(3000.0, starters);
        Assert.Contains(4000.0, starters);
        Assert.Contains(v, b => Math.Abs(b.Length - r.WallVertPiece) < 1);
        Assert.All(v, b => Assert.True(b.Length <= r.MaxBarLength));
        // mbivendosjet e grupeve nuk bien në të njëjtën kuotë
        var tops = v.Where(b => b.Part == WallPart.Starter).Select(b => Math.Round(b.Curve.Max(q => q.Z))).Distinct().ToList();
        Assert.True(tops.Count >= 2);
    }

    [Fact]
    public void Leg_hoops_remain_an_option()
    {
        var res = Build(Urim.Default);
        Assert.Contains(Bars(res, s => s.Kind == WallKind.Basement), b => b.Part == WallPart.Hor);

        var hoops = Build(new Urim { WallHorHoops = true });
        var seismic = Bars(hoops, s => s.Kind != WallKind.Basement).ToList();
        var hs = seismic.Where(b => b.Part == WallPart.HorHoop).ToList();
        Assert.NotEmpty(hs);
        Assert.All(hs, b => Assert.True((b.Curve[0] - b.Curve[^1]).Len < 1 && b.Length <= Urim.Default.MaxBarLength));

        var old = Build(new Urim { WallTopHook = false, LintelHooks = false });
        Assert.Contains(Bars(old, s => s.Kind != WallKind.Basement), b => b.Part == WallPart.TopCap);
    }
}
