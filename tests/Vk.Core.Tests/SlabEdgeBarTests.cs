using Vk.Core.Analysis;
using Vk.Core.Rules;
using Xunit;
using static Vk.Core.Tests.SlabCase;

namespace Vk.Core.Tests;

/// <summary>Shufrat e soletës pranë hapjeve, skajeve dhe bashkimit me një soletë pa trarë: brenda betonit, pa humbur copa, me gjatësinë që duhet.</summary>
public class SlabEdgeBarTests
{
    /// <summary>Asnjë pikë e shufrës (pa këmbët) nuk bie brenda një hapjeje ose jashtë konturit të dhënë.</summary>
    static void Inside(SlabFloorDesign fd, Element s, Func<P2, bool>? alsoSolid = null)
    {
        foreach (var set in fd.Sets)
            foreach (var b in set.Bars)
            {
                double len = (b.E - b.S).Len; int n = Math.Max(1, (int)(len / 50));
                for (int k = 0; k <= n; k++)
                {
                    var q = b.S + (b.E - b.S) * ((double)k / n); if (alsoSolid?.Invoke(q) == true) continue;
                    bool near(IReadOnlyList<P2> poly) => Geo.DistToPoly(poly, q) < 2;
                    var outer = s.Outline.Select(x => new P2(x.X, x.Y)).ToList();
                    Assert.True(Geo.Inside(outer, q) && !near(outer), $"{set.Role} {set.Layer} Ø{set.Dia} del jashtë soletës @{q.X:0},{q.Y:0}");
                    foreach (var h in s.Holes.Select(h => h.Select(x => new P2(x.X, x.Y)).ToList()))
                        Assert.False(Geo.Inside(h, q) || near(h), $"{set.Role} {set.Layer} Ø{set.Dia} kalon në hapje @{q.X:0},{q.Y:0}");
                }
            }
    }
    /// <summary>Gjatësia e përgjithshme e mbuluar nga rrjeta në një vijë x = <paramref name="x"/>, mes y0 dhe y1 (shufrat përgjatë x që e kalojnë).</summary>
    static int Crossing(SlabFloorDesign fd, SlabLayer layer, double x, double y0, double y1) => fd.Sets.Where(s => s.Layer == layer && s.Role == SlabSet.Mesh && Math.Abs(s.W.X) > 0.9)
        .SelectMany(s => s.Bars).Count(b => Math.Min(b.S.X, b.E.X) < x && Math.Max(b.S.X, b.E.X) > x && b.S.Y > y0 && b.S.Y < y1);

