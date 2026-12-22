using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Soleta pa trarë (EC2 9.4, Aneksi I, 6.4) dhe soleta transferuese (EC2 9.7, 6.5, 6.7) në demon SlabCases:
/// shiritat e kolonave, shtesat sipër mbi kolonat, integriteti, kunjat kundër shpimit, brezat poshtë nën kolonat e
/// transferuara dhe fletët me tabelën e kontrollit të shpimit.
/// </summary>
public class FlatTransferSlabTests
{
    static readonly Urim R = Urim.Default;
    static readonly Lazy<VkProject> P = new(() => Demo.SlabCases());
    static readonly Lazy<List<SlabFloorDesign>> D = new(() => SlabDesign.Run(P.Value, R));
    static readonly Lazy<List<Sheet>> Sheets = new(() => Pipeline.SlabSheets(P.Value, R, new List<string>()));

    static SlabFloorDesign Floor(string name) => D.Value.Single(f => f.Fl.Levels[0].Name == name);

    static bool Crosses(SlabBar b, P2 w, P2 q, double halfAcross) =>
        Math.Abs(b.T - q.Dot(w.Perp)) <= halfAcross && (b.S.Dot(w) - q.Dot(w)) * (b.E.Dot(w) - q.Dot(w)) < 0;

    [Fact]
    public void Flat_and_transfer_slabs_are_recognised_from_the_plan()
    {
        var flat = Floor("PERDHE");
        Assert.Single(flat.Panels);
        Assert.True(flat.Flat);
        Assert.False(flat.Transfer);
        Assert.Equal("pa trarë", flat.Panels[0].Way);
        // shiriti i kolonave: l_min/4 në çdo anë të aksit
        Assert.Equal(3000, flat.Panels[0].ColStrip, 0);

        var tr = Floor("KATI 1");
        Assert.True(tr.Transfer);
        Assert.Contains(tr.Fl.Cuts, c => c.OnSlab);
        Assert.All(tr.Panels, pd => Assert.Equal("transferuese", pd.Way));

        Assert.DoesNotContain(D.Value.Where(f => f.Fl.Beams.Count > 0), f => f.Flat);
    }

    [Fact]
    public void Top_extras_sit_over_every_internal_column_in_both_directions()
    {
        var fd = Floor("PERDHE");
        var pd = fd.Panels[0];
        var internalCols = fd.Punch.Where(z => !z.Under && z.Type == "e brendshme").Select(z => z.Col).ToList();
        Assert.NotEmpty(internalCols);
        foreach (var c in internalCols)
            for (int j = 0; j < 2; j++)
            {
                var w = pd.W[j];
                var over = fd.Sets.Where(s => s.Role == SlabSet.Extra && Math.Abs(s.W.Dot(w)) > 0.95)
                                  .SelectMany(s => s.Bars).Where(b => Crosses(b, w, c.C, pd.ColStrip / 2)).ToList();
                Assert.NotEmpty(over);
                // 0.30·l nga faqja e kolonës në secilën anë (kur nuk e pret skaji ose hapja)
                Assert.All(over.Where(b => b.KS != SlabEnd.Free && b.KE != SlabEnd.Free), b => Assert.True(b.Length >= 2 * R.FlatReach * pd.Ln[j], $"L={b.Length}"));
            }
        Assert.All(fd.Sets.Where(s => s.Role == SlabSet.Extra), s => Assert.Equal(SlabLayer.Top, s.Layer));
    }

    [Fact]
    public void At_least_two_bottom_bars_pass_through_every_supporting_column()
    {
        foreach (var fd in new[] { Floor("PERDHE"), Floor("KATI 1") })
        {
            var pd = fd.Panels[0];
            foreach (var z in fd.Punch.Where(z => !z.Under))
                for (int j = 0; j < 2; j++)
                {
                    var w = pd.W[j];
                    double half = z.Col.Poly.Max(q => (q - z.Col.C).Dot(w.Perp));
                    int n = fd.Sets.Where(s => s.Layer == SlabLayer.Bottom && Math.Abs(s.W.Dot(w)) > 0.95)
                                   .SelectMany(s => s.Bars).Count(b => Crosses(b, w, z.Col.C, half));
                    Assert.True(n >= 2, $"{fd.Fl.Levels[0].Name} {z.Col.Mark}: {n} shufra poshtë nëpër kolonë");
                }
            Assert.Contains(fd.Sets, s => s.Role == SlabSet.Integrity);
        }
    }

