using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

public class RulesTests
{
    static readonly Urim R = Urim.Default;

    [Fact]
    public void ChooseBars_RespectsMinRatioSpacingAndAllowedDiameters()
    {
        var b = ColumnDesign.ChooseBars(400, 600, 2200, 30, R);
        Assert.Contains(b.Dia, R.ColumnDia);
        Assert.True(b.As >= Math.Max(2200, 0.01 * 400 * 600));
        double sx = (400 - 2 * 30 - 2 * 8 - b.Dia) / (double)(b.Nx - 1);
        double sy = (600 - 2 * 30 - 2 * 8 - b.Dia) / (double)(b.Ny - 1);
        Assert.True(sx <= 200 && sy <= 200);
    }

    [Fact]
    public void ChooseBars_LargeRequirementPicksMoreSteel()
    {
        var small = ColumnDesign.ChooseBars(400, 600, 2000, 30, R);
        var big = ColumnDesign.ChooseBars(400, 600, 5000, 30, R);
        Assert.True(big.As >= 5000);
        Assert.True(big.As > small.As);
    }

    [Theory]
    [InlineData("C30/37", 20, 1100)]   // lb,rqd = 725 → 1.5·lb = 1087
    [InlineData("C30/37", 18, 1000)]   // 1.5·652 = 978
    [InlineData("C25/30", 20, 1250)]   // fbd = 2.7 → 1.5·805 = 1208
    public void Lap_Ec2Alpha6(string concrete, int d, double expected) =>
        Assert.Equal(expected, new Urim { Concrete = concrete }.Lap(d));

    [Fact]
    public void Lap_FixedFactorOverride() => Assert.Equal(1000, new Urim { LapFactor = 50 }.Lap(20));

    [Fact]
    public void Ec8_CriticalZonesAndSpacing()
    {
        Assert.Equal(600, Eurocode.Lcr(600, 2700, Ductility.DCM));          // max(hc, lcl/6, 450)
        Assert.Equal(900, Eurocode.Lcr(600, 2700, Ductility.DCH));          // 1.5hc
        Assert.True(Eurocode.AllCritical(600, 1500));                       // lcl/hc < 3
        Assert.Equal(144, Eurocode.CritSpacing(332, 18, Ductility.DCM));    // 8dbL
        Assert.Equal(108, Eurocode.CritSpacing(332, 18, Ductility.DCH));    // 6dbL
        Assert.Equal(80, Eurocode.CritSpacing(248, 20, Ductility.DCH, 8));  // b0/3, b0 deri te faqja e brendshme e stafës (EC8 5.32)
        // EC8 5.34: trau më i gjerë se kolona → bj = min(bw; bc + 0.5hc)
        var rj = new Urim { Concrete = "C30/37", Steel = "B500C" };
        double Vr(double bw) => Capacity.JointShear(1000, true, 0, 400, 200, bw, 150, rj).VRd;
        Assert.Equal(500.0 / 380, Vr(600) / Vr(280), 3);                    // bj = min(600; 400 + 100) dhe min(400; 280 + 100)
        // EC8 5.5.3.4.5(15): rrjeta e murit DCH ≤ min(250; 25Ø)
        Assert.Equal(200, WallDesign.BodyMax(300, Ductility.DCH, 8)); Assert.Equal(250, WallDesign.BodyMax(300, Ductility.DCH, 12)); Assert.Equal(400, WallDesign.BodyMax(300, Ductility.DCM, 8));
        var z = ColumnDesign.Stirrups(400, 600, 2500, 30, 18, R);
        Assert.Equal(600, z.Lcr);
        Assert.Equal(125, z.SCrit);
        Assert.True(z.SNormal <= 200);
    }

    [Fact]
    public void ChooseBars_AtLeastThreePerFace()
    {
        foreach (var (b, h) in new[] { (300.0, 300.0), (400.0, 400.0), (400.0, 600.0), (500.0, 800.0) })
        {
            var c = ColumnDesign.ChooseBars(b, h, 0, 30, R);
            Assert.True(c.Nx >= 3 && c.Ny >= 3, $"{b}x{h}: {c}");
        }
        var dch = ColumnDesign.ChooseBars(500, 800, 0, 30, new Urim { Class = Ductility.DCH });
        double sy = (800 - 60 - 16 - dch.Dia) / (double)(dch.Ny - 1);
        Assert.True(sy <= 150);
    }

