using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Ulja e trarëve (RT-24, EC2 7.4.3), me numra që dalin me dorë.</summary>
public class BeamSagTests
{
    static Urim R(Action<Urim>? f = null) { var r = Urim.Default.Copy(); r.StirrupDia = 8; r.BeamCreep = 2; r.BeamShrink = 0.35; r.BeamSagLimit = 250; r.BeamCamber = true; f?.Invoke(r); return r; }

    static (VkProject P, Element B) Model(double l, double b, double h, double slab = 0, double q = 2)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "KATI 0", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); int id = 1;
        foreach (double y in slab > 0 ? new[] { 0.0, slab } : new[] { 0.0 }) foreach (double x in new[] { 0, l }) p.Elements.Add(new Element { Id = "C" + id++, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        Element Beam(double y) { var e = new Element { Id = "B" + id++, Cat = Cat.Beam, B = b, H = h, P1 = new P3(0, y, 3000), P2 = new P3(l, y, 3000) }; p.Elements.Add(e); return e; }
        var e0 = Beam(0); if (slab > 0) { Beam(slab); p.Elements.Add(new Element { Id = "S" + id++, Cat = Cat.Slab, B = 200, Outline = new() { new(0, 0, 3000), new(l, 0, 3000), new(l, slab, 3000), new(0, slab, 3000) } }); }
        return (p, e0);
    }
    static ElementCheck Check(VkProject p, Element e, Urim r) { Pipeline.Detail(p, r, new List<string>()); return Checker.Run(p, r, Cat.Beam).Single(x => x.Ids.Contains(e.Id)); }

    [Fact]
    public void Curvature_of_a_cracked_section_follows_the_hand_calculation()
    {
        // 30x50, C30/37, As = 1000 mm² poshtë, d = 452 mm, φ = 2, εcs = 0.35 ‰, M = 100 kNm: Mcr = 47.5 kNm, x = 181.5 mm, ζ = 0.887
        var (k, el) = BeamSag.Bend(100, 300, 500, 1000, 0, 30, R(r => r.Concrete = "C30/37")); Assert.InRange(k, 5.29e-6 * 0.995, 5.29e-6 * 1.005); Assert.InRange(el, 0.9745e-6 * 0.995, 0.9745e-6 * 1.005);
        // nën momentin e plasaritjes seksioni punon i plotë
        var (k0, _) = BeamSag.Bend(20, 300, 500, 1000, 0, 30, R(r => r.Concrete = "C30/37")); Assert.InRange(k0, 0.7947e-6 * 0.995, 0.7947e-6 * 1.005);
        // momenti me shenjë të kundërt lexon hekurin sipër dhe kthen shenjën
        var (n, _) = BeamSag.Bend(-100, 300, 500, 0, 1000, 30, R(r => r.Concrete = "C30/37")); Assert.Equal(-k, n, 12);
        // hekuri i shtypur dhe soleta e ulin kurbaturën
        Assert.True(BeamSag.Bend(100, 300, 500, 1000, 600, 30, R()).K < k); Assert.True(BeamSag.Bend(100, 300, 500, 1000, 0, 30, R(), new[] { (600.0, 150.0) }).K < k);
    }

    [Fact]
    public void A_stiff_beam_stays_far_from_the_limit_and_a_long_flat_one_needs_the_formwork_raised()
    {
        var (p, b) = Model(6000, 300, 600); var c = Check(p, b, R()); Assert.NotNull(c.Sag); Assert.False(c.Sag!.Tip); Assert.InRange(c.Sag.L, 5900, 6010); Assert.InRange(c.Sag.Limit, 23.5, 24.1); Assert.Equal(0, c.Sag.Camber); Assert.InRange(c.Sag.Mm, c.Sag.Uncracked, 12);

        var (q, f) = Model(9000, 1000, 300, 5000); var d = Check(q, f, R()); var l = d.Lines.Single(x => x.Name.StartsWith("Ulja e traut")); Assert.True(d.Sag!.Mm > d.Sag.Limit, $"{d.Sag}"); Assert.True(d.Sag.Camber > 0 && d.Sag.Camber <= d.Sag.Limit); Assert.Equal(0, d.Sag.Camber % 5, 6);
        Assert.Equal(d.Sag.Mm - d.Sag.Camber <= d.Sag.Limit + 0.5, l.Ok); Assert.Contains("ngritje e kallëpit", l.Value);
        var sheet = Pipeline.BeamSheets(q, R(), new List<string>()).First(s => s.Notes.Any(n => n.StartsWith("Kallëpi ngrihet"))); Assert.Contains(Num.F(d.Sag.Camber / 10, "0.#") + " cm", sheet.Notes.First(n => n.StartsWith("Kallëpi ngrihet")));

        // pa ngritje të lejuar i njëjti tra nuk kalon; kufiri 0 e heq kontrollin
        (q, f) = Model(9000, 1000, 300, 5000); var no = Check(q, f, R(r => r.BeamCamber = false)); Assert.False(no.Lines.Single(x => x.Name.StartsWith("Ulja e traut")).Ok); Assert.Equal(0, no.Sag!.Camber);
        (q, f) = Model(9000, 1000, 300, 5000); Assert.Null(Check(q, f, R(r => r.BeamSagLimit = 0)).Sag);
    }

    [Fact]
    public void The_slab_beside_the_beam_works_with_it()
    {
        var (p, b) = Model(8000, 700, 300, 5000); var c = Check(p, b, R());
        // një fushë 5 m në njërën anë: beff,i = 0.2·(4300/2) + 0.1·l0, me l0 = drita 7.6 m
        Assert.InRange(c.Sag!.Flange, 1050, 1300);
    }

    /// <summary>EC2 5.3.2.1(2), figura 5.2: l0 = 0.85·l te hapësira e skajit dhe 0.7·l te ajo e brendshme, në të dy drejtimet e njësoj.</summary>
    [Fact]
    public void The_slab_that_works_with_an_inner_span_is_narrower_than_at_the_end_span()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "KATI 0", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (double y in new[] { 0.0, 5000 }) for (int i = 0; i < 4; i++) p.Elements.Add(new Element { Id = $"C{i}{y}", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(6000 * i, y, 0), P2 = new P3(6000 * i, y, 3000) });
        foreach (double y in new[] { 0.0, 5000 }) for (int i = 0; i < 3; i++) p.Elements.Add(new Element { Id = $"B{i}{y}", Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(6000 * i, y, 3000), P2 = new P3(6000 * i + 6000, y, 3000) });
        p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, B = 200, Outline = new() { new(0, 0, 3000), new(18000, 0, 3000), new(18000, 5000, 3000), new(0, 5000, 3000) } });
        Pipeline.Detail(p, R(), new List<string>()); var c = Checker.Run(p, R(), Cat.Beam); double Beff(int i) => c.Single(x => x.Ids.Contains($"B{i}0")).Sag!.Flange;
        // drita 5.6 m; fusha 4.7 m mes trarëve: beff,i = min(0.2·(4700/2) + 0.1·l0; 0.2·l0), hapi i leximit 10 cm
        Assert.Equal(Beff(0), Beff(2), 0); Assert.InRange(Beff(0), 470 + 476 - 12, 470 + 476 + 12); Assert.InRange(Beff(1), 784 - 2, 784 + 2);
    }

    [Fact]
    public void A_cantilever_is_measured_at_its_tip_with_twice_its_length()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "KATI 0", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (double x in new[] { 0.0, 5000 }) p.Elements.Add(new Element { Id = "C" + x, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, 0, 0), P2 = new P3(x, 0, 3000) });
        p.Elements.Add(new Element { Id = "B", Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(0, 0, 3000), P2 = new P3(5000, 0, 3000) }); p.Elements.Add(new Element { Id = "K", Cat = Cat.Beam, B = 300, H = 300, P1 = new P3(5000, 0, 3000), P2 = new P3(7500, 0, 3000) });
        var r = R(); Pipeline.Detail(p, r, new List<string>()); var c = Checker.Run(p, r, Cat.Beam).Where(x => x.Sag is { Tip: true }).ToList(); var k = Assert.Single(c); Assert.InRange(k.Sag!.L, 2300, 2460); Assert.Equal(2 * k.Sag.L / 250, k.Sag.Limit, 6); Assert.InRange(k.Sag.Mm, 0.5, 15);
        Assert.Contains("konsoli", k.Lines.Single(x => x.Name.StartsWith("Ulja e traut")).Name);
    }

    [Fact]
    public void Both_directions_of_the_axis_give_the_same_tip()
    {
        double Tip(bool turn)
        {
            var p = new VkProject(); p.Levels.Add(new Level { Name = "KATI 0", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); double X(double x) => turn ? 7000 - x : x;
            foreach (double x in new[] { 0.0, 5000 }) p.Elements.Add(new Element { Id = "C" + x, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(X(x), 0, 0), P2 = new P3(X(x), 0, 3000) });
            p.Elements.Add(new Element { Id = "B", Cat = Cat.Beam, B = 300, H = 400, P1 = new P3(X(0), 0, 3000), P2 = new P3(X(5000), 0, 3000) }); p.Elements.Add(new Element { Id = "K", Cat = Cat.Beam, B = 300, H = 400, P1 = new P3(X(5000), 0, 3000), P2 = new P3(X(7000), 0, 3000) });
            var r = R(); Pipeline.Detail(p, r, new List<string>()); return Checker.Run(p, r, Cat.Beam).Single(x => x.Sag is { Tip: true }).Sag!.Mm;
        }
        double a = Tip(false), b = Tip(true); Assert.True(a > 0); Assert.InRange(b, a * 0.93, a * 1.07);
    }
}
