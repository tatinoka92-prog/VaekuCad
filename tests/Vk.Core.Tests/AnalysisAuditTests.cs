using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Report;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Auditimi i analizës (dhjetor 2026): vlerat e pritura janë me dorë ose nga një llogaritës i pavarur me elemente të fundme që lexon të njëjtat
/// tabela që shkojnë te MIDAS. Gjeometria është e shpikur: kornizë me fusha 6 × 5 m, kate 3 m, kolona 40x40, trarë 30x50.
/// </summary>
public class AnalysisAuditTests
{
    static Element Col(string id, double x, double y, double z0, double z1, double b = 400, double h = 400) => new() { Id = id, Mark = id, Cat = Cat.Column, Type = $"K {b / 10}x{h / 10}", B = b, H = h, P1 = new(x, y, z0), P2 = new(x, y, z1) };
    static Element Beam(string id, double x0, double y0, double x1, double y1, double z, double b = 300, double h = 500) => new() { Id = id, Mark = id, Cat = Cat.Beam, Type = $"T {b / 10}x{h / 10}", B = b, H = h, P1 = new(x0, y0, z), P2 = new(x1, y1, z) };
    static Element Slab(string id, string type, double t, double z, params double[] xy) { var e = new Element { Id = id, Mark = id, Cat = Cat.Slab, Type = type, B = t }; for (int i = 0; i < xy.Length; i += 2) e.Outline.Add(new P3(xy[i], xy[i + 1], z)); return e; }
    const string Joist = "ST 30 traveta një drejtim";

