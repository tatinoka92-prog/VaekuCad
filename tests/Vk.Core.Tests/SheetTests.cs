using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

public class SheetTests(ITestOutputHelper output)
{
    static List<Sheet> DemoSheets(int floors = 7, SheetOptions? opt = null, bool stagger = false)
    {
        var p = Demo.Build(floors);
        var log = new List<string>();
        var r = Urim.Default.WithStirrup(Urim.Default.StirrupDia);
        r.ColumnVertStagger = stagger;
        Pipeline.Detail(p, r, log);
        return Pipeline.ColumnSheets(p, r, log, 1, opt);
    }

    static P2 TextAt(Sheet s, string prefix) =>
        s.Content.Items.OfType<Text>().First(t => t.S.StartsWith(prefix)).At;

    /// <summary>
    /// Urimi: pamja mbetet 1:50 (prerjet 1:20) dhe zë gjithë lartësinë e fletës – lartësia e kolonës përcakton formatin:
    /// pak kate → fletë më e vogël, shumë kate → fletë më e madhe (gjithmonë vertikale).
    /// </summary>
    [Theory]
    [InlineData(2, "A2")]             // kolonat e vogla bashkë në A2 vertikale
    [InlineData(5, "A2")]
    [InlineData(11, "A1 vertikal")]
    public void ElevationScaleIsFixedAndTheHeightPicksTheSheet(int floors, string format)
    {
        var sh = DemoSheets(floors);
        // pamja 1:50 dhe prerjet 1:20; detajet e nyjeve (kur nxënë) shtojnë 1:25
        Assert.All(sh, s => Assert.Matches(@"^1:50, 1:20(, 1:25)?$", s.Scales));
        // kolona e fundit pa shoqe mbetet në fletën e vet, më të voglën
        Assert.All(floors > 2 ? sh : sh.Where(s => s.Owners.Count > 1), s => Assert.Equal(format, s.Format.Name));
        if (floors == 2) Assert.Contains(sh, s => s.Owners.Count > 1);
    }

    [Fact]
    public void BlocksSitAtTheSamePlaceOnEverySheet()
    {
        var sh = DemoSheets();
        Assert.True(sh.Count >= 2);
        // pamja majtas-lart, VENDNDODHJA te qoshja poshtë-djathtas: të njëjtat pika
        foreach (var prefix in new[] { "KOLONA K", "VENDNDODHJA K", "TABELA PËRMBLEDHËSE" })
        {
            var a = TextAt(sh[0], prefix); var b = TextAt(sh[1], prefix);
            Assert.True((a - b).Len < 0.01, $"'{prefix}': {a} ≠ {b}");
        }
        // ELEMENTI dhe prerjet nisin në të njëjtin x (lartësia ndryshon me numrin e rreshtave / kuotën e prerjes)
        foreach (var prefix in new[] { "ELEMENTI – KOLONA", "PRERJA 1-1" })
            Assert.Equal(TextAt(sh[0], prefix).X, TextAt(sh[1], prefix).X, 2);
        // shënimet janë në shiritin e titullit
        Assert.All(sh, s => Assert.NotEmpty(s.Notes));
        var built = sh[0].Build(new ProjectInfo());
        var notesTitle = built.Items.OfType<Text>().First(t => t.S == "SHËNIME");
        Assert.True(notesTitle.At.X > sh[0].Format.W - SheetFormat.Right - SheetFormat.Strip, "SHËNIME duhet në shiritin e titullit");
    }

    [Fact]
    public void StirrupSketchesHaveTheSectionScale()
    {
        // skica e stafës së jashtme ka të njëjtën gjerësi në letër sa stafa në prerje
        var s = DemoSheets()[0];
        var stirrups = s.Content.Items.OfType<PLine>().Where(pl => pl.Layer == Layers.Stirrup && pl.Closed && pl.Pts.Count == 4).ToList();
        var widths = stirrups.Select(pl => Math.Round(Geo.BoundsOf(pl.Pts).W, 2)).ToList();
        var outer = widths.Max();
        Assert.True(widths.Count(w => Math.Abs(w - outer) < 0.01) >= 2, "stafa e jashtme duhet edhe në prerje edhe në skicë me të njëjtën madhësi");
    }

    [Fact]
    public void ManualSheetFormatIsRespected()
    {
        var sh = DemoSheets(opt: new SheetOptions { Format = "A1V" });
        Assert.All(sh, s => Assert.Equal(Formats.A1V, s.Format));
        var per = DemoSheets(opt: new SheetOptions { PerMark = { ["K2"] = "A0V" } });
        Assert.Equal(Formats.A2, per.Single(s => s.Title.Contains("K1")).Format);
        Assert.Equal(Formats.A0V, per.Single(s => s.Title.Contains("K2")).Format);
    }

