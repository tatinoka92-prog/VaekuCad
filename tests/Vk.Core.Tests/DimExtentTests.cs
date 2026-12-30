using Vk.Core.Drawing;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kutia e kuotës duhet të mbulojë tekstin aty ku vizatohet: nga ajo varen të gjitha vendosjet pa mbivendosje.</summary>
public class DimExtentTests
{
    static Box Of(Dim d) { var b = Box.Empty; d.Extend(ref b); return b; }

    [Theory]
    [InlineData(0, 0, 40, 0)]      // majtas → djathtas
    [InlineData(40, 0, 0, 0)]      // djathtas → majtas: teksti prapë sipër vijës
    public void Horizontal_dimension_has_its_text_above_the_line_in_both_directions(double ax, double ay, double bx, double by)
    {
        var b = Of(new Dim(new P2(ax, ay), new P2(bx, by), 0, 50, Layers.Dim));
        Assert.True(b.MaxY >= 3.4, $"sipër {b.MaxY}");
        Assert.True(b.MinY >= -1.6, $"poshtë {b.MinY}");
    }

    [Theory]
    [InlineData(0, 0, 0, 40)]
    [InlineData(0, 40, 0, 0)]
    public void Vertical_dimension_has_its_text_on_the_left_in_both_directions(double ax, double ay, double bx, double by)
    {
        var b = Of(new Dim(new P2(ax, ay), new P2(bx, by), 0, 50, Layers.Dim));
        Assert.True(b.MinX <= -3.4, $"majtas {b.MinX}");
        Assert.True(b.MaxX <= 1.6, $"djathtas {b.MaxX}");
    }

    [Fact]
    public void Text_wider_than_the_dimension_is_inside_the_box()
    {
        var d = new Dim(new P2(0, 0), new P2(4, 0), 0, 50, Layers.Dim, "l0 = 115 cm");
        double w = TextMetrics.Width(d.Value, d.TextH);
        var b = Of(d);
        Assert.True(w > 4);
        Assert.True(b.W >= w - 0.01, $"{b.W} < {w}");
    }

    /// <summary>Copat 67.5 | 110 | 67.5 të një muri 245 cm: me numra të plotë do të shkruhej 68 + 110 + 68 = 246.</summary>
    [Fact]
    public void Half_centimetres_are_written_so_the_chain_adds_up()
    {
        static string V(double mm) => new Dim(new P2(0, 0), new P2(mm / 50, 0), 5, 50, Layers.Dim).Value;
        Assert.Equal("67.5", V(675)); Assert.Equal("110", V(1100)); Assert.Equal("245", V(2450)); Assert.Equal("12.5", V(125.2));
        Assert.Equal("242", V(2417)); Assert.Equal("36", V(358)); Assert.Equal("40", V(400.4));      // jo gjysmë: si deri tani, i plotë
        Assert.Equal("70", new Dim(new P2(0, 0), new P2(13.5, 0), 5, 50, Layers.Dim, "70").Value);
    }
}