    [Fact]
    public void ChooseBars_FallsBackToLargerDiameters()
    {
        var r = new Urim { ColumnDia = new[] { 18 } };          // vetëm Ø18 nuk mjafton për 9000 mm²
        var c = ColumnDesign.ChooseBars(400, 400, 9000, 30, r);
        Assert.True(c.As >= 9000, c.ToString());
        Assert.Contains(c.Dia, r.ColumnDiaExtra);
    }

    [Theory]
    [InlineData(3, "0-1")]
    [InlineData(4, "1-2")]
    [InlineData(5, "1-2 2-3")]
    [InlineData(6, "1-2 3-4")]
    public void InnerHoopPairs(int n, string expected) =>
        Assert.Equal(expected, string.Join(" ", ColumnDesign.Pairs(n).Select(p => $"{p.I}-{p.J}")));

    [Theory]
    [InlineData(400, 400, 3, 3)]
    [InlineData(400, 600, 3, 4)]
    [InlineData(500, 800, 4, 5)]
    public void Hoops_RestrainEveryBar(double b, double h, int nx, int ny)
    {
        var bars = new ColumnBars(20, nx, ny);
        var hoops = ColumnDesign.Hoops(b, h, bars, 30, R);
        double ax = b / 2 - 30 - 8 - 10, ay = h / 2 - 30 - 8 - 10;
        var pts = new List<P2>();
        for (int i = 0; i < nx; i++) { double u = -ax + i * 2 * ax / (nx - 1); pts.Add(new(u, -ay)); pts.Add(new(u, ay)); }
        for (int j = 1; j < ny - 1; j++) { double v = -ay + j * 2 * ay / (ny - 1); pts.Add(new(-ax, v)); pts.Add(new(ax, v)); }
        // çdo shufër është në qoshe të një stafe (qosja larg ≤ (Ø+Østafë)·√2 nga qendra e shufrës)
        foreach (var q in pts)
            Assert.True(hoops.Any(hp => hp.Corners.Any(c => (c - q).Len <= 14 * Math.Sqrt(2) + 1)), $"shufra {q} e pambajtur");
        Assert.True(ColumnDesign.OmegaWd(hoops, 8, 100, R) >= 0.08);
    }

    /// <summary>EC8 5.4.3.2.2(8): μφ, εsy,d dhe kërkesa α·ωwd; α për drejtkëndësh dhe rreth.</summary>
    [Fact]
    public void Ec8_FullConfinement()
    {
        Assert.Equal(6.8, Eurocode.MuPhi(3.9, 0, 0.5), 3);                      // 2q0 − 1
        Assert.Equal(1 + 2 * 2.9 * 0.5 / 0.4, Eurocode.MuPhi(3.9, 0.4, 0.5), 3);
        Assert.Equal(0.002174, Eurocode.EpsSyd(500), 6);
        Assert.Equal(0.65, Eurocode.NuMax(Ductility.DCM));
        Assert.Equal(1.5 * 6.8, new Urim { Steel = "B500B" }.MuPhi, 3);         // EC8 5.2.3.4(4)
        // 40x40, cover 30, Ø8: b0 = h0 = 332; 8 shufra të mbajtura → bi = 166
        var sec = Section.Of(new Element { B = 400, H = 400 });
        var held = new List<P2>();
        foreach (var (x, y) in new[] { (-166.0, -166.0), (0, -166), (166, -166), (166, 0), (166, 166), (0, 166), (-166, 166), (-166, 0) }) held.Add(new P2(x, y));
        var (an, asf) = Confinement.Alpha(sec, held.OrderBy(sec.PerimeterParam).ToList(), 100, 30, 8);
        Assert.Equal(1 - 8 * 166.0 * 166 / (6 * 332.0 * 332), an, 2);
        Assert.Equal((1 - 100 / 664.0) * (1 - 100 / 664.0), asf, 3);
        var c = Section.Of(new Element { Profile = new Profile { Kind = ShapeKind.Circle, D = 600 } });
        Assert.Equal(1, Confinement.Alpha(c, new List<P2>(), 100, 30, 8).An);
        Assert.Equal(Math.Pow(1 - 100 / (2 * 532.0), 2), Confinement.Alpha(c, new List<P2>(), 100, 30, 8).As, 3);
        // νd = N/(Ac·fcd): 1000 kN në 40x40 C30 → 0.3125
        Assert.Equal(0.3125, Confinement.Nu(1000, 160000, new Urim { Concrete = "C30/37" }), 4);
    }

