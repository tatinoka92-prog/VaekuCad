using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Arkitrat mbi dyer dhe dritare: forcat e tyre nga pllakat e MIDAS-it, hekuri që zgjidhet dhe çfarë thotë kontrolli.</summary>
public class LintelTests
{
    readonly Xunit.Abstractions.ITestOutputHelper _out; public LintelTests(Xunit.Abstractions.ITestOutputHelper o) => _out = o;
    /// <summary>
    /// Pllakat mbi hapjen si një tra që lidh dy copat e murit: rastet statike me N, M dhe V të njohura, tërmeti me momente të kundërta te dy skajet
    /// (M = V·l/2) dhe një forcë normale të pavarur.
    /// </summary>
    sealed class Span
    {
        readonly StructModel _m; readonly WallForceTests.Field _wall; readonly Dictionary<int, (double X0, double L, double Z0, double H, P2 U, P2 O)> _in = new(); public double Quake = 1; public Func<double, double> Storey = _ => 1;
        public Span(StructModel m) { _m = m; _wall = new(m) { Quake = 0.2 }; foreach (var (id, l) in LintelCut.Of(m)) foreach (var c in l) { var a = new P2(c.X[0], c.X[1]); var b = new P2(c.X[2], c.X[3]); double top = c.H.Max(); foreach (var q in m.Plates.Where(q => q.Elem == id)) { var mid = (m.At(q.N[0]) + m.At(q.N[2])) * 0.5; double s = (mid.XY - a).Dot((b - a).Unit); if (s > 0 && s < (b - a).Len && mid.Z > c.Z && mid.Z < top) _in[q.Id] = (0, (b - a).Len / 1000, c.Z, (top - c.Z) / 1000, (b - a).Unit, a); } } }
        public int Count => _in.Count;
        /// <summary>N (shtypja +), M (fundi i tërhequr +) dhe V në largësinë x nga faqja majtas; për tërmetin dy forma të pavarura.</summary>
        public (double N, double M, double V)[] At(string c, double x, double l, double k = 1) => c switch
        {
            "G1" => new[] { (30.0, -20 + 45 * x - 12 * x * x / 2, 45 - 12 * x) }, "G2" => new[] { (-8.0, 5 + 4 * x, 4.0) }, "EX" => new[] { (0, k * Quake * 160 * (l / 2 - x), -k * Quake * 160), (Quake * 25, 0.0, 0.0) }, "EY" => new[] { (Quake * 5, k * Quake * 12 * (l / 2 - x), -k * Quake * 12) }, _ => new[] { (0.0, 0.0, 0.0) },
        };
        static bool Rs(string c) => c is "EX" or "EY";
        public double[] Node(StructModel.Plate q, string c, int i)
        {
            if (!_in.TryGetValue(q.Id, out var g)) return _wall.Node(q, c, i); bool left = i is 0 or 3, low = i < 2; var p = _m.At(q.N[i]); double x = (p.XY - g.O).Dot(g.U) / 1000, z0 = _m.At(q.N[0]).Z, z1 = _m.At(q.N[3]).Z, w = (z1 - z0) / 1000, zc = g.Z0 + g.H * 500, s = left ? 1 : -1;
            var r = At(c, x, g.L, Storey(g.Z0)).Select(f => { double S(double z) => f.N / g.H + 12 * f.M * (z - zc) / 1000 / Math.Pow(g.H, 3); double a = S(z0), b = S(z1); return (F: s * w * (low ? a / 3 + b / 6 : a / 6 + b / 3), V: s * f.V * w / g.H / 2); }).ToList(); double All(Func<(double F, double V), double> of) => Rs(c) ? Math.Sqrt(r.Sum(k => of(k) * of(k))) : r.Sum(of); double n = All(k => k.F), v = All(k => k.V);
            return Rs(c) ? new[] { Math.Abs(n * g.U.X), Math.Abs(n * g.U.Y), v, 0, 0, 0 } : new[] { n * g.U.X, n * g.U.Y, v, 0, 0, 0 };
        }
        (double X, double V) Mid(StructModel.Plate q, string c) { var g = _in[q.Id]; var p = (_m.At(q.N[0]) + _m.At(q.N[2])) * 0.5; double x = (p.XY - g.O).Dot(g.U) / 1000, zc = g.Z0 + g.H * 500; var r = At(c, x, g.L, Storey(g.Z0)).Select(f => (N: f.N / g.H + 12 * f.M * (p.Z - zc) / 1000 / Math.Pow(g.H, 3), V: f.V / g.H)).ToList(); return Rs(c) ? (Math.Sqrt(r.Sum(k => k.N * k.N)), Math.Sqrt(r.Sum(k => k.V * k.V))) : (r.Sum(k => k.N), r.Sum(k => k.V)); }
        public (double, double) Unit(StructModel.Plate q, string c) => _in.ContainsKey(q.Id) ? (Rs(c) ? 0.01 : _wall.Unit(q, c).Item1, Mid(q, c).V) : _wall.Unit(q, c);
        public double Across(StructModel.Plate q, string c) => _in.ContainsKey(q.Id) ? Mid(q, c).X : 0;
    }
    static async Task<(VkProject P, Urim R, MidasMap Map, Span S)> Solved(VkProject p, double quake = 1, Func<double, double>? storey = null)
    {
        Span? s = null; var (q, r, map, m) = await WallForceTests.Solved(p, null, true, h => { s = new Span(h.M) { Quake = quake, Storey = storey ?? (_ => 1) }; h.PlateNode = s.Node; h.PlateUnit = s.Unit; h.PlateAcross = s.Across; }); return (q, r, map, s!);
    }
    /// <summary>Muri M1 me një hapje në çdo kat; <paramref name="sill"/> &gt; 0 = dritare.</summary>
    static VkProject Tower(double offset = 1400, double width = 1200, double head = 2200, double sill = 0, double t = 250) { var p = WallForceTests.Tower(t); foreach (var e in p.Elements.Where(e => e.Id.StartsWith("M1-"))) e.Openings.Add(new Opening { Offset = offset, Width = width, Sill = sill, Head = head }); return p; }
    static List<CheckLine> Lines(VkProject p, Urim r, string id = "M1-0") => Checker.Run(p, r).Single(c => c.Cat == Cat.Wall && c.Ids.Contains(id)).Lines.Where(l => l.Name.StartsWith("Arkitra")).ToList();

