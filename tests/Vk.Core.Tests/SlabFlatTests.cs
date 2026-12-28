using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Kolona pa trarë brenda një dhome me trarë: soletë pa trarë, me trarët që marrin pjesën e tyre; në katin me trarë kolona e lirë del e kuqe.</summary>
public class SlabFlatTests
{
    [Fact]
    public void One_column_inside_a_room_makes_a_flat_slab_and_the_beams_take_their_share()
    {
        var m = Room(10000, 10000).Col(5000, 5000, 500).Slab(250, 0, -150, -150, 10150, -150, 10150, 10150, -150, 10150); var fd = m.Run();
        Assert.True(fd.Flat); var p = Assert.Single(fd.Panels);
        // vetëm kolona e mesit shpon; hapësirat 5 m deri te trarët e thjeshtë → 0.6·5 m nga çdo anë, 36 m² (pllaka elastike 0.35·q·L² = 35 m²)
        var z = Assert.Single(fd.Punch); Assert.Equal(p.PEd * 36, z.VEd, 1.0);
        for (int j = 0; j < 2; j++) Assert.Equal(5000, p.Ln[j], 1.0);
    }

    [Fact]
    public void A_free_column_in_a_floor_with_beams_is_not_silent()
    {
        var m = Room(12000, 6000).Beam(6000, 0, 6000, 6000).Col(3000, 3000).Slab(200, 0, -150, -150, 12150, -150, 12150, 6150, -150, 6150);
        Assert.Contains(m.Lines(), l => !l.Ok && l.Name.Contains("pa trarë brenda"));
    }

    [Fact]
    public void A_beam_on_one_side_does_not_take_the_punching_away()
    {
        SlabCase G() { var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2 }) foreach (int k in new[] { 0, 1, 2 }) m.Col(i * 6000, k * 6000); return m.Slab(220, 0, -200, -200, 12200, -200, 12200, 12200, -200, 12200); }
        bool Mid(SlabFloorDesign fd) => fd.Punch.Any(z => (z.Col.C - new P2(6000, 6000)).Len < 1);
        Assert.True(Mid(G().Beam(0, 6000, 6000, 6000).Run()));
        // trau kalon në të dy anët: ngarkesa hyn nga trau, por hekuri sipër mbi kolonë mbetet
        var fd = G().Beam(0, 6000, 6000, 6000).Beam(6000, 6000, 12000, 6000).Run(); Assert.True(fd.Flat); Assert.False(Mid(fd)); Assert.Contains(fd.Needs, n => n.Kind == "kolona" && (n.Pts[0] - new P2(6000, 6000)).Len < 1 && n.Prov >= n.Need - 1);
    }
}
