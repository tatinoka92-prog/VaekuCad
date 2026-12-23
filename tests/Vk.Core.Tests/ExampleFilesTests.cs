using System.Text.Json;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shembujt në docs/shembuj duhet të lexohen nga ngarkuesit e vërtetë.</summary>
public class ExampleFilesTests
{
    static string Dir()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "VaekuCad.sln"))) d = d.Parent;
        return Path.Combine(d!.FullName, "docs", "shembuj");
    }

    [Fact]
    public void RulesExampleLoads()
    {
        var r = Urim.LoadOrDefault(Path.Combine(Dir(), "vk_rregullat.json"));
        Assert.NotSame(Urim.Default, r);
        Assert.Equal("C30/37", r.Concrete);
        Assert.Equal(Ductility.DCM, r.Class);
        Assert.Equal(1100, r.Lap(20));
    }

    [Fact]
    public void ManualExampleLoads()
    {
        var m = ManualFile.Load(Path.Combine(Dir(), "vk_manual.json"));
        Assert.Equal(3, m.Columns.Count);
        Assert.Equal("4x3Ø22", m.Columns[1].Long);
        var c = ManualSpec.ParseLong(m.Columns[2].Long, 400, 600);
        Assert.NotNull(c);
        Assert.Equal((18, 3, 4), (c!.Dia, c.Nx, c.Ny));
    }

    [Fact]
    public void SheetExampleLoads()
    {
        var o = JsonSerializer.Deserialize<SheetOptions>(File.ReadAllText(Path.Combine(Dir(), "vk_fletet.json")), VkJson.Options)!;
        Assert.Equal(Formats.A2, o.FormatFor("K1"));
        Assert.Equal(Formats.A1V, o.FormatFor("K3"));
        Assert.Equal(10, o.SectionScale);
        // shkallët dhe formati për një element ose lloj flete
        Assert.Equal(75, o.ViewFor("K-K", "K3"));
        Assert.Null(o.ViewFor("K-M", "MURI 1"));
        Assert.Equal(Formats.A1V, o.FormatFor("K-M", "MURI 1", "KAFAZI 1"));
        Assert.Equal(20, o.SectionFor("K-M", "KAFAZI 1"));
        // shkalla e detajeve (nyjet e kolonës, arkitrat)
        Assert.Equal(50, o.DetailFor("K-K", "K3"));
        Assert.Null(o.DetailFor("K-K", "K1"));
        Assert.Equal(25, o.DetailFor("K-M", "MURI 1"));
    }
}
