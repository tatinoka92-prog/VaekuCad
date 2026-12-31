using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Themeli i veçuar: rrëshqitja (RB-12, EC7 6.5.3) dhe ankorimi i shufrave poshtë (EC2 9.8.2.2), me numra që dalin me dorë.</summary>
public class SlideTests
{
    const double Top = -1500;
    static Urim Rules(double q = 1.5) { var r = Urim.Default.Copy(); r.SpectrumQ = q; r.GroundLevel = Top; return r; }
    static Element Foot(string id, double x, double b, double h) => new() { Id = id, Cat = Cat.Foundation, Type = "THEMEL I VEÇUAR", B = h, Outline = new() { new(x - b / 2, -b / 2, Top), new(x + b / 2, -b / 2, Top), new(x + b / 2, b / 2, Top), new(x - b / 2, b / 2, Top) } };
    static Element Column(string id, double x, double n, params FootAct[] acts) => new()
    {
        Id = id, Cat = Cat.Column, Type = "K", B = 400, H = 400, P1 = new P3(x, 0, Top), P2 = new P3(x, 0, 1500), BaseLevel = "THEMELI", TopLevel = "PERDHE",
        Req = new Requirement { AsLong = 1920, NEd = n, NEdMin = 0.5 * n, NSls = n / 1.4, Feet = acts.ToList() },
    };
    static VkProject Of(params Element[] els)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Concrete = "C30/37" } }; p.Levels.Add(new Level { Name = "THEMELI", Elev = Top }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 1500 }); p.Elements.AddRange(els); return p;
    }
    static FootAct Last(double n, double sb, double sh = 0) => new("U1", false, false, n, 0, 0, sb, sh);
    static FootAct Serve(double n) => new("S1", false, true, n, 0, 0, 0, 0);
    static FootAct Quake(double n, double ne, double sbE, double shE) => new("E1", true, false, n, 0, 0, 0, 0, ne, 0, 0, sbE, shE);
    static List<FootingDesign> Pads(VkProject p, Urim r) => Footings.Run(p, r.For(p.Info)).Pads;

    [Fact]
    public void Friction_under_the_pad_holds_the_shear_of_the_column()
    {
        // G = 25·2.4²·0.6 = 86.4 kN: µ·(N + G) = 0.4·(600 + 86.4) = 274.6 kN; H = √(90² + 120²) = 150 kN
        var fd = Pads(Of(Foot("F1", 0, 2400, 600), Column("C1", 0, 900, Last(600, 90, 120), Serve(600))), Rules()).Single(); Assert.Equal(150, fd.Slide!.Value.H, 3); Assert.Equal(0.4 * 686.4, fd.Slide.Value.Hold, 1); Assert.False(fd.Slides); Assert.Contains(fd.Checks, c => c.StartsWith("Rrëshqitja") && c.EndsWith("."));
        // tërmeti: N më e vogla dhe të dyja prerjet bashkë, 300 − 100 + 86.4 = 286.4 → 114.6 kN < 150 kN
        var p = Of(Foot("F1", 0, 2400, 600), Column("C1", 0, 900, Last(600, 10), Quake(300, 100, 90, 120), Serve(600))); fd = Pads(p, Rules()).Single(); Assert.Equal("E1", fd.Slide!.Value.Combo); Assert.Equal(0.4 * 286.4, fd.Slide.Value.Hold, 1); Assert.True(fd.Slides && fd.Fail); Assert.Contains(fd.Warnings, w => w.StartsWith("Rrëshqitja"));
        var r = Rules(); r.SoilFriction = 0; Assert.Null(Pads(p, r).Single().Slide); r = Rules(); r.SoilFriction = 0.6; Assert.False(Pads(p, r).Single().Slides);
    }

    [Fact]
    public void Tie_beams_carry_what_friction_does_not()
    {
        VkProject P(double shear) => Of(Foot("F1", 0, 2400, 600), Foot("F2", 6000, 2400, 600), Column("C1", 0, 900, Quake(300, 100, shear, 0), Serve(600)), Column("C2", 6000, 900, Quake(300, 100, 10, 0), Serve(600)),
            new Element { Id = "T1", Cat = Cat.Beam, Role = "lidhës", Type = "TL", B = 300, H = 600, P1 = new P3(0, 0, Top + 600), P2 = new P3(6000, 0, Top + 600) });
        var r = Rules(); r.SeismicAg = 0.02; var p = P(500); var pads = Pads(p, r); var a = pads.First(f => f.SlideOver > 1); Assert.True(a.Tied); Assert.False(a.Slides); Assert.Equal(500 - 0.4 * 286.4, a.SlideOver, 1); Assert.DoesNotContain(a.Warnings, w => w.StartsWith("Rrëshqitja"));
        double Pull(VkProject q) => q.Elements.Single(e => e.Id == "T1").Req!.NEd; Assert.Equal(a.SlideOver, Pull(p), 1); var calm = P(50); Pads(calm, r); Assert.True(Pull(calm) < 20);
        Pipeline.Detail(p, r, new List<string>()); var line = Checker.Run(p, r).SelectMany(c => c.Lines).First(l => l.Name == "Rrëshqitja" && l.Limit.Contains("trarët lidhës")); Assert.True(line.Ok, line.Line);
    }

    /// <summary>Roli i lidhësit del nga gjeometria: trau mbi faqen e sipërme të themeleve po, trau i katit jo – edhe kur e kishte rolin nga një gjendje e mëparshme.</summary>
    [Theory]
    [InlineData(0, "", true)] [InlineData(600, "", true)] [InlineData(600, "lidhës", true)] [InlineData(2600, "", false)] [InlineData(2600, "lidhës", false)]
    public void A_beam_lying_on_the_pads_is_a_tie(double up, string role, bool tie)
    {
        var p = Of(Foot("F1", 0, 2400, 600), Foot("F2", 6000, 2400, 600), Column("C1", 0, 900, Serve(600)), Column("C2", 6000, 900, Serve(600)),
            new Element { Id = "T1", Cat = Cat.Beam, Role = role, Type = "TL", B = 300, H = 600, P1 = new P3(0, 0, Top + up), P2 = new P3(6000, 0, Top + up) });
        PileDesign.Normalize(p); Assert.Equal(tie, Footings.IsTie(p.Elements.Single(e => e.Id == "T1")));
    }

    /// <summary>Veprimi që kolona i jep themelit rritet deri te kapaciteti i saj, ndaj forca e lidhësit dihet vetëm pasi kolona është armuar.</summary>
    [Fact]
    public void A_tie_beam_is_reinforced_for_the_force_that_comes_from_the_bars_of_the_column()
    {
        var r = Rules(); r.SeismicAg = 0.02; r.SpectrumQ = 3; FootAct Q(double s) => new("E1", true, false, 300, 0, 0, 0, 0, 100, 180, 0, s, 0);
        VkProject P()
        {
            var q = Of(Foot("F1", 0, 2400, 600), Foot("F2", 6000, 2400, 600), Column("C1", 0, 900, Q(1100), Serve(600)), Column("C2", 6000, 900, Q(10), Serve(600)),
                new Element { Id = "T1", Cat = Cat.Beam, Role = "lidhës", Type = "TL", B = 300, H = 600, P1 = new P3(0, 0, Top + 600), P2 = new P3(6000, 0, Top + 600) });
            foreach (var c in q.Of(Cat.Column)) c.Req!.AsLong = 800; return q; // hekuri minimal e bën kolonën më të fortë se kërkesa
        }
        Element T(VkProject q) => q.Elements.Single(e => e.Id == "T1"); string Bars(VkProject q) => string.Join(" ", T(q).Rebar.Select(x => $"{x.Dia}×{x.Count}/{x.BarLength:0}").Order(StringComparer.Ordinal));
        var first = P(); BeamDetailer.Run(first, r.For(first.Info), new List<string>()); var p = P(); var log = new List<string>(); Pipeline.Detail(p, r, log);
        Assert.True(T(p).Req!.NEd > T(first).Req!.NEd + 1, $"{T(p).Req!.NEd:0} pas kolonave, {T(first).Req!.NEd:0} para"); Assert.NotEqual(Bars(first), Bars(p));
        var was = Bars(p); BeamDetailer.Run(p, r, new List<string>(), new HashSet<string> { "T1" }); Assert.Equal(was, Bars(p)); Assert.Single(log, l => l.StartsWith("Trarët: u armuan"));
    }

    [Fact]
    public void Bottom_bars_are_anchored_from_half_the_depth_on()
    {
        // B = 2.4 m, h = 0.6 m, c = 5 cm, N = 1500 kN: σ = 260.4 kN/m²; Fs = σ·x·B·ze/(0.9d), ze nga qendra e copës x te prerja 0.15·c brenda faqes
        var fd = Pads(Of(Foot("F1", 0, 2400, 600), Column("C1", 0, 1500, Last(1500, 0), Serve(1000))), Rules()).Single(); double sig = 1500 / 5.76, face = 200 - 0.15 * 400, best = 0;
        for (double x = 300; x <= 1200 - face; x += Math.Max(25, (1200 - face) / 20))
            foreach (var (d, dia, s) in new[] { (fd.Du, fd.DiaU, fd.SU), (fd.Dv, fd.DiaV, fd.SV) })
            {
                double fs = sig * x / 1000 * 2.4 * (1200 - x / 2 - face) / (0.9 * d), lb = Eurocode.LbRqd(dia, 30, 500) * (Math.Min(50, (s - dia) / 2) > 3 * dia ? 0.7 : 1), legs = Num.Down(600 - 100 - 2 * dia, 10);
                best = Math.Max(best, fs / (Urim.Area(dia) * 1000 / s * 2.4 * Rules().Fyd / 1000 * Math.Min(1, (x - 50 + legs) / lb)));
            }
        Assert.Equal(best, fd.AnchorRatio, 2); Assert.InRange(fd.AnchorRatio, 0.3, 1.005); Assert.Contains(fd.Checks, c => c.StartsWith("Ankorimi i shufrave") && c.EndsWith("kalon."));
    }
}
