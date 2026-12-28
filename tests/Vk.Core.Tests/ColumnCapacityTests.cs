using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Rama e vogël 2 × 2 hapësira (6 m dhe 5 m), kate 3 m: kolonat K1…K9, trarët T1…T6 sipas X dhe T7…T12 sipas Y.</summary>
static class MiniFrame
{
    public static Urim R => Urim.Default.For(new ProjectInfo { Concrete = "C30/37", Steel = "B500C" });
    public static Element Col(string id, double x, double y, int k, double b = 500, double h = 500, double ang = 0) =>
        new() { Id = id + "_" + k, Mark = id, Cat = Cat.Column, B = b, H = h, Angle = ang, P1 = new P3(x, y, 3000 * k), P2 = new P3(x, y, 3000 * (k + 1)), BaseLevel = "L" + k, TopLevel = "L" + (k + 1) };
    public static Element Beam(string id, double x1, double y1, double x2, double y2, int k, double b = 300, double h = 500, double dz = 0) =>
        new() { Id = id + "_" + k, Mark = id, Cat = Cat.Beam, B = b, H = h, P1 = new P3(x1, y1, 3000 * k + dz), P2 = new P3(x2, y2, 3000 * k + dz), BaseLevel = "L" + k };
    public static VkProject Build(int n = 2, double rot = 0, double cb = 500, double ch = 500)
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C";
        for (int k = 0; k <= n; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        P2 At(double x, double y) => new P2(x, y).Rot(rot * Math.PI / 180);
        for (int k = 0; k < n; k++)
        {
            int q = 1, t = 1;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { var a = At(6000 * i, 5000 * j); p.Elements.Add(Col("K" + q++, a.X, a.Y, k, cb, ch)); }
            for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++) { var a = At(6000 * i, 5000 * j); var b = At(6000 * (i + 1), 5000 * j); p.Elements.Add(Beam("T" + t++, a.X, a.Y, b.X, b.Y, k + 1)); }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) { var a = At(6000 * i, 5000 * j); var b = At(6000 * i, 5000 * (j + 1)); p.Elements.Add(Beam("T" + t++, a.X, a.Y, b.X, b.Y, k + 1)); }
        }
        return p;
    }
    /// <summary>Forcat e tërmetit në të dy skajet: N nga nMin te nMax, momenti sipas b dhe h, prerja sipas b.</summary>
    public static List<ColumnForce> Forces(double nMax, double nMin, double m, double v = 0) => new()
    {
        new() { Combo = "E1", End = "I", N = nMax, Mb = m, Vb = v, Seismic = true }, new() { Combo = "E1", End = "J", N = nMax, Mb = -m, Vb = v, Seismic = true },
        new() { Combo = "E2", End = "I", N = nMin, Mb = -m, Vb = -v, Seismic = true }, new() { Combo = "E2", End = "J", N = nMin, Mb = m, Vb = -v, Seismic = true },
    };
    public static (List<ElementCheck> Checks, List<string> Log) Run(VkProject p, Urim? r = null)
    {
        var log = new List<string>(); Pipeline.Detail(p, r ?? R, log); return (Checker.Run(p, r ?? R), log);
    }
    public static ElementCheck Of(this List<ElementCheck> cs, string id) => cs.First(c => c.Ids.Contains(id));
    public static Element El(this VkProject p, string id) => p.Elements.First(e => e.Id == id);
    public static CheckLine Line(this ElementCheck c, string start) => c.Lines.First(l => l.Name.StartsWith(start));
    /// <summary>Numri i parë te teksti ("VRd = 445 kN" → 445).</summary>
    public static double Num(string s) => double.Parse(System.Text.RegularExpressions.Regex.Match(s, @"-?\d+(\.\d+)?").Value, System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Kapaciteti i kolonave: prerja e analizës në gjithë lartësinë, krahët e stafave që punojnë, N më i vogël i tërmetit, VRd,max, trarët e pjerrët, kolona e shkurtër.</summary>
public class ColumnCapacityTests
{
    static Urim R => MiniFrame.R;

    // ------------------------------------------------------------------ prerja e analizës

    [Fact]
    public void Analysis_shear_sets_the_spacing_in_the_whole_storey_not_only_in_the_critical_zones()
    {
        var p = MiniFrame.Build(); p.El("K5_0").Req = new Requirement { Forces = MiniFrame.Forces(900, 700, 100, 700) };
        var (cs, _) = MiniFrame.Run(p); var c = cs.Of("K5_0");
        // 50×50, 4 krahë: VRd,s = 4·50.3/s·0.9·453·434.8·2.5 ≥ 700 kN → s ≤ 127 mm (Ø8); me hapin 200 të mesit do të ishin 445 kN
        var st = p.El("K5_0").Rebar.Where(x => x.Role == BarRole.Stirrup).ToList();
        double asw(double s, double d) => 4 * Urim.Area(d) / s * 0.9 * 453 * 434.8 * 2.5 / 1000;
        Assert.All(st.Where(x => x.Zone == "mesi" || x.Zone.StartsWith("kritike")), x => Assert.True(asw(x.Spacing, x.Dia) >= 695, $"{x.Zone} Ø{x.Dia}/{x.Spacing}"));
        var l = c.Line("Prerja nga analiza"); Assert.True(l.Ok, l.Value + l.Limit); Assert.Equal(700, MiniFrame.Num(l.Limit.Replace("≥ VEd = ", "")));
        // 2000 kN: mbi VRd,max = 500·408·0.528·20/2 = 1077 kN → duhet i kuq, jo i gjelbër
        var q = MiniFrame.Build(); q.El("K5_0").Req = new Requirement { Forces = MiniFrame.Forces(900, 700, 100, 2000) };
        var f = MiniFrame.Run(q).Checks.Of("K5_0"); Assert.Equal(CheckStatus.Fail, f.Status); Assert.False(f.Line("Prerja nga analiza").Ok);
    }

    [Fact]
    public void Wide_stirrups_in_the_middle_of_the_storey_are_checked_too()
    {
        var p = MiniFrame.Build(); p.El("K5_0").Req = new Requirement { Forces = MiniFrame.Forces(900, 700, 100, 700) };
        MiniFrame.Run(p);
        // hapi i mesit hapet me dorë në 200 mm: 445 kN < 700 kN
        foreach (var x in p.El("K5_0").Rebar.Where(x => x.Zone == "mesi").ToList())
        {
            double len = x.Spacing * (x.Count - 1); int n = (int)Math.Floor(len / 200) + 1; x.Spacing = 200; x.Count = n; x.Dist = new P3(0, 0, 200 * (n - 1));
        }
        var l = Checker.Run(p, R).Of("K5_0").Line("Prerja në mes të katit");
        Assert.False(l.Ok); Assert.InRange(MiniFrame.Num(l.Value.Replace("VRd = ", "")), 380, 460);
    }

    // ------------------------------------------------------------------ krahët e stafave

    [Theory]
    [InlineData(500, 500, 4, 4, 4, 4)]          // stafa e jashtme + një çift në çdo drejtim
    [InlineData(400, 800, 3, 7, 8, 4)]          // sipas h: e jashtmja + çifti (0,1); sipas b: e jashtmja + tre çifte (1,2) (4,5) (2,3)
    [InlineData(400, 400, 3, 3, 3.41, 3.41)]    // rombi: 4 brinjë · cos45° · gjysma e lartësisë = 1.41
    [InlineData(300, 300, 2, 2, 2, 2)]
    public void Only_full_depth_legs_carry_shear(double b, double h, int nx, int ny, double legsB, double legsH)
    {
        var s = Section.Rect(b, h); var sb = SectionDesign.FromGrid(s, new ColumnBars(18, nx, ny), 30, R);
        double lb = ColumnDesign.Legs(sb.Hoops, new P2(1, 0), s), lh = ColumnDesign.Legs(sb.Hoops, new P2(0, 1), s);
        Assert.Equal(legsB, lb, 2); Assert.Equal(legsH, lh, 2);
    }

    [Fact]
    public void Legs_of_round_hollow_and_L_sections()
    {
        P2 x = new(1, 0), y = new(0, 1);
        var round = Section.Circle(500, new P2(0, 0)); Assert.Equal(2, ColumnDesign.Legs(SectionDesign.Design(round, 0, 30, R).Hoops, x, round), 2);
        // L 90×90×30: krahu sipas y ka stafën e vet dhe një çift në mes; stafat e krahut tjetër janë 30 cm të larta dhe s'numërohen
        var l = Section.FromOutline(new P2[] { new(0, 0), new(900, 0), new(900, 300), new(300, 300), new(300, 900), new(0, 900) });
        var sb = SectionDesign.Design(l, 0, 30, R);
        Assert.InRange(ColumnDesign.Legs(sb.Hoops, y, l), 2, 4.01); Assert.InRange(ColumnDesign.Legs(sb.Hoops, x, l), 2, 4.01);
    }
}
