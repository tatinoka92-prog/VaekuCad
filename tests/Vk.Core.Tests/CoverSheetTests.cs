using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>K-00, lista e fletëve, specifikimet dhe të dhënat e projektit (raporti i dhjetorit 2026, A.8 dhe A.10).</summary>
public class CoverSheetTests
{
    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();
    static void Inside(Sheet s)
    {
        var a = s.Format.Area; var e = s.Content.Extents;
        Assert.True(e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5 && e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5, $"{s.Code} del nga korniza");
        Assert.Empty(s.Warnings);
    }

    [Fact]
    public void List_has_every_sheet_once_in_natural_order()
    {
        // K-B-100 vjen pas K-B-99, jo pas K-B-10; planet para kolonave
        var codes = Enumerable.Range(1, 120).Select(i => $"K-B-{i:00}").Concat(new[] { "K-PR-01", "K-K-02", "K-K-01", "K-SP-01", "K-S-01", "K-ST-01", "K-SH-01" }).Reverse().ToList();
        var sheets = CoverSheet.All(Demo.Build(), Urim.Default, codes.Select(c => new CoverSheet.Entry(c, "ARMIMI I TRARËVE " + c, "A2 horizontal", "1:50, 1:20")));
        Assert.Equal(new[] { "K-00", "K-01", "K-02", "K-03" }, sheets.Select(s => s.Code));
        Assert.All(sheets, Inside);
        var listed = sheets.Where(s => s.Title.StartsWith("LISTA")).SelectMany(Texts).Where(t => t.StartsWith("K-")).ToList();
        Assert.Equal(sheets.Select(s => s.Code).Concat(new[] { "K-SP-01", "K-K-01", "K-K-02" }).Concat(Enumerable.Range(1, 120).Select(i => $"K-B-{i:00}"))
            .Concat(new[] { "K-S-01", "K-ST-01", "K-SH-01", "K-PR-01" }), listed);
        Assert.Contains("SPECIFIKIME TEKNIKE", sheets[^1].Title);
    }

    [Fact]
    public void Whole_project_starts_with_the_cover_and_keeps_the_places_in_model_space()
    {
        var p = Demo.Build(); var r = Urim.Default;
        var packs = new[] { SheetKinds.Columns, SheetKinds.Plans }.SelectMany(k => SheetKinds.Packs(k, p, r, new SheetOptions(), new ManualFile(), null, new())).ToList();
        var y = packs.ToDictionary(k => k.Prefix, k => k.RowY);
        var whole = CoverSheet.Whole(packs, p, r);
        Assert.Equal(new[] { "K-0", "K-SP-", "K-K-" }, whole.Select(w => w.Prefix));
        Assert.All(whole.Skip(1), w => Assert.Equal(y[w.Prefix], w.RowY));
        Assert.Equal(SheetRows.Cover, whole[0].RowY);
        Assert.DoesNotContain(whole.SelectMany(w => w.Sheets).GroupBy(s => s.Code), g => g.Count() > 1);
    }

    [Fact]
    public void Specifications_fill_the_sheet_with_the_values_of_the_rules()
    {
        var p = Demo.Plans(); var r = new Urim { Concrete = "C35/45" };
        var s = CoverSheet.All(p, r, new[] { new CoverSheet.Entry("K-K-01", "X", "A2", "1:50") })[^1];
        Inside(s);
        Assert.True(s.Content.Extents.H > s.Format.Area.H * 0.8, $"mbushur {s.Content.Extents.H / s.Format.Area.H:P0}");
        var t = Texts(s);
        Assert.Contains("C35/45", t);
        Assert.Contains(Num.Cm(r.For(p.Info).Lap(16)), t);
    }

    [Fact]
    public void Concrete_of_the_rules_is_written_on_every_sheet_and_the_model_one_comes_back()
    {
        var p = Demo.Build(); p.Info.Concrete = "C12/15";     // betoni i varfër i marrë gabimisht nga modeli
        var log = new List<string>();
        var r = new Urim { Concrete = "C35/45" };
        Pipeline.Detail(p, r, log);
        Assert.Equal("C35/45", p.Info.Concrete);
        foreach (var s in Pipeline.PlanSheets(p, r, log).Concat(Pipeline.ColumnSheets(p, r, log)))
            Assert.DoesNotContain(s.Notes.Concat(Texts(s)), n => n.Contains("C12/15"));
        Pipeline.PlanSheets(p, new Urim(), log);
        Assert.Equal("C12/15", p.Info.Concrete);
    }

    [Fact]
    public void Project_data_are_set_once_and_empty_fields_follow_the_model()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = Path.Combine(dir, ProjectFile.FileName);
            Assert.True(ProjectFile.Load(path).Empty);
            new ProjectFile { Phase = "PROJEKT PËR LEJE NDËRTIMI", Object = "OBJEKT\nPROVË" }.Save(path);
            var f = ProjectFile.Load(path);
            var model = new ProjectInfo { Object = "Nga modeli", Investor = "Investitori", Phase = "PROJEKT ZBATIMI", Date = "12.2026" };
            var to = new ProjectInfo(); f.Apply(to, model);
            Assert.Equal(("OBJEKT\nPROVË", "Investitori", "PROJEKT PËR LEJE NDËRTIMI", "12.2026"), (to.Object, to.Investor, to.Phase, to.Date));
            new ProjectFile().Apply(to, model);
            Assert.Equal(("Nga modeli", "PROJEKT ZBATIMI"), (to.Object, to.Phase));
            new ProjectFile().Save(path);
            Assert.False(File.Exists(path));
        }
        finally { Directory.Delete(dir, true); }
    }
}
