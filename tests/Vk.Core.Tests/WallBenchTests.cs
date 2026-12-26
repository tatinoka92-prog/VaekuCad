using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Dritarja "Armimi" e mureve dhe e kafazit: rrjeta, koloncinat me rreshtat dhe stafat e tyre, hekuri rreth hapjeve dhe shufrat e
/// vizatuara me dorë; ruajtja te vk_manual.json; dhe EC8 5.4.3.4.2(9): te koloncinat e ngujuara asnjë rresht nuk mbetet pa stafë.
/// </summary>
public class WallBenchTests
{
    const double Tol = 1.6, W = 236;

    sealed class Desk
    {
        public readonly VkProject P; public readonly Urim R; public WallBench B; readonly string _id;
        public Desk(VkProject p, Func<WallStack, bool> which, int storey = 0, Urim? r = null)
        {
            P = p; R = r ?? Urim.Default; p.Manual = new ManualFile(); Pipeline.Detail(p, R, new List<string>(), p.Manual);
            _id = Walls.Build(p, R.For(p.Info), pools: false).Stacks.First(which).Storeys[storey].El.Id; B = WallBench.Open(p, R, _id)!;
        }
        /// <summary>Si butoni "Ruaj ndryshimet": te vk_manual.json, projekti armohet nga e para dhe dritarja hapet përsëri.</summary>
        public void Save()
        {
            string id = B.St.El.Id; var es = RebarEditor.Open(P, R, "mur:" + id)!; es.SetWalls(B.Result()); es.ApplyTo(P, new List<string>());
            P.Manual = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(P.Manual, VkJson.Options), VkJson.Options)!;
            Pipeline.Detail(P, R, new List<string>(), P.Manual); B = WallBench.Open(P, R, id)!;
        }
        public bool Click(double cm, double z, bool shift = false) { var d = B.Elevation(W, 100, out var m); return B.ClickElevation(m.At(B.L.Ue0 + cm * 10, B.St.Z0 + z * 10), m, d, Tol, shift); }
        public bool Zone(double u, int face) { var d = B.ZoneView(122, 74, out var m); return B.ClickZone(m.At(new P2(u, B.Pl.VVert(B.St, face, true))), m, d, Tol); }
        public List<RebarSet> Bars(int storey) => P.Elements.First(e => e.Id == B.S.Storeys[storey].El.Id).Rebar;
        public List<RebarSet> Bench => B.St.El.Rebar;
        public string Rebar(int storey) => JsonSerializer.Serialize(Bars(storey), VkJson.Options);
    }

    static Desk Seismic(int storey = 1) => new(Demo.Walls(), s => s.Mark == "M2", storey);
    static Desk Core(int storey = 1) => new(Demo.Walls(), s => s.Kind == WallKind.Core && s.Storeys[1].Openings.Count > 0, storey);
    static Desk Basement() => new(Demo.Walls(), s => s.Kind == WallKind.Basement);

    [Fact]
    public void WorkingInTheWindowLeavesTheProjectAlone()
    {
        var d = Seismic(); string was = JsonSerializer.Serialize(d.P, VkJson.Options);
        Assert.True(d.B.SetMesh(dia: 16)); Assert.True(d.B.SetHoop(12)); d.B.Pick("koloncina", 0); Assert.True(d.B.SetRows(d.B.Rows().Count + 1)); Assert.True(d.B.Dirty);
        Assert.Equal(was, JsonSerializer.Serialize(d.P, VkJson.Options)); Assert.Empty(d.P.Manual.Walls);
    }

    [Fact]
    public void TheMeshChangesOnThisStoreyOnlyUnlessTheWholeWallIsChosen()
    {
        var d = Seismic(); int dia = d.B.DiaV(); string above = d.Rebar(2);
        Assert.True(d.B.SetMesh(dia: dia + 2, step: 150)); Assert.True(d.B.SetHor(dia: 14)); d.Save();
        Assert.Equal(dia + 2, d.B.DiaV()); Assert.Equal(150, d.B.StepV); Assert.Equal(14, d.B.DiaH); Assert.True(d.B.HandMesh); Assert.True(d.B.HandAt(1)); Assert.False(d.B.HandAt(2));
        Assert.Contains(d.Bars(1), x => x.Part == WallPart.Vert && x.Dia == dia + 2); Assert.Contains(d.Bars(1), x => WallPart.IsHor(x.Part) && x.Dia == 14); Assert.DoesNotContain(d.Bars(2), x => WallPart.IsHor(x.Part) && x.Dia == 14);
        d.B.WholeWall = true; Assert.True(d.B.SetHor(dia: 14, step: 100)); d.Save(); Assert.All(Enumerable.Range(0, d.B.Pl.Levels.Count), i => Assert.Equal(100, d.B.Pl.HStep(d.B.S.Storeys[i])));
        d.B.WholeWall = true; Assert.True(d.B.ResetStorey()); d.Save(); Assert.Empty(d.P.Manual.Walls); Assert.Equal(above, d.Rebar(2));
    }

    [Fact]
    public void UndoAndRedoGoThroughEveryChange()
    {
        var d = Seismic(); int a = d.B.DiaV(), e = d.B.DiaE; Assert.False(d.B.CanUndo); d.B.SetMesh(dia: a + 2); d.B.SetEnd(20); d.B.Undo(); Assert.Equal(e, d.B.DiaE); Assert.Equal(a + 2, d.B.DiaV());
        d.B.Undo(); Assert.Equal(a, d.B.DiaV()); Assert.True(d.B.Result().All(h => h.Empty)); d.B.Redo(); d.B.Redo(); Assert.Equal((a + 2, 20), (d.B.DiaV(), d.B.DiaE)); Assert.False(d.B.CanRedo);
    }

    [Fact]
    public void ARowAndItsStirrupsAreDrawnOnTheSectionAndKept()
    {
        var d = Seismic(); d.B.Pick("koloncina", 0); d.B.SetRows(5); var r = d.B.Rows(); Assert.Equal(5, r.Count);
        while (d.B.Links().Count > 0) Assert.True(d.B.DeleteLink(0));
        d.B.Tool = WallTool.Tie; Assert.True(d.Zone(d.B.Rows()[1], -1)); d.B.Tool = WallTool.Loop; Assert.True(d.Zone(d.B.Rows()[2], -1)); Assert.True(d.Zone(d.B.Rows()[3], -1));
        Assert.Equal(new[] { (r[1], r[1]), (r[2], r[3]) }, d.B.Links()); d.Save(); d.B.Pick("koloncina", 0);
        Assert.Equal(5, d.B.Rows().Count); Assert.Equal(2, d.B.Links().Count); Assert.Contains(d.Bars(1), x => x.Part == WallPart.Hoop && x.Shape == "C"); Assert.True(d.B.HandZone);
        Assert.False(d.B.DeleteRow(0)); int mid = 1; Assert.True(d.B.MoveRow(mid, d.B.Rows()[mid] + 20)); Assert.True(d.B.ResetZone()); d.Save(); Assert.Empty(d.P.Manual.Walls);
    }

    [Fact]
    public void TheInnerStirrupsStayWithTheirRowsWhenTheBoundaryGetsLonger()
    {
        var d = Seismic(); d.B.Pick("koloncina", 0); d.B.SetRows(6); d.B.AddLink(4, 4); int n = d.B.Links().Count; double lc = d.B.Zone!.Lc; var r = d.B.Rows();
        Assert.Contains(d.B.Links(), t => Math.Abs(t.A - r[4]) < 1 && Math.Abs(t.B - r[4]) < 1);
        Assert.True(d.B.SetZoneLength(lc + 200), d.B.Message); r = d.B.Rows(); Assert.Equal(6, r.Count); Assert.InRange(d.B.Zone!.Lc, lc + 190, lc + 210); Assert.Equal(n, d.B.Links().Count);
        Assert.Contains(d.B.Links(), t => Math.Abs(t.A - r[4]) < 1 && Math.Abs(t.B - r[4]) < 1);
        Assert.True(d.B.SetRows(8)); Assert.Equal(WallDetailer.AutoLinks(d.B.Pl, d.B.Zone!), d.B.Links());      // numër tjetër rreshtash: stafat i vë përsëri programi
    }

    [Fact]
    public void TheEndBoundaryOfASeismicWallStays()
    {
        var d = Seismic(); d.B.Pick("koloncina", 0); int n = d.B.L.Zones.Count; Assert.False(d.B.CanDelete(d.B.Zone!)); Assert.False(d.B.DeleteZone()); Assert.Contains("5.4.3.4.2", d.B.Message); Assert.Equal(n, d.B.L.Zones.Count);
        double lc = d.B.Zone!.Lc; Assert.True(d.B.SetZoneLength(lc + 150)); d.Save(); d.B.Pick("koloncina", 0); Assert.InRange(d.B.Zone!.Lc, lc + 100, lc + 200);
    }

    [Fact]
    public void ABoundaryCanBeAddedInTheBodyAndRemoved()
    {
        var d = Basement(); int n = d.B.L.Zones.Count; double u = d.B.L.Ue0 + d.B.St.Length * 0.4; Assert.True(d.B.AddBound(u)); Assert.Equal(n + 1, d.B.L.Zones.Count); d.Save(); Assert.Equal(n + 1, d.B.L.Zones.Count);
        d.B.Pick("koloncina", d.B.L.Zones.FindIndex(z => z.Min < u && z.Max > u)); Assert.True(d.B.CanDelete(d.B.Zone!)); Assert.True(d.B.DeleteZone()); d.Save(); Assert.Equal(n, d.B.L.Zones.Count);
    }

    [Fact]
    public void TheStirrupsFollowTheZonesOfTheStorey()
    {
        var d = Seismic(3); Assert.True(d.B.SetHoop(10)); Assert.True(d.B.SetStep(true, 80)); Assert.True(d.B.SetStep(false, 160)); Assert.True(d.B.SetLength(true, 900)); d.Save();
        var s = d.B.Steps; Assert.Equal((80.0, 160.0, 900.0), (s.S1, s.S2, s.Bot)); Assert.Equal(10, d.B.DiaS); var hoops = d.Bars(3).Where(x => x.Part == WallPart.Hoop && x.Count > 1).ToList(); Assert.Contains(hoops, x => Math.Abs(x.Spacing - 80) <= 5); Assert.Contains(hoops, x => Math.Abs(x.Spacing - 160) <= 10);
        Assert.False(d.B.SetStep(true, 20)); Assert.True(d.B.HandHoops); Assert.True(d.B.ResetHoops()); Assert.False(d.B.HandHoops);
    }

    [Fact]
    public void ABarIsDrawnWithTwoClicksOrByTypingItsLength()
    {
        var d = Seismic(); d.B.Tool = WallTool.Vert; d.B.Dia = 16; d.B.Count = 3; d.B.Step = 150; d.B.Face = 0; double w = d.B.St.Length / 10; Assert.True(d.Click(w * 0.45, 40)); Assert.True(d.B.TypeLength(1500));
        var b = Assert.Single(d.B.Bars); Assert.Equal((16, 3), (b.Dia, b.Count)); Assert.InRange(d.B.LengthOf(b), 1450, 1550); Assert.Contains("6Ø16", d.B.BarText(b));
        d.B.Tool = WallTool.Hor; Assert.True(d.Click(30, 100)); Assert.True(d.Click(w * 0.8, 102)); Assert.Equal(2, d.B.Bars.Count); var q = d.B.Line(d.B.Bars[1]); Assert.Equal(q[0].Z, q[^1].Z, 3);
        d.Save(); Assert.Equal(2, d.B.Bars.Count); var own = d.Bars(1).Where(x => x.Part == WallPart.Own).ToList(); Assert.NotEmpty(own); Assert.All(own, x => Assert.False(string.IsNullOrEmpty(x.Bar)));
        foreach (var x in own) foreach (var c in x.Curve) { var l = d.B.S.Local(c.XY); Assert.InRange(l.X, d.B.St.U0, d.B.St.U1); Assert.InRange(l.Y, d.B.St.Off - d.B.St.T / 2 + 20, d.B.St.Off + d.B.St.T / 2 - 20); }
        d.B.Pick("shufra", id: d.B.Bars[0].Id); Assert.True(d.B.SetBarDia(20)); Assert.True(d.B.DeleteBar()); d.B.Pick("shufra", id: d.B.Bars[0].Id); Assert.True(d.B.DeletePicked()); d.Save(); Assert.Empty(d.P.Manual.Walls);
    }

    [Fact]
    public void ADrawnBarMovesByItsGripsAndStaysInTheConcrete()
    {
        var d = Seismic(); double w = d.B.St.Length; Assert.True(d.B.AddBar(new[] { (d.B.L.Ue0 + w * 0.3, d.B.St.Z0 + 500), (d.B.L.Ue0 + w * 0.3, d.B.St.Z0 + 2000) }, 16, 1, 150, 1)); var b = d.B.Bars[0]; d.B.Pick("shufra", id: b.Id); d.B.Tool = WallTool.Select;
        double len = d.B.LengthOf(b); var view = d.B.Elevation(W, 100, out var m); var g = d.B.Grips(m).OrderByDescending(x => x.At.Y).First(); Assert.True(d.B.StartDrag(g.At, m, view, Tol)); d.B.MoveElevation(g.At + new P2(0, 300 * m.K), m, Tol, true); Assert.True(d.B.EndDrag());
        Assert.InRange(d.B.LengthOf(d.B.Selected!), len + 200, len + 400); double u = d.B.Line(d.B.Selected!)[0].U; Assert.True(d.B.Shift(100, 0)); Assert.Equal(u + 100, d.B.Line(d.B.Selected!)[0].U, 0); Assert.True(d.B.CopyBar()); Assert.True(d.B.MirrorBar()); Assert.True(d.B.Bars.Count >= 2);
        d.B.Shift(-100000, 0); foreach (var x in d.B.Bars) foreach (var q in d.B.Line(x)) Assert.InRange(q.U, d.B.St.U0, d.B.St.U1);
    }

    [Fact]
    public void TheLintelOfThisStoreyIsChangedAlone()
    {
        var d = Core(); int i = d.B.Holes.ToList().FindIndex(h => h.Door && h.Lintel); Assert.True(i >= 0); d.B.Pick("hapja", i); var h = d.B.Holes[i]; Assert.True(d.B.SetLintel(bars: h.Bars + 1, dia: 20)); Assert.True(d.B.SetLintel(hoop: 10, step: 100)); string above = d.Rebar(2); d.Save();
        var n = d.B.Holes.First(x => x.Door); Assert.Equal((h.Bars + 1, 20, 10, 100.0), (n.Bars, n.BarDia, n.Hoop, n.Step)); Assert.True(n.Hand); Assert.Contains(d.Bars(1), x => x.Part == WallPart.Lintel && x.Dia == 20); Assert.Equal(above, d.Rebar(2));
        d.B.Pick("hapja", d.B.Holes.ToList().FindIndex(x => x.Door)); Assert.True(d.B.ResetHole()); d.Save(); Assert.Empty(d.P.Manual.Walls);
    }

    [Fact]
    public void TheEarthSideOfABasementWallHasItsOwnBars()
    {
        var d = Basement(); Assert.True(d.B.Basement); int inside = d.B.DiaV(); Assert.True(d.B.SetMesh(dia: 20, earth: true)); d.Save(); Assert.Equal((inside, 20), (d.B.DiaV(), d.B.DiaV(true)));
    }

    [Fact]
    public void TheWindowAndTheProjectGiveTheSameCheck()
    {
        var d = Seismic(); d.B.SetMesh(dia: 14); d.B.SetHoop(12); d.B.SetStep(true, 75); var own = d.B.Check(1); var live = own.Lines.Select(l => l.Text).ToList(); d.Save();
        var all = Checker.Run(d.P, d.R, Cat.Wall, new HashSet<string> { d.B.St.El.Id }).SelectMany(c => c.Lines).Select(l => l.Text).ToHashSet(); Assert.True(live.Count >= 5); Assert.All(live, t => Assert.Contains(t, all)); Assert.Equal(live, d.B.Check(1).Lines.Select(l => l.Text));
    }

    [Fact]
    public void AWallReinforcedInRevitIsShownButLocked()
    {
        var p = Demo.Walls(); var r = Urim.Default; Pipeline.Detail(p, r, new List<string>(), new ManualFile()); var s = Walls.Build(p, r.For(p.Info), pools: false).Stacks.First(x => x.Mark == "M2"); foreach (var e in s.Storeys.SelectMany(t => t.Els)) foreach (var x in e.Rebar) x.Origin = "";
        var b = WallBench.Open(p, r, s.Storeys[1].El.Id)!; Assert.NotEmpty(b.Locked); Assert.False(b.SetMesh(dia: 16)); Assert.False(b.Dirty); b.Elevation(W, 100, out _);
    }

    /// <summary>Stafat, hapat dhe lc që zgjodhi programi për gjithë murin mbeten kur ndryshohet vetëm një stafë e një kati.</summary>
    [Fact]
    public void ASmallChangeByHandLeavesTheRestOfTheProgramsDesign()
    {
        var r = Urim.Default.Copy(); r.SlabG2 = 20; var d = new Desk(Demo.Walls(), s => s.Mark == "M1", 1, r); var pl = d.B.Pl; var was = (pl.Dst, pl.SCrit, pl.LcMin, d.B.Rows(d.B.L.Zones[0]).Count, string.Join("|", pl.Levels.Select(L => string.Join(",", L.Zones.Select(z => $"{z.Bars.Count} {z.Lc:0}")))));
        d.B.Pick("koloncina", 0); Assert.True(d.B.DeleteLink(0)); pl = d.B.Pl; Assert.Equal(was, (pl.Dst, pl.SCrit, pl.LcMin, d.B.Rows(d.B.L.Zones[0]).Count, string.Join("|", pl.Levels.Select(L => string.Join(",", L.Zones.Select(z => $"{z.Bars.Count} {z.Lc:0}")))))); 
    }

    /// <summary>Hekurat e murit me hark mbajnë aksin e tyre edhe te kopja ku punon dritarja.</summary>
    [Fact]
    public void TheBarsOfACurvedWallStayInItsConcrete()
    {
        var d = new Desk(Demo.Wing(), s => s.Axis is not null); var st = d.B.St; int seen = 0;
        foreach (var x in d.Bench.Where(x => x.Part == WallPart.Vert)) for (int k = 0; k < Math.Max(1, x.Count); k++) foreach (var c in x.CurveAt(k).Where(c => c.Z < st.Z1 - st.SlabDepth)) { Assert.InRange(d.B.S.Local(c.XY).Y, st.Off - st.T / 2, st.Off + st.T / 2); seen++; }
        Assert.True(seen > 40);
    }

    /// <summary>EC8 5.4.3.4.2(9) me 5.4.3.2.2(11)b: te koloncinat që duhen ngujuar largësia mes shufrave të mbajtura ≤ 20 cm (DCH 15 cm).</summary>
    [Theory]
    [InlineData("walls", Ductility.DCM)]
    [InlineData("wings", Ductility.DCM)]
    [InlineData("lifts", Ductility.DCM)]
    [InlineData("columns", Ductility.DCM)]
    [InlineData("walls", Ductility.DCH)]
    public void EveryRowOfAConfinedBoundaryIsHeld(string demo, Ductility cls)
    {
        var p = demo switch { "wings" => Demo.Walls(wings: true), "lifts" => Demo.Walls(lifts: 2), "columns" => Demo.WallColumns(), _ => Demo.Walls() }; var r = Urim.Default.Copy(); r.SlabG2 = 20; r.Class = cls; p.Manual = new ManualFile(); Pipeline.Detail(p, r, new List<string>(), p.Manual);
        var lines = Checker.Run(p, r, Cat.Wall).SelectMany(c => c.Lines.Where(l => l.Name == "Shufrat e skajit të mbajtura").Select(l => (c.Mark, c.Level, l))).ToList(); Assert.NotEmpty(lines); Assert.Empty(lines.Where(x => !x.l.Ok).Select(x => $"{x.Mark} {x.Level} {x.l.Text}"));
        // programi shtoi stafa aty ku çiftet 2–3, 4–5 … nuk mjaftojnë, dhe dritarja nuk ka ç'të propozojë
        var res = Walls.Build(p, r.For(p.Info), pools: false); int added = res.Stacks.Select(s => WallDetailer.Plan(p, res, s, r.For(p.Info))).SelectMany(pl => pl.Levels).SelectMany(L => L.Zones).Count(z => z.AutoTies); Assert.True(added > 0);
    }

    [Fact]
    public void AFreeRowFailsTheCheckAndTheProposalHoldsItAgain()
    {
        var r = Urim.Default.Copy(); r.SlabG2 = 20; var p0 = Demo.Walls(); p0.Manual = new ManualFile(); Pipeline.Detail(p0, r, new List<string>(), p0.Manual); var res = Walls.Build(p0, r.For(p0.Info), pools: false);
        var (s, k) = res.Stacks.SelectMany(s => WallDetailer.Plan(p0, res, s, r.For(p0.Info)).Levels.Where(L => L.Zones.Any(z => z.AutoTies)).Select(L => (s, L.K))).First();
        var d = new Desk(Demo.Walls(), x => x.Mark == s.Mark, k, r); int zi = d.B.L.Zones.FindIndex(z => z.AutoTies); d.B.Pick("koloncina", zi); Assert.True(d.B.Strict); Assert.Null(d.B.Proposal); int n = d.B.Links().Count;
        while (d.B.Links().Count > 0) Assert.True(d.B.DeleteLink(0)); Assert.True(d.B.Held().Gap > d.B.Held().Max); Assert.Contains(d.B.Check(k).Lines, l => l.Name == "Shufrat e skajit të mbajtura" && !l.Ok);
        Assert.NotNull(d.B.Proposal); Assert.True(d.B.Accept()); Assert.Equal(n, d.B.Links().Count); Assert.DoesNotContain(d.B.Check(k).Lines, l => l.Name == "Shufrat e skajit të mbajtura" && !l.Ok);
    }
}