    /// <summary>MRc me diagramën parabolë–drejtkëndësh: prerje vetëm me hekur të tërhequr = As·fyd·(d − 99/238·x), x = As·fyd/(17/21·b·fcd).</summary>
    [Fact]
    public void Capacity_MRcMatchesHandCalculation()
    {
        var r = new Urim { Concrete = "C30/37", Steel = "B500C" };
        var sec = Section.Of(new Element { B = 300, H = 500 });
        var bars = new List<(P2, double)> { (new P2(-100, -200), 20), (new P2(100, -200), 20) };
        double asb = 2 * Urim.Area(20), x = asb * r.Fyd / (17.0 / 21 * 300 * r.Fcd);
        double hand = asb * r.Fyd * (450 - 99.0 / 238 * x) / 1e6;
        Assert.Equal(hand, Capacity.MRc(sec, bars, 0, new P2(0, 1), r), 1);
        // simetrike: e njëjta në të dy kahet; me shtypje N rritet (nën pikën e balancës)
        var sym = new List<(P2, double)> { (new P2(-100, -200), 20), (new P2(100, -200), 20), (new P2(-100, 200), 20), (new P2(100, 200), 20) };
        Assert.Equal(Capacity.MRc(sec, sym, 0, new P2(0, 1), r), Capacity.MRc(sec, sym, 0, new P2(0, -1), r), 1);
        Assert.True(Capacity.MRc(sec, sym, 800, new P2(0, 1), r) > Capacity.MRc(sec, sym, 0, new P2(0, 1), r));
        Assert.Equal(0, Capacity.MRc(sec, sym, 5000, new P2(0, 1), r));   // përtej kapacitetit aksial
    }