    [Fact]
    public void Punching_is_checked_at_every_column_and_studs_follow_ec2_9_4_3()
    {
        var fd = Floor("PERDHE");
        int cols = fd.Fl.Cuts.Count(c => c.Column && !c.OnSlab);
        // çdo kolonë kontrollohet (me pllakë trashësimi dy herë: brenda dhe jashtë saj)
        Assert.Equal(cols, fd.Punch.Select(z => z.Col).Distinct().Count());
        Assert.Contains(fd.Punch, z => z.Type == "e brendshme");
        Assert.Contains(fd.Punch, z => z.Type == "anësore");
        Assert.Contains(fd.Punch, z => z.Type == "qoshe");
        Assert.Contains(fd.Punch, z => z.Need);
        foreach (var z in fd.Punch)
        {
            Assert.False(z.Fail, $"{z.Col.Mark}: vEd te u0 > vRd,max");
            Assert.Equal(z.Type switch { "e brendshme" => 1.15, "anësore" => 1.4, _ => 1.5 }, z.Beta);
            if (!z.Need) continue;
            Assert.True(z.S0 <= 0.5 * z.D && z.S0 >= 0.3 * z.D, $"s0 = {z.S0}");
            Assert.True(z.Sr <= 0.75 * z.D, $"sr = {z.Sr}");
            Assert.True(z.N >= 2);
            int ix = z.Type == "e brendshme" ? 0 : z.Type == "anësore" ? 1 : 2;
            Assert.True(z.Rails.Count >= R.StudRailsMin[ix]);
            Assert.True(z.U1 / z.Rails.Count <= 1.5 * z.D + 1, "hapi tangjencial > 1.5d");
            // EC2 (6.52): vRd,cs ≥ vEd
            double fyw = Math.Min(250 + 0.25 * z.D, R.Fyd);
            double vcs = 0.75 * z.VRdc + 1.5 * (z.D / z.Sr) * z.Rails.Count * Urim.Area(z.Dia) * fyw / (z.U1 * z.D);
            Assert.True(vcs >= z.VEd1 - 1e-3, $"{z.Col.Mark}: vRd,cs {vcs:0.00} < vEd {z.VEd1:0.00}");
            Assert.Contains((int)z.Dia, R.StudDia);
        }
    }

    [Fact]
    public void Transferred_columns_get_bottom_bands_anchored_past_the_supports()
    {
        var fd = Floor("KATI 1");
        var pd = fd.Panels[0];
        var planted = fd.Fl.Cuts.Where(c => c.OnSlab && c.Column).ToList();
        Assert.NotEmpty(planted);
        var bands = fd.Sets.Where(s => s.Role == SlabSet.Band).ToList();
        Assert.NotEmpty(bands);
        Assert.All(bands, s => Assert.Equal(SlabLayer.Bottom, s.Layer));
        Assert.All(bands, s => Assert.Contains((int)s.Dia, R.TransferDia));
        foreach (var tc in planted)
        {
            // brezi në drejtimin ku kolona bie ndërmjet mbështetjeve
            var mine = bands.SelectMany(s => s.Bars.Select(b => (s, b))).Where(x => Crosses(x.b, x.s.W, tc.C, 1200)).ToList();
            Assert.NotEmpty(mine);
            foreach (var (s, b) in mine)
            {
                var sup = fd.Fl.Cuts.Where(c => c.Column && !c.OnSlab && Math.Abs((c.C - tc.C).Dot(s.N)) < 600).ToList();
                Assert.Contains(sup, c => Crosses(b, s.W, c.C, 1200) || Math.Min(b.S.Dot(s.W), b.E.Dot(s.W)) < c.C.Dot(s.W) && c.C.Dot(s.W) < tc.C.Dot(s.W));
            }
            // shpimi nën kolonën e transferuar
            Assert.Contains(fd.Punch, z => z.Under && z.Col == tc);
        }
        // rrjetat: ≥ 0.1% Ac në çdo faqe dhe drejtim (EC2 9.7)
        for (int j = 0; j < 2; j++)
        {
            Assert.True(pd.ProvBot(j) >= 0.001 * pd.H * 1000 - 1);
            Assert.True(pd.ProvTop(j) >= 0.001 * pd.H * 1000 - 1);
        }
        Assert.Contains(fd.Notes, n => n.StartsWith("Brezi nën"));
        Assert.Contains(fd.Notes, n => n.Contains("9.7"));
    }

    [Fact]
    public void Bars_stay_within_twelve_metres_with_round_lengths()
    {
        foreach (var fd in D.Value)
            foreach (var s in fd.Sets)
                foreach (var b in s.Bars)
                {
                    Assert.True(b.Length <= R.MaxBarLength, $"{fd.Fl.Levels[0].Name} {s.Role}: {b.Length}");
                    Assert.True(Math.Abs(b.Length % 50) < 1e-6, $"{fd.Fl.Levels[0].Name} {s.Role}: L={b.Length}");
                }
    }

    [Fact]
    public void Sheets_show_the_punching_check_studs_and_new_legend_rows()
    {
        var sh = Sheets.Value;
        string All(Sheet s) => string.Join("\n", s.Content.Items.OfType<Text>().Select(t => t.S));
        var flatTop = sh.Single(s => s.Title.Contains("PERDHE") && s.Title.Contains("SIPËRME") && s.Title.Contains("DREJTIMI X"));
        var txt = All(flatTop);
        Assert.Contains("KONTROLLI I SHPIMIT (EC2 6.4)", txt);
        Assert.Contains("SH1", txt);
        Assert.Contains("Kunjat kundër shpimit", txt);
        Assert.Contains(flatTop.Content.Items.OfType<Circle>(), c => c.Fill);
        var trBot = sh.First(s => s.Title.Contains("KATI 1") && s.Title.Contains("POSHTME"));
        var t2 = All(trBot);
        Assert.Contains("Brez poshtë nën kolonën e transferuar", t2);
        Assert.Contains("Kolonë mbi soletë (e transferuar", t2);
        Assert.Contains(trBot.Notes, n => n.StartsWith("Brezi nën"));
        foreach (var s in sh)
        {
            var boxes = s.Content.Items.OfType<Text>().Where(t => t.Layer == Layers.Text && (t.S.Contains("L=") || t.S.Contains("/")) && t.S.Contains('Ø'))
                .Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b.Inflate(-0.15)); }).ToList();
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    Assert.False(boxes[i].B.Overlaps(boxes[j].B, 0), $"{s.Code}: '{boxes[i].S}' mbi '{boxes[j].S}'");
        }
    }
}
