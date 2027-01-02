using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Shufrat e shkallës rrinë brenda betonit edhe kur soleta pas krahut mbaron afër, kur ka vetëm tra, ose kur krahu ka dy shkelje.</summary>
public class StairEdgeTests
{
    readonly ITestOutputHelper _o; public StairEdgeTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default; const double Lh = 9 * 280;
    static List<P3> O(double z, double x0, double y0, double x1, double y1) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };

    /// <summary>Krah 120 cm nga radieri te +1.70; soleta pas tij nis në `from` dhe zgjatet `beyond` (gjerësia y nga `y0`).</summary>
    static VkProject Flight(double beyond, double from = 0, double y0 = -2000, bool beam = false, bool raft = true)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } };
        p.Levels.Add(new Level { Name = "0", Elev = 0 }); p.Levels.Add(new Level { Name = "1", Elev = 1700 });
        p.Elements.Add(new Element { Id = "F", Cat = Cat.Foundation, Type = "Radier", B = 600, Outline = raft ? O(0, -4000, -2000, 1500, 4000) : O(0, 9000, -2000, 12000, 4000) });
        p.Elements.Add(new Element { Id = "H1", Cat = Cat.Stair, Mark = "SHK1", Type = "Shkallë monolite 18", B = 180, Steps = 10, P1 = new P3(0, 600, 0), P2 = new P3(Lh, 600, 1700), Outline = O(0, 0, 0, Lh, 1200) });
        if (beyond > 0) p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "Soletë", B = 200, Outline = O(1700, Lh + from, y0, Lh + from + beyond, 4000) });
        if (beam) p.Elements.Add(new Element { Id = "T", Cat = Cat.Beam, Type = "TRA", B = 300, H = 500, P1 = new P3(Lh + 150, -500, 1700), P2 = new P3(Lh + 150, 2000, 1700) });
        return p;
    }
    static FlightDesign Of(VkProject p) => StairDesign.Run(p, R).Single().Flights.Single();
    static double Far(FlightDesign f) => f.Bars.SelectMany(b => b.Path).Max(q => q.X) - Lh;

    [Theory, InlineData(400), InlineData(650), InlineData(900)]
    public void Bars_stop_at_the_edge_of_a_slab_that_ends_near_the_flight(double beyond)
    {
        var f = Of(Flight(beyond)); _o.WriteLine($"{beyond}: {Far(f):0}");
        Assert.True(Far(f) <= beyond - 20, $"{Far(f):0} > {beyond}");
        if (beyond < 700) Assert.Contains(f.Bars, b => b.Path.Count > 2 && b.Path.Any(q => q.X > Lh + beyond - 60) && b.Path.Select(q => q.Y).Max() - b.Path.Where(q => q.X > Lh + beyond - 60).Min(q => q.Y) > 60);
        // soleta e gjatë: si më parë
        Assert.True(Far(Of(Flight(4000))) > 400);
    }

    [Fact]
    public void Bars_stay_inside_a_lone_beam()
    {
        var f = Of(Flight(0, beam: true)); _o.WriteLine($"{Far(f):0}"); Assert.True(Far(f) <= 280, $"{Far(f):0}");
    }

    [Fact]
    public void A_narrow_strip_beyond_the_flight_gives_no_fixity()
    {
        var near = Of(Flight(350)); Assert.False(near.MonoHi); Assert.Equal(near.M0, near.MSpan, 6);
        var far = Of(Flight(1500)); Assert.True(far.MonoHi); Assert.Equal(0.8 * far.M0, far.MSpan, 6);
    }

    [Fact]
    public void A_gap_between_the_flight_and_its_slab_is_said_with_centimetres()
    {
        string Text(VkProject p) => string.Join("\n", Pipeline.ModelWarnings(p, R).Where(w => w.Contains("shkalla SHK1")));
        Assert.Equal("", Text(Flight(4000)));
        Assert.Contains("mes krahut dhe soletës te +1.70 mbeten 60 cm pa beton", Text(Flight(4000, from: 600)));
        Assert.Contains("vetëm një pjesë e gjerësisë së krahut e prek soletën", Text(Flight(4000, y0: 500)));
        Assert.Contains("pa themel poshtë", Text(Flight(4000, raft: false)));
    }

    /// <summary>Krahu me një deri tri shkelje mes soletave 15 cm: asnjë shufër nuk del nga faqja tjetër e pllakës.</summary>
    [Theory, InlineData(2, 160), InlineData(2, 200), InlineData(3, 150), InlineData(3, 180), InlineData(4, 180)]
    public void Bars_of_a_very_short_flight_stay_between_the_faces(int steps, double t)
    {
        double rise = steps * 170.0, z = 1700 - rise, l = (steps - 1) * 280;
        var p = Flight(4000); var h = p.Elements.First(e => e.Id == "H1"); h.Steps = steps; h.B = t; h.P1 = new P3(Lh - l, 600, z); h.P2 = new P3(Lh, 600, 1700); h.Outline = O(z, Lh - l, 0, Lh, 1200);
        p.Elements.RemoveAll(e => e.Id == "F"); p.Elements.Add(new Element { Id = "S0", Cat = Cat.Slab, Type = "Soletë", B = 150, Outline = O(z, -2000, -2000, Lh - l, 4000) }); p.Elements.Add(new Element { Id = "F", Cat = Cat.Foundation, Type = "Radier", B = 600, Outline = O(-1500, -2000, -2000, 9000, 4000) }); p.Levels.Add(new Level { Name = "0.5", Elev = z });
        p.Elements.First(e => e.Id == "S").B = 150; var f = Of(p); double top = rise, lh = f.F.Lh;
        foreach (var b in f.Bars.Where(b => b.Path.Count > 1 && !b.Name.Contains("shpërndar") && !b.Name.StartsWith("shtesë"))) { _o.WriteLine($"{b.Name}: {string.Join(" ", b.Path.Select(q => $"{q.X:0},{q.Y:0}"))}"); Assert.All(b.Path, q => Assert.InRange(q.Y, (q.X > 0 ? Math.Min(q.X > lh ? top - 150 : 1e9, Math.Max(-150, q.X * 170 / 280 - t * Math.Sqrt(1 + 170.0 * 170 / 280 / 280))) : -150) + 15, q.X < 0 ? -15 : Math.Min(top, (Math.Floor(q.X / 280) + 1) * 170) - 15)); }
    }
}

