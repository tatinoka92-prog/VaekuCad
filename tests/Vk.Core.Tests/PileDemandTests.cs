using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Radieri mbi pilota: ngarkesa e çdo pilote (nga MIDAS ose nga planet), aftësia e saj, shpimi nga poshtë dhe toka që nuk numërohet më.</summary>
public class PileDemandTests(ITestOutputHelper o)
{
    const double Z = -3000;

    /// <summary>Radier 12 × 12 m mbi 5 × 5 pilota Ø60 çdo 2.75 m dhe katër kolona 50x50 mbi pilotat (1,1), (3,1), (1,3), (3,3).</summary>
    static VkProject Raft(double h = 900, double n = 3000, bool piles = true, double embed = 100, double len = 18000)
    {
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" }, Levels = { new Level { Name = "THEMELI", Elev = Z }, new Level { Name = "PERDHE", Elev = 0 } } };
        p.Elements.Add(new Element { Id = "raft", Mark = "R1", Cat = Cat.Foundation, Type = "Radier", B = h, BaseLevel = "THEMELI", Outline = new() { new(0, 0, Z), new(12000, 0, Z), new(12000, 12000, Z), new(0, 12000, Z) } });
        for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++) if (piles) { double x = 500 + 2750 * i, y = 500 + 2750 * j, head = Z - h + embed; p.Elements.Add(new Element { Id = $"P{i}{j}", Cat = Cat.Foundation, Role = "pilotë", Type = "PILOTA D60", B = 600, H = 600, P1 = new(x, y, head - len), P2 = new(x, y, head), BaseLevel = "THEMELI" }); }
        foreach (var (i, j) in new[] { (1, 1), (3, 1), (1, 3), (3, 3) }) p.Elements.Add(new Element { Id = $"K{i}{j}", Mark = $"K{i}{j}", Cat = Cat.Column, Type = "K50x50", B = 500, H = 500, P1 = new(500 + 2750 * i, 500 + 2750 * j, Z), P2 = new(500 + 2750 * i, 500 + 2750 * j, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE", Req = n > 0 ? new Requirement { NEd = n } : null });
        return p;
    }

    static SlabFloorDesign Design(VkProject p, Urim r) => SlabDesign.Run(p, r.For(p.Info), null, f => f.Lowest).Single(f => f.Raft);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0.5, 0.8551)]      // −kei(0.5) = 0.6716
    [InlineData(1, 0.6302)]        // −kei(1) = 0.4950
    [InlineData(2, 0.2577)]        // −kei(2) = 0.2024
    [InlineData(3, 0.0651)]        // −kei(3) = 0.0511
    [InlineData(4, 0)]
    public void The_sag_of_a_plate_on_springs_follows_westergaard(double x, double w) => Assert.Equal(w, PileDemand.Sag(x), 3);

    [Fact]
    public void The_piles_carry_exactly_the_load_of_the_raft()
    {
        var p = Raft(); var r = new Urim(); var a = PileDemand.Of(p, r); Assert.Equal(25, a.Count); foreach (var (id, x) in a) o.WriteLine($"{id} N={x.N:0} sh={x.Serve:0} low={x.Low:0}");
        // 4 × 3000 + 144 m² · (1.35 · (25 · 0.9 + 3) + 1.5 · 2); në shfrytëzim 4 × 3000/1.4 + 144 · (25.5 + 2)
        Assert.Equal(12000 + 144 * (1.35 * 25.5 + 3), a.Values.Sum(x => x.N), 0.5); Assert.Equal(12000 / r.SlsFactor + 144 * 27.5, a.Values.Sum(x => x.Serve), 0.5); Assert.All(a.Values, x => Assert.False(x.Midas));
        // nën kolonë më shumë se në mes dhe në qoshe; modeli është simetrik
        double under = a["P11"].N; Assert.Equal(under, a["P33"].N, 0.5); Assert.Equal(under, a["P13"].N, 0.5); Assert.Equal(a["P00"].N, a["P44"].N, 0.5); Assert.True(under > a["P12"].N); Assert.True(a["P12"].N > a["P00"].N); Assert.True(under > 18000.0 / 25);
    }

