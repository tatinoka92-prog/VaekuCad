using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Fletët K-S (raporti i Urimit, A.1): A2 ose A1, sa pamje nxënë bashkë; kati me pak soletë me të dy shtresat në një fletë; ndërtesa e
/// gjatë me tabelat në brez nën planin; kati shumë i vogël më vete, me akset e tij.
/// </summary>
public class SlabLayoutTests
{
    static readonly Urim R = new();
    static List<Sheet> Slabs(VkProject p) => Pipeline.SlabSheets(p, R, new List<string>()).Where(s => s.Code.StartsWith("K-S")).ToList();
    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();

    /// <summary>Kutitë e blloqeve të fletës (planet, tabelat, legjenda…): brenda kornizës dhe pa rënë njëra mbi tjetrën.</summary>
    static void Tidy(Sheet s)
    {
        var a = s.Format.Area; var e = s.Content.Extents;
        Assert.True(e.MinX >= a.MinX - 1 && e.MaxX <= a.MaxX + 1 && e.MinY >= a.MinY - 1 && e.MaxY <= a.MaxY + 1, $"{s.Code}: del nga korniza {s.Format.Name}");
        var box = new Dictionary<string, Box>();
        foreach (var g in s.Content.Items.Where(i => i.Blk is not null).GroupBy(i => i.Blk!)) { var d = new Vk.Core.Drawing.Drawing(); d.Items.AddRange(g); box[g.Key] = d.Extents; }
        var l = box.ToList();
        for (int i = 0; i < l.Count; i++)
            for (int j = i + 1; j < l.Count; j++)
            {
                double w = Math.Min(l[i].Value.MaxX, l[j].Value.MaxX) - Math.Max(l[i].Value.MinX, l[j].Value.MinX), h = Math.Min(l[i].Value.MaxY, l[j].Value.MaxY) - Math.Max(l[i].Value.MinY, l[j].Value.MinY);
                Assert.False(w > 1 && h > 1, $"{s.Code}: \"{l[i].Key}\" mbi \"{l[j].Key}\" ({w:0}×{h:0} mm)");
            }
    }