/// <summary>Hekuri 3D i travetave: çdo brinjë mban shufrat brenda betonit të vet, edhe pranë hapjes ose te forma jo drejtkëndëshe.</summary>
public class JoistBarsTests
{
    static readonly Urim R = Urim.Default;

    [Theory, InlineData("ST 30 traveta një drejtim", 0), InlineData("ST 30 traveta të kryqëzuara", 0), InlineData("ST 30 traveta një drejtim", 2400), InlineData("ST 30 traveta të kryqëzuara", 2400)]
    public void Bars_of_joists_stop_at_the_opening_and_at_the_edge(string type, double dx)
    {
        var c = Room(9000, 7000).SlabOf(type, 300, 0, -150, -150, 9150, -150, 9150, 7150, -150, 7150); double x0 = 2000 + dx, x1 = x0 + 2600, y0 = 1800, y1 = 5100;
        c.Hole(x0, y0, x1, y0, x1, y1, x0, y1); var p = c.P; var s = p.Of(Cat.Slab).Single(); var ds = new BarDesigns(p, R); int n = 0;
        foreach (var pn in ds.Joists.SelectMany(j => j.Panels))
            foreach (var b in Bars3D.Of(ds, JoistDesign.Kind, s.Id, pn.Part)!.Value.Bars)
            {
                n++; for (int i = 0; i <= 20; i++)
                {
                    var q = b.A + (b.B - b.A) * (i / 20.0); Assert.True(q.X > -160 && q.X < 9160 && q.Y > -160 && q.Y < 7160, $"jashtë buzës: Ø{b.Dia} {q.X:0},{q.Y:0}");
                    Assert.False(q.X > x0 + 5 && q.X < x1 - 5 && q.Y > y0 + 5 && q.Y < y1 - 5, $"brenda hapjes: Ø{b.Dia} L={(b.B - b.A).Len:0} {q.X:0},{q.Y:0},{q.Z:0}");
                }
            }
        Assert.True(n > 100, $"{n}");
    }

