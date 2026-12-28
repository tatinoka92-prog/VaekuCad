using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Muret me tipin "bazament" që ngjiten deri lart: diafragma, jo mure bazamenti. Dheu shtyn vetëm murin që ka tokë në njërën anë, dhe
/// vetëm katet e tij nën tokë.
/// </summary>
public class WallSoilTests
{
    static VkProject Make(params (string Id, P2 A, P2 B, int From, int To)[] walls)
    {
        var p = TwinCores.Build(3);
        foreach (var (id, a, b, from, to) in walls)
            for (int f = from; f < to; f++)
            {
                double z0 = p.Levels[f].Elev, z1 = p.Levels[f + 1].Elev;
                p.Elements.Add(new Element { Id = $"{id}{f}", Cat = Cat.Wall, Type = "MUR BAZAMENTI 25", B = 250, H = z1 - z0, P1 = new P3(a.X, a.Y, z0), P2 = new P3(b.X, b.Y, z0) });
            }
        return p;
    }
    static readonly (string, P2, P2, int, int) Edge = ("E", new P2(400, 0), new P2(5250, 0), 0, 3), Mid = ("I", new P2(36100, 12550), new P2(36100, 18100), 0, 3), Low = ("L", new P2(0, 400), new P2(0, 4950), 0, 1);

    [Fact]
    public void A_wall_that_rises_above_ground_is_a_shear_wall_even_when_its_type_says_basement()
    {
        var p = Make(Edge, Mid, Low); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var st = Walls.Build(p, r, pools: false).Stacks; WallStack Of(string id) => st.Single(s => s.Storeys.Any(x => x.Els.Any(e => e.Id == id)));
        WallStack edge = Of("E0"), mid = Of("I0"), low = Of("L0");
        Assert.Equal(WallKind.Seismic, edge.Kind); Assert.Equal(WallKind.Seismic, mid.Kind); Assert.Equal(WallKind.Basement, low.Kind);
        Assert.Equal(3, edge.Storeys.Count); Assert.Equal(0, edge.EarthSide);
        // dheu: në faqen e jashtme të murit në buzë, asgjë te muri mes kolonave
        Assert.NotEqual(0, edge.Soil); Assert.Equal(0, mid.Soil); Assert.Equal(low.EarthSide, low.Soil);
        Assert.True(edge.N.Y * edge.Soil < 0);
        // fleta tip ka vetëm murin e vërtetë të bazamentit
        var sheets = Pipeline.WallSheets(p, r, new List<string>()); var tip = Assert.Single(sheets, s => s.Owners.Contains(Edit.Components.Basement));
        var e = tip.Content.Extents; var a = tip.Format.Area; Assert.True(e.MinY >= a.MinY - 0.5 && e.MaxY <= a.MaxY + 0.5 && e.MinX >= a.MinX - 0.5 && e.MaxX <= a.MaxX + 0.5);
        var tx = tip.Content.Items.OfType<Text>().Select(t => t.S).ToList(); Assert.Contains(tx, t => t.Contains(low.Mark)); Assert.DoesNotContain(tx, t => t == edge.Mark || t == mid.Mark);
    }

