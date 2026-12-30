using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Planet e strukturave K-SP: ngjyrat e Union Bank, 1:100, plani TIP, rasti i bodrumit, rampës, pishinës, shkallëve dhe plani organik.</summary>
public class PlanSheetTests
{
    static readonly Urim R = Urim.Default;

    static List<Sheet> Sheets(VkProject p) => Pipeline.PlanSheets(p, R, new List<string>());

    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Plans_use_the_union_bank_colours_and_stay_at_1_100()
    {
        var sheets = Sheets(Demo.Plans());
        Assert.NotEmpty(sheets);
        Assert.All(sheets, s => Assert.Equal("1:100", s.Scales));
        Assert.All(sheets, s => Assert.StartsWith("K-SP-", s.Code));
        var slab = Layers.Get(Layers.PlanSlab); var cut = Layers.Get(Layers.PlanCut); var beam = Layers.Get(Layers.PlanBeam);
        Assert.Equal((243, 237, 226), (slab.R, slab.G, slab.B));
        Assert.Equal((226, 154, 105), (cut.R, cut.G, cut.B));
        Assert.Equal((220, 217, 208), (beam.R, beam.G, beam.B));
        var k1 = sheets.First(s => s.Title.Contains("KATI 1"));
        var layers = k1.Content.Items.Select(i => i.Layer).ToHashSet();
        foreach (var l in new[] { Layers.PlanSlab, Layers.PlanCut, Layers.PlanBeam, Layers.PlanBeamEdge, Layers.PlanGrid, Layers.PlanBlock, Layers.PlanSlabOther })
            Assert.Contains(l, layers);
    }

    [Fact]
    public void Identical_floors_become_one_typical_plan()
    {
        var fls = PlanSheet.Floors(Demo.Plans(), R.For(Demo.Plans().Info));
        var tip = Assert.Single(fls, f => f.Typical);
        Assert.Equal(new[] { "KATI 2", "KATI 3" }, tip.Levels.Select(l => l.Name));
        Assert.Contains("TIP NË KUOTAT +6.60 ÷ +9.80 m", PlanSheet.ViewTitle(tip));
        Assert.StartsWith("PLANI I THEMELEVE", PlanSheet.ViewTitle(fls[0]));
    }

    [Fact]
    public void Floors_stack_exactly_one_above_the_other_and_the_legend_sits_above_the_level_key()
    {
        // Urimi: kur katet vihen njëri mbi tjetrin, akset dhe elementet bien saktë mbi njëri-tjetrin
        var sheets = Sheets(Demo.Plans());
        Assert.Single(sheets.Select(s => s.Format.Name).Distinct());
        static IEnumerable<(string, double, double)> Bubbles(Sheet s) => s.Content.Items.OfType<Text>()
            .Where(t => t.Bold && t.S.Length == 1 && "123456ABCD".Contains(t.S[0]))
            .Select(t => (t.S, Math.Round(t.At.X, 3), Math.Round(t.At.Y, 3))).OrderBy(q => q.Item1).ThenBy(q => q.Item2).ThenBy(q => q.Item3);
        var first = Bubbles(sheets[0]).ToList();
        Assert.NotEmpty(first);
        foreach (var s in sheets.Skip(1)) Assert.Equal(first, Bubbles(s).Take(first.Count).ToList());
        // titulli në të njëjtën lartësi në çdo fletë
        var ty = sheets.Select(s => Math.Round(s.Content.Items.OfType<Text>().First(t => t.S.StartsWith("PLANI I ")).At.Y, 3)).Distinct();
        Assert.Single(ty);
        // kolona K1 në kryqëzimin 1/A: e njëjta pikë në çdo fletë
        foreach (var s in sheets)
        {
            var tx = s.Content.Items.OfType<Text>().ToList();
            Assert.DoesNotContain(tx, t => t.S == "TABELA E ELEMENTEVE");
            var leg = tx.First(t => t.S == "LEGJENDA"); var key = tx.First(t => t.S == "ÇELËSI I KUOTAVE");
            Assert.True(leg.At.Y > key.At.Y, $"{s.Code}: legjenda mbi çelësin");
            var a = s.Format.Area;
            Assert.True(key.At.X > a.MinX + a.W * 0.6, $"{s.Code}: çelësi djathtas");
        }
    }