    /// <summary>Kanali brenda një fushe travetash (edhe nën 5 % e saj) i pret brinjët që e takojnë; drejtimi i fushës mbetet ai pa hapje. Vrima nën 30 cm futet te blloku.</summary>
    [Theory, InlineData(9000, 7000, 1250, 1400, true), InlineData(6700, 6700, 700, 900, true), InlineData(7000, 9000, 900, 700, true), InlineData(6700, 6700, 250, 250, false), InlineData(6960, 6700, 250, 250, false)]
    public void A_service_opening_cuts_the_ribs_it_meets(double l, double b, double w, double h, bool cut)
    {
        P2[] Dirs(bool hole, out JoistPanel pn)
        {
            var c = Room(l, b).SlabOf("ST 30 traveta një drejtim", 300, 0, -150, -150, l + 150, -150, l + 150, b + 150, -150, b + 150); if (hole) c.Hole(1500, 1700, 1500 + w, 1700, 1500 + w, 1700 + h, 1500, 1700 + h);
            pn = new BarDesigns(c.P, R).Joists.SelectMany(j => j.Panels).Single(); return pn.Dirs.Select(d => d.W).ToArray();
        }
        var d0 = Dirs(false, out var whole); var d1 = Dirs(true, out var pn); Assert.Null(whole.Area); Assert.Equal(d0, d1); Assert.NotNull(pn.Area); Assert.Equal(whole.Dirs[0].Ln, pn.Dirs[0].Ln, 0);
        var hole = new Box(1500, 1700, 1500 + w, 1700 + h); var lines = pn.Lines[0];
        foreach (var ln in lines) for (int i = 1; i < 40; i++) { var q = ln.A + (ln.B - ln.A) * (i / 40.0); Assert.False(hole.Inflate(-20).Contains(q), $"brinja kalon te hapja {q.X:0},{q.Y:0}"); }
        // tubi deri 30 cm: asnjë brinjë e prerë; ajo që bie mbi të zhvendoset anash ose ndahet në dy
        if (!cut) { Assert.Empty(pn.Heads); Assert.All(lines, x => Assert.Equal(lines.Max(y => y.Ln), x.Ln, 0)); foreach (var x in lines) for (int i = 1; i < 80; i++) Assert.False(hole.Inflate(R.JoistRib / 2 - 3).Contains(x.A + (x.B - x.A) * (i / 80.0))); return; }
        Assert.Contains(lines, x => x.Ends.Any(e => e != JoistEnd.Cont) && x.Ln < 0.8 * lines.Max(y => y.Ln));
    }

