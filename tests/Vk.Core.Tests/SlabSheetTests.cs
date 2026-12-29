using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Armimi i soletave K-S dhe i radierit K-TH mbi bazën e planeve K-SP: rrjetat EC2 9.3, gjatësitë me numra fiks,
/// shufrat ≤ 12 m, shtesat mbi mbështetjet, shufrat rreth hapjeve, format organike me L=var dhe kolona djathtas
/// (nga poshtë lart: çelësi, legjenda, përmbledhja, tabela e hekurit).
/// </summary>
public class SlabSheetTests
{
    static readonly Urim R = Urim.Default;

    static readonly Lazy<VkProject> Plans = new(() => Demo.Plans());
    static readonly Lazy<VkProject> Organic = new(() => Demo.PlansOrganic());
    static readonly Lazy<List<SlabFloorDesign>> PlanDesign = new(() => SlabDesign.Run(Plans.Value, R));
    static readonly Lazy<List<SlabFloorDesign>> OrganicDesign = new(() => SlabDesign.Run(Organic.Value, R));
    static readonly Lazy<List<Sheet>> AllSheets = new(() => Pipeline.SlabSheets(Plans.Value, R, new List<string>()));
    /// <summary>Fletët me plan; detaji që nuk nxë pranë asnjë plani ka fletën e vet.</summary>
    static readonly Lazy<List<Sheet>> PlanSheets = new(() => AllSheets.Value.Where(s => s.Title.StartsWith("ARMIMI")).ToList());

    static IEnumerable<SlabSet> Mesh(IEnumerable<SlabFloorDesign> d) => d.SelectMany(f => f.Sets).Where(s => s.Role == SlabSet.Mesh);

    [Fact]
    public void Every_floor_gets_one_sheet_per_layer_and_direction_at_1_100()
    {
        var sheets = PlanSheets.Value;
        var fls = PlanDesign.Value;
        // radieri ka edhe një fletë: shtesat e poshtme (plasaritja nën kolonat e mesit, fundet e mureve) me tabelën e shpimit
        var more = Assert.Single(sheets, s => s.Title.Contains("SHTESAT E POSHTME")); Assert.Equal("K-TH-06", more.Code); Assert.Equal(fls.Count * 4 + 1, sheets.Count);
        // detaji i skajit të radierit nuk humbet: në fletën më të vogël, pas planeve të radierit
        var det = Assert.Single(AllSheets.Value.Except(sheets)); Assert.StartsWith("RADIERI: DETAJI I SKAJIT DHE KALORËSIT", det.Title); Assert.Equal(Formats.A3.Name, det.Format.Name); Assert.Equal("K-TH-05", det.Code);
        Assert.All(sheets, s => Assert.Equal("1:100", s.Scales));
        Assert.All(sheets, s => Assert.Matches(@"^K-(S|TH)-\d\d$", s.Code));
        Assert.Equal(5, sheets.Count(s => s.Code.StartsWith("K-TH-")));
        Assert.Single(sheets.Select(s => s.Format.Name).Distinct());
        foreach (var (layer, dir) in new[] { ("RRJETA E POSHTME", "DREJTIMI X"), ("RRJETA E POSHTME", "DREJTIMI Y"), ("RRJETA E SIPËRME", "DREJTIMI X"), ("RRJETA E SIPËRME", "DREJTIMI Y") })
            Assert.Contains(sheets, s => s.Content.Items.OfType<Text>().Any(t => t.S.StartsWith("ARMIMI I SOLETËS") && t.S.Contains(layer) && t.S.Contains(dir)));
        Assert.Contains(sheets, s => s.Content.Items.OfType<Text>().Any(t => t.S.StartsWith("ARMIMI I RADIERIT")));
        Assert.Contains(sheets, s => s.Content.Items.OfType<Text>().Any(t => t.S.Contains("TIP NË KUOTAT")));
    }

    [Fact]
    public void The_bar_table_sits_above_the_legend_and_the_level_key_at_the_bottom()
    {
        // Urimi: tabela e hekurit vendoset sipër legjendës; legjenda mbi çelësin e kuotave
        foreach (var s in PlanSheets.Value)
        {
            var tx = s.Content.Items.OfType<Text>().ToList();
            double Y(string t) => tx.First(x => x.S == t).At.Y;
            double table = Y("TABELA E HEKURIT"), legend = Y("LEGJENDA"), key = Y("ÇELËSI I KUOTAVE");
            Assert.True(table > legend, $"{s.Code}: tabela nuk është sipër legjendës");
            Assert.True(legend > key, $"{s.Code}: legjenda nuk është sipër çelësit");
            Assert.Contains(tx, x => x.S == "TABELA PËRMBLEDHËSE");
            // kolona djathtas: djathtas planit (akset e planit janë majtas tabelës)
            double tableX = tx.First(x => x.S == "TABELA E HEKURIT").At.X;
            Assert.All(tx.Where(x => x.Bold && x.S.Length == 1 && "123456ABCD".Contains(x.S[0])), b => Assert.True(b.At.X < tableX));
        }
    }

    [Fact]
    public void All_sheets_share_the_k_sp_frame_so_the_floors_lie_on_top_of_each_other()
    {
        var sheets = PlanSheets.Value;
        static List<(string, double, double)> Bubbles(Sheet s) => s.Content.Items.OfType<Text>()
            .Where(t => t.Bold && t.S.Length == 1 && "123456ABCD".Contains(t.S[0]))
            .Select(t => (t.S, Math.Round(t.At.X, 3), Math.Round(t.At.Y, 3))).OrderBy(q => q.Item1).ThenBy(q => q.Item2).ThenBy(q => q.Item3).ToList();
        var first = Bubbles(sheets[0]);
        Assert.NotEmpty(first);
        foreach (var s in sheets.Skip(1)) Assert.Equal(first, Bubbles(s).Take(first.Count).ToList());
    }

