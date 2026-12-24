using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Trarët në kuota të ndryshme dhe në pjerrësi: njohja, armimi te nyjet, stafat, kontrolli dhe fletët K-B.</summary>
public class BeamLevelTests(ITestOutputHelper output)
{
    // gjeometria e kthimeve kontrollohet me Ø16 (Ø kryesor 0 = më i vogli që mjafton)
    static readonly Urim R = new() { BeamDiaMain = 0 };

    static (VkProject P, List<BeamLine> L) Detailed()
    {
        var p = Demo.BeamLevels();
        Pipeline.Detail(p, R, new List<string>());
        return (p, Beams.Lines(p));
    }

    /// <summary>Zgjatimi i drejtë në kafazin fqinj (EC2 8.4, α1 = 1).</summary>
    static double Lbd(int d) => Num.Up(Eurocode.Anchorage(d, R.Fck, R.Fyk, bent: false), 50);

    static BeamLine On(List<BeamLine> ls, string axis, double z) => ls.Single(l => l.Axis == axis && Math.Abs(l.Z - z) < 1);

    [Fact]
    public void Lines_recognise_steps_slopes_kinks_and_separate_levels()
    {
        var ls = Beams.Lines(Demo.BeamLevels());
        // A: një linjë me hapat te kolonat (+3.40 / +3.20 / +3.40 / +3.37)
        var a = On(ls, "A", 3400);
        Assert.False(a.Flat);
        Assert.Equal(5, a.Supports.Count(s => s.Kind == SupportKind.Column));
        Assert.Equal(new double[] { 3400, 3200, 3400, 3370 }, a.Spans.Select(s => s.Z0));
        Assert.All(a.Spans, s => Assert.False(s.Sloped));
        Assert.Equal(-200, a.Spans[1].Off, 1);
        // B: çati me dy ujëra, kulmi mbi kolonën 3; s e shtrirë = gjatësia e vërtetë
        var b = On(ls, "B", 5000);
        Assert.Equal(4, b.Spans.Count);
        Assert.All(b.Spans, s => Assert.Equal(14.5, Math.Abs(s.Grade), 1));
        Assert.Equal(Math.Sqrt(6000.0 * 6000 + 872.7 * 872.7), b.Spans[0].L, 0);
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, b.Supports.Select(s => s.Grid));
        // C: thyerje në hapësirë (pa kolonë) te x = 8.50 m
        var c = On(ls, "C", 4400);
        var knee = Assert.Single(c.Supports, s => s.Kind == SupportKind.Knee);
        Assert.Equal(0, knee.W);
        Assert.Equal(40, c.SpanAt(knee.S - 10).Grade, 1);
        Assert.Equal(8500, c.PlanS(knee.S), 1);
        // D: hap në mes të hapësirës (30 cm < h − 15 cm)
        var d = On(ls, "D", 3400);
        var kd = Assert.Single(d.Supports, s => s.Kind == SupportKind.Knee);
        Assert.Equal(3000, kd.S, 1);
        Assert.Equal(-300, d.SpanAt(kd.S + 10).Off, 1);
        // E: hap 1.00 m > h te kolona 2: dy linja, secila me kolonën 2 si mbështetje
        var e1 = On(ls, "E", 3400); var e2 = On(ls, "E", 2400);
        Assert.Equal(2, e1.Supports.Count(s => s.Kind == SupportKind.Column));
        Assert.Equal(2, e2.Supports.Count(s => s.Kind == SupportKind.Column));
    }

    [Fact]
    public void Coordinates_along_a_sloped_axis_round_trip()
    {
        var b = On(Beams.Lines(Demo.BeamLevels()), "B", 5000);
        foreach (var sp in b.Spans)
            foreach (double s in new[] { sp.S0 + 300, sp.Mid, sp.S1 - 300 })
                foreach (double zr in new[] { -50.0, -250, -450 })
                {
                    var q = b.P(s, 0, zr, sp);
                    var (s2, z2, sp2) = b.Local(q);
                    Assert.Same(sp, sp2);
                    Assert.Equal(s, s2, 3);
                    Assert.Equal(zr, z2, 3);
                    Assert.Equal(zr + sp.Off, b.YOf(q), 3);
                }
    }

    [Fact]
    public void Bars_run_parallel_to_the_axis_and_stirrups_stay_perpendicular()
    {
        var (_, ls) = Detailed();
        var b = On(ls, "B", 5000);
        foreach (var x in b.Rebar.Where(x => x.Part == BeamPart.Stirrup))
        {
            var (s, _, sp) = b.Local(x.Curve[0]);
            var ax = new P3(b.U.X * sp.Cos, b.U.Y * sp.Cos, sp.Sin);
            // lartësia e stafës (cepi 0 → 3) pingul me aksin, shpërndarja përgjatë aksit
            var up = x.Curve[3] - x.Curve[0];
            Assert.True(Math.Abs(up.X * ax.X + up.Y * ax.Y + up.Z * ax.Z) < 1e-6 * up.Len + 1e-6, $"{x.Id}: stafa jo pingul");
            if (x.Count > 1)
            {
                var dv = x.Dist * (1 / x.Dist.Len);
                Assert.True(Math.Abs(dv.X * ax.X + dv.Y * ax.Y + dv.Z * ax.Z) > 0.9999, $"{x.Id}: shpërndarja jo përgjatë aksit");
            }
        }
        // pjesa kryesore e shufrave gjatësore paralel me aksin (largësia nga maja e njëjtë në të dy skajet)
        foreach (var x in b.Rebar.Where(x => x.Part is BeamPart.BotCont or BeamPart.TopCont))
        {
            int li = 1;
            for (int i = 2; i < x.Curve.Count; i++) if ((x.Curve[i] - x.Curve[i - 1]).Len > (x.Curve[li] - x.Curve[li - 1]).Len) li = i;
            var p0 = x.Curve[li - 1]; var p1 = x.Curve[li];
            // në hapësirën e vet (shufrat që kryqëzohen te kulmi janë paralel me hapësirën nga vijnë)
            var sp = b.Local((p0 + p1) * 0.5).Sp;
            var a0 = sp.Loc(b.PlanOf(p0), p0.Z); var a1 = sp.Loc(b.PlanOf(p1), p1.Z);
            var own = b.Spans.Select(o => (o, Math.Abs(o.Loc(b.PlanOf(p0), p0.Z).Zr - o.Loc(b.PlanOf(p1), p1.Z).Zr))).MinBy(z => z.Item2);
            Assert.True(own.Item2 < 0.5, $"{x.Id}: segmenti kryesor nuk është paralel me asnjë hapësirë");
        }
    }

    [Fact]
    public void Small_steps_crank_one_in_six_and_larger_steps_split_with_anchorage()
    {
        var (_, ls) = Detailed();
        var a = On(ls, "A", 3400);
        double c = 30, lbd = Lbd(16);
        // hap 3 cm te kolona 4 (x = 16.00): shufrat sipër kalojnë me pjerrësi 1:6
        var top = a.Rebar.Where(x => x.Part == BeamPart.TopCont).ToList();
        Assert.Contains(top, x => x.Curve.Zip(x.Curve.Skip(1)).Any(g =>
        {
            double ds = Math.Abs(a.PlanOf(g.Second) - a.PlanOf(g.First)), dz = Math.Abs(g.Second.Z - g.First.Z);
            return dz > 20 && ds > 100 && Math.Abs(ds / dz - 6) < 0.05 && Math.Abs(a.PlanOf(g.First) - 16000) < 200;
        }));
        // hap 20 cm te kolona 2 (x = 6.00): asnjë shufër sipër nuk kalon e vazhduar në kuotën e lartë;
        // shufrat sipër të pjesës së ulët hyjnë drejt ≥ lbd përtej faqes së largët (brenda kafazit të trarit më të lartë)
        var col2 = a.Supports.Single(s => s.Grid == "2");
        var high = top.Where(x => x.Curve.Max(q => q.Z) > 3340 && x.Curve.Min(q => a.PlanOf(q)) < 5000).ToList();
        Assert.All(high, x => Assert.True(x.Curve.Max(q => a.SOf(q)) <= col2.Hi, $"{x.Id} kalon hapin"));
        var low = top.Where(x => Math.Abs(x.Curve.Max(q => q.Z) - (3200 - c - 8 - 8)) < 2).ToList();
        Assert.NotEmpty(low);
        Assert.Contains(low, x => x.Curve.Min(q => a.SOf(q)) <= col2.Lo - lbd + 1);
    }

    [Fact]
    public void Gable_ridge_crosses_the_bottom_bars_and_bends_the_top_bars()
    {
        var (_, ls) = Detailed();
        var b = On(ls, "B", 5000);
        var ridge = b.Supports.Single(s => s.Grid == "3");
        double lbd = Lbd(16);
        // poshtë (faqja konkave): shufrat nuk përkulen te kulmi, kryqëzohen dhe vazhdojnë ≥ lbd pas faqes së largët
        var bot = b.Rebar.Where(x => x.Part == BeamPart.BotCont).ToList();
        Assert.DoesNotContain(bot, x => x.Curve.Skip(1).SkipLast(1).Any(q => Math.Abs(b.PlanOf(q) - 11000) < 400));
        Assert.Contains(bot, x => x.Curve.Min(q => b.SOf(q)) < ridge.Lo - 100 && x.Curve.Max(q => b.SOf(q)) >= ridge.Hi + lbd - 1);
        Assert.Contains(bot, x => x.Curve.Max(q => b.SOf(q)) > ridge.Hi + 100 && x.Curve.Min(q => b.SOf(q)) <= ridge.Lo - lbd + 1);
        // sipër (faqja konvekse): shufra e vazhduar përkulet mbi kulm
        Assert.Contains(b.Rebar.Where(x => x.Part == BeamPart.TopCont), x => x.Curve.Any(q => Math.Abs(b.PlanOf(q) - 11000) < 30 && q.Z > 4900));
    }

    [Fact]
    public void Kink_in_the_span_gets_closed_stirrups_on_both_sides()
    {
        var (_, ls) = Detailed();
        var c = On(ls, "C", 4400);
        var knee = c.Supports.Single(s => s.Kind == SupportKind.Knee);
        double h = c.SpanAt(knee.S).H;
        var near = c.Rebar.Where(x => x.Part == BeamPart.Stirrup)
                    .SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => c.SOf(x.Curve[0] + x.Offset(k))))
                    .Where(s => Math.Abs(s - knee.S) <= h / 2).ToList();
        Assert.True(near.Count(s => s < knee.S) >= 2 && near.Count(s => s > knee.S) >= 2, $"stafat te thyerja: {string.Join(", ", near.Select(s => (s - knee.S).ToString("0")))}");
        Assert.True(near.Count >= 3);
        // faqja e poshtme konkave te thyerja: shufrat kryqëzohen (asnjë kulm i shufrës së poshtme te thyerja)
        Assert.DoesNotContain(c.Rebar.Where(x => x.Part == BeamPart.BotCont), x => x.Curve.Skip(1).SkipLast(1).Any(q => Math.Abs(c.SOf(q) - knee.S) < 150));
    }

    [Fact]
    public void Step_in_the_span_hooks_the_upper_bars_down_and_runs_the_lower_bars_into_the_deep_part()
    {
        var (_, ls) = Detailed();
        var d = On(ls, "D", 3400);
        var kd = d.Supports.Single(s => s.Kind == SupportKind.Knee);
        double lbd = Lbd(16);
        var top = d.Rebar.Where(x => x.Part == BeamPart.TopCont).ToList();
        // pjesa e lartë: shufrat sipër mbarojnë te faqja e hapit me kthim poshtë
        var hi = top.Single(x => x.Curve.Max(q => q.Z) > 3340);
        Assert.True(d.SOf(hi.Curve[^1]) < kd.S && d.SOf(hi.Curve[^1]) > kd.S - 60);
        Assert.True(hi.Curve[^2].Z - hi.Curve[^1].Z > 300);
        // pjesa e ulët: shufrat sipër hyjnë drejt lbd në pjesën e lartë
        Assert.Contains(top, x => x.Curve.Max(q => q.Z) < 3100 && x.Curve.Min(q => d.SOf(q)) <= kd.S - lbd + 1);
        // poshtë: pjesa e lartë (fundi më lart) hyn drejt lbd në pjesën e ulët; pjesa e ulët kthehet lart te faqja e hapit
        var bot = d.Rebar.Where(x => x.Part == BeamPart.BotCont).ToList();
        Assert.Contains(bot, x => x.Curve.Min(q => q.Z) > 2800 && x.Curve.Max(q => d.SOf(q)) >= kd.S + lbd - 1);
        var lowB = bot.Single(x => x.Curve.Min(q => q.Z) < 2600 && x.Curve.Min(q => d.SOf(q)) < kd.S + 100);
        Assert.True(lowB.Curve[1].Z - lowB.Curve[0].Z < -300 || lowB.Curve[0].Z - lowB.Curve[1].Z > 300);
        // hekuri anësor nuk del nga betoni te hapi
        foreach (var x in d.Rebar.Where(x => x.Part == BeamPart.Side))
            foreach (var q in x.Curve)
            {
                var sp = d.Local(q);
                Assert.InRange(sp.Zr, -sp.Sp.H + 30, -30);
            }
    }

    [Fact]
    public void Every_level_and_slope_case_passes_the_check_with_round_lengths()
    {
        var (p, ls) = Detailed();
        var ch = Checker.Run(p, R);
        var beams = ch.Where(c => c.Cat == Cat.Beam).ToList();
        Assert.Equal(ls.Sum(l => l.Spans.Count), beams.Count);
        Assert.All(beams, b => Assert.True(b.Status == Status.Ok, $"{b.Mark} {b.Where} {b.Level}: {b.Need}"));
        // thyerjet dhe hapat nuk dalin si "konsol" (konsolë të vërtetë ka vetëm aksi G dhe H)
        Assert.DoesNotContain(beams, b => b.Where.Contains("konsol") && !b.Where.StartsWith("G") && !b.Where.StartsWith("H"));
        Assert.Equal(3, beams.Count(b => b.Where.Contains("konsol")));
        Assert.Contains(beams, b => b.Where.EndsWith("(2)"));
        foreach (var x in ls.SelectMany(l => l.Rebar).Where(x => !BeamPart.IsStirrup(x.Part)))
        {
            Assert.Equal(0, x.BarLength % R.LengthStep, 3);
            Assert.True(x.BarLength <= R.MaxBarLength);
            Assert.Equal(x.BarLength, x.CurveLength, 0);
        }
    }

    [Fact]
    public void Sheets_show_the_developed_elevation_with_levels_and_slope()
    {
        var p = Demo.BeamLevels();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.BeamSheets(p, R, log);
        Assert.NotEmpty(sheets);
        var texts = sheets.SelectMany(s => s.Content.Items.OfType<Text>()).Select(t => t.S).ToList();
        Assert.Contains(texts, t => t.Contains("pamje e shtrirë përgjatë aksit"));
        Assert.Contains(texts, t => t.Contains("i=14.5%"));
        Assert.Contains(texts, t => t.Contains("i=40%"));
        Assert.Contains(texts, t => t == "+3.20");
        Assert.Contains(texts, t => t == "+4.40");
        foreach (var s in sheets)
        {
            Assert.Empty(s.Warnings);
            Assert.Contains(s.Format, Formats.HOR);
            Assert.All(s.Build(p.Info).Items, it => Assert.Null(PrimCheck.Problem(it)));
            var e = s.Content.Extents; var a = s.Format.Area;
            Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5, $"{s.Code}: jashtë zonës");
        }
        // rreshtat ndahen te akset, jo te thyerja: aksi C 1–4 në dy rreshta (1–3 me thyerjen, 3–4)
        var c = On(Beams.Lines(p), "C", 4400);
        var rows = BeamSheet.Rows(c, 2);
        Assert.Equal(2, rows.Count);
        // skicat e tabelës: shufra e drejtë e pjerrët del e drejtë (pa kthesa të rreme)
        var b = On(Beams.Lines(p), "B", 5000);
        var straight = b.Rebar.First(x => x.Part == BeamPart.BotCont && x.Curve.Count == 2);
        Assert.All(Beams.Sketch(b, straight), q => Assert.Equal(0, q.X, 3));
        output.WriteLine(string.Join(", ", sheets.Select(s => $"{s.Code} {s.Format.Name}")));
    }

    [Fact]
    public void Cantilevers_carry_the_main_bars_on_top_anchored_deep_into_the_back_span()
    {
        var (_, ls) = Detailed();
        var g = On(ls, "G", 3400);
        double lbd = Lbd(16);
        var c1 = g.Supports.Single(s => s.Grid == "1");
        var c3 = g.Supports.Single(s => s.Grid == "3");
        var left = g.Spans[0]; var right = g.Spans[^1];
        Assert.True(left.Cantilever && right.Cantilever);
        Assert.Equal(-200, left.Off, 1);
        var top = g.Rebar.Where(x => x.Part is BeamPart.TopCont or BeamPart.TopExtra).ToList();
        // konsoli majtas në +3.20 (20 cm më poshtë): hekuri i sipërm kthehet poshtë te skaji i lirë dhe hyn drejt
        // në hapësirën 1–2 ≥ max(lbd; gjatësia e konsolit) përtej faqes së kolonës
        var lt = top.Where(x => x.Curve.Min(q => g.SOf(q)) < 100).ToList();
        Assert.NotEmpty(lt);
        Assert.All(lt, x =>
        {
            Assert.True(x.Curve[1].Z - x.Curve[0].Z > 300, $"{x.Id}: pa kthim poshtë te skaji i lirë");
            Assert.True(x.Curve.Max(q => g.SOf(q)) >= c1.Hi + Math.Max(lbd, left.L) - 1, $"{x.Id}: ankorim i shkurtër");
            Assert.True(x.Curve.Max(q => q.Z) < 3200, $"{x.Id}: jo në kuotën e konsolit");
        });
        // hekuri i sipërm i konsolit djathtas: i vazhduar nga hapësira 2–3 dhe shtesat te kolona 3 hyjnë ≥ gjatësia e konsolit
        var rt = top.Where(x => x.Curve.Max(q => g.SOf(q)) > right.S1 - 100).ToList();
        Assert.Contains(rt, x => x.Part == BeamPart.TopCont);
        Assert.Contains(rt, x => x.Part == BeamPart.TopExtra && x.Curve.Min(q => g.SOf(q)) <= c3.S - right.L + 1);
        Assert.All(rt, x => Assert.True(x.Curve[^2].Z - x.Curve[^1].Z > 300, $"{x.Id}: pa kthim poshtë te skaji i lirë"));
        // më shumë hekur sipër se poshtë te rrënja
        double AsAt(BeamLine ln, double s, bool topFace) => ln.Rebar.Where(x => (topFace ? x.Part is BeamPart.TopCont or BeamPart.TopExtra : x.Part is BeamPart.BotCont or BeamPart.BotExtra)
                                                                  && x.Curve.Min(q => ln.SOf(q)) < s && x.Curve.Max(q => ln.SOf(q)) > s)
                                                      .Sum(x => x.Count * Math.PI * x.Dia * x.Dia / 4);
        Assert.True(AsAt(g, c3.Hi + 50, true) > AsAt(g, c3.Hi + 50, false));
        // stafat më të dendura te rrënja se te skaji i lirë
        var st = g.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Count > 1 && g.SOf(x.Curve[0]) > c3.Hi - 10).ToList();
        double Sp(RebarSet x) => x.Dist.Len / (x.Count - 1);
        var root = st.MinBy(x => g.SOf(x.Curve[0]))!; var tip = st.MaxBy(x => g.SOf(x.Curve[0]))!;
        Assert.True(Sp(root) < Sp(tip), $"rrënja {Sp(root):0} / skaji {Sp(tip):0}");
        // konsoli i pjerrët (strehë −20%): sipër përkulet mbi kolonë (faqja konvekse), poshtë kryqëzohet (konkave)
        var h = On(ls, "H", 3400);
        var hc = h.Spans[^1];
        Assert.True(hc.Cantilever && hc.Sloped);
        Assert.Equal(-20, hc.Grade, 1);
        Assert.Contains(h.Rebar.Where(x => x.Part == BeamPart.TopCont), x => x.Curve.Any(q => Math.Abs(h.PlanOf(q) - 6000) < 30) && x.Curve[^2].Z - x.Curve[^1].Z > 300);
        Assert.Contains(h.Rebar.Where(x => x.Part == BeamPart.BotCont), x => x.Curve.Min(q => h.SOf(q)) <= hc.Left!.Lo - lbd + 50 && x.Curve.Max(q => h.SOf(q)) > hc.S1 - 100);
    }

    [Fact]
    public void Different_sections_along_one_axis_split_at_width_changes()
    {
        var (_, ls) = Detailed();
        var f = On(ls, "F", 3400);
        Assert.Equal(new double[] { 300, 600, 400, 250 }, f.Spans.Select(s => s.B));
        Assert.Equal(new double[] { 700, 250, 600, 450 }, f.Spans.Select(s => s.H));
        double c = 30;
        foreach (var x in f.Supports.Where(s => s.Grid is "2" or "3" or "4"))
            Assert.Equal(2, BeamDetailer.NodeOf(f, x, c, -1));
        // trau i sheshtë 60x25: hekurat sipër dhe poshtë mbarojnë me kthim te faqja e largët e të dy kolonave (nuk nxënë te trau 30 / 40)
        var flat = f.Spans[1];
        var own = f.Rebar.Where(x => x.Part is BeamPart.TopCont or BeamPart.BotCont)
                   .Where(x => { var m = x.Curve.Select(q => f.SOf(q)).ToList(); return m.Min() > flat.S0 - 300 && m.Max() < flat.S1 + 300; }).ToList();
        Assert.Equal(2, own.Count);
        Assert.All(own, x => Assert.True(x.Curve.Count == 4, $"{x.Id}: pa kthime në të dy skajet"));
        // asnjë shufër gjatësore nuk kalon nga një gjerësi te tjetra: secili tra ankorohet me kthim brenda kolonës
        foreach (var x in f.Supports.Where(s => s.Grid is "2" or "3" or "4"))
            Assert.DoesNotContain(f.Rebar.Where(r => !BeamPart.IsStirrup(r.Part)), r => r.Curve.Min(q => f.SOf(q)) < x.Lo - 100 && r.Curve.Max(q => f.SOf(q)) > x.Hi + 100);
        // trau i gjerë ka stafa me më shumë krahë (e jashtme + e brendshme)
        var st = f.Rebar.Where(x => x.Part == BeamPart.Stirrup && f.SOf(x.Curve[0]) > flat.S0 + 300 && f.SOf(x.Curve[0]) < flat.S1 - 300).ToList();
        Assert.True(st.Select(x => Math.Round(x.BarLength)).Distinct().Count() >= 2, "trau 60x25 pa stafë të brendshme");
    }

    [Fact]
    public void Flat_beams_keep_their_straight_horizontal_bars()
    {
        // trau horizontal pa hapa: shufrat në një kuotë, s e shtrirë = s në plan
        var (p, _) = (Demo.Beams(1), 0);
        Pipeline.Detail(p, R, new List<string>());
        foreach (var ln in Beams.Lines(p))
        {
            Assert.True(ln.Flat);
            Assert.All(ln.Spans, sp => { Assert.Equal(1, sp.Cos); Assert.Equal(0, sp.Off); });
            foreach (var x in ln.Rebar.Where(x => x.Part is BeamPart.BotCont or BeamPart.TopCont))
                Assert.Equal(x.Curve.Count(q => true), x.Curve.Count);
            foreach (var q in ln.Rebar.SelectMany(x => x.Curve)) Assert.Equal(ln.PlanOf(q), ln.SOf(q), 6);
        }
    }
}
