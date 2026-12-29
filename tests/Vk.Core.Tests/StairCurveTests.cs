using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Pllakat në hapësirë me elementë të fundmë: rastet që kanë zgjidhje të mbyllur.</summary>
public class ShellFeTests
{
    /// <summary>Drejtkëndësh a×b në planin e dhënë nga u dhe v, me m×n kuadrate.</summary>
    static (ShellFe Fe, Func<int, int, int> Id) Plate(double a, double b, double t, int m, int n, P3 u, P3 v)
    {
        var fe = new ShellFe { E = 30000, Nu = 0.2 }; int Id(int i, int j) => i * (n + 1) + j;
        for (int i = 0; i <= m; i++) for (int j = 0; j <= n; j++) fe.Nodes.Add(u * (a * i / m) + v * (b * j / n));
        for (int i = 0; i < m; i++) for (int j = 0; j < n; j++) { if ((i + j) % 2 == 0) { fe.Tris.Add((Id(i, j), Id(i + 1, j), Id(i + 1, j + 1), t)); fe.Tris.Add((Id(i, j), Id(i + 1, j + 1), Id(i, j + 1), t)); } else { fe.Tris.Add((Id(i, j), Id(i + 1, j), Id(i, j + 1), t)); fe.Tris.Add((Id(i + 1, j), Id(i + 1, j + 1), Id(i, j + 1), t)); } }
        return (fe, Id);
    }

    static double[] Down(ShellFe fe, double q)
    {
        var f = new double[fe.Nodes.Count * 6];
        foreach (var (a, b, c, _) in fe.Tris) { double w = q * Math.Abs((fe.Nodes[b].XY - fe.Nodes[a].XY).Cross(fe.Nodes[c].XY - fe.Nodes[a].XY)) / 2 / 3; f[a * 6 + 2] -= w; f[b * 6 + 2] -= w; f[c * 6 + 2] -= w; }
        return f;
    }

    [Fact]
    public void A_square_plate_on_four_sides_bends_as_in_the_tables()
    {
        // pllaka katrore e mbështetur thjesht, ν = 0.2: w = 0.00406·q·a⁴/D
        const double a = 4000, t = 200, q = 0.01; const int n = 16; var (fe, id) = Plate(a, a, t, n, n, new(1, 0, 0), new(0, 1, 0));
        for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++) { fe.Fix(id(i, j), 0, 1, 5); if (i == 0 || j == 0 || i == n || j == n) fe.Fix(id(i, j), 2); }
        var r = fe.Solve(new[] { Down(fe, q) })[0]; double d = 30000 * t * t * t / 12 / (1 - 0.04); double w = -r.U[id(n / 2, n / 2) * 6 + 2];
        Assert.InRange(w / (0.00406 * q * a * a * a * a / d), 0.97, 1.03);
        double up = 0; for (int k = 2; k < r.R.Length; k += 6) up += r.R[k]; Assert.InRange(up / (q * a * a), 0.999, 1.001);
    }

    [Theory]
    [InlineData(0)] [InlineData(30)]
    public void An_inclined_cantilever_strip_has_the_moment_and_the_axial_force_of_the_beam(double deg)
    {
        // konsol i pjerrët me ngarkesë vertikale në skaj: M = P·L·cosα te inkastrimi, N = P·sinα (shtypje kur ngrihet)
        const double L = 3000, b = 500, t = 180, P = 10000; const int m = 24, n = 4; double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
        var (fe, id) = Plate(L, b, t, m, n, new(c, 0, s), new(0, 1, 0)); for (int j = 0; j <= n; j++) fe.Fix(id(0, j), 0, 1, 2, 3, 4, 5);
        var f = new double[fe.Nodes.Count * 6]; for (int j = 0; j <= n; j++) f[id(m, j) * 6 + 2] = -P * (j is 0 or n ? 0.5 : 1) / n;
        var r = fe.Solve(new[] { f })[0]; double w = -r.U[id(m, n / 2) * 6 + 2], want = P * c * c * L * L * L / 3 / (30000 * b * t * t * t / 12);
        Assert.InRange(w / want, 0.95, 1.05);
        double V = 0, M = 0; for (int j = 0; j <= n; j++) { V += r.R[id(0, j) * 6 + 2]; M += r.R[id(0, j) * 6 + 4]; } Assert.InRange(V / P, 0.999, 1.001); Assert.InRange(Math.Abs(M) / (P * L * c), 0.99, 1.01);
    }
}

