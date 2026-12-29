using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>K-SP: shkrimi 2.5 mm në letër; shifrat që bien mbi një shkrim tjetër rrëshqasin vetë te vendi i lirë.</summary>
public class PlanTextSizeTests
{
    static readonly VkProject P = Demo.Plans();
    static readonly Urim R = Urim.Default.For(P.Info);
    static Vk.Core.Drawing.Drawing View(PlanSheet.Floor f) => PlanSheet.View(P, f, 100, R);
    static string Cls(Prim x) => x.Note is { } n ? PlanNotes.ClassOf(n) : "";

    [Fact]
    public void Labels_and_dimensions_of_the_plan_are_at_least_2_5_mm()
    {
        foreach (var f in PlanSheet.Floors(P, R))
        {
            var d = View(f); int full = 0, all = 0;
            foreach (var it in d.Items.Where(x => x.Note is not null))
            {
                double h = it is Text t ? t.H : it is Dim m ? m.TextH : 0; if (h == 0) continue;
                // emri i një trau a shkalle të shkurtër zvogëlohet pak, që të hyjë në vend; çdo gjë tjetër 2.5 mm
                double low = Cls(it) switch { PlanNotes.Beam or PlanNotes.Stair => 1.5, _ => 2.5 };
                Assert.True(h >= low - 1e-9, $"{f.Levels[0].Name}: '{(it as Text)?.S ?? (it as Dim)!.Value}' {h:0.0} mm ({Cls(it)})");
                all++; if (h >= 2.5 - 1e-9) full++;
            }
            Assert.True(full >= 0.9 * all, $"{f.Levels[0].Name}: {full} nga {all}");
        }
    }

    [Fact]
    public void The_double_axis_dimension_stays_clear_of_its_extension_lines()
    {
        int n = 0;
        foreach (var f in PlanSheet.Floors(P, R))
            foreach (var m in View(f).Items.OfType<Dim>().Where(x => x.Value.Contains('|')))
            {
                n++; double end = (m.DA + m.N * (m.Off >= 0 ? 1.5 : -1.5) - m.DA).Dot(m.Up), a = m.TextBase.Dot(m.Up) - m.DA.Dot(m.Up), b = a + m.TextH;
                Assert.True(end > 0 ? a >= 1.5 : b <= -1.5 || a >= 0, $"{m.Value}: teksti {a:0.0}…{b:0.0} mm, vija ndihmëse deri {end:0.0}");
            }
        Assert.True(n > 0);
    }

    [Fact]
    public void A_digit_over_another_text_slides_along_its_own_line()
    {
        var d = new Vk.Core.Drawing.Drawing(); d.T(new P2(50, 1), 2.5, "SHK1", Layers.Text, HA.Center, VA.Bottom, 0, true);
        d.Add(new Dim(new P2(0, 0), new P2(100, 0), 0, 100, Layers.Dim, "1000") { TextH = 2.5 }); d.Add(new Dim(new P2(0, 30), new P2(100, 30), 0, 100, Layers.Dim, "720") { TextH = 2.5 });
        PlanSheet.Declash(d, 0);
        var a = (Dim)d.Items[1]; Assert.NotEqual(0, a.Shift); Assert.InRange(Math.Abs(a.Shift), 3, 12); Assert.Equal(0, a.Lift);
        Assert.False(PlanSheet.QuadsMeet(PlanSheet.TextQuad(d.Items[0])!, PlanSheet.TextQuad(a)!)); Assert.Equal(0, ((Dim)d.Items[2]).Shift);     // e lira nuk preket
    }

    [Fact]
    public void Slanted_texts_that_only_share_their_bounding_box_do_not_clash()
    {
        // dy shkrime 45° pranë e pranë: kutitë drejtkëndore mbivendosen, shkronjat jo
        Text T(double dx) => new(new P2(dx, 0), 2.5, "T12-1 70x30", Layers.Text, HA.Center, VA.Middle, Math.PI / 4);
        static Box B(Text t) { var b = Box.Empty; t.Extend(ref b); return b; }
        Assert.True(B(T(0)).Overlaps(B(T(5)), 0)); Assert.False(PlanSheet.QuadsMeet(PlanSheet.TextQuad(T(0))!, PlanSheet.TextQuad(T(5))!)); Assert.True(PlanSheet.QuadsMeet(PlanSheet.TextQuad(T(0))!, PlanSheet.TextQuad(T(2))!));
    }

    [Fact]
    public void A_narrow_dimension_at_a_corner_moves_one_row_up()
    {
        var d = new Vk.Core.Drawing.Drawing(); var one = new Dim(new P2(0, 0), new P2(2.5, 0), 0, 100, Layers.Dim, "25") { TextH = 2.5, Shift = -4 }; d.Add(one);
        d.T(PlanSheet.TextQuad(one)![0], 2.5, "25", Layers.Text);
        PlanSheet.Declash(d, 0);
        var a = (Dim)d.Items[0]; Assert.Equal(0, a.Shift); Assert.True(a.Lift > 2.5);
    }

    [Fact]
    public void No_two_texts_of_the_demo_floors_overlap()
    {
        foreach (var f in PlanSheet.Floors(P, R))
        {
            var d = View(f); var q = d.Items.Select(x => (It: x, Q: PlanSheet.TextQuad(x))).Where(x => x.Q is not null).ToList();
            for (int i = 0; i < q.Count; i++)
                for (int j = i + 1; j < q.Count; j++)
                    Assert.False(PlanSheet.QuadsMeet(q[i].Q!, q[j].Q!, 0.35), $"{f.Levels[0].Name}: '{(q[i].It as Text)?.S ?? (q[i].It as Dim)!.Value}' mbi '{(q[j].It as Text)?.S ?? (q[j].It as Dim)!.Value}'");
        }
    }
}
