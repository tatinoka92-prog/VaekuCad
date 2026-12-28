using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Hapjet e soletës në planin e strukturave: diagonalet dhe përmasat, edhe kur hapja është cep i lënë bosh pranë trarëve; prerjet e murit me radhë.</summary>
public class PlanOpeningTests
{
    static VkProject Bay(bool notch, bool hole, bool stair = false)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        double[] xs = { 0, 6000 }, ys = { 0, 5000 }; int k = 1; foreach (double x in xs) p.Grids.Add(new Grid { Name = $"{k++}", A = new P2(x, -1000), B = new P2(x, 6000) }); foreach (var (y, n) in ys.Zip("AB")) p.Grids.Add(new Grid { Name = $"{n}", A = new P2(-1000, y), B = new P2(7000, y) });
        foreach (double x in xs) foreach (double y in ys) p.Elements.Add(new Element { Id = $"C{x}{y}", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        void B(double a, double b, double c, double e) => p.Elements.Add(new Element { Id = $"B{a}{b}{c}{e}", Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(a, b, 3000), P2 = new P3(c, e, 3000) });
        B(0, 0, 6000, 0); B(0, 5000, 6000, 5000); B(0, 0, 0, 5000); B(6000, 0, 6000, 5000);
        // cepi (1.80 x 1.90 m) te trarët lart djathtas mbetet jashtë konturit të soletës
        var o = notch ? new List<P3> { new(0, 0, 3000), new(6000, 0, 3000), new(6000, 2950, 3000), new(4050, 2950, 3000), new(4050, 5000, 3000), new(0, 5000, 3000) } : new List<P3> { new(0, 0, 3000), new(6000, 0, 3000), new(6000, 5000, 3000), new(0, 5000, 3000) };
        var s = new Element { Id = "S1", Cat = Cat.Slab, Type = "S20", B = 200, Outline = o }; if (hole) s.Holes.Add(new() { new(1000, 1500, 3000), new(1600, 1500, 3000), new(1600, 2500, 3000), new(1000, 2500, 3000) }); p.Elements.Add(s);
        if (stair) p.Elements.Add(new Element { Id = "SH1", Cat = Cat.Stair, P1 = new P3(1300, 1500, 0), P2 = new P3(1300, 2500, 3000), Outline = new() { new(1000, 1500, 0), new(1600, 1500, 0), new(1600, 2500, 0), new(1000, 2500, 0) } });
        return p;
    }
    static Vk.Core.Drawing.Drawing Plan(VkProject p, SheetOptions? o = null) => Pipeline.PlanSheets(p, Urim.Default.For(p.Info), new List<string>(), opt: o).Single(s => s.Title.Contains("KATI 1")).Content;

    [Fact]
    public void Corner_left_empty_beside_the_beams_is_an_opening_with_its_size()
    {
        var fl = PlanSheet.Floors(Bay(true, true), Urim.Default).Single(f => Math.Abs(f.Z - 3000) < 1); var o = PlanSheet.OpeningsOf(fl);
        Assert.Equal(new[] { "180x190", "60x100" }, o.Select(x => x.Size)); Assert.Equal(new P2(4950, 3900).X, o[0].C.X, 0); Assert.Empty(PlanSheet.OpeningsOf(PlanSheet.Floors(Bay(false, false), Urim.Default).Single(f => Math.Abs(f.Z - 3000) < 1)));
    }

    [Fact]
    public void Opening_gets_diagonals_size_and_a_legend_row_that_can_be_switched_off()
    {
        var d = Plan(Bay(true, false)); Assert.Single(d.Items.OfType<Text>(), t => t.S == "180x190"); Assert.Equal(4, d.Items.OfType<Line>().Count(l => l.Note?.StartsWith(PlanNotes.Opening + "|") == true)); Assert.Contains(d.Items.OfType<Text>(), t => t.S.StartsWith("Hapje në soletë"));
        Assert.DoesNotContain(Plan(Bay(false, false)).Items.OfType<Text>(), t => t.S.StartsWith("Hapje në soletë"));
        var off = Plan(Bay(true, false), new SheetOptions { Plan = new PlanNotes { Off = { PlanNotes.Opening } } }); Assert.DoesNotContain(off.Items.OfType<Text>(), t => t.S == "180x190");
    }

    [Fact]
    public void Stairs_are_not_marked_as_an_opening()
    {
        var fl = PlanSheet.Floors(Bay(false, true, true), Urim.Default).Single(f => Math.Abs(f.Z - 3000) < 1); Assert.DoesNotContain(PlanSheet.OpeningsOf(fl), o => fl.Stairs.Any(t => Geo.Inside(t.Poly, o.C)));
    }
}