    [Fact]
    public void Every_opening_has_two_vertical_cuts_in_the_model()
    {
        var p = Tower(); var m = StructModel.Of(p, ForceDesignTests.Rules()); var cuts = LintelCut.Of(m); Assert.Equal(new[] { "M1-0", "M1-1", "M1-2", "M1-3" }, cuts.Keys.Order()); foreach (var (id, l) in cuts)
        {
            var c = Assert.Single(l); int k = id[^1] - '0'; Assert.Equal(3000 * k + 2200, c.Z, 0); Assert.Equal(new[] { 5400.0, 0, 6600, 0 }, c.X.Select(v => Math.Round(v))); Assert.Equal(c.Left * 3, c.Plates.Count); Assert.Equal(c.Plates.Count * 2, c.Nodes.Count); Assert.Equal(3000 * (k + 1), c.H.Max(), 0);
            for (int i = 0; i < c.Left * 4; i++) { var q = m.At(c.Nodes[i]); Assert.Equal(i / 2 < c.Left ? 5400 : 6600, q.X, 0); Assert.Equal(c.H[i], q.Z, 0); }
        }
        Assert.Empty(LintelCut.Of(StructModel.Of(WallForceTests.Tower(), ForceDesignTests.Rules())));
    }

    [Theory]
    [InlineData(2200, 1200)] [InlineData(1200, 1000)] [InlineData(2500, 2400)]
    public async Task Forces_at_both_faces_are_the_ones_of_the_model(double head, double width)
    {
        var (p, r, map, s) = await Solved(Tower(2000 - width / 2, width, head)); var f = p.Results!; Assert.Equal(4, f.Lintels.Count); var pl = WallForceTests.Plan(p, r, "M1"); var sec = WallDemand.Lintels(p, pl); Assert.Equal(4, sec.Count); double l = width / 1000;
        foreach (var x in sec)
        {
            Assert.Equal(2 * f.Mixes.Count, x.Acts.Count); for (int i = 0; i < f.Mixes.Count; i++)
                for (int q = 0; q < 2; q++)
                {
                    var a = x.Acts[2 * i + q]; var mix = f.Mixes[i]; double at = q * l; double St(Func<(double N, double M, double V), double> of) => f.Cases.Select((c, k) => mix.Static[k] * s.At(c, at, l).Sum(of)).Sum(); double Rs(Func<(double N, double M, double V), double> of) => f.Cases.Select((c, k) => Math.Abs(mix.Quake[k]) * Math.Sqrt(s.At(c, at, l).Sum(v => of(v) * of(v)))).Sum();
                    Assert.Equal(St(v => v.V), a.VG, 0.1); Assert.Equal(St(v => v.N), a.NG, 0.1); Assert.Equal(St(v => v.M), a.MG, 0.1); if (!mix.Seismic) { Assert.Equal(0, a.VE + a.ME, 6); continue; }
                    Assert.InRange(a.VE, 0.999 * Rs(v => v.V), 1.01 * Rs(v => v.V) + 0.1); Assert.InRange(a.ME, 0.99 * Rs(v => v.M), 1.1 * Rs(v => v.M) + 0.2); Assert.InRange(a.NE, 0.9 * Rs(v => v.N) - 0.2, 1.7 * Rs(v => v.N) + 5);
                }
            var g = x.Acts[0]; var mx = f.Mixes[0]; Assert.Equal(f.Cases.Select((c, k) => mx.Static[k] * s.At(c, l / 2, l)[0].M).Sum(), g.Mid, 0.1);
        }
    }

