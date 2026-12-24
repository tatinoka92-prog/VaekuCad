using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Vetëm tipikë" për oponencën: një përfaqësues për çdo prerje, të gjitha markat e mbuluara, fletët e rigrupuara.</summary>
public class TypicalTests
{
    static VkProject Detailed(VkProject p, Urim r) { Pipeline.Detail(p, r, new List<string>()); return p; }

    [Fact]
    public void EveryMarkIsCoveredOnceAndTheRepresentativeIsTheMostReinforced()
    {
        var r = new Urim(); var p = Detailed(Demo.Piles(), r); var pb = Detailed(Demo.Plans(), r);
        foreach (var (items, marks) in new[]
        {
            (Typical.Columns(p, r), Columns.Group(Columns.Stacks(p, r)).Select(g => g.Mark).ToList()),
            (Typical.Beams(pb, r), Beams.Group(Beams.Lines(pb)).Select(g => g.Mark).ToList()),
        })
        {
            Assert.True(items.Count < marks.Count, $"{items.Count} tipikë nga {marks.Count}");
            Assert.Equal(marks.OrderBy(m => m), items.SelectMany(i => i.Also.Append(i.Mark)).OrderBy(m => m));
            Assert.Equal(items.Count, items.Select(i => i.Type).Distinct().Count());
        }
        // kolonat: përfaqësuesi ka të paktën aq hekur për metër sa të tjerat e tipit
        var groups = Columns.Group(Columns.Stacks(p, r)).ToDictionary(g => g.Mark);
        double KgM(string m) => groups[m].Rep.Storeys.SelectMany(s => s.Long.Concat(s.Stirrups).Concat(s.Other)).Sum(b => Urim.KgPerM(b.Dia) * b.BarLength / 1000 * b.Pieces) / (groups[m].Rep.Storeys.Sum(s => s.Height) / 1000);
        foreach (var i in Typical.Columns(p, r)) Assert.All(i.Also, o => Assert.True(KgM(i.Mark) >= KgM(o) - 0.06, $"{i.Mark} {KgM(i.Mark):0.0} < {o} {KgM(o):0.0}"));
    }

    [Fact]
    public void TheReviewSetIsRepackedInFewSheetsAndTheListSaysWhatTheyCover()
    {
        var r = new Urim(); var p = Demo.Plans(); var log = new List<string>();
        var full = SheetKinds.Packs(SheetKinds.Beams, p, r, new SheetOptions(), new ManualFile(), null, log);
        var typ = SheetKinds.Packs(SheetKinds.Beams, p, r, new SheetOptions(), new ManualFile(), null, log, null, typical: true);
        var (a, b) = (full.SelectMany(k => k.Sheets).ToList(), typ.SelectMany(k => k.Sheets).ToList());
        Assert.NotEmpty(b); Assert.True(b.Count < a.Count, $"{b.Count} nga {a.Count}: {string.Join(", ", b.Select(s => s.Format.Name))}");
        // vetëm përfaqësuesit, secili një herë, me numra radhazi
        Assert.Equal(Typical.Beams(p, r).Select(i => i.Mark).OrderBy(m => m), b.SelectMany(s => s.Owners).Distinct().OrderBy(m => m));
        Assert.Equal(Enumerable.Range(1, b.Count).Select(i => $"K-B-{i:00}"), b.Select(s => s.Code));
        Assert.All(typ, k => Assert.False(k.Partial));
        // llojet e tjera dalin të plota
        Assert.Equal(SheetKinds.Packs(SheetKinds.Plans, p, r, new SheetOptions(), new ManualFile(), null, log).Sum(k => k.Sheets.Count),
                     SheetKinds.Packs(SheetKinds.Plans, p, r, new SheetOptions(), new ManualFile(), null, log, null, typical: true).Sum(k => k.Sheets.Count));

        var whole = CoverSheet.Whole(typ, p, r, typical: true);
        var tx = whole[0].Sheets.SelectMany(s => s.Drawing.Items.OfType<Text>()).Select(t => t.S).ToList();
        Assert.Contains(tx, t => t == "TRARËT (VETËM TIPIKË)");
        foreach (var i in Typical.Beams(p, r)) Assert.Contains(tx, t => t.StartsWith($"{i.Mark}: "));
        Assert.DoesNotContain(CoverSheet.Whole(full, p, r)[0].Sheets.SelectMany(s => s.Drawing.Items.OfType<Text>()), t => t.S.Contains("TIPIKË"));
    }
}
