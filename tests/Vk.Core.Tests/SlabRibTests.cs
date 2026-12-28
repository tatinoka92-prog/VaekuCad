using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Ballkoni i plotë me traveta pas traut (EC2 6.1, 6.2, 9.2.1.3): hekuri sipër hyn drejt në shtresë dhe momentin e mbajnë brinjët; përdredhja mbetet vetëm kur pas traut nuk ka asgjë.</summary>
public class SlabRibTests
{
    static readonly P2 X = new(1, 0);
    /// <summary>Dhomë 5 × 6 m me traveta 30 cm (brinjët pingul me traun e ballkonit) dhe ballkon i plotë pas traut të djathtë.</summary>
    static SlabCase M(double h, double tip, double dz = 0, bool ribs = true)
    {
        var m = ribs ? Room(5000, 6000) : new SlabCase().Beam(5000, 0, 5000, 6000).Col(5000, 0).Col(5000, 6000); if (ribs) m.SlabOf("ST 30 traveta një drejtim", 300, 0, -150, -150, 5150, -150, 5150, 6150, -150, 6150);
        return m.Slab(h, dz, 5150, -150, 5150 + tip, -150, 5150 + tip, 6150, 5150, 6150);
    }
    static List<SlabBar> TopBars(SlabFloorDesign fd, SlabPanelDesign pd) => fd.Sets.Where(s => s.Panel == fd.Panels.IndexOf(pd) && s.Layer == SlabLayer.Top && s.Role == SlabSet.Mesh && Math.Abs(s.W.X) > 0.9).SelectMany(s => s.Bars).ToList();

    [Fact]
    public void Balcony_bars_run_on_into_the_topping_of_the_joists()
    {
        var m = M(180, 1800); var fd = m.Run(); var (bal, j) = At(fd, 6000, 3000, X); Assert.Equal("konsol", bal.Kind[j]);
        // l = 1.8 + 0.09 = 1.89 m; nga faqja e traut (x = 4850) shufrat hyjnë ≥ drita e konsolit 1.8 m, drejt, pa grep, deri 12 m, në 5 cm (te qoshet ka kolona dhe trarë paralelë)
        var top = TopBars(fd, bal).Where(b => b.T is > 300 and < 5700).ToList(); Assert.NotEmpty(top);
        Assert.All(top, b => { bool s = b.S.X < b.E.X; Assert.True(Math.Min(b.S.X, b.E.X) <= 4850 - 1800 + 1, $"{b.S.X:0} {b.E.X:0}"); Assert.Equal(0, s ? b.LegS : b.LegE); Assert.True(b.Length <= 12000); Assert.Equal(0, b.Length % 50, 0.5); });
        var lines = m.Lines(); Assert.DoesNotContain(lines, l => l.Name.Contains("pa soletë pas")); var rib = Assert.Single(lines, l => l.Name.Contains("traveta pas")); Assert.True(rib.Ok, rib.Line);
        // brinjët: momenti i ballkonit për 62.5 cm; skaji nuk është vazhdim, pra asnjë shufër e travetës nuk kalon traun
        var pn = m.Joists().Panels.Single(); var dr = pn.Dirs[0]; int k = dr.Hog[0] > 0 ? 0 : 1; Assert.Equal(Math.Max(bal.MSup[j, 0], bal.MSup[j, 1]), dr.Hog[k], 1.0); Assert.Equal(JoistEnd.Edge, dr.Ends[k]);
        Assert.DoesNotContain(JoistDesign.RibBars(pn.R, pn, dr), b => b.Name.Contains("vazhd")); Assert.True(pn.Checks.All(c => c.Ok), string.Join("; ", pn.Checks.Where(c => !c.Ok).Select(c => c.Line)));
    }

    [Fact]
    public void Ribs_too_weak_for_the_balcony_ask_for_a_solid_strip()
    {
        // brinja 12.5 × 30: d ≈ 27 cm, MRd = 0.295·125·270²·17 = 45.7 kNm; ballkoni 3.6 m jep ≈ 22·3.7²/2·0.625 ≈ 90 kNm për brinjë
        var m = M(300, 3600); var rib = Assert.Single(m.Lines(), l => l.Name.Contains("traveta pas")); Assert.Contains("brez i plotë", rib.Line); Assert.DoesNotContain(m.Lines(), l => l.Name.Contains("pa soletë pas"));
        var h = JoistDesign.Hogging(m.R, 40, 5, 5, 270, 500); Assert.Equal(0.295 * 125 * 270 * 270 * 17 / 1e6, h.MRd, 0.01); Assert.Equal(5 * 5 / 2.0 + 40 / 5.0, h.V, 0.01); Assert.Equal(0, h.Band);
        // M(x) = 60 − 24.5·x + 2.5·x² = 45.7 → x = 0.62 m → 75 cm
        Assert.Equal(750, JoistDesign.Hogging(m.R, 60, 5, 5, 270, 700).Band);
    }

    [Theory]
    [InlineData(-100, true)]
    [InlineData(0, false)]
    public void Torsion_stays_where_nothing_holds_the_balcony(double step, bool ribs)
    {
        var m = M(180, 1800, step, ribs); var fd = m.Run(); var (bal, _) = At(fd, 6000, 3000, X);
        Assert.Contains(m.Lines(), l => l.Name.Contains("pa soletë pas")); Assert.DoesNotContain(m.Lines(), l => l.Name.Contains("traveta pas"));
        Assert.All(TopBars(fd, bal).Where(b => b.T is > 300 and < 5700), b => { Assert.True(Math.Min(b.S.X, b.E.X) >= 4850); Assert.True((b.S.X < b.E.X ? b.LegS : b.LegE) <= -100); });
    }

