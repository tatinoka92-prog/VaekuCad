using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Muret dhe kolonat që nisen mbi soletë: ngarkesë e soletës, jo mbështetje (EC2 5.1.1, 5.3.1).</summary>
public class SlabFeetTests
{
    static readonly P2 X = new(1, 0), Y = new(0, 1);
    static SlabCase Balcony(bool parapet) { var m = Room(5000, 5000).Slab(180, 0, -150, -1950, 5150, -1950, 5150, 5150, -150, 5150); return parapet ? m.Wall(-150, -1875, 5150, -1875, 150, 1000) : m; }

    [Fact]
    public void A_parapet_at_the_tip_loads_the_cantilever()
    {
        var (a, j) = At(Balcony(false).Run(), 2500, -1000, Y); var fd = Balcony(true).Run(); var (b, k) = At(fd, 2500, -1000, Y);
        Assert.Equal("konsol", b.Kind[k]);
        // 1.35·25·0.15·1.0 = 5.06 kN/m në krahun 1.80 − 0.075 + 0.18/2 = 1.815 m → +9.2 kNm/m
        Assert.Equal(1.35 * 25 * 0.15 * 1.815, b.MSup[k, 1] + b.MSup[k, 0] - a.MSup[j, 0] - a.MSup[j, 1], 0.2);
        Assert.True(b.ProvTop(k) >= 700, $"{b.ProvTop(k):0}");
        Assert.DoesNotContain(fd.Fl.Supports, s => Geo.Inside(s, new P2(2500, -1875)));
    }

    [Fact]
    public void A_wall_that_starts_on_the_slab_does_not_carry_it()
    {
        SlabCase Slab() => Room(8000, 12000).Slab(200, 0, -150, -150, 8150, -150, 8150, 12150, -150, 12150).Storey();
        var plain = Slab().Run(); Assert.Single(plain.Panels); var (p0, j0) = At(plain, 2000, 6000, X);
        var m = Slab().Wall(4000, 150, 4000, 11850, 250, 3000); var over = m.Run(); Assert.Single(over.Panels); var (p1, j1) = At(over, 2000, 6000, X);
        // 1.35·25·0.25·3.0 = 25.3 kN/m në mes të hapësirës 7.9 m: P·l/4 × pjesa e drejtimit
        Assert.Equal(25.3 * 7.9 / 4 * p1.Share[j1], p1.MSpan[j1] - p0.MSpan[j0], 2.5);
        Assert.Contains(m.Lines(), l => !l.Ok);
        // muri që vazhdon poshtë mbetet mbështetje: dy panele me hapësira 3.7 m
        var both = Slab().Wall(4000, 150, 4000, 11850, 250, 3000).Wall(4000, 150, 4000, 11850).Run(); Assert.Equal(2, both.Panels.Count);
        Assert.All(both.Panels, q => Assert.InRange(q.Ln.Min(), 3600, 3850));
    }

    [Fact]
    public void A_wall_on_a_beam_leaves_the_slab_as_it_is()
    {
        SlabCase Two() => Room(8000, 5000).Beam(4000, 0, 4000, 5000).Slab(160, 0, -150, -150, 8150, -150, 8150, 5150, -150, 5150).Storey();
        var a = Two().Run(); var b = Two().Wall(4000, 150, 4000, 4850, 250, 3000).Run();
        Assert.Equal(2, a.Panels.Count); Assert.Equal(2, b.Panels.Count);
        for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) Assert.Equal(a.Panels[i].MSpan[j], b.Panels[i].MSpan[j], 6);
    }

    [Fact]
    public void A_wall_partly_over_a_wall_below_is_a_deep_beam_only_within_its_reach()
    {
        SlabCase Slab() => Room(8000, 8000).Wall(4000, 150, 4000, 4000).Slab(200, 0, -150, -150, 8150, -150, 8150, 8150, -150, 8150).Storey();
        // del 1.2 m ≤ h/2 = 1.5 m përtej murit poshtë: mbetet mbështetje
        Assert.DoesNotContain(Slab().Wall(4000, 150, 4000, 5200, 250, 3000).Run().Fl.Cuts, c => c.Rest is not null);
        // del 3 m: ngarkesë, ndërsa pjesa mbi murin poshtë mban si më parë
        var far = Slab().Wall(4000, 150, 4000, 7000, 250, 3000).Run().Fl;
        var rest = Assert.Single(far.Cuts, c => c.Rest is not null).Rest!; Assert.Single(rest.Held);
        Assert.Contains(far.Supports, s => Geo.Inside(s, new P2(4000, 2000))); Assert.DoesNotContain(far.Supports, s => Geo.Inside(s, new P2(4000, 6000)));
    }

    [Fact]
    public void A_parapet_loads_the_joists_of_a_balcony()
    {
        SlabCase J(bool parapet) { var m = Room(5000, 5000).SlabOf("ST 30 traveta një drejtim", 300, 0, -150, -2650, 5150, -2650, 5150, 5150, -150, 5150); return parapet ? m.Wall(-150, -2575, 5150, -2575, 150, 1000) : m; }
        JoistDir Tip(SlabCase m) => m.Joists().Panels.SelectMany(p => p.Dirs).Single(d => d.Tip >= 0); JoistDir a = Tip(J(false)), b = Tip(J(true));
        // 5.06 kN/m · 0.62 m (hapi i brinjëve) · 2.575 m
        double step = J(false).Joists().Panels[0].I / 1000;
        Assert.Equal(5.06 * step * 2.575, b.MSup.Max() - a.MSup.Max(), 0.3); Assert.True(b.AsTop.Max() > a.AsTop.Max() + 80);
    }

    [Fact]
    public void A_column_on_a_slab_with_beams_bends_and_punches_it()
    {
        SlabCase Slab(double n) => Room(6000, 6000).Slab(250, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150).Storey().Col(3000, 3000, 400, n, n > 0);
        var none = Room(6000, 6000).Slab(250, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150).Run(); var fd = Slab(600).Run(); var (p, j) = At(fd, 1000, 1000, X);
        // vija e plastifikimit për pikë në mes të një pllake katrore: M ≥ P/8 = 75 kNm/m në çdo drejtim
        Assert.True(p.MSpan[j] - none.Panels[0].MSpan[0] > 75, $"{p.MSpan[j]:0}");
        var z = Assert.Single(fd.Punch); Assert.True(z.Under); Assert.Equal(600, z.VEd, 1);
        Assert.Contains(Slab(4000).Lines(), l => !l.Ok);
    }
}
