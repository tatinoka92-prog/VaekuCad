using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Hapësirat e vërteta të soletës: bashkimet pa tra, ballkonet rreth qoshes, shkallët mbi tra, vazhdimi mbi konsol (EC2 5.3.1, 5.3.2, 9.3).</summary>
public class SlabSpanTests
{
    static readonly P2 Y = new(0, 1);
    static bool Red(SlabCase m, string name) => m.Lines().Any(l => !l.Ok && l.Name.Contains(name));

    [Fact]
    public void Two_slabs_that_meet_without_a_beam_span_between_the_real_supports()
    {
        SlabCase Beams() => Room(13000, 6000);
        var (one, k) = At(Beams().Slab(180, 0, -150, -150, 13150, -150, 13150, 6150, -150, 6150).Run(), 6500, 2000, Y);
        var fd = Beams().Slab(180, 0, -150, -150, 13150, -150, 13150, 3000, -150, 3000).Slab(180, 0, -150, 3000, 13150, 3000, 13150, 6150, -150, 6150).Run();
        // l = 5.7 + 0.18 = 5.88 m, jo 2 × 3 m: M = p·l²/8 (jo p·3²/11)
        Assert.Equal(one.PEd * 5.88 * 5.88 / 8, one.MSpan[k], 0.1);
        foreach (double y in new[] { 1500.0, 4500 })
        {
            var (p, j) = At(fd, 6500, y, Y); Assert.Equal(one.MSpan[k], p.MSpan[j], 0.1); Assert.True(p.ProvBot(j) >= one.AsBot[k] - 1);
        }
        // shufrat e poshtme mbivendosen te bashkimi, me l0 gjithsej
        var bot = fd.Sets.Where(s => s.Layer == SlabLayer.Bottom && s.Role == SlabSet.Mesh && Math.Abs(s.W.Y) > 0.9).ToList(); double up = bot.Where(s => s.Panel == 0).SelectMany(s => s.Bars).Max(b => Math.Max(b.S.Y, b.E.Y)), dn = bot.Where(s => s.Panel == 1).SelectMany(s => s.Bars).Min(b => Math.Min(b.S.Y, b.E.Y));
        Assert.True(Math.Max(up, 6000 - dn) - 3000 >= new Urim().Lap(bot[0].Dia) / 2 - 1, $"{up:0} {dn:0}");
    }

    [Fact]
    public void A_joint_at_two_levels_without_a_beam_is_red()
    {
        var m = Room(13000, 6000).Slab(180, 0, -150, -150, 13150, -150, 13150, 3000, -150, 3000).Slab(180, -100, -150, 3000, 13150, 3000, 13150, 6150, -150, 6150);
        Assert.True(Red(m, "tjetër kuotë"));
    }

    [Fact]
    public void A_corner_balcony_is_a_cantilever_from_both_walls()
    {
        SlabCase L() => Room(5000, 5000).Slab(180, 0, -150, -150, 6950, -150, 6950, 6950, -150, 6950); var fd = L().Run();
        var bal = fd.Panels.Single(q => q.A.Contains(new P2(6000, 2500))); Assert.True(bal.Corner); double p = bal.PEd;
        for (int j = 0; j < 2; j++)
        {
            Assert.Equal("konsol", bal.Kind[j]); Assert.Equal(1800, bal.Ln[j], 60.0); Assert.Equal(1, bal.Share[j]);
            // l = 1.8 + 0.09 = 1.89 m, ballkoni 4 kN/m² (2 më shumë se dhoma: +3 llogaritëse), 1 kN/m parapet në majë: 16.13·1.89²/2 + 1.35·1.89 = 31.4
            Assert.Equal((p + 3) * 1.89 * 1.89 / 2 + 1.35 * 1.89, Math.Max(bal.MSup[j, 0], bal.MSup[j, 1]), 0.3);
            Assert.True(bal.ProvTop(j) >= 480);
        }
        // te qoshja 1.5 herë momenti: shtesa ndërmjet shufrave
        Assert.Contains(fd.Sets, s => s.Role == SlabSet.Extra && s.Layer == SlabLayer.Top); Assert.Contains(fd.Needs, n => n.Kind == "konsoli" && n.Need > 1.45 * bal.AsSup[n.J, 0] + 1.45 * bal.AsSup[n.J, 1]);
        Assert.All(fd.Needs, n => Assert.True(n.Prov >= n.Need - 1, $"{n.Kind} {n.Prov:0} < {n.Need:0}"));
    }

