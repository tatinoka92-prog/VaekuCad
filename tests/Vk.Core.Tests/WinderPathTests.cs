using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Schedule;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Krahu me shkelës të kthyer (U ose L në një krah): vija e ecjes del nga kontura dhe plani e ndjek.</summary>
public class WinderPathTests
{
    static readonly List<P2> U = new() { new(0, 0), new(900, 0), new(900, 700), new(1700, 700), new(1700, 0), new(2600, 0), new(2600, 1600), new(0, 1600) };
    static readonly List<P2> L = new() { new(0, 0), new(1000, 0), new(1000, 1500), new(3000, 1500), new(3000, 2500), new(0, 2500) };

    static double Dist(P2 q, List<P2> o) => Enumerable.Range(0, o.Count).Min(i => Geo.DistToSeg(q, o[i], o[(i + 1) % o.Count]));

    [Fact]
    public void The_walking_line_runs_in_the_middle_and_turns_around_the_inner_corner()
    {
        var u = WinderPath.Of(U, new P2(450, 0), new P2(2150, 0))!; Assert.NotNull(u);
        Assert.Equal(new P2(450, 0), u[0]); Assert.Equal(new P2(2150, 0), u[^1]);
        Assert.InRange(WinderPath.Length(u), 700 + 700 + 800 + 2 * 440 * Math.PI / 2 - 60, 700 + 700 + 800 + 2 * 460 * Math.PI / 2 + 60);
        Assert.All(u.Skip(1).SkipLast(1), q => { Assert.True(Geo.Inside(U, q), $"{q}"); Assert.InRange(Dist(q, U), 420, 470); });

        var l = WinderPath.Of(L, new P2(500, 0), new P2(3000, 2000))!; Assert.NotNull(l); Assert.InRange(WinderPath.Length(l), 1500 + 2000 + 500 * Math.PI / 2 - 60, 1500 + 2000 + 500 * Math.PI / 2 + 60);
        // e njëjta vijë kur kontura jepet në drejtimin tjetër ose shkalla ngjitet nga ana tjetër
        var back = WinderPath.Of(Enumerable.Reverse(L).ToList(), new P2(3000, 2000), new P2(500, 0))!; Assert.Equal(WinderPath.Length(l), WinderPath.Length(back), 0);
    }

    [Fact]
    public void A_straight_flight_or_an_unreadable_outline_gives_no_line()
    {
        Assert.Null(WinderPath.Of(new List<P2> { new(0, 0), new(1000, 0), new(1000, 3000), new(0, 3000) }, new P2(500, 0), new P2(500, 3000)));
        Assert.Null(WinderPath.Of(U, new P2(1300, 700), new P2(2150, 0)));              // nisja te mesi i vrimës
        Assert.Null(WinderPath.Of(U, new P2(200, 1200), new P2(2150, 0)));
        var notch = new List<P2> { new(0, 0), new(1000, 0), new(1000, 900), new(1200, 900), new(1200, 3000), new(0, 3000) };
        Assert.Null(WinderPath.Of(notch, new P2(500, 0), new P2(600, 3000)));            // vetëm një dhëmb te njëra anë
    }

