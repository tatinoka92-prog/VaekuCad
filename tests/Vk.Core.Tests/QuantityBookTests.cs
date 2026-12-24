using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

public class QuantityBookTests
{
    static readonly XNamespace M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    static VkProject Project(string demo)
    {
        var mi = typeof(Demo).GetMethods().First(m => m.Name == demo);
        var p = (VkProject)mi.Invoke(null, mi.GetParameters().Select(q => q.DefaultValue).ToArray())!;
        Pipeline.Detail(p, new Urim(), new List<string>());
        return p;
    }

    /// <summary>Lexon librin mbrapsht: emri i fletës → qelizat (teksti ose numri).</summary>
    static Dictionary<string, Dictionary<string, (string V, string? F)>> Read(byte[] file)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        XDocument Doc(string n) { using var s = zip.GetEntry(n)!.Open(); return XDocument.Load(s); }
        foreach (var e in zip.Entries) Doc(e.FullName);   // çdo pjesë është XML e rregullt
        int styles = Doc("xl/styles.xml").Root!.Element(M + "cellXfs")!.Elements().Count();
        var res = new Dictionary<string, Dictionary<string, (string, string?)>>(); int i = 0;
        foreach (var s in Doc("xl/workbook.xml").Root!.Element(M + "sheets")!.Elements())
        {
            var cells = new Dictionary<string, (string, string?)>(); int last = 0;
            foreach (var r in Doc($"xl/worksheets/sheet{++i}.xml").Descendants(M + "row"))
            {
                int nr = (int)r.Attribute("r")!; Assert.True(nr > last); last = nr;
                foreach (var c in r.Elements(M + "c"))
                {
                    Assert.InRange((int)c.Attribute("s")!, 0, styles - 1);
                    cells.Add((string)c.Attribute("r")!, (c.Element(M + "is")?.Value ?? c.Element(M + "v")?.Value ?? "", c.Element(M + "f")?.Value));
                }
            }
            res.Add((string)s.Attribute("name")!, cells);
        }
        return res;
    }

    static double Num(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    [Theory, InlineData("Plans"), InlineData("Piles"), InlineData("Joists")]
    public void The_book_holds_the_same_totals_as_the_sheets(string demo)
    {
        var p = Project(demo); var r = new Urim(); var log = new List<string>();
        var book = Read(QuantityBook.Build(p, r, log, Checker.Run(p, r)).Bytes());
        Assert.Empty(log);
        var parts = Quantities.All(p, r); var conc = ConcreteTakeoff.Of(p, r);
        foreach (var g in parts.GroupBy(q => q.Group))
        {
            var sh = book["HEKURI " + g.Key.ToUpperInvariant()];
            string total = sh.Single(c => c.Value.V == "GJITHSEJ " + g.Key.ToUpperInvariant()).Key[1..];
            // soletat: tabela e fletës (L mesatare) dhe ajo e prerjes (çdo gjatësi më vete) japin të njëjtin hekur
            Assert.Equal(g.Sum(q => q.Sched.TotalWeight), Num(sh["K" + total].V), g.Sum(q => q.Sched.TotalWeight) * 0.002);
            Assert.Equal(Num(sh["K" + total].V), sh.Where(c => c.Key[0] == 'K' && sh.TryGetValue("A" + c.Key[1..], out var a) && a.V == "Σ").Sum(c => Num(c.Value.V)), 0.01);
        }
        var con = book["BETONI"];
        Assert.Equal(conc.Sum(c => c.Volume), con.Where(c => c.Key[0] == 'J' && c.Value.F is null && double.TryParse(c.Value.V, NumberStyles.Float, CultureInfo.InvariantCulture, out _)).Sum(c => Num(c.Value.V)), 1e-6);
        Assert.Contains("KONTROLLI", book.Keys); Assert.Contains("PRERJA 12 m", book.Keys);
        Assert.Contains(book["PËRMBLEDHJA"].Values, c => c.F is { } f && f.Contains("SUMIFS('BETONI'!"));
    }

    [Fact]
    public void One_component_gets_only_its_own_tables()
    {
        var p = Project("Plans"); var r = new Urim();
        var book = Read(QuantityBook.Build(p, r, new List<string>(), null, QuantityBook.GroupsOf(Components.Slabs)).Bytes());
        Assert.Equal(new[] { "PËRMBLEDHJA", "BETONI", "HEKURI SOLETAT", "HEKURI TRAVETAT", "PRERJA 12 m" }, book.Keys);
        Assert.DoesNotContain(book["BETONI"].Values, c => c.V == "Kolonë");
        foreach (var k in ComponentKinds.All) Assert.All(QuantityBook.GroupsOf(k.Key), g => Assert.Contains(g, Quantities.Order));
    }

    [Fact]
    public void Names_and_texts_that_excel_refuses_are_cleaned()
    {
        var x = new Xlsx { Title = "A & B <c>" };
        var a = x.Add("Kati 1/2: [prova] * me një emër shumë të gjatë?", 20, 20); var b = x.Add("Kati 1/2: [prova] * me një emër shumë të gjatë?", 20);
        a.Set(1, 1, "a < b & \"c\"\u0001", new XStyle(Bold: true)); a.Set(1, 2, double.NaN); a.Set(2, 1, 3); a.Calc(3, 1, "SUM(A2:A2)", 3);
        var book = Read(x.Bytes());
        Assert.All(book.Keys, n => { Assert.True(n.Length <= 31); Assert.DoesNotContain(n, c => "[]:*?/\\".Contains(c)); });
        Assert.NotEqual(a.Name, b.Name);
        Assert.Equal("a < b & \"c\"", book[a.Name]["A1"].V); Assert.Equal("", book[a.Name]["B1"].V); Assert.Equal(("3", "SUM(A2:A2)"), book[a.Name]["A3"]);
        Assert.Equal(new[] { "A", "Z", "AA", "AZ", "BA" }, new[] { 1, 26, 27, 52, 53 }.Select(Xlsx.Col));
    }

    /// <summary>Skedari i hapur ose i pashkruajtshëm: i vjetri mbetet i plotë.</summary>
    [Fact]
    public void A_failed_save_keeps_the_old_file()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vk_xlsx_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            string f = Path.Combine(dir, "t.xlsx"); var x = new Xlsx(); x.Add("A").Set(1, 1, "një"); x.Save(f);
            byte[] old = File.ReadAllBytes(f);
            var bad = new Xlsx(); bad.Add("A").Set(1, 1, new object());
            Assert.ThrowsAny<Exception>(() => bad.Save(f));
            Assert.Equal(old, File.ReadAllBytes(f)); Assert.Single(Directory.GetFiles(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}
