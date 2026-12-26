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
        var wall = Components.List(w, R, Components.Walls, wc).First(i => i.Status != Status.NoRebar);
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

    /// <summary>Një kat i ndryshuar me dorë nuk preket kur hapet dhe ruhet një kat tjetër i së njëjtës kolonë.</summary>
    [Fact]
    public void Saving_or_resetting_one_floor_keeps_the_manual_changes_of_the_other_floors()
    {
        var (live, checks) = Detailed(Demo.Build());
        var it = Components.List(live, R, Components.Columns, checks).First();
        var st = Columns.Stacks(live, R).First(s => s.Storeys.Any(t => t.Col.Id == it.ElementId));
        string Ref(int k) => $"{ColumnDetailer.Kind}:{st.Storeys[k].Col.Id}@20";
        string l0 = st.Storeys[0].BaseName, l3 = st.Storeys[3].BaseName;

        var s0 = RebarEditor.Open(RebarEditor.Clone(live), R, Ref(0))!;
        s0.Update(new Dictionary<string, string> { ["gjatësor"] = "10Ø20" });
        s0.ApplyTo(live);
        Assert.Contains(live.Manual.Columns, c => c.Level == l0 && c.Long == "10Ø20");

        // kati tjetër: paneli dhe fleta live i ruajnë ndryshimet e katit të parë, edhe pa ndryshuar gjë
        var s3 = RebarEditor.Open(RebarEditor.Clone(live), R, Ref(3))!;
        Assert.Contains(s3.Current.Manual.Columns, c => c.Level == l0 && c.Long == "10Ø20");
        s3.ApplyTo(live);
        Assert.Contains(live.Manual.Columns, c => c.Level == l0 && c.Long == "10Ø20");

        // ndryshohet dhe kthehet vetëm kati i katërt
        s3.Update(new Dictionary<string, string> { ["gjatësor"] = "12Ø20" });
        s3.ApplyTo(live);
        Assert.Contains(live.Manual.Columns, c => c.Level == l3 && c.Long == "12Ø20");
        s3.Update(new Dictionary<string, string>());
        s3.ApplyTo(live);
        Assert.DoesNotContain(live.Manual.Columns, c => c.Level == l3);
        Assert.Contains(live.Manual.Columns, c => c.Level == l0 && c.Long == "10Ø20");
    }

    /// <summary>"Të gjitha katet", pastaj një kat kthehet te plugini: katet e tjera e mbajnë ndryshimin.</summary>
    [Fact]
    public void Resetting_one_floor_of_an_all_floors_change_splits_it()
    {
        var (live, checks) = Detailed(Demo.Build());
        var it = Components.List(live, R, Components.Columns, checks).First();
        var st = Columns.Stacks(live, R).First(s => s.Storeys.Any(t => t.Col.Id == it.ElementId));
        var s1 = RebarEditor.Open(RebarEditor.Clone(live), R, $"{ColumnDetailer.Kind}:{st.Storeys[1].Col.Id}@20")!;
        s1.Update(new Dictionary<string, string> { ["stafat"] = "Ø10/10/15", [EditSession.Scope] = EditSession.ColAll });
        s1.ApplyTo(live);
        Assert.Contains(live.Manual.Columns, c => c.Level == "*");
        s1.Update(new Dictionary<string, string> { [EditSession.Scope] = EditSession.ColOne });
        s1.ApplyTo(live);
        Assert.DoesNotContain(live.Manual.Columns, c => c.Level == "*" || c.Level == st.Storeys[1].BaseName);
        Assert.Equal(st.Storeys.Count - 1, live.Manual.Columns.Count(c => c.Stirrups.Length > 0));
        // "të gjitha katet" bosh: kthehet gjithë kolona
        s1.Update(new Dictionary<string, string> { [EditSession.Scope] = EditSession.ColAll });
        s1.ApplyTo(live);
        Assert.Empty(live.Manual.Columns);
    }

    [Theory]
    [InlineData("prerja7", "prerja 7-7")]
    [InlineData("detaji2", "detaji 2")]
    [InlineData("vendndodhja", "vendndodhja")]
    [InlineData("prerja a-a", "prerja a-a")]
    [InlineData("detaji D1", "detaji D1")]
    [InlineData("tra-T3-1", "trau T3")]
    [InlineData("tra-T3-A-2", "trau T3-A (2)")]
    public void Block_names_read_like_their_titles(string key, string name) => Assert.Equal(name, SheetOptions.BlockName(key));
}
