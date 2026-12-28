using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Ikonat e programit: një emër i dyfishtë ose që mungon e rrëzon programin që në nisje, prandaj kapet këtu.</summary>
public class IconTests
{
    static string Root([CallerFilePath] string f = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f)!, "..", ".."));

    [Fact]
    public void Cdo_ikone_ka_nje_emer_te_vetem_dhe_kod_i_therret_vetem_ato_qe_jane()
    {
        string ui = Path.Combine(Root(), "src", "Vk.Ui"); if (!Directory.Exists(ui)) return;
        var sym = XDocument.Load(Path.Combine(ui, "Ikonat.svg")).Root!.Elements().Where(e => e.Name.LocalName == "symbol").ToList(); var ids = sym.Select(e => (string)e.Attribute("id")!).ToList();
        Assert.Empty(ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key)); Assert.All(sym, e => Assert.Equal(4, ((string)e.Attribute("viewBox")!).Split(' ').Length));
        var used = Directory.GetFiles(ui, "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"((?:g|m)-[a-z0-9]+(?:-[a-z0-9]+)*)\"").Select(m => m.Groups[1].Value)).ToHashSet(); Assert.NotEmpty(used);
        Assert.Empty(used.Except(ids));
    }
}
