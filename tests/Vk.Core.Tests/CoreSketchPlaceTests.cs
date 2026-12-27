using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kafaz me dy hapësira dhe një krah të gjatë: skicat e çdo muri dalin te ana e tij, pa vija kuotash mbi to.</summary>
public class CoreSketchPlaceTests
{
    static VkProject Core(int storeys = 3)
    {
        var p = new VkProject(); double[] z = Enumerable.Range(0, storeys + 1).Select(i => i * 3000.0).ToArray(); int n = 0;
        for (int i = 0; i < z.Length; i++) p.Levels.Add(new Level { Name = i == storeys ? "TARRACA" : i == 0 ? "PERDHE" : $"KATI {i}", Elev = z[i] });
        void W(double x0, double y0, double x1, double y1)
        {
            n++;
            for (int f = 0; f < storeys; f++)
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

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 5)]
    public void Tall_core_walls_share_a_vertical_A1(bool together, int sheets)
    {
        var p = Core(10); var r = Urim.Default.For(p.Info); r.ColumnsTogether = together; var log = new List<string>(); Pipeline.Detail(p, r, log);
        var l = Pipeline.WallSheets(p, r, log).Where(x => !x.Title.Contains("PRERJ")).ToList();
        Assert.Equal(sheets, l.Count); Assert.All(l, x => Assert.Empty(x.Warnings));
        if (!together) return;
        var s = l[0]; Assert.Equal("A1 vertikal", s.Format.Name); Assert.Equal(new[] { "MURI 1", "MURI 2" }, s.Key.Split(", ").Select(k => k[(k.LastIndexOf("– ") + 2)..]));
        // për secilin mur: pamja, tabela, përmbledhja dhe vendndodhja, si blloqe më vete, brenda fushës dhe pa u mbivendosur
        var b = s.Content.Items.Where(i => i.Blk is not null).GroupBy(i => i.Blk!).Select(g => { var x = Box.Empty; foreach (var i in g) i.Extend(ref x); return (g.Key, B: x); }).ToList();
        Assert.Equal(8, b.Count); Assert.Equal(2, b.Count(x => x.Key.StartsWith("pamja"))); Assert.Equal(2, b.Count(x => x.Key.StartsWith("vendndodhja")));
        for (int i = 0; i < b.Count; i++)
        {
            Assert.True(b[i].B.MinX >= s.Format.Area.MinX - 1 && b[i].B.MaxX <= s.Format.Area.MaxX + 1 && b[i].B.MinY >= s.Format.Area.MinY - 1, b[i].Key);
            for (int j = i + 1; j < b.Count; j++) Assert.False(b[i].B.Overlaps(b[j].B, 0.5), $"{b[i].Key} mbi {b[j].Key}");
        }
    }
}
