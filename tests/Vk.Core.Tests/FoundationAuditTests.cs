using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Themelet, rastet e auditit: forca e kolonës për gjendjen kufitare, muret mbi radier, kolonat me kënd, kokat me shumë pilota, gropa.</summary>
public class FoundationAuditTests
{
    static readonly Urim R = Urim.Default;
    static List<P2> Box(double a, double b) => new() { new(-a / 2, -b / 2), new(a / 2, -b / 2), new(a / 2, b / 2), new(-a / 2, b / 2) };
    static List<P2> Row(int n, double s, double y = 0) => Enumerable.Range(0, n).Select(i => new P2((i - (n - 1) / 2.0) * s, y)).ToList();
    static VkProject One(List<P2> foot, string type, double h, (double X, double Y, double B, double H, double Deg, double N) c, List<P2>? piles = null, double tip = -20000)
    {
        const double top = -1500; var p = new VkProject { Source = "demo", Info = new ProjectInfo { Concrete = "C30/37" } };
        p.Levels.Add(new Level { Name = "THEMELI", Elev = top }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 });
        p.Grids.Add(new Grid { Name = "1", A = new P2(0, -5000), B = new P2(0, 5000) }); p.Grids.Add(new Grid { Name = "A", A = new P2(-5000, 0), B = new P2(5000, 0) });
        p.Elements.Add(new Element { Id = "F1", Cat = Cat.Foundation, Type = type, B = h, Outline = foot.Select(q => new P3(q.X, q.Y, top)).ToList() });
        p.Elements.Add(new Element { Id = "C1", Cat = Cat.Column, Type = "K", B = c.B, H = c.H, Angle = c.Deg * Math.PI / 180, P1 = new P3(c.X, c.Y, top), P2 = new P3(c.X, c.Y, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE", Req = new Requirement { AsLong = 0.012 * c.B * c.H, NEd = c.N, NEdMin = 0.5 * c.N, Source = "demo" } });
        int k = 1; foreach (var q in piles ?? new()) p.Elements.Add(new Element { Id = $"P{k++}", Cat = Cat.Column, Type = "PILOTA D60", B = 600, H = 600, Profile = new Profile { Kind = ShapeKind.Circle, D = 600 }, P1 = new P3(q.X, q.Y, top - h + 100), P2 = new P3(q.X, q.Y, tip) });
        PileDesign.Normalize(p); return p;
    }
    static CapDesign Cap(VkProject p) => PileDesign.Run(p, R.For(p.Info)).Caps.Single();
    static SlabFloorDesign Raft(VkProject p, Urim? r = null) => SlabDesign.Run(p, (r ?? R).For(p.Info), null, f => f.Lowest).First(x => x.Raft);

    [Fact]
    public void Raft_uses_the_largest_column_force_not_only_the_seismic_one()
    {
        // ULS N, sizmik 0.6·N: presioni dhe shpimi duhen me N, jo me NEd-në e tërmetit
        var a = Raft(Demo.Raft()); var p = Demo.Raft(); foreach (var e in p.Of(Cat.Column)) if (e.Req is { NEd: > 0 } q) { double n = q.NEd; q.Forces = new() { new() { Combo = "cLCB1", End = "I", N = n }, new() { Combo = "cLCB5", End = "I", N = 0.6 * n, Seismic = true, Mb = 50 } }; q.NEd = 0.6 * n; q.NEdMin = 0.3 * n; q.NSls = n / 1.4; }
        var b = Raft(p); Assert.Equal(a.Q, b.Q); double V(SlabFloorDesign d) => d.Punch.Where(z => z.Type == "e brendshme").Max(z => z.VFull); Assert.Equal(V(a), V(b), 0);
    }

    [Fact]
    public void Short_wall_and_column_that_touches_a_wall_are_punched_as_one_area()
    {
        // kolona e brendshme në (14, 6.5) bëhet mur 30x150 me të njëjtën ngarkesë sipër
        var p = Demo.Raft(); foreach (var c in p.Of(Cat.Column).Where(c => Math.Abs(c.P1.X - 14000) < 1 && Math.Abs(c.P1.Y - 6500) < 1).ToList()) { p.Elements.Remove(c); p.Elements.Add(new Element { Id = "W" + c.Id, Cat = Cat.Wall, Type = "MUR 30", B = 300, H = c.P2.Z - c.P1.Z, P1 = new P3(13250, 6500, c.P1.Z), P2 = new P3(14750, 6500, c.P1.Z), BaseLevel = c.BaseLevel, TopLevel = c.TopLevel }); }
        var z = Assert.Single(Raft(p).Punch, z => (z.Col.C - new P2(14000, 6500)).Len < 10); Assert.Equal(3600, z.U0, 0); Assert.True(z.VFull > 3000);
        // muri 1 m që mbaron te faqja e kolonës K2: bashkë, me ΣN; pa u prekur mbeten veç
        VkProject Near(double x1) { var q = Demo.Raft(); foreach (var w in q.Of(Cat.Wall).Where(w => Math.Abs(w.P1.Y - 6500) < 1)) { w.P1 = new P3(x1 - 1000, 6500, w.P1.Z); w.P2 = new P3(x1, 6500, w.P2.Z); } return q; }
        Assert.Contains(Raft(Near(6700)).Punch, x => x.Col.Mark.Contains('+')); Assert.DoesNotContain(Raft(Near(5800)).Punch, x => x.Col.Mark.Contains('+')); Assert.Contains(Raft(Near(5800)).Punch, x => (x.Col.C - new P2(7000, 6500)).Len < 10);
    }

    [Fact]
    public void Soil_pressure_under_the_raft_is_compared_with_the_allowed_one()
    {
        var p = Demo.Raft(); var ok = Raft(p).Panels.First(x => x.Way == "radier"); double n = p.Of(Cat.Column).Where(c => Math.Abs(c.P1.Z + 1500) < 1).Sum(c => c.Req!.Serve(R.SlsFactor)), area = Math.Abs(Geo.Area(p.Elements.First(e => e.Cat == Cat.Foundation).Outline.Select(q => q.XY).ToList())) / 1e6;
        Assert.True(ok.SoilSls >= n / area + 25 * ok.H / 1000 - 1, $"{ok.SoilSls:0} kundrejt {n / area + 25 * ok.H / 1000:0}"); CheckLine Line(Urim u) => Checker.Run(p, u.For(p.Info)).SelectMany(e => e.Lines).First(l => l.Name.StartsWith("Presioni i tokës")); Assert.True(Line(R).Ok);
        var weak = Urim.Default.Copy(); weak.SoilAllow = 0.8 * ok.SoilSls; Assert.False(Line(weak).Ok); Assert.Contains(Raft(p, weak).Warnings, w => w.Contains("presioni i tokës në shfrytëzim"));
    }

    [Theory]
    [InlineData(400, 400, 45, 400)]      // √(A/(wu·wv)) e kthen katrorin e rrotulluar te brinja e vet
    [InlineData(400, 400, 0, 400)]
    [InlineData(300, 1200, 0, 300)]
    [InlineData(300, 1200, 90, 1200)]
    public void Turned_column_is_not_wider_than_it_is(double b, double h, double deg, double wide)
    {
        var o = Box(b, h).Select(q => { double a = deg * Math.PI / 180; return new P2(q.X * Math.Cos(a) - q.Y * Math.Sin(a), q.X * Math.Sin(a) + q.Y * Math.Cos(a)); }).ToList(); Assert.Equal(wide, Geo.Across(o, new P2(1, 0)), 0);
    }

    [Fact]
    public void Turned_column_punches_the_pad_like_the_straight_one()
    {
        double P(double b, double h, double deg) { var p = One(Box(2800, 2800), "THEMEL I VEÇUAR 280x280x50", 500, (0, 0, b, h, deg, 1700)); return Footings.Run(p, R.For(p.Info)).Pads.Single().PunchRatio; }
        Assert.InRange(P(400, 400, 45) / P(400, 400, 0), 0.97, 1.03); Assert.InRange(P(300, 1200, 45) / P(300, 1200, 0), 0.9, 1.15);
    }

    [Theory]
    [InlineData(4, 1, 1800, 2200)]
    [InlineData(5, 1, 1800, 2600)]
    [InlineData(4, 2, 1800, 2300)]
    [InlineData(5, 2, 1500, 3000)]
    public void Tie_steel_of_long_caps_holds_all_piles_of_one_side(int n, int rows, double s, double h)
    {
        double y = rows == 2 ? s / 2 : 0, N = 1300.0 * n * rows; var piles = rows == 2 ? Row(n, s, -y).Concat(Row(n, s, y)).ToList() : Row(n, s);
        var c = Cap(One(Box((n - 1) * s + 900, rows == 2 ? s + 900 : 1000), "KOKË", h, (0, 0, 800, 800, 0, N), piles, -60000)); double have = c.Bands.Where(b => b.Kind == "u").Sum(b => b.N * Urim.Area(b.Dia));
        // prerja te mesi: momenti i pilotave të një ane rreth b/4 / krahu z (N ndahet barabar)
        double need = piles.Where(q => q.X > 1).Sum(q => N / piles.Count * (q.X - 200)) / c.Z; Assert.True(have * R.For(new ProjectInfo { Concrete = "C30/37" }).Fyd / 1000 >= 0.97 * need, $"{have:0} mm² kundrejt {need:0} kN");
    }

    [Fact]
    public void Column_off_a_single_pile_or_a_single_row_does_not_pass()
    {
        var one = Cap(One(Box(1400, 1400), "KOKË", 1000, (250, 0, 500, 500, 0, 2000), new() { new(0, 0) })); Assert.True(one.Fail); Assert.Contains(one.Warnings, w => w.Contains("jashtë pilotës"));
        var row = Cap(One(Box(2700, 1400), "KOKË", 1000, (0, 250, 500, 500, 0, 2400), Row(2, 1800))); Assert.True(row.Fail);
        Assert.False(Cap(One(Box(2700, 1400), "KOKË", 1000, (0, 0, 500, 500, 0, 2400), Row(2, 1800))).Warnings.Any(w => w.Contains("nuk mbahet nga pilotat")));
    }

    [Fact]
    public void Pile_spiral_keeps_the_ec8_confinement()
    {
        var p = One(Box(2700, 1400), "KOKË", 1000, (0, 0, 500, 500, 0, 2400), Row(2, 1800)); var r = R.For(p.Info);
        Assert.All(PileDesign.Run(p, r).Piles, q => Assert.True(4 * Urim.Area(q.DSp) / (q.SCr * q.DSpiral) * r.Fyd / r.Fcd >= 0.08, $"Ø{q.DSp}/{q.SCr}"));
    }

    [Fact]
    public void Strap_beam_is_designed_also_when_the_columns_have_no_forces()
    {
        var p = Demo.Footings(); foreach (var e in p.Elements) e.Req = null; var r = R.For(p.Info); Footings.Run(p, r); var t = p.Elements.Where(e => e.Type.Contains("BALANC")).ToList(); Assert.NotEmpty(t);
        double b = t[0].B, h = t[0].H, min = Eurocode.AsMinFlexure(b, h - 60, r.Fck, r.Fyk); Assert.Contains(t, e => e.Req!.AsTop!.Max() > 2 * min && e.Req.AsShear > 0);
    }

    [Fact]
    public void Ground_beams_without_forces_carry_the_whole_live_load()
    {
        // G + Q e çmuar × 1.4: brenda 5 % nga 1.35·G + 1.5·Q (më parë 1.5·(G + 0.3·Q), deri 17 % më pak)
        foreach (double q in new[] { 2.0, 5.0 })
        {
            var p = Demo.GroundBeams(); foreach (var e in p.Elements) e.Req = null; var r = R.For(p.Info); r.SlabQ = q; GroundBeams.Solve(p, r); var seen = new HashSet<string>(); double sum = 0;
            foreach (var b in p.Of(Cat.Beam).Where(b => b.Ground is not null)) if (seen.Add(Math.Abs(b.P1.Y - b.P2.Y) < 1 ? $"y{b.P1.Y}" : $"x{b.P1.X}")) sum += b.Ground!.NSum;
            double At(double l) { var t = Vk.Core.Analysis.Takedown.Of(p, r, l); return p.Of(Cat.Column).Where(c => Math.Abs(c.P1.Z + 3000) < 5).Sum(c => t[c.Id]); } double g = At(0), gq = At(1); Assert.InRange(sum / (1.35 * g + 1.5 * (gq - g)), 0.98, 1.05);
        }
    }

    [Fact]
    public void Pit_takes_the_pressure_of_its_raft_and_factored_earth_with_water()
    {
        VkProject P() { var p = Demo.Raft(); p.Elements.Add(new Element { Id = "G1", Cat = Cat.Foundation, Type = "GROPA E ASHENSORIT", Mark = "G1", B = 400, H = 400, Outline = new() { new P3(8500, 8000, -3500), new P3(12500, 8000, -3500), new P3(12500, 11500, -3500), new P3(8500, 11500, -3500) } }); return p; }
        PitDesign Pit(Urim u) { var p = P(); var r = u.For(p.Info); var ds = SlabDesign.Run(p, r, null, f => f.Lowest); var d = PitDesign.Run(p, r, new List<string>(), ds).Single(); Assert.True(d.Q >= ds.First(x => x.Raft).Q); return d; }
        // fundi −3.50: 1.35·0.5·19·3.5 + 1.5·0.5·10 = 52.4 kN/m²; uji në −1.00: 1.35·(0.5·(19·1 + 9·2.5) + 25) + 7.5 = 69.3
        Assert.Equal(52.4, Pit(Urim.Default).PWall, 0); var w = new Urim { WaterDepth = 1 }; Assert.InRange(Pit(w).PWall, 68, 71);
        // uji i lartë i jep fundit më shumë se toka kur gropa është e thellë: q ≥ 1.35·10·h − 25·t
        var deep = Pit(w); Assert.True(deep.Q >= 1.35 * 10 * 2.9 - 25 * 0.4);
    }
}