    [Fact]
    public void A_moment_over_the_section_is_said_in_words()
    {
        var m = M(100, 4500); var fd = m.Run(); var all = m.Lines(); var line = Assert.Single(all, l => l.Name.StartsWith("Aftësia e seksionit"));
        Assert.False(line.Ok); Assert.Contains("kalon aftësinë e seksionit", line.Fix);
        Assert.All(all, l => { Assert.DoesNotContain("∞", l.Line + l.Fix); Assert.DoesNotContain("Infinity", l.Line + l.Fix); });
        Assert.All(fd.Needs, n => Assert.True(double.IsFinite(n.Need) && double.IsFinite(n.Prov))); Assert.All(fd.Panels, p => Assert.All(new[] { p.AsSup[0, 0], p.AsSup[0, 1], p.AsSup[1, 0], p.AsSup[1, 1], p.AsBot[0], p.AsBot[1] }, a => Assert.True(double.IsFinite(a))));
        Assert.NotEmpty(TopBars(fd, At(fd, 7000, 3000, X).P));
    }

    [Fact]
    public void A_landing_joined_to_a_strip_held_by_a_wall_is_a_short_cantilever()
    {
        // korridor 1.4 m që del nga muri (x = −125), 7 m i gjatë; sheshi 1.4 × 2 m vazhdon pa tra përtej fundit të murit (y = 0)
        var m = new SlabCase().Wall(0, 0, 0, 7000).Slab(200, 0, -1525, 0, 125, 0, 125, 7000, -1525, 7000).Slab(200, 0, -1525, -2000, -125, -2000, -125, 0, -1525, 0); var fd = m.Run();
        var (sh, j) = At(fd, -800, -1000, new P2(0, 1)); Assert.Equal("konsol", sh.Kind[j]);
        // forca shkon te muri me 45°: l = 2 m + b/2, me b ≤ 1.4 m (jo 2 + 7 m)
        Assert.InRange(sh.Ln[j], 2300, 2750); double l = sh.Ln[j] / 1000 + 0.1; Assert.Equal((sh.PEd + 3) * l * l / 2 + 1.35 * l, Math.Max(sh.MSup[j, 0], sh.MSup[j, 1]), 0.3);
        Assert.DoesNotContain(m.Lines(), x => x.Name.Contains("Mbështetja e soletës") || x.Name.StartsWith("Aftësia"));
        // hekuri sipër kalon bashkimin me b + lbd
        var top = fd.Sets.Where(s => s.Panel == fd.Panels.IndexOf(sh) && s.Layer == SlabLayer.Top && s.Role == SlabSet.Mesh && Math.Abs(s.W.Y) > 0.9).SelectMany(s => s.Bars).ToList(); Assert.NotEmpty(top);
        Assert.True(top.Max(b => Math.Max(b.S.Y, b.E.Y)) >= 700 + 400, $"{top.Max(b => Math.Max(b.S.Y, b.E.Y)):0}");
    }

    [Fact]
    public void Slabs_and_ribs_are_seen_behind_a_wide_flat_beam()
    {
        // trarë 130 × 30 (më të gjerë se 1.2 m): soleta pas tyre është vazhdim, dhe travetat pas tyre mbajnë ballkonin
        SlabCase F() { var m = new SlabCase(); foreach (double x in new[] { 0.0, 5000, 10000 }) m.Beam(x, 0, x, 6000, 1300, 300).Col(x, 0).Col(x, 6000); return m; }
        var (p, j) = At(F().Slab(180, 0, 0, 0, 10000, 0, 10000, 6000, 0, 6000).Run(), 2500, 3000, X); Assert.Equal(1, p.Conts(j));
        var b = F().SlabOf("ST 30 traveta një drejtim", 300, 0, 0, 0, 10650, 0, 10650, 6000, 0, 6000).Slab(180, 0, 10650, 0, 12450, 0, 12450, 6000, 10650, 6000);
        Assert.DoesNotContain(b.Lines(), l => l.Name.Contains("pa soletë pas")); Assert.Contains(b.Lines(), l => l.Ok && l.Name.Contains("traveta pas"));
    }

    [Fact]
    public void A_drawing_gap_of_2_mm_or_a_crossing_beam_is_not_a_void_behind_the_balcony()
    {
        // skaji i ballkonit 2.5 mm larg traut, dhe një tra 120 cm pingul me të në mes të dhomës (rreshtat e tij hyjnë në të, jo në boshllëk)
        var m = Room(5000, 6000).Beam(0, 3000, 5000, 3000, 1200, 300).SlabOf("ST 30 traveta një drejtim", 300, 0, -150, -150, 5150, -150, 5150, 6150, -150, 6150).Slab(180, 0, 5152.5, -150, 6950, -150, 6950, 6150, 5152.5, 6150);
        Assert.DoesNotContain(m.Lines(), l => l.Name.Contains("pa soletë pas")); var fd = m.Run(); var (bal, _) = At(fd, 6000, 1500, X);
        Assert.All(TopBars(fd, bal).Where(b => b.T is > 500 and < 2200 or > 3800 and < 5500), b => Assert.True(Math.Min(b.S.X, b.E.X) <= 4850 - 1800 + 3, $"{b.T:0}: {b.S.X:0}"));
    }
}
