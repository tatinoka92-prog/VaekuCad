using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Themelet nga zero: radieri nga muret, themelet nën kolona, shiritat, trarët lidhës dhe kokat me pilota, sipas forcës dhe tokës.</summary>
public class FoundDrawTests
{
    static readonly double[] X = { 0, 6000, 12000, 17000, 23000 }, Y = { 0, 5500, 11000, 16500 };

    /// <summary>Projekt bosh me kolona, trarë dhe soleta në çdo kat; <paramref name="walls"/>: edhe muret e bazamentit.</summary>
    static PlanEditor Built(bool walls = false)
    {
        var s = new PlanSession(NewProject.Create(), new PlanFile(), null, new Urim()); var ys = s.Live.Grids.Where(g => Math.Abs(g.A.Y - g.B.Y) < 1).Select(g => g.A.Y).OrderBy(y => y).ToArray(); var xs = s.Live.Grids.Where(g => Math.Abs(g.A.X - g.B.X) < 1).Select(g => g.A.X).OrderBy(x => x).ToArray();
        var e = new PlanEditor(s, s.Live.Levels.First(l => l.Name == "PERDHE")) { All = true, SnapOn = true };
        e.SetTool(PlanTool.Column); foreach (var x in xs) foreach (var y in ys) e.Click(new P2(x, y), 50);
        var from = s.Live.Levels.Where(l => l.Elev >= -1).ToList();
        foreach (var l in from)
        {
            e.Open(l); e.All = false; e.SetTool(PlanTool.Beam); foreach (var y in ys) { e.Click(new P2(xs[0], y), 50); e.Click(new P2(xs[^1], y), 50); e.Key("Escape"); if (e.Tool != PlanTool.Beam) e.SetTool(PlanTool.Beam); }
            foreach (var x in xs) { e.Click(new P2(x, ys[0]), 50); e.Click(new P2(x, ys[^1]), 50); e.Key("Escape"); if (e.Tool != PlanTool.Beam) e.SetTool(PlanTool.Beam); }
            e.SetTool(PlanTool.Slab); e.SlabForm = SlabForm.Rect; e.Click(new P2(xs[0], ys[0]), 50); e.Click(new P2(xs[^1], ys[^1]), 50);
        }
        if (walls)
        {
            e.Open(s.Live.Levels.First(l => l.Name == "PERDHE")); e.SetTool(PlanTool.Wall); e.Basement = true; var c = new[] { new P2(xs[0], ys[0]), new P2(xs[^1], ys[0]), new P2(xs[^1], ys[^1]), new P2(xs[0], ys[^1]), new P2(xs[0], ys[0]) };
            foreach (var q in c) e.Click(q, 50); e.Key("Escape"); e.Basement = false;
        }
        Assert.True(e.OpenFound()); e.All = true; return e;
    }

    static List<Element> Found(PlanEditor e) => e.S.Live.Of(Cat.Foundation).ToList();

    [Fact]
    public void Themelet_dalin_nga_forca_dhe_toka_me_trare_lidhes()
    {
        var e = Built(); int cols = FoundDraw.Feet(e.S.Live, e.FoundZ).Count; Assert.True(cols >= 12); Assert.Equal(e.S.Live.Levels[0].Name, e.Level.Name);
        e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; Assert.Equal(cols, e.FoundAll.Sum(g => g.On.Count)); Assert.All(e.FoundAll, g => Assert.True(g.Ok, g.Why)); Assert.All(e.FoundAll, g => Assert.InRange(g.Pad!.Sigma, 100, 200.5));
        // kolona e mesit mban më shumë se ajo e qoshes: themeli i saj është më i madh
        var by = e.FoundAll.ToDictionary(g => FoundDraw.Base(g.On[0]).XY); P2 mid = by.Keys.OrderBy(q => (q - new P2(12000, 5500)).Len).First(), corner = by.Keys.OrderBy(q => q.Len).First(); Assert.True(by[mid].Pad!.N > 2 * by[corner].Pad!.N); Assert.True(by[mid].Pad!.B > by[corner].Pad!.B);
        e.Move(new P2(-9000, -9000), 50); var (ck, lk, sum) = e.Drawing(); Assert.Contains(ck, x => x.Name.StartsWith("Presioni") && x.Ok); Assert.Contains("themele", sum); Assert.NotEmpty(lk); Assert.True(e.CanPlace);
        e.Key("Enter"); Assert.Equal(cols, Found(e).Count); Assert.All(Found(e), f => Assert.True(Footings.IsPad(f))); var ties = e.S.Live.Of(Cat.Beam).Where(b => b.Type.StartsWith("TRA LIDHËS")).ToList(); Assert.Equal(2 * cols - 5 - 4 + 0, ties.Count);
        // një veprim, që zbrapset i gjithi
        Assert.Single(e.S.File.Ops, o => o.Kind == PlanKinds.AddEls); e.Undo(); Assert.Empty(Found(e)); Assert.DoesNotContain(e.S.Live.Of(Cat.Beam), b => b.Type.StartsWith("TRA LIDHËS")); e.Redo(); Assert.Equal(cols, Found(e).Count);
        // llogaritja e fletës K-TH i pranon
        var r = Footings.Run(PlanEdit.GeoClone(e.S.Live), e.S.Rules); Assert.Equal(cols, r.Pads.Sum(x => x.Ids.Count));
    }