    [Fact]
    public void Every_pile_shows_its_own_share_of_the_capacity()
    {
        var p = Raft(); var r = new Urim { PileCapacity = 900 }; var act = PileDemand.Of(p, r); var c = Checker.Run(p, r).Single(x => x.Ids.Contains("P00") && x.Section.StartsWith("pilotë"));
        Assert.NotNull(c.Each); Assert.Equal(25, c.Each!.Count); foreach (var (id, a) in act) Assert.Equal(Math.Max(a.Serve / 900, a.N / PileDesign.Run(p, r).Piles[0].NRd), c.UseOf(id), 3);
        Assert.Equal(c.Use, c.Ids.Max(c.UseOf), 3); Assert.True(c.UseOf("P00") < c.UseOf("P11"));
    }

    [Fact]
    public void A_stiffer_raft_spreads_the_columns_over_more_piles()
    {
        double Top(double h) { var a = PileDemand.Of(Raft(h), new Urim()); return a.Values.Max(x => x.N) / a.Values.Average(x => x.N); } double thin = Top(500), thick = Top(1500); o.WriteLine($"{thin:0.00} {thick:0.00}"); Assert.True(thin > thick + 0.2);
    }

    [Fact]
    public void Every_pile_under_the_raft_gets_its_load_and_is_checked_against_the_report()
    {
        var p = Raft(); var r = new Urim(); var act = PileDemand.Of(p, r); var pd = Assert.Single(PileDesign.Run(p, r).Piles); foreach (var c in pd.Checks.Concat(pd.Warnings)) o.WriteLine(c);
        Assert.True(pd.UnderRaft); Assert.Equal(act.Values.Max(x => x.N), pd.NEd, 0.5); Assert.Equal(act.Values.Max(x => x.Serve), pd.Serve, 0.5); Assert.Equal(1100, pd.Allow); Assert.DoesNotContain(pd.Warnings, w => w.StartsWith("Pa NEd"));
        Assert.Equal(pd.Serve > 1100, pd.Fail); var weak = new Urim { PileCapacity = 600 }; var bad = Assert.Single(PileDesign.Run(Raft(), weak).Piles); Assert.True(bad.Fail); Assert.Contains(bad.Warnings, w => w.Contains("shto pilota ose zgjati"));
        var line = Checker.Run(Raft(), weak).Where(c => c.Cat == Cat.Foundation).SelectMany(c => c.Lines).Single(l => l.Name.StartsWith("Aftësia e pilotës")); o.WriteLine($"{line.Name} {line.Value} {line.Limit}"); Assert.False(line.Ok); Assert.Contains("RP-08", line.Fix);
    }

    [Fact]
    public void The_soil_is_not_counted_under_a_raft_on_piles()
    {
        // toka e dobët: pa pilota radieri nuk kalon, me pilota presioni nuk është kontroll
        var weak = new Urim { SoilAllow = 60 }; var on = Design(Raft(piles: false), weak); Assert.Contains(on.Warnings, w => w.Contains("presioni i tokës")); Assert.True(on.Panels.Max(x => x.SoilSls) > 60);
        var up = Design(Raft(), weak); foreach (var x in up.Notes.Concat(up.Warnings)) o.WriteLine(x); Assert.DoesNotContain(up.Warnings, w => w.Contains("presioni i tokës")); Assert.All(up.Panels, x => Assert.Equal(0, x.SoilSls));
        Assert.Contains(up.Notes, n => n.Contains("Radieri mbi 25 pilota")); Assert.Contains(up.Warnings, w => w.Contains("pa rezultate nga MIDAS")); Assert.DoesNotContain(up.Notes, n => n.Contains("presionin neto të tokës"));
    }

