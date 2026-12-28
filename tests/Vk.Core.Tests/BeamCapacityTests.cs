using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trarët: ankorimi te mbështetja e skajit, prerja nga kapaciteti kur mungojnë forcat, përdredhja, hekuri i soletës te ΣMRb.</summary>
public class BeamCapacityTests
{
    /// <summary>Pa vlerësimin nga ngarkesat: këtu kërkesa jepet në çdo provë ose mungon me qëllim.</summary>
    static Urim R { get { var r = MiniFrame.R; r.BeamFromLoads = false; return r; } }

    /// <summary>Një tra 30×50 mes dy kolonave (b sipas trarit, h pingul).</summary>
    static VkProject One(double b, double h, double l = 6000, SpanForce? f = null, SpanReq? q = null, double bw = 300, double hw = 500)
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 3; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        for (int k = 0; k < 2; k++) { p.Elements.Add(MiniFrame.Col("K1", 0, 0, k, b, h)); p.Elements.Add(MiniFrame.Col("K2", l, 0, k, b, h)); }
        p.Elements.Add(MiniFrame.Beam("T1", 0, 0, l, 0, 1, bw, hw)); return p;
    }
    static ElementCheck Beam(VkProject p, Urim? r = null) => MiniFrame.Run(p, r ?? R).Checks.Of("T1_1");

    // ------------------------------------------------------------------ ankorimi te skaji

    [Theory]
    [InlineData(400, 400, 420, 520)]
    [InlineData(200, 600, 440, 650)]
    public void Top_bars_reach_the_length_from_the_face_and_the_leg_grows_when_the_column_is_thin(double b, double h, double from, double to)
    {
        // 1200 mm² te mbështetja: 4 shufra, hapësira mes tyre < 6Ø, pra α1 = 1
        var p = One(b, h); p.El("T1_1").Req = new Requirement { AsTop = new double[] { 1200, 300, 1200 }, AsBot = new double[] { 600, 600, 600 } }; var c = Beam(p); var l = c.Line("Ankorimi te skaji I"); Assert.True(l.Ok, l.Value + " " + l.Limit);
        var x = p.El("T1_1").Rebar.First(s => s.Part == BeamPart.TopCont); var q = x.Curve.OrderBy(v => v.X).ThenBy(v => v.Z).Take(2).ToList(); double leg = Math.Abs(q[0].Z - q[1].Z);
        // faqja e brendshme e kolonës te x = b/2: horizontalja me lidhje të dobët × 0.7, këmba vertikale me lidhje të mirë
        double have = 0.7 * (b / 2 - q[1].X) + leg; Assert.InRange(MiniFrame.Num(l.Value), have - 1, have + 1); Assert.Contains("α1 = 1.0", l.Name); Assert.InRange(MiniFrame.Num(l.Limit.Replace("≥ ", "")), 0.9 * Eurocode.LbRqd(x.Dia, 30), Eurocode.LbRqd(x.Dia, 30) + 1);
        Assert.InRange(leg, from, to);
        Assert.Equal(0, x.BarLength % 50, 1);
        // këmba 15 cm te kolona 20 cm nuk ankoron: 0.7·16 + 15 ≈ 26 cm kundrejt 58 cm
        int e = x.Curve[0].Z < x.Curve[1].Z - 100 ? 0 : x.Curve.Count - 1; foreach (var s in p.El("T1_1").Rebar.Where(s => s.Part == BeamPart.TopCont)) { int i = s.Curve[0].X < s.Curve[^1].X ? 0 : s.Curve.Count - 1, j = i == 0 ? 1 : i - 1; if (s.Curve[i].Z < s.Curve[j].Z - 100) s.Curve[i] = s.Curve[j] - new P3(0, 0, 150); }
        Assert.False(Checker.Run(p, R).Of("T1_1").Line("Ankorimi te skaji I").Ok); Assert.True(e >= 0);
    }

    [Fact]
    public void Anchorage_uses_the_stress_the_support_needs()
    {
        // As,nev = gjysma e hekurit të vendosur: σsd = 50% fyd, pra gjysma e gjatësisë, jo nën lb,min
        var p = One(400, 400); var ln = Prepare(p); var sp = ln.Spans[0]; var bars = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)).ToList(); double top = bars.Where(x => BeamPart.IsTop(x.Part)).Sum(x => x.Count * Urim.Area(x.Dia));
        sp.Req = new SpanReq(top / 2, 0, top / 2, 0, 200, 0, 0, true); var a = BeamAnchor.Top(ln, sp, bars, 30, R).First(x => x.Left);
        Assert.Equal(0.5, a.Use, 2); Assert.Equal(Eurocode.LbRqd(a.Bar.Dia, 30) / 2 * a.Alpha1, a.Need, 0);
        // pa forca, dhe kur ka vetëm vlerësimin nga ngarkesat (pa tërmet), nyja me kolonën ankorohet për fyd
        sp.Req = sp.Req with { Est = true }; Assert.Equal(1, BeamAnchor.Top(ln, sp, bars, 30, R).First(x => x.Left).Use, 3);
        sp.Req = SpanReq.None; Assert.Equal(1, BeamAnchor.Top(ln, sp, bars, 30, R).First(x => x.Left).Use, 3);
    }

    [Fact]
    public void Bottom_bars_that_end_at_the_support_carry_the_shear_tie_and_half_of_the_top_steel()
    {
        var p = One(400, 400); var ln = Prepare(p); var sp = ln.Spans[0]; var bars = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)).ToList();
        // gjatësia nga faqja: horizontalja me lidhje të mirë + këmba lart
        var a = BeamAnchor.Bottom(ln, sp, bars, 30, R).First(x => x.Left); var q = a.Bar.Curve.OrderBy(v => v.X).ThenBy(v => v.Z).Take(2).ToList(); Assert.Equal(200 - q[0].X + Math.Abs(q[1].Z - q[0].Z), a.Have, 0); Assert.True(a.Ok);
        Assert.True(Checker.Run(p, R).Of("T1_1").Line("Ankorimi poshtë te skaji I").Ok);
        double bot = bars.Where(x => !BeamPart.IsTop(x.Part)).Sum(x => x.Count * Urim.Area(x.Dia)), top = bars.Where(x => BeamPart.IsTop(x.Part)).Sum(x => x.Count * Urim.Area(x.Dia));
        // pa forca: nyja me kolonën, gjysma e hekurit sipër
        sp.Req = SpanReq.None; Assert.Equal(Math.Min(1, 0.5 * top / bot), BeamAnchor.Bottom(ln, sp, bars, 30, R).First(x => x.Left).Use, 2);
        // VEd = 300 kN: FEd = VEd·cotθ/2 te faqja
        sp.Req = new SpanReq(0, 0, 0, 0, 200, 0, 0, true) { F = new SpanForce(300, 0, 100, 0, 0, 0, 0, 0, 0, true) }; var r = R;
        double tie = 300e3 * r.BeamCot / 2 / (500 / 1.15); Assert.Equal(Math.Min(1, Math.Max(tie, 0.5 * top) / bot), BeamAnchor.Bottom(ln, sp, bars, 30, r).First(x => x.Left).Use, 2);
        // shufra e prerë 6 cm pas faqes, pa këmbë, nuk ankoron: rresht i kuq
        foreach (var x in p.El("T1_1").Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && !BeamPart.IsTop(x.Part))) { double x1 = x.Curve.Max(v => v.X), z = x.Curve.Min(v => v.Z); if (x.Curve.Min(v => v.X) < 200) x.Curve = new() { new P3(140, x.Curve[0].Y, z), new P3(x1, x.Curve[0].Y, z) }; }
        var l = Checker.Run(p, R).Of("T1_1").Line("Ankorimi poshtë te skaji I"); Assert.False(l.Ok); Assert.Equal(60, MiniFrame.Num(l.Value), 0);
    }

    // ------------------------------------------------------------------ prerja nga kapaciteti pa forca

    [Theory]
    [InlineData(1200)]
    [InlineData(5000)]
    public void Capacity_shear_is_checked_also_without_analysis_forces(double l)
    {
        var p = One(400, 400, l); var c = Beam(p); var line = c.Line("Prerja nga kapaciteti γRd"); Assert.Contains("mungojnë", line.Name); Assert.True(line.Ok, line.Value + line.Limit);
        // MRb = As·434.8·0.9·452; lcl = l − 40 cm; dy çernierat me sipër + poshtë
        var ln = Beams.Lines(p).Single(); double a(bool top) => ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && x.Part != BeamPart.Side && BeamPart.IsTop(x.Part) == top && x.Curve.Min(q => q.X) < 200).Sum(x => x.Count * Urim.Area(x.Dia));
        double m = (a(true) + a(false)) * 434.78 * 0.9 * 452 / 1e6, v = m / ((l - 400) / 1000); Assert.InRange(MiniFrame.Num(line.Value), 0.93 * v, 1.07 * v);
        // stafat e zgjedhura e mbajnë; me hap 20 cm te trau i shkurtër jo
        if (l < 2000) { foreach (var x in p.El("T1_1").Rebar.Where(x => x.Part == BeamPart.Stirrup)) { x.Dia = 6; } Assert.False(Checker.Run(p, R).Of("T1_1").Line("Prerja nga kapaciteti γRd").Ok); }
    }

    [Fact]
    public void Gravity_part_comes_from_the_ultimate_shear_when_the_quake_is_missing()
    {
        var f = new SpanForce(135, 27, 135, 0, 0, 0, 0, 0, 0, false); var g = ForceDesign.Gravity(new SpanReq(0, 0, 0, 0, 0, 0, 0, true) { F = f }); Assert.Equal(100, g.I, 6); Assert.Equal(20, g.M, 6); Assert.True(g.Known); Assert.False(ForceDesign.Gravity(SpanReq.None).Known);
        var p = One(400, 400); var sp = Prepare(p).Spans[0]; double bare = ForceDesign.Capacity(sp, 804, 804, 804, 804, 30, R)[0]; Assert.Equal(2 * 804 * 434.78 * 0.9 * 452 / 1e6 / 5.6, bare, 0);
        sp.Req = new SpanReq(0, 0, 0, 0, 0, 0, 0, true) { F = f }; Assert.Equal(bare + 100, ForceDesign.Capacity(sp, 804, 804, 804, 804, 30, R)[0], 6);
    }

    // ------------------------------------------------------------------ përdredhja

    /// <summary>Forcat e një trau 6 m: M −60/+60, V 100 në skaje, T e njëjtë kudo.</summary>
    static VkProject Twisted(double t, double b = 300, double h = 500)
    {
        var p = One(400, 400, 6000, bw: b, hw: h); double[] Row(double m, double v) => new[] { 0, 0, v, t, m, 0 };
        p.Results = new MidasForces { Cases = new() { "G1" }, Types = new() { "D" }, Combos = new() { new("U1", "SGJK", new[] { 1.0 }) }, Members = new() { ["T1_1"] = new MemberForces { S = new double[] { 0, 3000, 3000, 6000 }, F = new() { Row(-60, 100).Concat(Row(60, 10)).Concat(Row(60, 10)).Concat(Row(-60, 100)).ToArray() } } } };
        Assert.Equal((0, 1), ForceDesign.Apply(p, R)); return p;
    }

    [Fact]
    public void Torsion_above_TRdc_is_designed_together_with_shear()
    {
        // 30×50, c = 3 cm, Ø8: TRd,c = 0.7·1.93·94·2·(206·406) = 21.3 kNm; tef = 2·(30 + 8 + 10) = 96, Ak = 204·404, uk = 1216
        var n = BeamTorsion.Of(30, 300, 500, 30, R)!; Assert.Equal(21.3, n.TRdc, 0); double ak = 204 * 404; Assert.Equal(30e9 / (2 * ak * 434.78), n.Leg, 0); Assert.Equal(30e6 * 1216 / (2 * ak * 434.78), n.Asl, 0); Assert.Equal(0.528 * 20 * ak * 96 / 1e6, n.TRdMax, 0); Assert.Equal(152, n.Step, 0);
        Assert.Null(BeamTorsion.Of(20, 300, 500, 30, R));
        var bare = Beam(Twisted(10)); Assert.DoesNotContain(bare.Lines, l => l.Name.StartsWith("Përdredhja"));
        var p = Twisted(30); double top0 = Twisted(0).El("T1_1").Req!.AsTop[1]; Assert.InRange(p.El("T1_1").Req!.AsTop[1], top0 + n.Asl / 2 - 1, top0 + n.Asl / 2 + 1);
        var c = Beam(p); var ls = c.Lines.Where(l => l.Name.StartsWith("Përdredhja")).ToList(); Assert.Equal(4, ls.Count); Assert.All(ls, l => Assert.True(l.Ok, $"{l.Name}: {l.Value} {l.Limit}")); Assert.Equal(Status.Ok, c.Status);
        // në mes: 2 krahë, V nga kapaciteti dhe analiza + 2·419 mm²/m; hapi i stafave ≤ 15.2 cm dhe shufra anash (h − 2·38 > 35 cm)
        Assert.True(MiniFrame.Num(ls[1].Value) >= 2 * n.Leg); Assert.Contains(p.El("T1_1").Rebar, x => x.Part == BeamPart.Side);
        // 90 kNm: betoni nuk mjafton, duhet i kuq
        var f = Beam(Twisted(90)); Assert.Equal(Status.Fail, f.Status); Assert.False(f.Line("Përdredhja, betoni").Ok);
    }

    [Fact]
    public void Extra_bars_longer_than_12_m_are_lapped_in_the_span_not_at_the_joint()
    {
        // rreshti D i modeleve: hapësira 3 m mes dy kolonave L, shtesat e tre mbështetjeve bëhen një shufër 16 m; mbivendosja te faqja jepte 8Ø16 në vend të 5Ø16
        var p = Demo.Models(); var r = new Urim(); Pipeline.Detail(p, r, new List<string>()); int n = 0;
        foreach (var ln in Beams.Lines(p))
        {
            var ss = ln.Rebar.Where(x => x.Part == BeamPart.TopExtra).Select(x => (V: ln.VOf(x.Curve[0]), Z: ln.ZRel(x.Curve[x.Curve.Count / 2]), A: x.Curve.Min(ln.SOf), B: x.Curve.Max(ln.SOf))).OrderBy(x => x.A).ToList();
            foreach (var (i, j) in ss.SelectMany((x, k) => ss.Skip(k + 1).Where(y => y.A < x.B - 100 && y.A > x.A + 1000 && Math.Abs(y.V - x.V) < 40 && Math.Abs(y.Z - x.Z) < 40).Select(y => (x, y))))
            {
                // te nyja e ndarë (tra tjetër) secila anë ankorohet për vete: kryqëzim, jo mbivendosje
                n++; var at = ln.Supports.FirstOrDefault(q => q.Critical && j.A < q.Hi && i.B > q.Lo && BeamDetailer.NodeOf(ln, q, Beams.Cover(p, ln), -1) != 2);
                Assert.True(at is null, $"{ln.Spans[0].El.Id} {ln.Level}: {i.A:0}..{i.B:0} dhe {j.A:0}..{j.B:0} v = {i.V:0}/{j.V:0} z = {i.Z:0}/{j.Z:0} te {at?.Lo:0}..{at?.Hi:0}");
            }
        }
        Assert.True(n > 0); Assert.All(Checker.Run(p, r).Where(c => c.Ids.Contains("B139")), c => Assert.True(c.Status == Status.Ok, c.Need));
    }

    // ------------------------------------------------------------------ hekuri i soletës brenda beff

    [Fact]
    public void Slab_bars_inside_beff_count_for_the_beam_capacity_at_the_joint()
    {
        static VkProject Floor() { var p = MiniFrame.Build(); p.Elements.Add(new Element { Id = "S1", Cat = Cat.Slab, B = 200, Outline = new() { new(-250, -250, 3000), new(12250, -250, 3000), new(12250, 10250, 3000), new(-250, 10250, 3000) } }); MiniFrame.Run(p, R); return p; }
        var p = Floor(); var off = R; off.SlabInMRb = false;
        List<Capacity.BeamSide> At(string id, Urim r) { var s = Columns.Stacks(p, R).First(s => s.Storeys[0].Col.Id == id); return Capacity.JointBeams(p, s, s.Storeys[0], r)!; }
        // As,min e soletës 20 cm = 0.151%·1000·170 = 256 → Ø8/15 = 335 mm²/m. E brendshme me tra tërthor: beff = 50 + 8·20 = 210 cm, jashtë trarit 180 cm
        var mid = At("K5_0", R).First(x => x.W.X > 0.9); Assert.Equal(2100, mid.Slab!.Beff, 0); Assert.Equal(335.1 * 1.8, mid.Slab.As, 0); Assert.Contains("Ø8/15", mid.Slab.From);
        // skaji me tra tërthor: beff = 50 + 4·20 = 130 cm; këndi: nga jashtë soleta del vetëm 10 cm përtej trarit
        Assert.Equal(335.1 * 1.0, At("K2_0", R).First(x => x.W.X > 0.9).Slab!.As, 0); Assert.Equal(335.1 * 0.6, At("K1_0", R).First(x => x.W.X > 0.9).Slab!.As, 0);
        // 1.3·ΣMRb rritet me 1.3·603·434.8·0.9·452
        double a = Capacity.SumMRb(At("K5_0", R), new P2(1, 0)), b = Capacity.SumMRb(At("K5_0", off), new P2(1, 0)); Assert.Equal(603.2 * 434.78 * 0.9 * 452 / 1e6, a - b, 0);
        var l = Checker.Run(p, R).Of("K5_0").Line("Kolonë e fortë"); Assert.Contains("beff = 2.10 m", l.Name); Assert.DoesNotContain("soletës", Checker.Run(p, off).Of("K5_0").Line("Kolonë e fortë").Name);
        // hekuri i modelit ka përparësi: Ø10/10 sipër sipas X
        p.El("S1").Rebar.Add(new RebarSet { Id = "m", Dia = 10, Count = 101, Shape = "drejt", Dist = new P3(0, 10000, 0), Curve = new() { new(-200, 0, 2970), new(12200, 0, 2970) } });
        var own = At("K5_0", R).First(x => x.W.X > 0.9).Slab!; Assert.Equal("hekuri i modelit", own.From); Assert.InRange(own.As, 17 * Urim.Area(10), 19 * Urim.Area(10));
        // hapja te kolona: soleta mungon, nuk numërohet
        p.El("S1").Holes.Add(new() { new(6300, 3500, 3000), new(9000, 3500, 3000), new(9000, 6500, 3000), new(6300, 6500, 3000) }); Assert.Null(At("K5_0", R).First(x => x.W.X > 0.9).Slab);
    }

    static BeamLine Prepare(VkProject p) { MiniFrame.Run(p, R); return Beams.Lines(p).Single(); }
}
