using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Detajet e nyjeve në fletën e kolonës (si detaji i arkitravës te muret): nyja kolonë–soletë me kthesën 1:6 dhe l0,
/// maja me kthimin 90°, këmba në themel; në shtyllën e lirë djathtas, pa e zmadhuar fletën.
/// </summary>
public class ColumnJointTests
{
    static readonly Urim R = new() { ColumnAlike = 0 };

    static List<Sheet> Columns(SheetOptions? opt = null)
    {
        var p = Demo.Build();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        return Pipeline.ColumnSheets(p, R, log, 1, opt);
    }

    static List<Text> Texts(Sheet s) => s.Content.Items.OfType<Text>().ToList();

    [Fact]
    public void Column_sheet_gets_joint_details_at_1_25_on_the_same_A2_sheet()
    {
        foreach (var sh in Columns())
        {
            Assert.Equal(Formats.A2.Name, sh.Format.Name);
            var t = Texts(sh);
            var titles = t.Where(x => x.S.StartsWith("DETAJI I ")).ToList();
            Assert.Contains(titles, x => x.S.StartsWith("DETAJI I NYJËS N"));
            Assert.Contains(titles, x => x.S.StartsWith("DETAJI I MAJËS N"));
            Assert.Equal(titles.Count, titles.Select(x => x.S).Distinct().Count());
            Assert.Equal("1:50, 1:20, 1:25", sh.Scales);
            Assert.Empty(sh.Warnings);
            // mbivendosja mbi soletë dhe kthesa 1:6 në detajin e nyjës, kthimi 90° te maja
            var dims = sh.Content.Items.OfType<Dim>().Select(d => d.Value).ToList();
            Assert.Contains(dims, v => v.StartsWith("l0="));
            Assert.Contains(t, x => x.S == "1:6");
            Assert.Contains(t, x => x.S.Contains("kthim 90°"));
            // çdo detaj ka emrin e vet edhe në pamje (brenda soletës së nyjes)
            foreach (var n in titles.Select(x => x.S.Split(' ')[^1]))
                Assert.Contains(t, x => x.S == n && x.Layer == Layers.Title);
            // detajet rrinë në një shtyllë ngjitur me skajin e djathtë të fushës së vizatimit
            double right = sh.Format.Area.MaxX;
            Assert.All(titles, x => Assert.True(x.At.X > right - 70, $"{x.S} @ {x.At.X:0} larg skajit {right:0}"));
        }
    }

    /// <summary>Kolona e shkurtër: detajet që nuk nxënë në shtyllën djathtas zënë vendin bosh nën pamje, në 1:25, dhe asnjë nuk mungon.</summary>
    [Fact]
    public void Details_without_room_on_the_right_go_under_a_short_column()
    {
        var p = Demo.Build(6); var log = new List<string>(); Pipeline.Detail(p, Urim.Default, log); var sh = Assert.Single(Pipeline.ColumnSheets(p, Urim.Default, log));
        var t = Texts(sh); var titles = t.Where(x => x.S.StartsWith("DETAJI I ")).ToList(); var names = t.Where(x => x.Layer == Layers.Title && x.S.Length == 2 && x.S[0] == 'N').Select(x => x.S).Distinct().ToList();
        Assert.Empty(sh.Warnings); Assert.EndsWith("1:25", sh.Scales); Assert.Equal(names.Count, titles.Count);
        double elev = t.First(x => x.S.StartsWith("KOLONA K1")).At.X, foot = t.Where(x => x.S == "THEMELI").Min(x => x.At.Y); var under = titles.Where(x => x.At.X < elev + 100).ToList();
        Assert.True(under.Count >= 2, $"{under.Count}"); Assert.All(under, x => Assert.True(x.At.Y < foot, $"{x.S} @ {x.At.Y:0}, këmba {foot:0}"));
        Assert.Single(under.GroupBy(x => Math.Round(x.At.Y)));      // majat në një rresht
    }

    [Fact]
    public void Joints_with_the_same_concrete_and_bars_share_one_detail()
    {
        var sh = Columns()[0];
        // K1: KATI 4, 5, 6 (40x50) janë një tip; nyja KATI 3 (40x60 → 40x50) ka detajin e vet
        var t = Texts(sh).Select(x => x.S).ToList();
        Assert.Contains(t, x => x.Contains("(3 nyje)"));
        Assert.Contains(t, x => x.Contains("40x60 → 40x50"));
    }

    [Fact]
    public void Detail_scale_can_be_chosen_by_hand_for_columns_and_walls()
    {
        var opt = new SheetOptions();
        Assert.Null(opt.Set("K1", null, null, null, 50));
        Assert.NotNull(opt.Set("K1", null, null, null, 30));
        var sh = Columns(opt)[0];
        var det = Texts(sh).Where(x => x.S.StartsWith("DETAJI I ")).ToList();
        Assert.NotEmpty(det);
        Assert.Equal(Formats.A2.Name, sh.Format.Name);
        // shkalla pranë titullit (ViewTitle: "SH. 1:x" në të njëjtën kuotë)
        foreach (var d in det)
            Assert.Contains(Texts(sh), x => x.S == "SH. 1:50" && Math.Abs(x.At.Y - d.At.Y) < 0.01);

        // muret: arkitra në 1:50 me prerjen a-a në 1:25
        var wo = new SheetOptions();
        Assert.Null(wo.Set("K-M", null, null, null, 50));
        var p = Demo.Walls();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var walls = Pipeline.WallSheets(p, R, log, 1, wo);
        var w = walls.Single(s => s.Title == "KAFAZI – MURI 1 – PAMJA DHE ARMIMI");
        var a1 = w.Content.Items.OfType<Text>().First(x => x.S == "DETAJI I ARKITRAVËS A1");
        Assert.Contains(w.Content.Items.OfType<Text>(), x => x.S == "SH. 1:50" && Math.Abs(x.At.Y - a1.At.Y) < 0.01);
        Assert.Contains("1:25", w.Scales);
        Assert.Empty(w.Warnings);
    }
}
