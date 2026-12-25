using System.Text.Json;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Akset e planit: zgjaten dhe shkurtohen vetëm në drejtimin e vet, me dy tregues, një ose asnjë; struktura nuk ndryshon.</summary>
public class AxisEndsTests
{
    static readonly VkProject P = Demo.Plans(), O = Demo.PlansOrganic(), W = Demo.Wing();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<VkProject, (List<PlanSheet.Floor> F, Urim R)> Fl = new();
    static VkProject Of(string demo) => demo switch { "plane" => P, "organike" => O, _ => W };
    static Vk.Core.Drawing.Drawing View(VkProject p, PlanNotes? n, int fl = 1) { var (f, r) = Fl.GetOrAdd(p, x => { var u = Urim.Default.For(x.Info); return (PlanSheet.Floors(x, u), u); }); return PlanSheet.View(p, f[fl], 100, r, null, out _, notes: n); }
    /// <summary>Nga një aks për çdo lloj: vertikal, horizontal, i pjerrët, hark.</summary>
    static List<AxisMark> Kinds(Vk.Core.Drawing.Drawing d) => d.Axes.GroupBy(m => m.C is not null ? "hark" : (m.B - m.A).Unit is var u && Math.Abs(u.X) < 0.01 ? "v" : Math.Abs(u.Y) < 0.01 ? "h" : "p").Select(g => g.Last()).ToList();
    static int Boxes(Vk.Core.Drawing.Drawing d, string name) => d.Items.OfType<Text>().Count(t => t.S == name && t.Note is null);

    [Theory]
    [InlineData("plane")]
    [InlineData("organike")]
    [InlineData("krah")]
    public void Skaji_zgjatet_dhe_shkurtohet_vetëm_përgjatë_aksit(string demo)
    {
        var p = Of(demo); var a = View(p, null); Assert.NotEmpty(a.Axes);
        foreach (var m in Kinds(a))
            foreach (bool b in new[] { false, true })
                foreach (double mm in new[] { 1500.0, -1200 })
                {
                    var n = new PlanNotes(); n.PullAxes(new[] { (m, b) }, mm / 100); var d = View(p, n); var q = d.Axes.Single(x => x.Key == m.Key);
                    Assert.InRange((q.End(!b) - m.End(!b)).Len, 0, 1e-6);                                     // skaji tjetër nuk lëviz
                    if (m.C is { } c) { Assert.InRange(Math.Abs((q.End(b) - c).Len - (m.End(b) - c).Len), 0, 1e-6); Assert.InRange((q.End(b) - m.End(b)).Dot(m.Out(b) * Math.Sign(mm)), 1, 15.1); }
                    else Assert.InRange((q.End(b) - (m.End(b) + m.Out(b) * (mm / 100))).Len, 0, 1e-6);
                    Assert.Equal(mm, q.Ext(b), 3);
                    // hija gjatë zvarritjes = ajo që vizatohet
                    var g = m.Pull(b, mm / 100); Assert.InRange((g.End(b) - q.End(b)).Len, 0, 1e-6); if (q.Head(b)) Assert.InRange((g.Bubble(b) - q.Bubble(b)).Len, 0, 1e-6);
                    n.PullAxes(new[] { (q, b) }, -mm / 100); Assert.True(n.Empty);
                }
    }

    [Theory]
    [InlineData("plane")]
    [InlineData("organike")]
    [InlineData("krah")]
    public void Dy_tregues_një_ose_asnjë(string demo)
    {
        var p = Of(demo); var a = View(p, null);
        foreach (var m in Kinds(a))
        {
            foreach (var (ha, hb) in new[] { (true, true), (true, false), (false, true), (false, false) })
            {
                var n = new PlanNotes(); n.EditAxis(m.Key, e => { e.HeadA = ha; e.HeadB = hb; }); var d = View(p, n); var q = d.Axes.Single(x => x.Key == m.Key);
                Assert.Equal((ha, hb), (q.HeadA, q.HeadB)); Assert.Equal((ha ? 1 : 0) + (hb ? 1 : 0), Boxes(d, m.Name) - (Boxes(a, m.Name) - (m.HeadA ? 1 : 0) - (m.HeadB ? 1 : 0)));
                Assert.InRange((q.A - m.A).Len + (q.B - m.B).Len, 0, 1e-9);
            }
        }
    }

    [Fact]
    public void Aksi_i_shkurtuar_nuk_zhduket()
    {
        var p = P; var m = View(p, null).Axes[0]; var n = new PlanNotes(); n.EditAxis(m.Key, e => { e.A = -1e6; e.B = -1e6; }); var q = View(p, n).Axes.Single(x => x.Key == m.Key);
        Assert.InRange((q.B - q.A).Len, 9.9, 10.1); Assert.InRange((q.B - q.A).Unit.Dot((m.B - m.A).Unit), 0.999, 1.001);
    }

