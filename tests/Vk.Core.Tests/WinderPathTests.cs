using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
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
}
