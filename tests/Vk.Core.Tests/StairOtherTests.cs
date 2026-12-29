using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Shkelësit konsol, shkalla sharrë dhe krahu tërthor: llogaritja, shufrat, fletët, lista dhe dritarja "Armimi" (R-SH22).</summary>
public class StairOtherTests
{
    readonly ITestOutputHelper _o;
    public StairOtherTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;
    static List<FormDesign> Of(VkProject p, StairForm f, Urim? r = null) => StairOther.Run(p, r ?? R).Where(c => c.Form == f).ToList();
    static void Thick(VkProject p, string mark, double t) { foreach (var e in p.Elements.Where(e => e.Mark == mark && e.Steps > 0)) e.B = t; }

    /// <summary>Shkrimet horizontale që preken; ato të kthyera me pjerrësinë kanë kuti më të madhe se shkrimi.</summary>
    static List<string> Clash(Sheet s)
    {
        var t = s.Build(new ProjectInfo { Object = "PROVË" }).Items.OfType<Text>().Where(t => t.S.Trim().Length > 0 && Math.Abs(Math.Sin(2 * t.Rot)) < 1e-6).Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b); }).ToList(); var res = new List<string>();
        for (int i = 0; i < t.Count; i++) for (int j = i + 1; j < t.Count; j++) if (t[i].B.Overlaps(t[j].B, -0.3)) res.Add($"{s.Code}: \"{t[i].S}\" mbi \"{t[j].S}\""); return res;
    }

    [Fact]
    public void Every_flight_and_landing_is_designed_once_and_equal_storeys_are_joined()
    {
        var p = Demo.StairTypes(); var all = StairOther.Run(p, R); foreach (var c in all) _o.WriteLine($"{c.Title} ×{c.Same}: {StairOther.Provided(c)}{(c.Fail ? " NUK KALON " + c.Why : "")}");
        Assert.All(all, c => { Assert.False(c.Fail, c.Title + ": " + c.Why); Assert.Equal(c.Same, c.Places.Count); Assert.True(c.AsProvB >= c.AsReqB - 1 && c.AsProvT >= c.AsReqT - 1 && c.AsProvD >= c.AsReqD - 1, c.Title); });
        // çdo element i tri markave është te një tip, vetëm një herë; pushimi i sharrës hyn te krahu i tij
        var ids = all.SelectMany(c => c.Places).Select(x => x.Id).ToList(); Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var e in p.Elements.Where(e => e.Mark is "SHK7" or "SHK9" || e.Mark == "SHK8" && e.Steps > 0)) Assert.Contains(e.Id, ids);
        Assert.Equal((6, 3), (all.Where(c => c.Mark == "SHK7" && !c.IsLanding).Sum(c => c.Same), all.Where(c => c.Mark == "SHK7" && c.IsLanding).Sum(c => c.Same)));
    }

    [Fact]
    public void Cantilever_steps_take_the_larger_of_the_two_loads_and_the_top_bars_hold_in_the_wall()
    {
        var c = Of(Demo.StairTypes(), StairForm.Konsol).First(x => !x.IsLanding); double l = c.L / 1000, g = 1.35 * (25 * c.F.T / 1000 + R.StairFinish) * c.F.G / 1000, q = 1.5 * R.StairLive * c.F.G / 1000, qk = 1.5 * R.StairPoint;
        Assert.Equal(g * l * l / 2 + Math.Max(q * l * l / 2, qk * (l - 0.05)), c.MSup, 0.01); Assert.True(c.AsProvT * R.Fyd * 0.9 * c.D / 1e6 >= c.MSup * 0.98);
        var top = c.Sets.Single(s => s.Bar.Part == "sipër"); Assert.Equal(c.NT * (c.F.N - 1), top.Lines.Count); var wall = (c.Left ?? c.Right)!; Assert.True(wall.Wall);
        // këmba bie poshtë brenda murit, fundi tjetër mbetet te maja me mbulesë
        foreach (var bar in top.Lines) { double Across(P3 x) => (x.XY - c.F.From).Dot(c.F.Dir.Perp); double root = c.Side > 0 ? c.F.W1 : c.F.W0, tip = c.Side > 0 ? c.F.W0 : c.F.W1; Assert.InRange((Across(bar[^1]) - root) * c.Side, 100, wall.T); Assert.InRange((Across(bar[0]) - tip) * c.Side, 20, 60); Assert.True(bar[^1].Z < bar[0].Z - 100); }
        // me ngarkesë më të madhe te maja momenti rritet; me shkelës të hollë nuk kalon
        var r = R.Copy(); r.StairPoint = 6; Assert.True(Of(Demo.StairTypes(), StairForm.Konsol, r).First(x => !x.IsLanding).MSup > c.MSup * 1.2);
        var p = Demo.StairTypes(); Thick(p, "SHK7", 80); var thin = Of(p, StairForm.Konsol).First(x => !x.IsLanding); Assert.True(thin.Fail); Assert.Contains(Pipeline.ModelWarnings(p, R), w => w.Contains("SHK7") && w.Contains("nuk kalon"));
    }

    [Fact]
    public void Without_a_wall_the_cantilever_and_the_transverse_flight_are_red_with_the_reason()
    {
        var p = Demo.StairTypes(); var stairs = p.Elements.Where(e => e.Mark is "SHK7" or "SHK9").ToList(); var near = Geo.BoundsOf(stairs.SelectMany(e => e.Outline).Select(q => q.XY)).Inflate(400);
        p.Elements.RemoveAll(e => e.Cat == Cat.Wall && near.Contains((e.P1.XY + e.P2.XY) / 2));
        var cs = StairOther.Run(p, R).Where(c => c.Form is StairForm.Konsol or StairForm.Terthore && !c.IsLanding).ToList(); Assert.NotEmpty(cs);
        Assert.All(cs, c => { Assert.True(c.Fail); Assert.Contains(c.Checks, x => !x.Ok && x.Name.StartsWith("Mbështetja")); });
        var checks = Checker.Run(p, R); var items = Components.List(p, R, Components.Stairs, checks); Assert.All(items.Where(i => cs.Any(c => c.Ids.Contains(i.ElementId))), i => { Assert.Equal(Status.Fail, i.Status); Assert.NotEmpty(i.Reason); });
    }

    [Fact]
    public void Saw_tooth_corners_lose_part_of_the_moment_and_every_loop_closes_inside_the_concrete()
    {
        var cs = Of(Demo.StairTypes(), StairForm.Sharre); Assert.NotEmpty(cs); var full = R.Copy(); full.StairFoldEta = 1;
        foreach (var c in cs)
        {
            Assert.True(c.Sag <= c.SagLimit + 0.05 && c.Hertz >= 4.95); var loops = c.Sets.Where(s => s.Closed).ToList(); Assert.Contains(loops, s => s.Bar.Name == "stafat e shkelësit"); Assert.Contains(loops, s => s.Bar.Name.Contains("ngritësit")); Assert.All(loops.SelectMany(s => s.Lines), l => Assert.Equal(4, l.Count));
            foreach (var s in c.Sets) Assert.Equal(s.Lines.Count, s.Bar.Count);
        }
        var weak = cs[0]; var strong = StairOther.Find(StairOther.Run(Demo.StairTypes(), full), weak.F.Id)!; Assert.True(weak.AsReqB > strong.AsReqB * 1.2);
    }

    [Fact]
    public void Transverse_flight_spans_between_the_walls_and_the_u_bars_lap_with_the_slab_bars()
    {
        var c = Of(Demo.StairTypes(), StairForm.Terthore).First(); Assert.True(c.Left!.Wall && c.Right!.Wall); Assert.Equal(c.PFlight * Math.Pow(c.L / 1000, 2) / 8, c.MSpan, 0.01);
        var us = c.Sets.Where(s => s.Bar.Shape == "U").ToList(); Assert.NotEmpty(us); Assert.All(us.SelectMany(s => s.Lines), l => { double w0 = (l[0].XY - c.F.From).Dot(c.F.Dir.Perp), w1 = (l[1].XY - c.F.From).Dot(c.F.Dir.Perp); Assert.InRange(w0, c.F.W0, c.F.W1); Assert.False(w1 > c.F.W0 && w1 < c.F.W1); });
        Assert.True(c.Leg >= 0.2 * c.L);
    }

    [Fact]
    public void Sheets_table_list_and_3d_show_the_same_bars()
    {
        var p = Demo.StairTypes(); var log = new List<string>(); var all = StairOther.Run(p, R); var sheets = Pipeline.StairSheets(p, R, log).Where(s => s.Title.EndsWith("ARMIMI")).ToList();
        foreach (var m in new[] { "SHK7", "SHK8", "SHK9" })
        {
            var mine = sheets.Where(s => s.Title.StartsWith("SHKALLA " + m)).ToList(); Assert.NotEmpty(mine); Assert.All(mine, s => { Assert.Equal("A2 horizontal", s.Format.Name); Assert.Empty(Clash(s)); });
            double kg = all.Where(c => c.Mark == m).Sum(c => c.Weight), book = Quantities.All(p, R, log, asSheets: true).Where(q => q.Mark == m).SelectMany(q => q.Sched.Rows).Sum(x => x.Weight); Assert.InRange(book, kg * 0.97, kg * 1.03);
        }
        // lista e dritares: të njëjtat elemente si te kontrolli, asnjë i harruar
        var checks = Checker.Run(p, R).Where(e => e.Cat == Cat.Stair).ToList(); var items = Components.List(p, R, Components.Stairs, checks); Assert.Equal(checks.SelectMany(e => e.Ids).ToHashSet().Order(), items.SelectMany(i => i.Ids).ToHashSet().Order()); Assert.Equal(items.Count, items.Select(i => i.Group + i.Mark).Distinct().Count());
        // 3D: shufrat dalin te kati i elementit që u klikua, edhe kur tipi përsëritet
        foreach (var c in all) foreach (var (id, f) in c.Places)
        {
            var o = Bars3D.Of(p, R, StairDesign.Kind, id); Assert.NotNull(o); var pts = o!.Value.Bars.SelectMany(b => new[] { b.A, b.B }).ToList(); Assert.NotEmpty(pts); var e = p.Elements.First(x => x.Id == id); var box = Geo.BoundsOf(e.Outline.Select(q => q.XY)).Inflate(2200);
            Assert.All(pts, q => Assert.True(box.Contains(q.XY), $"{c.Title} {id}")); double z = pts.Average(q => q.Z), z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z); Assert.InRange(z, z0 - 400, z1 + 400);
            // pushimi i sharrës del me betonin e vet: një herë si pjesë e krahut që e armon tërthor, herën tjetër vetëm si beton përreth
            if (c.Form != StairForm.Sharre) { Assert.Equal(new[] { id }, o.Value.Ids); continue; }
            Assert.Equal(new[] { f.Lower, f.Upper }.Count(x => x.Landing), o.Value.Ids.Count - 1 + o.Value.Around.Count);
            foreach (var x in o.Value.Ids) Assert.Equal(o.Value.Ids.Order(), Bars3D.Of(p, R, StairDesign.Kind, x)!.Value.Ids.Order());
        }
    }

    /// <summary>Te modeli i analizës krahu konsol dhe tërthor ngarkon murin që e mban, jo soletën te dy skajet; pesha mbetet e njëjta.</summary>
    [Fact]
    public void Analysis_model_puts_the_load_on_the_side_walls()
    {
        var p = Demo.StairTypes(); var all = StructModel.Of(p, R); var roots = StairOther.Roots(p, R); var flights = StairOther.Flights(p, R).Where(f => f.Form != StairForm.Sharre).ToList(); Assert.Equal(flights.Select(f => f.Id).Order(), roots.Keys.Order());
        foreach (var form in new[] { StairForm.Konsol, StairForm.Terthore })
        {
            var f = flights.First(x => x.Form == form); int walls = form == StairForm.Konsol ? 1 : 2; Assert.Equal(walls * (f.N - 1), roots[f.Id].Count);
            Assert.All(roots[f.Id], q => Assert.Contains(p.Of(Cat.Wall), w => Geo.DistToSeg(q.XY, w.P1.XY, w.P2.XY) < 30 && Math.Min(w.P1.Z, w.P2.Z) <= q.Z && q.Z <= Math.Min(w.P1.Z, w.P2.Z) + w.H));
            var rest = Demo.StairTypes(); rest.Elements.RemoveAll(e => e.Id == f.Id); var m = StructModel.Of(rest, R); var e = p.Elements.First(x => x.Id == f.Id);
            foreach (string c in new[] { "G1", "G2", "QA" })
            {
                double At(StructModel s, bool wall) => -s.NodeLoads.Where(x => x.Key.Case == c && p.Of(Cat.Wall).Any(w => Geo.DistToSeg(s.At(x.Key.Node).XY, w.P1.XY, w.P2.XY) < 30) == wall).Sum(x => x.Value.Z);
                double got = At(all, true) - At(m, true), off = At(all, false) - At(m, false); Assert.Equal(0, off, 3); Assert.True(got > 1, $"{form} {c}: {got}"); if (c == "QA") Assert.Equal(R.StairLive * Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList())) / 1e6, got, 1);
            }
        }
    }

    [Fact]
    public void Armimi_window_has_the_fields_of_each_form_and_a_hand_value_reaches_the_sheet()
    {
        var p = Demo.StairTypes(); var all = StairOther.Run(p, R);
        foreach (var (form, key, text) in new[] { (StairForm.Konsol, "sipër", "3Ø14"), (StairForm.Sharre, "kryesoret", "Ø16/12.5"), (StairForm.Terthore, "kryesoret", "Ø14/12.5") })
        {
            var c = all.First(x => x.Form == form && !x.IsLanding); var s = RebarEditor.Open(p, R, $"shkallë:{c.Places[0].Id}", type: true, bench: true)!; var b = FieldBench.Of(s)!; _o.WriteLine($"{form}: " + string.Join(" | ", b.View.Fields.Select(f => $"{f.Key}={b.Now(f)}")) + $" {b.D.Extents.W:0}x{b.D.Extents.H:0}");
            Assert.True(b.View.Pass); foreach (var f in b.Fields.Where(f => f.Key != EditSession.Scope)) { Assert.True(b.Drawn(f.Key), $"{form} {f.Key}"); Assert.NotEmpty(f.Name); if (f.As.Count > 0) Assert.Equal((b.Now(f), true), (f.As[0].Text, f.As[0].Need > 0 && f.As[0].Have >= f.As[0].Need)); else Assert.Equal(StairForm.Konsol, form); }
            Assert.True(b.SetText(b.Field(key)!, text)); s.Update(b.Values); var now = StairOther.Find(StairOther.Run(s.Current, R), c.F.Id)!; Assert.True(now.Manual); Assert.Equal(text, StairOther.Chosen(now)[key]); Assert.True(now.Weight > c.Weight * (now.Same / (double)c.Same));
        }
        // pushimi: hapet, tregon hekurin dhe thotë që e zgjedh programi
        var ld = all.First(c => c.IsLanding); var sl = RebarEditor.Open(p, R, $"shkallë:{ld.Places[0].Id}", type: true, bench: true)!; Assert.Contains("PUSHIMI", sl.View.Title); Assert.Contains(sl.View.Notes, n => n.Contains("zgjedh programi")); Assert.NotEmpty(sl.View.Preview!.Items);
    }

    [Fact]
    public void An_unreadable_form_is_red_in_the_list_with_the_reason()
    {
        // krahë tërthorë 40 cm të gjerë: programi nuk i merr për shkallë
        var p = Demo.StairTypes(); foreach (var e in p.Elements.Where(e => e.Mark == "SHK9")) { double y = e.Outline.Average(q => q.Y); e.Outline = e.Outline.Select(q => new P3(q.X, y + (q.Y - y) / 3, q.Z)).ToList(); }
        var un = StairDesign.Undesigned(p, R).Where(x => x.Mark == "SHK9").ToList(); Assert.Single(un); var checks = Checker.Run(p, R); var items = Components.List(p, R, Components.Stairs, checks).Where(i => i.Owner == "SHK9").ToList(); _o.WriteLine(string.Join("; ", items.Select(i => $"{i.Mark} {i.Status} {i.Reason}")));
        var it = Assert.Single(items); Assert.Equal(Status.Fail, it.Status); Assert.Equal(un[0].Why, it.Reason); Assert.Contains("nuk projektohet", string.Join(" ", RebarEditor.Open(p, R, it.Ref, type: true, bench: true)!.View.Notes));
        Assert.Equal(checks.Where(c => c.Cat == Cat.Stair && c.Status == Status.Fail).SelectMany(c => c.Ids).ToHashSet().Order(), items.Where(i => i.Status == Status.Fail).SelectMany(i => i.Ids).ToHashSet().Order());
    }
}