    [Fact]
    public void The_plan_draws_the_treads_around_the_corner_with_the_real_going()
    {
        var p = Demo.LongBeam(3); double x = 1500, y = 1500;
        p.Elements.Add(new Element { Id = "k", Cat = Cat.Stair, Type = "VK Shkallë monolite 18 cm", Mark = "SHK1", B = 180, Steps = 15, P1 = new P3(x + 450, y, -500), P2 = new P3(x + 2150, y, 2050),
            Outline = U.Select(q => new P3(q.X + x, q.Y + y, -500)).ToList() });
        Assert.True(StairForms.Winder(p.Elements[^1]));
        var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>()); var fl = PlanSheet.Floors(p, r).Single(f => f.Stairs.Count > 0); Assert.NotNull(fl.Stairs[0].Path);
        var d = PlanSheet.View(p, fl, 100, r); var text = Assert.Single(d.Items.OfType<Text>(), t => t.S.Contains("15×17/"));
        double going = WinderPath.Length(fl.Stairs[0].Path!) / 14; Assert.InRange(going, 200, 270); Assert.EndsWith(Num.Step(going), text.S);
        var c = Geo.Centroid(fl.Stairs[0].Poly) / 100; var treads = d.Items.OfType<Line>().Where(l => l.Layer == Layers.Thin && ((l.A + l.B) / 2 - c).Len < 20 && (l.B - l.A).Len > 5).ToList();
        Assert.InRange(treads.Count(l => Math.Abs((l.B - l.A).Len - 9) < 0.2), 5, 15); Assert.All(treads, l => Assert.True((l.B - l.A).Len < 13.5, $"{(l.B - l.A).Len:0.0} mm"));
    }

    [Fact]
    public void The_label_and_the_treads_of_a_helical_stair_stay_on_the_flight()
    {
        var p = Demo.StairTypes(); var r = Urim.Default.For(p.Info); int seen = 0;
        foreach (var fl in PlanSheet.Floors(p, r)) foreach (var t in fl.Stairs.Where(t => t.Mark == "SHK6" && t.Path is not null))
        {
            var d = PlanSheet.View(p, fl, 100, r); var poly = t.Poly.Select(q => q / 100).ToList(); var c = Geo.Centroid(poly);
            var words = d.Items.OfType<Text>().Where(q => (q.S == "SHK6" || q.S.StartsWith("18×")) && (q.At - c).Len < 25).ToList(); Assert.Equal(2, words.Count); Assert.All(words, w => Assert.All(PlanSheet.TextQuad(w)!, q => Assert.True(Geo.Inside(poly, q), w.S)));
            // asnjë ngritje nuk e kapërcen vrimën e mesit
            Assert.All(d.Items.OfType<Line>().Where(l => l.Layer == Layers.Thin && ((l.A + l.B) / 2 - c).Len < 20 && (l.B - l.A).Len > 5), l => Assert.InRange((l.B - l.A).Len, 11, 14.5)); seen++;
        }
        Assert.True(seen > 0);
    }

    static Element Turned(double x, double y, string id) => new() { Id = id, Cat = Cat.Stair, Type = "VK Shkallë monolite 18 cm", Mark = "SHK1", B = 180, Steps = 15, P1 = new P3(x + 450, y, -500), P2 = new P3(x + 2150, y, 2050),
        Outline = U.Select(q => new P3(q.X + x, q.Y + y, -500)).ToList() };

    [Fact]
    public void The_height_sheet_follows_the_turned_flight_and_twin_stairs_are_not_summed()
    {
        // dy shkallë binjake njëra pranë tjetrës: 15 ngritje secila, jo 30 në një ngjitje
        var p = Demo.LongBeam(3); p.Elements.Add(Turned(1500, 1500, "k1")); p.Elements.Add(Turned(4300, 1500, "k2")); var two = p.Elements.TakeLast(2).ToList();
        Assert.Equal(2, StairForms.Twins(two)); Assert.Single(StairForms.Climb(two)); Assert.Equal("2 shkallë, një krah", StairForms.Layout(two));
        var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>()); var sheets = Pipeline.StairSheets(p, r, new List<string>()); var sh = Assert.Single(sheets, s => s.Title == "SHKALLA SHK1 – PRERJET NË LARTËSI");
        // të dyja kanë të njëjtin hekur: një fletë armimi ×2, dhe prerjet e përmendin
        var arm = Assert.Single(sheets, s => s != sh); Assert.Contains("(×2)", arm.Title); Assert.Contains(sh.Notes, n => n.Contains(arm.Code));
        var words = sh.Content.Items.OfType<Text>().Select(t => t.S).ToList(); string going = Num.Cm(WinderPath.Length(StairForms.WinderWalk(two[0])!) / 14);
        Assert.Contains($"15×17.0 / {going}", words); Assert.DoesNotContain(words, w => w.StartsWith("30×")); Assert.Contains("90", words); Assert.Contains("2 shkallë, një krah", words);
        // modeli i prerjeve: çdo shkelës brenda konturit, asnjë jashtë saj, dhe sipërfaqja e tyre e mbush krahun
        var m = StairHeight.Build(p, r, StairTowers.Of(p).Single().Bounds.Inflate(2000), new List<string>()); var mine = m.Pieces.Where(x => x.El == "k1").ToList(); Assert.Equal(14, m.Nosings.Count(x => x.El == "k1"));
        Assert.InRange(mine.Where(x => x.Top(x.Foot[0]) < 2049).Sum(x => Math.Abs(Geo.Area(x.Foot))) / Math.Abs(Geo.Area(U)), 0.97, 1.01);
        // 3D, IFC dhe betoni: të njëjtët shkelës, 14 copa që mbulojnë krahun; vëllimi = sipërfaqja × (trashësia vertikale + gjysma e ngritjes)
        var parts = Solids.Of(p, r).Single(x => x.E.Id == "k1").Parts; Assert.Equal(14, parts.Count); double g = WinderPath.Length(StairForms.WinderWalk(two[0])!) / 14, tv = 180 * Math.Sqrt(1 + 170 / g * (170 / g));
        double vol = Math.Abs(Geo.Area(U)) * (tv + 85) / 1e9; Assert.InRange(ConcreteTakeoff.Of(p, r).Where(x => x.Id is "k1" or "k2").Sum(x => x.Volume), 2 * vol * 0.93, 2 * vol * 1.03);
    }

    [Fact]
    public void The_same_stair_has_the_same_reinforcement_anywhere_in_the_plan()
    {
        // rrumbullakimi i shifrave ndryshon me vendin (dhe me sistemin): tipi nuk duhet të varet prej tij
        var rnd = new Random(5); var keys = new HashSet<string>();
        for (int i = 0; i < 24; i++) { var p = Demo.LongBeam(3); p.Elements.Add(Turned(i < 6 ? 1500 + 700 * i : rnd.NextDouble() * 60000, i < 6 ? 1500 : rnd.NextDouble() * 60000, "k1")); keys.Add(StairCurve.Run(p, Urim.Default.For(p.Info)).Single().Key); }
        Assert.Single(keys); Assert.DoesNotContain("-0,", keys.Single()); Assert.Equal("0", $"{Num.Round(-0.2, 10)}"); Assert.Equal("0", $"{Num.K(-0.2, 10)}");
    }

    [Fact]
    public void Flights_that_share_a_landing_are_climbed_once()
    {
        Element F(string id, double z0, double z1, int n) => new() { Id = id, Cat = Cat.Stair, Steps = n, P1 = new P3(0, 0, z0), P2 = new P3(3000, 0, z1) };
        var split = new[] { F("a", 0, 1700, 10), F("b", 1700, 3400, 10), F("c", 1700, 3400, 10) };          // një krah deri te pushimi, dy krahë pas tij
        Assert.Equal(1, StairForms.Twins(split)); Assert.Equal(20, StairForms.Climb(split).Sum(e => e.Steps)); Assert.DoesNotContain("shkallë,", StairForms.Layout(split));
        Assert.Equal(1, StairForms.Twins(new[] { F("a", 0, 1700, 10), F("b", 1700, 3400, 10) }));
    }
}
