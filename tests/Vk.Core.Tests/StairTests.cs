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

    // ------------------------------------------------------------------ çka programi nuk e projekton ose nuk e mban asgjë

    static VkProject Flight(string type, double land, bool slab, double t = 180, bool beam = false)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } }; const double L = 9 * 280; static List<P3> O(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
        p.Levels.Add(new Level { Name = "0", Elev = 0 }); p.Levels.Add(new Level { Name = "1", Elev = 1700 });
        p.Elements.Add(new Element { Id = "F", Cat = Cat.Foundation, Type = "Radier", B = 600, Outline = O(0, -2000, -2000, 1500, 4000) });
        p.Elements.Add(new Element { Id = "H1", Cat = Cat.Stair, Mark = "SHK1", Type = type, B = t, Steps = 10, P1 = new P3(0, 600, 0), P2 = new P3(L, 600, 1700), Outline = O(0, 0, 0, L, 1200) });
        if (land > 0)
        {
            p.Elements.Add(new Element { Id = "H2", Cat = Cat.Stair, Mark = "SHK1", Type = type, B = t, P1 = new P3(L, 0, 1700), P2 = new P3(L, 1200, 1700), Outline = O(1700, L, 0, L + land, 1200) });
            p.Elements.Add(new Element { Id = "W", Cat = Cat.Wall, Type = "MUR", B = 200, H = 1700, P1 = new P3(L + land + 100, -500, 0), P2 = new P3(L + land + 100, 2000, 0) });
        }
        if (slab) p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "Soletë", B = 200, Outline = O(1700, L, -2000, L + 4000, 4000) });
        if (beam) p.Elements.Add(new Element { Id = "T", Cat = Cat.Beam, Type = "TRA", B = 300, H = 500, P1 = new P3(L + 150, -500, 1700), P2 = new P3(L + 150, 2000, 1700) });
        return p;
    }

    [Fact]
    public void Straight_path_that_cannot_hold_the_risers_is_a_winder_stair_not_a_steep_flight()
    {
        // 15 ngritje në 1.62 m (Revit: krah me shkelës të kthyer, vija e ecjes e drejtë): shkelësi do dilte 11.6 cm
        var p = Flight("Shkallë monolite 18", 1400, false); var h = p.Elements.First(e => e.Id == "H1");
        h.Steps = 15; h.P2 = new P3(1620, 600, 2700);
        Assert.Equal(Vk.Core.Analysis.StairForm.Kthyer, Vk.Core.Analysis.StairForms.Of(h));
        Assert.Empty(StairDesign.Run(p, R).SelectMany(c => c.Flights));
        var c = Assert.Single(Checker.Run(p, R), x => x.Cat == Cat.Stair);
        Assert.Equal(Status.Fail, c.Status); Assert.Contains(c.Lines, l => l.Name == "Shkalla e pa projektuar" && l.Value.Contains("kthyer") && l.Fix.Contains("ngritje"));
        // shkelësi 21 cm (shkallë shërbimi) mbetet krah i drejtë
        h.P2 = new P3(14 * 210, 600, 2700);
        Assert.Equal(Vk.Core.Analysis.StairForm.Monolit, Vk.Core.Analysis.StairForms.Of(h));
    }

    /// <summary>Helikoidalja pa hark në kontur nuk lexohet; konsoli dhe tërthorja llogariten, por pa mur anash nuk kanë ku të mbahen.</summary>
    [Theory]
    [InlineData("Shkallë konsol 16", "Mbështetja e shkelësve")] [InlineData("Shkallë tërthore 16", "Mbështetja në të dy anët")] [InlineData("Shkallë helikoidale 20", "Shkalla e pa projektuar")]
    public void Stair_form_that_cannot_stand_or_be_read_is_red_not_silent(string type, string why)
    {
        var p = Flight(type, 1400, false); var c = Assert.Single(Checker.Run(p, R), x => x.Cat == Cat.Stair && x.Ids.Contains("H1")); Assert.Equal(Status.Fail, c.Status); Assert.Contains(c.Lines, l => l.Name == why && !l.Ok);
        Assert.DoesNotContain(Checker.Run(Flight("Shkallë monolite 18", 1400, false), R), x => x.Lines.Any(l => l.Name == "Shkalla e pa projektuar"));
    }

    [Fact]
    public void Flight_with_nothing_at_its_top_is_red_and_keeps_the_full_moment()
    {
        var free = StairDesign.Run(Flight("Shkallë monolite 18", 0, false), R).Single().Flights.Single(); Assert.True(free.F.Upper.Missing); Assert.False(free.MonoHi); Assert.Equal(free.M0, free.MSpan, 6); Assert.InRange(free.M0, 27, 31);
        Assert.Contains(free.Checks, x => !x.Ok && x.Name == "Mbështetja e krahut");
        var on = StairDesign.Run(Flight("Shkallë monolite 18", 0, true), R).Single().Flights.Single(); Assert.True(on.MonoHi); Assert.Equal(0.8 * on.M0, on.MSpan, 6); Assert.DoesNotContain(on.Checks, x => x.Name == "Mbështetja e krahut");
        // vetëm tra te skaji: mbështetje e vërtetë, por pa vazhdimësi
        var tr = StairDesign.Run(Flight("Shkallë monolite 18", 0, false, beam: true), R).Single().Flights.Single(); Assert.False(tr.F.Upper.Missing); Assert.StartsWith("tra", tr.F.Upper.Rest); Assert.Equal(tr.M0, tr.MSpan, 6); Assert.DoesNotContain(tr.Checks, x => x.Name == "Mbështetja e krahut");
    }

    [Fact]
    public void Knee_on_a_short_landing_is_measured_and_turned_down()
    {
        foreach (double land in new[] { 350.0, 700, 1400 })
        {
            var f = StairDesign.Run(Flight("Shkallë monolite 20", land, false, 200), R).Single().Flights.Single(); var b = f.Bars[0]; var row = f.Checks.Single(x => x.Name.StartsWith("Gjunjët"));
            _o.WriteLine($"{land}: {f.Knee.Got:0} / {f.Knee.Need:0}  {string.Join(" ", b.Path.Select(q => $"{q.X:0},{q.Y:0}"))}"); Assert.Equal(f.Knee.Got >= f.Knee.Need - 5, row.Ok);
            Assert.All(b.Path, q => Assert.True(q.X <= 9 * 280 + land - 25));             if (land > 1000) Assert.True(row.Ok); if (land < 400) Assert.False(row.Ok); if (land > 400) Assert.Equal(land < 1000, b.Path[^1].Y < b.Path[^2].Y - 50);
        }
    }

    /// <summary>Shpërndarëset ndjekin pjesën e pjerrët të kryesores edhe kur skajet e saj ndryshojnë: pushim i shkurtër me këmbë, ose fare pa vend (dy pika).</summary>
    [Theory]
    [InlineData(120, false)] [InlineData(350, false)] [InlineData(700, false)] [InlineData(1400, false)] [InlineData(0, true)]
    public void The_distribution_bars_follow_the_slope(double land, bool beam)
    {
        var p = Flight("Shkallë monolite 18", land, false, beam: beam);
        var sc = StairDesign.Run(p, R).Single(); var f = sc.Flights.Single(); var (a, b) = f.Slope(); var u = new P2(f.F.G, f.F.R).Unit; _o.WriteLine($"{f.Bars[0].Path.Count} pika: {string.Join(" ", f.Bars[0].Path.Select(q => $"{q.X:0},{q.Y:0}"))}");
        if (land == 120) Assert.Equal(2, f.Bars[0].Path.Count); Assert.True((b - a).Len > 2000); Assert.True((b - a).Unit.Dot(u) > 0.999);
        Assert.Equal(land is > 0 and < 300, f.Checks.Any(k => k.Name == "Pushimi përtej krahut" && !k.Ok));
        foreach (var s in StairSheet.All(p, R, new() { sc }, () => "K-SH-01", new List<string>())) Assert.NotEmpty(s.Build(p.Info).Items);
    }
}
