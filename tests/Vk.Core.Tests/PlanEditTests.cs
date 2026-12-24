using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Redaktori i planit të strukturave: lëvizja e kolonave dhe trarëve, soletat që ndjekin, hapjet, elementet e reja, ngjitjet.</summary>
public class PlanEditTests
{
    static P3 P(double x, double y, double z = 0) => new(x, y, z);

    /// <summary>Dy panele 5×5 m: 6 kolona 40×40 në dy kate, trarë 30×50 aks–aks, dy soleta 20 cm; trari i mesit është aksi x = 5000.</summary>
    static VkProject Small()
    {
        var p = new VkProject();
        double[] lv = { 0, 3000, 6000 };
        for (int i = 0; i < 3; i++) p.Levels.Add(new Level { Name = i == 0 ? "PERDHE" : $"KATI {i}", Elev = lv[i] });
        foreach (var x in new[] { 0.0, 5000, 10000 }) p.Grids.Add(new Grid { Name = $"{x / 5000 + 1}", A = new P2(x, -1000), B = new P2(x, 6000) });
        foreach (var y in new[] { 0.0, 5000 }) p.Grids.Add(new Grid { Name = y == 0 ? "A" : "B", A = new P2(-1000, y), B = new P2(11000, y) });
        for (int f = 0; f < 2; f++)
        {
            foreach (var x in new[] { 0, 5000, 10000 }) foreach (var y in new[] { 0, 5000 })
                p.Elements.Add(new Element { Id = $"C{x / 5000}{y / 5000}-{f}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = P(x, y, lv[f]), P2 = P(x, y, lv[f + 1]) });
            double z = lv[f + 1];
            void B(string id, double x0, double y0, double x1, double y1) =>
                p.Elements.Add(new Element { Id = $"{id}-{f}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = P(x0, y0, z), P2 = P(x1, y1, z) });
            B("A1", 0, 0, 5000, 0); B("A2", 5000, 0, 10000, 0); B("B1", 0, 5000, 5000, 5000); B("B2", 5000, 5000, 10000, 5000);
            B("X1", 0, 0, 0, 5000); B("X2", 5000, 0, 5000, 5000); B("X3", 10000, 0, 10000, 5000);
            B("S", 5000, 2500, 10000, 2500);   // tra dytësor që mbështetet te X2 dhe X3
            foreach (var k in new[] { 0, 1 })
                p.Elements.Add(new Element { Id = $"SL{k}-{f}", Cat = Cat.Slab, Type = "Soletë 20", Mark = "S20", B = 200, Outline = new() { P(k * 5000, 0, z), P((k + 1) * 5000, 0, z), P((k + 1) * 5000, 5000, z), P(k * 5000, 5000, z) } });
        }
        return p;
    }

    static Element E(VkProject p, string id) => p.Elements.First(e => e.Id == id);

    [Fact]
    public void Kolona_lëviz_me_trarët_përgjatë_dhe_pinguli_mbetet_në_aks()
    {
        var p = Small();
        var op = new PlanOp { Kind = PlanKinds.Move, Ids = PlanLevel.Stack(p, E(p, "C10-0")).Select(e => e.Id).ToList(), Dx = 80 };
        Assert.Equal(2, op.Ids.Count);
        var r = PlanEdit.Apply(p, op);
        Assert.True(r.Ok, r.Error);
        Assert.Equal(5080, E(p, "C10-1").P2.X);
        Assert.Equal(5080, E(p, "A1-0").P2.X); Assert.Equal(5080, E(p, "A2-1").P1.X);
        Assert.Equal(5000, E(p, "X2-0").P1.X);                               // trau pingul mbetet në aks
        var ecc = Assert.Single(r.Effects, x => x.Id == "X2-0" && x.What.Contains("mbetet në aks"));
        Assert.Equal("e = 8 cm", ecc.Value); Assert.Equal(Impact.Warn, ecc.Impact);
        Assert.Contains(r.Effects, x => x.Value == "5.00 → 5.08 m" && x.What == "zgjatet");
        Assert.Contains(r.Effects, x => x.Value == "5.00 → 4.92 m" && x.What == "shkurtohet");
    }

    [Fact]
    public void Jashtëqendërsia_mbi_bc_mbi_4_dhe_humbja_e_mbështetjes_dalin_të_kuqe()
    {
        var p = Small(); var ids = new List<string> { "C10-0", "C10-1" };
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = ids, Dx = 150 });
        Assert.Contains(r.Effects, x => x.Id == "X2-0" && x.Impact == Impact.Bad && x.What.Contains("bc/4") && x.Value == "e = 15 > 10 cm");
        r = PlanEdit.Apply(Small(), new PlanOp { Kind = PlanKinds.Move, Ids = ids, Dx = 600 });
        Assert.Contains(r.Effects, x => x.Id == "X2-0" && x.Impact == Impact.Bad && x.What.StartsWith("nuk mbështetet më"));
    }

    [Fact]
    public void Trari_pingul_e_ndjek_kolonën_kur_zgjidhet()
    {
        var p = Small();
        PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { "C10-0", "C10-1", "C11-0", "C11-1" }, Dx = 300, Follow = true });
        Assert.Equal((5300.0, 5300.0), (E(p, "X2-0").P1.X, E(p, "X2-0").P2.X));
        // soletat dhe trari dytësor ndjekin trarin
        Assert.Equal(5300, E(p, "SL0-0").Outline.Max(q => q.X)); Assert.Equal(5300, E(p, "SL1-0").Outline.Min(q => q.X));
        Assert.Equal(5300, E(p, "S-0").P1.X, 3);
    }

