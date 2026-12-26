using System.Text.Json;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Pllaka mbi dy rrjeta aksesh (radieri, soleta pa trarë): zonat me këndin e vet, kufiri i propozuar dhe ai me dorë, mbivendosja te kufiri,
/// pak pozicione; dhe radieri që burimi e ka si soletë.
/// </summary>
public class SlabZoneTests
{
    const double Turn = -21.3;
    static SlabFloorDesign Raft(VkProject p, ManualFile? m = null)
    {
        p.Manual = m ?? new ManualFile(); Pipeline.Detail(p, Urim.Default, new List<string>(), p.Manual); var r = Urim.Default.For(p.Info); return SlabDesign.Floor(p, PlanSheet.Floors(p, r).First(f => f.Slabs.Any(s => s.Kind == SlabKind.Raft)), r);
    }
    static IEnumerable<SlabSet> Mesh(SlabFloorDesign d) => d.Sets.Where(s => s.Role == SlabSet.Mesh);
    static double Off(SlabSet s, double deg) => SlabZones.Turn(SlabHand.Deg(s.W), deg);
    static bool Near(IReadOnlyList<P2> l, P2 q, double d) => Enumerable.Range(1, l.Count - 1).Any(i => Geo.DistToSeg(q, l[i - 1], l[i]) < d);

    [Fact]
    public void Radieri_mbi_dy_rrjeta_ndahet_vete_dhe_shufrat_ndjekin_aksin_e_zones()
    {
        var d = Raft(Demo.Wing()); var cut = Assert.Single(d.Cuts); Assert.False(cut.Hand); Assert.Equal(2, d.Panels.Count);
        var a = d.Panels.Single(p => SlabZones.Turn(SlabHand.Deg(p.W[0]), 0) < 0.1); var b = d.Panels.Single(p => SlabZones.Turn(SlabHand.Deg(p.W[0]), Turn) < 0.1);
        foreach (var s in Mesh(d))
        {
            Assert.True(Off(s, 0) < 0.1 || Off(s, Turn) < 0.1); var own = Off(s, 0) < 0.1 ? a : b;
            // mesi i çdo shufre bie te zona e vet, ose pranë kufirit ku mbivendoset
            Assert.All(s.Bars, x => Assert.True(own.A.Near((x.S + x.E) / 2, 800) || Near(cut.Pts, (x.S + x.E) / 2, 3000)));
        }
        // çdo kolonë i takon zonës me këndin e saj
        foreach (var c in d.Fl.Cuts.Where(c => c.Column && Geo.Inside(d.Panels[0].P.S.Outer, c.C)))
        {
            var e = (c.Poly[1] - c.Poly[0]).Unit; double g = Math.Atan2(e.Y, e.X) * 180 / Math.PI; Assert.True((SlabZones.Turn(g, 0) < 1 ? a : b).A.Near(c.C, 700));
        }
    }