    /// <summary>Kornizë 2 × 2 fusha 6 × 5 m; soleta me traveta në një drejtim (30 cm) ose e plotë (20 cm).</summary>
    static VkProject Frame(int storeys = 3, bool joist = true)
    {
        var p = new VkProject { Source = "vaeku", PanelsFilled = true }; p.Info.Concrete = "C30/37"; double[] gx = { 0, 6000, 12000 }, gy = { 0, 5000, 10000 }; for (int s = 0; s <= storeys; s++) p.Levels.Add(new Level { Name = s == 0 ? "PERDHE" : $"KATI {s}", Elev = 3000 * s });
        for (int s = 0; s < storeys; s++)
        {
            double z0 = 3000 * s, z1 = z0 + 3000; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) p.Elements.Add(Col($"K{i}{j}-{s}", gx[i], gy[j], z0, z1));
            for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++) p.Elements.Add(Beam($"TX{i}{j}-{s}", gx[i], gy[j], gx[i + 1], gy[j], z1)); for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) p.Elements.Add(Beam($"TY{i}{j}-{s}", gx[i], gy[j], gx[i], gy[j + 1], z1));
            p.Elements.Add(Slab($"S{s}", joist ? Joist : "Soletë 20", joist ? 300 : 200, z1, 0, 0, 12000, 0, 12000, 10000, 0, 10000));
        }
        return p;
    }

    // ================================================================= F5: momenti sipër nyjes së mesit

    /// <summary>Një kolonë 3 m me tra sheshpushimi në +1.20 m: N = 600 kN, momenti 88 në këmbë, 42 poshtë nyjes, <paramref name="above"/> sipër saj, 50 në kokë.</summary>
    static VkProject Landing(double above)
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); p.Elements.Add(Col("K1", 0, 0, 0, 3000)); double[] F(double m) => new[] { -600, 0, 60, 0, m, 0.0 };
        p.Results = new() { Cases = new() { "G1" }, Types = new() { "D" }, Combos = new() { new("SGJK1", "SGJK", new[] { 1.0 }) }, Members = new() { ["K1"] = new() { S = new[] { 0, 1200.0, 1200, 3000 }, F = new() { F(88).Concat(F(-42)).Concat(F(above)).Concat(F(-50)).ToArray() } } } }; return p;
    }

    [Fact]
    public void The_moment_just_above_a_mid_height_node_is_designed_for()
    {
        double As(double above) { var p = Landing(above); var r = Urim.Default.For(p.Info); ForceDesign.Apply(p, r); ColumnAnalysis.EnsureAll(p, r); return p.Elements[0].Req!.AsLong; }
        var q = Landing(125); ForceDesign.Apply(q, Urim.Default.For(q.Info)); var rows = q.Elements[0].Req!.Forces!; Assert.Equal(new[] { 88.0, -50 }, rows.Where(x => !x.Combo.Contains("në +")).Select(x => x.Mb));
        // dy vende veç e veç, secili me të njëjtin moment te I dhe J: hollësia nuk e lexon kërcimin si dy skajet e kolonës
        Assert.Equal(new[] { -42.0, -42 }, rows.Where(x => x.Combo.Contains("në +1.20 m(")).Select(x => x.Mb)); Assert.Equal(new[] { 125.0, 125 }, rows.Where(x => x.Combo.Contains("në +1.20 m sipër(")).Select(x => x.Mb)); Assert.Equal(6, rows.Count);
        Assert.True(As(125) > As(-42) + 50, $"{As(125):0} kundrejt {As(-42):0} mm²");
        // pa kërcim nuk shtohet asgjë
        q = Landing(-42); ForceDesign.Apply(q, Urim.Default.For(q.Info)); Assert.Equal(4, q.Elements[0].Req!.Forces!.Count);
    }

    /// <summary>Kolona e rrumbullakët shumë e vogël për forcën: thuhet që nuk kalon, por mbetet e armuar dhe pa "Infinity" a "NaN".</summary>
    [Fact]
    public void A_round_column_too_small_for_its_forces_is_still_reinforced()
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; for (int s = 0; s <= 2; s++) p.Levels.Add(new Level { Name = s == 0 ? "PERDHE" : $"KATI {s}", Elev = 3000 * s }); double[] F(double m) => new[] { -600, 0, 60, 0, m, 0.0 };
        p.Results = new() { Cases = new() { "G1" }, Types = new() { "D" }, Combos = new() { new("SGJK1", "SGJK", new[] { 1.0 }) } };
        for (int s = 0; s < 2; s++) { var c = Col($"K{s}", 0, 0, 3000 * s, 3000 * s + 3000, 300, 300); c.Type = "K Ø30"; c.Profile = new() { Kind = ShapeKind.Circle, D = 300 }; p.Elements.Add(c); p.Results.Members[c.Id] = new() { S = new[] { 0, 3000.0 }, F = new() { F(400).Concat(F(-400)).ToArray() } }; }
        var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>()); Assert.All(p.Of(Cat.Column), c => Assert.NotEmpty(c.Rebar)); var ch = Checker.Run(p, r).Where(c => c.Cat == Cat.Column).ToList(); Assert.NotEmpty(ch);
        Assert.Contains(ch, c => c.Status == Status.Fail); Assert.All(ch.SelectMany(c => c.Lines), l => Assert.DoesNotMatch("Infinity|NaN|∞", l.Value + l.Limit + l.Fix)); Assert.All(p.Of(Cat.Column), c => Assert.True(double.IsFinite(c.Req!.AsLong)));
    }

    // ================================================================= F1, F2: forcat e një modeli tjetër

    static Chapter Ch(ReportDoc d, string no) => d.Chapters.Single(c => c.No == no);
    static ReportDoc Report(VkProject p, Urim r) => ReportBuilder.Build(p, r.For(p.Info), new List<ElementCheck>());
    static async Task<(VkProject P, MidasForces F)> Analysed() { var (p, map, fake) = ForceDesignTests.Sent(); var f = await ForceDesignTests.Pull(map, fake); p.Results = f; return (p, f); }

    [Fact]
    public async Task Forces_of_another_model_are_said_everywhere()
    {
        var (p, f) = await Analysed(); var r = ForceDesignTests.Rules(); Assert.True(f.Since(p, r, StructModel.Of(p, r)).Same); Assert.Equal("", f.Since(p, r).Text); Assert.DoesNotContain(Ch(Report(p, r), "8").Blocks.OfType<Verdict>(), v => !v.Ok);
        // çdo e dhënë që ndërron modelin, edhe ato që më parë nuk shiheshin
        void Seen(string what, Action<Urim> set) { var q = ForceDesignTests.Rules(); set(q); Assert.True(f.Since(p, q).Loads, what); } Seen("uji", x => x.WaterDepth = 2); Seen("K0", x => x.SoilK0 = 0.6); Seen("γ e dheut", x => x.SoilGamma = 20); Seen("mbingarkesa", x => x.Surcharge = 15); Seen("TB", x => x.SpectrumTB = 0.1); Seen("TC", x => x.SpectrumTC = 0.9); Seen("TD", x => x.SpectrumTD = 3);
        Seen("rrjeta", x => x.MeshStep = 700); Seen("brinja", x => x.JoistRib = 150); Seen("blloku", x => x.JoistBlock = 400); Seen("shtresa", x => x.JoistTopping = 70); Seen("ag", x => x.SeismicAg = 0.4); Assert.False(f.Since(p, new Urim { SnowS = 0, WindVb = 0, BeamDiaMain = 18 }).Loads);
        // nxitimi i ri: kapitujt 8, 11 dhe përfundimi e thonë, dhe ditari i programit
        var hard = ForceDesignTests.Rules(); hard.SeismicAg = 0.4; var d = Report(p, hard); foreach (var no in new[] { "8", "11", "15" }) Assert.Contains(Ch(d, no).Blocks.OfType<Verdict>(), v => !v.Ok && v.Text.Contains("ridërgo te MIDAS", StringComparison.OrdinalIgnoreCase)); var log = new List<string>(); Pipeline.Detail(p, hard, log); Assert.Contains(log, x => x.Contains("modeli ndryshoi pas analizës"));
        // lloji i soletës: e njëjta konturë dhe trashësi, pesha tjetër
        var s = p.Elements.First(e => e.Cat == Cat.Slab); string was = s.Type; s.Type = Joist; Assert.Equal(new[] { s.Id }, f.Since(p, r).Changed); Assert.True(f.Since(p, r, StructModel.Of(p, r)).Model); s.Type = was; Assert.True(f.Since(p, r, StructModel.Of(p, r)).Same);
    }

    [Fact]
    public async Task The_model_print_ignores_the_order_and_old_files_say_that_they_do_not_know()
    {
        var a = Frame(2); var r = Urim.Default.For(a.Info); string x = MidasMap.PrintOf(StructModel.Of(a, r)); var b = Frame(2); b.Elements.Reverse(); Assert.Equal(x, MidasMap.PrintOf(StructModel.Of(b, r))); b.Elements.First(e => e.Cat == Cat.Beam).H = 550; Assert.NotEqual(x, MidasMap.PrintOf(StructModel.Of(b, r)));
        // skedari i vjetër: pa bazën hapet dhe e thotë; me hartën e të njëjtit dërgim e merr prej saj
        var (p, map, fake) = ForceDesignTests.Sent(); var f = await ForceDesignTests.Pull(map, fake); f.Shapes = new(); f.Basis = f.Print = ""; string dir = Path.Combine(Path.GetTempPath(), "vk-auditi-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            f.Save(dir); var old = MidasForces.Load(dir)!; var rules = ForceDesignTests.Rules(); var s = old.Since(p, rules); Assert.False(s.Known); Assert.Contains("nuk dihet nëse modeli ndryshoi", s.Text); p.Results = old; Assert.Contains(Ch(Report(p, rules), "8").Missing, t => t.Contains("nuk dihet nëse modeli ndryshoi"));
            map.Save(dir); Assert.True(MidasForces.Load(dir)!.Since(p, rules, StructModel.Of(p, rules)).Same); map.When = map.When.AddHours(1); map.Save(dir); Assert.False(MidasForces.Load(dir)!.Since(p, rules).Known);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ================================================================= F6: përfundimi i raportit

    static Verdict Final(VkProject p, Urim r) => Ch(Report(p, r), "15").Blocks.OfType<Verdict>().Last();

    [Fact]
    public async Task The_conclusion_is_good_only_when_every_check_was_made_and_holds()
    {
        var (p, f) = await Analysed(); var r = ForceDesignTests.Rules(); var v = Final(p, r); Assert.True(v.Ok, v.Text);
        // zhvendosjet dhe reaksionet që MIDAS nuk i dha: nuk dihet, pra nuk është në rregull
        var (q, map, fake) = ForceDesignTests.Sent(); fake.Moves = fake.Holds = false; q.Results = await ForceDesignTests.Pull(map, fake); v = Final(q, r); Assert.False(v.Ok); Assert.Contains("zhvendosjet e kateve nuk u morën nga MIDAS (kapitulli 11)", v.Text); Assert.Contains("reaksionet nuk u morën", v.Text); Assert.Contains("(kapitulli 8)", v.Text);
        // masa modale nën 90 %
        f.Modes[0] = f.Modes[0] with { MassX = 80 }; v = Final(p, r); Assert.False(v.Ok); Assert.Contains("masa modale 80.0 % është nën 90 % (kapitulli 10)", v.Text); f.Modes[0] = f.Modes[0] with { MassX = 91 };
        // një kapitull tjetër me një kontroll që nuk plotësohet: tabela thotë cili dhe pse
        fake.Moves = fake.Holds = true; fake.Lost = 0.02 * fake.M.ModelWeight; q.Results = await ForceDesignTests.Pull(map, fake); var c = Ch(Report(q, r), "15"); Assert.Contains("reaksionet nuk barazojnë ngarkesat (kapitulli 8)", c.Blocks.OfType<Verdict>().Last().Text); Assert.Contains(c.Blocks.OfType<Table>(), t => t.Caption.StartsWith("Kontrollet që nuk") && t.Rows.Any(x => x[0].StartsWith("8.")));
    }

    /// <summary>Një kolonë 120x120 në mes dhe tetë 30x30 përreth: ngurtësia rri te qendra, r del shumë më i vogël se ls = √((12² + 10²)/12) = 4.5 m.</summary>
    [Fact]
    public void A_torsionally_flexible_system_does_not_keep_q_3()
    {
        var p = Frame(2, joist: false); foreach (var e in p.Of(Cat.Column)) { e.B = e.H = e.Id.StartsWith("K11") ? 1200 : 300; e.Type = $"K {e.B / 10}x{e.H / 10}"; } var r = new Urim { SnowS = 0, WindVb = 0 }; var v = Ch(Report(p, r), "9").Blocks.OfType<Verdict>().ToList(); Assert.Contains(v, x => !x.Ok && x.Text.Contains("q = 3 kalon 2") && x.Text.Contains("RG-07")); Assert.Contains(v, x => !x.Ok && x.Text.Contains("nuk është e rregullt"));
        // me q = 2 plani i parregullt mbetet i shkruar, por nuk është më gabim; te DCH kufiri është 3
        r.SpectrumQ = 2; v = Ch(Report(p, r), "9").Blocks.OfType<Verdict>().ToList(); Assert.All(v, x => Assert.True(x.Ok, x.Text)); Assert.Contains(v, x => x.Text.Contains("nuk është e rregullt")); r.SpectrumQ = 3; r.Class = Ductility.DCH; Assert.All(Ch(Report(p, r), "9").Blocks.OfType<Verdict>(), x => Assert.True(x.Ok, x.Text));
        // korniza e rregullt: 3.0 · 1.3 = 3.9
        var f = Frame(2, joist: false); r = new Urim { SnowS = 0, WindVb = 0, SpectrumQ = 3.9 }; Assert.All(Ch(Report(f, r), "9").Blocks.OfType<Verdict>(), x => Assert.True(x.Ok, x.Text)); r.SpectrumQ = 4.5; Assert.Contains(Ch(Report(f, r), "9").Blocks.OfType<Verdict>(), x => !x.Ok && x.Text.Contains("kalon 3.9"));
    }

    // ================================================================= F3: efekti i rendit të dytë

    /// <summary>
    /// Dy kate me 1000 kN secili, Vx në bazë <paramref name="vx"/> dhe Vy = 200 kN, q = 3. EX lëviz katin e parë 6 mm dhe të dytin 10 mm, EY gjysmën. Kolona ka My = 100 nga EX, trau 50 (kNm).
    /// </summary>
    static (VkProject P, Urim R) Swaying(double vx)
    {
        var p = Frame(2); var f = new MidasForces { Cases = new() { "G1", "EX", "EY" }, Types = new() { "D", "RS", "RS" }, Combos = new() { new("SIZ1", "SIZ", new[] { 1, 1, 0.3 }), new("SIZ2", "SIZ", new[] { 1, 0.3, 1 }) }, Q = 3, Tiers = new() { new[] { 3000.0, 1000 }, new[] { 6000.0, 1000 } }, Shear = new[] { vx, 200 }, Modes = new() { new(1, 0.6, 95, 0), new(2, 0.5, 0, 95) } };
        double[] Two(params double[] v) => v.Concat(v).ToArray();
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Beam)) { bool col = e.Cat == Cat.Column, up = e.Id.EndsWith("-1"); f.Members[e.Id] = new() { S = new[] { 0, col ? 3000 : (e.P2 - e.P1).Len }, F = new() { Two(col ? -500 : 0, 0, 0, 0, 0, 0), Two(0, 0, 0, 0, col ? 100 : 50, 0), Two(0, 0, 0, 0, 0, col ? 80 : 0) }, D = col ? new() { new double[6], new[] { up ? 6 : 0, 0, 0, up ? 10 : 6, 0, 0.0 }, new[] { 0, up ? 3 : 0, 0, 0, up ? 5 : 3, 0.0 } } : null }; }
        p.Results = f; return (p, new Urim { SnowS = 0, WindVb = 0 }.For(p.Info));
    }

    [Fact]
    public void Second_order_effects_raise_the_seismic_forces_of_their_storey()
    {
        // kati 1: θx = 2000·18/(100·3000) = 0.12, θy = 2000·9/(200·3000) = 0.03; kati 2: V = 100·6/9, θx = 1000·12/(66.7·3000) = 0.06
        var (p, r) = Swaying(100); var t = ForceDesign.Thetas(p); Assert.Equal(2, t.Count); Assert.Equal((2000.0, 0.12, 0.03), (t[0].P, Math.Round(t[0].X, 6), Math.Round(t[0].Y, 6))); Assert.Equal(66.667, t[1].VX, 2); Assert.Equal(0.06, t[1].X, 6);
        ForceDesign.Apply(p, r); double Mb(string id) => p.Elements.First(e => e.Id == id).Req!.Forces!.Max(x => x.Mb); double M(string id) => p.Elements.First(e => e.Id == id).Req!.Beam!.MMax.Max();
        // 1/(1 − 0.12) = 1.136 te kolonat e katit 1 dhe te trarët mbi to; EY dhe kati 2 mbeten
        Assert.Equal(113.6, Mb("K00-0"), 1); Assert.Equal(100, Mb("K00-1"), 1); Assert.Equal(56.8, M("TX00-0"), 1); Assert.Equal(50, M("TX00-1"), 1); Assert.Equal(80, p.Elements.First(e => e.Id == "K00-0").Req!.Forces!.Max(x => x.Mh), 1); Assert.Equal(113.6, ForceDesign.Columns(p).First(x => x.E.Id == "K00-0").Req.Forces!.Max(x => x.Mb), 1);
        var ch = Ch(Report(p, r), "11"); Assert.Contains(ch.Blocks.OfType<Verdict>(), v => v.Ok && v.Text.Contains("0.12 te KATI 1") && v.Text.Contains("1 / (1 − θ)")); var log = new List<string>(); Pipeline.Detail(p, r, log); Assert.Contains(log, x => x.Contains("P-Δ") && x.Contains("1.14 herë"));
        // mbi 0.20 dhe mbi 0.30
        (p, r) = Swaying(48); Assert.Equal(0.25, ForceDesign.Thetas(p)[0].X, 6); Assert.Contains(Ch(Report(p, r), "11").Blocks.OfType<Verdict>(), v => !v.Ok && v.Text.Contains("mbi 0.20")); Assert.Contains("θ = 0.25, kalon 0.20 (kapitulli 11)", Final(p, r).Text); (p, r) = Swaying(38); Assert.Contains(Ch(Report(p, r), "11").Blocks.OfType<Verdict>(), v => !v.Ok && v.Text.Contains("kufirin 0.30"));
        // struktura e ngurtë dhe rezultatet e vjetra: forcat siç janë
        (p, r) = Swaying(130); ForceDesign.Apply(p, r); Assert.Equal(100, Mb("K00-0"), 1); Assert.Same(p.Results!.ColumnRows["K00-0"], p.Elements.First(e => e.Id == "K00-0").Req!.Forces); (p, r) = Swaying(100); p.Results!.Tiers.Clear(); Assert.Empty(ForceDesign.Thetas(p)); ForceDesign.Apply(p, r); Assert.Equal(100, Mb("K00-0"), 1); Assert.Contains(Ch(Report(p, r), "11").Missing, x => x.Contains("θ nuk u llogarit"));
    }

    [Fact]
    public async Task The_weights_of_the_storeys_are_those_of_the_model()
    {
        var (_, map, fake) = ForceDesignTests.Sent(); var m = fake.M; var f = await ForceDesignTests.Pull(map, fake);
        // gjysma e poshtme e katër kolonave 50x50 (4 · 0.25 · 1.5 · 25 = 37.5 kN) është te nyjet e ngulura
        double all = m.ModelWeight + m.Total("G2") + m.Total("G3") + m.Cases.Where(c => c.Type == "L").Sum(c => c.Psi2 * m.Total(c.Name)); Assert.Equal(all - 37.5, f.Tiers.Sum(t => t[1]), 0.5); Assert.Equal(3000, Assert.Single(f.Tiers)[0]);
        double w = f.Tiers.Sum(t => t[1]); Assert.Equal(map.Sd(0.62) * 0.91 * w, f.Shear[0], 0.1); Assert.Equal(map.Sd(0.52) * 0.93 * w, f.Shear[1], 0.1);
    }

    // ================================================================= F4: diafragma e travetave në një drejtim

    [Fact]
    public void The_topping_of_one_way_joists_ties_the_floor_in_its_plane()
    {
        var p = Frame(2); var r = new Urim().For(p.Info); var m = StructModel.Of(p, r); var skin = m.Plates.Where(x => x.Skin).ToList(); Assert.Equal(240, skin.Sum(x => x.Area) / 1e6, 0.5); Assert.All(skin, x => Assert.Equal(50, m.Thicknesses.First(t => t.Id == x.Thk).T)); Assert.All(skin, x => Assert.Equal(0, m.Materials.First(t => t.Id == x.Mat).Gamma));
        // pa peshë dhe pa ngarkesë: çdo gjë mbetet te trarët, asnjë forcë te nyjet që i mban vetëm shtresa
        var off = new Urim { JoistDiaphragm = false }.For(p.Info); var was = StructModel.Of(p, off); Assert.DoesNotContain(was.Plates, x => x.Skin); Assert.Equal(was.ModelWeight, m.ModelWeight, 6); var hard = m.Bars.SelectMany(b => new[] { b.A, b.B }).ToHashSet(); Assert.All(m.NodeLoads.Keys, k => Assert.Contains(k.Node, hard)); Assert.DoesNotContain(m.PlateLoads, x => skin.Any(q => q.Id == x.Plate));
        foreach (var c in was.Cases) Assert.Equal(was.Total(c.Name), m.Total(c.Name), 6); Assert.Equal(was.Bars.Select(b => (b.Id, b.A, b.B)), m.Bars.Select(b => (b.Id, b.A, b.B))); Assert.DoesNotContain(MidasSend.Before(m), x => !x.Ok);
        // travetat te kjo kornizë shkojnë sipas brinjës së shkurtër Y: bora, si shtresat, bie vetëm te trarët sipas X (dhe skajet e tyre)
        P3 At(int n) => m.At(n); bool y5(double y) => Math.Abs(y % 5000) < 1; Assert.All(m.NodeLoads.Keys.Where(k => k.Case is "S" or "G2"), k => Assert.True(y5(At(k.Node).Y), $"{k.Case} te {At(k.Node)}")); Assert.Equal(96, m.Total("S"), 0.1);
        // çdo kolonë e katit arrihet nga shtresa
        foreach (var e in p.Of(Cat.Column)) Assert.Contains(skin, x => x.N.Any(n => (m.At(n) - e.P2).Len < 1));
        // soleta e plotë nuk ndryshon
        var s = Frame(1, joist: false); Assert.Equal(MidasMap.PrintOf(StructModel.Of(s, off)), MidasMap.PrintOf(StructModel.Of(s, r)));
    }

    [Fact]
    public void Holes_and_separate_parts_stay_separate_and_nothing_hangs_on_the_topping()
    {
        // te kati i parë një pusetë 2 × 2 m në mes të fushës së parë dhe një soletë e dytë 5 m larg, me kolonat e saj
        var p = Frame(2); var s = p.Elements.Single(e => e.Id == "S0"); s.Holes.Add(new List<P3> { new(2000, 1500, 3000), new(4000, 1500, 3000), new(4000, 3500, 3000), new(2000, 3500, 3000) }); double x0 = 17000; foreach (var (i, j) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) p.Elements.Add(Col($"L{i}{j}", x0 + 6000 * i, 5000 * j, 0, 3000));
        p.Elements.Add(Beam("LA", x0, 0, x0 + 6000, 0, 3000)); p.Elements.Add(Beam("LB", x0, 5000, x0 + 6000, 5000, 3000)); p.Elements.Add(Beam("LC", x0, 0, x0, 5000, 3000)); p.Elements.Add(Beam("LD", x0 + 6000, 0, x0 + 6000, 5000, 3000)); p.Elements.Add(Slab("S9", Joist, 300, 3000, x0, 0, x0 + 6000, 0, x0 + 6000, 5000, x0, 5000));
        // një kolonë e katit të tretë në mes të një fushe, pa asgjë poshtë: shtresa nuk quhet mbështetje
        p.Elements.Add(Col("KX", 9000, 7500, 6000, 9000)); p.Levels.Add(new Level { Name = "KATI 3", Elev = 9000 }); var m = StructModel.Of(p, new Urim().For(p.Info)); var skin = m.Plates.Where(x => x.Skin && Math.Abs(m.At(x.N[0]).Z - 3000) < 1).ToList(); Assert.Equal(120 - 4 + 30, skin.Sum(x => x.Area) / 1e6, 0.5);
        Assert.DoesNotContain(skin, q => { var c = q.N.Select(n => m.At(n).XY).Aggregate((a, b) => a + b) * (1.0 / q.N.Length); return c.X is > 2050 and < 3950 && c.Y is > 1550 and < 3450; }); var up = Enumerable.Range(0, m.Nodes.Count + 1).ToArray(); int Root(int x) { while (up[x] != x) x = up[x]; return x; } foreach (var q in skin) foreach (int n in q.N) up[Root(n)] = Root(q.N[0]); Assert.Equal(2, skin.Select(q => Root(q.N[0])).Distinct().Count());
        Assert.Contains(m.Issues, i => i.Kind == IssueKind.Error && i.Elems.Contains("KX"));
    }

    // ================================================================= F7: pesha e travetave me brezat e plotë

    [Fact]
    public void Joist_floors_weigh_what_their_concrete_weighs()
    {
        var p = Frame(1); var r = new Urim().For(p.Info); var m = StructModel.Of(p, r); double slab = Vk.Core.Schedule.ConcreteTakeoff.Of(p, r).Where(x => x.Id == "S0").Sum(x => x.Volume) * 25;
        // brinjë 12.5 çdo 62.5 cm dhe shtresë 5 cm: 2.50 kN/m² pa brezat; me brezat mbi 107 m² të pastra soleta peshon më shumë se 300 kN
        Assert.Equal(2.5, Takedown.SlabOwn(SlabKind.JoistOne, 300, null, r), 6); Assert.True(slab > 300, $"{slab:0}"); Assert.Equal(slab + m.Bars.Where(b => b.Cat == Cat.Beam).Sum(b => 0.15 * (m.At(b.A) - m.At(b.B)).Len / 1000 * b.Weight * 25) + 9 * 0.16 * 3 * 25, m.ModelWeight, 0.5); Assert.Equal(slab, m.Total("G1"), 0.5);
        Assert.InRange(m.ModelWeight / m.Concrete, 0.98, 1.02); Assert.Equal(m.Concrete, m.ConcreteAbove, 6);
        // tulla e blloqeve: 7 · 0.25 · 0.8 = 1.40 kN/m² mbi 120 m²
        var brick = new Urim { JoistBrick = true }.For(p.Info); Assert.Equal(m.Total("G1") + 168, StructModel.Of(p, brick).Total("G1"), 0.5);
        // edhe vlerësimi pa MIDAS (NEd i kolonave, ngarkesa e trarëve, tabela e ngarkesave) e mban tullën, jo vetëm modeli
        Assert.Equal(3.9, Takedown.SlabOwn(SlabKind.JoistOne, 300, null, brick), 6); Assert.Equal(3.5 + 1.12, Takedown.SlabOwn(SlabKind.JoistCross, 300, null, brick), 6);
        double N(Urim u) => Takedown.Of(p, u).Values.Max(); Assert.True(N(brick) > N(r) + 1);
    }

    [Fact]
    public void Joist_concrete_counts_the_distribution_ribs_that_the_plan_draws()
    {
        double V(VkProject p, double w) => Vk.Core.Schedule.ConcreteTakeoff.Of(p, new Urim { JoistDistWidth = w }.For(p.Info)).Where(x => x.Id == "S0").Sum(x => x.Volume);
        // 4 panele me dritë 4.70 m: nga një brinjë shpërndarëse, 8 shirita blloqesh 50 cm × 25 cm; 10 cm më e gjerë = 4 · 8 · 0.5 · 0.25 · 0.1 = 0.40 m³
        double v = V(Frame(1), 200); Assert.Equal(0.40, V(Frame(1), 300) - v, 0.01);
        // e njëjta ndërtesë e kthyer me kënd: edhe drita 4.50–4.75 m e ka brinjën; blloqet e skajit priten, prandaj rripat janë pak më shumë se 8
        Assert.InRange(V(PitTests.Turned(Frame(1), 20), 300) - V(PitTests.Turned(Frame(1), 20), 200), 0.39, 0.47);
    }

    [Fact]
    public void The_weight_check_leaves_the_raft_out()
    {
        var p = Frame(1); p.Elements.Add(new Element { Id = "R", Mark = "R", Cat = Cat.Foundation, Type = "Radier 60", B = 600, Outline = new() { new(-500, -500, 0), new(12500, -500, 0), new(12500, 10500, 0), new(-500, 10500, 0) } }); var m = StructModel.Of(p, new Urim().For(p.Info)); Assert.Equal(13 * 11 * 0.6 * 25, m.GroundWeight, 5.0);
        var (v, w) = m.WeightCheck; Assert.Equal(m.ModelWeight - m.GroundWeight, w, 6); Assert.True(v < 0.4 * m.Concrete); Assert.Contains(MidasSend.Before(m), x => x.Ok && x.Text.StartsWith("Pesha pa themelet"));
        // një kat 10 % më i lehtë: me radierin brenda ndryshimi del nën 5 %, pa të shihet
        m.ConcreteAbove = w / 0.9; Assert.Contains(MidasSend.Before(m), x => !x.Ok && x.Text.StartsWith("Pesha"));
    }

    // ================================================================= F9: era si veprim shoqërues

    [Fact]
    public void Wind_also_accompanies_the_live_load_and_the_snow()
    {
        var p = Frame(1); var m = StructModel.Of(p, new Urim { SnowS = 1, WindVb = 25 }.For(p.Info)); var l = m.Combos.Where(c => c.Kind == "SGJK").Select(c => c.Parts.ToDictionary(x => x.Case, x => x.F)).ToList(); string q = m.Cases.First(c => c.Type == "L").Name; double psi = m.Cases.First(c => c.Name == q).Psi0;
        foreach (string w in new[] { "WX", "WY" }) foreach (int s in new[] { 1, -1 })
        {
            Assert.Single(l, c => c.GetValueOrDefault(w) == 1.5 * s && c["G1"] == 1.35 && Math.Abs(c[q] - 1.5 * psi) < 1e-3 && c["S"] == 0.75); Assert.Single(l, c => c.GetValueOrDefault(w) == 1.5 * s && c["G1"] == 1);
            Assert.Single(l, c => c.GetValueOrDefault(w) == 0.9 * s && c["G1"] == 1.35 && c[q] == 1.5 && c["S"] == 0.75); Assert.Single(l, c => c.GetValueOrDefault(w) == 0.9 * s && c["G1"] == 1.35 && Math.Abs(c[q] - 1.5 * psi) < 1e-3 && c["S"] == 1.5);
        }
        Assert.Equal(2 + 8 + 8, l.Count); Assert.Equal(1 + 8 + 4, StructModel.Of(p, new Urim { SnowS = 0, WindVb = 25 }.For(p.Info)).Combos.Count(c => c.Kind == "SGJK")); Assert.Equal(2, StructModel.Of(p, new Urim { SnowS = 1, WindVb = 0 }.For(p.Info)).Combos.Count(c => c.Kind == "SGJK"));
    }

    // ================================================================= F10: tërmeti dhe era sipas akseve të godinës

    static VkProject Turned(double deg) { var p = Frame(2, joist: false); foreach (double x in new[] { 0.0, 6000, 12000 }) p.Grids.Add(new Grid { Name = $"{x / 6000 + 1:0}", A = new(x, -1000), B = new(x, 11000) }); foreach (double y in new[] { 0.0, 5000, 10000 }) p.Grids.Add(new Grid { Name = "ABC"[(int)(y / 5000)].ToString(), A = new(-1000, y), B = new(13000, y) }); ModelFrame.Move(p, deg * Math.PI / 180, new P2(0, 0)); return p; }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.2, 0)]
    [InlineData(30, 30)]
    [InlineData(-20, -20)]
    [InlineData(45, 45)]
    [InlineData(90, 0)]
    [InlineData(110, 20)]
    public void The_earthquake_and_the_wind_follow_the_grid(double deg, double axis)
    {
        var p = Turned(deg); var r = new Urim().For(p.Info); var m = StructModel.Of(p, r); Assert.Equal(axis, m.Axis, 2); string json = MidasExport.Tables(m, r).Single(t => t.Path.EndsWith("SPLC")).Json.Replace(" ", ""); foreach (double a in new[] { axis, axis + 90 }) Assert.Contains($"\"ANGLE\":{a.ToString(System.Globalization.CultureInfo.InvariantCulture)},", json);
        // era: 12 × 10 m; forca shkon sipas aksit dhe ka vlerën e godinës së pakthyer
        var o = StructModel.Of(Turned(0), r); P2 Sum(StructModel x, string c) => x.NodeLoads.Where(k => k.Key.Case == c).Aggregate(new P2(0, 0), (s, k) => s + k.Value.XY); bool turn = deg is 90 or 110; var (wx, wy) = turn ? ("WY", "WX") : ("WX", "WY"); double t = axis * Math.PI / 180;
        var (ax, ay) = (Sum(m, "WX"), Sum(m, "WY")); Assert.Equal(Sum(o, wx).Len, ax.Len, 0.3); Assert.Equal(Sum(o, wy).Len, ay.Len, 0.3); Assert.True((ax.Unit - new P2(Math.Cos(t), Math.Sin(t))).Len < 0.01); Assert.True((ay.Unit - new P2(-Math.Sin(t), Math.Cos(t))).Len < 0.01);
        // përdredhja rastësore: 5 % e gjerësisë së godinës, jo e kutisë së saj në plan
        double Mz(StructModel x, string c) => x.NodeLoads.Where(k => k.Key.Case == c).Sum(k => { var q = x.At(k.Key.Node); return (q.X * k.Value.Y - q.Y * k.Value.X) / 1000; }); Assert.Equal(Mz(o, turn ? "TY" : "TX"), Mz(m, "TX"), Math.Abs(Mz(o, "TX")) * 0.02); Assert.Equal(Mz(o, turn ? "TX" : "TY"), Mz(m, "TY"), Math.Abs(Mz(o, "TY")) * 0.02);
    }

    [Fact]
    public void Displacements_and_masses_are_read_along_the_grid()
    {
        // akset 30°: MIDAS i jep vlerat sipas X dhe Y të planit, pa shenjë te spektri
        double c = Math.Cos(Math.PI / 6), s = 0.5; var f = new MidasForces { Axis = 30, Cases = new() { "G1", "EX", "EY", "TX" }, Types = new() { "D", "RS", "RS", "E" }, Modes = new() { new(1, 0.6, 60, 20), new(2, 0.5, 22.5, 67.5), new(3, 0.4, 0, 0) } };
        f.Members["K"] = new() { S = new[] { 0, 3000.0 }, F = f.Cases.Select(_ => new double[12]).ToList(), D = new() { new double[6], new[] { 0, 0, 0, 10 * c, 10 * s, 0 }, new[] { 0, 0, 0, 8 * s, 8 * c, 0 }, new[] { 0, 0, 0, -2 * s, 2 * c, 0 } } }; MidasForces.Turn(f);
        var d = f.Members["K"].D!; Assert.Equal(10, d[1][3], 2); Assert.Equal(0, d[1][4], 0.1); Assert.Equal(0, d[2][3], 0.1); Assert.Equal(8, d[2][4], 2); Assert.Equal(0, d[3][3], 2); Assert.Equal(2, d[3][4], 2);
        Assert.Equal(80, f.Modes[0].MassX, 1); Assert.Equal(0, f.Modes[0].MassY, 1); Assert.Equal(0, f.Modes[1].MassX, 1); Assert.Equal(90, f.Modes[1].MassY, 1);
    }

    [Theory]
    [InlineData(45, 10, 8)]
    [InlineData(45, 8, 10)]
    [InlineData(-45, 10, 8)]
    [InlineData(40, 10, 8)]
    [InlineData(20, 10, 8)]
    public void The_modes_of_a_building_at_45_degrees_are_split_between_its_axes(double deg, double ex, double ey)
    {
        // forma 1 (0.6 s) lëkund sipas aksit që zhvendoset më shumë, forma 2 (0.5 s) pingul; të dyja me nga një formë të lartë. MIDAS i jep masat sipas X dhe Y të planit
        double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); static double Sq(double v) => v * v; bool x1 = ex > ey; MidasMode M(int no, double t, double mass, bool x) => new(no, t, mass * Sq(x ? c : s), mass * Sq(x ? s : c));
        var f = new MidasForces { Axis = deg, Cases = new() { "EX", "EY" }, Types = new() { "RS", "RS" }, Modes = new() { M(1, 0.6, 87, x1), M(2, 0.5, 86, !x1), M(3, 0.2, 10.5, x1), M(4, 0.17, 11.1, !x1) } };
        f.Members["K"] = new() { S = new[] { 0, 3000.0 }, F = f.Cases.Select(_ => new double[12]).ToList(), D = new() { new[] { 0, 0, 0, Math.Abs(ex * c), Math.Abs(ex * s), 0 }, new[] { 0, 0, 0, Math.Abs(ey * s), Math.Abs(ey * c), 0 } } }; MidasForces.Turn(f);
        Assert.Equal(new[] { x1 ? 87 : 0, x1 ? 0 : 86, x1 ? 10.5 : 0, x1 ? 0 : 11.1 }, f.Modes.Select(m => Math.Round(m.MassX, 1))); Assert.Equal(new[] { x1 ? 0 : 87, x1 ? 86 : 0, x1 ? 0 : 10.5, x1 ? 11.1 : 0 }, f.Modes.Select(m => Math.Round(m.MassY, 1)));
    }

    [Fact]
    public void A_drawing_with_axes_in_two_directions_takes_the_longer_ones()
    {
        var p = Turned(0); Assert.Equal(0, StructModel.AxisOf(p)); p.Grids.Add(new Grid { Name = "D1", A = new(20000, 0), B = new(40000, 11547) }); Assert.Equal(0, StructModel.AxisOf(p)); p.Grids.Clear(); Assert.Equal(0, StructModel.AxisOf(p));
        // aksi harkor nuk ka drejtim
        p.Grids.Add(new Grid { Name = "R", A = new(0, 0), B = new(9000, 4000), C = new P2(0, 9000) }); Assert.Equal(0, StructModel.AxisOf(p));
    }

    // ================================================================= F8, F11, F12: çfarë thotë raporti për kufijtë e analizës

    [Fact]
    public async Task The_report_says_what_the_analysis_leaves_out()
    {
        var (p, f) = await Analysed(); var r = ForceDesignTests.Rules(); var d = Report(p, r); string Text(string no) => string.Join("\n", Ch(d, no).Blocks.OfType<Para>().Select(x => x.Text)); Assert.Contains("5.1.3", Text("5")); Assert.Contains("25 % më e madhe", Text("11"));
        // pesha sizmike te kapitulli 6 është ajo e modelit të dërguar, e njëjta me atë të forcës prerëse në bazë dhe të θ
        var t = Ch(d, "6").Blocks.OfType<Table>().Single(x => x.Caption.StartsWith("Masa sizmike")); Assert.Equal(f.Tiers.Count + 1, t.Rows.Count); Assert.Equal(Num.F(Math.Round(f.Tiers.Sum(x => x[1])), "0"), t.Rows[^1][2].Replace(" ", "").Replace("\u00a0", "").Replace("\u202f", "")); Assert.Contains("modeli i analizës", t.Caption);
    }
}
