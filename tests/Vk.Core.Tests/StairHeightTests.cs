using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Llojet e shkallëve dhe prerjet e objektit në lartësi (A-A, B-B 1:50) për çdo lloj.</summary>
public class StairHeightTests
{
    readonly ITestOutputHelper _o;
    public StairHeightTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    [Fact]
    public void Every_stair_type_is_recognised()
    {
        var p = Demo.StairTypes();
        var tw = StairTowers.Of(p).ToDictionary(t => t.Mark);
        foreach (var t in tw.Values) _o.WriteLine($"{t.Mark}: {t.Layout} | {t.FormText} | {t.Storeys.Count} kate, {t.Flights.Count} krahë, {t.Landings.Count} pushime");
        Assert.Equal(9, tw.Count);
        Assert.All(tw.Values, t => Assert.Equal(3, t.Storeys.Count));
        Assert.StartsWith("U", tw["SHK1"].Layout);
        Assert.Equal("një krah", tw["SHK2"].Layout);
        Assert.StartsWith("në vijë", tw["SHK3"].Layout);
        Assert.StartsWith("L", tw["SHK4"].Layout);
        Assert.StartsWith("tre krahë", tw["SHK5"].Layout);
        Assert.Equal("helikoidale", tw["SHK6"].Layout);
        Assert.Contains(StairForm.Helikoidale, tw["SHK6"].Forms);
        Assert.Contains(StairForm.Konsol, tw["SHK7"].Forms);
        Assert.Contains(StairForm.Sharre, tw["SHK8"].Forms);
        Assert.Contains(StairForm.Terthore, tw["SHK9"].Forms);
        Assert.All(new[] { "SHK1", "SHK2", "SHK3", "SHK4", "SHK5" }, m => Assert.Equal(new[] { StairForm.Monolit }, tw[m].Forms));
        Assert.True(StairForms.Curved(tw["SHK6"].Flights[0]));
        Assert.False(StairForms.Curved(tw["SHK1"].Flights[0]));
    }

    [Fact]
    public void Only_straight_flights_are_designed_here_every_other_form_has_its_own_design()
    {
        var p = Demo.StairTypes();
        var log = new List<string>();
        var cases = StairDesign.Run(p, R, log);
        Assert.All(cases, c => Assert.Contains(c.Mark, new[] { "SHK1", "SHK2", "SHK3", "SHK4", "SHK5" }));
        Assert.DoesNotContain(log, l => l.Contains("armimi nuk llogaritet")); Assert.Empty(StairDesign.Undesigned(p, R));
        Assert.Equal(new[] { "SHK7", "SHK8", "SHK9" }, StairOther.Run(p, R, log).Select(c => c.Mark).Distinct().OrderBy(m => m)); Assert.Contains(log, l => l.StartsWith("Shkallët konsol"));
        Assert.DoesNotContain(log, l => l.StartsWith("Shkalla SHK6 ")); Assert.All(StairCurve.Run(p, R, log), c => Assert.Equal("SHK6", c.Mark)); Assert.Contains(log, l => l.StartsWith("Shkallët helikoidale"));
        // krahët e lakuar nuk hyjnë te krahët e drejtë
        Assert.DoesNotContain(StairDesign.Flights(p, R), f => f.Mark == "SHK6");
    }

    [Fact]
    public void Height_sections_cut_every_type()
    {
        var p = Demo.StairTypes();
        var r = R.For(p.Info);
        foreach (var tw in StairTowers.Of(p))
        {
            var warn = new List<string>();
            var bb = tw.Bounds;
            var m = StairHeight.Build(p, r, new Box(bb.MinX - 6000, bb.MinY - 6000, bb.MaxX + 6000, bb.MaxY + 6000), warn);
            Assert.Empty(warn);
            var (A, B) = StairHeight.Planes(tw, m);
            var sa = StairHeight.Section(p, m, tw, A, "A", 50, new(), null);
            var sb = StairHeight.Section(p, m, tw, B, "B", 50, new(), null, false);
            _o.WriteLine($"{tw.Mark}: A pret {sa.CutCount}, sheh {sa.SeenCount} | B pret {sb.CutCount}, sheh {sb.SeenCount}");
            // çdo prerje pret të paktën një krah të shkallës dhe soletat/radierin
            foreach (var (s, pl) in new[] { (sa, A), (sb, B) })
            {
                Assert.True(s.CutCount >= 4, tw.Mark);
                Assert.Contains(s.D.Items.OfType<Hatch>(), h => h.Layer == Layers.ConcreteFill);
                Assert.Contains(s.D.Items.OfType<Line>(), l => l.Layer == Layers.Concrete);
                Assert.Contains(s.D.Items.OfType<Line>(), l => l.Layer == Layers.Thin);
                Assert.Contains(s.D.Items.OfType<Text>(), t => t.S.StartsWith($"PRERJA {(pl.Equals(A) ? "A-A" : "B-B")}"));
                Assert.Contains(s.D.Items.OfType<Text>(), t => t.S == "+9.60");
                Assert.Contains(s.D.Items.OfType<Dim>(), d => d.Value == "320");
            }
            // A-A pret krahun e parë (në vijë: krahët e katit)
            Assert.Contains(m.Pieces, pc => tw.Flights.Any(f => f.Id == pc.El));
        }
    }

