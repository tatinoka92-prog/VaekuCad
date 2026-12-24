using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Shkallët: njohja e krahëve dhe pushimeve, projektimi EC2, gjunjët me kryqëzim, tipet dhe fletët K-SH.</summary>
public class StairTests
{
    readonly ITestOutputHelper _o;
    public StairTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    [Fact]
    public void Demo_U_stair_is_recognised_and_designed()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        var cases = StairDesign.Run(p, R, log);
        foreach (var l in log) _o.WriteLine(l);
        foreach (var sc in cases)
        {
            _o.WriteLine($"{sc.Title} ×{sc.Same} [{string.Join(",", sc.Levels)}] kg={sc.Weight:0}");
            foreach (var f in sc.Flights)
            {
                _o.WriteLine($"  {f.Cut}: n={f.F.N} r={f.F.R:0} g={f.F.G:0} B={f.F.B:0} t={f.F.T} {f.F.Lower.Name}({f.F.Lower.T},{f.F.Lower.Depth:0},{f.F.Lower.Support}) → {f.F.Upper.Name}({f.F.Upper.T},{f.F.Upper.Depth:0},{f.F.Upper.Support}) " +
                             $"L={f.L:0} pF={f.PFlight:0.0} pL={f.PLanding:0.0} M0={f.M0:0.0} Ms={f.MSpan:0.0} V={f.VEd:0.0}/{f.VRdc:0.0} l/d={f.LdActual:0.0}/{f.LdLimit:0.0}");
                foreach (var b in f.Bars) _o.WriteLine($"     ({b.Nr}) {b.Name}: {b.Count}Ø{b.Dia}/{b.Spacing} L={b.Length} [{b.Text}]");
                foreach (var c in f.Checks) _o.WriteLine($"     {(c.Ok ? "✓" : "✗")} {c.Name}: {c.Value} ({c.Limit})");
            }
            foreach (var b in sc.LandingBars) _o.WriteLine($"   ({b.Nr}) {b.Name}: {b.Count}Ø{b.Dia}/{b.Spacing} L={b.Length}");
            foreach (var w in sc.Warnings) _o.WriteLine("   ! " + w);
        }
        Assert.NotEmpty(cases);
        Assert.All(cases, c => Assert.Equal(2, c.Flights.Count));
        Assert.Equal(5, cases.Sum(c => c.Same));
    }

    [Fact]
    public void Knees_cross_and_anchor_and_all_bars_have_round_lengths()
    {
        var p = Demo.Plans();
        var cases = StairDesign.Run(p, R);
        foreach (var sc in cases)
            foreach (var fd in sc.Flights)
            {
                var f = fd.F;
                // kryesoret poshtë: nga pllaka e poshtme deri përtej gjurit të sipërm, ku kryqëzohen me ≥ lbd pas pikës së faqeve
                var main = fd.Bars[0];
                Assert.StartsWith("kryesoret", main.Name);
                Assert.True(main.Path.Count >= 3, "kryesoret me thyerje te gjuri konveks");
                var end = main.Path[^1];
                double zu = f.Z1 - f.Z0;
                Assert.True(end.Y > zu - f.Upper.T, $"{sc.Mark} {fd.Cut}: kryesoret mbarojnë brenda pllakës së sipërme ({end.Y:0} > {zu - f.Upper.T:0})");
                Assert.True(end.X > f.Lh, $"{sc.Mark} {fd.Cut}: kryesoret kalojnë gjurin e sipërm");
                // hekuri sipër te gjuri i poshtëm vazhdon në krah ≥ lbd
                var tl = fd.Bars.First(b => b.Name.StartsWith("sipër te gjuri i poshtëm"));
                Assert.True(tl.Path.Max(q => q.X) > fd.Lbd * f.CosA * 0.9, "hekuri sipër hyn në krah");
                foreach (var b in fd.Bars)
                {
                    Assert.Equal(0, b.Length % 50);
                    Assert.True(b.Length <= 12000);
                    Assert.True(b.Count > 0);
                }
                // hapi i kryesoreve: s ≤ min(2t, 250), shpërndarëset ≥ 20 %
                Assert.True(fd.SB <= Math.Min(2 * f.T, 250) + 0.1);
                Assert.True(Urim.Area(fd.DiaD) * 1000 / fd.SD >= 0.2 * fd.AsProvB - 1);
                Assert.True(fd.AsProvB >= fd.AsReq - 1);
            }
    }

    [Fact]
    public void Stair_sheets_checks_and_live_editor()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        var all = Pipeline.StairSheets(p, R, log);
        foreach (var l in log) _o.WriteLine(l);
        Assert.All(all, s => Assert.StartsWith("K-SH-", s.Code));
        // fleta e prerjeve në lartësi (vertikale) del para fletëve të armimit
        Assert.Contains("PRERJET NË LARTËSI", all[0].Title);
        var sheets = all.Where(s => s.Title.Contains("ARMIMI")).ToList();
        Assert.Equal(StairDesign.Run(p, R).Count, sheets.Count);
        Assert.Equal(all.Count - 1, sheets.Count);
        Assert.All(sheets, s => Assert.Equal(Formats.A2H.Name, s.Format.Name));
        Assert.DoesNotContain(sheets.SelectMany(s => s.Warnings), w => w.Contains("nxë"));
        Assert.Empty(Pipeline.StairSheets(p, R, new List<string>(), heights: false).Where(s => !s.Title.Contains("ARMIMI")));
        var info = new ProjectInfo { Object = "PROVË" };
        var d = sheets[0].Build(info);
        Assert.Contains(d.Items, x => x.Ref is { } r0 && r0.StartsWith("shkallë:"));
        // pa etiketa "Ø8/0" (shtesat te gjunjët numërohen, pa hap)
        Assert.DoesNotContain(d.Items.OfType<Text>(), t => t.S.Contains("/0 ") || t.S.EndsWith("/0"));

        // kontrolli: një rresht për çdo krah, të gjithë kalojnë në demo
        var checks = Checker.Run(p, R, Cat.Stair);
        Assert.Equal(StairDesign.Run(p, R).Sum(c => c.Flights.Count), checks.Count);
        Assert.All(checks, c => Assert.Equal(Cat.Stair, c.Cat));
        Assert.All(checks, c => Assert.True(c.Lines.All(l => l.Ok), c.Mark + ": " + string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Name))));

        // redaktori live: kliko krahun → ndrysho kryesoret → rillogaritet; ruaj → p.Manual; fshi → kthehet
        var flight = p.Of(Cat.Stair).First(e => Math.Abs(e.P2.Z - e.P1.Z) > 100 && e.P1.Z >= -1);
        var s = RebarEditor.Open(p, R, "shkallë:" + flight.Id)!;
        Assert.NotNull(s);
        var v0 = s.View;
        _o.WriteLine($"{v0.Title} | {v0.Section} | {v0.Where}");
        foreach (var fl in v0.Fields) _o.WriteLine($"  {fl.Key} = {fl.Value} ({fl.Auto})");
        Assert.StartsWith("SHKALLA", v0.Title);
        Assert.Contains(v0.Fields, x => x.Key == "kryesoret" && x.Auto.StartsWith("Ø"));
        Assert.NotNull(v0.Preview);
        var v1 = s.Update(new Dictionary<string, string> { ["kryesoret"] = "Ø16/20" });
        Assert.Contains(v1.Checks, c => c.Name.Contains("As") || c.Name.Contains("hapi"));
        s.Commit();
        Assert.Contains(p.Manual.Edits, m => m.Kind == StairDesign.Kind);
        var after = StairDesign.Run(p, R).First(c => c.Ids.Contains(flight.Id));
        Assert.All(after.Flights, fd => { Assert.Equal(16, fd.DiaB); Assert.Equal(200, fd.SB); Assert.True(fd.Manual); });
        var s2 = RebarEditor.Open(p, R, "shkallë:" + flight.Id)!;
        s2.Update(new Dictionary<string, string>());
        s2.Commit();
        var back = StairDesign.Run(p, R).First(c => c.Ids.Contains(flight.Id));
        Assert.All(back.Flights, fd => Assert.False(fd.Manual));
    }
}