    [Fact]
    public void Vetëm_një_kat_i_kolonës_jep_paralajmërim_dhe_trau_nuk_ndjek()
    {
        var p = Small();
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { "C10-1" }, Dx = 100 });
        Assert.Contains(r.Effects, x => x.What == "kati tjetër i kolonës nuk lëviz");
        Assert.Equal(5000, E(p, "A1-0").P2.X);          // në kuotën 3.00 mbetet te kolona poshtë
        Assert.Equal(5100, E(p, "A1-1").P2.X);          // në kuotën 6.00 nuk ka kolonë tjetër
    }

    [Fact]
    public void Trau_lëviz_dhe_soletat_me_trarin_dytësor_ndjekin()
    {
        var p = Small();
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { "X2-0" }, Dx = -400, Dy = 0 });
        Assert.True(r.Ok);
        Assert.Equal(4600, E(p, "SL0-0").Outline.Max(q => q.X), 3); Assert.Equal(4600, E(p, "SL1-0").Outline.Min(q => q.X), 3);
        Assert.Equal(4600, E(p, "S-0").P1.X, 3);
        Assert.Equal(5000, E(p, "SL0-1").Outline.Max(q => q.X));   // kati tjetër nuk preket
        Assert.Contains(r.Effects, x => x.Id == "SL0-0" && x.Value == "25.0 → 23.0 m²");
        Assert.Contains(r.Effects, x => x.Id == "S-0" && x.Value == "5.00 → 5.40 m");
        Assert.Contains(r.Effects, x => x.Id == "X2-0" && x.Impact == Impact.Bad);   // 40 cm nga kolona 40×40
    }

    [Fact]
    public void Trau_anësor_mbi_një_copë_të_skajit_bën_shkallë_në_soletë()
    {
        var p = Small();
        // një soletë e vetme 10×5: lëviz vetëm A2 (gjysma djathtas e skajit poshtë)
        p.Elements.RemoveAll(e => e.Id.StartsWith("SL"));
        p.Elements.Add(new Element { Id = "BIG", Cat = Cat.Slab, Type = "Soletë 20", B = 200, Outline = new() { P(-150, -150, 3000), P(10150, -150, 3000), P(10150, 5150, 3000), P(-150, 5150, 3000) } });
        PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { "A2-0" }, Dy = -500 });
        var o = E(p, "BIG").Outline.Select(q => q.XY).ToList();
        Assert.Equal(6, o.Count);
        Assert.Contains(o, q => (q - new P2(5000, -150)).Len < 1); Assert.Contains(o, q => (q - new P2(5000, -650)).Len < 1);
        Assert.Contains(o, q => (q - new P2(10150, -650)).Len < 1);
        Assert.False(PlanEdit.SelfCuts(o));
    }

    [Fact]
    public void Hapja_anash_trarit_e_ndjek_atë()
    {
        var p = Small(); var s = E(p, "SL0-0");
        s.Holes.Add(new() { P(3000, 1000, 3000), P(4850, 1000, 3000), P(4850, 3000, 3000), P(3000, 3000, 3000) });
        PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { "X2-0" }, Dx = -200 });
        Assert.Equal(4650, s.Holes[0].Max(q => q.X), 3); Assert.Equal(3000, s.Holes[0].Min(q => q.X), 3);
    }

    [Fact]
    public void Seksioni_zmadhohet_me_pikën_e_kapur_në_vend()
    {
        var p = Small();
        PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Section, Ids = { "C00-0" }, B = 500, H = 600, Anchor = 0 });   // cepi poshtë majtas
        var o = PlanEl.Outline(E(p, "C00-0"));
        Assert.Equal((-200.0, -200.0, 300.0, 400.0), (o.Min(q => q.X), o.Min(q => q.Y), o.Max(q => q.X), o.Max(q => q.Y)));
        Assert.Equal("K 50x60", E(p, "C00-0").Type);
        PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Section, Ids = { "SL0-0" }, B = 250 });
        Assert.Equal(("Soletë 25", "S25", 250.0), (E(p, "SL0-0").Type, E(p, "SL0-0").Mark, E(p, "SL0-0").B));
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Section, Ids = { "A1-0" }, B = 400, H = 600, Anchor = 7 });   // faqja lart mbetet
        var b = PlanEl.Outline(E(p, "A1-0"));
        Assert.Equal((-250.0, 150.0), (b.Min(q => q.Y), b.Max(q => q.Y)));
        Assert.Contains(r.Effects, x => x.Value == "30×50 → 40×60");
    }

    [Fact]
    public void Lloji_i_soletës_bëhet_traveta_me_përmasat_e_veta()
    {
        var p = Small();
        PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Slab, Ids = { "SL0-0" }, Type = SlabTypes.TypeOf(SlabKind.JoistOne, 300), B = 300, Joist = new JoistSpec { Rib = 100, Block = 400, Fill = "tullë", Topping = 50 } });
        var s = E(p, "SL0-0");
        Assert.Equal(SlabKind.JoistOne, PlanSheet.KindOf(s)); Assert.Equal(300, s.B); Assert.True(s.Joist!.Brick);
        foreach (var t in SlabTypes.All) Assert.Equal(t.Kind, PlanSheet.KindOf(new Element { Cat = Cat.Slab, Type = SlabTypes.TypeOf(t.Kind, 250) }));
        var fl = PlanSheet.Floors(p, Urim.Default).First(f => f.Slabs.Count > 0);
        Assert.Contains(fl.Slabs, x => x.Kind == SlabKind.JoistOne);
    }

    [Fact]
    public void Çarja_pritet_te_konturi_dhe_kthehet()
    {
        var p = Small(); var s = E(p, "SL0-0");
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Hole, Ids = { "SL0-0" }, Poly = new() { new(4000, 1000), new(5500, 1000), new(5500, 2000), new(4000, 2000) } });
        Assert.True(r.Ok); Assert.Equal(5000, s.Holes[0].Max(q => q.X), 3);
        Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.HoleMove, Ids = { "SL0-0" }, Base = new P2(4500, 1500), Dx = -500 }).Ok);
        Assert.Equal(3500, s.Holes[0].Min(q => q.X), 3);
        Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.HoleDelete, Ids = { "SL0-0" }, Base = new P2(4000, 1500) }).Ok);
        Assert.Empty(s.Holes);
        Assert.False(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Hole, Ids = { "SL0-0" }, Poly = new() { new(20000, 0), new(21000, 0), new(21000, 1000) } }).Ok);
    }

    [Fact]
    public void Brinja_dhe_kulmi_i_soletës()
    {
        var p = Small(); var s = E(p, "SL0-0");
        Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Edge, Ids = { "SL0-0" }, Base = new P2(0, 2500), Dx = -1200, Dy = 300 }).Ok);
        Assert.Equal(-1200, s.Outline.Min(q => q.X), 3); Assert.Equal(4, s.Outline.Count); Assert.Equal(0, s.Outline.Min(q => q.Y), 3);
        Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Vertex, Ids = { "SL0-0" }, Base = new P2(-1200, 5000), Dx = 700 }).Ok);
        Assert.Contains(s.Outline, q => (q.XY - new P2(-500, 5000)).Len < 1);
        Assert.False(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Vertex, Ids = { "SL0-0" }, Base = new P2(-500, 5000), Dx = 9000, Dy = -9000 }).Ok);
    }

    [Fact]
    public void Fshirja_tregon_trarët_pa_mbështetje()
    {
        var p = Small();
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Delete, Ids = { "X3-0" } });
        Assert.Contains(r.Effects, x => x.Id == "S-0" && x.Impact == Impact.Bad);
        Assert.DoesNotContain(p.Elements, e => e.Id == "X3-0");
    }

    [Fact]
    public void Elementet_e_reja_dhe_kopja_armohen()
    {
        var p = Small(); var file = new PlanFile(); var also = new HashSet<string>();
        file.Ops.Add(new PlanOp { Kind = PlanKinds.AddColumn, New = new() { file.NextId(p, also), file.NextId(p, also) }, B = 400, H = 500, Poly = new() { new P2(2500, 0) }, Z = new() { new[] { 0.0, 3000 }, new[] { 3000.0, 6000 } }, Text = "+K" });
        file.Ops.Add(new PlanOp { Kind = PlanKinds.AddBeam, New = new() { file.NextId(p) }, B = 300, H = 400, Poly = new() { new P2(2500, 0), new P2(2500, 5000) }, Z = new() { new[] { 3000.0 } }, Text = "+T" });
        file.Ops.Add(new PlanOp { Kind = PlanKinds.AddWall, New = new() { file.NextId(p) }, B = 250, Poly = new() { new P2(0, 1000), new P2(0, 4000) }, Z = new() { new[] { 0.0, 3000 } }, Text = "+M" });
        file.Ops.Add(new PlanOp { Kind = PlanKinds.AddSlab, New = new() { file.NextId(p) }, B = 150, Poly = new() { new P2(10000, 0), new P2(11500, 0), new P2(11500, 5000), new P2(10000, 5000) }, Z = new() { new[] { 2850.0 } }, Text = "+S" });
        file.Ops.Add(new PlanOp { Kind = PlanKinds.Copy, Ids = { "S-0" }, New = new() { file.NextId(p) }, Dy = 1200, Text = "kopjo" });
        Assert.Equal(new[] { "vk1", "vk2", "vk3", "vk4", "vk5", "vk6" }, file.Ops.SelectMany(o => o.New!).ToArray());
        var log = new List<string>();
        Assert.Equal(5, PlanEdit.ApplyAll(p, file, log));
        Assert.Equal(3700, E(p, "vk6").P1.Y);
        Pipeline.Detail(p, Urim.Default, log);
        var ch = Pipeline.Check(p, Urim.Default, log);
        Assert.NotEmpty(E(p, "vk1").Rebar); Assert.NotEmpty(E(p, "vk4").Rebar);
        Assert.Contains(ch, c => c.Ids.Contains("vk1") && c.HasRebar);
        Assert.NotEmpty(Pipeline.PlanSheets(p, Urim.Default, log));
    }

    [Fact]
    public void Lista_ruhet_rihapet_dhe_zbatohet_njësoj()
    {
        var p = Small(); var f = new PlanFile();
        f.Ops.Add(new PlanOp { Kind = PlanKinds.Move, Ids = { "C10-0", "C10-1" }, Dx = 200, Level = "KATI 1", Text = "K → +20 cm" });
        f.Ops.Add(new PlanOp { Kind = PlanKinds.Slab, Ids = { "SL0-0" }, Type = "TRAVETA 30", B = 300, Joist = new JoistSpec { Rib = 125, Block = 500 } });
        f.Ops.Add(new PlanOp { Kind = PlanKinds.Move, Ids = { "nuk ekziston" }, Dx = 1, Text = "i vjetër" });
        var dir = Directory.CreateTempSubdirectory(); var path = Path.Combine(dir.FullName, PlanFile.FileName);
        f.Save(path);
        var g = PlanFile.Load(path); var q = Small(); var log = new List<string>();
        Assert.Equal(2, PlanEdit.ApplyAll(q, g, log)); Assert.Contains(log, l => l.Contains("i vjetër"));
        PlanEdit.ApplyAll(p, f);
        Assert.Equal(E(p, "A1-0").P2, E(q, "A1-0").P2); Assert.Equal(125, E(q, "SL0-0").Joist!.Rib);
        new PlanFile().Save(path); Assert.False(File.Exists(path));
        dir.Delete(true);
    }

    [Fact]
    public void Nëntë_pikat_ngjitjet_dhe_orto()
    {
        var p = Small(); var lv = PlanLevel.Of(p, p.Levels[1]);
        var c = lv.Get("C10-1")!; var g = c.Grips();
        Assert.Equal(new P2(4800, -200), g[0]); Assert.Equal(new P2(5000, 0), g[4]); Assert.Equal(new P2(5200, 200), g[8]);
        var snap = new PlanSnap(p, lv);
        Assert.Equal(SnapMode.End, snap.Find(new P2(4790, -190), 60, SnapMode.All)!.Mode);
        Assert.Equal(new P2(5000, 0), snap.Find(new P2(5020, 15), 60, SnapMode.All)!.At);
        Assert.Equal(SnapMode.Center, snap.Find(new P2(5020, 15), 60, SnapMode.Center)!.Mode);
        Assert.Null(snap.Find(new P2(2500, 1500), 60, SnapMode.All));
        var perp = snap.Find(new P2(3000, 5140), 80, SnapMode.Perp, new P2(3000, 1000))!;
        Assert.Equal((SnapMode.Perp, 3000.0), (perp.Mode, perp.At.X));
        Assert.Equal(new P2(1000, 0), PlanSnap.Constrain(default, new P2(1000, 300), true));
        Assert.Equal(new P2(0, 700), PlanSnap.Constrain(default, new P2(100, 700), true));
        var pol = PlanSnap.Constrain(default, new P2(1000, 990), false, 45); Assert.Equal(pol.X, pol.Y, 6);
        Assert.Equal(new P2(250, 0), PlanSnap.Step(default, new P2(262, 0), 50));
        Assert.Equal(new P2(200, 0), PlanSnap.Typed("20", new P2(5, 0))); Assert.Equal(new P2(0, -125), PlanSnap.Typed("12,5", new P2(0, -3)));
        Assert.Equal(new P2(200, -150), PlanSnap.Typed("@20;-15", default)); Assert.Null(PlanSnap.Typed("abc", default));
        Assert.Equal(100, PlanSnap.Typed("20<60", default)!.Value.X, 6);
    }

    [Fact]
    public void Zgjedhja_nën_kursor_dhe_i_njëjti_element_në_katin_tjetër()
    {
        var p = Small(); var l1 = p.Levels[1]; var l2 = p.Levels[2]; var lv = PlanLevel.Of(p, l1);
        Assert.Equal(new[] { "C10-1", "A1-0" }, lv.At(new P2(4950, 0)).Select(e => e.Id).Take(2).ToArray());
        Assert.Equal("SL0-0", lv.At(new P2(2500, 2500))[0].Id);
        Assert.Equal("X2-1", PlanLevel.Twin(p, E(p, "X2-0"), l1, l2)!.Id);
        Assert.Equal("SL1-1", PlanLevel.Twin(p, E(p, "SL1-0"), l1, l2)!.Id);
        var top = PlanLevel.Of(p, l2);
        Assert.All(top.Els.Where(e => e.Cat == Cat.Column), e => Assert.True(e.Below));
        Assert.Equal(6, top.Els.Count(e => e.Cat == Cat.Column));
        Assert.Contains(lv.InWindow(new Box(4700, -400, 5300, 400), false), e => e.Id == "C10-1");
        Assert.DoesNotContain(lv.InWindow(new Box(4700, -400, 5300, 400), false), e => e.Id == "A1-0");
        Assert.Contains(lv.InWindow(new Box(4700, -400, 5300, 400), true), e => e.Id == "A1-0");
    }

    /// <summary>Demoja e planeve: çdo element i çdo kati mund të lëvizë 10 cm dhe të kthehet pa prishur konturet.</summary>
    [Fact]
    public void Çdo_element_i_demos_lëviz_dhe_kthehet_te_vendi()
    {
        var p = Demo.Plans(); int n = 0;
        foreach (var l in p.Levels)
            foreach (var e in PlanLevel.Of(p, l).Els)
            {
                var q = PlanEdit.GeoClone(p);
                var ids = PlanLevel.Stack(q, q.Elements.First(x => x.Id == e.Id)).Select(x => x.Id).ToList();
                var r1 = PlanEdit.Apply(q, new PlanOp { Kind = PlanKinds.Move, Ids = ids, Dx = 100, Dy = 50 });
                Assert.True(r1.Ok, e.Id + r1.Error);
                Assert.DoesNotContain(r1.Effects, x => x.What.Contains("do prishej"));
                foreach (var s in q.Elements.Where(s => s.Outline.Count >= 3)) Assert.False(PlanEdit.SelfCuts(s.Outline.Select(v => v.XY).ToList()), $"{e.Id} → {s.Id}");
                n++;
            }
        Assert.True(n > 150, n.ToString());
    }
}
