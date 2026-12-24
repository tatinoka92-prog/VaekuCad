using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>NEd nga sipërfaqja e ndikimit dhe ngujimi i skajeve të mureve (EC8 5.4.3.4.2).</summary>
public class WallConfinementTests
{
    static readonly Urim R = new();

    static VkProject Frame(int floors, params P2[] cols)
    {
        var p = new VkProject();
        for (int k = 0; k <= floors; k++) p.Levels.Add(new Level { Name = k == 0 ? "THEMELI" : $"KATI {k}", Elev = 3000 * k });
        for (int k = 0; k < floors; k++)
        {
            foreach (var (c, i) in cols.Select((c, i) => (c, i)))
                p.Elements.Add(new Element { Id = $"C{i}-{k}", Cat = Cat.Column, Mark = $"K{i + 1}", B = 400, H = 400, P1 = new P3(c.X, c.Y, 3000 * k), P2 = new P3(c.X, c.Y, 3000 * (k + 1)) });
            double z = 3000 * (k + 1);
            p.Elements.Add(new Element { Id = $"S{k}", Cat = Cat.Slab, Mark = "S20", Type = "Soletë 20", B = 200, Outline = new() { new(0, 0, z), new(6000, 0, z), new(6000, 6000, z), new(0, 6000, z) } });
        }
        return p;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Takedown_shares_the_slab_between_columns(int floors)
    {
        var p = Frame(floors, new(0, 0), new(6000, 0), new(6000, 6000), new(0, 6000));
        var n = Takedown.Of(p, R);
        // kati: 9 m² × (25·0.2 + G2 + 0.3·Q) + kolona 0.16 × 3 × 25
        double one = 9 * (5 + R.SlabG2 + 0.3 * R.SlabQ) + 12;
        for (int i = 0; i < 4; i++) Assert.Equal(floors * one, n[$"C{i}-0"], one * 0.03);
        if (floors > 1) Assert.Equal(one, n[$"C0-{floors - 1}"], one * 0.03);
    }

    [Fact]
    public void Takedown_loses_no_load()
    {
        // kolona e katit të sipërm mbi mesin e soletës: ngarkesa e saj shkon te kolonat poshtë
        var p = Frame(1, new(0, 0), new(6000, 0), new(6000, 6000), new(0, 6000));
        p.Elements.Add(new Element { Id = "T", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(2900, 2900, 3000), P2 = new P3(2900, 2900, 6000) });
        p.Elements.Add(new Element { Id = "S9", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = new() { new(1000, 1000, 6000), new(5000, 1000, 6000), new(5000, 5000, 6000), new(1000, 5000, 6000) } });
        var n = Takedown.Of(p, R); double q = 5 + R.SlabG2 + 0.3 * R.SlabQ;
        Assert.Equal(16 * q + 12, n["T"], 1);
        Assert.Equal((36 + 16) * q + 5 * 12, Enumerable.Range(0, 4).Sum(i => n[$"C{i}-0"]), 1);
    }

    [Fact]
    public void Formula_matches_a_hand_calculation()
    {
        var r = R.For(new ProjectInfo { Concrete = "C25/30", Steel = "B500B" });
        double fr = r.Fyd / r.Fcd;
        var c = WallConfinement.Of(new double[] { 0, 150, 300, 450 }, new[] { (-12.0, 462.0), (138.0, 312.0) }, 180, 8, 16, 100, 0.20, 0.08, 250, 3000, r);
        // Σbi² = 2·(3·150² + 156²) = 183 672; αn = 1 − Σbi²/(6·180·474); αs = (1 − 100/360)(1 − 100/948)
        Assert.Equal(0.6412 * 0.6460, c.Alpha, 3);
        // ωwd = [2·(474 + 180) + 2·(174 + 180)]·50.27/(180·474·100)·fyd/fcd
        Assert.Equal(0.01188 * fr, c.Omega, 2);
        Assert.Equal(30 * r.MuPhi * 0.28 * r.Fyk / 1.15 / 200000 * 250 / 180 - 0.035, c.Need, 3);
        Assert.Equal(0.28 * 3000 * 250 / 180, c.Xu, 1);
        Assert.Equal(c.Xu * (1 - 0.0035 / (0.0035 + 0.1 * c.Alpha * c.Omega)), c.LcStrain, 1);
    }

    static List<CheckLine> Lines(VkProject p, Urim r, string name) =>
        Checker.Run(p, r, Cat.Wall).SelectMany(e => e.Lines).Where(l => l.Name == name).ToList();

    [Theory]
    [InlineData(Ductility.DCM)]
    [InlineData(Ductility.DCH)]
    public void Heavy_walls_get_confined_ends_and_pass(Ductility dc)
    {
        var p = Demo.Raft(); var r = new Urim { Class = dc };
        Pipeline.Detail(p, r, new());
        var conf = Lines(p, r, "Ngujimi i skajeve α·ωwd");
        Assert.Contains(conf, l => l.Limit.StartsWith("≥"));
        Assert.All(conf, l => Assert.True(l.Ok, l.Value + " " + l.Limit));
        Assert.NotEmpty(Lines(p, r, "Gjatësia e skajit lc"));
        Assert.All(Lines(p, r, "Gjatësia e skajit lc").Concat(Lines(p, r, "ωwd i skajeve")).Concat(Lines(p, r, "νd i murit")), l => Assert.True(l.Ok, l.Value + " " + l.Limit));
    }

    [Fact]
    public void Ends_get_shorter_above_the_critical_zone()
    {
        var p = Demo.Raft(); var r = R.For(p.Info); var res = Walls.Build(p, r, pools: false);
        var s = res.Stacks.First(x => x.Kind != WallKind.Basement);
        var pl = WallDetailer.Plan(p, res, s, R);
        Assert.True(pl.LcMin > 0);
        var low = pl.Levels.Last(L => L.Confined); var up = pl.Levels[low.K + 1];
        Assert.True(up.Zones[0].Bars.Count < low.Zones[0].Bars.Count);
        double min = WallDesign.BoundaryLength(s.Base.Length, s.Base.T);
        Assert.All(up.Zones, z => Assert.True(z.Max - z.Min >= min - 80, $"{z.Max - z.Min:0} < {min:0}"));
        // çdo shufër e skajit lart ka shufrën e vet poshtë: mbivendosje e drejtë
        Assert.All(up.Zones.SelectMany(z => z.Bars), u => Assert.Contains(low.Us, x => x.Zone is not null && Math.Abs(x.U - u) < 1));
        // DCH: ngujimi vazhdon një kat mbi zonën kritike
        var hr = new Urim { Class = Ductility.DCH }; var h = WallDetailer.Plan(p, res, s, hr);
        Assert.Equal(h.Levels.Count(L => L.Critical) + 1, h.Levels.Count(L => L.Confined));
    }

    static (VkProject P, string Key, Walls.Result Res, WallStack S) Light()
    {
        var p = Demo.Walls(); var r = R.For(p.Info); var res = Walls.Build(p, r, pools: false);
        var s = res.Stacks.First(x => x.Mark == "M1");
        return (p, s.Base.El.Id, res, s);
    }

    [Fact]
    public void Light_walls_keep_the_usual_stirrups()
    {
        var (p, _, res, s) = Light();
        var pl = WallDetailer.Plan(p, res, s, R); var r = R.For(p.Info);
        Assert.All(pl.Levels, L => Assert.InRange(L.Nu, 0.001, WallConfinement.NuFree));
        Assert.Equal(WallDesign.HoopCrit(s.Base.T - 2 * pl.CoverIn - pl.Dst, pl.De, r), pl.SCrit);
        Assert.Equal(R.StirrupDia, pl.Dst);
        Assert.Equal(0, pl.LcMin);
    }

    [Fact]
    public void Given_axial_force_governs()
    {
        var (p, key, res, s) = Light(); var r = R.For(p.Info);
        double ac = s.Base.Length * s.Base.T * r.Fcd / 1000;   // kN për νd = 1
        var free = WallDetailer.Plan(p, res, s, R);
        p.Manual.Set(WallDetailer.Kind, key, new Dictionary<string, string> { ["NEd"] = $"{0.30 * ac:0}" });
        var pl = WallDetailer.Plan(p, res, s, R);
        Assert.Equal("me dorë", pl.NFrom);
        Assert.Equal(0.30, pl.Levels[0].Nu, 2);
        Assert.True(pl.Levels[^1].Nu < pl.Levels[0].Nu);   // katet lart në të njëjtin raport si vlerësimi
        Assert.True(pl.LcMin > 0);
        Assert.True(pl.Dst > free.Dst || pl.SCrit <= free.SCrit);
        Pipeline.Detail(p, R, new());
        Assert.All(Lines(p, R, "Ngujimi i skajeve α·ωwd"), l => Assert.True(l.Ok, l.Value + " " + l.Limit));
        // mbi kufirin: thuhet qartë te νd
        p.Manual.Set(WallDetailer.Kind, key, new Dictionary<string, string> { ["NEd"] = $"{0.55 * ac:0}" });
        Pipeline.Detail(p, R, new());
        Assert.Contains(Lines(p, R, "νd i murit"), l => !l.Ok && l.Value.Contains("me dorë"));
    }

    [Fact]
    public void Sparse_manual_stirrups_are_reported()
    {
        var p = Demo.Raft(); var r = R.For(p.Info); var res = Walls.Build(p, r, pools: false);
        var s = res.Stacks.First(x => x.Kind != WallKind.Basement);
        p.Manual.Set(WallDetailer.Kind, s.Base.El.Id, new Dictionary<string, string> { ["stafat"] = "Ø8/20/20" });
        Pipeline.Detail(p, R, new());
        var bad = Checker.Run(p, R, Cat.Wall).Where(e => e.Ids.Contains(s.Base.El.Id)).SelectMany(e => e.Lines).Where(l => !l.Ok).ToList();
        Assert.Contains(bad, l => l.Name.StartsWith("Ngujimi i skajeve") && l.Value.Contains("çdo 20 cm"));
    }

    [Fact]
    public void Panel_shows_the_estimated_force()
    {
        var (p, key, _, _) = Light();
        Pipeline.Detail(p, R, new());
        var ed = RebarEditor.Open(p, R, $"mur:{key}")!;
        var f = ed.View.Fields.Single(x => x.Key == "NEd");
        Assert.False(f.Manual);
        Assert.True(double.Parse(f.Value) > 100, f.Value);
        Assert.Contains(ed.View.Checks, l => l.Name == "νd i murit" && l.Ok);
    }
}
