using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Vërejtjet e modelit që programi i tregon në hapje, dhe trau i supozuar i pushimit në planin K-SP (raporti, E).</summary>
public class ModelWarningsTests
{
    [Fact]
    public void Landings_without_support_are_reported_once_for_each_stair_with_their_levels()
    {
        var w = Pipeline.ModelWarnings(Demo.StairTypes(), new Urim());
        Assert.All(w, x => Assert.StartsWith(Pipeline.Warn, x));
        var one = Assert.Single(w, x => x.Contains("shkalla SHK1:"));
        Assert.Contains("+1.60, +4.80, +8.00", one); Assert.Contains("25×40", one);
        Assert.DoesNotContain(w, x => x.Contains("SHK2") || x.Contains("SHK6"));       // pa pushim
    }

    [Fact]
    public void A_beam_at_the_far_edge_of_the_landing_removes_the_warning()
    {
        var p = Demo.StairTypes(); var r = new Urim();
        var lost = StairDesign.Unsupported(p, r).Where(x => x.Flight.Mark == "SHK1").ToList();
        Assert.NotEmpty(lost);
        foreach (var (_, l) in lost)
        {
            var (a, b) = l.Supposed!.Value; double z = l.Z;
            p.Elements.Add(new Element { Id = "TP" + l.Id, Cat = Cat.Beam, Type = "25x40", B = 250, H = 400, P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z) });
        }
        Assert.DoesNotContain(StairDesign.Unsupported(p, r), x => x.Flight.Mark == "SHK1");
    }

    /// <summary>Krahu që nuk kalon thotë sa cm duhen, dhe me ato cm në model kalon vërtet (raporti, E).</summary>
    [Fact]
    public void A_flight_that_fails_names_the_thickness_that_passes()
    {
        var p = Demo.StairTypes(); var r = new Urim();
        void Thick(double t) { foreach (var e in p.Of(Cat.Stair).Where(e => e.Mark == "SHK1")) e.B = t; }
        Assert.DoesNotContain(StairDesign.Run(p, r).Where(c => c.Mark == "SHK1"), c => c.Fail);
        Thick(120);
        var bad = StairDesign.Run(p, r).Where(c => c.Mark == "SHK1").SelectMany(c => c.Flights).Where(f => f.Fail).ToList();
        Assert.NotEmpty(bad); Assert.All(bad, f => Assert.True(f.TNeed > 120, f.Why));
        Assert.All(bad, f => Assert.All(f.Checks.Where(c => !c.Ok && c.Fix.StartsWith("rrit t")), c => Assert.Equal($"rrit t në {f.TNeed / 10:0} cm", c.Fix)));
        double need = bad.Max(f => f.TNeed);
        var one = Assert.Single(Pipeline.ModelWarnings(p, r), x => x.Contains("shkalla SHK1:") && x.Contains("nuk kalo"));
        Assert.Contains($"Duhen t = {need / 10:0} cm", one); Assert.Contains("me t = 12 cm", one);
        Assert.Contains(bad[0].Warnings, w => w.Contains("nuk kalon me t = 12 cm") && w.Contains($"duhen t = {bad[0].TNeed / 10:0} cm"));
        Thick(need - 10); Assert.Contains(StairDesign.Run(p, r).Where(c => c.Mark == "SHK1"), c => c.Fail);
        Thick(need); Assert.DoesNotContain(StairDesign.Run(p, r).Where(c => c.Mark == "SHK1"), c => c.Fail);
        Assert.DoesNotContain(Pipeline.ModelWarnings(p, r), x => x.Contains("shkalla SHK1:") && x.Contains("nuk kalo"));
    }

    [Fact]
    public void Plan_draws_the_supposed_landing_beam_dashed_and_says_so_in_the_notes()
    {
        var p = Demo.StairTypes(); var r = new Urim();
        var s = SheetKinds.Plans.Build(p, r, SheetOptions.Auto, new())[0];
        Assert.Contains(s.Content.Items.OfType<Text>(), t => t.S == "tra 25x40 (supozuar)");
        Assert.Contains(s.Content.Items.OfType<PLine>(), l => l.Layer == Layers.PlanAssumed && l.Closed);
        var all = s.Build(p.Info).Items.OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(all, t => t.Contains("KUJDES: trau i pushimit"));
    }

    /// <summary>Kontrollet që e kanë kufirin brenda tekstit nuk lënë "()" bosh në panel, në AutoCAD ose te Claude.</summary>
    [Fact]
    public void A_check_without_a_limit_prints_no_empty_brackets()
    {
        var a = new Vk.Core.Checks.CheckLine("Këndi i shtyllës", "EC2 6.5.4", "43° ≥ 40°", "", true);
        Assert.Equal("43° ≥ 40°", a.Text); Assert.Equal("Këndi i shtyllës: 43° ≥ 40° (EC2 6.5.4)", a.Full);
        var b = new Vk.Core.Checks.CheckLine("As poshtë", "", "1539", "≥ 1270", true);
        Assert.Equal("As poshtë: 1539  (≥ 1270)", b.Line); Assert.Equal("As poshtë: 1539 (kufiri ≥ 1270)", b.Full);
        Assert.Equal("Drejtimi u: As = 80 ≥ 72", new Vk.Core.Checks.CheckLine("Drejtimi u: As = 80 ≥ 72", "", "", "", true).Full);
    }
}
