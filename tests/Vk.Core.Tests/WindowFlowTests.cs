using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Dritarja e komponentëve pa AutoCAD: rreshtat e listës (×6, akset, seksioni, armimi, katet), "Eksporto tabelën",
/// skeda 3D dhe rruga e "Ruaj ndryshimet" ashtu siç e bën dritarja në sfond (kopje → ndryshim → projekti → rikontroll i pjesshëm).
/// </summary>
public class WindowFlowTests
{
    static readonly Urim R = Urim.Default;

    static (VkProject P, List<ElementCheck> Checks) Detailed(VkProject p)
    {
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        return (p, Pipeline.Check(p, R, log));
    }

    [Fact]
    public void Column_rows_have_copies_axes_sections_bars_and_levels()
    {
        var (p, checks) = Detailed(Demo.Build());
        var items = Components.List(p, R, Components.Columns, checks);
        int stacks = Columns.Stacks(p, R.For(p.Info)).Count;
        Assert.Equal(stacks, items.Sum(i => i.Copies));
        Assert.All(items, i => Assert.Equal(i.Copies, i.Axes.Count));
        Assert.All(items.Where(i => i.Status != Status.NoRebar), i =>
        {
            Assert.Contains("Ø", i.Bars);
            Assert.NotEmpty(i.Floors);
            Assert.False(string.IsNullOrEmpty(i.Levels));
        });
        Assert.Contains(items, i => i.Section.Contains('×'));
        Assert.Contains(items, i => i.Copies > 1);
        // arsyeja vetëm kur nuk kalon
        Assert.All(items.Where(i => i.Status == Status.Ok), i => Assert.Equal("", i.Reason));
    }

    [Fact]
    public void Exported_table_has_a_header_and_one_row_per_item_with_quoted_fields()
    {
        var (p, checks) = Detailed(Demo.Build());
        var items = Components.List(p, R, Components.Columns, checks);
        items.Add(items[0] with { Mark = "K;X", Group = "a \"b\"" });
        var csv = Components.Csv(items);
        var lines = csv.TrimEnd().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.Equal("Marka;Grupi;Copë;Akset;Seksioni;Armimi;Katet;Gjendja;Me dorë;Arsyeja", lines[0]);
        Assert.Equal(items.Count + 1, lines.Count);
        Assert.StartsWith(items[0].Mark + ";", lines[1]);
        Assert.StartsWith("\"K;X\";\"a \"\"b\"\"\";", lines[^1]);
    }

    [Fact]
    public void Rebar_3D_of_a_column_and_of_a_wall_has_bars_inside_the_concrete()
    {
        var (p, checks) = Detailed(Demo.Build());
        var col = Components.List(p, R, Components.Columns, checks).First(i => i.Status != Status.NoRebar);
        var (bars, conc) = Components.Rebar3D(p, R, Components.Columns, col.ElementId);
        Assert.NotEmpty(conc);
        Assert.Single(conc, c => c.Here);   // kati i hapur në panel: mbi të hapet pamja 3D
        Assert.Contains(bars, b => b.Stirrup);
        Assert.Contains(bars, b => !b.Stirrup);
        double z0 = conc.Min(c => c.Z0), z1 = conc.Max(c => c.Z1);
        var xs = conc.SelectMany(c => c.Outline).ToList();
        double x0 = xs.Min(q => q.X), x1 = xs.Max(q => q.X), y0 = xs.Min(q => q.Y), y1 = xs.Max(q => q.Y);
        // këmbët dhe kthesat dalin pak nga betoni i kolonës (në themel / soletë), jo më shumë se ~1 m
        Assert.All(bars, b =>
        {
            foreach (var q in new[] { b.A, b.B })
            {
                Assert.InRange(q.Z, z0 - 1500, z1 + 1500);
                Assert.InRange(q.X, x0 - 1000, x1 + 1000);
                Assert.InRange(q.Y, y0 - 1000, y1 + 1000);
            }
        });

        var (w, wc) = Detailed(Demo.Walls());
        var wall = Components.List(w, R, Components.Walls, wc).First(i => i.Mark != Components.Basement && i.Status != Status.NoRebar);
        var (wb, wconc) = Components.Rebar3D(w, R, Components.Walls, wall.ElementId);
        Assert.NotEmpty(wb);
        Assert.NotEmpty(wconc);
    }

    [Fact]
    public void Saving_from_the_window_copy_changes_the_project_and_rechecks_only_that_column()
    {
        var (live, checks) = Detailed(Demo.Build());
        // dritarja punon mbi një kopje
        var copy = RebarEditor.Clone(live);
        var items = Components.List(copy, R, Components.Columns, checks);
        var it = items.First(i => i.Status != Status.NoRebar && StoreyOf(copy, i.ElementId).Sec.IsRect);
        var s = RebarEditor.Open(copy, R, it.Ref)!;
        var v = new Dictionary<string, string>(s.Values) { ["gjatësor"] = "12Ø22" };
        s.Update(v);
        // projekti nuk preket pa "Ruaj"
        Assert.DoesNotContain(Components.List(live, R, Components.Columns, checks), i => i.Manual);

        var log = new List<string>();
        var ids = s.ApplyTo(live, log);
        Assert.NotNull(ids);
        Assert.Contains(it.ElementId, ids!);
        int all = Columns.Stacks(live, R.For(live.Info)).SelectMany(x => x.Storeys).Count();
        Assert.True(ids!.Count < all, "rikontrollohet vetëm kolona, jo gjithë projekti");

        var fresh = Checker.Run(live, R, Cat.Column, ids);
        Assert.NotEmpty(fresh);
        Assert.All(fresh, c => Assert.Contains(c.Ids, ids.Contains));
        var merged = checks.Where(c => !(c.Cat == Cat.Column && c.Ids.Any(ids.Contains))).Concat(fresh).ToList();
        var after = Components.List(RebarEditor.Clone(live), R, Components.Columns, merged);
        var row = after.First(i => i.Mark == it.Mark || i.ElementId == it.ElementId);
        Assert.True(row.Manual);
        Assert.Contains("Ø22", row.Bars);
        // e njëjta gjë si rikontrolli i plotë
        var full = Pipeline.Check(live, R, log).Where(c => c.Cat == Cat.Column && c.Ids.Any(ids.Contains)).Select(c => c.Status).ToList();
        Assert.Equal(full, fresh.Select(c => c.Status).ToList());
    }

    static Storey StoreyOf(VkProject p, string id) =>
        Columns.Stacks(p, R.For(p.Info)).SelectMany(s => s.Storeys).First(t => t.Col.Id == id);

    [Theory]
    [InlineData("prerja7", "prerja 7-7")]
    [InlineData("detaji2", "detaji 2")]
    [InlineData("vendndodhja", "vendndodhja")]
    [InlineData("prerja a-a", "prerja a-a")]
    [InlineData("detaji D1", "detaji D1")]
    public void Block_names_read_like_their_titles(string key, string name) => Assert.Equal(name, SheetOptions.BlockName(key));
}
