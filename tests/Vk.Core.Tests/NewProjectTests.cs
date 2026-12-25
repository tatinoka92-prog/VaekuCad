using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Projekti nga fillimi: hapësirat e akseve, katet, akset e reja dhe elementet që ndjekin aksin.</summary>
public class NewProjectTests
{
    static double[] Mm(string s) { var (l, e) = Spans.Parse(s); Assert.Null(e); return l.ToArray(); }

    [Fact]
    public void Hapesirat_lexohen_si_i_shkruan_inxhinieri()
    {
        Assert.Equal(new[] { 6000.0, 6000, 5000, 6000 }, Mm("6.00 6.00 5.00 6.00")); Assert.Equal(new[] { 5500.0, 5500, 5500 }, Mm("3×5.50")); Assert.Equal(new[] { 6000.0, 6000, 5500 }, Mm("2x6 5,5"));
        Assert.Equal(new[] { 6000.0, 5000 }, Mm("6, 5")); Assert.Equal(new[] { 6000.0, 550 * 10 }, Mm("600 550")); Assert.Equal(new[] { 4000.0, 4000 }, Mm("2 × 4.00 m")); Assert.Equal(new[] { 6250.0 }, Mm("6.25"));
        foreach (var bad in new[] { "", "abc", "3×", "6.00 -2", "0.1", "80000" }) Assert.NotNull(Spans.Parse(bad).Error);
        Assert.Equal("6.00 6.00 5.00 6.00", Spans.Text(Mm("6 6 5 6"))); Assert.Equal("3×5.50", Spans.Text(Mm("5.5 5.5 5.5"))); Assert.Equal("4.625", Spans.Text(Mm("4.625")));
    }

    [Theory]
    [InlineData("1", "2")] [InlineData("9", "10")] [InlineData("A", "B")] [InlineData("Z", "AA")] [InlineData("AZ", "BA")] [InlineData("3'", "4'")] [InlineData("B'", "C'")] [InlineData("X1", "X2")]
    public void Emri_tjeter(string a, string b) => Assert.Equal(b, PlanGrids.Next(a));

    [Fact]
    public void Projekti_bosh_ka_akset_dhe_katet_e_pdfse()
    {
        var p = NewProject.Create(); Assert.True(NewProject.Is(p)); Assert.Empty(p.Elements);
        Assert.Equal("1 2 3 4 5 A B C D", string.Join(" ", p.Grids.Select(g => g.Name)));
        Assert.Equal("THEMELI -3200, PERDHE 0, KATI 1 3400, KATI 2 6600, KATI 3 9800, TARRACA 13000", string.Join(", ", p.Levels.Select(l => $"{l.Name} {l.Elev:0}")));
        var f = PlanGrids.Families(p); Assert.Equal(2, f.Count); Assert.Equal(("vertikale", "1–5", "6.00 6.00 5.00 6.00"), (f[0].Dir, f[0].Names, Spans.Text(f[0].Mm))); Assert.Equal(("horizontale", "A–D", "3×5.50"), (f[1].Dir, f[1].Names, Spans.Text(f[1].Mm)));
        Assert.Equal(-1200, NewProject.Create(new StartSpec { Below = 0 }).Levels[0].Elev); Assert.Equal("THEMELI, KATI -1, PERDHE", string.Join(", ", NewProject.Create(new StartSpec { Below = 2 }).Levels.Take(3).Select(l => l.Name)));
    }

    static PlanSession Start() => new(NewProject.Create(), new PlanFile(), null, Urim.Default);

