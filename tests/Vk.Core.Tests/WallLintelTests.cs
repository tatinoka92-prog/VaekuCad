using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Detaji i arkitravës mbi derë në fletën e murit, dhe zgjedhja me dorë e formatit dhe e shkallëve (Urimi: "nganiher e
/// zgjedh un shkallen e vizatimit si dhe fleten").
/// </summary>
public class WallLintelTests
{
    static readonly Urim R = Urim.Default;

    static List<Sheet> Walls(SheetOptions? opt = null)
    {
        var p = Demo.Walls();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        return Pipeline.WallSheets(p, R, log, 1, opt);
    }

    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Wall_with_doors_gets_one_lintel_detail_per_type_with_section_and_the_elevation_points_to_it()
    {
        var sheets = Walls();
        var withDoor = sheets.Where(s => Texts(s).Any(t => t.StartsWith("arkitra "))).ToList();
        Assert.NotEmpty(withDoor);
        foreach (var sh in withDoor)
        {
            var t = Texts(sh);
            var names = t.Where(x => x.StartsWith("DETAJI I ARKITRAVËS ")).Select(x => x[20..]).ToList();
            Assert.NotEmpty(names);
            Assert.Equal(names.Count, names.Distinct().Count());
            // çdo etiketë "arkitra …" e pamjes tregon detajin e vet, dhe çdo detaj ka prerjen a-a
            var refs = t.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x, @"^detaji A\d+")).ToList();
            Assert.Equal(t.Count(x => x.StartsWith("arkitra ")), refs.Count);
            Assert.Equal(names.Count, t.Count(x => x == "PRERJA a-a"));
            foreach (var n in refs.Select(x => x[7..]))
                Assert.Contains(n, names);
            // shufrat e arkitrës me gjatësi, stafat me hap, zgjatjet l0 dhe dera në kuota
            Assert.Contains(t, x => System.Text.RegularExpressions.Regex.IsMatch(x, @"^\d+Ø16 L=\d+$"));
            Assert.Contains(t, x => System.Text.RegularExpressions.Regex.IsMatch(x, @"^\d+ StØ8/\d+(\.5)? L=\d+$"));
            Assert.Contains(t, x => x.StartsWith("dera 90/210"));
            Assert.Contains("1:25", sh.Scales);
            Assert.Empty(sh.Warnings);
        }
    }

    [Fact]
    public void Lintel_detail_keeps_the_wall_sheet_at_the_same_format()
    {
        // pa detajin K-M e murit me derë ishte A2: detaji nuk e zmadhon fletën (kalon në 1:50 kur 1:25 nuk nxë)
        var sh = Walls().Single(s => s.Title == "KAFAZI – MURI 1 – PAMJA DHE ARMIMI");
        Assert.Equal(Formats.A2.Name, sh.Format.Name);
        Assert.Contains(Texts(sh), x => x.StartsWith("DETAJI I ARKITRAVËS A1"));
    }

    [Fact]
    public void Format_and_scales_chosen_by_hand_for_the_walls_are_used()
    {
        var opt = new SheetOptions();
        Assert.Null(opt.Set("K-M", "A1V", 75, 20));
        var sheets = Walls(opt);
        var elev = sheets.Where(s => s.Title.EndsWith("PAMJA DHE ARMIMI")).ToList();
        Assert.NotEmpty(elev);
        Assert.All(elev, s => { Assert.Equal(Formats.A1V.Name, s.Format.Name); Assert.StartsWith("1:75", s.Scales); });
        var secs = sheets.Where(s => s.Title.Contains("PRERJ") && !s.Title.Contains("BAZAMENT")).ToList();
        Assert.NotEmpty(secs);
        Assert.All(secs, s => Assert.Equal("1:20", s.Scales));

        // një mur i vetëm: zgjedhja e murit para asaj të llojit të fletës; "Auto" e fshin
        Assert.Null(opt.Set("KAFAZI – MURI 2", "A0V", 50, null));
        var m2 = Walls(opt).Single(s => s.Title == "KAFAZI – MURI 2 – PAMJA DHE ARMIMI");
        Assert.Equal(Formats.A0V.Name, m2.Format.Name);
        Assert.StartsWith("1:50", m2.Scales);
        Assert.Null(opt.Set("K-M", "Auto", 0, 0));
        Assert.False(opt.PerMark.ContainsKey("K-M"));
        Assert.NotNull(opt.Set("K1", "A7", null, null));
        Assert.NotNull(opt.Set("K1", null, 60, null));
    }

    [Fact]
    public void View_scale_chosen_for_one_column_is_used_and_the_others_stay_automatic()
    {
        var p = Demo.Build();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var auto = Pipeline.ColumnSheets(p, R, log);
        var first = auto[0];
        string mark = first.Title.Replace("ARMIMI I KOLONËS ", "").Split(' ')[0];
        var opt = new SheetOptions();
        Assert.Null(opt.Set(mark, null, 75, 25));
        var sheets = Pipeline.ColumnSheets(p, R, log, 1, opt);
        var mine = sheets.Single(s => s.Title == first.Title);
        Assert.Equal("1:75, 1:25", mine.Scales);
        // të tjerat si më parë
        foreach (var s in sheets.Where(s => s.Title != first.Title))
            Assert.Equal(auto.Single(x => x.Title == s.Title).Scales, s.Scales);
    }
}
