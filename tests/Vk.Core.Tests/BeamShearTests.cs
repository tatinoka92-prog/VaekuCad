using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Raporti i Urimit, G.7 dhe G.8: kur prerja nga MIDAS kërkon më shumë se Ø8/7.5, stafa kalon vetë në Ø10, pastaj në më shumë degë;
/// hekuri gjatësor i trarëve është Ø20, më i hollë vetëm kur nyja me kolonën nuk e lejon (EC8 5.6.2.2).
/// </summary>
public class BeamShearTests
{
    static VkProject With(Urim r, double shear, double mul = 1)
    {
        var p = Demo.Beams();
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Beam && e.Req is not null)) e.Req!.AsShear = shear > 0 ? shear : e.Req.AsShear * mul;
        BeamDetailer.Run(p, r, new List<string>());
        return p;
    }
    static List<CheckLine> Shear(VkProject p, Urim r) => Checker.Run(p, r, Cat.Beam).SelectMany(c => c.Lines).Where(l => l.Name == "Asw/s (MIDAS)").ToList();
    static List<RebarSet> Stirrups(VkProject p) => Beams.Lines(p).SelectMany(l => l.Rebar).Where(x => x.Part == BeamPart.Stirrup).Distinct().ToList();

    [Theory]
    [InlineData(900, 8)]     // 2Ø8/10 = 1005 mm²/m
    [InlineData(1300, 8)]    // 2Ø8/7.5 = 1340
    [InlineData(1500, 10)]   // 2Ø10/10 = 1571
    [InlineData(2000, 10)]   // 2Ø10/7.5 = 2094
    public void Stirrup_diameter_follows_the_shear_of_midas(double need, int dia)
    {
        var r = new Urim(); var p = With(r, need);
        var sh = Shear(p, r);
        Assert.NotEmpty(sh); Assert.All(sh, l => Assert.True(l.Ok, $"{l.Value} {l.Limit}"));
        // trau 30 cm i gjerë ka dy degë: Ø e tij është pikërisht ai që duhet
        var narrow = Beams.Lines(p).Where(l => l.Spans.All(s => s.B == 300)).SelectMany(l => l.Rebar).Where(x => x.Part == BeamPart.Stirrup).ToList();
        Assert.NotEmpty(narrow); Assert.All(narrow, x => Assert.Equal(dia, (int)x.Dia));
        Assert.All(Stirrups(p).Where(x => x.Count > 1), x => Assert.True(x.Spacing >= 45, $"hapi {x.Spacing}"));
    }

    [Fact]
    public void More_legs_come_after_the_thicker_stirrup_and_never_closer_than_the_rule()
    {
        var r = new Urim(); var p = With(r, 2600);
        Assert.All(Shear(p, r), l => Assert.True(l.Ok || l.Value.StartsWith("3142"), $"{l.Value} {l.Limit}"));
        Assert.All(Stirrups(p), x => Assert.True(x.Dia <= r.BeamStirrupDiaMax));
        bool more = false;
        foreach (var ln in Beams.Lines(p))
            foreach (var sp in ln.Spans)
            {
                var v = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:")).SelectMany(x => x.Curve.Select(q => Math.Round(ln.VOf(q)))).Distinct().OrderBy(z => z).ToList();
                if (v.Count > 2) more = true;
                // këmbët kapin shufrat, prandaj hapat mes tyre nuk janë të njëjtë: mesatarja mban vlerën e studios, asnjëra nuk bie nën 5 cm
                for (int i = 1; i < v.Count; i++) Assert.True(v[i] - v[i - 1] >= 49, $"{ln.Where}: degët {v[i] - v[i - 1]} mm");
                if (v.Count > 1) Assert.True((v[^1] - v[0]) / (v.Count - 1) >= r.BeamLegMin - 1, $"{ln.Where}: mesatarisht {(v[^1] - v[0]) / (v.Count - 1)} mm");
            }
        Assert.True(more);
    }

    [Fact]
    public void Spacing_never_exceeds_the_neighbour_zone_next_to_a_lap()
    {
        // 825 mm²/m: 2Ø8/10 në gjithë dritën; pranë mbivendosjes nuk mbetet hap 12.5 cm
        var r = new Urim(); var p = With(r, 825);
        Assert.All(Shear(p, r), l => Assert.True(l.Ok, $"{l.Value} {l.Limit}"));
        foreach (var ln in Beams.Lines(p))
            foreach (var sp in ln.Spans)
            {
                var st = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:")).ToList();
                int legs = 2 * st.Select(x => Math.Round(x.Curve.Min(q => ln.VOf(q)))).Distinct().Count();
                double most = Math.Min(200, Num.Down(legs * Urim.Area((int)st[0].Dia) * 1000 / 825, 25));
                var xs = st.SelectMany(x => Enumerable.Range(0, x.Count).Select(i => ln.SOf(x.Curve[0] + x.Offset(i)))).OrderBy(z => z).ToList();
                for (int i = 1; i < xs.Count; i++) Assert.True(xs[i] - xs[i - 1] <= most + 1, $"{ln.Where} hapësira {sp.I}: {xs[i] - xs[i - 1]:0} > {most:0}");
            }
    }

    [Fact]
    public void A_manual_stirrup_is_kept_and_the_check_tells_when_it_is_not_enough()
    {
        var r = new Urim(); var p = Demo.Beams();
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Beam && e.Req is not null)) e.Req!.AsShear = 1500;
        var ln = Beams.Lines(p).First(); p.Manual.Set(BeamDetailer.Kind, BeamDetailer.Key(ln), new Dictionary<string, string> { ["stafat"] = "Ø8/10/20" });
        BeamDetailer.Run(p, r, new List<string>());
        var l2 = Beams.Lines(p).First(l => BeamDetailer.Key(l) == BeamDetailer.Key(ln));
        Assert.All(l2.Rebar.Where(x => x.Part == BeamPart.Stirrup), x => Assert.Equal(8, (int)x.Dia));
        var ids = l2.Spans.Select(s => s.El.Id).ToHashSet();
        Assert.Contains(Checker.Run(p, r, Cat.Beam, ids).SelectMany(c => c.Lines), l => l.Name == "Asw/s (MIDAS)" && !l.Ok);
    }

    [Fact]
    public void Longitudinal_bars_are_20_and_thinner_only_where_the_column_is_too_narrow()
    {
        var r = new Urim(); int thin = 0, main = 0;
        foreach (var p in new[] { Demo.Beams(), Demo.Build(), Demo.Plans() })
        {
            BeamDetailer.Run(p, r, new List<string>());
            var rr = r.For(p.Info);
            foreach (var ln in Beams.Lines(p))
            {
                int d = ln.Rebar.Where(x => x.Part is BeamPart.TopCont or BeamPart.BotCont or BeamPart.TopExtra).Select(x => (int)x.Dia).DefaultIfEmpty(0).Min();
                if (d == 0) continue;
                if (d >= 20) { main++; continue; }
                thin++;
                // trau 40 mbi cepin e murit 25: gjysma e shufrave nuk ka beton poshtë ku të zgjatet këmba, ndaj Ø20 nuk ankorohet
                if (d == 18 && ln.Supports.Any(x => x.Kind == SupportKind.Wall)) continue;
                // Ø tjetër i radhës (i trashë) nuk do të kalonte nëpër nyjen më të ngushtë
                double lim = ln.Supports.Where(x => x.Kind == SupportKind.Column).Min(x => Eurocode.JointBarMax(x.W, rr.Fck, rr.Fyk, false, ln.Spans.Count(s => s.Left == x || s.Right == x) >= 2, 0.6, Beams.NuJoint(p, x, ln.TopAtSupport(x), rr)));
                Assert.True(d + 2 > lim - 0.6, $"{ln.Where} {ln.Level}: Ø{d}, nyja lejon Ø{lim:0.0}");
            }
            // asnjë shufër më e trashë se ajo që lejon nyja, me përjashtim të kolonave ku nuk kalon as më e vogla
            Assert.DoesNotContain(Checker.Run(p, r, Cat.Beam).SelectMany(c => c.Lines), l => !l.Ok && l.Name.StartsWith("Ø nëpër nyjen"));
        }
        Assert.True(main > thin, $"Ø20: {main}, më të holla: {thin}");
    }

    [Fact]
    public void The_old_choice_is_one_rule_away()
    {
        var r = new Urim { BeamDiaMain = 0 }; var p = Demo.Beams();
        BeamDetailer.Run(p, r, new List<string>());
        Assert.Contains(Beams.Lines(p).SelectMany(l => l.Rebar), x => x.Part == BeamPart.BotCont && x.Dia == 16);
    }

    /// <summary>13Ø20 në 25 cm nuk nxënë në një shtresë (gabim i gjetur te fleta K-B-01 e demos): shtresa e dytë dhe kontrolli EC2 8.2.</summary>
    [Fact]
    public void Bars_that_do_not_fit_go_to_a_second_layer_and_the_clear_spacing_is_checked()
    {
        var r = new Urim(); var p = Demo.Beams();
        var el = Beams.Lines(p).Where(l => l.Spans.Count >= 3 && l.Spans.All(s => s.B == 300 && s.H == 500)).SelectMany(l => l.Spans).Select(s => s.El).Distinct().ToList();
        Assert.NotEmpty(el);
        foreach (var e in el.Where(e => e.Req is not null)) { e.Req!.AsBot = new double[] { 1500, 2400, 1500 }; e.Req.AsTop = new double[] { 2600, 2000, 2600 }; }
        BeamDetailer.Run(p, r, new List<string>());
        var ids = el.Select(e => e.Id).ToHashSet(); int two = 0;
        foreach (var ln in Beams.Lines(p).Where(l => l.Spans.Any(s => ids.Contains(s.El.Id))))
        {
            Assert.Contains(ln.Rebar, x => x.Part == BeamPart.BotLayer2); Assert.Contains(ln.Rebar, x => x.Part == BeamPart.TopLayer2); two++;
            // shtresa e dytë mbi të parën, me hapësirë të lirë ≥ max(Ø; 25)
            double Z(string part) => ln.Rebar.Where(x => x.Part == part).Min(x => x.Curve.Zip(x.Curve.Skip(1)).Where(g => Math.Abs(g.First.Z - g.Second.Z) < 1).Min(g => ln.ZRel(g.First)));
            Assert.True(Z(BeamPart.BotLayer2) - Z(BeamPart.BotCont) >= ln.Rebar.Where(x => x.Part == BeamPart.BotCont).Max(x => x.Dia) + 25 - 0.5, $"{Z(BeamPart.BotLayer2)} {Z(BeamPart.BotCont)}");
        }
        Assert.True(two > 0);
        var ck = Checker.Run(p, r, Cat.Beam, ids).SelectMany(c => c.Lines).ToList();
        Assert.All(ck.Where(l => l.Name.StartsWith("Hapësira e lirë") || l.Name.StartsWith("As poshtë") || l.Name.StartsWith("As sipër") || l.Name.StartsWith("Mbivendosja")), l => Assert.True(l.Ok, $"{l.Name}: {l.Value} {l.Limit}"));
        Assert.Contains(ck, l => l.Name.StartsWith("Hapësira e lirë"));
        // fleta: të dyja shtresat kanë copat dhe numrat e tyre
        Assert.NotEmpty(Pipeline.BeamSheets(p, r, new List<string>()));
    }

    [Fact]
    public void Too_many_bars_by_hand_in_one_layer_are_reported()
    {
        // si nga Revit: 9Ø20 në një shtresë të traut 30 cm
        var r = new Urim(); var p = Demo.Beams(); BeamDetailer.Run(p, r, new List<string>());
        var ln = Beams.Lines(p).First(l => l.Spans.All(s => s.B == 300)); var x = ln.Rebar.First(z => z.Part == BeamPart.BotCont); x.Count = 9;
        Assert.Contains(Checker.Run(p, r, Cat.Beam, ln.Spans.Select(s => s.El.Id).ToHashSet()).SelectMany(c => c.Lines), l => l.Name.StartsWith("Hapësira e lirë") && !l.Ok);
    }
}
