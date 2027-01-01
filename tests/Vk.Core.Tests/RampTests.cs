using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Rampat: gjeometria nga konturi, skema mbi muret anësore, projektimi EC2, gjunjët, skaji i lirë dhe fleta K-RA.</summary>
public class RampTests
{
    readonly ITestOutputHelper _o;
    public RampTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    [Fact]
    public void Demo_ramp_spans_between_its_side_walls_and_is_anchored_in_the_raft()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        var cases = RampDesign.Run(p, R, log);
        foreach (var l in log) _o.WriteLine(l);
        var rc = Assert.Single(cases);
        _o.WriteLine($"{rc.Mark} h={rc.H} B={rc.B:0} Lh={rc.Lh:0} Δz={rc.Dz:0} i={rc.I:0.000} {rc.SchemeName} lo={rc.EndLo}/{rc.LoName} hi={rc.EndHi}/{rc.HiName} " +
                     $"l={rc.L:0} pEd={rc.PEd:0.0} M={rc.MSpan:0.0}/{rc.MSup:0.0} As={rc.AsReq:0} σs={rc.SigmaS:0} smax={rc.SMaxCrack:0}");
        foreach (var w in rc.Walls) _o.WriteLine($"  mur {w.Name} s={w.S0:0}…{w.S1:0} w={w.W:0} t={w.T} {(w.Left ? "majtas" : "djathtas")}");
        foreach (var b in rc.Bars) _o.WriteLine($"  ({b.Nr}) {b.Name}: {b.Count}Ø{b.Dia}/{b.Spacing} L={b.Length} [{b.Text}] {b.Note}");
        foreach (var c in rc.Checks) _o.WriteLine($"  {(c.Ok ? "✓" : "✗")} {c.Name}: {c.Value} ({c.Limit})");

