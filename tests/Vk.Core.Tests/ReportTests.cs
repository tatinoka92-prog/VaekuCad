using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Report;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Raporti teknik: numrat duhet të jenë ata të programit, çfarë mungon duhet thënë, dhe skedari Word duhet të hapet.</summary>
public class ReportTests
{
    static (ReportDoc D, VkProject P, Urim R, List<ElementCheck> Checks, List<string> Log) Of(VkProject p, Urim? rules = null, ReportInput? input = null)
    {
        var r = (rules ?? Urim.Default).For(p.Info); var log = new List<string>(); Pipeline.Detail(p, r, log); var checks = Pipeline.Check(p, r, log); var said = new List<string>(); return (ReportBuilder.Build(p, r, checks, input, said), p, r, checks, said);
    }
    static Chapter Ch(ReportDoc d, string no) => d.Chapters.Single(c => c.No == no);
    static IEnumerable<string> Texts(ReportDoc d) => d.Cover.Select(c => c.Value).Concat(d.Chapters.SelectMany(c => c.Blocks).SelectMany(b => b switch
    {
        Para x => new[] { x.Text }, Head x => new[] { x.Text }, Verdict x => new[] { x.Text }, Todo x => new[] { x.Text }, Figure x => x.Items.OfType<Text>().Select(t => t.S).Append(x.Caption), Facts x => x.Rows.SelectMany(q => new[] { q.Name, q.Value }), Table x => x.Rows.SelectMany(q => q).Concat(x.Heads).Append(x.Caption), _ => Array.Empty<string>(),
    }));
    static double Num(string s) => double.Parse(s.Replace(" ", ""), System.Globalization.CultureInfo.InvariantCulture);

    static void Sound(ReportDoc d, List<string> log)
    {
        Assert.Empty(log); Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12", "13", "14", "15", "A", "B", "C", "D" }, d.Chapters.Select(c => c.No)); foreach (var t in d.Chapters.SelectMany(c => c.Blocks).OfType<Table>()) { Assert.Equal(t.Heads.Count, t.Widths.Count); Assert.Equal(t.Heads.Count, t.Aligns.Length); Assert.NotEmpty(t.Rows); Assert.All(t.Rows, x => Assert.Equal(t.Heads.Count, x.Count)); }
        foreach (var s in Texts(d)) { Assert.DoesNotContain("NaN", s); Assert.DoesNotContain("∞", s); Assert.DoesNotContain("Infinity", s); Assert.DoesNotMatch(@"[_^]\{|\*\*", Docx.Plain(s)); }
        foreach (var f in d.Chapters.SelectMany(c => c.Blocks).OfType<Figure>()) { Assert.True(f.Area.W > 5 && f.Area.H > 5 && f.WidthMm is > 5 and <= 170, f.Caption); foreach (var t in f.Items.OfType<Text>()) { var e = Box.Empty; t.Extend(ref e); Assert.True(e.MinX >= f.Area.MinX - 1.5 && e.MaxX <= f.Area.MaxX + 1.5 && e.MinY >= f.Area.MinY - 1.5 && e.MaxY <= f.Area.MaxY + 1.5, $"{f.Caption}: «{t.S}» del jashtë figurës"); } }
    }

    [Fact]
    public void Without_analysis_the_report_says_what_is_missing()
    {
        var (d, _, r, checks, log) = Of(Demo.Raft(3)); Sound(d, log); foreach (var no in new[] { "10", "11", "C" }) Assert.Contains(Ch(d, no).Missing, m => m.Contains("MIDAS")); Assert.Contains(Ch(d, "15").Blocks.OfType<Verdict>(), v => !v.Ok && v.Text.Contains("Analiza e plotë mungon"));
        // lista e dritares thotë të njëjtat mungesa si raporti
        Assert.Equal(ReportBuilder.Chapters.Select(c => c.No), d.Chapters.Select(c => c.No)); foreach (var c in ReportBuilder.Chapters.Where(c => c.Fields.Length > 0 || c.Analysis)) Assert.NotEmpty(Ch(d, c.No).Missing); var full = new ReportInput(); foreach (var f in ReportInput.Fields) full[f.Key] = "e dhënë"; var df = ReportBuilder.Build(Demo.Raft(1), r, checks, full); foreach (var no in new[] { "1", "3", "4", "6" }) Assert.Empty(Ch(df, no).Missing);
        // të dhënat e projektuesit hyjnë te vendi i tyre dhe nuk kërkohen më
        Assert.NotEmpty(Ch(d, "1").Missing); var input = new ReportInput { ["perdorimi"] = "zyra" }; var d2 = ReportBuilder.Build(Demo.Raft(1), r, checks, input); Assert.Empty(Ch(d2, "1").Missing); Assert.Contains(Ch(d2, "1").Blocks.OfType<Facts>().First().Rows, x => x.Value == "zyra"); input.Skip.Add("B"); Assert.DoesNotContain(ReportBuilder.Build(Demo.Raft(1), r, checks, input).Chapters, c => c.No == "B");
    }

