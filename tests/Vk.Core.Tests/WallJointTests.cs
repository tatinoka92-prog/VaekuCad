using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Koloncinat ku muret takohen: T, kryq, pranë qoshes dhe pranë derës.</summary>
public class WallJointTests
{
    static (VkProject P, Walls.Result R, Urim U) Run(bool wings, bool columns = true)
    {
        var p = Demo.Walls(lifts: 2, wings: wings); var r = new Urim { WallJointColumns = columns };
        return (p, WallDetailer.Run(p, r, new List<string>()), r);
    }
    static WallPlan Plan((VkProject P, Walls.Result R, Urim U) x, WallStack s) => WallDetailer.Plan(x.P, x.R, s, x.U);
    static WallStack Joined(Walls.Result r, string kind, Func<WallStack, bool>? where = null) =>
        r.Of(WallKind.Core).First(s => s.Joints.Any(j => j.End == -1 && j.Kind == kind) && (where?.Invoke(s) ?? true));

    [Fact]
    public void Crossing_walls_are_joined_on_both_and_belong_to_the_core()
    {
        var x = Run(true);
        var cross = x.R.Stacks.Where(s => s.Joints.Any(j => j.Kind == "+")).ToList();
        Assert.Equal(2, cross.Count);
        Assert.Same(cross[1], cross[0].Joints.Single(j => j.Kind == "+").Other);
        Assert.Same(cross[0], cross[1].Joints.Single(j => j.Kind == "+").Other);
        Assert.Equal(7, x.R.Of(WallKind.Core).Count());
        Assert.Single(x.R.Of(WallKind.Core).Select(s => s.Assembly).Distinct());
    }

    [Fact]
    public void A_wall_met_in_its_body_gets_a_joint_column_with_the_required_length()
    {
        var x = Run(true);
        var mids = x.R.Of(WallKind.Core).SelectMany(s => Plan(x, s).Levels.SelectMany(L => L.Zones.Select(z => (S: s, L, Z: z)))).Where(q => q.Z.End.Kind == EndKind.Mid).ToList();
        Assert.NotEmpty(mids);
        foreach (var (s, L, z) in mids)
        {
            Assert.True(z.Bars[^1] - z.Bars[0] >= z.End.OtherT + 2 * 100, $"{s.Mark}: krahët {z.Bars[0]:0}..{z.Bars[^1]:0}");
            Assert.InRange(z.End.Face, z.Bars[0], z.Bars[^1]);
            for (int i = 1; i < z.Bars.Count; i++) Assert.True(z.Bars[i] - z.Bars[i - 1] <= x.U.WallEndBarSpacing + 1 || !z.Own);
            Assert.True(2 * z.Bars.Count * Urim.Area(Plan(x, s).De) >= x.U.RhoWallBoundary * z.Lc * L.St.T);
        }
    }

    [Fact]
    public void Zones_of_one_wall_never_overlap()
    {
        foreach (var wings in new[] { false, true })
        {
            var x = Run(wings);
            foreach (var s in x.R.Stacks)
                foreach (var L in Plan(x, s).Levels)
                {
                    var z = L.Zones.OrderBy(q => q.Min).ToList();
                    for (int i = 1; i < z.Count; i++) Assert.True(z[i].Min > z[i - 1].Max, $"{s.Mark} {L.St.Z0}: {z[i - 1].Max:0} / {z[i].Min:0}");
                }
        }
    }

    [Fact]
    public void No_two_vertical_bars_share_a_place_where_walls_meet()
    {
        var x = Run(true);
        const double z = 5000;
        var at = new List<(string M, P2 Q)>();
        foreach (var s in x.R.Of(WallKind.Core))
            foreach (var b in s.Storeys.SelectMany(st => st.Bars).Where(b => WallPart.IsVertical(b.Part) && b.Curve.Min(q => q.Z) < z && b.Curve.Max(q => q.Z) > z))
                for (int i = 0; i < b.Count; i++) at.Add((s.Mark, b.Curve[0].XY + b.Offset(i).XY));
        Assert.True(at.Count > 100);
        for (int i = 0; i < at.Count; i++)
            for (int j = i + 1; j < at.Count; j++)
                Assert.True((at[i].Q - at[j].Q).Len > 25, $"{at[i].M} / {at[j].M} te {at[i].Q.X:0},{at[i].Q.Y:0}");
    }

    [Fact]
    public void The_pier_between_two_lift_doors_is_one_element()
    {
        var x = Run(false);
        var door = x.R.Of(WallKind.Core).Single(s => s.Base.Openings.Count == 2);
        var L = Plan(x, door).Levels[0];
        Assert.Equal(3, L.Zones.Count);
        Assert.Equal(1250, L.Zones.Max(z => z.Lc), 1);
    }

    [Fact]
    public void The_rule_can_be_switched_off()
    {
        var x = Run(true, columns: false);
        Assert.DoesNotContain(x.R.Stacks.SelectMany(s => Plan(x, s).Levels).SelectMany(L => L.Zones), z => z.End.Kind == EndKind.Mid);
    }

    [Fact]
    public void Walls_connected_to_the_core_pass_every_check()
    {
        var x = Run(true);
        var bad = Checker.Run(x.P, x.U).Where(c => c.Cat == Cat.Wall && (!c.HasRebar || c.Lines.Any(l => !l.Ok))).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad.Select(c => $"{c.Mark} {c.Where} {c.Level}: {string.Join("; ", c.Lines.Where(l => !l.Ok))}")));
    }

    [Fact]
    public void Sketches_of_the_section_stay_off_the_concrete_of_connected_walls()
    {
        var x = Run(true);
        var sh = Pipeline.WallSheets(x.P, x.U, new List<string>()).First(s => s.Title.StartsWith("KAFAZI – PRERJA"));
        Assert.Equal("A2 horizontal", sh.Format.Name);
        var walls = sh.Build(x.P.Info).Items.OfType<Hatch>().Where(h => h.Layer == Layers.ConcreteFill).Select(h => Geo.BoundsOf(h.Boundary)).ToList();
        // etiketat e pozicioneve (flluskat) bien vetëm jashtë betonit
        foreach (var t in sh.Build(x.P.Info).Items.OfType<Text>().Where(t => t.S.StartsWith("StØ") || t.S.StartsWith("ShØ")))
            Assert.False(walls.Any(w => w.Contains(t.At)), t.S);
    }
}
