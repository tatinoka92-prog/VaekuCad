using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Gropa që mungon në model (raporti i projektit, H2): muret e kafazit fillojnë te fundi i radierit, radieri s'ka hapje dhe
/// s'ka pllakë grope.
/// </summary>
public class CorePitsTests
{
    const double Top = -6400;

    /// <summary>Demo e mureve pa gropat; muret e kafazit (ose gjithçka) të zbritura <paramref name="down"/> nën faqen e radierit.</summary>
    static VkProject Model(int lifts = 1, bool apart = false, double down = 1000, bool all = false, bool pits = false)
    {
        var p = Demo.Walls(3, lifts, apart);
        var raft = p.Elements.First(e => e.Id == "F1"); raft.B = 1000;
        if (!pits) p.Elements.RemoveAll(e => e.Type.StartsWith("GROPA"));
        foreach (var e in p.Elements.Where(e => (e.Cat == Cat.Wall && (all || e.Type.Contains("ASHENS")) || all && e.Cat == Cat.Column) && Math.Abs(e.P1.Z - Top) < 1))
        {
            e.P1 = new P3(e.P1.X, e.P1.Y, Top - down);
            if (e.Cat != Cat.Wall) continue;
            e.P2 = new P3(e.P2.X, e.P2.Y, Top - down); e.H += down;
            foreach (var o in e.Openings) { o.Sill += down; o.Head += down; }
        }
        return p;
    }

    static List<string> Read(VkProject p) { var log = new List<string>(); CorePits.Normalize(p, log); return log; }

    [Theory]
    [InlineData(1, 1900)]
    [InlineData(2, 4050)]
    public void Core_below_the_raft_top_without_a_pit_gives_a_supposed_pit(int lifts, double clear)
    {
        var p = Model(lifts); var log = Read(p);
        var pit = Assert.Single(PitDesign.Run(p, new Urim()));
        Assert.Equal((clear, 2100.0), (pit.Bx, pit.By));
        Assert.Equal((Top, Top - 1000, 500.0), (pit.Z0, pit.Zf, pit.Tf));       // pllaka 50 cm del nën radierin 1 m
        Assert.True(pit.Below);
        Assert.Equal(lifts - 1, pit.Dividers.Count);
        Assert.False(pit.Fail, string.Join("; ", pit.Checks));
        Assert.Contains(log, l => l.StartsWith("KUJDES") && l.Contains("U supozua gropa") && l.Contains("-7.40"));
        // fleta e thotë që gropa nuk është në model
        var sheet = Drawing.PitSheet.Make(p, pit, new Urim(), "K-TH-05", "K-TH-01");
        Assert.StartsWith("KUJDES: gropa nuk është në model", sheet.Notes[0]);
        Assert.Equal(Drawing.Formats.A2, sheet.Format);
    }

    [Fact]
    public void Core_walls_start_at_the_raft_top_and_keep_their_doors()
    {
        var p = Model(); Read(p);
        var core = Walls.Build(p, new Urim()).Stacks.Where(s => s.Kind == WallKind.Core).ToList();
        Assert.Equal(4, core.Count);                // pa kat më vete brenda radierit, muri me derë nuk ndahet në dy
        Assert.All(core, s => { Assert.Equal(Top, s.Base.Z0, 1); Assert.Equal("F1", s.Foundation?.Id); });
        var door = Assert.Single(core.SelectMany(s => s.Base.Openings));
        Assert.Equal((Top, Top + 2100), (door.Z0, door.Z1));
    }

    [Fact]
    public void Two_separate_cores_give_the_same_pit_twice()
    {
        var p = Model(2, apart: true); Read(p);
        Assert.Equal(2, Assert.Single(PitDesign.Run(p, new Urim())).Same);
    }

    [Fact]
    public void When_everything_starts_at_the_raft_bottom_only_the_warning_comes()
    {
        // kështu është modeluar projekti: nuk tregon gropë, por këmbët merren te faqja e sipërme
        var p = Model(all: true); var log = Read(p);
        Assert.Empty(PitDesign.Run(p, new Urim()));
        Assert.Contains(log, l => l.Contains("nuk ka gropë ashensori në model"));
        Assert.All(p.Elements.Where(e => e.Cat is Cat.Wall or Cat.Column), e => Assert.True(e.P1.Z >= Top - 1));
    }

    [Fact]
    public void Lift_on_the_raft_without_a_pit_is_only_warned()
    {
        var p = Model(down: 0); var log = Read(p);
        Assert.Empty(PitDesign.Run(p, new Urim()));
        Assert.Contains("nuk ka gropë ashensori në model", Assert.Single(log));
    }

    [Fact]
    public void Open_core_is_warned_and_no_pit_is_guessed()
    {
        var p = Model();
        double y = p.Elements.Where(e => e.Cat == Cat.Wall && e.Type.Contains("ASHENS")).Max(e => e.P1.Y);
        p.Elements.RemoveAll(e => e.Cat == Cat.Wall && e.Type.Contains("ASHENS") && e.P1.Y > y - 1 && e.P2.Y > y - 1);      // pa murin verior
        var log = Read(p);
        Assert.Empty(PitDesign.Run(p, new Urim()));
        Assert.Contains(log, l => l.Contains("nuk ka gropë ashensori në model"));
    }

    [Fact]
    public void A_modelled_pit_stays_as_it_is()
    {
        var p = Model(pits: true); var log = Read(p);
        var pit = Assert.Single(PitDesign.Run(p, new Urim()));
        Assert.Equal(Top - 1400, pit.Zf);
        Assert.DoesNotContain(log, l => l.StartsWith("KUJDES"));
        // modeli pa asnjë këmbë brenda radierit nuk ndryshon
        Assert.Empty(Read(Demo.Walls(3)));
    }
}
