using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trau dhe muri me një vijë: ndarja te kolonat dhe muret, faqja e jashtme ose e brendshme, 5 pikat, qoshet.</summary>
public class LineDrawTests
{
    const double Tol = 80;

    /// <summary>Dy kate me 4 × 3 kolona 40×50 çdo 5 m (aksi A = y 0), pa trarë; soleta 20 cm te çdo kat.</summary>
    static VkProject Bare(Action<VkProject>? more = null)
    {
        var p = new VkProject { Source = "provë", Info = new ProjectInfo { Name = "PROVË", Object = "PROVË", Concrete = "C30/37" } };
        double[] z = { 0, 3000, 6000 }; string[] n = { "PERDHE", "KATI 1", "TARRACA" };
        for (int i = 0; i < 3; i++) p.Levels.Add(new Level { Name = n[i], Elev = z[i] });
        for (int i = 0; i < 4; i++) p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(i * 5000, -2000), B = new P2(i * 5000, 12000) });
        for (int j = 0; j < 3; j++) p.Grids.Add(new Grid { Name = "ABC"[j].ToString(), A = new P2(-2000, j * 5000), B = new P2(17000, j * 5000) });
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++)
                p.Elements.Add(new Element { Id = $"C{k}{i}{j}", Cat = Cat.Column, B = 400, H = 500, Type = "K 40x50", P1 = new P3(i * 5000, j * 5000, z[k]), P2 = new P3(i * 5000, j * 5000, z[k + 1]) });
            p.Elements.Add(new Element { Id = $"S{k}", Cat = Cat.Slab, B = 200, Type = "Soletë 20", Outline = new() { new P3(-200, -250, z[k + 1]), new P3(15200, -250, z[k + 1]), new P3(15200, 10250, z[k + 1]), new P3(-200, 10250, z[k + 1]) } });
        }
        more?.Invoke(p); return p;
    }
    static Element Wall(string id, P2 a, P2 b, double z) => new() { Id = id, Cat = Cat.Wall, B = 250, H = 3000, Type = "MUR 25", P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z) };
    static PlanEditor Open(VkProject p, int level = 1)
    {
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default);
        return new PlanEditor(s, s.Live.Levels[level]) { SnapOn = false, TrackOn = false, All = false };
    }
    static List<Element> Beams0(PlanEditor e) => e.S.Live.Of(Cat.Beam).OrderBy(b => Math.Min(b.P1.X, b.P2.X)).ThenBy(b => b.P1.Y).ToList();

    [Fact]
    public void Trau_nga_kolona_e_parë_te_e_fundit_ndahet_te_çdo_kolonë_dhe_mur()
    {
        // muri pingul nën mes të hapësirës 2–3
        var e = Open(Bare(p => p.Elements.Add(Wall("W1", new P2(7500, -1000), new P2(7500, 3000), 0))));
        e.SetTool(PlanTool.Beam); e.BeamB = 300; e.BeamH = 500;
        e.Click(new P2(150, 0), Tol); e.Move(new P2(14900, 0), Tol);        // klikime brenda kolonave, jo në qendër
        Assert.Equal(4, e.GhostParts.Count); Assert.Contains("4 pjesë: 500 | 250 | 250 | 500 cm", e.LineNote);
        e.Click(new P2(14900, 0), Tol);
        var b = Beams0(e); Assert.Equal(4, b.Count); Assert.Single(e.S.File.Ops);
        Assert.Equal(new[] { 0.0, 5000, 7500, 10000 }, b.Select(x => x.P1.X)); Assert.Equal(new[] { 5000.0, 7500, 10000, 15000 }, b.Select(x => x.P2.X));
        Assert.All(b, x => Assert.Equal(3000, x.P1.Z));
        var ln = Assert.Single(Beams.Lines(e.S.Live)); Assert.Equal(5, ln.Supports.Count);
        e.Undo(); Assert.Empty(e.S.Live.Of(Cat.Beam));
        // pa ndarje: një tra
        e.Split = false; Assert.True(e.Add(PlanTool.Beam, new[] { new P2(0, 0), new P2(15000, 0) })); Assert.Single(e.S.Live.Of(Cat.Beam));
        // në të njëjtin vend nuk vihet i dyti
        Assert.False(e.Add(PlanTool.Beam, new[] { new P2(0, 0), new P2(15000, 0) })); Assert.Contains("tashmë", e.Message);
    }

    [Fact]
    public void Muri_përgjatë_vijës_e_zëvendëson_traun_dhe_konsola_mbetet()
    {
        var e = Open(Bare(p => p.Elements.Add(Wall("W1", new P2(5000, 0), new P2(8000, 0), 0))));
        Assert.True(e.Add(PlanTool.Beam, new[] { new P2(-1500, 0), new P2(15000, 0) }));
        var b = Beams0(e); Assert.Equal(4, b.Count);
        Assert.Equal((-1500.0, 0.0), (b[0].P1.X, b[0].P2.X));               // konsola para kolonës së parë
        Assert.Equal((0.0, 5000.0), (b[1].P1.X, b[1].P2.X));
        Assert.Equal((8000.0, 10000.0), (b[2].P1.X, b[2].P2.X));            // nis te balli i murit
        // kati sipër: muri nuk është nën të, trau ndahet vetëm te kolonat
        var t = Open(Bare(p => p.Elements.Add(Wall("W1", new P2(5000, 0), new P2(8000, 0), 0))), 2);
        Assert.True(t.Add(PlanTool.Beam, new[] { new P2(0, 0), new P2(15000, 0) })); Assert.Equal(3, t.S.Live.Of(Cat.Beam).Count());
    }

    [Theory]
    [InlineData(LineLoc.Outer, 0, -100)]     // faqja e jashtme te y = −250: boshti 15 cm brenda
    [InlineData(LineLoc.Inner, -250, -150)]
    [InlineData(LineLoc.Mid, 0, -250)]
    [InlineData(LineLoc.Outer, 50, -50)]
    public void Vija_e_klikuar_është_faqja_e_zgjedhur(LineLoc loc, double off, double y)
    {
        // e njëjta vijë në të dy drejtimet: brenda është gjithmonë drejt objektit
        foreach (bool back in new[] { false, true })
        {
            var e = Open(Bare()); e.Loc = loc; e.LocOff = off; e.BeamB = 300;
            P2 a = new(-200, -250), b = new(15200, -250); Assert.True(e.Add(PlanTool.Beam, back ? new[] { b, a } : new[] { a, b }));
            var l = Beams0(e); Assert.Equal(3, l.Count); Assert.All(l, x => { Assert.Equal(y, x.P1.Y, 3); Assert.Equal(y, x.P2.Y, 3); });
            // skajet: te qendra e kolonës, jo te cepi i klikuar
            Assert.Equal(0, l.Min(x => Math.Min(x.P1.X, x.P2.X)), 3); Assert.Equal(15000, l.Max(x => Math.Max(x.P1.X, x.P2.X)), 3);
        }
    }

    [Fact]
    public void Muret_nga_faqja_e_jashtme_mbyllin_qoshet()
    {
        var p = Bare(); p.Elements.RemoveAll(x => x.Cat == Cat.Column); var e = Open(p, 0);
        e.SetTool(PlanTool.Wall); e.Loc = LineLoc.Outer; e.WallT = 300;
        var r = new[] { new P2(0, 0), new P2(9000, 0), new P2(9000, 6000), new P2(0, 6000), new P2(0, 0) };
        foreach (var q in r) e.Click(q, Tol);                              // vija vazhdon vetë
        e.Key("Escape"); Assert.Empty(e.Points);
        var w = e.S.Live.Of(Cat.Wall).Where(x => Math.Abs(x.P1.Z) < 1).ToList(); Assert.Equal(4, w.Count);
        foreach (var x in w) Assert.All(new[] { x.P1.XY, x.P2.XY }, q => { Assert.True(Math.Abs(q.X - 150) < 1 || Math.Abs(q.X - 8850) < 1, $"{q}"); Assert.True(Math.Abs(q.Y - 150) < 1 || Math.Abs(q.Y - 5850) < 1, $"{q}"); });
        var st = Walls.Build(e.S.Live, Urim.Default).Stacks; Assert.Equal(4, st.Count);
        foreach (var k in st.SelectMany(x => x.Storeys)) for (int i = 0; i < 2; i++) Assert.Equal("L", k.Ends[i]?.Kind);
        // në një muri që takon tjetrin në mes: T, dhe muri i vjetër mbetet siç ishte
        var a0 = w[0].P1.XY; e.Loc = LineLoc.Mid; Assert.True(e.Add(PlanTool.Wall, new[] { new P2(4000, 20), new P2(4000, 5980) }));
        var t = e.S.Live.Of(Cat.Wall).First(x => Math.Abs(x.P1.X - 4000) < 1); Assert.Equal(150, t.P1.Y, 1); Assert.Equal(5850, t.P2.Y, 1);
        Assert.Equal(a0, e.S.Live.Elements.First(x => x.Id == w[0].Id).P1.XY);
    }

    [Fact]
    public void Tab_ndërron_pikën_e_vendosjes()
    {
        var e = Open(Bare());
        e.SetTool(PlanTool.Wall); e.Click(new P2(0, 0), Tol); e.Move(new P2(4000, 0), Tol);
        Assert.Null(e.GhostLine); Assert.True(e.Key("Tab")); Assert.Equal(LineLoc.Outer, e.Loc); Assert.NotNull(e.GhostLine);
        Assert.True(Geo.BoundsOf(e.GhostParts[0]).MinY > -1); Assert.True(e.Key("Tab")); Assert.True(Geo.BoundsOf(e.GhostParts[0]).MaxY < 1);
        Assert.True(e.Key("Tab")); Assert.Equal(LineLoc.Mid, e.Loc);
        e.SetTool(PlanTool.Beam); var seen = new HashSet<string>(); for (int i = 0; i < 5; i++) { seen.Add(e.LocName); e.Key("Tab"); }
        Assert.Equal(5, seen.Count); Assert.Equal((LineLoc.Mid, false), (e.Loc, e.Upstand));
        // kolona: qendra dhe 4 cepat
        e.SetTool(PlanTool.Column); e.ColB = 400; e.ColH = 600; var at = new HashSet<P2>();
        for (int i = 0; i < 5; i++) { e.Move(new P2(2500, 2500), Tol); at.Add(Geo.BoundsOf(e.GhostPoly).Center); e.Key("Tab"); }
        Assert.Equal(5, at.Count); Assert.Contains(new P2(2500, 2500), at); Assert.Contains(new P2(2700, 2800), at); Assert.Equal(4, e.Grip);
    }

    [Fact]
    public void Trau_i_përmbysur_del_mbi_soletë_dhe_mbahet_nga_kolonat()
    {
        var e = Open(Bare(), 2); e.Upstand = true; e.BeamH = 600;
        Assert.True(e.Add(PlanTool.Beam, new[] { new P2(0, 0), new P2(15000, 0) }));
        var b = Beams0(e); Assert.Equal(3, b.Count); Assert.All(b, x => Assert.Equal(6000 - 200 + 600, x.P1.Z));
        Assert.Equal(4, Assert.Single(Beams.Lines(e.S.Live)).Supports.Count);     // te tarraca kolona mbaron nën majën e traut
        Assert.Equal(3, e.Lv.Els.Count(x => x.Cat == Cat.Beam));
    }

    [Fact]
    public void Kati_i_plotë_ndërtohet_me_vija_dhe_kalon()
    {
        var e = Open(Bare()); e.BeamB = 300; e.BeamH = 500;
        foreach (int lv in new[] { 1, 2 })
        {
            e.Open(e.S.Live.Levels[lv]);
            for (int j = 0; j < 3; j++) Assert.True(e.Add(PlanTool.Beam, new[] { new P2(0, j * 5000), new P2(15000, j * 5000) }));
            for (int i = 0; i < 4; i++) Assert.True(e.Add(PlanTool.Beam, new[] { new P2(i * 5000, 0), new P2(i * 5000, 10000) }));
        }
        Assert.Equal(2 * (3 * 3 + 4 * 2), e.S.Live.Of(Cat.Beam).Count());
        var r = PlanSession.Build(Bare(), e.S.File, Urim.Default, new ManualFile());
        Assert.DoesNotContain(r.Checks.Where(c => c.Cat is Cat.Beam), c => c.Status != Status.Ok);
        Assert.True(r.Checks.Count(c => c.Cat == Cat.Beam) >= 2);
    }

    [Fact]
    public void Hapat_për_Claude()
    {
        var s = new PlanSession(Bare(), new PlanFile(), null, Urim.Default); PlanScriptResult(s, """[{"do":"add_beam","x":-20,"y":-25,"x2":1520,"y2":-25,"b":30,"h":50,"line":"outer"},{"do":"add_wall","points":[[200,200],[400,200],[400,400]],"b":25,"line":"inner"},{"do":"add_column","x":250,"y":750,"b":40,"h":40,"point":"sw"}]""");
        Assert.Equal(3, s.Live.Of(Cat.Beam).Count(b => b.P1.Z == 3000)); Assert.Equal(2, s.Live.Of(Cat.Wall).Select(w => (w.P2.XY - w.P1.XY).Unit.Canon).Distinct().Count());
        Assert.Contains(s.Live.Of(Cat.Column), c => (c.P1.XY - new P2(2700, 7700)).Len < 1);
        int n = s.File.Ops.Count; var (ok, text) = PlanScript.Run(s, JsonNode.Parse("""[{"do":"add_wall","points":[[600,200],[800,200],[800,400]]},{"do":"add_wall","x":0,"y":0,"x2":100,"y2":0,"line":"left"}]""")!.AsArray(), "KATI 1");
        Assert.False(ok); Assert.Contains("left", text); Assert.Equal(n, s.File.Ops.Count);      // edhe dy vijat e hapit të parë u kthyen
        static void PlanScriptResult(PlanSession s, string j) { var (ok, t) = PlanScript.Run(s, JsonNode.Parse(j)!.AsArray(), "KATI 1"); Assert.True(ok, t); }
    }
}