    [Fact]
    public void Barazimi_me_akset_paralele_dhe_ngjitja()
    {
        var p = W; var a = View(p, null); var m = a.Axes.First(x => a.Axes.Count(o => o.Parallel(x)) > 2); var n = new PlanNotes(); n.PullAxes(new[] { (m, true) }, 13); n.EditAxis(m.Key, e => { e.HeadA = false; e.HeadB = true; });
        var d = View(p, n); var f = d.Axes.Single(x => x.Key == m.Key); int k = n.LevelAxes(f, d.Axes); Assert.Equal(d.Axes.Count(o => o.Parallel(f)) - 1, k);
        var g = View(p, n); var u = f.Out(true);
        foreach (var o in g.Axes.Where(o => o.Parallel(f))) { bool same = o.Out(true).Dot(u) > 0; Assert.InRange(Math.Abs((o.End(same) - f.B).Dot(u)), 0, 0.011); Assert.InRange(Math.Abs((o.End(!same) - f.A).Dot(u)), 0, 0.011); Assert.Equal(f.Head(true), o.Head(same)); Assert.False(o.Head(!same)); }
        // zvarritja ngjitet te skaji i aksit paralel pranë, ndryshe ecën me 5 cm
        var pick = new AxisPick(d.Axes); var (by, to) = pick.Drag(f, true, u * -12.4 + u.Perp * 7, 1.5); Assert.NotNull(to); Assert.InRange(Math.Abs(((f.B + u * by) - (to!.Out(true).Dot(u) > 0 ? to.B : to.A)).Dot(u)), 0, 1e-6);
        var (free, no) = pick.Drag(f, true, u * 21.23, 0.5); Assert.Null(no); Assert.Equal(21.0, free, 1);
        Assert.Equal(f.Key, pick.At(f.Bubble(true), 1)!.Key); Assert.Equal((f.Key, true), pick.EndAt(f.B, 1, new[] { f.Key }) is { } e ? (e.M.Key, e.B) : default);
    }

    [Fact]
    public void Ruhet_në_skedar_ndjek_emrin_dhe_zbrapset()
    {
        var p = P; var s = new PlanSession(p, new PlanFile(), null, Urim.Default); var g = s.Live.Grids.First(x => x.C is null); string key = PlanNotes.AxisKey(g);
        s.EditNotes(n => n.EditAxis(key, e => { e.B = 2500; e.HeadA = false; }));
        var back = JsonSerializer.Deserialize<PlanNotes>(JsonSerializer.Serialize(s.Notes, VkJson.Options), VkJson.Options)!; Assert.Equal((0.0, 2500.0, (bool?)false, (bool?)null), (back.Axes[key].A, back.Axes[key].B, back.Axes[key].HeadA, back.Axes[key].HeadB));
        Assert.DoesNotContain("axisEnds", JsonSerializer.Serialize(new PlanNotes(), VkJson.Options), StringComparison.OrdinalIgnoreCase);
        Assert.True(s.Do(PlanGrids.Rename(g, "Z9")!).Ok); Assert.True(s.Notes.Axes.ContainsKey("Z9")); Assert.False(s.Notes.Axes.ContainsKey(key));
        Assert.True(s.Undo()); Assert.True(s.Notes.Axes.ContainsKey(key)); Assert.True(s.Undo()); Assert.Empty(s.Notes.Axes);
        s.EditNotes(n => n.EditAxis(key, e => e.B = 300)); s.EditNotes(n => n.Reset(PlanNotes.Axis)); Assert.True(s.Notes.Empty);
    }

    /// <summary>Katet bien një mbi një edhe me akse të zgjatura; dalja në fletë ndryshon vetëm te aksi.</summary>
    [Fact]
    public void Fletët_mbeten_në_të_njëjtin_vend()
    {
        var p = P; var r = Urim.Default.For(p.Info); var key = View(p, null).Axes.First(m => Math.Abs((m.B - m.A).Unit.Y) > 0.9).Key; var n = new PlanNotes(); n.EditAxis(key, e => { e.B = 1800; e.A = -900; });
        int i = 0; var fl = PlanSheet.Floors(p, r); var frame = PlanSheet.CommonFrame(p, fl, 100, r, n); P2? was = null;
        foreach (var f in fl) { var d = PlanSheet.View(p, f, 100, r, frame, out _, notes: n); if (d.Axes.FirstOrDefault(x => x.Key == key) is not { } m) continue; if (was is { } w) Assert.InRange((w - m.B).Len, 0, 1e-6); was = m.B; i++; }
        Assert.True(i > 1); int k = 0; Assert.NotEmpty(PlanSheet.All(p, r, () => $"K-SP-{++k:00}", new List<string>(), n));
    }
}