    [Fact]
    public void Projekti_bosh_kalon_ne_gjithe_programin()
    {
        string dir = Directory.CreateTempSubdirectory("vk-ri").FullName;
        try
        {
            string f = Path.Combine(dir, "vk_cad.json"); VkJson.Save(NewProject.Create(new StartSpec { Name = "Provë" }), f); var log = new List<string>(); var p = Pipeline.Load(f, null, log);
            Assert.Equal(NewProject.Source, p.Source); Assert.Equal(6, p.Levels.Count); Assert.Equal(new P2(6000, -2000), p.Grids[1].A);
            var (b, checks, _) = PlanSession.Build(p, new PlanFile(), Urim.Default, new ManualFile()); Assert.Empty(checks); Assert.Empty(b.Elements);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Nga_akset_bosh_vizatohen_kolonat_dhe_trau()
    {
        var s = Start(); var e = new PlanEditor(s, s.Live.Levels.First(l => l.Name == "PERDHE")) { All = true };
        e.SetTool(PlanTool.Column); e.Click(new P2(20, -30), 300); e.Click(new P2(6010, 20), 300); Assert.Equal(new P2(0, 0), s.Live.Of(Cat.Column).First().P1.XY);
        Assert.Equal(10, s.Live.Of(Cat.Column).Count()); Assert.Equal(-3200, s.Live.Of(Cat.Column).Min(c => c.P1.Z)); Assert.Equal(13000, s.Live.Of(Cat.Column).Max(c => c.P2.Z));
        e.SetTool(PlanTool.Beam); e.Click(new P2(0, 0), 300); e.Click(new P2(6000, 0), 300); Assert.NotEmpty(s.Live.Of(Cat.Beam)); Assert.All(s.Live.Of(Cat.Beam), b => Assert.Equal(6000, (b.P2.XY - b.P1.XY).Len, 0));
    }

    [Fact]
    public void Hapesira_e_re_i_con_akset_dhe_strukturen_me_vete()
    {
        var s = Start(); var e = new PlanEditor(s, s.Live.Levels.First(l => l.Name == "PERDHE"));
        e.SetTool(PlanTool.Column); foreach (var x in new[] { 0.0, 6000, 12000 }) e.Click(new P2(x, 0), 100); e.SetTool(PlanTool.Beam); e.Click(new P2(0, 0), 100); e.Click(new P2(12000, 0), 100);
        var f = PlanGrids.Families(s.Live)[0]; var op = PlanGrids.SetSpans(s.Live, f, Mm("6.00 6.50 5.00 6.00"))!; s.Do(new[] { op }); Assert.Equal("6.00 6.50 5.00 6.00", Spans.Text(PlanGrids.Families(s.Live)[0].Mm));
        var cols = s.Live.Of(Cat.Column).Select(c => c.P1.X).Distinct().OrderBy(x => x); Assert.Equal(new[] { 0.0, 6000, 12500 }, cols); Assert.Equal(12500, s.Live.Of(Cat.Beam).Max(b => Math.Max(b.P1.X, b.P2.X)));
        // akset horizontale dalin njësoj jashtë aksit 5
        Assert.All(s.Live.Grids.Where(g => g.Name is "A" or "D"), g => Assert.Equal(25500, Math.Max(g.A.X, g.B.X)));
        s.Undo(); Assert.Equal(12000, s.Live.Of(Cat.Column).Max(c => c.P1.X)); Assert.Equal("6.00 6.00 5.00 6.00", Spans.Text(PlanGrids.Families(s.Live)[0].Mm));
    }

    [Fact]
    public void Me_shume_hapesira_shtojne_akse_me_pak_i_heqin()
    {
        var s = Start(); var f = PlanGrids.Families(s.Live)[1]; s.Do(new[] { PlanGrids.SetSpans(s.Live, f, Mm("5×5.50"))! }); f = PlanGrids.Families(s.Live)[1]; Assert.Equal("A–F", f.Names);
        s.Do(new[] { PlanGrids.SetSpans(s.Live, f, Mm("5.50 4.00"))! }); f = PlanGrids.Families(s.Live)[1]; Assert.Equal("A–C", f.Names); Assert.Equal("5.50 4.00", Spans.Text(f.Mm)); Assert.Equal(11500, s.Live.Grids.First(g => g.Name == "1").B.Y);
        Assert.Null(PlanGrids.SetSpans(s.Live, f, Mm("5.50 4.00")));
    }

    [Fact]
    public void Aksi_zhvendoset_vetem_ai_dhe_soleta_shtrihet()
    {
        var s = Start(); var e = new PlanEditor(s, s.Live.Levels.First(l => l.Name == "PERDHE")) { SlabForm = SlabForm.Rect };
        e.SetTool(PlanTool.Slab); e.SlabForm = SlabForm.Rect; e.Click(new P2(12000, 0), 100); e.Click(new P2(17000, 5500), 100); var g = s.Live.Grids.First(x => x.Name == "4");
        Assert.True(s.Do(new[] { PlanGrids.Move(s.Live, g, 500)! }).Ok); Assert.Equal("6.00 6.00 5.50 5.50", Spans.Text(PlanGrids.Families(s.Live)[0].Mm)); var o = s.Live.Of(Cat.Slab).First().Outline; Assert.Equal(12000, o.Min(q => q.X)); Assert.Equal(17500, o.Max(q => q.X));
        // mbi aksin fqinj nuk vendoset
        Assert.False(s.Try(new[] { PlanGrids.Move(s.Live, s.Live.Grids.First(x => x.Name == "4"), 5500)! }).Res.Ok);
    }

    [Fact]
    public void Aks_i_ri_me_dy_pika_merr_emrin_tjeter_dhe_skajet()
    {
        var s = Start(); s.Do(new[] { PlanGrids.Line(s.Live, new P2(3000, 1000), new P2(3000, 4000))! }); var g = s.Live.Grids.First(x => x.Name == "1'"); Assert.Equal((-2000.0, 18500.0), (g.A.Y, g.B.Y));
        s.Do(new[] { PlanGrids.Line(s.Live, new P2(30000, 0), new P2(30000, 4000))! }); Assert.Contains(s.Live.Grids, x => x.Name == "6"); s.Do(new[] { PlanGrids.Rename(s.Live.Grids.First(x => x.Name == "6"), "X")! }); Assert.Contains(s.Live.Grids, x => x.Name == "X"); s.Undo(); s.Undo();
        Assert.False(s.Try(new[] { PlanGrids.Rename(s.Live.Grids.First(x => x.Name == "1'"), "A")! }).Res.Ok);
        s.Do(new[] { PlanGrids.Delete(s.Live, s.Live.Grids.First(x => x.Name == "1'")) }); Assert.Equal(9, s.Live.Grids.Count);
    }

    [Fact]
    public void Rrjeta_e_dyte_e_kthyer_dhe_me_hark()
    {
        var s = Start(); s.Do(new[] { PlanGrids.Add(s.Live, new GridSet { O = new P2(30000, 0), Angle = 21.3, X = Mm("2×5.00").ToList(), Y = Mm("6.00").ToList() }) });
        Assert.Equal("6 7 8 E F", string.Join(" ", s.Live.Grids.Skip(9).Select(g => g.Name))); var f = PlanGrids.Families(s.Live); Assert.Equal(4, f.Count); Assert.Contains("21.3°", f[2].Dir + f[3].Dir); Assert.Contains(f, x => x.Names == "6–8" && Spans.Text(x.Mm) == "5.00 5.00");
        s.Do(new[] { PlanGrids.Add(s.Live, new GridSet { Arc = true, O = new P2(0, -40000), R = 12000, X = new() { 6000 }, Y = new() { 30, 30 }, Angle = 60 }) }); Assert.Equal(2, s.Live.Grids.Count(g => g.C is not null)); var a = s.Live.Grids.First(g => g.C is not null); Assert.Equal(12000, (a.A - a.C!.Value).Len, 0);
        Assert.Equal(2, s.File.Steps().Count);
    }

    [Fact]
    public void Mjeti_Aks_vizaton_leviz_dhe_shkruan_hapesiren()
    {
        var s = Start(); var e = new PlanEditor(s, s.Live.Levels.First(l => l.Name == "PERDHE")); e.SetTool(PlanTool.Axis); string X() => Spans.Text(PlanGrids.Families(s.Live)[0].Mm);
        // aksi 4 tërhiqet 48 cm: hapësira rrumbullakoset me 5 cm; pastaj shkruhet 500
        e.Click(new P2(17000, 3000), 200); Assert.Equal("4", e.SelGrid!.Name); Assert.True(e.Busy); e.Move(new P2(17480, 3100), 200); Assert.Equal(("550", "nga 3"), e.Readout()); Assert.Equal("4", e.GhostAxisName); Assert.Equal(2, e.GhostDims.Count);
        e.Click(new P2(17480, 3100), 200); Assert.Equal("6.00 6.00 5.50 5.50", X()); Assert.False(e.Busy); Assert.Equal(PlanTool.Axis, e.Tool); Assert.Equal("4", e.SelGrid!.Name);
        e.Click(new P2(17500, 3000), 200); foreach (char c in "480") e.Type(c); e.Key("Enter"); Assert.Equal("6.00 6.00 4.80 6.20", X());
        // akset pas tij e mbajnë hapësirën
        e.AxisRest = true; Assert.True(e.SetGap(5000)); Assert.Equal("6.00 6.00 5.00 6.20", X()); Assert.Equal((6000.0 * 2 + 5000 + 6200), PlanGrids.Families(s.Live)[0].Axes.Max(g => g.A.X));
        e.Undo(); Assert.Equal(PlanTool.Axis, e.Tool); Assert.Equal("6.00 6.00 4.80 6.20", X());
        // aks i ri me dy pika, aks paralel, emri, fshirja
        e.PickGrid(null); e.Click(new P2(26000, 500), 200); e.Move(new P2(26000, 9000), 200); Assert.Equal("6", e.GhostAxisName); e.Click(new P2(26000, 9000), 200); Assert.Equal("6", e.SelGrid!.Name); Assert.True(e.AddBeside(4000)); Assert.Equal("7", e.SelGrid!.Name); Assert.EndsWith("4.00", X());
        Assert.True(e.RenameGrid("10")); Assert.Equal("10", e.SelGrid!.Name); e.Key("Delete"); Assert.Null(e.SelGrid); Assert.DoesNotContain(s.Live.Grids, g => g.Name == "10");
        // shigjetat; hapësirat e shkruara; katet e mbajnë mjetin
        e.PickGrid(s.Live.Grids.First(g => g.Name == "A")); e.Nudge(0, -1, true); Assert.Equal("5.60 5.50 5.50", Spans.Text(PlanGrids.Families(s.Live)[1].Mm)); Assert.True(e.SetSpans(PlanGrids.Families(s.Live)[1], "4×5")); Assert.False(e.SetSpans(PlanGrids.Families(s.Live)[1], "x"));
        var t = s.Levels(); t.SetHeight(t.Rows.First(r => r.Name == "KATI 1"), 4000); Assert.True(e.SetLevels(t)); Assert.Equal(PlanTool.Axis, e.Tool); Assert.Equal(13800, s.Live.Levels.Max(l => l.Elev)); e.Key("Escape"); e.Key("Escape"); Assert.Equal(PlanTool.Select, e.Tool);
    }

    [Fact]
    public void Kati_tip_perseritet_te_katet_e_lidhura_dhe_materialet_zbrapsen()
    {
        var s = Start(); Assert.Equal("KATI 1", s.Live.Levels.First(l => l.Name == "KATI 3").Tip); var e = new PlanEditor(s, s.Live.Levels.First(l => l.Name == "KATI 2")); Assert.Equal("KATI 1 ÷ KATI 3", e.LinkedText);
        // kolonat në të gjitha katet, trau dhe soleta te katet e lidhura, jo te përdhesa dhe tarraca
        e.SetTool(PlanTool.Column); foreach (var q in new[] { new P2(0, 0), new P2(6000, 0), new P2(6000, 5500), new P2(0, 5500) }) e.Click(q, 200); e.SetTool(PlanTool.Beam); e.ChainBeams = false; e.Click(new P2(0, 0), 200); e.Click(new P2(6000, 0), 200); Assert.Equal(3, s.Live.Of(Cat.Beam).Count());
        e.SetTool(PlanTool.Slab); e.SlabForm = SlabForm.Rect; e.Click(new P2(0, 0), 200); e.Click(new P2(6000, 5500), 200); Assert.Equal(new[] { 3400.0, 6600, 9800 }, s.Live.Of(Cat.Slab).Select(x => x.Outline[0].Z).OrderBy(z => z));
        // tarraca lidhet me katin tip: merr menjëherë trarët dhe soletën; pastaj ndahet dhe mbetet si është
        e.SetTool(PlanTool.Axis); string roof = s.Live.Levels.First(l => l.Name == "TARRACA").Id; Assert.True(e.SetTip(roof, "KATI 1")); Assert.Equal("KATI 1 ÷ TARRACA", e.LinkedText); Assert.Equal((4, 4), (s.Live.Of(Cat.Beam).Count(), s.Live.Of(Cat.Slab).Count()));
        Assert.True(e.SetTip(roof, null)); Assert.Equal("KATI 1 ÷ KATI 3", e.LinkedText); Assert.Equal(4, s.Live.Of(Cat.Beam).Count());
        // vetëm ky kat
        e.All = false; e.SetTool(PlanTool.Beam); e.Click(new P2(0, 5500), 200); e.Click(new P2(6000, 5500), 200); Assert.Equal(5, s.Live.Of(Cat.Beam).Count()); e.All = true; Assert.Equal("KATI 1 ÷ KATI 3", e.LinkedText);
        // kat i ri mbi KATI 3: edhe ai tip; fshihet KATI 1: i dyti bëhet tipi
        var t = s.Levels(); var n = t.AddAbove(t.Rows.First(r => r.Name == "KATI 3")); Assert.Equal(("KATI 4", "KATI 1"), (n.Name, n.Tip)); Assert.True(e.SetLevels(t)); Assert.Equal(4, e.Linked.Count);
        t = s.Levels(); Assert.Null(t.Remove(t.Rows.First(r => r.Name == "KATI 1"))); e.SetLevels(t); Assert.Equal(new[] { "", "KATI 2" }, s.Live.Levels.Where(l => l.Name is "KATI 2" or "KATI 3").OrderBy(l => l.Elev).Select(l => l.Tip)); Assert.Equal(3, e.Linked.Count);
        Assert.True(e.SetMaterials("C35/45", null)); Assert.Equal("C35/45", s.Live.Info.Concrete); Assert.Equal("C30/37", s.Source.Info.Concrete); Assert.False(e.SetMaterials("C35/45", "B500C"));
        var b = PlanSession.Build(s.Source, s.File, new Urim(), new ManualFile()); Assert.Equal("C35/45", b.P.Info.Concrete); e.Undo(); Assert.Equal("C30/37", s.Live.Info.Concrete);
    }

    /// <summary>Pa asnjë element plani tregon të gjithë rrjetën me rrathë dhe kuota; me një kolonë të vetme mbetet po aq i madh.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rrjeta_del_e_plote_para_elementit_te_pare(bool turned)
    {
        var s = Start(); var l = s.Live.Levels.First(x => x.Name == "KATI 1"); var e = new PlanEditor(s, l);
        if (turned) Assert.True(e.AddGrids(new GridSet { O = new P2(30000, 0), Angle = 20, X = new() { 5000, 5000 }, Y = new() { 4000 } }));
        Box Look()
        {
            var f = s.FloorOf(l)!; var d = PlanSheet.View(s.Live, f, 100, s.Rules.For(s.Live.Info), null, out _); var b = d.Extents;
            foreach (var g in s.Live.Grids) Assert.Contains(d.Items.OfType<Text>(), t => t.S == g.Name);
            Assert.True(d.Items.OfType<Dim>().Count() >= 9); Assert.True(double.IsFinite(b.W + b.H)); return b;
        }
        var empty = Look(); Assert.InRange(empty.W, 230 + (turned ? 50 : 40), 230 + (turned ? 330 : 110)); Assert.InRange(empty.H, 165 + 40, 165 + 140);
        e.SetTool(PlanTool.Column); e.Click(new P2(0, 0), 200); var one = Look(); Assert.InRange(one.W, empty.W - 1, empty.W + 12); Assert.InRange(one.H, empty.H - 1, empty.H + 12);
    }

    /// <summary>Trarët e sapo vizatuar, ende pa armim: linjat kanë numër; të njëjtat ndajnë markën, si te fletët e trarëve (T1 × 4, T2 × 5).</summary>
    [Fact]
    public void Traret_e_sapo_vizatuar_kane_numrin_e_linjes()
    {
        var s = Start(); var l = s.Live.Levels.First(x => x.Name == "KATI 1"); var e = new PlanEditor(s, l); double[] xs = { 0, 6000, 12000, 17000, 23000 }, ys = { 0, 5500, 11000, 16500 };
        e.SetTool(PlanTool.Column); foreach (var y in ys) foreach (var x in xs) e.Click(new P2(x, y), 200);
        e.SetTool(PlanTool.Beam); foreach (var y in ys) { e.Click(new P2(0, y), 200); e.Click(new P2(23000, y), 200); } foreach (var x in xs) { e.Click(new P2(x, 0), 200); e.Click(new P2(x, 16500), 200); }
        var names = s.FloorOf(l)!.Beams.Select(b => b.Label).ToList(); Assert.Equal(31, names.Count); Assert.Equal(new[] { "T1-1", "T1-2", "T1-3", "T1-4", "T2-1", "T2-2", "T2-3" }, names.Distinct().Order());
        Assert.Equal(new[] { "T1-1", "T1-2", "T1-3", "T1-4" }, s.FloorOf(l)!.Beams.Where(b => Math.Abs(b.Poly.Average(q => q.Y)) < 1).Select(b => b.Label).Order());
        Assert.Equal(names.Order(), s.FloorOf(s.Live.Levels.First(x => x.Name == "KATI 3"))!.Beams.Select(b => b.Label).Order());
    }

    /// <summary>"+ Kat sipër" del nën tarracë dhe lidhet me katin tip; "+ Nëntokë" mes themelit dhe përdhesës.</summary>
    [Fact]
    public void Kati_i_ri_del_nen_tarrace_dhe_nentoka_mbi_themel()
    {
        var s = Start(); var e = new PlanEditor(s, s.Live.Levels.First(x => x.Name == "KATI 1")); string Show() => string.Join(" ", s.Live.Levels.OrderBy(l => l.Elev).Select(l => $"{l.Name}:{l.Elev / 1000:0.0}"));
        var t = s.Levels(); t.SetCount(t.Above + 1, t.Below); Assert.True(e.SetLevels(t)); Assert.Equal("THEMELI:-3.2 PERDHE:0.0 KATI 1:3.4 KATI 2:6.6 KATI 3:9.8 KATI 4:13.0 TARRACA:16.2", Show().Replace(',', '.'));
        t = s.Levels(); Assert.Equal(t.Rows.First(r => r.Name == "KATI 1").Key, t.Rows.First(r => r.Name == "KATI 4").Tip);
        t.SetCount(t.Above, t.Below + 1); Assert.True(e.SetLevels(t)); Assert.StartsWith("THEMELI:-6.4 KATI -1:-3.2 PERDHE:0.0 KATI 1:3.4 ", Show().Replace(',', '.'));
    }

    [Fact]
    public void Kendet_e_rrezeve_lexohen_ne_grade()
    {
        Assert.Equal(new[] { 20.0, 20, 20 }, Spans.Degrees("3×20").Deg); Assert.Equal(new[] { 60.0, 90 }, Spans.Degrees("60° 90°").Deg); Assert.Equal(new[] { 12.5, 15 }, Spans.Degrees("12,5 15").Deg);
        foreach (var bad in new[] { "", "abc", "5×90", "0" }) Assert.NotNull(Spans.Degrees(bad).Error);
    }

    [Fact]
    public void Si_nje_objekt_i_meparshem_merr_katet_dhe_akset()
    {
        var o = Demo.Plans(); var p = NewProject.Like(o, "I ri"); Assert.Empty(p.Elements); Assert.Equal(o.Levels.Count, p.Levels.Count); Assert.Equal(o.Grids.Count, p.Grids.Count); Assert.Equal("I ri", p.Info.Object);
        Assert.Equal("", NewProject.From(p)); p = NewProject.Like(o, from: "Vila.vaeku"); Assert.True(NewProject.Is(p)); Assert.Equal("Vila.vaeku", NewProject.From(p)); Assert.False(NewProject.Is(o)); Assert.Equal("", NewProject.From(o));
    }
}
