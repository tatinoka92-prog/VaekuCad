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
    public void Columns_with_d18_keep_the_critical_spacing_below_8_dbL_even_with_the_doubled_joint_spacing()
    {
        // Ø18: 8·dbL = 144 mm → Ø8/12.5 në zonën kritike; nyja me trarë nga 4 anët lejon hapin e dyfishuar ≤ 150 mm
        // (EC8 5.4.3.3(2)), por ai nuk duhet të zbresë nën faqen e traut (kontrolli i plotë: "150 mm > 144 mm")
        var p = Demo.Build();
        // trarë 40x70: ≥ 3/4 e faqes së kolonës 50x50 → nyje "nga 4 anët"; (700 − 50)/150 nuk del e plotë
        foreach (var bm in p.Of(Cat.Beam)) { bm.B = 400; bm.H = 700; }
        var r = Urim.Default.For(p.Info);
        r.ColumnDia = new[] { 18 };
        Pipeline.Detail(p, r, new List<string>());
        var ch = Checker.Run(p, r).Where(c => c.Cat == Cat.Column).ToList();
        Assert.NotEmpty(ch);
        var crit = ch.SelectMany(c => c.Lines.Select(l => (c, l))).Where(x => x.l.Name.StartsWith("Hapi i stafave në zonën kritike")).ToList();
        Assert.NotEmpty(crit);
        Assert.All(crit, x => Assert.True(x.l.Ok, $"{x.c.Where} {x.c.Level}: {x.l.Value} {x.l.Limit}"));
        var joints = ch.SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Stafat në nyjen")).ToList();
        Assert.Contains(joints, l => l.Name.Contains("4 anët"));
        Assert.All(joints, l => Assert.True(l.Ok, $"{l.Name}: {l.Value} {l.Limit}"));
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
