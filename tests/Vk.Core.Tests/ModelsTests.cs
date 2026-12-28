using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Të gjitha modelet e kolonave (Demo.Models): armimi i gjeneruar kalon kontrollin.</summary>
public class ModelsTests
{
    static readonly Urim R = Urim.Default;

    static (VkProject P, List<ElementCheck> Checks, List<string> Log) Run(ManualFile? m = null)
    {
        var p = Demo.Models();
        var log = new List<string>();
        Pipeline.Detail(p, R, log, m);
        return (p, Checker.Run(p, R), log);
    }

    [Fact]
    public void AllModelsPass()
    {
        var (_, ch, _) = Run();
        var cols = ch.Where(c => c.Cat == Cat.Column).ToList();
        Assert.Equal(119, cols.Count);
        Assert.All(cols, c => Assert.True(c.Status == Status.Ok, $"{c.Where} {c.Level} {c.Section}: {c.Need}"));
        // çdo formë ka dalë me emrin e saj
        foreach (var lbl in new[] { "Ø60", "Ø50", "ovale 150x50", "L 80x80/30", "T 100x70/30", "+ 90x90/30", "6-këndësh 60", "8-këndësh 70",
                                  "L 60° 100/100/30", "L 120° 90/90/30", "L 135° 90/90/30", "L 120° 100/80/25-35",
                                  "e zbrazët 120x120/25", "60x60+HEB300", "50x50+HEB300" })
            Assert.Contains(cols, c => c.Section == lbl);
    }

    /// <summary>Me NEd nga MIDAS: νd ≤ 0.65 dhe α·ωwd në zonën kritike të bazës kontrollohen dhe kalojnë.</summary>
    [Fact]
    public void AxialLoadAndFullConfinement()
    {
        var (p, ch, _) = Run();
        var cols = ch.Where(c => c.Cat == Cat.Column && c.HasRebar).ToList();
        Assert.All(cols, c => Assert.Contains(c.Lines, l => l.Name.StartsWith("νd") && l.Ok));
        // çelik–beton: ngujimi sipas EN 1998-1 7.6, jo α·ωwd i betonit
        var bases = cols.Where(c => c.Level == "THEMELI" && !c.Section.Contains("+HE")).ToList();
        Assert.NotEmpty(bases);
        Assert.All(bases, c => Assert.Contains(c.Lines, l => l.Name.StartsWith("α·ωwd") && l.Ok));
    }

    /// <summary>
    /// Kolona rrethore me spirale (F/1): stafat janë "spirale", një copë për zonë (jo Count copa), gjatësia ≥ spirat ×
    /// perimetri + 1.5 spira në skaje, αs = 1 − s/2D0; spiralja del nga rrotulla, jashtë shufrave 12 m.
    /// </summary>
    [Fact]
    public void SpiralColumn()
    {
        var (p, ch, _) = Run();
        var r = R.For(p.Info);
        var s = Columns.Stacks(p, r).Single(x => x.Storeys[0].Col.Type == "K rreth spirale");
        foreach (var st in s.Storeys)
        {
            Assert.NotEmpty(st.Stirrups);
            Assert.All(st.Stirrups, x => Assert.Equal("spirale", x.Shape));
            double turn = st.Stirrups[0].CurveLength;
            double need = st.Stirrups.Sum(x => x.Count) * turn + 2 * r.SpiralEndTurns * turn;
            Assert.True(st.Stirrups.Sum(x => x.BarLength) >= need - 10);
            Assert.All(st.Stirrups, x => Assert.Equal(1, x.Pieces));
        }
        var c0 = ch.Single(c => c.Cat == Cat.Column && c.Where == "F/1" && c.Level == "THEMELI");
        Assert.Contains(c0.Lines, l => l.Name.StartsWith("Spirale e vazhdueshme") && l.Ok);
        var a = c0.Lines.Single(l => l.Name.StartsWith("α·ωwd"));
        Assert.Contains("α = 1.00·0.9", a.Name);                      // spirale: 1 − s/2D0, jo (1 − s/2D0)²
        var g = Columns.Group(Columns.Stacks(p, r)).Single(x => x.Rep.Storeys[0].Col.Type == "K rreth spirale");
        var pieces = Vk.Core.Schedule.Cutting.PiecesOf(new[] { g });
        Assert.All(pieces.Where(x => g.Positions.Single(q => $"{g.Mark}-{q.Nr}" == x.Label).Shape == "spirale"), x => Assert.True(x.Coil));
        var plans = Vk.Core.Schedule.Cutting.Optimize(pieces);
        Assert.True(plans.Sum(x => x.CoilM) > 0);
        Assert.DoesNotContain(plans.SelectMany(x => x.Patterns).SelectMany(x => x.Parts), x => x.Piece.Coil);
    }

