using Vk.Core.Analysis;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Trau që mbaron përbri një muri të të njëjtit drejtim (muri i kafazit 27.5 cm larg aksit): i njëjti beton, pra mbështetje, jo konsol 7 m.
/// Fletët (Beams) dhe modeli i analizës (Analytic) duhet të thonë të njëjtën gjë.
/// </summary>
public class BeamSideWallTests
{
    static VkProject Make(double off, double into = 130)
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 2; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        foreach (var (id, x) in new[] { ("K0", -2000.0), ("K1", 0.0) }) p.Elements.Add(new Element { Id = id, Mark = id, Cat = Cat.Column, B = 500, H = 500, P1 = new(x, 0, 0), P2 = new(x, 0, 3000) });
        p.Elements.Add(new Element { Id = "T1", Mark = "T1", Cat = Cat.Beam, B = 300, H = 600, P1 = new(-2000, 0, 3000), P2 = new(7000, 0, 3000) });
        p.Elements.Add(new Element { Id = "M1", Mark = "M1", Cat = Cat.Wall, B = 250, H = 3000, P1 = new(7000 - into, off, 0), P2 = new(10000, off, 0) });
        return p;
    }

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(150, true, false)]
    [InlineData(220, true, false)]
    [InlineData(260, true, true)]
    [InlineData(275, true, true)]      // faqe me faqe
    [InlineData(340, false, false)]    // 6.5 cm larg murit: skaj i lirë
    public void Beam_end_beside_a_wall_is_held_by_it(double off, bool held, bool ask)
    {
        var p = Make(off); var r = new Urim(); Pipeline.Detail(p, r, new());
        var ln = Beams.Lines(p).Single(); Assert.Equal(held, ln.Supports.Any(s => s.Kind == SupportKind.Wall)); Assert.Equal(!held, ln.Spans[^1].Cantilever);
        var m = StructModel.Of(p, r); var end = m.Bars.Where(b => b.Elem == "T1").SelectMany(b => new[] { b.A, b.B }).Select(i => m.At(i)).OrderByDescending(q => q.X).First();
        bool wall = m.Plates.Where(q => q.Cat == Cat.Wall).SelectMany(q => q.N).Any(n => (m.At(n) - end).Len < 1), linked = m.Rigids.Any(q => q.Slaves.Append(q.Master).Any(n => (m.At(n) - end).Len < 1));
        Assert.Equal(held, wall || linked); Assert.Equal(ask, m.Issues.Any(i => i.Code == IssueCode.BeamSide && i.Kind == IssueKind.Ask));
    }

    /// <summary>Trau i shtruar 70x30 rrafsh me faqen e jashtme të murit 25: muri fillon ku mbaron trau, 22.5 cm larg boshtit, pra trau mbështetet te balli i tij.</summary>
    [Theory]
    [InlineData(225, 0, true)]
    [InlineData(225, 30, true)]
    [InlineData(225, 200, false)]      // 20 cm para murit: vërtet konsol
    [InlineData(420, 0, false)]        // vetëm 5.5 cm e murit përballë traut
    public void Wide_beam_flush_with_the_wall_rests_on_its_end(double off, double gap, bool held)
    {
        var p = new VkProject(); p.Info.Concrete = "C30/37"; p.Info.Steel = "B500C"; for (int k = 0; k < 2; k++) p.Levels.Add(new Level { Name = "L" + k, Elev = 3000 * k });
        foreach (var (id, x) in new[] { ("K0", -7000.0), ("K1", 0.0) }) p.Elements.Add(new Element { Id = id, Mark = id, Cat = Cat.Column, B = 800, H = 500, P1 = new(x, 0, 0), P2 = new(x, 0, 3000) });
        p.Elements.Add(new Element { Id = "T1", Mark = "T1", Cat = Cat.Beam, B = 700, H = 300, P1 = new(-7000, 0, 3000), P2 = new(2570, 0, 3000) });
        p.Elements.Add(new Element { Id = "M1", Mark = "M1", Cat = Cat.Wall, B = 250, H = 3000, P1 = new(2570 + gap, off, 0), P2 = new(6000, off, 0) });
        Pipeline.Detail(p, new Urim(), new()); var ln = Beams.Lines(p).Single(); Assert.Equal(held, ln.Supports.Any(s => s.Kind == SupportKind.Wall)); Assert.Equal(!held, ln.Spans[^1].Cantilever);
        var m = StructModel.Of(p, new Urim()); var end = m.Bars.Where(b => b.Elem == "T1").SelectMany(b => new[] { b.A, b.B }).Select(i => m.At(i)).OrderByDescending(q => q.X).First();
        Assert.Equal(held, m.Rigids.Any(q => q.Slaves.Append(q.Master).Any(n => (m.At(n) - end).Len < 1)));
    }

    /// <summary>Trau që shkon gjithë gjatësinë përbri murit, ose mbaron para tij, nuk merr mbështetje prej faqes së tij.</summary>
    [Theory]
    [InlineData(8800)]
    [InlineData(-50)]
    public void A_wall_along_the_whole_beam_or_before_its_end_is_not_a_side_support(double into)
    {
        var p = Make(275, into); Pipeline.Detail(p, new Urim(), new()); Assert.DoesNotContain(Beams.Lines(p).Single().Supports, s => s.Kind == SupportKind.Wall);
    }
}
