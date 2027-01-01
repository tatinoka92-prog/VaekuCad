using System.Text.Json.Nodes;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Fletët e elementeve të veçanta (rampa të shkurtra, të pjerrëta dhe me hark, shkallë me krahë të shkurtër, mure me hark pranë soletës,
/// mur bazamenti i ulët): asnjë shkrim mbi një tjetër – i matur si drejtkëndësh i rrotulluar – dhe asgjë jashtë fletës.
/// </summary>
public class SpecialSheetsTests
{
    static PlanSession New(int below) =>
        new(NewProject.Create(new StartSpec { Name = "provë", X = "5 5", Y = "5 5", Above = 2, Below = below, Ground = 3200 }), new PlanFile(), null, Urim.Default.Copy());

    static void Must(PlanSession s, string steps, string level)
    {
        var (ok, text) = PlanScript.Run(s, (JsonArray)JsonNode.Parse("[" + steps + "]")!, level); Assert.True(ok, text);
    }

    /// <summary>3×3 kolona 40x40 çdo 5 m, trarë në akse, soletë 20 te çdo kat; me muret e nëntokës kur ka nëntokë.</summary>
    static PlanSession Frame(int below)
    {
        var s = New(below);
        Must(s, string.Join(",", from i in Enumerable.Range(0, 3) from j in Enumerable.Range(0, 3) select $"{{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":{i * 500},\"y\":{j * 500}}}") + ",{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":30,\"h\":50},{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}", "PERDHE");
        return s;
    }

    /// <summary>Të gjitha fletët e projektit; kthen shkeljet: shkrime mbi njëra-tjetrën, përmbajtje jashtë kornizës.</summary>
    static List<string> Faults(PlanSession s, string codes, double tol = 0.5)
    {
        var r = s.Rules; var built = PlanSession.Build(s.Source, s.File, r, new ManualFile()); var bad = new List<string>(); int seen = 0;
        var stages = SelfTest.Run(built.P, r, new List<string>(), (sheet, d) =>
        {
            if (!codes.Split(' ').Any(c => sheet.Code.StartsWith(c))) return; seen++;
            var e = sheet.Content.Extents; var a = sheet.Format.Area;
            if (e.MinX < a.MinX - 0.8 || e.MaxX > a.MaxX + 0.8 || e.MinY < a.MinY - 0.8 || e.MaxY > a.MaxY + 0.8) bad.Add($"{sheet.Code}: jashtë fletës");
            var t = d.Items.OfType<Text>().Where(x => x.S.Trim().Length > 0).Select(x => (x.S, Q: PlanSheet.TextQuad(x)!)).ToList();
            for (int i = 0; i < t.Count; i++) for (int j = i + 1; j < t.Count; j++) if (PlanSheet.QuadsMeet(t[i].Q, t[j].Q, tol)) bad.Add($"{sheet.Code}: '{t[i].S}' × '{t[j].S}'");
        });
        Assert.All(stages, x => Assert.True(x.Ok, $"{x.Stage}: {x.Error}")); Assert.True(seen > 0, "asnjë fletë " + codes);
        return bad;
    }

    [Theory]
    [InlineData("line", "[1560,0],[1560,1200]", 0)]
    [InlineData("line", "[1560,0],[1960,1150]", 0)]
    [InlineData("corner", "[1900,0],[1900,900],[2800,900]", 0)]
    [InlineData("spiral", "[2100,500],[2100,0]", 270)]
    [InlineData("spiral", "[2100,500],[2100,0]", 360)]
    public void RampSheetsReadClean(string shape, string points, int sweep)
    {
        var s = Frame(1);
        Must(s, $"{{\"do\":\"add_ramp\",\"shape\":\"{shape}\",\"points\":[{points}],\"width\":350,\"t\":20,\"radius\":500{(sweep > 0 ? $",\"sweep\":{sweep}" : "")},\"walls\":\"both\",\"wall\":25}}", "PERDHE");
        Assert.Empty(Faults(s, "K-RA K-SP K-M K-S-"));
    }

    [Theory]
    [InlineData("one", 30, 15, 0)]
    [InlineData("u", 28, 25, 1)]
    [InlineData("u", 30, 25, 0)]
    [InlineData("three", 28, 25, 1)]
    [InlineData("angle", 30, 25, 1)]
    public void StairSheetsReadClean(string shape, int tread, int t, int below)
    {
        var s = Frame(below);
        Must(s, $"{{\"do\":\"add_stair\",\"shape\":\"{shape}\",\"x\":250,\"y\":60,\"angle\":90,\"width\":110,\"tread\":{tread},\"t\":{t},\"gap\":10,\"depth\":110}}", "PERDHE");
        Assert.Empty(Faults(s, "K-SH"));
    }

    /// <summary>Rampa që nis me një copë të drejtë gjysmë metri: dy kuotat e saj nuk bien mbi njëra-tjetrën, as në plan as nën profilin.</summary>
    [Theory]
    [InlineData(340, 790)]
    [InlineData(300, 765)]
    [InlineData(450, 840)]
    public void AShortStartOfARampKeepsItsLevelsApart(int width, int radius)
    {
        var s = Frame(1);
        Must(s, $"{{\"do\":\"add_ramp\",\"shape\":\"corner\",\"points\":[[1900,20],[1900,690],[2570,690]],\"width\":{width},\"t\":30,\"radius\":{radius},\"walls\":\"both\",\"wall\":30}}", "PERDHE");
        Assert.Empty(Faults(s, "K-RA K-SP", 0.1));
    }

    /// <summary>Muri anësor i rampës me hark (copë e drejtë, hark, copë e drejtë) vazhdon vetë: është mur kundër dheut, jo kafaz ashensori, sado i vogël të jetë.</summary>
    [Theory]
    [InlineData(300, 765)]
    [InlineData(400, 815)]
    public void TheSideWallsOfACurvedRampAreNotALiftCore(int width, int radius)
    {
        var s = Frame(1);
        Must(s, $"{{\"do\":\"add_ramp\",\"shape\":\"corner\",\"points\":[[1900,20],[1900,690],[2570,690]],\"width\":{width},\"t\":30,\"radius\":{radius},\"walls\":\"both\",\"wall\":30}}", "PERDHE");
        var w = Vk.Core.Analysis.Walls.Build(s.Live, s.Rules, true); Assert.Empty(w.Cores); Assert.Contains(w.Stacks, x => x.Joints.Any(j => j.Kind == "I")); Assert.DoesNotContain(w.Assemblies, a => a.Mark.StartsWith("KAFAZ"));
    }

    /// <summary>Hapja e shkallës mbaron te trau mes pushimit: përmasa e saj dhe kuota e pushimit gjejnë secila vendin e vet.</summary>
    [Theory]
    [InlineData(135, 60)]
    [InlineData(130, 60)]
    public void TheSizeOfAStairOpeningKeepsClearOfTheLandingLevel(int width, int gap)
    {
        // pushimi del përtej traut të aksit x = 21 m; te themeli (−1.35) shkalla ka krahë të shkurtër dhe hapja e perdhes është e vogël
        var s = new PlanSession(NewProject.Create(new StartSpec { Name = "provë", X = "8 6 7", Y = "5.5 5 6", Above = 2, Below = 0, Ground = 3250, Height = 3400, Depth = 1350 }), new PlanFile(), null, Urim.Default.Copy());
        Must(s, string.Join(",", from x in new[] { 0, 800, 1400, 2100 } from y in new[] { 0, 550, 1050, 1650 } select $"{{\"do\":\"add_column\",\"b\":40,\"h\":50,\"x\":{x},\"y\":{y}}}") + ",{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":30,\"h\":50},{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}", "PERDHE");
        Must(s, $"{{\"do\":\"add_stair\",\"shape\":\"u\",\"x\":1750,\"y\":610,\"angle\":0,\"width\":{width},\"tread\":30,\"t\":15,\"gap\":{gap},\"depth\":190}}", "PERDHE");
        Assert.Empty(Faults(s, "K-SP"));
    }

    /// <summary>Krahët me kënd takohen te pushimi: shkronjat e prerjeve a dhe b nuk bien në të njëjtën pikë.</summary>
    [Theory]
    [InlineData(45, false, 90)]
    [InlineData(135, true, 45)]
    [InlineData(135, false, 90)]
    public void CutLettersOfAnAngledStairStayApart(int turn, bool right, int angle)
    {
        var s = Frame(0);
        Must(s, $"{{\"do\":\"add_stair\",\"shape\":\"angle\",\"x\":250,\"y\":60,\"angle\":{angle},\"turn\":{turn},\"right\":{(right ? "true" : "false")},\"width\":140,\"tread\":30,\"t\":25,\"gap\":0,\"depth\":140}}", "PERDHE");
        Assert.Empty(Faults(s, "K-SH"));
    }

    /// <summary>Pishina e ngushtë: niveli i ujit dhe fundi gjejnë vend jashtë etiketave të shufrave.</summary>
    [Theory]
    [InlineData(210, 220, 70)]
    [InlineData(370, 450, 60)]
    [InlineData(1390, 580, 70)]
    public void PoolSheetsReadClean(int x, int y, int depth)
    {
        var s = Frame(0);
        Must(s, $"{{\"do\":\"add_pool\",\"shape\":\"rect\",\"points\":[[-1700,60],[{-1700 + x},{60 + y}]],\"depth\":{depth},\"wall\":25,\"t\":30}}", "PERDHE");
        Assert.Empty(Faults(s, "K-PI"));
    }

    /// <summary>Vaska e pishinës që zbret nën radier nuk është kafaz ashensori: programi nuk supozon gropë nën të.</summary>
    [Fact]
    public void APoolBelowTheRaftGetsNoLiftPit()
    {
        var s = Frame(0);
        Must(s, "{\"do\":\"add_pool\",\"shape\":\"rect\",\"points\":[[120,120],[330,340]],\"depth\":230,\"wall\":40,\"t\":25}", "PERDHE");
        var p = PlanEdit.GeoClone(s.Live); double z = p.Elements.Where(Vk.Core.Rules.PoolDesign.IsPoolSlab).Min(e => e.Outline.Max(q => q.Z));
        p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "Radier 60", B = 600, Outline = new List<P3> { new(-800, -800, z + 950), new(10800, -800, z + 950), new(10800, 10800, z + 950), new(-800, 10800, z + 950) } });
        var log = new List<string>(); Vk.Core.Analysis.CorePits.Normalize(p, log);
        Assert.DoesNotContain(p.Elements, Vk.Core.Analysis.CorePits.Supposed); Assert.DoesNotContain(log, l => l.Contains("gropa") || l.Contains("gropë"));
    }

    /// <summary>Spiralja me më shumë se një rrotullim: muri anash është një i vetëm, sa unaza e plotë, jo një për çdo rrotullim.</summary>
    [Theory]
    [InlineData(360)]
    [InlineData(450)]
    [InlineData(540)]
    public void ASpiralRampHasOneWallForAllItsTurns(int sweep)
    {
        var s = Frame(1);
        Must(s, $"{{\"do\":\"add_ramp\",\"shape\":\"spiral\",\"points\":[[2600,500],[2600,0]],\"width\":400,\"t\":20,\"radius\":500,\"sweep\":{sweep},\"walls\":\"both\",\"wall\":25}}", "PERDHE");
        var w = s.Live.Of(Cat.Wall).Where(e => e.Type.StartsWith("Mur rampe")).ToList(); Assert.Empty(Vk.Core.Analysis.SamePlace.Find(s.Live, Cat.Wall));
        double Len(Element e) => e.Path!.Zip(e.Path!.Skip(1)).Sum(q => (q.Second - q.First).Len);
        // R 5.00 m te mesi: muret te 5.00 ± (2.00 + 0.125)
        Assert.InRange(w.Sum(Len), 2 * Math.PI * (7125 + 2875) * 0.985, 2 * Math.PI * (7125 + 2875) * 1.015);
    }
}