    [Fact]
    public void BarLanesAreEquallySpaced()
    {
        // etiketat vertikale të korsive (nØd L=) janë në hap të njëjtë (mënyra kat për kat)
        var s = DemoSheets(stagger: false)[0];
        var xs = s.Content.Items.OfType<Text>().Where(t => t.S.Contains(" L=") && Math.Abs(t.Rot) > 1)
                  .Select(t => Math.Round(t.At.X, 2)).Distinct().OrderBy(x => x).ToList();
        Assert.True(xs.Count >= 2);
        var steps = xs.Zip(xs.Skip(1), (a, b) => Math.Round(b - a, 2)).Distinct().ToList();
        Assert.Single(steps);
    }

    /// <summary>
    /// Urimi: shufrat kat për kat; pamja ka krehrin e stafave djathtas kolonës me zonat dhe "StØ8/10 – StØ8/20", korsitë e
    /// shufrave dhe djathtas tyre zinxhirin ku fillon (soleta, këmba në themel) dhe ku mbaron çdo shufër (l0 ≈ 1 m mbi soletë).
    /// </summary>
    [Fact]
    public void ElevationShowsStirrupCombAndWhereEveryBarStartsAndEnds()
    {
        var p = Demo.Build(7);
        var log = new List<string>();
        Pipeline.Detail(p, Urim.Default, log);
        var s = Pipeline.ColumnSheets(p, Urim.Default, log, 1)[0];
        var texts = s.Content.Items.OfType<Text>().ToList();
        var lanes = texts.Where(t => t.S.Contains(" L=") && Math.Abs(t.Rot) > 1).ToList();
        // krehri i pamjes (detajet e nyjeve djathtas kanë etiketat e veta)
        double xLanes = lanes.Max(t => t.At.X);
        var comb = texts.Where(t => t.S.StartsWith("StØ8/") && Math.Abs(t.Rot) > 1 && t.At.X < xLanes).ToList();
        Assert.Contains(comb, t => t.S == "StØ8/10");
        Assert.Contains(comb, t => t.S == "StØ8/20");
        Assert.True(comb.Max(t => t.At.X) < lanes.Min(t => t.At.X), "krehri duhet të jetë midis kolonës dhe korsive");
        Assert.DoesNotContain(texts, t => t.S.EndsWith("grupet e vertikaleve"));
        // zinxhiri djathtas korsive: mbivendosja mbi soletë 100–110 cm në çdo kat përveç të fundit
        double xl = lanes.Max(t => t.At.X);
        var chain = s.Content.Items.OfType<Dim>().Where(d => Math.Abs(d.A.X - d.B.X) < 0.01 && d.A.X > xl && d.A.X < xl + 15).ToList();
        var laps = chain.Where(d => int.TryParse(d.Value, out var v) && v is >= 100 and <= 110).ToList();
        Assert.Equal(6, laps.Count);   // 7 kate → 6 mbivendosje
        // shufrat e ndjekura kat për kat: asnjë copë e grupeve (pa mbivendosje në mes të kolonës)
        Assert.DoesNotContain(p.Elements.Where(e => e.Cat == Cat.Column).SelectMany(e => e.Rebar), x => x.Group > 0);
    }

    /// <summary>
    /// Opsioni i Objektit D (K-08): pamja ka korsitë e grupeve ○ ◐ me legjendën, zinxhirin ku fillon dhe mbaron çdo copë dhe
    /// krehrin e stafave djathtas kolonës me "StØ8/10"; prerjet kanë simbolet e grupeve.
    /// </summary>
    [Fact]
    public void ElevationShowsGroupLanesPieceEndsAndStirrupComb()
    {
        var s = DemoSheets(stagger: true)[0];
        var texts = s.Content.Items.OfType<Text>().ToList();
        Assert.Contains(texts, t => t.S.EndsWith("grupet e vertikaleve"));
        // krehri: "StØ8/10" i rrotulluar pranë kolonës, edhe zona e dendur e mbivendosjes
        Assert.Contains(texts, t => t.S.StartsWith("StØ8/") && Math.Abs(t.Rot) > 1);
        var lanes = texts.Where(t => t.S.Contains(" L=") && Math.Abs(t.Rot) > 1).ToList();
        var comb = texts.Where(t => t.S.StartsWith("StØ") && Math.Abs(t.Rot) > 1).ToList();
        Assert.True(comb.Max(t => t.At.X) < lanes.Min(t => t.At.X), "krehri duhet të jetë midis kolonës dhe korsive");
        // zinxhiri i copave: kuotat 100/110 cm (mbivendosja l0) në korsi
        var dims = s.Content.Items.OfType<Dim>().Where(d => Math.Abs(d.A.X - d.B.X) < 0.01 && d.A.X > lanes.Min(t => t.At.X)).ToList();
        Assert.Contains(dims, d => d.Value is "100" or "110");
        // prerjet: simbolet ○ ◐ (rrathë pa mbushje) për shufrat e grupeve
        Assert.Contains(s.Content.Items.OfType<Circle>(), c => !c.Fill && c.Layer == Layers.Bar);
    }

