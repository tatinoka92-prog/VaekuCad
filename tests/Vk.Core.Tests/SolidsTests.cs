using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Export;
using Xunit;

namespace Vk.Core.Tests;

public class SolidsTests
{
    public static IEnumerable<object[]> Demos() => new[] { "modelet", "muret", "pilotat", "planet", "travetat", "organik", "shkallet", "kuotat" }.Select(n => new object[] { n });
    static VkProject Of(string n) => n switch
    {
        "modelet" => Demo.Models(), "muret" => Demo.Walls(), "pilotat" => Demo.Piles(), "planet" => Demo.Plans(), "travetat" => Demo.Joists(),
        "organik" => Demo.PlansOrganic(), "shkallet" => Demo.StairTypes(), _ => Demo.BeamLevels(),
    };

    static double MeshVolume(Solid s) => s.Mesh().Tris.Sum(t => Solid.Dot(t.A - s.O, Solid.Cross(t.B - s.O, t.C - s.O))) / 6;

    /// <summary>Rrjeta 3D e çdo trupi është e mbyllur dhe e drejtuar jashtë: vëllimi i saj = seksioni × gjatësia.</summary>
    [Theory, MemberData(nameof(Demos))]
    public void Mesh_volume_equals_section_times_length(string demo)
    {
        var bad = Solids.Of(Of(demo), Urim.Default).SelectMany(e => e.Parts.Select(s => (e.E, S: s)))
            .Where(x => Math.Abs(MeshVolume(x.S) - x.S.Volume) > 0.002 * x.S.Volume + 1).Select(x => $"{x.E.Id} {x.E.Type}: {MeshVolume(x.S):0} ≠ {x.S.Volume:0}").ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(8)));
    }

    /// <summary>Pjesët e 3D (muri i ndarë rreth hapjeve, travetat) mbajnë të njëjtin beton si trupi i IFC-së pa hapjet.</summary>
    [Theory, InlineData("muret"), InlineData("travetat"), InlineData("planet")]
    public void Split_parts_hold_the_same_concrete(string demo)
    {
        foreach (var e in Solids.Of(Of(demo), Urim.Default))
            Assert.True(Math.Abs(e.Solid3D.Sum(s => s.Volume) - e.Volume) <= 0.005 * e.Volume + 1, $"{e.E.Id} {e.E.Type}: {e.Solid3D.Sum(s => s.Volume):0} ≠ {e.Volume:0}");
    }

    [Fact]
    public void Triangulation_keeps_the_area_with_two_holes()
    {
        var o = new List<P2> { new(0, 0), new(1000, 0), new(1000, 800), new(500, 400), new(0, 800) };
        var h = new List<List<P2>> { new() { new(100, 100), new(100, 200), new(200, 200), new(200, 100) }, new() { new(700, 100), new(700, 250), new(850, 250), new(850, 100) } };
        var t = Solid.Triangulate(o, h);
        Assert.Equal(1000 * 800 - 200000 - 10000 - 22500, t.Sum(x => Math.Abs((x.B - x.A).Cross(x.C - x.A)) / 2), 1);
    }

    [Fact]
    public void Ifc_is_complete_and_keeps_its_ids()
    {
        var p = Demo.Plans(); var dir = Directory.CreateTempSubdirectory("vkifc").FullName;
        try
        {
            var a = IfcExport.Write(Path.Combine(dir, "a.ifc"), p, Urim.Default, "Provë"); IfcExport.Write(Path.Combine(dir, "b.ifc"), Demo.Plans(), Urim.Default, "Provë");
            string x = File.ReadAllText(Path.Combine(dir, "a.ifc")), y = File.ReadAllText(Path.Combine(dir, "b.ifc"));
            Assert.All(x, c => Assert.True(c is '\n' or >= ' ' and <= '~'));
            Assert.DoesNotContain("NaN", x);
            // çdo referencë ekziston, çdo GUID një herë dhe i njëjtë në rieksport
            var ids = Regex.Matches(x, @"^#(\d+)=", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
            Assert.All(Regex.Matches(x, @"#(\d+)").Select(m => m.Groups[1].Value).Distinct(), i => Assert.Contains(i, ids));
            static List<string> Gids(string s) => Regex.Matches(s, @"=IFC\w+\('([0-9A-Za-z_$]{22})',#").Select(m => m.Groups[1].Value).ToList();
            var g = Gids(x); Assert.Equal(g.Count, g.Distinct().Count()); Assert.Equal(g, Gids(y));
            Assert.Equal(p.Elements.Count(e => e.Cat == Cat.Column), Regex.Matches(x, @"=IFCCOLUMN\(").Count);
            Assert.Equal(p.Elements.Count(e => e.Cat == Cat.Beam), Regex.Matches(x, @"=IFCBEAM\(").Count);
            Assert.True(a.Volume > 100);
            // betoni: i njëjti si te tabelat Excel, pa pjesët që i numërojnë fqinjët
            double Sum(string q) => Regex.Matches(x, $@"IFCQUANTITYVOLUME\('{q}',\$,\$,([\d.E+-]+),").Sum(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
            double net = Vk.Core.Schedule.ConcreteTakeoff.Of(p, Urim.Default).Where(c => c.What != Vk.Core.Schedule.ConcreteTakeoff.Lean).Sum(c => c.Volume);
            Assert.Equal(net, a.Volume, 2); Assert.Equal(net, Sum("NetVolume"), 2); Assert.True(Sum("GrossVolume") > net);
        }
        finally { Directory.Delete(dir, true); }
    }
}
