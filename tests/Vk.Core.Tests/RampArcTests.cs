using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Rampat me hark: rruga e vetme R1→R6, rrezet, hekuri radial dhe sipas harkut, makina te kthesa, mbushja, plani dhe 3D.</summary>
public class RampArcTests
{
    readonly ITestOutputHelper _o;
    public RampArcTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    /// <summary>I njëjti garazh i pasqyruar në X: rampat kthehen majtas në vend të djathtas.</summary>
    static VkProject Mirrored()
    {
        var p = Demo.RampLoop(); static P3 M(P3 q) => new(-q.X, q.Y, q.Z);
        foreach (var e in p.Elements)
        {
            e.P1 = M(e.P1); e.P2 = M(e.P2); e.Outline = e.Outline.Select(M).Reverse().ToList();
            if (e.Path is { } path) e.Path = path.Select(M).ToList();
        }
        foreach (var g in p.Grids) { g.A = new P2(-g.A.X, g.A.Y); g.B = new P2(-g.B.X, g.B.Y); }
        return p;
    }

    /// <summary>Garazhi me mure të paplota (skaje pa mur te harku R3 dhe te R2) dhe vetëm rampa R2 në ajër, pa mure e pa fqinjë.</summary>
    internal static VkProject[] Faulty()
    {
        var p = Demo.RampLoop();
        var arc = p.Elements.Single(e => e.Cat == Cat.Wall && e.Path is not null && e.P1.Z == -6000 && e.P1.Y < 0);
        arc.Path = arc.Path!.Where(q => Math.Atan2(q.Y, q.X) * 180 / Math.PI > -66).ToList(); arc.P1 = arc.Path[0];
        var inner = p.Elements.Single(e => e.Cat == Cat.Wall && e.Type == "MUR 25" && e.P1.Z == -6000); inner.P2 = new P3(inner.P2.X, 6500, inner.P2.Z);
        var q0 = Demo.RampLoop(); var ramps = q0.Elements.Where(RampDesign.IsRamp).ToList();
        q0.Elements.RemoveAll(e => e.Cat == Cat.Wall || e != ramps[1] && RampDesign.IsRamp(e));
        return new[] { p, q0 };
    }

