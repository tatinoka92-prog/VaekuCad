using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Radieri (demo Raft: 10 kate mbi radier 100 cm): soletë pa trarë e përmbysur nën presionin neto të tokës, rrjetat e njëjta
/// poshtë e sipër, shtesat poshtë nën kolonat, shpimi me reaksionin e tokës (EC2 6.4.4(2)), kalorësit dhe detaji i skajit.
/// </summary>
public class RaftTests(ITestOutputHelper output)
{
    static readonly Urim R = Urim.Default;
    static readonly Lazy<VkProject> P = new(() => Demo.Raft());
    static readonly Lazy<SlabFloorDesign> D = new(() => SlabDesign.Run(P.Value, R).Single(f => f.Raft));
    static readonly Lazy<List<Sheet>> Sheets = new(() => Pipeline.SlabSheets(P.Value, R, new List<string>())
        .Where(s => s.Title.StartsWith("ARMIMI I RADIERIT")).ToList());

    static List<string> Texts(Sheet s) =>
        s.Build(new ProjectInfo { Object = "PROVË", Engineer = "Ing.", Date = "12.2026" }).Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Raft_is_an_inverted_flat_slab_under_the_net_soil_pressure()
    {
        var fd = D.Value;
        // kolonat me N të MIDAS-it, muret me forcën nga planet (1.4·(G + Q))
        var own = Takedown.Of(P.Value, R, 1);
        double n = P.Value.Elements.Where(e => e.Cat == Cat.Column && e.BaseLevel == "THEMELI").Sum(e => e.Req!.NEd)
                 + P.Value.Elements.Where(e => e.Cat == Cat.Wall && e.BaseLevel == "THEMELI").Sum(e => own.GetValueOrDefault(e.Id)) * R.SlsFactor;
        double q = Math.Max(R.SoilNetMin, Math.Ceiling(n / (30.0 * 21.5) / 5) * 5);
        Assert.Equal(q, fd.Q);
        Assert.Contains(fd.Notes, t => t.Contains($"= {q:0} kN/m²"));
        // rrjetat e njëjta poshtë e sipër në të dy drejtimet
        var mesh = fd.Sets.Where(s => s.Role == SlabSet.Mesh).ToList();
        foreach (var l in new[] { SlabLayer.Bottom, SlabLayer.Top })
            Assert.Contains(mesh, s => s.Layer == l);
        Assert.Equal(mesh.Where(s => s.Layer == SlabLayer.Bottom).Select(s => s.Dia).Max(),
                     mesh.Where(s => s.Layer == SlabLayer.Top).Select(s => s.Dia).Max());
        Assert.DoesNotContain(fd.Warnings, w => w.Contains("pa N"));
    }

    [Fact]
    public void Edge_detail_names_the_direction_of_each_mesh()
    {
        // detaji i skajit: çdo Ø/hap me drejtimin e vet, i njëjti me fletët e rrjetave X dhe Y
        var mesh = D.Value.Sets.Where(s => s.Role == SlabSet.Mesh && s.Layer == SlabLayer.Bottom).ToList();
        string Of(bool x) { var g = mesh.Where(s => s.DirX == x).ToList(); return $"Ø{g.Max(s => s.Dia):0}/"; }
        string t = Sheets.Value.SelectMany(Texts).First(q => q.StartsWith("rrjeta e poshtme Ø"));
        if (t.Contains("në X dhe Y")) { Assert.Equal(Of(true), Of(false)); Assert.StartsWith("rrjeta e poshtme " + Of(true), t); return; }
        var m = System.Text.RegularExpressions.Regex.Match(t, @"^rrjeta e poshtme (Ø\d+/)[\d.]+ \((X|Y)\) \+ (Ø\d+/)[\d.]+ \((X|Y)\),");
        Assert.True(m.Success, t); Assert.NotEqual(m.Groups[2].Value, m.Groups[4].Value);
        Assert.Equal(Of(m.Groups[2].Value == "X"), m.Groups[1].Value); Assert.Equal(Of(m.Groups[4].Value == "X"), m.Groups[3].Value);
    }

    [Fact]
    public void Heavy_columns_get_bottom_extras_between_the_mesh_bars()
    {
        var ex = D.Value.Sets.Where(s => s.Role == SlabSet.Extra).ToList();
        Assert.NotEmpty(ex);
        Assert.All(ex, s => Assert.Equal(SlabLayer.Bottom, s.Layer));
        Assert.Contains(D.Value.Notes, t => t.StartsWith("Shtesat poshtë"));
    }