/// <summary>Krahu helikoidal dhe ai me shkelës të kthyer: forcat, hekuri, kontrollet, fletët, sasitë dhe redaktori.</summary>
public class StairCurveTests
{
    static readonly List<P2> U = new() { new(0, 0), new(900, 0), new(900, 700), new(1700, 700), new(1700, 0), new(2600, 0), new(2600, 1600), new(0, 1600) };
    static readonly Urim R = Urim.Default;

    /// <summary>U e ngushtë me 15 ngritje, nga themeli te kati; walls = muret e kafazit në tri anë.</summary>
    static VkProject Turned(bool walls, double t = 180)
    {
        var p = Demo.LongBeam(3); const double x = 1500, y = 1500;
        p.Elements.Add(new Element { Id = "k1", Cat = Cat.Stair, Type = "VK Shkallë monolite", Mark = "SHK1", B = t, Steps = 15, P1 = new P3(x + 450, y, -500), P2 = new P3(x + 2150, y, 2050), Outline = U.Select(q => new P3(q.X + x, q.Y + y, -500)).ToList() });
        if (walls) foreach (var (id, a, b) in new[] { ("w1", new P2(1375, 1500), new P2(1375, 3225)), ("w2", new P2(1375, 3225), new P2(4225, 3225)), ("w3", new P2(4225, 3225), new P2(4225, 1500)) })
            p.Elements.Add(new Element { Id = id, Cat = Cat.Wall, Type = "M25", Mark = "M1", B = 250, H = 2700, P1 = new P3(a.X, a.Y, -600), P2 = new P3(b.X, b.Y, -600) });
        return p;
    }

    [Fact]
    public void A_helical_stair_is_designed_with_torsion_and_the_load_reaches_the_floors()
    {
        var p = Demo.StairTypes(); var all = StairCurve.Run(p, R); Assert.All(all, c => Assert.Equal("SHK6", c.Mark)); Assert.Equal(3, all.Sum(c => c.Same));
        foreach (var c in all)
        {
            Assert.True(c.F.Helical); Assert.False(c.Fail, c.Why); var f = c.Forces; Assert.InRange((f.Low.V + f.High.V) / f.Load, 0.99, 1.01);
            Assert.InRange(f.Load, 0.95 * c.PFlight * c.F.B * c.F.Len / 1e6, 1.05 * c.PFlight * c.F.B * c.F.Len / 1e6);
            Assert.True(f.MSup > f.MSpan && f.MTwist > 1 && f.TEd > 1); Assert.True(c.AsProvB >= f.LongB && c.AsProvT >= f.LongT && c.AsProvD >= f.CrossB);
            // çdo shufër është brenda pllakës: nga boshti jo më larg se gjysma e gjerësisë
            foreach (var s in c.Sets.Where(s => !s.Cross && !s.Knee)) foreach (var q in s.Lines.SelectMany(l => l).Where(q => c.F.S(q.XY) is var x && x > 1 && x < c.F.Len - 1)) Assert.InRange((q.XY - c.F.At(c.F.S(q.XY), 0)).Len, 0, c.F.B / 2 - 25);
        }
        Assert.Empty(StairDesign.Undesigned(p, R));
        var rows = Checker.Run(p, R).Where(e => e.Cat == Cat.Stair && e.Mark.StartsWith("SHK6")).ToList(); Assert.Equal(all.Count, rows.Count); Assert.All(rows, e => { Assert.Contains("krahu helikoidal", e.Mark); Assert.NotEqual(Status.Fail, e.Status); });
    }