    /// <summary>
    /// Te travetat e kryqëzuara kanali që hyn pak te gjerësia e një brinje, pa e prekur boshtin e saj: brinja derdhet ngjitur me buzën, ose (kur nga ana tjetër ka një
    /// kanal tjetër) ndahet te hapja. Në asnjë rast shufrat e brinjës nuk kalojnë nëpër hapje.
    /// </summary>
    [Theory, InlineData(true, 12, false), InlineData(false, 12, false), InlineData(true, 40, false), InlineData(true, 12, true), InlineData(false, 12, true)]
    public void A_cross_joist_rib_that_would_graze_an_opening_passes_beside_it(bool alongX, double by, bool twoDucts)
    {
        const double l = 7000, b = 6700; SlabCase Case() => Room(l, b).SlabOf("ST 30 traveta të kryqëzuara", 300, 0, -150, -150, l + 150, -150, l + 150, b + 150, -150, b + 150);
        var c = Case(); c.Hole(5600, 5300, 5850, 5300, 5850, 5550, 5600, 5550); var w = alongX ? new P2(1, 0) : new P2(0, 1); double At(P2 q) => alongX ? q.Y : q.X;
        double axis = new BarDesigns(c.P, R).Joists.Single().Panels.Single().Lines.SelectMany(x => x).Where(x => Math.Abs((x.B - x.A).Unit.Dot(w)) > 0.9).Select(x => At(x.A)).Where(t => t > 2000).Min();
        c = Case(); void Hole(double u0, double v0, double u1, double v1) { if (alongX) c.Hole(u0, v0, u1, v0, u1, v1, u0, v1); else c.Hole(v0, u0, v1, u0, v1, u1, v0, u1); }
        Hole(1700, axis + by, 2300, axis + by + 400); if (twoDucts) Hole(1900, axis - by - 400, 2500, axis - by);
        var s = c.P.Of(Cat.Slab).Single(); var ds = new BarDesigns(c.P, R); var f = ds.Joists.Single(); var pn = f.Panels.Single(); var holes = s.Holes.Select(h => Geo.BoundsOf(h.Select(q => q.XY))).ToList(); int n = 0;
        foreach (var x in Bars3D.Of(ds, JoistDesign.Kind, s.Id, pn.Part)!.Value.Bars)
        {
            n++; for (int i = 0; i <= 200; i++) { var q = (x.A + (x.B - x.A) * (i / 200.0)).XY; Assert.False(holes.Any(h => h.Inflate(-5).Contains(q)), $"brenda hapjes: Ø{x.Dia} L={(x.B - x.A).Len:0} {q.X:0},{q.Y:0}"); }
        }
        Assert.True(n > 100); var mine = pn.Lines.SelectMany(x => x).Where(x => Math.Abs((x.B - x.A).Unit.Dot(w)) > 0.9).ToList(); double rib = R.JoistRib;
        if (twoDucts) { Assert.DoesNotContain(mine, x => Math.Abs(At(x.A) - axis) < 100 && x.Ln > 0.9 * b); return; }
        // një brinjë e plotë, me faqen te buza e kanalit; blloqet ngushtohen sipas saj
        var moved = Assert.Single(mine, x => Math.Abs(At(x.A) - axis) < 100); Assert.Equal(axis + by - rib / 2, At(moved.A), 0); Assert.Equal(mine.Max(x => x.Ln), moved.Ln, 0); Assert.DoesNotContain(JoistEnd.Free, moved.Ends);
        var pan = Vk.Core.Drawing.PlanSheet.Panels(f.Fl, f.Fl.Supports).Single(q => Vk.Core.Drawing.PlanSheet.IsJoist(q.S.Kind)); var blocks = Vk.Core.Drawing.PlanSheet.Blocks(pan, R, f.Fl.Supports).List; Assert.NotEmpty(blocks); var side = w.Perp;
        for (int i = 1; i < 60; i++) foreach (double o in new[] { -rib / 2 + 3, 0, rib / 2 - 3 }) { var q = moved.A + (moved.B - moved.A) * (i / 60.0) + side * o; Assert.DoesNotContain(blocks, z => Geo.Inside(z, q)); }
    }

    static (SlabCase C, JoistFloor F, JoistPanel P) Duct(double l, double b, double x, double y, double w, double h, string type = "ST 30 traveta një drejtim")
    {
        var c = Room(l, b).SlabOf(type, 300, 0, -150, -150, l + 150, -150, l + 150, b + 150, -150, b + 150); c.Hole(x, y, x + w, y, x + w, y + h, x, y + h);
        var f = new BarDesigns(c.P, R).Joists.Single(); return (c, f, f.Panels.Single());
    }