        // demo: 3.50 m e lirë, nga −2.80 te ±0.00 në 17 m (16.5 %), mure anësore në të dy anët
        Assert.Equal(3500, rc.B, 0);
        Assert.Equal(17000, rc.Lh, 0);
        Assert.Equal(2800, rc.Dz, 0);
        Assert.Equal(RampScheme.Transverse, rc.Scheme);
        Assert.Contains(rc.Walls, w => w.Left);
        Assert.Contains(rc.Walls, w => !w.Left);
        Assert.Equal(RampEnd.Thick, rc.EndLo);
        Assert.Equal(RampEnd.Free, rc.EndHi);
        // l = B + min(h, t), Mhap = pEd·l²/10; kryesoret tërthore ≥ Ø12, rrjeta e sipërme ≥ Ø10/20
        Assert.Equal(rc.B + Math.Min(rc.H, rc.WallT), rc.L, 1);
        Assert.Equal(rc.PEd * Math.Pow(rc.L / 1000, 2) / 10, rc.MSpan, 3);
        Assert.True(rc.DiaM >= 12 && rc.SM <= 200);
        Assert.True(rc.AsProvT >= Urim.Area(10) * 1000 / 200 - 1);
        Assert.False(rc.Fail, string.Join("; ", rc.Checks.Where(c => !c.Ok).Select(c => c.Name)));
        // pjerrësia > 15 %: paralajmërim; mungon kalimi sipër
        Assert.Contains(rc.Warnings, w => w.Contains("15 %"));
    }

    [Fact]
    public void Bars_anchor_in_the_raft_close_the_free_edge_and_have_round_lengths()
    {
        var p = Demo.Plans();
        var rc = RampDesign.Run(p, R).Single();
        foreach (var b in rc.Bars)
        {
            Assert.True(b.Length <= R.MaxBarLength, $"({b.Nr}) {b.Length} > 12 m");
            Assert.True(Math.Abs(b.Length % 50) < 1e-6, $"({b.Nr}) L={b.Length} nuk është shumëfish i 5 cm");
            Assert.True(b.Count > 0);
        }
        // gjatësoret e poshtme dhe të sipërme: dy copa (17 m) me mbivendosje; copa e parë futet në radier ≥ lbd
        var lb = rc.Bars.Where(b => b.Name.StartsWith("shpërndarëse poshtë (gjatë")).ToList();
        var lt = rc.Bars.Where(b => b.Name.StartsWith("sipër gjatë")).ToList();
        Assert.Equal(2, lb.Count); Assert.Equal(2, lt.Count);
        foreach (var first in new[] { lb[0], lt[0] })
        {
            Assert.True(first.Path[0].Y < -30, $"({first.Nr}) nuk hyn në radier");
            double inRaft = 0;
            for (int i = 1; i < first.Path.Count; i++)
            {
                var a = first.Path[i - 1]; var b = first.Path[i];
                if (a.Y < 0 && b.Y <= 0) inRaft += (b - a).Len;
                else if (a.Y < 0) inRaft += (b - a).Len * (-a.Y) / (b.Y - a.Y);
            }
            Assert.True(inRaft >= Eurocode.LbRqd(first.Dia, R.Fck, R.Fyk) - 1, $"({first.Nr}) ankorimi {inRaft:0} < lbd");
        }
        // copat mbivendosen
        double end0 = lb[0].Path[^1].X, start1 = lb[1].Path[0].X;
        Assert.True(end0 > start1 + 300, "copat e gjatësoreve nuk mbivendosen");
        // tërthoret: poshtë drejt në mure, sipër me këmbë poshtë në mur
        var tb = rc.Bars.Single(b => b.Name.StartsWith("kryesoret poshtë (tërthore"));
        var tt = rc.Bars.Single(b => b.Name.StartsWith("kryesoret sipër (tërthore"));
        Assert.True(tb.Path[0].X < -100 && tb.Path[^1].X > rc.B + 100);
        Assert.Equal(4, tt.Path.Count);
        Assert.True(tt.Path[0].Y < tt.Path[1].Y - 100);
        // tërthoret nuk vihen brenda radierit
        Assert.True(rc.CrossRange.Values.All(x => x.T0 > 30), "tërthoret nisin brenda radierit");
        // skaji i sipërm i lirë: U Ø10 dhe 2Ø12
        Assert.Contains(rc.Bars, b => b.Name.StartsWith("U skaji i lirë sipër") && b.Path.Count == 4);
        Assert.Contains(rc.Bars, b => b.Name.StartsWith("2Ø12 skaji i lirë sipër") && b.Count == 2 && b.Dia == 12);
    }

    [Fact]
    public void Ramp_sheet_checks_slab_note_and_live_editor()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        var sheets = Pipeline.RampSheets(p, R, log);
        foreach (var l in log) _o.WriteLine(l);
        var sh = Assert.Single(sheets);
        Assert.Equal("K-RA-01", sh.Code);
        Assert.True(sh.Format.W >= sh.Format.H, "fleta e rampës duhet horizontale");
        var d = sh.Build(new ProjectInfo { Object = "PROVË" });
        Assert.Contains(d.Items, x => x.Ref is { } r0 && r0.StartsWith("rampë:"));
        Assert.DoesNotContain(d.Items.OfType<Text>(), t => t.S.Contains("/0 ") || t.S.EndsWith("/0"));

        // soletat: rampa nuk armohet dy herë, por shënohet
        var sd = SlabDesign.Run(p, R);
        var ramp = p.Elements.Single(RampDesign.IsRamp);
        Assert.DoesNotContain(sd.SelectMany(f => f.Panels), x => x.P.S.Id == ramp.Id);
        Assert.Contains(sd.SelectMany(f => f.Notes), n => n.Contains("K-RA"));
        // plani K-SP: shenja e rampës hap redaktorin e rampës
        var plans = Pipeline.PlanSheets(p, R, new List<string>());
        Assert.Contains(plans.SelectMany(x => x.Build(new ProjectInfo()).Items), x => x.Ref == "rampë:" + ramp.Id);

        // kontrolli: një rresht për rampën, kalon; pa rreshtin "rrjeta mungon"
        var checks = Checker.Run(p, R, Cat.Slab, new HashSet<string> { ramp.Id });
        var c = Assert.Single(checks);
        Assert.StartsWith("Rampa", c.Mark);
        Assert.True(c.Lines.All(l => l.Ok), string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Name)));

        // redaktori live: ndrysho kryesoret → rillogaritet; ruaj → p.Manual; fshi → kthehet
        var s = RebarEditor.Open(p, R, "rampë:" + ramp.Id)!;
        Assert.NotNull(s);
        var v0 = s.View;
        _o.WriteLine($"{v0.Title} | {v0.Section} | {v0.Where}");
        foreach (var fl in v0.Fields) _o.WriteLine($"  {fl.Key} = {fl.Value} ({fl.Auto})");
        Assert.StartsWith("RAMPA", v0.Title);
        Assert.Contains(v0.Fields, x => x.Key == "kryesoret" && x.Auto.StartsWith("Ø"));
        Assert.NotNull(v0.Preview);
        var v1 = s.Update(new Dictionary<string, string> { ["kryesoret"] = "Ø10/25" });
        Assert.Contains(v1.Checks, x => !x.Ok);
        var v2 = s.Update(new Dictionary<string, string> { ["kryesoret"] = "Ø14/15" });
        Assert.All(v2.Checks, x => Assert.True(x.Ok, x.Name));
        s.Commit();
        Assert.Contains(p.Manual.Edits, m => m.Kind == RampDesign.Kind);
        var after = RampDesign.Run(p, R).Single();
        Assert.Equal(14, after.DiaM); Assert.Equal(150, after.SM); Assert.True(after.Manual);
        var s2 = RebarEditor.Open(p, R, "rampë:" + ramp.Id)!;
        s2.Update(new Dictionary<string, string>());
        s2.Commit();
        Assert.False(RampDesign.Run(p, R).Single().Manual);
    }

    // ------------------------------------------------------------------------------------------------------------------
    // kalimet dhe makina
    // ------------------------------------------------------------------------------------------------------------------

    static Element Ramp(VkProject p) => p.Elements.Single(RampDesign.IsRamp);
    static VkProject WithRamp(params (double S, double Z)[] top)
    {
        // rampa e demos me një kontur të ri: pika te thyerjet në të dy anët
        var p = Demo.Plans(); var e = Ramp(p); var rc = RampDesign.Shapes(p, R).Single();
        double k = rc.Lh / top[^1].S;
        P3 At(double s, double z, double w) { var q = rc.PlanAt(s * k, w); return new P3(q.X, q.Y, rc.ZBot + z); }
        e.Outline.Clear();
        foreach (var t in top) e.Outline.Add(At(t.S, t.Z, -rc.B / 2));
        foreach (var t in top.Reverse()) e.Outline.Add(At(t.S, t.Z, rc.B / 2));
        return p;
    }

    [Fact]
    public void Steep_ramp_gets_half_slope_transitions_and_the_car_clears_them()
    {
        var rc = RampDesign.Run(Demo.Plans(), R).Single();
        Assert.Equal("10/20/10", rc.SlopeText);
        Assert.Equal(new[] { 0.0, 3000, 14000, 17000 }, rc.Prof.Top.Select(q => Math.Round(q.X)).ToArray());
        Assert.Equal(new[] { 0.0, 300, 2500, 2800 }, rc.Prof.Top.Select(q => Math.Round(q.Y)).ToArray());
        Assert.True(rc.Belly.Gap >= 20 && rc.Bumper.Gap >= 20);
        // pa kalime: e njëjta rampë me një pjerrësi (16.5 %) prek me fund te kurrizi
        var flat = new Urim { RampTransitions = false };
        var one = RampDesign.Run(Demo.Plans(), flat).Single();
        Assert.False(one.Prof.HasTransitions);
        Assert.True(one.Belly.Gap < rc.Belly.Gap, $"{one.Belly.Gap:0} / {rc.Belly.Gap:0}");
        Assert.Contains(one.Checks, c => c.Name.StartsWith("Makina te kurrizi") && !c.Ok);
        Assert.True(one.Fail);
    }

    [Theory]
    [InlineData(20000, 1600, 1)]      // 8 %: pa kalime
    [InlineData(17000, 2800, 3)]
    [InlineData(25000, 3000, 3)]      // 12 %
    public void Transitions_keep_the_end_levels(double lh, double dz, int segs)
    {
        var pr = RampProfile.Choose(R, lh, dz);
        Assert.Equal(segs, pr.Count);
        Assert.Equal(lh, pr.Lh, 6); Assert.Equal(dz, pr.Dz, 6);
        Assert.Equal(dz, pr.Segs.Sum(x => (x.S1 - x.S0) * x.I), 6);
        if (segs == 3) Assert.True(pr.MaxKink <= pr.MaxSlope / 2 + 1e-9);
        Assert.True(pr.Fits(RampCar.Of(R)));
    }

    [Fact]
    public void Clearance_matches_the_wheelbase_formula_on_a_single_crest()
    {
        // kurriz i vetëm me thyerje φ (rad), baza W: fundi afrohet më shumë kur kulmi është te mesi → h − W/4·φ (kënde të vogla)
        var car = RampCar.Of(R);
        var pr = new RampProfile(new[] { new P2(0, 0), new P2(20000, 3000) });
        double fi = Math.Atan(0.15);
        Assert.InRange(pr.Drive(car).Belly.Gap, car.Clear - car.Base / 4 * fi * 1.10, car.Clear - car.Base / 4 * fi * 0.90);
    }

    [Fact]
    public void Modelled_transitions_are_read_from_the_outline()
    {
        var p = WithRamp((0, 0), (4000, 400), (13000, 2400), (17000, 2800));
        var rc = RampDesign.Run(p, R).Single();
        Assert.True(rc.Prof.FromModel);
        Assert.Equal(3, rc.Prof.Count);
        Assert.Equal(4000, rc.Prof.Top[1].X, 0); Assert.Equal(400, rc.Prof.Top[1].Y, 0);
        Assert.DoesNotContain(rc.Warnings, w => w.Contains("modeli e ka rampën me një pjerrësi"));
        // redaktori: kalimet janë të modelit, nuk ndryshohen te paneli
        var v = RebarEditor.Open(p, R, "rampë:" + rc.Id)!.View;
        Assert.DoesNotContain(v.Fields, f => f.Key.StartsWith("kalimi"));
    }

    [Fact]
    public void Several_sloped_slabs_in_a_row_are_one_ramp()
    {
        var p = Demo.Plans(); var e = Ramp(p); var rc = RampDesign.Shapes(p, R).Single();
        var top = new (double S, double Z)[] { (0, 0), (3000, 300), (14000, 2500), (17000, 2800) };
        P3 At((double S, double Z) t, double w) { var q = rc.PlanAt(t.S, w); return new P3(q.X, q.Y, rc.ZBot + t.Z); }
        p.Elements.Remove(e);
        for (int i = 0; i < 3; i++)
            p.Elements.Add(new Element { Id = $"R-{i}", Cat = Cat.Slab, Mark = i == 0 ? "R1" : "", Type = e.Type, B = e.B, BaseLevel = e.BaseLevel, TopLevel = e.TopLevel, Material = e.Material,
                                         Outline = { At(top[i], -rc.B / 2), At(top[i + 1], -rc.B / 2), At(top[i + 1], rc.B / 2), At(top[i], rc.B / 2) } });
        var one = RampDesign.Run(p, R).Single();
        Assert.Equal(new[] { "R-0", "R-1", "R-2" }, one.Ids.ToArray());
        Assert.Equal(17000, one.Lh, 0); Assert.Equal("10/20/10", one.SlopeText);
        // një rresht në kontroll dhe në listën e dritares, cilado soletë që klikohet hap të njëjtën rampë
        Assert.Single(Checker.Run(p, R, Cat.Slab, one.Ids.ToHashSet()));
        Assert.Single(Components.List(p, R, "rampa"));
        Assert.Equal("RAMPA R1", RebarEditor.Open(p, R, "rampë:R-2")!.View.Title);
        // plani: një shënim i vetëm, me pjerrësinë në të njëjtin rresht ose në rreshtin ngjitur
        foreach (var x in Pipeline.PlanSheets(p, R, new List<string>()))
        {
            var tx = x.Build(new ProjectInfo()).Items.OfType<Text>().ToList(); var name = tx.Where(t => t.S.StartsWith("RAMPË")).ToList(); if (name.Count == 0) continue;
            var slope = Assert.Single(tx, t => t.S.Contains("i=10/20/10%")); Assert.True((slope.At - Assert.Single(name).At).Len < 6);
        }
    }

    [Fact]
    public void Transitions_can_be_set_by_hand()
    {
        var p = Demo.Plans(); var id = Ramp(p).Id;
        var s = RebarEditor.Open(p, R, "rampë:" + id)!;
        Assert.Equal("300", s.View.Fields.Single(f => f.Key == "kalimi poshtë").Value);
        var v = s.Update(new Dictionary<string, string> { ["kalimi poshtë"] = "350", ["kalimi sipër"] = "400" });
        Assert.Contains("i=", v.Section);
        s.Commit();
        var rc = RampDesign.Run(p, R).Single();
        Assert.Equal(3500, rc.Prof.Top[1].X, 0); Assert.Equal(13000, rc.Prof.Top[2].X, 0); Assert.Equal(2800, rc.Prof.Dz, 3);
        // pa kalime me dorë: makina prek, paneli e tregon
        var s2 = RebarEditor.Open(p, R, "rampë:" + id)!;
        var v2 = s2.Update(new Dictionary<string, string> { ["kalimi poshtë"] = "0", ["kalimi sipër"] = "0" });
        Assert.Contains(v2.Checks, c => !c.Ok && c.Name.StartsWith("Makina te kurrizi"));
    }

    [Fact]
    public void Headroom_under_a_slab_is_checked_along_the_ramp()
    {
        var p = Demo.Plans(); var rc = RampDesign.Shapes(p, R).Single();
        // soletë 20 cm mbi mesin e rampës: faqja e poshtme 2.05 m mbi sipërfaqe te s = 9 m
        double s0 = 9000, z = rc.ZBot + rc.Prof.Z(s0) + 2050 + 200;
        P3 At(double s, double w) { var q = rc.PlanAt(s, w); return new P3(q.X, q.Y, z); }
        p.Elements.Add(new Element { Id = "MBI", Cat = Cat.Slab, Mark = "S9", Type = "S20", B = 200, Outline = { At(7000, -1500), At(s0, -1500), At(s0, 1500), At(7000, 1500) } });
        var c = RampDesign.Run(p, R).Single();
        Assert.NotNull(c.Head);
        Assert.InRange(c.Head!.Value.Free, 1990, 2110);
        Assert.Contains(c.Checks, x => x.Name.StartsWith("Lartësia e lirë") && !x.Ok && x.Value.Contains("S9"));
    }

    [Fact]
    public void Plan_3D_and_sheet_show_the_same_profile()
    {
        var p = Demo.Plans(); var id = Ramp(p).Id;
        var solid = Solids.Of(p, R).Single(x => x.E.Id == id);
        Assert.Equal(3, solid.Parts.Count);
        var sh = Pipeline.RampSheets(p, R, new List<string>()).Single();
        var tx = sh.Build(new ProjectInfo()).Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(tx, t => t.StartsWith("PROFILI I RAMPËS"));
        Assert.Contains("i = 20 %", tx); Assert.Equal(2, tx.Count(t => t == "i = 10 %"));
        Assert.Contains(tx, t => t.StartsWith("fundi: mbeten"));
        Assert.Equal(Formats.A2H.Name, sh.Format.Name);
    }
}
