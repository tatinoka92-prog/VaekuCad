using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kopja në kate me lartësinë e secilit dhe lartësia e kolonave e mureve (poshtë dhe lart).</summary>
public class PlanFloorsTests
{
    static readonly double[] Z = { 0, 3000, 6400, 9400, 12200 };
    static readonly string[] N = { "PERDHE", "KATI 1", "KATI 2", "KATI 3", "TARRACA" };

    /// <summary>Pesë kate me lartësi të ndryshme; vetëm përdhesa ka strukturë: 3 × 2 kolona, një mur me derë, trarët dhe soleta te KATI 1.</summary>
    static VkProject Bare()
    {
        var p = new VkProject { Source = "provë", Info = new ProjectInfo { Name = "PROVË", Concrete = "C30/37" } };
        for (int i = 0; i < 5; i++) p.Levels.Add(new Level { Name = N[i], Elev = Z[i] });
        for (int i = 0; i < 3; i++) p.Grids.Add(new Grid { Name = $"{i + 1}", A = new P2(i * 5000, -2000), B = new P2(i * 5000, 7000) });
        for (int j = 0; j < 2; j++) p.Grids.Add(new Grid { Name = "AB"[j].ToString(), A = new P2(-2000, j * 5000), B = new P2(12000, j * 5000) });
        for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++)
            p.Elements.Add(new Element { Id = $"C{i}{j}", Cat = Cat.Column, B = 400, H = 400, Type = "K 40x40", P1 = new P3(i * 5000, j * 5000, 0), P2 = new P3(i * 5000, j * 5000, 3000) });
        for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
            p.Elements.Add(new Element { Id = $"B{i}{j}", Cat = Cat.Beam, B = 300, H = 500, Type = "T 30x50", P1 = new P3(i * 5000, j * 5000, 3000), P2 = new P3(i * 5000 + 5000, j * 5000, 3000) });
        p.Elements.Add(new Element { Id = "W1", Cat = Cat.Wall, B = 250, H = 2850, Type = "MUR 25", P1 = new P3(5000, 1000, 0), P2 = new P3(5000, 4000, 0), Openings = { new Opening { Offset = 1000, Width = 900, Head = 2100 } } });
        p.Elements.Add(new Element { Id = "S1", Cat = Cat.Slab, B = 200, Type = "Soletë 20", Outline = new() { new P3(-200, -200, 3000), new P3(10200, -200, 3000), new P3(10200, 5200, 3000), new P3(-200, 5200, 3000) } });
        return p;
    }
    static PlanEditor Open(int level = 0) { var s = new PlanSession(Bare(), new PlanFile(), null, Urim.Default); return new PlanEditor(s, s.Live.Levels[level]) { SnapOn = false, TrackOn = false }; }
    static Level L(PlanEditor e, string n) => e.S.Live.Levels.First(l => l.Name == n);

    [Fact]
    public void Kolona_dhe_muri_marrin_lartësinë_e_katit_ku_shkojnë()
    {
        var e = Open(); e.Select(new[] { "C00", "W1" });
        var t = e.CopyTargets(); Assert.Equal(new[] { "PERDHE", "KATI 1", "KATI 2", "KATI 3" }, t.Select(x => x.L.Name)); Assert.Equal(new[] { 3000.0, 3400, 3000, 2800 }, t.Select(x => x.H)); Assert.True(t[0].Here);
        Assert.True(e.CopyTo(new[] { L(e, "KATI 1"), L(e, "KATI 2"), L(e, "KATI 3") }));
        var c = e.S.Live.Of(Cat.Column).Where(x => x.P1.XY.Len < 1).OrderBy(x => x.P1.Z).ToList();
        Assert.Equal(Z[..4], c.Select(x => x.P1.Z)); Assert.Equal(Z[1..], c.Select(x => x.P2.Z));
        // muri mbaron 15 cm nën katin: e njëjta zbritje te çdo kat, dera në të njëjtin vend
        var w = e.S.Live.Of(Cat.Wall).OrderBy(x => x.P1.Z).ToList(); Assert.Equal(new[] { 2850.0, 3250, 2850, 2650 }, w.Select(x => x.H)); Assert.All(w, x => Assert.Equal(2100, x.Openings.Single().Head));
        Assert.Single(e.S.File.Ops); Assert.Contains(e.Last!.Effects, f => f.Name == "KATI 1" && f.Value == "3.00 → 3.40 m");
        // edhe një herë: vendi është i zënë
        e.Select(new[] { "C00" }); Assert.False(e.CopyTo(new[] { L(e, "KATI 2") })); Assert.Contains("ka tashmë kolonë", e.Message);
        // zëvendësimi: kolona e re me seksionin e ri
        e.All = false; e.Select(new[] { "C00" }); Assert.True(e.Resize(600, 600)); int n = e.S.Live.Of(Cat.Column).Count();
        e.Select(new[] { "C00" }); Assert.True(e.CopyTo(new[] { L(e, "KATI 2") }, over: true)); Assert.Equal(n, e.S.Live.Of(Cat.Column).Count());
        Assert.Equal(600, e.S.Live.Of(Cat.Column).Single(x => x.P1.XY.Len < 1 && x.P1.Z == 6400).B);
        while (e.S.CanUndo) e.Undo(); Assert.Equal(6, e.S.Live.Of(Cat.Column).Count());
        // mbi katin e fundit nuk ka lartësi
        e.Select(new[] { "C00" }); Assert.False(e.CopyTo(new[] { L(e, "TARRACA") })); Assert.Contains("nuk ka kat sipër", e.Message);
    }

    [Fact]
    public void Gjithë_kati_kopjohet_dhe_kalon()
    {
        var e = Open(); e.Select(e.Lv.Els.Select(x => x.Id)); Assert.True(e.CopyTo(new[] { L(e, "KATI 1"), L(e, "KATI 2"), L(e, "KATI 3") }));
        e.Open(L(e, "KATI 1")); e.Select(e.Lv.Els.Where(x => x.Cat is Cat.Beam or Cat.Slab).Select(x => x.Id)); Assert.Equal(5, e.Sel.Count);
        Assert.Equal(5, e.CopyTargets().Count);                             // trarët dhe soleta shkojnë edhe te tarraca
        Assert.True(e.CopyTo(new[] { L(e, "KATI 2"), L(e, "KATI 3"), L(e, "TARRACA") }));
        var p = e.S.Live; Assert.Equal(24, p.Of(Cat.Column).Count()); Assert.Equal(16, p.Of(Cat.Beam).Count()); Assert.Equal(Z[1..], p.Of(Cat.Slab).Select(s => s.Outline[0].Z).OrderBy(z => z));
        var r = PlanSession.Build(Bare(), e.S.File, Urim.Default, new ManualFile());
        Assert.DoesNotContain(r.Log, l => l.Contains("u kalua")); Assert.DoesNotContain(r.Checks, c => c.Cat is Cat.Column or Cat.Beam && c.Status != Status.Ok);
    }

    [Fact]
    public void Lartësia_e_re_ndjek_katin_sipër_dhe_tregon_traun_që_mbetet_pa_mbështetje()
    {
        var e = Open(); e.Select(new[] { "C00" }); Assert.True(e.CopyTo(new[] { L(e, "KATI 1") })); e.All = false;
        // vetëm përdhesa, maja −15 cm: kolona sipër nis 15 cm më poshtë
        e.Select(new[] { "C00" }); Assert.True(e.SetHeight(null, -150));
        var c = e.S.Live.Of(Cat.Column).Where(x => x.P1.XY.Len < 1).OrderBy(x => x.P1.Z).ToList(); Assert.Equal(2850, c[0].P2.Z); Assert.Equal(2850, c[1].P1.Z); Assert.Equal(6400, c[1].P2.Z);
        Assert.Contains(e.Last!.Effects, f => f.What == "ndjek, lartësia te KATI 1" && f.Value == "3.40 → 3.55 m");
        // e njëjta zbritje përsëri: asgjë nuk ndryshon (vlera është nga kati, jo shtesë)
        e.Select(new[] { "C00" }); Assert.False(e.SetHeight(null, -150)); Assert.True(e.SetHeight(null, 0));
        // gjithë kolona: fundi i poshtmes dhe maja e sipërmes
        e.All = true; e.Select(new[] { "C00" }); var h = e.Heights(e.Selected.First()); Assert.Equal(("PERDHE", "KATI 2"), (h.Low!.Name, h.High!.Name));
        Assert.True(e.SetHeight(-500, 300)); c = e.S.Live.Of(Cat.Column).Where(x => x.P1.XY.Len < 1).OrderBy(x => x.P1.Z).ToList(); Assert.Equal((-500.0, 3000.0, 6700.0), (c[0].P1.Z, c[0].P2.Z, c[1].P2.Z));
        // lartësia si vlerë; trau humb mbështetjen
        e.Select(new[] { "C10" }); Assert.True(e.SetHeight(null, null, 2000)); Assert.Contains(e.Last!.Effects, f => f.Impact == Impact.Bad && f.What.StartsWith("mbetet pa mbështetjen"));
        e.Select(new[] { "C20" }); Assert.False(e.SetHeight(null, null, 100)); Assert.Contains("do mbetej", e.Message);
    }

    [Fact]
    public void Muri_ulet_dhe_dera_mbetet_në_vend()
    {
        var e = Open(); e.Select(new[] { "W1" }); Assert.True(e.SetHeight(-300, 0));
        var w = e.S.Live.Elements.First(x => x.Id == "W1"); Assert.Equal((-300.0, 3300.0), (w.P1.Z, w.H)); Assert.Equal((300.0, 2400.0), (w.Openings[0].Sill, w.Openings[0].Head));
        Assert.Equal(0, Bare().Elements.First(x => x.Id == "W1").Openings[0].Sill);
        // parapeti 1 m: hapja nuk nxë
        e.Select(new[] { "W1" }); Assert.True(e.SetHeight(null, null, 1000)); Assert.Contains(e.Last!.Effects, f => f.Impact == Impact.Bad && f.What.Contains("hapja nuk nxë"));
        // kopja e murit që nuk arrin te kati sipër ruan lartësinë e vet
        e.Select(new[] { "W1" }); Assert.True(e.CopyTo(new[] { L(e, "KATI 1") })); Assert.Equal(1000, e.S.Live.Of(Cat.Wall).Single(x => x.P1.Z > 2000).H); Assert.Equal(2700, e.S.Live.Of(Cat.Wall).Single(x => x.P1.Z > 2000).P1.Z);
    }

    [Fact]
    public void Kolona_dhe_muri_i_ri_me_zbritje()
    {
        var e = Open(); e.All = false; e.NewOff0 = -200; e.NewOff1 = -150;
        Assert.True(e.Add(PlanTool.Column, new[] { new P2(2500, 2500) })); var c = e.S.Live.Elements[^1]; Assert.Equal((-200.0, 2850.0), (c.P1.Z, c.P2.Z)); Assert.Contains("PERDHE, h = 3.05 m", e.Message);
        Assert.True(e.Add(PlanTool.Wall, new[] { new P2(7500, 1000), new P2(7500, 3000) })); var w = e.S.Live.Elements[^1]; Assert.Equal((-200.0, 3050.0), (w.P1.Z, w.H));
    }

    [Fact]
    public void Hapat_për_Claude()
    {
        var s = new PlanSession(Bare(), new PlanFile(), null, Urim.Default);
        var (ok, t) = PlanScript.Run(s, JsonNode.Parse("""[{"do":"copy_to_levels","ids":["C00","C10"],"to":"above"},{"do":"height","ids":["C20"],"base":-50,"top":-15},{"do":"add_wall","x":750,"y":100,"x2":750,"y2":300,"b":20,"top":-15}]""")!.AsArray(), "PERDHE");
        Assert.True(ok, t); Assert.Equal(6 + 6, s.Live.Of(Cat.Column).Count()); var c = s.Live.Elements.First(x => x.Id == "C20"); Assert.Equal((-500.0, 2850.0), (c.P1.Z, c.P2.Z));
        (ok, t) = PlanScript.Run(s, JsonNode.Parse("""[{"do":"copy_to_levels","ids":["C01"],"to":["KATI 9"]}]""")!.AsArray(), "PERDHE"); Assert.False(ok); Assert.Contains("KATI 9", t);
    }
}
