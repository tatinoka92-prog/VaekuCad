using System.Text.Json;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Mjeti "Polilinjë" i soletave: shufra e përkulur në plan, e njëjtë te dritarja, fleta, tabela, kontrolli dhe 3D.</summary>
public class SlabPolyTests
{
    const double W = 282, H = 196;
    sealed class Desk
    {
        public readonly VkProject P = Demo.Plans(); public readonly Urim R = Urim.Default; public SlabBench B; public readonly P2 C;
        public Desk()
        {
            P.Manual = new ManualFile(); Pipeline.Detail(P, R, new List<string>(), P.Manual); var fl = PlanSheet.Floors(P, R.For(P.Info)).First(f => f.Label == "KATI 1"); string id = fl.Slabs.OrderByDescending(s => Math.Abs(Geo.Area(s.Outer))).First().Id;
            B = SlabBench.Open(P, R, id)!; C = B.Fd.Panels.First(q => q.P.S == B.S).P.Rect!.Value.Center; B.Dia = 12; B.Step = 150; B.Count = 5; B.Top = false;
        }
        double Tol { get { B.Plan(W, H, out var m); return 1.9 / m.K; } }
        double Arm { get { B.Plan(W, H, out var m); return SlabBench.Arm(m); } }
        public bool Click(P2 q, bool shift = true) { B.Move(q, Tol, shift); return B.Click(q, Tol, shift); }
        public bool Drag(P2 from, P2 to) { if (!B.StartDrag(from, Tol, Arm)) return false; B.Drag(from + (to - from) / 2, Tol, true); B.Drag(to, Tol, true); return B.EndDrag(); }
        public P2 Grip(string k) => B.Grips(Arm).First(g => g.Kind == k).At;
        /// <summary>Vija me kulmet (nga qendra e panelit) dhe shpërndarja deri te pika e fundit.</summary>
        public SlabSet Draw(P2 to, params P2[] at) { B.Tool = SlabTool.Poly; foreach (var p in at) Assert.True(Click(C + p), B.Message); Assert.True(B.Enter()); Assert.True(B.Spreading); Assert.True(Click(C + to), B.Message); return B.One!; }
        public void Save()
        {
            string id = B.S.Id; var es = RebarEditor.Open(P, R, "soletë:" + id, bench: true)!; es.SetSlabs(B.Result()); es.ApplyTo(P, new List<string>());
            P.Manual = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(P.Manual, VkJson.Options), VkJson.Options)!; Pipeline.Detail(P, R, new List<string>(), P.Manual); B = SlabBench.Open(P, R, id)!;
        }
    }
    static readonly P2[] Ell = { new(-600, -300), new(600, -300), new(600, 600) };

    /// <summary>Shufrat si bashkësi vijash, pa renditjen dhe pa drejtimin e tyre.</summary>
    static List<string> Lines(IEnumerable<IReadOnlyList<P2>> l) => l.Select(p => { string Of(IEnumerable<P2> q) => string.Join(" ", q.Select(v => $"{Math.Round(v.X / 5) + 0.0:0},{Math.Round(v.Y / 5) + 0.0:0}")); string a = Of(p), b = Of(p.Reverse()); return string.CompareOrdinal(a, b) < 0 ? a : b; }).OrderBy(s => s, StringComparer.Ordinal).ToList();
    static HandSlabSet Set(IReadOnlyList<P2> p, P2 side, int n = 4, double s = 150) { var q = new HandSlabSet { Id = "1", Dia = 12, S = s, Count = n }; HandShape.Bend(q, p, side); return q; }
    static List<IReadOnlyList<P2>> All(HandSlabSet q) => q.Lines().Select(l => (IReadOnlyList<P2>)q.Verts(l.T)).ToList();
    static double Gap(IReadOnlyList<P2> a, IReadOnlyList<P2> b, int i) => Math.Abs((b[i] - a[i]).Cross((a[i] - a[i - 1]).Unit));

    [Fact]
    public void ABentBarIsDrawnWithClicksEnterAndTheSpread()
    {
        var d = new Desk(); int n = d.B.Fd.Sets.Count; var s = d.Draw(new P2(0, 150), Ell);
        Assert.True(s.Bent); Assert.Equal((12d, 150d, SlabLayer.Bottom, SlabSet.Extra, SlabSet.Flat), (s.Dia, s.S, s.Layer, s.Role, s.Shape)); Assert.Equal(4, s.Count); Assert.Equal(2100, s.Length); Assert.Equal(n + 1, d.B.Fd.Sets.Count);
        // të dyja brinjët kanë hapin e shkruar dhe asnjë shufër nuk kryqëzon tjetrën
        for (int k = 1; k < s.Count; k++) foreach (int i in new[] { 1, 2 }) Assert.InRange(Gap(s.Bars[k - 1].Pts, s.Bars[k].Pts, i), 149, 151);
        string was = string.Join("|", Lines(s.Bars.Select(b => b.Pts))); d.Save(); var again = Assert.Single(d.B.Fd.Sets, q => q.Hand.Length > 0); Assert.Equal(was, string.Join("|", Lines(again.Bars.Select(b => b.Pts)))); Assert.True(d.B.Check().Lines.First(l => l.Name.StartsWith("Shufrat brenda betonit")).Ok);
    }

    [Fact]
    public void CtrlZTakesTheLastCornerAndEnterSpreadsTheTypedCount()
    {
        var d = new Desk(); d.B.Tool = SlabTool.Poly; foreach (var p in Ell) Assert.True(d.Click(d.C + p)); Assert.True(d.B.CanUndo); d.B.Undo(); Assert.True(d.Click(d.C + new P2(900, 300))); Assert.True(d.B.Enter()); Assert.Contains("deri ku shpërndahen", d.B.Prompt); Assert.True(d.B.Enter());
        var s = d.B.One!; Assert.Equal(5, s.Count); Assert.Equal(3, s.Bars[0].Pts.Count); Assert.Equal(Num.Round(1200 + new P2(300, 600).Len, 50), s.Length, 50.0); Assert.Equal(SlabTool.Poly, d.B.Tool); Assert.Contains("kliko fillimin", d.B.Prompt);
        d.B.Undo(); Assert.DoesNotContain(d.B.Fd.Sets, q => q.Hand.Length > 0);
    }

    [Fact]
    public void ASideCanBeTypedAndALongBarIsRefused()
    {
        var d = new Desk(); d.B.Tool = SlabTool.Poly; Assert.True(d.Click(d.C)); d.B.Move(d.C + new P2(500, 0), 50); Assert.NotNull(d.B.Reaching); Assert.True(d.B.TypeValue(1000)); d.B.Move(d.C + new P2(1000, 400), 50); Assert.True(d.B.TypeValue(700)); Assert.True(d.B.Enter()); Assert.True(d.B.Enter()); Assert.Equal(1700, d.B.One!.Length);
        d.B.Tool = SlabTool.Poly; Assert.True(d.Click(d.C)); d.B.Move(d.C + new P2(500, 0), 50); Assert.True(d.B.TypeValue(8000)); d.B.Move(d.C + new P2(8000, 400), 50); Assert.True(d.B.TypeValue(8000)); Assert.True(d.B.Enter()); Assert.False(d.B.Spreading); Assert.Contains("më e gjatë se", d.B.Message);
    }

    [Fact]
    public void ACornerIsDraggedAndTheBarsKeepTheirNumberAndStep()
    {
        var d = new Desk(); d.Draw(new P2(0, 150), Ell); d.B.Tool = SlabTool.Select; Assert.Single(d.B.Picked); var at = d.Grip("v1"); Assert.True(d.Drag(at, at + new P2(300, -200))); var s = d.B.One!; Assert.Equal(4, s.Count); Assert.Contains(s.Bars, b => b.Pts.Any(p => (p - at - new P2(300, -200)).Len < 30));
        for (int i = 1; i < 3; i++) Assert.True(Gap(s.Bars[0].Pts, s.Bars[1].Pts, i) >= 149); Assert.Equal(150, Enumerable.Range(1, 2).Min(i => Gap(s.Bars[0].Pts, s.Bars[1].Pts, i)), 1.0);
        var e = d.Grip("v0"); double was = s.Length; Assert.True(d.Drag(e, e - new P2(200, 0))); Assert.Equal(was + 200, d.B.One!.Length, 60.0);
    }

    [Fact]
    public void TurningMirroringAndNormalisingKeepTheShape()
    {
        var rnd = new Random(5);
        for (int k = 0; k < 400; k++)
        {
            var p = new List<P2> { new(rnd.Next(-3000, 3000), rnd.Next(-3000, 3000)) }; double a = rnd.NextDouble() * 6.28; int m = rnd.Next(2, 5); for (int i = 0; i < m; i++) { p.Add(p[^1] + new P2(rnd.Next(400, 2500), 0).Rot(a)); a += (rnd.NextDouble() - 0.5) * 3.4; }
            var side = new P2(1, 0).Rot(rnd.NextDouble() * 6.28); var q = Set(p, side, rnd.Next(1, 6)); var all = All(q); Assert.True(q.Bent); Assert.InRange(q.Ang, -90, 90);
            // shufra e vizatuar është e para ose e fundit e grupit, të tjerat shkojnë nga ana e kërkuar
            var mine = Lines(new[] { (IReadOnlyList<P2>)p })[0]; double Off(IReadOnlyList<P2> l) => Math.Min(l.Zip(p).Max(x => (x.First - x.Second).Len), l.Reverse().Zip(p).Max(x => (x.First - x.Second).Len)); Assert.True(Math.Min(Off(all[0]), Off(all[^1])) < 1, mine);
            if (q.N > 1) { var last = Off(all[0]) < 1 ? all[^1] : all[0]; Assert.True((last[0] + last[^1] - p[0] - p[^1]).Dot(side) > -1); double g = Enumerable.Range(1, p.Count - 1).Min(i => Gap(all[0], all[1], i)); Assert.True(g <= 151 && (g >= 149 || q.Pitch > 499), $"{g:0} {q.Pitch:0}"); }
            var c = HandShape.Mid(q); var t = q.Copy(); double turn = rnd.Next(-170, 170); HandShape.Turn(t, c, turn); double r = turn * Math.PI / 180; Same(all.Select(l => (IReadOnlyList<P2>)l.Select(v => c + (v - c).Rot(r)).ToList()), All(t));
            var u = new P2(1, 0).Rot(rnd.NextDouble() * 6.28); var x = q.Copy(); HandShape.Mirror(x, c, u); Same(all.Select(l => (IReadOnlyList<P2>)l.Select(v => c + u * (2 * (v - c).Dot(u)) - (v - c)).ToList()), All(x));
        }
        static void Same(IEnumerable<IReadOnlyList<P2>> a, List<IReadOnlyList<P2>> b) { foreach (var l in a) Assert.Contains(b, z => Math.Min(z.Zip(l).Max(x => (x.First - x.Second).Len), z.Reverse().Zip(l).Max(x => (x.First - x.Second).Len)) < 2); }
    }

    [Fact]
    public void CutInTwoTheHalvesOverlapAndTogetherCoverTheSameLine()
    {
        var d = new Desk(); var s = d.Draw(new P2(-600, 600), new P2(-1500, -400), new P2(1500, -400), new P2(1500, 1800)); var was = s.Bars.Select(b => b.Pts).ToList(); double len = SlabBar.Len(was[0]); d.B.Tool = SlabTool.Cut; Assert.True(d.Click(was[0][0] + (was[0][1] - was[0][0]).Unit * 1400, shift: false), d.B.Message); Assert.Contains("mbivendosje", d.B.Message); double lap = 10 * int.Parse(System.Text.RegularExpressions.Regex.Match(d.B.Message, "[0-9]+").Value); Assert.InRange(lap, 400, 900);
        var two = d.B.Fd.Sets.Where(q => q.Hand.Length > 0).ToList(); Assert.Equal(2, two.Count); Assert.Single(two, q => q.Bent); Assert.All(two, q => Assert.Equal(s.Count, q.Count)); Assert.InRange(two.Sum(q => SlabBar.Len(q.Bars[0].Pts)), len + lap - 1, len + lap + 1);
        foreach (var q in two) foreach (var b in q.Bars) foreach (var p in b.Pts) Assert.True(was.Min(l => Enumerable.Range(1, l.Count - 1).Min(i => Geo.DistToSeg(p, l[i - 1], l[i]))) < 3);
    }

    [Fact]
    public void TheSteelCountsAlongBothSidesOfTheCorner()
    {
        var d = new Desk(); var s = d.Draw(new P2(0, 150), Ell); var two = s.Pieces().ToList(); Assert.Equal(2, two.Count); Assert.Equal(new[] { false, true }, two.Select(q => q.DirX).OrderBy(x => x)); Assert.All(two, q => Assert.Equal(150, q.S, 1.0)); Assert.All(two, q => Assert.All(q.Bars, b => Assert.True(b.LegS > 0 ^ b.LegE > 0)));
        Assert.Equal(s.Bars.Sum(b => SlabBar.Len(b.Pts)), two.Sum(q => q.Bars.Sum(b => (b.E - b.S).Len)), 1.0); var one = d.B.Fd.Sets.First(q => !q.Bent); Assert.Same(one, Assert.Single(one.Pieces()));
    }

    [Fact]
    public void TheTableHasOneRowWithTheShapeSeenFromAbove()
    {
        var d = new Desk(); var s = d.Draw(new P2(0, 150), Ell); var sch = SlabDesign.Schedule(new[] { s }, 1); var row = Assert.Single(sch.Rows); Assert.Equal((2100d, 4, SlabSet.Flat), (row.LengthMm, row.PerElement, row.Shape)); Assert.Equal(3, row.Sketch.Count);
        var dr = new Drawing.Drawing("tabela"); Blocks.DrawSketch(dr, row, new Box(0, 0, 38, 12)); var t = dr.Items.OfType<Text>().Select(x => x.S).ToList(); Assert.Contains("120", t); Assert.Contains("90", t); Assert.Contains("në plan", t);
        // e pasqyruara është e njëjta shufër (kthehet përmbys): i njëjti pozicion; me tjetër brinjë jo
        SlabSet Of(params P2[] p) { var q = Set(p, new P2(0, 1)); return SlabHand.Make(q); } string k = Of(Ell).Key; Assert.Equal(k, Of(Ell.Select(p => new P2(-p.X, p.Y)).ToArray()).Key); Assert.Equal(k, Of(Ell.Reverse().Select(p => p.Rot(1.1)).ToArray()).Key); Assert.NotEqual(k, Of(new P2(-600, -300), new P2(600, -300), new P2(600, 700)).Key);
    }

    [Fact]
    public void TheSheetTheSectionsAndTheModelDrawTheBentBar()
    {
        var d = new Desk(); d.Draw(new P2(0, 150), Ell); d.Save(); var o = new List<string>(); var sheets = Pipeline.SlabSheets(d.P, d.R, o, 1, 1, null, "K-S"); var hand = d.B.Fd.Sets.First(s => s.Hand.Length > 0);
        Assert.Contains(sheets, s => s.Content.Items.OfType<PLine>().Any(l => l.Layer == Layers.Bar && l.Pts.Count == 3 && Math.Abs((l.Pts[1] - l.Pts[0]).Len * 9 / 12 - (l.Pts[2] - l.Pts[1]).Len) < 0.02 * (l.Pts[1] - l.Pts[0]).Len && (l.Pts[1] - l.Pts[0]).Len is > 11.9 and < 12.1 || l.Pts.Count == 3 && l.Layer == Layers.Bar && (l.Pts[1] - l.Pts[0]).Len is > 8.9 and < 9.1));
        var it = Components.List(d.P, d.R, Components.Slabs).First(i => i.Ids.Contains(d.B.S.Id) || i.ElementId == d.B.S.Id); var b3 = Components.Model3D(d.P, d.R, it, d.B.S.Id).Bars; foreach (var b in hand.Bars) for (int i = 1; i < 3; i++) Assert.Contains(b3, x => x.Dia == 12 && (x.A.XY - b.Pts[i - 1]).Len < 1 && (x.B.XY - b.Pts[i]).Len < 1); var c = Checker.Run(d.P, d.R, Cat.Slab, new HashSet<string> { d.B.S.Id }); Assert.NotEmpty(c); Assert.Equal(SlabSet.Flat, hand.Shape);
    }

    [Fact]
    public void StraightGroupsAreSavedWithoutAPath()
    {
        var d = new Desk(); d.B.Tool = SlabTool.Straight; Assert.True(d.Click(d.C)); Assert.True(d.Click(d.C + new P2(1200, 0))); Assert.True(d.B.Enter()); Assert.DoesNotContain("path", JsonSerializer.Serialize(d.B.Result(), VkJson.Options), StringComparison.OrdinalIgnoreCase); Assert.False(d.B.One!.Bent);
        d.Draw(new P2(0, 150), Ell); Assert.Contains("path", JsonSerializer.Serialize(d.B.Result(), VkJson.Options), StringComparison.OrdinalIgnoreCase); Assert.False(d.B.SetLegs(150, null)); Assert.Contains("nuk ka këmbë", d.B.Message);
    }
}
