using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shtesat ndërmjet shufrave të rrjetës vihen vetëm kur betoni kalon mes tyre (EC2 8.2(2)).</summary>
public class SlabExtrasTests
{
    static readonly double[] Raft = { 12, 14, 16, 18, 20 }; static readonly int[] Thick = { 18, 20, 22, 25 };

    [Fact]
    public void Shtesat_zgjidhen_vetem_kur_nxene()
    {
        // një shtesë për hap mjafton: si më parë, Ø më i vogël
        Assert.Equal((16, 1), SlabExtras.Choose(900, 200, 20, Raft, Thick, 800, 25)); Assert.Equal((20, 1), SlabExtras.Choose(3000, 100, 20, Raft, Thick, 800, 25));
        // Ø20/10 me dy Ø16 për hap do të linte 13 mm: në vend të tyre një Ø22
        Assert.False(SlabExtras.Fits(2, 100, 20, 16, 25)); Assert.Equal((22, 1), SlabExtras.Choose(3500, 100, 20, Raft, Thick, 800, 25));
        // Ø20/15: dy Ø20 në të tretat lënë 30 mm; te çerekët do të mbetej 17.5 mm
        Assert.Equal((20, 2), SlabExtras.Choose(4100, 150, 20, Raft, Thick, 800, 25)); Assert.Equal(50, SlabExtras.At(2, 0, 150, 20, 20, 25), 3); Assert.Equal(100, SlabExtras.At(2, 1, 150, 20, 20, 25), 3); Assert.Equal(30, SlabExtras.Clear(2, 150, 20, 20), 3);
        // hapi i gjerë: të baraslarguara mes tyre
        Assert.Equal(50, SlabExtras.At(2, 0, 200, 16, 16, 25), 3); Assert.Equal(150, SlabExtras.At(2, 1, 200, 16, 16, 25), 3); Assert.Equal(100, SlabExtras.At(1, 0, 200, 16, 16, 25), 3);
        // asgjë nuk mjafton: ajo me më shumë hekur ndër ato që nxënë; te soleta 20 cm Ø deri h/10
        Assert.Equal((25, 1), SlabExtras.Choose(9000, 100, 20, Raft, Thick, 800, 25)); Assert.True(SlabExtras.Choose(9000, 100, 10, new double[] { 8, 10, 12, 14, 16 }, Thick, 200, 25).D <= 20);
    }

    [Fact]
    public void Ne_radier_dhe_soleta_asnje_shtese_pa_vend()
    {
        int seen = 0;
        foreach (var p in new[] { Demo.Raft(), Demo.SlabCases() })
        {
           
            foreach (var fd in SlabDesign.Run(p, Urim.Default)) foreach (var x in fd.Tight) { seen++; Assert.True(x.Free >= x.Lim - 0.5, $"{fd.Fl.Levels[0].Name} Ø{x.Set.Dia}/{x.Set.S:0} mes Ø{x.Mesh.D}/{x.Mesh.S:0}: {x.Free:0} < {x.Lim:0}"); }
        }
        Assert.True(seen > 5, $"{seen}");
    }

    [Fact]
    public void Dy_shtesa_per_hap_jane_nje_pozicion_dhe_ndjekin_rrjeten()
    {
        // radier i hollë: Ø20/15 nuk mjafton me një shtesë për hap
        var p = Demo.Raft(); foreach (var e in p.Elements.Where(e => e.Cat == Cat.Foundation)) e.B = 700;
        var fd = SlabDesign.Run(p, Urim.Default).Single(f => f.Raft); var two = fd.Tight.Where(x => Math.Abs(x.Set.S * 2 - x.Mesh.S) < 1).ToList(); Assert.NotEmpty(two);
        foreach (var x in two)
        {
            var mesh = fd.Sets.Where(m => m.Role == SlabSet.Mesh && m.Layer == x.Set.Layer && Math.Abs(m.W.Dot(x.Set.W)) > 0.999).SelectMany(m => m.Bars).Select(b => b.T).Distinct().ToList();
            foreach (var b in x.Set.Bars) Assert.True(mesh.Min(t => Math.Abs(t - b.T)) - (x.Mesh.D + x.Set.Dia) / 2 >= x.Lim - 1, $"Ø{x.Set.Dia}/{x.Set.S:0} te {b.T:0}");
        }
        if (two.Any(x => SlabExtras.Thirds(x.Mesh.S, x.Mesh.D, x.Set.Dia, 25))) Assert.Contains(fd.Notes, n => n.Contains("dy shufra mes çdo dy shufrave të rrjetës"));
    }

