using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Raporti i Urimit, A.6: kolonat e vogla bashkë në një A2 vertikale dhe emrat e vendeve me të dy akset, të ndryshëm për çdo kolonë.</summary>
public class ColumnTogetherTests
{
    static (VkProject P, List<Sheet> Sheets) Run(VkProject p, SheetOptions? opt = null, bool together = true)
    {
        var r = new Urim { ColumnsTogether = together };
        Pipeline.Detail(p, r, new List<string>());
        return (p, Pipeline.ColumnSheets(p, r, new List<string>(), 1, opt));
    }
    static List<string> Marks(VkProject p) => Columns.Group(Columns.Stacks(p, new Urim())).Select(g => g.Mark).ToList();

    [Theory]
    [InlineData("BeamLevels")]
    [InlineData("PlansOrganic")]
    [InlineData("PlantedOnBeams")]
    public void Small_columns_share_an_A2_and_keep_everything(string demo)
    {
        var p = (VkProject)typeof(Demo).GetMethod(demo)!.Invoke(null, typeof(Demo).GetMethod(demo)!.GetParameters().Select(q => q.DefaultValue).ToArray())!;
        var (_, sheets) = Run(p);
        var marks = Marks(p);
        Assert.Equal(marks.OrderBy(x => x), sheets.SelectMany(s => s.Owners).OrderBy(x => x));   // çdo tip një herë
        Assert.True(sheets.Count <= (marks.Count + 1) / 2, $"{sheets.Count} fletë për {marks.Count} tipe");
        foreach (var s in sheets)
        {
            if (s.Owners.Count() > 1) Assert.Equal(Formats.A2.Name, s.Format.Name);              // tipi tek mbetet vetëm në fletën e vet
            Assert.DoesNotContain(s.Warnings, w => w.Contains("nxënë"));                         // të gjitha detajet e nyjeve
            var tx = s.Content.Items.OfType<Text>().Select(t => t.S).ToList(); var a = s.Format.Area;
            foreach (var m in s.Owners)
            {
                Assert.Single(tx, $"KOLONA {m}"); Assert.Single(tx, $"ELEMENTI – KOLONA {m}"); Assert.Single(tx, $"VENDNDODHJA {m}");
            }
            var e = s.Content.Extents;
            Assert.True(e.MinX >= a.MinX - 1 && e.MaxX <= a.MaxX + 1 && e.MinY >= a.MinY - 1 && e.MaxY <= a.MaxY + 1, $"{s.Code} del nga korniza");
            // rripat nuk hyjnë te njëri-tjetri
            var strips = s.Owners.Select(m => s.Content.Items.OfType<Text>().First(t => t.S == $"KOLONA {m}").At.Y).ToList();
            Assert.Equal(strips.OrderByDescending(y => y), strips);
            // vendndodhja e fundit në cepin poshtë djathtas
            var key = s.Content.BlockBoxes().Where(b => b.Key.StartsWith("vendndodhja", StringComparison.OrdinalIgnoreCase)).OrderBy(b => b.Value.MinY).First().Value;
            Assert.InRange(key.MinY, a.MinY - 0.5, a.MinY + 0.5); Assert.InRange(key.MaxX, a.MaxX - 0.5, a.MaxX + 0.5);
        }
    }

