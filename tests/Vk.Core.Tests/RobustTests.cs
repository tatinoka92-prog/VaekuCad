using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Gati për modelet reale: plani i rrotulluar ose larg origjinës (koordinata shtetërore) jep të njëjtin armim dhe
/// të njëjtat fletë; të dhënat e pavlefshme hiqen me paralajmërim; vetëprova kalon të gjitha fazat.
/// </summary>
public class RobustTests
{
    static VkProject Through(VkProject p, double deg, double dx, double dy)
    {
        ModelFrame.Move(p, deg * Math.PI / 180, new P2(dx, dy));
        var path = Path.Combine(Path.GetTempPath(), $"vk_robust_{Guid.NewGuid():N}.json");
        try
        {
            VkJson.Save(p, path);
            return Pipeline.Load(path, null, new List<string>());
        }
        finally { File.Delete(path); }
    }

    static string Counts(VkProject p) => SelfTest.Counts(SelfTest.Run(p, Urim.Default, new List<string>()));

    [Fact]
    public void RotatedAndFarModelGivesTheSameResult()
    {
        var a = Counts(Through(Demo.Build(), 0, 0, 0));
        var b = Counts(Through(Demo.Build(), -37, 1.2e7, -3.5e6));
        Assert.DoesNotContain("✗", a);
        Assert.Equal(a, b);
    }

    [Fact]
    public void AlignRotatesTheGridsBackToTheAxes()
    {
        var p = Through(Demo.Build(), 23, 4.4e6, 4.6e6);
        Assert.Equal(23, p.Info.FrameRotation, 3);   // rrotullimi i modelit origjinal (për VKINFO)
        foreach (var g in p.Grids.Where(g => (g.B - g.A).Len > 1))
        {
            var d = (g.B - g.A).Unit;
            Assert.True(Math.Abs(d.X) < 1e-9 || Math.Abs(d.Y) < 1e-9, $"aksi {g.Name} nuk është drejt: {d.X} {d.Y}");
        }
        // origjina te kryqëzimi i akseve: koordinatat e planit janë të vogla
        Assert.All(p.Of(Cat.Column), c => Assert.True(Math.Abs(c.P1.X) < 1e5 && Math.Abs(c.P1.Y) < 1e5));
    }

    [Fact]
    public void RaftFarFromOriginStillGetsBars()
    {
        // pa korrigjimin e rrezeve, soletat dhe radieri larg origjinës (> 500 m) mbeteshin pa rrjeta
        static (int Sheets, int Bars) Raft(VkProject p)
        {
            var log = new List<string>();
            var sh = Pipeline.SlabSheets(p, Urim.Default, log);
            return (sh.Count, sh.Sum(s => s.Build(p.Info).Items.Count));
        }
        var near = Raft(Through(Demo.Raft(), 0, 0, 0));
        var far = Raft(Through(Demo.Raft(), 0, 4.4e6, 4.6e6));
        Assert.True(near.Sheets > 0);
        Assert.Equal(near, far);
    }

    [Fact]
    public void ValidateRemovesBrokenElementsWithAWarning()
    {
        var p = Demo.Build();
        int n = p.Elements.Count;
        var col = p.Of(Cat.Column).First();
        p.Elements.Add(new Element { Id = "x-nan", Cat = Cat.Column, Mark = "KX", B = 400, H = 400, P1 = new P3(double.NaN, 0, 0), P2 = new P3(0, 0, 3000) });
        p.Elements.Add(new Element { Id = "x-zero", Cat = Cat.Beam, Mark = "TX", B = 300, H = 500, P1 = col.P2, P2 = col.P2 });
        p.Elements.Add(new Element { Id = "x-nob", Cat = Cat.Beam, Mark = "TY", P1 = new P3(0, 0, 3000), P2 = new P3(5000, 0, 3000) });
        var warn = Pipeline.Validate(p);
        Assert.Equal(n, p.Elements.Count);
        Assert.NotEmpty(warn);
        Assert.Contains(warn, w => w.Contains("KX") || w.Contains("x-nan"));
    }

    [Fact]
    public void SelfTestReportsEveryStage()
    {
        var (text, err) = SelfTest.Report(Demo.Build(), Urim.Default, "test");
        Assert.Equal(0, err);
        foreach (var st in new[] { "armimi", "kontrolli", "K-K", "K-B", "K-SP", "K-S/K-TH", "K-PR" }) Assert.Contains(st, text);
        Assert.Contains("REZULTATI: të gjitha fazat kaluan", text);
    }
}
