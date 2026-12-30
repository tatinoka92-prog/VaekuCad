using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Soletat dhe radieri me momentet e MIDAS-it: leximi i tabelës, Wood-Armer, mesatarja, faqja e mbështetjes dhe hekuri që del prej tyre.</summary>
public class SlabForceTests
{
    static readonly P2 X = new(1, 0), Y = new(0, 1);

    // ================================================================= marrja nga MIDAS

    /// <summary>Një kat 12 × 10 m pa trarë me katër kolona dhe një mur, i kthyer me një kënd: rrjeta e pllakave nuk është sipas X dhe Y.</summary>
    static VkProject Turned(double deg)
    {
        double a = deg * Math.PI / 180; P3 At(double x, double y, double z) => new(x * Math.Cos(a) - y * Math.Sin(a), x * Math.Sin(a) + y * Math.Cos(a), z);
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } }; p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (var (x, y) in new[] { (0.0, 0.0), (12000, 0), (12000, 10000), (0, 10000) }) p.Elements.Add(new Element { Id = $"K{x:0}{y:0}", Mark = "K", Cat = Cat.Column, Type = "K50x50", B = 500, H = 500, Angle = a, P1 = At(x, y, 0), P2 = At(x, y, 3000), BaseLevel = "PERDHE", TopLevel = "KATI 1" });
        p.Elements.Add(new Element { Id = "M1", Mark = "M1", Cat = Cat.Wall, Type = "MUR", B = 250, H = 3000, P1 = At(4000, 5000, 0), P2 = At(8000, 5000, 0), BaseLevel = "PERDHE", TopLevel = "KATI 1" });
        p.Elements.Add(new Element { Id = "S1", Mark = "S1", Cat = Cat.Slab, Type = "S25", B = 250, BaseLevel = "KATI 1", Outline = new() { At(-250, -250, 3000), At(12250, -250, 3000), At(12250, 10250, 3000), At(-250, 10250, 3000) } }); return p;
    }

    /// <summary>Momenti i vërtetë te boshtet e planit (+ = tërheqje poshtë), i ndryshëm në çdo pllakë dhe rast.</summary>
    static (double X, double Y, double T) True(P2 c, string load) { double k = load switch { "G1" => 1, "G2" => 0.4, "EX" or "EY" => 0.8, _ => load.StartsWith("Q") ? 0.3 : 0 }; return (k * (30 + c.X / 500), k * (-18 + c.Y / 700), k * (9 - c.X / 900)); }

    /// <summary>MIDAS që i shkruan momentet sipas një marrëveshjeje: boshtet e pllakës ose të planit, Mxx dhe Myy të ndërruara, shenja përmbys, përdredhja e kundërt.</summary>
    internal static ForceDesignTests.Midas Fake(VkProject p, StructModel m, bool local = true, bool swap = false, int bend = 1, int twist = 1, double sign = 1)
    {
        P2 C(StructModel.Plate q) => q.N.Aggregate(new P2(0, 0), (s, n) => s + m.At(n).XY) * (1.0 / q.N.Length);
        return new ForceDesignTests.Midas(p, m)
        {
            PlateUnit = (_, _) => (0, 0),
            PlateBend = (q, c) =>
            {
                if (q.Cat == Cat.Wall) return default; var t = MidasForces.Turned(True(C(q), c), local ? SlabPlates.Turn(q.N.Select(m.At).ToArray()) : 0); if (swap) t = (t.Y, t.X, t.T);
                (double X, double Y, double T) r = (bend * t.X, bend * t.Y, twist * t.T); return c is "EX" or "EY" ? (Math.Abs(r.X), Math.Abs(r.Y), Math.Abs(r.T)) : r;
            },
            // forcat e nyjeve të një pllake me përkulje të njëtrajtshme dhe me peshën e saj: gjysma e çdo ane te secila nyje
            PlateNode = (q, c, i) =>
            {
                if (q.Cat == Cat.Wall) return new double[6]; var o = C(q); var t = True(o, c); int k = q.N.Length; double rx = 0, ry = 0, area = q.N.Select((n, j) => (m.At(n).X * m.At(q.N[(j + 1) % k]).Y - m.At(q.N[(j + 1) % k]).X * m.At(n).Y) / 2e6).Sum();
                foreach (int j in new[] { (i + k - 1) % k, i }) { var e = (m.At(q.N[(j + 1) % k]) - m.At(q.N[j])).XY * (Math.Sign(area) / 1000.0); double nx = e.Y / 2, ny = -e.X / 2; ry -= t.X * nx + t.T * ny; rx += t.T * nx + t.Y * ny; }
                var u = (m.At(q.N[i]).XY - o) * 0.001; double fz = c == "G1" ? -25 * 0.25 * Math.Abs(area) / k : 0; return new[] { 0, 0, sign * fz, sign * (rx - fz * u.Y / 2), sign * (ry + fz * u.X / 2), 0 };
            },
        };
    }
    static (VkProject P, StructModel M, MidasMap Map) Sent(double deg) { var p = Turned(deg); var r = ForceDesignTests.Rules(); var m = StructModel.Of(p, r); Assert.DoesNotContain(m.Issues, i => i.Kind == IssueKind.Error); return (p, m, MidasMap.Of(m, p, new DateTime(2026, 12, 1, 10, 0, 0), r)); }

    [Theory]
    [InlineData(true, false, 1, 1, 1)]
    [InlineData(true, false, 1, 1, -1)]
    [InlineData(true, false, -1, -1, 1)]
    [InlineData(true, true, 1, -1, 1)]
    [InlineData(false, false, 1, 1, 1)]
    [InlineData(false, false, 1, -1, -1)]
    [InlineData(false, true, -1, 1, 1)]
    public async Task Moments_are_read_right_whatever_axes_and_signs_the_table_uses(bool local, bool swap, int bend, int twist, double sign)
    {
        var (p, m, map) = Sent(30); Assert.NotEmpty(map.Probes); var f = await ForceDesignTests.Pull(map, Fake(p, m, local, swap, bend, twist, sign)); Assert.DoesNotContain(f.Notes, x => x.Contains("soletave")); Assert.True(f.SlabNote.Contains("ndryshimi nga forcat e nyjeve 0%"), f.SlabNote); Assert.All(map.Probes, q => Assert.Equal(q.Plates.Sum(k => m.Plates.Single(x => x.Id == k).Area) / 1e6 * 0.25 * 25 / 4, q.W, 0.01));
        var s = f.Slabs["S1"]; Assert.Equal(m.Plates.Count(q => q.Elem == "S1"), s.Count); Assert.True(s.Sound(f.Cases.Count)); Assert.Equal(120, s.A.Sum(), 0.1);
        foreach (var load in new[] { "G1", "G2" })
        {
            var a = s.F[f.Cases.IndexOf(load)]; for (int i = 0; i < s.Count; i++) { var c = new P2(s.X[2 * i], s.X[2 * i + 1]); var t = True(c, load); var g = MidasForces.Turned((a[3 * i] * SlabMoments.Unit, a[3 * i + 1] * SlabMoments.Unit, a[3 * i + 2] * SlabMoments.Unit), -s.U[i]); Assert.Equal(t.X, g.X, 0.05); Assert.Equal(t.Y, g.Y, 0.05); Assert.Equal(t.T, g.T, 0.05); }
        }
        Assert.All(s.F[f.Cases.IndexOf("EX")], v => Assert.True(v >= 0)); foreach (var g in f.Cases.Where((_, c) => f.Types[c] == "EP")) Assert.Empty(s.F[f.Cases.IndexOf(g)]);
        // ruhet dhe hapet njësoj
        var back = System.Text.Json.JsonSerializer.Deserialize<MidasForces>(System.Text.Json.JsonSerializer.Serialize(f, VkJson.Options), VkJson.Options)!; Assert.Equal(s.F.SelectMany(q => q), back.Slabs["S1"].F.SelectMany(q => q)); Assert.Equal(f.SlabNote, back.SlabNote);
    }

    [Fact]
    public async Task Moments_that_cannot_be_trusted_are_left_out_and_the_program_design_stays()
    {
        var (p, m, map) = Sent(30); int last = m.Plates.Where(q => q.Elem == "S1").Max(q => q.Id);
        // një pllakë pa një rast; tabela pa kuptim; MIDAS pa tabelën
        var h = Fake(p, m, true, false, 1, 1); h.Skip = (q, c) => q.Id == last && c == "G2"; var f = await ForceDesignTests.Pull(map, h); Assert.Empty(f.Slabs); Assert.Equal("", f.SlabNote); Assert.Contains(f.Notes, x => x.Contains("Momentet e soletave nuk u morën") && x.Contains("nuk është e plotë"));
        h = Fake(p, m, true, false, 1, 1); h.PlateBend = (q, _) => (q.Id % 7 * 20 - 60, q.Id % 5 * 20 - 40, q.Id % 3 * 20 - 20); f = await ForceDesignTests.Pull(map, h); Assert.Empty(f.Slabs); Assert.Contains(f.Notes, x => x.Contains("nuk përputhen me forcat e nyjeve"));
        h = Fake(p, m, true, false, 1, 1); h.PlateNode = null; f = await ForceDesignTests.Pull(map, h); Assert.Empty(f.Slabs); Assert.Contains(f.Notes, x => x.Contains("Momentet e soletave")); Assert.NotEmpty(f.Members);
        // tabelat me emra të tjerë kolonash: mesazhi tregon çfarë dha MIDAS, që të shihet menjëherë pse
        h = Fake(p, m, true, false, 1, 1); h.Rename = (t, c) => t.StartsWith("PLATEFORCE") && c == "Load" ? "Load Case" : c; f = await ForceDesignTests.Pull(map, h); Assert.Empty(f.Slabs); Assert.Contains(f.Notes, x => x.Contains("Momentet e soletave") && x.Contains("PLATEFORCEG: kolonat [INDEX, ELEM, LOADCASE, NODE") && x.Contains("rreshti i parë [1, "));
        p.Results = f; Assert.All(SlabDesign.Run(p, new Urim().For(p.Info)).Single(x => x.Fl.Z == 3000).Panels, x => Assert.Null(x.Fe)); Assert.Contains("soleta dhe radierë", Checker.NoForces(p, Checker.Run(p, new Urim().For(p.Info))));
    }

    [Fact]
    public async Task A_model_sent_by_an_older_version_finds_its_slabs_again()
    {
        var (p, m, map) = Sent(30); Assert.False(map.Old); map.Slabs.Clear(); map.Probes.Clear(); map.Slabbing = false; Assert.True(map.OldSlabs); Assert.False(map.OldWalls);
        var f = await ForceDesignTests.Pull(map, Fake(p, m, true, false, 1, 1)); Assert.Empty(f.Slabs); Assert.Contains(f.Notes, x => x.Contains("version të mëparshëm"));
        Assert.True(map.Renew(m)); Assert.False(map.Old); f = await ForceDesignTests.Pull(map, Fake(p, m, true, false, 1, 1)); Assert.Single(f.Slabs); Assert.DoesNotContain(f.Notes, x => x.Contains("soletave"));
    }

    // ================================================================= momenti i projektimit

    /// <summary>Rezultate sintetike për soletën e rastit: pllaka katrore dhe momente si formula. E: tërmeti pa shenjë. ULS = 1.35·G; sizmik = G ± E.</summary>
    static VkProject Solve(SlabCase c, Func<P2, (double X, double Y, double T)> g, Func<P2, (double X, double Y, double T)>? e = null, double size = 250, double turn = 0, bool foot = false, params Element[] more)
    {
        var f = new MidasForces { Cases = { "G1", "EX", "EY" }, Types = { "D", "RS", "RS" }, Combos = { new("SGJK1", "SGJK", new[] { 1.35, 0, 0 }) } }; if (e is not null) f.Combos.Add(new("SIZ1", "SIZ", new[] { 1, 1, 0.3 }));
        foreach (var s in more.Prepend(c.S))
        {
            var o = s.Outline.Select(q => q.XY).ToList(); var at = new List<P2>(); for (double x = o.Min(q => q.X) + size / 2; x < o.Max(q => q.X); x += size) for (double y = o.Min(q => q.Y) + size / 2; y < o.Max(q => q.Y); y += size) if (Geo.Inside(o, new P2(x, y)) && !s.Holes.Any(h => Geo.Inside(h.Select(q => q.XY).ToList(), new P2(x, y)))) at.Add(new P2(x, y));
            int[] Of(Func<P2, (double X, double Y, double T)> m, bool abs) => at.SelectMany(q => { var t = MidasForces.Turned(m(q), turn); return new[] { t.X, t.Y, t.T }.Select(v => (int)Math.Round((abs ? Math.Abs(v) : v) / SlabMoments.Unit)); }).ToArray();
            f.Slabs[s.Id] = new SlabMoments { X = at.SelectMany(q => new[] { q.X, q.Y }).ToArray(), A = at.Select(_ => size * size / 1e6).ToArray(), U = at.Select(_ => turn).ToArray(), Base = foot, F = { Of(g, false), e is null ? Array.Empty<int>() : Of(e, true), Array.Empty<int>() } };
        }
        c.P.Results = f; return c.P;
    }
    static SlabDemand.Field Demand(SlabCase c) { var fl = c.Run().Fl; return SlabDemand.Of(c.P, fl, fl.Slabs.Single(), c.R)!.Fields.Single(); }

    [Theory]
    [InlineData(20, 10, 5, 25, 0)]          // poshtë: mx + |mxy|; sipër: s'ka
    [InlineData(-20, -10, 5, 0, 25)]        // sipër njësoj
    [InlineData(20, -10, 5, 22.5, 0)]       // pingul i shtypur më shumë se përdredhja: mx + mxy²/|my|
    [InlineData(-3, 20, 5, 2, 8)]           // −3 + 5 poshtë, 3 + 5 sipër, sepse 5 > ... me my të tërhequr
    [InlineData(4, 4, 0, 4, 0)]
    public void Twist_is_added_as_wood_and_armer_ask(double mx, double my, double mt, double bottom, double top)
    {
        foreach (double turn in new[] { 0, 27.0 })
        {
            var c = Room(6000, 5000).Slab(200, 0, 0, 0, 6000, 0, 6000, 5000, 0, 5000); Solve(c, _ => (mx / 1.35, my / 1.35, mt / 1.35), turn: turn); var f = Demand(c); Assert.All(f.Need(X, true), v => Assert.Equal(bottom, v, 0.05)); if (my < 0 == mx < 0 || mt == 0) Assert.All(f.Need(X, false), v => Assert.Equal(top, v, 0.05));
        }
    }

    [Fact]
    public void The_earthquake_pulls_both_faces_and_the_raft_takes_its_overstrength()
    {
        var c = Room(6000, 5000).Slab(200, 0, 0, 0, 6000, 0, 6000, 5000, 0, 5000); Solve(c, _ => (10, 0, 0), _ => (25, 0, 0)); var f = Demand(c); Assert.All(f.Need(X, true), v => Assert.Equal(35, v, 0.05)); Assert.All(f.Need(X, false), v => Assert.Equal(15, v, 0.05));
        // radieri: 1.4·E te sjellja plastike, 1.0 kur q ≤ 1.5
        Solve(c, _ => (10, 0, 0), _ => (25, 0, 0), foot: true); Assert.All(Demand(c).Need(X, true), v => Assert.Equal(10 + 1.4 * 25, v, 0.05)); c.Rules = new Urim { SpectrumQ = 1.5 }; Assert.All(Demand(c).Need(X, true), v => Assert.Equal(35, v, 0.05));
        c.Rules = new Urim { RaftOver = 1.2 }; Assert.All(Demand(c).Need(X, true), v => Assert.Equal(40, v, 0.05));
    }

    [Fact]
    public void A_peak_is_shared_by_the_bars_of_its_strip_and_reaches_the_face_of_the_support()
    {
        var c = Room(6000, 5000).Slab(200, 0, 0, 0, 6000, 0, 6000, 5000, 0, 5000); Solve(c, q => (Math.Abs(q.Y - 2625) < 1 ? 100 : 20, 0, 0)); var f = Demand(c); var m = f.Need(X, true); var on = Enumerable.Range(0, f.C.Length).Select(i => new SlabDemand.Spot(i, f.C[i].Y, f.C[i].X, 0, 0)).ToList();
        Assert.Equal(1.35 * (100 + 3 * 20) / 4, SlabDemand.Most(f, m, on, 1000), 0.1); Assert.Equal(135, SlabDemand.Most(f, m, on, 250), 0.1);
        // rënie e drejtë nga faqja: 60 te x = 0, 20 për metër; pllaka e parë e lexon te 125 mm
        Solve(c, q => (0, 60 - q.X * 0.02, 0)); f = Demand(c); m = f.Need(Y, true); var near = Enumerable.Range(0, f.C.Length).Select(i => (i, f.C[i].Y, f.C[i].X)).ToList(); Assert.Equal(1.35 * 60, SlabDemand.AtFace(f, m, near, 1000), 0.3); Assert.Equal(1.35 * 60, SlabDemand.AtFace(f, m, near, 1000, 2500), 0.3);
        // maja shumë e mprehtë: jo më shumë se 1.5 herë vlera e pllakës së parë
        Solve(c, q => (0, q.X < 200 ? 60 : 0, 0)); f = Demand(c); Assert.InRange(SlabDemand.AtFace(f, f.Need(Y, true), near, 1000), 1.35 * 60, 1.5 * 1.35 * 60 + 0.1);
    }

    // ================================================================= hekuri

    [Fact]
    public void A_panel_takes_the_larger_moment_or_the_one_the_rule_asks_for()
    {
        SlabCase Case(int rule) { var c = Room(5000, 5000).Slab(180, 0, -150, -150, 5150, -150, 5150, 5150, -150, 5150); c.Rules = new Urim { SlabMidas = rule }; return c; }
        var c0 = Case(0); var (own, j) = At(c0.Run(), 2500, 2500, X); double m0 = own.MSpan[j]; Assert.Null(own.Fe);
        (double Need, SlabPanelDesign P) With(int rule, double m) { var c = Case(rule); Solve(c, _ => (m / 1.35, 1, 0)); var (p, k) = At(c.Run(), 2500, 2500, X); return (p.AsBot[k], p); }
        var (a0, _) = With(2, 60); Assert.Equal(own.AsBot[j], a0, 1); Assert.Null(With(2, 60).P.Fe);
        // 60 kNm/m: As nga përkulja, edhe te rrjeta e vendosur; momenti i vogël nuk e ul hekurin e programit, përveçse kur rregulli merr vetëm MIDAS-in
        double d = 180 - c0.P.Info.CoverSlab - 5, req = WallDesign.AsBending(60, d, c0.R); var (a1, p1) = With(0, 60); Assert.InRange(a1, 0.98 * req, 1.12 * req); Assert.NotNull(p1.Fe); Assert.True(p1.ProvBot(j) >= a1 - 1); Assert.True(m0 > 3); Assert.Equal(own.AsBot[j], With(0, 2).Need, 1); Assert.True(With(1, 2).Need <= own.AsBot[j] + 1);
    }

    /// <summary>Soletë pa trarë 12 × 12 m me kolona te skajet dhe një mur 4 m në mes.</summary>
    static SlabCase Flat() => new SlabCase().Col(0, 0).Col(12000, 0).Col(0, 12000).Col(12000, 12000).Col(6000, 0).Col(6000, 12000).Col(0, 6000).Col(12000, 6000).Wall(4000, 6000, 8000, 6000).Slab(220, 0, -200, -200, 12200, -200, 12200, 12200, -200, 12200);

    [Fact]
    public void A_flat_slab_has_top_bars_over_its_walls_even_before_the_analysis()
    {
        var c = Flat(); var fd = c.Run(); var top = fd.Sets.Where(s => s.Role == SlabSet.Extra && s.Layer == SlabLayer.Top).SelectMany(s => s.Bars.Select(b => (s, b))).ToList(); double half = 125 + c.R.FlatReach * 6000;
        // pingul me murin: në gjithë gjatësinë, ≥ 0.30·l nga faqja në çdo anë
        for (double x = 4200; x < 7900; x += 400) Assert.Contains(top, t => Math.Abs((t.b.E - t.b.S).Unit.Dot(Y)) > 0.99 && Math.Abs(t.b.S.X - x) <= 300 && Math.Min(t.b.S.Y, t.b.E.Y) < 6000 - half + 60 && Math.Max(t.b.S.Y, t.b.E.Y) > 6000 + half - 60);
        // te skajet e lira edhe përgjatë murit, si te kolona
        foreach (double x in new[] { 4000.0, 8000 }) Assert.Contains(top, t => Math.Abs((t.b.E - t.b.S).Unit.Dot(X)) > 0.99 && Math.Abs(t.b.S.Y - 6000) < 600 && Math.Min(t.b.S.X, t.b.E.X) < x - 300 && Math.Max(t.b.S.X, t.b.E.X) > x + 300);
        var need = fd.Needs.Where(n => n.Kind == "muri").ToList(); Assert.Equal(3, need.Count); Assert.All(need, n => { Assert.Equal(SlabLayer.Top, n.Layer); Assert.True(n.Prov >= n.Need - 1, $"{n.Prov:0} < {n.Need:0}"); }); Assert.Contains(fd.Notes, n => n.StartsWith("Shtesat sipër mbi muret"));
        var lines = c.Lines(); Assert.Contains(lines, l => l.Name.StartsWith("As mbi murin") && l.Ok); Assert.DoesNotContain(lines, l => l.Name.StartsWith("As nën murin"));
    }

    [Fact]
    public void Supports_beside_the_line_of_a_wall_or_a_slanted_wall_are_not_taken_for_an_overhang()
    {
        static double Most(SlabCase c, P2 w) => c.Run().Needs.Where(n => n.Kind == "muri" && Math.Abs(n.W.Dot(w)) > 0.99).Max(n => n.Need);
        SlabCase Case(params double[] xs) { var c = new SlabCase().Wall(6000, 4000, 6000, 8000); foreach (double x in xs) c.Col(x, 0).Col(x, 12000); c.Col(0, 6000).Col(12000, 6000); return c.Slab(220, 0, -200, -200, 12200, -200, 12200, 12200, -200, 12200); }
        // kolonat 3 m anash vijës së murit e mbajnë soletën njësoj si kolona përballë tij; konsoli 4.2 m do të kërkonte shumë herë më shumë
        double front = Most(Case(0, 6000, 12000), Y), beside = Most(Case(0, 3000, 9000, 12000), Y), d = 220 - 25 - 15, lip = WallDesign.AsBending(9 * 4.2 * 4.2 / 2, d, new SlabCase().R); Assert.InRange(beside, 0.6 * front, 1.7 * front); Assert.True(beside < 0.5 * lip, $"{beside:0} {lip:0}");
        // përballë vetëm një mur i pjerrët: hapësirë mes dy mureve, jo konsol deri te buza
        var s = new SlabCase().Col(0, 0).Col(6000, 0).Col(12000, 0).Col(0, 6000).Col(12000, 6000).Wall(4000, 6000, 8000, 6000).Wall(2000, 10400, 10000, 11800).Slab(220, 0, -200, -200, 12200, -200, 12200, 12200, -200, 12200); lip = WallDesign.AsBending(9 * 6.1 * 6.1 / 2, d, s.R); Assert.True(Most(s, Y) < 0.5 * lip);
    }

    [Fact]
    public void The_earthquake_asks_for_bars_under_the_slab_at_the_wall_too()
    {
        // moment i madh i kthyeshëm pranë murit, i vogël larg tij
        var c = Flat(); bool Near(P2 q) => q.X is > 3000 and < 9000 && Math.Abs(q.Y - 6000) < 1500; Solve(c, q => (0, Near(q) ? -20 : 5, 0), q => (0, Near(q) ? 80 : 2, 0)); var fd = c.Run(); var low = fd.Needs.Where(n => n.Kind == "muri" && n.Layer == SlabLayer.Bottom && Math.Abs(n.W.Dot(Y)) > 0.99).ToList(); var one = Assert.Single(low);
        double d = 220 - c.P.Info.CoverSlab - 15; Assert.InRange(one.Need, WallDesign.AsBending(50, d, c.R), WallDesign.AsBending(75, d - 10, c.R)); Assert.True(one.Prov >= one.Need - 1); Assert.Contains(fd.Sets, s => s.Role == SlabSet.Extra && s.Layer == SlabLayer.Bottom && Math.Abs(s.W.Dot(Y)) > 0.99);
        Assert.Contains(c.Lines(), l => l.Name.StartsWith("As nën murin") && l.Ok); Assert.Contains(fd.Notes, n => n.Contains("Wood-Armer"));
    }

    [Fact]
    public void A_door_between_two_walls_is_bridged_once()
    {
        var c = new SlabCase().Col(0, 0).Col(12000, 0).Col(0, 12000).Col(12000, 12000).Col(6000, 0).Col(6000, 12000).Col(0, 6000).Col(12000, 6000).Wall(3500, 6000, 5500, 6000).Wall(6500, 6000, 8500, 6000).Slab(220, 0, -200, -200, 12200, -200, 12200, 12200, -200, 12200); Solve(c, q => q.X is > 2500 and < 9500 && Math.Abs(q.Y - 6000) < 1500 ? (-60, -30, 0) : (5, 5, 0)); var fd = c.Run();
        var along = fd.Needs.Where(n => n.Kind == "muri" && Math.Abs(n.W.Dot(X)) > 0.99 && n.Layer == SlabLayer.Top).ToList(); Assert.Equal(3, along.Count); Assert.All(along, n => Assert.True(n.Prov >= n.Need - 1));
        // mbi derë një grup që hyn te të dy muret
        var bars = fd.Sets.Where(s => s.Role == SlabSet.Extra && s.Layer == SlabLayer.Top && Math.Abs(s.W.Dot(X)) > 0.99).SelectMany(s => s.Bars).Where(b => Math.Abs(b.S.Y - 6000) < 200 && Math.Min(b.S.X, b.E.X) < 5400 && Math.Max(b.S.X, b.E.X) > 6600).ToList(); Assert.NotEmpty(bars); Assert.Equal(bars.Count, bars.Select(b => Math.Round(b.S.Y)).Distinct().Count());
    }

    [Fact]
    public void Crossed_ribs_take_the_moment_of_their_own_width()
    {
        SlabCase Case(int rule = 0) { var c = Room(7000, 6000).SlabOf("TRAVETA 30", 300, 0, 0, 0, 7000, 0, 7000, 6000, 0, 6000); c.Rules = new Urim { SlabMidas = rule }; return c; }
        var own = Case().Joists().Panels.Single(); Assert.True(own.Cross); Assert.All(own.Dirs, d => Assert.Null(d.Fe));
        var c = Case(); Solve(c, _ => (90 / 1.35, 75 / 1.35, 0)); var pn = c.Joists().Panels.Single(); Assert.Equal(2, pn.Dirs.Count);
        foreach (var d in pn.Dirs) { double m = (Math.Abs(d.W.Dot(X)) > 0.9 ? 90 : 75) * pn.I / 1000; Assert.Equal(m, d.Fe!.Value.Span, 0.1); Assert.Equal(m, d.MSpan, 0.1); Assert.Equal(0, d.Fe.Value.A, 0.1); Assert.True(d.AsBotProv > own.Dirs.Single(x => Math.Abs(x.W.Dot(d.W)) > 0.9).AsBotProv); }
        // mbi trarët M− i programit mbetet, sepse është më i madh
        for (int k = 0; k < 2; k++) for (int e = 0; e < 2; e++) Assert.Equal(own.Dirs[k].MSup[e], pn.Dirs[k].MSup[e], 0.01);
        c = Case(2); Solve(c, _ => (90, 75, 0)); Assert.All(c.Joists().Panels.Single().Dirs, d => Assert.Null(d.Fe));
    }

    [Fact]
    public void Typical_floors_take_the_worst_of_the_storeys_they_stand_for()
    {
        var c = Room(5000, 5000).Slab(180, 0, -150, -150, 5150, -150, 5150, 5150, -150, 5150); c.P.Levels.Add(new Level { Name = "KATI 2", Elev = 6000 }); var up = new List<Element>();
        foreach (var e in c.P.Elements.ToList()) { var q = System.Text.Json.JsonSerializer.Deserialize<Element>(System.Text.Json.JsonSerializer.Serialize(e, VkJson.Options), VkJson.Options)!; q.Id += "-2"; q.P1 = q.P1 with { Z = q.P1.Z + 3000 }; q.P2 = q.P2 with { Z = q.P2.Z + 3000 }; q.Outline = q.Outline.Select(o => o with { Z = o.Z + 3000 }).ToList(); if (q.BaseLevel.Length > 0) (q.BaseLevel, q.TopLevel) = ("KATI 1", "KATI 2"); up.Add(q); }
        c.P.Elements.AddRange(up); var top = up.Single(e => e.Cat == Cat.Slab); Solve(c, _ => (10, 10, 0), more: top); var s2 = c.P.Results!.Slabs[top.Id]; for (int i = 0; i < s2.F[0].Length; i++) s2.F[0][i] *= 4;
        var fd = SlabDesign.Run(c.P, c.R).First(f => f.Panels.Count > 0); var (p, j) = At(fd, 2500, 2500, X); Assert.Equal(fd.Fl.Levels.Count, p.Fe!.Floors); if (fd.Fl.Levels.Count == 2) Assert.Equal(54, p.Fe.Span[j], 0.3); else Assert.Equal(13.5, p.Fe.Span[j], 0.3);
    }
}