    [Fact]
    public void Bars_longer_than_12_m_are_split_and_every_sketch_has_its_length()
    {
        // e njëjta helikoidale, 2.2 herë më e gjerë: shufrat e jashtme dalin mbi 12 m
        var p = Demo.StairTypes(); foreach (var e in p.Elements.Where(e => e.Mark == "SHK6")) { var c = new P2(e.Outline.Average(q => q.X), e.Outline.Average(q => q.Y)); P3 K(P3 q) => new(c.X + (q.X - c.X) * 2.2, c.Y + (q.Y - c.Y) * 2.2, q.Z); e.Outline = e.Outline.Select(K).ToList(); e.Path = e.Path.Select(K).ToList(); e.P1 = K(e.P1); e.P2 = K(e.P2); }
        var all = StairCurve.Run(p, R).Where(c => c.F.Helical).ToList(); Assert.NotEmpty(all); int split = 0;
        foreach (var c in all) foreach (var s in c.Sets.Where(s => s.Bar.Runs is not null)) { Assert.All(s.Bar.Runs!, x => Assert.True(x.Length <= 12000)); Assert.Equal(s.Bar.Length, SlabBar.Len(s.Bar.Sketch), 1.0); Assert.Equal(s.Lines.Count, s.Bar.Count); }
        foreach (var c in all) split += c.Sets.Where(s => s.Bar.Runs is not null).GroupBy(s => s.Bar.Name).Count(g => g.Count() > 1); Assert.True(split > 0);
    }

    [Fact]
    public void Walls_beside_the_turned_flight_carry_it_and_the_rule_can_leave_them_out()
    {
        var c = Assert.Single(StairCurve.Run(Turned(true), R)); Assert.False(c.F.Helical); Assert.Equal(2, c.F.Turns.Count); Assert.Equal(3, c.F.Legs.Count);
        Assert.InRange(c.Forces.SideLen, 5600, 5900); Assert.InRange(c.Forces.Deflection, 0, 1); Assert.Contains(c.Bars, b => b.Name == "lidhëse te muri");
        // vetëm mbështetja lart mungon në këtë model; trashësia mjafton
        Assert.Equal(new[] { "Mbështetja e krahut" }, c.Checks.Where(x => !x.Ok).Select(x => x.Name)); Assert.Equal(0, c.TNeed);
        var off = R.Copy(); off.StairWallHold = false; var alone = Assert.Single(StairCurve.Run(Turned(true), off)); Assert.Equal(0, alone.Forces.SideLen); Assert.DoesNotContain(alone.Bars, b => b.Name == "lidhëse te muri");
        Assert.True(alone.Forces.Deflection > 10 * c.Forces.Deflection); Assert.True(alone.TNeed > 180, $"{alone.TNeed}"); Assert.Contains(alone.Warnings, w => w.Contains("duhen t ="));
    }

    [Fact]
    public void A_flight_whose_ends_are_almost_in_one_line_is_held_by_its_ends_not_by_a_couple()
    {
        // dy skajet 26 cm larg njëri-tjetrit dhe gjithë krahu në një anë: pa inkastrim njëri skaj do ngrihej me disa herë peshën
        var p = Demo.LongBeam(3); const double x = 1500, y = 1500; var o = new List<P2> { new(0, 0), new(900, 0), new(900, 300), new(1600, 300), new(1600, 260), new(2500, 260), new(2500, 1200), new(0, 1200) };
        p.Elements.Add(new Element { Id = "k1", Cat = Cat.Stair, Type = "VK Shkallë monolite", Mark = "SHK1", B = 180, Steps = 15, P1 = new P3(x + 450, y, -500), P2 = new P3(x + 2050, y + 260, 2050), Outline = o.Select(q => new P3(q.X + x, q.Y + y, -500)).ToList() });
        p.Elements.Add(new Element { Id = "s1", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = new[] { new P2(1000, -3000), new P2(3000, -3000), new P2(3000, 260), new P2(1600, 260) , new P2(1000, 260) }.Select(q => new P3(q.X + x, q.Y + y, 2050)).ToList() });
        var c = Assert.Single(StairCurve.Run(p, R)); var f = c.Forces; Assert.True(f.MonoLo && f.MonoHi && f.NeedsFix); Assert.Equal(0, f.Uplift); Assert.InRange((f.Low.V + f.High.V) / f.Load, 0.99, 1.01);
        Assert.False(c.Fail, c.Why); Assert.Contains(c.Warnings, w => w.Contains("inkastrimi")); Assert.True(c.AsProvT >= f.LongT);
    }

