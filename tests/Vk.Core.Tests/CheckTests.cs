using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

public class CheckTests
{
    static readonly Urim R = Urim.Default;

    [Fact]
    public void GeneratedColumnsPass()
    {
        var p = Demo.Build();
        Pipeline.Detail(p, R, new List<string>());
        var ch = Checker.Run(p, R);
        var cols = ch.Where(c => c.Cat == Cat.Column).ToList();
        Assert.NotEmpty(cols);
        Assert.All(cols, c => Assert.True(c.Status == Status.Ok, $"{c.Where} {c.Level}: {c.Need}"));
        // trarët i armon pluginu (copa çdo dy akse) dhe kontrolli për çdo hapësirë kalon
        var beams = ch.Where(c => c.Cat == Cat.Beam).ToList();
        Assert.NotEmpty(beams);
        Assert.All(beams, b => Assert.True(b.Status == Status.Ok, $"{b.Mark} {b.Where} {b.Level}: {b.Need}"));
    }

    [Fact]
    public void ManualUnderReinforcedColumnFailsWithDeficit()
    {
        var p = Demo.Build();
        var m = new ManualFile();
        m.Columns.Add(new ManualSpec { Target = "A/1", Level = "*", Long = "8Ø14", Stirrups = "Ø8/20/25" });
        var log = new List<string>();
        Pipeline.Detail(p, R, log, m);
        var ch = Checker.Run(p, R).Where(c => c.Cat == Cat.Column && c.Where == "A/1").ToList();
        Assert.NotEmpty(ch);
        Assert.All(ch, c => Assert.Equal("dorë", c.Origin));
        var base0 = ch.First();
        Assert.Equal(Status.Fail, base0.Status);
        Assert.Contains("mungojnë", base0.Need);                       // As < As,nev dhe ρmin
        Assert.Contains(base0.Lines, l => !l.Ok && l.Name.StartsWith("Hapi i stafave në zonën kritike"));
        // kolonat e tjera mbeten auto dhe kalojnë
        Assert.All(Checker.Run(p, R).Where(c => c.Cat == Cat.Column && c.Where != "A/1"), c => Assert.Equal(Status.Ok, c.Status));
    }

    [Theory]
    [InlineData("12Ø20", 400, 600, 20, 12)]
    [InlineData("4x3Ø18", 400, 600, 18, 10)]
    [InlineData("8fi16", 400, 400, 16, 8)]
    public void ParseManualLong(string s, double b, double h, int dia, int count)
    {
        var c = ManualSpec.ParseLong(s, b, h);
        Assert.NotNull(c);
        Assert.Equal(dia, c!.Dia);
        Assert.Equal(count, c.Count);
    }

    [Fact]
    public void ParseManualStirrups()
    {
        Assert.Equal((8, 100.0, 150.0), ManualSpec.ParseStirrups("Ø8/10/15"));
        Assert.Equal((10, 100.0, 100.0), ManualSpec.ParseStirrups("st Ø10/10"));
        Assert.Null(ManualSpec.ParseStirrups("asgjë"));
    }

    [Fact]
    public void SlabMeshCheck()
    {
        var p = new VkProject();
        var sl = new Element
        {
            Id = "S1", Cat = Cat.Slab, B = 200,
            Outline = new() { new(0, 0, 3000), new(6000, 0, 3000), new(6000, 5000, 3000), new(0, 5000, 3000) },
        };
        // poshtë X Ø10/20, poshtë Y Ø8/30 (hap i madh, As i vogël)
        sl.Rebar.Add(new RebarSet { Dia = 10, Count = 26, Spacing = 200, Curve = new() { new(0, 0, 2830), new(6000, 0, 2830) }, Dist = new(0, 5000, 0) });
        sl.Rebar.Add(new RebarSet { Dia = 8, Count = 21, Spacing = 300, Curve = new() { new(0, 0, 2840), new(0, 5000, 2840) }, Dist = new(6000, 0, 0) });
        p.Elements.Add(sl);
        var c = Checker.Run(p, R).Single();
        Assert.Equal(Status.Fail, c.Status);
        Assert.Contains(c.Lines, l => l.Name == "As poshtë X" && l.Ok);
        Assert.Contains(c.Lines, l => l.Name == "As poshtë Y" && !l.Ok);
    }
}
