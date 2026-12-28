using System.Text.Json;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Dritarja "Armimi" e soletave dhe e radierit: rrjetat, shtesat dhe grupet e shufrave të vizatuara, të zhvendosura, të rrotulluara dhe të
/// prera me dorë; ruajtja te vk_manual.json; dhe që fletët, sasitë e kontrollet lexojnë të njëjtin hekur.
/// </summary>
public class SlabBenchTests
{
    const double W = 282, H = 196;

    sealed class Desk
    {
        public readonly VkProject P; public readonly Urim R = Urim.Default; public SlabBench B;
        public Desk(VkProject p, Func<Element, bool> which)
        {
            P = p; p.Manual = new ManualFile(); Pipeline.Detail(p, R, new List<string>(), p.Manual); B = SlabBench.Open(p, R, p.Elements.First(e => which(e) && SlabBench.Can(p, e.Id)).Id)!;
        }
        /// <summary>Si butoni "Ruaj ndryshimet": te vk_manual.json, projekti armohet nga e para dhe dritarja hapet përsëri.</summary>
        public void Save()
        {
            string id = B.S.Id; var es = RebarEditor.Open(P, R, "soletë:" + id, bench: true)!; es.SetSlabs(B.Result()); es.ApplyTo(P, new List<string>());
            P.Manual = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(P.Manual, VkJson.Options), VkJson.Options)!; Pipeline.Detail(P, R, new List<string>(), P.Manual); B = SlabBench.Open(P, R, id)!;
        }
        double Tol { get { B.Plan(W, H, out var m); return 1.9 / m.K; } }
        double Arm { get { B.Plan(W, H, out var m); return SlabBench.Arm(m); } }
        public bool Click(P2 q, bool shift = false) { B.Move(q, Tol, shift); return B.Click(q, Tol, shift); }
        public bool Drag(P2 from, P2 to, bool shift = false) { if (!B.StartDrag(from, Tol, Arm)) return false; B.Drag(from + (to - from) / 2, Tol, shift); B.Drag(to, Tol, shift); return B.EndDrag(); }
        public P2 Grip(string kind) => B.Grips(Arm).First(g => g.Kind == kind).At;
        public SlabSet Pick(Func<SlabSet, bool> which) { var s = B.Fd.Sets.First(which); B.Show(SlabBench.RowOf(s)); B.Pick(B.IdOf(s)); return s; }
        public SlabFloorDesign Design => SlabDesign.Floor(P, PlanSheet.Floors(P, R.For(P.Info)).First(f => f.Slabs.Any(s => s.Id == B.S.Id)), R.For(P.Info));
        public string Bars(SlabFloorDesign fd) => string.Join("\n", fd.Sets.Select(s => $"{s.Key} {s.Count} {s.Bars[0].S.X:0} {s.Bars[0].S.Y:0}").OrderBy(s => s, StringComparer.Ordinal));
        public bool Ok => B.Check().Lines.All(l => l.Ok);
        public CheckLine Line(string starts) => B.Check().Lines.First(l => l.Name.StartsWith(starts));
    }

    static P2 Mid(SlabSet s) => new(s.Bars.Average(b => (b.S.X + b.E.X) / 2), s.Bars.Average(b => (b.S.Y + b.E.Y) / 2));
    /// <summary>Kat me trarë, me kafaz dhe shkallë.</summary>
    static Desk Beams() { var p = Demo.Plans(); var id = PlanSheet.Floors(p, Urim.Default.For(p.Info)).First(f => f.Label == "KATI 1").Slabs.OrderByDescending(s => Math.Abs(Geo.Area(s.Outer))).First().Id; return new(p, e => e.Id == id); }
    static Desk Flat() => new(Demo.SlabCases(), e => e.Cat == Cat.Slab && e.B == 220);
    static Desk Raft() => new(Demo.Raft(), e => e.Cat == Cat.Foundation);
    /// <summary>Shtesa mbi një kolonë të brendshme (jo te skaji i pllakës).</summary>
    static bool Inner(SlabSet s) => Extra(s) && s.LegS == 0 && s.LegE == 0 && Mid(s).Y is > 4000 and < 14000;
    static bool Extra(SlabSet s) => s.Role == SlabSet.Extra && s.Layer == SlabLayer.Top && s.DirX && s.Bars.Count > 8;

    [Fact]
    public void WorkingInTheWindowLeavesTheProjectAlone()
    {
        var d = Beams(); string was = JsonSerializer.Serialize(d.P, VkJson.Options); d.Pick(Extra); Assert.True(d.B.SetDia(12)); d.B.Unpick(); Assert.True(d.B.SetMesh(false, true, dia: 12)); Assert.True(d.B.Dirty);
        Assert.Equal(was, JsonSerializer.Serialize(d.P, VkJson.Options)); Assert.Empty(d.P.Manual.Slabs);
    }

    [Fact]
    public void TheMeshOfTheSlabIsSavedAndGoesBackToTheProgramsOwn()
    {
        var d = Beams(); string own = d.Bars(d.Design); double kg = d.B.Steel().Kg; Assert.True(d.B.SetMesh(false, true, dia: 12, step: 125)); Assert.True(d.B.HandMesh); double more = d.B.Steel().Kg; Assert.True(more > kg + 100);
        d.Save(); Assert.Equal((12d, 125d, false), d.B.MeshOf(false, true)); Assert.Equal(more, d.B.Steel().Kg, 0); Assert.True(d.B.HandMesh); Assert.Single(d.P.Manual.Slabs); Assert.StartsWith("Ø12/12.5", d.B.Rows().First(r => r.Row == SlabRow.BotX).Text);
        Assert.True(d.B.ResetMesh()); d.Save(); Assert.Empty(d.P.Manual.Slabs); Assert.Equal(own, d.Bars(d.Design));
    }

    [Fact]
    public void OnePanelTakesItsOwnMesh()
    {
        var d = Beams(); int i = d.B.Fd.Panels.FindIndex(q => q.P.S == d.B.S); var other = d.B.Fd.Panels.Select((q, k) => (q, k)).First(x => x.k != i && x.q.P.S == d.B.S); d.B.PickPanel(other.k); d.B.Whole = false; var before = d.B.MeshOf(false, true); d.B.PickPanel(i);
        Assert.True(d.B.SetMesh(false, true, dia: 14)); d.Save(); d.B.PickPanel(other.k); d.B.Whole = false; Assert.Equal(before, d.B.MeshOf(false, true)); d.B.PickPanel(i); Assert.Equal(14, d.B.MeshOf(false, true).D); d.B.Whole = true; Assert.True(d.B.MeshOf(false, true).Mixed); Assert.Contains("1 panel", d.B.HandText);
    }

    [Fact]
    public void AGroupIsMovedWithTheMouseAndKeptWhenTheModelIsReloaded()
    {
        var d = Beams(); string own = d.Bars(d.Design); var s = d.Pick(Extra); var at = Mid(s); int n = d.B.Fd.Sets.Count; Assert.True(d.Drag(at + new P2(500, 0), at + new P2(500, 300), shift: true));
        Assert.Equal(n, d.B.Fd.Sets.Count); var moved = d.B.One!; Assert.Equal(300, Mid(moved).Y - at.Y, 0); Assert.Equal(s.Key, moved.Key); Assert.StartsWith("m", d.B.Picked[0]);
        d.Save(); var kept = Assert.Single(d.B.Fd.Sets, q => q.Hand.Length > 0); Assert.Equal(300, Mid(kept).Y - at.Y, 0); Assert.Contains("1 grup i ndryshuar", d.B.HandText); Assert.Equal(s.Nr, kept.Nr);
        d.B.Pick(d.B.IdOf(kept)); Assert.True(d.B.ResetPicked()); d.Save(); Assert.Equal(own, d.Bars(d.Design));
    }

    [Fact]
    public void AGroupTurnsWithTheAxesAndTheTableFollows()
    {
        var d = Beams(); var s = d.Pick(Extra); double kg = d.B.Steel().Kg; Assert.True(d.B.SetBarAngle(21.3)); Assert.Equal(21.3, SlabHand.Deg(d.B.One!.W), 1); Assert.True(d.B.SetLength(4000)); Assert.Equal(4000, d.B.One!.Length, 0); double now = d.B.Steel().Kg; Assert.True(now > kg);
        d.Save(); var kept = d.B.Fd.Sets.Single(q => q.Hand.Length > 0); Assert.Equal(21.3, SlabHand.Deg(kept.W), 1); Assert.Equal(s.Count, kept.Count); Assert.Equal(now, d.B.Steel().Kg, 0);
        var rows = Quantities.All(d.P, d.R).SelectMany(q => q.Sched.Rows).ToList(); Assert.Contains(rows, r => Math.Abs(r.LengthMm - 4000) < 1 && r.Dia == (int)s.Dia && r.PerElement * r.Elements == s.Count);
        d.B.Pick(d.B.IdOf(kept)); Assert.True(d.B.SetBarAngle(null)); Assert.Equal(0, SlabHand.Deg(d.B.One!.W), 1);
    }

    [Fact]
    public void TurningAnExtraDoesNotSpoilTheMeshInTheMiddleOfThePanel()
    {
        var d = Flat(); Assert.True(d.Ok); d.Pick(Inner); Assert.True(d.B.SetBarAngle(15)); Assert.True(d.Line("As sipër X").Ok); Assert.True(d.Ok);
        d.B.Undo(); Assert.True(d.B.SetMesh(true, true, step: 250)); Assert.False(d.Line("As sipër X").Ok);
    }

    [Fact]
    public void ANeededGroupThatIsDeletedFailsAndCtrlZBringsItBack()
    {
        var d = Flat(); var s = d.Pick(Inner); string own = d.Bars(d.B.Fd); Assert.NotNull(d.B.NeedOf(s)); Assert.StartsWith("kolona K", d.B.Where(d.B.NeedOf(s)!)); Assert.True(d.B.DeletePicked()); Assert.False(d.Ok); Assert.Equal(Status.Fail, d.B.State(d.B.S.Id));
        d.Save(); Assert.False(d.Ok); var c = Checker.Run(d.P, d.R, Cat.Slab, new HashSet<string> { d.B.S.Id }).First(q => q.Ids.Contains(d.B.S.Id)); Assert.Equal(Status.Fail, c.Status); Assert.Contains("1 grup i hequr", d.B.HandText);
        d = Flat(); d.Pick(Inner); d.B.DeletePicked(); d.B.Undo(); Assert.Equal(own, d.Bars(d.B.Fd)); Assert.True(d.Ok); Assert.True(d.B.CanRedo);
    }

    [Fact]
    public void AStraightBarIsDrawnWithTwoClicksAndATypedLength()
    {
        var d = Beams(); var pd = d.B.Fd.Panels.First(q => q.P.S == d.B.S); var c = pd.P.Rect!.Value.Center; int n = d.B.Fd.Sets.Count; d.B.Dia = 14; d.B.Step = 150; d.B.Count = 6; d.B.Top = false;
        d.B.Tool = SlabTool.Straight; Assert.True(d.Click(c, shift: true)); d.B.Move(c + new P2(700, 0), 50); Assert.True(d.B.TypeValue(1500)); Assert.True(d.B.Spreading); d.B.Move(c + new P2(300, 700), 50); Assert.True(d.B.Enter()); Assert.False(d.B.Spreading); Assert.Contains("kliko fillimin", d.B.Prompt);
        var s = d.B.One!; Assert.Equal(n + 1, d.B.Fd.Sets.Count); Assert.Equal((14d, 150d, 6, 1500d, SlabLayer.Bottom), (s.Dia, s.S, s.Count, Math.Round(s.Length), s.Layer));
        d.B.Tool = SlabTool.U; d.B.Top = true; Assert.True(d.Click(c, shift: true)); Assert.True(d.Click(c + new P2(1200, 0))); Assert.True(d.Click(c + new P2(600, 450), shift: true)); var u = d.B.One!; Assert.Equal(4, u.Count); Assert.Equal("U", u.Shape); Assert.Equal(SlabLayer.Top, u.Layer); Assert.True(u.LegS < 0 && u.LegE < 0);
        d.Save(); Assert.Equal(2, d.B.Fd.Sets.Count(q => q.Hand.Length > 0)); Assert.True(d.Line("Shufrat brenda betonit").Ok);
    }

    [Fact]
    public void AnExtraOverABeamOrAColumnComesWithOneClick()
    {
        var d = Beams(); var beam = d.B.Fl.Beams.First(b => Math.Abs(b.U.X) < 0.1 && d.B.Fd.Panels.Count(q => q.P.S == d.B.S && q.P.Rect is { } r && r.Inflate(400).Contains(b.Mid)) >= 2); d.B.Tool = SlabTool.Extra; d.B.Dia = 10; d.B.Step = 200; Assert.True(d.Click(beam.Mid));
        var s = d.B.One!; Assert.Equal((10d, SlabLayer.Top, SlabSet.Extra), (s.Dia, s.Layer, s.Role)); Assert.True(s.DirX); Assert.InRange(s.Length, 1000, 5000);
        d = Flat(); var col = d.B.Fl.Cuts.First(q => q.Column && d.B.Fd.Sets.Any(z => Extra(z) && (Mid(z) - q.C).Len < 200)); d.B.Tool = SlabTool.Extra; d.B.Dia = 16; Assert.True(d.Click(col.C)); Assert.Equal(2, d.B.Picked.Count); Assert.Equal(new[] { true, false }, d.B.Selected.Select(q => q.DirX).OrderByDescending(q => q)); Assert.True(d.Ok, string.Join("; ", d.B.Check().Lines.Where(l => !l.Ok).Select(l => l.Line)));
    }

    [Fact]
    public void TheCornersOfAnOpeningTakeDiagonalBars()
    {
        var d = Flat(); var hole = d.B.S.Holes[0]; d.B.Tool = SlabTool.Hole; Assert.True(d.Click(Geo.Centroid(hole))); Assert.Equal(8, d.B.Picked.Count); Assert.All(d.B.Selected, s => { Assert.Equal(2, s.Count); Assert.Equal(45, Math.Abs(SlabHand.Deg(s.W)), 1); });
        Assert.Equal(4, d.B.Selected.Count(s => s.Layer == SlabLayer.Top)); foreach (var b in d.B.Selected.SelectMany(s => s.Bars)) for (int i = 0; i <= 10; i++) Assert.False(Geo.Inside(hole, b.S + (b.E - b.S) * (i / 10.0)));
        d.Save(); Assert.True(d.Ok); Assert.Contains("8 grupe të vizatuara", d.B.HandText);
        // hapja e ashensorit ngjitur me atë të shkallës: diagonalet shkurtohen dhe mbeten të gjitha brenda betonit
        d = Beams(); hole = d.B.S.Holes.First(h => h.Count == 4 && Geo.BoundsOf(h).W < 2600); d.B.Tool = SlabTool.Hole; Assert.True(d.Click(Geo.Centroid(hole))); Assert.True(d.B.Picked.Count >= 4); Assert.True(d.Line("Shufrat brenda betonit").Ok);
    }

    [Fact]
    public void BarsAreCutWithALapAndStretchedByTheGrip()
    {
        var d = Beams(); var s = d.Pick(Extra); var b = s.Bars[s.Bars.Count / 2]; var u = (b.E - b.S).Unit; var at = b.S + u * 1100; d.B.Tool = SlabTool.Cut; Assert.True(d.Click(at)); var two = d.B.Selected; Assert.Equal(2, two.Count); Assert.Equal(s.Count, two[0].Count); double sum = two.Sum(q => q.Length); Assert.True(sum >= s.Length + d.R.Lap((int)s.Dia) - 1, $"{sum} {s.Length}"); Assert.True(d.Line("Zgjatja e shtesave").Ok, d.Line("Zgjatja e shtesave").Line + $" {s.Dia} {s.S} {s.Count} {s.Length} {b.S.X:0},{b.S.Y:0}");
        d.B.Undo(); d.B.Tool = SlabTool.Select; s = d.Pick(Extra); var g = d.Grip("b"); Assert.True(d.Drag(g, g + s.W * 400, shift: true)); Assert.Equal(s.Length + 400, d.B.One!.Length, 0);
    }

    [Fact]
    public void ABarOutsideTheConcreteIsShown()
    {
        var d = Beams(); d.Pick(Extra); Assert.True(d.Ok); Assert.True(d.B.Shift(new P2(0, 40000))); Assert.False(d.Line("Shufrat brenda betonit").Ok); d.B.Undo(); Assert.True(d.Ok);
    }

    [Fact]
    public void MirrorAndCopyLeaveTheOriginal()
    {
        var d = Flat(); var s = d.Pick(Inner); int n = d.B.Fd.Sets.Count; var c = Mid(s); d.B.Tool = SlabTool.Copy; Assert.True(d.Click(c, shift: true)); Assert.True(d.Click(c + new P2(0, 1000), shift: true)); Assert.Equal(n + 1, d.B.Fd.Sets.Count); Assert.Contains(d.B.Fd.Sets, q => q.Key == s.Key && (Mid(q) - c - new P2(0, 1000)).Len < 60);
        d = Flat(); s = d.Pick(Inner); d.B.Tool = SlabTool.Mirror; Assert.True(d.Click(c + new P2(4000, 0), shift: true)); Assert.True(d.Click(c + new P2(4000, 3000), shift: true)); Assert.Equal(n + 1, d.B.Fd.Sets.Count); Assert.Contains(d.B.Fd.Sets, q => q.Hand.Length > 0 && Math.Abs(Mid(q).X - c.X - 8000) < 120);
    }

    [Fact]
    public void TheRaftTakesAMeshPatchBetweenTwoCorners()
    {
        var d = Raft(); Assert.True(d.B.Fd.Raft); Assert.Equal(d.R.RaftDia, d.B.MeshDias); double kg = d.B.Steel().Kg; var c = Geo.Centroid(d.B.S.Outer); d.B.Tool = SlabTool.Grid; d.B.Top = false; d.B.Dia = 16; d.B.Step = 200; Assert.True(d.Click(c, shift: true)); Assert.True(d.Click(c + new P2(4000, 3000), shift: true));
        Assert.Equal(2, d.B.Picked.Count); Assert.All(d.B.Selected, s => Assert.Equal(SlabLayer.Bottom, s.Layer)); d.Save(); Assert.True(d.B.Steel().Kg > kg + 50); Assert.Equal(2, d.B.Fd.Sets.Count(q => q.Hand.Length > 0));
        var rows = Quantities.All(d.P, d.R).SelectMany(q => q.Sched.Rows).ToList(); Assert.Contains(rows, r => r.Dia == 16);
    }

    [Fact]
    public void TheHandWorkOfATypicalFloorCountsForEveryStorey()
    {
        var p = Demo.SlabCases(); var fl = PlanSheet.Floors(p, Urim.Default.For(p.Info)).First(f => f.Copies > 1 && f.Slabs.Any(s => SlabBench.Can(p, s.Id))); string id = fl.Slabs.First(s => SlabBench.Can(p, s.Id)).Id; var d = new Desk(p, e => e.Id == id); Assert.Contains($"{fl.Copies} kate të njëjta", d.B.FloorText);
        Assert.True(d.B.SetMesh(false, true, dia: 14)); d.Save(); var same = SlabChecks.Same(p, d.B.Fl, d.B.S); Assert.Equal(fl.Copies, same.Count); foreach (var q in same) Assert.True(d.B.Holds(q)); Assert.Equal(fl.Copies, d.B.Fl.Copies); Assert.Equal(14, d.Design.Panels.First(q => q.P.S.Id == d.B.S.Id).Bot[0].D);
    }

    [Fact]
    public void ThePlanNeverMovesWhenAGroupIsPicked()
    {
        var d = Beams(); d.B.Plan(W, H, out var a, H - 44); d.Pick(Extra); Assert.NotNull(d.B.Section(W, 40)); d.B.Plan(W, H - 44, out var b, H - 44); Assert.Equal(a.K, b.K, 9); Assert.Equal(H - a.At(new P2(0, 0)).Y, H - 44 - b.At(new P2(0, 0)).Y, 6); Assert.Equal(a.X0, b.X0, 6);
        foreach (var it in d.B.Plan(W, H - 44, out _, H - 44).Items) if (it is Text t) Assert.False(string.IsNullOrWhiteSpace(t.S));
    }
}