    /// <summary>
    /// Kanali deri 2 m te travetat në një drejtim: brinjët e prera mbështeten te brinja tërthore në buzë, kjo te brinjët e dyfishta anash; asnjë brinjë nuk mbetet
    /// konsol. Rasti i dytë ka kanalin përballë mesit të fushës (rrezja nga poli e prek), i fundit brinjë gjatë X.
    /// </summary>
    [Theory, InlineData(9000, 7000, 1500, 1700, 1250, 1400), InlineData(9000, 6000, 4000, 1000, 1100, 1000), InlineData(6700, 7000, 1900, 2400, 600, 900), InlineData(9000, 7000, 3000, 3000, 1900, 800), InlineData(6000, 9000, 1700, 3100, 1000, 1250), InlineData(9000, 7000, 2950, 2250, 1250, 1400)]
    public void Ribs_cut_by_a_service_opening_rest_on_a_header(double l, double b, double x, double y, double w, double h)
    {
        var (c, f, pn) = Duct(l, b, x, y, w, h); var s = c.P.Of(Cat.Slab).Single(); var t = Assert.Single(pn.Trims); Assert.Equal(2, t.Heads.Count); var lines = pn.Lines[0]; var hole = new Box(x, y, x + w, y + h);
        Assert.DoesNotContain(lines, q => q.Ends.Contains(JoistEnd.Free)); Assert.Empty(pn.Zones); Assert.DoesNotContain(pn.Checks, q => q.Name.Contains("cepi i lirë") || q.Name.Contains("Mbështetja e brinjëve"));
        Assert.True(pn.Whole); var d = pn.Dirs.Single(); var n = d.W.Perp; double rib = R.JoistRib, wd = R.JoistPrecast ? rib : R.JoistDistWidth;
        foreach (var hd in t.Heads)
        {
            // brinja tërthore në buzë të hapjes, nga brinja e dyfishtë te tjetra (ose te trau)
            double f0 = Math.Min(hd.Face, hd.Face + hd.Side * hd.Wd), f1 = f0 + hd.Wd; Assert.Equal(wd, hd.Wd, 3); Assert.Equal(hd.Side < 0 ? t.Hole.Min(q => q.Dot(hd.U)) : t.Hole.Max(q => q.Dot(hd.U)), hd.Face, 1);
            Assert.InRange(hd.Cut.Count, 1, 3); foreach (var ct in hd.Cut) Assert.Contains(lines, q => q.Cut && Math.Abs(q.A.Dot(hd.U.Perp) - ct.V) < 5 && Math.Abs(q.Ln - ct.Ln) < 30);
            for (int k = 0; k < 2; k++) if (hd.Side2[k] is { } ax) Assert.Equal(2, lines.Count(q => q.Ln > 0.9 * lines.Max(z => z.Ln) && Math.Abs(q.A.Dot(hd.U.Perp) - ax) < rib + 1 && !q.Cut));
            // forcat: trau i thjeshtë i llogaritur këtu me integrim numerik
            double own = pn.PEd * wd / 1000 + 1.35 * 25 * wd * pn.Hb / 1e6, len = hd.Ln / 1000, ra = 0, mm = 0; var ps = hd.Cut.Select(q => (X: (q.V - hd.A) / 1000, F: d.Q * q.Ln / 2000)).ToList();
            ra = own * len / 2 + ps.Sum(q => q.F * (len - q.X) / len); double rb = own * len + ps.Sum(q => q.F) - ra;
            for (int i = 0; i <= 400; i++) { double z = len * i / 400; mm = Math.Max(mm, ra * z - own * z * z / 2 - ps.Where(q => q.X < z).Sum(q => q.F * (z - q.X))); }
            Assert.Equal(Math.Max(ra, rb), hd.V, 1); Assert.InRange(hd.M, 0.98 * mm, 1.02 * mm); Assert.True(2 * Urim.Area(hd.Dia) >= hd.As && hd.V <= hd.VRd);
        }
        // asnjë bllok mbi brinjën tërthore, brinjët e dyfishta ose hapjen
        var pan = Vk.Core.Drawing.PlanSheet.Panels(f.Fl, f.Fl.Supports).Single(q => Vk.Core.Drawing.PlanSheet.IsJoist(q.S.Kind)); var blocks = Vk.Core.Drawing.PlanSheet.Blocks(pan, R, f.Fl.Supports).List; Assert.NotEmpty(blocks);
        foreach (var hd in t.Heads) for (int i = 1; i < 20; i++) for (int j = 1; j < 4; j++) { var q = hd.U * (hd.Face + hd.Side * hd.Wd * j / 4) + hd.U.Perp * (hd.A + hd.Ln * i / 20); Assert.DoesNotContain(blocks, o => Geo.Inside(o, q)); }
        foreach (var ln in lines.Where(q => !q.Cut)) for (int i = 1; i < 30; i++) foreach (double o in new[] { -rib / 2 + 3, rib / 2 - 3 }) { var q = ln.A + (ln.B - ln.A) * (i / 30.0) + n * o; Assert.DoesNotContain(blocks, z => Geo.Inside(z, q)); Assert.False(hole.Inflate(-3).Contains(q)); }
        // tabela dhe 3D: 2 shufra poshtë dhe 2 sipër për çdo brinjë tërthore, me këmbë, brenda betonit
        Assert.Equal(8, f.Bars.Where(q => q.Name.StartsWith("Poz. 9")).Sum(q => q.Count)); Assert.Equal((0, 0), t.Heads.Any(q => JoistDesign.HeadNr(f, pn, q) is (0, _) or (_, 0)) ? (1, 1) : (0, 0));
        var bars = Bars3D.Of(new BarDesigns(c.P, R), JoistDesign.Kind, s.Id, pn.Part)!.Value.Bars; foreach (var hd in t.Heads)
        {
            double a = Math.Min(hd.Face, hd.Face + hd.Side * hd.Wd), e = a + hd.Wd; bool In(P3 q) { double z = new P2(q.X, q.Y).Dot(hd.U); return z > a && z < e; }
            Assert.True(bars.Count(q => q.Dia == hd.Dia && !q.Stirrup && In(q.A) && In(q.B) && (new P2(q.B.X, q.B.Y) - new P2(q.A.X, q.A.Y)).Len > hd.Ln && Math.Abs(q.A.Z - q.B.Z) < 1) >= 2);
        }
        foreach (var q in bars.SelectMany(z => Enumerable.Range(0, 21).Select(i => z.A + (z.B - z.A) * (i / 20.0)))) Assert.False(hole.Inflate(-5).Contains(new P2(q.X, q.Y)), $"brenda hapjes {q.X:0},{q.Y:0},{q.Z:0}");
    }

