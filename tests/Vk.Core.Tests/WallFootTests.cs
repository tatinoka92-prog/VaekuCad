using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Themelet shirit dhe kokat e pilotave nën mure me N, M, V të mureve nga MIDAS (EC7 6.5.2, 6.5.4, Aneksi D; EC8 4.4.2.6).</summary>
public class WallFootTests
{
    const double L0 = 4, W = 1.6, H = 0.6, Past = 0.5;

    static Element Plate(string id, string type, double thick, double x0, double x1, double y0, double y1) => new()
    { Id = id, Cat = Cat.Foundation, Type = type, B = thick, BaseLevel = "KATI 0", Outline = new() { new(x0, y0, 0), new(x1, y0, 0), new(x1, y1, 0), new(x0, y1, 0) } };

    /// <summary>Muri M1 (4 m) mbi një shirit 160 cm që del <paramref name="past"/> m në secilin skaj.</summary>
    static async Task<(VkProject P, Urim R, WallForceTests.Field F)> Strip(Action<WallForceTests.Field>? mod = null, double past = Past, Action<VkProject>? more = null)
    {
        WallForceTests.Field? held = null; var (p, r, _, m) = await WallForceTests.Solved(WallForceTests.Tower(), f => { mod?.Invoke(f); held = f; });
        p.Elements.Add(Plate("TS", "THEMEL SHIRIT", H * 1000, 4000 - past * 1000, 8000 + past * 1000, -W * 500, W * 500)); more?.Invoke(p); ForceDesign.Apply(p, r); return (p, r, held!);
    }

    /// <summary>N dhe M të murit në një kombinim: pjesa e përhershme dhe ajo e tërmetit (SRSS e formave, të dy drejtimet siç i jep kombinimi).</summary>
    static (double N, double M, double V, double NE, double ME, double VE) At(MidasForces f, MidasForces.Mix x, WallForceTests.Field t)
    {
        double n = 0, m = 0, v = 0, ne = 0, me = 0, ve = 0; for (int i = 0; i < f.Cases.Count; i++)
        {
            var q = t.At(f.Cases[i], 0); if (x.Static[i] != 0) { n += x.Static[i] * q.Sum(y => y.N); m += x.Static[i] * q.Sum(y => y.M); v += x.Static[i] * q.Sum(y => y.V); }
            double k = Math.Abs(x.Quake[i]); if (k == 0) continue; ne += k * Math.Sqrt(q.Sum(y => y.N * y.N)); me += k * Math.Sqrt(q.Sum(y => y.M * y.M)); ve += k * Math.Sqrt(q.Sum(y => y.V * y.V));
        }
        return (n, m, v, ne, me, ve);
    }

    [Fact]
    public async Task The_foot_of_a_wall_holds_the_force_and_moment_of_every_combination()
    {
        var (p, _, t) = await Strip(); var f = p.Results!; var b = Assert.Single(WallDemand.Feet(p, new[] { p.Elements.Single(e => e.Id == "M1-0") }, 1e9)!);
        Assert.Equal(4000, b.Len, 1.0); Assert.Equal(6000, b.At.X, 1.0); Assert.Equal(0, b.At.Y, 1.0); var all = f.Mixes.Concat(f.Mixed("SGJP")).ToList(); Assert.Equal(all.Count, b.Acts.Count);
        for (int i = 0; i < all.Count; i++)
        {
            var a = b.Acts[i]; var e = At(f, all[i], t); Assert.Equal(all[i].Name, a.Combo); Assert.Equal(i >= f.Mixes.Count, a.Service);
            Assert.Equal(e.N, a.N, 0.5); Assert.Equal(Math.Abs(e.M), Math.Abs(a.Mb), 0.5); Assert.Equal(Math.Abs(e.V), Math.Abs(a.Sb), 0.5); Assert.InRange(a.NE, 0.95 * e.NE, 1.3 * e.NE + 5); Assert.InRange(a.MbE, 0.995 * e.ME, 1.08 * e.ME); Assert.InRange(a.SbE, 0.95 * e.VE, 1.2 * e.VE);
        }
    }

