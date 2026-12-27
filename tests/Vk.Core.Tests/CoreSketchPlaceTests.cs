using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kafaz me dy hapësira dhe një krah të gjatë: skicat e çdo muri dalin te ana e tij, pa vija kuotash mbi to.</summary>
public class CoreSketchPlaceTests
{
    static VkProject Core()
    {
        var p = new VkProject(); double[] z = { 0, 3000, 6000, 9000 }; int n = 0;
        for (int i = 0; i < z.Length; i++) p.Levels.Add(new Level { Name = i == 3 ? "TARRACA" : i == 0 ? "PERDHE" : $"KATI {i}", Elev = z[i] });
        void W(double x0, double y0, double x1, double y1)
        {
            n++;
            for (int f = 0; f < 3; f++)
                p.Elements.Add(new Element { Id = $"W{n}_{f}", Cat = Cat.Wall, Type = "M25", B = 250, P1 = new P3(x0, y0, z[f]), P2 = new P3(x1, y1, z[f]), H = 3000, BaseLevel = p.Levels[f].Name, TopLevel = p.Levels[f + 1].Name });
        }
        W(125, 0, 125, 5350); W(125, 5225, 4050, 5225); W(125, 3325, 4050, 3325); W(3925, 3325, 3925, 5225); W(2000, 3325, 2000, 5225);
        return p;
    }

    [Fact]
    public void Dimension_lines_do_not_cross_the_bar_sketches()
    {
        var p = Core(); var r = Urim.Default.For(p.Info); var log = new List<string>(); Pipeline.Detail(p, r, log);
        var s = Pipeline.WallSheets(p, r, log).First(x => x.Title.Contains("PRERJ"));
        var texts = s.Content.Items.OfType<Text>().Where(t => t.S.Contains("L=")).Select(t => { var b = Box.Empty; t.Extend(ref b); return (t.S, B: b); }).ToList();
        Assert.True(texts.Count > 20);
        var bad = new List<string>();
        foreach (var d in s.Content.Items.OfType<Dim>().Where(d => Math.Abs(d.Off) > 5))
            foreach (var a in new[] { d.A, d.B })
                for (double t = 0; t <= 1; t += 0.01)
                {
                    var q = a + d.N * (d.Off * t);
                    if (texts.FirstOrDefault(x => x.B.Inflate(-0.2).Contains(q)) is { S: not null } hit) { bad.Add($"{hit.S} te {q.X:0},{q.Y:0}"); break; }
                }
        Assert.Empty(bad);
    }
}