    [Fact]
    public void Punching_under_every_column_accounts_for_the_soil_reaction_and_passes()
    {
        var z = D.Value.Punch;
        var walls = z.Where(x => !x.Col.Column).ToList();
        Assert.Equal(20, z.Count - walls.Count);                     // 5 × 4 kolona
        Assert.Equal(2, walls.Count(x => !x.Wall));                  // dy muret e shkurtra: shpimi rreth tyre, me ngarkesën e tyre
        Assert.Equal(4, walls.Count(x => x.Wall && x.Type == "fund muri")); // dhe te të dy fundet e secilit
        Assert.All(walls, x => Assert.True(x.VFull > 0 && !x.Fail));
        Assert.All(z, x =>
        {
            Assert.True(x.Raft);
            Assert.True(x.A > 0 && x.A <= 2 * x.D + 1, $"{x.Col.Mark}: a = {x.A:0} mm, 2d = {2 * x.D:0}");
            Assert.True(x.VEd < x.VFull, $"{x.Col.Mark}: VEd,red {x.VEd:0} ≥ VEd {x.VFull:0}");
            Assert.False(x.Fail || x.Need, $"{x.Col.Mark}: vEd {x.VEd1:0.00} / vRd {x.VRdc:0.00}");
        });
        Assert.Equal(new[] { "anësore", "e brendshme", "qoshe" }, z.Where(x => !x.Wall).Select(x => x.Type).Distinct().OrderBy(t => t));
        // kolonat simetrike (e njëjta markë, tip dhe ngarkesë) japin të njëjtin rezultat
        foreach (var g in z.GroupBy(x => (x.Col.Mark, x.Type, Math.Round(x.VFull))))
            Assert.Single(g.Select(x => Math.Round(x.VEd1, 3)).Distinct());
    }

    [Fact]
    public void Chairs_are_one_per_square_metre_with_whole_centimetre_legs()
    {
        var ch = D.Value.Chair!;
        Assert.Equal(20, ch.Dia);                                    // h = 100 cm: Ø20 (≤ 80 Ø16, > 120 Ø22)
        Assert.Equal(645, ch.Count);                                 // 30.0 × 21.5 m, 1 copë/m²
        Assert.Equal(400, ch.Foot);
        Assert.True(ch.Top >= 500);
        Assert.Equal(0, ch.Length % 50);
        Assert.Equal(ch.Length, 2 * ch.Foot + 2 * ch.Rise + ch.Top);
        Assert.Equal(0, ch.Rise % 10);
        Assert.Equal(0, ch.Top % 10);
    }

    [Fact]
    public void Four_A2_landscape_mesh_sheets_and_one_with_the_extras_and_the_punching_table()
    {
        var sh = Sheets.Value;
        Assert.Equal(5, sh.Count);
        Assert.All(sh, s => Assert.Equal(Formats.A2H.Name, s.Format.Name));
        var tx = sh.Select(Texts).ToList();
        Assert.Single(tx, t => t.Any(x => x.StartsWith("SHPIMI NËN KOLONAT")));
        // shpimi dhe shtesat e poshtme kanë fletën e tyre, pas katër rrjetave
        Assert.Contains("SHPIMI NËN KOLONAT DHE MURET (EC2 6.4.4)", tx[4]);
        Assert.Contains("SHTESAT E POSHTME", sh[4].Title);
        Assert.All(tx.Take(4), t => Assert.Contains("DETAJ – SKAJI I RADIERIT", t));
        // kalorësit në tabelën e fletës së parë të rrjetës së sipërme, me shënimin e tyre vetëm aty
        int top = sh.FindIndex(s => s.Title.Contains("RRJETA E SIPËRME"));
        Assert.True(top >= 0);
        Assert.Contains("kalorës", tx[top]);
        Assert.Contains(tx[top], t => t.StartsWith("Kalorësit Ø20"));
        Assert.Single(tx, t => t.Any(x => x.StartsWith("Kalorësit Ø20")));
        Assert.DoesNotContain(tx[top], t => t.StartsWith("Shpimi nën kolonat"));
        foreach (var s in sh) PitTests.NoOverlaps(s, output);
    }
}