    [Fact]
    public void Nje_kolone_klikohet_dhe_themeli_e_ndjek()
    {
        var e = Built(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.Move(new P2(6100, 5400), 200); Assert.Single(e.FoundHot); Assert.Contains("kN · ", e.FoundHot[0].Text); e.Click(new P2(6000, 5500), 200); Assert.Single(Found(e)); var f = Found(e)[0]; Assert.Equal(PlanTool.Found, e.Tool);
        Assert.StartsWith("THEMEL I VEÇUAR", f.Type); Assert.Contains("+ themel", e.Message); var c0 = Geo.BoundsOf(f.Outline.Select(q => q.XY)).Center; Assert.Equal(6000, c0.X, 0); Assert.Equal(5500, c0.Y, 0);
        // kolona lëviz 40 cm: themeli me të
        var col = FoundDraw.Feet(e.S.Live, e.FoundZ).First(c => (c.P1.XY - new P2(6000, 5500)).Len < 1); e.SetTool(PlanTool.Select); e.Select(new[] { col.Id }); Assert.True(e.By(new P2(400, 0), PlanTool.Move)); var c1 = Geo.BoundsOf(Found(e)[0].Outline.Select(q => q.XY)).Center; Assert.Equal(6400, c1.X, 0);
        // përmasa me dorë: 300×300, zëvendëson të vjetrin
        e.SetTool(PlanTool.Found); e.PadNew = e.PadNew with { B = 3000, L = 3000 }; e.Click(new P2(6400, 5500), 200); Assert.Single(Found(e)); Assert.Equal(3000, Geo.BoundsOf(Found(e)[0].Outline.Select(q => q.XY)).W, 0);
    }

    [Theory, InlineData(PadSide.Mid), InlineData(PadSide.Left), InlineData(PadSide.Up)]
    public void Permasat_e_themelit_ndryshohen_me_numra(PadSide side)
    {
        var e = Built(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.PadNew = e.PadNew with { Side = side, B = 2400, L = 2600 }; e.Click(new P2(6000, 5500), 200); var f = Assert.Single(Found(e)); Box Now() => Geo.BoundsOf(e.S.Live.Elements.First(x => x.Id == f.Id).Outline.Select(q => q.XY));
        var k0 = Now(); e.SetTool(PlanTool.Select); e.Select(new[] { f.Id }); Assert.Equal((2400.0, 2600.0), (Math.Round(e.PadSize!.Value.B), Math.Round(e.PadSize!.Value.L))); int ops = e.S.File.Ops.Count;
        Assert.True(e.SizePads(3000, 0), e.Message); Assert.True(e.SizePads(0, 3200), e.Message); var k1 = Now(); Assert.Equal(3000, k1.W, 0); Assert.Equal(3200, k1.H, 0); Assert.Equal(ops + 2, e.S.File.Ops.Count); Assert.Contains("300x320x", e.S.Live.Elements.First(x => x.Id == f.Id).Type);
        // qendra mbetet; te kufiri mbetet faqja
        if (side == PadSide.Left) Assert.Equal(k0.MinX, k1.MinX, 0); else Assert.Equal(k0.Center.X, k1.Center.X, 0); if (side == PadSide.Up) Assert.Equal(k0.MaxY, k1.MaxY, 0); else Assert.Equal(k0.Center.Y, k1.Center.Y, 0);
        Assert.True(e.SizePads(3000, 3200)); Assert.Equal(ops + 2, e.S.File.Ops.Count); e.Undo(); e.Undo(); Assert.Equal(k0.W, Now().W, 0); Assert.Equal(k0.MinX, Now().MinX, 0);
    }

    [Fact]
    public void Disa_kolona_me_Shift_dhe_themel_i_perbashket()
    {
        var e = Built(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.Click(new P2(0, 0), 200, true); e.Click(new P2(0, 5500), 200, true); Assert.Equal(2, e.FoundPicked.Count); Assert.Equal(2, e.FoundHot.Count); Assert.Empty(Found(e));
        Assert.True(e.FoundKey('b')); Assert.Single(Found(e)); Assert.StartsWith("THEMEL I PËRBASHKËT", Found(e)[0].Type); Assert.Empty(e.FoundPicked);
        e.Window(new P2(11000, -1000), new P2(24000, 1000), false); Assert.Equal(3, e.FoundPicked.Count); e.Key("Escape"); Assert.Empty(e.FoundPicked); Assert.Equal(PlanTool.Found, e.Tool);
    }

    /// <summary>Pa largësi të shkruar pilotat nën radier janë sa do forca, jo sa nxë radieri me hap 3Ø; asnjë nuk e kalon aftësinë.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pilotat_nen_radier_dalin_nga_forca(bool walls)
    {
        var e = Built(walls); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Raft; Assert.Single(e.FoundAll); e.Key("Enter"); e.FoundMode = FoundMode.PileGrid; var raft = Found(e).Single(f => PlanSheet.KindOf(f) == SlabKind.Raft); var poly = raft.Outline.Select(q => q.XY).ToList();
        CapPlan Now() => Assert.Single(e.FoundAll).Cap!; var R = e.S.Rules; double min = R.PileSpacing * 600;
        void Good(CapPlan c)
        {
            Assert.True(c.Ok, c.Why); Assert.InRange(c.Most, 1, e.PileNew.Capacity); Assert.True(c.Piles.Count * c.Most >= 0.99 * (c.N + c.G), $"{c.Piles.Count} × {c.Most:0} < {c.N:0} + {c.G:0}"); Assert.All(c.Piles, q => Assert.True(Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) >= 300 + R.CapEdgeMin - 2));
            Assert.All(c.Piles.SelectMany((a, i) => c.Piles.Skip(i + 1).Select(b => (a - b).Len)), d => Assert.True(d >= min - 2)); Assert.Equal(c.Spacing, c.Piles.SelectMany((a, i) => c.Piles.Skip(i + 1).Select(b => (a - b).Len)).Min(), 0);
        }
        // piketimi: largësitë nga akset shumëfish të 5 cm
        void Even(CapPlan c) { foreach (var q in c.Piles) { double dx = X.Select(x => Math.Abs(x - q.X)).Min(), dy = Y.Select(y => Math.Abs(y - q.Y)).Min(); Assert.True(Math.Abs(dx / 50 - Math.Round(dx / 50)) < 0.03 && Math.Abs(dy / 50 - Math.Round(dy / 50)) < 0.03, $"{q.X:0} {q.Y:0}"); } }
        var auto = Now(); Good(auto); Even(auto); e.PileNew = e.PileNew with { Form = PileLayout.Groups }; var groups = Now(); Good(groups); e.PileNew = e.PileNew with { Form = PileLayout.Grid }; var grid = Now(); Good(grid);
        e.PileNew = e.PileNew with { Spacing = min }; var full = Now(); Assert.True(full.Piles.Count > 1.5 * auto.Piles.Count, $"{full.Piles.Count} / {auto.Piles.Count}"); Assert.InRange(auto.Piles.Count, 1, 1.1 * Math.Min(groups.Piles.Count, grid.Piles.Count));
        // çdo kolonë e lirë ka pilotë pranë; pas vendosjes nuk propozohet asgjë tjetër
        Assert.All(FoundDraw.Alone(e.S.Live, raft.Outline[0].Z), c => Assert.Contains(groups.Piles, q => (q - c.P1.XY).Len < 1.6 * min)); e.PileNew = e.PileNew with { Spacing = 0, Form = PileLayout.Auto }; e.Key("Enter"); Assert.Equal(auto.Piles.Count, Found(e).Count(PileDesign.IsPile)); Assert.Empty(e.FoundAll);
        // pilota nuk është pllakë: ka fletën e vet, del në dritaren e radierit dhe detajet e raporti nuk e numërojnë si radier
        var pile = Found(e).First(PileDesign.IsPile); var armed = PlanEdit.GeoClone(e.S.Live); Pipeline.Detail(armed, R, new List<string>()); Assert.False(PlanSheet.IsRaft(pile)); Assert.True(PlanSheet.IsRaft(raft)); var log = new List<string>(); var own = Assert.Single(Components.Sheets(armed, R, "themeli", pile.Id, null, log)); Assert.Contains("PILOT", own.Title.ToUpperInvariant()); Assert.DoesNotContain(log, x => x.Contains("nuk gjendet"));
        var desk = SlabBench.Open(armed, R, raft.Id); Assert.NotNull(desk); Assert.Equal(auto.Piles.Count, desk!.Plan(900, 600, out _).Items.OfType<Circle>().Count(c => c.Layer == Layers.Hidden));
        // një pilotë e fshirë: propozohet vetëm ajo që mungon, jo një rrjetë mbi të tjerat
        var gone = Found(e).Where(PileDesign.IsPile).OrderBy(q => (q.P2.XY - new P2(12000, 11000)).Len).Take(3).Select(q => q.Id).ToList(); e.Select(gone); e.Key("Delete"); Assert.Equal(auto.Piles.Count - 3, Found(e).Count(PileDesign.IsPile)); if (e.Tool != PlanTool.Found) { e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.PileGrid; }
        if (e.FoundAll.Count > 0) Assert.InRange(Now().Piles.Count, 1, 6);
    }

    [Fact]
    public void Radieri_del_nga_muret_e_bazamentit()
    {
        var e = Built(true); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Raft; var g = Assert.Single(e.FoundAll); Assert.Equal("muret e bazamentit", g.Why); Assert.Equal(4, g.Poly.Count);
        var bb = Geo.BoundsOf(g.Poly); Assert.Equal(-650, bb.MinX, 0); Assert.Equal(-650, bb.MinY, 0); e.Click(new P2(3000, 3000), 100); var f = Assert.Single(Found(e)); Assert.Equal("Radier 80", f.Type); Assert.Equal(SlabKind.Raft, PlanSheet.KindOf(f)); Assert.Equal(e.FoundZ, f.Outline[0].Z);
        Assert.Empty(e.FoundAll); Assert.Contains("Radieri është vizatuar", e.Prompt);
        // pilotat nën radier
        e.FoundMode = FoundMode.PileGrid; Assert.Single(e.FoundAll); e.Key("Enter"); var piles = Found(e).Where(PileDesign.IsPile).ToList(); Assert.True(piles.Count > 10); Assert.All(piles, q => Assert.True(Geo.Inside(g.Poly, q.P2.XY))); Assert.Empty(e.FoundAll);
        // në plan pilotat zgjidhen para radierit
        Assert.Equal(piles[0].Id, e.Lv.At(piles[0].P2.XY, 10).First(x => x.Cat == Cat.Foundation).Id);
    }

    [Fact]
    public void Kokat_me_pilota_dhe_numri_i_tyre()
    {
        var e = Built(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Caps; Assert.All(e.FoundAll, g => Assert.True(g.Ok, g.Why)); Assert.All(e.FoundAll, g => Assert.True(g.Cap!.N + g.Cap.G <= g.Cap.Capacity + 0.5));
        e.Move(new P2(12000, 5500), 200); int n = e.FoundHot[0].Piles.Count; Assert.True(e.FoundKey('+')); Assert.True(e.FoundHot[0].Piles.Count > n); Assert.True(e.FoundKey('-')); Assert.Equal(n, e.FoundHot[0].Piles.Count); e.PileNew = e.PileNew with { Count = 0 };
        e.Click(new P2(12000, 5500), 200); Assert.Equal(1 + n, Found(e).Count); var cap = Found(e).Single(f => !PileDesign.IsPile(f)); Assert.True(PileDesign.IsCap(cap));
        // koka lëviz me kolonën, pilotat me kokën
        var col = FoundDraw.Feet(e.S.Live, e.FoundZ).First(c => (c.P1.XY - new P2(12000, 5500)).Len < 1); var was = Found(e).Where(PileDesign.IsPile).Select(q => q.P2.X).ToList(); e.SetTool(PlanTool.Select); e.Select(new[] { col.Id }); Assert.True(e.By(new P2(-300, 0), PlanTool.Move));
        Assert.Equal(was.Select(x => Math.Round(x - 300)), Found(e).Where(PileDesign.IsPile).Select(q => Math.Round(q.P2.X)));
        // koka më e lartë: pilotat zbresin
        double top = Found(e).First(PileDesign.IsPile).P2.Z; var c1 = Found(e).Single(f => !PileDesign.IsPile(f)); Assert.True(e.S.Do(new PlanOp { Kind = PlanKinds.Section, Ids = new() { c1.Id }, B = c1.B + 200, Text = "h" }).Ok); Assert.Equal(top - 200, Found(e).First(PileDesign.IsPile).P2.Z, 0); Assert.Contains($"h{Num.Cm(c1.B + 200)}", Found(e).Single(f => !PileDesign.IsPile(f)).Type);
    }

    /// <summary>
    /// Me forcat e analizës themeli i propozuar kalon edhe te kontrolli: toka me G + Q (jo NEd e tërmetit / 1.40), betoni me kombinimin më të
    /// madh, lartësia me fitilat që ka kolona e armuar.
    /// </summary>
    [Fact]
    public void Themeli_i_vizatuar_me_forcat_e_analizes_kalon_te_kontrolli()
    {
        var e = Built(); Analysed(e); var foot = FoundDraw.Feet(e.S.Live, e.FoundZ)[0]; var n = FootLoads.Of(e.S.Live, e.S.Rules)[foot];
        Assert.True(n.Midas); Assert.Equal(1300, n.N, 0); Assert.Equal(1800, n.Uls, 0);
        var built = PlanSession.Build(e.S.Source, e.S.File, e.S.Rules, new ManualFile()).P; double dia = built.Elements.First(x => x.Id == foot.Id).Rebar.Max(b => b.Dia); Assert.True(dia >= 25, $"Ø{dia}");
        e.Detailed = built; e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.Move(new P2(-90000, -90000), 50); e.Place(); Assert.Equal(20, Found(e).Count);
        PadsOk(e); Assert.Empty(e.PadsToFit);
    }

    /// <summary>Kontrolli i plotë i projektit: çdo themel kalon.</summary>
    static void PadsOk(PlanEditor e)
    {
        var checks = PlanSession.Build(e.S.Source, e.S.File, e.S.Rules, new ManualFile()).Checks; var pads = checks.Where(c => c.Cat == Cat.Foundation).ToList(); Assert.NotEmpty(pads);
        Assert.All(pads, c => Assert.True(c.Status == Status.Ok, $"{c.Mark}: " + string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => $"{l.Name} {l.Value} {l.Limit}")))); Assert.Contains(pads, c => c.Lines.Any(l => l.Name == "Presioni i tokës"));
    }

    /// <summary>
    /// Themelet e vizatuara para analizës: forcat e reja (dhe fitilat më të trashë të kolonave) i nxjerrin të kuqe; "Përshtati" i rrit sa
    /// duhet, me të njëjtin id e emër, tipi mbetet një, dhe një ↶ i kthen.
    /// </summary>
    [Fact]
    public void Themelet_para_analizes_pershtaten_me_forcat_e_reja()
    {
        var e = Built(); Assert.Empty(e.PadsToFit); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.WithTies = false; e.Move(new P2(-90000, -90000), 50); e.Place(); Assert.Equal(20, Found(e).Count);
        var was = Found(e).ToDictionary(x => x.Id, x => (x.Type, x.B, Area: Math.Abs(Geo.Area(x.Outline.Select(q => q.XY).ToList())))); int types = was.Values.Select(x => x.Type).Distinct().Count(); Assert.True(types > 1);
        Analysed(e); e.Detailed = PlanSession.Build(e.S.Source, e.S.File, e.S.Rules, new ManualFile()).P;
        var fit = e.PadsToFit; Assert.NotEmpty(fit); Assert.All(fit, x => Assert.True(x.New.Ok, x.New.Why)); Assert.All(fit.GroupBy(x => x.Old.Type), g => Assert.Single(g.Select(x => x.New.Size).Distinct()));
        // vetëm tipi i themelit të zgjedhur, pastaj të gjitha
        var one = fit[0].Old; int same = fit.Count(x => x.Old.Type == one.Type); Assert.True(e.FitPads(new[] { one.Id })); Assert.Equal(same, Found(e).Count(x => x.Type != was[x.Id].Type)); Assert.Equal(fit.Count - same, e.PadsToFit.Count);
        if (e.PadsToFit.Count > 0) Assert.True(e.FitPads()); Assert.Empty(e.PadsToFit); Assert.False(e.FitPads());
        Assert.Equal(was.Keys.OrderBy(x => x), Found(e).Select(x => x.Id).OrderBy(x => x)); Assert.True(Found(e).Select(x => x.Type).Distinct().Count() <= types);
        Assert.All(Found(e), x => { Assert.True(x.B >= was[x.Id].B); Assert.True(Math.Abs(Geo.Area(x.Outline.Select(q => q.XY).ToList())) >= was[x.Id].Area - 1); }); PadsOk(e);
        while (Found(e).Any(x => x.Type != was[x.Id].Type)) Assert.True(e.S.Undo()); Assert.Equal(20, Found(e).Count);
    }

    /// <summary>Forca si nga MIDAS për çdo kolonë: te këmba 1000 + 300 kN dhe momenti i tërmetit 330 kNm.</summary>
    static void Analysed(PlanEditor e)
    {
        var f = new MidasForces { When = DateTime.Now, Cases = { "G1", "QA", "EX" }, Types = { "D", "L", "RS" } };
        f.Combos.Add(new("SGJK1", "SGJK", new[] { 1.35, 1.5, 0 })); f.Combos.Add(new("SGJP1", "SGJP", new double[] { 1, 1, 0 })); f.Combos.Add(new("SIZ1", "SIZ", new[] { 1, 0.3, 1 }));
        foreach (var c in e.S.Live.Of(Cat.Column))
        {
            double top = Math.Max(c.P1.Z, c.P2.Z), k = Math.Max(0.1, (17000 - Math.Min(c.P1.Z, c.P2.Z)) / 20200); double[] Row(double n, double m) => new[] { -n, 0, 0, 0, m, 0, -n, 0, 0, 0, -m, 0 };
            f.Members[c.Id] = new MemberForces { S = new[] { 0, top - Math.Min(c.P1.Z, c.P2.Z) }, F = new() { Row(1000 * k, 10), Row(300 * k, 5), Row(100 * k, 330 * k) } };
        }
        e.S.Source.Results = f; e.S.Live.Results = f;
    }

    [Fact]
    public void Fshirja_e_kokes_merr_pilotat_dhe_themeli_pa_kolone_tregohet()
    {
        var e = Built(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Caps; e.WithTies = false; e.Click(new P2(12000, 5500), 200); e.FoundMode = FoundMode.Pads; e.Click(new P2(6000, 5500), 200); int all = Found(e).Count; var cap = Found(e).Single(PileDesign.IsCap);
        e.SetTool(PlanTool.Select); e.Select(new[] { cap.Id }); e.Delete(); Assert.Single(Found(e)); Assert.True(all > 3); e.Undo(); Assert.Equal(all, Found(e).Count);
        var col = FoundDraw.Feet(e.S.Live, e.FoundZ).First(c => (c.P1.XY - new P2(6000, 5500)).Len < 1); var r = e.S.Do(new PlanOp { Kind = PlanKinds.Delete, Ids = new() { col.Id }, Text = "−" }); Assert.Contains(r.Effects, i => i.ToString()!.Contains("mbetet pa kolonën") && i.Id == Found(e).Single(Footings.IsPad).Id);
    }

    [Fact]
    public void Shiriti_nen_mur_dhe_trau_lidhes_me_dore()
    {
        var e = Built(true); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; Assert.Equal(6, e.FoundAll.Count); e.FoundMode = FoundMode.Strips; Assert.Equal(4, e.FoundAll.Count); Assert.All(e.FoundAll, g => Assert.True(g.Ok, g.Why)); Assert.Equal(6, e.FoundAll.Max(g => g.On.Count)); e.Click(new P2(3000, 0), 200); var f = Assert.Single(Found(e)); Assert.StartsWith("THEMEL SHIRIT", f.Type); Assert.True(Footings.IsStrip(f)); e.Key("Enter"); Assert.Equal(4, Found(e).Count); Assert.Empty(e.FoundAll);
        e.FoundMode = FoundMode.Pads; e.WithTies = false; e.Click(new P2(6000, 5500), 100); e.Click(new P2(12000, 5500), 100); e.FoundMode = FoundMode.Ties; Assert.Single(e.FoundTies); e.Click(new P2(6000, 5500), 100); e.Click(new P2(12000, 5500), 100);
        var t = Assert.Single(e.S.Live.Of(Cat.Beam), b => b.Type.StartsWith("TRA LIDHËS")); Assert.Equal(6000, (t.P2.XY - t.P1.XY).Len, 0); Assert.Equal(e.FoundZ, t.P1.Z); e.Move(new P2(9000, 9000), 100); Assert.Empty(e.FoundTies);
    }

    [Fact]
    public void Te_kufiri_themeli_eshte_ekscentrik_me_tra_balancues()
    {
        var e = Built(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.PadNew = e.PadNew with { Side = PadSide.Left }; e.Move(new P2(0, 5500), 200); var g = e.FoundHot[0]; var bb = Geo.BoundsOf(g.Poly); Assert.Equal(FoundDraw.Base(g.On[0]).X - g.On[0].B / 2, bb.MinX, 0); Assert.NotNull(g.Pad!.Strap);
        e.Click(new P2(0, 5500), 200); Assert.Contains(e.S.Live.Of(Cat.Beam), b => b.Type.StartsWith("TRA BALANCUES"));
    }

    [Fact]
    public void Radieri_me_polilinje_eshte_themel_jo_solete()
    {
        var e = Built(); e.SetTool(PlanTool.Slab); e.NewSlab = SlabKind.Raft; e.RaftH = 700; e.SlabForm = SlabForm.Poly; foreach (var q in new[] { new P2(-1000, -1000), new P2(24000, -1000), new P2(24000, 12000), new P2(-1000, 12000) }) e.Click(q, 10); e.Key("Enter");
        var f = Assert.Single(Found(e)); Assert.Equal("Radier 70", f.Type); Assert.Equal(700, f.B); Assert.Equal(e.FoundZ, f.Outline[0].Z); Assert.Contains("radier", e.S.File.Ops[^1].Text);
        // ruhet dhe lexohet njësoj
        var p = PlanEdit.GeoClone(e.S.Source); PlanEdit.ApplyAll(p, e.S.File.Clone()); Assert.Single(p.Of(Cat.Foundation));
    }
}

/// <summary>Themelet e vizatuara te modeli i MIDAS-it: pllakat mbi tokë dhe kokat mbi susta pilotash.</summary>
public class FoundModelTests
{
    static VkProject Frame()
    {
        var p = NewProject.Create(new StartSpec()); p.Elements.Clear(); double z = p.Levels.Min(l => l.Elev), t = p.Levels.Where(l => l.Elev > z + 1).Min(l => l.Elev); int i = 0;
        foreach (var x in new[] { 0.0, 6000 }) foreach (var y in new[] { 0.0, 5500 }) p.Elements.Add(new Element { Id = $"k{i++}", Cat = Cat.Column, Mark = $"K{i}", Type = "K40x40", B = 400, H = 400, P1 = new(x, y, z), P2 = new(x, y, t), BaseLevel = p.Levels.First(l => l.Elev == z).Id, TopLevel = p.Levels.First(l => l.Elev == t).Id });
        void Beam(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = id, Cat = Cat.Beam, Mark = id, Type = "T30x50", B = 300, H = 500, P1 = new(x0, y0, t), P2 = new(x1, y1, t), BaseLevel = p.Levels.First(l => l.Elev == t).Id });
        Beam("t1", 0, 0, 6000, 0); Beam("t2", 0, 5500, 6000, 5500); Beam("t3", 0, 0, 0, 5500); Beam("t4", 6000, 0, 6000, 5500);
        p.Elements.Add(new Element { Id = "s1", Cat = Cat.Slab, Mark = "S1", Type = "Soletë 18", B = 180, Outline = new() { new(0, 0, t), new(6000, 0, t), new(6000, 5500, t), new(0, 5500, t) }, BaseLevel = p.Levels.First(l => l.Elev == t).Id });
        return p;
    }

    [Fact]
    public void Koka_mban_mbi_sustat_e_pilotave_jo_mbi_toke()
    {
        var p = Frame(); var r = new Urim(); double z = p.Levels.Min(l => l.Elev); var feet = FoundDraw.Feet(p, z); Assert.Equal(4, feet.Count); var n = FootLoads.Of(p, r);
        var caps = FoundDraw.Caps(p, r, n, feet, new PileSpec(Count: 4), z, out _); Assert.Equal(4, caps.Count); int k = 0; foreach (var c in caps) p.Elements.AddRange(FoundDraw.Elements(c, r, z, Enumerable.Range(0, 5).Select(_ => $"f{k++}").ToList()));
        PileDesign.Normalize(p); var m = StructModel.Of(p, r); Assert.Equal(16, m.Piles); Assert.Equal(16, m.Springs.Count); Assert.All(m.Springs.Values, v => Assert.Equal(1100 / 10.0 * 1000, v, 0)); Assert.Empty(m.Fixed); Assert.DoesNotContain(m.Issues, i => i.Kind == IssueKind.Error);
        // një pilotë Ø80 me 22 m mban më shumë dhe është më e ngurtë
        Assert.Equal(1790, r.PileCap(800, 22000));
    }

    [Fact]
    public void Momentin_e_kolones_mbi_nje_pilote_e_mbajne_traret_lidhes()
    {
        var p = Frame(); var r = new Urim(); double z = p.Levels.Min(l => l.Elev); var feet = FoundDraw.Feet(p, z);
        foreach (var c in feet) c.Req = new Requirement { NEd = 700, NSls = 520, Source = "prova", Feet = new() { new("SGJK", false, false, -900, 5, 5, 3, 3), new("SIZ EX + 0.3·EY", true, false, -700, 320, 95, 80, 25, -60, 300, 90, 75, 22) } };
        // me trarë lidhës mjafton një pilotë; pa ta duhen pilota në të dy drejtimet, dhe lartësia nuk rritet kot
        var n = FootLoads.Of(p, r); var tied = FoundDraw.Caps(p, r, n, feet, new PileSpec(), z, out _, (400, 700)); Assert.All(tied, c => { Assert.True(c.Ok, c.Why); Assert.InRange(c.Piles.Count, 1, 2); Assert.True(c.TieM > 90, $"{c.TieM}"); });
        var free = FoundDraw.Caps(p, r, n, feet, new PileSpec(), z, out _); Assert.All(free, c => { Assert.True(c.Ok, c.Why); Assert.True(c.Piles.Count >= 3); Assert.Equal(0, c.TieM); Assert.True(c.H <= 1300, $"{c.H}"); });
        var one = FoundDraw.Caps(p, r, n, feet, new PileSpec(Count: 1), z, out _); Assert.All(one, c => { Assert.False(c.Ok); Assert.Contains("shto tra lidhës", c.Why); Assert.True(c.H <= 1000, $"{c.H}"); });
        // vetëm një kolonë: trau vjen kur ka fqinj me themel
        Assert.False(FoundDraw.Caps(p, r, n, new[] { feet[0] }, new PileSpec(Count: 1), z, out _, (400, 700))[0].Ok);
    }

    /// <summary>Korniza me një pus ashensori në mes: katër mure që mbyllen.</summary>
    static VkProject Lift()
    {
        var p = Frame(); double z = p.Levels.Min(l => l.Elev), t = p.Levels.Where(l => l.Elev > z + 1).Min(l => l.Elev); string b = p.Levels.First(l => l.Elev == z).Id, u = p.Levels.First(l => l.Elev == t).Id; var c = new[] { new P2(1800, 1650), new P2(4200, 1650), new P2(4200, 3850), new P2(1800, 3850) };
        for (int i = 0; i < 4; i++) { var q = c[(i + 1) % 4]; p.Elements.Add(new Element { Id = $"w{i}", Cat = Cat.Wall, Mark = $"M{i + 1}", Type = "MURI 25", B = 250, H = t - z, P1 = new(c[i].X, c[i].Y, z), P2 = new(q.X, q.Y, z), BaseLevel = b, TopLevel = u }); }
        return p;
    }

    [Fact]
    public void Kafazi_merr_nje_pllake_te_vetme_mbi_pilota()
    {
        var p = Lift(); var r = new Urim(); double z = p.Levels.Min(l => l.Elev); var walls = FoundDraw.WallFeet(p, z).ToList(); Assert.Equal(4, walls.Count); var c = Assert.Single(FoundDraw.WallCaps(p, r, FootLoads.Of(p, r), walls, new PileSpec(), z));
        Assert.True(c.Core); Assert.True(c.Ok, c.Why); Assert.Equal(4, c.Piles.Count); Assert.All(walls, w => Assert.Contains(w, c.On)); Assert.All(walls.SelectMany(w => new[] { w.P1.XY, w.P2.XY }), q => Assert.True(Geo.Inside(c.Poly, q) && Geo.DistToPoly(c.Poly, q) >= 250));
        // pilotat jo më afër se 3Ø dhe me skajin e kokës
        for (int i = 0; i < 4; i++) { for (int j = 0; j < i; j++) Assert.True((c.Piles[i] - c.Piles[j]).Len >= 1799); Assert.InRange(Geo.DistToPoly(c.Poly, c.Piles[i]), 449, 700); }
        // te modeli është radier mbi pilota: çdo pilotë një sustë, pa tokë nën pllakë
        int k = 0; var made = FoundDraw.Elements(c, r, z, Enumerable.Range(0, 5).Select(_ => $"f{k++}").ToList()); Assert.StartsWith("Radier", made[0].Type); p.Elements.AddRange(made); PileDesign.Normalize(p); Assert.Equal(4, Assert.Single(PileDemand.Rafts(p)).Piles.Count);
        // trashësi e vogël me dorë: thuhet çfarë nuk kalon; një kokë kolone në rrugë: thuhet edhe ajo
        var q0 = Lift(); var few = Assert.Single(FoundDraw.WallCaps(q0, r, FootLoads.Of(q0, r), FoundDraw.WallFeet(q0, z).ToList(), new PileSpec(Capacity: 60), z)); Assert.False(few.Ok); Assert.NotEmpty(few.Why); Assert.True(few.Piles.Count > 4);
        q0.Elements.Add(new Element { Id = "tjetër", Cat = Cat.Foundation, Type = "KOKË 1P h80", B = 800, Outline = new() { new(4300, 3900, z), new(5200, 3900, z), new(5200, 4800, z), new(4300, 4800, z) } }); Assert.Contains("themel tjetër", FoundDraw.WallCaps(q0, r, FootLoads.Of(q0, r), FoundDraw.WallFeet(q0, z).ToList(), new PileSpec(), z)[0].Why);
    }

    /// <summary>Pllaka e kafazit te një kat me koka pilotash: një fletë e vetme 1:25 vetëm me zonën e vet, jo katër plane të gjithë katit.</summary>
    [Fact]
    public void Pllaka_e_vogel_e_kafazit_del_ne_nje_flete_te_vetme()
    {
        var p = Lift(); var r = new Urim(); double z = p.Levels.Min(l => l.Elev); int k = 0; var c = Assert.Single(FoundDraw.WallCaps(p, r, FootLoads.Of(p, r), FoundDraw.WallFeet(p, z).ToList(), new PileSpec(), z));
        p.Elements.AddRange(FoundDraw.Elements(c, r, z, Enumerable.Range(0, 5).Select(_ => $"f{k++}").ToList()));
        // ndërtesa më e madhe se kafazi: kolona larg, me kokën e vet
        foreach (var (x, y) in new[] { (18000.0, 0.0), (18000, 14000), (0, 14000) })
        {
            p.Elements.Add(new Element { Id = $"k{k}", Cat = Cat.Column, Mark = $"KL{k}", Type = "K40x40", B = 400, H = 400, P1 = new(x, y, z), P2 = new(x, y, z + 3200) });
            p.Elements.Add(new Element { Id = $"h{k++}", Cat = Cat.Foundation, Type = "THEMEL 200x200x60", B = 600, Outline = new() { new(x - 1000, y - 1000, z), new(x + 1000, y - 1000, z), new(x + 1000, y + 1000, z), new(x - 1000, y + 1000, z) } });
        }
        p.Grids.Clear(); p.Grids.Add(new Grid { Name = "1", A = new(0, -2000), B = new(0, 16000) }); p.Grids.Add(new Grid { Name = "2", A = new(18000, -2000), B = new(18000, 16000) }); p.Grids.Add(new Grid { Name = "A", A = new(-2000, 0), B = new(20000, 0) }); p.Grids.Add(new Grid { Name = "B", A = new(-2000, 14000), B = new(20000, 14000) });
        var log = new List<string>(); Pipeline.Detail(p, r, log); log.Clear(); var all = Pipeline.SlabSheets(p, r, log, 1, 1, null, "K-TH"); var s = all.FirstOrDefault(x => x.Title.Contains("PLLAKËS SË KAFAZIT")); Assert.True(s is not null, string.Join("; ", all.Select(x => x.Title)));
        Assert.Equal(Formats.A2H, s!.Format); Assert.StartsWith("1:25", s.Scales); Assert.DoesNotContain(s.Warnings, w => w.Contains("nuk nxë")); Assert.DoesNotContain(all, x => x.Title.StartsWith("RADIERI:")); Assert.Contains(s.Content.Items.OfType<Text>(), t => t.S.StartsWith("DETAJ – SKAJI"));
        // të dyja rrjetat në fletë, vetëm akset më afër pllakës, dhe asnjë kolonë tjetër e katit
        var t = s.Content.Items.OfType<Text>().Select(x => x.S).ToList(); Assert.Equal(2, t.Count(x => x.Contains("DREJTIMET X DHE Y"))); Assert.Contains("1", t); Assert.Contains("A", t); Assert.DoesNotContain("B", t); Assert.DoesNotContain(t, x => x.StartsWith("KL"));
        // kuotat: aksi–faqe–faqe dhe qendrat e pilotave
        double b0 = c.Poly.Min(q => q.X), b1 = c.Poly.Max(q => q.X); var dims = s.Content.Items.OfType<Dim>().Select(q => q.Value).ToList(); foreach (double v in new[] { b1 - b0, b0, c.Piles.Max(q => q.X) - c.Piles.Min(q => q.X) }) Assert.True(dims.Contains(Num.Cm5(v)), $"{Num.Cm5(v)} te {string.Join(" ", dims)}");
        // dritarja live e pllakës nxjerr të njëjtën fletë
        var live = Components.Sheets(p, r, "themeli", "f0", null, log); Assert.Contains(live, x => x.Format == Formats.A2H && x.Title == s.Title);
    }

    [Fact]
    public void Muret_pa_themel_thuhen_te_themelet_nen_kolona()
    {
        var s = new PlanSession(Lift(), new PlanFile(), null, new Urim()); var e = new PlanEditor(s, s.Live.Levels.MinBy(l => l.Elev)!); e.OpenFound(); e.SetTool(PlanTool.Found); e.FoundMode = FoundMode.Pads; e.Move(new P2(-9000, -9000), 50);
        Assert.Contains(e.Drawing().Checks, x => x.Name == "Mure ende pa themel" && x.Value == "4" && x.Soft); e.FoundMode = FoundMode.WallCaps; e.Move(new P2(-9000, -9000), 50); var (ck, _, sum) = e.Drawing(); Assert.StartsWith("pllakë mbi pilota h=", sum); Assert.Contains(ck, x => x.Name == "Tërmeti te kafazi" && x.Soft);
        e.Key("Enter"); Assert.Equal(5, s.Live.Of(Cat.Foundation).Count()); e.FoundMode = FoundMode.Pads; e.Move(new P2(-9000, -9000), 50); Assert.DoesNotContain(e.Drawing().Checks, x => x.Name.Contains("pa themel"));
    }

    [Fact]
    public void Themeli_i_vecuar_mban_mbi_toke()
    {
        var p = Frame(); var r = new Urim(); double z = p.Levels.Min(l => l.Elev); var pads = FoundDraw.Pads(p, r, FootLoads.Of(p, r), FoundDraw.Feet(p, z), new PadSpec(2000, 2000, 500), z, out _); int k = 0; foreach (var c in pads) p.Elements.Add(FoundDraw.Make(c, $"f{k++}", z));
        PileDesign.Normalize(p); var m = StructModel.Of(p, r); Assert.Equal(0, m.Piles); Assert.Equal(4 * 4 * r.SoilKs, m.Springs.Values.Sum(), 0); Assert.Empty(m.Fixed);
    }

    /// <summary>
    /// Shiriti nën murin me kolona është aq i gjerë sa kolonat të rrinë mbi të me 10 cm anash; kur themeli i vizatuar është më i ngushtë se kolona, thuhet.
    /// </summary>
    [Theory]
    [InlineData(700, 500, 0), InlineData(500, 800, 0), InlineData(400, 400, 0), InlineData(500, 700, 150)]
    public void AStripIsWideEnoughForTheColumnsOfItsWall(double b, double h, double off)
    {
        Element K(string id, double y) => new() { Id = id, Cat = Cat.Column, Mark = id, B = b, H = h, P1 = new(off, y, -3000), P2 = new(off, y, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE" };
        var w = new Element { Id = "W", Cat = Cat.Wall, Mark = "MP-1", Type = "MUR BAZAMENTI 25", B = 250, H = 3000, P1 = new(0, 0, -3000), P2 = new(0, 12000, -3000), BaseLevel = "THEMELI", TopLevel = "PERDHE" };
        var p = new VkProject { Levels = { new Level { Name = "THEMELI", Elev = -3000 }, new Level { Name = "PERDHE", Elev = 0 } }, Elements = { w, K("K1", 0), K("K2", 6000), K("K3", 12000) } };
        var r = new Urim(); var s = Assert.Single(FoundDraw.Strips(p, r, FootLoads.Of(p, r), new[] { w }, new PadSpec(), -3000)); double need = 2 * (b / 2 + off + 100);
        Assert.True(s.B >= Math.Max(550, need) - 1, $"{s.B} < {need}"); Assert.True(s.B < Math.Max(550, need) + 100, $"{s.B}");
        foreach (var q in p.Of(Cat.Column).SelectMany(Beams.ColumnFootprint)) Assert.True(Geo.Inside(s.Poly, q), $"{q}");
        p.Elements.Add(FoundDraw.Make(s, "F", -3000)); Assert.DoesNotContain(Pipeline.ModelWarnings(p, r), x => x.Contains("jashtë themelit") || x.Contains("pa themel"));
        // i njëjti shirit 30 cm i gjerë: kolonat dalin prej tij
        p.Elements.RemoveAll(e => e.Id == "F"); p.Elements.Add(new Element { Id = "F", Cat = Cat.Foundation, Mark = "F", Type = "THEMEL SHIRIT 30x50", B = 500, BaseLevel = "THEMELI", Outline = { new(-150, -700, -3000), new(150, -700, -3000), new(150, 12700, -3000), new(-150, 12700, -3000) } });
        // kolona me qendrën jashtë konturës nuk ka fare themel
        Assert.Contains(Pipeline.ModelWarnings(p, r), x => x.Contains(off > 0 ? "3 kolona pa themel: " : "3 kolona dalin jashtë themelit: ") && new[] { "K1", "K2", "K3" }.All(x.Contains));
    }
}
