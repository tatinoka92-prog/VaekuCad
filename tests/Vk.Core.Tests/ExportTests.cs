using System.Text;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Export;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// VAEKU struct: paketa e fletëve (Studio → pluginu në AutoCAD), DXF dhe PDF pa AutoCAD. Me VK_EXPORT_DIR skedarët
/// ruhen edhe aty, për t'i parë me sy.
/// </summary>
public class ExportTests
{
    static (VkProject P, List<string> Log) Detailed(VkProject p, Urim? r = null)
    {
        var log = new List<string>();
        Pipeline.Detail(p, r ?? Urim.Default, log);
        return (p, log);
    }

    static SheetPack Columns()
    {
        var (p, log) = Detailed(Demo.Build(4));
        return SheetPack.Make(Pipeline.ColumnSheets(p, Urim.Default, log), "K-K-", p.Info);
    }

    static SheetPack Plans()
    {
        var (p, log) = Detailed(Demo.Plans());
        return SheetPack.Make(Pipeline.PlanSheets(p, Urim.Default, log), "K-SP-", p.Info);
    }

    static string Out(string name)
    {
        var dir = Environment.GetEnvironmentVariable("VK_EXPORT_DIR") is { Length: > 0 } d ? d : Path.Combine(Path.GetTempPath(), "vk_export_tests");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, name);
    }

    static byte[] Bytes(SheetPack p) { using var ms = new MemoryStream(); p.Write(ms); return ms.ToArray(); }

    [Fact]
    public void Pack_round_trips_every_element_exactly()
    {
        var pack = Columns();
        Assert.NotEmpty(pack.Sheets);
        Assert.All(pack.Sheets, s => Assert.NotEmpty(s.Drawing.Items));
        var a = Bytes(pack);
        var back = SheetPack.Read(new MemoryStream(a));
        Assert.Equal(pack.Sheets.Count, back.Sheets.Count);
        Assert.Equal(pack.Sheets.Sum(s => s.Drawing.Items.Count), back.Sheets.Sum(s => s.Drawing.Items.Count));
        // gjithçka që shkruhet lexohet njësoj (shtresat, shenjat e elementeve, blloqet, kuotat, vrimat e mbushjeve)
        Assert.Equal(a, Bytes(back));
        var types = back.Sheets.SelectMany(s => s.Drawing.Items).Select(i => i.GetType().Name).Distinct().ToHashSet();
        Assert.Superset(new HashSet<string> { "Line", "PLine", "Circle", "Text", "Dim", "Hatch" }, types);
        Assert.Contains(back.Sheets.SelectMany(s => s.Drawing.Items), i => i.Ref is not null);
    }

    [Fact]
    public void Pack_of_some_sheets_keeps_their_place_in_the_row()
    {
        var (p, log) = Detailed(Demo.Build(4), new Urim { ColumnAlike = 0 });
        var sheets = Pipeline.ColumnSheets(p, Urim.Default, log);
        Assert.True(sheets.Count >= 3);
        var full = SheetPack.Make(sheets, "K-K-", p.Info);
        var key = sheets[2].Key;
        var part = SheetPack.Make(sheets, "K-K-", p.Info, only: new[] { key });
        Assert.True(part.Partial);
        var one = Assert.Single(part.Sheets);
        Assert.Equal(full.Sheets[2].Origin, one.Origin);
        // fletët njëra pas tjetrës me 50 mm hapësirë, në rreshtin e kolonave
        Assert.Equal(full.Sheets[0].Origin.X + full.Sheets[0].Format.W + 50, full.Sheets[1].Origin.X, 6);
        Assert.All(full.Sheets, s => Assert.Equal(SheetRows.Columns, s.Origin.Y));
        Assert.Equal(SheetRows.Walls, SheetRows.Of("K-M-"));
    }

    [Theory, InlineData("Vila A / Tiranë", "Vila_A_Tiranë_K-SP_20261230"), InlineData("", "VAEKU_K-SP_20261230"), InlineData(null, "VAEKU_K-SP_20261230"), InlineData("  ?*: ", "VAEKU_K-SP_20261230"), InlineData("Objekt banimi me shërbime, 8 kate dhe 2 nëntokë", "Objekt_banimi_me_shërbime_8_kate_dhe_2_n_K-SP_20261230")]
    public void A_file_is_named_after_the_object(string? project, string name) => Assert.Equal(name, SheetKinds.FileName(project, SheetKinds.Codes(new[] { SheetKinds.Plans }), new DateTime(2026, 12, 30)));

    [Theory]
    [InlineData("VAEKU_K-K.dxf")]
    [InlineData("VAEKU_K-K.dwg")]
    public void Cad_has_the_vk_layers_real_dimensions_fills_layouts_and_sheet_codes(string file)
    {
        var pack = Columns();
        var path = Out(file);
        var r = CadExport.Write(path, pack.Sheets);
        Assert.Empty(r.Skipped);
        var doc = file.EndsWith(".dwg") ? ACadSharp.IO.DwgReader.Read(path) : ACadSharp.IO.DxfReader.Read(path);
        var bar = doc.Layers[Layers.Bar];
        Assert.Equal(133, bar.Color.R);
        Assert.Equal(ACadSharp.LineWeightType.W50, bar.LineWeight);
        Assert.Equal("CENTER", doc.Layers[Layers.Grid].LineType.Name);
        var ents = doc.ModelSpace.Entities.ToList();
        int dims = pack.Sheets.Sum(s => s.Drawing.Items.OfType<Dim>().Count());
        Assert.True(dims > 0);
        Assert.Equal(dims, ents.OfType<ACadSharp.Entities.DimensionAligned>().Count());
        Assert.Equal(pack.Sheets.Sum(s => s.Drawing.Items.OfType<Vk.Core.Drawing.Hatch>().Count()), ents.OfType<ACadSharp.Entities.Hatch>().Count());
        // çdo fletë ka layout-in e vet me dritaren 1:S
        foreach (var s in pack.Sheets) Assert.Contains(doc.Layouts, l => l.Name == s.Code);
        // çdo entitet e di fletën e vet (XData VAEKU), si kur e vizaton pluginu
        var t0 = ents.OfType<ACadSharp.Entities.TextEntity>().First();
        Assert.True(t0.ExtendedData.TryGet("VAEKU", out var xd));
        Assert.StartsWith("K-K-", ((ACadSharp.XData.ExtendedDataString)xd!.Records[0]).Value);
        Assert.Contains(ents.OfType<ACadSharp.Entities.TextEntity>(), t => t.Value.Contains('Ë') || t.Value.Contains('ë'));
    }

    /// <summary>
    /// Urimi: elementet në përmasa reale, prerjet në shkallë. Fleta e kolonës 1:50 zmadhohet ×50: pamja del në mm reale,
    /// prerjet 1:20 mbeten 50/20 = 2.5 herë më të mëdha (dalin 1:20 në printim); kuotat tregojnë cm e vërteta.
    /// </summary>
    [Fact]
    public void Cad_main_view_is_real_size_and_sections_stay_in_scale()
    {
        var pack = Columns();
        var s = pack.Sheets[0];
        Assert.Equal(50, CadExport.MainScale(s));
        var path = Out("VAEKU_K-K-01.dxf");
        CadExport.Write(path, new[] { s });
        var doc = ACadSharp.IO.DxfReader.Read(path);
        var model = doc.ModelSpace.Entities.OfType<ACadSharp.Entities.DimensionAligned>().ToList();
        var src = s.Drawing.Items.OfType<Dim>().ToList();
        Assert.Equal(src.Count, model.Count);
        Assert.Contains(src, d => d.Scale == 50);
        Assert.Contains(src, d => d.Scale == 20);
        for (int i = 0; i < src.Count; i++)
        {
            var d = src[i]; var m = model[i];
            var dv = m.SecondPoint - m.FirstPoint; double len = Math.Sqrt(dv.X * dv.X + dv.Y * dv.Y);
            Assert.Equal((d.B - d.A).Len * 50, len, 3);                          // gjithçka ×50 në model space
            var st = m.Style;
            Assert.Equal(50, st.ScaleFactor, 6);                                  // shkrimet dhe shenjat si në letër
            if (d.Override is null) Assert.Equal(d.Value, Math.Round(len * st.LinearScaleFactor, st.DecimalPlaces).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));   // cm e vërteta
        }
        // korniza e fletës A2 (420×594) në model space = 21 × 29.7 m, që printohet 1:50
        var frame = doc.ModelSpace.Entities.OfType<ACadSharp.Entities.LwPolyline>().First(p => p.Layer.Name == Layers.FrameThin);
        var bb = frame.GetBoundingBox();
        Assert.Equal(s.Format.W * 50, bb.Max.X - bb.Min.X, 3);
        Assert.Equal(s.Format.H * 50, bb.Max.Y - bb.Min.Y, 3);
        // shkrimet zmadhohen bashkë me fletën
        var src2 = s.Drawing.Items.OfType<Text>().First();
        var txt = doc.ModelSpace.Entities.OfType<ACadSharp.Entities.TextEntity>().First();
        Assert.Equal(src2.H * 50, txt.Height, 3);
    }

    [Fact]
    public void Plan_sheets_are_real_size_at_one_to_hundred()
    {
        var pack = Plans();
        Assert.All(pack.Sheets, s => Assert.Equal(100, CadExport.MainScale(s)));
        var path = Out("VAEKU_K-SP.dwg");
        var r = CadExport.Write(path, pack.Sheets);
        Assert.Empty(r.Skipped);
        var doc = ACadSharp.IO.DwgReader.Read(path);
        Assert.Equal(pack.Sheets.Count, doc.Layouts.Count(l => l.Name.StartsWith("K-SP-")));
    }

    [Fact]
    public void Pdf_has_one_page_per_sheet_at_true_size()
    {
        var pack = Plans();
        var path = Out("VAEKU_K-SP.pdf");
        int n = PdfExport.Write(path, pack.Sheets, "Prova");
        Assert.Equal(pack.Sheets.Count, n);
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        Assert.StartsWith("%PDF-1.4", text);
        Assert.EndsWith("%%EOF\n", text);
        Assert.Equal(n, CountOf(text, "/Type /Page "));
        // A3 horizontal = 420 × 297 mm = 1190.551 × 841.89 pt; çdo faqe në madhësinë e vet
        foreach (var s in pack.Sheets)
            Assert.Contains($"/MediaBox [0 0 {s.Format.W * 72 / 25.4:0.###} {s.Format.H * 72 / 25.4:0.###}]".Replace(',', '.'), text);
        // xref: çdo objekt aty ku thotë tabela
        int xref = int.Parse(text[(text.LastIndexOf("startxref", StringComparison.Ordinal) + 10)..].Split('\n')[0]);
        Assert.StartsWith("xref", text[xref..]);
    }

    [Fact]
    public void Pdf_columns_write_too()
    {
        var pack = Columns();
        var path = Out("VAEKU_K-K.pdf");
        Assert.Equal(pack.Sheets.Count, PdfExport.Write(path, pack.Sheets));
        Assert.True(new FileInfo(path).Length > 10_000);
    }

    static int CountOf(string s, string what)
    {
        int n = 0, i = 0;
        while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; }
        return n;
    }
}