    [Fact]
    public void The_numbers_are_those_of_the_program()
    {
        var (d, p, r, checks, log) = Of(Demo.Walls(3)); Sound(d, log); var conc = ConcreteTakeoff.Of(p, r).Where(x => x.What != ConcreteTakeoff.Lean).ToList(); var steel = Quantities.All(p, r, asSheets: true).SelectMany(q => q.Sched.Rows).Sum(b => Urim.KgPerM(b.Dia) * b.LengthMm / 1000 * b.PerElement * b.Elements);
        var t = Ch(d, "14").Blocks.OfType<Table>().ToList(); var all = t[0].Rows[^1]; Assert.Equal(conc.Sum(x => x.Volume), Num(all[1]), 0.051); Assert.Equal(conc.Sum(x => x.Formwork), Num(all[2]), 0.51); Assert.Equal(steel, Num(all[3]), 0.51); Assert.Equal(steel, Num(t[2].Rows[^1][3]), 0.51); Assert.Equal(conc.Sum(x => x.Volume), Num(t[1].Rows[^1][1]), 0.051);
        var res = Ch(d, "15").Blocks.OfType<Table>().First(); Assert.Equal(checks.Count, res.Rows.Sum(x => int.Parse(x[1]))); Assert.Equal(checks.Count(c => c.Status == Status.Ok), res.Rows.Sum(x => int.Parse(x[2]))); Assert.Equal(checks.Count, Ch(d, "B").Blocks.OfType<Table>().Sum(x => x.Rows.Sum(q => int.Parse(q[5]))));
    }

    /// <summary>Pesha e dheut te raporti është ajo që përdoret: pas mureve të bazamentit γ i shtytjes, mbi themelet pesha e mbushjes.</summary>
    [Fact]
    public void The_soil_of_the_report_is_the_soil_of_the_design()
    {
        List<(string, string)> Soil(VkProject p, Urim r) => Ch(ReportBuilder.Build(p, r.For(p.Info), new List<ElementCheck>()), "4").Blocks.OfType<Facts>().SelectMany(f => f.Rows).Select(q => (q.Name, q.Value)).ToList();
        var r = new Urim { SoilGamma = 20, SoilK0 = 0.55, Surcharge = 7 }; var w = Soil(Demo.Walls(2), r); var e = Assert.Single(w, x => x.Item1 == "Dheu pas mureve të bazamentit"); Assert.Contains("20 kN/m³", e.Item2); Assert.Contains("0.55", e.Item2); Assert.Contains("7 kPa", e.Item2); Assert.DoesNotContain(w, x => x.Item1 == "Pesha vëllimore");
        Assert.DoesNotContain(Soil(Demo.Beams(1), r), x => x.Item1 == "Dheu pas mureve të bazamentit");
    }

    [Fact]
    public void Many_marks_are_summed_by_section_and_bars()
    {
        var (d, _, _, checks, log) = Of(Demo.Beams(3)); Sound(d, log); var beams = checks.Where(e => e.Cat == Cat.Beam).ToList(); var t = Ch(d, "12").Blocks.OfType<Table>().Single(x => x.Caption.StartsWith("Trarët")); bool many = beams.Select(b => b.Mark).Distinct().Count() > 40;
        Assert.Equal(many, t.Caption.Contains("sipas seksionit")); Assert.Equal(beams.Count, t.Rows.Sum(x => int.Parse(x[many ? 3 : 2]))); foreach (var c in ReportBuilder.Chapters) Assert.Contains(d.Chapters, x => x.No == c.No && c.Title.EndsWith(x.Title));
    }

    [Fact]
    public async Task With_analysis_every_chapter_is_filled()
    {
        var (p, map, fake) = ForceDesignTests.Sent(); p.Results = await ForceDesignTests.Pull(map, fake); var (d, _, r, _, log) = Of(p, ForceDesignTests.Rules()); Sound(d, log); foreach (var no in new[] { "8", "10", "11", "C" }) Assert.Empty(Ch(d, no).Missing);
        var m = Ch(d, "10").Blocks.OfType<Table>().Single(); Assert.Equal("0.620", m.Rows[0][1]); Assert.Equal(p.Results.Modes.Sum(x => x.MassX), Num(m.Rows[^1][4]), 0.01); var dr = Ch(d, "11").Blocks.OfType<Table>().Last(); var top = ForceDesign.Drifts(p, r).Max(x => x.Ratio) * 100; Assert.Equal(top, dr.Rows.Max(x => Math.Max(Num(x[3]), Num(x[5]))), 0.006);
        Assert.NotEmpty(Ch(d, "C").Blocks.OfType<Figure>()); Assert.Contains(Ch(d, "12").Blocks.OfType<Figure>(), f => f.Caption.Contains("N–M"));
    }

    [Fact]
    public void The_word_file_is_well_formed()
    {
        var (d, _, _, _, log) = Of(Demo.Raft(2)); Assert.Empty(log); var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="); int n = 0; var bytes = Docx.Bytes(d, (_, _, _) => { n++; return png; }); using var zip = new ZipArchive(new MemoryStream(bytes)); XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        foreach (var e in zip.Entries.Where(e => e.Name.EndsWith(".xml") || e.Name.EndsWith(".rels"))) { using var s = e.Open(); XDocument.Load(s); } using var doc = zip.GetEntry("word/document.xml")!.Open(); var x = XDocument.Load(doc); Assert.Equal(d.Chapters.Count, x.Descendants(w + "bookmarkStart").Count(b => Regex.IsMatch((string)b.Attribute(w + "name")!, "^kap")));
        Assert.Equal(n, zip.Entries.Count(e => e.FullName.StartsWith("word/media/"))); Assert.Equal(1 + d.Chapters.Sum(c => c.Blocks.OfType<Figure>().Count()), n); foreach (var t in x.Descendants(w + "tbl")) { int cols = t.Element(w + "tblGrid")!.Elements().Count(); Assert.All(t.Elements(w + "tr"), q => Assert.Equal(cols, q.Elements(w + "tc").Count())); }
    }
}