    [Fact]
    public void Every_bar_of_the_turned_flight_is_buildable_and_inside_the_outline()
    {
        var c = Assert.Single(StairCurve.Run(Turned(true), R)); var o = c.F.Outline;
        foreach (var s in c.Sets)
        {
            Assert.InRange(s.Bar.Length, 300, 12000); Assert.Equal(0, s.Bar.Length % 50, 3); Assert.Equal(s.Lines.Count, s.Bar.Count);
            // te këmbët e brendshme shufrat nuk dalin nga betoni; te pllakat e skajeve vazhdojnë, lidhëset hyjnë në mur
            if (s.Bar.Name.StartsWith("lidhëse") || s.Knee) continue;
            foreach (var q in s.Lines.SelectMany(l => l).Where(q => q.Y > 1500 + 1)) Assert.True(Geo.Inside(o, q.XY) || Geo.DistToPoly(o, q.XY) < 1, $"{s.Bar.Name} {q}");
        }
        // kryesoret e çdo këmbe mbulojnë gjerësinë me hapin e zgjedhur
        foreach (var s in c.Sets.Where(s => s.Bar.Name.StartsWith("kryesoret"))) Assert.True((c.F.Legs[s.Leg].W - 2 * 50) / (s.Lines.Count - 1) <= s.Bar.Spacing + 1);
    }

    [Fact]
    public void The_sheets_of_turned_and_helical_stairs_have_no_text_over_text()
    {
        foreach (var p in new[] { Turned(true), Demo.StairTypes() })
        {
            var sheets = Pipeline.StairSheets(p, R, new List<string>(), heights: false).Where(s => s.Title.Contains("ARMIMI")).ToList(); var curved = sheets.Where(s => s.Title.Contains(p.Elements.Any(e => e.Mark == "SHK6") ? "SHK6" : "SHK1")).ToList(); Assert.NotEmpty(curved);
            foreach (var s in curved)
            {
                var t = s.Build(p.Info).Items.OfType<Text>().Where(x => x.S.Trim().Length > 0 && x.Rot == 0).Select(x => (x.S, B: Box(x))).ToList();
                for (int i = 0; i < t.Count; i++) for (int j = i + 1; j < t.Count; j++) Assert.False(t[i].B.Overlaps(t[j].B, -0.4), $"{s.Code}: \"{t[i].S}\" mbi \"{t[j].S}\"");
                Assert.Contains(t, x => x.S.StartsWith("TABELA E HEKURIT")); Assert.Contains(t, x => x.S == "KONTROLLET");
            }
        }
        static Box Box(Text x) { double w = TextMetrics.Width(x.S, x.H); double x0 = x.Ha == HA.Left ? x.At.X : x.Ha == HA.Center ? x.At.X - w / 2 : x.At.X - w, y0 = x.Va == VA.Bottom ? x.At.Y : x.Va == VA.Middle ? x.At.Y - x.H / 2 : x.Va == VA.Top ? x.At.Y - x.H : x.At.Y; return new Box(x0, y0, x0 + w, y0 + x.H); }
    }

    /// <summary>Kur shkalla nuk hyn në A2 me 1:25, fleta e madhe mbushet me 1:20; ajo që hyn mbetet 1:25 dhe zgjedhja me dorë nuk preket.</summary>
    [Fact]
    public void A_large_sheet_is_filled_with_the_larger_scale()
    {
        var p = Demo.StairTypes(); List<Sheet> Of(SheetOptions? o, string mark) => Pipeline.StairSheets(p, R, new List<string>(), 1, true, o ?? new SheetOptions()).Where(s => s.Title.Contains("ARMIMI") && s.Title.Contains(mark)).ToList();
        var six = Of(null, "SHK6"); Assert.NotEmpty(six); Assert.All(six, s => { Assert.Equal("A1", s.Format.Name); Assert.Equal("1:20", s.Scales); }); Assert.All(Of(null, "SHK5"), s => { Assert.Equal("A2 horizontal", s.Format.Name); Assert.Contains("1:25", s.Scales); });
        var hand = new SheetOptions(); hand.ViewPerMark["SHK6"] = 25; Assert.All(Of(hand, "SHK6"), s => Assert.Contains("1:25", s.Scales));
    }

