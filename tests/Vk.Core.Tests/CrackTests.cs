using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plasaritja e trarëve dhe e soletave (RT-26, RS-19, EC2 7.3.4) dhe ulja pas ndërtimit të mureve ndarëse (RT-24, 7.4.1(5)).</summary>
public class CrackTests
{
    static Urim R(Action<Urim>? f = null) { var r = Urim.Default.Copy(); r.StirrupDia = 8; f?.Invoke(r); return r; }

    /// <summary>Tra me një hapësirë mes dy kolonave, me soletë 20 cm nga njëra anë; <paramref name="storey"/> = kolonat vazhdojnë edhe një kat.</summary>
    static (VkProject P, Element B) Model(double l, double b, double h, double slab = 5000, bool storey = true)
    {
        var p = new VkProject(); foreach (int k in new[] { 0, 1, 2 }) p.Levels.Add(new Level { Name = $"KATI {k}", Elev = 3000 * k }); int id = 1;
        foreach (double y in new[] { 0, slab }) foreach (double x in new[] { 0, l }) for (int k = 0; k < (storey ? 2 : 1); k++) p.Elements.Add(new Element { Id = "C" + id++, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 3000 * k), P2 = new P3(x, y, 3000 * (k + 1)) });
        Element Beam(double y) { var e = new Element { Id = "B" + id++, Cat = Cat.Beam, B = b, H = h, P1 = new P3(0, y, 3000), P2 = new P3(l, y, 3000) }; p.Elements.Add(e); return e; }
        var e0 = Beam(0); Beam(slab); p.Elements.Add(new Element { Id = "S" + id++, Cat = Cat.Slab, B = 200, Outline = new() { new(0, 0, 3000), new(l, 0, 3000), new(l, slab, 3000), new(0, slab, 3000) } });
        return (p, e0);
    }
    static ElementCheck Check(VkProject p, Element e, Urim r) { Pipeline.Detail(p, r, new List<string>()); return Checker.Run(p, r, Cat.Beam).Single(x => x.Ids.Contains(e.Id)); }

    [Fact]
    public void Crack_width_of_a_beam_follows_the_hand_calculation()
    {
        // 30x50, C30/37, 4Ø16 = 804 mm², c = 38 mm, d = 454 mm, M = 90 kNm: x = 155 mm, σs = 278 MPa, ρp,eff = 2.33 %, sr,max = 246 mm, εsm − εcm = 1.11 ‰
        var r = R(x => x.Concrete = "C30/37"); double a = 4 * Urim.Area(16); Assert.InRange(Crack.Beam(90, 300, 500, a, 16, 30, r), 0.272 * 0.99, 0.272 * 1.01);
        // nën 0.7·Mcr = 25 kNm nuk plasaritet; më shumë hekur ose Ø më i vogël e mbyll
        Assert.Equal(0, Crack.Beam(25, 300, 500, a, 16, 30, r)); Assert.True(Crack.Beam(90, 300, 500, 1.3 * a, 16, 30, r) < 0.22); Assert.True(Crack.Beam(90, 300, 500, a, 12, 30, r) < Crack.Beam(90, 300, 500, a, 16, 30, r));
        double need = Crack.BeamSteel(90, 300, 500, 16, 30, r, 0.2); Assert.InRange(Crack.Beam(90, 300, 500, need, 16, 30, r), 0.198, 0.2); Assert.Equal(0, Crack.BeamSteel(90, 300, 500, 16, 30, r, 0));
    }

    [Fact]
    public void A_tighter_crack_limit_adds_bottom_steel_and_the_beam_still_passes()
    {
        ElementCheck? With(double wk) { var (p, b) = Model(8000, 300, 600); var c = Check(p, b, R(r => r.BeamCrack = wk)); Assert.True(b.Gravity!.Own.Length == b.Gravity.Mq.Length); return c; }
        var loose = With(0)!; Assert.DoesNotContain(loose.Lines, l => l.Name == "Plasaritja e traut");
        var tight = With(0.15)!; var line = tight.Lines.Single(l => l.Name == "Plasaritja e traut"); Assert.True(line.Ok, line.Line); Assert.Contains("wk = 0.1", line.Value);
        double M(ElementCheck c) => c.Lines.Where(l => l.Name.StartsWith("As poshtë në M")).Select(l => double.Parse(l.Limit.Split(' ')[1])).Single(); Assert.True(M(tight) > 1.1 * M(loose), $"{M(tight)} {M(loose)}");
    }

    [Fact]
    public void Deflection_after_the_partitions_is_what_creep_finishes_and_live_load_add()
    {
        // tra i ngurtë pa plasaritje dhe pa tkurrje: pas = 1 − (Mg1/Mq)·(1 + 0.4·φ)/(1 + φ)
        var (p, b) = Model(5000, 400, 900, 3000); var c = Check(p, b, R(r => { r.BeamCreep = 2; r.BeamShrink = 0; r.BeamSagDone = 40; })); var s = c.Sag!; var g = b.Gravity!; double k = g.Own.Max() / g.Mq.Max(); Assert.InRange(k, 0.5, 0.95);
        Assert.InRange(s.After / s.Mm, (1 - k * 1.8 / 3) * 0.93, (1 - k * 1.8 / 3) * 1.07); Assert.Equal(s.Limit / 2, s.AfterLimit, 3); Assert.True(s.WallsOk); Assert.True(c.Lines.Single(l => l.Name.StartsWith("Ulja pas")) is { Ok: true, Warn: false });
        // tarraca nuk ka mure ndarëse
        (p, b) = Model(5000, 400, 900, 3000, false); Assert.Equal(0, Check(p, b, R()).Sag!.AfterLimit);
    }

    [Fact]
    public void A_flat_beam_over_the_partition_limit_gets_a_remark_or_fails_when_strict()
    {
        var (p, b) = Model(8500, 1000, 300); var c = Check(p, b, R()); var l = c.Lines.Single(x => x.Name.StartsWith("Ulja pas")); Assert.True(c.Sag!.After > c.Sag.AfterLimit, $"{c.Sag}"); Assert.True(l is { Ok: true, Warn: true }, l.Line); Assert.Equal("!", l.Sign); Assert.StartsWith("→ ", l.Hint);
        Assert.Contains("! Ulja pas", Checker.Report(new() { c })); (p, b) = Model(8500, 1000, 300); var no = Check(p, b, R(r => r.BeamSagStrict = true)); Assert.Equal(Status.Fail, no.Status);
        (p, b) = Model(8500, 1000, 300); Assert.DoesNotContain(Check(p, b, R(r => r.BeamSagWalls = 0)).Lines, x => x.Name.StartsWith("Ulja pas"));
    }

    [Theory]
    [InlineData(200, false), InlineData(260, true)]
    public void Slabs_over_20_cm_are_checked_for_cracks_and_get_the_steel_they_need(double h, bool on)
    {
        (SlabFloorDesign F, List<CheckLine> L) Run(double wk) { var x = SlabCase.Room(8000, 7600).Slab(h, 0, 0, 0, 8000, 0, 8000, 7600, 0, 7600); var r = R(q => { q.SlabCrack = wk; q.SlabG2 = 6; q.SlabQ = 5; }); var f = SlabDesign.Run(x.P, r).Single(); return (f, SlabChecks.Lines(f, x.S.Id, h)); }
        var a = Run(0); var b = Run(0.1); Assert.DoesNotContain(a.L, l => l.Name.StartsWith("Plasaritja")); var line = b.L.FirstOrDefault(l => l.Name.StartsWith("Plasaritja")); Assert.Equal(on, line is not null);
        if (on) { Assert.True(line!.Ok, line.Line); Assert.True(b.F.Panels[0].AsBot[0] > a.F.Panels[0].AsBot[0] * 1.05, $"{b.F.Panels[0].AsBot[0]} {a.F.Panels[0].AsBot[0]}"); } else Assert.Equal(a.F.Panels[0].AsBot[0], b.F.Panels[0].AsBot[0], 6);
    }

    [Fact]
    public void Flat_slab_extras_over_the_column_hold_the_crack()
    {
        SlabFloorDesign Run(double wk) { var x = new SlabCase(); foreach (int i in Enumerable.Range(0, 3)) foreach (int j in Enumerable.Range(0, 3)) x.Col(6500 * i, 6500 * j, 500); x.Slab(280, 0, -300, -300, 13300, -300, 13300, 13300, -300, 13300); return SlabDesign.Run(x.P, R(r => { r.SlabCrack = wk; r.SlabG2 = 4; })).Single(); }
        SlabNeed Mid(SlabFloorDesign f) => f.Needs.Where(n => n.Kind == "kolona" && n.Layer == SlabLayer.Top && (n.Col!.C - new P2(6500, 6500)).Len < 10).MaxBy(n => n.Mq)!;
        var a = Mid(Run(0)); var b = Mid(Run(0.05)); Assert.Equal(0, a.WkMax); Assert.True(b.Mq > 50, $"{b.Mq}"); double wa = Crack.Width(b.Mq, b.H, b.D, new[] { (a.Dia > 0 ? a.Dia : b.Dia, a.Now) }, 30); Assert.True(b.Prov > a.Prov, $"{b.Prov} {a.Prov}, wk {wa} Mq {b.Mq} D {b.D} Dia {b.Dia}"); Assert.InRange(Crack.Width(b.Mq, b.H, b.D, new[] { (b.Dia, b.Now) }, 30), 0.03, 0.0505);
    }
}
