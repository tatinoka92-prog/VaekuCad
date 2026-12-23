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
}