    [Fact]
    public void The_schedule_the_list_the_editor_and_the_3d_view_know_the_curved_stair()
    {
        var p = Demo.StairTypes(); var r = R.For(p.Info); var all = StairCurve.Run(p, r); double kg = all.Sum(c => c.Weight);
        var part = Quantities.All(p, r, new List<string>()).Where(q => q.Group == Quantities.Stairs && q.Mark == "SHK6").ToList(); Assert.InRange(part.Sum(q => q.Sched.Rows.Sum(x => x.Weight)) / kg, 0.98, 1.02);
        var items = Components.List(p, r, Components.Stairs).Where(i => i.Owner == "SHK6").ToList(); Assert.Equal(all.Count, items.Count); Assert.All(items, i => Assert.Contains("helikoidale", i.Section));
        var bars = Bars3D.Of(p, r, StairDesign.Kind, all[0].F.Id); Assert.NotNull(bars); Assert.True(bars!.Value.Bars.Count > 300);
        // vlera me dorë: Ø14/12.5 për të gjitha katet, pastaj vetëm për një kat
        p.Manual.Set(StairDesign.Kind, "SHK6", new Dictionary<string, string> { ["kryesoret"] = "Ø14/12.5" }); Assert.All(StairCurve.Run(p, r), c => { Assert.True(c.Manual); Assert.Equal((14, 125), (c.DiaB, c.SB)); });
        p.Manual.Set(StairDesign.Kind, StairDesign.Key("SHK6", all[0].F.Id), new Dictionary<string, string> { ["kryesoret"] = "Ø16/10" }); var two = StairCurve.Run(p, r); Assert.Equal((16, 100), (StairCurve.Find(two, all[0].F.Id)!.DiaB, StairCurve.Find(two, all[0].F.Id)!.SB)); Assert.Contains(two, c => c.DiaB == 14);
    }

    [Fact]
    public void The_reinforcement_window_of_a_curved_stair_picks_the_bars_and_checks_them()
    {
        var p = Demo.StairTypes(); var cd = StairCurve.Run(p, R)[0]; var s = RebarEditor.Open(p, R, $"shkallë:{cd.F.Id}", type: true, bench: true)!; var b = FieldBench.Of(s)!;
        foreach (var k in new[] { "kryesoret", "sipër", "shpërndarëse" }) { Assert.True(b.Drawn(k), k); var a = Assert.Single(b.Field(k)!.As); Assert.True(a.Need > 0 && a.Have >= a.Need, $"{k} {a}"); }
        Assert.Contains("helikoidale", b.View.Section); Assert.True(b.View.Pass); Assert.InRange(b.D.Extents.W / b.D.Extents.H, 0.5, 4);
        // hekur i pakët me dorë: kontrolli e thotë, dhe kthimi te programi e pastron
        void Go() { s.Update(b.Values); var n = FieldBench.Of(s)!; n.Adopt(b); b = n; }
        Assert.True(b.SetText(b.Field("sipër")!, "Ø10/20")); Go(); Assert.True(b.Hand(b.Field("sipër")!)); Assert.Equal((10, 200), (StairCurve.Run(s.Current, R)[0].DiaT, StairCurve.Run(s.Current, R)[0].ST)); Assert.False(b.View.Pass);
        b.Reset(b.Field("sipër")!); Go(); Assert.False(b.AnyHand); Assert.True(b.View.Pass);
    }

    [Fact]
    public void The_same_flight_is_solved_once_and_a_change_is_seen()
    {
        var a = StairCurve.Run(Turned(true), R)[0]; var b = StairCurve.Run(Turned(true), R)[0]; Assert.Same(a.Forces, b.Forces);
        var p = Turned(true); p.Elements.First(e => e.Id == "w2").H = 100; Assert.True(StairCurve.Run(p, R)[0].Forces.SideLen < a.Forces.SideLen - 1000); Assert.NotSame(a.Forces, StairCurve.Run(Turned(true, 200), R)[0].Forces);
    }
}
