using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Rampa e vizatuar me maus: vija e mesit, muret anash, hapja në soletën sipër dhe kontrollet e fletës K-RA.</summary>
public class RampDrawTests(ITestOutputHelper o)
{
    /// <summary>Radier, bodrum 3.20 m dhe pllaka e PERDHES 50×50 m, e hapur te PERDHE.</summary>
    static PlanEditor Open(Action<VkProject>? more = null)
    {
        var p = new VkProject { Levels = { new Level { Name = "THEMELI", Elev = -3200 }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3200 } } };
        List<P3> Box(double z) => new() { new(-5000, -5000, z), new(45000, -5000, z), new(45000, 45000, z), new(-5000, 45000, z) };
        p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "RADIER 60", B = 600, Outline = Box(-3200), BaseLevel = "THEMELI" }); p.Elements.Add(new Element { Id = "slab", Cat = Cat.Slab, Type = "S20", B = 200, Outline = Box(0), BaseLevel = "PERDHE" });
        more?.Invoke(p); var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Live.Levels[1]) { SnapOn = false, TrackOn = false, Ortho = false };
    }

    static List<Element> Ramps(PlanEditor e) => e.S.Live.Elements.Where(RampDesign.IsRamp).ToList();
    static List<Element> Walls(PlanEditor e) => e.S.Live.Of(Cat.Wall).ToList();
    void Show(PlanEditor e) { var (c, k, s) = e.Drawing(); o.WriteLine(s); foreach (var x in c) o.WriteLine($"  {(x.Ok ? "ok" : x.Soft ? "!!" : "XX")} {x.Name}: {x.Value} {x.Limit} {x.Why}"); foreach (var x in k) o.WriteLine($"  -> {x.Ok} {x.Text}"); }

    [Fact]
    public void Tri_klikime_japin_rampen_me_kthese_mure_dhe_hapje()
    {
        var e = Open(); e.SetTool(PlanTool.Ramp); Assert.Equal(RampForm.Corner, e.RampForm); Assert.Equal(("PERDHE", "THEMELI"), (e.RampLevels!.Value.A.Name, e.RampLevels.Value.B.Name));
        e.Click(new P2(0, 0), 50); Assert.Contains("ku kthen", e.Prompt); e.Click(new P2(16000, 0), 50); e.Move(new P2(16000, 14000), 50); Show(e); o.WriteLine(e.Prompt);
        var (ck, lk, sum) = e.Drawing(); Assert.All(ck, x => Assert.True(x.Ok || x.Soft, $"{x.Name} {x.Value} {x.Limit}")); Assert.Contains("PERDHE", sum); Assert.Contains(lk, l => l.Text.Contains("hark"));
        e.Click(new P2(16000, 14000), 50); Assert.Empty(e.Points); Assert.Equal(PlanTool.Ramp, e.Tool); Assert.Equal(3, Ramps(e).Count); Assert.Equal(6, Walls(e).Count);
        // një rrugë e vetme: harku njihet si hark, copat lidhen, kuotat vazhdojnë
        var cs = RampDesign.Shapes(e.S.Live, new Urim()); Assert.Equal(3, cs.Count); Assert.Single(cs, c => c.Arc is not null); var arc = cs.Single(c => c.Arc is not null); Assert.InRange(arc.Arc!.R1, 7985, 8005); Assert.InRange(arc.Arc.Rm, 6235, 6260);
        Assert.NotNull(arc.Low); Assert.NotNull(arc.High); Assert.Equal(-3200, cs.Min(c => c.ZBot), 1); Assert.Equal(0, cs.Max(c => c.ZTop), 1);
        // soleta hapet mbi pjesën e lartë dhe lartësia e lirë del
        var slab = e.S.Live.Elements.Single(x => x.Id == "slab"); Assert.Single(slab.Holes); var run = RampDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim()); Assert.All(run, c => Assert.True(c.Head is null || c.Head.Value.Free >= 2195, $"{c.Mark}: {c.Head?.Free}"));
        Assert.Single(e.S.File.Ops); e.Undo(); Assert.Empty(Ramps(e)); Assert.Empty(Walls(e)); Assert.Empty(e.S.Live.Elements.Single(x => x.Id == "slab").Holes);
    }

    [Theory]
    [InlineData(RampForm.Line, "0,0 24000,0", 1, 2)]
    [InlineData(RampForm.Turn, "0,0 9000,0 0,13000", 3, 6)]
    [InlineData(RampForm.Spiral, "15000,15000 21250,15000", 2, 4)]
    [InlineData(RampForm.Poly, "0,0 14000,0 14000,16000 30000,16000", 5, 10)]
    public void Cdo_forme_del_si_nje_ramp_e_vazhduar(RampForm form, string at, int pieces, int walls)
    {
        var pts = at.Split(' ').Select(s => s.Split(',').Select(double.Parse).ToArray()).Select(a => new P2(a[0], a[1])).ToList(); var e = Open(); e.SetTool(PlanTool.Ramp); e.RampForm = form;
        foreach (var q in pts.Take(pts.Count - 1)) e.Click(q, 50); e.Move(pts[^1], 50); Show(e); e.Click(pts[^1], 50); if (form == RampForm.Poly) Assert.True(e.Key("Enter")); Assert.Equal(pieces, Ramps(e).Count); Assert.Equal(walls, Walls(e).Count);
        var cs = RampDesign.Shapes(e.S.Live, new Urim()); Assert.Equal(-3200, cs.Min(c => c.ZBot), 1); Assert.Equal(0, cs.Max(c => c.ZTop), 1); Assert.Equal(cs.Count - 1, cs.Count(c => c.High is not null)); Assert.All(cs, c => Assert.Equal(2, c.Walls.Count));
        Assert.All(cs, c => Assert.True(c.WallLeft > 0.95 && c.WallRight > 0.95, $"{c.Mark}: {c.WallLeft:0.00} {c.WallRight:0.00}"));
    }

    /// <summary>Mes dy kthesave mbeteshin disa centimetra rampë e drejtë, një copë që nuk armohet: kthesat zgjaten dhe e marrin.</summary>
    [Theory]
    [InlineData(8800)] [InlineData(9000)] [InlineData(9300)] [InlineData(9600)] [InlineData(12000)]
    public void Mes_dy_kthesave_nuk_mbetet_cope_e_paarmuar(double side)
    {
        var e = Open(); var pts = new P2[] { new(0, 0), new(14000, 0), new(14000, side), new(30000, side) };
        Assert.True(e.AddRamp(RampForm.Poly, pts, new RampSpec { W = 3500, R = 6200 }), e.Message); var all = e.S.Live.Elements.Where(x => x.Type.StartsWith("Rampë")).ToList(); var ids = all.Select(x => x.Id).ToHashSet();
        foreach (var x in all) { var b = Geo.BoundsOf(x.Outline.Select(q => q.XY).ToList()); Assert.True(Math.Max(b.W, b.H) >= 500 && Math.Min(b.W, b.H) >= 500, $"{x.Id} {b.W:0}x{b.H:0}"); }
        var run = RampDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim()); Assert.Equal(ids.Count, run.SelectMany(c => c.Ids).Distinct().Count()); Assert.All(run, c => Assert.NotEmpty(c.Bars));
    }

    [Fact]
    public void Muri_i_bazamentit_mban_rampen_dhe_nuk_dyfishohet()
    {
        var e = Open(p => p.Elements.Add(new Element { Id = "mb", Cat = Cat.Wall, Type = "MUR BAZAMENTI 30", B = 300, H = 3200, P1 = new P3(-5000, 1900, -3200), P2 = new P3(45000, 1900, -3200), BaseLevel = "THEMELI", TopLevel = "PERDHE" }));
        Assert.True(e.AddRamp(RampForm.Line, new P2[] { new(0, 0), new(24000, 0) }, new RampSpec()), e.Message); Assert.Equal(2, Walls(e).Count); var rc = RampDesign.Shapes(e.S.Live, new Urim()).Single(); Assert.Equal(2, rc.Walls.Count); Assert.True(rc.WallLeft > 0.95 && rc.WallRight > 0.95);
    }

    [Fact]
    public void Skaji_i_klikuar_drejtimi_dhe_kolona_brenda()
    {
        var e = Open(p => p.Elements.Add(new Element { Id = "k", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(12000, 1000, -3200), P2 = new P3(12000, 1000, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE" }));
        e.SetTool(PlanTool.Ramp); e.RampForm = RampForm.Line; Assert.True(e.Key("Tab")); Assert.Equal("THEMELI", e.RampLevels!.Value.A.Name); e.Click(new P2(0, 0), 50); e.Move(new P2(24000, 0), 50);
        var (ck, _, _) = e.Drawing(); Assert.Contains(ck, x => x.Name == "Brenda rampës" && !x.Ok); Assert.Equal(-3200, e.RampDraft!.Els[0].Outline[0].Z, 1);
        // skaji i majtë: rampa bie e gjitha djathtas vijës, kolona mbetet jashtë
        e.Key("Tab"); Assert.Equal(RampLine.Left, e.RampLine); var d = e.RampDraft!; Assert.InRange(d.Els[0].Outline.Max(q => q.Y), -0.5, 0.5); Assert.InRange(d.Els[0].Outline.Min(q => q.Y), -3500.5, -3499.5); Assert.Empty(d.Clash);
        foreach (var c in "2400") Assert.True(e.Type(c)); e.Key("Enter"); Assert.Single(Ramps(e)); Assert.InRange(Ramps(e)[0].Outline.Max(q => q.X), 23999, 24001);
    }

    /// <summary>Jashtë objektit rampa duket e gjitha te PERDHE; nën soletë, vetëm pjesa që e zë hapja, tjetra te kati poshtë.</summary>
    [Fact]
    public void Rampa_del_te_plani_ku_duket_nga_siper()
    {
        List<string> At(PlanEditor e, string level) { var fl = PlanSheet.Floors(e.S.Live, new Urim()).Single(f => f.Levels.Any(l => l.Name == level)); return fl.Slabs.Where(s => s.Kind == SlabKind.Ramp).Select(s => s.Id).OrderBy(x => x).ToList(); }
        var pts = new P2[] { new(0, -20000), new(16000, -20000), new(16000, -34000) }; var e = Open(); Assert.True(e.AddRamp(RampForm.Corner, pts, new RampSpec()), e.Message);
        Assert.Equal(3, At(e, "PERDHE").Count); Assert.Empty(At(e, "THEMELI")); Assert.Equal(At(e, "PERDHE"), new PlanEditor(e.S, e.S.Live.Levels[1]).Lv.Els.Where(x => RampDesign.IsRamp(x.E)).Select(x => x.E.Id).OrderBy(x => x));
        var u = Open(); Assert.True(u.AddRamp(RampForm.Corner, pts.Select(q => new P2(q.X, -q.Y - 20000)).ToArray(), new RampSpec()), u.Message); var up = At(u, "PERDHE"); var low = At(u, "THEMELI"); Assert.NotEmpty(up); Assert.NotEmpty(low); Assert.Equal(3, up.Count + low.Count);
        Assert.True(Ramps(u).Where(x => up.Contains(x.Id)).Min(x => x.Outline.Max(q => q.Z)) > Ramps(u).Where(x => low.Contains(x.Id)).Max(x => x.Outline.Max(q => q.Z)));
    }

    /// <summary>Dy rampa njëra mbi tjetrën: secila te plani i vet, kurrë dy në të njëjtin plan mbi të njëjtin vend.</summary>
    [Fact]
    public void Rampa_nen_rampen_tjeter_mbetet_te_kati_poshte()
    {
        Element Ramp(string id, double x, double za, double zb) => new() { Id = id, Cat = Cat.Slab, Type = "S20_rampa", B = 200, Outline = { new(x, -20000, za), new(x + 5000, -20000, za), new(x + 5000, -14000, zb), new(x, -14000, zb) } };
        var e = Open(p => { p.Elements.Add(Ramp("poshte", 0, -3100, -2550)); p.Elements.Add(Ramp("siper", 0, 0, 600)); p.Elements.Add(Ramp("vetem", 12000, -3100, -2550)); });
        List<string> At(string level) => PlanSheet.Floors(e.S.Live, new Urim()).Single(f => f.Levels.Any(l => l.Name == level)).Slabs.Where(s => s.Kind == SlabKind.Ramp).Select(s => s.Id).OrderBy(x => x).ToList();
        Assert.Equal(new[] { "poshte" }, At("THEMELI")); Assert.Equal(new[] { "siper", "vetem" }, At("PERDHE"));
    }

    [Fact]
    public void Skripti_add_ramp()
    {
        var e = Open(); (bool Ok, string T) Run(string j) { var r = PlanScript.Run(e.S, System.Text.Json.Nodes.JsonNode.Parse(j)!.AsArray(), "PERDHE"); return (r.Item1, r.Item2); }
        var (ok, t) = Run("""[{"do":"add_ramp","shape":"turn","points":[[0,0],[900,0],[0,1300]],"width":400,"walls":"outer","wall":30}]"""); Assert.True(ok, t); Assert.Equal(3, Ramps(e).Count); Assert.Equal(3, Walls(e).Count); Assert.All(Walls(e), w => Assert.Equal(300, w.B));
        Assert.Equal((false, true), (Run("""[{"do":"add_ramp","shape":"corner","points":[[0,0],[900,0]]}]""") is var a && a.Ok, a.T.Contains("3 pika"))); Assert.False(Run("""[{"do":"add_ramp","shape":"zig","points":[[0,0],[900,0]]}]""").Ok);
    }
}