    /// <summary>
    /// Kolona që nis te skaji i traut, 60 cm larg kolonës poshtë: mbështetja është trau (asgjë tjetër nuk është poshtë saj), jo themeli.
    /// </summary>
    [Fact]
    public void Column_at_the_end_of_a_beam_stands_on_that_beam_when_nothing_else_is_below()
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 3; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        p.Elements.Add(MiniFrame.Col("K1", 0, 0, 0, 500, 800)); p.Elements.Add(MiniFrame.Col("K2", 6000, 0, 0, 500, 800)); p.Elements.Add(MiniFrame.Beam("T1", 0, 0, 6000, 0, 1, 600, 600)); p.Elements.Add(MiniFrame.Col("K3", 600, 0, 1, 500, 800));
        var r = MiniFrame.R; var all = Columns.Stacks(p, r); var s = all.Single(x => x.Storeys[0].Z0 > 2000); Assert.True(s.OnTransferBeam); Assert.Equal(2400, s.FoundBot, 0);
        Assert.Equal(3, all.Count); Assert.All(all.Where(x => x != s), x => Assert.Equal("themel", x.SupportKind));
    }

    /// <summary>Kolona 40x50 që nis mbi murin e bazamentit 25 cm: rresht i kuq; mbi murin 60 cm shufrat hyjnë; e zgjatur deri te themeli nuk ka rresht.</summary>
    [Fact]
    public void Column_that_starts_on_a_basement_wall_is_red_until_it_goes_down_to_the_foundation()
    {
        VkProject Of(double t, bool down)
        {
            var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 3; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
            p.Elements.Add(new Element { Id = "M", Cat = Cat.Wall, Mark = "M1", B = t, H = 3000, P1 = new P3(-4000, 0, 0), P2 = new P3(4000, 0, 0) });
            p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, B = 200, Outline = new() { new(-4000, -300, 3000), new(4000, -300, 3000), new(4000, 5000, 3000), new(-4000, 5000, 3000) } });
            if (down) p.Elements.Add(MiniFrame.Col("K1", 0, 0, 0, 400, 500)); p.Elements.Add(MiniFrame.Col("K1", 0, 0, 1, 400, 500)); return p;
        }
        List<CheckLine> Lines(double t, bool down) => MiniFrame.Run(Of(t, down), MiniFrame.R).Checks.Where(c => c.Cat == Cat.Column).SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Kolona nis mbi murin")).ToList();
        var a = Assert.Single(Lines(250, false)); Assert.False(a.Ok); Assert.Contains("M1 t = 25 cm", a.Name); Assert.Contains("jashtë murit", a.Value);
        Assert.True(Assert.Single(Lines(600, false)).Ok); Assert.Empty(Lines(250, true));
    }

    /// <summary>
    /// Kolonë mbi tra transferues: mbështetja është trau 50x90 (FoundTop/FoundBot nga trau), ankorimi kontrollohet
    /// në tra dhe del rreshti EC8 4.2.3.3; fleta shkruan "TRA TRANSFERUES".
    /// </summary>
    [Fact]
    public void ColumnOnTransferBeam()
    {
        var (p, ch, _) = Run();
        var r = R.For(p.Info);
        var s = Columns.Stacks(p, r).Single(x => x.Storeys[0].Col.Type == "K mbi tra transferues");
        Assert.True(s.OnTransferBeam);
        Assert.Equal(Cat.Beam, s.Foundation!.Cat);
        Assert.Equal(s.Storeys[0].Z0, s.FoundTop, 1);
        Assert.Equal(900, s.FoundTop - s.FoundBot, 1);
        Assert.Equal("KATI 1", s.Storeys[0].BaseName);
        var c0 = ch.Single(c => c.Cat == Cat.Column && c.At.X == 10500 && c.Level == "KATI 1");
        Assert.Equal(Status.Ok, c0.Status);
        Assert.Contains(c0.Lines, l => l.Name.StartsWith("Ankorimi në traun transferues") && l.Ok);
        Assert.Contains(c0.Lines, l => l.Ref.StartsWith("EC8 4.2.3.3") && l.Ok);
        Assert.DoesNotContain(c0.Lines, l => l.Name == "Ankorimi në themel");
        // kolonat e tjera nuk janë mbi tra
        Assert.All(Columns.Stacks(p, r).Where(x => x != s && x.Storeys[0].Col.Type != "K mbi tra transferues"), x => Assert.False(x.OnTransferBeam));
        var all = Columns.Stacks(p, r);
        var g = Columns.Group(all).Single(x => x.Rep.OnTransferBeam);
        var sheet = Vk.Core.Drawing.ColumnSheet.Make(p, g, all, r, "K-K-99");
        Assert.Contains(sheet.Content.Items.OfType<Vk.Core.Drawing.Text>(), t => t.S.StartsWith("TRA TRANSFERUES 50x90"));
    }

    /// <summary>
    /// Kolona e pjerrët 10° (G/1, dy katet e para): një kolonë e vetme, shufrat ndjekin boshtin (gjatësia = H/cosθ,
    /// kthim te soleta ku bëhet vertikale), stafat horizontale ndjekin boshtin dhe hapi kontrollohet sipas boshtit s/cosθ.
    /// </summary>
    [Fact]
    public void InclinedColumn()
    {
        var (p, ch, _) = Run();
        var r = R.For(p.Info);
        var s = Columns.Stacks(p, r).Single(x => x.Storeys[0].Col.Type == "K e pjerrët 10°");
        Assert.True(s.Inclined);
        Assert.Equal(5, s.Storeys.Count);
        Assert.Equal(10, s.Storeys[0].ThetaDeg, 1);
        Assert.Equal(10, s.Storeys[1].ThetaDeg, 1);
        Assert.False(s.Storeys[2].Inclined);
        double ct = s.Storeys[0].CosTheta;
        // boshti: qendra në majë të katit 2 = baza + ΣH·tan10°
        Assert.Equal(s.At.X + (3900 + 3200) * Math.Tan(10 * Math.PI / 180), s.AxisAt(s.Storeys[1].Z1).X, 1);
        // shufrat e katit të parë: brinja kryesore ndjek boshtin (në koordinatat e boshtit vertikale), gjatësia e vërtetë = Δz/cosθ
        var st0 = s.Storeys[0];
        foreach (var x in st0.Long)
        {
            int i = Enumerable.Range(1, x.Curve.Count - 1).OrderByDescending(k => (x.Curve[k] - x.Curve[k - 1]).Len).First();
            var a = x.Curve[i - 1]; var b = x.Curve[i];
            Assert.Equal(Math.Abs(b.Z - a.Z) / ct, (b - a).Len, 0);
            var la = s.Local(a); var lb = s.Local(b);
            Assert.Equal(la.X, lb.X, 0); Assert.Equal(la.Y, lb.Y, 0);
            Assert.Equal(0, x.BarLength % r.LengthStep, 3);
            Assert.True(x.BarLength >= x.CurveLength - 0.5);
        }
        // shufrat e katit 2 (KATI 1) kthehen te soleta e KATI 2 ku kolona bëhet vertikale
        var st1 = s.Storeys[1];
        var z2 = st1.Z1;
        Assert.Contains(st1.Long, x => x.Curve.Any(q => Math.Abs(q.Z - z2) < 1) && x.Curve.Max(q => q.Z) > z2 + 100);
        // stafat ndjekin boshtin: zhvendosja nga e para te e fundit = Δz·tan10°
        foreach (var x in st0.Stirrups.Where(x => x.Count > 1))
            Assert.Equal(x.Dist.Z * Math.Tan(10 * Math.PI / 180), x.Dist.XY.Dot(s.Ux), 1);
        // kontrolli: rreshti i kolonës së pjerrët dhe hapi në zonën kritike sipas boshtit
        foreach (var lvl in new[] { st0.BaseName, st1.BaseName })
        {
            var c = ch.Single(e => e.Cat == Cat.Column && e.Where == "G/1" && e.Level == lvl);
            Assert.Equal(Status.Ok, c.Status);
            Assert.Contains(c.Lines, l => l.Name.StartsWith("Kolona e pjerrët θ = 10.0°") && l.Ok);
            var crit = c.Lines.Single(l => l.Name.StartsWith("Hapi i stafave në zonën kritike"));
            double vert = st0.Stirrups.Max(x => x.Spacing);
            Assert.True(double.Parse(crit.Value.Split(' ')[0]) >= Math.Round(st0.Stirrups.Where(x => x.Spacing > 0).Min(x => x.Spacing) / ct) - 1);
        }
        Assert.DoesNotContain(ch.Single(e => e.Cat == Cat.Column && e.Where == "G/1" && e.Level == s.Storeys[2].BaseName).Lines,
                              l => l.Name.StartsWith("Kolona e pjerrët"));
        // fleta: pamja e pjerrët me këndin dhe kthimin në tabelë
        var all = Columns.Stacks(p, r);
        var g = Columns.Group(all).Single(x => x.Rep.Inclined);
        var sheet = Vk.Core.Drawing.ColumnSheet.Make(p, g, all, r, "K-K-99");
        var texts = sheet.Content.Items.OfType<Vk.Core.Drawing.Text>().Select(t => t.S).ToList();
        Assert.Contains(texts, t => t == "θ = 10.0°");
        Assert.Contains(texts, t => t.StartsWith("kthim 10° te soleta"));
        Assert.Contains(sheet.Notes, n => n.StartsWith("Kolona e pjerrët θ = 10.0°"));
    }

    /// <summary>
    /// Kolona me konsol (H/1, EC2 6.5 + J.3): konsola +x, maja +2.90, bc = 50, hc = 60, ho = 35, lc = 40, ac = 25,
    /// FEd = 350 kN, HEd = 70 kN, C30/37 (fcd = 20, ν' = 0.88), B500 (fyd = 434.8), mbulesa 30, lidhëse Ø8.
    /// Llogaritja me dorë:
    ///   ac = 250 ≤ 0.5·hc = 300 → lidhëse horizontale (J.3(2)); aH = 30 + 16/2 = 38, d = 600 − 38 = 562
    ///   M = 350·250 + 70·38 = 90 160 kNmm; zNode = (562 + √(562² − 2·90 160 000/(500·0.88·20)))/2 = 552.7
    ///   z0 = min(552.7, 0.9·562 = 505.8) = 505.8; tanθ = 505.8/250 = 2.02 (1.0…2.5)
    ///   Ftd = 350·250/505.8 + 70·(1 + 38/505.8) = 173.0 + 75.3 = 248.3 kN; As = 248 260/434.78 = 571 mm²
    ///   → 2 laqe Ø16 = 4·201 = 804 mm²; lidhëse ≥ 0.25·804 = 201 mm² → 3 StØ8 (302 mm²) brenda 2/3·d = 375
    ///   pllaka 500x120: σ = 350 000/60 000 = 5.8 ≤ 0.85·0.88·20 = 15.0 MPa.
    /// </summary>
    [Fact]
    public void CorbelColumn()
    {
        var (p, ch, log) = Run();
        var r = R.For(p.Info);
        var s = Columns.Stacks(p, r).Single(x => x.Storeys[0].Col.Type == "K me konsol");
        var st = s.Storeys[0];
        var c = Assert.Single(st.Col.Corbels);
        Assert.All(s.Storeys.Skip(1), t => Assert.Empty(t.Col.Corbels));

        var d = CorbelDesign.Design(c, st.Sec, p.Info.CoverColumn, r, 16, 8, r.StirrupDia, 20);
        Assert.True(d.Horizontal);
        Assert.Equal(562, d.D, 1);
        Assert.Equal(552.7, d.ZNode, 1);
        Assert.Equal(505.8, d.Z0, 1);
        Assert.Equal(2.02, d.TanTheta, 2);
        double ftd = 350.0 * 250 / (0.9 * 562) + 70 * (1 + 38 / (0.9 * 562));
        Assert.Equal(248.3, ftd, 1);
        Assert.Equal(ftd, d.Ftd, 3);
        Assert.Equal(571, d.AsReq, 0);
        Assert.Equal(5.83, d.SigmaPlate, 2);
        Assert.Equal(14.96, d.SigmaPlateRd, 2);

        // hekuri: 2 laqe Ø16 (lak, pjesa "Tjetër"), 3 lidhëse horizontale Ø8 të mbyllura; gjatësitë 5 cm, ≤ 12 m
        var ties = st.Other.Where(x => x.Shape == "lak").ToList();
        Assert.Equal(2, ties.Count);
        Assert.All(ties, x => { Assert.Equal(16, x.Dia); Assert.Equal(0, x.Length % 50, 3); Assert.True(x.Length <= 12000); });
        Assert.All(ties, x => Assert.Equal(BarRole.Other, x.Role));
        var links = st.Other.Where(x => x.Partition == ColumnDetailer.CorbelPartition && x.Role == BarRole.Stirrup).ToList();
        Assert.Equal(3, links.Sum(x => x.Count));
        Assert.All(links, x => Assert.Equal(8, x.Dia));
        // krahët e laqeve nuk prekin shufrat e kolonës
        var bars = Columns.BarsAt(s, st, c.Top - 100).Select(b => b.At.Y).ToList();
        foreach (var t in ties)
            foreach (var q in t.Curve.Select(s.Local))
                Assert.All(bars, y => Assert.True(Math.Abs(q.Y - y) >= (16 + 20) / 2.0 - 0.5, $"krahu në y = {q.Y:0} prek shufrën në {y:0}"));

        // kontrolli: rreshtat e konsolës kalojnë, me rregullin k1 (jo k2)
        var e = ch.Single(x => x.Cat == Cat.Column && x.Where == "H/1" && x.Level == st.BaseName);
        var lines = e.Lines.Where(l => l.Name.StartsWith("Konsola +x")).ToList();
        Assert.True(lines.Count >= 9);
        Assert.All(lines, l => Assert.True(l.Ok, $"{l.Name}: {l.Value} {l.Limit}"));
        Assert.Contains(lines, l => l.Ref == "EC2 J.3(2)" && l.Name.Contains("k1"));
        Assert.DoesNotContain(lines, l => l.Name.Contains("k2"));
        Assert.Contains(lines, l => l.Ref == "EC2 6.5.4(4)b");
        Assert.Contains(lines, l => l.Ref.StartsWith("EC2 J.3(4)") && l.Name.StartsWith("Konsola +x (+2.90): ankorimi"));
        Assert.Contains(log, l => l.Contains("konsola +x") && l.Contains("2 lak Ø16"));

        // fleta: pamja anash (+x), emri i konsolës, plani 1:20, laku në tabelë me kodin
        var all = Columns.Stacks(p, r);
        var g = Columns.Group(all).Single(x => x.Rep.Storeys[0].Col.Corbels.Count > 0);
        Assert.False(Vk.Core.Drawing.ColumnSheet.ViewAlongV(g.Rep));
        var sheet = Vk.Core.Drawing.ColumnSheet.Make(p, g, all, r, "K-K-99");
        var texts = sheet.Content.Items.OfType<Vk.Core.Drawing.Text>().Select(t => t.S).ToList();
        Assert.Contains(texts, t => t == $"KONSOLA {g.Mark}-K");
        Assert.Contains(texts, t => t == $"KONSOLA {g.Mark}-K – PLANI");
        Assert.Contains(texts, t => t == "FEd = 350 kN");
        Assert.Contains(sheet.Notes, n => n.StartsWith($"Konsola {g.Mark}-K"));
        Assert.Contains(g.Positions, q => q.Sample.Shape == "lak" && q.Code == "99" && q.Note.StartsWith("krahët ↓"));
    }

    /// <summary>
    /// Të voglat në fletë: grepat e stafave alternohen (në të dhëna dhe shënim te prerja), brinjët e skicave në 5 mm,
    /// mbivendosja e rrethit "praktikë", kolona opsionale "Kodi" BS 8666.
    /// </summary>
    [Fact]
    public void SheetDetails()
    {
        var (p, _, _) = Run();
        var r = R.For(p.Info);
        var all = Columns.Stacks(p, r);
        var groups = Columns.Group(all);
        var hoop = all.SelectMany(x => x.Storeys).SelectMany(t => t.Stirrups).First(x => x.Shape == "stafe");
        Assert.True(hoop.HooksAlternate);
        Assert.Equal(new[] { 0, 1, 2, 3, 0 }, Enumerable.Range(0, 5).Select(k => hoop.HookCorner(k, 4)));
        Assert.All(all.SelectMany(x => x.Storeys).SelectMany(t => t.Stirrups).Where(x => x.IsSpiral), x => Assert.False(x.HooksAlternate));
        Assert.Equal("34", Num.Cm5(342)); Assert.Equal("34.5", Num.Cm5(347)); Assert.Equal("420", Num.Cm5(4200));
        var g = groups.First(x => x.Rep.Storeys[0].Sec.IsRect);
        var sheet = Vk.Core.Drawing.ColumnSheet.Make(p, g, all, r, "K-K-98");
        var texts = sheet.Content.Items.OfType<Vk.Core.Drawing.Text>().Select(t => t.S).ToList();
        Assert.Contains("grepat alternohen në qoshe", texts);
        Assert.DoesNotContain("Kodi", texts);
        var round = groups.First(x => x.Rep.Storeys.Any(t => t.Stirrups.Any(y => y.Shape == "rreth")));
        Assert.Contains(Vk.Core.Drawing.ColumnSheet.Make(p, round, all, r, "K-K-97").Notes, n => n.Contains("praktikë") && n.Contains("25Ø"));
        // kodi BS 8666: stafa 51, rreth 75, spirale 77, drejt 00, me kthesë (pa këmbë) 26
        Assert.Equal("51", Columns.ShapeCode(hoop));
        Assert.Equal("00", Columns.ShapeCode(new RebarSet { Curve = new() { new P3(0, 0, 0), new P3(0, 0, 3000) } }));
        Assert.Equal("26", Columns.ShapeCode(new RebarSet { Shape = "kthese", Curve = new() { new P3(0, 0, 0), new P3(0, 0, 3000), new P3(25, 0, 3150), new P3(25, 0, 4200) } }));
        Assert.Equal("11", Columns.ShapeCode(new RebarSet { Shape = "L", Curve = new() { new P3(0, 0, 0), new P3(0, 0, 3000), new P3(300, 0, 3000) } }));
        var rc = new Urim { ShapeCodes = true }.For(p.Info);
        var withCodes = Vk.Core.Drawing.ColumnSheet.Make(p, g, all, rc, "K-K-96");
        Assert.Contains("Kodi", withCodes.Content.Items.OfType<Vk.Core.Drawing.Text>().Select(t => t.S));
    }

    /// <summary>L me kënd jo 90°: njihet si L e pjerrët, çdo krah ka stafën e vet (trapez α / 180° − α) dhe çdo shufër mbahet.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(135)]
    public void SkewedLGetsArmHoops(double alpha)
    {
        double ar = alpha * Math.PI / 180, t = 300, l = 900;
        var u2 = new P2(Math.Cos(ar), Math.Sin(ar)); var n2 = u2.Perp * -1;
        double sI = (t + t * Math.Cos(ar)) / Math.Sin(ar);
        var pts = new List<P2> { new(0, 0), new(l, 0), new(l, t), new(sI, t), u2 * l + n2 * t, u2 * l };
        var sec = Section.FromOutline(pts);
        Assert.NotNull(sec.Arms);
        Assert.Equal(alpha, sec.Angle, 1);
        Assert.StartsWith($"L {alpha:0}°", sec.Label);
        Assert.Equal(t, sec.MinThickness, 1);
        // rrotulluar në plan mbetet e njëjta L
        var rot = Section.FromOutline(pts.Select(p => p.Rot(0.4) + new P2(100, 50)).ToList());
        Assert.Equal(alpha, rot.Angle, 1);

        double cover = 30;
        var b = SectionDesign.Design(sec, 0, cover, R);
        var arms = b.Hoops.Where(h => h.Kind == "krah").ToList();
        Assert.Equal(2, arms.Count);
        foreach (var h in arms)
        {
            var ang = Enumerable.Range(0, 4).Select(i =>
            {
                var c = h.Corners; var u = (c[(i + 3) % 4] - c[i]).Unit; var v = (c[(i + 1) % 4] - c[i]).Unit;
                return Math.Round(Math.Acos(Math.Clamp(u.Dot(v), -1, 1)) * 180 / Math.PI);
            }).OrderBy(x => x).ToList();
            Assert.Equal(new[] { Math.Min(alpha, 180 - alpha), 90, 90, Math.Max(alpha, 180 - alpha) }, ang);
        }
        // shufër në çdo qoshe, çdo shufër e mbajtur, largësia ≤ 200 mm sipas perimetrit
        double a = cover + R.StirrupDia + b.Dia / 2.0;
        Assert.All(sec.Inset(a), v => Assert.Contains(b.Pos, p => (p - v).Len < 2));
        Assert.All(b.Pos, p => Assert.True(Restraint.IsHeld(p, b.Dia, b.Hoops, R.StirrupDia), $"{alpha}°: shufra {p} e lirë"));
        var ord = b.Pos.OrderBy(sec.PerimeterParam).ToList();
        for (int i = 0; i < ord.Count; i++) Assert.True((ord[(i + 1) % ord.Count] - ord[i]).Len <= R.MaxRestrained + 5);
    }

    /// <summary>
    /// EC8 5.6.3(3)(4): në mbivendosjen mbi soletë hapi i stafave ≤ min(h/4; 100) në gjithë gjatësinë e saj,
    /// dhe Ast ≥ s·dbL/50; kati i parë (këmbë në themel) s'ka mbivendosje.
    /// </summary>
    [Fact]
    public void LapZoneStirrupsFollowEc8()
    {
        var (p, ch, _) = Run();
        foreach (var s in Columns.Stacks(p, R))
            for (int i = 0; i < s.Storeys.Count; i++)
            {
                var st = s.Storeys[i];
                var c = ch.Single(x => x.Cat == Cat.Column && x.Where == s.Where && x.Level == st.BaseName);
                var lz = Columns.LapZone(s, i);
                if (i == 0) { Assert.Null(lz); continue; }
                // Objekti D: copat që vazhdojnë drejt mbivendosen në mes të katit (testi në RulesTests); mbi soletë
                // mbivendosje ka vetëm ku fillojnë shufra (reduktim, ndryshim Ø, kolonë me kthesë)
                if (lz is null)
                {
                    Assert.Contains(s.Storeys.SelectMany(t => t.Long), x => x.Group > 0);
                    Assert.DoesNotContain(s.Storeys.SelectMany(t => t.Long), x => Math.Abs(x.Curve.Min(q => q.Z) - st.Z0) < 300);
                    continue;
                }
                var (top, dbl) = lz!.Value;
                Assert.True(top - st.Z0 >= R.Lap(dbl) - 1, $"{s.Where} {st.BaseName}: mbivendosja {top - st.Z0:0} < l0");
                double lim = Math.Min(st.Sec.MinDim / 4, 100);   // h = përmasa më e vogël e prerjes (e zbrazëta: e jashtme)
                // stafat nga soleta deri në majë të mbivendosjes
                var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, x.Count).Select(k => x.Curve.Min(q => q.Z) + x.Offset(k).Z))
                                    .Distinct().OrderBy(z => z).ToList();
                Assert.True(zs[0] - st.Z0 <= R.FirstStirrup + 1);
                var inLap = zs.Where(z => z <= top + lim).ToList();
                Assert.True(inLap.Max() >= top - 1, $"{s.Where} {st.BaseName}: stafat e mbivendosjes mbarojnë në {inLap.Max() - st.Z0:0} < {top - st.Z0:0}");
                for (int k = 1; k < inLap.Count; k++)
                    Assert.True(inLap[k] - inLap[k - 1] <= lim + 1, $"{s.Where} {st.BaseName}: hapi {inLap[k] - inLap[k - 1]:0} > {lim:0} në mbivendosje");
                Assert.Contains(c.Lines, l => l.Name.StartsWith("Hapi i stafave në mbivendosje") && l.Ok);
                Assert.Contains(c.Lines, l => l.Name.StartsWith("Stafa në mbivendosje") && l.Ok);
            }
    }

    [Fact]
    public void EccentricReductionStopsAndAddsStarters()
    {
        var (p, ch, log) = Run();
        Assert.Contains(log, l => l.Contains("A/2") && l.Contains("ankera"));
        var s = Columns.Stacks(p, R).Single(k => k.Where == "A/2");
        var lower = s.Storeys[2]; var upper = s.Storeys[3];
        // poshtë: shufrat e faqes së brendshme mbyllen me kthim (L), të faqes në fasadë kthehen (kthesë kontakti)
        Assert.Contains(lower.Long, x => x.Shape == "L");
        Assert.Contains(lower.Long, x => x.Shape == "kthese");
        // sipër: ankera të drejtë l0 poshtë + l0 sipër soletës
        var starters = upper.Long.Where(x => x.Comment.Contains("ankera")).ToList();
        Assert.NotEmpty(starters);
        double l0 = R.Lap(starters[0].Dia);
        Assert.All(starters, x => Assert.Equal(2 * l0, x.Curve.Max(q => q.Z) - x.Curve.Min(q => q.Z), 1));
        var c3 = ch.Single(c => c.Where == "A/2" && c.Level == upper.BaseName);
        Assert.Contains(c3.Lines, l => l.Name.StartsWith("Ankorimi i ankerave") && l.Ok);
    }

    [Fact]
    public void ConcentricReductionCranks()
    {
        var (p, ch, _) = Run();
        var s = Columns.Stacks(p, R).Single(k => k.Where == "A/1");
        // 60 → 50: zhvendosja e faqes 50 mm ≤ 75 → kthesë 1:6, pa ndalim
        Assert.All(s.Storeys[1].Long.Where(x => !x.Comment.Contains("ankera")), x => Assert.Equal("kthese", x.Shape));
        var c = ch.Single(c => c.Where == "A/1" && c.Level == s.Storeys[1].BaseName);
        Assert.Contains(c.Lines, l => l.Name.StartsWith("Kthesa e shufrave") && l.Ok);
    }

    [Fact]
    public void CircleHoopsAreLappedRings()
    {
        var (p, _, _) = Run();
        var s = Columns.Stacks(p, R).Single(k => k.Where == "A/3");
        var ring = s.Storeys[0].Stirrups.First(x => x.Shape == "rreth");
        double d0 = 600 - 2 * p.Info.CoverColumn - R.StirrupDia;
        double expect = Num.Up(Math.PI * d0 + SectionDesign.CircleLap(R.StirrupDia) + 2 * R.StirrupHook(R.StirrupDia), R.LengthStep);
        Assert.Equal(expect, ring.Length, 0);
    }

    [Fact]
    public void ShapeChangeGetsStartersWithFoot()
    {
        var (p, ch, log) = Run();
        Assert.Contains(log, l => l.Contains("C/1") && l.Contains("Ø60"));
        var s = Columns.Stacks(p, R).Single(k => k.Where == "C/1");
        Assert.Contains(s.Storeys[2].Long, x => x.Comment.Contains("ankera"));
        Assert.All(ch.Where(c => c.Where == "C/1"), c => Assert.Equal(Status.Ok, c.Status));
    }

    [Fact]
    public void ManualCountOnCircle()
    {
        var m = new ManualFile();
        m.Columns.Add(new ManualSpec { Target = "A/3", Level = "*", Long = "12Ø20" });
        var (p, ch, _) = Run(m);
        var c = ch.Where(c => c.Where == "A/3").ToList();
        Assert.All(c, x => Assert.Equal("dorë", x.Origin));
        Assert.All(c, x => Assert.Equal(12 * Urim.Area(20), x.AsProv, 1));
    }

    [Fact]
    public void CapitalsGetInclinedBarsAndHoops()
    {
        var (p, ch, _) = Run();
        foreach (var w in new[] { "C/2", "C/3" })
        {
            var top = ch.Where(c => c.Cat == Cat.Column && c.Where == w).ToList();
            var lines = top.SelectMany(c => c.Lines).Where(l => l.Name == "Armimi i kapitelit").ToList();
            Assert.NotEmpty(lines);
            Assert.All(lines, l => Assert.True(l.Ok, $"{w}: {l.Value}"));
        }
        var cap = p.Of(Cat.Column).SelectMany(c => c.Rebar).Where(r => r.Partition == ColumnDetailer.CapitalPartition).ToList();
        Assert.Contains(cap, r => r.Shape == "kapitel" && r.Dia == R.CapitalDia);
        Assert.Contains(cap, r => r.Role == BarRole.Stirrup);
        Assert.All(cap, r => Assert.True(r.Length <= 12000));
    }

    [Theory]
    [InlineData("SR", new[] { 600.0 }, ShapeKind.Circle, "")]
    [InlineData("L", new[] { 800.0, 800, 300, 300 }, ShapeKind.Ortho, "L")]
    [InlineData("T", new[] { 700.0, 1000, 300, 300 }, ShapeKind.Ortho, "T")]
    [InlineData("SOCT", new[] { 700.0, 700 }, ShapeKind.Polygon, "8-këndësh")]
    [InlineData("STRK", new[] { 500.0, 1500 }, ShapeKind.Oval, "ovale")]
    [InlineData("SB", new[] { 600.0, 400 }, ShapeKind.Rect, "")]
    public void MidasShapesBecomeSections(string code, double[] v, ShapeKind kind, string name)
    {
        var (h, b, prof) = MidasSource.Shape(code, v);
        Assert.True(h > 0 && b > 0);
        var e = new Element { Cat = Cat.Column, B = h, H = b, Profile = prof };
        var s = Section.Of(e);
        Assert.Equal(kind, s.Kind);
        if (name != "") Assert.Equal(name, s.Name);
        // nyja e MIDAS-it (offset CC) = qendra e rëndesës
        Assert.True(Geo.Centroid(s.Outline.ToList()).Len < 2, code);
        // z lokal (H) shkon sipas u (b e kolonës)
        var bb = Geo.BoundsOf(s.Outline.ToList());
        Assert.Equal(h, bb.W, 0);
        Assert.Equal(b, bb.H, 0);
    }

    // =============================================================== kolona e zbrazët

    static Section HollowSec() => Section.Of(new Element
    {
        Profile = new Profile
        {
            Kind = ShapeKind.Polygon,
            Outline = new() { new(-600, -600), new(600, -600), new(600, 600), new(-600, 600) },
            // vrima e dhënë CCW: Section e kthen CW
            Holes = new() { new() { new(-350, -350), new(350, -350), new(350, 350), new(-350, 350) } },
        },
    });

    /// <summary>Kolona e zbrazët: vrima CW, emri, sipërfaqja neto, muri, dy unaza shufrash, stafa e jashtme + rreth vrimës + lidhëse.</summary>
    [Fact]
    public void Hollow_TwoRingsHoopsAndLinks()
    {
        var sec = HollowSec();
        Assert.True(sec.Hollow);
        Assert.True(Geo.Area(sec.Holes[0]) < 0);
        Assert.Equal("e zbrazët 120x120/25", sec.Label);
        Assert.Equal(1200 * 1200 - 700 * 700, sec.Area, 0);
        Assert.Equal(250, sec.Wall, 1);
        Assert.Equal(1200, sec.MinDim, 1);
        Assert.False(sec.Contains(new P2(0, 0)));
        Assert.True(sec.Contains(new P2(0, 500)));

        int dst = R.StirrupDia; double cover = 30;
        var b = SectionDesign.Design(sec, 13300, cover, R, null);
        Assert.True(b.As >= 13300);
        Assert.Contains(b.Pos, q => SectionDesign.InnerRing(sec, q));
        Assert.Contains(b.Pos, q => !SectionDesign.InnerRing(sec, q));
        // shufër në çdo qoshe të të dy unazave
        double a = cover + dst + b.Dia / 2.0;
        foreach (var v in sec.Inset(a).Concat(sec.HoleOffset(a).SelectMany(h => h)))
            Assert.Contains(b.Pos, q => (q - v).Len < 2);
        // stafat: e jashtme, rreth vrimës, stafa C përmes murit; çdo shufër e mbajtur
        Assert.Contains(b.Hoops, h => h.Kind == "jashtme");
        Assert.Contains(b.Hoops, h => h.Kind == "vrima");
        Assert.Contains(b.Hoops, h => h.Kind == "C");
        // stafat të mbyllura; ajo e ngushta rreth dy shufrave është C e hapur (nuk përkulet dot si lak)
        Assert.All(b.Hoops, h => Assert.Equal(h.Open ? 2 : 4, h.Corners.Count));
        Assert.All(b.Hoops.Where(h => h.Kind == "C"), h => Assert.True(h.Open && h.Confining < h.Perimeter + 200 && h.Bend > 0));
        Assert.All(b.Pos, q => Assert.True(Restraint.IsHeld(q, b.Dia, b.Hoops, dst)));
        // stafa rreth vrimës: jashtë vrimës, në beton
        var inner = b.Hoops.First(h => h.Kind == "vrima");
        Assert.All(inner.Corners, c => Assert.True(sec.Contains(c)));
        // lidhëset nuk kalojnë nëpër vrimë
        Assert.All(b.Hoops.Where(h => h.Kind == "C"), h => Assert.All(h.Corners, c => Assert.True(sec.Contains(c, 1))));
        // bërthama pa vrimën: ωwd me bërthamën neto
        Assert.True(sec.CoreArea(cover + dst / 2.0) < Math.Abs(Geo.Area(sec.Inset(cover + dst / 2.0))) - 700 * 700);
    }

    /// <summary>Modeli E/1 (e zbrazët): kontrolli kalon; largësitë sipas unazave, qoshet e brendshme numërohen, lidhëse në stafa.</summary>
    [Fact]
    public void Hollow_ModelPasses()
    {
        var (p, ch, _) = Run();
        var cols = ch.Where(c => c.Cat == Cat.Column && c.Where == "E/1").ToList();
        Assert.Equal(5, cols.Count);
        Assert.All(cols, c => Assert.Equal(Status.Ok, c.Status));
        Assert.All(cols, c => Assert.Contains(c.Lines, l => l.Name == "Shufër në çdo qoshe" && l.Value == "8 qoshe"));
        Assert.All(cols, c => Assert.Contains(c.Lines, l => l.Name.StartsWith("Largësia e shufrave të mbajtura nga stafat") && l.Ok));
        var col = p.Elements.First(e => e.Cat == Cat.Column && e.Type == "K e zbrazët");
        Assert.Contains(col.Rebar, x => x.Dia <= 10 && x.Curve.Count >= 4 && x.Id.Contains("-S"));
    }

    // =============================================================== çelik–beton

    static Section CompositeSec(double b, string prof = "HEB300") => Section.Of(new Element
    {
        B = b, H = b,
        Profile = new Profile
        {
            Kind = ShapeKind.Polygon,
            Outline = new() { new(-b / 2, -b / 2), new(b / 2, -b / 2), new(b / 2, b / 2), new(-b / 2, b / 2) },
            Steel = prof,
        },
    });

    [Fact]
    public void SteelProfile_Table()
    {
        var p = SteelProfile.Parse("HEB300")!;
        Assert.Equal((300.0, 300.0, 11.0, 19.0), (p.H, p.B, p.Tw, p.Tf));
        Assert.Equal("HEB300", SteelProfile.Parse("HE 300 B")!.Name);
        Assert.Equal(180, SteelProfile.Parse("ipe400")!.B);
        Assert.Equal(260, SteelProfile.Parse("HEA260")!.B);
        Assert.Null(SteelProfile.Parse("HEB999"));
        Assert.Equal(355, SteelProfile.Fy("S355"));
        Assert.Equal(2 * 300 * 19 + (300 - 38) * 11, p.Area, 1);
        Assert.Equal("S355", R.ProfileSteel);
    }

    /// <summary>
    /// Çelik–beton: vetëm stafa e jashtme (asnjë lidhëse nëpër profil), shufrat jashtë zarfit të profilit (+20 mm),
    /// çdo shufër e ndërmjetme ≤ 150 mm nga një shufër qosheje; MRc përfshin profilin.
    /// </summary>
    [Fact]
    public void Composite_BarsAvoidProfile()
    {
        var sec = CompositeSec(500);
        Assert.NotNull(sec.Steel);
        Assert.Equal("50x50+HEB300", sec.Label);
        var b = SectionDesign.Design(sec, 3000, 30, R, null);
        Assert.True(b.As >= 3000);
        Assert.Single(b.Hoops);
        var env = Geo.BoundsOf(sec.Steel!.Outline.ToList());
        Assert.All(b.Pos, q => Assert.False(q.X > env.MinX - 20 && q.X < env.MaxX + 20 && q.Y > env.MinY - 20 && q.Y < env.MaxY + 20));
        Assert.All(b.Hoops[0].Corners, c => Assert.False(c.X > env.MinX && c.X < env.MaxX && c.Y > env.MinY && c.Y < env.MaxY));
        var bb = Geo.BoundsOf(b.Pos.ToList());
        var corners = b.Pos.Where(q => (Math.Abs(q.X - bb.MinX) < 1 || Math.Abs(q.X - bb.MaxX) < 1) && (Math.Abs(q.Y - bb.MinY) < 1 || Math.Abs(q.Y - bb.MaxY) < 1)).ToList();
        Assert.Equal(4, corners.Count);
        Assert.All(b.Pos, q => Assert.True(corners.Min(c => (c - q).Len) <= 150 + 1));
        // MRc: profili shton kapacitet; prerja: shpina e profilit merr pjesë
        var bars = b.Pos.Select(q => (q, (double)b.Dia)).ToList();
        var plain = Section.Rect(500, 500);
        Assert.True(Capacity.MRc(sec, bars, 500, new P2(1, 0), R) > Capacity.MRc(plain, bars, 500, new P2(1, 0), R) + 200);
        Assert.True(Capacity.SteelShear(sec, new P2(0, 1), R) > 500);    // shpina sipas y: Av ≈ 262·11 → ~530 kN
        Assert.Equal(0, Capacity.SteelShear(plain, new P2(1, 0), R));
    }

    /// <summary>Modeli E/2 (çelik–beton): rreshtat EN 1994-1-1 dalin dhe kalojnë; Npl,Rd sipas (6.30).</summary>
    [Fact]
    public void Composite_ModelPassesEn1994()
    {
        var (p, ch, _) = Run();
        var cols = ch.Where(c => c.Cat == Cat.Column && c.Where == "E/2").ToList();
        Assert.Equal(5, cols.Count);
        Assert.All(cols, c => Assert.Equal(Status.Ok, c.Status));
        foreach (var c in cols)
        {
            foreach (var key in new[] { "Mbulimi i betonit mbi profilin", "ρs = As / Ac (çelik–beton)", "Npl,Rd", "δ = Aa·fyd / Npl,Rd", "NEd ≤ Npl,Rd" })
                Assert.Contains(c.Lines, l => l.Name.StartsWith(key) && l.Ok);
            Assert.Contains(c.Lines, l => l.Ref.Contains("shiko projektuesin"));
            Assert.DoesNotContain(c.Lines, l => l.Name.StartsWith("Largësia e shufrave të mbajtura nga stafat"));
        }
        // Npl,Rd me dorë për 50x50 + HEB300: Aa·355 + 0.85·Ac·fcd + As·fyd
        var top = cols.First(c => c.Level == "KATI 4");
        var col = p.Elements.First(e => e.Cat == Cat.Column && e.Type == "K çelik–beton" && e.BaseLevel == "KATI 4");
        // shufrat që kalojnë prerjen e katit (copat e zhvendosura mund të fillojnë në katin poshtë)
        var stk = Columns.Stacks(p, R).Single(k => k.Where == "E/2");
        var sti = stk.Storeys.Single(t => t.BaseName == "KATI 4");
        double asP = Columns.BarsAt(stk, sti, Columns.CutZ(sti, R)).Sum(b => Urim.Area((int)b.Dia));
        double aa = SteelProfile.Parse("HEB300")!.Area, ac = 500 * 500 - aa - asP;
        double npl = (aa * 355 + 0.85 * ac * R.Fcd + asP * R.Fyd) / 1000;
        var line = top.Lines.First(l => l.Name.StartsWith("Npl,Rd"));
        Assert.Equal(npl, double.Parse(line.Value.Split(' ')[0]), 0);
    }
}