    [Theory]
    [InlineData(-300)]
    [InlineData(-150)]
    public void A_lower_balcony_is_anchored_in_the_beam_and_the_room_gets_its_own_bars(double step)
    {
        var m = Room(9000, 5000).Slab(180, 0, -150, 0, 9150, 0, 9150, 5150, -150, 5150).Slab(180, step, -150, -1950, 9150, -1950, 9150, 0, -150, 0); var fd = m.Run();
        var (bal, j) = At(fd, 4500, -1000, Y); var (room, k) = At(fd, 4500, 2500, Y); Assert.Equal("konsol", bal.Kind[j]); int pb = fd.Panels.IndexOf(bal), pr = fd.Panels.IndexOf(room);
        double need = Math.Max(bal.AsSup[j, 0], bal.AsSup[j, 1]); Assert.True(need > 450);
        // konsoli: asnjë shufër e sipërme nuk kalon trarin 30 cm (faqja tjetër te y = +150), dhe ka këmbë poshtë
        var top = fd.Sets.Where(s => s.Panel == pb && s.Layer == SlabLayer.Top && Math.Abs(s.W.Y) > 0.9).SelectMany(s => s.Bars).ToList(); Assert.NotEmpty(top);
        Assert.All(top, b => { Assert.True(Math.Max(b.S.Y, b.E.Y) <= 150); Assert.True((b.S.Y > b.E.Y ? b.LegS : b.LegE) <= -100); });
        // dhoma: shtesa me këmbë në tra, ≥ As e konsolit bashkë me rrjetën, dhe ≥ drita e konsolit brenda
        var extra = Assert.Single(fd.Sets.Where(s => s.Panel == pr && s.Role == SlabSet.Extra).Select(s => (s.Dia, s.S)).Distinct()); Assert.True(room.ProvTop(k) + Urim.Area(extra.Dia) * 1000 / extra.S >= need - 1);
        Assert.All(fd.Sets.Where(s => s.Panel == pr && s.Role == SlabSet.Extra).SelectMany(s => s.Bars), b => { Assert.True(Math.Min(b.S.Y, b.E.Y) >= -150); Assert.True(Math.Max(b.S.Y, b.E.Y) >= 150 + 1800 - 50); });
    }

    [Fact]
    public void Balconies_do_not_fix_the_ends_of_the_span()
    {
        var fd = Room(13000, 6000).Slab(180, 0, 0, -1150, 13000, -1150, 13000, 7150, 0, 7150).Run(); var (p, j) = At(fd, 6500, 3000, Y);
        Assert.Equal(p.PEd * 5.88 * 5.88 / 8, p.MSpan[j], 0.1); Assert.Equal(0, p.Conts(j));
        // tri hapësira: e mesit mbetet e vazhduar në të dy anët
        var three = new SlabCase(); foreach (double y in new[] { 0.0, 5000, 10000, 15000 }) { three.Beam(0, y, 13000, y); three.Col(0, y); three.Col(13000, y); }
        var (mid, k) = At(three.Slab(180, 0, 0, -150, 13000, -150, 13000, 15150, 0, 15150).Run(), 6500, 7500, Y); Assert.Equal(2, mid.Conts(k)); Assert.Equal(mid.PEd * 4.88 * 4.88 / 16, mid.MSpan[k], 0.1);
    }

    [Fact]
    public void A_cantilever_with_no_slab_behind_its_beam_is_torsion()
    {
        var m = new SlabCase().Beam(0, 0, 6000, 0).Col(0, 0).Col(6000, 0).Slab(180, 0, 0, -1950, 6000, -1950, 6000, 150, 0, 150);
        Assert.True(Red(m, "pa soletë pas"));
        var wall = new SlabCase().Wall(0, 0, 6000, 0).Slab(180, 0, 0, -1950, 6000, -1950, 6000, 125, 0, 125); Assert.False(Red(wall, "pa soletë pas"));
    }

    [Fact]
    public void A_slab_with_no_support_is_red()
    {
        var m = Room(5000, 5000).Slab(180, 0, -150, -150, 5150, -150, 5150, 5150, -150, 5150).Slab(180, 0, 8000, 0, 11000, 0, 11000, 3000, 8000, 3000);
        Assert.True(Red(m, "Mbështetja e soletës"));
    }
}
