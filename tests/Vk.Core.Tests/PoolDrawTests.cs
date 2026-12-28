using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Pishina e vizatuar me maus: fundi, muret, hapja në soletë, kontrollet e fletës K-PI dhe ndryshimi i përmasave pas vendosjes.</summary>
public class PoolDrawTests(ITestOutputHelper o)
{
    /// <summary>Dy kate dhe pllaka e PERDHES 40×40 m, e hapur te PERDHE; jashtë saj oborri.</summary>
    static PlanEditor Open(Action<VkProject>? more = null, string concrete = "C30/37")
    {
        var p = new VkProject { Info = new ProjectInfo { Name = "X", Concrete = concrete }, Levels = { new Level { Name = "THEMELI", Elev = -3200 }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3200 } } };
        p.Elements.Add(new Element { Id = "slab", Cat = Cat.Slab, Type = "S20", B = 200, Outline = new() { new(0, 0, 0), new(40000, 0, 0), new(40000, 40000, 0), new(0, 40000, 0) }, BaseLevel = "PERDHE" });
        more?.Invoke(p); var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Live.Levels[1]) { SnapOn = false, TrackOn = false, Ortho = false };
    }

    static List<Element> Bottoms(PlanEditor e) => e.S.Live.Elements.Where(PoolDesign.IsPoolSlab).ToList();
    static List<Element> Walls(PlanEditor e) => e.S.Live.Of(Cat.Wall).Where(w => w.Type.StartsWith("MUR PISHINE")).ToList();
    static Element Slab(PlanEditor e) => e.S.Live.Elements.Single(x => x.Id == "slab");
    static double Area(List<P3> l) => Math.Abs(Geo.Area(l.Select(q => q.XY).ToList()));
    static List<string> At(PlanEditor e, string level) => PlanSheet.Floors(e.S.Live, new Urim()).Single(f => f.Levels.Any(l => l.Name == level)).Slabs.Where(s => s.Kind == SlabKind.Pool).Select(s => s.Id).ToList();
    void Show(PlanEditor e) { var (c, k, s) = e.Drawing(); o.WriteLine(e.Prompt); o.WriteLine(s); Rows(c, k); }
    void Rows(List<DrawCheck> c, List<DrawLink> k) { foreach (var x in c) o.WriteLine($"  {(x.Ok ? "ok" : x.Soft ? "!!" : "XX")} {x.Name}: {x.Value} {x.Limit} {x.Why}"); foreach (var x in k) o.WriteLine($"  -> {x.Ok} {x.Text}"); }

    [Fact]
    public void Dy_cepa_japin_pishinen_me_kater_mure_dhe_hapjen()
    {
        var e = Open(); e.SetTool(PlanTool.Pool); Assert.Contains("cepi i parë", e.Prompt); e.Click(new P2(10000, 10000), 50); e.Move(new P2(18000, 14000), 50); Show(e);
        var (ck, lk, sum) = e.Drawing(); Assert.All(ck, x => Assert.True(x.Ok || x.Soft, $"{x.Name} {x.Value} {x.Limit}")); Assert.Contains("8.00×4.00", sum); Assert.Contains("44 m³ ujë", sum); Assert.Contains(lk, l => l.Text.Contains("K-PI")); Assert.Contains(lk, l => l.Text.Contains("32.0 m²"));
        e.Click(new P2(18000, 14000), 50); Assert.Empty(e.Points); Assert.Equal(PlanTool.Pool, e.Tool); var b = Assert.Single(Bottoms(e)); Assert.Equal(4, Walls(e).Count); Assert.Equal("Soletë pishine 30", b.Type); Assert.All(b.Outline, q => Assert.Equal(-1500, q.Z, 1)); Assert.Equal(8.5 * 4.5 * 1e6, Area(b.Outline), 1e3);
        // e njëjta vaskë te projektimi: faqja e ujit është ajo që u klikua
        var pc = Assert.Single(PoolDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.Equal((8000.0, 4000.0, 1500.0, 250.0, 300.0), (Math.Round(pc.Lx), Math.Round(pc.Ly), pc.H, pc.Tw, pc.Hb)); Assert.Equal(new P2(14000, 12000).X, pc.O.X, 1);
        Assert.Equal(8000.0 * 4000, Area(Assert.Single(Slab(e).Holes)), 1e3); Assert.Contains(b.Id, At(e, "PERDHE")); Assert.All(Walls(e), w => Assert.NotNull(new PlanEditor(e.S, e.S.Live.Levels[1]).Lv.Get(w.Id)));
        Assert.Single(e.S.File.Ops); e.Undo(); Assert.Empty(Bottoms(e)); Assert.Empty(Walls(e)); Assert.Empty(Slab(e).Holes);
    }

    [Fact]
    public void Permasat_shkruhen_dhe_faqja_e_jashtme_zgjidhet_me_Tab()
    {
        var e = Open(); e.SetTool(PlanTool.Pool); Assert.True(e.Key("Tab")); Assert.Equal(PoolFace.Outer, e.PoolFace); Assert.Contains("faqja e jashtme", e.Prompt); e.Click(new P2(10000, 10000), 50); e.Move(new P2(12000, 9000), 50);
        foreach (var c in "850") Assert.True(e.Type(c)); e.Key("Tab"); foreach (var c in "450") Assert.True(e.Type(c)); e.Key("Enter"); var pc = Assert.Single(PoolDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.Equal((8000.0, 4000.0), (Math.Round(pc.Lx), Math.Round(pc.Ly)));
        var bb = Geo.BoundsOf(Bottoms(e)[0].Outline.Select(q => q.XY)); Assert.Equal(10000, bb.MinX, 1); Assert.Equal(10000, bb.MaxY, 1);        // shkon nga ana e mausit
    }

    [Fact]
    public void Rrethi_me_rreze_te_shkruar_ka_dy_mure_me_hark()
    {
        var e = Open(); e.SetTool(PlanTool.Pool); e.PoolForm = PoolForm.Circle; e.Click(new P2(20000, 20000), 50); e.Move(new P2(22500, 20000), 50); Show(e); Assert.Contains(e.Drawing().Checks, x => x.Name == "Forma" && x.Soft); foreach (var c in "300") Assert.True(e.Type(c)); e.Key("Enter");
        Assert.Single(Bottoms(e)); var w = Walls(e); Assert.Equal(2, w.Count); Assert.All(w, x => Assert.All(x.Path!, q => Assert.InRange((q.XY - new P2(20000, 20000)).Len, 3115, 3130))); Assert.InRange(Area(Assert.Single(Slab(e).Holes)), Math.PI * 9e6 * 0.99, Math.PI * 9e6 * 1.001);
        Assert.Empty(PoolDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.Equal(3000, PoolPlan.Read(e.S.Live, Bottoms(e)[0], 0)!.Value.Plan.Radius!.Value, 5);
    }

    [Fact]
    public void Polilinja_me_hark_mbyllet_me_Enter()
    {
        var e = Open(); e.SetTool(PlanTool.Pool); e.PoolForm = PoolForm.Poly; e.Click(new P2(10000, 10000), 50); e.Click(new P2(18000, 10000), 50); e.Key("Tab"); Assert.True(e.ArcNext); e.Click(new P2(18000, 15000), 50); Assert.True(e.ArcOpen); e.Move(new P2(20500, 12500), 50); Show(e); e.Click(new P2(20500, 12500), 50);
        e.Key("Tab"); e.Click(new P2(10000, 15000), 50); Assert.True(e.Key("Enter")); Show(e); var w = Walls(e); Assert.Equal(4, w.Count); Assert.Single(w, x => x.Path is { Count: > 2 }); var r = PoolPlan.Read(e.S.Live, Bottoms(e)[0], 0)!.Value; Assert.True(r.Same); Assert.InRange(r.Plan.Area, (40 + Math.PI * 6.25 / 2) * 0.99e6, (40 + Math.PI * 6.25 / 2) * 1.001e6);
        Assert.Contains("vaska ka mure me hark", PoolDesign.Why(e.S.Live, Bottoms(e)[0]));
    }

    [Fact]
    public void Klikimi_mbi_fundin_e_merr_te_gjithe_dhe_hapja_e_ndjek()
    {
        var e = Open(); Assert.True(e.AddPool(PoolForm.Rect, new P2[] { new(10000, 10000), new(18000, 14000) }, new PoolSpec()), e.Message); e.SetTool(PlanTool.Select); e.Click(new P2(14000, 12000), 50); Assert.Equal(5, e.Sel.Count); var pool = e.Pool!; Assert.True(pool.Same); Assert.Equal((8000.0, 4000.0), (Math.Round(pool.Plan!.Size!.Value.Lx), Math.Round(pool.Plan.Size.Value.Ly)));
        var (c, k) = e.PoolState(); Rows(c, k); Assert.All(c, x => Assert.True(x.Ok || x.Soft, x.Name));
        // klikimi i dytë: vetëm fundi
        e.Click(new P2(12000, 11000), 50); Assert.Single(e.Sel); e.Click(new P2(12000, 11000), 50); Assert.Equal(5, e.Sel.Count);
        e.SetTool(PlanTool.Move); e.Click(new P2(10000, 10000), 50); e.Click(new P2(15000, 20000), 50); var h = Assert.Single(Slab(e).Holes); Assert.Equal(15000, h.Min(q => q.X), 1); Assert.Equal(20000, h.Min(q => q.Y), 1); Assert.Equal(8000.0 * 4000, Area(h), 1e3);
        e.Delete(); Assert.Empty(Bottoms(e)); Assert.Empty(Walls(e)); Assert.Empty(Slab(e).Holes);
    }

    [Fact]
    public void Permasat_ndryshohen_me_numra_dhe_id_mbeten()
    {
        var e = Open(); Assert.True(e.AddPool(PoolForm.Rect, new P2[] { new(18000, 14000), new(10000, 10000) }, new PoolSpec()), e.Message); e.SetTool(PlanTool.Select); e.Click(new P2(14000, 12000), 50); var ids = e.Sel.OrderBy(x => x).ToList();
        Assert.True(e.EditPool(s => s with { Deep = 2100, WallT = 300, Out = 500 }, (10000, 5000)), e.Message); Assert.Equal(ids, e.Sel.OrderBy(x => x)); var pc = Assert.Single(PoolDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.Equal((10000.0, 5000.0, 2100.0, 300.0, 500.0), (Math.Round(pc.Lx), Math.Round(pc.Ly), pc.H, pc.Tw, Math.Round(pc.Proj)));
        var h = Assert.Single(Slab(e).Holes); Assert.Equal(new P2(10000, 10000).X, h.Min(q => q.X), 1); Assert.Equal(10000.0 * 5000, Area(h), 1e3); var q0 = e.Pool!.Plan!; Assert.Equal((2100.0, 300.0, 500.0, 0.0), (q0.Spec.Deep, q0.Spec.WallT, q0.Spec.Out, q0.Spec.Drop));
        // maja 5 cm nën dyshemenë; pastaj Zbraps kthen gjithçka
        Assert.True(e.EditPool(s => s with { Drop = 50 }), e.Message); Assert.Equal(-2150, Bottoms(e)[0].Outline[0].Z, 1); Assert.Single(Slab(e).Holes); e.Undo(); e.Undo(); Assert.Equal(-1500, Bottoms(e)[0].Outline[0].Z, 1); Assert.Equal(8000.0 * 4000, Area(Assert.Single(Slab(e).Holes)), 1e3);
    }

    [Fact]
    public void Kolona_brenda_dhe_kati_poshte_dalin_si_verejtje()
    {
        var e = Open(p => { p.Elements.Add(new Element { Id = "k", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(14000, 12000, -3200), P2 = new P3(14000, 12000, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE" }); p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "RADIER 60", B = 600, Outline = new() { new(0, 0, -3200), new(40000, 0, -3200), new(40000, 40000, -3200), new(0, 40000, -3200) }, BaseLevel = "THEMELI" }); });
        e.SetTool(PlanTool.Pool); e.Click(new P2(10000, 10000), 50); e.Move(new P2(18000, 14000), 50); Show(e); var c = e.Drawing().Checks; Assert.Contains(c, x => x.Name == "Brenda pishinës" && !x.Ok); Assert.Contains(c, x => x.Name == "Nën pishinë ka kat" && !x.Ok);
        e.Click(new P2(18000, 14000), 50); Show(e); Assert.Contains("⚠ brenda saj: K", e.Message);
        // muret poshtë e mbajnë fundin
        var u = Open(p => { p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "RADIER 60", B = 600, Outline = new() { new(0, 0, -3200), new(40000, 0, -3200), new(40000, 40000, -3200), new(0, 40000, -3200) }, BaseLevel = "THEMELI" }); for (int i = 0; i < 2; i++) p.Elements.Add(new Element { Id = "m" + i, Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 1400, P1 = new P3(9875, 9875 + 4250 * i, -3200), P2 = new P3(18125, 9875 + 4250 * i, -3200) }); });
        u.SetTool(PlanTool.Pool); u.Click(new P2(10000, 10000), 50); u.Move(new P2(18000, 14000), 50); Show(u); c = u.Drawing().Checks; Assert.DoesNotContain(c, x => !x.Ok && !x.Soft); Assert.Contains(c, x => x.Name == "Fundi i varur" && x.Soft);
    }

    /// <summary>
    /// Modeli për MIDAS: mbi bodrum fundi është pllakë në kuotën e vet, me ujin mbi të, dhe e mbajnë muret poshtë; mbi tokë pesha dhe uji nuk
    /// shkojnë te struktura; pishina e oborrit nuk është pjesë e modelit.
    /// </summary>
    [Fact]
    public void Te_modeli_analitik_fundi_eshte_ne_kuoten_e_vet()
    {
        static List<P3> R(double x0, double y0, double x1, double y1, double z) => new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) };
        PlanEditor House(double low, bool carried)
        {
            var p = new VkProject { Info = new ProjectInfo { Name = "X", Concrete = "C30/37" }, Levels = { new Level { Name = "THEMELI", Elev = low }, new Level { Name = "PERDHE", Elev = 0 } } }; int n = 0;
            p.Elements.Add(new Element { Id = "s", Cat = Cat.Slab, Type = "S20", B = 200, Outline = R(-200, -200, 18200, 12200, 0), BaseLevel = "PERDHE" }); if (low < -2000) p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "RADIER 60", B = 600, Outline = R(-500, -500, 18500, 12500, low), BaseLevel = "THEMELI" });
            for (int i = 0; i <= 3; i++) for (int j = 0; j <= 2; j++) p.Elements.Add(new Element { Id = "k" + n++, Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(i * 6000, j * 6000, low), P2 = new P3(i * 6000, j * 6000, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE" });
            for (int j = 0; j <= 2; j++) p.Elements.Add(new Element { Id = "x" + j, Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(0, j * 6000, 0), P2 = new P3(18000, j * 6000, 0), BaseLevel = "PERDHE" }); for (int i = 0; i <= 3; i++) p.Elements.Add(new Element { Id = "y" + i, Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(i * 6000, 0, 0), P2 = new P3(i * 6000, 12000, 0), BaseLevel = "PERDHE" });
            if (carried) foreach (double y in new[] { 475.0, 5525 }) p.Elements.Add(new Element { Id = "m" + y, Cat = Cat.Wall, Type = "MUR 25", B = 250, H = -low - 1800, P1 = new P3(6475, y, low), P2 = new P3(11525, y, low), BaseLevel = "THEMELI" });
            var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Live.Levels[1]) { SnapOn = false, TrackOn = false, Ortho = false };
        }
        (StructModel M, List<StructModel.Plate> Floor, HashSet<string> Walls) Model(PlanEditor e, double x)
        {
            Assert.True(e.AddPool(PoolForm.Rect, new P2[] { new(x, 600), new(x + 4800, 5400) }, new PoolSpec()), e.Message); var b = Assert.Single(Bottoms(e)); Assert.Contains(b.Id, At(e, "PERDHE")); Assert.DoesNotContain(b.Id, At(e, "THEMELI"));
            var m = StructModel.Of(e.S.Live, new Urim()); foreach (var i in m.Issues) o.WriteLine($"{i.Kind} {i.Text}"); return (m, m.Plates.Where(q => q.Elem == b.Id).ToList(), Walls(e).Select(w => w.Id).ToHashSet());
        }
        var (m, fl, ws) = Model(House(-3200, true), 6600); Assert.DoesNotContain(m.Issues, i => i.Kind != IssueKind.Solved); Assert.All(fl.SelectMany(q => q.N), n => Assert.Equal(-1500, m.At(n).Z, 1)); double a = fl.Sum(q => q.Area) / 1e6; Assert.InRange(a, 5.0 * 5.0, 5.3 * 5.3); Assert.Equal(15 * a, m.Total("QW"), 0.5); Assert.Empty(m.Fixed);
        // hapja mbetet hapje: asnjë pllakë e soletës së katit mbi ujë
        Assert.DoesNotContain(m.Plates, q => q.Cat == Cat.Slab && q.N.Average(n => m.At(n).X) is > 6800 and < 11200 && q.N.Average(n => m.At(n).Y) is > 800 and < 5200 && q.N.All(n => m.At(n).Z == 0)); Assert.Contains(m.Solved, x => x.Title == "Pishinat mbi kat");
        // mbi tokë
        var (g, none, gw) = Model(House(-1200, false), 6600); Assert.Empty(none); Assert.DoesNotContain(g.Cases, c => c.Name == "QW"); Assert.Contains(g.Plates, q => gw.Contains(q.Elem)); Assert.Contains(g.Solved, x => x.Title == "Pishinat mbi tokë"); Assert.DoesNotContain(g.Issues, i => i.Kind != IssueKind.Solved);
        // në oborr
        var (y, yard, yw) = Model(House(-1200, false), 26000); Assert.Empty(yard); Assert.DoesNotContain(y.Plates, q => yw.Contains(q.Elem)); Assert.DoesNotContain(y.Issues, i => i.Kind != IssueKind.Solved);
        // thellësia e vërtetë jep ujin; vlera e ndryshuar me dorë fiton
        Assert.Equal(21, PoolDesign.Water(0, -2100, new Urim())); Assert.Equal(18, PoolDesign.Water(0, -2100, new Urim { SlabQPool = 18 })); Assert.Equal(15, PoolDesign.Water(0, 0, new Urim()));
    }

    /// <summary>Në oborr nuk ka soletë për të hapur; pishina mbi të cilën kalon soleta (depozitë) nuk e hap atë kur lëviz.</summary>
    [Fact]
    public void Ne_oborr_dhe_depozita_e_mbuluar()
    {
        var e = Open(); Assert.True(e.AddPool(PoolForm.Rect, new P2[] { new(50000, 0), new(58000, 4000) }, new PoolSpec(), PoolFace.Water, 30), e.Message); Assert.Empty(Slab(e).Holes); var pc = Assert.Single(PoolDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.InRange(Math.Abs(Math.Atan2(pc.Ux.Y, pc.Ux.X) * 180 / Math.PI % 90), 29.9, 60.1);
        var d = Open(); Assert.True(d.AddPool(PoolForm.Rect, new P2[] { new(10000, 10000), new(18000, 14000) }, new PoolSpec(Cut: false)), d.Message); Assert.Empty(Slab(d).Holes); d.SetTool(PlanTool.Select); d.Select(Bottoms(d).Concat(Walls(d)).Select(x => x.Id)); d.SetTool(PlanTool.Move); d.Click(new P2(0, 0), 50); d.Click(new P2(3000, 0), 50); Assert.Empty(Slab(d).Holes);
        Assert.False(e.AddPool(PoolForm.Poly, new P2[] { new(0, 0), new(5000, 5000), new(5000, 0), new(0, 5000) }, new PoolSpec())); Assert.Contains("pret veten", e.Message);
    }

    [Fact]
    public void Skripti_add_pool_dhe_set_pool()
    {
        var e = Open(); (bool Ok, string T) Run(string j) { var r = PlanScript.Run(e.S, System.Text.Json.Nodes.JsonNode.Parse(j)!.AsArray(), "PERDHE"); return (r.Item1, r.Item2); }
        var (ok, t) = Run("""[{"do":"add_pool","points":[[1000,1000],[1800,1400]],"depth":180,"wall":30,"out":40}]"""); Assert.True(ok, t); var b = Assert.Single(Bottoms(e)); Assert.All(Walls(e), w => Assert.Equal(300, w.B));
        var r = PoolPlan.Read(e.S.Live, b, 0)!.Value.Plan; Assert.Equal((1800.0, 300.0, 400.0), (r.Spec.Deep, r.Spec.WallT, r.Spec.Out)); Assert.Single(Slab(e).Holes);
        (ok, t) = Run($$"""[{"do":"set_pool","id":"{{b.Id}}","lx":1000,"ly":500,"depth":150}]"""); Assert.True(ok, t); r = PoolPlan.Read(e.S.Live, e.S.Live.Elements.Single(x => x.Id == b.Id), 0)!.Value.Plan; Assert.Equal((10000.0, 5000.0, 1500.0), (Math.Round(r.Size!.Value.Lx), Math.Round(r.Size.Value.Ly), r.Spec.Deep)); Assert.Equal(10000.0 * 5000, Area(Assert.Single(Slab(e).Holes)), 1e3);
        (ok, t) = Run("""[{"do":"add_pool","shape":"circle","points":[[2800,2800],[3100,2800]],"face":"outer","opening":false}]"""); Assert.True(ok, t); Assert.Equal(2, Bottoms(e).Count); Assert.Single(Slab(e).Holes);
        Assert.False(Run("""[{"do":"add_pool","shape":"zig","points":[[0,0],[900,0]]}]""").Ok); Assert.False(Run("""[{"do":"add_pool","shape":"poly","points":[[0,0],[900,0]]}]""").Ok); Assert.False(Run("""[{"do":"set_pool","id":"slab","lx":100,"ly":100}]""").Ok);
    }

    /// <summary>Muri që prek hapjen e shkallës nuk e tërheq atë edhe një herë kur lëvizin bashkë.</summary>
    [Fact]
    public void Shkalla_me_murin_e_saj_merr_me_vete_hapjen_e_paprekur()
    {
        var e = Open(p => p.Elements.Add(new Element { Id = "muri", Cat = Cat.Wall, Type = "MUR 20", B = 200, H = 3200, P1 = new P3(5900, 3000, -3200), P2 = new P3(5900, 10000, -3200), BaseLevel = "THEMELI" }));
        e = new PlanEditor(e.S, e.S.Live.Levels[0]) { SnapOn = false, TrackOn = false, Ortho = false };
        var r = PlanScript.Run(e.S, System.Text.Json.Nodes.JsonNode.Parse("""[{"do":"add_stair","shape":"u","x":600,"y":400,"x2":850,"y2":900}]""")!.AsArray(), "THEMELI"); Assert.True(r.Item1, r.Item2);
        var h0 = Assert.Single(Slab(e).Holes); double x0 = h0.Min(q => q.X), y0 = h0.Min(q => q.Y), a0 = Area(h0); var ids = e.S.Live.Of(Cat.Stair).Select(x => x.Id).Append("muri").ToList();
        r = PlanScript.Run(e.S, System.Text.Json.Nodes.JsonNode.Parse($$"""[{"do":"move","ids":[{{string.Join(",", ids.Select(i => $"\"{i}\""))}}],"dx":500,"dy":700}]""")!.AsArray(), "THEMELI"); Assert.True(r.Item1, r.Item2);
        var h = Assert.Single(Slab(e).Holes); Assert.Equal((Math.Round(x0 + 5000), Math.Round(y0 + 7000), Math.Round(a0 / 1e4)), (Math.Round(h.Min(q => q.X)), Math.Round(h.Min(q => q.Y)), Math.Round(Area(h) / 1e4)));
    }

    /// <summary>Rrezja në fletë është ajo e vizatuar, një herë, edhe kur pikat e rrethit janë të dendura.</summary>
    [Theory, InlineData(2000, "R=2.25"), InlineData(2500, "R=2.75"), InlineData(3140, "R=3.39")]
    public void Pishina_e_rrumbullaket_ka_nje_rreze_te_sakte_ne_flete(double r, string want)
    {
        var e = Open(); Assert.True(e.AddPool(PoolForm.Circle, new[] { new P2(20000, 20000), new P2(20000 + r, 20000) }, new PoolSpec()), e.Message);
        var t = PlanSheet.Floors(e.S.Live, new Urim()).SelectMany(f => PlanSheet.View(e.S.Live, f, 100, new Urim()).Items.OfType<Text>()).Select(x => x.S).Where(x => x.StartsWith("R=")).Distinct().ToList(); Assert.Equal(new[] { want }, t);
    }
}
