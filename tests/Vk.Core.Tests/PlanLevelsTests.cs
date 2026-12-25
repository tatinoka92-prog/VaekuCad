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
        Assert.Equal((-3000.0, 0.0), (E(p, "C00-0").P1.Z, E(p, "C00-0").P2.Z)); Assert.Equal((0.0, 3000.0), (E(p, "C00-0@b1").P1.Z, E(p, "C00-0@b1").P2.Z));      // përsëritet kati nën model, jo ai mbi të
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

    // ------------------------------------------------------------------------------------------------ tabela

    static LevelTable T(VkProject p) => LevelTable.Of(p);
    static string Show(LevelTable t) => string.Join(" ", t.Rows.Select(r => $"{r.Name}:{r.Elev / 1000:0.0#}"));
    static VkProject Lv(params (string N, double Z)[] l) => new() { Levels = l.Select(x => new Level { Name = x.N, Elev = x.Z }).ToList() };

    [Fact]
    public void Tabela_lartësia_ngre_katet_mbi_tokë_dhe_ul_nëntokat()
    {
        var t = T(Lv(("KATI -2", -6000), ("KATI -1", -3000), ("PERDHE", 0), ("KATI 1", 3000), ("TARRACA", 6000)));
        Assert.Equal((2, 2), (t.Above, t.Below)); Assert.Equal("PERDHE", t.Ground!.Name); Assert.Null(t.ToOp());
        t.SetHeight(t.Rows[2], 4200); Assert.Equal("KATI -2:-6.0 KATI -1:-3.0 PERDHE:0.0 KATI 1:4.2 TARRACA:7.2", Show(t));
        t.SetHeight(t.Rows[1], 3500); Assert.Equal("KATI -2:-6.5 KATI -1:-3.5 PERDHE:0.0 KATI 1:4.2 TARRACA:7.2", Show(t));
        t.SetHeight(t.Rows[4], 9999); Assert.Equal(7200, t.Rows[4].Elev);            // i fundit nuk ka lartësi
        Assert.Equal("Katet: KATI -1 ÷ PERDHE: 3.00 → 3.50 m · PERDHE ÷ KATI 1: 3.00 → 4.20 m", t.Text());
        Assert.Equal(new[] { "KATI -2", "KATI -1", "KATI 1", "TARRACA" }, t.Edits().Select(e => e.Key));
    }

    [Fact]
    public void Tabela_numri_i_kateve_mban_tarracën_sipër_dhe_themelin_poshtë()
    {
        var p = Lv(("KATI -1", -3000), ("PERDHE", 0), ("KATI 1", 3500), ("TARRACA", 6500)); var t = T(p);
        t.SetCount(4, 2); t.AutoName();
        Assert.Equal("KATI -2:-6.0 KATI -1:-3.0 PERDHE:0.0 KATI 1:3.5 KATI 2:6.5 KATI 3:9.5 TARRACA:12.5", Show(t)); Assert.Null(t.Error);
        Assert.Equal("KATI -1", t.Rows[0].Key); Assert.Equal("TARRACA", t.Rows[^1].Key); Assert.All(t.Rows.Where(r => r.New && r.Elev > 0), r => Assert.Equal("KATI 1", r.Like));
        Assert.Equal("PERDHE", t.Rows[1].Like);                                       // nëntoka e re: soleta e përdhesës, muret e nëntokës
        t.SetCount(1, 0); Assert.Equal("PERDHE:0.0 TARRACA:3.5", Show(t));
        t.SetCount(0, 0); Assert.Equal("PERDHE:0.0", Show(t)); Assert.Equal("KATI -1", t.Rows[0].Key);      // niveli i themelit mbetet
        Assert.NotNull(t.Remove(t.Rows[0]));
        t = T(p); t.SetCount(12, 3, 3200); t.AutoName(under: "NËNTOKA"); Assert.Equal((12, 3), (t.Above, t.Below)); Assert.Equal("NËNTOKA -3", t.Rows[0].Name); Assert.Equal("KATI 11", t.Rows[^2].Name); Assert.Null(t.Error);
    }

    [Fact]
    public void Emrat_e_vetë_projektit_nuk_preken_kur_shtohen_kate()
    {
        var t = T(Lv(("KATI -2", -6000), ("KATI -1", -3000), ("PERDHE", 0), ("KATI I NDËRMJETËM 1", 2700), ("KATI 1", 5400), ("KATI 2", 8600), ("TARRACA", 11800))); Assert.Null(t.Pattern());
        t.SetCount(6, 3); Assert.Null(t.Error);
        Assert.Equal(new[] { "KATI -3", "KATI -2", "KATI -1", "PERDHE", "KATI I NDËRMJETËM 1", "KATI 1", "KATI 2", "KATI 3", "KATI 4", "TARRACA" }, t.Rows.Select(r => r.Name));
        Assert.Equal("KATI 5", t.AddAbove(t.Rows[5]).Name); t.AutoName(under: "NËNTOKA"); Assert.Equal("NËNTOKA", t.Pattern()); Assert.Equal("NËNTOKA -3", t.AddBelow(t.Rows[1]).Name); Assert.Equal("NËNTOKA -4", t.Rows[0].Name);
        Assert.Equal("KATI", T(Small()).Pattern());
    }

    [Fact]
    public void Shkalla_me_pushim_ndalet_te_kati_i_ri_dhe_ruan_ngjitjen()
    {
        // dy krahë dhe pushimi në mes të katit; kati i ri hyn mes KATI 1 dhe katit sipër tij
        var p = Small(); var lv = p.Levels.OrderBy(l => l.Elev).ToList(); var a = lv[^2]; var b = lv[^1]; double m = (a.Elev + b.Elev) / 2, h = b.Elev - a.Elev; int n = (int)Math.Round(h / 2 / 165);
        p.Elements.RemoveAll(e => e.Cat == Cat.Stair);
        Element Flight(string id, double y0, double y1, double z0, double z1) => new() { Id = id, Cat = Cat.Stair, Type = "Shkallë 18", B = 180, Steps = n, P1 = new P3(1000, y0, z0), P2 = new P3(1000, y1, z1), Outline = new() { new(1000, y0, z0), new(2000, y0, z0), new(2000, y1, z0), new(1000, y1, z0) } };
        p.Elements.Add(Flight("F1", 1000, 4000, a.Elev, m)); p.Elements.Add(Flight("F2", 4000, 1000, m, b.Elev));
        p.Elements.Add(new Element { Id = "PU", Cat = Cat.Slab, Type = "S18", B = 180, Outline = new() { new(1000, 4000, m), new(3200, 4000, m), new(3200, 5200, m), new(1000, 5200, m) } });
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default); var t = s.Levels(); t.AddAbove(t.Rows[^2], h); var (q, res) = s.Try(new[] { t.ToOp()! }); Assert.True(res.Ok, res.Error);
        double Rise(Element e) => Math.Abs(e.P2.Z - e.P1.Z) / e.Steps; var f = q.Elements.Where(e => e.Cat == Cat.Stair).OrderBy(e => Math.Min(e.P1.Z, e.P2.Z)).ToList();
        Assert.Equal(4, f.Count); Assert.All(f, e => Assert.Equal(h / 2 / n, Rise(e), 1)); Assert.Equal(new[] { a.Elev, m, a.Elev + h, m + h }, f.Select(e => Math.Min(e.P1.Z, e.P2.Z)));
        Assert.Equal(new[] { m, m + h }, q.Elements.Where(e => e.Id.StartsWith("PU")).Select(e => e.Outline[0].Z).OrderBy(z => z));
        Assert.DoesNotContain(res.Effects, e => e.What.Contains("ngjitja"));
        // fshirja e katit merr me vete edhe pushimin
        var d = s.Levels(); Assert.Null(d.Remove(d.Rows[^2])); var (r, ok) = s.Try(new[] { d.ToOp()! }); Assert.True(ok.Ok, ok.Error); Assert.DoesNotContain(r.Elements, e => e.Id.StartsWith("PU"));
    }

    [Fact]
    public void Tabela_kat_i_ri_dhe_fshirja()
    {
        var p = Lv(("PERDHE", 0), ("KATI 1", 3000), ("KATI 2", 6000)); var t = T(p);
        var n = t.AddAbove(t.Rows[1], 3300, "MEZANIN"); Assert.Equal("PERDHE:0.0 KATI 1:3.0 MEZANIN:6.0 KATI 2:9.3", Show(t).Replace(",", ".")); Assert.Equal("KATI 1", n.Like);
        Assert.Null(t.Remove(n)); Assert.Equal("PERDHE:0.0 KATI 1:3.0 KATI 2:6.0", Show(t)); Assert.Null(t.ToOp());
        t.AddAbove(t.Rows[^1]); Assert.Equal(9000, t.Rows[^1].Elev);
        t.Remove(t.Rows[1], close: false); Assert.Equal(6000, t.Rows[1].Elev);
        t.Rows[1].Name = "PERDHE"; Assert.Contains("njëjtin emër", t.Error);
    }

    [Fact]
    public void Kullat_kanë_numërimin_e_tyre_mbi_nëntokën_e_përbashkët()
    {
        var p = Lv(("KATI -1", -3000), ("PERDHE", 0)); foreach (var (t0, h) in new[] { ("KULLA A", 3000.0), ("KULLA B", 3300.0) }) for (int i = 1; i <= 2; i++) p.Levels.Add(new Level { Name = $"{t0} {i}", Elev = i * h, Tower = t0 });
        var t = T(p); var a1 = t.Rows.First(r => r.Tower == "KULLA A"); Assert.Equal(3000, t.Height(a1));
        t.SetHeight(a1, 4000); Assert.Equal(7000, t.Rows.Last(r => r.Tower == "KULLA A").Elev); Assert.Equal(6600, t.Rows.Last(r => r.Tower == "KULLA B").Elev);
        t.AutoName(); Assert.Contains(t.Rows, r => r.Name == "KULLA B · KATI 2"); Assert.Equal("PERDHE", t.Ground!.Name); Assert.Null(t.Error);
        t.SetCount(3, 1, tower: "KULLA B"); Assert.Equal(3, t.Rows.Count(r => r.Tower == "KULLA B")); Assert.Equal(2, t.Rows.Count(r => r.Tower == "KULLA A"));
    }

    // ------------------------------------------------------------------------------------------------ sesioni

    static PlanSession S(VkProject? p = null, ManualFile? m = null, PlanNotes? n = null) => new(p ?? Small(), new PlanFile(), n, Urim.Default, m);

    [Fact]
    public void Numri_i_kateve_shtohet_te_modeli_me_kolona_pa_vrima()
    {
        var s = S(); var ed = new PlanEditor(s, s.Live.Levels[1]); var t = s.Levels(); t.SetCount(6, 2, 3200); t.AutoName();
        Assert.True(ed.SetLevels(t), ed.Message); Assert.Equal(9, s.Live.Levels.Count);
        foreach (var c in s.Live.Of(Cat.Column).GroupBy(e => (e.P1.X, e.P1.Y)))
        {
            var z = c.OrderBy(e => e.P1.Z).ToList(); Assert.Equal(8, z.Count); Assert.Equal((-6400.0, 18600.0), (z[0].P1.Z, z[^1].P2.Z));
            for (int i = 1; i < z.Count; i++) Assert.Equal(z[i - 1].P2.Z, z[i].P1.Z);
        }
        Assert.Equal(8, s.Live.Of(Cat.Slab).Count()); Assert.Equal(8, s.Live.Of(Cat.Wall).Count()); Assert.Equal(s.Live.Elements.Count, s.Live.Elements.Select(e => e.Id).Distinct().Count());
        Assert.Equal("KATI 1", ed.Level.Name); Assert.NotNull(ed.Floor); Assert.NotEmpty(ed.Lv.Els);
        Assert.True(s.Undo()); ed.Refresh(); Assert.Equal(4, s.Live.Levels.Count); Assert.Contains(ed.Level, s.Live.Levels);
        // skedari i ruajtur jep të njëjtin model
        Assert.True(s.Redo()); var back = PlanFile.Load(Save(s.File)); var q = PlanSession.Geometry(Small(), back, new());
        Assert.Equal(s.Live.Elements.Select(e => (e.Id, e.P1, e.P2)).OrderBy(x => x.Id), q.Elements.Select(e => (e.Id, e.P1, e.P2)).OrderBy(x => x.Id));
    }
    static string Save(PlanFile f) { var path = Path.Combine(Path.GetTempPath(), $"vk_katet_{Guid.NewGuid():N}.json"); f.Save(path); return path; }

    [Fact]
    public void Emri_i_ri_mban_hekurin_me_dorë_dhe_etiketat()
    {
        var m = new ManualFile(); m.Columns.Add(new ManualSpec { Target = "A/1", Level = "KATI 1", Long = "12Ø20" }); m.Columns.Add(new ManualSpec { Target = "*", Level = "*", Stirrups = "Ø8/10" });
        var n = new PlanNotes(); n.Items["kuota-mur|KATI 1|M1|v"] = new NoteEdit { Dx = 3 }; n.Items["rombi|KATI 1@12,30"] = new NoteEdit { Dx = 4 }; n.Items["rombi|S-0"] = new NoteEdit { Dx = 5 }; n.Items["titulli|KATI 1"] = new NoteEdit { Dy = 2 };
        var s = S(m: m, n: n); var t = s.Levels(); t.Rows[1].Name = "KATI 2"; t.Rows[2].Name = "KATI 1";      // emrat ndërrohen mes tyre
        Assert.True(s.Do(t.ToOp()!).Ok); var mm = s.ManualFor(s.File);
        Assert.Equal(new[] { "KATI 2", "*" }, mm.Columns.Select(c => c.Level)); Assert.Equal("KATI 1", m.Columns[0].Level);
        Assert.Equal(new[] { "kuota-mur|KATI 2|M1|v", "rombi|KATI 2@12,30", "rombi|S-0", "titulli|KATI 2" }, s.Notes.Items.Keys.OrderBy(k => k));
        // pas ruajtjes sesioni merr hekurin me emrat e rinj; zbrapsja kthen të vjetrit
        s.Saved(); s.Use(Urim.Default, mm); Assert.Same(mm, s.ManualFor(s.File));
        Assert.True(s.Undo()); Assert.Equal("KATI 1", s.ManualFor(s.File).Columns[0].Level); Assert.Contains("titulli|KATI 1", s.Notes.Items.Keys);
        Assert.True(s.Redo()); Assert.Equal(1, s.Remove(0)); Assert.Contains("kuota-mur|KATI 1|M1|v", s.Notes.Items.Keys); Assert.Equal("KATI 1", s.Live.Levels[1].Name);
    }

    [Fact]
    public void Heqja_e_katit_të_ri_heq_edhe_ndryshimet_mbi_të()
    {
        var s = S(); var t = s.Levels(); var n = t.AddAbove(t.Rows[1]); Assert.True(s.Do(t.ToOp()!).Ok); string id = $"C00-1@{n.Key}";
        Assert.True(s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = { id, "C00-0" }, B = 500, H = 500, Text = "50x50" }).Ok); Assert.Equal(500, E(s.Live, id).B);
        t = s.Levels(); t.Rows.First(r => r.Key == n.Key).Name = "MEZANIN"; Assert.True(s.Do(t.ToOp()!).Ok);
        t = s.Levels(); var n2 = t.AddAbove(t.Rows.First(r => r.Key == n.Key)); Assert.NotEqual(n.Key, n2.Key); Assert.Equal(n.Key, n2.Like); Assert.True(s.Do(t.ToOp()!).Ok);
        Assert.Contains(s.Live.Elements, e => e.Id == $"{id}@{n2.Key}");
        Assert.Equal(2, s.Remove(0)); Assert.Equal(500, E(s.Live, "C00-0").B); Assert.DoesNotContain(s.Live.Elements, e => e.Id.Contains("@" + n.Key)); Assert.DoesNotContain(s.Log, l => l.Contains("nuk"));
    }

    [Fact]
    public void Kati_bosh_hapet_me_akset_dhe_vizatohet_mbi_të()
    {
        var s = S(); var t = s.Levels(); t.AddAbove(t.Rows[^1], 3000, "KATI 4", empty: true); var ed = new PlanEditor(s, s.Live.Levels[1]) { ColB = 400, ColH = 400 };
        Assert.True(ed.SetLevels(t), ed.Message); var l = s.Live.Levels[^1]; ed.Open(l); Assert.NotNull(ed.Floor);
        var d = PlanSheet.View(s.Live, ed.Floor!, 100, s.Rules); Assert.Contains(d.Items, i => i is Line or PLine);
        Assert.True(ed.Add(PlanTool.Beam, new[] { new P2(0, 0), new P2(5000, 0) }), ed.Message); Assert.Contains(s.Live.Of(Cat.Beam), b => Math.Abs(b.P1.Z - 12000) < 1);
    }

    [Fact]
    public void Hapat_e_kateve_nga_Claude()
    {
        static System.Text.Json.Nodes.JsonArray J(string x) => (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(x)!;
        var s = S(); var (ok, text) = PlanScript.Run(s, J("""[{"do":"levels","above":5,"below":1,"h":320},{"do":"level_set","name":"PERDHE","h":420,"rename":"DYQANE"},{"do":"level_delete","name":"KATI 2"}]"""), null);
        Assert.True(ok, text); Assert.Equal("KATI -1, DYQANE, KATI 1, KATI 3, KATI 4, KATI 5", string.Join(", ", s.Live.Levels.Select(l => l.Name))); Assert.Equal(4200, s.Live.Levels[2].Elev); Assert.Equal(-3200, s.Live.Levels[0].Elev);
        Assert.Contains("DYQANE", PlanScript.List(s, null).Text); Assert.Contains("h=420", PlanScript.List(s, null).Text);
        (ok, text) = PlanScript.Run(s, J("""[{"do":"level_add","above":"KATI 5"},{"do":"level_set","name":"KATI 1","rename":"KATI 3"}]"""), null); Assert.False(ok); Assert.Contains("njëjtin emër", text); Assert.Equal(6, s.Live.Levels.Count);
        (ok, text) = PlanScript.Run(s, J("""[{"do":"level_delete","name":"KATI 99"}]"""), null); Assert.False(ok); Assert.Contains("nuk u gjet", text);
    }
}