    [Fact]
    public void Te_kufiri_mbivendosja_eshte_e_plote_dhe_nuk_mbetet_vend_pa_hekur()
    {
        var p = Demo.Wing(); var d = Raft(p); var r = Urim.Default.For(p.Info); var cut = d.Cuts[0].Pts; var u = (cut[1] - cut[0]).Unit; int n = 0;
        // rreshti = copat në të njëjtën vijë. Shufrat që e presin kufirin më drejt (këtu Y e zonës 0°) kalojnë l0 matanë; të tjerat nisin te kufiri
        foreach (var row in Mesh(d).Where(s => Math.Abs(s.W.Cross(u)) > 0.999).SelectMany(s => s.Bars.Select(x => (s.Layer, s.Dia, s.W, X: x))).GroupBy(x => (x.Layer, x.Dia, T: Math.Round(x.X.S.Dot(x.W.Perp)))))
        {
            var w = row.First().W; var o = w.Perp * row.First().X.S.Dot(w.Perp); double a = row.Min(x => Math.Min(x.X.S.Dot(w), x.X.E.Dot(w))), b = row.Max(x => Math.Max(x.X.S.Dot(w), x.X.E.Dot(w)));
            if (!Geo.Intersect(o + w * a, o + w * b, cut[0], cut[1], out var at)) continue; double t = at.Dot(w), over = Math.Min(t - a, b - t);
            if (Geo.DistToPoly(d.Panels[0].P.S.Outer, o + w * (t - a < b - t ? a : b)) < 150) continue;   // betoni mbaron: aty shufra mbyllet me këmbë
            Assert.True(over >= r.Lap(row.Key.Dia) - 1, $"Ø{row.Key.Dia} te {at}: {over:0} mm matanë kufirit"); n++;
        }
        Assert.True(n > 100, $"{n} rreshta");
        // asnjë vend pa rrjetë: në çdo pikë kalojnë shufra të dy drejtimeve, poshtë dhe sipër
        var outer = d.Panels[0].P.S.Outer; var box = Geo.BoundsOf(outer); var bars = Mesh(d).SelectMany(s => s.Bars.Select(x => (s.Layer, s.W, s.S, X: x))).ToList();
        for (double x = box.MinX; x < box.MaxX; x += 900) for (double y = box.MinY; y < box.MaxY; y += 700)
        {
            var q = new P2(x, y); if (!Geo.Inside(outer, q) || Geo.DistToPoly(outer, q) < 700) continue;
            foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top })
            {
                var near = bars.Where(z => z.Layer == layer && Geo.DistToSeg(q, z.X.S, z.X.E) <= z.S / 2 + 101).Select(z => z.W).ToList(); Assert.True(near.Count > 0 && near.Any(w => Math.Abs(w.Cross(near[0])) > 0.9), $"{layer} te {q}: {near.Count} shufra");
            }
        }
    }

    [Fact]
    public void Kufiri_me_dore_zhvendoset_thyhet_dhe_kthehet()
    {
        var p = Demo.Wing(); Raft(p); var b = SlabBench.Open(p, Urim.Default, "F1")!; b.Plan(282, 196, out var m); double tol = 1.9 / m.K; double Tol() => tol;
        Assert.True(b.CanZone); Assert.Equal(2, b.Zones.Count); var c0 = b.CutsHere[0].Pts; var mid = (c0[0] + c0[1]) / 2;
        Assert.True(b.Click(mid, Tol())); Assert.Equal(0, b.Cut); Assert.Equal("3", b.CutOff!.Value.Axis);
        // paralel, në 10 cm nga aksi
        Assert.True(b.StartDrag(mid, Tol(), SlabBench.Arm(m))); b.Drag(mid + new P2(0, -1530), Tol(), false); Assert.True(b.EndDrag()); Assert.True(b.HandZones); Assert.True(b.CutsHere[0].Hand);
        Assert.Equal(0, b.CutOff!.Value.D % 100, 3); Assert.InRange(b.CutsHere[0].Pts[0].Y, c0[0].Y - 1700, c0[0].Y - 1400);
        // një kthesë te mesi
        var c1 = b.CutsHere[0].Pts; mid = (c1[0] + c1[1]) / 2; Assert.True(b.StartDrag(mid, Tol(), SlabBench.Arm(m))); b.Drag(mid + new P2(0, 2000), Tol(), true); Assert.True(b.EndDrag()); Assert.Equal(3, b.CutsHere[0].Pts.Count);
        Assert.Contains("kufiri i zonave", b.HandText); b.Undo(); Assert.Equal(2, b.CutsHere[0].Pts.Count);
        // ruajtja: te vk_manual.json dhe mbrapsht
        var es = RebarEditor.Open(p, Urim.Default, "soletë:F1", bench: true)!; es.SetSlabs(b.Result()); es.ApplyTo(p, new List<string>());
        var file = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(p.Manual, VkJson.Options), VkJson.Options)!; var d = Raft(p, file); Assert.True(d.Cuts[0].Hand); Assert.Equal(c1[0].Y, d.Cuts[0].Pts[0].Y, 0);
        b = SlabBench.Open(p, Urim.Default, "F1")!; Assert.True(b.HandZones); Assert.True(b.ResetZones()); Assert.False(b.HandZones); Assert.Equal(c0[0].Y, b.CutsHere[0].Pts[0].Y, 0);
    }

    [Fact]
    public void Nje_kend_i_vetem_per_gjithe_pllaken()
    {
        var p = Demo.Wing(); Raft(p); var b = SlabBench.Open(p, Urim.Default, "F1")!; Assert.True(b.SetOneAngle(true)); Assert.True(b.OneAngle); Assert.Empty(b.CutsHere); Assert.Single(b.Zones);
        var w = b.Fd.Panels.Single(q => q.P.S == b.S).W; Assert.All(Mesh(b.Fd), s => Assert.True(Math.Abs(s.W.Dot(w[0])) > 0.9999 || Math.Abs(s.W.Dot(w[1])) > 0.9999));
        Assert.True(b.SetAngle(10)); Assert.Equal(10, b.Angle, 1); Assert.All(Mesh(b.Fd), s => Assert.True(Off(s, 10) < 0.01)); Assert.True(b.SetOneAngle(false)); Assert.Equal(2, b.Zones.Count);
    }

    [Fact]
    public void Hapesira_eshte_largesia_e_vertete_kolone_kolone()
    {
        // krahët me kënd: një kënd i vetëm nuk e zvogëlon hapësirën (projeksionet e dy rrjetave do të binin më dendur se kolonat)
        var p = Demo.Wing(); Raft(p); var b = SlabBench.Open(p, Urim.Default, "F1")!; b.SetOneAngle(true); var one = Assert.Single(b.Fd.Panels, x => x.P.S.Kind == SlabKind.Raft);
        Assert.InRange(one.Ln[0], 6800, 9500); Assert.InRange(one.Ln[1], 6800, 9500);
        // rrjeta rrethore R 8/14/20 m çdo 15°: 6 m sipas rrezes, jo korda 9.7 m mbi zbrazëtirën e mesit
        var org = Demo.PlansOrganic(); Pipeline.Detail(org, Urim.Default, new List<string>()); var raft = SlabDesign.Run(org, Urim.Default.For(org.Info))[0].Panels[0];
        Assert.All(raft.Ln, l => Assert.InRange(l, 5900, 6100));
        // rrjeta e rregullt mbetet ajo e akseve
        var reg = Demo.Raft(); Pipeline.Detail(reg, Urim.Default, new List<string>()); var q = SlabDesign.Run(reg, Urim.Default.For(reg.Info))[0].Panels[0]; Assert.Equal(7000, q.Ln.Max(), 1); Assert.Equal(6500, q.Ln.Min(), 1);
    }

    [Fact]
    public void Rrjeta_dhe_kendi_i_nje_zone_nuk_e_prekin_tjetren()
    {
        var p = Demo.Wing(); Raft(p); var b = SlabBench.Open(p, Urim.Default, "F1")!; int k = b.Zones.First(z => Math.Abs(z.Ang) < 0.1).Panel, o = b.Zones.First(z => z.Panel != k).Panel; var was = b.Fd.Panels[o].Bot.ToArray();
        b.PickPanel(k); Assert.False(b.Whole); Assert.True(b.SetMesh(false, true, dia: 16, step: 100)); Assert.True(b.SetAngle(5)); Assert.Equal(was, b.Fd.Panels[o].Bot.ToArray()); Assert.Equal(5, SlabHand.Deg(b.Fd.Panels[k].W[0]), 1); Assert.Equal(Turn, SlabHand.Deg(b.Fd.Panels[o].W[0]), 1);
        Assert.Contains("te 1 zonë", b.HandText);
    }

    [Fact]
    public void Mjeti_Kufi_zonash_e_ndan_pllaken_me_dy_klikime()
    {
        var p = Demo.Raft(1); Raft(p); var b = SlabBench.Open(p, Urim.Default, "F1")!; Assert.Empty(b.CutsHere); b.Tool = SlabTool.Zone; b.Plan(282, 196, out var m); double tol = 1.9 / m.K;
        Assert.True(b.Click(new P2(10500, -1000), tol)); Assert.Contains("skaji tjetër", b.Prompt); b.Move(new P2(10620, 20500), tol); Assert.True(b.Click(new P2(10620, 20500), tol));
        var c = Assert.Single(b.CutsHere); Assert.True(c.Hand); Assert.Equal(2, b.Zones.Count); Assert.Equal(SlabTool.Select, b.Tool); Assert.Equal(0, b.Cut); Assert.Equal(c.Pts[0].X, c.Pts[1].X, 0); Assert.InRange(Math.Max(c.Pts[0].Y, c.Pts[1].Y), 20499, 20501);
        Assert.True(b.DeletePicked()); Assert.Single(b.Zones); b.Undo(); Assert.Equal(2, b.Zones.Count);
        // te soletat me trarë çdo fushë ka drejtimin e vet: kufiri nuk ka kuptim
        var q = Demo.Plans(); Raft(q); var s = SlabBench.Open(q, Urim.Default, q.Elements.First(e => e.Cat == Cat.Slab && SlabBench.Can(q, e.Id)).Id)!; Assert.False(s.CanZone);
    }

    [Fact]
    public void Pllaka_me_nje_rrjete_nuk_ndahet()
    {
        Assert.Empty(Raft(Demo.Raft(1)).Cuts); var p = Demo.SlabCases(); p.Manual = new ManualFile(); Pipeline.Detail(p, Urim.Default, new List<string>(), p.Manual); Assert.All(SlabDesign.Run(p, Urim.Default.For(p.Info)), d => Assert.Empty(d.Cuts));
    }

    [Fact]
    public void Fleta_e_radierit_tregon_kufirin_dhe_kendin()
    {
        var p = Demo.Wing(); Raft(p); var r = Urim.Default.For(p.Info); var sheets = Pipeline.SlabSheets(p, r, new List<string>(), 1, 1, null).Where(s => s.Notes.Any(n => n.Contains("kufiri i zonave"))).ToList(); Assert.NotEmpty(sheets);
        foreach (var s in sheets) { var it = s.Build(p.Info).Items; Assert.Contains(it.OfType<PLine>(), l => l.Layer == Layers.PlanLineDash); Assert.Contains(it.OfType<Text>(), t => t.S == "zona e rrjetës -21.3°"); Assert.Contains(it.OfType<Text>(), t => t.S == "zona e rrjetës 0.0°"); }
    }

    [Fact]
    public void Radieri_i_modeluar_si_solete_njihet_si_themel()
    {
        VkProject As(Action<Element> f, bool below = false)
        {
            var p = Demo.Raft(2); var e = p.Elements.First(x => x.Id == "F1"); e.Cat = Cat.Slab; e.Mark = ""; f(e); if (below) foreach (var x in new[] { 0.0, 7000 }) p.Elements.Add(new Element { Id = $"P{x}", Cat = Cat.Column, B = 500, H = 500, P1 = new P3(x, 0, -4500), P2 = new P3(x, 0, -2500) }); return p;
        }
        // nga emri
        var a = As(e => { e.Type = "S50_themel"; e.B = 300; }); Assert.Single(Footings.Recognise(a)); Assert.Equal(Cat.Foundation, a.Elements.First(x => x.Id == "F1").Cat);
        // nga trashësia dhe kolonat që nisin mbi të
        Assert.Single(Footings.Recognise(As(e => { e.Type = "Generic 100"; }))); Assert.Empty(Footings.Recognise(As(e => { e.Type = "Generic 25"; e.B = 250; })));
        // me kolona nga poshtë është soletë kati (transferuese)
        Assert.Empty(Footings.Recognise(As(e => { e.Type = "Generic 100"; }, below: true)));
    }

    [Fact]
    public void Pa_forca_nga_MIDAS_shpimi_i_radierit_kontrollohet_me_N_paraprake()
    {
        var p = Demo.Raft(6); foreach (var e in p.Elements.Where(e => e.Cat == Cat.Column)) e.Req = null; var d = Raft(p); Assert.NotEmpty(d.Punch); Assert.All(d.Punch, z => Assert.True(z.VEd > 0)); Assert.Contains(d.Warnings, w => w.Contains("N paraprake"));
        Assert.All(d.Panels, x => Assert.True(x.Soil <= x.PEd)); var q = Raft(Demo.Raft(6)); Assert.DoesNotContain(q.Warnings, w => w.Contains("N paraprake"));
    }
}
