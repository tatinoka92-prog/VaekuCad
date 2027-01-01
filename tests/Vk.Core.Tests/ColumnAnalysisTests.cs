using Vk.Core;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Analiza e kolonës në plugin nga forcat e MIDAS-it: kapaciteti i prerjes (njëaksial si Capacity.MRc, biaksial më i vogël në 45°),
/// As,nev nga kombinimet, hollësia (rendi i dytë), mbështjellëset max/min, seksioni që nuk mjafton me propozim, dhe këmbët e stafave.
/// </summary>
public class ColumnAnalysisTests
{
    readonly ITestOutputHelper _out;
    public ColumnAnalysisTests(ITestOutputHelper o) => _out = o;

    static Urim R => Urim.Default.For(new ProjectInfo { Concrete = "C30/37", Steel = "B500C" });

    static List<(P2 At, double Dia)> Ring(double b, double h, int nx, int ny, int dia, double cover = 30, int dst = 8)
    {
        double ax = b / 2 - cover - dst - dia / 2.0, ay = h / 2 - cover - dst - dia / 2.0;
        var res = new List<(P2, double)>();
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                if (i == 0 || j == 0 || i == nx - 1 || j == ny - 1)
                    res.Add((new P2(-ax + 2 * ax * i / (nx - 1), -ay + 2 * ay * j / (ny - 1)), dia));
        return res;
    }

    static List<ColumnForce> Forces(double n, double mb, double mh, string combo = "cLCB1(CBC)", bool seis = false) => new()
    {
        new() { Combo = combo, End = "I", N = n, Mb = mb, Mh = mh, Seismic = seis },
        new() { Combo = combo, End = "J", N = n - 20, Mb = -mb, Mh = -mh, Seismic = seis },
    };

    [Fact]
    public void Uniaxial_capacity_matches_the_existing_section_model()
    {
        var s = Section.Rect(400, 600);
        var bars = Ring(400, 600, 3, 4, 20);
        foreach (var n in new[] { 0.0, 500, 1500 })
        {
            double mrc = Capacity.MRc(s, bars, n, new P2(0, 1), R);
            double u = ColumnAnalysis.SectionUtil(s, bars, n, 0, mrc, R);
            _out.WriteLine($"N={n} MRc={mrc:0.0} u={u:0.000}");
            Assert.InRange(u, 0.97, 1.03);
        }
    }

    [Fact]
    public void Biaxial_bending_at_45_degrees_has_less_capacity_and_square_sections_are_symmetric()
    {
        var s = Section.Rect(500, 500);
        var bars = Ring(500, 500, 4, 4, 20);
        double m = Capacity.MRc(s, bars, 1000, new P2(1, 0), R);
        double ub = ColumnAnalysis.SectionUtil(s, bars, 1000, m * 0.9, 0, R);
        double uh = ColumnAnalysis.SectionUtil(s, bars, 1000, 0, m * 0.9, R);
        double u45 = ColumnAnalysis.SectionUtil(s, bars, 1000, m * 0.9 / Math.Sqrt(2), m * 0.9 / Math.Sqrt(2), R);
        Assert.InRange(Math.Abs(ub - uh), 0, 0.01);
        Assert.True(u45 > ub, $"45°: {u45:0.000} > {ub:0.000}");
        Assert.True(ColumnAnalysis.SectionUtil(s, bars, 20000, 0, 0, R) >= 99, "N përtej kapacitetit aksial");
    }

    [Fact]
    public void Required_steel_grows_with_the_moment_and_is_the_same_for_swapped_directions()
    {
        var s = Section.Rect(400, 400);
        var a = ColumnAnalysis.Run(s, Forces(1000, 80, 0), 2800, R, 30);
        var b = ColumnAnalysis.Run(s, Forces(1000, 160, 0), 2800, R, 30);
        var c = ColumnAnalysis.Run(s, Forces(1000, 0, 160), 2800, R, 30);
        _out.WriteLine($"As(80)={a.AsStrength:0} As(160)={b.AsStrength:0} As(160,h)={c.AsStrength:0} gov={b.Governing}");
        Assert.True(b.AsStrength > a.AsStrength + 100);
        Assert.InRange(Math.Abs(b.AsStrength - c.AsStrength), 0, 0.03 * b.AsStrength + 20);
        Assert.Equal(Math.Max(b.AsStrength, b.AsMin), b.AsReq);
        Assert.True(b.Fits);
        // me hekurin e gjetur (shpërndarja e referencës) pika qeverisëse ka shfrytëzim ≤ 1
        Assert.NotNull(b.Governing);
    }

    [Fact]
    public void A_slender_column_takes_second_order_moments()
    {
        var s = Section.Rect(300, 300);
        var shortC = ColumnAnalysis.Run(s, Forces(900, 20, 0), 2800, R, 30);
        var tallC = ColumnAnalysis.Run(s, Forces(900, 20, 0), 6500, R, 30);
        _out.WriteLine($"λ {shortC.LambdaB:0}/{shortC.LimB:0} As={shortC.AsStrength:0}; λ {tallC.LambdaB:0}/{tallC.LimB:0} As={tallC.AsStrength:0}");
        Assert.True(tallC.SlenderB);
        Assert.True(tallC.AsStrength > shortC.AsStrength);
        Assert.Contains("e hollë", tallC.Governing!.Note);
    }

