using System.Text.Json;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Nga fletë tjetër": një element zhvendoset ose kopjohet te një fletë që ka vend bosh (Urimi).</summary>
public class SheetPlaceTests
{
    static readonly Lazy<VkProject> Beams = new(() => Ready(Demo.Beams(3))), Walls = new(() => Ready(Demo.Walls())), Long = new(() => Ready(Demo.LongBeam(12, 1))), Columns = new(() => Ready(Demo.Footings(4)));
    static VkProject Ready(VkProject p) { Pipeline.Detail(p, Urim.Default, new List<string>()); return p; }
    static List<Sheet> Sheets(string kind, VkProject p, SheetOptions o, List<string>? log = null) => SheetPlace.All(kind, p, Urim.Default, o, log ?? new());
    static Sheet Of(string kind, List<Sheet> l, string atom) => l.First(s => SheetOptions.Atoms(kind, s).Contains(atom));
    /// <summary>Fleta me më pak përmbajtje dhe një element i një flete tjetër.</summary>
    static (string Host, string Guest) Pick(string kind, VkProject p) { var l = Sheets(kind, p, new()); var low = l.MinBy(SheetFit.Fill)!; var h = SheetOptions.Atoms(kind, low)[0]; return (h, l.Where(s => s != low).SelectMany(s => SheetOptions.Atoms(kind, s)).First(a => a != h && l.Count(s => SheetOptions.Atoms(kind, s).Contains(a)) == 1)); }

