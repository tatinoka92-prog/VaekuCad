using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Soleta me një klikim: fushat e mbyllura nga trarët, muret dhe kolonat, dhe kontura e soletës që del prej tyre.</summary>
public class BaysTests
{
    readonly ITestOutputHelper output;
    public BaysTests(ITestOutputHelper o) => output = o;

    static VkProject Bare(VkProject p) { p.Elements.RemoveAll(e => e.Cat == Cat.Slab && PlanSheet.KindOf(e) is not (SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool or SlabKind.Raft)); return p; }

    [Theory]
    [InlineData("plane")] [InlineData("organike")] [InlineData("baza")] [InlineData("krah")] [InlineData("shkalle")] [InlineData("kulla")]
    public void Fushat_mbulojne_katin_pa_u_mbivendosur(string kind)
    {
        VkProject Make() => kind switch { "plane" => Demo.Plans(), "organike" => Demo.PlansOrganic(), "krah" => Demo.Wing(), "shkalle" => Demo.StairTypes(), "kulla" => Demo.TwoBuildings(), _ => Demo.Build() };
        var full = Make(); var p = Bare(Make()); int floors = 0;
        foreach (var lv in p.Levels.OrderBy(l => l.Elev))
        {
            var pl = PlanLevel.Of(p, lv); var bays = PlanBays.Of(p, pl, lv.Elev); if (bays.Count == 0) continue; floors++;
            var free = bays.Where(b => !b.Shaft).ToList(); double sum = free.Sum(b => b.Area) / 1e6, one = Region2.Area(Region2.Union(free.Select(b => Region2.Of(b.Poly)))) / 1e6; var whole = PlanBays.Whole(bays);
            double was = Region2.Area(Region2.Union(PlanLevel.Of(full, full.Levels.First(l => l.Id == lv.Id)).Els.Where(e => e.Cat == Cat.Slab && !e.Below && PlanSheet.KindOf(e.E) is not (SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool or SlabKind.Raft)).Select(e => Region2.Of(new[] { e.Poly }.Concat(e.Holes))))) / 1e6;
            output.WriteLine($"Line {kind} {lv.Name}: {bays.Count} fusha, {bays.Count(b => b.Shaft)} puse, shuma {sum:0.00}, bashkimi {one:0.00}, si një {whole.Sum(w => Geo.Area(w.Poly) - w.Holes.Sum(h => Geo.Area(h))) / 1e6:0.00} m² ({whole.Count} kontura, {whole.Sum(w => w.Holes.Count)} hapje); soletat e modelit {was:0.00}");
            Assert.InRange(sum + bays.Where(b => !b.Shaft).Sum(b => b.Holes.Sum(h => Math.Abs(Geo.Area(h)))) / 1e6 - one, -0.01, 0.005 * one + 0.05);
            foreach (var b in bays) { Assert.True(Geo.Area(b.Poly) >= Geo.Area(b.Clear) * 0.98); Assert.False(PlanEdit.SelfCuts(b.Poly)); }
        }
        Assert.True(floors > 0);
    }