    [Fact]
    public void A_floor_with_little_slab_has_both_layers_on_one_sheet()
    {
        var p = Demo.Piles(); Pipeline.Detail(p, R, new List<string>());
        var sheets = Slabs(p); var designs = SlabDesign.Run(p, R, new List<string>()).Where(d => !d.Raft).ToList();
        Assert.Equal(designs.Count, sheets.Count);                             // një fletë për kat (tip)
        foreach (var s in sheets)
        {
            Assert.Equal(Formats.A1.Name, s.Format.Name); Assert.Contains("RRJETA E POSHTME DHE E SIPËRME", s.Title);
            var tx = Texts(s);
            Assert.Equal(4, tx.Count(t => t.StartsWith("ARMIMI I SOLETËS") && t.Contains("DREJTIMI")));
            // numrat fillojnë nga 1 në secilën shtresë: dy tabela, një përmbledhje
            Assert.Contains("TABELA – RRJETA E POSHTME", tx); Assert.Contains("TABELA – RRJETA E SIPËRME", tx); Assert.Single(tx, "TABELA PËRMBLEDHËSE");
            Tidy(s);
        }
        double Kg(IEnumerable<Sheet> l) => l.SelectMany(Texts).Where(t => t.EndsWith(" kg") && !t.Contains("kunja")).Sum(t => double.Parse(t[..^3], System.Globalization.CultureInfo.InvariantCulture));
        double want = designs.Sum(d => { SlabSheet.Number(d); double q = 0; foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top }) q += SlabDesign.Schedule(d.Sets.Where(x => x.Layer == layer), Math.Max(1, d.Fl.Levels.Count)).Rows.Sum(r => r.TotalM * Urim.KgPerM(r.Dia)); return q; });
        Assert.InRange(Kg(sheets), want * 0.99, want * 1.01);
    }

    [Fact]
    public void A_long_building_gets_the_tables_in_a_strip_below_the_plans()
    {
        var p = Demo.StairTypes(); Pipeline.Detail(p, R, new List<string>());
        var sheets = Slabs(p);
        Assert.All(sheets, s => { Assert.Equal(Formats.A1.Name, s.Format.Name); Assert.EndsWith("RRJETA E " + (s.Title.Contains("POSHTME") ? "POSHTME" : "SIPËRME"), s.Title); });
        foreach (var s in sheets)
        {
            var t = s.Content.Items.OfType<Text>().ToList();
            double plan = t.Where(x => x.Bold && x.S is "A").Min(x => x.At.Y);
            Assert.True(t.First(x => x.S == "TABELA E HEKURIT").At.Y < plan, $"{s.Code}: tabela nuk është nën planin");
            // çelësi i kuotave në cepin poshtë djathtas
            Assert.True(t.First(x => x.S == "ÇELËSI I KUOTAVE").At.X > s.Format.Area.MaxX - 80);
        }
    }

    [Fact]
    public void Tables_and_plans_never_overlap_or_leave_the_frame()
    {
        foreach (var p in new[] { Demo.PlansOrganic(), Demo.Footings(), Demo.Raft(), Demo.Plans() })
        {
            Pipeline.Detail(p, R, new List<string>());
            var sheets = Pipeline.SlabSheets(p, R, new List<string>()).Where(s => s.Title.StartsWith("ARMIMI I SOLETËS") || s.Title.StartsWith("ARMIMI I RADIERIT")).ToList();
            Assert.NotEmpty(sheets);
            foreach (var s in sheets) { Assert.Contains(s.Format.Name, new[] { Formats.A2H.Name, Formats.A1.Name }); Tidy(s); }
        }
    }

    [Fact]
    public void A_very_small_floor_stands_alone_with_its_own_axes()
    {
        // kulla e ashensorit mbi tarracë: 6×6 m kundrejt 30×23 m
        var p = Demo.Plans(); double z = p.Levels.Max(l => l.Elev) + 3000;
        p.Levels.Add(new Level { Name = "KULLA", Elev = z });
        var slab = p.Of(Cat.Slab).First(e => e.Outline.Count > 0);
        var top = p.Of(Cat.Column).OrderByDescending(c => c.P2.Z).ToList();
        foreach (var (x, y) in new[] { (5000.0, 5500.0), (10500, 5500), (10500, 10000), (5000, 10000) })
            p.Elements.Add(new Element { Id = $"KL{x}{y}", Cat = Cat.Column, B = 300, H = 300, P1 = new P3(x, y, z - 3000), P2 = new P3(x, y, z) });
        p.Elements.Add(new Element { Id = "SKULLA", Cat = Cat.Slab, Type = slab.Type, B = 200, H = 200, Outline = new() { new P3(5000, 5500, z), new P3(10500, 5500, z), new P3(10500, 10000, z), new P3(5000, 10000, z) } });
        Pipeline.Detail(p, R, new List<string>());
        var sheets = Slabs(p); var mine = sheets.Where(s => s.Owners.Contains("KULLA")).ToList();
        Assert.Single(mine);                                                   // katër planet në një fletë
        Assert.Equal(Formats.A2H.Name, mine[0].Format.Name); Tidy(mine[0]);
        var ax = mine[0].Content.Items.OfType<Text>().Where(t => t.Bold && t.S.Length == 1 && "123456ABCD".Contains(t.S[0])).Select(t => t.S).Distinct().OrderBy(x => x).ToList();
        Assert.Equal(new[] { "2", "3", "B", "C" }, ax);                        // vetëm akset që kalojnë nëpër të
        // katet e tjera mbeten njësoj mbi njëri-tjetrin
        Assert.Contains(sheets, s => s.Owners.Contains("KATI 1") && s.Title.Contains("DREJTIMI X"));
    }
}
