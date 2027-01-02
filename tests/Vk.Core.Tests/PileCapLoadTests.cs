using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Ngarkesa mbi kokën e pilotave: vendi i saj nën mure me kolona, ekuilibri i reaksioneve, kokat e njëjta me ngarkesa të ndryshme.</summary>
public class PileCapLoadTests
{
    const double Top = -1500;

    static Element Cap(double a, double b, double h = 1000, double x = 0, string id = "F1") => new()
    { Id = id, Cat = Cat.Foundation, Type = "KOKË PILOTASH", B = h, Outline = new() { new(x - a / 2, -b / 2, Top), new(x + a / 2, -b / 2, Top), new(x + a / 2, b / 2, Top), new(x - a / 2, b / 2, Top) } };

    static Element Pile(string id, double x, double y) => new()
    { Id = id, Cat = Cat.Column, Type = "PILOTA D60", B = 600, H = 600, Profile = new Profile { Kind = ShapeKind.Circle, D = 600 }, P1 = new P3(x, y, -16000), P2 = new P3(x, y, Top - 900) };

    static Element Column(string id, double x, double y, double n, double b = 300) => new()
    { Id = id, Cat = Cat.Column, Type = "K", B = b, H = b, P1 = new P3(x, y, Top), P2 = new P3(x, y, 1500), BaseLevel = "THEMELI", TopLevel = "PERDHE", Req = new Requirement { NEd = n, NSls = n / 1.4, AsLong = 1000 } };

    static Element Wall(double x0, double x1, double n, double y = 0) => new()
    { Id = "M1", Cat = Cat.Wall, Type = "MUR", B = 250, H = 3000, P1 = new P3(x0, y, Top), P2 = new P3(x1, y, Top), BaseLevel = "THEMELI", TopLevel = "PERDHE", Req = new Requirement { NEd = n, NSls = n / 1.4 } };

