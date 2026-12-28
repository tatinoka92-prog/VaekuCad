using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>SPECIFIKIMI I STAFAVE te fleta me disa trarë: e njëjta stafë vizatohet një herë ("pa dublime"), me emrat dhe numrat e trarëve sipër.</summary>
public class StirrupSketchTests
{
    [Fact]
    public void The_same_stirrup_is_drawn_once_per_sheet_and_names_every_beam_that_uses_it()
    {
        var p = Demo.Towers(); var r = new Urim(); Pipeline.Detail(p, r, new()); var gs = Beams.Group(Beams.Lines(p)).ToDictionary(g => g.Mark);
        var sheets = Pipeline.BeamSheets(p, r, new()); int shared = 0, twoNumbers = 0;
        foreach (var s in sheets)
        {
            var marks = s.Rows.Select(x => x.Mark).Distinct().ToList(); if (marks.Count < 2) continue;
            var tx = s.Content.Items.Where(i => i.Blk?.StartsWith("stafat") == true).OfType<Text>().ToList(); Assert.NotEmpty(tx);
            // çdo tra i fletës ka emrin e vet te specifikimi, dhe çdo numër stafe i tij del aty
            var named = tx.SelectMany(t => t.S.Split(", ")).ToHashSet(); Assert.All(marks, m => Assert.Contains(m, named));
            var nrs = marks.SelectMany(m => gs[m].Positions.Where(q => q.Role == BarRole.Stirrup).Select(q => q.Nr.ToString())).ToHashSet(); if (s.Rows.All(x => x.No == 1)) Assert.All(nrs, n => Assert.Contains(tx, t => t.S == n));
            // trarë me të njëjtën prerje dhe një stafë secili: një skicë e vetme
            var one = marks.Select(m => (G: gs[m], St: gs[m].Positions.Where(q => q.Role == BarRole.Stirrup).ToList())).ToList();
            if (one.Any(x => x.St.Count != 1) || one.SelectMany(x => x.G.Rep.Spans.Select(q => (q.B, q.H))).Distinct().Count() != 1 || one.Select(x => x.St[0].Dia).Distinct().Count() != 1) continue;
            Assert.Single(tx, t => Regex.IsMatch(t.S, @"^StØ\d+ L=")); shared++; if (nrs.Count > 1) twoNumbers++;
        }
        Assert.True(shared > 0, "asnjë fletë me trarë me të njëjtën stafë"); Assert.True(twoNumbers > 0, "asnjë rast me numra të ndryshëm");
    }
}