    [Fact]
    public void Two_floors_on_one_sheet_share_the_same_grid_x()
    {
        var p = Demo.Plans(); var r = R.For(p.Info);
        var fls = PlanSheet.Floors(p, r);
        var fr = PlanSheet.CommonFrame(p, fls, 100, r);
        var a = PlanSheet.View(p, fls[1], 100, r, fr, out _);
        var b = PlanSheet.View(p, fls[^1], 100, r, fr, out _);
        // me kornizën e përbashkët, vijat e akseve janë identike në të gjitha katet
        static List<(double, double, double, double)> G(Vk.Core.Drawing.Drawing d) => d.Items.OfType<Line>().Where(l => l.Layer == Layers.PlanGrid)
            .Select(l => (Math.Round(l.A.X, 3), Math.Round(l.A.Y, 3), Math.Round(l.B.X, 3), Math.Round(l.B.Y, 3))).OrderBy(q => q).ToList();
        Assert.Equal(G(a), G(b));
        Assert.NotEmpty(G(a));
    }

    [Fact]
    public void Outer_dimensions_start_two_metres_from_the_object()
    {
        var p = Demo.Plans(); var r = R.For(p.Info);
        var fl = PlanSheet.Floors(p, r).First(f => f.Typical);
        var v = PlanSheet.View(p, fl, 100, r);
        // skaji i sipërm i objektit (soleta, kolonat, trarët) + 2.00 m = 20 mm letre në 1:100
        double top = fl.Slabs.SelectMany(s => s.Outer).Concat(fl.Cuts.SelectMany(c => c.Poly)).Concat(fl.Beams.SelectMany(b => b.Poly)).Max(q => q.Y) / 100;
        var dims = v.Items.OfType<Dim>().Where(d => Math.Abs(d.A.Y - d.B.Y) < 1e-6 && d.A.Y + d.Off > top + 10).ToList();
        Assert.NotEmpty(dims);
        Assert.Equal(top + 20, dims.Min(d => d.A.Y + d.Off), 1);
    }

    [Fact]
    public void Joist_panels_blocks_holes_and_labels()
    {
        var sheets = Sheets(Demo.Plans());
        var k1 = sheets.First(s => s.Title.Contains("KATI 1"));
        var tx = Texts(k1);
        Assert.Contains("ST", tx); Assert.Contains("h=30", tx);
        Assert.Contains("S20", tx); Assert.Contains("KAFAZI", tx);
        Assert.Contains(tx, t => t.StartsWith("K1 40x60"));
        Assert.Contains(tx, t => t.StartsWith("T") && t.EndsWith("30x50"));
        // blloqet 50x50 me vijë të ndërprerë
        var blocks = k1.Content.Items.OfType<PLine>().Where(l => l.Layer == Layers.PlanBlock).ToList();
        Assert.True(blocks.Count > 20);
        Assert.All(blocks.Take(10), b => Assert.Equal(5.0, Geo.BoundsOf(b.Pts).W, 2));
        // soletat në kuotë tjetër: ballkoni −0.15 dhe paneli i ulur −0.30 (kuotat nën romb)
        Assert.Contains("+3.25", tx); Assert.Contains("+3.10", tx);
    }

    [Fact]
    public void Ramp_pool_stairs_and_exterior_slabs_are_drawn_on_the_ground_floor()
    {
        var sheets = Sheets(Demo.Plans());
        var g = sheets.First(s => s.Title.Contains("PERDHE"));
        var tx = Texts(g);
        Assert.Contains(tx, t => t.StartsWith("RAMPË R1") && t.Contains("i=10/20/10%"));
        Assert.Contains("PISHINA", tx); Assert.Contains("-1.50", tx);
        Assert.Contains("-0.15", tx);
        // marka dhe ngjitjet në një rresht, ose në dy kur krahu nuk e nxë rreshtin me 2.5 mm
        Assert.Contains(tx, t => t.StartsWith("SHK1")); Assert.Contains(tx, t => t.Contains("×17/28"));
        Assert.Contains(g.Content.Items, i => i.Layer == Layers.PlanPool);
        // muret e bodrumit nën soletë: të fshehura (si trarët)
        var fl = PlanSheet.Floors(Demo.Plans(), R.For(Demo.Plans().Info)).First(f => f.Levels[0].Name == "PERDHE");
        Assert.Contains(fl.Cuts, c => c.Below && c.Basement);
        Assert.Contains(fl.Slabs, s => s.Kind == SlabKind.Ramp && Math.Abs(s.ZLow + 2800) < 1);
        Assert.Contains(fl.Slabs, s => s.Kind == SlabKind.Pool);
        Assert.Equal(3, fl.Stairs.Count); Assert.Equal(1, fl.StairCount);
    }

