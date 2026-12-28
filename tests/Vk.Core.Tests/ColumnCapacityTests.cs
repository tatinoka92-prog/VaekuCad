using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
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
        var f = MiniFrame.Run(q).Checks.Of("K5_0"); Assert.Equal(Status.Fail, f.Status); Assert.False(f.Line("Prerja nga analiza").Ok);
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

    // ------------------------------------------------------------------ N më i vogël i tërmetit

    static List<(P2 At, double Dia)> Bars(double b, double h, int nx, int ny, int dia) =>
        SectionDesign.FromGrid(Section.Rect(b, h), new ColumnBars(dia, nx, ny), 30, R).Bars.ToList();

    [Fact]
    public void Seismic_tension_lowers_MRc_and_lengthens_the_anchorage()
    {
        var bars = Bars(500, 500, 4, 4, 18); var s = Section.Rect(500, 500); P2 u = new(1, 0);
        var q = new Requirement { NEd = 1400, NEdMin = -350, Forces = MiniFrame.Forces(1400, -350, 50) };
        Assert.Equal(-350, Capacity.NMin(q)); Assert.Equal(1.5, Capacity.TensionAnchorage(q));
        // me dorë: N = −350 kN, As = 3054 mm² → M ≈ 0.5·h·N + As·fyd·z/2 ≈ 210 kNm për kolonë (jo 464 të N = 1400)
        double m = Capacity.MRcMin(s, bars, q, u, R);
        Assert.Equal(Capacity.MRc(s, bars, -350, u, R), m, 6); Assert.InRange(m, 195, 225);
        Assert.True(Capacity.MRc(s, bars, 1400, u, R) > 2 * m);
        // pa kombinime sizmike merren të gjitha; pa forca merret NEdMin i tabelës, 0 = i panjohur
        Assert.Equal(900, Capacity.NMin(new Requirement { NEd = 900 })); Assert.Equal(-40, Capacity.NMin(new Requirement { NEd = 900, NEdMin = -40 })); Assert.Equal(1, Capacity.TensionAnchorage(new Requirement { NEd = 900 }));

        var p = MiniFrame.Build(); p.El("K1_0").Req = new Requirement { Forces = MiniFrame.Forces(1400, -350, 50) };
        var c = MiniFrame.Run(p).Checks.Of("K1_0"); int d = (int)p.El("K1_0").Rebar.Where(x => x.Role == BarRole.Long).Max(x => x.Dia);
        var l = c.Line("Ankorimi në themel"); Assert.Contains("+50%", l.Name); Assert.True(l.Ok, l.Value + l.Limit); Assert.Equal(1.5 * R.Anchorage(d), MiniFrame.Num(l.Limit), 10.0);
        Assert.Equal(-350, p.El("K1_0").Req!.NEdMin);
    }

    // ------------------------------------------------------------------ VEd nga kapaciteti dhe VRd,max

    [Fact]
    public void Capacity_shear_uses_the_largest_moment_over_the_seismic_axial_range()
    {
        var p = MiniFrame.Build(1); foreach (var b in p.Of(Cat.Beam).ToList()) p.Elements.Remove(b);      // pa trarë: f = 1 në të dy nyjet
        var k = p.El("K5_0"); k.Req = new Requirement { NEd = 1800, NEdMin = 200 };
        var s = Columns.Stacks(p, R).First(x => x.Storeys[0].Col == k); var bars = Bars(500, 500, 4, 4, 18); var sec = Section.Rect(500, 500); P2 u = new(1, 0);
        double lcl = (s.Storeys[0].Height - s.Storeys[0].JointDepth) / 1000, v = Capacity.VEd(s, 0, s.Ux, R, _ => bars, null, null);
        double big = new[] { 200, 1800, 0.4 * 250000 * R.Fcd / 1000 }.Where(n => n <= 1800).Max(n => Capacity.MRc(sec, bars, n, u, R));
        Assert.Equal(1.1 * 2 * big / lcl, v, 1); Assert.True(v > 1.3 * 1.1 * 2 * Capacity.MRc(sec, bars, 200, u, R) / lcl);
    }

    [Fact]
    public void Compression_does_not_raise_VRdmax_and_an_L_carries_shear_with_the_parallel_leg()
    {
        var s = Section.Rect(500, 500); var sb = SectionDesign.FromGrid(s, new ColumnBars(18, 4, 4), 30, R); P2 u = new(1, 0);
        double Max(Section sec, IReadOnlyList<Hoop> h, double n) => Capacity.ShearResistance(sec, h, 12, 10, 18, n, 1e6, u, 30, R).VRd;
        // αcw = 1: VRd,max = 500 · 0.9·(500 − 30 − 12 − 9) · 0.6·(1 − 30/250) · 20 / 2 = 1067 kN edhe me N = 2500 kN
        Assert.Equal(1067, Max(s, sb.Hoops, 0), 5.0); Assert.Equal(Max(s, sb.Hoops, 0), Max(s, sb.Hoops, 2500), 3);
        // L 90×90×30: bw = 300 (jo A/h = 500) → 300 · 0.9·849 · 0.528 · 20 / 2 = 1210 kN
        var l = Section.FromOutline(new P2[] { new(0, 0), new(900, 0), new(900, 300), new(300, 300), new(300, 900), new(0, 900) });
        Assert.Equal(1210, Max(l, SectionDesign.Design(l, 0, 30, R).Hoops, 1500), 15.0);
    }

    // ------------------------------------------------------------------ trarët e pjerrët ndaj kolonës

    [Fact]
    public void Beams_turned_45_degrees_to_the_column_are_still_checked()
    {
        // kolona 30×30 me trarë 45° larg boshteve të saj: më parë kaluan pa asnjë rresht
        var p = MiniFrame.Build(2, rot: 45, cb: 300, ch: 300);
        foreach (var b in p.Of(Cat.Beam)) b.Req = new Requirement { AsTop = new double[] { 1500, 300, 1500 }, AsBot = new double[] { 750, 750, 750 } };
        var c = MiniFrame.Run(p).Checks.Of("K5_0"); var l = c.Line("Kolonë e fortë"); Assert.Contains("45°", l.Name); Assert.False(l.Ok);
        // trarët 20° larg: numërohen te boshti i kolonës, pa drejtim të ri
        var s = Columns.Stacks(MiniFrame.Build(2, rot: 20), R)[0]; var side = new Capacity.BeamSide(new Element(), new P2(1, 0).Rot(20 * Math.PI / 180), 100, 50, false);
        Assert.Equal(2, Capacity.Dirs(s, new[] { side }).Count); Assert.Equal(3, Capacity.Dirs(s, new[] { side with { W = new P2(1, 0).Rot(50 * Math.PI / 180) } }).Count);
    }

    // ------------------------------------------------------------------ kolona e shkurtër te sheshpushimi

    [Fact]
    public void Landing_beam_at_mid_height_makes_a_short_column()
    {
        var p = MiniFrame.Build(); p.Elements.Add(MiniFrame.Beam("TS", 0, 0, 6000, 0, 0, 300, 400, 1500));    // maja në +1.50 m
        var (cs, log) = MiniFrame.Run(p); var st = Columns.Stacks(p, R).First(s => s.Storeys[0].Col.Id == "K1_0").Storeys[0];
        // pjesët e lira: 0 … 1.10 m dhe 1.50 … 2.50 m → lcl/hc = 2.2 dhe 2.0 < 3
        Assert.Equal(new[] { (0.0, 1100.0), (1500.0, 2500.0) }, st.Clear()); Assert.True(st.Short); Assert.Contains(log, x => x.Contains("kolonë e shkurtër"));
        var c = cs.Of("K1_0"); var z = p.El("K1_0").Rebar.Where(x => x.Role == BarRole.Stirrup && x.Zone != "nyja").ToList();
        Assert.All(z, x => Assert.True(x.Spacing <= 175, $"{x.Zone} {x.Spacing}")); Assert.DoesNotContain(z, x => x.Zone == "mesi");
        Assert.Contains("e shkurtër", c.Line("Hapi i stafave në zonën kritike").Name); Assert.Contains("lcl", c.Line("Prerja nga kapaciteti").Name); Assert.Equal(Status.Ok, c.Status);
        // në drejtimin tërthor trau s'e ndan kolonën: një pjesë e vetme 2.50 m; pa tra mes kateve asgjë nuk ndryshon
        Assert.Single(st.Clear(new P2(0, 1))); Assert.False(Columns.Stacks(MiniFrame.Build(), R)[0].Storeys[0].Short);
    }

    // ------------------------------------------------------------------ maja e lirë

    [Fact]
    public void Column_with_a_really_free_top_is_a_cantilever()
    {
        static VkProject Lone(params Element[] more)
        {
            var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; p.Levels.Add(new Level { Name = "L0", Elev = 0 }); p.Levels.Add(new Level { Name = "L1", Elev = 6000 });
            var k = MiniFrame.Col("K1", 0, 0, 0, 400, 400); k.P2 = new P3(0, 0, 6000);
            k.Req = new Requirement { Forces = new() { new() { Combo = "U1", End = "I", N = 900, Mb = 120 }, new() { Combo = "U1", End = "J", N = 900 } } };
            p.Elements.Add(k); p.Elements.AddRange(more); return p;
        }
        static (bool Free, ColumnAnalysisResult An) Of(VkProject p)
        {
            var st = Columns.Stacks(p, R).First(s => s.Storeys[0].Col.Id == "K1_0").Storeys[0]; return (st.Free, ColumnAnalysis.Ensure(st, R, 30)!);
        }
        static Element Tie(double z) => new() { Id = "T1", Mark = "T1", Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(0, 0, z), P2 = new P3(6000, 0, z) };
        var (free, an) = Of(Lone()); Assert.True(free); Assert.Equal(12000, an.L0, 1); Assert.Equal(12000 / (400 / Math.Sqrt(12)), an.LambdaB, 1);      // λ = 104
        var held = Of(Lone(Tie(6000))); Assert.False(held.Free); Assert.Equal(5500, held.An.L0, 1); Assert.True(an.AsStrength > 5 * Math.Max(held.An.AsStrength, 300), $"{an.AsStrength:0} / {held.An.AsStrength:0}");
        // trau 50 cm më poshtë, soleta mbi të dhe kolona që vazhdon si element tjetër 20 cm mënjanë: nuk është e lirë
        Assert.False(Of(Lone(Tie(5500))).Free);
        Assert.False(Of(Lone(new Element { Id = "S1", Cat = Cat.Slab, B = 200, Outline = new() { new(-200, -200, 6000), new(5000, -200, 6000), new(5000, 5000, 6000), new(-200, 5000, 6000) } })).Free);
        var up = MiniFrame.Col("K2", 260, 0, 2, 400, 400); Assert.False(Of(Lone(up)).Free);
        // trau larg (3 m) nuk e mban
        Assert.True(Of(Lone(new Element { Id = "T9", Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(0, 3000, 6000), P2 = new P3(6000, 3000, 6000) })).Free);
        Assert.Contains("konsol", MiniFrame.Run(Lone()).Checks.Of("K1_0").Line("Hollësia").Name);
    }

    /// <summary>Kolona e katit të fundit në tërheqje nga tërmeti, nyja vetëm 25 cm: kthimi në majë zgjatet derisa mjafton, por kurrë jashtë betonit.</summary>
    [Fact]
    public void The_bend_at_the_roof_grows_when_the_joint_is_shallow()
    {
        static (VkProject P, ElementCheck C, List<RebarSet> Bars) Of(string id, double min)
        {
            var p = MiniFrame.Build(); foreach (var b in p.Of(Cat.Beam)) { b.B = 600; b.H = 250; } p.El(id).Req = new Requirement { NEd = 300, NEdMin = min };
            var run = MiniFrame.Run(p); return (p, run.Checks.Of(id), p.El(id).Rebar.Where(x => x.Dia >= 14 && x.Curve.Count > 1 && Math.Abs(x.Curve[^1].Z - x.Curve[^2].Z) < 1).ToList());
        }
        var calm = Of("K5_1", 200); var pulled = Of("K5_1", -40); Assert.NotEmpty(pulled.Bars); double Hook(List<RebarSet> l) => l.Max(x => (x.Curve[^1] - x.Curve[^2]).Len);
        Assert.True(calm.C.Line("Ankorimi në majë").Ok); var line = pulled.C.Line("Ankorimi në majë"); Assert.Contains("+50%", line.Name); Assert.True(line.Ok, line.Value + " " + line.Limit); Assert.True(Hook(pulled.Bars) > Hook(calm.Bars) + 100);
        foreach (var (p, _, bars) in new[] { pulled, Of("K1_1", -40), Of("K4_1", -40) })
            foreach (var x in bars)
                for (int i = 0; i < x.Count; i++)
                {
                    var q = x.Curve[^1].XY + (x.Count > 1 ? x.Dist.XY * ((double)i / (x.Count - 1)) : default); Assert.Equal(0, x.Length % 50, 3);
                    Assert.True(p.Elements.Any(e => e.P2.Z > 5900 && Geo.Inside(PlanEl.Outline(e), q)), $"{x.Id}: skaji ({q.X:0}, {q.Y:0}) jashtë betonit");
                }
    }

    // ------------------------------------------------------------------ kolona çelik–beton

    [Fact]
    public void Composite_column_is_checked_for_bending_with_axial_force()
    {
        static ElementCheck Of(double n, double mb, double mh)
        {
            var p = MiniFrame.Build(); foreach (var e in p.Elements.Where(e => e.Mark == "K5")) e.Profile = new Profile { Kind = ShapeKind.Rect, Outline = new() { new(-250, -250), new(250, -250), new(250, 250), new(-250, 250) }, Steel = "HEB300", SteelGrade = "S355" };
            p.El("K5_0").Req = new Requirement { NEd = n, Forces = new() { new() { Combo = "U1", End = "I", N = n, Mb = mb, Mh = mh }, new() { Combo = "U1", End = "J", N = n } } }; return MiniFrame.Run(p).Checks.Of("K5_0");
        }
        // 50×50 + HEB300 S355, N = 1500: Mpl,N ≈ 1092 dhe 781 kNm sipas dy boshteve; k ≈ 1.01, e0 = l/150
        var ok = Of(1500, 300, 200); var ls = ok.Lines.Where(l => l.Name.StartsWith("MEd ≤ αM")).ToList(); Assert.Equal(2, ls.Count); Assert.All(ls, l => Assert.True(l.Ok, l.Value + l.Limit)); Assert.True(ok.Line("Përkulja në dy drejtime").Ok);
        var rd = ls.Select(l => MiniFrame.Num(l.Limit[(l.Limit.IndexOf('·') + 1)..])).OrderBy(v => v).ToArray(); Assert.InRange(rd[0], 740, 830); Assert.InRange(rd[1], 1040, 1150);
        // Npl,Rd = 9 MN: forca vetëm kalon, momenti 1500 kNm jo
        var bad = Of(1500, 1500, 0); Assert.Equal(Status.Fail, bad.Status); Assert.True(bad.Line("NEd ≤ Npl").Ok); Assert.Contains(bad.Lines, l => l.Name.StartsWith("MEd ≤ αM") && !l.Ok);
        // 600 + 500: secili drejtim vetë kalon, bashkë jo (1.2 > 1)
        var both = Of(1500, 620, 620); Assert.False(both.Line("Përkulja në dy drejtime").Ok);
        Assert.Equal(0.8, CompositeBending.AlphaM("S460")); Assert.Equal(0.9, CompositeBending.AlphaM("S355"));
    }
}