    static PlanEditor Editor(VkProject p, string level)
    {
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default); return new PlanEditor(s, p.Levels.First(l => l.Name == level)) { SnapOn = false, TrackOn = false, All = false };
    }
    static double Slab(PlanEditor ed) => ed.Lv.Els.Where(e => e.Cat == Cat.Slab && !e.Below && PlanSheet.KindOf(e.E) == SlabKind.Solid).Sum(e => Math.Abs(Geo.Area(e.Poly)) - e.Holes.Sum(h => Math.Abs(Geo.Area(h)))) / 1e6;

    [Fact]
    public void Klikimi_brenda_fushes_e_vendos_soleten_dhe_nje_zbrapsje_e_heq()
    {
        var ed = Editor(Bare(Demo.Build()), "KATI 1"); ed.SetTool(PlanTool.Slab); ed.SlabForm = SlabForm.Bay; ed.SlabH = 200; int before = ed.S.Live.Elements.Count;
        var bay = ed.Bays[0]; var q = Geo.Centroid(bay.Clear); ed.Move(q, 100); Assert.Single(ed.BayAt); Assert.Empty(ed.GhostPoly); Assert.True(ed.CanPlace); Assert.Contains(ed.Drawing().Checks, c => c.Name.StartsWith("Ulja"));
        ed.Click(q, 100); Assert.Equal(before + 1, ed.S.Live.Elements.Count); Assert.Equal(bay.Area / 1e6, Slab(ed), 1); Assert.StartsWith("+ soletë me një klikim h=20", ed.Message);
        // e njëjta fushë nuk mbulohet dy herë; tjetra ngjit me të
        ed.Click(q, 100); Assert.Equal(before + 1, ed.S.Live.Elements.Count); Assert.Contains("e ka soletën", ed.Message);
        var next = ed.Bays.First(b => b.Slab.Length == 0); ed.Click(Geo.Centroid(next.Clear), 100); Assert.Equal(before + 2, ed.S.Live.Elements.Count);
        // jashtë strukturës
        ed.Click(new P2(-50000, -50000), 100); Assert.Contains("kliko brenda", ed.Message); Assert.Equal(before + 2, ed.S.Live.Elements.Count);
        ed.S.Undo(); ed.S.Undo(); Assert.Equal(before, ed.S.Live.Elements.Count);
    }

    [Fact]
    public void Gjithe_kati_nje_solete_me_hapjen_e_pusit()
    {
        var ed = Editor(Bare(Demo.Plans()), "KATI 1"); ed.SlabH = 200; int before = ed.S.Live.Elements.Count, steps = ed.S.File.Steps().Count;
        Assert.True(ed.FillBay(default, true), ed.Message); output.WriteLine("Line " + ed.Message);
        Assert.Equal(steps + 1, ed.S.File.Steps().Count); Assert.Contains("hapje", ed.Message); double a = Slab(ed); Assert.InRange(a, 380, 440);
        // çdo hapje është brenda konturës, dhe fushat nuk mbulohen më
        foreach (var s in ed.Lv.Els.Where(e => e.Cat == Cat.Slab && e.Holes.Count > 0)) foreach (var h in s.Holes) Assert.True(Geo.Inside(s.Poly, Geo.Centroid(h)));
        Assert.False(ed.FillBay(default, true)); Assert.Contains("e kanë soletën", ed.Message);
        ed.S.Undo(); Assert.Equal(before, ed.S.Live.Elements.Count);
    }

    [Fact]
    public void Hapi_fill_slab_i_Claude()
    {
        var p = Bare(Demo.Build()); var s = new PlanSession(p, new PlanFile(), null, Urim.Default); int n = s.Live.Elements.Count;
        (bool Ok, string Text) Run(string j) => PlanScript.Run(s, (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(j)!, "KATI 1", false);
        var q = Geo.Centroid(PlanBays.Of(s.Live, PlanLevel.Of(s.Live, s.Live.Levels.First(l => l.Name == "KATI 1")), s.Live.Levels.First(l => l.Name == "KATI 1").Elev)[0].Clear); string xy = FormattableString.Invariant($"\"x\":{q.X / 10:0},\"y\":{q.Y / 10:0}");
        var r = Run("[{\"do\":\"fill_slab\"," + xy + ",\"h\":22,\"drop\":-15}]"); Assert.True(r.Ok, r.Text); var one = s.Live.Elements.Last(); Assert.Equal(220, one.B); Assert.Equal(s.Live.Levels.First(l => l.Name == "KATI 1").Elev - 150, one.Outline[0].Z, 0);
        Assert.False(Run("[{\"do\":\"fill_slab\"," + xy + "}]").Ok); Assert.False(Run("[{\"do\":\"fill_slab\"}]").Ok); Assert.Equal(n + 1, s.Live.Elements.Count);
        // pjesa tjetër e katit: një soletë e vetme, pa e mbuluar të parën
        r = Run("[{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}]"); Assert.True(r.Ok, r.Text); Assert.Equal(n + 2, s.Live.Elements.Count);
        var two = s.Live.Elements.Last(); Assert.InRange(Region2.Area(Region2.And(new[] { Region2.Of(one.Outline.Select(x => x.XY).ToList()) }, new[] { Region2.Of(two.Outline.Select(x => x.XY).ToList()) })), 0, 3e4);
        Assert.Equal(206.8, (Geo.Area(one.Outline.Select(x => x.XY).ToList()) + Geo.Area(two.Outline.Select(x => x.XY).ToList())) / 1e6, 0);
    }
}