    [Fact]
    public async Task The_wall_keeps_its_own_forces_when_the_lintel_takes_the_same_plates()
    {
        var (p, _, map, _) = await Solved(Tower()); var f = p.Results!; Assert.Equal(16, f.Walls.Count); Assert.DoesNotContain(f.Notes, n => n.Contains("mureve")); var c = map.Cuts["M1-0"]; int k = c.FindIndex(x => x.Top && x.Z > 2900); Assert.Contains(c[k].Plates, q => map.Lintels["M1-0"][0].Plates.Contains(q)); Assert.All(f.Walls["M1-0"][k].F[f.Cases.IndexOf("G1")].Chunk(WallForces.Comp), v => Assert.NotEqual(0, v[0]));
        string dir = Directory.CreateTempSubdirectory("arkitra").FullName; f.Save(dir); var g = MidasForces.Load(dir)!; Assert.Equal(f.Lintels["M1-2"][0].F.SelectMany(x => x), g.Lintels["M1-2"][0].F.SelectMany(x => x)); Directory.Delete(dir, true);
    }

    [Fact]
    public async Task An_older_sending_finds_its_lintels_and_old_results_still_open()
    {
        var p = Tower(); var r = ForceDesignTests.Rules(); var m = StructModel.Of(p, r); var map = MidasMap.Of(m, p, new DateTime(2026, 12, 1, 10, 0, 0), r); Assert.False(map.Old); map.Lintels.Clear(); map.Spanning = false; Assert.True(map.Old); Assert.True(map.Renew(m)); Assert.False(map.Old); Assert.Equal(4, map.Lintels.Count);
        var (q, rr, _, _) = await Solved(p); q.Results!.Lintels.Clear(); var pl = WallForceTests.Plan(q, rr, "M1"); Assert.Equal(4, pl.Lintels.Count); Assert.All(pl.Lintels, x => Assert.False(x.Known));
    }

