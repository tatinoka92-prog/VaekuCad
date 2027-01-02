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