    /// <summary>Hapja më e madhe se 2 m nuk mbahet nga një brinjë tërthore: brinja e prerë mbetet konsol dhe programi kërkon tra. Te travetat e kryqëzuara mbajnë brinjët e drejtimit tjetër.</summary>
    [Theory, InlineData("ST 30 traveta një drejtim", 2600, true), InlineData("ST 30 traveta të kryqëzuara", 1250, false)]
    public void A_large_opening_asks_for_a_beam(string type, double w, bool free)
    {
        var (_, _, pn) = Duct(9000, 7000, 2000, 2000, w, 1400, type); Assert.Empty(pn.Heads); if (!free) return;
        Assert.Contains(pn.Lines.SelectMany(q => q), q => q.Ends.Contains(JoistEnd.Free)); Assert.NotEmpty(pn.Zones); Assert.Contains(pn.Warnings, q => q.Contains("vendos trarë rreth hapjes") && q.Contains($"{w / 10:0}×140"));
    }

    /// <summary>Brinja që do ta prekte hapjen vetëm me buzën e vet derdhet ngjitur me të: mbetet e plotë nga trau në tra, pa konsolë, pa bllok brenda saj dhe me shufrat në beton.</summary>
    [Theory, InlineData(6000, 8300, 1250, 750, 1750, 250, 0), InlineData(4600, 9500, 1500, 2250, 1700, 950, 2), InlineData(8900, 7600, 1050, 2700, 2100, 600, 0)]
    public void A_rib_that_only_grazes_an_opening_goes_beside_it(double l, double b, double x, double y, double w, double h, int heads)
    {
        var (c, f, pn) = Duct(l, b, x, y, w, h); var hole = new Box(x, y, x + w, y + h); var s = c.P.Of(Cat.Slab).Single(); double hr = R.JoistRib / 2;
        Assert.Equal(heads, pn.Heads.Count()); Assert.NotEmpty(pn.Trims.SelectMany(t => t.Moves));
        var blocks = Vk.Core.Drawing.PlanSheet.Blocks(Vk.Core.Drawing.PlanSheet.Panels(f.Fl, f.Fl.Supports).Single(q => Vk.Core.Drawing.PlanSheet.IsJoist(q.S.Kind)), R, f.Fl.Supports).List;
        foreach (var ln in pn.Lines[0])
        {
            if (w <= 2000) Assert.DoesNotContain(JoistEnd.Free, ln.Ends); var n = (ln.B - ln.A).Unit.Perp;
            for (int i = 1; i < 60; i++) foreach (double o in new[] { -hr + 2, 0, hr - 2 })
            {
                var q = ln.A + (ln.B - ln.A) * (i / 60.0) + n * o; Assert.False(hole.Inflate(-3).Contains(q), $"brinja brenda hapjes te {q.X:0},{q.Y:0}");
                Assert.DoesNotContain(blocks, z => Geo.Inside(z, q));
            }
        }
        foreach (var z in Bars3D.Of(new BarDesigns(c.P, R), JoistDesign.Kind, s.Id, pn.Part)!.Value.Bars) for (int i = 0; i <= 20; i++) { var q = z.A + (z.B - z.A) * (i / 20.0); Assert.False(hole.Inflate(-5).Contains(new P2(q.X, q.Y)), $"Ø{z.Dia} brenda hapjes te {q.X:0},{q.Y:0}"); }
    }