    [Fact]
    public void Four_one_storey_columns_fill_one_A2()
    {
        // kati i fundit i ulët (2.50 m) me trarë të sheshtë 70×30 dhe kolona të tipeve të ndryshme: tabela ELEMENTI nën pamje, katër rripa në një A2
        var p = new VkProject { Source = "test" };
        for (int i = 0; i < 5; i++) p.Grids.Add(new Grid { Name = $"{i + 1}", A = new P2(i * 5600, -2000), B = new P2(i * 5600, 14000) });
        for (int j = 0; j < 3; j++) p.Grids.Add(new Grid { Name = "ABC"[j].ToString(), A = new P2(-2000, j * 6000), B = new P2(24000, j * 6000) });
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "TARRACA", Elev = 2500 }); int id = 0;
        var secs = new[] { (500.0, 800.0), (500, 700), (400, 600), (500, 500) };
        for (int i = 0; i < secs.Length; i++) for (int j = 0; j < 3; j++) p.Elements.Add(new Element { Id = $"C{++id}", Cat = Cat.Column, B = secs[i].Item1, H = secs[i].Item2, P1 = new P3(i * 5600, j * 6000, 0), P2 = new P3(i * 5600, j * 6000, 2500) });
        foreach (var z in new[] { 0.0, 2500 }) for (int j = 0; j < 3; j++) for (int i = 0; i + 1 < secs.Length; i++) p.Elements.Add(new Element { Id = $"B{++id}", Cat = Cat.Beam, B = 700, H = 300, P1 = new P3(i * 5600, j * 6000, z), P2 = new P3((i + 1) * 5600, j * 6000, z) });
        var (_, sheets) = Run(p); var s = Assert.Single(sheets); Assert.Equal(4, s.Owners.Count); Assert.Equal(Formats.A2.Name, s.Format.Name); Assert.DoesNotContain(s.Warnings, w => w.Contains("nxënë"));
        var a = s.Format.Area; var e = s.Content.Extents; Assert.True(e.MinX >= a.MinX - 1 && e.MaxX <= a.MaxX + 1 && e.MinY >= a.MinY - 1 && e.MaxY <= a.MaxY + 1);
        // tekstet nuk bien mbi njëri-tjetrin
        var tx = s.Content.Items.OfType<Text>().Where(t => t.S.Trim().Length > 0).Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b); }).ToList(); var hit = new List<string>();
        for (int i = 0; i < tx.Count; i++) for (int j = i + 1; j < tx.Count; j++) if (tx[i].B.Overlaps(tx[j].B, 0.4)) hit.Add($"{tx[i].S} / {tx[j].S}");
        Assert.True(hit.Count == 0, string.Join("; ", hit.Take(8)));
    }

    [Fact]
    public void The_window_shows_the_same_sheet_as_the_export()
    {
        var (p, sheets) = Run(Demo.BeamLevels());
        var r = new Urim();
        foreach (var g in Columns.Group(Columns.Stacks(p, r)))
        {
            var one = Assert.Single(Components.Sheets(p, r, Components.Columns, g.Rep.Storeys[0].Col.Id, null, new List<string>()));
            var all = sheets.Single(s => s.Owners.Contains(g.Mark));
            Assert.Equal(all.Code, one.Code); Assert.Equal(all.Key, one.Key); Assert.Equal(all.Content.Items.Count, one.Content.Items.Count);
        }
    }

    [Fact]
    public void A_picked_format_or_the_rule_gives_the_column_its_own_sheet()
    {
        var (p, auto) = Run(Demo.BeamLevels());
        var opt = new SheetOptions(); opt.PerMark["K2"] = "A2";
        var (_, own) = Run(Demo.BeamLevels(), opt);
        Assert.Contains(auto, s => s.Owners.Count == 3 && s.Owners.Contains("K2"));
        Assert.Equal(new[] { "K2" }, own.Single(s => s.Owners.Contains("K2")).Owners);
        var (_, alone) = Run(Demo.BeamLevels(), together: false);
        Assert.Equal(Marks(p).Count, alone.Count);
    }

    // ------------------------------------------------------------------ emrat e vendeve

    static VkProject Axes()
    {
        var p = new VkProject { Source = "test" };
        foreach (var (n, x) in new[] { ("1", 0.0), ("2", 6000), ("3", 12000) }) p.Grids.Add(new Grid { Name = n, A = new P2(x, -2000), B = new P2(x, 14000) });
        foreach (var (n, y) in new[] { ("A", 0.0), ("B", 6000), ("C", 12000) }) p.Grids.Add(new Grid { Name = n, A = new P2(-2000, y), B = new P2(14000, y) });
        return p;
    }

    [Theory]
    [InlineData(6000, 6000, "B/2")]
    [InlineData(6300, 5800, "B/2")]
    [InlineData(6000, 9000, "B–C/2")]
    [InlineData(3000, 6000, "B/1–2")]
    [InlineData(3000, 9000, "B–C/1–2")]
    [InlineData(6000, 13500, "C+1.50/2")]      // jashtë aksit të fundit: raporti K-K-28 shkruante vetëm "2"
    [InlineData(6000, -1200, "A−1.20/2")]
    [InlineData(-900, -900, "A−0.90/1−0.90")]
    public void Every_place_has_the_letter_and_the_number(double x, double y, string want) => Assert.Equal(want, GridRef.Label(Axes(), new P2(x, y)));

    [Fact]
    public void Arc_and_slanted_axes_are_measured_on_the_axis_itself()
    {
        var p = Demo.PlansOrganic(); Pipeline.Detail(p, new Urim(), new List<string>());
        var where = Columns.Stacks(p, new Urim()).Select(s => s.Where).ToList();
        Assert.Equal(where.Count, where.Distinct().Count());
        Assert.All(where, w => Assert.Matches(@"^[A-C](–[A-C])?/\d", w));
        // akset e një krahu tjetër të ndërtesës nuk numërohen kur ka të afërta
        var q = Axes();
        q.Grids.Add(new Grid { Name = "7", A = new P2(5900, 40000), B = new P2(5900, 60000) });
        Assert.Equal("B/2", GridRef.Label(q, new P2(5900, 6000)));
        // aks i pjerrët 45°
        q.Grids.Add(new Grid { Name = "D", A = new P2(0, 20000), B = new P2(12000, 32000) });
        Assert.Equal("D/2", GridRef.Label(q, new P2(6000, 26000)));
    }

    [Fact]
    public void Two_columns_never_share_a_name_so_hand_rebar_stays_on_its_column()
    {
        // fuga: dy kolona 40 cm larg aksit në të dy anët; dhe dy kolona ndërmjet 1 dhe 2 mbi aksin B
        var p = Axes();
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (var (id, x, y) in new[] { ("C1", 5600.0, 6000.0), ("C2", 6400, 6000), ("C3", 1800, 6000), ("C4", 3600, 6000), ("C5", 0, 0) })
            p.Elements.Add(new Element { Id = id, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        var by = Columns.Stacks(p, new Urim()).ToDictionary(s => s.Storeys[0].Col.Id, s => s.Where);
        Assert.Equal("A/1", by["C5"]);
        Assert.Equal("B/2−0.40", by["C1"]); Assert.Equal("B/2+0.40", by["C2"]);
        Assert.Equal("B/1+1.80", by["C3"]); Assert.Equal("B/2−2.40", by["C4"]);
        p.Manual = new ManualFile { Columns = { new ManualSpec { Target = "B/2+0.40", Level = "*", Long = "8Ø20" } } };
        Pipeline.Detail(p, new Urim(), new List<string>(), p.Manual);
        double Dia(string id) => p.Elements.First(e => e.Id == id).Rebar.Where(b => b.Role == BarRole.Long).Max(b => b.Dia);
        Assert.Equal(20, Dia("C2")); Assert.NotEqual(20, Dia("C1"));
    }
}
