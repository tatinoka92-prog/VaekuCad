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
}