    void Print(IEnumerable<RampCase> cases)
    {
        foreach (var c in cases)
        {
            _o.WriteLine($"{c.Mark} {(c.Arc is null ? "e drejtë" : "hark")} i={c.SlopeText} {c.SchemeName} {c.LoName} / {c.HiName} mbushje={c.Fill:0} lirë={c.FreeRun:0}");
            foreach (var x in c.Checks.Where(x => !x.Ok)) _o.WriteLine($"  ✗ {x.Name}: {x.Value} ({x.Limit})");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Consecutive_ramps_are_one_route_with_a_steady_slope(bool left)
    {
        var p = left ? Mirrored() : Demo.RampLoop(); var all = RampDesign.Run(p, R); Print(all);
        Assert.Equal(new[] { "R1", "R2", "R3", "R4", "R5", "R6" }, all.Select(c => c.Mark).ToArray());
        Assert.Equal(new[] { "9.5", "18", "9.5", "9.5", "18", "9.5" }, all.Select(c => c.SlopeText).ToArray());
        Assert.All(all, c => Assert.All(c.Prof.Segs, s => Assert.True(s.I > 0, $"{c.Mark} ka pjerrësi negative")));
        // dy rrugë me nga tri rampa; mes tyre kati −3.00
        foreach (int k in new[] { 0, 3 })
        {
            Assert.Null(all[k].Low); Assert.Same(all[k + 1], all[k].High); Assert.Same(all[k + 2], all[k + 1].High); Assert.Null(all[k + 2].High);
            Assert.Equal(RampEnd.Ramp, all[k].EndHi); Assert.Equal(RampEnd.Ramp, all[k + 1].EndLo); Assert.Equal(RampEnd.Slab, all[k + 2].EndHi);
        }
        Assert.All(all.Where(c => c.Arc is not null), c => Assert.Equal(left, c.InnerLeft));
        // R1 mbi radier me mbushje, harqet e tjera radiale me brez brenda, të drejtat mbi dy muret
        Assert.Equal(RampScheme.Ground, all[0].Scheme); Assert.InRange(all[0].Fill!.Value, 350, 450);
        Assert.All(all.Skip(1), c => { Assert.Equal(RampScheme.Transverse, c.Scheme); Assert.Null(c.Fill); Assert.Equal(c.Arc is not null, c.Band is not null); });
        Assert.All(all, c => Assert.False(c.Fail, c.Mark + ": " + string.Join("; ", c.Checks.Where(x => !x.Ok).Select(x => x.Name))));
    }

    [Fact]
    public void Arc_is_read_from_the_outline_and_measured_along_the_middle_line()
    {
        var c = RampDesign.Shapes(Demo.RampLoop(), R)[2]; var a = c.Arc!;
        Assert.Equal(4000, a.Rm, 0); Assert.Equal(5000, c.B, 0); Assert.Equal(90, Math.Abs(a.Sweep) * 180 / Math.PI, 1);
        Assert.InRange(c.Lh, Math.PI / 2 * 4000 - 10, Math.PI / 2 * 4000 + 10);
        Assert.Equal(1500, c.Radius(c.At(1500)), 6); Assert.Equal(6500.0 / 4000, c.Stretch(c.At(6500)), 6);
        // fillimi është poshtë: (4000, 0), mbarimi lart: (0, −4000)
        Assert.True((c.PlanAt(0, 0) - new P2(4000, 0)).Len < 20); Assert.True((c.PlanAt(c.Lh, 0) - new P2(0, -4000)).Len < 20);
        Assert.True(c.UpAt(0).Dot(new P2(0, -1)) > 0.99 && c.UpAt(c.Lh).Dot(new P2(-1, 0)) > 0.99);
    }

    [Fact]
    public void Every_curved_bar_has_its_own_radius_and_length()
    {
        var p = Demo.RampLoop(); var c = RampDesign.Run(p, R)[2];
        foreach (var b in c.Bars) _o.WriteLine($"({b.Nr}) {b.Name}: {b.Count}Ø{b.Dia}/{b.Spacing} L={b.Length:0} [{b.Text}] {b.Note}");
        var curved = c.Bars.Where(b => b.Runs is not null).ToList();
        Assert.True(curved.Count >= 4);
        foreach (var b in curved)
        {
            Assert.Equal(b.Count, b.Runs!.Count);
            Assert.All(b.Runs, x => { Assert.True(x.Length <= R.MaxBarLength); Assert.Equal(0, x.Length % 50, 6); Assert.InRange(x.R, 1500, 6500); });
            var byR = b.Runs.OrderBy(x => x.R).ToList();
            Assert.True(byR.Zip(byR.Skip(1)).All(z => z.Second.Length >= z.First.Length), "shufra me rreze më të madhe është më e shkurtër");
            // gjatësia ndjek harkun e vet (jo vijën e mesit)
            Assert.All(byR, x => Assert.True(x.Length >= x.R * Math.PI / 2 - 200, $"R {x.R:0}: L {x.Length:0}"));
        }
        // shufrat radiale: hapi matet te harku i jashtëm, te i brendshmi mbeten ≥ 5 cm
        var radial = c.Bars.Where(b => b.Name.StartsWith("kryesoret poshtë (radiale")).ToList();
        Assert.Equal(2, radial.Count);
        Assert.True(Math.Abs(radial[0].Count - radial[1].Count) <= 1, "çdo e dyta ndalet para harkut të brendshëm");
        Assert.InRange(6500 * Math.PI / 2 / radial.Sum(b => b.Count), c.SM * 0.9, c.SM * 1.02);
        Assert.True(c.InnerGap >= 50);
    }

    [Fact]
    public void Quantities_and_cutting_use_the_true_length_of_each_curved_bar()
    {
        var p = Demo.RampLoop(); var all = RampDesign.Run(p, R);
        double Kg(PitBar b) => (b.Runs is { } u ? u.Sum(x => x.Length) : b.Length * b.Count) / 1000 * b.Dia * b.Dia * Math.PI / 4 * 0.00785;
        double want = all.Sum(c => c.Bars.Sum(Kg));
        var parts = Quantities.All(p, R).Where(q => q.Group == Quantities.Ramps).ToList();
        double got = parts.Sum(q => q.Sched.Rows.Sum(x => x.Total * x.LengthMm / 1000 * x.Dia * x.Dia * Math.PI / 4 * 0.00785));
        _o.WriteLine($"{want:0.0} / {got:0.0} kg");
        Assert.InRange(got / want, 0.995, 1.005);
        var pieces = Quantities.Pieces(parts); double cut = pieces.Sum(x => x.Length * x.Qty);
        Assert.InRange(cut / parts.Sum(q => q.Sched.Rows.Sum(x => x.Total * x.LengthMm)), 0.995, 1.005);
        // në prerje dalin gjatësi të ndryshme, jo mesatarja
        Assert.True(pieces.Where(x => x.Dia == 10).Select(x => x.Length).Distinct().Count() > 15);
    }

    [Fact]
    public void Car_in_the_curve_needs_radius_and_width()
    {
        var c = RampDesign.Run(Demo.RampLoop(), R)[2];
        Assert.Contains(c.Checks, x => x.Ok && x.Name == "Makina te kthesa: rrezja e jashtme");
        Assert.Contains(c.Checks, x => x.Ok && x.Name == "Makina te kthesa: gjerësia");
        Assert.Contains(c.Checks, x => x.Ok && x.Name.StartsWith("Pjerrësia te rrota e brendshme"));
        Assert.Contains(c.Warnings, w => w.Contains("< 7.00 m"));
        // harku me rreze të jashtme 5.50 m: makina nuk e merr kthesën
        var p = Demo.RampLoop(); var e = p.Elements.Single(x => x.Id == c.Id);
        e.Outline = e.Outline.Select(q => q.XY.Len > 6000 ? new P3(q.X * 5.5 / 6.5, q.Y * 5.5 / 6.5, q.Z) : q).ToList();
        Assert.Contains(RampDesign.Run(p, R).Single(x => x.Id == c.Id).Checks, x => !x.Ok && x.Name == "Makina te kthesa: rrezja e jashtme");
    }

    [Fact]
    public void Headroom_is_measured_to_what_really_covers_the_ramp()
    {
        var all = RampDesign.Run(Demo.RampLoop(), R);
        // R2 nën R5: 3.00 m më lart, pllakë 20 cm e pjerrët 18 %; te lugina R1–R2 çatia ngrihet 3000 · 8.5 % / 4 = 6.4 cm
        Assert.InRange(all[1].Head!.Value.Free, 3000 - 200 * Math.Sqrt(1 + 0.18 * 0.18) - 3000 * 0.085 / 4 - 15, 2750); Assert.Contains("R5", all[1].Head!.Value.What);
        // R1 te hyrja: trau 30x50 i katit −3.00 (−50 cm), rampa ngrihet 1.4 cm deri te faqja e tij, çatia te lugina 3000 · 9.5 % / 4 = 7 cm
        Assert.InRange(all[0].Head!.Value.Free, 2395, 2430);
        // R5 është e hapur sipër
        Assert.Null(all[4].Head);
    }

    [Fact]
    public void Outer_edge_without_a_wall_is_checked_as_a_strip()
    {
        // muri i jashtëm i R3 mungon në 30° e fundit; muri i brendshëm i R2 mbaron 3.50 m para fillimit të rampës
        var c0 = RampDesign.Run(Demo.RampLoop(), R)[2]; var p = Faulty()[0];
        var c = RampDesign.Run(p, R)[2]; Print(new[] { c });
        Assert.Null(c0.OuterBand); Assert.InRange(c.FreeRun, 1000, 3500);
        Assert.NotNull(c.OuterBand); Assert.Equal(RampScheme.Transverse, c.Scheme);
        Assert.Contains(c.Checks, x => x.Name.StartsWith("Skaji i jashtëm pa mur"));
        var r2 = RampDesign.Run(p, R)[1]; Print(new[] { r2 });
        Assert.Equal(RampScheme.Transverse, r2.Scheme); Assert.Contains(r2.Checks, x => x.Name.StartsWith("Skaji pa mur"));
    }

    [Fact]
    public void Ramp_over_open_space_without_walls_asks_for_support()
    {
        var c = RampDesign.Run(Faulty()[1], R).Single(); Print(new[] { c });
        Assert.True(c.Hanging); Assert.Contains(c.Checks, x => !x.Ok && x.Name == "Mbështetja e rampës");
    }

    [Fact]
    public void Ramps_in_a_row_without_support_between_them_span_the_whole_run()
    {
        // garazhi pa mure: R4 + R5 + R6 mbahen vetëm te dy soletat, l = 22.6 m, jo tre pllaka me nga një rampë
        var p = Demo.RampLoop(); p.Elements.RemoveAll(e => e.Cat == Cat.Wall); var all = RampDesign.Run(p, R); Print(all); double run = all.Skip(3).Sum(c => c.Lh);
        Assert.InRange(run, 21000, 24000); Assert.All(all.Skip(3), c => { Assert.Equal(RampScheme.Longitudinal, c.Scheme); Assert.Equal(run, c.Chain!.Value.L, 0); Assert.Equal(c.PEd * Math.Pow((run + c.H) / 1000, 2) / 10, c.MSpan, 0); Assert.True(c.Fail); });
        // tra nën çdo bashkim: secila rampë punon më vete
        int k = 0; foreach (var c in all.Skip(3).Take(2)) { var q = c.PlanAt(c.Lh, 0); var n = c.UpAt(c.Lh).Perp; var a = q - n * (c.B / 2); var b = q + n * (c.B / 2); p.Elements.Add(new Element { Id = $"TR{k++}", Cat = Cat.Beam, Type = "TRA 40x60", B = 400, H = 600, P1 = new P3(a.X, a.Y, c.ZTop), P2 = new P3(b.X, b.Y, c.ZTop) }); }
        Assert.All(RampDesign.Run(p, R).Skip(3), c => Assert.Null(c.Chain));
    }

    [Theory]
    [InlineData(0.18, 0.095, 0.095, false, false)]   // ndryshimi 8.5 %: pa kalime
    [InlineData(0.16, 0, 0.095, true, false)]        // vetëm te skaji i lirë
    [InlineData(0.16, 0.095, 0, false, true)]
    [InlineData(0.19, 0.0875, 0.0875, false, false)] // 10.25 %: kalimet do ta kalonin kufirin 20 %, makina kalon edhe pa to
    public void Transitions_only_where_the_slope_of_the_route_changes(double i, double i0, double i1, bool low, bool high)
    {
        const double lh = 14000;
        var pr = RampProfile.Between(R, lh, i * lh, i0, i1, q =>
        {
            q.Pre.Clear(); q.Post.Clear();
            if (i0 > 0) q.Pre.Add(new P2(-6000, -6000 * i0)); if (i1 > 0) q.Post.Add(new P2(lh + 6000, i * lh + 6000 * i1));
        });
        _o.WriteLine($"{pr.Text} thyerja {pr.MaxKink * 100:0.0} %");
        Assert.Equal(low, pr.First < pr.MaxSlope - 1e-9); Assert.Equal(high, pr.Last < pr.MaxSlope - 1e-9);
        Assert.Equal(i * lh, pr.Dz, 6); Assert.True(pr.MaxSlope <= 0.2005); Assert.True(pr.Fits(RampCar.Of(R)));
    }

    [Fact]
    public void Plan_sheets_and_3D_show_the_same_arcs()
    {
        var p = Demo.RampLoop(); var log = new List<string>(); var all = RampDesign.Run(p, R);
        var tx = Pipeline.PlanSheets(p, R, log).SelectMany(x => x.Build(p.Info).Items.OfType<Text>()).Select(t => t.S).ToList();
        foreach (var c in all) Assert.Contains(tx, t => t.StartsWith("RAMPË " + c.Mark));
        Assert.Contains(tx, t => t.StartsWith("i = 9.5 %"));
        var sheets = Pipeline.RampSheets(p, R, log);
        Assert.Equal(6, sheets.Count);
        var s3 = sheets[2].Build(p.Info).Items.OfType<Text>().Select(t => t.S).ToList();
        foreach (var want in new[] { "R brenda = 150", "R jashtë = 650", "PRERJA E SHTRIRË a-a", "GJATËSITË SIPAS RREZES", "DETAJI 1 – BASHKIMI ME RAMPËN R2" }) Assert.Contains(s3, t => t.Contains(want));
        // 3D: vëllimi i pllakës së harkut = sipërfaqja × trashësia
        var area = Math.PI / 4 * (6500.0 * 6500 - 1500 * 1500);
        var solid = Solids.Of(p, R).Single(x => x.E.Id == all[2].Id);
        Assert.InRange(solid.Volume / (area * 200), 0.97, 1.03);
        // hekuri 3D qëndron brenda harkut
        var (bars, _, _) = Bars3D.Of(p, R, RampDesign.Kind, all[2].Id)!.Value;
        Assert.True(bars.Count > 100);
    }

    [Fact]
    public void Live_editor_speaks_of_radial_bars_and_keeps_changes()
    {
        var p = Demo.RampLoop(); var c = RampDesign.Run(p, R)[2]; var s = RebarEditor.Open(p, R, "rampë:" + c.Id)!;
        Assert.Equal("RAMPA R3", s.View.Title); Assert.Contains("R=1.50/6.50 m", s.View.Section);
        Assert.Contains("radiale", s.View.Fields.Single(f => f.Key == "kryesoret").Label); Assert.Contains("sipas harkut", s.View.Fields.Single(f => f.Key == "shpërndarëse").Label);
        s.Update(new Dictionary<string, string> { ["kryesoret"] = "Ø14/15" }); s.Commit();
        var after = RampDesign.Run(p, R)[2]; Assert.Equal(14, after.DiaM); Assert.True(after.Manual);
        // kalimet me dorë te rampa e drejtë mbeten, edhe pse rruga nuk i kërkon
        var r2 = RampDesign.Run(p, R)[1]; var s2 = RebarEditor.Open(p, R, "rampë:" + r2.Id)!;
        s2.Update(new Dictionary<string, string> { ["kalimi poshtë"] = "200", ["kalimi sipër"] = "200" }); s2.Commit();
        Assert.Equal(3, RampDesign.Run(p, R)[1].Prof.Count);
    }
}
