using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trari armohet, kontrollohet dhe armohet përsëri: çka e zgjidh hekuri nuk mbetet e kuqe.</summary>
public class BeamSelfCheckTests
{
    static Urim R { get { var r = MiniFrame.R; r.BeamFromLoads = false; return r; } }

    static VkProject One(double b, double h, double l, double bw, double hw, double top, double bot)
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 3; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        for (int k = 0; k < 2; k++) { p.Elements.Add(MiniFrame.Col("K1", 0, 0, k, b, h)); p.Elements.Add(MiniFrame.Col("K2", l, 0, k, b, h)); }
        p.Elements.Add(MiniFrame.Beam("T1", 0, 0, l, 0, 1, bw, hw)); p.El("T1_1").Req = new Requirement { AsTop = new[] { top, 400, top }, AsBot = new[] { bot / 2, bot, bot / 2 } }; return p;
    }

    [Theory]
    [InlineData(300, 600, 2600, 900)]     // 9Ø20 sipër: poshtë duhen 6Ø20, një shtresë nxë 5
    [InlineData(300, 600, 3400, 1500)]
    [InlineData(1200, 300, 4300, 2000)]   // tra i sheshtë: rrumbullakimi i shufrave sipër e kalon pak ρmax
    [InlineData(700, 300, 3600, 1800)]
    public void Compression_steel_is_added_until_rho_max_holds(double bw, double hw, double top, double bot)
    {
        var p = One(800, 800, 6000, bw, hw, top, bot); var c = MiniFrame.Run(p, R).Checks.Of("T1_1");
        foreach (var l in c.Lines.Where(l => l.Name.StartsWith("ρ sipër") || l.Name.StartsWith("As,shtypur") || l.Name.StartsWith("Hapësira e lirë") || l.Name.StartsWith("As "))) Assert.True(l.Ok, $"{c.Provided}: {l.Name} {l.Value} {l.Limit}");
        Assert.Equal(2, c.Lines.Count(l => l.Name.StartsWith("ρ sipër")));
    }

    [Fact]
    public void Bars_that_do_not_fit_in_two_layers_get_a_bigger_diameter()
    {
        // kolona 45 cm lejon Ø16 nëpër nyje: 45Ø16 nuk nxënë te 80 cm; me Ø20 hyjnë, dhe nyja mbetet e shënuar
        var p = One(450, 800, 6000, 800, 600, 8600, 8800); var c = MiniFrame.Run(p, R).Checks.Of("T1_1"); var g = c.Line("Hapësira e lirë"); Assert.True(g.Ok, $"{c.Provided} {g.Value} {g.Limit}");
        Assert.All(p.El("T1_1").Rebar.Where(x => x.Part is BeamPart.BotCont or BeamPart.TopExtra), x => Assert.InRange(x.Dia, 20, 25));
    }

    [Theory]
    [InlineData(3100, 6500)]
    [InlineData(2300, 5200)]
    public void Pieces_with_different_bars_that_lap_near_a_short_span_keep_the_clear_distance(double bot1, double bot3)
    {
        // hapësirë 2.7 m mes dy të gjatave: mbivendosja e copave poshtë hyn te prerja pranë kolonës, dhe copat nuk kanë numër të njëjtë shufrash
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 3; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        double[] x = { 0, 7000, 9700, 16000 }; for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++) p.Elements.Add(MiniFrame.Col("K" + (i + 1), x[i], 0, k, 500, 900));
        var bots = new[] { bot1, 600, bot3 }; for (int i = 0; i < 3; i++) { p.Elements.Add(MiniFrame.Beam("T" + (i + 1), x[i], 0, x[i + 1], 0, 1, 800, 600)); p.El($"T{i + 1}_1").Req = new Requirement { AsTop = new double[] { 2400, 900, 2400 }, AsBot = new[] { bots[i] / 3, bots[i], bots[i] / 3 } }; }
        var ch = MiniFrame.Run(p, R).Checks; for (int i = 1; i <= 3; i++) { var c = ch.Of($"T{i}_1"); foreach (var l in c.Lines.Where(l => l.Name.StartsWith("Hapësira e lirë") || l.Name.StartsWith("Një shufër në çdo kënd") || l.Name.StartsWith("As "))) Assert.True(l.Ok, $"T{i} {c.Provided}: {l.Name} {l.Value} {l.Limit}"); }
    }

    [Theory]
    [InlineData(1350)]
    [InlineData(1700)]
    [InlineData(2050)]
    public void An_odd_bar_does_not_squeeze_between_the_two_middle_legs(double mid)
    {
        // 80×60 me shumë këmbë për prerjen: shufra tek do të rrinte 39 mm nga dy të qendrës
        var p = One(800, 800, 6000, 800, 600, mid, mid); p.El("T1_1").Req!.AsTop[1] = mid; p.El("T1_1").Req!.AsShear = 9000; var c = MiniFrame.Run(p, R).Checks.Of("T1_1"); var g = c.Line("Hapësira e lirë"); Assert.True(g.Ok, $"{c.Provided} {g.Value} {g.Limit}");
    }

    [Fact]
    public void The_leg_at_the_end_has_room_also_when_the_piece_is_almost_12_m()
    {
        // tra i sheshtë 120×30, dy hapësira që me këmbët dalin afër 12 m, kolonë 30 cm: këmba duhet më e gjatë, copa pritet tjetër
        for (double l = 5400; l <= 6200; l += 100)
        {
            var p = One(300, 1200, l, 1200, 300, 2600, 1500); p.Elements.Add(MiniFrame.Col("K3", 2 * l, 0, 0, 300, 1200)); p.Elements.Add(MiniFrame.Col("K3", 2 * l, 0, 1, 300, 1200));
            p.Elements.Add(MiniFrame.Beam("T2", l, 0, 2 * l, 0, 1, 1200, 300)); p.El("T2_1").Req = p.El("T1_1").Req; var ch = MiniFrame.Run(p, R).Checks;
            foreach (var c in new[] { ch.Of("T1_1"), ch.Of("T2_1") }) foreach (var x in c.Lines.Where(x => x.Name.StartsWith("Ankorimi te skaji"))) Assert.True(x.Ok, $"l = {l}: {c.Provided} {x.Name} {x.Value} {x.Limit}");
            Assert.All(p.El("T1_1").Rebar.Concat(p.El("T2_1").Rebar), x => Assert.True(x.BarLength <= 12001, $"{x.BarLength}"));
        }
    }

    [Fact]
    public void A_very_short_cantilever_is_not_measured_inside_the_cover()
    {
        // konsol 20 cm: 0.1·ln = 2 cm bie brenda mbulesës, ku shufra s'ka nisur
        var p = One(400, 400, 6000, 700, 300, 900, 900); p.El("T1_1").P1 = new P3(-400, 0, 3000); var ln = Beams.Lines(p).Single(); var sp = ln.Spans[0]; Assert.True(sp.Cantilever); Assert.Equal(200, sp.Ln, 0);
        Assert.Equal(108, sp.CutIn(true, 30, 8), 0); Assert.Equal(20, sp.CutIn(false, 30, 8), 0); Assert.Equal(500, ln.Spans[1].CutIn(true, 30, 8), 0);
        BeamDetailer.Run(p, R, new List<string>()); ln = Beams.Lines(p).Single(); sp = ln.Spans[0]; sp.Req = new SpanReq(21, 60, 100, 21, 10, 0, 0, true); var c = Checker.BeamSpan(p, ln, sp, R);
        foreach (var l in c.Lines.Where(l => l.Name.StartsWith("As ") || l.Name.StartsWith("Shufrat mbulojnë"))) Assert.True(l.Ok, $"{l.Name} {l.Value} {l.Limit}");
    }
}
