using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Library;
using Vk.Core.Rules;
using Vk.Export;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Biblioteka e modeleve: çdo model ndërtohet me çdo vlerë të lejuar, fleta lexohet dhe numrat janë ata të rregullave.</summary>
public class LibraryTests
{
    readonly ITestOutputHelper output;
    public LibraryTests(ITestOutputHelper o) => output = o;

    public static IEnumerable<object[]> Ids() => LibCatalog.All.Select(e => new object[] { e.Id });

    static Sheet SheetOf(LibEntry e) => LibSheet.Of(e);

    static void Sound(LibEntry e, IReadOnlyDictionary<string, double> g, string what)
    {
        var r = e.Build(g); var s = LibSheet.Make(e, r, new LibValues(e, g), "K-BIB-01");
        string w = $"{e.Id} {what}";
        foreach (var l in r.Lines)
            foreach (var t in new[] { l.Text, l.Formula, l.Numbers, l.Result }) Assert.False(Regex.IsMatch(t, @"NaN|∞|Infinity|\dE[+-]?\d"), $"{w}: \"{t}\"");
        foreach (var b in r.Bars) Assert.True(b.Count > 0 && double.IsFinite(b.Length) && b.Length > 0, $"{w}: hekuri {b.Nr} {b.Name} L={b.Length} n={b.Count}");
        var x = s.Content.Extents;
        Assert.True(double.IsFinite(x.W) && double.IsFinite(x.H) && x.W > 0, $"{w}: figura {x.W}×{x.H}");
        var a = s.Format.Area;
        Assert.True(x.MinX >= a.MinX - 1 && x.MaxX <= a.MaxX + 1 && x.MinY >= a.MinY - 1 && x.MaxY <= a.MaxY + 1, $"{w}: {x.W:0}×{x.H:0} nuk hyn në {s.Format.Name}");
    }

    [Fact]
    public void Every_model_has_its_own_place_and_a_small_figure()
    {
        // me çdo format: asnjë fletë nuk bie mbi fletën e një modeli tjetër
        var places = LibCatalog.All.SelectMany(e => Formats.HOR.Select(f => (e.Id, O: LibSheet.Place(e, f), F: f))).ToList();
        foreach (var a in places)
            foreach (var b in places)
                if (a.Id != b.Id) Assert.False(a.O.X < b.O.X + b.F.W && b.O.X < a.O.X + a.F.W && a.O.Y < b.O.Y + b.F.H && b.O.Y < a.O.Y + a.F.H, $"{a.Id} {a.F.Name} × {b.Id} {b.F.Name}");
        var one = LibSheet.Pack(new[] { LibCatalog.Find("KS-05")! }); var all = LibSheet.Pack(LibCatalog.All);
        Assert.True(one.Partial); Assert.False(all.Partial);
        Assert.Equal(all.Sheets.Single(s => s.Key == "KS-05").Origin, one.Sheets.Single().Origin);
        foreach (var e in LibCatalog.All)
        {
            var t = LibThumb.Of(e); var x = t.Extents;
            Assert.True(t.Items.Count > 0 && Math.Max(x.W, x.H) > 15, $"{e.Id}: figura e vogël {x.W:0}×{x.H:0} me {t.Items.Count} vija");
        }
    }

    [Theory, MemberData(nameof(Ids))]
    public void Every_model_builds_for_the_smallest_and_largest_values(string id)
    {
        var e = LibCatalog.Find(id)!;
        Sound(e, new Dictionary<string, double>(), "parazgjedhja");
        Sound(e, e.Inputs.ToDictionary(i => i.Key, i => i.Min), "të gjitha min");
        Sound(e, e.Inputs.ToDictionary(i => i.Key, i => i.Max), "të gjitha max");
        foreach (var i in e.Inputs)
            foreach (var v in i.Options is { } o ? o.Select(q => q.Value) : new[] { i.Min, i.Max }) Sound(e, new Dictionary<string, double> { [i.Key] = v }, $"{i.Label} = {v}");
    }

    [Theory, MemberData(nameof(Ids))]
    public void Default_sheet_is_readable_small_and_prints_every_sign(string id)
    {
        var e = LibCatalog.Find(id)!; var s = SheetOf(e);
        PitTests.NoOverlaps(s, output);
        Assert.Equal("A3", s.Format.Name);
        foreach (var t in s.Content.Items.OfType<Text>()) foreach (var c in t.S) Assert.True(PdfExport.Shows(c), $"{id}: '{c}' te \"{t.S}\" nuk del në PDF");
        Assert.NotEmpty(e.Where); Assert.NotEmpty(e.Place);
        if (e.Use != LibUse.Yes) Assert.NotEmpty(e.UseNote);
    }

    /// <summary>Kur ndryshohet një fushë (min, max ose çdo zgjedhje e listës), tekstet e fletës nuk bien mbi njëri-tjetrin.</summary>
    [Theory, MemberData(nameof(Ids))]
    public void Changing_one_value_keeps_the_sheet_readable(string id)
    {
        var e = LibCatalog.Find(id)!; var bad = new List<string>();
        foreach (var i in e.Inputs)
            foreach (var v in i.Options is { } o ? o.Select(q => q.Value) : new[] { i.Min, i.Max })
                try { PitTests.NoOverlaps(LibSheet.Of(e, new Dictionary<string, double> { [i.Key] = v }), output); }
                catch (Xunit.Sdk.XunitException) { bad.Add($"{i.Label} = {v}"); output.WriteLine($"^^^ {id}: {i.Label} = {v}"); }
        Assert.True(bad.Count == 0, $"{id}: {string.Join("; ", bad)}");
    }