    [Fact]
    public void Slab_types_are_recognised_from_the_type_name()
    {
        SlabKind K(string t) => PlanSheet.KindOf(new Element { Cat = Cat.Slab, Type = t, Outline = new() { new(0, 0, 0), new(1000, 0, 0), new(0, 1000, 0) } });
        Assert.Equal(SlabKind.JoistCross, K("ST 30 (traveta)"));
        Assert.Equal(SlabKind.JoistOne, K("Soletë me traveta njëdrejtimëshe 25"));
        Assert.Equal(SlabKind.HollowCore, K("Pllaka alveolare HC 20"));
        Assert.Equal(SlabKind.Predalle, K("Predala 4+16+4"));
        Assert.Equal(SlabKind.Deck, K("Soletë mbi llamarinë"));
        Assert.Equal(SlabKind.Pool, K("Soletë pishine 30"));
        Assert.Equal(SlabKind.Ramp, K("Rampë 25"));
        Assert.Equal(SlabKind.Solid, K("Soletë 20"));
    }

    [Fact]
    public void Organic_plan_shows_angles_radii_and_free_edge_offsets()
    {
        var p = Demo.PlansOrganic();
        var fan = Assert.Single(PlanSheet.Fans(p));
        Assert.Equal(6, fan.Grids.Count);
        var sheets = Sheets(p);
        Assert.All(sheets, s => Assert.Equal("1:100", s.Scales));
        var s1 = sheets.First(s => s.Title.Contains("PERDHE"));
        var tx = Texts(s1);
        Assert.Equal(5, tx.Count(t => t == "15°"));
        Assert.Contains("75°", tx);
        Assert.Contains("O", tx);
        Assert.Contains("R=8.00", tx); Assert.Contains("R=14.00", tx); Assert.Contains("R=20.00", tx);
        Assert.Contains("R=7.00 (O)", tx);
        Assert.DoesNotContain(tx, t => t.StartsWith("R=14.2"));
        // zinxhiri sipas rrezes: O → R7.00 → A → B → C
        var dims = s1.Content.Items.OfType<Dim>().Select(d => d.Override).ToList();
        Assert.Contains("700", dims); Assert.Contains("600", dims);
        // kolonat e rrotulluara kanë kuotat aks–faqe në të dy akset
        Assert.True(s1.Content.Items.OfType<Dim>().Count(d => Math.Abs(d.A.X - d.B.X) > 1e-3 && Math.Abs(d.A.Y - d.B.Y) > 1e-3) > 20);
    }

    [Fact]
    public void Revit_json_carries_arc_grids_and_stair_runs()
    {
        // ashtu siç i shkruan vk_cadexport.cs: aksi harkor me "c", krahu i shkallës me "steps" dhe rrugën p1 → p2
        const string json = """
        { "schema": "vk-cad/1", "source": "revit",
          "levels": [ { "name": "PERDHE", "elev": 0 }, { "name": "KATI 1", "elev": 3400 } ],
          "grids": [ { "name": "A", "a": [8000, 0], "b": [0, 8000], "c": [0, 0] }, { "name": "1", "a": [0, 0], "b": [10000, 0] } ],
          "elements": [ { "id": "7", "cat": "Stair", "mark": "SHK1", "type": "Shkallë 18", "b": 180, "steps": 10,
                          "p1": [1000, 0, 0], "p2": [1000, 2520, 1700],
                          "outline": [[500, 0, 0], [1500, 0, 0], [1500, 2520, 0], [500, 2520, 0]] } ] }
        """;
        var path = Path.Combine(Path.GetTempPath(), $"vk_plan_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        try
        {
            var p = VkJson.Load(path);
            var a = p.Grids.First(g => g.Name == "A");
            Assert.Equal(new P2(0, 0), a.C);
            Assert.Equal(8000, (PlanSheet.ArcPts(a, 8)[4] - a.C!.Value).Len, 3);
            var st = Assert.Single(p.Of(Cat.Stair));
            Assert.Equal(10, st.Steps);
            var fl = PlanSheet.Floors(p, R.For(p.Info)).First(f => f.Levels[0].Name == "PERDHE");
            Assert.Equal(10, Assert.Single(fl.Stairs).Steps);
        }
        finally { File.Delete(path); }
    }
}