    [Theory]
    [InlineData(-10, 20, false)]    // vija larg pushimit: shenja rri në mes, shkrimi djathtas
    [InlineData(14, 20, true)]      // vija kalon te shkrimi djathtas: shkrimi shkon majtas ose shenja lëviz
    [InlineData(6, 20, false)]
    [InlineData(4, 6, false)]       // pushim i ngushtë
    public void The_level_of_a_landing_is_not_crossed_by_the_lines_behind_it(double x, double len, bool moved)
    {
        var line = new[] { (new P2(x, -30), new P2(x, 30)) }; var (at, left) = StairHeight.ClearMark(new P2(0, 0), len, "+16.49", line); double w = TextMetrics.Width("+16.49", 2.2), x0 = left ? at.X - 2.2 - w : at.X + 2.2;
        Assert.True(x < x0 || x > x0 + w, $"vija {x} pret shkrimin {x0:0.0}–{x0 + w:0.0}"); Assert.InRange(at.X, 1, len - 1); if (moved) Assert.True(left || Math.Abs(at.X - len / 2) > 0.4); if (x < -1) Assert.True(!left && Math.Abs(at.X - len / 2) < 0.6);
    }

    [Fact]
    public void Landing_levels_are_readable_in_every_section()
    {
        int seen = 0;
        foreach (var p in new[] { Demo.StairTypes(), Demo.Plans() })
            foreach (var tw in StairTowers.Of(p))
            {
                var bb = tw.Bounds; var m = StairHeight.Build(p, R.For(p.Info), new Box(bb.MinX - 6000, bb.MinY - 6000, bb.MaxX + 6000, bb.MaxY + 6000), new()); var (A, B) = StairHeight.Planes(tw, m); var lv = tw.Landings.Select(l => Num.Level(l.P1.Z)).ToHashSet();
                foreach (var (pl, n) in new[] { (A, "A"), (B, "B") })
                {
                    var d = StairHeight.Section(p, m, tw, pl, n, 50, new(), null).D; var lines = d.Items.OfType<Line>().Where(l => l.Layer is Layers.Thin or Layers.Concrete or Layers.Grid).ToList();
                    foreach (var t in d.Items.OfType<Text>().Where(t => lv.Contains(t.S) && Math.Abs(t.H - 2.2) < 1e-9))
                    {
                        double w = t.Width, x0 = t.Ha == HA.Right ? t.At.X - w : t.At.X; seen++;
                        Assert.DoesNotContain(lines, l => Math.Abs(l.A.X - l.B.X) < 0.01 && l.A.X > x0 && l.A.X < x0 + w && Math.Min(l.A.Y, l.B.Y) < t.At.Y + 1 && Math.Max(l.A.Y, l.B.Y) > t.At.Y + 1);
                    }
                }
            }
        Assert.True(seen > 10, $"{seen}");
    }

    [Fact]
    public void Monolithic_concrete_has_no_joint_lines_in_the_cut()
    {
        // SHK1, A-A: krahu dhe pushimi janë një copë betoni – asnjë vijë e trashë brenda betonit të prerë
        var p = Demo.StairTypes();
        var tw = StairTowers.Of(p).First(t => t.Mark == "SHK1");
        var bb = tw.Bounds;
        var m = StairHeight.Build(p, R.For(p.Info), new Box(bb.MinX - 6000, bb.MinY - 6000, bb.MaxX + 6000, bb.MaxY + 6000), new());
        var (A, _) = StairHeight.Planes(tw, m);
        var sa = StairHeight.Section(p, m, tw, A, "A", 50, new(), null);
        var fills = sa.D.Items.OfType<Hatch>().Where(h => h.Layer == Layers.ConcreteFill).Select(h => h.Boundary.ToList()).ToList();
        int inside = 0;
        foreach (var l in sa.D.Items.OfType<Line>().Where(l => l.Layer == Layers.Concrete))
        {
            var mid = (l.A + l.B) / 2; var n = (l.B - l.A).Unit.Perp * 0.15;
            if (fills.Any(f => Geo.Inside(f, mid + n)) && fills.Any(f => Geo.Inside(f, mid - n))) inside++;
        }
        Assert.Equal(0, inside);
    }