    [Fact]
    public void Used_models_pass_their_own_checks_with_the_default_values()
    {
        foreach (var e in LibCatalog.All.Where(e => e.Use != LibUse.KnowOnly))
        {
            var bad = e.Build().Lines.Where(l => l.Ok == false).Select(l => $"{l.Text}: {l.Result}").ToList();
            Assert.True(bad.Count == 0, $"{e.Id}: {string.Join("; ", bad)}");
        }
    }

    [Fact]
    public void Ids_are_unique_and_keys_are_unique_inside_a_model()
    {
        Assert.Equal(LibCatalog.All.Count, LibCatalog.All.Select(e => e.Id).Distinct().Count());
        foreach (var e in LibCatalog.All) Assert.Equal(e.Inputs.Count, e.Inputs.Select(i => i.Key).Distinct().Count());
        foreach (var e in LibCatalog.All) foreach (var i in e.Inputs) Assert.InRange(i.Value, i.Min, i.Max);
    }

    [Fact]
    public void All_23_eurocode_types_have_a_model()
    {
        Assert.Equal(Enumerable.Range(1, 23), LibCatalog.Eurocode.Keys.OrderBy(k => k));
        foreach (var (n, ids) in LibCatalog.Eurocode) foreach (var id in ids) Assert.True(LibCatalog.Find(id) is not null, $"lloji {n}: mungon {id}");
    }

    [Fact]
    public void The_narrow_two_bar_link_is_an_open_C_and_never_a_closed_loop()
    {
        var c = Hoop.Tie(new P2(-80, 0), new P2(80, 0), 14);
        Assert.True(c.Open); Assert.Equal(2, c.Corners.Count);
        // krahu jashtë shufrave: 160 + 2·14; gjatësia: 160 e drejtë + dy kthesa 135°
        Assert.Equal(188, c.Confining, 3);
        Assert.Equal(160 + 1.5 * Math.PI * 14, c.Perimeter, 3);
        var path = Hoop.TiePath(c.Corners[0], c.Corners[1], 14, 80);
        Assert.Equal(c.Perimeter + 160, path.Zip(path.Skip(1), (a, b) => (b - a).Len).Sum(), 0);
        // të dy grepat në të njëjtën anë të krahut
        Assert.All(path, p => Assert.True(p.Y >= -14.01));
        Assert.Equal("KS-05", LibCatalog.Eurocode[4][0]);
        Assert.Contains("C", LibCatalog.Find("KS-05")!.Name);
    }

    /// <summary>Kontrollet reagojnë: një forcë normale tepër e madhe e rrëzon modelin (e njëjta provë bëhet te dritarja, --prova).</summary>
    [Fact]
    public void Too_much_axial_force_fails_the_column_model()
    {
        var e = LibCatalog.Find("KS-02")!;
        Assert.True(e.Build().Ok);
        var r = e.Build(new Dictionary<string, double> { ["N"] = 6000 });
        Assert.False(r.Ok);
        // σcp > fcd: rezistenca në prerje është 0, jo negative
        Assert.All(r.Lines.Where(l => l.Text.StartsWith("VRd")), l => Assert.StartsWith("0 ", l.Result));
    }

    [Fact]
    public void Hollow_column_has_a_hoop_around_the_hole_and_no_hoop_through_it()
    {
        var names = LibCatalog.Find("KS-14")!.Build().Bars.Select(b => b.Name).ToList();
        Assert.Contains("stafë vrima", names); Assert.Contains("stafë C", names); Assert.DoesNotContain("stafë brendshme", names);
    }

    [Fact]
    public void Numbers_are_the_project_rules()
    {
        var r = Urim.Default;
        // ankorimi C30/37, Ø20: fbd = 3.0 MPa → lb,rqd = 72.5 cm; mbivendosja 1.5× në 5 cm = 110 cm
        var an = LibCatalog.Find("HE-01")!.Build();
        Assert.Contains(an.Lines, l => l.Text == "Gjatësia bazë" && l.Result.StartsWith("72.5 cm"));
        var th = LibCatalog.Find("TH-01")!.Build();
        Assert.Contains(th.Lines, l => l.Result == Num.F(new Urim { Concrete = "C30/37" }.Lap(20) / 10) + " cm");
        // prerja nga 12 m: i njëjti optimizues si projekti
        var cut = LibCatalog.Find("HE-07")!.Build();
        Assert.Contains(cut.Lines, l => l.Text == "Shufra 12 m" && l.Result.StartsWith("17 copë"));
        // 6Ø16 dhe stafa të mbyllura me krah 10Ø
        Assert.True(r.StirrupHook(8) >= 80);
    }

    [Fact]
    public void Library_sheets_export_to_pdf_and_dxf()
    {
        var dir = Directory.CreateTempSubdirectory("bib").FullName;
        try
        {
            var packs = new[] { LibSheet.Pack(LibCatalog.All.Take(6)) };
            Assert.True(packs[0].Partial); Assert.Equal("K-BIB-01", packs[0].Sheets[0].Code); Assert.Equal(12000, packs[0].RowY);
            foreach (var ext in new[] { "pdf", "dxf" })
            {
                var res = SheetExport.Write(Path.Combine(dir, "bib." + ext), packs, "Biblioteka");
                Assert.Equal(6, res.Sheets); Assert.Empty(res.Notes);
                Assert.True(new FileInfo(res.Path).Length > 5000);
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