    [Fact]
    public void The_storeys_under_ground_of_a_shear_wall_carry_the_earth()
    {
        var p = Make(Edge, Mid); var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>());
        var res = Walls.Build(p, r); var edge = res.Stacks.Single(s => s.Storeys[0].Els.Any(e => e.Id == "E0")); var mid = res.Stacks.Single(s => s.Storeys[0].Els.Any(e => e.Id == "I0"));
        var pl = WallDetailer.Plan(p, res, edge, r); Assert.Empty(WallDetailer.Plan(p, res, mid, r).Soil);
        var (st, m) = Assert.Single(pl.Soil); Assert.Same(edge.Storeys[0], st); Assert.NotNull(pl.Basement);
        // rrjeta e katit nën tokë mban momentin e dheut dhe s'është më e dobët se ajo lart; mbulesa e trashë vetëm atje, në anën e dheut
        double prov = Urim.Area(m.Dv) * 1000 / m.Sv; Assert.True(prov >= WallDesign.SoilNeed(pl.Basement!.PartAt(st.Z0)!, m.Dv, m.Sv, pl.CoverIn, pl.CoverOut, pl.Dl, r) - 1);
        Assert.True(prov >= Urim.Area(pl.DvIn) * 1000 / pl.Sv - 1); Assert.Equal(m.Dv, pl.BodyDia(st, edge.Soil)); Assert.Equal(pl.DvIn, pl.BodyDia(edge.Storeys[1], 1));
        Assert.Equal(pl.CoverOut, pl.Cover(st, edge.Soil)); Assert.Equal(pl.CoverIn, pl.Cover(st, -edge.Soil)); Assert.Equal(pl.CoverIn, pl.Cover(edge.Storeys[1], edge.Soil));
        // kontrolli i murit: dy rreshta për dheun te kati nën tokë, asnjë lart dhe asnjë te muri i brendshëm
        var ck = Pipeline.Check(p, r, new List<string>()); int Soil(string id) => ck.Where(c => c.Ids.Contains(id)).SelectMany(c => c.Lines).Count(l => l.Name.StartsWith("Shtytja e dheut"));
        Assert.Equal(2, Soil("E0")); Assert.Equal(0, Soil("E1")); Assert.Equal(0, Soil("I0"));
        Assert.All(ck.Where(c => c.Ids.Contains("E0")).SelectMany(c => c.Lines).Where(l => l.Name.StartsWith("Shtytja e dheut")), l => Assert.True(l.Ok, l.Name));
        var note = Pipeline.WallSheets(p, r, new List<string>()).SelectMany(s => s.Notes).Where(n => n.StartsWith("Katet nën tokë mbajnë")).Distinct().ToList(); Assert.Single(note); Assert.Contains($"Ø{m.Dv}/", note[0]);
    }

    [Fact]
    public void Only_the_outer_walls_get_earth_pressure_in_the_model()
    {
        double Sum(VkProject p) { var r = Urim.Default.For(p.Info); Pipeline.Detail(p, r, new List<string>()); return StructModel.Of(p, r).NodeLoads.Where(x => x.Key.Case == "EP").Sum(x => x.Value.Len); }
        double none = Sum(Make()), mid = Sum(Make(Mid)), edge = Sum(Make(Edge));
        Assert.Equal(none, mid, 1); Assert.True(edge > none + 50, $"{none} → {edge}");
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Every_rib_bar_has_its_number_from_the_table(bool wing)
    {
        var p = wing ? Sources.Demo.Wing() : TwinCores.Build(2, joists: true); var r = Urim.Default.For(p.Info);
        foreach (var jf in JoistDesign.Run(p, r))
        {
            var used = new HashSet<int>();
            foreach (var pn in jf.Panels) foreach (var dr in pn.Dirs) foreach (var b in JoistDesign.RibBarsNumbered(r, jf, pn, dr))
            {
                Assert.True(b.Nr > 0, $"paneli {pn.Index}: {b.Name}"); used.Add(b.Nr); var bar = jf.Bars.Single(x => x.Nr == b.Nr); Assert.Equal(bar.Dia, b.Dia);
                double len = 0; for (int i = 1; i < b.Path.Count; i++) len += (b.Path[i] - b.Path[i - 1]).Len; if (len <= r.MaxBarLength) Assert.Equal(bar.Length, Math.Ceiling(len / 50 - 0.001) * 50, 0);
            }
            // çdo pozicion i brinjëve (2, 3, 4) në tabelë është edhe në vizatim
            Assert.All(jf.Bars.Where(b => b.Name.StartsWith("Poz. 2") || b.Name.StartsWith("Poz. 4 sipër mbi")), b => Assert.Contains(b.Nr, used));
        }
    }
}
