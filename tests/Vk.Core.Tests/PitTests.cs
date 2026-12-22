using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Gropa e ashensorit (demo Walls): njohja në plan, hapja në radier, armimi si Objekti D K.06 (U-X/U-Y sipër e poshtë,
/// sythe në anësoret më të trasha se muret e kafazit, gjatësoret, kalorësit) dhe fleta K-TH A2 horizontale si K.06.
/// </summary>
public class PitTests(ITestOutputHelper output)
{
    static readonly Urim R = Urim.Default;
    static readonly Lazy<VkProject> P = new(() => Demo.Walls());
    static readonly Lazy<List<PitDesign>> D = new(() =>
    {
        var log = new List<string>();
        return PitDesign.Run(P.Value, R, log, SlabDesign.Run(P.Value, R));
    });
    static readonly Lazy<List<Sheet>> Sheets = new(() => Pipeline.SlabSheets(P.Value, R, new List<string>()));

    static Sheet PitSheet => Sheets.Value.Single(s => s.Title.StartsWith("GROPA E ASHENSORIT"));

    [Fact]
    public void Pit_is_recognised_and_cut_out_of_the_raft()
    {
        var pit = P.Value.Elements.Single(e => e.Mark == "G1");
        Assert.Equal(SlabKind.Pit, PlanSheet.KindOf(pit));

        var fl = PlanSheet.Floors(P.Value, R).First();
        var ps = Assert.Single(fl.Slabs, s => s.Kind == SlabKind.Pit);
        // anësoret sa fundi kur modeli nuk i jep (Objekti D: radier 60, fund 60, anësore 60 > muret 30)
        Assert.Equal(ps.H, ps.Wall, 0);
        Assert.True(ps.Wall > P.Value.Of(Cat.Wall).Min(w => w.B));
        var c = Geo.Centroid(ps.Outer);
        var raft = fl.Slabs.Single(s => s.Kind == SlabKind.Raft && Geo.Inside(s.Outer, c));
        Assert.Contains(raft.Holes, h => Geo.Inside(h, c));
    }

    [Fact]
    public void Pit_reinforcement_follows_the_K06_scheme_and_passes()
    {
        var pd = Assert.Single(D.Value);
        Assert.False(pd.Fail, string.Join("; ", pd.Warnings));
        Assert.True(pd.HasRaft && pd.Below);
        Assert.Equal(pd.Tf, pd.Tw, 0);
        Assert.Equal(new[] { "U-X", "U-Y", "sythe", "gjatësore X", "gjatësore Y", "kalorës" }, pd.Bars.Select(b => b.Name));
        Assert.Equal(Enumerable.Range(1, pd.Bars.Count), pd.Bars.Select(b => b.Nr));

        // fundi: U me Ø ≥ Ø e radierit, sipër e poshtë (numri çift), krahët brenda trashësisë së fundit
        var ux = pd.Bars[0];
        Assert.True(ux.Dia >= Math.Max(14, pd.RaftDia));
        Assert.Equal(0, ux.Count % 2);
        Assert.True(ux.Sketch[0].X < pd.Tf - 2 * pd.Cover);
        Assert.True(pd.AsFloorProv >= pd.AsFloorReq);
        Assert.True(pd.AsWallProv >= pd.AsWallReq);

        // etiketat e skicës mbledhin L (cm të plota, si te tabela)
        foreach (var b in pd.Bars.Where(b => b.Shape is "U" or "kalorës"))
        {
            var seg = Enumerable.Range(1, b.Sketch.Count - 1).Select(i => (b.Sketch[i] - b.Sketch[i - 1]).Len).ToList();
            Assert.Equal(b.Length, seg.Sum(), 0);
            Assert.All(seg, s => Assert.Equal(0, s % 10, 0));
        }

        // sythet e mbyllura në anësore; kalorësit 1 copë / 2 m² e bllokut
        var loop = pd.Bars.Single(b => b.Name == "sythe");
        Assert.Equal(BarRole.Stirrup, loop.Role);
        var ch = pd.Bars.Single(b => b.Name == "kalorës");
        double area = (pd.Bx + 2 * pd.Tw) * (pd.By + 2 * pd.Tw) / 1e6;
        Assert.Equal((int)Math.Ceiling(area / R.PitChairArea), ch.Count);
        Assert.All(pd.Bars, b => Assert.True(b.Length <= 12000 && b.Length % R.LengthStep == 0, $"{b.Name} L={b.Length}"));
    }

    [Fact]
    public void Pit_sheet_is_an_A2_landscape_like_K06_with_sections_sketches_and_table()
    {
        var s = PitSheet;
        Assert.StartsWith("K-TH", s.Code);
        Assert.Equal(Formats.A2H.Name, s.Format.Name);
        Assert.DoesNotContain(s.Warnings, w => w.Contains("nuk nxë"));
        var texts = s.Content.Items.OfType<Text>().Select(t => t.S).ToList();
        foreach (var want in new[] { "PLANI I GROPËS G1", "PRERJA a-a – ARMIMI", "PRERJA b-b – ARMIMI", "SKICAT E SHUFRAVE", "sipër e poshtë: e njëjta formë", "shufrat e pllakës" })
            Assert.Contains(texts, t => t.Contains(want));
        Assert.Contains(s.Notes, n => n.Contains("kalorës"));

        NoOverlaps(s, output);
    }

    internal static void NoOverlaps(Sheet s, ITestOutputHelper output)
    {
        var e = s.Content.Extents; var a = s.Format.Area;
        Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5,
            $"{s.Code}: përmbajtja {e.MinX:0},{e.MinY:0}–{e.MaxX:0},{e.MaxY:0} del jashtë {a.MinX:0},{a.MinY:0}–{a.MaxX:0},{a.MaxY:0}");
        var d = s.Build(new ProjectInfo { Object = "PROVË", Engineer = "Ing.", Date = "12.2026" });
        var boxes = d.Items.OfType<Text>().Where(t => t.S.Trim().Length > 0)
                     .Select(t => { var b = Box.Empty; t.Extend(ref b); return (t, b: b.Inflate(-0.15)); }).ToList();
        var bad = new List<string>();
        for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++)
                if (boxes[i].b.Overlaps(boxes[j].b))
                    bad.Add($"'{boxes[i].t.S}' @{boxes[i].t.At} × '{boxes[j].t.S}' @{boxes[j].t.At}");
        foreach (var x in bad.Take(20)) output.WriteLine($"{s.Code}: {x}");
        Assert.Empty(bad);
    }

    [Fact]
    public void Two_adjacent_lifts_share_one_pit_with_a_divider_wall_down_to_the_floor()
    {
        var p = Demo.Walls(lifts: 2);
        var pd = Assert.Single(PitDesign.Run(p, R, null, SlabDesign.Run(p, R)));
        var dv = Assert.Single(pd.Dividers);
        Assert.True(dv.AlongY);
        Assert.Equal(250, dv.T, 0);
        Assert.Equal(pd.By, dv.Len, 0);
        Assert.Equal(2, pd.CellsX.Count);
        // fundi llogaritet me qelizën (jo me gjithë gropën)
        Assert.Contains(pd.Checks, c => c.Contains($"l = {(Math.Min(pd.CellsX.Max(q => q.B - q.A), pd.By) + pd.Tw) / 1000:0.00} m"));
        Assert.False(pd.Fail, string.Join("; ", pd.Warnings));
        Assert.Contains(pd.Bars, b => b.Name == "sythe ndarëse" && b.Role == BarRole.Stirrup);
        Assert.Contains(pd.Bars, b => b.Name == "gjatësore ndarëse" && b.Length >= pd.By + 2 * (pd.Tw - pd.Cover) - 1);

        var sh = Pipeline.SlabSheets(p, R, new List<string>()).Single(s => s.Title.StartsWith("GROPA E ASHENSORIT"));
        Assert.Contains(sh.Notes, n => n.Contains("mur ndarës"));
        Assert.Contains(sh.Content.Items.OfType<Text>(), t => t.S.Contains("sythe të murit ndarës"));
        Assert.DoesNotContain(sh.Warnings, w => w.Contains("nuk nxë"));
        NoOverlaps(sh, output);
    }

    [Fact]
    public void Two_separate_lifts_give_two_identical_pits_on_one_sheet()
    {
        var p = Demo.Walls(lifts: 2, apart: true);
        var pd = Assert.Single(PitDesign.Run(p, R, null, SlabDesign.Run(p, R)));
        Assert.Equal(2, pd.Same);
        Assert.Empty(pd.Dividers);
        var sh = Pipeline.SlabSheets(p, R, new List<string>()).Single(s => s.Title.StartsWith("GROPA E ASHENSORIT"));
        Assert.Contains("(×2)", sh.Title);
        Assert.Equal(Formats.A2H.Name, sh.Format.Name);
        NoOverlaps(sh, output);
    }
}