    /// <summary>Tërmeti i madh: Ø16 nuk mjafton, stafat dendësohen; çdo rresht i kontrollit kalon me shufrat që u vizatuan vërtet.</summary>
    [Fact]
    public async Task The_bars_and_the_hoops_follow_the_forces()
    {
        LintelPlan At(double quake, out VkProject p, out Urim r) { (p, r, _, _) = Solved(Tower(), quake).GetAwaiter().GetResult(); return WallForceTests.Plan(p, r, "M1").Lintels.Single(x => x.K == 0); }
        var a = At(0.3, out var p0, out var r0); var b = At(2, out var p1, out var r1); Assert.True(a.Known && a.Door && a.Beam); Assert.Equal((16, 2, 8), (a.Dia, a.Bars, a.Hoop)); Assert.Equal(20, b.Dia); Assert.True(b.Bends && b.Shears && !b.Crushes); Assert.True(b.VEd > a.VEd); Assert.True(b.VRds > a.VRds);
        foreach (var (p, r, x) in new[] { (p0, r0, a), (p1, r1, b) })
        {
            WallDetailer.Run(p, r, new List<string>()); var l = Lines(p, r); Assert.Equal(new[] { "Arkitra: përkulja", "Arkitra: stafat", "Arkitra: betoni", "Arkitra: ankorimi" }, l.Select(q => q.Name)); Assert.All(l, q => Assert.True(q.Ok, q.Name + ": " + q.Value + " " + q.Limit)); var bars = p.Elements.Single(e => e.Id == "M1-0").Rebar;
            Assert.Equal(2 * x.Bars, bars.Where(q => q.Part == WallPart.Lintel && q.Dia == x.Dia).Sum(q => q.Count)); var h = bars.Where(q => q.Part == WallPart.LintelHoop).ToList(); Assert.All(h, q => { Assert.Equal(x.Hoop, q.Dia, 0); Assert.True(q.Spacing <= x.Step * 1.06); });
        }
        var no = At(12, out var p2, out var r2); Assert.False(no.Bends); WallDetailer.Run(p2, r2, new List<string>()); Assert.Contains(Lines(p2, r2), q => q.Name == "Arkitra: përkulja" && !q.Ok);
    }

    /// <summary>Kur një rresht nuk mjafton, shufrat dalin në dy rreshta: vizatohen të tillë dhe kontrolli e lexon krahun e vërtetë të forcave.</summary>
    [Fact]
    public async Task When_one_row_is_not_enough_the_bars_come_in_two_rows()
    {
        LintelPlan? x = null; VkProject p = null!; Urim r = null!; foreach (var k in new[] { 2.5, 3, 3.5, 4, 4.5, 5 }) { (p, r, _, _) = await Solved(Tower(), k); x = WallForceTests.Plan(p, r, "M1").Lintels.First(q => q.K == 0); if (x.Bars > x.First) break; }
        Assert.True(x!.Bars > x.First && x.First >= 2, x.Text); WallDetailer.Run(p, r, new List<string>()); var bars = p.Elements.Single(e => e.Id == "M1-0").Rebar.Where(b => b.Part == WallPart.Lintel && b.Dia == x.Dia).ToList(); Assert.Equal(2 * x.Bars, bars.Sum(b => b.Count));
        var z = bars.SelectMany(b => Enumerable.Range(0, b.Count).Select(j => b.Curve[1].Z + b.Offset(j).Z)).GroupBy(v => Math.Round(v)).OrderBy(g => g.Key).ToList(); Assert.Equal(4, z.Count); Assert.Equal(new[] { x.First, x.Bars - x.First, x.Bars - x.First, x.First }, z.Select(g => g.Count())); Assert.Equal(x.RowGap, z[1].Key - z[0].Key, 1.0); Assert.Equal(x.RowGap, z[3].Key - z[2].Key, 1.0);
        var pl = WallForceTests.Plan(p, r, "M1"); var got = LintelDesign.Check(pl, pl.Levels.First(l => l.K == 0), x, p.Elements.Single(e => e.Id == "M1-0").Rebar, r); Assert.InRange(got.Util, 0.97 * x.Util, 1.03 * x.Util); Assert.InRange(got.MRd, 0.97 * x.MRd, 1.03 * x.MRd);
    }

