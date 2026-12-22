using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

public class SheetTests(ITestOutputHelper output)
{
    static List<Sheet> DemoSheets(int floors = 7, SheetOptions? opt = null)
    {
        var p = Demo.Build(floors);
        var log = new List<string>();
        Pipeline.Detail(p, Urim.Default, log);
        return Pipeline.ColumnSheets(p, Urim.Default, log, 1, opt);
    }

    static P2 TextAt(Sheet s, string prefix) =>
        s.Content.Items.OfType<Text>().First(t => t.S.StartsWith(prefix)).At;

    /// <summary>
    /// Urimi: pamja mbetet 1:50 (prerjet 1:20) dhe zë gjithë lartësinë e fletës – lartësia e kolonës përcakton formatin:
    /// pak kate → fletë më e vogël, shumë kate → fletë më e madhe (gjithmonë vertikale).
    /// </summary>
    [Theory]
    [InlineData(2, "A3 vertikal")]
    [InlineData(5, "A2")]
    [InlineData(11, "A1 vertikal")]
    public void ElevationScaleIsFixedAndTheHeightPicksTheSheet(int floors, string format)
    {
        var sh = DemoSheets(floors);
        Assert.All(sh, s => Assert.Equal("1:50, 1:20", s.Scales));
        Assert.All(sh, s => Assert.Equal(format, s.Format.Name));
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
        // etiketat vertikale të korsive (nØd L=) janë në hap të njëjtë
        var s = DemoSheets()[0];
        var xs = s.Content.Items.OfType<Text>().Where(t => t.S.Contains(" L=") && Math.Abs(t.Rot) > 1)
                  .Select(t => Math.Round(t.At.X, 2)).Distinct().OrderBy(x => x).ToList();
        Assert.True(xs.Count >= 2);
        var steps = xs.Zip(xs.Skip(1), (a, b) => Math.Round(b - a, 2)).Distinct().ToList();
        Assert.Single(steps);
    }

    [Fact]
    public void ColumnSheetsAreA2PortraitWhenTheyFit()
    {
        var sheets = DemoSheets();
        Assert.Equal(2, sheets.Count);
        Assert.All(sheets, s => Assert.Equal(Formats.A2, s.Format));
        Assert.Equal(new[] { "K-K-01", "K-K-02" }, sheets.Select(s => s.Code));
    }

    [Fact]
    public void TallColumnKeepsTheElevationScaleOnALargerSheet()
    {
        // ~27 m (9 kate): pamja mbetet 1:50 dhe fleta rritet (Urimi), jo pamja e zvogëluar në A2
        var sheets = DemoSheets(8);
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