    /// <summary>Asnjë bllok i fletës nuk mbulon një tjetër dhe asgjë nuk del nga fusha.</summary>
    static void Clean(Sheet s)
    {
        var a = s.Format.Area.Inflate(1.5); var b = s.Content.BlockBoxes().ToList(); Assert.All(b, x => Assert.True(a.Contains(x.Value.Min) && a.Contains(x.Value.Max), $"{s.Code}: {x.Key} jashtë fushës"));
        for (int i = 0; i < b.Count; i++) for (int j = i + 1; j < b.Count; j++) Assert.False(b[i].Value.Inflate(-0.5).Overlaps(b[j].Value.Inflate(-0.5)), $"{s.Code}: {b[i].Key} mbi {b[j].Key}");
    }
    static string Digest(Sheet s) => $"{s.Code}|{s.Key}|{s.Format.Name}|{string.Join(";", s.Content.BlockBoxes().OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value.MinX:0.0} {k.Value.MinY:0.0} {k.Value.MaxX:0.0} {k.Value.MaxY:0.0}"))}";

    [Fact]
    public void A_moved_beam_leaves_its_sheet_and_every_other_sheet_keeps_its_beams()
    {
        // si dritarja: fleta që pret jepet me të gjithë trarët e saj, ndaj asnjëri nuk largohet
        var (h, g) = Pick("K-B", Beams.Value); var before = Sheets("K-B", Beams.Value, new()); var host = SheetOptions.Atoms("K-B", Of("K-B", before, h)).ToList(); var o = new SheetOptions(); Assert.Null(o.Join("K-B", host, new[] { g }, copy: false)); var after = Sheets("K-B", Beams.Value, o);
        var s = Of("K-B", after, h); Assert.All(host.Append(g), x => Assert.Contains(x, SheetOptions.Atoms("K-B", s))); Assert.Single(after, x => SheetOptions.Atoms("K-B", x).Contains(g)); Clean(s);
        Assert.Equal(before.SelectMany(x => x.Owners).Distinct().OrderBy(x => x), after.SelectMany(x => x.Owners).Distinct().OrderBy(x => x)); Assert.Equal(Enumerable.Range(1, after.Count).Select(i => $"K-B-{i:00}"), after.Select(x => x.Code));
        Assert.True(SheetFit.Fill(s) > SheetFit.Fill(Of("K-B", before, h)));
    }

    [Fact]
    public void A_copied_beam_stays_on_its_own_sheet_too()
    {
        var (h, g) = Pick("K-B", Beams.Value); var before = Sheets("K-B", Beams.Value, new()); var o = new SheetOptions(); Assert.Null(o.Join("K-B", new[] { h }, new[] { g }, copy: true)); var after = Sheets("K-B", Beams.Value, o);
        Assert.Equal(before.Count, after.Count); Assert.Equal(2, after.Count(x => SheetOptions.Atoms("K-B", x).Contains(g))); Assert.Equal((true, true), o.Placed("K-B", g)); Clean(Of("K-B", after, h));
        // hekuri i projektit është i njëjti: kopja është vetëm vizatim
        Assert.Equal(Digest(Of("K-B", before, g)), Digest(after.First(x => SheetOptions.Atoms("K-B", x).Contains(g) && !SheetOptions.Atoms("K-B", x).Contains(h))));
    }

    [Fact]
    public void Sending_it_back_or_undo_gives_the_same_sheets_as_before()
    {
        var (h, g) = Pick("K-B", Beams.Value); var was = Sheets("K-B", Beams.Value, new()).Select(Digest).ToList(); var o = new SheetOptions(); var undo = o.SnapshotGroups("K-B"); o.Join("K-B", new[] { h }, new[] { g }, copy: false);
        Assert.True(undo.Of(Sheets("K-B", Beams.Value, o)[0])); Assert.True(o.Leave("K-B", new[] { h, g }, g)); Assert.Empty(o.Groups); Assert.Equal(was, Sheets("K-B", Beams.Value, o).Select(Digest));
        o.Join("K-B", new[] { h }, new[] { g }, copy: true); o.Restore(undo); Assert.Empty(o.Groups); Assert.False(o.Arranged("K-B"));
    }

    [Fact]
    public void The_trial_says_what_happens_and_changes_nothing()
    {
        var (h, g) = Pick("K-B", Beams.Value); var o = new SheetOptions(); var t = SheetPlace.Try("K-B", Beams.Value, Urim.Default, o, new[] { h }, new[] { g }); Assert.Empty(o.Groups);
        Assert.True(t.Fits); Assert.Equal(new[] { g }, t.In); Assert.Empty(t.Out); Assert.True(t.After <= t.Before); Assert.StartsWith(g + ": ", t.Say); o.Join("K-B", new[] { h }, t.In, false); Assert.Equal(Digest(Of("K-B", Sheets("K-B", Beams.Value, o), h)), Digest(t.Sheet!));
        Assert.False(SheetPlace.Try("K-B", Beams.Value, Urim.Default, o, new[] { h, g }, new[] { g }).Fits);                       // është tashmë aty
        Assert.False(SheetPlace.Try("K-SP", Beams.Value, Urim.Default, o, new[] { "a" }, new[] { "b" }).Fits);                    // planet kanë faqen e vet
    }

    [Fact]
    public void A_short_beam_goes_into_the_free_place_of_a_long_one_without_a_bigger_sheet()
    {
        var o = new SheetOptions(); var was = Sheets("K-B", Long.Value, o); o.Join("K-B", new[] { "T1" }, new[] { "T2" }, copy: false); var now = Sheets("K-B", Long.Value, o);
        Assert.Equal(was.Count - 1, now.Count); var s = Of("K-B", now, "T2"); Assert.Contains("T1", s.Owners); Assert.Equal(was[0].Format.Name, s.Format.Name); Clean(s);
        // vendndodhja mbetet poshtë djathtas
        var key = s.Content.BlockBoxes().Where(b => b.Key.Contains("vendndodhja")).ToList(); Assert.Contains(key, b => s.Format.Area.MaxX - b.Value.MaxX < 12 && b.Value.MinY - s.Format.Area.MinY < 12);
    }

    [Fact]
    public void Columns_and_walls_come_together_too_and_the_window_builds_the_same_sheet()
    {
        var o = new SheetOptions(); var (h, g) = Pick("K-M", Walls.Value); Assert.Null(o.Join("K-M", new[] { h }, new[] { g }, copy: false)); var all = Sheets("K-M", Walls.Value, o); var s = Of("K-M", all, h); Assert.Contains(g, SheetOptions.Atoms("K-M", s)); Clean(s);
        var (h2, g2) = Pick("K-K", Columns.Value); o.Join("K-K", new[] { h2 }, new[] { g2 }, copy: false); var cols = Sheets("K-K", Columns.Value, o); var c = Of("K-K", cols, h2); Assert.Contains(g2, c.Owners); Clean(c);
        // dritarja ndërton vetëm fletët e elementit të hapur: fleta e bashkuar del e njëjtë
        var b = Pick("K-B", Beams.Value); o.Join("K-B", new[] { b.Host }, new[] { b.Guest }, copy: false); var full = Of("K-B", Sheets("K-B", Beams.Value, o), b.Host);
        var it = Components.List(Beams.Value, Urim.Default, Components.Beams, new List<Vk.Core.Checks.ElementCheck>()).First(i => i.Mark == b.Guest); var win = Components.Sheets(Beams.Value, Urim.Default, Components.Beams, it.ElementId, o, new(), Components.Codes(Beams.Value, Urim.Default, Components.Beams, o)); Assert.Contains(win, x => Digest(x) == Digest(full));
    }

    [Fact]
    public void It_works_together_with_all_sheets_in_one_format()
    {
        var (h, g) = Pick("K-B", Beams.Value); var o = new SheetOptions(); o.SetFit("K-B", "A2"); o.Join("K-B", new[] { h }, new[] { g }, copy: false); var l = Sheets("K-B", Beams.Value, o); var s = Of("K-B", l, h); Assert.Contains(g, s.Owners); Assert.All(l, x => Assert.StartsWith("A2", x.Format.Name)); Clean(s);
    }

    [Fact]
    public void The_choice_survives_the_file_and_one_element_has_one_own_sheet()
    {
        var o = new SheetOptions(); o.Join("K-B", new[] { "T1" }, new[] { "T5" }, false); o.Join("K-B", new[] { "T2" }, new[] { "T5" }, false); Assert.Single(o.Groups); Assert.Equal(new[] { "T2", "T5" }, o.Groups[0].Keys);      // T5 ka kaluar te T2
        o.Join("K-B", new[] { "T3" }, new[] { "T5" }, true); Assert.Equal(2, o.Groups.Count); var r = JsonSerializer.Deserialize<SheetOptions>(JsonSerializer.Serialize(o, VkJson.Options), VkJson.Options)!;
        Assert.Equal(new[] { "T3", "T5" }, r.GroupsOf("K-B").Last().Keys); Assert.True(r.GroupsOf("K-B").Last().IsCopy("T5")); Assert.False(r.Arranged("K-M")); Assert.NotNull(o.Join("K-SP", new[] { "a" }, new[] { "b" }, false));
    }
}