    /// <summary>EC8 5.4.2.4(3): deri 20% e prerjes u kalon kateve të tjera; shuma mbetet dhe asnjëherë nuk dalin më shumë arkitra që nuk kalojnë.</summary>
    [Fact]
    public async Task The_storeys_share_the_shear_of_one_overloaded_lintel()
    {
        static bool Bad(LintelPlan x) => !x.Bends || !x.Shears || x.Crushes; bool saved = false; string log = "";
        foreach (var k in new[] { 4.0, 4.5, 5, 5.5, 6, 6.5, 9 })
        {
            var (p, r, _, _) = await Solved(Tower(), k, z => z is > 4000 and < 7000 ? 1 : 0.6); var no = r.Copy(); no.LintelShare = 0; var a = WallForceTests.Plan(p, no, "M1").Lintels; var b = WallForceTests.Plan(p, r, "M1").Lintels; Assert.All(a, x => Assert.Equal(1, x.Share, 9)); double V(LintelPlan x) => x.Acts.Max(q => q.VE);
            log += $"{k}: {a.Count(Bad)}→{b.Count(Bad)} [{string.Join("; ", a.Zip(b, (q, w) => $"{q.Bars}Ø{q.Dia} M{q.Util:0.00} V{q.VEd:0}/{Math.Min(q.VRds, q.VRdMax):0} → {w.Bars}Ø{w.Dia} M{w.Util:0.00} V{w.VEd:0}/{Math.Min(w.VRds, w.VRdMax):0} ×{w.Share:0.00}"))}] | "; Assert.Equal(a.Sum(V), b.Sum(V), 0.5); Assert.All(b, x => Assert.True(x.Share >= 0.8 - 1e-6)); Assert.True(b.Count(Bad) <= a.Count(Bad), $"{k}: {b.Count(Bad)} > {a.Count(Bad)}"); if (!a.Any(Bad)) Assert.All(b, x => Assert.Equal(1, x.Share, 9)); if (a.Any(Bad) && !b.Any(Bad)) { saved = true; Assert.Contains(b, x => x.Share < 0.999); Assert.Contains(b, x => x.Share > 1.001); }
        }
        Assert.True(saved, log);
    }

    /// <summary>Kur arkitrat janë të ndryshme nga kati në kat, çdo "detaji A…" i pamjes gjendet në një fletë: te muri ose te fleta e detajeve.</summary>
    [Fact]
    public async Task Every_detail_named_on_the_wall_is_drawn_on_some_sheet()
    {
        foreach (var (k, storey) in new (double, Func<double, double>)[] { (1, _ => 1), (3.2, z => 1 - z / 14000) })
        {
            var (p, r, _, _) = await Solved(Tower(550, 900), k, storey); var log = new List<string>(); Pipeline.Detail(p, r, log); var sheets = Pipeline.WallSheets(p, r, log); var texts = sheets.SelectMany(s => s.Content.Items.OfType<Vk.Core.Drawing.Text>()).Select(t => t.S).ToList();
            var asked = texts.Select(t => System.Text.RegularExpressions.Regex.Match(t, @"^detaji (A\d+)")).Where(q => q.Success).Select(q => q.Groups[1].Value).Distinct().Order().ToList(); var drawn = texts.Where(t => t.StartsWith("DETAJI I ARKITRAVËS ")).Select(t => t[20..]).Order().ToList();
            Assert.NotEmpty(asked); Assert.Equal(asked, drawn); Assert.DoesNotContain(sheets, s => s.Warnings.Any(w => w.Contains("arkitravës"))); foreach (var s in sheets.Where(s => s.Title.EndsWith("DETAJET E ARKITRAVAVE"))) { Assert.Equal("1:25", s.Scales); var e = s.Content.Extents; var a = s.Format.Area; Assert.True(e.MinX > a.MinX - 1 && e.MaxX < a.MaxX + 1 && e.MinY > a.MinY - 1 && e.MaxY < a.MaxY + 1); PitTests.NoOverlaps(s, _out); }
        }
    }

    /// <summary>EC8 5.4.2.2: stafat mbajnë prerjen kur të dy skajet arrijnë momentin e shufrave, edhe kur analiza jep më pak.</summary>
    [Fact]
    public async Task The_hoops_carry_the_shear_of_the_placed_bars()
    {
        var (p, r, _, _) = await Solved(Tower(1550, 900), 0.1); var x = WallForceTests.Plan(p, r, "M1").Lintels[0]; Assert.Contains("MRd", x.VFrom); Assert.True(x.VEd >= 2 * x.MRd / 0.9 - 0.5); Assert.True(x.VRds >= x.VEd * 0.995); Assert.True(x.Step <= x.StepMax && x.StepMax <= 8 * x.Dia);
    }

