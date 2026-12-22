using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Trarët si Objekti D: linjat nga kolonat/muret/trarët mbështetës, copat çdo dy akse me mbivendosje sipas EC2,
/// stafat e mbyllura me zonat EC8 dhe dendësimin te mbivendosjet, kontrolli për çdo hapësirë dhe fletët K-B.
/// </summary>
public class BeamTests
{
    static readonly Urim R = Urim.Default;

    static (VkProject P, List<BeamLine> Lines, Urim R) Detailed()
    {
        var p = Demo.Beams();
        Pipeline.Detail(p, R, new List<string>());
        var r = R.For(p.Info);
        return (p, Beams.Lines(p), r);
    }

    [Fact]
    public void LinesFindSupportsSpansAndCantilever()
    {
        var p = Demo.Beams();
        var lines = Beams.Lines(p);
        var a = lines.First(l => l.Axis == "A" && l.Level == "KATI 1");
        Assert.Equal(6, a.Supports.Count(s => s.Kind == SupportKind.Column));
        Assert.Equal(5, a.Spans.Count);
        Assert.Equal(new[] { "1", "2", "3", "4", "5", "6" }, a.Supports.Select(s => s.Grid));
        // aksi B: konsol 1.8 m pas aksit 6
        var b = lines.First(l => l.Axis == "B" && l.Level == "KATI 1");
        Assert.Single(b.Spans, s => s.Cantilever);
        Assert.Null(b.Spans[^1].Right);
        // aksi C: 30x70 në 1–3, pastaj 30x50
        var c = lines.First(l => l.Axis == "C" && l.Level == "KATI 1");
        Assert.Equal(700, c.Spans[0].H);
        Assert.Equal(500, c.Spans[^1].H);
        // trau sekondar 25x40 mbështetet te trarët B dhe C; ata e mbajnë (varëset)
        var sec = lines.First(l => l.Spans.All(s => s.B == 250) && l.Level == "KATI 1");
        Assert.All(sec.Supports.Where(s => s.Kind != SupportKind.None), s => Assert.Equal(SupportKind.Beam, s.Kind));
        Assert.Contains(lines, l => l.Carried.Any(x => ReferenceEquals(x.Line, sec)));
    }

