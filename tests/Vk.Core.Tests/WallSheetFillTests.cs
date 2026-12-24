using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Raporti A.4: fletët K-M të mbushura – prerjet në fletën e murit, muret e ulëta bashkë, skicat një herë për fletë.</summary>
public class WallSheetFillTests
{
    static List<Sheet> Walls(VkProject p)
    {
        var log = new List<string>();
        var r = Urim.Default;
        Pipeline.Detail(p, r, log);
        return Pipeline.WallSheets(p, r, log).Where(s => s.Code.StartsWith("K-M-")).ToList();
    }

    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();
    static List<int> Sections(Sheet s) => Texts(s).Select(t => Regex.Match(t, @"^PRERJA (\d+)-\1$")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).ToList();

    [Fact]
    public void Sections_of_a_wall_fill_its_own_sheet_and_every_storey_is_drawn_once()
    {
        var sheets = Walls(Demo.Raft());
        // M1 dhe M2: pamja dhe 11 prerjet në një A1 vertikale secili (më parë 5 fletë)
        Assert.Equal(2, sheets.Count);
        foreach (var sh in sheets)
        {
            Assert.Equal(Formats.A1V.Name, sh.Format.Name);
            Assert.Equal(Enumerable.Range(1, 11), Sections(sh).OrderBy(x => x));
            Assert.Empty(sh.Warnings);
        }
    }

    [Fact]
    public void Repeated_stirrup_sketches_point_to_a_section_on_the_same_sheet()
    {
        int refs = 0;
        foreach (var sh in Walls(Demo.Walls()).Concat(Walls(Demo.Raft())))
        {
            var here = Sections(sh);
            foreach (var m in Texts(sh).Select(t => Regex.Match(t, @"^Skicat .*: si te prerja (\d+)-\1$")).Where(m => m.Success))
            {
                refs++;
                Assert.Contains(int.Parse(m.Groups[1].Value), here);
            }
            // fleta me prerje muri ka skicat të paktën një herë
            if (here.Count > 0 && !sh.Title.StartsWith("KAFAZI")) Assert.Contains(Texts(sh), t => t.StartsWith("SKICAT E HORIZONTALEVE"));
        }
        Assert.True(refs > 10);
    }

    [Fact]
    public void Single_wall_section_lies_horizontal_like_its_elevation()
    {
        // M2 i radierit shkon sipas Y: betoni i çdo prerjeje është më i gjerë se i lartë
        var sh = Walls(Demo.Raft()).Single(s => s.Title.StartsWith("M2"));
        var cuts = sh.Content.Items.OfType<Hatch>().Where(h => h.Layer == Layers.ConcreteFill)
                     .Select(h => { var b = Box.Empty; h.Extend(ref b); return b; }).Where(b => b.W > 100 && b.H < 20).ToList();
        Assert.True(cuts.Count >= 11, $"{cuts.Count} prerje horizontale");
    }

    [Fact]
    public void Walls_of_a_low_core_share_a_sheet_each_with_its_table_and_location()
    {
        var views = Walls(Demo.PlansOrganic()).Where(s => s.Title.Contains("PAMJET")).ToList();
        Assert.Equal(2, views.Count);
        foreach (var sh in views)
        {
            Assert.Equal(Formats.A2.Name, sh.Format.Name);
            var t = Texts(sh);
            Assert.Equal(2, t.Count(x => x.StartsWith("ELEMENTI – KAFAZI – MURI")));
            Assert.Equal(2, t.Count(x => x.StartsWith("VENDNDODHJA KAFAZI – MURI")));
            Assert.Equal(2, t.Count(x => x.StartsWith("TABELA PËRMBLEDHËSE")));
        }
        Assert.Equal("KAFAZI – MURI 1, MURI 2 – PAMJET DHE ARMIMI", views[0].Title);
    }

    [Fact]
    public void Core_sections_fill_the_paper_and_the_last_sheet_is_smaller()
    {
        var secs = Walls(Demo.Walls()).Where(s => s.Title.StartsWith("KAFAZI – PRERJET")).ToList();
        Assert.Equal(new[] { "KAFAZI – PRERJET 1-1 ÷ 6-6", "KAFAZI – PRERJET 7-7 ÷ 8-8" }, secs.Select(s => s.Title));
        Assert.Equal(new[] { Formats.A1.Name, Formats.A2H.Name }, secs.Select(s => s.Format.Name));
    }
}