    [Fact]
    public async Task A_window_gets_a_lintel_only_when_its_trims_are_not_enough()
    {
        var (p, r, _, _) = await Solved(Tower(sill: 900), 0.15); var pl = WallForceTests.Plan(p, r, "M1"); Assert.Equal(4, pl.Lintels.Count); Assert.All(pl.Lintels, x => Assert.False(x.Beam || x.Door)); WallDetailer.Run(p, r, new List<string>()); Assert.DoesNotContain(p.Elements.SelectMany(e => e.Rebar), b => b.Part == WallPart.Lintel); Assert.Empty(Lines(p, r));
        (p, r, _, _) = await Solved(Tower(sill: 900), 1.5); pl = WallForceTests.Plan(p, r, "M1"); Assert.All(pl.Lintels, x => Assert.True(x.Beam && !x.Door && x.Bends && x.Shears)); WallDetailer.Run(p, r, new List<string>()); var bars = p.Elements.Single(e => e.Id == "M1-1").Rebar; Assert.Contains(bars, b => b.Part == WallPart.Lintel); Assert.Contains(bars, b => b.Part == WallPart.LintelHoop); Assert.Contains(bars, b => b.Part == WallPart.Trim); Assert.All(Lines(p, r, "M1-1"), q => Assert.True(q.Ok, q.Value));
    }

    /// <summary>Horizontalet e murit që mbivendosen mbi derë janë një shufër: as rriten dy herë, as dalin si shufra arkitre të paankoruara.</summary>
    [Fact]
    public async Task Wall_bars_lapped_over_the_door_count_as_one_bar()
    {
        var (p, r, _, _) = await Solved(Tower(), 1.6); r.WallBodySpacing = 150; Pipeline.Detail(p, r, new List<string>()); var pl = WallForceTests.Plan(p, r, "M1"); int cut = 0;
        foreach (var x in pl.Lintels.Where(x => x.Beam))
        {
            var L = pl.Levels.Single(q => q.K == x.K); var bars = p.Of(Cat.Wall).Where(e => L.St.Els.Any(q => q.Id == e.Id)).SelectMany(e => e.Rebar).ToList(); var whole = LintelDesign.Check(pl, L, x, bars, r); Assert.True(whole.Past > 0);
            // muri M1 shkon sipas X; dera është 5400–6600
            RebarSet Part(RebarSet b, bool left) { var c = b.Copy(); double at = left ? 6250 : 5750; var z = b.Curve[1].Z; var y = b.Curve[1].Y; c.Curve = left ? b.Curve.Where(q => q.X < at).Append(new P3(at, y, z)).ToList() : b.Curve.Where(q => q.X > at).Prepend(new P3(at, y, z)).ToList(); return c; }
            var lapped = new List<RebarSet>(); foreach (var b in bars) if (b.Part == "H" && b.Curve.Min(q => q.X) < 5400 && b.Curve.Max(q => q.X) > 6600 && b.Curve[0].X < b.Curve[^1].X) { lapped.Add(Part(b, true)); lapped.Add(Part(b, false)); cut++; } else lapped.Add(b);
            var made = LintelDesign.Check(pl, L, x, lapped, r); _out.WriteLine($"{x.K}: MRd {whole.MRd:0} → {made.MRd:0}, përtej {whole.Past:0} → {made.Past:0}"); Assert.InRange(made.MRd, 0.99 * whole.MRd, 1.01 * whole.MRd); Assert.True(made.Past >= whole.Past - 1, $"{made.Past:0}");
        }
        Assert.True(cut > 0);
    }