    /// <summary>Trarë të fortë: pluginu shton hekur te kolonat që ΣMRc ≥ 1.3·ΣMRb; prerja nga kapaciteti kalon.</summary>
    [Fact]
    public void Capacity_StrongColumnWeakBeam()
    {
        var p = Demo.Build();
        foreach (var e in p.Of(Cat.Beam))
        {
            e.H = 600;
            e.Req = new Requirement { AsTop = new double[] { 1600, 500, 1600 }, AsBot = new double[] { 800, 1200, 800 } };
        }
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        Assert.Contains(log, l => l.Contains("ΣMRc ≥ 1.3·ΣMRb"));
        var cols = Checker.Run(p, R).Where(c => c.Cat == Cat.Column).ToList();
        var scwb = cols.SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Kolonë e fortë")).ToList();
        Assert.NotEmpty(scwb);
        Assert.All(scwb, l => Assert.True(l.Ok, l.Name + " " + l.Value + " " + l.Limit));
        Assert.All(cols.SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Prerja nga kapaciteti")), l => Assert.True(l.Ok, l.Value + " " + l.Limit));
        Assert.All(cols, c => Assert.True(c.Status == Status.Ok, $"{c.Where} {c.Level}: {c.Need}"));
    }

    /// <summary>DCH: Ø stafe ≥ 0.4·dbL, lcr ×1.5 në dy katet e poshtme, nyjet (Vjhd, Ash) – gjithçka kalon.</summary>
    [Fact]
    public void Dch_ColumnsAndJointsPass()
    {
        var r = new Urim { Class = Ductility.DCH };
        var p = Demo.Build();
        Pipeline.Detail(p, r, new List<string>());
        var cols = Checker.Run(p, r).Where(c => c.Cat == Cat.Column).ToList();
        Assert.All(cols, c => Assert.True(c.Status == Status.Ok, $"{c.Where} {c.Level}: {c.Need}"));
        var lines = cols.SelectMany(c => c.Lines).ToList();
        Assert.Contains(lines, l => l.Name.StartsWith("Prerja e nyjes"));
        Assert.Contains(lines, l => l.Name.StartsWith("Ash në nyjen"));
        foreach (var s in Columns.Stacks(p, r.For(p.Info)))
            foreach (var x in s.Storeys.SelectMany(t => t.Stirrups)) Assert.True(x.Dia >= 8);
    }

    /// <summary>EC8 5.4.3.3(2): trarë 45 cm nga katër anët → hapi në nyje dyfishohet (≤ 150 mm) dhe kontrolli e pranon.</summary>
    [Fact]
    public void Joint_FourSidedRelief()
    {
        var p = Demo.Build();
        foreach (var e in p.Of(Cat.Beam)) e.B = 450;
        Pipeline.Detail(p, R, new List<string>());
        var r = R.For(p.Info);
        var s = Columns.Stacks(p, r).First(k => k.Where == "B/2");
        Assert.True(Capacity.FourSided(p, s, s.Storeys[0]));
        Assert.False(Capacity.FourSided(p, Columns.Stacks(p, r).First(k => k.Where == "A/1"), s.Storeys[0]));
        var c = Checker.Run(p, R).Single(x => x.Cat == Cat.Column && x.Where == "B/2" && x.Level == s.Storeys[0].BaseName);
        Assert.Contains(c.Lines, l => l.Name.Contains("trarë nga 4 anët") && l.Ok);
        // stafat brenda nyjes kanë hap më të madh se në zonën kritike poshtë saj
        var st = s.Storeys[0];
        var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, x.Count).Select(k => x.Curve.Min(q => q.Z) + x.Offset(k).Z)).Distinct().OrderBy(z => z).ToList();
        double inJoint = zs.Zip(zs.Skip(1)).Where(g => g.First >= st.Z1 - st.JointDepth).Select(g => g.Second - g.First).DefaultIfEmpty(0).Max();
        double below = zs.Zip(zs.Skip(1)).Where(g => g.Second < st.Z1 - st.JointDepth && g.First > st.Z1 - st.JointDepth - 400).Select(g => g.Second - g.First).DefaultIfEmpty(0).Max();
        Assert.True(inJoint > below && inJoint <= 150, $"nyja {inJoint}, poshtë {below}");
    }

    [Fact]
    public void UnitWeight() => Assert.Equal(0.395, Urim.KgPerM(8), 3);

    [Fact]
    public void Detailer_ColumnsFollowUrimRules()
    {
        // mënyra kat për kat (kthesë 1:6 + mbivendosje mbi soletë); Objekti D ka testin e vet më poshtë
        var p = Demo.Build();
        var log = new List<string>();
        var r0 = R.WithStirrup(R.StirrupDia);
        r0.ColumnVertStagger = false;
        Pipeline.Detail(p, r0, log);
        var r = r0.For(p.Info);
        var stacks = Columns.Stacks(p, r);
        Assert.Equal(12, stacks.Count);
        foreach (var s in stacks)
        {
            for (int i = 0; i < s.Storeys.Count; i++)
            {
                var st = s.Storeys[i];
                Assert.NotEmpty(st.Long);
                Assert.NotEmpty(st.Stirrups);
                foreach (var x in st.Long)
                {
                    Assert.Contains((int)x.Dia, r.ColumnDia.Concat(r.ColumnDiaExtra));
                    Assert.True(x.BarLength <= r.MaxBarLength, $"shufër {x.BarLength} > 12 m");
                    double top = x.Curve.Max(q => q.Z), bot = x.Curve.Min(q => q.Z);
                    // gjatësi me numra fiks: shumëfish i 5 cm (420, 425…)
                    Assert.Equal(0, x.BarLength % r.LengthStep, 3);
                    Assert.Equal(x.BarLength, x.CurveLength, 0);
                    if (x.Comment.EndsWith("ankera")) continue;                                // ankerat e shufrave shtesë të katit sipër
                    if (i < s.Storeys.Count - 1)                                                // mbivendosje EC2 mbi soletë (+ < 5 cm nga rrumbullakimi)
                    {
                        double need = st.Z1 + r.Lap(Math.Max(x.Dia, s.Storeys[i + 1].Long.Max(y => y.Dia)));
                        Assert.InRange(top, need - 0.5, need + r.LengthStep);
                    }
                    else Assert.True(top <= st.Z1);                                            // kati i fundit: mbyllet poshtë majës
                    if (i == 0) Assert.True(bot < s.FoundTop);                                 // fillon në themel
                }
                foreach (var x in st.Stirrups)
                {
                    Assert.Equal("stafe", x.Shape);                                            // vetëm stafa të mbyllura
                    Assert.Equal(x.Curve[0], x.Curve[^1]);
                    Assert.Contains((int)x.Dia, new[] { R.StirrupDia, 10 });                    // Ø10 kur ngujimi e kërkon
                }
                // stafat: asnjë boshllëk më i madh se hapi normal
                var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, x.Count).Select(k => x.Curve[0].Z + x.Offset(k).Z))
                                    .Distinct().OrderBy(z => z).ToList();
                for (int k = 1; k < zs.Count; k++) Assert.True(zs[k] - zs[k - 1] <= R.StirrupNormalMax + 1, $"boshllëk {zs[k] - zs[k - 1]}");
            }
        }
    }

    /// <summary>
    /// Opsioni i Objektit D (K-08, <see cref="Urim.ColumnVertStagger"/> = true): vertikalet në dy grupe ○ ◐ që alternojnë rreth perimetrit, copa të gjata (≤ 12 m, me numra fiks)
    /// nëpër katet ku vija vazhdon drejt; mbivendosja l0 në mes të katit, grupet në kate të ndryshme – në asnjë prerje nuk
    /// mbivendosen të gjitha shufrat. Copa e parë fillon në themel; çdo prerje ka të gjitha shufrat; stafat e dendura në
    /// mbivendosje (EC8 5.6.3(3)c) dhe kontrolli i kalon.
    /// </summary>
    [Fact]
    public void Detailer_ColumnsStaggerLikeObjektiD()
    {
        var p = Demo.Build();
        var log = new List<string>();
        var r0 = R.WithStirrup(R.StirrupDia);
        r0.ColumnVertStagger = true;                        // opsioni; Urimi përdor shufra kat për kat
        Pipeline.Detail(p, r0, log);
        var r = r0.For(p.Info);
        var checks = Checker.Run(p, r);
        foreach (var s in Columns.Stacks(p, r))
        {
            var pieces = s.Storeys.SelectMany(t => t.Long).Where(x => x.Group > 0).ToList();
            Assert.NotEmpty(pieces);
            Assert.Equal(new[] { 1, 2 }, pieces.Select(x => x.Group).Distinct().OrderBy(g => g));
            foreach (var x in pieces)
            {
                Assert.True(x.BarLength <= r.MaxBarLength, $"{s.Where}: copë {x.BarLength} > 12 m");
                Assert.Equal(0, x.BarLength % r.LengthStep, 3);
                Assert.Contains(x.Shape, new[] { "drejt", "L", "U", "kthese" });
            }
            // copat që fillojnë në themel kanë këmbë
            Assert.Contains(pieces, x => x.Curve.Min(q => q.Z) < s.FoundTop && x.Shape is "L" or "U");
            int n0 = Columns.BarsAt(s, s.Storeys[0], Columns.CutZ(s.Storeys[0], r)).Count;
            for (int i = 0; i < s.Storeys.Count; i++)
            {
                var st = s.Storeys[i];
                // të gjitha shufrat në prerje (një herë secila, edhe kur kalojnë katin)
                var at = Columns.BarsAt(s, st, Columns.CutZ(st, r));
                Assert.True(at.Count >= 4, $"{s.Where} {st.BaseName}: {at.Count} shufra");
                Assert.Equal(at.Count, at.Select(b => (Math.Round(b.At.X), Math.Round(b.At.Y))).Distinct().Count());
                foreach (var m in Columns.MidLaps(s, i))
                {
                    Assert.True(m.Z1 - m.Z0 >= r.Lap(m.DbL) - 1, $"{s.Where} {st.BaseName}: mbivendosja {m.Z1 - m.Z0:0} < l0");
                    Assert.True(m.Z0 > st.Z0 + 300 && m.Z1 < st.Z1 - st.JointDepth, $"{s.Where} {st.BaseName}: mbivendosja jo në mes të katit");
                    // vetëm një grup mbivendoset në këtë zonë: copat që fillojnë aty janë të një grupi dhe ≤ gjysma e shufrave
                    var starting = pieces.Where(x => Math.Abs(x.Curve.Min(q => q.Z) - m.Z0) < 2).ToList();
                    Assert.Single(starting.Select(x => x.Group).Distinct());
                    Assert.True(starting.Sum(x => x.Count) <= (at.Count + 1) / 2, $"{s.Where} {st.BaseName}: mbivendosen {starting.Sum(x => x.Count)} nga {at.Count}");
                    // stafat në mbivendosje: s ≤ min(h/4, 100)
                    double lim = Math.Min(st.Sec.MinDim / 4, 100);
                    var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, x.Count).Select(k => x.Curve.Min(q => q.Z) + x.Offset(k).Z))
                                        .Distinct().OrderBy(z => z).ToList();
                    for (int k = 1; k < zs.Count; k++)
                        if ((zs[k] + zs[k - 1]) / 2 > m.Z0 && (zs[k] + zs[k - 1]) / 2 < m.Z1)
                            Assert.True(zs[k] - zs[k - 1] <= lim + 1, $"{s.Where} {st.BaseName}: hapi {zs[k] - zs[k - 1]:0} > {lim:0} në mbivendosje");
                    var c = checks.Single(x => x.Cat == Cat.Column && x.Where == s.Where && x.Level == st.BaseName);
                    Assert.Contains(c.Lines, l => l.Name.StartsWith("Mbivendosja e copave në mes të katit") && l.Ok);
                    Assert.Contains(c.Lines, l => l.Name.StartsWith("Hapi i stafave në mbivendosjen e copave") && l.Ok);
                }
            }
            Assert.True(n0 >= 4);
            Assert.Contains(Enumerable.Range(0, s.Storeys.Count), i => Columns.MidLaps(s, i).Count > 0);
        }
        Assert.All(checks.Where(c => c.Cat == Cat.Column), c => Assert.Equal(Status.Ok, c.Status));
    }

    [Fact]
    public void IdenticalColumnsShareAMark()
    {
        // RK-28: ato ku trarët kërkojnë pak më shumë hekur marrin armimin e përbashkët me kolonat e mesit
        var one = Demo.Build(); Pipeline.Detail(one, R, new List<string>()); Assert.Equal(new[] { 6, 6 }, Columns.Group(Columns.Stacks(one, R)).Select(g => g.Count));
        var p = Demo.Build();
        Pipeline.Detail(p, new Urim { ColumnAlike = 0 }, new List<string>());
        var groups = Columns.Group(Columns.Stacks(p, R));
        Assert.Equal(12, groups.Sum(g => g.Count));
        // anësoret, të mesit dhe ato ku hekuri i trarëve kërkon më shumë hekur te KATI 5 (ΣMRc ≥ 1.3·ΣMRb)
        Assert.Equal(3, groups.Count);
        Assert.Equal(new[] { "K1", "K2", "K3" }, groups.Select(g => g.Mark).OrderBy(m => m));
        // kolonat e një grupi kanë të njëjtin armim në çdo kat
        foreach (var g in groups)
            foreach (var st in g.Rep.Storeys.Select((x, i) => (x, i)))
                Assert.All(g.Members, o => Assert.Equal(st.x.Long.Sum(b => b.Count), o.Storeys[st.i].Long.Sum(b => b.Count)));
        // pozicionet: gjatësoret para stafave
        foreach (var g in groups)
        {
            var firstStirrup = g.Positions.First(x => x.Role == BarRole.Stirrup).Nr;
            Assert.All(g.Positions.Where(x => x.Role == BarRole.Long), x => Assert.True(x.Nr < firstStirrup));
        }
    }
}
