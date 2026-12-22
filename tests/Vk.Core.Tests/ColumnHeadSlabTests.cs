using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Kapitelet dhe pllakat e trashësimit te soleta pa trarë (demo SlabCases, PERDHE): gjeometria në plan (KPn), shpimi
/// EC2 6.4.2(8)–(12) brenda dhe jashtë kokës, shtesat sipër me d + hD, rrjeta e pllakës me këmbë lart dhe fletët
/// (vijat e fshehura në K-SP, tabela e shpimit me seksionin, detaji 1:25).
/// </summary>
public class ColumnHeadSlabTests
{
    static readonly Urim R = Urim.Default;
    static readonly Lazy<VkProject> P = new(() => Demo.SlabCases());
    static readonly Lazy<List<SlabFloorDesign>> D = new(() => SlabDesign.Run(P.Value, R));
    static readonly Lazy<List<Sheet>> Slabs = new(() => Pipeline.SlabSheets(P.Value, R, new List<string>()));

    static SlabFloorDesign Perdhe => D.Value.Single(f => f.Fl.Levels[0].Name == "PERDHE");
    static string All(Sheet s) => string.Join("\n", s.Content.Items.OfType<Text>().Select(t => t.S));

    [Fact]
    public void Heads_are_read_from_the_columns_below_the_slab_and_typed()
    {
        var fl = Perdhe.Fl;
        var heads = fl.Cuts.Where(c => c.Head is not null).Select(c => c.Head!).ToList();
        Assert.Equal(5, heads.Count);
        Assert.Equal(new[] { "KP1", "KP2", "KP3", "KP4" }, heads.Select(h => h.Tag).Distinct().OrderBy(t => t));
        // KP1: dy pllaka të njëjta 240x240, +15
        var kp1 = heads.Where(h => h.Tag == "KP1").ToList();
        Assert.Equal(2, kp1.Count);
        Assert.All(kp1, h => { var b = Geo.BoundsOf(h.DropPoly!); Assert.Equal(2400, b.W, 0); Assert.Equal(2400, b.H, 0); Assert.Equal(150, h.DropT); Assert.Null(h.CapPoly); });
        // KP3: kapitel konik Ø150
        var kp3 = heads.Single(h => h.Tag == "KP3");
        Assert.True(kp3.Cap.Round);
        Assert.InRange(Geo.BoundsOf(kp3.CapPoly!).W, 1490, 1501);
        // KP4: kapitel + pllakë
        var kp4 = heads.Single(h => h.Tag == "KP4");
        Assert.NotNull(kp4.CapPoly); Assert.NotNull(kp4.DropPoly);
        // katet e tjera nuk kanë koka
        Assert.All(D.Value.Where(f => f != Perdhe), f => Assert.DoesNotContain(f.Fl.Cuts, c => c.Head is not null));
    }

    [Fact]
    public void Punching_with_heads_follows_ec2_6_4_2_inside_and_outside()
    {
        var fd = Perdhe;
        double dTop = fd.Punch.Where(z => z.Sect == "").Min(z => z.D);
        foreach (var c in fd.Fl.Cuts.Where(c => c.Head is not null))
        {
            var h = c.Head!;
            var zs = fd.Punch.Where(z => z.Col == c).ToList();
            if (h.DropPoly is not null)
            {
                // lH = (240 − c)/2 ≥ 2·hD → dy kontrolle
                Assert.Equal(2, zs.Count);
                var outer = zs.Single(z => z.Sect == "jashtë pllakës");
                var inner = zs.Single(z => z.Sect == "brenda pllakës");
                Assert.Equal(dTop, outer.D, 0);
                Assert.Equal(dTop + h.DropT, inner.D, 0);
                // (6.36)–(6.37): rcont = 2d + min(0.56√(l1·l2), 0.69·l1)
                double l1 = 2400, rc = 2 * outer.D + Math.Min(0.56 * Math.Sqrt(l1 * l1), 0.69 * l1);
                Assert.Equal(2 * Math.PI * rc, outer.U1, 0);
                Assert.True(inner.U1 < outer.U1);
            }
            else
            {
                var z = Assert.Single(zs);
                Assert.Equal("jashtë kapitelit", z.Sect);
                Assert.Equal(dTop, z.D, 0);
                // kapiteli i rrumbullakët (6.35): u1 = 2π(2d + lH + c/2)
                if (h.Cap.Round) Assert.InRange(z.U1, Math.PI * (1500 + 4 * z.D) * 0.99, Math.PI * (1500 + 4 * z.D) + 1);
            }
            // vRd,max te faqja e kolonës me lartësinë e plotë (d + hD + hH)
            Assert.All(zs, z => Assert.Equal(dTop + h.DropT + h.CapDepth, z.D0, 0));
            Assert.All(zs, z => { Assert.False(z.Fail); Assert.False(z.Need, $"{c.Mark} {z.Sect}: kokat nuk duhet të kërkojnë kunja"); });
        }
        // kolona pa kokë pranë hapjes (3/B) ka ende kunja
        Assert.Contains(fd.Punch, z => z.Sect == "" && z.Type == "e brendshme" && z.Need);
    }