    /// <summary>σ = (N + G)/(B·(L − 2e)) me momentin te fundi i shiritit (këtu prerja e përhershme e zbut: M − V·h), pjesa e tërmetit × 1.4: llogaritja me dorë del njësoj.</summary>
    [Theory]
    [InlineData(0.15)] [InlineData(0.4)] [InlineData(0.6)]
    public async Task The_soil_under_a_strip_carries_the_moment_of_its_wall(double quake)
    {
        var (p, r, t) = await Strip(f => f.Quake = quake); var f = p.Results!; var fd = Assert.Single(Footings.Run(p, r).Strips); double len = L0 + 2 * Past, g = (25 * W * H + r.SoilWeight * (W - 0.25) * Math.Max(0, r.GroundLevel) / 1000) * len, use = 0, net = 0;
        foreach (var (x, sls) in f.Mixes.Select(x => (x, false)).Concat(f.Mixed("SGJP").Select(x => (x, true)))) foreach (int s in new[] { 1, -1 })
        {
            double k = r.SpectrumQ <= 1.5 ? 1 : 1.4; var a = At(f, x, t); double n = a.N + s * k * a.NE + g, m = Math.Abs(a.M - a.V * H) + k * (a.ME + a.VE * H), sig = n / (W * (len - 2 * m / n));
            if (sls) use = Math.Max(use, sig); else { net = Math.Max(net, sig - g / len / W); if (x.Seismic) use = Math.Max(use, sig / r.SlsFactor); }
        }
        Assert.InRange(fd.SigmaSls, 0.97 * use, 1.12 * use); Assert.InRange(fd.SigmaEd, 0.97 * net, 1.12 * net); Assert.Equal("", fd.Turn); Assert.DoesNotContain(fd.Warnings, w => w.Contains("Pa N te muri")); Assert.Contains(fd.Checks, c => c.Contains("Forcat e murit nga MIDAS")); Assert.Contains(fd.Checks, c => c.Contains("L' = L − 2e"));
    }

    [Fact]
    public async Task A_strip_that_overturns_is_said_and_a_longer_one_holds()
    {
        var (p, r, _) = await Strip(f => f.Quake = 0.9, past: 0.1); var fd = Assert.Single(Footings.Run(p, r).Strips); Assert.True(fd.Fail); Assert.Contains("ekscentriciteti", fd.Turn); Assert.Contains(fd.Warnings, w => w.StartsWith("Shiriti përmbyset"));
        Assert.Contains(Checks.Checker.Run(p, r).Single(c => c.Ids.Contains("TS")).Lines, l => l.Name == "Përmbysja" && !l.Ok);
        // vetëm deri h përtej murit quhet trup i ngurtë: themeli më i trashë dhe më i gjatë e mban
        var (q, r2, _) = await Strip(f => f.Quake = 0.9, past: 2); q.Elements.Single(e => e.Id == "TS").B = 1500; var good = Assert.Single(Footings.Run(q, r2).Strips); Assert.Equal("", good.Turn); Assert.True(good.SigmaSls < fd.SigmaSls);
    }

    [Fact]
    public async Task Only_the_force_counts_when_the_ties_take_the_moments()
    {
        var (p, r, t) = await Strip(f => f.Quake = 0.8); var both = Assert.Single(Footings.Run(p, r).Strips); var one = r.Copy(); one.FootMoment = 0; var only = Assert.Single(Footings.Run(p, one).Strips); var f = p.Results!;
        double n = f.Mixed("SGJP").Max(x => At(f, x, t).N), len = L0 + 2 * Past; Assert.True(only.SigmaSls < both.SigmaSls); Assert.Contains(only.Checks, c => c.Contains("RB-02")); Assert.True(only.SigmaSls >= (n / len + 25 * W * H) / W - 0.5);
    }