    [Fact]
    public void BottomAndTopPiecesCoverTwoAxesAndLap()
    {
        var (p, lines, r) = Detailed();
        foreach (var ln in lines.Where(l => l.Rebar.Any()))
        {
            var lng = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)).ToList();
            Assert.All(lng, x =>
            {
                Assert.True(x.BarLength <= r.MaxBarLength, $"{ln.Where} {x.Id}: {x.BarLength} > 12 m");
                Assert.Equal(0, x.BarLength % r.LengthStep, 3);
                Assert.Contains((int)x.Dia, r.BeamDia.Append(r.BeamSkinDia));
            });
            foreach (var part in new[] { BeamPart.BotCont, BeamPart.TopCont })
            {
                var pcs = lng.Where(x => x.Part == part).Select(x => (A: x.Curve.Min(q => ln.SOf(q)), B: x.Curve.Max(q => ln.SOf(q)), x.Dia,
                                                                     Z: x.Curve.Zip(x.Curve.Skip(1)).Where(g => Math.Abs(g.First.Z - g.Second.Z) < 1).Select(g => g.First.Z).First()))
                             .Distinct().OrderBy(x => x.A).ToList();
                Assert.NotEmpty(pcs);
                // e gjithë gjatësia e mbuluar nga copat
                Assert.True(pcs[0].A <= ln.S0 + 100 && pcs[^1].B >= ln.S1 - 100, $"{ln.Where} {part}: nuk mbulon gjithë trarin");
                for (int i = 0; i < pcs.Count; i++)
                {
                    // çdo copë mbulon deri në dy hapësira ("çdo dy akse"): poshtë nga aksi te aksi i dytë (një aks i brendshëm
                    // jashtë mbivendosjeve), sipër nga mesi te mesi (dy akse brenda)
                    double lap = r.BeamLap(pcs[i].Dia, part == BeamPart.TopCont, ln.Hmax);
                    int inner = ln.Supports.Count(s => s.S > pcs[i].A + lap / 2 + 100 && s.S < pcs[i].B - lap / 2 - 100);
                    Assert.True(inner <= r.BeamPieceSpans - (part == BeamPart.BotCont ? 1 : 0), $"{ln.Where} {part}: copa {i} kalon {inner} akse");
                    if (i == 0) continue;
                    double ov = pcs[i - 1].B - pcs[i].A;
                    Assert.True(ov > 0, $"{ln.Where} {part}: copat {i - 1}/{i} nuk takohen");
                    // në të njëjtën kuotë: mbivendosje sipas EC2 8.7.3 (α6 = 1.5); te ndryshimi i lartësisë: ankorim në mbështetje
                    if (Math.Abs(pcs[i].Z - pcs[i - 1].Z) < 2 * pcs[i].Dia + 10)
                        Assert.True(ov >= r.BeamLap(pcs[i].Dia, part == BeamPart.TopCont, ln.Hmax) - 5, $"{ln.Where} {part}: mbivendosja {ov:0} < kërkesa");
                }
                // poshtë: mbivendosjet mbi mbështetje; sipër: në mes të hapësirës
                for (int i = 1; i < pcs.Count; i++)
                {
                    double m = (pcs[i - 1].B + pcs[i].A) / 2;
                    if (part == BeamPart.BotCont && Math.Abs(pcs[i].Z - pcs[i - 1].Z) < 50)
                        Assert.Contains(ln.Supports, s => Math.Abs(s.S - m) < r.LengthStep + 10);   // gjatësia rrumbullakohet në 5 cm
                    if (part == BeamPart.TopCont)
                        Assert.Contains(ln.Spans, s => Math.Abs(s.Mid - m) < 1 || Math.Abs(m - s.Mid) < s.Ln / 2);
                }
            }
        }
    }

    [Fact]
    public void StirrupsAreClosedWithEc8ZonesAndDenseAtLaps()
    {
        var (p, lines, r) = Detailed();
        foreach (var ln in lines.Where(l => l.Rebar.Any()))
        {
            var st = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup).ToList();
            Assert.NotEmpty(st);
            Assert.All(st, x => { Assert.Equal("stafe", x.Shape); Assert.Equal(x.Curve[0], x.Curve[^1]); });
            foreach (var sp in ln.Spans)
            {
                var xs = st.Where(x => x.Comment.StartsWith($"z{sp.I}:"))
                           .SelectMany(x => Enumerable.Range(0, x.Count).Select(k => Math.Round(ln.SOf(x.Curve[0] + x.Offset(k)))))
                           .Distinct().OrderBy(v => v).ToList();
                if (sp.Ln < 300) continue;
                Assert.True(xs.Count >= 2, $"{ln.Where} {sp.I}: pa stafa");
                if (sp.Left is { Critical: true }) Assert.InRange(xs[0] - sp.Face0, 1, r.FirstStirrup + 1);
                if (sp.Right is { Critical: true }) Assert.InRange(sp.Face1 - xs[^1], 1, r.FirstStirrup + 1);
                double scr = Math.Min(Math.Min(sp.H / 4, 24 * 8), 225);
                double lcr = sp.H;
                for (int i = 1; i < xs.Count; i++)
                {
                    double g = xs[i] - xs[i - 1], m = (xs[i] + xs[i - 1]) / 2;
                    bool crit = (sp.Left?.Critical == true && m < sp.Face0 + lcr) || (sp.Right?.Critical == true && m > sp.Face1 - lcr);
                    if (crit) Assert.True(g <= scr + 1, $"{ln.Where} hapësira {sp.I}: hapi {g} > {scr} në zonën kritike");
                    Assert.True(g <= Math.Min(0.75 * (sp.H - 50), 300) + 1, $"{ln.Where} hapësira {sp.I}: hapi {g}");
                }
            }
            // EC8 5.6.3(4): stafat përgjatë mbivendosjes së copave sipër ≤ min(b/4; 100)
            var top = ln.Rebar.Where(x => x.Part == BeamPart.TopCont).Select(x => (A: x.Curve.Min(q => ln.SOf(q)), B: x.Curve.Max(q => ln.SOf(q)))).Distinct().OrderBy(x => x.A).ToList();
            var all = st.SelectMany(x => Enumerable.Range(0, x.Count).Select(k => Math.Round(ln.SOf(x.Curve[0] + x.Offset(k))))).Distinct().OrderBy(v => v).ToList();
            for (int i = 1; i < top.Count; i++)
            {
                double a = top[i].A, b = top[i - 1].B;
                var sp = ln.SpanAt((a + b) / 2);
                double lim = Math.Min(Math.Min(sp.B, sp.H) / 4, 100);
                var inLap = all.Where(x => x >= a && x <= b).ToList();
                Assert.True(inLap.Count >= 2, $"{ln.Where}: pa stafa në mbivendosje");
                for (int k = 1; k < inLap.Count; k++) Assert.True(inLap[k] - inLap[k - 1] <= lim + 1, $"{ln.Where}: hapi {inLap[k] - inLap[k - 1]} > {lim} në mbivendosje");
            }
        }
    }

    [Fact]
    public void EverySpanPassesTheCheck()
    {
        var p = Demo.Beams();
        Pipeline.Detail(p, R, new List<string>());
        var ch = Checker.Run(p, R);
        var beams = ch.Where(c => c.Cat == Cat.Beam).ToList();
        Assert.NotEmpty(beams);
        Assert.All(beams, b => Assert.True(b.Status == Status.Ok, $"{b.Mark} {b.Where} {b.Level}: {b.Need}"));
        var lines = beams.SelectMany(b => b.Lines).ToList();
        Assert.Contains(lines, l => l.Name.StartsWith("Ø nëpër nyjen"));
        Assert.Contains(lines, l => l.Name.StartsWith("Mbivendosja e copave"));
        Assert.Contains(lines, l => l.Name.StartsWith("Hapi i stafave në zonën kritike"));
        Assert.All(ch.Where(c => c.Cat == Cat.Column), c => Assert.True(c.Status == Status.Ok, $"{c.Where} {c.Level}: {c.Need}"));
    }

    [Fact]
    public void ManualUnderReinforcedBeamFails()
    {
        var p = Demo.Beams(1);
        Pipeline.Detail(p, R, new List<string>());
        // hiqet shtesa e sipërme e një linje: kontrolli te mbështetja nuk kalon dhe tregon sa mungon
        var ln = Beams.Lines(p).First(l => l.Axis == "A");
        foreach (var e in ln.Elements) e.Rebar.RemoveAll(x => x.Part == BeamPart.TopExtra);
        var ch = Checker.Run(p, R).Where(c => c.Cat == Cat.Beam && c.Where.StartsWith("A:")).ToList();
        Assert.Contains(ch, c => c.Status == Status.Fail && c.Lines.Any(l => !l.Ok && l.Name.Contains("sipër")));
    }

    [Fact]
    public void JointBarLimitFollowsEc8()
    {
        // DCM, C25/30, νd = 0: kolona 50 cm e brendshme → Ø ≤ ~17.7 (ρ'/ρmax = 0.5); e jashtme më e lirë
        double inner = Eurocode.JointBarMax(500, 25, 500, false, true, 0.5);
        double outer = Eurocode.JointBarMax(500, 25, 500, false, false, 0.5);
        Assert.InRange(inner, 17, 18.5);
        Assert.True(outer > inner);
        // νd rrit kufirin; DCH e ul
        Assert.True(Eurocode.JointBarMax(500, 25, 500, false, true, 0.5, 0.3) > inner);
        Assert.True(Eurocode.JointBarMax(500, 25, 500, true, true, 0.5) < inner);
    }

    [Fact]
    public void BeamSheetsAreLandscapeWithElevationSectionsAndTables()
    {
        var p = Demo.Beams();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.BeamSheets(p, R, log);
        Assert.NotEmpty(sheets);
        Assert.Equal(Enumerable.Range(1, sheets.Count).Select(i => $"K-B-{i:00}"), sheets.Select(s => s.Code));
        Assert.All(sheets, s =>
        {
            Assert.Contains(s.Format, Formats.HOR);
            Assert.Empty(s.Warnings);
            Assert.StartsWith("1:50", s.Scales);
            var e = s.Content.Extents; var a = s.Format.Area;
            Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5, $"{s.Code}: jashtë zonës");
            var texts = s.Content.Items.OfType<Text>().Select(t => t.S).ToList();
            Assert.Contains(texts, t => t.StartsWith("ARMIMI I TRAUT"));
            Assert.Contains(texts, t => t.StartsWith("PRERJA "));
            Assert.Contains(texts, t => t.StartsWith("ELEMENTI – T"));
            Assert.Contains(texts, t => t.StartsWith("VENDNDODHJA"));
            Assert.Contains(texts, t => t.Contains(" L="));
            Assert.Contains(texts, t => t.StartsWith("Ø8/") || t.Contains(") Ø8/"));
            // asnjë primitiv që AutoCAD nuk e pranon
            Assert.All(s.Build(p.Info).Items, it => Assert.Null(PrimCheck.Problem(it)));
        });
        // çdo linjë e armuar ka pamjen e vet në një fletë
        var groups = Beams.Group(Beams.Lines(p));
        var titles = sheets.SelectMany(s => s.Content.Items.OfType<Text>()).Select(t => t.S).Where(t => t.StartsWith("ARMIMI I TRAUT")).ToList();
        Assert.All(groups, g => Assert.Contains(titles, t => t.StartsWith($"ARMIMI I TRAUT {g.Mark} ")));
    }

    [Fact]
    public void IdenticalFloorsShareOneBeamGroup()
    {
        var (p, lines, r) = Detailed();
        var groups = Beams.Group(lines);
        // katet 1 dhe 2 janë identike: çdo linjë e katit 1 ka shoqen në të njëjtin grup
        Assert.Contains(groups, g => g.Count == 2 && g.Lines.Select(l => l.Level).OrderBy(x => x).SequenceEqual(new[] { "KATI 1", "KATI 2" }));
        // pozicionet: gjatësoret para stafave dhe numrat e njëjtë në të gjitha linjat e grupit
        foreach (var g in groups)
        {
            var firstSt = g.Positions.Where(x => x.Role == BarRole.Stirrup).Select(x => x.Nr).DefaultIfEmpty(int.MaxValue).Min();
            Assert.All(g.Positions.Where(x => x.Role == BarRole.Long), x => Assert.True(x.Nr < firstSt));
            var m0 = Beams.Ordered(g.Rep).Select(x => x.Mark).ToList();
            Assert.All(g.Lines, l => Assert.Equal(m0, Beams.Ordered(l).Select(x => x.Mark).ToList()));
        }
    }

    static double TotalKg(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S)
        .Where(t => t.EndsWith(" kg") && double.TryParse(t[..^3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
        .Sum(t => double.Parse(t[..^3], System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void LongBeamsGetTheirOwnSheetShortOnesShare()
    {
        // Urimi: trau në fletën e vet; trarët e shkurtër (fleta e vet ≤ A2 horizontal) bashkë kur nxënë pa e zmadhuar fletën
        var p = Demo.Beams();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.BeamSheets(p, R, log);
        double a2h = Formats.A2H.W * Formats.A2H.H;
        foreach (var s in sheets)
        {
            int beams = s.Content.Items.OfType<Text>().Count(t => t.S.StartsWith("ARMIMI I TRAUT "));
            if (beams > 1) Assert.True(s.Format.W * s.Format.H <= a2h + 1, $"{s.Code}: {beams} trarë në {s.Format.Name}");
            Assert.StartsWith("1:50", s.Scales);
        }
        Assert.Contains(sheets, s => s.Title.StartsWith("ARMIMI I TRARËVE"));
        // T7 dhe T8 (5 hapësira, 28 m) secili në fletën e vet
        Assert.Contains(sheets, s => s.Title == "ARMIMI I TRAUT T7");
        Assert.Contains(sheets, s => s.Title == "ARMIMI I TRAUT T8");
    }

    [Fact]
    public void VeryLongBeamContinuesOnTheNextSheet()
    {
        var p = Demo.LongBeam(12);
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.BeamSheets(p, R, log);
        var g = Beams.Group(Beams.Lines(p)).First(x => x.Rep.Spans.Count == 12);
        var parts = sheets.Where(s => s.Title.StartsWith($"ARMIMI I TRAUT {g.Mark} – PJESA")).ToList();
        Assert.Equal(2, parts.Count);
        Assert.Equal(new[] { $"ARMIMI I TRAUT {g.Mark} – PJESA 1/2", $"ARMIMI I TRAUT {g.Mark} – PJESA 2/2" }, parts.Select(s => s.Title));
        // fletët pasuese, pa paralajmërime, në 1:50 brenda formatit më të madh
        Assert.Equal(sheets.IndexOf(parts[0]) + 1, sheets.IndexOf(parts[1]));
        Assert.All(parts, s => { Assert.Empty(s.Warnings); Assert.StartsWith("1:50", s.Scales); Assert.Contains(s.Format, Formats.HOR); });
        // çdo pjesë ka akset e veta dhe shënimin e vazhdimit
        var t1 = parts[0].Content.Items.OfType<Text>().Select(t => t.S).ToList();
        var t2 = parts[1].Content.Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(t1, t => t.Contains("→ pjesa 2"));
        Assert.Contains(t2, t => t.Contains("pjesa 1 ←"));
        Assert.Contains(t1, t => t.StartsWith("ELEMENTI – " + g.Mark + ", pjesa 1/2"));
        // hekuri numërohet një herë: pesha e dy pjesëve = pesha e gjithë trarit
        double whole = g.Positions.Sum(ps => ps.PerElement * ps.Length / 1000 * Urim.KgPerM(ps.Dia)) * g.Count;
        Assert.InRange(TotalKg(parts[0]) + TotalKg(parts[1]), whole * 0.99, whole * 1.01);
        // me formatin më të madh A1 trau ndahet në më shumë pjesë
        var r1 = new Urim { BeamSheetMax = "A1" };
        var sheets1 = Pipeline.BeamSheets(p, r1, log);
        var parts1 = sheets1.Where(s => s.Title.StartsWith($"ARMIMI I TRAUT {g.Mark} – PJESA")).ToList();
        Assert.True(parts1.Count > 2);
        Assert.All(parts1, s => Assert.True(s.Format.W <= Formats.A1.W + 1));
    }

    [Fact]
    public void TwoD14OnlyForDchUnlessAsked()
    {
        var p = Demo.Beams(1);
        Pipeline.Detail(p, R, new List<string>());
        bool Has(Urim r) => Checker.Run(p, r).Where(c => c.Cat == Cat.Beam).SelectMany(c => c.Lines).Any(l => l.Name.StartsWith("Të paktën 2Ø14"));
        Assert.False(Has(R));                                   // DCM (Urimi)
        var dch = new Urim { Class = Ductility.DCH };
        Assert.True(Has(dch));
        var opt = new Urim { BeamMin2d14 = true };
        Assert.True(Has(opt));
    }
}
