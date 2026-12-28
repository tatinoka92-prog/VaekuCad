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
}