    [Fact]
    public async Task A_column_in_the_wall_adds_its_force_at_its_place()
    {
        Element Col(double x) => new() { Id = "KX", Mark = "KX", Cat = Cat.Column, Type = "KOLONË", B = 400, H = 400, P1 = new(x, 0, 0), P2 = new(x, 0, 3000), BaseLevel = "KATI 0", TopLevel = "KATI 1", Req = new Requirement() };
        async Task<FootingDesign> Of(double? x)
        {
            var (p, r, _) = await Strip(f => f.Quake = 0.3); if (x is { } at) { var c = Col(at); var acts = WallDemand.Feet(p, new[] { p.Elements.Single(e => e.Id == "M1-0") }, 1e9)![0].Acts; c.Req = new Requirement { NEd = 1000, NSls = 700, Source = "MIDAS", Feet = acts.Select(a => new FootAct(a.Combo, a.Seismic, a.Service, 800, 0, 0, 0, 0, 0, 0, 0, 0, 0)).ToList() }; p.Elements.Add(c); }
            return Assert.Single(Footings.Run(p, r).Strips);
        }
        var none = await Of(null); var mid = await Of(6000); var end = await Of(7800); Assert.InRange(mid.SigmaSls - none.SigmaSls, 0.6 * 800 / (W * 5), 1.1 * 800 / (W * 5)); Assert.True(end.SigmaSls > mid.SigmaSls + 10, $"{end.SigmaSls:0} {mid.SigmaSls:0}");
    }

    [Fact]
    public void Without_results_the_strip_keeps_the_capacity_of_the_soil()
    {
        var p = WallForceTests.Tower(); p.Elements.Add(Plate("TS", "THEMEL SHIRIT", 600, 3500, 8500, -800, 800)); var r = ForceDesignTests.Rules().For(p.Info); var fd = Assert.Single(Footings.Run(p, r).Strips); Assert.Contains(fd.Warnings, w => w.Contains("Pa N te muri")); Assert.Null(WallDemand.Feet(p, new[] { p.Elements.Single(e => e.Id == "M1-0") }, 1e9));
    }

    /// <summary>Koka nën mur: shuma e reaksioneve është N + G dhe momenti i tyre mban momentin e murit.</summary>
    [Theory]
    [InlineData(0.0)] [InlineData(0.6)]
    public async Task The_piles_under_a_wall_carry_its_force_and_moment(double quake)
    {
        var (p, r, t) = await Strip(f => f.Quake = quake, more: q =>
        {
            q.Elements.RemoveAll(e => e.Id == "TS"); q.Elements.Add(Plate("KP", "KOKË 3P h100", 1000, 3600, 8400, -600, 600));
            foreach (var x in new[] { 4200.0, 6000, 7800 }) q.Elements.Add(new Element { Id = $"P{x:0}", Cat = Cat.Foundation, Type = "PILOTA D60", B = 600, H = 600, P1 = new(x, 0, -950), P2 = new(x, 0, -15950), Profile = new() { Kind = ShapeKind.Circle, D = 600 } });
        });
        var cd = Assert.Single(PileDesign.Run(p, r).Caps); var f = p.Results!; Assert.Equal(3, cd.R.Count); Assert.DoesNotContain(cd.Warnings, w => w.Contains("pa N")); double k = r.SpectrumQ <= 1.5 ? 1 : 1.4, hi = 0;
        foreach (var x in f.Mixes) { var a = At(f, x, t); hi = Math.Max(hi, (a.N + k * a.NE) / 3 + (Math.Abs(a.M) + Math.Abs(a.V) * 1.0 + k * (a.ME + a.VE * 1.0)) / 3.6); }
        double own = 25 * 4.8 * 1.2 * 1.0 * 1.35 / 3; Assert.InRange(cd.R.Max(), 0.97 * hi, 1.15 * hi + 1.3 * own + 60); if (quake == 0) Assert.Contains(cd.Checks, c => c.Contains("i murit"));
    }

