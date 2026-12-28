using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trarët pa forca nga analiza (RT-22): momentet dhe prerja nga ngarkesat vertikale, me numra që dalin me dorë.</summary>
public class BeamGravityTests
{
    static readonly Urim R = Urim.Default;
    sealed class Model
    {
        public readonly VkProject P = new(); int _id = 1;
        public Model(params double[] lv) { for (int i = 0; i < lv.Length; i++) P.Levels.Add(new Level { Name = "KATI " + i, Elev = lv[i] }); }
        public Model Col(double x, double y, double z0 = 0, double z1 = 3000, double b = 400) { P.Elements.Add(new Element { Id = "C" + _id++, Cat = Cat.Column, B = b, H = b, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1) }); return this; }
        public Element Beam(double x0, double y0, double x1, double y1, double z = 3000, double b = 300, double h = 500) { var e = new Element { Id = "B" + _id++, Cat = Cat.Beam, B = b, H = h, P1 = new P3(x0, y0, z), P2 = new P3(x1, y1, z) }; P.Elements.Add(e); return e; }
        public Model Slab(double x0, double y0, double x1, double y1, double z = 3000, double t = 200) { P.Elements.Add(new Element { Id = "S" + _id++, Cat = Cat.Slab, B = t, Outline = new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) } }); return this; }
        public Model Wall(double x0, double y0, double x1, double y1, double z0 = 0, double h = 3000, double t = 250) { P.Elements.Add(new Element { Id = "W" + _id++, Cat = Cat.Wall, B = t, H = h, P1 = new P3(x0, y0, z0), P2 = new P3(x1, y1, z0) }); return this; }
    }
    static double At(BeamDemand d, double s, double[] v) { int k = Enumerable.Range(0, d.S.Length).MinBy(i => Math.Abs(d.S[i] - s)); return v[k]; }

    [Fact]
    public void Single_beam_on_two_columns_keeps_w_l2_8_between_support_and_span()
    {
        // vetëm pesha e vet: w = 1.35·25·0.3·0.5 = 5.06 kN/m, l = 6 m → V = 15.2 kN, Mmes + Mskaj = wl²/8 = 22.8 kNm
        var m = new Model(0, 3000).Col(0, 0).Col(6000, 0); var b = m.Beam(0, 0, 6000, 0); Assert.Equal(1, BeamGravity.Apply(m.P, R)); var d = b.Gravity!;
        Assert.InRange(d.V.Max(), 14.9, 15.4); Assert.InRange(d.MMax.Max() - At(d, 0, d.MMin), 22.3, 23.2);
        // kolona 40x40 h = 3 m e mban rrotullimin: momenti i skajit mes 0 dhe wl²/12 = 15.2
        Assert.InRange(-At(d, 0, d.MMin), 5, 15.2); Assert.False(b.Req?.AsTop is { Length: 3 });
    }

    [Fact]
    public void Floor_load_reaches_the_columns_whole()
    {
        // një fushë 6x4 m, h = 20, katër trarë: shuma e prerjeve te kolonat = 1.35·G + 1.5·Q e fushës me trarët
        var m = new Model(0, 3000); foreach (var (x, y) in new[] { (0.0, 0.0), (6000, 0), (6000, 4000), (0, 4000) }) m.Col(x, y);
        var bs = new[] { m.Beam(0, 0, 6000, 0), m.Beam(0, 4000, 6000, 4000), m.Beam(0, 0, 0, 4000), m.Beam(6000, 0, 6000, 4000) }; m.Slab(0, 0, 6000, 4000); BeamGravity.Apply(m.P, R);
        double q = 1.35 * (25 * 0.2 + R.SlabG2) + 1.5 * R.SlabQ, slab = 24 * q, own = 1.35 * 25 * 0.3 * 0.3 * 20 + 1.35 * 25 * 0.3 * 0.2 * 10; double sum = bs.Sum(b => At(b.Gravity!, 0, b.Gravity!.V) + At(b.Gravity!, 1e9, b.Gravity!.V));
        Assert.InRange(sum, 0.97 * (slab + own), 1.05 * (slab + own));
        // trapez dhe trekëndësh: trau i gjatë merr (6 + 2)/2·2 = 8 m², i shkurtri 4 m²
        Assert.InRange(At(bs[0].Gravity!, 0, bs[0].Gravity!.V) / At(bs[2].Gravity!, 0, bs[2].Gravity!.V), 1.5, 2.4);
    }

    [Fact]
    public void Flat_beams_that_cross_a_long_beam_without_column_do_not_hold_it()
    {
        // 18 m pa kolona brenda: trarët tërthorë 70x30 e mbajnë pak; nuk del si tre hapësira 6 m
        var m = new Model(0, 3000); foreach (var (x, y) in new[] { (0.0, 0.0), (18000, 0), (6000, 6000), (12000, 6000), (6000, -6000), (12000, -6000) }) m.Col(x, y);
        var b = m.Beam(0, 0, 18000, 0, 3000, 300, 600); foreach (double x in new[] { 6000.0, 12000 }) m.Beam(x, -6000, x, 6000, 3000, 700, 300); m.Slab(0, -6000, 18000, 6000); BeamGravity.Apply(m.P, R);
        double w = 5 * (1.35 * (5 + R.SlabG2) + 1.5 * R.SlabQ); Assert.True(b.Gravity!.MMax.Max() > 3 * w * 36 / 12, $"M = {b.Gravity.MMax.Max():0}");
    }

    [Fact]
    public void Planted_column_loads_the_beam_and_cantilever_pulls_on_top()
    {
        var m = new Model(0, 3000, 6000).Col(0, 0).Col(8000, 0).Col(0, 0, 3000, 6000).Col(8000, 0, 3000, 6000).Col(4000, 0, 3000, 6000); var b = m.Beam(0, 0, 8000, 0, 3000, 300, 700); m.Beam(0, 0, 8000, 0, 6000, 300, 700);
        m.Slab(0, -3000, 8000, 3000, 6000); BeamGravity.Apply(m.P, R); double n = Takedown.Of(m.P, R, 1)[m.P.Elements[4].Id]; var d = b.Gravity!;
        // N e kolonës bie në mes: prerja kërcen me ≥ 1.35·N/2 në çdo anë
        Assert.InRange(At(d, 3000, d.V), 0.6 * n, 0.9 * n); Assert.True(d.MMax.Max() > 300);
        var c = new Model(0, 3000).Col(0, 0).Col(0, 4000); var k = c.Beam(0, 0, 2000, 0); c.Beam(0, 4000, 2000, 4000); c.Beam(0, 0, 0, 4000); c.Beam(2000, 0, 2000, 4000); c.Slab(0, 0, 2000, 4000); BeamGravity.Apply(c.P, R);
        Assert.True(At(k.Gravity!, 0, k.Gravity!.MMin) < -60); Assert.True(k.Gravity.MMax.Max() < 2); Assert.InRange(-At(k.Gravity, 2000, k.Gravity.MMin), 0, 2);
    }

    [Fact]
    public void Short_piece_inside_a_wall_gives_no_shear()
    {
        // trau mbaron te cepi i dy mureve, 10 cm brenda tyre: çifti brenda murit nuk është prerje e traut
        var m = new Model(0, 3000).Col(0, 0).Wall(6000, -3000, 6000, 3000).Wall(5900, 0, 5900, 3000); var b = m.Beam(0, 0, 6000, 0); m.Slab(0, -3000, 6000, 3000); BeamGravity.Apply(m.P, R);
        double w = 6 * (1.35 * (5 + R.SlabG2) + 1.5 * R.SlabQ) + 5; Assert.True(b.Gravity!.V.Max() < 0.75 * w * 6, $"V = {b.Gravity.V.Max():0}");
    }

    [Fact]
    public void Beams_without_forces_are_designed_from_loads_and_say_so()
    {
        VkProject Bare() { var p = Demo.Towers(); foreach (var e in p.Of(Cat.Beam)) e.Req = null; return p; }
        double Kg(VkProject p) => Beams.Lines(p).SelectMany(l => l.Rebar).Distinct().Sum(x => x.Count * x.BarLength * x.Dia * x.Dia);
        var log = new List<string>(); var u = Urim.Default; var a = Bare(); Pipeline.Detail(a, u, log); Assert.Contains(log, l => l.Contains("vlerësim") && l.Contains("Trarët"));
        var ck = Checker.Run(a, u, Cat.Beam); Assert.All(ck.Where(c => c.Lines.Any(l => l.Name.Contains("(vlerësim)"))), c => Assert.Contains(c.Lines, l => l.Name == "Forcat e traut")); Assert.Contains(ck, c => c.Lines.Any(l => l.Name.StartsWith("Prerja te skajet")));
        Assert.DoesNotContain(ck.SelectMany(c => c.Lines), l => l.Name.Contains("(MIDAS)"));
        // rregulli RT-22 i fikur: hekuri mbetet te minimumi dhe kontrolli e thotë
        var off = Urim.Default.Copy(); off.BeamFromLoads = false; var b = Bare(); Pipeline.Detail(b, off, new List<string>()); Assert.True(Kg(a) > Kg(b)); Assert.All(b.Of(Cat.Beam), e => Assert.Null(e.Gravity));
        Assert.Contains(Checker.Run(b, off, Cat.Beam).SelectMany(c => c.Lines), l => l.Value.Contains("mungojnë") || l.Limit.Contains("mungojnë"));
    }

    [Fact]
    public void Real_forces_always_win_over_the_estimate()
    {
        var p = Demo.Beams(); var with = p.Of(Cat.Beam).Where(e => e.Req is { AsTop.Length: 3, AsBot.Length: 3 }).ToList(); Assert.NotEmpty(with); BeamGravity.Apply(p, R); Assert.All(with, e => Assert.Null(e.Gravity));
    }
}