    static (VkProject P, List<CapDesign> Caps) Run(params Element[] els)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Concrete = "C30/37" } }; p.Levels.Add(new Level { Name = "THEMELI", Elev = Top }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 1500 }); p.Elements.AddRange(els);
        var r = Urim.Default.Copy(); r.GroundLevel = Top; PileDesign.Normalize(p); return (p, PileDesign.Run(p, r.For(p.Info)).Caps);
    }

    /// <summary>Momenti i reaksioneve rreth vendit të ngarkesës, pjesëtuar me shumën: 0 mm = ekuilibër.</summary>
    static P2 Off(CapDesign c, P2 at) { double all = c.R.Sum(); return new(c.Piles.Zip(c.R).Sum(x => (x.First.X - at.X) * x.Second) / all, c.Piles.Zip(c.R).Sum(x => (x.First.Y - at.Y) * x.Second) / all); }

    [Theory]
    [InlineData(new double[] { })]
    [InlineData(new double[] { -2400, 2400 })]
    [InlineData(new double[] { -2400, 0, 2400 })]
    [InlineData(new double[] { -2400, -800, 800, 2400 })]
    public void A_wall_with_columns_in_it_loads_its_piles_evenly(double[] columns)
    {
        var c = Run(new[] { Cap(5400, 900), Pile("P1", -2100, 0), Pile("P2", 0, 0), Pile("P3", 2100, 0), Wall(-2550, 2550, 900) }.Concat(columns.Select((x, i) => Column($"C{i}", x, 0, 300))).ToArray()).Caps.Single();
        double g = 1.35 * 25 * 5.4 * 0.9, each = (900 + 300 * columns.Length + g) / 3;
        Assert.True(c.WallOnly); Assert.False(c.Fail, string.Join("; ", c.Warnings)); Assert.All(c.R, x => Assert.Equal(each, x, 1));
    }

    [Fact]
    public void The_heavier_column_in_a_wall_pulls_the_load_to_its_side()
    {
        var c = Run(Cap(5400, 900), Pile("P1", -2100, 0), Pile("P2", 0, 0), Pile("P3", 2100, 0), Wall(-2550, 2550, 600), Column("C1", -2400, 0, 200), Column("C2", 2400, 0, 800)).Caps.Single();
        double x0 = (800 - 200) * 2400.0 / 1600, all = 1600 + 1.35 * 25 * 5.4 * 0.9; var o = Off(c, new P2(x0, 0));
        Assert.Equal(all, c.R.Sum(), 1); Assert.Equal(0, o.X, 1); Assert.True(c.R[2] > c.R[1] && c.R[1] > c.R[0]); Assert.False(c.Fail);
    }

    [Fact]
    public void A_wall_that_goes_on_over_the_next_cap_loads_only_what_lies_on_this_one()
    {
        // muri del 45 cm majtas dhe 1.5 m djathtas mbi kokat fqinje: pilotat e kësaj koke mbeten të barabarta
        var c = Run(Cap(3800, 900), Pile("P1", -1300, 0), Pile("P2", 1300, 0), Wall(-2350, 3400, 800)).Caps.Single();
        Assert.Equal(c.R[0], c.R[1], 1); Assert.False(c.Fail, string.Join("; ", c.Warnings));
    }

    [Theory]
    [InlineData(300, 0, true)]
    [InlineData(0, 120, false)]
    public void One_pile_under_a_wall_minds_only_the_shift_across_the_wall(double along, double across, bool ok)
    {
        var c = Run(Cap(2000, 900), Pile("P1", along, across), Wall(-900, 900, 300)).Caps.Single();
        Assert.Equal(!ok, c.Fail); Assert.Equal(!ok, c.Warnings.Any(w => w.Contains("jashtë pilotës")));
    }

    [Fact]
    public void Piles_that_are_not_symmetric_still_balance_the_column()
    {
        // pesë pilota në L: momenti në një drejtim ngarkon edhe tjetrin
        var at = new[] { new P2(-1600, -1600), new P2(0, -1600), new P2(1600, -1600), new P2(-1600, 0), new P2(-1600, 1600) };
        var c = Run(at.Select((q, i) => Pile($"P{i}", q.X, q.Y)).Append(Cap(4200, 4200, 1600)).Append(Column("C1", -500, -500, 2500, 500)).ToArray()).Caps.Single(); var o = Off(c, c.C);
        Assert.InRange(o.X, -1, 1); Assert.InRange(o.Y, -1, 1); Assert.Equal(2500 + 1.35 * 25 * 4.2 * 4.2 * 1.6, c.R.Sum(), 1);
    }

    [Theory]
    [InlineData(300, 900)]
    [InlineData(900, 300)]
    [InlineData(500, 500)]
    public void The_bands_hold_the_moment_at_the_quarter_of_the_column(double b, double h)
    {
        var col = Column("C1", 0, 0, 2400, b); col.H = h; var c = Run(Cap(2700, 2700, 1200), Pile("P1", -900, -900), Pile("P2", 900, -900), Pile("P3", 900, 900), Pile("P4", -900, 900), col).Caps.Single();
        var f = Geo.BoundsOf(c.Columns[0]); foreach (var (kind, side) in new[] { ("u", f.W), ("v", f.H) }) Assert.Equal(2 * c.R[0] * (900 - side / 4) / c.Z, c.Bands.Where(x => x.Kind == kind).Sum(x => x.T), 1);
        Assert.NotEqual(0, c.Bands.Count(x => x.Kind == "u")); Assert.All(c.Bands, x => Assert.True(x.N * Urim.Area(x.Dia) * Urim.Default.Fyd / 1000 >= x.T - 0.1));
    }

    [Theory]
    [InlineData(150, 400)]
    [InlineData(400, 150)]
    public void Alike_caps_keep_the_worst_of_their_loads(double first, double second)
    {
        Element[] One(string k, double x, double n) => new[] { Cap(2700, 900, 900, x, "F" + k), Pile("P" + k + "a", x - 900, 0), Pile("P" + k + "b", x + 900, 0), Column("C" + k, x, 0, n, 400) };
        double Alone(double n) => Run(One("1", 0, n)).Caps.Single().VRatio;
        var (p, caps) = Run(One("1", 0, first).Concat(One("2", 8000, second)).ToArray()); var c = caps.Single(); Assert.Equal(2, c.Ids.Count); Assert.True(Alone(400) > 1.5 * Alone(150));
        Assert.Equal(Alone(400), c.VRatio, 6); Assert.Equal(Alone(400), Checker.Run(p, Urim.Default, Cat.Foundation).Where(x => x.Mark == c.Mark).SelectMany(x => x.Lines).First(l => l.Name.StartsWith("Prerja te faqja")).Use, 6);
    }
}