    /// <summary>Hapja që hyn pak te fusha (këtu te cepi ose te faqja) nuk e bën panelin jo-drejtkëndësh: brinjët, stafat dhe rrjeta ndalen te ajo njësoj.</summary>
    [Theory, InlineData("ST 30 traveta një drejtim", 2950, 250, 4200, 1650), InlineData("ST 30 traveta një drejtim", 300, 6750, 1900, 7150), InlineData("ST 30 traveta të kryqëzuara", 300, 6750, 1900, 7150), InlineData("ST 30 traveta të kryqëzuara", 3700, 2012, 6300, 4500)]
    public void A_rib_beside_or_into_an_opening_stays_in_the_concrete(string type, double x0, double y0, double x1, double y1)
    {
        var c = Room(9000, 7000).SlabOf(type, 300, 0, -150, -150, 9150, -150, 9150, 7150, -150, 7150); c.Hole(x0, y0, x1, y0, x1, y1, x0, y1); var s = c.P.Of(Cat.Slab).Single(); var ds = new BarDesigns(c.P, R); int n = 0;
        foreach (var b in ds.Joists.SelectMany(j => j.Panels).SelectMany(pn => Bars3D.Of(ds, JoistDesign.Kind, s.Id, pn.Part)!.Value.Bars))
        {
            n++; for (int i = 0; i <= 20; i++) { var q = b.A + (b.B - b.A) * (i / 20.0); Assert.False(q.X > x0 + 5 && q.X < x1 - 5 && q.Y > y0 + 5 && q.Y < y1 - 5, $"brenda hapjes: Ø{b.Dia} L={(b.B - b.A).Len:0} {q.X:0},{q.Y:0},{q.Z:0}"); }
        }
        Assert.True(n > 100, $"{n}");
    }
}

/// <summary>Këmba e shufrave të pilotës te koka e ngushtë shkurtohet që të mbetet brenda betonit.</summary>
public class PileFootTests
{
    [Theory, InlineData(900, true), InlineData(1000, true), InlineData(1600, false)]
    public void The_foot_of_the_pile_bars_stays_inside_the_cap(double cap, bool shorter)
    {
        var r = Urim.Default; double k = cap / 2; var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" } };
        p.Levels.Add(new Level { Name = "THEMELI", Elev = 0 }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 3000 });
        p.Elements.Add(new Element { Id = "K", Cat = Cat.Foundation, Type = "Kokë pilote", B = 700, Outline = new() { new(-k, -k, 0), new(k, -k, 0), new(k, k, 0), new(-k, k, 0) } });
        p.Elements.Add(new Element { Id = "P", Cat = Cat.Column, Type = "PILOTA D60", B = 600, H = 600, Profile = new Profile { Kind = ShapeKind.Circle, D = 600 }, P1 = new P3(0, 0, -15000), P2 = new P3(0, 0, -700) });
        p.Elements.Add(new Element { Id = "C", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(0, 0, 0), P2 = new P3(0, 0, 3000) });
        PileDesign.Normalize(p); var pd = PileDesign.Run(p, r).Piles.Single(); Assert.True(pd.Foot > 0); Assert.Equal(shorter, pd.Foot < r.Foot(pd.Dia)); Assert.True(pd.Foot >= 8 * pd.Dia);
        foreach (var b in Bars3D.Of(p, r, PileDesign.Kind, "P")!.Value.Bars) foreach (var q in new[] { b.A, b.B }) Assert.True(Math.Max(Math.Abs(q.X), Math.Abs(q.Y)) <= k - 35, $"Ø{b.Dia} {q.X:0},{q.Y:0},{q.Z:0}");
    }
}