    /// <summary>Muri 1 m mbi një shirit 2 m të gjerë: hekuri tërthor pret murin, edhe pse brinja më e gjatë e themelit është ajo pingul me të.</summary>
    [Theory]
    [InlineData(1200)] [InlineData(2000)] [InlineData(3000)]
    public void The_strip_follows_its_wall_even_when_it_is_wider_than_long(double width)
    {
        var p = new VkProject { Info = new ProjectInfo { Concrete = "C30/37" } }; p.Levels.Add(new Level { Name = "KATI 0", Elev = 0 }); p.Elements.Add(new Element { Id = "M", Mark = "M", Cat = Cat.Wall, Type = "MUR", B = 250, H = 3000, P1 = new(0, 0, 0), P2 = new(1000, 0, 0), BaseLevel = "KATI 0", Req = new Requirement { NEd = 500, NSls = 350 } });
        p.Elements.Add(Plate("TS", "THEMEL SHIRIT", 600, -250, 1250, -width / 2, width / 2)); var fd = Assert.Single(Footings.Run(p, Urim.Default.For(p.Info)).Strips);
        Assert.Equal(1, Math.Abs(fd.U.X), 1e-6); Assert.Equal(width, fd.Lv, 1.0); Assert.Equal(1500, fd.Length, 1.0); Assert.Contains(fd.Checks, c => c.StartsWith("Tërthoret") && c.Contains($"l = {Math.Floor((width / 2 - 125 + 0.15 * 250) / 10):0}"));
    }

    /// <summary>Mjeti "nën mur" me rezultatet e MIDAS-it: shiriti që propozon kalon edhe te kontrolli i plotë, me momentin e murit.</summary>
    [Theory]
    [InlineData(0.3)] [InlineData(0.6)]
    public async Task The_strip_the_tool_draws_holds_the_moment_of_the_wall(double quake)
    {
        var (p, r, _) = await Strip(f => f.Quake = quake); p.Elements.RemoveAll(e => e.Id == "TS"); var w = p.Elements.Single(e => e.Id == "M1-0"); var plan = Assert.Single(Edit.FoundDraw.Strips(p, r, Edit.FootLoads.Of(p, r), new[] { w }, new Edit.PadSpec(), 0)); Assert.True(plan.Ok, plan.Why); Assert.True(plan.Midas);
        p.Elements.Add(Edit.FoundDraw.Make(plan, "TN", 0)); var fd = Assert.Single(Footings.Run(p, r).Strips); Assert.False(fd.Fail, string.Join("; ", fd.Warnings)); Assert.Equal(plan.Sigma, fd.SigmaSls, 0.5); Assert.Contains(fd.Checks, c => c.Contains("Forcat e murit nga MIDAS"));
    }

    [Theory]
    [InlineData(0.3)] [InlineData(0.8)]
    public async Task The_cap_the_tool_draws_holds_the_moment_of_the_wall(double quake)
    {
        var (p, r, _) = await Strip(f => f.Quake = quake); p.Elements.RemoveAll(e => e.Id == "TS"); var w = p.Elements.Single(e => e.Id == "M1-0"); var plan = Assert.Single(Edit.FoundDraw.WallCaps(p, r, Edit.FootLoads.Of(p, r), new[] { w }, new Edit.PileSpec { D = 600, Length = 15000, Capacity = 900 }, 0)); Assert.True(plan.Ok, plan.Why); Assert.True(plan.Midas);
        int k = 0; p.Elements.AddRange(Edit.FoundDraw.Elements(plan, r, 0, Enumerable.Range(0, plan.Piles.Count + 1).Select(_ => $"n{k++}").ToList())); var cd = Assert.Single(PileDesign.Run(p, r).Caps); Assert.False(cd.Fail, string.Join("; ", cd.Warnings)); Assert.Equal(plan.Piles.Count, cd.R.Count);
    }
}
