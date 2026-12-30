using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Muret nga forcat e MIDAS-it: marrja te pllakat, N, M dhe V të çdo prerjeje, hekuri që zgjidhet prej tyre dhe çfarë thotë kontrolli.</summary>
public class WallForceTests
{
    // ================================================================= ndërtesa dhe forcat

    static readonly double[] Lv = { 0, 3000, 6000, 9000, 12000 };
    static List<P3> Rect(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
    /// <summary>Dy mure sipas X dhe dy sipas Y (4 m, 25 cm) në katër kate, me katër kolona te qoshet; te muri M1 mund të ketë derë.</summary>
    internal static VkProject Tower(double t = 250, (double Offset, double Width)? door = null)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } }; for (int i = 0; i < Lv.Length; i++) p.Levels.Add(new Level { Name = $"KATI {i}", Elev = Lv[i] });
        for (int k = 0; k + 1 < Lv.Length; k++)
        {
            Element Wall(string id, double ax, double ay, double bx, double by) { var e = new Element { Id = $"{id}-{k}", Mark = id, Cat = Cat.Wall, Type = "MUR", B = t, H = 3000, P1 = new P3(ax, ay, Lv[k]), P2 = new P3(bx, by, Lv[k]), BaseLevel = $"KATI {k}", TopLevel = $"KATI {k + 1}" }; p.Elements.Add(e); return e; }
            var m = Wall("M1", 4000, 0, 8000, 0); if (door is { } d) m.Openings.Add(new Opening { Offset = d.Offset, Width = d.Width, Sill = 0, Head = 2200 }); Wall("M2", 4000, 12000, 8000, 12000); Wall("M3", 0, 4000, 0, 8000); Wall("M4", 12000, 4000, 12000, 8000);
            foreach (var (x, y) in new[] { (0.0, 0.0), (12000, 0), (12000, 12000), (0, 12000), (6000, 6000) }) p.Elements.Add(new Element { Id = $"K{x / 1000:0}{y / 1000:0}-{k}", Mark = $"K{x / 1000:0}{y / 1000:0}", Cat = Cat.Column, Type = "K50x50", B = 500, H = 500, P1 = new P3(x, y, Lv[k]), P2 = new P3(x, y, Lv[k + 1]), BaseLevel = $"KATI {k}", TopLevel = $"KATI {k + 1}" });
            p.Elements.Add(new Element { Id = $"S{k}", Mark = $"S{k}", Cat = Cat.Slab, Type = "S25", B = 250, BaseLevel = $"KATI {k + 1}", Outline = Rect(Lv[k + 1], -200, -200, 12200, 12200) });
        }
        return p;
    }

    /// <summary>Forcat e një muri si trau i ngulur poshtë: çdo rast ka një ose dy forma lëkundjeje të pavarura; lart mbetet një e katërta.</summary>
    internal sealed class Field
    {
        public double Quake = 1, Out = 0, Shear = 1; readonly StructModel _m; public Field(StructModel m) => _m = m;
        /// <summary>N (shtypja +), M, V dhe momenti jashtë rrafshit në kuotën z, për çdo formë.</summary>
        public (double N, double M, double V, double O)[] At(string c, double z)
        {
            double k = 1 - 0.75 * z / 12000;
            (double, double, double, double)[] F(params (double, double, double, double)[] l) => l; return c switch
            {
                "G1" => F((900 * k, 40, 15, 4)), "G2" => F((300 * k, -25, 5, 2)), "EX" => F((0, Quake * 2200 * k, Quake * Shear * 260 * k, Quake * Out), (Quake * 180 * k, 0, 0, 0)),
                "EY" => F((Quake * 90 * k, Quake * 300 * k, Quake * Shear * 40 * k, 10)), _ => c.StartsWith("Q") ? F((120 * k, 10, 3, 1)) : F((0, 0, 0, 0)),
            };
        }
        (double X0, double X1, double W, double Z, P2 U, double L) Place(StructModel.Plate q, bool top)
        {
            var row = _m.Plates.Where(o => o.Elem == q.Elem && Math.Abs(_m.At(o.N[0]).Z - _m.At(q.N[0]).Z) < 1).ToList(); P2 a = _m.At(row[0].N[0]).XY, b = _m.At(row[^1].N[1]).XY; var u = (b - a).Unit; double l = (b - a).Len / 1000;
            double X(int n) => (_m.At(n).XY - a).Dot(u) / 1000 - l / 2; return (X(q.N[0]), X(q.N[1]), X(q.N[1]) - X(q.N[0]), _m.At(q.N[top ? 3 : 0]).Z, u, l);
        }
        public double[] Node(StructModel.Plate q, string c, int i)
        {
            if (q.Cat != Cat.Wall) return new double[6]; bool top = i > 1, first = i is 0 or 3; var (x0, x1, w, z, u, l) = Place(q, top); double s = top ? -1 : 1;
            var r = At(c, z).Select(f => { double S(double x) => f.N / l + 12 * f.M * x / (l * l * l); double a = S(x0), b = S(x1); return (Z: s * w * (first ? a / 3 + b / 6 : a / 6 + b / 3), V: s * f.V / l * w / 2, O: s * f.O / l * w / 2); }).ToList();
            double All(Func<(double Z, double V, double O), double> of) => c is "EX" or "EY" ? Math.Sqrt(r.Sum(x => of(x) * of(x))) : r.Sum(of); double fz = All(x => x.Z), v = All(x => x.V), o = All(x => x.O); bool rs = c is "EX" or "EY"; double A(double d) => rs ? Math.Abs(d) : d;
            return new[] { A(v * u.X), A(v * u.Y), fz, A(o * u.X), A(o * u.Y), 0 };
        }
        public (double, double) Unit(StructModel.Plate q, string c)
        {
            if (q.Cat != Cat.Wall) return (0, 0); var (x0, x1, _, z0, _, l) = Place(q, false); double z = Place(q, true).Z is var z1 ? (z0 + z1) / 2 : z0; var r = At(c, z).Select(f => (N: f.N / l + 12 * f.M * (x0 + x1) / 2 / (l * l * l), V: f.V / l)).ToList();
            return c is "EX" or "EY" ? (Math.Sqrt(r.Sum(x => x.N * x.N)), Math.Sqrt(r.Sum(x => x.V * x.V))) : (r.Sum(x => x.N), r.Sum(x => x.V));
        }
    }

    internal static async Task<(VkProject P, Urim R, MidasMap Map, StructModel M)> Solved(VkProject p, Action<Field>? mod = null, bool unit = true, Action<ForceDesignTests.Midas>? fake = null)
    {
        var r = ForceDesignTests.Rules(); var m = StructModel.Of(p, r); Assert.DoesNotContain(m.Issues, i => i.Kind == IssueKind.Error); var map = MidasMap.Of(m, p, new DateTime(2026, 12, 1, 10, 0, 0), r); var f = new Field(m); mod?.Invoke(f);
        var h = new ForceDesignTests.Midas(p, m) { PlateNode = f.Node, PlateUnit = unit ? f.Unit : null }; fake?.Invoke(h); p.Results = await ForceDesignTests.Pull(map, h); return (p, r.For(p.Info), map, m);
    }
    internal static WallPlan Plan(VkProject p, Urim r, string mark) { var res = Walls.Build(p, r, pools: false); return WallDetailer.Plan(p, res, res.Stacks.Single(s => s.Storeys.Any(x => x.Els.Any(e => e.Id.StartsWith(mark + "-")))), r); }

    // ================================================================= N, M, V

    /// <summary>Muri 4 m me n pllaka, dy forma të pavarura (shtypje, përkulje) ose një e vetme ku të dyja veprojnë bashkë: del vlera e saktë.</summary>
    [Theory]
    [InlineData(2, false)] [InlineData(3, false)] [InlineData(4, false)] [InlineData(8, false)] [InlineData(4, true)] [InlineData(8, true)]
    public void Plate_sums_without_sign_give_the_true_axial_force_and_moment(int n, bool together)
    {
        double l = 4, w = l / n; (double N, double M)[] modes = together ? new[] { (300.0, 800.0) } : new[] { (300.0, 0.0), (0, 800) }; var p = new List<(double, double, double, double, double)>();
        for (int i = 0; i < n; i++)
        {
            double x0 = -l / 2 + i * w, x1 = x0 + w; var f = modes.Select(m => { double S(double x) => m.N / l + 12 * m.M * x / (l * l * l); return (A: w * (S(x0) / 3 + S(x1) / 6), B: w * (S(x0) / 6 + S(x1) / 3)); }).ToList();
            p.Add(((x0 + x1) / 2 * 1000, w * 1000, Math.Sqrt(f.Sum(q => (q.A + q.B) * (q.A + q.B))), Math.Sqrt(f.Sum(q => q.A * q.A)), Math.Sqrt(f.Sum(q => q.B * q.B))));
        }
        var (N, M) = WallDemand.Field(p, 0)!.Value; Assert.InRange(M, 0.99 * 800, 1.06 * 800); Assert.InRange(N, 0.99 * 300, n < 4 ? 1.7 * 300 : 1.02 * 300);
    }

    /// <summary>Pa shumat e pllakave mbeten vetëm nyjet: forca në skaj, që zgjedh hekurin, nuk del nën të vërtetën.</summary>
    [Theory]
    [InlineData(300, 800)] [InlineData(900, 100)] [InlineData(50, 900)]
    public void Node_forces_alone_never_give_less_at_the_edge(double n0, double m0)
    {
        double l = 4, w = 0.5; var p = new List<(double, double, double, double)>();
        for (int i = 0; i < 8; i++) { double x0 = -2 + i * w, x1 = x0 + w; double S(double x) => n0 / l + 12 * m0 * x / (l * l * l); p.Add(((x0 + w / 3) * 1000, w * 500, Math.Abs(w * (S(x0) / 3 + S(x1) / 6)), x0 * 1000)); p.Add(((x1 - w / 3) * 1000, w * 500, Math.Abs(w * (S(x0) / 6 + S(x1) / 3)), x1 * 1000)); }
        var (N, M) = WallDemand.Fit(p, 0); double z = 0.8 * l; Assert.InRange((N / 2 + M / z) / (n0 / 2 + m0 / z), 0.999, 1.15);
    }

    /// <summary>Radieri merr nga MIDAS N e tërë murit dhe të copës te fundi i tij: integrali i sforcimit N/l + 12·M·x/l³.</summary>
    [Fact]
    public async Task The_foot_of_a_wall_gives_the_force_of_its_end_piece()
    {
        var (p, r, map, m) = await Solved(Tower(), f => f.Quake = 0); var f = p.Results!; var t = new Field(m) { Quake = 0 }; const double L = 4, C = 1; var o = new P2(4000, 0); var u = new P2(1, 0);
        double Whole(string c) => t.At(c, 0).Sum(x => x.N); double Piece(string c) => t.At(c, 0).Sum(x => { double S(double y) => x.N / L + 12 * x.M * y / (L * L * L); return C * S(-L / 2 + C / 2); });
        double Sum(MidasForces.Mix x, Func<string, double> of) => x.Static.Select((k, i) => k * of(f.Cases[i])).Sum(); var mix = f.Mixes.Where(x => !x.Seismic).ToList(); double Part(P2 a, P2 b) { double s = (a - o).Dot(u) / 1000, e = (b - o).Dot(u) / 1000; if (s > e) (s, e) = (e, s); return e - s < 1e-9 ? 0 : Math.Max(0, Math.Min(e, C) - Math.Max(s, 0)) / (e - s); }
        var all = WallDemand.Foot(f, new[] { ("M1-0", (Func<P2, P2, double>?)null) }, 1)!.Value; Assert.Equal(mix.Max(x => Sum(x, Whole)), all.Dead, 0.02 * all.Dead); var end = WallDemand.Foot(f, new[] { ("M1-0", (Func<P2, P2, double>?)Part) }, 1)!.Value; Assert.Equal(mix.Max(x => Sum(x, Piece)), end.Dead, 0.06 * end.Dead);
        Assert.True(all.Serve < all.Dead && all.Serve > 0.55 * all.Dead); Assert.Null(WallDemand.Foot(f, new[] { ("M1-0", (Func<P2, P2, double>?)null), ("s'ka", null) }, 1)); Assert.Null(WallDemand.Foot(null, new[] { ("M1-0", (Func<P2, P2, double>?)null) }, 1));
    }

    [Fact]
    public async Task The_earthquake_part_at_the_foot_is_multiplied_and_the_dead_part_not()
    {
        var (p, _, _, _) = await Solved(Tower(), f => f.Quake = 1.5); var f = p.Results!; (string, Func<P2, P2, double>?)[] one = { ("M3-0", null) }; var a = WallDemand.Foot(f, one, 1)!.Value; var b = WallDemand.Foot(f, one, 1.4)!.Value; var c = WallDemand.Foot(f, one, 3)!.Value;
        Assert.Equal(a.Dead, b.Dead, 1e-6); Assert.Equal(a.Serve, b.Serve, 1e-6); Assert.True(b.Last >= a.Last && c.Last > b.Last);
    }

    [Fact]
    public async Task Wall_forces_come_back_as_axial_force_moment_and_shear_of_every_section()
    {
        var (p, r, map, m) = await Solved(Tower()); var f = p.Results!; Assert.Equal(16, f.Walls.Count); Assert.DoesNotContain(f.Notes, n => n.Contains("Muret") || n.Contains("mureve")); var t = new Field(m); var off = new List<string>();
        foreach (var mark in new[] { "M1", "M3" })
        {
            var pl = Plan(p, r, mark); Assert.Equal(8, pl.Sections.Count); Assert.Equal(WallStrength.From, pl.NFrom);
            foreach (var s in pl.Sections)
            {
                Assert.Equal(4000, s.L, 0);
                for (int c = 0; c < f.Cases.Count; c++)
                {
                    var q = t.At(f.Cases[c], s.Z); var (N, M, V, O) = s.Raw[c];
                    if (f.Types[c] == "RS")
                    {
                        double Sq(Func<(double N, double M, double V, double O), double> of) => Math.Sqrt(q.Sum(x => of(x) * of(x))); void In(string what, double v, double e, double lo, double hi, double add = 0) { if (v < lo * e || v > hi * e + add) off.Add($"{mark} z {s.Z:0} {(s.Top ? "koka" : "këmba")} {f.Cases[c]} {what}: {v:0.0}, e saktë {e:0.0}"); }
                        In("M", M, Sq(x => x.M), 0.995, 1.08); In("V", V, Sq(x => x.V), 0.95, 1.2); In("N", N, Sq(x => x.N), 0.95, 1.3, 5); Assert.Equal(Sq(x => x.O), O, 0);
                    }
                    else { Assert.Equal(q[0].N, N, 0); Assert.Equal(q[0].M, Math.Abs(M) * Math.Sign(q[0].M), 0); Assert.Equal(q[0].V, Math.Abs(V), 0); }
                }
            }
        }
        Assert.True(off.Count == 0, string.Join("\n", off));
    }

    [Fact]
    public async Task Without_the_unit_length_table_the_forces_stay_on_the_safe_side_and_a_note_says_so()
    {
        var (p, r, _, _) = await Solved(Tower()); var (q, _, _, _) = await Solved(Tower(), unit: false); Assert.Contains(q.Results!.Notes, n => n.StartsWith("Muret: prerja")); Assert.Equal(16, q.Results!.Walls.Count);
        var a = Plan(p, r, "M1").Sections; var b = Plan(q, r, "M1").Sections; int c = p.Results!.Cases.IndexOf("EX"); foreach (var (x, y) in a.Zip(b)) { Assert.True(y.Raw[c].V >= x.Raw[c].V * 0.93); double Edge((double N, double M, double V, double O) s) => s.N / 2 + s.M / 3.2; Assert.True(Edge(y.Raw[c]) >= 0.88 * Edge(x.Raw[c]), $"{x.Z}: {x.Raw[c]} / {y.Raw[c]}"); }
    }

    /// <summary>Boshtet e pllakave te MIDAS-i të kthyera ndryshe: pesha vetjake nuk del, ndaj tabela nuk përdoret.</summary>
    [Fact]
    public async Task Unit_length_forces_with_other_axes_are_not_used()
    {
        var (p, _, _, m) = await Solved(Tower(), unit: true, fake: h => { var u = h.PlateUnit!; h.PlateUnit = (q, c) => { var (n, v) = u(q, c); return (v, n); }; }); Assert.Contains(p.Results!.Notes, n => n.Contains("te pesha vetjake")); Assert.Equal(16, p.Results!.Walls.Count); Assert.NotNull(m);
    }

    [Fact]
    public async Task When_MIDAS_has_no_plate_table_the_rest_still_comes()
    {
        var (p, r, _, _) = await Solved(Tower(), fake: h => h.PlateNode = null); Assert.Empty(p.Results!.Walls); Assert.NotEmpty(p.Results!.Members); Assert.Contains(p.Results!.Notes, n => n.StartsWith("Forcat e mureve nuk u morën"));
        var pl = Plan(p, r, "M1"); Assert.Empty(pl.Sections); Assert.Empty(pl.Needs); Assert.Contains("muresh", Checker.NoForces(p, Checker.Run(p, r)));
    }

    // ================================================================= hekuri

    static double Steel(WallPlan pl, WallLevel L) => L.Zones.Sum(z => 2 * z.Bars.Count) * Urim.Area(pl.EndDia(L.St)) + 2 * (pl.S.Lw - L.Zones.Sum(z => z.Lc)) / pl.VStep(L.St) * Urim.Area(pl.BodyDia(L.St, 1));

    [Fact]
    public async Task Steel_follows_the_moment_and_every_section_passes()
    {
        var (p, r, _, _) = await Solved(Tower()); var pl = Plan(p, r, "M1"); foreach (var L in pl.Levels) Assert.All(WallStrength.Check(pl, L.K, r, p.Results!), x => Assert.True(x.Ok, $"{x.Sec.Z}: U = {x.Util:0.00}, V = {x.VEd:0} / {x.VRds:0}"));
        var (q, _, _, _) = await Solved(Tower(), f => f.Quake = 3.6); var ql = Plan(q, r, "M1"); Assert.NotEmpty(ql.Needs); foreach (var L in ql.Levels) Assert.All(WallStrength.Check(ql, L.K, r, q.Results!), x => Assert.True(x.Bends && x.Shears, $"{x.Sec.Z}: U = {x.Util:0.00}, V = {x.VEd:0} / {x.VRds:0}"));
        Assert.True(Steel(ql, ql.Levels[0]) > 1.15 * Steel(pl, pl.Levels[0]), $"{Steel(ql, ql.Levels[0]):0} / {Steel(pl, pl.Levels[0]):0}: {ql.Needs[0]} {string.Join(" ", ql.Levels[0].Zones.Select(z => z.Lc))} {string.Join(" ", pl.Levels[0].Zones.Select(z => z.Lc))}"); for (int k = 0; k + 1 < ql.Levels.Count; k++) Assert.True(Steel(ql, ql.Levels[k]) >= 0.98 * Steel(ql, ql.Levels[k + 1]), $"kati {k} ka më pak hekur se kati mbi të");
        // e njëjta zgjedhje herën e dytë, dhe pa forca ajo e rregullave
        var again = Plan(q, r, "M1"); Assert.Equal(ql.Needs.OrderBy(x => x.Key), again.Needs.OrderBy(x => x.Key)); q.Results = null; Assert.Empty(Plan(q, r, "M1").Needs);
    }

    [Fact]
    public async Task Seismic_shear_is_raised_by_half_and_carried_by_the_horizontals()
    {
        var (p, r, _, _) = await Solved(Tower(), f => f.Shear = 3.2); var pl = Plan(p, r, "M1"); var low = WallStrength.Check(pl, 0, r, p.Results!).First(x => !x.Sec.Top);
        // V i EX = 832 kN, me torsionin e rastit më shumë; DCM: 1.5 herë
        Assert.True(low.VEd >= 1.5 * 832); double z = 0.8 * 4000, ash = 2 * Urim.Area(pl.HorDia(pl.Levels[0].St)) / pl.HStep(pl.Levels[0].St); Assert.Equal(ash * z * r.Fyd / 1000, low.VRds, 0); Assert.True(low.VRds >= low.VEd * 0.999); Assert.True(ash > 2 * Urim.Area(10) / 200);
    }

    /// <summary>Zonat e stafave të skajit në çdo lartësi kati: asnjë hap mbi atë të lejuarin dhe asnjë stafë ngjitur me tjetrën (dilte "StØ10/2.5").</summary>
    [Theory]
    [InlineData(75, 150)]
    [InlineData(75, 200)]
    [InlineData(100, 200)]
    [InlineData(100, 100)]
    public void Hoops_never_stand_side_by_side_where_two_zones_meet(double sc, double sn)
    {
        var p = Tower(); var r = Urim.Default.Copy(); var pl = Plan(p, r, "M1"); pl.SCrit = sc; pl.SNorm = sn; pl.CritBot = 0; double se = Math.Max(sc, sn / 2);
        foreach (double top in new[] { -1.0, 1500, 2200, 2350, 9000 }) for (double h = 2400; h <= 4600; h += 10)
            {
                pl.CritTop = top; var st = new Vk.Core.Analysis.WallStorey { Z0 = 0, Z1 = h, SlabDepth = 200, T = 250 }; var z = WallDetailer.AutoRuns(pl, st, r).SelectMany(x => Enumerable.Range(0, x.N).Select(i => x.Z0 + i * x.S)).ToList();
                var gaps = z.Zip(z.Skip(1), (x, y) => y - x).ToList(); string at = $"h = {h}, hcr = {top}: {string.Join(" ", gaps.Select(g => $"{g:0}"))}";
                Assert.True(Math.Abs(z[0] - 50) < 1 && z[^1] <= h - 49 && z[^1] >= h - 50 - sn - 1, at); Assert.True(gaps.Min() >= sc - 1 && gaps.Max() <= sn + 1, at);
                Assert.All(z.Zip(z.Skip(1)).Where(q => q.Second <= top), q => Assert.True(q.Second - q.First <= sc + 1, at)); Assert.True(z.Where(x => x > h - 200 - se).Count() >= 2, at);
            }
    }

    /// <summary>Copa 75 cm pranë derës nuk ka rrjetë: prerjen e mbajnë stafat, ndaj ato dendësohen.</summary>
    [Fact]
    public async Task Short_piers_beside_a_door_get_denser_hoops_for_the_shear()
    {
        var (p, r, _, m) = await Solved(Tower(door: (750, 900)), f => { f.Quake = 0.35; f.Shear = 1; }); var pl = Plan(p, r, "M1"); Assert.Contains(pl.Levels[1].Piers, q => pl.Levels[1].Stub(q.A, q.B)); Assert.NotNull(m);
        var (q, _, _, _) = await Solved(Tower(door: (750, 900)), f => { f.Quake = 0.35; f.Shear = 11; }); var ql = Plan(q, r, "M1");
        foreach (var L in ql.Levels) foreach (var x in WallStrength.Check(ql, L.K, r, q.Results!).Where(x => L.Stub(x.Sec.A, x.Sec.B))) Assert.True(x.Shears || ql.HoopNorm(L.St) <= 100 && ql.DstOf(L) >= 12, $"{x.Sec.Z}: V = {x.VEd:0} / {x.VRds:0}, Ø{ql.DstOf(L)}/{ql.HoopNorm(L.St):0}");
        Assert.True(ql.HoopNorm(ql.Levels[1].St) < pl.HoopNorm(pl.Levels[1].St), string.Join("; ", ql.Levels.Select(L => $"{ql.DstOf(L)}/{ql.HoopNorm(L.St)} {pl.DstOf(pl.Levels[L.K])}/{pl.HoopNorm(pl.Levels[L.K].St)} {string.Join(",", WallStrength.Check(ql, L.K, r, q.Results!).Select(x => $"{x.VEd:0}"))}"))); Assert.Contains(WallDetailer.HoopRuns(ql, ql.Levels[1].St, r), h => h.S <= ql.HoopNorm(ql.Levels[1].St) + 0.1); Assert.All(WallDetailer.HoopRuns(ql, ql.Levels[1].St, r), h => Assert.True(h.S <= ql.HoopNorm(ql.Levels[1].St) + 0.1));
    }

    /// <summary>Muri i bazamentit: momenti jashtë rrafshit nga dheu dhe tërmeti e dendëson rrjetën e gjithë murit.</summary>
    [Fact]
    public async Task A_basement_wall_takes_the_out_of_plane_moment_of_the_analysis()
    {
        VkProject Box()
        {
            var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } }; foreach (var (n, z) in new[] { ("THEMELI", -4000.0), ("PERDHE", 0), ("KATI 1", 3000) }) p.Levels.Add(new Level { Name = n, Elev = z });
            p.Elements.Add(new Element { Id = "F", Cat = Cat.Foundation, Type = "Radier", B = 800, Outline = Rect(-4000, -1000, -1000, 13000, 13000) }); int i = 0;
            foreach (var (a, b, c, d) in new[] { (0.0, 0.0, 12000.0, 0.0), (0, 12000, 12000, 12000), (0, 0, 0, 12000), (12000, 0, 12000, 12000) }) p.Elements.Add(new Element { Id = $"B{++i}-0", Cat = Cat.Wall, Type = "MUR", B = 300, H = 4000, P1 = new P3(a, b, -4000), P2 = new P3(c, d, -4000), BaseLevel = "THEMELI", TopLevel = "PERDHE" });
            foreach (var (x, y) in new[] { (0.0, 0.0), (12000, 0), (12000, 12000), (0, 12000), (6000, 6000) }) for (int k = 0; k < 2; k++) p.Elements.Add(new Element { Id = $"K{x / 1000:0}{y / 1000:0}-{k}", Mark = $"K{x / 1000:0}{y / 1000:0}", Cat = Cat.Column, Type = "K", B = 500, H = 500, P1 = new P3(x, y, k == 0 ? -4000 : 0), P2 = new P3(x, y, k == 0 ? 0 : 3000) });
            foreach (var z in new[] { 0.0, 3000 }) p.Elements.Add(new Element { Id = $"S{z:0}", Cat = Cat.Slab, Type = "S25", B = 250, BaseLevel = z == 0 ? "PERDHE" : "KATI 1", Outline = Rect(z, -150, -150, 12150, 12150) }); return p;
        }
        var (p, r, _, _) = await Solved(Box(), f => { f.Quake = 0.1; f.Out = 0; }); var pl = Plan(p, r, "B1"); Assert.False(pl.Seismic); Assert.NotEmpty(pl.Sections);
        var (q, _, _, _) = await Solved(Box(), f => { f.Quake = 0.1; f.Out = 11000; }); var ql = Plan(q, r, "B1"); double As(WallPlan x) => Urim.Area(Math.Min(x.DvIn, x.DvOut)) / x.Sv; Assert.True(As(ql) > 1.2 * As(pl), $"Ø{ql.DvIn}/{ql.Sv}");
        foreach (var L in ql.Levels) Assert.All(WallStrength.Check(ql, L.K, r, q.Results!), x => Assert.True(x.Bends, $"U = {x.Util:0.00}")); Assert.True(ql.De > Math.Max(ql.DvIn, ql.DvOut)); Assert.Empty(ql.Needs);
    }

    // ================================================================= kontrolli, lista e seksioneve, dërgimi i vjetër

    static List<CheckLine> Lines(VkProject p, Urim r, string mark) { Pipeline.Detail(p, r, new List<string>()); return Checker.Run(p, r).Where(c => c.Ids.Any(i => i.StartsWith(mark + "-"))).SelectMany(c => c.Lines).ToList(); }

    [Fact]
    public async Task The_check_judges_the_bars_that_are_really_there()
    {
        var (p, r, _, _) = await Solved(Tower(), f => f.Quake = 1.5); var l = Lines(p, r, "M1"); foreach (var n in new[] { "N dhe M te muri", "Prerja e murit: horizontalet", "Prerja e murit: betoni" }) { var x = l.Where(q => q.Name == n).ToList(); Assert.NotEmpty(x); Assert.All(x, q => Assert.True(q.Ok, $"{q.Name}: {q.Value} {q.Limit}")); }
        // hiqet gjysma e vertikaleve të këmbës: kontrolli e sheh
        foreach (var e in p.Elements.Where(e => e.Id == "M1-0")) for (int i = e.Rebar.Count - 1; i >= 0; i--) if (i % 2 == 0 && e.Rebar[i].Part.Contains("ertikal")) e.Rebar.RemoveAt(i);
        Assert.DoesNotContain("muresh", Checker.NoForces(p, Checker.Run(p, r)));
    }

    [Fact]
    public async Task The_use_of_a_wall_is_known_when_it_has_forces()
    {
        List<ElementCheck> Of(VkProject p, Urim r) { Pipeline.Detail(p, r, new List<string>()); return Checker.Run(p, r).Where(c => c.Cat == Cat.Wall).ToList(); }
        var (p, r, _, _) = await Solved(Tower(), f => f.Quake = 1.5); var l = Of(p, r); Assert.NotEmpty(l); Assert.All(l, c => { Assert.InRange(c.Use, 0.01, 1.0); Assert.InRange(c.BarUse, 0.01, 1.005); Assert.Equal(Status.Ok, c.Status); });
        // betoni i shtypur nga prerja: seksioni mbi 100 %
        var (q, r2, _, _) = await Solved(Tower(t: 200), f => { f.Quake = 0.8; f.Shear = 14; }); var bad = Of(q, r2).Where(c => c.Lines.Any(x => x.Name == "Prerja e murit: betoni" && !x.Ok)).ToList(); Assert.NotEmpty(bad); Assert.All(bad, c => Assert.True(c.Shown.U > 1, $"{c.Mark} {c.Use:0.00} {c.UseBy}"));
        p.Results = null; Assert.All(Of(p, r), c => Assert.Equal(0, c.Use));       // pa forca nuk ka përqindje
    }

    [Fact]
    public async Task A_wall_whose_concrete_is_crushed_by_the_shear_asks_for_a_thicker_section()
    {
        var (p, r, _, _) = await Solved(Tower(t: 200), f => { f.Quake = 0.8; f.Shear = 14; }); var checks = Lines(p, r, "M1"); Assert.Contains(checks, x => x.Name == "Prerja e murit: betoni" && !x.Ok); var a = SectionSuggest.Advice(p, r, p.Manual, Checker.Run(p, r)); Assert.Contains(a, x => x.Ids.Any(i => i.StartsWith("M1-")));
    }

    [Fact]
    public async Task A_model_sent_by_an_older_version_finds_its_walls_again()
    {
        var (p, _, map, m) = await Solved(Tower()); Assert.False(map.OldWalls); map.Cuts.Clear(); map.Cutting = false; Assert.True(map.OldWalls); Assert.True(map.Renew(m)); Assert.Equal(16, map.Cuts.Count); Assert.False(map.OldWalls);
        map.Cuts.Clear(); map.Cutting = false; p.Elements.Add(new Element { Id = "K99", Mark = "K99", Cat = Cat.Column, Type = "K", B = 400, H = 400, P1 = new P3(3000, 3000, 0), P2 = new P3(3000, 3000, 3000) }); Assert.False(map.Renew(StructModel.Of(p, ForceDesignTests.Rules()))); Assert.True(map.OldWalls);
    }
}
