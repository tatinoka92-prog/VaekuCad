using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Moduli "Katet": lartësitë, emrat, kate të reja dhe të fshira; elementet ndjekin katin e tyre.</summary>
public class PlanLevelsTests
{
    static P3 P(double x, double y, double z) => new(x, y, z);

    /// <summary>Tre kate me kolona, një mur me derë, trarë (njëri në −15 cm), soleta dhe një shkallë 18 ngjitje.</summary>
    static VkProject Small()
    {
        var p = new VkProject(); double[] lv = { 0, 3000, 6000, 9000 };
        for (int i = 0; i < lv.Length; i++) p.Levels.Add(new Level { Name = i == 0 ? "PERDHE" : $"KATI {i}", Elev = lv[i] });
        foreach (var x in new[] { 0.0, 5000 }) p.Grids.Add(new Grid { Name = x == 0 ? "1" : "2", A = new P2(x, -1000), B = new P2(x, 6000) });
        foreach (var y in new[] { 0.0, 5000 }) p.Grids.Add(new Grid { Name = y == 0 ? "A" : "B", A = new P2(-1000, y), B = new P2(6000, y) });
        for (int f = 0; f < 3; f++)
        {
            double z0 = lv[f], z = lv[f + 1];
            foreach (var x in new[] { 0, 5000 }) foreach (var y in new[] { 0, 5000 })
                p.Elements.Add(new Element { Id = $"C{x / 5000}{y / 5000}-{f}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = P(x, y, z0), P2 = P(x, y, z), BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name });
            var w = new Element { Id = $"W-{f}", Cat = Cat.Wall, Type = "M 25", B = 250, P1 = P(0, 2000, z0), P2 = P(0, 4000, z0), H = z - z0, BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name };
            w.Openings.Add(new Opening { Offset = 500, Sill = 0, Width = 900, Head = 2200 }); p.Elements.Add(w);
            void B(string id, double x0, double y0, double x1, double y1, double dz = 0) => p.Elements.Add(new Element { Id = $"{id}-{f}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = P(x0, y0, z + dz), P2 = P(x1, y1, z + dz) });
            B("A", 0, 0, 5000, 0); B("B", 0, 5000, 5000, 5000); B("X", 5000, 0, 5000, 5000, -150);
            p.Elements.Add(new Element { Id = $"S-{f}", Cat = Cat.Slab, Type = "Soletë 20", Mark = "S20", B = 200, Outline = new() { P(0, 0, z), P(5000, 0, z), P(5000, 5000, z), P(0, 5000, z) } });
            p.Elements.Add(new Element { Id = $"ST-{f}", Cat = Cat.Stair, Type = "Shkallë 18", B = 180, Steps = 18, P1 = P(1000, 1000, z0), P2 = P(1000, 4000, z), Outline = new() { P(1000, 1000, z0), P(2000, 1000, z0), P(2000, 4000, z), P(1000, 4000, z) } });
        }
        return p;
    }

    static Element E(VkProject p, string id) => p.Elements.Single(e => e.Id == id);
    static PlanResult Do(VkProject p, params LevelEdit[] l) => PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Levels, Levels = l.ToList(), Text = "katet" });

    [Fact]
    public void Lartësia_e_re_zgjat_kolonat_dhe_murin_dhe_ngre_katet_sipër()
    {
        var p = Small();
        var r = Do(p, new LevelEdit { Key = "KATI 1", Elev = 4000 }, new LevelEdit { Key = "KATI 2", Elev = 7000 }, new LevelEdit { Key = "KATI 3", Elev = 10000 });
        Assert.True(r.Ok, r.Error);
        Assert.Equal((0.0, 4000.0), (E(p, "C00-0").P1.Z, E(p, "C00-0").P2.Z)); Assert.Equal((4000.0, 7000.0), (E(p, "C00-1").P1.Z, E(p, "C00-1").P2.Z));
        Assert.Equal((0.0, 4000.0), (E(p, "W-0").P1.Z, E(p, "W-0").H)); Assert.Equal((4000.0, 3000.0), (E(p, "W-1").P1.Z, E(p, "W-1").H));
        Assert.Equal(3850, E(p, "X-0").P1.Z);                    // trau në −15 cm mbetet −15 cm nga kati i vet
        Assert.All(E(p, "S-2").Outline, q => Assert.Equal(10000, q.Z));
        Assert.Equal((0.0, 4000.0), (E(p, "ST-0").P1.Z, E(p, "ST-0").P2.Z));
        Assert.Contains(r.Effects, x => x.What == "lartësia" && x.Name == "PERDHE" && x.Value == "3.00 → 4.00 m");
        Assert.Contains(r.Effects, x => x.What == "ngjitja e shkallareve" && x.Value == "16.7 → 22.2 cm" && x.Impact == Impact.Bad);
        Assert.DoesNotContain(r.Effects, x => x.Name == "KATI 1" && x.What == "lartësia");
    }

    [Fact]
    public void Riemërtimi_ndjek_elementet_dhe_nuk_ndryshon_gjeometrinë()
    {
        var p = Small(); var r = Do(p, new LevelEdit { Key = "KATI 1", Name = "MEZANIN" });
        Assert.True(r.Ok, r.Error); Assert.Empty(r.Changed);
        Assert.Equal("MEZANIN", E(p, "C00-0").TopLevel); Assert.Equal("MEZANIN", E(p, "C00-1").BaseLevel); Assert.Equal("KATI 1", p.Levels[1].Id);
        // ndryshimi tjetër e gjen katin me çelësin e vet, edhe pas emrit të ri
        r = Do(p, new LevelEdit { Key = "KATI 1", Elev = 3200 }); Assert.True(r.Ok, r.Error);
        Assert.Equal(("MEZANIN", 3200.0), (p.Levels[1].Name, p.Levels[1].Elev)); Assert.Equal(3200, E(p, "C00-0").P2.Z);
    }

    [Fact]
    public void Kati_i_ri_në_mes_merr_strukturën_dhe_kolonat_poshtë_ndalen_te_ai()
    {
        var p = Small(); int n0 = p.Elements.Count;
        var r = Do(p, new LevelEdit { Key = "i-ri", New = true, Name = "KATI 1B", Elev = 6200, Like = "KATI 1" }, new LevelEdit { Key = "KATI 2", Elev = 9400 }, new LevelEdit { Key = "KATI 3", Elev = 12400 });
        Assert.True(r.Ok, r.Error);
        Assert.Equal(new[] { "PERDHE", "KATI 1", "KATI 1B", "KATI 2", "KATI 3" }, p.Levels.Select(l => l.Name));
        Assert.Equal((3000.0, 6200.0), (E(p, "C00-1").P1.Z, E(p, "C00-1").P2.Z)); Assert.Equal("KATI 1B", E(p, "C00-1").TopLevel);
        Assert.Equal((6200.0, 9400.0), (E(p, "C00-1@i-ri").P1.Z, E(p, "C00-1@i-ri").P2.Z));      // kolona e re, me lartësinë e katit të ri
        Assert.Equal((6200.0, 3200.0), (E(p, "W-1@i-ri").P1.Z, E(p, "W-1@i-ri").H)); Assert.Single(E(p, "W-1@i-ri").Openings);
        Assert.Equal(6050, E(p, "X-0@i-ri").P1.Z); Assert.Equal(6200, E(p, "S-0@i-ri").Outline[0].Z);
        Assert.Equal((9400.0, 12400.0), (E(p, "C00-2").P1.Z, E(p, "C00-2").P2.Z));
        Assert.Equal(n0 + 4 + 1 + 3 + 1 + 1, p.Elements.Count);
        // asnjë kolonë nuk mbivendoset dhe asnjë vrimë në lartësi
        var z = p.Elements.Where(e => e.Id.StartsWith("C00")).OrderBy(e => e.P1.Z).Select(e => (e.P1.Z, e.P2.Z)).ToList();
        for (int i = 1; i < z.Count; i++) Assert.Equal(z[i - 1].Item2, z[i].Item1);
    }

    [Fact]
    public void Kati_i_ri_sipër_të_gjithëve_dhe_nën_të_gjithë()
    {
        var p = Small(); var r = Do(p, new LevelEdit { Key = "n4", New = true, Name = "KATI 4", Elev = 12200, Like = "KATI 3" }); Assert.True(r.Ok, r.Error);
        Assert.Equal((9000.0, 12200.0), (E(p, "C11-2@n4p").P1.Z, E(p, "C11-2@n4p").P2.Z)); Assert.Equal(12200, E(p, "S-2@n4").Outline[0].Z);
        Assert.Equal((9000.0, 12200.0), (E(p, "ST-2@n4p").P1.Z, E(p, "ST-2@n4p").P2.Z));
        // nëntokë e re: niveli i poshtëm zbret, kati i ri futet mbi të
        p = Small(); r = Do(p, new LevelEdit { Key = "PERDHE", Name = "KATI -1", Elev = -3000 }, new LevelEdit { Key = "b1", New = true, Name = "PERDHE", Elev = 0, Like = "KATI 1" }); Assert.True(r.Ok, r.Error);
        Assert.Equal((-3000.0, 0.0), (E(p, "C00-0").P1.Z, E(p, "C00-0").P2.Z)); Assert.Equal((0.0, 3000.0), (E(p, "C00-1@b1").P1.Z, E(p, "C00-1@b1").P2.Z));
        Assert.Equal((3000.0, 6000.0), (E(p, "C00-1").P1.Z, E(p, "C00-1").P2.Z)); Assert.Equal(0, E(p, "S-0@b1").Outline[0].Z);
    }

    [Fact]
    public void Kati_i_fshirë_merr_me_vete_strukturën_e_tij()
    {
        var p = Small(); var r = Do(p, new LevelEdit { Key = "KATI 1", Gone = true }, new LevelEdit { Key = "KATI 2", Elev = 3000 }, new LevelEdit { Key = "KATI 3", Elev = 6000 });
        Assert.True(r.Ok, r.Error); Assert.Equal(3, p.Levels.Count);
        Assert.DoesNotContain(p.Elements, e => e.Id is "S-0" or "A-0" or "X-0" or "C00-1" or "W-1");
        Assert.Equal((0.0, 3000.0), (E(p, "C00-0").P1.Z, E(p, "C00-0").P2.Z)); Assert.Equal((3000.0, 6000.0), (E(p, "C00-2").P1.Z, E(p, "C00-2").P2.Z));
        Assert.Equal("KATI 2", E(p, "C00-0").TopLevel);
        // vetëm fshirja, pa ulur katet: kolona poshtë zgjatet deri te kati tjetër
        p = Small(); r = Do(p, new LevelEdit { Key = "KATI 1", Gone = true }); Assert.True(r.Ok, r.Error);
        Assert.Equal((0.0, 6000.0), (E(p, "C00-0").P1.Z, E(p, "C00-0").P2.Z));
        // kati i fundit
        p = Small(); r = Do(p, new LevelEdit { Key = "KATI 3", Gone = true }); Assert.True(r.Ok, r.Error);
        Assert.DoesNotContain(p.Elements, e => e.Id.EndsWith("-2")); Assert.Equal(6000, p.Elements.Where(e => e.Cat == Cat.Column).Max(e => e.P2.Z));
    }

    [Fact]
    public void Katet_e_gabuara_refuzohen()
    {
        var p = Small();
        Assert.Contains("do kalonte mbi", Do(p, new LevelEdit { Key = "KATI 1", Elev = 6500 }).Error);
        Assert.Contains("më afër se", Do(p, new LevelEdit { Key = "KATI 1", Elev = 5950 }).Error);
        Assert.Contains("njëjtin emër", Do(p, new LevelEdit { Key = "KATI 1", Name = "kati 2" }).Error);
        Assert.Contains("nuk ka emër", Do(p, new LevelEdit { Key = "KATI 1", Name = " " }).Error);
        Assert.False(Do(p, new LevelEdit { Key = "NUK KA", Elev = 1 }).Ok);
        Assert.Equal(new[] { 0.0, 3000, 6000, 9000 }, p.Levels.Select(l => l.Elev));
    }

    [Theory]
    [InlineData("Plans")] [InlineData("Walls")] [InlineData("Wing")] [InlineData("Raft")]
    public void Kati_i_ri_te_shembujt_armohet_dhe_vizatohet(string demo)
    {
        var p = demo switch { "Plans" => Demo.Plans(), "Walls" => Demo.Walls(4), "Wing" => Demo.Wing(), _ => Demo.Raft(4) }; var r0 = Urim.Default;
        var lv = p.Levels.OrderBy(l => l.Elev).ToList(); int k = lv.Count - 2; double h = lv[k].Elev - lv[k - 1].Elev;
        var ed = new List<LevelEdit> { new() { Key = "ri", New = true, Name = "KATI I RI", Elev = lv[k].Elev + h, Like = lv[k].Id } };
        for (int i = k + 1; i < lv.Count; i++) ed.Add(new LevelEdit { Key = lv[i].Id, Elev = lv[i].Elev + h });
        var s = new PlanSession(p, new PlanFile(), null, r0); int before = s.Live.Elements.Count, fails = PlanSession.Build(p, new PlanFile(), r0, new ManualFile()).Checks.Count(c => c.Status == Status.Fail);
        var res = s.Do(new PlanOp { Kind = PlanKinds.Levels, Levels = ed, Text = "+ kat" }); Assert.True(res.Ok, res.Error);
        Assert.True(s.Live.Elements.Count > before); Assert.Contains(s.Floors(), f => f.Levels.Any(l => l.Name == "KATI I RI"));
        Assert.Equal(s.Live.Elements.Count, s.Live.Elements.Select(e => e.Id).Distinct().Count());
        var b = PlanSession.Build(p, s.File, r0, new ManualFile());
        // kati i ri nuk sjell lloje të reja gabimesh përveç atyre që kishte modeli
        Assert.DoesNotContain(b.Log, l => l.Contains("GABIM"));
        if (fails == 0) Assert.True(b.Checks.Count(c => c.Status == Status.Fail) <= 6, string.Join("\n", b.Checks.Where(c => c.Status == Status.Fail).Select(c => $"{c.Mark} {c.Level}: {string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Name + " " + l.Value + " " + l.Limit))}")));
        Assert.True(s.Undo()); Assert.Equal(before, s.Live.Elements.Count);
    }
}