    [Theory]
    [InlineData(1500, 2000, 4500, 4000)]
    [InlineData(1510, 2030, 4480, 3985)]
    [InlineData(2400, 1500, 3900, 4500)]
    [InlineData(2425, 1475, 3925, 4525)]
    [InlineData(2450, 1450, 3950, 4550)]
    public void Mesh_rows_never_run_through_an_opening(double x0, double y0, double x1, double y1)
    {
        var m = Room(6000, 6000).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150).Hole(x0, y0, x1, y0, x1, y1, x0, y1); var fd = m.Run(); Inside(fd, m.S);
        // majtas dhe djathtas hapjes rreshtat mbeten: hapi 20 cm → të paktën 1 rresht çdo 30 cm
        foreach (double x in new[] { x0 - 300, x1 + 300 }) Assert.True(Crossing(fd, SlabLayer.Bottom, x, y0 - 100, y1 + 100) >= (y1 - y0 + 200) / 300, $"x = {x:0}");
    }

    [Theory]
    [InlineData(200)]
    [InlineData(250)]
    public void An_opening_with_a_notch_keeps_the_bars_out(double step)
    {
        // hapje L: shkalla 2.6 × 3.6 m me një cep të mbushur; qelizat e fushës bien edhe mbi buzën e saj
        var m = Room(6000, 7000).Slab(200, 0, -150, -150, 6150, -150, 6150, 7150, -150, 7150); m.S.Holes.Add(new[] { (600, 1000), (2000, 1000), (2000, 1000 + step), (3200, 1000 + step), (3200, 4600), (600, 4600) }.Select(q => new P3(q.Item1, q.Item2, 3000)).ToList());
        Inside(m.Run(), m.S);
    }

    [Theory]
    [InlineData(450)]
    [InlineData(500)]
    [InlineData(550)]
    [InlineData(600)]
    [InlineData(650)]
    [InlineData(700)]
    public void A_row_on_the_face_of_an_edge_column_ends_at_the_slab_edge(double b)
    {
        // kolona te skaji del jashtë soletës; rreshti bie fiks mbi faqen e saj
        var m = new SlabCase().Beam(0, 0, 6000, 0).Beam(0, 6000, 6000, 6000).Beam(0, 0, 0, 6000).Beam(6000, 0, 6000, 6000).Col(0, 0, b).Col(6000, 0, b).Col(0, 6000, b).Col(6000, 6000, b).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150);
        // brenda kolonës shufra mund të dalë përtej soletës, mbi faqen e saj jo
        bool InColumn(P2 q) => new[] { 0, 6000 }.Any(x => Math.Abs(q.X - x) < b / 2 - 1) && new[] { 0, 6000 }.Any(y => Math.Abs(q.Y - y) < b / 2 - 1); Inside(m.Run(), m.S, InColumn);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(500)]
    [InlineData(700)]
    public void A_row_on_the_edge_of_the_next_beam_is_as_long_as_its_neighbours(double b)
    {
        // pas traut tërthor fillon një tra i gjerë me buzën fiks mbi një rresht: rreshti vazhdon te trau si të tjerët
        double top = b / 2; var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2 }) { m.Beam(i * 6000, 0, i * 6000, 6000, 700); foreach (int k in new[] { 0, 1 }) m.Col(i * 6000, k * 6000, 300); }
        m.Beam(0, 0, 6000, 0).Beam(0, 6000, 12000, 6000).Slab(200, 0, -150, -150, 12150, -150, 12150, 6150, -150, 6150).Beam(6000, 0, 12000, 0, 2 * top);
        var all = Rows(m); var t = all.Select(x => x.S.Y).Where(y => y > b / 2 + 20).Min(); m.P.Elements[^1].B = 2 * t; var bars = Rows(m);
        var end = bars.Where(x => x.S.Y > t - 2).Select(x => Math.Round(Math.Max(x.S.X, x.E.X))).Distinct().ToList(); Assert.Contains(bars, x => Math.Abs(x.S.Y - t) < 2); Assert.True(end.Count == 1, string.Join(" ", end));

        static List<SlabBar> Rows(SlabCase m) => m.Run().Sets.Where(s => s.Layer == SlabLayer.Bottom && s.Role == SlabSet.Mesh).SelectMany(s => s.Bars).Where(x => Math.Abs(x.S.Y - x.E.Y) < 1 && Math.Min(x.S.X, x.E.X) < 1000).ToList();
    }

    [Theory]
    [InlineData(21000)]
    [InlineData(24000)]
    public void An_extra_over_a_column_is_never_longer_than_a_stock_bar(double l)
    {
        var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2 }) foreach (int k in new[] { 0, 1, 2 }) m.Col(i * l, k * l, 800); m.Slab(700, 0, -400, -400, 2 * l + 400, -400, 2 * l + 400, 2 * l + 400, -400, 2 * l + 400);
        var extras = m.Run().Sets.Where(s => s.Role == SlabSet.Extra).SelectMany(s => s.Bars).ToList(); Assert.NotEmpty(extras); Assert.All(extras, b => Assert.True(b.Length <= 12000.5, $"L = {b.Length:0}"));
    }

    /// <summary>Kanal i vogël, i zhvendosur 1 cm nga 1 cm nëpër një hap të rrjetës: në një nga pozicionet buza e tij bie pikërisht mbi një rresht.</summary>
    static void Ducts(Func<double, SlabCase> make) { for (double d = 0; d < 200; d += 10) { var m = make(d); Inside(m.Run(), m.S); } }
    static SlabCase Duct(SlabCase m, double x, double y, double w, double h) => m.Hole(x, y, x + w, y, x + w, y + h, x, y + h);

    [Theory]
    [InlineData(300, 300)]
    [InlineData(800, 400)]
    [InlineData(400, 1200)]
    public void A_row_on_the_edge_of_a_duct_stops_at_it(double w, double h) => Ducts(d => Duct(Room(6000, 6000).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150), 2000 + d, 2500 + d, w, h));

    [Fact]
    public void A_row_between_the_edges_of_two_ducts_stops_at_both() => Ducts(d => Duct(Duct(Room(6000, 6000).Slab(200, 0, -150, -150, 6150, -150, 6150, 6150, -150, 6150), 1200, 2500 + d, 600, 400), 3600, 2100 + d, 600, 400));

    [Theory]
    [InlineData(300, 300)]
    [InlineData(900, 500)]
    public void A_row_of_a_flat_slab_on_the_edge_of_a_duct_stops_at_it(double w, double h) => Ducts(d =>
    {
        var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2 }) foreach (int k in new[] { 0, 1, 2 }) m.Col(i * 6000, k * 6000, 500);
        m.Slab(250, 0, -250, -250, 12250, -250, 12250, 12250, -250, 12250); return Duct(Duct(m, 2400 + d, 2600 + d, w, h), 8200, 2600 + d - h, w, h);
    });

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void Top_mesh_past_a_beam_stops_at_the_duct_behind_it(double gap) => Ducts(d => Duct(Room(12000, 6000).Beam(6000, 0, 6000, 6000).Col(6000, 0).Col(6000, 6000).Slab(200, 0, -150, -150, 12150, -150, 12150, 6150, -150, 6150), 6150 + gap, 2500 + d, 500, 700));

    [Theory]
    [InlineData(500)]
    [InlineData(600)]
    public void The_last_row_beside_a_column_keeps_its_end_when_the_stair_starts_behind_it(double b) => Ducts(d =>
    {
        // shkalla fill pas kolonës: rreshti që ndalet te kolona nuk merr formën e fqinjit që kalon përtej traut
        var m = Room(7000, 10000).Beam(0, 5000, 7000, 5000).Col(7000, 5000, b).Col(0, 5000, 300).Slab(180, 0, -150, -150, 7000 + b / 2, -150, 7000 + b / 2, 10150, -150, 10150); return m.Hole(6500 - d, 5000 + b / 2 + 50, 7000 - b / 2 + 200, 5000 + b / 2 + 50, 7000 - b / 2 + 200, 8000, 6500 - d, 8000);
    });

    [Fact]
    public void An_extra_closed_at_both_ends_is_never_longer_than_a_stock_bar()
    {
        // hapje nga të dyja anët e kolonës, në fund të shtesës: të dy skajet e saj prerë, L > 12 m
        const double l = 24000; var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2 }) foreach (int k in new[] { 0, 1, 2 }) m.Col(i * l, k * l, 800); m.Slab(700, 0, -400, -400, 2 * l + 400, -400, 2 * l + 400, 2 * l + 400, -400, 2 * l + 400);
        Duct(Duct(m, l - 6700, l - 600, 300, 1200), l + 6400, l - 600, 300, 1200); var fd = m.Run();
        Assert.All(fd.Sets.SelectMany(s => s.Bars), b => Assert.True(b.Length <= 12000.5, $"L = {b.Length:0} @{b.S.X:0},{b.S.Y:0}")); Inside(fd, m.S);
    }

    [Fact]
    public void Top_bars_over_a_support_stop_at_the_opening_with_a_leg()
    {
        // hapja 1.8 × 1.4 m fill pas traut të mesit: shtesa mbi tra nuk del në hapje
        var m = Room(12000, 6000).Beam(6000, 0, 6000, 6000).Col(6000, 0).Col(6000, 6000).Slab(200, 0, -150, -150, 12150, -150, 12150, 6150, -150, 6150).Hole(6600, 4200, 8400, 4200, 8400, 5600, 6600, 5600);
        var fd = m.Run(); Inside(fd, m.S);
        var cut = fd.Sets.Where(s => s.Layer == SlabLayer.Top && s.Role == SlabSet.Extra && Math.Abs(s.W.X) > 0.9).SelectMany(s => s.Bars).Where(b => b.S.Y > 4250 && b.S.Y < 5550 && Math.Min(b.S.X, b.E.X) < 6000 && Math.Max(b.S.X, b.E.X) > 6100).ToList();
        Assert.NotEmpty(cut); Assert.All(cut, b => Assert.True(Math.Max(b.S.X, b.E.X) <= 6600 - 20 && (b.S.X > b.E.X ? b.LegS : b.LegE) < 0, $"{b.S.X:0} → {b.E.X:0} këmbë {b.LegS:0}/{b.LegE:0}"));
    }

    /// <summary>Soletë pa trarë 3 × 2 fusha me ballkon të vizatuar veç në anën y = 0.</summary>
    static SlabCase Balcony(double reach)
    {
        var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2, 3 }) foreach (int k in new[] { 0, 1, 2 }) m.Col(i * 6000, k * 6000, 500);
        m.Slab(220, 0, -250, -250, 18250, -250, 18250, 12250, -250, 12250); return m.Slab(220, 0, -250, -250 - reach, 18250, -250 - reach, 18250, -250, -250, -250);
    }

    [Fact]
    public void A_balcony_beside_a_flat_slab_is_a_cantilever_from_the_column_line()
    {
        var fd = Balcony(1500).Run(); var (p, j) = At(fd, 9000, -1000, new P2(0, 1));
        // konsol 1.5 m + 0.25 m deri te aksi i kolonave, jo përtej gjithë soletës
        Assert.Equal(1750, p.Ln[j], 20.0); double m = Math.Max(p.MSup[j, 0], p.MSup[j, 1]), q = p.PEd * 1.75 * 1.75 / 2; Assert.InRange(m, 0.95 * q, 1.6 * q); // me ngarkesën e parapetit te maja
        // shufrat e sipërme hyjnë në soletë të paktën sa vetë konsoli, me ankorim
        double l = Into(fd, 9000); Assert.True(l >= 1750, $"hyrja {l:0} mm");
    }
    /// <summary>Sa hyjnë në soletën fqinje (përtej y = −250) shufrat e sipërme që vijnë nga ballkoni pranë x.</summary>
    static double Into(SlabFloorDesign fd, double x) => fd.Sets.Where(s => s.Layer == SlabLayer.Top && Math.Abs(s.W.Y) > 0.9).SelectMany(s => s.Bars).Where(b => Math.Abs(b.S.X - x) < 400 && Math.Min(b.S.Y, b.E.Y) < -1200)
        .Select(b => Math.Max(b.S.Y, b.E.Y) + 250).DefaultIfEmpty(0).Max();

    [Fact]
    public void The_mesh_of_a_flat_slab_laps_with_the_neighbouring_slab()
    {
        var m = Balcony(1500); var fd = m.Run(); double lap = m.R.Lap(8) * 0.9;
        foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top })
        {
            var bars = fd.Sets.Where(s => s.Layer == layer && s.Role == SlabSet.Mesh && Math.Abs(s.W.Y) > 0.9).SelectMany(s => s.Bars).Where(b => b.S.X > 8000 && b.S.X < 10000).ToList();
            double up = bars.Where(b => Math.Min(b.S.Y, b.E.Y) < -1200).Select(b => Math.Max(b.S.Y, b.E.Y)).Min(), down = bars.Where(b => Math.Min(b.S.Y, b.E.Y) >= -1200).GroupBy(b => Math.Round(b.S.X)).Select(g => g.Min(b => Math.Min(b.S.Y, b.E.Y))).Max();
            Assert.True(up - down >= lap, $"{layer}: mbivendosje {up - down:0} < {lap:0}");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    [InlineData(75)]
    public void Flat_slab_bars_stay_inside_the_slab_edges(double shift)
    {
        // skaji i soletës bie fiks te faqja e kolonave ose pak jashtë saj, me një hapje mes kolonave
        var m = new SlabCase(); foreach (int i in new[] { 0, 1, 2 }) foreach (int k in new[] { 0, 1, 2 }) m.Col(i * 6000, k * 6000, 500);
        double e = 250 + shift; m.Slab(220, 0, -e, -e, 12000 + e, -e, 12000 + e, 12000 + e, -e, 12000 + e).Hole(7000 + shift, 1500, 9500, 1500, 9500, 4000 - shift, 7000 + shift, 4000 - shift);
        var fd = m.Run(); Assert.True(fd.Flat); Inside(fd, m.S);
    }
}