    /// <summary>Pa analizë: dera e gjerë merr hekurin që kërkon ngarkesa e soletës, dera e zakonshme mbetet te minimumi.</summary>
    /// <summary>Horizontalet e murit që kalojnë ngjitur me shufrat e arkitrës e rritin momentin, pra edhe prerjen nga kapaciteti: stafat zgjidhen me to, që kontrolli të mos dalë i kuq.</summary>
    [Theory]
    [InlineData(2200, 0, 1.0, 150)] [InlineData(2200, 0, 1.6, 150)] [InlineData(2250, 900, 1.3, 150)] [InlineData(2100, 900, 1.6, 150)] [InlineData(1950, 0, 2.0, 150)] [InlineData(2200, 0, 1.6, 200)]
    public async Task Stirrups_count_the_wall_bars_beside_the_lintel_bars(double head, double sill, double quake, double mesh)
    {
        var (p, r, _, _) = await Solved(Tower(1400, 1200, head, sill), quake); r.WallBodySpacing = mesh; Pipeline.Detail(p, r, new List<string>()); var pl = WallForceTests.Plan(p, r, "M1"); var bars = p.Of(Cat.Wall).Where(e => e.Id.StartsWith("M1-")).ToList(); int beside = 0;
        foreach (var x in pl.Lintels.Where(x => x.Beam))
        {
            var L = pl.Levels.Single(q => q.K == x.K); var made = LintelDesign.Check(pl, L, x, bars.Where(e => L.St.Els.Any(q => q.Id == e.Id)).SelectMany(e => e.Rebar), r); if (x.MCap > x.MRd) beside++; _out.WriteLine($"{head} kati {x.K}: {x.Text} MRd {x.MRd:0}/{x.MCap:0} VEd {x.VEd:0} VRds {x.VRds:0} · {made.VEd:0} {made.VRds:0}");
            Assert.InRange(made.VEd, 0, x.VEd * 1.03 + 1); if (x.Shears) Assert.True(made.Shears, $"kati {x.K}: {made.VEd:0} > {made.VRds:0} kN");
        }
        Assert.Equal(4, pl.Lintels.Count); Assert.Equal(mesh < 200 ? 4 : 0, beside);
    }

    [Fact]
    public void Without_forces_a_wide_opening_is_sized_for_the_slab_above_it()
    {
        var r = ForceDesignTests.Rules(); var a = WallForceTests.Plan(Tower(), r, "M1").Lintels[0]; var b = WallForceTests.Plan(Tower(400, 3200, 2600), r, "M1").Lintels[0]; Assert.False(a.Known || b.Known); Assert.Equal((16, 2), (a.Dia, a.Bars)); Assert.True(b.MEd > 20 && b.MEd > 5 * a.MEd, $"{b.MEd:0.0} / {a.MEd:0.0}"); Assert.True(b.Bends && b.Shears, b.Text); Assert.True(b.Bars * Urim.Area(b.Dia) > 402, b.Text);
    }

    [Fact]
    public async Task In_the_window_the_hole_shows_the_same_bars_and_a_hand_value_wins()
    {
        var (p, r, _, _) = await Solved(Tower(), 2); WallDetailer.Run(p, r, new List<string>()); var b = WallBench.Open(p, r, "M1-0")!; var h = b.Holes.Single(x => x.Door); var x0 = b.Pl.Lintels[0]; Assert.Equal((x0.Bars, x0.Dia, x0.Hoop, x0.Step), (h.Bars, h.BarDia, h.Hoop, h.Step)); b.Pick("hapja", h.I); Assert.True(b.SetLintel(bars: 2, dia: 12)); h = b.Holes.Single(x => x.Door); Assert.Equal((2, 12, true), (h.Bars, h.BarDia, h.Hand)); Assert.False(b.Pl.Lintels.Single(x => x.K == x0.K).Bends);
        b.Pick("hapja", h.I); Assert.True(b.ResetHole()); h = b.Holes.Single(x => x.Door); Assert.Equal((x0.Bars, x0.Dia), (h.Bars, h.BarDia));
    }

    /// <summary>DCH: trau lidhës i shkurtër me prerje të madhe kërkon diagonale; DCM jo.</summary>
    [Fact]
    public async Task Short_coupling_beams_ask_for_diagonals_only_in_high_ductility()
    {
        var (p, r, _, _) = await Solved(Tower(), 2); Assert.All(WallForceTests.Plan(p, r, "M1").Lintels, x => Assert.Null(x.Cross)); r = r.Copy(); r.Class = Ductility.DCH; var x = WallForceTests.Plan(p, r, "M1").Lintels[0]; Assert.NotNull(x.Cross); double v = x.Acts.Where(a => a.Seismic).Max(a => a.V); Assert.True(x.Cross!.Value.As > 0.5 * v * 1000 / r.Fyd); Assert.Contains(Lines(p, r), q => q.Name == "Arkitra: diagonalet" && !q.Ok);
    }
}
