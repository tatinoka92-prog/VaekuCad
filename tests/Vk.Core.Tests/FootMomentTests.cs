using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Momenti dhe prerja e kolonës te themeli dhe te koka e pilotave: toka, përkulja, shpimi, reaksionet, EC8 4.4.2.6.</summary>
public class FootMomentTests
{
    const double Top = -1500;
    static Urim Rules(double q = 1.5) { var r = Urim.Default.Copy(); r.SpectrumQ = q; r.GroundLevel = Top; return r; }
    static List<P2> Box(double a, double b, double x = 0, double y = 0) => new() { new(x - a / 2, y - b / 2), new(x + a / 2, y - b / 2), new(x + a / 2, y + b / 2), new(x - a / 2, y + b / 2) };
    static Element Foot(string id, List<P2> o, double h, string type = "THEMEL I VEÇUAR") => new() { Id = id, Cat = Cat.Foundation, Type = type, B = h, Outline = o.Select(q => new P3(q.X, q.Y, Top)).ToList() };
    static Element Column(string id, double x, double y, double b, double h, double deg, double n, params FootAct[] acts) => new()
    {
        Id = id, Cat = Cat.Column, Type = "K", B = b, H = h, Angle = deg * Math.PI / 180, P1 = new P3(x, y, Top), P2 = new P3(x, y, 1500), BaseLevel = "THEMELI", TopLevel = "PERDHE",
        Req = new Requirement { AsLong = 0.012 * b * h, NEd = n, NEdMin = 0.5 * n, NSls = n / 1.4, Feet = acts.Length > 0 ? acts.ToList() : null },
    };
    static VkProject Of(params Element[] els)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Concrete = "C30/37" } }; p.Levels.Add(new Level { Name = "THEMELI", Elev = Top }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 1500 }); p.Elements.AddRange(els); PileDesign.Normalize(p); return p;
    }
    static FootingDesign Pad(VkProject p, Urim r) => Footings.Run(p, r.For(p.Info)).Pads.Single();
    static FootAct Serve(double n, double mb = 0, double mh = 0, double sb = 0, double sh = 0) => new("S1", false, true, n, mb, mh, sb, sh);
    static FootAct Last(double n, double mb = 0, double mh = 0, double sb = 0, double sh = 0) => new("U1", false, false, n, mb, mh, sb, sh);
    static FootAct Quake(double n, double ne, double mbE, double mhE = 0, double sbE = 0, double shE = 0, double mb = 0) => new("E1", true, false, n, mb, 0, 0, 0, ne, mbE, mhE, sbE, shE);

    // ================================================================= toka

    [Fact]
    public void Soil_takes_the_moment_and_the_shear_down_to_the_bottom_of_the_pad()
    {
        // N = 900, M = 90 + 30·0.6 = 108 kNm; G = 25·2.4²·0.6 = 86.4; e = 108/986.4; σ = 986.4/((2.4 − 2e)·2.4)
        var r = Rules(); var fd = Pad(Of(Foot("F1", Box(2400, 2400), 600), Column("C1", 0, 0, 400, 400, 0, 1260, Last(1260, 126, 0, 42), Serve(900, 90, 0, 30))), r); double e = 108 / 986.4, s = 986.4 / ((2.4 - 2 * e) * 2.4);
        Assert.Equal(s, fd.SigmaSls, 1); Assert.True(fd.Moments); Assert.Equal(126 + 42 * 0.6, fd.MEdU, 1); Assert.Equal(0, fd.MEdV, 1); Assert.Contains(fd.Checks, c => c.StartsWith("Toka") && c.Contains("S1"));
        // pa momente mbetet presioni i njëtrajtshëm
        var plain = Pad(Of(Foot("F1", Box(2400, 2400), 600), Column("C1", 0, 0, 400, 400, 0, 1260)), r); Assert.Equal(986.4 / 5.76, plain.SigmaSls, 3); Assert.False(plain.Moments);
        r.FootMoment = 0; var off = Pad(Of(Foot("F1", Box(2400, 2400), 600), Column("C1", 0, 0, 400, 400, 0, 1260, Last(1260, 126, 0, 42), Serve(900, 90, 0, 30))), r); Assert.Equal(plain.SigmaSls, off.SigmaSls, 6); Assert.Equal(plain.PunchRatio, off.PunchRatio, 6); Assert.Contains(off.Checks, c => c.Contains("nuk merret te themeli"));
    }

    /// <summary>
    /// Themel i ngurtë: perimetri 2d del jashtë tij. Copat e mbetura të perimetrit nuk e mbajnë gjithë momentin e kolonës, sepse pjesën më të madhe e ka marrë toka
    /// brenda perimetrit. Themeli më i trashë nuk mund të shpohet më lehtë se i holli.
    /// </summary>
    [Theory]
    [InlineData(1800, 3200, 400, 300, 1312, -278, -122, 126, 74)]
    [InlineData(2000, 1500, 800, 400, 490, -93, 2, 67, -9)]
    [InlineData(3100, 3150, 800, 600, 2339, 260, 300, 0, 0)]
    public void A_thick_pad_is_not_punched_by_the_moment_of_the_cut_perimeter(double bu, double bv, double cu, double cv, double n, double mu, double mv, double ex, double ey)
    {
        var r = Rules(); FootingDesign F(double h) => Pad(Of(Foot("F1", Box(bu, bv), h), Column("C1", ex, ey, cu, cv, 0, n, Last(n, mu, mv), Serve(n / 1.4, mu / 1.4, mv / 1.4))), r);
        double was = double.MaxValue; foreach (double h in new[] { 500.0, 700, 900, 1100 }) { var fd = F(h); Assert.True(fd.PunchRatio <= was + 0.01, $"h = {h}: {fd.PunchRatio:0.00} > {was:0.00}"); was = fd.PunchRatio; }
        Assert.True(was < 0.5, $"{was:0.00}");
    }

    [Fact]
    public void Seismic_soil_pressure_is_compared_with_the_raised_limit()
    {
        // tërmeti: σ e tij pjesëtohet me SlsFactor, si te rasti pa momente
        var r = Rules(); var fd = Pad(Of(Foot("F1", Box(2400, 2400), 600), Column("C1", 0, 0, 400, 400, 0, 1260, Quake(800, 100, 200), Serve(300))), r);
        double Sig(double n) { double all = n + 86.4, e = 200 / all; return all / ((2.4 - 2 * e) * 2.4); } Assert.Equal(Math.Max(Sig(900), Sig(700)) / r.SlsFactor, fd.SigmaSls, 1); Assert.Contains(fd.Checks, c => c.StartsWith("Toka") && c.Contains("·σlej"));
    }

    [Fact]
    public void Overturning_and_uplift_do_not_pass()
    {
        var r = Rules(); FootingDesign F(params FootAct[] a) => Pad(Of(Foot("F1", Box(1500, 1500), 500), Column("C1", 0, 0, 400, 400, 0, 300, a)), r);
        var turn = F(Last(200, 180), Serve(150, 10)); Assert.True(turn.Fail); Assert.Contains(turn.Warnings, w => w.Contains("përmbyset")); Assert.Contains(F(Quake(50, 200, 5), Serve(150)).Warnings, w => w.Contains("e ngre themelin")); Assert.DoesNotContain(F(Last(200, 20), Serve(150, 10)).Warnings, w => w.Contains("përmbyset"));
    }

    // ================================================================= përkulja, prerja, shpimi

    [Fact]
    public void Bending_follows_the_pressed_side_and_counts_the_weight()
    {
        // B = 2.4 m, N = 1200, M = 240: R = 1286.4, e = 0.18657, B' = 2.02687; prerja 0.15·c brenda faqes: 0.14 m nga boshti
        var r = Rules(); var fd = Pad(Of(Foot("F1", Box(2400, 2400), 600), Column("C1", 0, 0, 400, 400, 0, 1200, Last(1200, 240), Serve(800))), r); double R = 1200 + 86.4, e = 240 / R, b = 2.4 - 2 * e, sig = R / (b * 2.4), g = 86.4 / 5.76, x = 1.2 - 0.14;
        // ngarkesa e kolonës brenda 6 cm nga faqja: gjysma e djathtë mban N/2 + 2M/c
        double line = (1200 / 2 + 240 / 0.2) / 0.2, m = (sig - g) * 2.4 * x * x / 2 - line * 0.06 * 0.06 / 2; Assert.Equal(m, fd.Mu, 0); Assert.True(fd.Mu > 1.1 * fd.Mv, $"{fd.Mu:0} {fd.Mv:0}"); Assert.True(fd.ULow);
    }

    [Theory]
    [InlineData(0, 90)]
    [InlineData(30, 120)]
    public void The_direction_of_the_column_does_not_matter(double a, double b)
    {
        // i njëjti themel katror, kolona dhe momenti i kthyer 90°: të njëjtat përqindje
        var r = Rules(); FootingDesign F(double deg) { var o = Box(2600, 2600).Select(q => q.Rot((deg % 90) * Math.PI / 180)).ToList(); return Pad(Of(Foot("F1", o, 650), Column("C1", 0, 0, 300, 700, deg, 1500, Last(1500, 60, 200, 10, 30), Serve(1000, 40, 130)), Foot("F9", Box(10, 10, 90000, 0), 100, "RADIER")), r); }
        FootingDesign x = F(a), y = F(b); Assert.Equal(x.SigmaSls, y.SigmaSls, 1); Assert.Equal(x.PunchRatio, y.PunchRatio, 2); Assert.Equal(Math.Max(x.Mu, x.Mv), Math.Max(y.Mu, y.Mv), 0); Assert.Equal(Math.Max(x.MEdU, x.MEdV), Math.Max(y.MEdU, y.MEdV), 0);
    }

    [Fact]
    public void Punching_grows_with_the_moment_as_in_ec2_6_51()
    {
        var r = Rules(); double P(double m) => Pad(Of(Foot("F1", Box(3000, 3000), 600), Column("C1", 0, 0, 400, 400, 0, 1800, Last(1800, m), Serve(1000))), r).PunchRatio;
        double p0 = P(0), p1 = P(300), p2 = P(450), p3 = P(600); Assert.True(p0 < p1 && p1 < p2 && p2 < p3); Assert.InRange((p3 - p2) / (p2 - p1), 0.85, 1.2);
        Assert.Equal(0.6, Footings.PunchK(400, 400), 3); Assert.Equal(0.45, Footings.PunchK(300, 600), 3); Assert.Equal(0.7, Footings.PunchK(800, 400), 3); Assert.Equal(0.8, Footings.PunchK(1500, 300), 3);
        // W e plotë: c1²/2 + c1·c2 + 2·c2·a + 4a² + π·a·c1 (EC2 6.41 me 2d = a)
        const double a = 700, c1 = 400, c2 = 600; var ct = new List<P2>(); foreach (var (cx, cy, t0) in new[] { (c1 / 2, -c2 / 2, -90.0), (c1 / 2, c2 / 2, 0.0), (-c1 / 2, c2 / 2, 90.0), (-c1 / 2, -c2 / 2, 180.0) }) for (int k = 0; k <= 24; k++) { double t = (t0 + 90.0 * k / 24) * Math.PI / 180; ct.Add(new(cx + a * Math.Cos(t), cy + a * Math.Sin(t))); }
        var (u, wu, _) = Footings.Edge(ct, null, new P2(0, 0)); Assert.Equal(1, wu / (c1 * c1 / 2 + c1 * c2 + 2 * c2 * a + 4 * a * a + Math.PI * a * c1), 2); Assert.Equal(1, u / (2 * (c1 + c2) + 2 * Math.PI * a), 2);
    }

    [Fact]
    public void Small_uplift_of_the_edge_needs_no_top_mesh()
    {
        var r = Rules(); var fd = Pad(Of(Foot("F1", Box(2400, 2400), 600), Column("C1", 0, 0, 400, 400, 0, 700, Last(500, 260), Serve(350, 20))), r); Assert.False(fd.TopNeeded); Assert.Equal(0, fd.TopDia);
    }

    // ================================================================= projektimi me kapacitet

    [Fact]
    public void Quake_part_is_raised_by_the_column_capacity_but_not_over_q()
    {
        var c = Column("C1", 0, 0, 400, 400, 0, 900); var bars = FootHinge.Ring(Section.Of(c), 0.012 * 400 * 400 * 1.1, 55); Assert.Equal(24, bars.Count); Assert.All(bars, b => Assert.InRange(Math.Max(Math.Abs(b.At.X), Math.Abs(b.At.Y)), 140, 150)); var r = Rules(3); r = r.For(new ProjectInfo { Concrete = "C30/37" });
        double rd = Capacity.MRc(Section.Of(c), bars, 900, new P2(1, 0), r), over = new FootHinge(c, r).Over(new FootAct("E", true, false, 900, 20, 0, 0, 0, 0, 100, 5)); Assert.Equal(rd / 120, over, 2); Assert.InRange(over, 1.01, 2.99);
        // pak moment nga tërmeti: kufiri është q; momenti mbi MRd: nuk zvogëlohet
        Assert.Equal(3, new FootHinge(c, r).Over(new FootAct("E", true, false, 900, 0, 0, 0, 0, 0, 10, 5)), 6); Assert.Equal(1, new FootHinge(c, r).Over(new FootAct("E", true, false, 900, 0, 0, 0, 0, 0, 900, 5)), 6);
        var r4 = Rules(3.9).For(new ProjectInfo { Concrete = "C30/37" }); Assert.Equal(1.2 * rd / 120, new FootHinge(c, r4).Over(new FootAct("E", true, false, 900, 20, 0, 0, 0, 0, 100, 5)), 2);
    }

    [Fact]
    public void Common_pad_takes_1_4_and_low_ductility_nothing()
    {
        FootingDesign F(double q) => Pad(Of(Foot("F1", Box(5000, 2200), 700), Column("C1", -1500, 0, 400, 400, 0, 600, Quake(700, 80, 90), Serve(500)), Column("C2", 1500, 0, 400, 400, 0, 600, Quake(700, 80, 90), Serve(500))), Rules(q));
        Assert.Equal(1.4, F(3).Over, 6); Assert.Equal(1, F(1.5).Over, 6); Assert.Equal(1.4 * 180, F(3).MEdU, 1); Assert.Equal(180, F(1.5).MEdU, 1); Assert.Equal(1400 + 1.4 * 160, F(3).NEd, 1);
    }

    // ================================================================= koka e pilotave

    static Element Pile(int k, double x, double y) => new() { Id = $"P{k}", Cat = Cat.Column, Type = "PILOTA D60", B = 600, H = 600, Profile = new Profile { Kind = ShapeKind.Circle, D = 600 }, P1 = new P3(x, y, Top - 1100), P2 = new P3(x, y, -16000) };

    [Fact]
    public void Pile_reactions_follow_the_moment_of_the_column()
    {
        var r = Rules(); var cap = Foot("F1", Box(3000, 3000), 1200, "KOKË PILOTASH"); var piles = new[] { Pile(1, -900, -900), Pile(2, 900, -900), Pile(3, 900, 900), Pile(4, -900, 900) }; CapDesign C(params FootAct[] a) { var p = Of(new[] { cap.Shell(), Column("C1", 0, 0, 500, 500, 0, 2800, a) }.Concat(piles.Select(q => q.Shell())).ToArray()); foreach (var e in p.Elements) if (e.Role is "" && e.Type.StartsWith("PILOTA")) e.Role = "pilotë"; return PileDesign.Run(p, r.For(p.Info)).Caps.Single(); }
        double g = 1.35 * 25 * 9 * 1.2; var a = C(Last(2800, 360, 0, 50), Serve(2000)); double m = 360 + 50 * 1.2; Assert.Equal((2800 + g) / 4 + m * 0.9 / (4 * 0.81), a.R.Max(), 1); Assert.Equal((2800 + g) / 4, C().R.Max(), 1); Assert.Equal(m, a.MEdU, 1); Assert.Equal((2000 + g / 1.35) / 4, a.PileN, 1); Assert.Equal(0, a.Pull);
        // tërmeti me N të vogël: një pilotë del në tërheqje
        var t = C(Quake(400, 200, 900), Serve(400)); Assert.Equal(900 * 0.9 / 3.24 - (200 + g / 1.35) / 4, t.Pull, 1); Assert.Contains(t.Warnings, w => w.Contains("tërheqje nga momenti")); Assert.True(a.Bands.Max(b => b.T) > C().Bands.Max(b => b.T));
    }

    [Fact]
    public void Two_piles_do_not_hold_the_moment_across_them_without_a_tie_beam()
    {
        var r = Rules(); CapDesign C(bool tie, double mb, double mh)
        {
            var l = new List<Element> { Foot("F1", Box(3000, 1200), 1200, "KOKË PILOTASH"), Column("C1", 0, 0, 400, 400, 0, 1400, Last(1400, mb, mh), Serve(1000)), Pile(1, -900, 0), Pile(2, 900, 0) };
            if (tie) { l.Add(new() { Id = "T1", Cat = Cat.Beam, Type = "TRA LIDHËS", B = 300, H = 600, P1 = new P3(0, 0, Top), P2 = new P3(0, 6000, Top) }); } var p = Of(l.ToArray()); return PileDesign.Run(p, r.For(p.Info)).Caps.Single();
        }
        Assert.False(C(false, 100, 0).Fail); Assert.True(C(false, 0, 100).Fail); Assert.Contains(C(false, 0, 100).Warnings, w => w.Contains("shto tra lidhës"));
    }

    // ================================================================= nga MIDAS deri te vizatimi

    [Fact]
    public async Task Feet_come_from_the_midas_ends_with_the_slope_of_the_diagram()
    {
        var (p, map, fake) = ForceDesignTests.Sent(); p.Results = await ForceDesignTests.Pull(map, fake); var (e, q) = ForceDesign.Columns(p).First(); var a = q.Feet!; Assert.Contains(a, x => x.Seismic); Assert.Contains(a, x => x.Service); Assert.Contains(a, x => !x.Seismic && !x.Service);
        var m = p.Results.Members[e.Id]; foreach (var x in a.Where(x => !x.Seismic && !x.Service)) { var f = q.Forces!.First(y => y.Combo == x.Combo + "(MIDAS)" && y.End == "I"); Assert.Equal(f.N, x.N, 1); Assert.Equal(Math.Abs(f.Mb), Math.Abs(x.Mb), 1); }
        var s = a.First(x => x.Seismic); Assert.True(s.NE > 0); Assert.Same(a, ForceDesign.Columns(p).First().Req.Feet); var w = q.Clone(true).Feet![0]; Assert.Equal(a[0].Mb, w.Mh); Assert.Equal(a[0].Sh, w.Sb);
    }
}
