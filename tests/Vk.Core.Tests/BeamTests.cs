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

    static (VkProject P, List<BeamLine> Lines, Urim R) Detailed(Urim? rules = null)
    {
        var p = Demo.Beams();
        Pipeline.Detail(p, rules ?? R, new List<string>());
        var r = (rules ?? R).For(p.Info);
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
                Assert.Contains((int)x.Dia, BeamPart.IsFit(x.Part) ? new[] { r.BeamFitDia, 14, 16 } : r.BeamDia.Append(r.BeamSkinDia));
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
                    // te ndryshimi i lartësisë copa e pjesës së cekët hyn drejt lbd në pjesën e thellë: ankorim, jo aks i brendshëm
                    bool Step(BeamSupport s) => ln.Spans.Any(a => a.Right == s) && ln.Spans.Any(b => b.Left == s)
                                                && Math.Abs(ln.Spans.First(a => a.Right == s).H - ln.Spans.First(b => b.Left == s).H) >= 20;
                    double anc = Num.Up(Eurocode.Anchorage(pcs[i].Dia, r.Fck, r.Fyk, bent: false), 50);
                    int inner = ln.Supports.Count(s => s.S > pcs[i].A + lap / 2 + 100 && s.S < pcs[i].B - lap / 2 - 100
                                                       && !(Step(s) && (s.Lo - pcs[i].A <= anc + 1 || pcs[i].B - s.Hi <= anc + 1)));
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

    /// <summary>Trau i lartë me hekur anësor Ø12: hapi kritik nga shufrat kryesore, jo 8·12 = 96 mm me hapin 100 mm "në rregull".</summary>
    [Fact]
    public void Side_bars_do_not_set_the_critical_stirrup_spacing()
    {
        var p = Demo.Beams(); foreach (var b in p.Of(Cat.Beam)) b.H = Math.Max(b.H, 700); Pipeline.Detail(p, R, new List<string>());
        var side = p.Of(Cat.Beam).SelectMany(b => b.Rebar).Where(x => x.Part == BeamPart.Side).ToList(); Assert.NotEmpty(side); Assert.Contains(side, x => x.Dia <= 12);
        static double Mm(string t) => double.Parse(new string(t.Where(char.IsDigit).ToArray()));
        var crit = Checker.Run(p, R).Where(c => c.Cat == Cat.Beam).SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Hapi i stafave në zonën kritike")).ToList(); Assert.NotEmpty(crit);
        Assert.All(crit, l => { Assert.True(l.Ok); Assert.True(Mm(l.Value) <= Mm(l.Limit), $"{l.Value} {l.Limit}"); Assert.True(Mm(l.Limit) > 96, l.Limit); });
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
            // krehri nën tra: "(nr) StØ8/10" për çdo zonë; specifikimi i stafave
            Assert.Contains(texts, t => t.StartsWith("StØ8/"));
            Assert.Contains(texts, t => t.StartsWith("SPECIFIKIMI I STAFAVE"));
            // asnjë primitiv që AutoCAD nuk e pranon
            Assert.All(s.Build(p.Info).Items, it => Assert.Null(PrimCheck.Problem(it)));
        });
        // çdo linjë e armuar ka pamjen e vet në një fletë
        var groups = Beams.Group(Beams.Lines(p));
        var titles = sheets.SelectMany(s => s.Content.Items.OfType<Text>()).Select(t => t.S).Where(t => t.StartsWith("ARMIMI I TRAUT")).ToList();
        Assert.All(groups, g => Assert.Contains(titles, t => t.StartsWith($"ARMIMI I TRAUT {g.Mark} ")));
    }

    [Fact]
    public void EndSupportsHookBottomBarsUpAndTopBarsDown()
    {
        // Urimi (dhjetor 2026): te mbështetjet në skaje hekuri poshtë kthehet lart, ai sipër poshtë, brenda kolonës
        var (p, lines, r) = Detailed();
        foreach (var ln in lines.Where(l => l.Rebar.Any()))
            foreach (var end in new[] { ln.S0, ln.S1 })
                foreach (var (part, dir) in new[] { (BeamPart.BotCont, +1), (BeamPart.TopCont, -1) })
                {
                    var atEnd = Beams.Ordered(ln).Where(x => x.Part == part && x.Curve.Any(q => Math.Abs(ln.SOf(q) - end) < 100)).ToList();
                    Assert.True(atEnd.Count > 0, $"{ln.Where} {ln.Level}: s'ka {part} te skaji");
                    foreach (var x in atEnd)
                    {
                        double zMain = dir > 0 ? x.Curve.Min(q => q.Z) : x.Curve.Max(q => q.Z);
                        var tip = x.Curve.Where(q => Math.Abs(ln.SOf(q) - end) < 100).ToList();
                        double leg = dir > 0 ? tip.Max(q => q.Z) - zMain : zMain - tip.Min(q => q.Z);
                        Assert.True(leg >= 150, $"{ln.Where} {ln.Level} {part}: këmba te skaji {leg:0} mm");
                    }
                }
    }

    [Fact]
    public void TableSketchesRunAlongTheBeamWithLegsTheRightWay()
    {
        // Urimi: "shiko me kujdes paraqitjen në tabelën e hekurit" – shufra e trarit në tabelë është horizontale
        // (boshti përgjatë trarit), këmbët e shufrave të poshtme lart, të sipërmeve poshtë, shuma e brinjëve = L
        var (p, lines, r) = Detailed();
        foreach (var g in Beams.Group(lines))
            foreach (var ps in g.Positions.Where(x => x.Role == BarRole.Long))
            {
                var sk = ps.Sketch;
                double along = sk.Max(q => q.Y) - sk.Min(q => q.Y), across = sk.Max(q => q.X) - sk.Min(q => q.X);
                Assert.True(along > across, $"{g.Mark} poz. {ps.Nr}: skica nuk shtrihet përgjatë trarit");
                Assert.True(along >= 0.75 * ps.Length, $"{g.Mark} poz. {ps.Nr}: {along:0} << L {ps.Length:0}");
                if (BeamPart.IsBottom(ps.Sample.Part)) Assert.True(sk.Min(q => q.X) > -1, $"{g.Mark} poz. {ps.Nr}: këmba e poshtme duhet lart");
                if (BeamPart.IsTop(ps.Sample.Part)) Assert.True(sk.Max(q => q.X) < 1, $"{g.Mark} poz. {ps.Nr}: këmba e sipërme duhet poshtë");
                double sum = Enumerable.Range(1, sk.Count - 1).Sum(i => (sk[i] - sk[i - 1]).Len);
                Assert.InRange(sum, ps.Length - 60, ps.Length + 10);
            }
    }

    [Fact]
    public void IdenticalFloorsShareOneBeamGroup()
    {
        var (p, lines, r) = Detailed(new Urim { BeamAlike = 0 });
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

    [Fact]
    public void IdenticalBeamsOnDifferentAxesAreDrawnOnce()
    {
        var p = Demo.Joists();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var lines = Beams.Lines(p);
        var g = Beams.Group(lines).First(x => x.Axes.Count > 1);
        // i njëjti vizatim për të gjitha akset: titulli i numëron, tabela shumëzon me copat, vendndodhja i shënon të gjitha
        Assert.StartsWith("Akset " + string.Join(", ", g.Axes), g.Where);
        Assert.All(g.Lines, l => Assert.Equal(g.Rep.Supports.Select(x => x.Grid), l.Supports.Select(x => x.Grid)));
        Assert.Single(g.Lines.Select(l => Math.Round(l.Length / 10)).Distinct());
        var sheets = Pipeline.BeamSheets(p, R, log);
        var s = sheets.Single(x => x.Owners.Contains(g.Mark));
        var tx = s.Content.Items.OfType<Text>().ToList();
        Assert.Contains(tx, t => t.S.StartsWith($"ELEMENTI – {g.Mark} ({g.Count} copë)"));
        int here = g.Lines.Count(l => Math.Abs(l.Z - g.Rep.Z) < 100);
        Assert.Equal(here, tx.Count(t => t.Layer == Layers.Text && t.Bold && t.H == 2.2 && t.S.Split(" / ").Contains(g.Mark)));
        // hekuri i fletëve = hekuri i modelit
        double model = lines.SelectMany(l => l.Rebar).Sum(x => x.Count * x.BarLength / 1000 * Urim.KgPerM(x.Dia));
        Assert.InRange(sheets.Sum(TotalKg), model * 0.99, model * 1.01);
        // tra me armim tjetër (me dorë) del më vete
        var l1 = g.Lines[0];
        l1.Elements[0].Rebar.First(x => x.Part == BeamPart.BotCont).Dia = 20;
        Assert.DoesNotContain(Beams.Group(Beams.Lines(p)), x => x.Lines.Count == g.Lines.Count && x.Axes.SequenceEqual(g.Axes));
    }

    [Theory]
    [InlineData("Beams"), InlineData("PlansOrganic"), InlineData("BeamLevels")]
    public void BeamSheetsAreA2OrA1AndFilled(string demo)
    {
        // Urimi (raporti, dhjetor 2026): trarët vetëm A1 ose A2 horizontale, kurrë A3; të vegjlit bashkë
        var p = (VkProject)typeof(Demo).GetMethod(demo)!.Invoke(null, typeof(Demo).GetMethod(demo)!.GetParameters().Select(x => x.DefaultValue).ToArray())!;
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var groups = Beams.Group(Beams.Lines(p));
        var sheets = Pipeline.BeamSheets(p, R, log);
        Assert.All(sheets, s => Assert.Contains(s.Format, new[] { Formats.A2H, Formats.A1 }));
        Assert.All(sheets, s => Assert.Empty(s.Warnings));
        // çdo tra në një fletë të vetme (nuk humbet, nuk përsëritet)
        Assert.Equal(groups.Select(g => g.Mark).OrderBy(x => x, StringComparer.Ordinal), sheets.SelectMany(s => s.Owners).OrderBy(x => x, StringComparer.Ordinal));
        // blloqet rrinë brenda fletës
        foreach (var s in sheets)
        {
            var e = s.Content.Extents; var a = s.Format.Area;
            Assert.True(e.MinX >= a.MinX - 1 && e.MaxX <= a.MaxX + 1 && e.MinY >= a.MinY - 1 && e.MaxY <= a.MaxY + 1, $"{s.Code}: {e} jashtë {a}");
        }
        if (demo == "PlansOrganic") Assert.Contains(sheets, s => s.Owners.Count >= 6);   // trarët e shkurtër në dy kolona pamjesh
    }

    static double TotalKg(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S)
        .Where(t => t.EndsWith(" kg") && double.TryParse(t[..^3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
        .Sum(t => double.Parse(t[..^3], System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void SheetsAreOrganizedLikeObjektiD()
    {
        // Urimi (Objekti D K.30/K.31): trarët majtas, ≤ 2 hapësira në rresht dhe pjesa tjetër poshtë; prerjet dhe
        // specifikimi i stafave në mes; tabelat djathtas; disa trarë në një fletë kur nxënë pa e zmadhuar atë
        var p = Demo.Beams();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.BeamSheets(p, R, log);
        foreach (var g in Beams.Group(Beams.Lines(p)))
        {
            var rows = BeamSheet.Rows(g.Rep, R.BeamRowSpans);
            Assert.All(rows, rw => Assert.True(g.Rep.Spans.Count(sp => !sp.Cantilever && sp.Mid > rw.S0 && sp.Mid < rw.S1) <= 2, $"{g.Mark}: rresht me > 2 hapësira"));
            Assert.Equal(g.Rep.S0, rows[0].S0, 1);
            Assert.Equal(g.Rep.S1, rows[^1].S1, 1);
            for (int i = 1; i < rows.Count; i++)
            {
                Assert.Equal(rows[i - 1].S1, rows[i].S0, 1);
                Assert.Contains(g.Rep.Supports, s => Math.Abs(s.S - rows[i].S0) < 1);   // ndarja te një aks
            }
        }
        Assert.Contains(sheets, s => s.Title.StartsWith("ARMIMI I TRARËVE"));
        foreach (var s in sheets)
        {
            // trau që zuri vendin bosh ka pamjen, prerjet dhe tabelën e vet jashtë kolonave: i plotë, por jo në këtë renditje
            var all = s.Content.Items.OfType<Text>().ToList(); var late = s.Tucked.Where(b => b.StartsWith("tra-")).Select(b => b.Split('-')[1]).Distinct().ToList();
            var tx = all.Where(t => t.Blk is null || !s.Tucked.Contains(t.Blk) && !late.Any(m => t.S == $"ELEMENTI – {m}" || t.S.StartsWith($"ELEMENTI – {m} "))).ToList(); Assert.All(late, m => Assert.Contains(all, t => t.S.StartsWith($"ARMIMI I TRAUT {m} ")));
            double elevR = tx.Where(t => t.S.StartsWith("ARMIMI I TRAUT")).Max(t => t.At.X);
            double secL = tx.Where(t => t.S.StartsWith("PRERJA ")).Min(t => t.At.X);
            double secR = tx.Where(t => t.S.StartsWith("PRERJA ") || t.S.StartsWith("SPECIFIKIMI")).Max(t => t.At.X);
            double tabL = tx.Where(t => t.S.StartsWith("ELEMENTI – ")).Min(t => t.At.X);
            Assert.True(elevR < secL && secR < tabL, $"{s.Code}: rendi majtas → djathtas");
            // prerjet numërohen në vazhdim në gjithë fletën, pa përsëritje
            var secs = all.Where(t => t.S.StartsWith("PRERJA ")).Select(t => t.S).ToList();
            Assert.Equal(secs.Count, secs.Distinct().Count());
            Assert.Equal(Enumerable.Range(1, secs.Count).Select(i => $"PRERJA {i}-{i}"), secs.OrderBy(q => int.Parse(q[7..q.IndexOf('-')])));
        }
        // trau me 5 hapësira (T7): tre rreshta, me shënimet e vazhdimit poshtë
        var t7 = sheets.First(s => s.Content.Items.OfType<Text>().Any(t => t.S.StartsWith("ARMIMI I TRAUT T7 ")));
        var t7tx = t7.Content.Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(t7tx, t => t.Contains("vazhdon poshtë"));
        Assert.Contains(t7tx, t => t.Contains("nga rreshti sipër"));
    }

    [Fact]
    public void StirrupDetailsAndCombAreDrawn()
    {
        // Urimi: "mos harro detajet e stafave" dhe "krehrin": çdo stafë e trarit ka skicën me L, stafat e dyfishta vendosjen,
        // dhe nën tra krehri ka një dhëmb për çdo stafë
        var p = Demo.Beams();
        var log = new List<string>(); var own = new Urim { BeamAlike = 0 };      // markat një nga një: T7 është trau i aksit C
        Pipeline.Detail(p, own, log);
        var sheets = Pipeline.BeamSheets(p, own, log);
        var groups = Beams.Group(Beams.Lines(p));
        foreach (var s in sheets)
        {
            var tx = s.Content.Items.OfType<Text>().Select(t => t.S).ToList();
            foreach (var g in groups.Where(g => tx.Any(t => t.StartsWith($"ARMIMI I TRAUT {g.Mark} "))))
                foreach (var ps in g.Positions.Where(q => q.Role == BarRole.Stirrup))
                    Assert.Contains(tx, t => t == $"StØ{Num.F(ps.Dia)} L={Num.Cm(ps.Length)}");
        }
        // trau i fshehur 60x25 ka dy stafa në zonë (4 degë): skica e vendosjes
        Assert.Contains(sheets.SelectMany(s => s.Content.Items.OfType<Text>()), t => t.S.StartsWith("vendosja 60x25"));
        // krehri: dhëmbët (vija të holla vertikale 1.6 mm) ≥ numri i stafave të T7
        var t7 = sheets.First(s => s.Content.Items.OfType<Text>().Any(t => t.S.StartsWith("ARMIMI I TRAUT T7 ")));
        var g7 = groups.First(g => g.Mark == "T7");
        int stirrups = g7.Rep.Rebar.Where(x => x.Part == BeamPart.Stirrup).Sum(x => x.Count);
        int teeth = t7.Content.Items.OfType<Line>().Count(l => l.Layer == Layers.Thin && Math.Abs(l.A.X - l.B.X) < 1e-6 && Math.Abs(Math.Abs(l.A.Y - l.B.Y) - 1.6) < 1e-6);
        Assert.True(teeth >= stirrups * 0.95, $"krehri: {teeth} dhëmbë për {stirrups} stafa");
    }

    [Fact]
    public void VeryLongBeamContinuesOnTheNextA1()
    {
        var p = Demo.LongBeam(12);
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var g = Beams.Group(Beams.Lines(p)).First(x => x.Rep.Spans.Count == 12);
        // 12 hapësira × 6 m: gjashtë rreshta njëri nën tjetrin
        Assert.Equal(6, BeamSheet.Rows(g.Rep, 2).Count);
        // Urimi: formati më i madh A1; trau vazhdon në fletët pasuese, rreshtat sa më njëlloj (3 + 3)
        Assert.Equal("A1", R.BeamSheetMax);
        var sheets = Pipeline.BeamSheets(p, R, log);
        Assert.All(sheets, s => Assert.True(s.Format.W <= Formats.A1.W + 1, $"{s.Code}: {s.Format.Name}"));
        var parts = sheets.Where(s => s.Title.StartsWith($"ARMIMI I TRAUT {g.Mark} – PJESA")).ToList();
        Assert.Equal(2, parts.Count);
        Assert.Equal(new[] { $"ARMIMI I TRAUT {g.Mark} – PJESA 1/2", $"ARMIMI I TRAUT {g.Mark} – PJESA 2/2" }, parts.Select(s => s.Title));
        Assert.All(parts, s => { Assert.Empty(s.Warnings); Assert.Contains(s.Format, new[] { Formats.A2H, Formats.A1 }); });
        Assert.Equal(sheets.IndexOf(parts[0]) + 1, sheets.IndexOf(parts[1]));
        var t1 = parts[0].Content.Items.OfType<Text>().Select(t => t.S).ToList();
        var t2 = parts[1].Content.Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(t1, t => t.Contains("fleta tjetër"));
        Assert.Contains(t2, t => t.Contains("fleta e mëparshme"));
        Assert.Contains(t1, t => t.StartsWith("ELEMENTI – " + g.Mark + ", pjesa 1/2"));
        // rreshtat sa më njëlloj: tre në secilën pjesë (dy ndarje rreshtash brenda fletës, pra "vazhdon poshtë" te rreshtat 1 e 2)
        Assert.Equal(t1.Count(t => t.Contains("vazhdon poshtë")) > 0, t2.Count(t => t.Contains("vazhdon poshtë")) > 0);
        Assert.Equal(parts[0].Format, parts[1].Format);
        // hekuri numërohet një herë: pesha e pjesëve = pesha e gjithë trarit
        double whole = g.Positions.Sum(ps => ps.PerElement * ps.Length / 1000 * Urim.KgPerM(ps.Dia)) * g.Count;
        Assert.InRange(parts.Sum(TotalKg), whole * 0.99, whole * 1.01);
        // me A0 i gjithë trau në një fletë
        var sheets0 = Pipeline.BeamSheets(p, new Urim { BeamSheetMax = "A0" }, log);
        var one = sheets0.Single(s => s.Content.Items.OfType<Text>().Any(t => t.S.StartsWith($"ARMIMI I TRAUT {g.Mark} ")));
        Assert.Empty(one.Warnings);
        Assert.DoesNotContain("PJESA", one.Title);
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