    [Fact]
    public void Meshes_follow_ec2_and_the_studio_choices()
    {
        foreach (var fd in PlanDesign.Value)
            foreach (var pd in fd.Panels)
                for (int j = 0; j < 2; j++)
                {
                    var dias = fd.Raft ? R.RaftDia : R.SlabDia;
                    Assert.Contains((int)pd.Bot[j].D, dias);
                    Assert.Contains((int)pd.Top[j].D, dias);
                    Assert.Contains((int)pd.Bot[j].S, R.SlabSpacing);
                    // EC2 9.3.1.1: hapi ≤ 3h dhe ≤ 400 (kryesore); rrjeta minimale Ø8/20
                    Assert.True(pd.Bot[j].S <= Math.Min(3 * pd.H, 400));
                    Assert.True(pd.ProvBot(j) >= 251 - 1 && pd.ProvTop(j) >= 251 - 1);
                    Assert.True(pd.ProvBot(j) >= pd.AsBot[j] - 1, $"{fd.Fl.Levels[0].Name}: As e poshtme nuk mjafton");
                    Assert.True(pd.ProvTop(j) >= pd.AsTop[j] - 1, $"{fd.Fl.Levels[0].Name}: As e sipërme nuk mjafton");
                }
    }

    [Fact]
    public void Bars_have_round_lengths_and_never_exceed_twelve_metres()
    {
        foreach (var fd in PlanDesign.Value.Concat(OrganicDesign.Value))
            foreach (var s in fd.Sets)
            {
                bool ramp = s.Panel >= 0 && s.Panel < fd.Panels.Count && fd.Panels[s.Panel].P.S.Kind == SlabKind.Ramp;
                foreach (var b in s.Bars)
                {
                    Assert.True(b.Length <= R.MaxBarLength, $"shufra {b.Length} mm > 12 m");
                    // gjatësitë me numra fiks (çdo 5 cm), si te kolonat dhe trarët; rampa matet në pjerrësi
                    if (!ramp) Assert.True(Math.Abs(b.Length % 50) < 1e-6, $"L={b.Length} nuk është shumëfish i 5 cm");
                }
            }
        // vazhdimet > 12 m: copa me bashkime të zhvendosura (radieri 30 m)
        var raft = PlanDesign.Value.Single(f => f.Raft);
        Assert.Contains(raft.Sets, s => s.Bars.Any(b => b.Split));
    }

    [Fact]
    public void Top_extras_cross_the_continuous_supports_and_openings_get_trimming_bars()
    {
        var floors = PlanDesign.Value.Where(f => !f.Raft).ToList();
        var extras = floors.SelectMany(f => f.Sets).Where(s => s.Role == SlabSet.Extra).ToList();
        Assert.NotEmpty(extras);
        Assert.All(extras, s => Assert.Equal(SlabLayer.Top, s.Layer));
        Assert.All(extras, s => Assert.False(s.Var));
        var trims = floors.SelectMany(f => f.Sets).Where(s => s.Role == SlabSet.Trim).ToList();
        Assert.NotEmpty(trims);
        Assert.All(trims, s => Assert.Equal(R.SlabTrimDia, s.Dia));
        Assert.Contains(trims, s => s.Layer == SlabLayer.Bottom);
        Assert.Contains(trims, s => s.Layer == SlabLayer.Top);
    }

    [Fact]
    public void Bottom_bars_lift_their_legs_at_free_edges_and_top_bars_drop_them()
    {
        var sets = Mesh(PlanDesign.Value.Where(f => !f.Raft)).ToList();
        Assert.Contains(sets, s => s.Layer == SlabLayer.Bottom && (s.LegS > 0 || s.LegE > 0));
        Assert.DoesNotContain(sets, s => s.Layer == SlabLayer.Bottom && (s.LegS < 0 || s.LegE < 0));
        Assert.DoesNotContain(sets, s => s.Layer == SlabLayer.Top && (s.LegS > 0 || s.LegE > 0));
        Assert.All(sets, s => Assert.Contains(s.Shape, new[] { "drejt", "L", "U" }));
    }

    [Fact]
    public void Organic_floors_use_variable_lengths_instead_of_many_single_bars()
    {
        var d = OrganicDesign.Value;
        var sets = Mesh(d).ToList();
        Assert.Contains(sets, s => s.Var);
        Assert.Contains(sets, s => s.Label().Contains("L=var"));
        // copat e vetme janë përjashtim, jo rregull
        Assert.True(sets.Count(s => s.Count == 1) < 0.25 * sets.Count, $"{sets.Count(s => s.Count == 1)} pozicione me një shufër nga {sets.Count}");
        foreach (var fd in d.Where(f => !f.Raft)) Assert.True(fd.Sets.Count < 320, $"{fd.Fl.Levels[0].Name}: {fd.Sets.Count} pozicione");
    }

    [Fact]
    public void Rebar_labels_do_not_overlap()
    {
        foreach (var s in PlanSheets.Value)
        {
            var boxes = s.Content.Items.OfType<Text>().Where(t => t.Layer == Layers.Text && (t.S.Contains("L=") || t.S.Contains("/")) && t.S.Contains('Ø'))
                .Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b.Inflate(-0.15)); }).ToList();
            Assert.NotEmpty(boxes);
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    Assert.False(boxes[i].B.Overlaps(boxes[j].B, 0), $"{s.Code}: '{boxes[i].S}' mbi '{boxes[j].S}'");
        }
    }
}