    [Fact]
    public void ColumnSheetsAreA2PortraitWhenTheyFit()
    {
        var sheets = DemoSheets();
        // dy tipa kolonash: anësoret dhe të mesit (RK-28: ato ku trarët kërkojnë pak më shumë hekur ndajnë armimin me të mesit)
        Assert.Equal(2, sheets.Count);
        Assert.All(sheets, s => Assert.Equal(Formats.A2, s.Format));
        Assert.Equal(new[] { "K-K-01", "K-K-02" }, sheets.Select(s => s.Code));
    }

    [Fact]
    public void TallColumnKeepsTheElevationScaleOnALargerSheet()
    {
        // 10 nivele (~30 m): pamja mbetet 1:50 dhe fleta rritet (Urimi), jo pamja e zvogëluar në A2
        var sheets = DemoSheets(9);
        Assert.All(sheets, s => Assert.StartsWith("1:50", s.Scales));
        Assert.All(sheets, s => Assert.Contains(s.Format.Name, new[] { Formats.A2.Name, Formats.A1V.Name }));
        Assert.Contains(sheets, s => s.Format == Formats.A1V);
    }

    [Fact]
    public void ContentStaysInsideDrawingArea()
    {
        foreach (var s in DemoSheets())
        {
            var e = s.Content.Extents; var a = s.Format.Area;
            Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5,
                $"{s.Code}: përmbajtja {e.MinX:0},{e.MinY:0}–{e.MaxX:0},{e.MaxY:0} del jashtë {a.MinX:0},{a.MinY:0}–{a.MaxX:0},{a.MaxY:0}");
        }
    }

    [Fact]
    public void NoOverlappingText()
    {
        foreach (var s in DemoSheets())
        {
            var d = s.Build(new ProjectInfo { Object = "PROVË", Engineer = "Ing.", Date = "12.2026" });
            var boxes = d.Items.OfType<Text>().Where(t => t.S.Trim().Length > 0)
                         .Select(t => { var b = Box.Empty; t.Extend(ref b); return (t, b: b.Inflate(-0.15)); }).ToList();
            var bad = new List<string>();
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    if (boxes[i].b.Overlaps(boxes[j].b))
                        bad.Add($"'{boxes[i].t.S}' @{boxes[i].t.At} × '{boxes[j].t.S}' @{boxes[j].t.At}");
            foreach (var x in bad.Take(30)) output.WriteLine($"{s.Code}: {x}");
            Assert.True(bad.Count == 0, $"{s.Code}: {bad.Count} mbivendosje tekstesh");
        }
    }
}

/// <summary>Fletët nuk përmbajnë gjeometri që AutoCAD-i nuk e pranon (NaN, mbushje të degjeneruara, tekst bosh…).</summary>
public class DrawingSanityTests(ITestOutputHelper output)
{
    static IEnumerable<(string Code, Prim P)> Prims(VkProject p)
    {
        var log = new List<string>();
        Pipeline.Detail(p, Urim.Default, log);
        foreach (var s in Pipeline.ColumnSheets(p, Urim.Default, log))
            foreach (var it in s.Build(p.Info).Items) yield return (s.Code, it);
    }

    [Fact]
    public void DemoAndModelSheetsAreValidForAutoCad()
    {
        var bad = Prims(Demo.Build()).Concat(Prims(Demo.Models()))
            .Select(x => (x.Code, x.P, Why: PrimCheck.Problem(x.P))).Where(x => x.Why is not null).ToList();
        foreach (var b in bad.Take(30)) output.WriteLine($"{b.Code}: {b.Why} – {PrimCheck.Describe(b.P)}");
        Assert.Empty(bad);
    }

    [Fact]
    public void PrimCheckCatchesWhatCrashesAutoCad()
    {
        Assert.NotNull(PrimCheck.Problem(new Hatch(new[] { new P2(0, 0), new P2(10, 0), new P2(20, 0) }, Layers.ConcreteFill)));
        Assert.NotNull(PrimCheck.Problem(new Hatch(new[] { new P2(0, 0), new P2(0, 0), new P2(0, 0), new P2(0, 0) }, Layers.ConcreteFill)));
        Assert.NotNull(PrimCheck.Problem(new Line(new P2(double.NaN, 0), new P2(1, 1), Layers.Bar)));
        Assert.NotNull(PrimCheck.Problem(new Text(new P2(0, 0), 0, "x", Layers.Text)));
        Assert.NotNull(PrimCheck.Problem(new Text(new P2(0, 0), 2.5, " ", Layers.Text)));
        Assert.NotNull(PrimCheck.Problem(new Dim(new P2(5, 5), new P2(5, 5), 3, 50, Layers.Dim)));
        Assert.Null(PrimCheck.Problem(new Hatch(new[] { new P2(0, 0), new P2(10, 0), new P2(10, 10), new P2(0, 10), new P2(0, 0) }, Layers.ConcreteFill)));
        Assert.Equal(4, PrimCheck.Loop(new[] { new P2(0, 0), new P2(10, 0), new P2(10, 0), new P2(10, 10), new P2(0, 10), new P2(0, 0) })!.Count);
    }
}