    [Fact]
    public void Stair_sheets_start_with_the_height_sections()
    {
        var p = Demo.StairTypes();
        var log = new List<string>();
        var sheets = Pipeline.StairSheets(p, R, log);
        foreach (var s in sheets) _o.WriteLine($"{s.Code} {s.Format.Name} {s.Title}");
        var sec = sheets.Where(s => s.Title.Contains("PRERJET NË LARTËSI")).ToList();
        Assert.Equal(9, sec.Count);
        Assert.All(sec, s => Assert.True(s.Format.Vertical, s.Code));
        Assert.All(sec, s => Assert.StartsWith("1:50", s.Scales));
        Assert.Equal(sheets.Select(s => s.Code).Distinct().Count(), sheets.Count);
        Assert.Equal(Enumerable.Range(1, sheets.Count).Select(i => $"K-SH-{i:00}"), sheets.Select(s => s.Code));
        // SHK1: fleta e prerjeve para armimit dhe me referencën te fletët e armimit
        int i1 = sheets.FindIndex(s => s.Title == "SHKALLA SHK1 – PRERJET NË LARTËSI");
        Assert.Equal(0, i1);
        Assert.Contains("ARMIMI", sheets[1].Title);
        Assert.Contains(sheets[0].Notes, n => n.Contains(sheets[1].Code));
        // helikoidalja, konsoli, sharra dhe tërthorja kanë fletët e veta të armimit dhe referencën te prerjet
        foreach (var m in new[] { "SHK6", "SHK7", "SHK8", "SHK9" })
        {
            var own = sec.First(s => s.Title.Contains(m)); Assert.DoesNotContain(own.Warnings, w => w.Contains("nuk llogaritet"));
            var arm = sheets.Where(s => s.Title.StartsWith("SHKALLA " + m) && s.Title.EndsWith("ARMIMI")).ToList(); Assert.NotEmpty(arm); Assert.All(arm, a => Assert.Contains(own.Notes, n => n.Contains(a.Code)));
        }
        var d = sec[0].Build(new ProjectInfo { Object = "PROVË" });
        Assert.Contains(d.Items.OfType<Text>(), t => t.S == "PRERJET NË LARTËSI" || t.S.Contains("PRERJET NË LARTËSI"));
    }

    [Fact]
    public void Height_sections_on_the_plans_demo_and_self_test()
    {
        var p = Demo.Plans();
        var log = new List<string>();
        var sheets = Pipeline.StairSheets(p, R, log);
        Assert.Contains(sheets, s => s.Title.Contains("PRERJET NË LARTËSI") && s.Format.Vertical);
        var st = SelfTest.Run(Demo.StairTypes(), R, new List<string>());
        Assert.All(st, x => Assert.Null(x.Error));
    }

    static string Write(VkProject p) => System.Text.Json.JsonSerializer.Serialize(p, VkJson.Options);
    static VkProject Read(string s) => System.Text.Json.JsonSerializer.Deserialize<VkProject>(s, VkJson.Options)!;

    [Fact]
    public void Curved_path_survives_json_and_frame_moves()
    {
        var p = Demo.StairTypes();
        var json = Write(p);
        var q = Read(json);
        var e0 = p.Elements.First(e => e.Path is not null);
        var e1 = q.Elements.First(e => e.Id == e0.Id);
        Assert.Equal(e0.Path!.Count, e1.Path!.Count);
        Assert.True(StairForms.Curved(e1));
        Assert.DoesNotContain("\"path\"", Write(Demo.Plans()));
        // modeli i rrotulluar dhe larg: prerjet dalin njësoj
        var a = Pipeline.StairSheets(p, R, new List<string>()).Count;
        var moved = Read(json);
        ModelFrame.Move(moved, 23 * Math.PI / 180, new P2(4.5e6, 4.6e6));
        ModelFrame.Align(moved);
        Assert.Equal(a, Pipeline.StairSheets(moved, R, new List<string>()).Count);
    }
}