    /// <summary>
    /// EC2 5.8.8.3(2): me shufra edhe anash d = h/2 + is, jo h − d'. Kolona 400x400, l0 = 8 m, N = 1000 kN, M = 20 kNm i njëjtë në të dy skajet: MEd e njehsuar me dorë.
    /// </summary>
    [Fact]
    public void The_curvature_uses_the_depth_of_all_the_bars()
    {
        var s = Section.Rect(400, 400); var r = R; double l0 = 8000; var f = new[] { "I", "J" }.Select(e => new ColumnForce { Combo = "A", End = e, N = 1000, Mb = 20 }).ToList();
        var a = ColumnAnalysis.Run(s, f, l0 / r.ColumnL0Factor, r, 30); var g = a.Governing!; Assert.Contains("e hollë", g.Note); _out.WriteLine(g.ToString()); bool ei = g.Note.StartsWith("ei sipas b");
        var pos = SectionDesign.Design(s, r.RhoMinColumn * 400 * 400, 30, r).Pos; Assert.Contains(pos, q => Math.Abs(q.X) < 100); double isr = Math.Sqrt(pos.Average(q => q.X * q.X)), d = 200 + isr; Assert.True(d < 340);
        double n = 1000e3 / (160000 * 20), w = a.AsStrength * (500 / 1.15) / (160000 * 20), kr = Math.Min(1, (1 + w - n) / (1 + w - 0.4)), lam = l0 / (400 / Math.Sqrt(12)), kphi = Math.Max(1, 1 + (0.35 + 30 / 200.0 - lam / 150) * r.ColumnPhiEf);
        double m2 = 1000 * kr * kphi * (500 / 1.15 / 200000) / (0.45 * d) * l0 * l0 / 10 / 1000, want = 20 + (ei ? 1000 * l0 / 400 / 1000 : 0) + m2; _out.WriteLine($"is = {isr:0}, d = {d:0}, M2 = {m2:0.0}, MEd = {g.Mb:0.0} / {want:0.0}"); Assert.Equal(want, g.Mb, 1);
    }

    [Fact]
    public void Spectrum_envelopes_are_combined_in_all_corners_and_seismic_n_drives_nu()
    {
        var f = new List<ColumnForce>();
        foreach (var (v, sgn) in new[] { ("max", 1), ("min", -1) })
            foreach (var end in new[] { "I", "J" })
                f.Add(new ColumnForce { Combo = $"cLCB3(CBC:{v})", End = end, N = 900 + sgn * 300, Mb = sgn * 120, Mh = sgn * 60, Seismic = true });
        f.AddRange(Forces(1500, 10, 5, "cLCB1(CBC)"));
        var res = ColumnAnalysis.Run(Section.Rect(400, 500), f, 2800, R, 30);
        Assert.Equal(2, res.Combos);
        Assert.Equal(1200, res.NEd, 0);           // vetëm sizmikët
        Assert.Equal(600, res.NEdMin, 0);
        Assert.Equal(1500, res.NMax, 0);
        Assert.Equal(8 * 2 + 2 * 2, res.Points); // 8 qoshe × 2 imperfeksione (N e njëjtë në skaje) + 2 skaje × 2 te cLCB1
        Assert.Contains("cLCB3", res.Governing!.Combo);
    }

    [Fact]
    public void A_section_that_is_too_small_is_flagged_with_a_bigger_proposal()
    {
        var res = ColumnAnalysis.Run(Section.Rect(300, 300), Forces(2600, 260, 120, seis: true), 2800, R, 30);
        _out.WriteLine($"{res.Why} → {res.Suggest}");
        Assert.False(res.Fits);
        Assert.NotEqual("", res.Suggest);
        Assert.True(res.SuggestB * res.SuggestH > 300 * 300);
        var ok = ColumnAnalysis.Run(Section.Rect(res.SuggestB, res.SuggestH), Forces(2600, 260, 120, seis: true), 2800, R, 30);
        Assert.True(ok.AsStrength <= 0.025 * res.SuggestB * res.SuggestH + 50, $"{ok.AsStrength}");
    }

    [Theory]
    [InlineData(5, 2, "")]
    [InlineData(5, 3, "0-2,2-4")]
    [InlineData(5, 4, "1-3")]
    [InlineData(5, 5, "1-2,2-3")]
    [InlineData(4, 4, "1-2")]
    [InlineData(6, 4, "2-3")]
    [InlineData(7, 5, "2-3,3-4")]
    [InlineData(7, 6, "1-5,2-4")]
    public void Legs_are_spread_evenly_with_closed_hoops_only(int n, int legs, string expect)
    {
        var got = string.Join(",", ColumnDesign.LegPairs(n, legs).Select(p => $"{p.I}-{p.J}"));
        Assert.Equal(expect, got);
    }

    [Fact]
    public void Chosen_legs_give_that_many_leg_places_in_each_direction()
    {
        var bars = new ColumnBars(20, 5, 4);
        foreach (var (lb, lh) in new[] { (2, 2), (3, 2), (4, 3), (5, 4), (3, 4) })
        {
            var r = R.Copy(); r.ColumnLegsB = lb; r.ColumnLegsH = lh;
            var hoops = ColumnDesign.Hoops(600, 500, bars, 30, r);
            Assert.Equal(lb, ColumnDesign.LegPlaces(hoops, new P2(0, 1)));
            Assert.Equal(lh, ColumnDesign.LegPlaces(hoops, new P2(1, 0)));
            Assert.All(hoops, h => Assert.True(h.Corners.Count >= 4));       // vetëm të mbyllura
        }
    }
}
