using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Hapjet e mureve te plani: vendosja, lëvizja përgjatë murit, përmasat, katet; matja dhe filtri i zgjedhjes.</summary>
public class WallOpeningTests
{
    const double Tol = 80;

    /// <summary>Tre kate, 3 × 3 kolona çdo 6 m, trarë dhe soleta; pa mure.</summary>
    static VkProject Bare(Action<VkProject>? more = null)
    {
        var p = new VkProject { Source = "provë", Info = new ProjectInfo { Name = "PROVË", Object = "PROVË", Concrete = "C30/37" } };
        double[] z = { 0, 3000, 6000, 9000 }; string[] n = { "PERDHE", "KATI 1", "KATI 2", "TARRACA" };
        for (int i = 0; i < 4; i++) p.Levels.Add(new Level { Name = n[i], Elev = z[i] });
        for (int i = 0; i < 3; i++) { p.Grids.Add(new Grid { Name = (i + 1).ToString(), A = new P2(i * 6000, -2000), B = new P2(i * 6000, 14000) }); p.Grids.Add(new Grid { Name = "ABC"[i].ToString(), A = new P2(-2000, i * 6000), B = new P2(14000, i * 6000) }); }
        for (int k = 0; k < 3; k++)
        {
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) p.Elements.Add(new Element { Id = $"C{k}{i}{j}", Cat = Cat.Column, B = 400, H = 400, Type = "K 40x40", P1 = new P3(i * 6000, j * 6000, z[k]), P2 = new P3(i * 6000, j * 6000, z[k + 1]) });
            for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++) p.Elements.Add(new Element { Id = $"T{k}{i}{j}", Cat = Cat.Beam, B = 300, H = 500, Type = "T 30x50", P1 = new P3(i * 6000, j * 6000, z[k + 1]), P2 = new P3((i + 1) * 6000, j * 6000, z[k + 1]) });
            p.Elements.Add(new Element { Id = $"S{k}", Cat = Cat.Slab, B = 200, Type = "Soletë 20", Outline = new() { new P3(-200, -200, z[k + 1]), new P3(12200, -200, z[k + 1]), new P3(12200, 12200, z[k + 1]), new P3(-200, 12200, z[k + 1]) } });
        }
        more?.Invoke(p); return p;
    }
    static PlanEditor Open(VkProject p, int level = 0, PlanFile? f = null)
    {
        var s = new PlanSession(p, f ?? new PlanFile(), null, Urim.Default);
        return new PlanEditor(s, s.Live.Levels[level]) { OpeningAsk = false };
    }
    /// <summary>Mur 4 m në mes të hapësirës, nga (1500, 3000) te (5500, 3000), nëpër tre kate.</summary>
    static PlanEditor WithWall(bool flip = false)
    {
        var e = Open(Bare()); P2 a = new(1500, 3000), b = new(5500, 3000); e.WallT = 250;
        Assert.True(e.Add(PlanTool.Wall, flip ? new[] { b, a } : new[] { a, b })); return e;
    }
    static List<Element> Walls(PlanEditor e) => e.S.Live.Of(Cat.Wall).OrderBy(w => w.P1.Z).ToList();
    static (double X0, double X1) Span(Element w, Opening o) { var a = PlanOpenings.At(w, o.Offset).X; var b = PlanOpenings.At(w, o.Offset + o.Width).X; return (Math.Min(a, b), Math.Max(a, b)); }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dera_vihet_me_klik_dhe_del_në_çdo_kat(bool flip)
    {
        var e = WithWall(flip); e.SetTool(PlanTool.Opening); e.NewOpening = new OpeningSpec { Width = 900, Head = 2100 };
        e.Move(new P2(2410, 3030), Tol);
        Assert.NotNull(e.NewAt); Assert.Equal(3, e.GhostDims.Count); Assert.NotEmpty(e.GhostPoly);
        // e shkruar: 40 cm nga skaji i afërt i murit
        foreach (var c in "40") Assert.True(e.Type(c)); Assert.True(e.Key("Enter"));
        Assert.True(e.Last!.Ok, e.Message); var w = Walls(e); Assert.Equal(3, w.Count);
        Assert.All(w, x => { var o = Assert.Single(x.Openings); Assert.Equal((1900.0, 2800.0), Span(x, o)); Assert.Equal(0, o.Sill); Assert.Equal(2100, o.Head); Assert.Equal("derë", o.Kind); });
        // plani e gjen hapjen nën maus në çdo kat
        for (int k = 0; k < 3; k++) Assert.NotNull(PlanLevel.Of(e.S.Live, e.S.Live.Levels[k]).OpeningAt(new P2(2300, 3000)));
        e.Undo(); Assert.All(Walls(e), x => Assert.Empty(x.Openings));
    }

    [Fact]
    public void Hapja_lëvizet_përgjatë_murit_ndryshohet_dhe_fshihet()
    {
        var e = WithWall(); var id = e.Lv.Els.First(x => x.Cat == Cat.Wall).Id;
        Assert.True(e.AddOpening(id, new P2(3000, 3000), new OpeningSpec { Width = 1000, Sill = 900, Head = 2100, Kind = "dritare" }));
        // klik brenda hapjes: zgjidhet hapja; klikimi i dytë merr murin
        e.Click(new P2(3100, 3000), 10); Assert.NotNull(e.SelOpening); Assert.Empty(e.Sel);
        e.Click(new P2(3200, 3000), 10); Assert.Null(e.SelOpening); Assert.Equal(id, Assert.Single(e.Sel));
        Assert.True(e.SelectOpening(new P2(3000, 3000))); Assert.Equal(900, e.SelOpening!.Value.Sill);
        // lëvizja me maus: vetëm përgjatë murit, me ngjitje te hapi 5 cm
        e.Start(PlanTool.Move); e.Move(new P2(3512, 3900), Tol); Assert.NotEmpty(e.GhostPoly); Assert.True(e.Preview!.Ok);
        e.Click(new P2(3512, 3900), Tol); Assert.All(Walls(e), w => Assert.Equal((3000.0, 4000.0), Span(w, w.Openings[0])));
        Assert.Equal(3500, e.SelOpening!.Value.At.X, 0.5);
        // shigjetat 1 cm; përmasat nga paneli
        e.Nudge(-1, 0, true); Assert.Equal(2900, Walls(e)[0].Openings[0].Offset + 1500, 0.5);
        Assert.True(e.SetOpening(new OpeningSpec { Width = 1200, Sill = 800, Head = 2200, Kind = "dritare" }));
        Assert.All(Walls(e), w => { var o = w.Openings[0]; Assert.Equal((1200.0, 800.0, 2200.0), (o.Width, o.Sill, o.Head)); Assert.Equal((2800.0, 4000.0), Span(w, o)); });
        // vetëm ky kat
        e.All = false; Assert.True(e.SetOpening(null, new P2(3800, 3000))); var ws = Walls(e);
        Assert.Equal((3200.0, 4400.0), Span(ws[0], ws[0].Openings[0])); Assert.Equal((2800.0, 4000.0), Span(ws[1], ws[1].Openings[0]));
        e.Delete(); ws = Walls(e); Assert.Empty(ws[0].Openings); Assert.Single(ws[1].Openings); Assert.Null(e.SelOpening);
        // lista e ndryshimeve zbatohet njësoj mbi burimin
        var p = Bare(); var log = new List<string>(); Assert.Equal(e.S.File.Ops.Count, PlanEdit.ApplyAll(p, e.S.File, log)); Assert.Equal((2800.0, 4000.0), Span(p.Of(Cat.Wall).OrderBy(w => w.P1.Z).ElementAt(1), p.Of(Cat.Wall).OrderBy(w => w.P1.Z).ElementAt(1).Openings[0]));
    }

    [Fact]
    public void Hapja_që_nuk_nxë_refuzohet_me_arsye()
    {
        var e = WithWall(); var id = e.Lv.Els.First(x => x.Cat == Cat.Wall).Id; int n = e.S.File.Ops.Count;
        bool Add(double x, double w, double sill, double head) => e.AddOpening(id, new P2(x, 3000), new OpeningSpec { Width = w, Sill = sill, Head = head });
        Assert.False(Add(1700, 900, 0, 2100)); Assert.Contains("jashtë murit", e.Message);
        Assert.False(Add(3500, 900, 0, 3200)); Assert.Contains("kalon mbi murin", e.Message);
        Assert.False(Add(3500, 4500, 0, 2100)); Assert.Contains("më e gjerë", e.Message);
        Assert.Equal(n, e.S.File.Ops.Count);
        Assert.True(Add(3000, 900, 0, 2100)); Assert.False(Add(3600, 900, 0, 2100)); Assert.Contains("tashmë një hapje", e.Message);
        // mbi derë nxë një dritare e vogël
        Assert.True(Add(3000, 600, 2300, 2700));
        // copa e ngushtë te skaji i lirë: paralajmërim; arkitra e ulët gjithashtu
        Assert.True(Add(4900, 900, 0, 2900)); Assert.Contains(e.Last!.Effects, f => f.What.Contains("punon si kolonë")); Assert.Contains(e.Last.Effects, f => f.What.Contains("arkitra"));
        // muri i shkurtuar nga skaji i parë: hapjet mbeten në vend
        var before = Walls(e).Select(w => w.Openings.Select(o => Span(w, o)).ToList()).ToList();
        e.Select(new[] { id }); Assert.True(e.By(new P2(500, 0), PlanTool.Stretch, 1)); var after = Walls(e).Select(w => w.Openings.Select(o => Span(w, o)).ToList()).ToList();
        for (int i = 0; i < 3; i++) for (int k = 0; k < before[i].Count; k++) { Assert.Equal(before[i][k].X0, after[i][k].X0, 0.5); Assert.Equal(before[i][k].X1, after[i][k].X1, 0.5); }
        // një kolonë në mur nuk pritet
        var f = Open(Bare()); f.WallT = 250; Assert.True(f.Add(PlanTool.Wall, new[] { new P2(0, 6000), new P2(12000, 6000) })); var id2 = f.Lv.Els.First(x => x.Cat == Cat.Wall).Id;
        Assert.False(f.AddOpening(id2, new P2(6300, 6000), new OpeningSpec())); Assert.Contains("kolonën", f.Message);
        Assert.True(f.AddOpening(id2, new P2(3000, 6000), new OpeningSpec()));
    }

    [Fact]
    public void Kafazi_vizatohet_me_katër_mure_dhe_derë()
    {
        // kafazi 2.00 × 2.20 m (faqet e jashtme), muret t = 25; dera 90×210 te muri përballë
        var e = Open(Bare()); e.WallT = 250; e.Loc = LineLoc.Mid; P2[] q = { new(2000, 2000), new(4000, 2000), new(4000, 4200), new(2000, 4200), new(2000, 2000) };
        for (int i = 1; i < q.Length; i++) Assert.True(e.Add(PlanTool.Wall, new[] { q[i - 1], q[i] }), e.Message);
        // muri i katërt e mbyll: soletat hapen brenda faqeve të mureve, përveç asaj mbi krye; një Ctrl+Z i kthen bashkë me murin
        var slabs = e.S.Live.Of(Cat.Slab).OrderBy(s => s.Outline[0].Z).ToList(); Assert.Equal(new[] { 1, 1, 0 }, slabs.Select(s => s.Holes.Count)); var hb = Geo.BoundsOf(slabs[0].Holes[0].Select(v => v.XY));
        Assert.Equal((2125.0, 2125.0, 3875.0, 4075.0), (hb.MinX, hb.MinY, hb.MaxX, hb.MaxY)); e.Undo(); Assert.Equal(9, Walls(e).Count); Assert.All(e.S.Live.Of(Cat.Slab), s => Assert.Empty(s.Holes)); e.Redo(); Assert.Equal(12, Walls(e).Count);
        var door = e.Lv.Els.First(x => x.Cat == Cat.Wall && Math.Abs(x.C.Y - 2000) < 1).Id;
        // largësitë maten nga faqet e mureve anash, jo nga boshti
        e.SetTool(PlanTool.Opening); e.Move(new P2(3010, 2000), Tol); Assert.Equal(new[] { "42.5", "42.5", "90" }, e.GhostDims.Select(d => d.Text)); e.Click(new P2(3010, 2000), Tol);
        Assert.True(e.Last!.Ok, e.Message); Assert.DoesNotContain(e.Last.Effects, f => f.Impact == Impact.Bad);
        Assert.False(e.AddOpening(e.Lv.Els.First(x => x.Cat == Cat.Wall && Math.Abs(x.C.X - 4000) < 1).Id, new P2(4000, 2500), new OpeningSpec())); Assert.Contains("bashkimin me murin", e.Message);
        // programi e njeh si kafaz ashensori: një grup muresh me emrin e vet, armuar dhe në rregull
        var p = e.S.Live; var r = Urim.Default; var res = Vk.Core.Analysis.Walls.Build(p, r); var a = Assert.Single(res.Assemblies); Assert.Equal(WallKind.Core, a.Kind); Assert.Equal(4, a.Stacks.Count);
        Pipeline.Detail(p, r, new()); var ck = Pipeline.Check(p, r, new()).Where(c => c.Cat == Cat.Wall).ToList(); Assert.NotEmpty(ck);
        Assert.True(ck.All(c => c.Status == Status.Ok), string.Join("\n", ck.Where(c => c.Status != Status.Ok).SelectMany(c => c.Lines.Where(l => !l.Ok).Select(l => $"{c.Mark} {c.Where}: {l.Full}")).Take(8)));
    }

    /// <summary>Projekti me dy kate nëntokë (−6.00, −3.00) nën përdhesën.</summary>
    static PlanEditor Deep(string level = "PERDHE")
    {
        var p = Bare(); foreach (var (n, z) in new[] { ("KATI -1", -3000.0), ("KATI -2", -6000.0) }) p.Levels.Insert(0, new Level { Name = n, Elev = z });
        foreach (var z in new[] { -6000.0, -3000.0 })
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) p.Elements.Add(new Element { Id = $"B{z:0}{i}{j}", Cat = Cat.Column, B = 400, H = 400, Type = "K 40x40", P1 = new P3(i * 6000, j * 6000, z), P2 = new P3(i * 6000, j * 6000, z + 3000) });
        return Open(p, p.Levels.FindIndex(l => l.Name == level));
    }

    [Fact]
    public void Muri_i_bazamentit_shkon_vetëm_në_katet_nën_tokë()
    {
        // vizatuar te plani i përdhesës, nga faqja e jashtme: dy kate nëntokë, tip MP, dheu jashtë
        var e = Deep(); e.Basement = true; e.Loc = LineLoc.Outer; Assert.Equal(300, e.WallT);
        P2[] q = { new(-200, -200), new(12200, -200), new(12200, 12200), new(-200, 12200), new(-200, -200) };
        for (int i = 1; i < q.Length; i++) Assert.True(e.Add(PlanTool.Wall, new[] { q[i - 1], q[i] }), e.Message);
        var w = Walls(e); Assert.Equal(8, w.Count); Assert.All(w, x => { Assert.Contains("BAZAMENTI", x.Type); Assert.Equal(3000, x.H); Assert.True(x.P1.Z < -2999); Assert.Equal(300, x.B); });
        var res = Vk.Core.Analysis.Walls.Build(e.S.Live, Urim.Default); Assert.All(res.Stacks, s => Assert.Equal(WallKind.Basement, s.Kind));
        // dheu është jashtë: ana e zgjedhur nuk sheh nga qendra e objektit
        Assert.All(res.Stacks, s => Assert.True((s.At((s.U0 + s.U1) / 2, s.Base.Off + s.EarthSide * 1000) - new P2(6000, 6000)).Len > 6500));
        // vetëm një kat; muri i zakonshëm e mban trashësinë e vet
        e = Deep("KATI -2"); e.Basement = true; e.All = false; Assert.True(e.Add(PlanTool.Wall, new[] { q[0], q[1] })); Assert.Equal(-6000, Assert.Single(Walls(e)).P1.Z);
        e.Basement = false; Assert.Equal(250, e.WallT);
        // pa nëntokë: thuhet pse nuk vihet
        e = Open(Bare()); e.Basement = true; Assert.False(e.Add(PlanTool.Wall, new[] { q[0], q[1] })); Assert.Contains("nën tokë", e.Message);
    }

    [Fact]
    public void Hapja_lart_nuk_prek_murin_e_gjatë_të_bazamentit()
    {
        var e = Deep(); e.Basement = true; Assert.True(e.Add(PlanTool.Wall, new[] { new P2(0, 0), new P2(12000, 0) })); e.Basement = false;
        Assert.True(e.Add(PlanTool.Wall, new[] { new P2(1500, 0), new P2(4000, 0) })); var up = e.S.Live.Of(Cat.Wall).Where(w => w.P1.Z > -1).ToList(); 
        Assert.Equal(3, up.Count); Assert.Equal(5, e.S.Live.Of(Cat.Wall).Count());      // nën tokë muri është tashmë aty: nuk vihet dy herë
        var id = e.Lv.Els.First(x => x.Cat == Cat.Wall && !x.Below).Id; Assert.True(e.AddOpening(id, new P2(2750, 0), new OpeningSpec()));
        Assert.All(up, w => Assert.Single(e.S.Live.Elements.First(x => x.Id == w.Id).Openings));
        Assert.All(e.S.Live.Of(Cat.Wall).Where(w => w.Type.Contains("BAZAMENTI")), w => Assert.Empty(w.Openings)); Assert.StartsWith("PERDHE", e.OpeningFloors(up[0]));
        // lëvizja e murit lart nuk e merr me vete atë të bazamentit
        e.Select(new[] { id }); Assert.True(e.By(new P2(500, 0), PlanTool.Move)); Assert.All(e.S.Live.Of(Cat.Wall).Where(w => w.Type.Contains("BAZAMENTI")), w => Assert.Equal(0, w.P1.X));
    }

    [Fact]
    public void Pusi_i_kafazit_nga_muret_dhe_vija_që_mbyllet()
    {
        // drejtimi i kundërt, mur ndarës brenda (dy ashensorë) dhe muri i lidhur merr katet e murit tjetër
        var e = Open(Bare()); e.WallT = 200; e.SetTool(PlanTool.Wall); e.SnapOn = e.TrackOn = e.Ortho = false;
        foreach (var q in new[] { new P2(2000, 2000), new P2(2000, 4200), new P2(5000, 4200), new P2(5000, 2000), new P2(2000, 2000) }) e.Click(q, 1);
        Assert.Empty(e.Points);        // vija u mbyll: klikimi tjetër nis një mur të ri
        Assert.Equal(12, Walls(e).Count); Assert.Equal(2, e.S.Live.Of(Cat.Slab).Sum(s => s.Holes.Count)); int n = e.S.File.Ops.Count;
        Assert.True(e.Add(PlanTool.Wall, new[] { new P2(3500, 2000), new P2(3500, 4200) })); Assert.Equal(n + 1, e.S.File.Ops.Count); Assert.Equal(2, e.S.Live.Of(Cat.Slab).Sum(s => s.Holes.Count));
        // perimetri i madh nuk është kafaz
        e = Open(Bare()); P2[] big = { new(-100, -100), new(12100, -100), new(12100, 12100), new(-100, 12100), new(-100, -100) }; for (int i = 1; i < 5; i++) Assert.True(e.Add(PlanTool.Wall, new[] { big[i - 1], big[i] })); Assert.All(e.S.Live.Of(Cat.Slab), s => Assert.Empty(s.Holes));
        // vetëm kati i parë: muri që lidhet me të merr të njëjtin kat edhe kur zgjidhet "të gjitha"
        e = Open(Bare()); e.All = false; Assert.True(e.Add(PlanTool.Wall, new[] { new P2(2000, 2000), new P2(4000, 2000) })); e.All = true; Assert.True(e.Add(PlanTool.Wall, new[] { new P2(4000, 2000), new P2(4000, 4000) })); Assert.Equal(2, Walls(e).Count);
    }

    [Fact]
    public void Matja_e_largësisë_dhe_sipërfaqes()
    {
        var e = Open(Bare()); e.SetTool(PlanTool.Measure); e.SnapOn = false; e.TrackOn = false;
        e.Click(new P2(0, 0), Tol); e.Click(new P2(4000, 0), Tol); e.Click(new P2(4000, 3000), Tol); Assert.True(e.Key("Enter"));
        Assert.Equal("7.00 m = 4.00 + 3.00", e.Measured!.Text); Assert.Empty(e.Points); Assert.Empty(e.S.File.Ops);
        // distanca e shkruar
        e.Click(new P2(0, 0), Tol); e.Move(new P2(1000, 0), Tol); foreach (var c in "250") e.Type(c); e.Key("Enter"); e.Key("Enter"); Assert.Equal("2.50 m", e.Measured!.Text);
        e.SetTool(PlanTool.Area); foreach (var q in new[] { new P2(0, 0), new P2(5000, 0), new P2(5000, 4000), new P2(0, 4000) }) e.Click(q, Tol);
        e.Click(new P2(20, 20), Tol); Assert.True(e.Measured!.Closed); Assert.Equal("20.00 m², perimetri 18.00 m", e.Measured.Text);
        e.Key("Escape"); Assert.Null(e.Measured); Assert.Equal(PlanTool.Area, e.Tool); e.Key("Escape"); Assert.Equal(PlanTool.Select, e.Tool);
    }

    [Fact]
    public void Filtri_ndan_zgjedhjen_sipas_elementit_dhe_përmasave()
    {
        var e = Open(Bare(p => { var c = p.Elements.First(x => x.Id == "C100"); c.B = 500; c.H = 600; }), 1); e.Select(e.Lv.Els.Where(x => !x.Below).Select(x => x.Id));
        var f = PlanFilter.Of(e.Selected); Assert.Equal(new[] { "40×40", "50×60", "30×50" }, f.Where(r => r.Cat is Cat.Column or Cat.Beam).Select(r => r.Size));
        Assert.Equal(8, f[0].Ids.Count); Assert.Equal(6, f.Single(r => r.Cat == Cat.Beam).Ids.Count); Assert.Contains("h = 20", f.Single(r => r.Cat == Cat.Slab).Size);
        e.Select(f[1].Ids); Assert.Equal("C100", Assert.Single(e.Sel));
    }

    [Fact]
    public void Hapat_për_Claude()
    {
        var e = WithWall(); var s = e.S; string id = e.Lv.Els.First(x => x.Cat == Cat.Wall).Id;
        JsonArray J(string t) => (JsonArray)JsonNode.Parse(t.Replace('\'', '"'))!;
        var (ok, text) = PlanScript.Run(s, J($"[{{'do':'add_opening','id':'{id}','from':50,'w':90,'h':210}},{{'do':'add_opening','id':'{id}','x':400,'y':300,'w':120,'h':120,'kind':'window'}},{{'do':'measure','points':[[0,0],[300,400]]}},{{'do':'edit_opening','x':400,'y':300,'dx':20,'dy':0,'sill':100}}]"), "PERDHE");
        Assert.True(ok, text); Assert.Contains("5.00 m", text); var w = Walls(e)[0]; Assert.Equal(2, w.Openings.Count);
        Assert.Equal((2000.0, 2900.0), Span(w, w.Openings[0])); Assert.Equal((3600.0, 4800.0), Span(w, w.Openings[1])); Assert.Equal((1000.0, 2200.0), (w.Openings[1].Sill, w.Openings[1].Head));
        Assert.Contains("hapje dritare 120x120", PlanScript.List(s, "PERDHE").Text);
        (ok, text) = PlanScript.Run(s, J("[{'do':'delete_opening','x':245,'y':300},{'do':'delete_opening','x':0,'y':0}]"), "PERDHE");
        Assert.False(ok); Assert.Contains("nuk ka hapje", text); Assert.Equal(2, Walls(e)[0].Openings.Count);      // asnjë nga hapat
    }
}