    [Fact]
    public void Drop_panels_get_a_bottom_mesh_with_legs_up_and_lighter_top_extras()
    {
        var fd = Perdhe;
        var pd = fd.Panels[0];
        var drops = fd.Fl.Cuts.Where(c => c.Head?.DropPoly is not null).ToList();
        var sets = fd.Sets.Where(s => s.Role == SlabSet.Drop).ToList();
        Assert.Equal(drops.Count * 2, sets.Count);
        foreach (var s in sets)
        {
            Assert.Equal(SlabLayer.Bottom, s.Layer);
            Assert.True(s.Dia >= 10);
            foreach (var b in s.Bars)
            {
                Assert.True(b.LegS > 0 && b.LegE > 0, "këmbë lart te të dy skajet");
                Assert.Equal(0, b.Length % 50);
                Assert.Contains(drops, c => Geo.Inside(c.Head!.DropPoly!, (b.S + b.E) / 2) && Geo.DistToPoly(c.Head!.DropPoly!, b.S) >= 15);
            }
        }
        // shtesat sipër mbi kolonën me pllakë janë më të lehta se mbi kolonën e brendshme pa kokë (3/B)
        double AsOver(PlanSheet.CutEl c, P2 w) => fd.Sets.Where(s => s.Role == SlabSet.Extra && Math.Abs(s.W.Dot(w)) > 0.95)
            .SelectMany(s => s.Bars.Select(b => (s, b))).Where(x => Math.Abs(x.b.T - c.C.Dot(w.Perp)) <= 300
                && (x.b.S.Dot(w) - c.C.Dot(w)) * (x.b.E.Dot(w) - c.C.Dot(w)) < 0).Sum(x => Urim.Area(x.s.Dia));
        var plain = fd.Fl.Cuts.Single(c => c.Column && Math.Abs(c.C.X - 12000) < 1 && Math.Abs(c.C.Y - 6000) < 1);
        foreach (var c in drops) Assert.True(AsOver(c, pd.W[0]) < AsOver(plain, pd.W[0]));
    }

    [Fact]
    public void Sheets_show_the_heads_the_section_column_and_the_detail()
    {
        var plans = Pipeline.PlanSheets(P.Value, R, new List<string>());
        var sp = plans.Single(s => s.Title.Contains("PERDHE"));
        var t = All(sp);
        foreach (var tag in new[] { "KP1", "KP2", "KP3", "KP4" }) Assert.Contains(tag, t);
        Assert.Contains("Kapitel / pllakë trashësimi nën soletë", t);
        Assert.Contains(sp.Notes, n => n.Contains("KP1 – pllakë trashësimi 240x240"));

        var sh = Slabs.Value;
        Assert.All(sh, s => Assert.Equal(Formats.A2H.Name, s.Format.Name));
        var top = sh.Single(s => s.Title.Contains("PERDHE") && s.Title.Contains("SIPËRME") && s.Title.Contains("DREJTIMI X"));
        var tt = All(top);
        Assert.Contains("Kontrolli", tt);
        Assert.Contains("brenda pllakës", tt);
        Assert.Contains("jashtë kapitelit", tt);
        var bot = sh.Single(s => s.Title.Contains("PERDHE") && s.Title.Contains("POSHTME") && s.Title.Contains("DREJTIMI X"));
        var bt = All(bot);
        Assert.Contains("DETAJ – PLLAKA E TRASHËSIMIT ME KAPITEL", bt);
        Assert.Contains("DETAJ – KAPITELI", bt);
        Assert.Contains("Rrjeta e poshtme e pllakës së trashësimit", bt);
        Assert.Contains(bot.Content.Items.OfType<Dim>(), d => d.Value == "240");
        // tekstet e detajit nuk mbivendosen
        var boxes = bot.Content.Items.OfType<Text>().Where(x => x.Layer == Layers.Text && (x.S.StartsWith("rrjeta") || x.S.StartsWith("shtesë") || x.S.StartsWith("pllaka") || x.S.StartsWith("kapiteli")))
            .Select(x => { var b = Box.Empty; x.Extend(ref b); return b; }).ToList();
        Assert.True(boxes.Count >= 6);
        for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++) Assert.False(boxes[i].Overlaps(boxes[j]));
    }
}