    [Fact]
    public void Aksi_nuk_kalon_permes_shkrimit_te_shufrave()
    {
        var p = Demo.Raft(); int seen = 0;
        foreach (var s in Pipeline.SlabSheets(p, Urim.Default, new(), 1, 1, SheetOptions.Auto, "K-TH"))
        {
            var texts = s.Content.Items.OfType<Text>().Where(t => t.S.Contains(" L=")).ToList(); seen += texts.Count;
            foreach (var l in s.Content.Items.OfType<Line>().Where(l => l.Layer == Layers.PlanGrid))
                foreach (var t in texts)
                {
                    var u = new P2(1, 0).Rot(t.Rot); var c = t.At + u * (t.Ha == HA.Left ? t.Width / 2 : t.Ha == HA.Right ? -t.Width / 2 : 0) + u.Perp * (t.Va == VA.Middle ? 0 : t.Va == VA.Bottom ? t.H / 2 : -t.H / 2);
                    for (int i = 0; i <= 40; i++) { var q = l.A + (l.B - l.A) * (i / 40.0) - c; Assert.False(Math.Abs(q.Dot(u)) < t.Width / 2 * 0.8 && Math.Abs(q.Dot(u.Perp)) < t.H * 0.25, $"{s.Code}: aksi te {t.S}"); }
                }
        }
        Assert.True(seen > 5, $"{seen}");
    }

    /// <summary>Nga shumë diametra mbeten ata që e rrisin më pak hekurin; më i madhi mbetet gjithmonë.</summary>
    [Fact]
    public void TheDiametersThatAddLeastSteelStay()
    {
        Assert.Equal(new[] { 12.0, 25 }, SlabExtras.Few(new[] { (12.0, 100.0), (14, 10), (25, 500) }, 2)); Assert.Equal(new[] { 14.0, 25 }, SlabExtras.Few(new[] { (12.0, 20.0), (14, 200), (25, 500) }, 2));
        Assert.Equal(new[] { 12.0, 14, 25 }, SlabExtras.Few(new[] { (12.0, 20.0), (14, 200), (25, 500) }, 3)); Assert.Equal(new[] { 25.0 }, SlabExtras.Few(new[] { (12.0, 20.0), (25, 500) }, 1)); Assert.Equal(new[] { 8.0 }, SlabExtras.Few(new[] { (8.0, 5.0) }, 2));
    }

    /// <summary>Radieri: shtesat bien në dy diametra, asnjë zonë nuk mbetet me më pak hekur se sa duhet dhe hekuri i shtresës rritet pak.</summary>
    [Theory]
    [InlineData(81)]
    [InlineData(97)]
    public void TheExtrasOfOneSheetHaveFewDiameters(int seed)
    {
        var p = RandomBuilding.Make(seed, new()).Live; Pipeline.Detail(p, Urim.Default, new List<string>());
        SlabFloorDesign Raft(int max) { var r = Urim.Default.For(p.Info).Copy(); r.ExtraDiaMax = max; return SlabDesign.Run(p, r, null, fl => fl.Lowest).Single(); }
        static int Kinds(SlabFloorDesign f) => f.Sets.Where(x => x.Role == SlabSet.Extra && x.Layer == SlabLayer.Bottom).Select(x => x.Dia).Distinct().Count(); static int Low(SlabFloorDesign f) => f.Needs.Count(x => x.Prov < x.Need - 0.5);
        var all = Raft(0); var few = Raft(2); Assert.True(Kinds(all) > 2); Assert.Equal(2, Kinds(few)); Assert.True(Low(few) <= Low(all)); Assert.InRange(few.Weight, all.Weight * 0.98, all.Weight * 1.05);
    }
}