    [Fact]
    public void A_pile_pushes_the_raft_from_below_with_the_top_mesh_in_tension()
    {
        var p = Raft(); var r = new Urim(); var act = PileDemand.Of(p, r); var fd = Design(p, r); var z = fd.Punch.Where(x => x.Pile).ToList(); foreach (var x in z) o.WriteLine($"{x.Col.Id} {x.Type} V={x.VEd:0}/{x.VFull:0} a={x.A:0} d={x.D:0} u={x.U1:0} {x.VEd1:0.00}/{x.VRdc:0.00} u0 {x.VEd0:0.00}");
        // pilotat nën kolonë nuk e shpojnë dot fort: kolona zbret drejt te to
        Assert.Contains(z, x => x.Col.Id == "P22"); var mid = z.Single(x => x.Col.Id == "P22"); var pd = fd.Panels[0]; double d = 900 - 50 - Math.Max(pd.Top[0].D, pd.Top[1].D) - 100; Assert.Equal(p.Info.CoverFoundation, 50); Assert.Equal(d, mid.D, 0.5); Assert.Equal("e brendshme", mid.Type);
        Assert.Equal(act["P22"].N, mid.VFull, 0.5); Assert.Equal(Math.PI * 600, mid.U0, 15.0); Assert.Equal(1.15, mid.Beta);
        // perimetri deri në mes të rrugës për te fqinja: (2750 − 600)/2 = 1075 < 2d
        Assert.True(mid.A <= 1075 + 1 && mid.A > 900, $"a = {mid.A:0}"); double rho = Math.Sqrt(pd.ProvTop(0) * pd.ProvTop(1)) / (1000 * d), k = 1 + Math.Sqrt(200 / d), vr = Math.Max(0.12 * k * Math.Pow(100 * rho * 30, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(30)) * 2 * d / mid.A;
        Assert.Equal(vr, mid.VRdc, 3); double a = mid.A, area = Math.PI * (300 + a) * (300 + a) / 1e6; Assert.Equal(act["P22"].N - 22.5 * area, mid.VEd, act["P22"].N * 0.02); Assert.Equal(2 * Math.PI * (300 + a), mid.U1, 60.0);
        // poshtë kolonës: ngarkesa e përhershme e kolonës brenda perimetrit e zbret VEd
        var under = z.Where(x => x.Col.Id == "P11").ToList(); if (under.Count > 0) Assert.True(under[0].VEd < act["P11"].N);
    }

    [Fact]
    public void The_column_loses_only_what_the_piles_under_it_carry()
    {
        // pilotat nën kolonë e lehtësojnë; kur ato mungojnë (vetëm katër në qoshe) kolona shpon me gjithë forcën
        var r = new Urim(); var full = Design(Raft(), r).Punch.Where(x => !x.Pile && x.Col.Id == "K11").Single(); var few = Raft(); few.Elements.RemoveAll(e => PileDesign.IsPile(e) && e.Id is not ("P00" or "P40" or "P04" or "P44"));
        var bare = Design(few, r).Punch.Where(x => !x.Pile && x.Col.Id == "K11").Single(); o.WriteLine($"{full.VEd:0}/{full.VFull:0} · {bare.VEd:0}/{bare.VFull:0}"); Assert.Equal(3000, bare.VEd, 1.0); Assert.True(full.Ratio <= bare.Ratio + 1e-9);
    }

    [Fact]
    public void A_thin_raft_is_pierced_by_its_piles_and_says_so()
    {
        var p = Raft(400, 3000); p.Elements.RemoveAll(e => PileDesign.IsPile(e) && (int.Parse(e.Id[1..]) / 10 + int.Parse(e.Id[1..]) % 10) % 2 == 1); var fd = Design(p, new Urim()); foreach (var w in fd.Warnings) o.WriteLine(w);
        Assert.Contains(fd.Punch, x => x.Pile && (x.Need || x.Fail)); Assert.Contains(fd.Warnings, w => w.Contains("Shpimi i radierit nga") && w.Contains("rrit trashësinë"));
    }

    // ================================================================= MIDAS

    static readonly double[] G = { 400, 100 };
    static double React(int k, string c) => c switch { "G1" => G[0] + 10 * k, "G2" => G[1], "EX" => 300, "EY" => 50, _ when c.StartsWith("Q") => 60, _ => 0 };

    static (VkProject P, StructModel M, MidasMap Map, Urim R) Sent()
    {
        var p = Raft(n: 0); foreach (var (i, j) in new[] { (1, 1), (3, 1), (1, 3), (3, 3) }) { } p.Elements.Add(new Element { Id = "S1", Mark = "S1", Cat = Cat.Slab, Type = "S25", B = 250, BaseLevel = "PERDHE", Outline = new() { new(2000, 2000, 0), new(10000, 2000, 0), new(10000, 10000, 0), new(2000, 10000, 0) } });
        var r = ForceDesignTests.Rules(); var m = StructModel.Of(p, r); return (p, m, MidasMap.Of(m, p, new DateTime(2026, 12, 1, 10, 0, 0), r), r);
    }

    [Fact]
    public void A_cap_on_one_pile_cannot_turn_freely_around_it()
    {
        var p = Demo.Piles(2); var cap = p.Elements.Where(PileDesign.IsCap).First(c => p.Elements.Count(e => PileDesign.IsPile(e) && Geo.Inside(c.Outline.Select(q => q.XY).ToList(), e.P2.XY)) >= 2); var o = cap.Outline.Select(q => q.XY).ToList(); var mid = Geo.Centroid(o);
        var piles = p.Elements.Where(e => PileDesign.IsPile(e) && Geo.Inside(o, e.P2.XY)).ToList(); foreach (var e in piles.Skip(1)) p.Elements.Remove(e); var one = piles[0]; one.P1 = new P3(mid.X, mid.Y, one.P1.Z); one.P2 = new P3(mid.X, mid.Y, one.P2.Z);
        var r = ForceDesignTests.Rules(); var m = StructModel.Of(p, r); var nodes = m.Plates.Where(x => x.Elem == cap.Id).SelectMany(x => x.N).ToHashSet(); Assert.NotEmpty(nodes);
        Assert.Single(nodes, m.Springs.ContainsKey); Assert.Empty(nodes.Where(n => !m.Springs.ContainsKey(n) && !m.Held.Contains(n)));
        // edhe këto nyje kanë reaksion (era, tërmeti): pa to shuma nuk e mban ngarkesën dhe programi e quan modelin të ndryshuar
        var map = MidasMap.Of(m, p, new DateTime(2026, 12, 1, 10, 0, 0), r); Assert.All(m.Held.Concat(m.Springs.Keys), n => Assert.Contains(n, map.Base)); Assert.Equal(map.Base.Count, map.Base.Distinct().Count());
        // kokat me disa pilota i mbajnë vetë pilotat; shtrëngimi shkon te MIDAS pa sustë
        var full = StructModel.Of(Demo.Piles(2), r); foreach (var c in Demo.Piles(2).Elements.Where(PileDesign.IsCap)) { var n = full.Plates.Where(x => x.Elem == c.Id).SelectMany(x => x.N).ToHashSet(); if (n.Count(full.Springs.ContainsKey) > 1) Assert.DoesNotContain(full.Held, n.Contains); }
        Assert.NotEqual(MidasMap.PrintOf(m), MidasMap.PrintOf(full));
    }

    [Fact]
    public async Task The_reaction_of_every_pile_comes_from_midas_for_every_case()
    {
        var (p, m, map, r) = Sent(); Assert.Equal(25, m.PileNodes.Count); Assert.Equal(25, map.Piles.Count); foreach (var (id, n) in map.Piles) { var e = p.Elements.First(x => x.Id == id); Assert.True((m.At(n).XY - e.P2.XY).Len < 60, id); Assert.True(m.Springs.ContainsKey(n)); }
        var no = map.Piles.OrderBy(x => x.Key).Select((x, i) => (x.Value, i)).ToDictionary(x => x.Value, x => x.i); var f = await ForceDesignTests.Pull(map, new ForceDesignTests.Midas(p, m) { Support = (n, c) => no.TryGetValue(n, out int k) ? React(k, c) : 0 }); foreach (var x in f.Notes) o.WriteLine(x);
        Assert.Equal(25, f.Piles.Count); int ex = f.Cases.IndexOf("EX"), g1 = f.Cases.IndexOf("G1"); Assert.Equal(300, f.Piles["P00"][ex]); Assert.Equal(400 + 10 * no[map.Piles["P12"]], f.Piles["P12"][g1]);

        // e njëjta pilotë me dorë: 1.35·G + 1.5·Q, dhe tërmeti × 1.4 mbi G + 0.3·Q; në shfrytëzim G + Q
        p.Results = f; var a = PileDemand.Of(p, r); var last = a["P44"]; double g = 400 + 10 * no[map.Piles["P44"]] + 100, q = f.Cases.Where(c => c.StartsWith("Q")).Sum(_ => 60.0); o.WriteLine($"N={last.N:0.0} min={last.Min:0.0} low={last.Low:0.0} sh={last.Serve:0.0} {last.Combo} · g={g} q={q}"); Assert.True(last.Midas);
        double ey = 0.3 * 50; Assert.Equal(Math.Max(1.35 * g + 1.5 * q, g + 0.3 * q + 1.4 * (300 + ey)), last.N, 1.0); Assert.Equal(g + q, last.Serve, 0.5); Assert.Equal(g + 0.3 * q - 1.4 * (300 + ey), last.Min, 1.0);
        var pd = PileDesign.Run(p, r).Piles; Assert.All(pd, x => Assert.True(x.Midas)); Assert.Equal(a.Values.Max(x => x.N), pd.Max(x => x.NEd), 0.5); Assert.Contains(pd.SelectMany(x => x.Checks), c => c.Contains("reaksioni nga MIDAS"));

        // skedari i ruajtur i mban reaksionet; pa një rast nuk pranohet
        var dir = Path.Combine(Path.GetTempPath(), "vk_pil_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); try { f.Save(dir); Assert.Equal(f.Piles["P12"], MidasForces.Read(Path.Combine(dir, MidasForces.FileName))!.Piles["P12"]); f.Piles["P12"] = new double[1]; f.Save(dir); Assert.Null(MidasForces.Load(dir)); } finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task An_uplifted_pile_gets_the_steel_for_the_tension()
    {
        var (p, m, map, r) = Sent(); var piles = map.Piles.Values.ToHashSet(); p.Results = await ForceDesignTests.Pull(map, new ForceDesignTests.Midas(p, m) { Support = (n, c) => !piles.Contains(n) ? 0 : c == "G1" ? 200 : c == "EX" ? 900 : 0 });
        var pd = PileDesign.Run(p, r).Piles[0]; foreach (var c in pd.Checks) o.WriteLine(c); Assert.Equal(200 - 1.4 * 900, pd.NEdMin, 1.0); Assert.True(pd.AsLow >= 1060 * 1000 / r.For(p.Info).Fyd - 1); Assert.Contains(Checker.Run(p, r).SelectMany(c => c.Lines), l => l.Name == "Tërheqja nga tërmeti" && l.Ok);
    }

    [Fact]
    public async Task Without_the_reactions_the_plans_are_used_and_an_old_sending_finds_its_piles()
    {
        var (p, m, map, r) = Sent(); var f = await ForceDesignTests.Pull(map, new ForceDesignTests.Midas(p, m) { Holds = false }); Assert.Empty(f.Piles); Assert.Contains(f.Notes, n => n.Contains("Reaksionet e pilotave nuk u morën")); p.Results = f; Assert.All(PileDemand.Of(p, r).Values, x => Assert.False(x.Midas));
        Assert.False(map.Old); map.Piles.Clear(); map.Piling = false; Assert.True(map.Old); Assert.True(map.Renew(m)); Assert.Equal(25, map.Piles.Count); Assert.False(map.Old);
    }
}
